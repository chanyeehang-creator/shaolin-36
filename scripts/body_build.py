"""Shaolin 36: polish 智诛's body after the face: the concept's scars, the back's 八卦 tattoo, the shaved scalp's faint tone,
the generator's chest ridge flattened, and the ragged lower cloth of the back concept, with its own swinging bones.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/body_build.py -- <face.glb> <concept_dir> <out.glb> <checks_dir>
        [--marks <marks.json>]

Runs on face_build.py's output (a Blender glTF round trip keeps the bones' rests; the skirt's new bones are added beside
them). <marks.json> (default <concept_dir>/20261208_zhizhu_body_marks.json) says where everything goes:

1. Ridge: the 3D generator made the long chest scar a raised band, which the ink outline drew like a strap or a belt
   (Chan: "looks a bit like a lump, or even a 腰包 belt"). The skin within 'ridge.smooth' of the scar's line is filled in:
   each point takes the depth and normal of a smooth surface fitted to the chest round the band. The ridge's old flank
   faces can end up facing backwards, so the outline shell is tucked just inside the chest along it (width -0.3) (else its shell shows as a black band),
   and the skin is painted paper within 'ridge.clean' before the scar is drawn.
2. Marks: each scar (and the tattoo) is cut from its concept picture (the dark strokes inside its ellipse that reach the
   ellipse's middle half; the tattoo whole, in its own grey) and put on the model by its anchor and scale, or stretched
   between two points (the long scar, laid where the ridge was). They are drawn into two pictures of the body seen
   straight on, front and back, and projected onto the skin facing that way.
3. Scalp: above the hairline (a height for each angle round the head) the skin is darkened to 'scalp.tone' of itself,
   fading in over 'scalp.fade', as a shaved head's stubble; the ears keep theirs.
4. Skirt: 'skirt.panels' torn panels round his back and sides, hanging from under the sash, their hem traced from the back
   concept's own ragged hem, and the concept's cloth wrapped round them (into the free part of the texture's face strip).
   Each panel has two faces (outside and in) and hangs from its own chain of three bones (Strip3_1... after the sash
   tails' Strip0-2), so Godot's spring bones swing them like the tails.
The texture is re-baked in place (same layout, the old texels copied exactly), exported with the model to <out.glb> and
<out>_tone.png, read back and rendered in the game look into <checks_dir>.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import face_build as fb  # noqa: E402
import face_fit as ff  # noqa: E402
import model_gates as mg  # noqa: E402

PAPER, INK = mg.PAPER_WHITE, mg.INK_BLACK
CANVAS = {"x": (-0.85, 0.85), "z": (0.95, 1.62), "res": 1500}   # the front and back pictures, metres and pixels per metre


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"marks": None}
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
    face, concepts, out, checks = (os.path.abspath(p) for p in pos)
    marks = os.path.abspath(opts["marks"]) if opts["marks"] else os.path.join(concepts, "20261208_zhizhu_body_marks.json")
    return face, concepts, out, checks, marks


def linear(c):
    c = np.asarray(c, np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def smoothstep(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- marks from the concepts

def polyline_distance(px, py, pts):
    """Distance from points (px, py) to a polyline."""
    d = np.full(np.shape(px), np.inf)
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        vx, vy = bx - ax, by - ay
        t = np.clip(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy), 0, 1)
        d = np.minimum(d, np.hypot(px - ax - t * vx, py - ay - t * vy))
    return d


def components_touching(on, core):
    """The parts of mask `on` (4-connected) that reach `core`."""
    keep = np.zeros_like(on)
    stack = list(zip(*np.nonzero(on & core)))
    h, w = on.shape
    while stack:
        r, c = stack.pop()
        if keep[r, c] or not on[r, c]:
            continue
        keep[r, c] = True
        for dr, dc in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            rr, cc = r + dr, c + dc
            if 0 <= rr < h and 0 <= cc < w and on[rr, cc] and not keep[rr, cc]:
                stack.append((rr, cc))
    return keep


def cut_mark(px, mark):
    """A mark cut from a concept picture: (box origin col, row; coverage; colour (linear grey) per pixel)."""
    L = px[..., :3].mean(-1)
    if "ellipse" in mark:
        cx, cy, rx, ry = mark["ellipse"]
        c0, r0, c1, r1 = int(cx - rx), int(cy - ry), int(cx + rx) + 1, int(cy + ry) + 1
        cc, rr = np.meshgrid(np.arange(c0, c1), np.arange(r0, r1))
        d = np.hypot((cc - cx) / rx, (rr - cy) / ry)
        inside, core = d <= 1, d <= 0.5
    else:
        pts = np.array(mark["band"], float)
        hw = mark["half_width"]
        c0, r0 = (pts.min(0) - hw).astype(int)
        c1, r1 = (pts.max(0) + hw + 1).astype(int)
        cc, rr = np.meshgrid(np.arange(c0, c1), np.arange(r0, r1))
        d = polyline_distance(cc, rr, pts)
        inside, core = d <= hw, d <= hw * 0.45
    lum = L[r0:r1, c0:c1]
    if mark.get("keep_tone"):
        cov = np.clip((0.9 - lum) / 0.25, 0, 1) * inside
        colour = linear(lum)
    else:
        cov = np.clip((0.72 - lum) / 0.40, 0, 1) * inside
        colour = np.full(lum.shape, INK)
    if not mark.get("whole"):
        cov = cov * components_touching(cov > 0.12, core & inside)
    return c0, r0, cov, colour


def similarity(mark, side):
    """Concept pixel -> model (x, z), as (s, rotation, P0 in concept plane, Q0): plane (u, w) = (c, -r) front, (-c, -r) back."""
    flip = 1 if side == "front" else -1
    plane = lambda c, r: np.array([flip * c, -r], float)
    if "two_point" in mark:
        (pa, pb), (qa, qb) = mark["two_point"]["concept"], mark["two_point"]["model"]
        P0, P1 = plane(*pa), plane(*pb)
        Q0, Q1 = np.array(qa, float), np.array(qb, float)
        dp, dq = P1 - P0, Q1 - Q0
        s = np.linalg.norm(dq) / np.linalg.norm(dp)
        rot = math.atan2(dq[1], dq[0]) - math.atan2(dp[1], dp[0])
        return s, rot, P0, Q0, flip
    return mark["scale"], 0.0, plane(*mark["anchor"]), np.array(mark["model"], float), flip


def to_model(c, r, sim):
    s, rot, P0, Q0, flip = sim
    u = np.stack([flip * np.asarray(c, float), -np.asarray(r, float)], -1) - P0
    R = np.array([[math.cos(rot), -math.sin(rot)], [math.sin(rot), math.cos(rot)]])
    return u @ R.T * s + Q0


def canvas_grid():
    (x0, x1), (z0, z1), res = CANVAS["x"], CANVAS["z"], CANVAS["res"]
    W, H = int((x1 - x0) * res), int((z1 - z0) * res)
    xs = x0 + (np.arange(W) + 0.5) / res
    zs = z1 - (np.arange(H) + 0.5) / res
    return W, H, xs, zs


def paint_mark(rgb, alpha, mark, c0, r0, cov, colour, sim):
    """Composites a mark into a canvas (rows top = high z) through the inverse of its similarity."""
    W, H, xs, zs = canvas_grid()
    h, w = cov.shape
    corners = to_model([c0, c0 + w, c0, c0 + w], [r0, r0, r0 + h, r0 + h], sim)
    xmin, zmin = corners.min(0) - 0.01
    xmax, zmax = corners.max(0) + 0.01
    j0, j1 = np.searchsorted(xs, xmin), np.searchsorted(xs, xmax)
    i0, i1 = np.searchsorted(-zs, -zmax), np.searchsorted(-zs, -zmin)
    if j1 <= j0 or i1 <= i0:
        return
    X, Z = np.meshgrid(xs[j0:j1], zs[i0:i1])
    s, rot, P0, Q0, flip = sim
    R = np.array([[math.cos(rot), math.sin(rot)], [-math.sin(rot), math.cos(rot)]])     # the inverse turn
    q = (np.stack([X, Z], -1) - Q0) / s @ R.T + P0
    c, r = flip * q[..., 0] - c0, -q[..., 1] - r0
    ci, ri = np.floor(c).astype(int), np.floor(r).astype(int)
    fc, fr = c - ci, r - ri
    ok = (ci >= 0) & (ci < w - 1) & (ri >= 0) & (ri < h - 1)
    ci, ri = np.clip(ci, 0, w - 2), np.clip(ri, 0, h - 2)

    def bil(a):
        return ((a[ri, ci] * (1 - fc) + a[ri, ci + 1] * fc) * (1 - fr) + (a[ri + 1, ci] * (1 - fc) + a[ri + 1, ci + 1] * fc) * fr) * ok

    a = bil(cov)
    col = bil(colour * (cov > 0)) / np.maximum(bil((cov > 0).astype(float)), 1e-6)
    sub_rgb, sub_a = rgb[i0:i1, j0:j1], alpha[i0:i1, j0:j1]
    sub_rgb[:] = sub_rgb * (1 - a) + col * a
    sub_a[:] = 1 - (1 - sub_a) * (1 - a)


def canvas_image(name, rgb, alpha):
    H, W = rgb.shape
    px = np.ones((H, W, 4), np.float32)
    px[..., 0] = px[..., 1] = px[..., 2] = rgb
    px[..., 3] = alpha
    img = bpy.data.images.new(name, W, H, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(px[::-1].ravel())
    return img


def fill_ridge(gpos, dist, front, radius):
    """Fills the ridge in: each point within `radius` of the scar's line takes the depth of a smooth surface fitted (weighted,
    quadratic) to the chest round it, outside the band, and that surface's normal; fully within half the radius, easing
    out to the band's edge. Only the depth moves, so nothing slides; a raised tube collapses flat onto the chest."""
    band = front & (dist < radius)
    ring = front & (dist >= radius) & (dist < radius + 0.04)
    P = gpos[ring]
    out = gpos.copy()
    n_fit = np.zeros_like(gpos)
    w = np.zeros(len(gpos))
    for g in np.flatnonzero(band):
        x, z = gpos[g, 0], gpos[g, 2]
        dx, dz = P[:, 0] - x, P[:, 2] - z
        d2 = dx * dx + dz * dz
        near = d2 < 0.06 ** 2
        if near.sum() < 8:
            continue
        sw = np.sqrt(np.exp(-d2[near] / (2 * 0.025 ** 2)))
        A = np.column_stack([np.ones(near.sum()), dx[near], dz[near], dx[near] ** 2, dx[near] * dz[near], dz[near] ** 2])
        coef = np.linalg.lstsq(A * sw[:, None], P[near, 1] * sw, rcond=None)[0]
        t = float(smoothstep((radius - dist[g]) / (0.5 * radius)))
        out[g, 1] = gpos[g, 1] * (1 - t) + coef[0] * t
        n = np.array([coef[1], -1.0, coef[2]])
        n_fit[g] = n / np.linalg.norm(n)
        w[g] = t
    return w, out, n_fit


