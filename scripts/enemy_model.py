"""Shaolin 36: build the game version of an enemy from Hunyuan's full-detail shape and Chan's concept drawings.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/enemy_model.py -- <model.fbx|glb> <concept prefix> <out.glb> <checks_dir>
        [--name enemy_easy] [--tris 10000] [--tex 1024] [--hands donor|own] [--hand-length 0.185] [--edge 12]
        [--arms fit|none] [--seam-back 0.03] [--fit 0.16,0,16] [--pre 30000] [--wrist 0] [--quick]

Hunyuan's studio page gave the three enemies (11 Dec 2026) as shape only: about 1.5M triangles, no UVs, no paint, no
skeleton. The hero's game_model.py needs his separate head and sash tails; this is the plain version for a fighter in
one piece, painted from Chan's own drawings (<prefix>_front.png and _back.png, white background, T-pose, no floor line):

1. Imported, scaled to the stick figure's 1.79 m (crown), feet on the floor, the head over x = y = 0, facing -Y
   (model_gates.normalise).
   With --wrist (metres, 0 = as made), each arm is then stretched along its length from 24 cm out to the wrist so the wrist
   lies that far from his middle, as the hero's were (model_cleanup.fit_arm; the hand moves with it, its size kept): the
   thin mob (2026-12-21) was made with his drawing's short arms, wrists 0.575 m out against the stick figure's 0.76.
2. Hands (--hands donor): Hunyuan's fists are one lump each, and the game's hand forms need fingers, so both hands become
   the clean CC0 donor hand the hero has (hand_swap.attach), --hand-length long from the wrist (a fist measures short).
   The cut is made on a copy reduced to --pre triangles (default 3 x --tris). The boss's forearm is hidden by a wide
   sleeve and a bead bracelet, and his robe takes most of the triangles: --pre 200000 --seam-back 0.008 --fit 0,0,8
   joins at the bare wrist, with the arm's line level through the wrist (his arms are within 2 degrees of level).
3. One light mesh: --tris triangles in all (the enemy budget is 6-10k, docs/art-direction.md); the donor hands keep
   their own clean faces (about 1,600 triangles each) and the body is reduced to the rest.
4. UVs: the automatic layout, the face one piece projected from the front (game_model.uv_layout).
5. Paint (--tex square): each texel is a point on the light mesh, painted from the drawings:
   - each drawing's own outer outline is taken off (--edge pixels in from its silhouette; the game's outline shell draws
     the silhouette), and the colours inside are grown outward past it, so a point a little outside the drawing's
     silhouette still takes the colour just inside it;
   - the drawing is put on the model's scale (crown and soles, the head's middle) and, with --arms fit, each arm past
     the shoulder is stretched and lifted so the drawn fist lands on the model's hand;
   - a texel takes the front drawing where the front camera sees it and the back drawing where the back one does
     (a ray to each), weighted by how squarely it faces each; one neither sees (under the arms, between the legs) takes
     the view it faces more;
   - as a texel turns side-on to both drawings it takes a softened copy of them instead (SOFT): side-on, the
     drawing's own lines would stretch into streaks across the surface;
   - the donor hands are plain paper (the drawings show fists; the hands get their look from the outline and the shadow
     step, as the hero's do). Paper is the drawing's white x 0.95, the hero's paper.
6. The outline width (UV2.x) is 1 everywhere: assemble.py rebuilds it after rigging.
7. Exports <out.glb> (one mesh, <name>_game, the texture beside it as <out>_tone.png), reads it back, and runs every
   model_gates check on the light model (sheets in <checks_dir>), plus the drawings as projected (paint_*.png).
"""
import json
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402
import game_model as gm  # noqa: E402
import hand_swap as hsw  # noqa: E402

