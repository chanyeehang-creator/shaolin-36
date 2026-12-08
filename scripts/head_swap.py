"""Shaolin 36: put a separately generated head onto the body, then run every check on the result.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/head_swap.py -- <body.glb> <head.glb> <out_dir>
        [--concept <body concept prefix>] [--seam 0.010] [--save <joined.glb>] [--quick]

1. The body is scaled to 1.79 m and the head bust to 0.42 m, as model_gates.py does.
2. The head is scaled so its chin-to-crown matches the body's own head: he stays 1.79 m tall and the
   head stays the stick figure's size. The head keeps its own shape (Chan picked its look).
3. Both are cut level, `--seam` metres below the body's chin (the body's neck is short: its trapezius
   starts about 1.5 cm under the chin). The head is moved so its neck sits centred on the body's neck.
   Hunyuan's head busts are double-walled (a hidden inner copy of the skin 2 mm inside, joined to
   the outer skin only at the bust's bottom edge); once cut, that inner wall is a separate piece and
   is deleted.
4. The bottom of the head's neck is widened or narrowed to meet the body's neck exactly, and reaches
   2 mm down inside it, so the join shows no step and no gap. The change is spread over as much neck
   as each direction has before the jaw or skull (about 1 cm under the chin, up to 4.5 cm at the
   sides and back): a sharp taper makes a hollow where the ink outline shell pokes through the skin.
   The two textures don't line up at the join (different neck lines), so a band around it is marked
   `tone_clean`: the ink preview shows plain skin there, and the bake for the game does the same.
5. The two are joined (two materials, two textures). The head's ink outline is scaled with the head,
   so its lines are as thick as in the head-only preview Chan picked.
6. model_gates.check() renders and measures the result like any other model, plus head close-ups.
Writes swap.json. --save exports the joined model too; it is large (two full-detail parts with 4K
textures), so by default only the recipe (this script and swap.json) is kept. --quick skips the full
checks and renders only the head close-ups (about 1 minute instead of 7), plus debug views of the join.
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import head_face as hf  # noqa: E402
import model_gates as mg  # noqa: E402

BLEND_MAX = 0.045  # the head's neck is blended to the body's over up to this height...
BLEND_MIN = 0.008  # ...but never less, and stopping 3 mm short of the jaw in each direction
OVERLAP = 0.002    # how far the head's neck reaches down inside the body's neck
INSET = 0.0005     # the head's neck bottom sits this far inside the body's surface


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"concept": None, "seam": "0.010", "save": None, "quick": "--quick" in argv}
    argv = [a for a in argv if a != "--quick"]
    pos, i = [], 0
    while i < len(argv):
        if argv[i] in ("--concept", "--seam", "--save"):
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(argv[i])
            i += 1
    if len(pos) != 3:
        raise SystemExit(__doc__)
    for k in ("concept", "save"):
        if opts[k]:
            opts[k] = os.path.abspath(opts[k])
    opts["seam"] = float(opts["seam"])
    return [os.path.abspath(p) for p in pos], opts


def cut(obj, z, keep_above):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z),
                           plane_no=(0, 0, 1), clear_inner=keep_above, clear_outer=not keep_above)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def rim(v, z):
    r = v[(np.abs(v[:, 2] - z) < 1e-5) & (np.abs(v[:, 0]) < 0.15)]
    if len(r) < 16:
        raise SystemExit(f"no neck rim found at z {z:.4f}")
    c = 0.5 * (r.min(0) + r.max(0))
    return r, c[:2]


def radius_by_angle(r, c, bins=180):
    """Neck radius around the centre c, in 2-degree bins, gaps filled by wrapping interpolation."""
    d = r[:, :2] - c
    th = np.arctan2(d[:, 1], d[:, 0])
    rad = np.hypot(d[:, 0], d[:, 1])
    idx = ((th + math.pi) / (2 * math.pi) * bins).astype(int) % bins
    out = np.full(bins, np.nan)
    for b in range(bins):
        sel = rad[idx == b]
        if len(sel):
            out[b] = sel.max()
    good = np.flatnonzero(~np.isnan(out))
    x = np.concatenate([good - bins, good, good + bins])
    out = np.interp(np.arange(bins), x, np.tile(out[good], 3))
    return out


def lookup(table, th):
    bins = len(table)
    f = (th + math.pi) / (2 * math.pi) * bins - 0.5
    i0 = np.floor(f).astype(int)
    t = f - i0
    return table[i0 % bins] * (1 - t) + table[(i0 + 1) % bins] * t


def part_labels(me):
    n = len(me.vertices)
    ev = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    a, b = ev[0::2].astype(np.int64), ev[1::2].astype(np.int64)
    parent = np.arange(n)
    while True:
        pa, pb = parent[a], parent[b]
        if np.array_equal(pa, pb):
            return parent
        m = np.minimum(pa, pb)
        np.minimum.at(parent, pa, m)
        np.minimum.at(parent, pb, m)
        while True:
            pp = parent[parent]
            if np.array_equal(pp, parent):
                break
            parent = pp


def drop_inner_walls(obj, margin=0.0005):
    """Delete pieces that sit wholly inside the outer skin's box (all sides but the cut bottom)."""
    v = mg.verts(obj.data)
    lab = part_labels(obj.data)
    ids = np.unique(lab)
    box = {i: (v[lab == i].min(0), v[lab == i].max(0)) for i in ids}
    outer = max(ids, key=lambda i: box[i][1][2])
    lo, hi = box[outer]
    inner = [i for i in ids if i != outer
             and (box[i][0][:2] > lo[:2] + margin).all() and (box[i][1] < hi - margin).all()]
    gone = np.isin(lab, inner)
    if gone.any():
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(gone)], context="VERTS")
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()
    return {"pieces": int(len(ids)), "inner_walls_deleted": len(inner), "vertices_deleted": int(gone.sum())}


