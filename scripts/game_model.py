"""Shaolin 36: build the game version of a character from the full-detail body and head.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/game_model.py -- <body.glb> <head.glb> <out.glb> <checks_dir>
        [--concept <body concept prefix>] [--tris 16500] [--head-tris 3000] [--strip-tris 1200]
        [--hands donor|own] [--strips yes|no] [--tex 2048] [--head-uv 2.0] [--face-uv 1.5]

1. head_swap.build() joins the head onto the body at full detail (about 1.9M triangles). Before
   that, on the body: hand_swap.attach() replaces the hands with the clean donor hand (--hands
   donor), and robe_strips.mark() gives the sash tails their own material slot (--strips yes).
2. The full-detail ink look's black around the eyes, brows and mouth is carried over. Chan picked the
   dark eyes, and at full detail they (and the bold mouth line) come partly from the ink outline shell
   showing in the hollows, which a light model doesn't have. The face is rendered from the front at
   full detail, and the black there is written onto the head as `ink_black`.
3. One light mesh: the joined model is reduced to about --tris triangles, --head-tris of them for
   the head (left to itself, the reduction gives the head only about 1,450, which flattens the eyes
   and brows) and --strip-tris for the sash tails; the donor hands keep their own clean faces.
   Body and head stay two pieces that overlap at the neck (rigging skins both the same way), and
   so do the hands at the forearm.
   Not a voxel remesh: the sash and the cloth cut through the body's skin, and a remesh fills that
   with thousands of bubbles.
4. One texture (--tex square): an automatic UV layout, except the face, which is one piece projected
   from the front (the automatic layout cut the face into dozens of pieces with edges through the
   eyes). The head's share is scaled up by --head-uv and the face's by --face-uv on top. Then the
   full-detail look is baked into it: the three ink tones
   (`_tone.png`, what the game shows) and the raw colours (`_base.png`, kept for any later restyle).
5. The outline width per vertex (1 on the body, smaller on the head so its lines match the head
   preview) goes in a vertex group for Blender and in a second UV channel (UV2.x) for Godot's
   outline shader. Not the vertex colour: importers multiply that into the skin colour.
6. Exports <out.glb> (+ the two PNGs beside it) with two meshes, `zhizhu_game` (body, head, hands:
   what Mixamo rigs) and `zhizhu_strips` (the sash tails, rigged by assemble.py), and runs every
   model_gates check on the light model.
"""
import json
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import head_swap as hs  # noqa: E402
import hand_swap as hsw  # noqa: E402
import head_face as hf  # noqa: E402
import model_gates as mg  # noqa: E402
import robe_strips as rs  # noqa: E402

PARTS = ("body", "head", "hands", "strips")       # part numbers 0-3, in this order in the light mesh

EYE_RES, EYE_WIDTH = 1600, 0.16       # front face render: 0.1 mm per pixel


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"concept": None, "tris": "16500", "head-tris": "3000", "strip-tris": "1200", "tex": "2048",
            "head-uv": "2.0", "face-uv": "1.5", "seam": "0.010", "hands": "donor", "strips": "yes"}
    pos, i = [], 0
    while i < len(argv):
        if argv[i].startswith("--") and argv[i][2:] in opts:
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(argv[i])
            i += 1
    if len(pos) != 4:
        raise SystemExit(__doc__)
    if opts["concept"]:
        opts["concept"] = os.path.abspath(opts["concept"])
    for k in ("tris", "head-tris", "strip-tris", "tex"):
        opts[k] = int(opts[k])
    for k in ("head-uv", "face-uv", "seam"):
        opts[k] = float(opts[k])
    return [os.path.abspath(p) for p in pos], opts


def select_only(*objs, active=None):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]


def vertex_normals(me):
    n = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("normal", n)
    return n.reshape(-1, 3).astype(np.float64)


# ---------------------------------------------------------------- 2. the eyes' black, from full detail

