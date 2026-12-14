"""Turns frames of a Mixamo clip into poses.csv keys for the mannequin (and so the 3D model), from mixamo_dump.py's JSON.

The game never plays the clip. We take a few frames of it (Chan: fewer keys, closer to a 2D illustration) and write them as
key poses; the game's own timing and easing play them. The angles are solved from the clip's real 3D joints, so flips, rolls
and turns don't depend on reading pictures.

  python -B scripts/mixamo_keys.py sheet getting_up_2 [0,8,16,24]      numbered frames: the clip (blue) and our figure (red),
                                                                       side and front -> art-source/mixamo/work/<clip>_sheet.png
  python -B scripts/mixamo_keys.py keys getting_up_2 16=rise@30 24=rise@50 [--face last|first|move] [--mirror]
                                                                       poses.csv rows for those frames, named as given

  python -B scripts/mixamo_keys.py block game/data/poses.csv [--write]
                                                                       the fight walk (WALK_CLIPS below), the jog, the run, its
                                                                       stop and the natural rise (BLOCKS): print them, or replace
                                                                       their block in poses.csv

  --face: which way the clip's "forward" is taken from: the pelvis at its last frame (default: a get-up ends facing the
  opponent), its first, or the way the hips travel (runs). --mirror swaps left and right.

How the angles are found (pose_fk.py's conventions, game axes x right, y up, z back):
  - the pelvis: upright (within 45 degrees) it is the hips' yaw alone, the rest of its tilt left to the waist and legs; tipped
    further (lying, rolling) it is the body's turn (yaw, then pitch, then the hips' yaw corkscrewing along the body);
  - the waist bends to the line from the hips to the upper spine; the chest and head take what is left of their own turn
    (in the jog, the run and its stop the head is then levelled: LEVEL_HEAD below);
  - each arm and leg points its upper bone along the clip's, its elbow or knee bends as much, and its twist puts that bend in
    the same plane (a straight leg's twist follows its toes; a straight arm's takes the least yaw and roll);
  - standing, a foot off the floor gets its lift in the knee's roll (cm), as the walk and jog keys do.
Hands come out relaxed with a straight wrist: shape them in the hand studio.
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, os.path.join(ROOT, ".claude", "skills", "pose-from-reference", "scripts"))
import pose_fk  # noqa: E402

WORK = os.path.join(ROOT, "art-source", "mixamo", "work")
D, R2D = math.radians, math.degrees
UPRIGHT = 45  # degrees: a pelvis tipped further than this is a turned-over body


# ---- small vector maths (no numpy on this machine) ----
def sub(a, b): return [a[i] - b[i] for i in range(3)]
def add(a, b): return [a[i] + b[i] for i in range(3)]
def mul(a, k): return [x * k for x in a]
def dot(a, b): return sum(a[i] * b[i] for i in range(3))
def cross(a, b): return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]
def length(a): return math.sqrt(dot(a, a))
def unit(a):
    n = length(a)
    return [x / n for x in a] if n > 1e-9 else [0.0, 0.0, 0.0]
def mm(a, b): return [[sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
def mv(a, v): return [sum(a[i][k] * v[k] for k in range(3)) for i in range(3)]
def tr(a): return [[a[j][i] for j in range(3)] for i in range(3)]
def cols(c0, c1, c2): return [[c0[i], c1[i], c2[i]] for i in range(3)]
def col(m, j): return [m[0][j], m[1][j], m[2][j]]
def ry(a): return pose_fk.ry(a)
def wrap(a):
    while a > 180: a -= 360
    while a <= -180: a += 360
    return a


def angle(a, b):
    return R2D(math.acos(max(-1.0, min(1.0, dot(unit(a), unit(b))))))


def yxz(m):
    """Godot's YXZ Euler angles (degrees) of a turn: m = Ry(y) Rx(x) Rz(z). Both solutions."""
    x = math.asin(max(-1.0, min(1.0, -m[1][2])))
    if abs(math.cos(x)) > 1e-6:
        y, z = math.atan2(m[0][2], m[2][2]), math.atan2(m[1][0], m[1][1])
    else:
        y, z = math.atan2(-m[2][0], m[0][0]), 0.0
    a = (R2D(x), R2D(y), R2D(z))
    b = (wrap(180 - a[0]), wrap(a[1] + 180), wrap(a[2] + 180))
    return a, b


def yxy(m):
    """m = Ry(a) Rx(b) Ry(c) (degrees), b in 0..180, and the other solution (a+180, -b, c+180)."""
    b = math.acos(max(-1.0, min(1.0, m[1][1])))
    if math.sin(b) > 1e-6:
        a, c = math.atan2(m[0][1], m[2][1]), math.atan2(m[1][0], -m[1][2])
    else:
        a, c = math.atan2(m[0][2], m[0][0]), 0.0
    one = (R2D(a), R2D(b), R2D(c))
    return one, (wrap(one[0] + 180), -one[1], wrap(one[2] + 180))


# ---- the clip ----
M = [[-1, 0, 0], [0, 0, 1], [0, 1, 0]]  # Blender world (Z up, the rest pose facing -Y) -> game (x right, y up, z back)


