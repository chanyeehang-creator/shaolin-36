"""Shaolin 36: put a rigged enemy together for Godot (the enemies' assemble.py).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/enemy_assemble.py -- <rigged.fbx> <game.glb> <out.glb>
        [--name enemy_boss] [--fingers-from <other rigged.fbx>] [--sleeves 0.29,0.30] [--chains 3] [--bones 3]
        [--robe 1.15] [--robe-chains 12] [--robe-bones 4]

<rigged.fbx> is Mixamo's download of enemy_model.py's FBX; <game.glb> is enemy_model.py's game file (its texture,
<game>_tone.png, is used; its triangle count must match the rig's).

1. Mixamo's file: its one-frame T-pose take cleared, its centimetre scale and axis turn applied (assemble.load_rig);
   the mesh is named <name>_game and the armature <name>_rig.
2. --fingers-from: a rig made with one of Mixamo's smaller skeletons (the boss came back with 33 bones: the index finger
   only) gets the other rig's finger bones. Both enemies' hands are the same CC0 donor hand (enemy_model.py), so each
   hand of the other rig is fitted onto this one (closest points, turn + shift + scale, repeated until it settles) and its
   finger bones (Thumb, Index, Middle, Ring, Pinky 1-4) are copied over through that fit, replacing this rig's own;
   each vertex of this hand piece takes the weights of the other hand's nearest vertex. The game needs the 65 bones
   (FighterModel.MinBones) for the hand forms.
3. --sleeves <left x>,<right x> (the boss; "none" for a bare arm, <x>:<cuff> for a sleeve ending before the wrist): wide sleeves that hang below the arm. Mixamo glues them to the arm bones (and
   bits to the hips and thigh), so when the arm comes down or forward the hanging cloth swings round with it into a
   stiff flat panel. Each sleeve gets --chains chains of --bones bones (SleeveL0_1 ... SleeveR2_3) hanging straight down
   from the arm's line, side by side along the arm (each hangs from the arm bone over it), and the cloth below the arm
   is weighted onto them: down each chain like the sash strips (assemble.strip_weights), shared between the two nearest
   chains along the arm, faded in from the arm's own weights over the first 5-12 cm below the arm's line, and in from
   the body's own weights over 8 cm past <x> (the sleeve's inner edge: the boss's left sleeve is the end of his
   kasaya and is sewn into the robe's side there). The game turns each chain to hang down (FighterModel) and swings it
   on a spring; rig_check.py does the same hang (no swing).
4. --robe <z> (the boss: a long robe to the shins with no thighs inside it, one hollow double-walled tube from the waist down,
   its lining fused to the shins at the sides). Mixamo glues it to the thigh bones, split down the middle, so in a kick or
   a deep horse stance the whole front half went with one leg and stretched into a flat sheet (the lining, poking through,
   drew black shards). It gets --robe-chains chains of --robe-bones bones (Robe0_1 ... ) round the waist, Robe0 in front then
   round by his left, each hanging from the hips straight from the robe's outside at height <z> (the waist, above the hip
   joints, so a raised thigh lifts the cloth instead of passing over its roots) to its outside at the hem. All the robe's
   cloth goes onto them but the bare shins below its hem (ROBE_LEG, ROBE_SHIN), see robe_weights. (Keeping the robe's
   sides on Mixamo's leg weights instead, like trouser legs, folded it inside out between a thigh swung out and the hanging
   front: two bones 80 degrees apart blended on cloth 10-15 cm off the bone collapse.) The game hangs each chain, swings
   it out of the legs' way and above the floor, and turns the chains at the sides to follow the legs, every pose
   (FighterModel.HangRobe; no springs).
5. Outline width (UV2.x) 1 everywhere; the cloth on chains (robe, sleeves) has its outline shell sunk behind it (UV2's v,
   sink_cloth); one material with the game texture; exported as one GLB: armature + mesh.
Writes <out>_assemble.json beside the GLB.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import assemble as asm  # noqa: E402
import head_swap as hs  # noqa: E402

FINGERS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
SLEEVE_TOP = (0.05, 0.12)   # below the arm's line: arm weights above the first, the sleeve's chains below the second
SLEEVE_INNER = 0.08         # the sleeve's chains fade in over this far past its inner edge (x)
ROBE_TOP = (0.03, 0.12)     # below the robe chains' roots: the hips' own weights above the first, the chains below the second
ROBE_LEG = (0.08, 0.11)     # from a leg's line: the shins below the hem keep their leg weights nearer than the first, the chains past the second
ROBE_SHIN = (0.27, 0.23)    # ...and only below the first height (fully below the second): above it the shins are fused into the robe's lining
ROBE_SMOOTH = 0.03          # robe weights averaged over this radius: its outer wall and lining (1-2 cm apart) move as one
ROBE_ABOVE_ANKLE = 0.03     # the robe starts this far above the ankle joints (the feet stay on the feet)
ARMISH = ("Shoulder", "Arm", "Hand", "Sleeve")   # bones whose cloth is not the robe's


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"name": None, "fingers-from": None, "sleeves": None, "chains": "3", "bones": "3", "robe": None,
            "robe-chains": "12", "robe-bones": "4"}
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
    rig, game, out = (os.path.abspath(p) for p in pos)
    opts["name"] = opts["name"] or os.path.splitext(os.path.basename(game))[0].split("_2026")[0]
    opts["chains"], opts["bones"] = int(opts["chains"]), int(opts["bones"])
    opts["robe-chains"], opts["robe-bones"] = int(opts["robe-chains"]), int(opts["robe-bones"])
    if opts["robe"]:
        opts["robe"] = float(opts["robe"])
    if opts["sleeves"]:
        opts["sleeves"] = [None if x == "none" else tuple(float(v) for v in x.split(":")) for x in opts["sleeves"].split(",")]
    return rig, game, out, opts


def prefix_of(arm):
    b = next(b.name for b in arm.data.bones if b.name.endswith("Hips"))
    return b[: -len("Hips")]


def mesh_verts(obj):
    return asm.world_verts(obj)


def weights(obj, arm):
    """Vertex x bone weight matrix (armature's bone order) and the bone names."""
    names = [b.name for b in arm.data.bones]
    col = {n: i for i, n in enumerate(names)}
    gi = {g.index: g.name for g in obj.vertex_groups}
    W = np.zeros((len(obj.data.vertices), len(names)), np.float64)
    for v in obj.data.vertices:
        for g in v.groups:
            j = col.get(gi.get(g.group))
            if j is not None:
                W[v.index, j] = g.weight
    return W, names


def set_weights(obj, W, names, rows=None):
    """Write W (vertex x bone) back as vertex groups, for the given rows only (all if None)."""
    rows = np.arange(len(W)) if rows is None else rows
    for j, n in enumerate(names):
        vg = obj.vertex_groups.get(n) or obj.vertex_groups.new(name=n)
        col = W[rows, j]
        drop = rows[col <= 1e-4]
        if len(drop):
            vg.remove(drop.tolist())
        keep = col > 1e-4
        for val in np.unique(np.round(col[keep], 4)):
            vg.add(rows[keep][np.round(col[keep], 4) == val].tolist(), float(val), "REPLACE")


# ---------------------------------------------------------------- fingers from another rig

def hand_pieces(obj):
    """{+1: mask, -1: mask}: the two pieces other than the body (the donor hands), by side."""
    lab = hs.part_labels(obj.data)
    v = mesh_verts(obj)
    sizes = np.bincount(lab)
    out = {}
    for i in np.flatnonzero(sizes):
        if i == np.argmax(sizes):
            continue
        m = lab == i
        out[1 if v[m, 0].mean() > 0 else -1] = m
    return out


def umeyama(src, dst):
    """Similarity (s, R, t) with dst ~ s R src + t."""
    ms, md = src.mean(0), dst.mean(0)
    a, b = src - ms, dst - md
    U, S, Vt = np.linalg.svd(b.T @ a / len(src))
    d = np.sign(np.linalg.det(U @ Vt))
    D = np.diag([1, 1, d])
    R = U @ D @ Vt
    s = float(np.trace(np.diag(S) @ D) / (a ** 2).sum(1).mean())
    return s, R, md - s * R @ ms


def fit_hand(src, dst, init=None, iters=60):
    """Fit the other rig's hand points (src) onto this one's (dst): each of dst's points paired with the nearest moved
    src point (this hand may be cut nearer the hand than the other), the far pairs dropped, solved, repeated.
    init: a starting (s, R, t); by default the outer quarters (the fingers) lined up."""
    if init is None:
        side = np.sign(dst[:, 0].mean())
        qs, qd = np.quantile(side * src[:, 0], 0.75), np.quantile(side * dst[:, 0], 0.75)
        init = (1.0, np.eye(3), dst[side * dst[:, 0] > qd].mean(0) - src[side * src[:, 0] > qs].mean(0))
    s, R, t = init
    for _ in range(iters):
        moved = (s * (R @ src.T)).T + t
        kd_s = KDTree(len(moved))
        for i, p in enumerate(moved):
            kd_s.insert(p, i)
        kd_s.balance()
        found = [kd_s.find(p) for p in dst]
        d = np.array([f[2] for f in found])
        ok = d < max(3 * np.median(d), 1e-4)
        s, R, t = umeyama(src[np.array([f[1] for f in found])[ok]], dst[ok])
    moved = (s * (R @ src.T)).T + t
    back = np.array([np.linalg.norm(moved - p, axis=1).min() for p in dst])
    return s, R, t, {"scale": round(s, 4), "turn_deg": round(math.degrees(math.acos(np.clip((np.trace(R) - 1) / 2, -1, 1))), 2),
                     "shift_m": [round(float(x), 4) for x in t], "fit_median_mm": round(1000 * float(np.median(back)), 3),
                     "fit_p95_mm": round(1000 * float(np.quantile(back, 0.95)), 3)}


def mirror(fit):
    """A fit of one hand, mirrored across x = 0 for the other (a start for it)."""
    s, R, t = fit
    M = np.diag([-1.0, 1, 1])
    return s, M @ R @ M, M @ t


def graft_fingers(arm, body, donor_path, rec):
    pre = prefix_of(arm)
    # the other rig, beside this one
    keep = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=donor_path)
    new = [o for o in bpy.data.objects if o not in keep]
    d_arm = next(o for o in new if o.type == "ARMATURE")
    d_body = max((o for o in new if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    for o in new:
        o.animation_data_clear()
    for pb in d_arm.pose.bones:
        pb.matrix_basis.identity()
    asm.select_only(d_arm, d_body, active=d_arm)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    d_pre = prefix_of(d_arm)
    vb, vd = mesh_verts(body), mesh_verts(d_body)
    hb, hd = hand_pieces(body), hand_pieces(d_body)
    Wd, d_names = weights(d_body, d_arm)
    out = {"from": os.path.basename(donor_path), "bones_before": len(arm.data.bones)}
    fits = {}
    for side in (1, -1):
        s, R, t, info = fit_hand(vd[hd[side]], vb[hb[side]])
        if side < 0:                         # also try the left's fit mirrored as the start; keep the closer
            s2, R2, t2, info2 = fit_hand(vd[hd[side]], vb[hb[side]], init=mirror(fits[1]))
            if info2["fit_p95_mm"] < info["fit_p95_mm"]:
                s, R, t, info = s2, R2, t2, info2
        fits[side] = (s, R, t)
        out["left" if side > 0 else "right"] = info
    # bones: drop this rig's finger bones, add the other's through the fit
    sname = lambda side: "Left" if side > 0 else "Right"
    asm.select_only(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    dropped = [b.name for b in eb if any(b.name == f"{pre}{sname(sd)}Hand{f}{j}" for sd in (1, -1) for f in FINGERS for j in range(1, 5))]
    for n in dropped:
        eb.remove(eb[n])
    d_bones = {b.name[len(d_pre):]: b for b in d_arm.data.bones}
    added = []
    for side in (1, -1):
        s, R, t = fits[side]
        T = lambda p: Vector(s * (R @ np.array(p)) + t)
        for f in FINGERS:
            parent = eb[f"{pre}{sname(side)}Hand"]
            for j in range(1, 5):
                short = f"{sname(side)}Hand{f}{j}"
                db = d_bones.get(short)
                if db is None:
                    continue
                b = eb.new(pre + short)
                b.head = T(db.head_local)
                b.tail = T(db.tail_local)
                z = np.array(db.matrix_local.to_3x3().col[2])
                b.align_roll(Vector(R @ z))
                b.parent = parent
                b.use_connect = j > 1 and (b.head - parent.tail).length < 1e-5
                parent = b
                added.append(pre + short)
    bpy.ops.object.mode_set(mode="OBJECT")
    # weights: each vertex of this hand piece takes the other hand's nearest vertex's weights
    Wb2, b_names = weights(body, arm)             # the new finger bones have no groups yet: zero
    col = {n: i for i, n in enumerate(b_names)}
    for side in (1, -1):
        s, R, t = fits[side]
        di = np.flatnonzero(hd[side])
        moved = (s * (R @ vd[di].T)).T + t
        kd = KDTree(len(moved))
        for i, p in enumerate(moved):
            kd.insert(p, i)
        kd.balance()
        rows = np.flatnonzero(hb[side])
        far = []
        for r in rows:
            _, i, dist = kd.find(vb[r])
            far.append(dist)
            Wb2[r] = 0
            for j, n in enumerate(d_names):
                w = Wd[di[i], j]
                if w > 1e-4:
                    Wb2[r, col[pre + n[len(d_pre):]]] = w
        out[("left" if side > 0 else "right") + "_weights_nearest_mm_p95"] = round(1000 * float(np.quantile(far, 0.95)), 3)
    rows = np.flatnonzero(hb[1] | hb[-1])
    for n in dropped:                               # the old finger groups go
        g = body.vertex_groups.get(n)
        if g is not None:
            body.vertex_groups.remove(g)
    set_weights(body, Wb2, b_names, rows)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    out.update({"bones_dropped": len(dropped), "bones_added": len(added), "bones_after": len(arm.data.bones)})
    rec["fingers"] = out


# ---------------------------------------------------------------- sleeves

def arm_line(arm, side):
    """The arm's line from the shoulder joint to the wrist (world points), and which bone each stretch belongs to."""
    pre = prefix_of(arm)
    s = "Left" if side > 0 else "Right"
    B = lambda n: arm.data.bones[pre + s + n]
    pts = [np.array(B("Arm").head_local), np.array(B("ForeArm").head_local), np.array(B("Hand").head_local)]
    return np.array(pts), [pre + s + "Arm", pre + s + "ForeArm"]


def line_at(pts, sx, side):
    """y, z of the arm's line at x (side-relative), clamped to its ends."""
    xs = side * pts[:, 0]
    return np.interp(sx, xs, pts[:, 1]), np.interp(sx, xs, pts[:, 2])


def sleeve_region(body, arm, side, x_in, cuff=None):
    """The cloth below the arm, past x_in, joined to the far end of the sleeve (the hanging part only)."""
    v = mesh_verts(body)
    pts, _ = arm_line(arm, side)
    sx = side * v[:, 0]
    _, zl = line_at(pts, sx, side)
    wrist = side * pts[2, 0] if cuff is None else cuff - 0.02
    cand = (sx > x_in - 0.02) & (sx < wrist + 0.02) & (v[:, 2] < zl - 0.03) & (v[:, 2] > 0.35)
    hands = hand_pieces(body)
    cand &= ~(hands[1] | hands[-1])
    # keep the part joined (through candidates) to the sleeve's outer half
    me = body.data
    ev = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    a, b = ev[0::2], ev[1::2]
    ok = cand[a] & cand[b]
    a, b = a[ok], b[ok]
    seen = cand & (sx > 0.5 * (x_in + wrist))
    while True:
        grow = seen.copy()
        grow[b[seen[a]]] = True
        grow[a[seen[b]]] = True
        if grow.sum() == seen.sum():
            break
        seen = grow
    return seen


def sleeve_chains(arm, body, side, x_in, region, n_chains, n_bones):
    v = mesh_verts(body)[region]
    pts, bone_names = arm_line(arm, side)
    sx = side * v[:, 0]
    lo, hi = max(x_in, float(sx.min())), float(sx.max())
    xs = lo + (hi - lo) * (np.arange(n_chains) + 0.5) / n_chains
    half = 0.5 * (hi - lo) / n_chains
    elbow = side * pts[1, 0]
    s = "L" if side > 0 else "R"
    asm.select_only(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    chains = []
    for c, x in enumerate(xs):
        band = v[np.abs(sx - x) < max(half, 0.02)]
        yl, zl = line_at(pts, np.array([x]), side)
        z_top, z_bot = float(zl[0]), float(np.quantile(band[:, 2], 0.02))
        zs = np.linspace(z_top, z_bot, n_bones + 1)
        parent = eb[bone_names[0] if x < elbow else bone_names[1]]
        names = []
        for j in range(n_bones):
            b = eb.new(f"Sleeve{s}{c}_{j + 1}")
            b.head = Vector((side * x, float(yl[0]), zs[j]))
            b.tail = Vector((side * x, float(yl[0]), zs[j + 1]))
            b.align_roll(Vector((0, -1, 0)))
            b.parent = parent
            b.use_connect = j > 0
            parent = b
            names.append(b.name)
        chains.append((float(x), names, z_top, z_bot))
    bpy.ops.object.mode_set(mode="OBJECT")
    return chains


def sleeve_weights(body, arm, side, x_in, region, chains):
    W, names = weights(body, arm)
    v = mesh_verts(body)
    pts, _ = arm_line(arm, side)
    rows = np.flatnonzero(region)
    vv = v[rows]
    sx = side * vv[:, 0]
    _, zl = line_at(pts, sx, side)
    depth = zl - vv[:, 2]
    smooth = lambda t: (lambda u: u * u * (3 - 2 * u))(np.clip(t, 0, 1))
    share = smooth((depth - SLEEVE_TOP[0]) / (SLEEVE_TOP[1] - SLEEVE_TOP[0])) * smooth((sx - x_in) / SLEEVE_INNER)
    # Cloth below the arm that Mixamo glued to the arm itself (the boss, near his left sleeve's inner edge) goes onto the
    # chains wholly: left on the arm it stood up in a spike with the arm turned in behind the back (2026-12-24).
    on_arm = W[rows][:, [i for i, n in enumerate(names) if n.endswith(("Arm", "Hand"))]].sum(1)
    share = share + (1 - share) * np.clip(on_arm, 0, 1) * smooth((depth - 0.08) / 0.10)
    cx = np.array([c[0] for c in chains])
    # along the arm: shared between the two nearest chains
    across = np.zeros((len(rows), len(chains)))
    f = np.clip(np.interp(sx, cx, np.arange(len(chains))), 0, len(chains) - 1)
    i0 = np.minimum(np.floor(f).astype(int), max(len(chains) - 2, 0))
    tt = f - i0
    across[np.arange(len(rows)), i0] = 1 - tt
    if len(chains) > 1:
        across[np.arange(len(rows)), i0 + 1] += tt
    col = {n: i for i, n in enumerate(names)}
    new = W[rows] * (1 - share)[:, None]
    for c, (x, bn, z_top, z_bot) in enumerate(chains):
        t = np.clip((z_top - vv[:, 2]) / (z_top - z_bot), 0, 1)
        nb = len(bn)
        pos = t * nb - 0.5
        w = np.stack([np.clip(1 - np.abs(pos - j), 0, 1) for j in range(nb)], 1)
        w[pos < 0, 0] = 1
        w[pos > nb - 1, nb - 1] = 1
        w /= w.sum(1, keepdims=True)
        for j, n in enumerate(bn):
            new[:, col[n]] += share * across[:, c] * w[:, j]
    new /= np.maximum(new.sum(1, keepdims=True), 1e-9)
    W[rows] = new
    set_weights(body, W, names, rows)
    return {"vertices": int(len(rows)), "fully_on_chains": int((share > 0.999).sum()),
            "x_range": [round(float(sx.min()), 3), round(float(sx.max()), 3)],
            "z_range": [round(float(vv[:, 2].min()), 3), round(float(vv[:, 2].max()), 3)]}


# ---------------------------------------------------------------- the long robe

def smooth(t):
    u = np.clip(t, 0, 1)
    return u * u * (3 - 2 * u)


def leg_lines(arm):
    """Each leg's line at rest: hip joint, knee, ankle (world points)."""
    pre = prefix_of(arm)
    return [np.array([np.array(arm.data.bones[pre + s + n].head_local) for n in ("UpLeg", "Leg", "Foot")])
            for s in ("Left", "Right")]


def leg_distance(v, lines):
    """Each point's level distance from the nearer leg's line at its height (above the hip joint, from the joint)."""
    best = np.full(len(v), np.inf)
    for pts in lines:
        z = pts[::-1, 2]
        x, y = np.interp(v[:, 2], z, pts[::-1, 0]), np.interp(v[:, 2], z, pts[::-1, 1])
        best = np.minimum(best, np.hypot(v[:, 0] - x, v[:, 1] - y))
    return best


def robe_axis(arm):
    """The robe's middle (the hips joint's x, y) and each point's angle round it: 0 in front (-y), +90 degrees his left (+x)."""
    pre = prefix_of(arm)
    return np.array(arm.data.bones[pre + "Hips"].head_local)[:2]


def angles(v, mid):
    rel = v[:, :2] - mid
    return np.arctan2(rel[:, 0], -rel[:, 1]), np.hypot(rel[:, 0], rel[:, 1])


def robe_region(body, arm, z_top, W, names):
    """The robe: the body below the chains' roots and above the ankles, not the hands, arms or sleeves."""
    v = mesh_verts(body)
    hands = hand_pieces(body)
    armish = sum(W[:, j] for j, n in enumerate(names) if any(k in n for k in ARMISH))
    ankle = max(line[2, 2] for line in leg_lines(arm))
    return (v[:, 2] < z_top) & (v[:, 2] > ankle + ROBE_ABOVE_ANKLE) & ~(hands[1] | hands[-1]) & (armish < 0.02)


def robe_chains(arm, body, region, leg, z_top, n_chains, n_bones):
    """Chains round the waist (0 in front, then round by his left), each straight from the robe's outside at the roots' height
    to its outside at the hem, hanging from the hips."""
    v = mesh_verts(body)
    mid = robe_axis(arm)
    phi, r = angles(v, mid)
    cloth = region & (leg < 0.5)                 # the robe's own cloth, not the shins below it
    pre = prefix_of(arm)
    asm.select_only(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    chains = []
    for c in range(n_chains):
        a = 2 * math.pi * c / n_chains
        da = (phi - a + math.pi) % (2 * math.pi) - math.pi
        sector = np.abs(da) < math.pi / n_chains
        sec = cloth & sector if (cloth & sector).sum() >= 20 else region & sector
        top = sec & (np.abs(v[:, 2] - z_top) < 0.05)
        r_top = float(np.quantile(r[top], 0.9)) if top.any() else float(np.quantile(r[sec], 0.5))
        z_bot = float(np.quantile(v[sec, 2], 0.02))
        bot = sec & (v[:, 2] < z_bot + 0.06)
        r_bot = float(np.quantile(r[bot], 0.9))
        out = np.array([math.sin(a), -math.cos(a)])
        p_top = np.array([*(mid + r_top * out), z_top])
        p_bot = np.array([*(mid + r_bot * out), z_bot])
        parent = eb[pre + "Hips"]
        names = []
        for j in range(n_bones):
            b = eb.new(f"Robe{c}_{j + 1}")
            b.head = Vector(p_top + (p_bot - p_top) * j / n_bones)
            b.tail = Vector(p_top + (p_bot - p_top) * (j + 1) / n_bones)
            b.align_roll(Vector((*out, 0.0)))
            b.parent = parent
            b.use_connect = j > 0
            parent = b
            names.append(b.name)
        chains.append((a, names, z_top, z_bot, r_top, r_bot))
    bpy.ops.object.mode_set(mode="OBJECT")
    return chains


def robe_weights(body, arm, region, leg, chains):
    """The robe's cloth onto its chains: round the waist shared between the two nearest chains, down each chain like the sash
    strips, faded in from the hips' own weights below the roots (ROBE_TOP) and out again onto the bare shins below the hem
    (leg: their share kept on Mixamo's leg weights); then averaged over ROBE_SMOOTH so the robe's outer wall and its lining, a
    centimetre or two apart, get the same weights and can't cross (the lining's back drew black shards)."""
    W, names = weights(body, arm)
    v = mesh_verts(body)
    rows = np.flatnonzero(region)
    vv = v[rows]
    phi, _ = angles(vv, robe_axis(arm))
    z_top = chains[0][2]
    n = len(chains)
    on = smooth((z_top - vv[:, 2] - ROBE_TOP[0]) / (ROBE_TOP[1] - ROBE_TOP[0])) * (1 - leg[rows])
    f = (phi % (2 * math.pi)) / (2 * math.pi / n)
    i0 = np.floor(f).astype(int) % n
    i1 = (i0 + 1) % n
    t = f - np.floor(f)
    col = {nm: i for i, nm in enumerate(names)}
    new = W[rows] * (1 - on)[:, None]
    for c, (a, bn, zt, zb, _, _) in enumerate(chains):
        share = np.where(i0 == c, 1 - t, 0) + np.where(i1 == c, t, 0)
        down = np.clip((zt - vv[:, 2]) / (zt - zb), 0, 1)
        nb = len(bn)
        pos = down * nb - 0.5
        w = np.stack([np.clip(1 - np.abs(pos - j), 0, 1) for j in range(nb)], 1)
        w[pos < 0, 0] = 1
        w[pos > nb - 1, nb - 1] = 1
        w /= w.sum(1, keepdims=True)
        for j, nm in enumerate(bn):
            new[:, col[nm]] += on * share * w[:, j]
    # the outer wall and the lining as one
    kd = KDTree(len(rows))
    for i, p in enumerate(vv):
        kd.insert(p, i)
    kd.balance()
    sm = np.empty_like(new)
    sigma = ROBE_SMOOTH / 2
    for i, p in enumerate(vv):
        near = kd.find_range(p, ROBE_SMOOTH)
        idx = np.array([k for _, k, _ in near])
        g = np.exp(-(np.array([d for _, _, d in near]) / sigma) ** 2)
        sm[i] = g @ new[idx] / g.sum()
    sm /= np.maximum(sm.sum(1, keepdims=True), 1e-9)
    W[rows] = sm
    set_weights(body, W, names, rows)
    robe_cols = [col[nm] for c in chains for nm in c[1]]
    on_chains = sm[:, robe_cols].sum(1)
    return {"vertices": int(len(rows)), "fully_on_chains": int((on_chains > 0.999).sum()),
            "following_the_legs": int((on_chains < 0.001).sum()),
            "chains": [{"angle_deg": round(math.degrees(a), 1), "bones": bn, "top_z": round(zt, 3), "bottom_z": round(zb, 3),
                        "top_r": round(rt, 3), "bottom_r": round(rb, 3)} for a, bn, zt, zb, rt, rb in chains]}


def sink_cloth(body, arm):
    """The cloth on chains (robe, sleeves) gets its outline shell sunk behind it along the line of sight (UV2's v: the share on
    the chains; ink_outline.gdshader's sink, FighterModel.ClothSink deep). Its outer wall and lining lie a centimetre or two
    apart, and where the cloth bends hard one layer's shell showed in front of the other as black patches; sunk, the shell
    still edges the silhouette (sinking along the line of sight doesn't move it on screen)."""
    W, names = weights(body, arm)
    cloth = np.clip(sum(W[:, j] for j, n in enumerate(names) if n.startswith(("Robe", "Sleeve"))), 0, 1)
    me = body.data
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    lay = me.uv_layers["outline_width"]
    uv = np.empty(len(lv) * 2, np.float32)
    lay.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    uv[:, 1] = cloth[lv]
    lay.data.foreach_set("uv", uv.ravel())
    return int((cloth > 0.5).sum())


def main():
    rig_path, game_path, out, o = parse()
    arm, body, take = asm.load_rig(rig_path)
    name = o["name"]
    body.name = body.data.name = f"{name}_game"
    arm.name = f"{name}_rig"
    game = asm.load_game(game_path)
    gmesh = max(game.values(), key=lambda ob: len(ob.data.vertices))
    tr = lambda ob: sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if abs(tr(body) - tr(gmesh)) > 0.01 * tr(gmesh):
        raise SystemExit(f"the rigged body ({tr(body)} triangles) is not this game file's ({tr(gmesh)}): its texture "
                         "layout won't match. Rig the FBX that enemy_model.py made from this game file.")
    for ob in game.values():
        bpy.data.objects.remove(ob, do_unlink=True)
    rec = {"rig": os.path.basename(rig_path), "game": os.path.basename(game_path), "name": name, "take_cleared": take,
           "bones_from_mixamo": len(arm.data.bones)}
    if o["fingers-from"]:
        graft_fingers(arm, body, os.path.abspath(o["fingers-from"]), rec)
    if o["sleeves"]:
        rec["sleeves"] = {}
        for side, ends in zip((1, -1), o["sleeves"]):
            if ends is None:                     # (the skillful enemy: one sleeve, his left)
                continue
            x_in = ends[0]
            region = sleeve_region(body, arm, side, *ends)
            chains = sleeve_chains(arm, body, side, x_in, region, o["chains"], o["bones"])
            info = sleeve_weights(body, arm, side, x_in, region, chains)
            info["chains"] = [{"x": round(x, 3), "bones": bn, "top_z": round(zt, 3), "bottom_z": round(zb, 3)}
                              for x, bn, zt, zb in chains]
            rec["sleeves"]["left" if side > 0 else "right"] = info
    if o["robe"]:
        W, names = weights(body, arm)
        region = robe_region(body, arm, o["robe"], W, names)
        vb = mesh_verts(body)
        leg = (1 - smooth((leg_distance(vb, leg_lines(arm)) - ROBE_LEG[0]) / (ROBE_LEG[1] - ROBE_LEG[0]))) \
            * smooth((ROBE_SHIN[0] - vb[:, 2]) / (ROBE_SHIN[0] - ROBE_SHIN[1]))
        chains = robe_chains(arm, body, region, leg, o["robe"], o["robe-chains"], o["robe-bones"])
        rec["robe"] = robe_weights(body, arm, region, leg, chains)
    asm.outline_uv2(body, np.ones(len(body.data.vertices), np.float32))
    if o["robe"] or o["sleeves"]:
        rec["outline_sunk_vertices"] = sink_cloth(body, arm)
    mat = asm.game_material(os.path.splitext(game_path)[0] + "_tone.png")
    mat.name = f"{name}_game"
    body.data.materials.clear()
    body.data.materials.append(mat)
    W, _ = weights(body, arm)
    rec["bones"] = len(arm.data.bones)
    rec["unweighted_vertices"] = int((W.sum(1) < 1e-4).sum())
    rec["weight_sum_range"] = [round(float(W.sum(1).min()), 3), round(float(W.sum(1).max()), 3)]
    asm.select_only(arm, body, active=arm)
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_animations=False,
                              export_skins=True, export_image_format="AUTO")
    rec["glb_mb"] = round(os.path.getsize(out) / 1e6, 2)
    rec["triangles"] = tr(body)
    print("ASSEMBLE", json.dumps(rec))
    with open(os.path.splitext(out)[0] + "_assemble.json", "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)


if __name__ == "__main__":
    main()