def mark_face_black(hi, n_body, P):
    """Render the full-detail ink look of the face from the front; where it is ink black, mark the
    head's front-facing vertices `ink_black`, in two areas: eyes with brows, and the mouth. The nose
    and the ears are left out (their black there is the outline of their silhouette, which the
    game's own outline draws)."""
    me = hi.data
    v = mg.verts(me)
    head = hf.landmarks(v[n_body:])
    ez = head["nose_z"] + 0.02
    saved = [s.material for s in hi.material_slots]
    mg.use_eevee()
    mg.set_ink(hi, [mg.ink_material(f"eye_tones_{i}", im) for i, im in enumerate(mg.slot_images(hi))],
               mg.outline_material())
    path = P("face_full_detail_front.png")
    mg.shoot(path, EYE_RES, (0, -10, ez), rot=(90, 0, 0), ortho=EYE_WIDTH)
    hi.modifiers.remove(hi.modifiers["ink_outline"])
    hi.data.materials.pop(index=len(hi.data.materials) - 1)
    for s, m in zip(hi.material_slots, saved):
        s.material = m
    img = mg.load_png(path)
    # the PNG holds display values: ink black (0.012 linear) reads about 0.10, shadowed grey about 0.37
    black = (img[..., 3] > 0.5) & (img[..., :3].mean(-1) < 0.2)
    s = EYE_WIDTH / EYE_RES
    nrm = vertex_normals(me)
    idx = np.arange(len(v))
    nz, ax = head["nose_z"], np.abs(v[:, 0])
    eyes = (v[:, 2] > nz + 0.008) & (v[:, 2] < nz + 0.08) & (ax > 0.010) & (ax < 0.065)
    mouth = (v[:, 2] > nz - 0.05) & (v[:, 2] < nz - 0.010) & (ax < 0.035)
    pick = (idx >= n_body) & (eyes | mouth) & (nrm[:, 1] < -0.15)
    col = np.round(v[:, 0] / s + EYE_RES / 2).astype(int)
    row = np.round(EYE_RES / 2 - (v[:, 2] - ez) / s).astype(int)
    pick &= (col >= 0) & (col < EYE_RES) & (row >= 0) & (row < EYE_RES)
    out = np.zeros(len(v), np.float32)
    out[pick] = black[row[pick], col[pick]]
    me.attributes.new("ink_black", "FLOAT", "POINT").data.foreach_set("value", out)
    return {"eyes_z": [round(nz + 0.008, 3), round(nz + 0.08, 3)], "mouth_z": [round(nz - 0.05, 3), round(nz - 0.01, 3)],
            "vertices_marked": int(out.sum()), "vertices_marked_mouth": int(out[mouth].sum())}


# ---------------------------------------------------------------- 3. one light mesh

def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def reduce(obj, target):
    select_only(obj)
    dec = obj.modifiers.new("reduce", "DECIMATE")
    dec.ratio = min(1.0, target / triangles(obj))
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="reduce")


def keep_faces(obj, keep):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    drop = np.flatnonzero(~keep)
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in drop], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def face_parts(obj, n_body):
    """Part number per face: the head by vertex index (head_swap joins it last), hands and strips by
    their material slot, the rest body."""
    me = obj.data
    starts = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    mi = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("material_index", mi)
    names = [s.material.name if s.material else "" for s in obj.material_slots]
    part = np.zeros(len(me.polygons), np.int32)
    for i, nm in enumerate(names):
        if nm.startswith(hsw.HAND_MATERIAL):
            part[mi == i] = 2
        elif nm.startswith(rs.MATERIAL):
            part[mi == i] = 3
    part[lv[starts] >= n_body] = 1
    return part