def circular_smooth(table, half_bins, keep_below=False):
    """Average over +-half_bins around the circle; keep_below first takes the running minimum so the
    smoothed value never reaches past a limit (the jaw) the raw table stopped at."""
    n = len(table)
    idx = (np.arange(n)[:, None] + np.arange(-half_bins, half_bins + 1)[None, :]) % n
    t = table[idx].min(1) if keep_below else table
    return t[idx].mean(1)


def blend_heights(v, c, z0, r0, step=0.002, grow=1.12):
    """Per direction: how far up from z0 the neck stays a neck (radius under grow x its radius at z0)."""
    bins = len(r0)
    reach = np.full(bins, BLEND_MAX)
    open_ = np.ones(bins, bool)
    for z in np.arange(z0 + step, z0 + BLEND_MAX + 0.003, step):
        sl = v[np.abs(v[:, 2] - z) < 0.001]
        if len(sl) < 16:
            continue
        r = radius_by_angle(sl, c, bins)
        hit = open_ & (r > grow * r0)
        reach[hit] = z - z0 - 0.003
        open_ &= ~hit
    return np.clip(circular_smooth(np.clip(reach, BLEND_MIN, BLEND_MAX), 12, keep_below=True), BLEND_MIN, BLEND_MAX)


def set_verts(obj, v):
    obj.data.vertices.foreach_set("co", v.astype(np.float32).ravel())
    obj.data.update()


def weight_all(obj, name, w):
    vg = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
    vg.add(list(range(len(obj.data.vertices))), w, "REPLACE")


def mark_clean_band(obj, z_seam, below=0.016, above=0.008, fade=0.006):
    """tone_clean = 1 on the neck around the join, fading out; the jaw's underside is left alone."""
    me = obj.data
    v = mg.verts(me)
    nrm = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("normal", nrm)
    nz = nrm.reshape(-1, 3)[:, 2]
    dz = v[:, 2] - z_seam
    w = np.clip(np.minimum(dz + below, above - dz) / fade, 0, 1)
    w[(np.abs(v[:, 0]) > 0.11) | (nz < -0.4)] = 0
    att = me.attributes.get("tone_clean") or me.attributes.new("tone_clean", "FLOAT", "POINT")
    att.data.foreach_set("value", w.astype(np.float32))


