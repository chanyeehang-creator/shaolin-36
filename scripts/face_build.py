"""Shaolin 36: give the game head Chan's drawn face, on the assembled (rigged) model.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/face_build.py -- <assembled.glb> <concept_prefix> <warp.json> <out.glb> <checks_dir>
        [--socket-iter 14] [--eye-iter 20] [--normal-iter 40] [--strip 512]

Runs after assemble.py (a Blender glTF round trip keeps every bone's rest exactly; checked 2026-12-08).
<warp.json> is face_fit.py's reshape, with the drawing-to-model mapping; <concept_prefix>_front.png and
_landmarks.json (front.features) are the head drawing and where its eyes, nose wings, mouth and face are.

1. The head piece takes the reshape.
2. Eye sockets, nose wings and lips are smoothed (a few passes of neighbour averaging, fading out at the
   edge of each area): the drawing's face is flat line art, and with the game's one hard light step,
   deep sockets and full lips drew dark blotches (the "too thick eye shadows" Chan rejected on head 1).
3. Face normals: over the face, the shading normals come from a much smoother copy of the head, so the
   light's one step crosses the face as one clean shape. They are the mesh's own normals elsewhere, and
   the original ones off the head. (Godot's outline shell is pushed out along the same normals, so it
   no longer pokes through the eye sockets either.)
   The outline over the middle of the face (eyes to mouth) drops to 30% of the head's width (UV2.x),
   and over the eyes to 10%: the drawing's lines draw the face there, and a full-width shell poked
   through the hollows (black slivers under the eyes, a chevron on the upper lip).
4. Texture: the old one is kept pixel for pixel in the top of a taller one (--strip more rows), and the
   face gets that strip to itself: its piece of the layout is projected from the front again (on the
   reshaped face), turned to lie along the strip, at about 2.5 times the old detail.
5. Paint, baked into the new texture: the face, the temples and the cheeks up to the ears go plain
   paper (the old eyes, brows, mouth and the stretched old paint go), the ears, the under-jaw, the neck
   and the back of the head keep theirs, and the drawing's own lines (brows, eyes, nose, mouth, inside
   lines_box) are projected on from the front in the game's three tones: black lines, grey irises.
6. Exports <out.glb> (one material, the new texture) and <out>_tone.png, reads the file back and
   renders it in the ink look: front, side, 3/4 both ways and a face close-up, into <checks_dir>.
"""
import json
import math
import os
import sys

import bmesh  # noqa: F401  (kept for interactive use)
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import face_fit as ff  # noqa: E402
import model_gates as mg  # noqa: E402

INK_BLACK, WASH_GREY, PAPER_WHITE = mg.INK_BLACK, mg.WASH_GREY, mg.PAPER_WHITE
R = 1200
OUTLINE_HEAD = 0.84     # the head's outline width (UV2.x), as assemble.py gives it
CORE_THIN = 0.7         # over the middle of the face the outline drops to 30% of that
EYE_THIN = 0.9          # and over the eyes to 10%
FACE_HALF_WIDTH = 0.068  # the face's own piece of the texture reaches this far out (past the brows' and eyes' ends)


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"socket-iter": "14", "eye-iter": "20", "normal-iter": "40", "strip": "512"}
    pos, i = [], 0
    while i < len(argv):
        if argv[i].startswith("--") and argv[i][2:] in opts:
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(argv[i])
            i += 1
    if len(pos) != 5:
        raise SystemExit(__doc__)
    return [os.path.abspath(p) for p in pos], {k: int(v) for k, v in opts.items()}


# ---------------------------------------------------------------- mesh helpers

def groups(v):
    """Vertices at the same place (the glTF import splits them at seams) share a group."""
    _, gid = np.unique(np.round(v * 1e5).astype(np.int64), axis=0, return_inverse=True)
    return gid.ravel()


def group_edges(me, gid, keep):
    e = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    e = e[keep[e[:, 0]] & keep[e[:, 1]]]
    g = np.sort(gid[e], axis=1)
    g = g[g[:, 0] != g[:, 1]]
    return np.unique(g, axis=0)