# ---------------------------------------------------------------- the skirt

def hem_profile(px, cols, top_row):
    """The back concept's ragged hem: for each concept column, the lowest row of cloth (grey or black, densely) below the
    sash. Over the legs (where the calves and wraps would read as cloth) it is joined straight across from either side."""
    L = px[..., :3].mean(-1)
    cloth = (L < 0.86).astype(np.float32)
    k = 9
    pad = np.pad(cloth, k // 2, mode="edge")
    cs = pad.cumsum(0).cumsum(1)
    cs = np.pad(cs, ((1, 0), (1, 0)))
    dense = (cs[k:, k:] - cs[:-k, k:] - cs[k:, :-k] + cs[:-k, :-k]) / (k * k) > 0.55
    c0, c1 = cols
    hem = np.full(c1 - c0 + 1, np.nan)
    legs = [(880, 1040), (1225, 1385)]
    for c in range(c0, c1 + 1):
        if any(a <= c <= b for a, b in legs):
            continue
        rows = np.flatnonzero(dense[top_row:1860, c])
        if len(rows):
            hem[c - c0] = top_row + rows.max()
    idx = np.arange(len(hem))
    good = ~np.isnan(hem)
    hem = np.interp(idx, idx[good], hem[good])
    # a running median over 7 columns keeps the tears but drops single stray pixels
    padh = np.pad(hem, 3, mode="edge")
    return np.median(np.stack([padh[i:i + len(hem)] for i in range(7)]), 0)


def body_ring(v, z, band=0.012):
    s = v[np.abs(v[:, 2] - z) < band]
    return (0.5 * (s[:, 0].min() + s[:, 0].max()), 0.5 * (s[:, 1].min() + s[:, 1].max()),
            0.5 * (s[:, 0].max() - s[:, 0].min()), 0.5 * (s[:, 1].max() - s[:, 1].min()))


def build_skirt(v_body, sk, hem, uv_box, rng):
    """Vertices, faces, UVs, per-vertex (panel, height share) for the skirt; and each panel's chain points."""
    top = sk["top_z"]
    cx, cy, ax, by = body_ring(v_body, top)
    ax, by = ax - 0.006, by - 0.006
    knee = v_body[np.abs(v_body[:, 2] - 0.5) < 0.02]
    need_x = np.abs(knee[:, 0]).max() + 0.05
    fx = max(sk["flare"][0], need_x / ax)
    fy = sk["flare"][1]
    N, A = sk["panels"], math.radians(sk["angle"])
    c0, c1 = sk["concept_cols"]
    top_row, mpr = sk["concept_top_row"], sk["metres_per_row"]
    z_min = sk.get("hem_floor", 0.15)

    def ring(z, phi, out=0.0):
        t = np.clip((top - z) / (top - 0.5), 0, 1.4) ** 1.2
        rx, ry = ax * (1 + (fx - 1) * t) + out, by * (1 + (fy - 1) * t) + out
        return np.stack([cx + rx * np.sin(phi), cy + ry * np.cos(phi), z], -1)

    def hem_z(phi):
        c = c0 + (A - phi) / (2 * A) * (c1 - c0)
        r = np.interp(c, np.arange(c0, c1 + 1), hem)
        return np.maximum(top - (r - top_row) * mpr, z_min)

    def uv(phi, z):
        u0, v0, du, dv = uv_box
        return np.stack([u0 + (A - phi) / (2 * A) * du, v0 + (z - z_min) / (top - z_min) * dv], -1)

    verts, faces, uvs, panel_of, share = [], [], [], [], []
    chains = []
    R, C = sk["rows"], sk["cols"]
    for k in range(N):
        pc = A - (k + 0.5) * (2 * A / N)
        half = (A / N) * 1.25
        out = 0.004 * (k % 3) + 0.003
        cols = pc - half + np.arange(C + 1) * (2 * half / C)
        hz = hem_z(cols) + rng.uniform(-0.02, 0.02, C + 1)
        hz = np.maximum(hz, z_min)
        grid = np.zeros((R + 1, C + 1, 3))
        phis = np.zeros((R + 1, C + 1))
        for i in range(R + 1):
            f = i / R
            jit = np.zeros(C + 1)
            jit[0], jit[-1] = rng.uniform(-0.45, 0.45, 2) * (2 * half / C) * (f > 0.12)   # torn side edges
            ph = cols + jit
            z = top - (top - hz) * f
            grid[i] = ring(z, ph, out)
            phis[i] = ph
        base = len(verts)
        for i in range(R + 1):
            for j in range(C + 1):
                verts.append(grid[i, j])
                uvs.append(uv(phis[i, j], grid[i, j, 2]))
                panel_of.append(k)
                share.append(i / R)
        for i in range(R):
            for j in range(C):
                a = base + i * (C + 1) + j
                faces.append((a, a + 1, a + C + 2, a + C + 1))
        mid = C // 2
        chain_z = [top - 0.02] + [top - (top - hz[mid]) * f for f in (1 / 3, 2 / 3, 1.0)]
        chains.append([ring(z, pc, out + 0.01) for z in chain_z])
    verts = np.array(verts)
    # the inside: the same panels 1.5 mm in, facing in
    n_out = len(verts)
    inner = verts.copy()
    d = inner[:, :2] - np.array([cx, cy])
    inner[:, :2] -= d / np.maximum(np.linalg.norm(d, axis=1), 1e-6)[:, None] * 0.0015
    verts = np.concatenate([verts, inner])
    faces = faces + [tuple(reversed([x + n_out for x in f])) for f in faces]
    uvs = np.array(uvs + uvs)
    panel_of = np.array(panel_of + panel_of)
    share = np.array(share + share)
    info = {"ring_top": [round(cx, 4), round(cy, 4), round(ax, 4), round(by, 4)], "flare": [round(fx, 3), fy],
            "hem_z_range": [round(float(verts[:, 2].min()), 3), round(float(top), 3)], "vertices": len(verts), "faces": len(faces)}
    return verts, faces, uvs, panel_of, share, chains, info


def skirt_texture(img_px, px_concept, sk, hem, uv_box, H, W):
    """Writes the concept's cloth, wrapped round the skirt, into the texture's free strip."""
    A = math.radians(sk["angle"])
    u0, v0, du, dv = uv_box
    top, mpr, top_row = sk["top_z"], sk["metres_per_row"], sk["concept_top_row"]
    c0, c1 = sk["concept_cols"]
    z_min = sk.get("hem_floor", 0.15)
    j0, j1 = int(u0 * W), int((u0 + du) * W)
    i0, i1 = int(v0 * H), int((v0 + dv) * H)            # Blender rows, bottom up
    uu = (np.arange(j0, j1) + 0.5) / W
    vv = (np.arange(i0, i1) + 0.5) / H
    U, V = np.meshgrid(uu, vv)
    z = z_min + (V - v0) / dv * (top - z_min)
    r = top_row + (top - z) / mpr
    # the skirt is narrow under the sash and wide at the hem: each row is wrapped across the skirt's width in the concept
    L = px_concept[..., :3].mean(-1)
    rows = np.arange(px_concept.shape[0])
    left = np.full(len(rows), float(c0))
    right = np.full(len(rows), float(c1))
    for row in range(top_row, min(len(rows), 1900)):
        on = np.flatnonzero(L[row, c0 - 60:c1 + 60] < 0.93)
        if len(on) > 20:
            left[row], right[row] = c0 - 60 + on[0] + 4, c0 - 60 + on[-1] - 4
    # a straight taper (a line through each edge, fitted down the skirt), so the torn strips stay straight
    fit = np.arange(top_row, 1650)
    left = np.polyval(np.polyfit(fit, left[fit], 1), rows)
    right = np.polyval(np.polyfit(fit, right[fit], 1), rows)
    # a little in from the cloth's edges, so the paper round the concept's skirt never wraps onto a panel
    inset = 0.03 * (right - left)
    left, right = left + inset, right - inset
    ri0 = np.clip(r.astype(int), 0, len(rows) - 1)
    c = left[ri0] + (U - u0) / du * (right[ri0] - left[ri0])
    r = np.minimum(r, np.interp(c, np.arange(c0, c1 + 1), hem) - 3)
    ci, ri = np.clip(c.astype(int), 0, px_concept.shape[1] - 1), np.clip(r.astype(int), 0, px_concept.shape[0] - 1)
    rgb = linear(px_concept[ri, ci, :3])
    img_px[i0:i1, j0:j1, :3] = rgb
    img_px[i0:i1, j0:j1, 3] = 1


# ---------------------------------------------------------------- main

def main():
    face_glb, concepts, out, checks, marks_path = parse()
    os.makedirs(checks, exist_ok=True)
    cfg = json.load(open(marks_path, encoding="utf-8"))
    rec = {"source": os.path.basename(face_glb), "marks": os.path.basename(marks_path)}
    rng = np.random.default_rng(cfg["skirt"]["seed"])

    game, meshes = ff.load(face_glb)
    strips = next(m for m in meshes if m.name.startswith("zhizhu_strips"))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for ob in meshes + [arm]:
        assert np.allclose(np.array(ob.matrix_world), np.eye(4), atol=1e-6), ob.name
    me = game.data
    v = mg.verts(me)
    head = ff.head_mask(me)
    n_loops = len(me.loops)
    old_normals = np.empty(n_loops * 3, np.float32)
    me.corner_normals.foreach_get("vector", old_normals)
    old_normals = old_normals.reshape(-1, 3)
    lv = np.empty(n_loops, np.int32)
    me.loops.foreach_get("vertex_index", lv)

    front_px = mg.load_png(os.path.join(concepts, cfg["front_concept"]))
    back_px = mg.load_png(os.path.join(concepts, cfg["back_concept"]))
    long_mark = next(m for m in cfg["marks"] if "two_point" in m)
    long_sim = similarity(long_mark, "front")
    ridge_line = to_model(*np.array(long_mark["band"], float).T, long_sim)

    # 1. the ridge: smoothed flat along the long scar's line
    gid = fb.groups(v)
    ng = gid.max() + 1
    gpos = np.zeros((ng, 3))
    gpos[gid] = v
    body = ~head
    gbody = np.zeros(ng, bool)
    gbody[gid[body]] = True
    gedges = fb.group_edges(me, gid, body)
    dist = polyline_distance(gpos[:, 0], gpos[:, 2], ridge_line)
    front_torso = gbody & (gpos[:, 1] < 0.0) & (np.abs(gpos[:, 0]) < 0.26) & (gpos[:, 2] > 1.1) & (gpos[:, 2] < 1.52)
    R_s = cfg["ridge"]["smooth"]
    w_ridge, gpos, n_fit = fill_ridge(gpos, dist, front_torso, R_s)
    rec["ridge"] = {"points": int((w_ridge > 0.01).sum())}
    v = gpos[gid]
    me.vertices.foreach_set("co", v.astype(np.float32).ravel())
    me.update()
    tris = fb.tri_groups(me, gid)
    n_new = fb.group_normals(gpos, tris[gbody[tris].all(1)])
    n_new = n_new + (n_fit - n_new) * w_ridge[:, None]
    n_new /= np.maximum(np.linalg.norm(n_new, axis=1), 1e-9)[:, None]
    new_normals = old_normals.copy()
    moved = (w_ridge > 0.001)[gid[lv]]
    new_normals[moved] = n_new[gid[lv[moved]]]
    me.normals_split_custom_set([tuple(x) for x in new_normals])
    me.update()
    # The ridge's old flank faces can end up facing backwards once filled in; their outline shell would then show as a
    # black band along the scar; at width 0 it would flicker on the skin. So along the scar the shell is tucked 1.8 mm
    # inside the chest (outline width -0.3), out of sight; the painted scar draws the line.
    head_places = lambda pts: (len(np.unique(np.round(pts * 1e5).astype(np.int64), axis=0)), round(float(pts[:, 2].min()), 4))
    head_before = head_places(v[head])
    lay = me.uv_layers[1]
    w2 = np.empty(n_loops * 2, np.float32)
    lay.data.foreach_get("uv", w2)
    w_loop = w_ridge[gid[lv]]
    # a clean step, full width or tucked in: widths between 0 and 1 mark the head piece (the game and face_fit find it so)
    w2[0::2] = np.where(w_loop > 0.05, -0.3, w2[0::2])
    lay.data.foreach_set("uv", w2)

    # 2. the marks, drawn into a front and a back picture of the body
    W, H, xs, zs = canvas_grid()
    pics = {s: (np.full((H, W), PAPER), np.zeros((H, W))) for s in ("front", "back")}
    X, Z = np.meshgrid(xs, zs)
    clean = smoothstep((cfg["ridge"]["clean"] - polyline_distance(X, Z, ridge_line)) / 0.004)
    pics["front"][1][:] = clean                                    # paper over the ridge's old paint
    placed = []
    for mark in cfg["marks"]:
        side = mark["side"]
        px = front_px if side == "front" else back_px
        c0, r0, cov, colour = cut_mark(px, mark)
        sim = similarity(mark, side)
        paint_mark(pics[side][0], pics[side][1], mark, c0, r0, cov, colour, sim)
        placed.append({"name": mark["name"], "side": side, "ink_px": int((cov > 0.5).sum()), "scale_mm_per_px": round(sim[0] * 1000, 3)})
    rec["marks_placed"] = placed
    front_img = canvas_image("body_front_marks", *pics["front"])
    back_img = canvas_image("body_back_marks", *pics["back"])
    for name, (rgb, a) in pics.items():
        mg.save_rgb(os.path.join(checks, f"marks_{name}.png"), np.repeat((rgb * a + (1 - a))[..., None], 3, -1).astype(np.float32))

    # 3. the scalp: a point attribute the bake reads
    sc = cfg["scalp"]
    hl = np.array(sc["hairline"], float)
    theta = np.degrees(np.abs(np.arctan2(v[:, 0], -(v[:, 1] - sc["head_centre_y"]))))
    z_line = np.interp(theta, hl[:, 0], hl[:, 1])
    ear = (np.abs(v[:, 0]) > 0.058) & (v[:, 1] > 0.030) & (v[:, 1] < 0.085) & (v[:, 2] > 1.605) & (v[:, 2] < 1.694)
    scalp = (smoothstep((v[:, 2] - z_line) / sc["fade"]) * head * ~ear).astype(np.float32)
    me.attributes.new("scalp", "FLOAT", "POINT").data.foreach_set("value", scalp)
    rec["scalp_points"] = int((scalp > 0.5).sum())
    rec["head_places_and_lowest"] = head_before

    # 4. bake: the old texture in place, the scalp's tone, then the two pictures, front and back
    old_img = None
    for m in me.materials:
        for n in (m.node_tree.nodes if m and m.node_tree else []):
            if n.type == "TEX_IMAGE" and n.image:
                old_img = n.image
    TW, TH = old_img.size
    name = os.path.splitext(os.path.basename(out))[0] + "_tone"
    target = bpy.data.images.new(name, TW, TH, alpha=False)
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = 1
    for ob in (game, strips):
        ob.data.uv_layers.active = ob.data.uv_layers["UVMap"]
        mat = body_bake_material(f"bake_{ob.name}", old_img, target, front_img, back_img, sc["tone"], ob is game)
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (game, strips):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = game
    bpy.ops.object.bake(type="EMIT", margin=8, use_clear=True)
    if "scalp" in me.attributes:
        me.attributes.remove(me.attributes["scalp"])

    # 5. the skirt
    sk = cfg["skirt"]
    hem = hem_profile(back_px, sk["concept_cols"], sk["concept_top_row"])
    uv_box = (0.42, 0.006, 0.574, 0.188)
    sv, sf, suv, spanel, sshare, chains, info = build_skirt(v[body], sk, hem, uv_box, rng)
    rec["skirt"] = info
    tex = np.empty(TW * TH * 4, np.float32)
    target.pixels.foreach_get(tex)
    tex = tex.reshape(TH, TW, 4)
    skirt_texture(tex, back_px, sk, hem, uv_box, TH, TW)
    target.pixels.foreach_set(tex.ravel())
    tone_path = os.path.splitext(out)[0] + "_tone.png"
    target.filepath_raw = tone_path
    target.file_format = "PNG"
    target.save()

    skirt = add_skirt(arm, sv, sf, suv, spanel, sshare, chains)
    rec["skirt"]["chains"] = [f"Strip{3 + k}_1-3" for k in range(len(chains))]

    img = bpy.data.images.load(tone_path)
    img.name = name
    mat = fb.game_material(img)
    for ob in (game, strips, skirt):
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in (arm, game, strips, skirt):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_animations=False,
                              export_skins=True, export_image_format="AUTO")
    rec["glb_mb"] = round(os.path.getsize(out) / 1e6, 2)
    rec["triangles"] = sum(len(p.vertices) - 2 for ob in (game, strips, skirt) for p in ob.data.polygons)
    rec["bones"] = len(arm.data.bones)

    # 6. read back and render
    game, meshes = ff.load(out)
    head = ff.head_mask(game.data)
    # the head piece must cover the same places (the export may split a point in two where its normals differ a hair)
    after = head_places(mg.verts(game.data)[head])
    rec["head_places_and_lowest_read_back"] = after
    if after != head_before:
        raise SystemExit(f"the head piece changed: {head_before} -> {after} (places, lowest height)")
    looks = ff.setup_looks(game, meshes, head, shadows=False, hull="game", raw=True)
    looks.pop("plain")
    cams = {"front": dict(loc=(0, -10, 0.95), rot=(90, 0, 0), ortho=2.0),
            "back": dict(loc=(0, 10, 0.95), rot=(90, 0, 180), ortho=2.0),
            "left": dict(loc=(10, 0, 0.95), rot=(90, 0, 90), ortho=2.0),
            "torso_front": dict(loc=(0, -10, 1.27), rot=(90, 0, 0), ortho=0.8),
            "arms_front": dict(loc=(0, -10, 1.44), rot=(90, 0, 0), ortho=1.6),
            "torso_back": dict(loc=(0, 10, 1.27), rot=(90, 0, 180), ortho=0.8),
            "skirt_back34": dict(loc=(1.5, 2.0, 0.85), target=(0, 0, 0.75), ortho=1.0),
            "head_34": dict(loc=(-1.2, -1.9, 1.72), target=(0, 0.0, 1.68), ortho=0.36),
            "head_back34": dict(loc=(1.3, 1.8, 1.75), target=(0, 0.0, 1.68), ortho=0.36)}
    ff.shoot_all("body", looks, meshes, cams, checks)
    with open(os.path.join(checks, "body_build.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    print("BODYBUILD", json.dumps(rec))


def body_bake_material(name, old_img, target, front_img, back_img, tone, paint):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    node, math_op, mix = fb.node, fb.math_op, fb.mix_rgb
    out = node(nt, "ShaderNodeOutputMaterial")
    emit = node(nt, "ShaderNodeEmission")
    nt.links.new(emit.outputs[0], out.inputs[0])
    uvn = node(nt, "ShaderNodeUVMap", uv_map="UVMap")
    tex = node(nt, "ShaderNodeTexImage", image=old_img, interpolation="Closest")
    nt.links.new(uvn.outputs[0], tex.inputs[0])
    colour = tex.outputs[0]
    if paint:
        # the scalp: the colour times (1 - scalp x (1 - tone))
        sc = node(nt, "ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name="scalp").outputs["Fac"]
        k = math_op(nt, "MULTIPLY", sc, -(1 - tone))
        k = math_op(nt, "ADD", k, 1.0)
        dark = node(nt, "ShaderNodeVectorMath", operation="SCALE")
        nt.links.new(colour, dark.inputs[0])
        nt.links.new(k, dark.inputs["Scale"])
        colour = dark.outputs[0]
        geo = node(nt, "ShaderNodeNewGeometry")
        pos = node(nt, "ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Position"], pos.inputs[0])
        nrm = node(nt, "ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Normal"], nrm.inputs[0])
        (x0, x1), (z0, z1) = CANVAS["x"], CANVAS["z"]
        u = math_op(nt, "MULTIPLY", math_op(nt, "SUBTRACT", pos.outputs[0], x0), 1 / (x1 - x0))
        vv = math_op(nt, "MULTIPLY", math_op(nt, "SUBTRACT", pos.outputs[2], z0), 1 / (z1 - z0))
        comb = node(nt, "ShaderNodeCombineXYZ")
        nt.links.new(u, comb.inputs[0])
        nt.links.new(vv, comb.inputs[1])
        for img, sign in ((front_img, -1.0), (back_img, 1.0)):
            t = node(nt, "ShaderNodeTexImage", image=img, interpolation="Linear", extension="CLIP")
            nt.links.new(comb.outputs[0], t.inputs[0])
            facing = math_op(nt, "MULTIPLY", nrm.outputs[1], 5.0 * sign)
            facing = math_op(nt, "SUBTRACT", facing, 0.5, clamp=True)
            a = math_op(nt, "MULTIPLY", t.outputs["Alpha"], facing)
            colour = mix(nt, a, colour, t.outputs["Color"])
    nt.links.new(colour, emit.inputs[0])
    tgt = node(nt, "ShaderNodeTexImage", image=target)
    nt.links.new(node(nt, "ShaderNodeUVMap", uv_map="UVMap").outputs[0], tgt.inputs[0])
    nt.nodes.active = tgt
    return mat


def add_skirt(arm, verts, faces, uvs, panel_of, share, chains):
    """The skirt as a skinned mesh: its bones added to the armature (Strip3_1...), hanging from the hips."""
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    hips = next(b for b in eb if b.name.endswith("Hips"))
    names = []
    for k, pts in enumerate(chains):
        parent = hips
        row = []
        for b in range(3):
            bone = eb.new(f"Strip{3 + k}_{b + 1}")
            bone.head = Vector(pts[b])
            bone.tail = Vector(pts[b + 1])
            bone.parent = parent
            bone.use_connect = b > 0
            parent = bone
            row.append(bone.name)
        names.append(row)
    bpy.ops.object.mode_set(mode="OBJECT")
    hips_name = hips_name_of(arm)

    me = bpy.data.meshes.new("zhizhu_skirt")
    me.from_pydata([tuple(p) for p in verts], [], faces)
    me.update()
    uv = me.uv_layers.new(name="UVMap")
    w2 = me.uv_layers.new(name="UVMap.001")
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    uv.data.foreach_set("uv", uvs[lv].astype(np.float32).ravel())
    w2.data.foreach_set("uv", np.tile([1.0, 0.0], len(me.loops)).astype(np.float32))
    me.uv_layers.active = uv
    uv.active_render = True
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new("zhizhu_skirt", me)
    bpy.context.scene.collection.objects.link(ob)
    groups = {n: ob.vertex_groups.new(name=n) for n in [hips_name] + [x for row in names for x in row]}
    for i in range(len(verts)):
        t = share[i]
        w_h = float(np.clip(1 - t / 0.12, 0, 1))
        bw = np.array([max(0.0, 1 - abs(t - (b + 0.5) / 3) * 3) for b in range(3)])
        bw = bw / bw.sum() * (1 - w_h) if bw.sum() > 0 else bw
        if w_h > 0:
            groups[hips_name].add([i], w_h, "REPLACE")
        for b in range(3):
            if bw[b] > 0.001:
                groups[names[panel_of[i]][b]].add([i], float(bw[b]), "REPLACE")
    ob.parent = arm
    mod = ob.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    return ob


def hips_name_of(arm):
    return next(b.name for b in arm.data.bones if b.name.endswith("Hips"))


if __name__ == "__main__":
    main()
