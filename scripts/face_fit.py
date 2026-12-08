"""Shaolin 36: reshape the game head so its outline matches Chan's head drawing from the front and the side.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/face_fit.py -- <assembled.glb> <concept_prefix> <out_dir>
        [--smooth 2e-4] [--ear-box y0,z0,y1,z1] [--front drawing|model] [--debug]

<concept_prefix>_front.png and _left.png are the head drawing's cuts (1200 px squares, one scale) and
<concept_prefix>_landmarks.json their hand-read seeds: the crown rows, the jaw lines (a few points each,
which the script snaps onto the drawn line) and the ear's box in the side view.

1. The model is measured by casting rays at it on a 0.5 mm grid, from the front and from his left side
   (body included, at rest): the outline, the midline profile and the jaw where it hangs over the neck
   (the line the ink outline draws there). The ear's box in the side view (--ear-box, metres; the
   default is 智诛's head, read off the side depth map) is given, and the whole ear moves as one piece
   (shifted and scaled into the drawing's ear box, its rim reaching out as far as the drawing's), so
   it keeps its shape.
2. The drawing is measured on its own lines and put on the model's scale: the crown and the chin's
   lowest point land on the model's, the front view is centred on the midline, and the side view is
   lined up on the neck where the head piece meets the body (it stays where it is).
3. Matching points are paired along each outline between landmarks found on both (the crown, the
   deepest point between the brows, the nose tip, under the nose, the chin's lowest point, the back
   of the skull, the jaw's corner), mirrored so both sides match, and one smooth field per axis
   (biharmonic, with a straight-line part) moves the head piece's points onto the drawing's outline.
   The ring where the head piece meets the body is held still, and the move fades out over the last
   4 mm above it, so the join and the rig are untouched.
   --front model keeps the head's width from the front as the model's own (Chan, 2026-12-08: the
   drawing's front made the cheeks too thin and the skull too wide): the skull outline and the jaw
   don't move across, and the jaw's height is the side view's averaged with the model's own; the
   side view (profile, nose, mouth, chin, back of the head) and the ears are fitted as before.
4. Writes <out_dir>/face_warp.json (the warp: assemble.py --warp applies it to the rigged mesh) and
   fit.json (the measurements), and renders the reshaped head in the ink look: front, side, 3/4,
   each beside the drawing, with an overlay of the two outlines, plus a plain version (no texture).
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402

STEP = 0.0005          # ray grid, metres
DARK = 0.55            # drawing: a pixel darker than this is line
SEAM_HOLD = 0.004      # the move fades in over this height above the head piece's bottom ring
OUT_W = 1200


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"smooth": "2e-4", "ear-box": "0.0125,1.618,0.050,1.680", "front": "drawing"}
    debug = "--debug" in argv
    argv = [a for a in argv if a != "--debug"]
    pos, i = [], 0
    while i < len(argv):
        if argv[i].startswith("--") and argv[i][2:] in opts:
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(argv[i])
            i += 1
    if len(pos) != 3:
        raise SystemExit(__doc__)
    ear = [float(x) for x in opts["ear-box"].split(",")]
    if opts["front"] not in ("drawing", "model"):
        raise SystemExit("--front is drawing or model")
    return (os.path.abspath(pos[0]), os.path.abspath(pos[1]), os.path.abspath(pos[2]), float(opts["smooth"]), ear, debug,
            opts["front"])


# ---------------------------------------------------------------- the warp (also used by assemble.py)

def warp_fields(cons, smooth):
    """One biharmonic field per axis. cons[k] = (centres (n,3), values (n,)) for axis k."""
    fields = []
    for c, d in cons:
        n = len(c)
        r = np.linalg.norm(c[:, None, :] - c[None, :, :], axis=-1)
        P = np.column_stack([np.ones(n), c])
        A = np.zeros((n + 4, n + 4))
        A[:n, :n] = r + smooth * np.eye(n)
        A[:n, n:] = P
        A[n:, :n] = P.T
        sol = np.linalg.solve(A, np.concatenate([d, np.zeros(4)]))
        fields.append({"centres": c.tolist(), "w": sol[:n].tolist(), "a": sol[n:].tolist()})
    return fields


def apply_warp(points, warp):
    """Displace points (n,3, world metres) by the warp; the move fades to nothing at the seam ring."""
    p = np.asarray(points, np.float64)
    out = p.copy()
    for k, f in enumerate(warp["fields"]):
        c, w, a = np.array(f["centres"]), np.array(f["w"]), np.array(f["a"])
        d = np.zeros(len(p))
        for s in range(0, len(p), 2000):
            q = p[s:s + 2000]
            d[s:s + 2000] = np.linalg.norm(q[:, None, :] - c[None, :, :], axis=-1) @ w + a[0] + q @ a[1:]
        out[:, k] += d
    t = np.clip((p[:, 2] - warp["seam_z"]) / warp["seam_hold"], 0, 1)
    fade = t * t * (3 - 2 * t)
    return p + (out - p) * fade[:, None]


# ---------------------------------------------------------------- the model

def load(path):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("zhizhu")]
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    game = next(o for o in meshes if o.name.startswith("zhizhu_game"))
    return game, meshes


def world(obj):
    m = np.array(obj.matrix_world)
    return mg.verts(obj.data) @ m[:3, :3].T + m[:3, 3]


def head_mask(me):
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    w = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[1].data.foreach_get("uv", w)
    head = np.zeros(len(me.vertices), bool)
    # the head's outline is thinner (0 to 1); a width under 0 is a shell tucked inside (body_build.py's chest scar)
    head[lv[(w[0::2] < 0.99) & (w[0::2] > 0)]] = True
    return head


def bvh_of(v, me):
    return BVHTree.FromPolygons([tuple(x) for x in v], [tuple(p.vertices) for p in me.polygons])


def depth_map(bvh, view, a_range, zs):
    """Rays on a grid. Front: along +Y at (x, z); side: along -X (from his left) at (y, z).
    Returns hit (rows, cols) and pts (rows, cols, 3); rows follow zs (top first), cols the axis range."""
    av = np.arange(a_range[0], a_range[1], STEP)
    hit = np.zeros((len(zs), len(av)), bool)
    pts = np.full((len(zs), len(av), 3), np.nan)
    d = Vector((0, 1, 0)) if view == "front" else Vector((-1, 0, 0))
    for i, z in enumerate(zs):
        for j, a in enumerate(av):
            o = Vector((a, -1.0, z)) if view == "front" else Vector((1.0, a, z))
            loc, _, _, _ = bvh.ray_cast(o, d, 3.0)
            if loc is not None:
                hit[i, j] = True
                pts[i, j] = loc
    return av, hit, pts


# ---------------------------------------------------------------- curves

def resample(pts, step):
    """Even spacing along a polyline (n,2 or n,3); returns the points and their arc positions."""
    pts = np.asarray(pts, np.float64)
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])
    if s[-1] <= 0:
        return pts[:1], np.zeros(1)
    t = np.arange(0, s[-1] + 1e-9, step)
    return np.column_stack([np.interp(t, s, pts[:, k]) for k in range(pts.shape[1])]), t


def arc(pts):
    pts = np.asarray(pts, np.float64)
    return np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])


def pair(model_pts, model_keys, draw_pts, draw_keys):
    """For each model point, the drawing point at the same fraction of arc between matching keys.
    model_keys / draw_keys: indices into each polyline of the same landmarks, in order."""
    sm, sd = arc(model_pts[:, -2:]), arc(draw_pts)
    out = np.zeros((len(model_pts), draw_pts.shape[1]))
    for (m0, m1), (d0, d1) in zip(zip(model_keys[:-1], model_keys[1:]), zip(draw_keys[:-1], draw_keys[1:])):
        for i in range(m0, m1 + 1):
            f = 0.0 if sm[m1] == sm[m0] else (sm[i] - sm[m0]) / (sm[m1] - sm[m0])
            t = sd[d0] + f * (sd[d1] - sd[d0])
            out[i] = [np.interp(t, sd, draw_pts[:, k]) for k in range(draw_pts.shape[1])]
    return out


# ---------------------------------------------------------------- the drawing

def dark_of(path):
    return mg.load_png(path)[..., :3].mean(-1) < DARK


def runs(line):
    d = np.diff(np.concatenate([[0], line.astype(np.int8), [0]]))
    return list(zip(np.flatnonzero(d == 1), np.flatnonzero(d == -1)))


def snap_polyline(dark, seeds, step=3.0, reach=10):
    """Points along the seed polyline (col,row) snapped across onto the nearest drawn line."""
    out = []
    for (c0, r0), (c1, r1) in zip(seeds[:-1], seeds[1:]):
        L = math.hypot(c1 - c0, r1 - r0)
        tx, ty = (c1 - c0) / L, (r1 - r0) / L
        nx, ny = -ty, tx
        for s in np.arange(0, L, step):
            cx, cy = c0 + tx * s, r0 + ty * s
            hits = []
            for o in range(-reach, reach + 1):
                c, r = int(round(cx + nx * o)), int(round(cy + ny * o))
                hits.append(0 <= r < dark.shape[0] and 0 <= c < dark.shape[1] and dark[r, c])
            rr = runs(np.array(hits))
            if not rr:
                continue
            centre = min(((a + b - 1) / 2 - reach for a, b in rr), key=abs)
            out.append((cx + nx * centre, cy + ny * centre))
    out.append(tuple(seeds[-1]))
    return np.array(out)


def first_run_centre(line, from_end=False):
    rr = runs(line)
    if not rr:
        return None
    a, b = rr[-1] if from_end else rr[0]
    return (a + b - 1) / 2


# ---------------------------------------------------------------- main

def main():
    glb, prefix, out_dir, smooth, ear_box, debug, front_from = parse()
    keep_width = front_from == "model"         # the head's width from the front stays the model's own
    os.makedirs(out_dir, exist_ok=True)
    lm = json.load(open(prefix + "_landmarks.json", encoding="utf-8"))
    F, L = lm["front"], lm["left"]
    rec = {"model": os.path.basename(glb), "drawing": os.path.basename(prefix), "smooth": smooth, "front": front_from}

    game, meshes = load(glb)
    me = game.data
    v = world(game)
    head = head_mask(me)
    hv = v[head]
    bvh = bvh_of(v, me)
    crown = float(hv[:, 2].max())
    seam = float(hv[:, 2].min())
    zs = np.arange(crown + 0.004, seam - 0.03, -STEP)
    zrow = lambda z: int(round((zs[0] - z) / STEP))

    xs, fhit, fpts = depth_map(bvh, "front", (-0.12, 0.12), zs)
    ys, shit, spts = depth_map(bvh, "side", (-0.17, 0.17), zs)
    xcol = lambda x: int(round((x - xs[0]) / STEP))
    ycol = lambda y: int(round((y - ys[0]) / STEP))
    if debug:                           # the two depth maps, for checking what the rays saw
        np.savez_compressed(os.path.join(out_dir, "depth_maps.npz"), zs=zs, xs=xs, ys=ys, fhit=fhit, fpts=fpts,
                            shit=shit, spts=spts)

    # --- model: side profile (most forward hit per row) down to the chin's lowest point
    prof_j = np.array([np.flatnonzero(r)[0] if r.any() else -1 for r in shit])
    back_j = np.array([np.flatnonzero(r)[-1] if r.any() else -1 for r in shit])
    i_seam = zrow(seam + 0.002)
    ring = hv[hv[:, 2] < seam + 0.003]
    neck_front_y = float(ring[:, 1].min())
    m_neck = 0.5 * float(ring[:, 1].min() + ring[:, 1].max())
    # the chin's lowest point: the lowest row whose most forward hit is still well in front of the neck
    band = [i for i in range(len(zs)) if crown - 0.20 < zs[i] < crown - 0.11 and prof_j[i] >= 0]
    nose_i = min(band, key=lambda i: ys[prof_j[i]])
    m_i = None
    for i in range(nose_i, i_seam):
        if prof_j[i] >= 0 and ys[prof_j[i]] < neck_front_y - 0.02:
            m_i = i
    menton_z = float(zs[m_i])
    H = crown - menton_z
    rec["model"] = {"crown_z": round(crown, 4), "menton_z": round(menton_z, 4), "seam_z": round(seam, 4),
                    "head_height": round(H, 4)}

    # model profile polyline (y, z) crown -> menton, with its 3D points
    top_i = next(i for i in range(len(zs)) if prof_j[i] >= 0)
    mp_rows = [i for i in range(top_i, m_i + 1) if prof_j[i] >= 0]
    mprof3 = np.array([spts[i, prof_j[i]] for i in mp_rows])
    # the crown's own point: the top of the head on the midline (the profile's first row is its front)
    # landmarks on the model profile
    my = mprof3[:, 1]
    mz = mprof3[:, 2]

    def keys_on(yv, zv, Hh, z_crown):
        tip = int(np.argmin(np.where((zv < z_crown - 0.45 * Hh) & (zv > z_crown - 0.80 * Hh), yv, 9)))
        # the deepest point between the brows: furthest behind the line from the nose tip to the brow above it
        win = np.flatnonzero((zv > zv[tip] + 0.05 * Hh) & (zv < zv[tip] + 0.30 * Hh))
        top = win[np.argmax(zv[win])]
        dy, dz = yv[top] - yv[tip], zv[top] - zv[tip]
        behind = ((yv[win] - yv[tip]) * dz - (zv[win] - zv[tip]) * dy) / math.hypot(dy, dz)
        nas = int(win[np.argmax(behind)])
        sub = int(np.argmax(np.where((zv < zv[tip]) & (zv > zv[tip] - 0.10 * Hh), yv, -9)))
        return [0, nas, tip, sub, len(yv) - 1]

    mkeys = keys_on(my, mz, H, crown)

    # --- the drawing, measured on its lines
    dfr, dsd = dark_of(prefix + "_front.png"), dark_of(prefix + "_left.png")
    # front: crown and chin on the midline column
    cxf = F["centre_x"]
    colc = dfr[:, int(round(cxf))]
    rr = runs(colc)
    crown_f = (rr[0][0] + rr[0][1] - 1) / 2
    chin_f = next((a + b - 1) / 2 for a, b in rr if a > 700)
    # side: the profile = the first line from the left on each row
    sprof = {}
    for r in range(100, 1000):
        c = first_run_centre(dsd[r])
        if c is not None:
            sprof[r] = c
    crown_s = min(sprof)
    # the chin's lowest point (side): seeds give the chin start of the jaw line
    jaw_s = snap_polyline(dsd, L["jaw"])
    men = jaw_s[np.argmax(jaw_s[:, 1])]
    menton_s = float(men[1])
    pf = (chin_f - crown_f) / H
    ps = (menton_s - crown_s) / H
    # the side view is lined up on the neck where the head piece meets the body
    seam_row = crown_s + (crown - (seam + 0.002)) * ps
    rr = runs(dsd[int(round(seam_row))])
    d_neck = 0.5 * ((rr[0][0] + rr[0][1] - 1) / 2 + (rr[-1][0] + rr[-1][1] - 1) / 2)
    to_front = lambda c, r: ((c - cxf) / pf, crown - (r - crown_f) / pf)        # -> (x, z)
    to_side = lambda c, r: (m_neck + (c - d_neck) / ps, crown - (r - crown_s) / ps)  # -> (y, z)
    rec["drawing"] = {"crown_row_front": crown_f, "chin_row_front": chin_f, "crown_row_side": crown_s,
                      "menton_side": [round(float(men[0]), 1), menton_s], "px_per_m_front": round(pf, 1),
                      "px_per_m_side": round(ps, 1), "neck_centre_px": round(d_neck, 1), "model_neck_y": round(m_neck, 4)}

    # drawing profile polyline (y, z), crown -> menton
    rows = [r for r in sorted(sprof) if crown_s <= r <= menton_s]
    dprof = np.array([to_side(sprof[r], r) for r in rows])
    # the profile's last rows run along the chin's underside; stop at the menton
    dkeys = keys_on(dprof[:, 0], dprof[:, 1], H, crown)
    rec["profile_keys"] = {"model_yz": [[round(float(my[k]), 4), round(float(mz[k]), 4)] for k in mkeys],
                           "drawing_yz": [[round(float(dprof[k, 0]), 4), round(float(dprof[k, 1]), 4)] for k in dkeys]}

    cons = {0: [], 1: [], 2: []}      # per axis: (point, value)

    def add(p, d, axes):
        for k in axes:
            cons[k].append((np.asarray(p, float), float(d[k])))

    def add_both(p, d, axes):
        """A constraint and its mirror on the other side (x -> -x)."""
        add(p, d, axes)
        if abs(p[0]) > 0.004:
            q = np.array([-p[0], p[1], p[2]])
            e = np.array([-d[0], d[1], d[2]])
            add(q, e, axes)

    # (a) side profile: dy, dz; the midline stays on the midline (dx = -x)
    tgt = pair(np.column_stack([mprof3[:, 1], mprof3[:, 2]]), mkeys, dprof, dkeys)
    sel = np.concatenate([[0], np.flatnonzero(np.diff(np.floor(arc(mprof3[:, 1:]) / 0.002)) > 0) + 1])
    for i in sel:
        p = mprof3[i]
        d = (0.0, tgt[i][0] - p[1], tgt[i][1] - p[2])
        add_both(p, d, (1, 2))
        if abs(p[0]) < 0.01:
            add(p, d, (0,))
    rec["profile_points"] = len(sel)

    # (b) back profile, crown -> back-most -> down to 4 cm above the seam (the nape stays with the neck)
    b_rows = [i for i in range(top_i, zrow(seam + 0.04)) if back_j[i] >= 0]
    mback3 = np.array([spts[i, back_j[i]] for i in b_rows])
    dback = []
    for r in range(int(crown_s), int(round(crown_s + (crown - (seam + 0.04)) * ps)) + 1):
        c = first_run_centre(dsd[r], from_end=True)
        if c is not None:
            dback.append(to_side(c, r))
    dback = np.array(dback)
    mk = [0, int(np.argmax(mback3[:, 1])), len(mback3) - 1]
    dk = [0, int(np.argmax(dback[:, 0])), len(dback) - 1]
    tgt = pair(np.column_stack([mback3[:, 1], mback3[:, 2]]), mk, dback, dk)
    sel = np.concatenate([[0], np.flatnonzero(np.diff(np.floor(arc(mback3[:, 1:]) / 0.003)) > 0) + 1])
    for i in sel:
        p = mback3[i]
        add(p, (0, tgt[i][0] - p[1], tgt[i][1] - p[2]), (1, 2))
    rec["back_points"] = len(sel)
    rec["back_most_y"] = {"model": round(float(mback3[mk[1], 1]), 4), "drawing": round(float(dback[dk[1], 0]), 4)}

    # (c) front skull outline, crown -> above the ears (same height): dx
    ear_top_z = crown - 0.40 * H
    n_sk = 0
    for i in range(top_i + 6, zrow(ear_top_z), 4):
        row = fhit[i]
        if not row.any():
            continue
        r = crown_f + (crown - zs[i]) * pf
        rr = runs(dfr[int(round(r))])
        if len(rr) < 2:
            continue
        dl, dr = (rr[0][0] + rr[0][1] - 1) / 2, (rr[-1][0] + rr[-1][1] - 1) / 2
        half_d = 0.5 * (dr - dl) / pf
        for j in (np.flatnonzero(row)[0], np.flatnonzero(row)[-1]):
            p = fpts[i, j]
            add(p, (0 if keep_width else np.sign(p[0]) * half_d - p[0], 0, 0), (0,))
            n_sk += 1
    rec["skull_points"] = n_sk

    # (d) the jaw: the model's from the front (where the jaw hangs over the neck), the drawing's from both views
    jaw_m = []
    for j in range(len(xs)):
        if xs[j] > 0.002:
            continue                    # his right side (-x); mirrored later
        col = fhit[:, j]
        start = crown - (0.88 if abs(xs[j]) < 0.03 else 0.74) * H
        for i in range(zrow(start), i_seam):
            if not col[i]:
                continue
            below = i + 1
            if not col[below] or fpts[below, j, 1] - fpts[i, j, 1] > 0.006:
                jaw_m.append(fpts[i, j])
                break
    jaw_m = np.array(jaw_m)
    jaw_m = jaw_m[np.argsort(-jaw_m[:, 0])]          # from the midline outwards
    # keep the part that is the jaw: from the chin to where it meets the side outline (the jaw's corner)
    top = int(np.argmax(jaw_m[:, 2]))
    jaw_m = jaw_m[: top + 1]
    gon_m = jaw_m[-1]
    rec["model_jaw"] = {"points": len(jaw_m), "chin": [round(float(x), 4) for x in jaw_m[0]],
                        "corner": [round(float(x), 4) for x in gon_m]}
    # drawing: front jaw (his right side = image left), mirrored average with the other side
    jf_l = snap_polyline(dfr, F["jaw"])
    jf_r = snap_polyline(dfr, [[2 * cxf - c, r] for c, r in F["jaw"]])
    jf = np.array([to_front(c, r) for c, r in jf_l])
    jfr = np.array([to_front(c, r) for c, r in jf_r])
    jfr[:, 0] *= -1
    # resample both by height and average
    n = 40
    tl, tr_ = np.linspace(0, 1, n), np.linspace(0, 1, n)
    jf = np.column_stack([np.interp(tl, arc(jf) / arc(jf)[-1], jf[:, k]) for k in range(2)])
    jfr = np.column_stack([np.interp(tr_, arc(jfr) / arc(jfr)[-1], jfr[:, k]) for k in range(2)])
    jf = 0.5 * (jf + jfr)                       # (x, z): chin (x 0) -> corner, his right side (x < 0)
    if jf[0, 0] < jf[-1, 0]:
        jf = jf[::-1]
    jf = jf[np.argsort(-jf[:, 0])]
    # side jaw: chin (menton) -> ... -> corner (the drawing's third seed) -> ramus (to the ear lobe)
    js = np.array([to_side(c, r) for c, r in jaw_s])
    corner = L["jaw"][L["jaw_corner"]]
    i_corner_s = int(np.argmin([np.hypot(c - corner[0], r - corner[1]) for c, r in jaw_s]))
    js_low = js[: i_corner_s + 1]
    # target jaw curve, by height from the chin's lowest point to the corner: x from the front, y from the side
    z0_d = menton_z
    zc_f, zc_s = float(jf[-1, 1]), float(js_low[-1, 1])
    zc_d = 0.5 * (zc_f + zc_s)
    rec["drawing_jaw_corner_z"] = {"front": round(zc_f, 4), "side": round(zc_s, 4), "used": round(zc_d, 4)}
    # the front view's chin is flat across: its lowest stretch is parametrised by x instead of height
    sf = arc(jf) / arc(jf)[-1]
    ss = arc(js_low) / arc(js_low)[-1]
    # model jaw: each view's projection paired by its own arc, chin to corner
    smf = arc(jaw_m[:, [0, 2]]) / arc(jaw_m[:, [0, 2]])[-1]
    sms = arc(jaw_m[:, [1, 2]]) / arc(jaw_m[:, [1, 2]])[-1]
    for i in range(0, len(jaw_m), 2):
        p = jaw_m[i]
        x_t = np.interp(smf[i], sf, jf[:, 0])
        z_t = 0.5 * (np.interp(smf[i], sf, jf[:, 1]) + np.interp(sms[i], ss, js_low[:, 1]))
        y_t = np.interp(sms[i], ss, js_low[:, 0])
        if keep_width:
            # across stays the model's, and so does the height the front view gives the jaw: only the side's line is used
            z_t = 0.5 * (p[2] + np.interp(sms[i], ss, js_low[:, 1]))
            x_t = p[0]
        add_both(p, (x_t - p[0], y_t - p[1], z_t - p[2]), (0, 1, 2))
    rec["jaw_points"] = len(jaw_m) // 2

    # (f) the ear: everything in the ear's box, out at the side, moves as one piece into the drawing's ear box
    y0, z0, y1, z1 = ear_box
    hx = np.abs(hv[:, 0])
    in_box = (hv[:, 1] > y0 - 0.003) & (hv[:, 1] < y1 + 0.003) & (hv[:, 2] > z0 - 0.003) & (hv[:, 2] < z1 + 0.003)
    ear = hv[in_box & (hx > 0.058) & (hv[:, 0] < 0)]       # his right ear; mirrored
    e_lo, e_hi = np.array([0, y0, z0]), np.array([0, y1, z1])
    l_, t_, r_, b_ = L["ear"]
    (dy0, dz0), (dy1, dz1) = to_side(l_, b_), to_side(r_, t_)
    s_y, s_z = (dy1 - dy0) / (y1 - y0), (dz1 - dz0) / (z1 - z0)
    s_e = 0.5 * (s_y + s_z)
    cm = 0.5 * (e_lo + e_hi)
    cd = np.array([0, 0.5 * (dy0 + dy1), 0.5 * (dz0 + dz1)])
    # front: how far the ear reaches out
    ear_rows = [i for i in range(zrow(z1), zrow(z0) + 1) if fhit[i].any()]
    m_out = max(-xs[np.flatnonzero(fhit[i])[0]] for i in ear_rows)
    d_out = 0
    for i in ear_rows:
        r = int(round(crown_f + (crown - zs[i]) * pf))
        rr = runs(dfr[r])
        if rr:
            d_out = max(d_out, (cxf - (rr[0][0] + rr[0][1] - 1) / 2) / pf)
    sub = ear[:: max(1, len(ear) // 60)]
    for p in sub:
        out_f = np.clip((abs(p[0]) - 0.065) / (m_out - 0.065), 0, 1)
        q = np.array([p[0] + np.sign(p[0]) * (d_out - m_out) * out_f, cd[1] + s_e * (p[1] - cm[1]), cd[2] + s_e * (p[2] - cm[2])])
        add_both(p, q - p, (0, 1, 2))
    rec["ear"] = {"model_box_yz": [[y0, z0], [y1, z1]],
                  "drawing_box_yz": [[round(dy0, 4), round(dz0, 4)], [round(dy1, 4), round(dz1, 4)]],
                  "scale": round(float(s_e), 3), "reach_out": {"model": round(float(m_out), 4), "drawing": round(float(d_out), 4)},
                  "points": len(sub), "ear_vertices": len(ear)}

    # (e) the ramus: behind the jaw's corner, up to the ear lobe (side view; the model's from the depth step)
    js_up = js[i_corner_s:]
    ram_m = []
    for i in range(zrow(float(e_lo[2]) - 0.003), zrow(float(gon_m[2])) + 1):
        row = shit[i]
        # from the face going back: the first step back of over 4 mm (jaw in front of the neck)
        j0 = ycol(float(gon_m[1]) - 0.03)
        for j in range(max(j0, 0), min(ycol(float(gon_m[1]) + 0.05), len(ys) - 1)):
            if row[j] and (not row[j + 1] or spts[i, j, 0] - spts[i, j + 1, 0] > 0.004):
                ram_m.append(spts[i, j])
                break
    ram_m = np.array(ram_m) if ram_m else np.zeros((0, 3))
    if len(ram_m) > 2:
        ram_m = ram_m[np.argsort(ram_m[:, 2])]
        tm = (ram_m[:, 2] - ram_m[0, 2]) / max(1e-6, ram_m[-1, 2] - ram_m[0, 2])
        sd_ = arc(js_up) / arc(js_up)[-1]
        for i in range(0, len(ram_m), 3):
            p = ram_m[i]
            y_t = np.interp(tm[i], sd_, js_up[:, 0])
            z_t = np.interp(tm[i], sd_, js_up[:, 1])
            add_both(p, (0, y_t - p[1], z_t - p[2]), (1, 2))
    rec["ramus_points"] = len(ram_m)

    # (g) the ring where the head piece meets the body stays put
    ring = hv[hv[:, 2] < seam + SEAM_HOLD]
    for p in ring[:: max(1, len(ring) // 60)]:
        add(p, (0, 0, 0), (0, 1, 2))

    fields = warp_fields([(np.array([p for p, _ in cons[k]]), np.array([d for _, d in cons[k]])) for k in range(3)], smooth)
    warp = {"note": "scripts/face_fit.py: head reshape to Chan's head drawing; apply with scripts/assemble.py --warp",
            "seam_z": seam, "seam_hold": SEAM_HOLD, "fields": fields}
    rec["constraints"] = {k: len(cons[k]) for k in range(3)}
    new_hv = apply_warp(hv, warp)
    moved = np.linalg.norm(new_hv - hv, axis=1)
    rec["moved_mm"] = {"max": round(float(moved.max() * 1000), 1), "mean": round(float(moved.mean() * 1000), 1)}
    # how well it fits: each constraint's leftover
    res = []
    for k in range(3):
        P = np.array([p for p, _ in cons[k]])
        D = np.array([d for _, d in cons[k]])
        got = apply_warp(P, warp)[:, k] - P[:, k]
        res.append(float(np.abs(got - D).max() * 1000))
    rec["fit_leftover_mm_max"] = [round(x, 2) for x in res]
    warp["mapping"] = {"front": {"px_per_m": pf, "centre_col": cxf, "crown_row": crown_f, "crown_z": crown},
                       "side": {"px_per_m": ps, "neck_col": d_neck, "neck_y": m_neck, "crown_row": crown_s, "crown_z": crown},
                       "menton_z": menton_z, "head_height": H}
    warp["ear_box"] = ear_box           # the model's ear before the reshape (y0, z0, y1, z1): it moves as one piece
    with open(os.path.join(out_dir, "face_warp.json"), "w", encoding="utf-8") as fh:
        json.dump(warp, fh)

    # ---------------------------------------------------------------- preview: before and after, same cameras
    if me.has_custom_normals:
        bpy.context.view_layer.objects.active = game
        bpy.ops.object.select_all(action="DESELECT")
        game.select_set(True)
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in me.polygons:
        p.use_smooth = True
    looks = setup_looks(game, meshes, head)
    zc_f = crown - (OUT_W / 2 - crown_f) / pf
    zc_s = crown - (OUT_W / 2 - crown_s) / ps
    cams = {"front": dict(loc=((OUT_W / 2 - cxf) / pf, -10, zc_f), rot=(90, 0, 0), ortho=OUT_W / pf),
            "side": dict(loc=(10, m_neck + (OUT_W / 2 - d_neck) / ps, zc_s), rot=(90, 0, 90), ortho=OUT_W / ps)}
    zc = crown - 0.55 * H
    for name, ang in (("34", 35), ("34r", -35)):
        t = math.radians(ang)
        cams[name] = dict(loc=(-math.sin(t) * 2.2, -math.cos(t) * 2.2, zc + 0.04), target=(0, 0.0, zc), ortho=0.36)
    shoot_all("before", looks, meshes, cams, out_dir)
    v2 = v.copy()
    v2[head] = new_hv
    m = np.array(game.matrix_world)
    local = (v2 - m[:3, 3]) @ np.linalg.inv(m[:3, :3]).T
    me.vertices.foreach_set("co", local.astype(np.float32).ravel())
    me.update()
    shoot_all("after", looks, meshes, cams, out_dir)
    rec["mapping"] = {"front": {"px_per_m": pf, "centre_col": cxf, "crown_row": crown_f, "crown_z": crown},
                      "side": {"px_per_m": ps, "neck_col": d_neck, "neck_y": m_neck, "crown_row": crown_s, "crown_z": crown}}
    with open(os.path.join(out_dir, "fit.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    print("FACEFIT", json.dumps({k: rec[k] for k in ("constraints", "moved_mm", "fit_leftover_mm_max", "ear",
                                                     "profile_keys", "model_jaw", "drawing_jaw_corner_z")}))


def game_hull(ob, mat, outline_m=0.006):
    """The outline shell as Godot's ink_outline.gdshader makes it: each point pushed out along its own
    (shading) normal by outline_m x UV2.x, faces turned inside out. Blender's Solidify pushes along the
    mesh's geometric normals instead, which differ where the face normals were smoothed."""
    me = ob.data
    v = mg.verts(me)
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    cn = np.empty(len(me.loops) * 3, np.float32)
    me.corner_normals.foreach_get("vector", cn)
    n = np.zeros_like(v)
    np.add.at(n, lv, cn.reshape(-1, 3))
    n /= np.maximum(np.linalg.norm(n, axis=1), 1e-9)[:, None]
    w2 = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[1].data.foreach_get("uv", w2) if len(me.uv_layers) > 1 else w2.fill(1)
    w = np.ones(len(v))
    np.minimum.at(w, lv, w2[0::2])
    hv = v + n * (outline_m * w)[:, None]
    polys = [tuple(reversed(p.vertices)) for p in me.polygons]
    hm = bpy.data.meshes.new(ob.name + "_hull")
    hm.from_pydata([tuple(x) for x in hv], [], polys)
    hm.materials.append(mat)
    ho = bpy.data.objects.new(ob.name + "_hull", hm)
    ho.matrix_world = ob.matrix_world
    bpy.context.scene.collection.objects.link(ho)
    return ho