def load(name):
    path = name if name.endswith(".json") else os.path.join(WORK, name + ".json")
    d = json.load(open(path, encoding="utf-8"))
    g = lambda v: [-v[0], v[2], v[1]]
    gr = lambda r: mm(mm(M, r), tr(M))
    for f in d["frames"]:
        f["pos"] = {k: g(v) for k, v in f["pos"].items()}
        f["rot"] = {k: gr(v) for k, v in f["rot"].items()}
    d["rest"]["pos"] = {k: g(v) for k, v in d["rest"]["pos"].items()}
    rp = d["rest"]["pos"]
    # Size: our legs (thigh + shin) over the clip's, so lengths and speeds come out in our cm.
    legs = length(sub(rp["RightLeg"], rp["RightUpLeg"])) + length(sub(rp["RightFoot"], rp["RightLeg"]))
    d["scale"] = (pose_fk.THIGH + pose_fk.SHIN) / legs
    return d


def heading(f):
    """The pelvis's facing (degrees, Godot yaw: 0 = facing -z)."""
    fwd = mul(col(f["rot"]["Hips"], 2), -1)
    return R2D(math.atan2(-fwd[0], -fwd[2]))


def travel(d):
    """Hips travel over the whole clip, cm in our size (x, z), and its heading (degrees)."""
    a, b = d["frames"][0]["pos"]["Hips"], d["frames"][-1]["pos"]["Hips"]
    v = sub(b, a)
    return [v[0] * 100 * d["scale"], v[2] * 100 * d["scale"]], R2D(math.atan2(-v[0], -v[2]))


def facing_of(d, how):
    if how == "first":
        return heading(d["frames"][0])
    if how == "move":
        return travel(d)[1]
    return heading(d["frames"][-1])


def turned(f, yaw):
    """The frame turned by -yaw about the vertical (its forward made -z)."""
    R = ry(D(-yaw))
    return {"pos": {k: mv(R, v) for k, v in f["pos"].items()}, "rot": {k: mm(R, v) for k, v in f["rot"].items()}}


def mirrored(f):
    """Left and right swapped (x flipped)."""
    S = [[-1, 0, 0], [0, 1, 0], [0, 0, 1]]
    sw = lambda k: k.replace("Left", "#").replace("Right", "Left").replace("#", "Right")
    return {"pos": {sw(k): [-v[0], v[1], v[2]] for k, v in f["pos"].items()},
            "rot": {sw(k): mm(mm(S, v), S) for k, v in f["rot"].items()}}


# ---- solving one frame ----
def _limb_turn(upper, lower, bend, sign, plane_from=None, knee=False):
    """The 3x3 turn of an arm or leg (local bone pointing -y) whose upper bone runs along `upper` and whose elbow/knee bends
    `bend` degrees toward `lower`. Arms bend toward local -z, knees toward +z. Returns the chosen (pitch, yaw, roll)."""
    u = unit(upper)
    c1 = mul(u, -1)
    c2 = None
    if bend > 12:
        k = D(bend)
        # arm: R(0,-cos,-sin) = f ; knee: R(0,-cos,+sin) = s
        v = sub(mul(u, math.cos(k)), unit(lower)) if not knee else sub(unit(lower), mul(u, math.cos(k)))
        c2 = unit(mul(v, 1 / math.sin(k)))
    if plane_from is not None and (c2 is None or bend < 25):
        # A straight leg: its toes point local -z.
        t = unit(plane_from)
        p = unit(sub(t, mul(u, dot(t, u))))
        foot = mul(p, -1)
        if c2 is None:
            c2 = foot
        else:
            w = (bend - 12) / 13
            c2 = unit(add(mul(c2, w), mul(foot, 1 - w)))
    best = None
    if c2 is None:
        # A straight arm: twist it the way that needs the least yaw and roll.
        base_c2 = unit(cross([1, 0, 0], c1)) if abs(c1[0]) < 0.9 else unit(cross([0, 0, 1], c1))
        cands = []
        for psi in range(0, 360, 5):
            r = D(psi)
            # rotate base_c2 round c1 by psi
            c2r = add(mul(base_c2, math.cos(r)), mul(cross(c1, base_c2), math.sin(r)))
            cands.append(c2r)
    else:
        cands = [c2]
    for c2c in cands:
        c2c = unit(sub(c2c, mul(c1, dot(c2c, c1))))
        c0 = cross(c1, c2c)
        R = cols(c0, c1, c2c)
        for e in yxz(R):
            p, y, r = e[0], e[1] * sign, e[2] * sign
            cost = abs(y) + abs(r) + (0 if -70 <= p <= 200 else 400)
            if best is None or cost < best[0]:
                best = (cost, p, y, r)
    return best[1:]