def head_closeups(P, H):
    """Side, 3/4 and back close-ups of the head (the front one is model_gates' ink_head.png)."""
    hz = H - 0.125
    mg.shoot(P("ink_head_left.png"), 700, (10, 0, hz), rot=(90, 0, 90), ortho=0.36)
    mg.shoot(P("ink_head_34.png"), 700, (0.43, -0.72, hz + 0.08), target=(0, 0.02, hz - 0.01), lens=85)
    mg.shoot(P("ink_head_back.png"), 700, (0, 10, hz), rot=(90, 0, 180), ortho=0.36)


def build(body_path, head_path, seam, body_hook=None):
    """Steps 1-5: returns (joined object, import info, record). The record also carries
    'n_body' (vertices before that index are the body's, from there on the head's).
    body_hook(body), if given, runs on the normalised body before anything else (new hands, sash
    strips) and its return value goes in the record as 'body_hook'."""
    H = mg.STICK["height"]
    body, info = mg.import_model(body_path)
    body.name = "body"
    mg.normalise(body, H)
    hooked = body_hook(body) if body_hook else None
    mb = hf.landmarks(mg.verts(body.data))
    head, _ = mg.import_model(head_path, clear=False)
    head.name = "head"
    mg.normalise(head, hf.BUST_HEIGHT)
    mh = hf.landmarks(mg.verts(head.data))

    # 2. scale and lift the head so chin and crown land on the body's
    k = (mb["crown_z"] - mb["chin_z"]) / (mh["crown_z"] - mh["chin_z"])
    dz = mb["chin_z"] - k * mh["chin_z"]
    head.data.transform(Matrix.Translation((0, 0, dz)) @ Matrix.Scale(k, 4))
    head.data.update()

    # 3. cut both level and centre the head's neck on the body's neck
    z_seam = mb["chin_z"] - seam
    z_head = z_seam - OVERLAP
    cut(body, z_seam, keep_above=False)
    cut(head, z_head, keep_above=True)
    walls = drop_inner_walls(head)
    vb, vh = mg.verts(body.data), mg.verts(head.data)
    rb, cb = rim(vb, z_seam)
    rh, ch = rim(vh, z_head)
    vh[:, :2] += cb - ch
    rh[:, :2] += cb - ch

    # 4. meet the body's neck: scale the head's neck bottom about the neck centre, per direction,
    #    over as much height as that direction has before the jaw / skull flares out
    tb, th_ = radius_by_angle(rb, cb), radius_by_angle(rh, cb)
    ratio = circular_smooth((tb - INSET) / th_, 6)     # +-12 degrees: no folds between directions
    reach = blend_heights(vh, cb, z_head, th_)
    low = vh[:, 2] < z_seam + BLEND_MAX
    d = vh[low, :2] - cb
    ang = np.arctan2(d[:, 1], d[:, 0])
    t = np.clip((vh[low, 2] - z_head) / (lookup(reach, ang) + OVERLAP), 0, 1)
    w = 1 - t * t * (3 - 2 * t)                       # 1 at the bottom, 0 at the top (smooth)
    vh[low, :2] = cb + d * (1 + w * (lookup(ratio, ang) - 1))[:, None]
    set_verts(head, vh)

    # 5. join; outline weight 1 on the body, k on the head (a vertex group for Blender's outline, and
    #    the same as a plain attribute that later steps can read quickly)
    n_body = len(body.data.vertices)
    weight_all(body, "outline", 1.0)
    weight_all(head, "outline", k)
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    head.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    mark_clean_band(obj, z_seam)
    ow = np.where(np.arange(len(obj.data.vertices)) < n_body, 1.0, k).astype(np.float32)
    obj.data.attributes.new("outline_w", "FLOAT", "POINT").data.foreach_set("value", ow)

    sides = {"front": -math.pi / 2, "back": math.pi / 2, "right": math.pi, "left": 0.0}
    rec = {
        "body": os.path.basename(body_path), "head": os.path.basename(head_path),
        "head_scale": round(k, 4), "head_lift": round(dz, 4),
        "head_shift_xy": [round(float(x), 4) for x in cb - ch],
        "body_chin_z": round(mb["chin_z"], 4), "body_crown_z": round(mb["crown_z"], 4),
        "seam_z": round(z_seam, 4),
        "neck_centre_xy": [round(float(x), 4) for x in cb],
        "neck_radius_body": {s: round(float(lookup(tb, np.array([a]))[0]), 4) for s, a in sides.items()},
        "neck_radius_head": {s: round(float(lookup(th_, np.array([a]))[0]), 4) for s, a in sides.items()},
        "head_pieces": walls,
        "blend_height": {s: round(float(lookup(reach, np.array([a]))[0]), 4) for s, a in sides.items()},
        "triangles": sum(len(p.vertices) - 2 for p in obj.data.polygons),
    }
    print("SWAP", json.dumps(rec))
    rec["n_body"] = n_body
    rec["body_hook"] = hooked
    return obj, info, rec