def light_mesh(hi, n_body, tris, head_tris, strip_tris):
    """Returns (light object, part number per vertex: 0 body, 1 head, 2 hands, 3 strips) and the
    triangles per part. The hands are not reduced (the donor's faces are already light and clean)."""
    fp = face_parts(hi, n_body)
    print("faces per part", np.bincount(fp, minlength=4).tolist())
    pieces = []
    for k, name in enumerate(PARTS):
        if not (fp == k).any():
            continue
        o = hi.copy()
        o.data = hi.data.copy()
        o.name = o.data.name = f"part_{name}"
        bpy.context.scene.collection.objects.link(o)
        o.vertex_groups.clear()
        for att in ("ink_black", "tone_clean", "outline_w"):     # baked into the texture instead
            if att in o.data.attributes:
                o.data.attributes.remove(o.data.attributes[att])
        keep_faces(o, fp == k)
        pieces.append((k, o))
    got = dict(pieces)
    fixed = triangles(got[2]) if 2 in got else 0
    if 1 in got:
        reduce(got[1], head_tris)
    if 3 in got:
        reduce(got[3], strip_tris)
    reduce(got[0], tris - head_tris - fixed - (strip_tris if 3 in got else 0))
    counts = {PARTS[k]: triangles(o) for k, o in pieces}
    part = np.concatenate([np.full(len(o.data.vertices), k, np.int32) for k, o in pieces])
    lo = got[0]
    for k, o in pieces[1:]:                      # one at a time, so the vertex order is the parts' order
        select_only(lo, o, active=lo)
        bpy.ops.object.join()
    lo.name = lo.data.name = "zhizhu_game"
    select_only(lo)
    bpy.ops.object.shade_smooth()
    lo.data.materials.clear()
    return lo, part, counts


def set_outline_weights(lo, part, head_weight):
    """1 everywhere but the head: head_weight there (its lines then match the head-only preview)."""
    w = np.where(part == 1, head_weight, 1.0).astype(np.float32)
    vg = lo.vertex_groups.new(name="outline")
    for val in np.unique(w):
        vg.add(np.flatnonzero(w == val).tolist(), float(val), "REPLACE")
    return w


def outline_uv2(lo, w):
    """UV2.x = outline width (made after the main UVs, so it is the second channel)."""
    me = lo.data
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    lay = me.uv_layers.new(name="outline_width")
    lay.data.foreach_set("uv", np.column_stack([w[lv], np.zeros(len(lv))]).astype(np.float32).ravel())
    main = me.uv_layers["UVMap"]
    me.uv_layers.active = main
    main.active_render = True


# ---------------------------------------------------------------- 4. UVs and bake