def solve(f, prev=None, level_head=False, legs_yaw=None):
    """
    One clip frame (game axes, turned to face -z) -> {joint: [pitch, yaw, roll]} in poses.csv's terms. level_head: the head
    looks straight ahead, level (its turn and tilt as the clip's), whatever the lean of the body under it. legs_yaw (upright
    only): the legs hang from a hips turned this far (degrees, the game's own hips yaw) instead of the clip's pelvis, so they
    keep the clip's own directions under another upper body (the fight walk on the stance).
    """
    pos, rot = f["pos"], f["rot"]
    P = rot["Hips"]
    up = col(P, 1)
    out = {}
    tilt = angle(up, [0, 1, 0])
    if tilt < UPRIGHT:
        fwd = mul(col(P, 2), -1)
        yaw = R2D(math.atan2(-fwd[0], -fwd[2]))
        H = ry(D(yaw))
        out["body"] = [0, 0, 0]
        hips_yaw = yaw
    else:
        sols = yxy(P)
        if prev is not None and "body" in prev:
            pb, ph = prev["body"], prev["hips"][1]
            key = lambda s: abs(wrap(s[0] - pb[1])) + abs(wrap(-s[1] - pb[0])) + abs(wrap(s[2] - ph))
        else:
            key = lambda s: abs(s[2]) + abs(s[0]) * 0.5
        a, b, c = min(sols, key=key)
        out["body"] = [-b, a, 0]
        hips_yaw = c
        H = P
    Ht = tr(H)
    # The waist: bent to the line from the hips to the middle of the spine.
    v = mv(Ht, unit(sub(pos["Spine1"], pos["Hips"])))
    hr = R2D(math.asin(max(-1, min(1, v[0]))))
    hp = R2D(math.atan2(-v[2], v[1]))
    out["hips"] = [hp, hips_yaw, hr]
    W = mm(H, pose_fk.E(-hp, 0, -hr))
    # Chest and head: pointed along the clip's own joints (the neck, the top of the head), twisted as the clip's bones are.
    # (The upper spine bone turns further than the line through the joints on a curved back, so its turn alone bends too far.)
    def framed(up_v, turn):
        u = unit(up_v)
        r = unit(sub(col(turn, 0), mul(u, dot(col(turn, 0), u))))
        return cols(r, u, cross(r, u))
    # Our neck sits CHEST_Y up the waist and SHOULDER_H up the chest: aim the chest so the two together run from the hips to
    # the clip's neck (its lower back is much longer than our 8 cm waist).
    to_neck = mul(unit(sub(pos["Neck"], pos["Hips"])), pose_fk.CHEST_Y + pose_fk.SHOULDER_H)
    C_t = framed(sub(to_neck, mul(col(W, 1), pose_fk.CHEST_Y)), rot["Spine2"])
    cx, cy, cz = min(yxz(mm(tr(W), C_t)), key=lambda e: abs(e[0]) + abs(e[1]) + abs(e[2]))
    out["chest"] = [-cx, cy, -cz]
    C = mm(W, pose_fk.E(cx, cy, cz))
    Hd_t = framed(sub(pos["HeadTop_End"], pos["Head"]), rot["Head"])
    if level_head:
        # Its pitch in the world taken out (the stance's level face), keeping its turn and tilt: the face looks ahead.
        _, wy, wz = min(yxz(Hd_t), key=lambda e: abs(e[0]) + abs(e[1]) + abs(e[2]))
        Hd_t = pose_fk.E(0, wy, wz)
    hx, hy, hz = min(yxz(mm(tr(C), Hd_t)), key=lambda e: abs(e[0]) + abs(e[1]) + abs(e[2]))
    out["head"] = [-hx, hy, -hz]
    Ct = tr(C)
    Lt = tr(ry(D(legs_yaw))) if legs_yaw is not None and tilt < UPRIGHT else Ht
    for s, sign, side in (("r", 1, "Right"), ("l", -1, "Left")):
        u = mv(Ct, sub(pos[side + "ForeArm"], pos[side + "Arm"]))
        fa = mv(Ct, sub(pos[side + "Hand"], pos[side + "ForeArm"]))
        e = angle(u, fa)
        out["arm_" + s] = list(_limb_turn(u, fa, e, sign))
        out["elbow_" + s] = [e, 0, 0]
        t = mv(Lt, sub(pos[side + "Leg"], pos[side + "UpLeg"]))
        sh = mv(Lt, sub(pos[side + "Foot"], pos[side + "Leg"]))
        toe = mv(Lt, sub(pos[side + "ToeBase"], pos[side + "Foot"]))
        k = angle(t, sh)
        out["leg_" + s] = list(_limb_turn(t, sh, k, sign, plane_from=toe, knee=True))
        out["knee_" + s] = [k, 0, 0]
    return out


def foot_lifts(d, f):
    """Standing: each foot's sole above the lower one, cm in our size (a knee's roll)."""
    sole = {s: min(f["pos"][side + "Foot"][1], f["pos"][side + "ToeBase"][1]) for s, side in (("r", "Right"), ("l", "Left"))}
    low = min(sole.values())
    return {s: (sole[s] - low) * 100 * d["scale"] for s in sole}


def pose_of(d, index, face="last", mirror=False, prev=None, lifts=True, level_head=False):
    """Frame `index` of clip d as a poses.csv pose (ints)."""
    f = turned(d["frames"][index], facing_of(d, face))
    if mirror:
        f = mirrored(f)
    p = {j: [int(round(v)) for v in a] for j, a in solve(f, prev, level_head).items()}
    if lifts and not any(v % 360 for v in p["body"]):
        # Standing: the higher foot's lift (a knee's roll, cm) is how far above the other our own legs put it with the clip's
        # bends, so the game's foot levelling keeps those bends instead of pulling that foot down to the floor.
        knees = {"r": p["knee_r"][0], "l": p["knee_l"][0]}
        y = {s: pose_fk._foot_y(p, knees, s) for s in "rl"}
        hi, lo = ("r", "l") if y["r"] > y["l"] else ("l", "r")
        lift = round((y[hi] - y[lo]) * 100)
        if lift >= 2:
            p["knee_" + hi][2] = min(pose_fk.MAX_STEP_LIFT, lift)
    return p