def smooth(gpos, gedges, w, iters, lam=0.5):
    p = gpos.copy()
    n = len(p)
    deg = np.bincount(gedges.ravel(), minlength=n).astype(float)
    deg[deg == 0] = 1
    for _ in range(iters):
        acc = np.zeros_like(p)
        np.add.at(acc, gedges[:, 0], p[gedges[:, 1]])
        np.add.at(acc, gedges[:, 1], p[gedges[:, 0]])
        p += lam * w[:, None] * (acc / deg[:, None] - p)
    return p


def tri_groups(me, gid):
    me.calc_loop_triangles()
    t = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", t)
    return gid[t.reshape(-1, 3)]


def group_normals(gpos, tris):
    a, b, c = gpos[tris[:, 0]], gpos[tris[:, 1]], gpos[tris[:, 2]]
    fn = np.cross(b - a, c - a)
    n = np.zeros_like(gpos)
    for k in range(3):
        np.add.at(n, tris[:, k], fn)
    ln = np.linalg.norm(n, axis=1)
    ln[ln == 0] = 1
    return n / ln[:, None]


def ellipse_w(xz, cx, cz, rx, rz, full=0.55):
    """1 inside `full` of the ellipse, easing to 0 at its edge."""
    d = np.sqrt(((xz[:, 0] - cx) / rx) ** 2 + ((xz[:, 1] - cz) / rz) ** 2)
    t = np.clip((1 - d) / (1 - full), 0, 1)
    return t * t * (3 - 2 * t)


def poly_loops(me):
    starts = np.empty(len(me.polygons), np.int32)
    totals = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    me.polygons.foreach_get("loop_total", totals)
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    loop_poly = np.repeat(np.arange(len(me.polygons)), totals)
    return starts, totals, lv, loop_poly


def uv_islands(me, gid, uv):
    """Polygons joined when they share an edge whose two ends have the same UVs on both sides."""
    starts, totals, lv, loop_poly = poly_loops(me)
    parent = np.arange(len(me.polygons))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    seen = {}
    uvr = [tuple(x) for x in np.round(uv, 5).tolist()]
    gl = gid[lv].tolist()
    for p in range(len(me.polygons)):
        s, n = int(starts[p]), int(totals[p])
        for k in range(n):
            la, lb = s + k, s + (k + 1) % n
            ga, gb = gl[la], gl[lb]
            ua, ub = uvr[la], uvr[lb]
            key = (ga, gb, ua, ub) if ga < gb else (gb, ga, ub, ua)
            q = seen.setdefault(key, p)
            if q != p:
                ra, rb = find(p), find(q)
                if ra != rb:
                    parent[ra] = rb
    return np.array([find(p) for p in range(len(me.polygons))])


# ---------------------------------------------------------------- the drawing's lines

def drawing_lines(prefix, box):
    """Black lines and grey areas of the drawing inside its face (the outline left out), as two masks."""
    px = mg.load_png(prefix + "_front.png")
    L = px[..., :3].mean(-1)
    line = L < 0.55
    # the figure: everything not reached from the border through paper
    bg = np.zeros_like(line)
    bg[0, :], bg[-1, :], bg[:, 0], bg[:, -1] = ~line[0, :], ~line[-1, :], ~line[:, 0], ~line[:, -1]
    free = ~line
    while True:
        d = bg.copy()
        d[1:] |= bg[:-1]
        d[:-1] |= bg[1:]
        d[:, 1:] |= bg[:, :-1]
        d[:, :-1] |= bg[:, 1:]
        d &= free
        if np.array_equal(d, bg):
            break
        bg = d
    inside = ~bg
    for _ in range(12):                      # off the outline
        e = inside.copy()
        e[1:] &= inside[:-1]
        e[:-1] &= inside[1:]
        e[:, 1:] &= inside[:, :-1]
        e[:, :-1] &= inside[:, 1:]
        inside = e
    l_, t_, r_, b_ = box
    keep = np.zeros_like(inside)
    keep[t_:b_, l_:r_] = True
    keep &= inside
    black = np.clip((0.62 - L) / 0.30, 0, 1) * keep          # ink coverage, keeping the drawing's soft edges
    near = black > 0.5
    for _ in range(2):
        n2 = near.copy()
        n2[1:] |= near[:-1]
        n2[:-1] |= near[1:]
        n2[:, 1:] |= near[:, :-1]
        n2[:, :-1] |= near[:, 1:]
        near = n2
    grey = (L >= 0.42) & (L < 0.78) & keep & ~near
    # drop specks of grey (anti-aliasing left over): keep grey with at least 6 grey neighbours in 5x5
    k = np.zeros(grey.shape, np.int32)
    gi = grey.astype(np.int32)
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            k += np.roll(np.roll(gi, dy, 0), dx, 1)
    grey &= k >= 7
    return black, grey