def main():
    (body_path, head_path, out_dir), opts = parse()
    os.makedirs(out_dir, exist_ok=True)
    P = lambda n: os.path.join(out_dir, n)
    H = mg.STICK["height"]
    obj, info, rec = build(body_path, head_path, opts["seam"])
    with open(P("swap.json"), "w", encoding="utf-8") as fh:
        json.dump({k: v for k, v in rec.items() if k != "n_body"}, fh, indent=1)
    if opts["save"]:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.export_scene.gltf(filepath=opts["save"], export_format="GLB", use_selection=True,
                                  export_image_format="AUTO")

    # 6. every check (or, with --quick, just the ink setup), then head close-ups to judge the join
    name = os.path.basename(os.path.normpath(out_dir))
    hz = H - 0.125
    if opts["quick"]:
        mg.use_eevee()
        mg.set_ink(obj, [mg.ink_material(f"ink_tones_{i}", im) for i, im in enumerate(mg.slot_images(obj))],
                   mg.outline_material())
        mg.shoot(P("ink_head.png"), 700, (0, -10, hz), rot=(90, 0, 0), ortho=0.36)
    else:
        mg.check(obj, info, name + ".glb", out_dir,
                 {"concept": opts["concept"], "height": H, "budget": 15000, "part": "body"})
    if "budget" in obj.modifiers:
        obj.modifiers["budget"].show_render = obj.modifiers["budget"].show_viewport = False
    for i, slot in enumerate(obj.material_slots):
        m = bpy.data.materials.get(f"ink_tones_{i}")
        if m is not None:
            slot.material = m
    head_closeups(P, H)
    if opts["quick"]:      # debug views of the join: no outline; texture only; the clean band
        sol = obj.modifiers["ink_outline"]
        sol.show_render = False
        mg.shoot(P("dbg_left_no_outline.png"), 700, (10, 0, hz), rot=(90, 0, 90), ortho=0.36)
        sol.show_render = True
        dbg = bpy.data.materials.new("dbg_clean")
        dbg.use_nodes = True
        nt = dbg.node_tree
        nt.nodes.clear()
        att = nt.nodes.new("ShaderNodeAttribute")
        att.attribute_type, att.attribute_name = "GEOMETRY", "tone_clean"
        em = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(att.outputs["Fac"], em.inputs[0])
        nt.links.new(em.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs[0])
        for slot in obj.material_slots:
            if slot.material and slot.material.name.startswith("ink_tones"):
                slot.material = dbg
        mg.shoot(P("dbg_left_clean_band.png"), 700, (10, 0, hz), rot=(90, 0, 90), ortho=0.36)


if __name__ == "__main__":
    main()