def rows(name, pose, hand="relaxed"):
    order = ("body", "hips", "chest", "head", "arm_r", "elbow_r", "arm_l", "elbow_l", "leg_r", "knee_r", "leg_l", "knee_l")
    out = []
    for j in order:
        a = pose.get(j, [0, 0, 0])
        if j == "body" and not any(a):
            continue
        out.append(f"{name},{j},{a[0]},{a[1]},{a[2]}")
    out.append(f"{name},hand_r,0,0,0,{hand}")
    out.append(f"{name},hand_l,0,0,0,{hand}")
    return out


# ---- checking: the clip's joints next to ours ----
def clip_marks(d, f):
    """The clip's landmarks in our cm (fwd, up, side), hips over the origin, floor at 0."""
    s = d["scale"] * 100
    hips = f["pos"]["Hips"]
    low = min(v[1] for v in f["pos"].values())
    m = lambda v: (-(v[2] - hips[2]) * s, (v[1] - low) * s, (v[0] - hips[0]) * s)
    out = {"hips": m(hips), "head": m(f["pos"]["HeadTop_End"]), "neck": m(f["pos"]["Neck"]), "belly": m(f["pos"]["Spine1"])}
    for s_, side in (("r", "Right"), ("l", "Left")):
        out["sh_" + s_] = m(f["pos"][side + "Arm"])
        out["el_" + s_] = m(f["pos"][side + "ForeArm"])
        out["hand_" + s_] = m(f["pos"][side + "Hand"])
        out["knee_" + s_] = m(f["pos"][side + "Leg"])
        out["foot_" + s_] = m(f["pos"][side + "Foot"])
        out["toe_" + s_] = m(f["pos"][side + "ToeBase"])
    return out


BONES = [("hips", "belly"), ("belly", "neck"), ("neck", "head"), ("neck", "sh_r"), ("neck", "sh_l"),
         ("sh_r", "el_r"), ("el_r", "hand_r"), ("sh_l", "el_l"), ("el_l", "hand_l"),
         ("hips", "knee_r"), ("knee_r", "foot_r"), ("foot_r", "toe_r"), ("hips", "knee_l"), ("knee_l", "foot_l"), ("foot_l", "toe_l")]


def sheet(d, frames, out, face="last", mirror=False):
    from PIL import Image, ImageDraw
    W_, H_ = 260, 260
    img = Image.new("RGB", (W_ * 4, H_ * len(frames) + 30), "white")
    dr = ImageDraw.Draw(img)
    titles = ["clip side", "ours side", "clip front", "ours front"]
    for i, t in enumerate(titles):
        dr.text((i * W_ + 8, 8), t, fill="black")
    prev = None
    for row, idx in enumerate(frames):
        f = turned(d["frames"][idx], facing_of(d, face))
        if mirror:
            f = mirrored(f)
        p = pose_of(d, idx, face, mirror, prev)
        prev = p
        ours = pose_fk.marks(p)
        mine = clip_marks(d, f)
        y0 = 30 + row * H_
        for c, (marks, view, colr) in enumerate(((mine, "side", "royalblue"), (ours, "side", "firebrick"),
                                                  (mine, "front", "royalblue"), (ours, "front", "firebrick"))):
            ox, oy = c * W_ + W_ // 2, y0 + H_ - 20
            k = 1.15
            px = lambda v: (ox + (v[0] if view == "side" else v[2]) * k, oy - v[1] * k)
            dr.line([(c * W_ + 5, oy), (c * W_ + W_ - 5, oy)], fill=(200, 200, 200))
            for a, b in BONES:
                if a in marks and b in marks:
                    w = 4 if a.endswith("_r") or b.endswith("_r") else 2
                    dr.line([px(marks[a]), px(marks[b])], fill=colr, width=w)
            hx, hy = px(marks["head"])
            dr.ellipse([hx - 7, hy - 7, hx + 7, hy + 7], outline=colr, width=2)
        dr.text((8, y0 + 4), f"frame {idx}", fill="black")
        dr.text((8, y0 + 18), "body " + ",".join(map(str, p["body"])), fill="gray")
    img.save(out)
    return out


# ---- the fight walk (Chan, 2026-12-14): the legs of four Mixamo clips, the upper body kept in the stance ----
# way: (clip, played backwards?). Chan's second pick, the Standing Walk clips: an upright walk with long strides forward and
# back, and sideways a bladed walk crossing over with the left foot ahead, as our stance. Mixamo's Standing Walk Left walks
# with the right foot ahead (Standing Walk Right mirrored): starting it from our stance, the feet swap, the planted one sliding
# some 34 cm. So walking left plays Standing Walk Right backwards (left foot still ahead); set "left" to
# ("standing_walk_left", False) and walk_left_stride to 181 to try the real one.
# Each way's cycle starts as one foot lifts, the one whose start is nearest the stance (PoseSheet.WalkLeadsRight reads it back
# from the keys). The first pick (Walking, Walking Backwards and Walk Strafe Right, left played backwards; strides 62, 70 and
# 105 cm at 72 cm/s) was set aside the same day; the walk before both is git tag default-walk.
WALK_CLIPS = {"forward": ("standing_walk_forward", False), "back": ("standing_walk_back", False),
              "right": ("standing_walk_right", False), "left": ("standing_walk_right", True)}