def lines_image(black, grey, name):
    h, w = black.shape
    rgba = np.zeros((h, w, 4), np.float32)
    rgba[..., 0] = black
    rgba[..., 1] = grey
    rgba[..., 3] = 1
    img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(rgba[::-1].ravel())
    return img


# ---------------------------------------------------------------- the bake material

def node(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items():
        setattr(n, k, v)
    return n


def math_op(nt, op, a, b=None, clamp=False):
    n = node(nt, "ShaderNodeMath", operation=op, use_clamp=clamp)
    for i, x in enumerate((a, b)):
        if x is None:
            continue
        if isinstance(x, (int, float)):
            n.inputs[i].default_value = x
        else:
            nt.links.new(x, n.inputs[i])
    return n.outputs[0]


def mix_rgb(nt, fac, a, b):
    n = node(nt, "ShaderNodeMix", data_type="RGBA")
    sock = lambda socks, ident: next(x for x in socks if x.identifier == ident)
    for ident, x in (("Factor_Float", fac), ("A_Color", a), ("B_Color", b)):
        if isinstance(x, (tuple, list)):
            sock(n.inputs, ident).default_value = x
        elif isinstance(x, float):
            sock(n.inputs, ident).default_value = x
        else:
            nt.links.new(x, sock(n.inputs, ident))
    return sock(n.outputs, "Result_Color")


def bake_material(name, old_img, target, lines, mp, face_paint):
    """Emission = the old texture (three tones, at the old UVs), paper where `clean` says, and on the
    face the drawing's lines projected from the front. The target image node (new UVs) is active."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial")
    emit = node(nt, "ShaderNodeEmission")
    nt.links.new(emit.outputs[0], out.inputs[0])
    uv_old = node(nt, "ShaderNodeUVMap", uv_map="UVMap")
    tex = node(nt, "ShaderNodeTexImage", image=old_img, interpolation="Closest")
    nt.links.new(uv_old.outputs[0], tex.inputs[0])
    colour = tex.outputs[0]
    if face_paint:
        clean = node(nt, "ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name="face_clean").outputs["Fac"]
        p = (PAPER_WHITE, PAPER_WHITE, PAPER_WHITE, 1)
        colour = mix_rgb(nt, clean, colour, p)
        geo = node(nt, "ShaderNodeNewGeometry")
        sep = node(nt, "ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Position"], sep.inputs[0])
        f = mp["front"]
        # drawing pixel: col = x * pf + centre, row = crown_row + (crown_z - z) * pf; image u = col / R, v = 1 - row / R
        u = math_op(nt, "MULTIPLY", sep.outputs[0], f["px_per_m"] / R)
        u = math_op(nt, "ADD", u, f["centre_col"] / R)
        v = math_op(nt, "MULTIPLY", sep.outputs[2], f["px_per_m"] / R)
        v = math_op(nt, "ADD", v, 1 - (f["crown_row"] + f["crown_z"] * f["px_per_m"]) / R)
        comb = node(nt, "ShaderNodeCombineXYZ")
        nt.links.new(u, comb.inputs[0])
        nt.links.new(v, comb.inputs[1])
        ltex = node(nt, "ShaderNodeTexImage", image=lines, interpolation="Linear", extension="CLIP")
        nt.links.new(comb.outputs[0], ltex.inputs[0])
        lsep = node(nt, "ShaderNodeSeparateColor")
        nt.links.new(ltex.outputs[0], lsep.inputs[0])
        # only on the front of the face: facing the drawing (normal towards -Y) and in front of the ears
        nsep = node(nt, "ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Normal"], nsep.inputs[0])
        facing = math_op(nt, "MULTIPLY", nsep.outputs[1], -5.0)
        facing = math_op(nt, "SUBTRACT", facing, 0.25, clamp=True)
        front = math_op(nt, "LESS_THAN", sep.outputs[1], -0.02)
        w = math_op(nt, "MULTIPLY", facing, front)
        grey = node(nt, "ShaderNodeMapRange", clamp=True)
        nt.links.new(lsep.outputs[1], grey.inputs["Value"])
        grey.inputs["From Min"].default_value, grey.inputs["From Max"].default_value = 0.35, 0.65
        grey = grey.outputs["Result"]
        black = lsep.outputs[0]
        g = (WASH_GREY, WASH_GREY, WASH_GREY, 1)
        k = (INK_BLACK, INK_BLACK, INK_BLACK, 1)
        colour = mix_rgb(nt, math_op(nt, "MULTIPLY", grey, w), colour, g)
        colour = mix_rgb(nt, math_op(nt, "MULTIPLY", black, w), colour, k)
    nt.links.new(colour, emit.inputs[0])
    uv_new = node(nt, "ShaderNodeUVMap", uv_map="UVnew")
    tgt = node(nt, "ShaderNodeTexImage", image=target)
    nt.links.new(uv_new.outputs[0], tgt.inputs[0])
    nt.nodes.active = tgt
    return mat


def game_material(img):
    mat = bpy.data.materials.new("zhizhu_game")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs[0], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0
    return mat


# ---------------------------------------------------------------- main

def main():
    (src, prefix, warp_path, out, checks), o = parse()
    os.makedirs(checks, exist_ok=True)
    warp = json.load(open(warp_path, encoding="utf-8"))
    mp = warp["mapping"]
    f = mp["front"]
    lm = json.load(open(prefix + "_landmarks.json", encoding="utf-8"))
    feat = lm["front"]["features"]
    rec = {"source": os.path.basename(src), "warp": os.path.basename(warp_path)}

    game, meshes = ff.load(src)
    strips = next((m for m in meshes if m.name.startswith("zhizhu_strips")), None)
    for ob in meshes:
        assert np.allclose(np.array(ob.matrix_world), np.eye(4), atol=1e-6), ob.name
    me = game.data
    v0 = mg.verts(me)
    head = ff.head_mask(me)
    n_loops = len(me.loops)
    lv0 = np.empty(n_loops, np.int32)
    me.loops.foreach_get("vertex_index", lv0)
    old_normals = np.empty(n_loops * 3, np.float32)
    me.corner_normals.foreach_get("vector", old_normals)
    old_normals = old_normals.reshape(-1, 3)

    # 1. the reshape
    v = v0.copy()
    v[head] = ff.apply_warp(v0[head], warp)

    # 2. sockets, nose wings, lips
    gid = groups(v)
    ng = gid.max() + 1
    gpos = np.zeros((ng, 3))
    gpos[gid] = v
    ghead = np.zeros(ng, bool)
    ghead[gid[head]] = True
    gedges = group_edges(me, gid, head)
    px_to = lambda c, r: ((c - f["centre_col"]) / f["px_per_m"], f["crown_z"] - (r - f["crown_row"]) / f["px_per_m"])
    xz = gpos[:, [0, 2]]
    front = (gpos[:, 1] < -0.02) & ghead

    def feature_w(key, mirror=False, full=0.4):
        c, r, rx, ry = feat[key]
        cx, cz = px_to(c, r)
        s = f["px_per_m"]
        w = ellipse_w(xz, cx, cz, rx / s, ry / s, full)
        if mirror:
            w = np.maximum(w, ellipse_w(xz, -cx, cz, rx / s, ry / s, full))
        return w

    # the nose wings only: its middle (the profile Chan approved) stays as it is
    t = np.clip((np.abs(xz[:, 0]) - 0.006) / 0.006, 0, 1)
    w_soc = np.maximum.reduce([feature_w("eye_r", True), 0.8 * feature_w("mouth"), 0.6 * feature_w("nose") * t * t * (3 - 2 * t)]) * front
    before = gpos.copy()
    gpos = smooth(gpos, gedges, w_soc, o["socket-iter"])
    # the eyes get more: a fold under the lower lid let the outline shell show through as a black tick
    w_eye = feature_w("eye_r", True) * front
    gpos = smooth(gpos, gedges, w_eye, o["eye-iter"])
    # then a light pass over the whole face, so the edges of those areas leave no crease
    gpos = smooth(gpos, gedges, 0.6 * feature_w("face", full=0.6) * front, 6)
    rec["smoothed_mm_max"] = round(float(np.linalg.norm(gpos - before, axis=1).max() * 1000), 2)
    v = gpos[gid]
    loc = v.astype(np.float32)
    me.vertices.foreach_set("co", loc.ravel())
    me.update()

    # 3. face normals from a smoother copy
    tris = tri_groups(me, gid)
    keep_t = ghead[tris].all(1)
    w_face = feature_w("face", full=0.6) * front
    proxy = smooth(gpos, gedges, w_face, o["normal-iter"])
    n_geo = group_normals(gpos, tris[keep_t])
    n_prx = group_normals(proxy, tris[keep_t])
    nmix = n_geo + (n_prx - n_geo) * w_face[:, None]
    nmix /= np.maximum(np.linalg.norm(nmix, axis=1), 1e-9)[:, None]
    starts, totals, lv, loop_poly = poly_loops(me)
    new_normals = old_normals.copy()
    hl = head[lv]
    new_normals[hl] = nmix[gid[lv[hl]]]
    me.normals_split_custom_set([tuple(x) for x in new_normals])
    me.update()
    rec["face_normal_vertices"] = int((w_face[gid[head]] > 0.01).sum())

    # the outline over the middle of the face: thin (the drawing's own lines draw it), full at its edges
    w_core = feature_w("face_core", full=0.45) * front
    thin = np.minimum(1 - CORE_THIN * w_core, 1 - EYE_THIN * w_eye)
    width = np.where(head, OUTLINE_HEAD * thin[gid], 1.0).astype(np.float32)
    lay = me.uv_layers[1]
    w2 = np.empty(n_loops * 2, np.float32)
    lay.data.foreach_get("uv", w2)
    w2[0::2] = width[lv0]
    lay.data.foreach_set("uv", w2)
    rec["outline_face_core_min"] = round(float(width[head].min()), 3)

    # 4. UVs: the old layout squeezed into the top, the face re-projected into the bottom strip
    old_img = None
    for m in me.materials:
        for n in (m.node_tree.nodes if m and m.node_tree else []):
            if n.type == "TEX_IMAGE" and n.image:
                old_img = n.image
    W, H0 = old_img.size
    H = H0 + o["strip"]
    k_top = H0 / H
    for ob in meshes:
        lay = ob.data.uv_layers["UVMap"]
        uv = np.empty(len(ob.data.loops) * 2, np.float32)
        lay.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        new = ob.data.uv_layers.new(name="UVnew")
        nu = uv.copy()
        nu[:, 1] = 1 - k_top + k_top * uv[:, 1]
        if ob is game:
            isl = uv_islands(me, gid, uv)
            nose = np.argmin(np.where(head, v[:, 1], 9))
            nose_poly = loop_poly[np.flatnonzero(lv == nose)[0]]
            face_isl = isl == isl[nose_poly]
            pc = np.empty(len(me.polygons) * 3, np.float32)
            pn = np.empty(len(me.polygons) * 3, np.float32)
            me.polygons.foreach_get("center", pc)
            me.polygons.foreach_get("normal", pn)
            pc, pn = pc.reshape(-1, 3), pn.reshape(-1, 3)
            p_head = np.bincount(loop_poly, weights=head[lv].astype(float)) / totals > 0.99
            wide = p_head & (pn[:, 1] < -0.12) & (np.abs(pc[:, 0]) < FACE_HALF_WIDTH) &                 (pc[:, 2] > mp["menton_z"] - 0.003) & (pc[:, 2] < mp["front"]["crown_z"] - 0.012)
            rec["face_piece_added"] = int((wide & ~face_isl).sum())
            face_isl = face_isl | wide
            fl = face_isl[loop_poly]
            p = v[lv[fl]]
            x0, x1 = p[:, 0].min(), p[:, 0].max()
            z0, z1 = p[:, 2].min(), p[:, 2].max()
            margin = 10
            s = min((W - 2 * margin) / (z1 - z0), (o["strip"] - 2 * margin) / (x1 - x0))      # pixels per metre
            # along the strip: height (u, crown side at u = 0); across it: x (v)
            nu[fl, 0] = (margin + (z1 - p[:, 2]) * s) / W
            nu[fl, 1] = (margin + (p[:, 0] - x0) * s) / H
            # the old piece's detail: texels per metre from its UV area against its front-on area
            tri_a = lambda q: 0.5 * np.abs((q[1:-1, 0] - q[0, 0]) * (q[2:, 1] - q[0, 1]) - (q[2:, 0] - q[0, 0]) * (q[1:-1, 1] - q[0, 1])).sum()
            a_uv = a_3d = 0.0
            for pi in np.flatnonzero(face_isl):
                ls = np.arange(starts[pi], starts[pi] + totals[pi])
                a_uv += tri_a(uv[ls] * [W, H0])
                a_3d += tri_a(v[lv[ls]][:, [0, 2]])
            rec["face_piece"] = {"polygons": int(face_isl.sum()), "x_range": [round(float(x0), 4), round(float(x1), 4)],
                                 "z_range": [round(float(z0), 4), round(float(z1), 4)], "px_per_m": round(float(s), 1),
                                 "old_px_per_m": round(math.sqrt(a_uv / a_3d), 1)}
        new.data.foreach_set("uv", nu.ravel())

    # 5. paint: where the face goes plain paper (a point attribute the bake material reads)
    side = mp["side"]
    to_side = lambda c, r: (side["neck_y"] + (c - side["neck_col"]) / side["px_per_m"],
                            side["crown_z"] - (r - side["crown_row"]) / side["px_per_m"])
    jaw = np.array([to_side(c, r) for c, r in lm["left"]["jaw"]])          # (y, z): chin ... corner ... lobe
    el, et, er, eb = lm["left"]["ear"]
    (ey0, ez0), (ey1, ez1) = to_side(el, eb), to_side(er, et)
    y, z, ax = v[:, 1], v[:, 2], np.abs(v[:, 0])
    z_jaw = np.interp(y, jaw[:, 0], jaw[:, 1], left=jaw[0, 1], right=9.0)
    face_part = (y < jaw[-1, 0]) & (z > z_jaw + 0.003)
    upper = (y < ey1) & (z > ez0)
    by0, bz0, by1, bz1 = warp["ear_box"]
    ear = (np.abs(v0[:, 0]) > 0.058) & (v0[:, 1] > by0 - 0.003) & (v0[:, 1] < by1 + 0.003) &         (v0[:, 2] > bz0 - 0.003) & (v0[:, 2] < bz1 + 0.003)
    on_face = np.zeros(len(v), bool)
    on_face[lv[face_isl[loop_poly]]] = True        # every point of the face's own piece
    clean = (head & ((face_part | upper) & ~ear | on_face)).astype(np.float32)
    att = me.attributes.new("face_clean", "FLOAT", "POINT")
    att.data.foreach_set("value", clean)
    rec["clean_vertices"] = int(clean.sum())
    black, grey = drawing_lines(prefix, feat["lines_box"])
    lines = lines_image(black, grey, "face_lines")
    rec["drawing_lines_px"] = {"black": int((black > 0.5).sum()), "grey": int(grey.sum())}

    name = os.path.splitext(os.path.basename(out))[0] + "_tone"
    target = bpy.data.images.new(name, W, H, alpha=False)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 1
    for ob in meshes:
        ob.data.uv_layers.active = ob.data.uv_layers["UVnew"]
        mat = bake_material(f"bake_{ob.name}", old_img, target, lines, mp, ob is game)
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in meshes:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = game
    bpy.ops.object.bake(type="EMIT", margin=8, use_clear=True)
    tone_path = os.path.splitext(out)[0] + "_tone.png"
    target.filepath_raw = tone_path
    target.file_format = "PNG"
    target.save()

    # UVnew becomes the texture's UVs (first channel); the outline width stays second
    for ob in meshes:
        d = ob.data
        nu = np.empty(len(d.loops) * 2, np.float32)
        d.uv_layers["UVnew"].data.foreach_get("uv", nu)
        d.uv_layers["UVMap"].data.foreach_set("uv", nu)
        d.uv_layers.remove(d.uv_layers["UVnew"])
        d.uv_layers.active = d.uv_layers["UVMap"]
        d.uv_layers["UVMap"].active_render = True
        if "face_clean" in d.attributes:
            d.attributes.remove(d.attributes["face_clean"])
    img = bpy.data.images.load(tone_path)
    img.name = name
    mat = game_material(img)
    for ob in meshes:
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    arm = next(ob for ob in bpy.data.objects if ob.type == "ARMATURE")
    bpy.ops.object.select_all(action="DESELECT")
    for ob in [arm] + meshes:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_animations=False,
                              export_skins=True, export_image_format="AUTO")
    rec["glb_mb"] = round(os.path.getsize(out) / 1e6, 2)
    rec["texture"] = [W, H]
    rec["triangles"] = sum(len(p.vertices) - 2 for ob in meshes for p in ob.data.polygons)

    # 6. read back and render
    game, meshes = ff.load(out)
    head = ff.head_mask(game.data)
    looks = ff.setup_looks(game, meshes, head, shadows=False, hull="game")
    looks.pop("plain")
    crown, Hh = mp["front"]["crown_z"], mp["head_height"]
    zc_f = crown - (R / 2 - f["crown_row"]) / f["px_per_m"]
    zc_s = crown - (R / 2 - side["crown_row"]) / side["px_per_m"]
    cams = {"front": dict(loc=((R / 2 - f["centre_col"]) / f["px_per_m"], -10, zc_f), rot=(90, 0, 0), ortho=R / f["px_per_m"]),
            "side": dict(loc=(10, side["neck_y"] + (R / 2 - side["neck_col"]) / side["px_per_m"], zc_s), rot=(90, 0, 90),
                         ortho=R / side["px_per_m"])}
    zc = crown - 0.55 * Hh
    for nm, ang in (("34", 35), ("34r", -35)):
        t = math.radians(ang)
        cams[nm] = dict(loc=(-math.sin(t) * 2.2, -math.cos(t) * 2.2, zc + 0.04), target=(0, 0.0, zc), ortho=0.36)
    zf = crown - 0.6 * Hh
    cams["face"] = dict(loc=(0, -10, zf), rot=(90, 0, 0), ortho=0.17)
    t = math.radians(30)
    cams["face34"] = dict(loc=(-math.sin(t) * 2.2, -math.cos(t) * 2.2, zf + 0.02), target=(0, -0.03, zf), ortho=0.19)
    ff.shoot_all("face", looks, meshes, cams, checks)
    with open(os.path.join(checks, "face_build.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    print("FACEBUILD", json.dumps(rec))


if __name__ == "__main__":
    main()