def raw_ink_material(name, img):
    """As model_gates.ink_material, but the texture as it is (the game's ink shader doesn't posterize it): two light
    steps (lit, or half in shadow) times the texture."""
    mat = mg.ink_material(name, None)
    nt = mat.node_tree
    mul = next(n for n in nt.nodes if n.type == "VECT_MATH")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs[0], mul.inputs[1])
    return mat


def setup_looks(game, meshes, head, shadows=True, hull="solidify", raw=False):
    """The ink preview on every mesh. The outline's width per point is the game's own (UV2.x, as Godot's
    outline shader reads it). shadows=False matches the game's shader, which casts none; hull="game"
    builds the outline shell the way the game does (game_hull) instead of Blender's Solidify."""
    me = game.data
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    w2 = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[1].data.foreach_get("uv", w2)
    width = np.ones(len(me.vertices), np.float32)
    np.minimum.at(width, lv, w2[0::2])
    vg = game.vertex_groups.get("outline") or game.vertex_groups.new(name="outline")
    for wv in np.unique(np.round(width, 3)):
        vg.add(np.flatnonzero(np.round(width, 3) == wv).tolist(), float(wv), "REPLACE")
    img = None
    for mat in game.data.materials:
        if mat and mat.node_tree:
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    img = n.image
    mg.use_eevee()
    bpy.data.objects["ink_sun"].data.use_shadow = shadows
    bpy.context.scene.render.film_transparent = True
    looks = {"ink": raw_ink_material("fit_ink", img) if raw else mg.ink_material("fit_ink", img),
             "plain": mg.ink_material("fit_plain", None)}
    if hull == "game":
        # as the game's ink shader: faces seen from behind are not drawn
        for m in looks.values():
            m.use_backface_culling = True
    for o in meshes:
        mg.set_ink(o, looks["ink"], mg.outline_material())
        if hull == "game":
            o.modifiers["ink_outline"].show_render = False
            game_hull(o, mg.outline_material())
    return looks


def shoot_all(tag, looks, meshes, cams, out_dir):
    for look, mat in looks.items():
        for o in meshes:
            for i, m in enumerate(o.data.materials):
                if m is None or m.name != "ink_outline":
                    o.data.materials[i] = mat
        for view, c in cams.items():
            mg.shoot(os.path.join(out_dir, f"{tag}_{look}_{view}.png"), OUT_W, c["loc"], target=c.get("target"),
                     rot=c.get("rot"), ortho=c["ortho"])


if __name__ == "__main__":
    main()