WALK_NAMES = {"forward": "Standing Walk Forward", "back": "Standing Walk Back", "right": "Standing Walk Right",
              "left": "Standing Walk Right played backwards"}
WALK_STRIDE_RULES = {"forward": "walk_stride", "back": "walk_back_stride", "right": "walk_right_stride", "left": "walk_left_stride"}
WALK_WAYS = ["forward", "forwardright", "right", "backright", "back", "backleft", "left", "forwardleft"]  # PoseSheet.WalkWays
WALK_KEYS = 16
LEGS = ("leg_r", "knee_r", "leg_l", "knee_l")


class WalkCycle:
    """A looping Mixamo walk resampled by distance: at(q) is where the feet are q (0-1) of a stride on from the lead foot's
    lift-off, q the share of the stride the hips have gone, each sole (fwd, side, lift) cm from a body moving steadily along
    the way (so a planted foot stays put), the legs' twist (yaw) as the clip's, and the hips' height."""

    def __init__(self, clip, lead, hips_yaw, backwards=False):
        d = load(clip)
        if backwards:
            d["frames"] = d["frames"][::-1]
        n = len(d["frames"])
        self.period = P = n - 1  # the last frame is the first again, a stride on
        # The scene's own forward (-z), toward the opponent: these walkers keep a bladed stance, the pelvis turned some 30
        # degrees from it, so the pelvis isn't the way they face (the forward and back walks travel straight along -z).
        fr = [turned(f, 0.0) for f in d["frames"]]
        self.fr, self.scale = fr, d["scale"]
        s = d["scale"] * 100
        h0, h1 = fr[0]["pos"]["Hips"], fr[P]["pos"]["Hips"]
        v = [h1[0] - h0[0], h1[2] - h0[2]]
        self.stride = math.hypot(v[0], v[1]) * s
        u = [v[0] / math.hypot(*v), v[1] / math.hypot(*v)]
        self.travel_deg = R2D(math.atan2(u[0], -u[1]))  # clockwise from forward (90 = right)
        along = lambda q_: ((q_[0] - h0[0]) * u[0] + (q_[2] - h0[2]) * u[1]) * s
        across = lambda q_: ((q_[0] - h0[0]) * -u[1] + (q_[2] - h0[2]) * u[0]) * s
        self.prog = [along(f["pos"]["Hips"]) for f in fr]
        sway = sum(across(f["pos"]["Hips"]) for f in fr[:P]) / P  # the body's line: the hips' average, side to side
        ankle0 = min(f["pos"][k + "Foot"][1] for f in fr for k in ("Left", "Right"))
        sole0 = {k: min(min(f["pos"][k + "Foot"][1], f["pos"][k + "ToeBase"][1]) for f in fr) for k in ("Left", "Right")}
        self.frames = []
        prev = None
        for i in range(P):
            f = fr[i]
            p = solve(f, prev, legs_yaw=hips_yaw)
            prev = p
            body_along = self.prog[i]
            feet = {}
            for sd, k in (("r", "Right"), ("l", "Left")):
                a_ = f["pos"][k + "Foot"]
                da, dc = along(a_) - body_along, across(a_) - sway
                # (along, across) back to the game's (fwd, side): along is u, across is u turned a right angle clockwise.
                ux, uz = u
                x = da * ux + dc * -uz  # world x (side, right +)
                z = da * uz + dc * ux   # world z (back +)
                sole = min(f["pos"][k + "Foot"][1], f["pos"][k + "ToeBase"][1]) - sole0[k]
                feet[sd] = (-z, x, max(0.0, sole * s))
            self.frames.append({"feet": feet, "yaw": {sd: p["leg_" + sd][1] for sd in "rl"},
                                "hips": (f["pos"]["Hips"][1] - ankle0) * s + pose_fk.FOOT_DROP * 100})
        side = "Right" if lead == "r" else "Left"
        foot = [f["pos"][side + "Foot"] for f in fr]
        speed = [math.hypot(foot[i + 1][0] - foot[i][0], foot[i + 1][2] - foot[i][2]) * s for i in range(P)]
        planted = [v_ < 0.6 for v_ in speed]
        # The lift-off: the end of the lead foot's longest planted stretch (round the loop).
        best, start = -1, 0
        for i in range(P):
            if planted[i] and not planted[i - 1]:
                k = 0
                while k < P and planted[(i + k) % P]:
                    k += 1
                if k > best:
                    best, start = k, i
        self.lift_off = (start + best) % P
        # On to its last frame on the floor: in a brisk walk the heel rolls up a while before the foot leaves the floor (its sole
        # up 1 cm), the other foot still landing; from there each foot swings in its own half of the cycle.
        k = self.lift_off
        while k < self.lift_off + P and self.frames[(k + 1) % P]["feet"][lead][2] <= 1.0:
            k += 1
        self.lift_off = k % P

    def _prog(self, t):
        j = math.floor(t)
        a = self.prog[j % self.period] + self.stride * (j // self.period)
        b = self.prog[(j + 1) % self.period] + self.stride * ((j + 1) // self.period)
        return a + (b - a) * (t - j)

    def time_at(self, q):
        """The clip time (frames, from 0) at which the hips are q of a stride on from the lift-off."""
        t0 = self.lift_off
        target = self._prog(t0) + q * self.stride
        j = t0
        while self._prog(j + 1) <= target:
            j += 1
        a, b = self._prog(j), self._prog(j + 1)
        return j + (target - a) / (b - a)

    def at(self, q):
        """{"feet": {s: (fwd, side, lift)}, "yaw": {s: deg}, "hips": cm} q of a stride on, straight between the clip's frames."""
        t = self.time_at(q % 1.0)
        j = math.floor(t)
        a, b = self.frames[j % self.period], self.frames[(j + 1) % self.period]
        w = t - j
        mix = lambda x, y: x + (y - x) * w
        feet = {}
        for sd in "rl":
            fa, fb = a["feet"][sd], b["feet"][sd]
            feet[sd] = tuple(mix(fa[i], fb[i]) for i in range(3))
        return {"feet": feet, "yaw": {sd: mix(a["yaw"][sd], b["yaw"][sd]) for sd in "rl"}, "hips": mix(a["hips"], b["hips"])}


def blend_at(a, b, w):
    """Two cycles' feet, twists and hips mixed, w of the way to b."""
    mix = lambda x, y: x + (y - x) * w
    return {"feet": {sd: tuple(mix(a["feet"][sd][i], b["feet"][sd][i]) for i in range(3)) for sd in "rl"},
            "yaw": {sd: mix(a["yaw"][sd], b["yaw"][sd]) for sd in "rl"}, "hips": mix(a["hips"], b["hips"])}


def legs_to(stance, at):
    """The stance with its legs reaching the cycle's feet (locomotion_keys.legs_at: the hips lowered where a leg can't reach),
    each leg twisted as the clip's; a knee's roll is its foot's lift (cm)."""
    import locomotion_keys as lk
    p = {j: list(a_) for j, a_ in stance.items()}
    for sd in "rl":
        p["leg_" + sd] = [0, int(round(at["yaw"][sd])), 0]
    targets = {sd: (at["feet"][sd][0], at["feet"][sd][1], int(round(at["feet"][sd][2]))) for sd in "rl"}
    legs, _ = lk.legs_at(p, targets, at["hips"])
    for sd in "rl":
        pi, ro, kn, lift = legs[sd]
        p["leg_" + sd] = [pi, p["leg_" + sd][1], ro]
        p["knee_" + sd] = [kn, 0, max(0, min(pose_fk.MAX_STEP_LIFT, lift))]
    return p


def stance_of(path):
    out = {}
    for line in open(path, encoding="utf-8-sig"):
        c = line.strip().split(",")
        if len(c) >= 5 and c[0] == "stance":
            out[c[1]] = [int(c[2]), int(c[3]), int(c[4])]
    return out


def walk_poses(stance):
    """{way: [(percent, pose)]}, the leads {way: "r"/"l"} and the cycles: the eight ways' keys. A diagonal blends its two
    neighbours, both started on the same foot, weighted so the feet travel along it (the strides differ by way). Each way starts on the foot whose start puts the feet nearest the stance's."""
    hips_yaw = stance.get("hips", [0, 0, 0])[1]
    cyc = {(w, lead): WalkCycle(c, lead, hips_yaw, back) for w, (c, back) in WALK_CLIPS.items() for lead in "rl"}
    m = pose_fk.marks(stance)
    home = {s_: (m["foot_" + s_][0], m["foot_" + s_][2]) for s_ in "rl"}

    def mixed(way, lead, q):
        if way in WALK_CLIPS:
            return cyc[(way, lead)].at(q)
        fb = "forward" if way.startswith("forward") else "back"
        sd = "right" if way.endswith("right") else "left"
        F, S = cyc[(fb, lead)].stride, cyc[(sd, lead)].stride
        return blend_at(cyc[(fb, lead)].at(q), cyc[(sd, lead)].at(q), F / (F + S))

    def off(at):
        return sum(math.hypot(at["feet"][s_][0] - home[s_][0], at["feet"][s_][1] - home[s_][1]) for s_ in "rl")
    out, leads = {}, {}
    for way in WALK_WAYS:
        lead = min("rl", key=lambda l_: off(mixed(way, l_, 0)))
        leads[way] = lead
        out[way] = [(round(100 * k / WALK_KEYS), legs_to(stance, mixed(way, lead, k / WALK_KEYS))) for k in range(WALK_KEYS)]
    return out, leads, {w: cyc[(w, "r")] for w in WALK_CLIPS}


def played_at(keys, pct):
    """A looping way's legs pct% round, straight between its keys and rounded, as PoseSheet plays them."""
    i = max(m for m in range(len(keys)) if keys[m][0] <= pct)
    a, b = keys[i], keys[(i + 1) % len(keys)]
    tb = b[0] if i + 1 < len(keys) else 100
    w = (pct - a[0]) / (tb - a[0])
    return {j: [int(round(a[1][j][x] + (b[1][j][x] - a[1][j][x]) * w)) for x in range(3)] for j in a[1]}


WALK_EASE_FRAMES = 6  # PoseTracker.WalkEaseFrames: a fresh walk's legs blend out of the stance over these ticks


def walk_start(stance, keys, stride, speed, way_deg):
    """(pct, legs, cm): where round a way's cycle a fresh walk starts (Chan, 2026-12-14: the body moves only as the legs do).
    Played as the game does (the body walking at speed from the first tick, the legs' angles blending out of the stance over
    WALK_EASE_FRAMES, the cycle going round by the distance over the stride), each start is scored by how far a foot on the
    floor moves over the ease and as long again (blending the angles bows a foot's path; walking on, the feet hold as the
    cycle does), until it lifts (1 cm): the start where that's least, and the cm. Every 2%, then the best's neighbours."""
    def slide(pct):
        down = {s_: True for s_ in "rl"}
        spot, worst = {}, 0.0
        for tick in range(2 * WALK_EASE_FRAMES + 1):
            d = per * tick
            w = Ease(min(tick, WALK_EASE_FRAMES) * 1000 // WALK_EASE_FRAMES) / 1000.0
            wp = played_at(keys, (pct + d / stride * 100) % 100)
            p = {j: [int(round(stance[j][x] + (wp[j][x] - stance[j][x]) * w)) if j in LEGS else stance[j][x] for x in range(3)]
                 for j in stance}
            m = pose_fk.marks(p)
            for s_ in "rl":
                if not down[s_]:
                    continue
                if p["knee_" + s_][2] > 1:
                    down[s_] = False
                    continue
                at = (d * fx + m["foot_" + s_][0], d * fz + m["foot_" + s_][2])
                spot.setdefault(s_, at)
                worst = max(worst, math.hypot(at[0] - spot[s_][0], at[1] - spot[s_][1]))
            if not any(down.values()):
                break
        return worst
    per = speed / 60.0
    fx, fz = math.cos(math.radians(way_deg)), math.sin(math.radians(way_deg))  # forward, right
    best = min((slide(p_), p_) for p_ in range(0, 100, 2))
    best = min([best] + [(slide(p_ % 100), p_ % 100) for p_ in (best[1] - 1, best[1] + 1)])
    return best[1], played_at(keys, best[1]), best[0]


def Ease(permille):
    """Pose.Ease: smoothstep in permille."""
    x = max(0, min(1000, permille))
    return x * x * (3000 - 2 * x) // 1_000_000


def walk_lines(stance, rl):
    poses, leads, cyc = walk_poses(stance)
    for w, rule in WALK_STRIDE_RULES.items():
        if round(cyc[w].stride) != rl.get(rule):
            raise SystemExit(f"{w}: the clip's stride is {cyc[w].stride:.0f} cm but rules.csv {rule} is {rl.get(rule)}: set it")
    out = [f"# walk.<way>@p: walking in a fight, the legs only, p% round a stride (a step of each foot) from a foot's lift-off,"
           " the % the hips have gone: " + ", ".join(f"{w} ({WALK_STRIDE_RULES[w]}, {rl[WALK_STRIDE_RULES[w]]} cm) from"
                                                    f" {WALK_NAMES[w]}" for w in WALK_CLIPS) + ";",
           "# the diagonals blend their two neighbours. So the body moving steadily keeps the planted foot put.",
           "# Each way starts as the foot whose start is nearest the stance lifts: " +
           ", ".join(f"{w} the {'right' if leads[w] == 'r' else 'left'}" for w in WALK_WAYS) + "."]
    for way in WALK_WAYS:
        for at, p in poses[way]:
            for j in LEGS:
                a = p[j]
                out.append(f"walk.{way}@{at},{j},{a[0]},{a[1]},{a[2]}")
    stride = {w: rl[WALK_STRIDE_RULES[w]] for w in WALK_CLIPS}
    for w in WALK_WAYS:
        if w not in stride:  # a diagonal: its keys blend its neighbours so their feet travel along it (Duel.WalkStrideOf)
            a, s_ = stride["forward" if w.startswith("forward") else "back"], stride["right" if w.endswith("right") else "left"]
            stride[w] = math.sqrt(2) * a * s_ / (a + s_)
    starts = {way: walk_start(stance, poses[way], stride[way], rl["fight_walk_speed"], 45 * WALK_WAYS.index(way))
              for way in WALK_WAYS}
    out.append("# walkstart.<way>@p: where a fresh walk that way starts round its cycle: played as the game does (fight_walk_speed,"
               f" {rl['fight_walk_speed']} cm/s; the legs easing out of the stance), where a foot on the floor moves least before"
               " it lifts (Chan: the body moves only as the legs do): " + ", ".join(f"{w} {starts[w][2]:.0f}" for w in WALK_WAYS) + " cm.")
    for way in WALK_WAYS:
        pct, p, _ = starts[way]
        for j in LEGS:
            out.append(f"walkstart.{way}@{pct},{j},{p[j][0]},{p[j][1]},{p[j][2]}")
    return out


# ---- the generated block in poses.csv: (family, clip, face, [(frame, percent)], what it is) ----
# Chan, 2026-12-14: the jog from "Jog Forward" (its poses and speed), the run from "Fast Run", braking from "Run To Stop" and
# the natural rise from "Getting Up (2)", sped up to rise_natural_frames. A cycle's frames wrap round its length.
BLOCKS = [
    ("jog", "jog_forward", "move", 25,
     [(8, 0), (10, 8), (12, 17), (14, 25), (16, 33), (18, 42), (20, 50), (22, 58), (24, 65), (26, 73), (28, 81), (30, 88), (32, 96)],
     "the left foot lands at 0 (clip frame 8) and the right at 50 (frame 20)"),
    ("run", "fast_run", "move", 16,
     [(6, 0), (8, 13), (10, 25), (12, 38), (14, 50), (16, 63), (18, 75), (20, 88)],
     "the left foot lands at 0 (clip frame 6) and the right at 50 (frame 14)"),
    ("stop", "run_to_stop", "move", 0,
     [(5, 22), (7, 38), (9, 54), (13, 68), (18, 84)],
     "braking over run_stop_slide (clip frames 5-9 by 54%), then standing up out of it (to frame 18 by 84%), into the stance"),
    ("rise", "getting_up_2", "last", 0,
     [(0, 15), (16, 30), (24, 45), (32, 60), (40, 75), (48, 90)],
     "lying, then sitting up onto the hands (clip frame 0 by 15%), a foot drawn in, onto a hand and a knee, up, into the stance"),
]
# Chan (2026-12-14): in the jog and the run the clips' runners look down at the floor ahead (20 to 38 degrees); ours look
# straight ahead, the body still leaning into it. The stop too, so the head doesn't dip as the run brakes. Not the rise.
LEVEL_HEAD = {"jog", "run", "stop"}
BLOCK_BEGIN = "# ---- the fight walk, the jog, the run, its stop and the natural rise (generated by scripts/mixamo_keys.py block from the Mixamo clips: rerun it, don't edit by hand)"
BLOCK_END = "# ---- end of the fight walk, the jog, the run, its stop and the natural rise"
# The block's markers before it made the walk too (2026-12-14): replaced by the ones above.
OLD_BLOCK_BEGIN = "# ---- the jog, the run, its stop and the natural rise (generated"
OLD_BLOCK_END = "# ---- end of the jog, the run, its stop and the natural rise"


def rules_of(path):
    out = {}
    for line in open(path, encoding="utf-8-sig"):
        c = line.split(",")
        if len(c) > 1 and c[1].strip().lstrip("-").isdigit():
            out[c[0]] = int(c[1])
    return out


def block_lines(rl, stance):
    out = [BLOCK_BEGIN] + walk_lines(stance, rl) + [
           f"# The jog: p% round a stride of each foot (jog_stride, {rl['jog_stride']} cm) from Jog Forward; the run: p% round"
           f" (run_stride, {rl['run_stride']} cm) from Fast Run.",
           "# Each cycle: the left foot lands at 0 and the right at 50. stop@p: braking out of a run over run_stop_frames"
           f" ({rl['run_stop_frames']}), from Run To Stop. In these three the head looks straight ahead (Chan), the body leaning.",
           f"# rise@p: the natural rise over rise_natural_frames ({rl['rise_natural_frames']}), from Getting Up (2), lying at 0."
           " Hands come out relaxed: shape them in the hand studio."]
    for family, clip, face, cycle, keys, what in BLOCKS:
        d = load(clip)
        out.append(f"# {family}: {what}")
        prev = None
        for frame, at in keys:
            idx = frame % cycle if cycle else frame
            pose = pose_of(d, idx, face, False, prev, level_head=family in LEVEL_HEAD)
            prev = pose
            out.extend(rows(f"{family}@{at}", pose))
    out.append(BLOCK_END)
    return out


def write_block(path, lines):
    text = open(path, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in text else "\n"
    if BLOCK_BEGIN not in text and OLD_BLOCK_BEGIN in text:
        a = text.index(OLD_BLOCK_BEGIN)
        b = text.index(OLD_BLOCK_END, a) + len(OLD_BLOCK_END)
        text = text[:a] + BLOCK_BEGIN + nl + BLOCK_END + text[b:]
    if BLOCK_BEGIN in text:
        a = text.index(BLOCK_BEGIN)
        b = text.index(BLOCK_END, a) + len(BLOCK_END)
        text = text[:a] + nl.join(lines) + text[b:]
    else:
        text = text.rstrip("\r\n") + nl + nl.join(lines) + nl
    open(path, "w", encoding="utf-8", newline="").write(text)


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 1
    cmd, clip = argv[1], argv[2]
    if cmd == "block":
        path = clip
        lines = block_lines(rules_of(os.path.join(os.path.dirname(os.path.abspath(path)), "rules.csv")), stance_of(path))
        if "--write" in argv:
            write_block(path, lines)
            print(f"wrote {len(lines)} lines into {path}")
        else:
            print("\n".join(lines))
        return 0
    d = load(clip)
    opts = [a for a in argv[3:] if a.startswith("--")]
    args = [a for a in argv[3:] if not a.startswith("--")]
    face = next((o.split("=")[1] for o in opts if o.startswith("--face=")), "last")
    mirror = "--mirror" in opts
    if cmd == "sheet":
        frames = [int(x) for x in args[0].split(",")] if args else list(range(0, len(d["frames"]), max(1, len(d["frames"]) // 12)))
        out = os.path.join(WORK, os.path.basename(clip).replace(".json", "") + "_sheet.png")
        print(sheet(d, frames, out, face, mirror))
        (dx, dz), h = travel(d)
        print(f"frames {len(d['frames'])} at {d['fps']} fps; size x{d['scale']:.3f}; hips travel {math.hypot(dx, dz):.0f} cm heading {h:.0f}")
    elif cmd == "keys":
        prev = None
        for a in args:
            idx, name = a.split("=")
            p = pose_of(d, int(idx), face, mirror, prev)
            prev = p
            print("\n".join(rows(name, p)))
    else:
        print(__doc__)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