def uv_layout(lo, head_vertex, head_scale, face_scale, chin_z, force=None):
    """... force: polygons put in the face piece whichever way they face (head_preview.py: the eyes, so no seam crosses them)."""
    me = lo.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.context.scene.tool_settings.use_uv_select_sync = True
    select_only(lo)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    # give the head's faces more of the texture: scale their UVs up; packing then sorts out overlaps
    n_loops = len(me.loops)
    loop_vert = np.empty(n_loops, np.int32)
    me.loops.foreach_get("vertex_index", loop_vert)
    starts = np.empty(len(me.polygons), np.int32)
    totals = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    me.polygons.foreach_get("loop_total", totals)
    loop_poly = np.repeat(np.arange(len(me.polygons)), totals)
    face_head = np.bincount(loop_poly, weights=head_vertex[loop_vert].astype(float)) / totals > 0.5
    uv = np.empty(n_loops * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    # the face: one piece, projected from the front, at the automatic layout's own scale x face_scale
    v = mg.verts(me)
    pc = np.empty(len(me.polygons) * 3, np.float32)
    pn = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", pc)
    me.polygons.foreach_get("normal", pn)
    pc, pn = pc.reshape(-1, 3), pn.reshape(-1, 3)
    area3 = np.empty(len(me.polygons), np.float32)
    me.polygons.foreach_get("area", area3)
    face = face_head & (pn[:, 1] < -0.45) & (pc[:, 2] > chin_z - 0.005) & (np.abs(pc[:, 0]) < 0.07)
    if force is not None:
        face |= face_head & force(pc)
    def uv_area(sel):
        a = 0.0
        for k in range(1, totals.max() - 1):
            has = sel & (totals > k + 1)
            p0, p1, p2 = uv[starts[has]], uv[starts[has] + k], uv[starts[has] + k + 1]
            a += float(np.abs(np.cross(p1 - p0, p2 - p0)).sum() * 0.5)
        return a
    rest = face_head & ~face
    density = math.sqrt(uv_area(rest) / float(area3[rest].sum()))
    fl = face[loop_poly]
    uv[fl] = v[loop_vert[fl]][:, [0, 2]] * density * face_scale
    hl = face_head[loop_poly]
    c = uv[hl].mean(0)
    uv[hl] = c + (uv[hl] - c) * head_scale
    me.uv_layers.active.data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=0.003)
    bpy.ops.object.mode_set(mode="OBJECT")
    flat = np.empty(n_loops * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", flat)
    uv = flat.reshape(-1, 2)
    # share of the texture the head got (by UV area)
    tri = lambda a, b, c_: 0.5 * np.abs(np.cross(b - a, c_ - a))
    area = np.zeros(len(me.polygons))
    for k in range(1, totals.max() - 1):
        has = totals > k + 1
        a = uv[starts[has]]
        area[has] += tri(a, uv[starts[has] + k], uv[starts[has] + k + 1])
    return {"faces_head": int(face_head.sum()), "faces_face_piece": int(face.sum()),
            "texture_share_face": round(float(area[face].sum() / area.sum()), 3), "texture_used": round(float(area.sum()), 3),
            "uv_box": [round(float(x), 3) for x in (*uv.min(0), *uv.max(0))],
            "texture_share_head": round(float(area[face_head].sum() / area.sum()), 3)}


def new_material(name):
    mat = bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except Exception:
        pass
    return mat


def bake_material(name, base_img, raw):
    mat = new_material(name)
    nt = mat.node_tree
    nt.nodes.clear()
    emit = nt.nodes.new("ShaderNodeEmission")
    if raw:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = base_img
        nt.links.new(tex.outputs[0], emit.inputs[0])
    else:
        nt.links.new(mg.tone_socket(nt, base_img), emit.inputs[0])
    nt.links.new(emit.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs[0])
    return mat


def bake(hi, lo, size, paths):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 4
    imgs = mg.slot_images(hi)
    game = new_material("zhizhu_game")
    nt = game.node_tree
    nt.nodes.clear()
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs[0])
    tex = nt.nodes.new("ShaderNodeTexImage")
    nt.links.new(tex.outputs[0], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0
    lo.data.materials.append(game)
    out = {}
    for kind, raw in (("base", True), ("tone", False)):     # tone last: it stays on the model
        img = bpy.data.images.new(f"zhizhu_{kind}", size, size, alpha=False)
        tex.image = img
        nt.nodes.active = tex
        for i, s in enumerate(hi.material_slots):
            s.material = bake_material(f"bake_{kind}_{i}", imgs[i], raw)
        select_only(hi, lo, active=lo)
        t = time.time()
        bpy.ops.object.bake(type="EMIT", use_selected_to_active=True, cage_extrusion=0.012,
                            max_ray_distance=0.03, margin=6, use_clear=True)
        img.filepath_raw = paths[kind]
        img.file_format = "PNG"
        img.save()
        out[kind] = round(time.time() - t, 1)
    return out


# ---------------------------------------------------------------- export

def export_pieces(lo, part, path):
    """The GLB gets two meshes: zhizhu_game (body, head, hands) and zhizhu_strips (the sash tails)."""
    me = lo.data
    starts = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    strip_face = part[lv[starts]] == 3
    outs = []
    for name, keep in (("zhizhu_game", ~strip_face), ("zhizhu_strips", strip_face)):
        if not keep.any():
            continue
        o = lo.copy()
        o.data = lo.data.copy()
        bpy.context.scene.collection.objects.link(o)
        keep_faces(o, keep)
        outs.append((name, o))
    lo.name = "zhizhu_all"
    for name, o in outs:
        o.name = o.data.name = name
    select_only(*[o for _, o in outs])
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True,
                              export_image_format="AUTO")
    for _, o in outs:
        bpy.data.objects.remove(o, do_unlink=True)
    lo.name = "zhizhu_game"
    select_only(lo)