PAPER_K = 0.95
SOFT = 14            # the softened drawing's box radius, pixels (two passes)


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"name": None, "tris": "10000", "tex": "1024", "hands": "donor", "hand-length": "0.185", "edge": "12",
            "arms": "fit", "seam-back": "0.03", "fit": "0.16,0,16", "pre": "0", "wrist": "0", "quick": False}
    pos, i = [], 0
    while i < len(argv):
        a = argv[i]
        if a == "--quick":
            opts["quick"] = True
            i += 1
        elif a.startswith("--"):
            opts[a[2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(a)
            i += 1
    if len(pos) != 4:
        raise SystemExit("usage: -- <model> <concept prefix> <out.glb> <checks_dir> [options]")
    src, prefix, out_glb, checks = (os.path.abspath(p) for p in pos)
    for k in ("tris", "tex", "edge", "pre"):
        opts[k] = int(opts[k])
    opts["hand-length"] = float(opts["hand-length"])
    opts["wrist"] = float(opts["wrist"])
    opts["seam-back"] = float(opts["seam-back"])
    f = opts["fit"].split(",")
    opts["fit"] = (float(f[0]), float(f[1]), int(f[2]) if len(f) > 2 else 16)
    opts["name"] = opts["name"] or os.path.splitext(os.path.basename(out_glb))[0]
    return src, prefix, out_glb, checks, opts


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- the drawings

def shift(a, dy, dx, fill):
    out = np.full_like(a, fill)
    h, w = a.shape[:2]
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    out[yd, xd] = a[ys, xs]
    return out


def drawing(path, edge):
    """The drawing as greys (rows from the top) with its outer outline taken off and its colours grown outward;
    and its figure: mask, crown row, sole row, the head's middle column, and each arm's tip."""
    px = mg.load_png(path)                    # rows from the top, RGBA 0-1
    h, w = px.shape[:2]
    lum = px[..., :3].mean(-1)
    small = mg.concept_mask(path)             # block 4: everything not joined to the white border
    mask = np.repeat(np.repeat(small, 4, 0), 4, 1)[:h, :w]
    if mask.shape != (h, w):
        m2 = np.zeros((h, w), bool)
        m2[:mask.shape[0], :mask.shape[1]] = mask
        mask = m2
    rows = np.flatnonzero(mask.any(1))
    top, bottom = int(rows[0]), int(rows[-1])
    head_rows = mask[top: top + max(4, int(0.07 * (bottom - top)))]
    cols = np.flatnonzero(head_rows.any(0))
    centre = 0.5 * (cols.min() + cols.max())
    # the outline off: erode the figure by `edge` pixels (4-neighbour steps)
    inner = mask.copy()
    for _ in range(edge):
        inner &= shift(inner, 1, 0, False) & shift(inner, -1, 0, False) & shift(inner, 0, 1, False) & shift(inner, 0, -1, False)
    col = np.where(inner, lum, 0.0).astype(np.float32)
    have = inner.copy()
    for _ in range(160):                       # grow the inside colours outward
        acc = np.zeros_like(col)
        n = np.zeros_like(col)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            hv = shift(have, dy, dx, False)
            acc += np.where(hv, shift(col, dy, dx, 0.0), 0.0)
            n += hv
        new = (~have) & (n > 0)
        if not new.any():
            break
        col[new] = acc[new] / n[new]
        have |= new
    col[~have] = 1.0
    # a softened copy (two box passes of SOFT pixels): what the sides take, where the drawing's own lines would stretch
    soft = col.copy()
    for _ in range(2):
        for axis in (0, 1):
            c = np.cumsum(np.pad(soft, [(SOFT + 1, SOFT) if a == axis else (0, 0) for a in (0, 1)], mode="edge"), axis=axis)
            hi = c.take(range(2 * SOFT + 1, c.shape[axis]), axis=axis)
            lo = c.take(range(0, c.shape[axis] - 2 * SOFT - 1), axis=axis)
            soft = (hi - lo) / (2 * SOFT + 1)
    # each arm's tip: the outermost figure column in the upper half, and the middle row of the figure there
    arms = {}
    upper = mask[: top + (bottom - top) // 2]
    for side, sl in (("img_left", slice(0, int(centre))), ("img_right", slice(int(centre), w))):
        cs = np.flatnonzero(upper[:, sl].any(0)) + sl.start
        tip = int(cs.min() if side == "img_left" else cs.max())
        k = 25 if side == "img_left" else -25                     # 25 px in from the tip: across the fist
        rr = np.flatnonzero(upper[:, tip + k])
        arms[side] = {"tip_col": tip, "row": float(0.5 * (rr.min() + rr.max())) if len(rr) else float("nan")}
    return {"grey": col * PAPER_K, "soft": soft * PAPER_K, "lum": lum, "mask": mask, "inner": inner, "top": top, "bottom": bottom,
            "centre": float(centre), "arms": arms, "size": (h, w)}


# ---------------------------------------------------------------- the light mesh

def build_light(src, opts, rec):
    obj, info = mg.import_model(src)
    rec["import"] = info
    rec["normalise"] = mg.normalise(obj, mg.STICK["height"])
    rec["full_detail_triangles"] = gm.triangles(obj)
    v = mg.verts(obj.data)
    rec["arms_before"] = {s: {k: a[k] for k in ("fingertip_reach", "fingertip_z", "wrist_reach", "hand_length")}
                          for s, a in (("right", mg.arm(v, -1)), ("left", mg.arm(v, +1)))}
    rec["arms"] = rec["arms_before"]
    if opts["wrist"] > 0:
        import model_cleanup as mc
        rec["arm_stretch"] = {name: mc.fit_arm(v, side, mg.arm(v, side), opts["wrist"], 0) for name, side in (("right", -1), ("left", 1))}
        obj.data.vertices.foreach_set("co", v.astype(np.float32).ravel())
        obj.data.update()
        v = mg.verts(obj.data)
        rec["arms"] = {s: {k: a[k] for k in ("fingertip_reach", "fingertip_z", "wrist_reach", "hand_length")}
                       for s, a in (("right", mg.arm(v, -1)), ("left", mg.arm(v, +1)))}
    # reduce first: the donor hands keep their own clean faces, and a 1.5M body is slow to cut
    gm.reduce(obj, opts["pre"] or opts["tris"] * 3)
    if opts["hands"] == "donor":
        hsw.skin_colour = lambda *a, **k: np.array([PAPER_K, PAPER_K, PAPER_K])   # no paint yet: paper
        his = float(np.mean([a["hand_length"] for a in rec["arms_before"].values()]))
        rec["hands"] = hsw.attach(obj, scale=opts["hand-length"] / his, seam_back=opts["seam-back"], fit=opts["fit"])
    hand_slot = None
    for i, slot in enumerate(obj.material_slots):
        if slot.material and slot.material.name.startswith(hsw.HAND_MATERIAL):
            hand_slot = i
    # the body down to its budget on its own, then the hands joined back as they are
    me = obj.data
    mi = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("material_index", mi)
    hand_face = (mi == hand_slot) if hand_slot is not None else np.zeros(len(mi), bool)
    hand_tris = int(sum(len(me.polygons[i].vertices) - 2 for i in np.flatnonzero(hand_face)))
    hands = None
    if hand_slot is not None:
        hands = obj.copy()
        hands.data = obj.data.copy()
        bpy.context.scene.collection.objects.link(hands)
        gm.keep_faces(hands, hand_face)
        gm.keep_faces(obj, ~hand_face)
    gm.reduce(obj, opts["tris"] - hand_tris)
    if hands is not None:
        gm.select_only(obj, hands, active=obj)
        bpy.ops.object.join()
    rec["triangles"] = gm.triangles(obj)
    rec["hand_triangles"] = hand_tris
    # one material for everything (the paint has the hands in it)
    me = obj.data
    mi = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("material_index", mi)
    rec["hand_faces_after"] = int((mi == hand_slot).sum()) if hand_slot is not None else 0
    hand_vertex = np.zeros(len(me.vertices), bool)
    if hand_slot is not None:
        for i in np.flatnonzero(mi == hand_slot):
            hand_vertex[list(me.polygons[i].vertices)] = True
    me.materials.clear()
    me.polygons.foreach_set("material_index", np.zeros(len(me.polygons), np.int32))
    for p in me.polygons:
        p.use_smooth = True
    obj.name = me.name = opts["name"] + "_game"
    return obj, info, hand_vertex


def chin_height(v):
    """The chin: the lowest point of the face's middle that sticks forward (the head's front, under the nose)."""
    H = v[:, 2].max()
    mid = v[(np.abs(v[:, 0]) < 0.02) & (v[:, 2] > H - 0.30) & (v[:, 2] < H - 0.12)]
    # the most forward point per 5 mm band; the chin is where the front drops back to the neck
    zs = np.arange(H - 0.30, H - 0.12, 0.005)
    front = np.array([mid[np.abs(mid[:, 2] - z) < 0.003, 1].min() if (np.abs(mid[:, 2] - z) < 0.003).any() else np.nan for z in zs])
    jump = np.nanargmax(np.diff(front)) if np.isfinite(front).sum() > 3 else 0
    return float(zs[jump + 1]) if jump else H - 0.23


# ---------------------------------------------------------------- the paint

def texel_points(obj, size):
    """Every texel the mesh covers: its 3D point and normal (rows from the bottom, as UV v)."""
    me = obj.data
    me.calc_loop_triangles()
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    co = mg.verts(me)
    nr = gm.vertex_normals(me)
    P = np.zeros((size, size, 3), np.float32)
    N = np.zeros((size, size, 3), np.float32)
    V = np.full((size, size), -1, np.int32)          # the nearest vertex (for the hands' mask)
    cover = np.zeros((size, size), bool)
    for tri in me.loop_triangles:
        p = uv[list(tri.loops)] * size - 0.5
        vi = list(tri.vertices)
        x0, y0 = np.maximum(np.floor(p.min(0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int), size - 1)
        if x1 < x0 or y1 < y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        d = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
        if abs(d) < 1e-12:
            continue
        a = ((p[1, 1] - p[2, 1]) * (X - p[2, 0]) + (p[2, 0] - p[1, 0]) * (Y - p[2, 1])) / d
        b = ((p[2, 1] - p[0, 1]) * (X - p[2, 0]) + (p[0, 0] - p[2, 0]) * (Y - p[2, 1])) / d
        c = 1 - a - b
        inside = (a >= -0.03) & (b >= -0.03) & (c >= -0.03)
        if not inside.any():
            continue
        ys, xs = Y[inside], X[inside]
        A, B, C = a[inside][:, None], b[inside][:, None], c[inside][:, None]
        P[ys, xs] = A * co[vi[0]] + B * co[vi[1]] + C * co[vi[2]]
        n = A * nr[vi[0]] + B * nr[vi[1]] + C * nr[vi[2]]
        N[ys, xs] = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        best = np.argmax(np.column_stack([A[:, 0], B[:, 0], C[:, 0]]), 1)
        V[ys, xs] = np.array(vi)[best]
        cover[ys, xs] = True
    return P, N, V, cover


def visible(bvh, pts, nrm, direction):
    """Whether each point sees out along `direction` (toward a camera far away) without hitting the mesh."""
    d = Vector(direction)
    out = np.zeros(len(pts), bool)
    for i in range(len(pts)):
        o = Vector(pts[i] + nrm[i] * 0.002 + np.asarray(direction) * 0.001)
        out[i] = bvh.ray_cast(o, d, 10.0)[0] is None
    return out


def arm_fit(model_arms, dr, k, centre, top, H, mirror):
    """Per model side: (shoulder x, stretch, lift) so the drawn fist lands on the model's hand."""
    fit = {}
    for side_name, side in (("right", -1), ("left", +1)):
        # the model's right (-X) is the image's left in the front view, its right in the back view
        img = ("img_left" if side < 0 else "img_right") if not mirror else ("img_right" if side < 0 else "img_left")
        a = dr["arms"][img]
        tip_m = abs(a["tip_col"] - centre) / k
        tip_z = H - (a["row"] - top) / k
        ma = model_arms[side_name]
        sh = mg.STICK["shoulder_x"]
        fit[side_name] = {"shoulder_x": sh, "stretch": (tip_m - sh) / max(ma["fingertip_reach"] - sh, 0.05),
                          "lift": tip_z - ma["fingertip_z"], "drawing_tip_m": round(tip_m, 3), "drawing_tip_z": round(tip_z, 3)}
    return fit


def to_drawing(P, dr, H, mirror, fit):
    """Model points -> drawing pixels (col, row) for one view."""
    k = (dr["bottom"] - dr["top"]) / H                  # pixels per metre
    x, z = P[:, 0].astype(np.float64), P[:, 2].astype(np.float64)
    if fit:
        for side_name, side in (("right", -1), ("left", +1)):
            f = fit[side_name]
            sel = side * x > f["shoulder_x"]
            out = side * x[sel] - f["shoulder_x"]
            w = smoothstep(out / 0.25)                   # the lift grows from the shoulder to the elbow
            x[sel] = side * (f["shoulder_x"] + out * f["stretch"])
            z[sel] = z[sel] + w * f["lift"]
    col = dr["centre"] + (-x if mirror else x) * k
    row = dr["top"] + (H - z) * k
    return col, row


def sample(img, col, row):
    h, w = img.shape
    c = np.clip(col, 0, w - 1.001)
    r = np.clip(row, 0, h - 1.001)
    c0, r0 = np.floor(c).astype(int), np.floor(r).astype(int)
    fc, fr = c - c0, r - r0
    return (img[r0, c0] * (1 - fc) * (1 - fr) + img[r0, c0 + 1] * fc * (1 - fr)
            + img[r0 + 1, c0] * (1 - fc) * fr + img[r0 + 1, c0 + 1] * fc * fr)


def paint(obj, prefix, size, hand_vertex, opts, rec, P_, model_arms):
    t0 = time.time()
    H = mg.STICK["height"]
    views = {"front": drawing(prefix + "_front.png", opts["edge"]), "back": drawing(prefix + "_back.png", opts["edge"])}
    rec["drawings"] = {n: {"top": d["top"], "bottom": d["bottom"], "centre": d["centre"], "arms": d["arms"], "size": d["size"]}
                       for n, d in views.items()}
    fits = {}
    for n, d in views.items():
        k = (d["bottom"] - d["top"]) / H
        fits[n] = arm_fit(model_arms, d, k, d["centre"], d["top"], H, n == "back") if opts["arms"] == "fit" else None
    rec["arm_fit"] = fits
    for n in views:
        mg.save_rgb(P_(f"paint_drawing_{n}.png"), np.repeat(views[n]["grey"][:, :, None], 3, -1))

    Pt, Nt, Vt, cover = texel_points(obj, size)
    idx = np.flatnonzero(cover.ravel())
    pts, nrm = Pt.reshape(-1, 3)[idx], Nt.reshape(-1, 3)[idx]
    rec["texels"] = int(len(idx))
    bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())
    seen_f = visible(bvh, pts, nrm, (0, -1, 0))
    seen_b = visible(bvh, pts, nrm, (0, 1, 0))
    rec["seconds_rays"] = round(time.time() - t0, 1)
    face_f = np.clip(-nrm[:, 1], 0, 1)
    face_b = np.clip(nrm[:, 1], 0, 1)
    wf = seen_f * (0.15 + face_f)
    wb = seen_b * (0.15 + face_b)
    none = (wf + wb) < 1e-6
    wf[none] = face_f[none] + 1e-3 * (nrm[none, 1] <= 0)
    wb[none] = face_b[none] + 1e-3 * (nrm[none, 1] > 0)
    # how far each texel has turned away from both drawings: 0 facing one squarely, 1 side-on or seen by neither
    side = 1 - smoothstep((np.maximum(face_f * seen_f, face_b * seen_b) - 0.12) / 0.40)
    grey = np.zeros(len(idx))
    for n, wgt in (("front", wf), ("back", wb)):
        d = views[n]
        col, row = to_drawing(pts, d, H, n == "back", fits[n])
        grey += wgt * (sample(d["grey"], col, row) * (1 - side) + sample(d["soft"], col, row) * side)
    grey /= wf + wb
    hands = hand_vertex[Vt.ravel()[idx]]
    grey[hands] = PAPER_K
    rec["texels_hands"] = int(hands.sum())
    rec["texels_seen"] = {"front": int(seen_f.sum()), "back": int(seen_b.sum()), "neither": int(none.sum())}

    img = np.full(size * size, PAPER_K, np.float32)
    img[idx] = grey
    img = img.reshape(size, size)
    # grow the paint 8 texels past each UV piece, so mipmaps don't pull in the background
    have = cover.copy()
    for _ in range(8):
        acc = np.zeros_like(img)
        n = np.zeros_like(img)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            hv = shift(have, dy, dx, False)
            acc += np.where(hv, shift(img, dy, dx, 0.0), 0.0)
            n += hv
        new = (~have) & (n > 0)
        img[new] = acc[new] / n[new]
        have |= new
    rec["seconds_paint"] = round(time.time() - t0, 1)
    return img


def save_texture(img, path, name):
    size = img.shape[0]
    im = bpy.data.images.new(name, size, size, alpha=False)
    rgba = np.ones((size, size, 4), np.float32)
    rgba[..., :3] = img[..., None]
    im.pixels.foreach_set(rgba.ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    im.filepath = path
    return im


def paint_material(name, img):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0
    return mat


# ---------------------------------------------------------------- main

def main():
    src, prefix, out_glb, checks, opts = parse()
    t0 = time.time()
    os.makedirs(checks, exist_ok=True)
    os.makedirs(os.path.dirname(out_glb), exist_ok=True)
    P_ = lambda n: os.path.join(checks, n)
    stem = os.path.splitext(out_glb)[0]
    rec = {"source": src, "concept": prefix, "opts": {k: v for k, v in opts.items()}, "seconds": {}}

    obj, info, hand_vertex = build_light(src, opts, rec)
    rec["seconds"]["light_mesh"] = round(time.time() - t0, 1)
    v = mg.verts(obj.data)
    chin = chin_height(v)
    rec["chin_z"] = round(chin, 3)
    head_vertex = v[:, 2] > chin - 0.01
    rec["uv"] = gm.uv_layout(obj, head_vertex, 1.6, 1.4, chin)
    rec["seconds"]["uv"] = round(time.time() - t0, 1)

    img = paint(obj, prefix, opts["tex"], hand_vertex, opts, rec, P_, rec["arms"])
    tex = save_texture(img, stem + "_tone.png", os.path.basename(stem) + "_tone")
    obj.data.materials.append(paint_material(opts["name"] + "_paint", tex))
    gm.outline_uv2(obj, np.ones(len(obj.data.vertices), np.float32))
    rec["seconds"]["paint"] = round(time.time() - t0, 1)

    gm.select_only(obj)
    bpy.ops.export_scene.gltf(filepath=out_glb, export_format="GLB", use_selection=True, export_image_format="AUTO")
    rec["glb_mb"] = round(os.path.getsize(out_glb) / 1e6, 2)
    rec["triangles"] = gm.triangles(obj)
    rec["vertices"] = len(obj.data.vertices)
    print("ENEMY", json.dumps({k: rec[k] for k in ("triangles", "vertices", "glb_mb", "chin_z", "uv", "texels_seen", "arm_fit")}))
    with open(P_("enemy_model.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1, default=str)
    if opts["quick"]:
        return
    back, info2 = mg.import_model(out_glb)
    mg.check(back, info2, os.path.basename(out_glb), checks,
             {"concept": prefix, "height": mg.STICK["height"], "budget": 10000, "part": "body"})
    rec["seconds"]["checks"] = round(time.time() - t0, 1)
    with open(P_("enemy_model.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1, default=str)


if __name__ == "__main__":
    main()