# ---------------------------------------------------------------- main

def main():
    (body_path, head_path, out_glb, checks), opts = parse()
    t0 = time.time()
    os.makedirs(checks, exist_ok=True)
    os.makedirs(os.path.dirname(out_glb), exist_ok=True)
    P = lambda n: os.path.join(checks, n)
    H = mg.STICK["height"]
    stem = os.path.splitext(out_glb)[0]
    rec = {"seconds": {}}

    def body_hook(body):
        out = {}
        if opts["hands"] == "donor":
            out["hands"] = hsw.attach(body)
        if opts["strips"] == "yes":
            out["strips"] = rs.mark(body)
        return out

    hi, info, swap = hs.build(body_path, head_path, opts["seam"], body_hook)
    rec["body_hook"] = swap["body_hook"]
    rec["seconds"]["join"] = round(time.time() - t0, 1)
    rec["face_black"] = mark_face_black(hi, swap["n_body"], P)
    rec["seconds"]["face_black"] = round(time.time() - t0, 1)

    rec["full_detail_triangles"] = triangles(hi)
    lo, part, rec["triangles_per_part"] = light_mesh(hi, swap["n_body"], opts["tris"], opts["head-tris"],
                                                     opts["strip-tris"])
    rec["seconds"]["light_mesh"] = round(time.time() - t0, 1)
    w = set_outline_weights(lo, part, swap["head_scale"])
    head_vertex = part == 1
    rec["uv"] = uv_layout(lo, head_vertex, opts["head-uv"], opts["face-uv"], swap["body_chin_z"])
    rec["seconds"]["uv"] = round(time.time() - t0, 1)
    rec["bake_seconds"] = bake(hi, lo, opts["tex"], {"tone": stem + "_tone.png", "base": stem + "_base.png"})
    rec["seconds"]["bake"] = round(time.time() - t0, 1)
    outline_uv2(lo, w)

    # light model only from here on
    bpy.data.objects.remove(hi, do_unlink=True)
    export_pieces(lo, part, out_glb)
    rec["glb_mb"] = round(os.path.getsize(out_glb) / 1e6, 2)
    rec["triangles"] = sum(len(p.vertices) - 2 for p in lo.data.polygons)
    rec["vertices"] = len(lo.data.vertices)
    print("GAME", json.dumps(rec))
    with open(P("game_model.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)

    mg.check(lo, info, os.path.basename(out_glb), checks,
             {"concept": opts["concept"], "height": H, "budget": 15000, "part": "body"})
    for i, slot in enumerate(lo.material_slots):
        m = bpy.data.materials.get(f"ink_tones_{i}")
        if m is not None:
            slot.material = m
    hs.head_closeups(P, H)

    reimport_check(out_glb, P, H, rec)


def reimport_check(out_glb, P, H, rec):
    """The exported file read back, as Godot will get it: texture found, both UV channels, same size."""
    back, _ = mg.import_model(out_glb)
    mg.normalise(back, H)
    imgs = mg.slot_images(back)
    re = {"texture": imgs[0].name if imgs and imgs[0] else None,
          "uv_channels": [l.name for l in back.data.uv_layers], "triangles": triangles(back),
          "meshes_in_file": _["meshes"]}
    print("REIMPORT", json.dumps(re))
    rec["reimport"] = re
    with open(P("game_model.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    mg.use_eevee()
    mg.set_ink(back, [mg.ink_material("reimport_tones", imgs[0])], mg.outline_material())
    mg.shoot(P("reimport_head.png"), 700, (0, -10, H - 0.125), rot=(90, 0, 0), ortho=0.36)


if __name__ == "__main__":
    main()
