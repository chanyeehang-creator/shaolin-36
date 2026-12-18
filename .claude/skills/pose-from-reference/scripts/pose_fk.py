"""Forward kinematics of the stick-figure mannequin (game/scripts/Mannequin.cs), for posing from reference without Godot.

Positions are in cm: fwd = toward the opponent, up = above the floor, side = + to the fighter's right.
It copies Mannequin.Apply: Godot Euler order YXZ, the same lengths, the knee levelling that keeps both feet on the
floor (a knee's roll keeps its foot that many cm up: a walking step), FootLift for kicks and knee raises, and the lowest body point resting on the floor while turned over.
If Mannequin.cs changes its lengths or levelling, change this to match.

  python pose_fk.py marks game/data/poses.csv tiesha_zhang.strike stance
      where every landmark ends up (and the knee bends the levelling chose)
  python pose_fk.py check game/data/poses.csv [pose ...]
      warnings: legs in the 75-85 degree lift band, knees the levelling changed a lot, hands below the floor,
      knees well in front of the toes
  python pose_fk.py arm game/data/poses.csv tiesha_zhang.strike r hand=35,135,-5 [elbow=20,150,-25] [max_elbow=20]
      the arm_r/elbow_r angles (10-degree grid) that put the hand (and elbow) nearest those targets in that pose
  python pose_fk.py between game/data/poses.csv stance luohan_quan_1.windup luohan_quan_1.strike stance
      the keys in play order and the blends between them: feet crossing, knees knocking, a hand or elbow through the chest

Use it from Python too: from pose_fk import load, marks, best_arm, blend, knee_past_toes. Run with python -B (no bytecode).
"""
import math
import sys

# Mannequin.cs sizes (metres).
HIP_HEIGHT = 0.96
THIGH, SHIN, FOOT_DROP = 0.44, 0.44, 0.05
UPPER_ARM, FOREARM = 0.29, 0.27
SHOULDER_W, SHOULDER_H, HIP_W = 0.20, 0.44, 0.10
CHEST_Y, HEAD_Y = 0.08, 0.50
HAND = FOREARM + 0.02  # the hand sphere's centre below the elbow
MAX_KNEE = 150
LIFT_START, LIFT_FULL = 75, 85  # FootLift.StartDegrees / FullDegrees
MAX_STEP_LIFT = 80  # Pose.MaxStepLift: a knee's roll lifts its foot this many cm at most
D = math.radians


def rx(a):
    c, s = math.cos(a), math.sin(a)
    return [[1, 0, 0], [0, c, -s], [0, s, c]]


def ry(a):
    c, s = math.cos(a), math.sin(a)
    return [[c, 0, s], [0, 1, 0], [-s, 0, c]]


def rz(a):
    c, s = math.cos(a), math.sin(a)
    return [[c, -s, 0], [s, c, 0], [0, 0, 1]]


def mm(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)] for i in range(3)]


def mv(a, v):
    return [sum(a[i][k] * v[k] for k in range(3)) for i in range(3)]


def E(x, y, z):
    """Godot Basis.FromEuler (YXZ) from degrees."""
    return mm(mm(ry(D(y)), rx(D(x))), rz(D(z)))


class T:
    def __init__(self, R, p):
        self.R, self.p = R, p

    def child(self, R, off):
        return T(mm(self.R, R), [self.p[i] + mv(self.R, off)[i] for i in range(3)])

    def at(self, off):
        return [self.p[i] + mv(self.R, off)[i] for i in range(3)]


def load(path):
    """poses.csv -> {pose: {joint: [pitch, yaw, roll]}}."""
    poses = {}
    for line in open(path, encoding="utf-8-sig"):
        if not line.strip() or line.lstrip().startswith("#") or line.startswith("pose,"):
            continue
        c = line.strip().split(",")
        poses.setdefault(c[0], {})[c[1]] = [int(x or 0) for x in c[2:5]]
    return poses


def _g(p, j):
    return p.get(j, [0, 0, 0])


def _lift_of(deg):
    if deg <= LIFT_START:
        return 0
    if deg >= LIFT_FULL:
        return 1000
    return (deg - LIFT_START) * 1000 // (LIFT_FULL - LIFT_START)


def _wrap(a):
    a %= 360
    return a - 360 if a > 180 else a


def leg_raise(p, s):
    """FootLift.Raise: how far leg s swings from straight down (the larger of pitch and roll), read the short way round
    (180 - pitch, roll + 180 is the same leg), so a leg written the long way lifts as the same leg written the short way."""
    l = _g(p, "leg_" + s)
    return min(max(abs(_wrap(l[0])), abs(_wrap(l[2]))), max(abs(_wrap(180 - l[0])), abs(_wrap(l[2] + 180))))


def foot_lift(p):
    """FootLift.Of: 0 (both feet stand) to 1000 (one foot fully up)."""
    r = _lift_of(leg_raise(p, "r"))
    l = _lift_of(leg_raise(p, "l"))
    return abs(r - l)


def turned_over(p):
    return any(v % 360 for v in _g(p, "body"))


def _skeleton(p, knees):
    g = lambda j: _g(p, j)
    b = g("body")
    hips = T(mm(E(-b[0], b[1], -b[2]), E(0, g("hips")[1], 0)), [0, HIP_HEIGHT, 0])
    waist = hips.child(E(-g("hips")[0], 0, -g("hips")[2]), [0, 0, 0])
    c = g("chest")
    chest = waist.child(E(-c[0], c[1], -c[2]), [0, CHEST_Y, 0])
    h = g("head")
    head = chest.child(E(-h[0], h[1], -h[2]), [0, HEAD_Y, 0])
    out = {"hips": hips, "waist": waist, "chest": chest, "head": head}
    for side, s in ((1, "r"), (-1, "l")):
        a = g("arm_" + s)
        sh = chest.child(E(a[0], side * a[1], side * a[2]), [side * SHOULDER_W, SHOULDER_H, 0])
        out["sh_" + s], out["el_" + s] = sh, sh.child(E(g("elbow_" + s)[0], 0, 0), [0, -UPPER_ARM, 0])
        l = g("leg_" + s)
        hp = hips.child(E(l[0], side * l[1], side * l[2]), [side * HIP_W, -0.03, 0])
        out["hip_" + s], out["kn_" + s] = hp, hp.child(E(-knees[s], 0, 0), [0, -THIGH, 0])
    return out


def _foot_y(p, knees, s):
    return _skeleton(p, knees)["kn_" + s].at([0, -SHIN - FOOT_DROP, 0])[1]


def _fit(p, knees, s, bend, target, least):
    best, best_gap = bend, None
    for k in range(least, MAX_KNEE + 1):
        knees[s] = k
        score = max(abs(_foot_y(p, knees, s) - target), 0.005)
        if best_gap is None or score < best_gap - 0.0001 or (abs(score - best_gap) <= 0.0001 and abs(k - bend) < abs(best - bend)):
            best, best_gap = k, score
    knees[s] = best
    return _foot_y(p, knees, s), best


def _lowest_point(sk):
    low = None

    def at(t, off, r):
        nonlocal low
        y = t.at(off)[1] - r
        low = y if low is None else min(low, y)

    at(sk["head"], [0, 0.13, 0], 0.11)
    at(sk["chest"], [0, 0.14, 0], 0.15)
    at(sk["chest"], [0, 0.34, 0], 0.15)
    at(sk["waist"], [0, 0, 0], 0.13)
    for s in "rl":
        at(sk["sh_" + s], [0, 0, 0], 0.055)
        at(sk["el_" + s], [0, 0, 0], 0.055)
        at(sk["el_" + s], [0, -HAND, 0], 0.06)
        at(sk["hip_" + s], [0, 0, 0], 0.075)
        at(sk["kn_" + s], [0, 0, 0], 0.075)
        at(sk["kn_" + s], [0, -SHIN - FOOT_DROP, 0.06], 0)
        at(sk["kn_" + s], [0, -SHIN - FOOT_DROP, -0.18], 0)
    return low


def step_lift(p, s):
    """A knee's roll: how far (metres) that foot stays off the floor while the other stands, a walking step (0-40 cm)."""
    return max(0, min(MAX_STEP_LIFT, _g(p, "knee_" + s)[2])) / 100


def solve(p, plant=True):
    """(skeleton, floor height in metres, the knee bends used) after the game's levelling."""
    knees = {"r": _g(p, "knee_r")[0], "l": _g(p, "knee_l")[0]}
    if turned_over(p):
        sk = _skeleton(p, knees)
        return sk, _lowest_point(sk), knees
    # A stepping foot (knee roll) counts as level with the floor that far above it.
    up = {"r": step_lift(p, "r"), "l": step_lift(p, "l")}
    right, left = _foot_y(p, knees, "r") - up["r"], _foot_y(p, knees, "l") - up["l"]
    lift = foot_lift(p) if plant else 1000
    if lift < 1000 and abs(right - left) > 0.005:
        hi, lo = ("r", "l") if right > left else ("l", "r")
        hi_bend, lo_bend = knees[hi], knees[lo]
        high, hi_fit = _fit(p, knees, hi, hi_bend, min(right, left) + up[hi], 0)
        # Mannequin.HangRaisedFoot (8 Dec 2026): a raised leg over a standing leg whose foot can't reach the floor keeps it
        # up instead of the standing leg crouching to meet it (a knee raise or kick on its way up or down).
        floor = min(right, left)
        high -= up[hi]
        raise_ = lambda s_: leg_raise(p, s_)
        hang = 0.0
        if high - floor > 0.005:
            hang = min(1.0, max(0.0, (35 - raise_(lo)) / 15)) * min(1.0, max(0.0, (raise_(hi) - 40) / 15))
        _, lo_fit = _fit(p, knees, lo, lo_bend, high + (floor - high) * hang + up[lo], lo_bend)
        if lift > 0:
            knees[hi] = hi_fit + (hi_bend - hi_fit) * lift / 1000
            knees[lo] = lo_fit + (lo_bend - lo_fit) * lift / 1000
    floor = min(_foot_y(p, knees, "r") - up["r"], _foot_y(p, knees, "l") - up["l"])
    return _skeleton(p, knees), floor, knees


def cm(v, floor):
    return (round(-v[2] * 100), round((v[1] - floor) * 100), round(v[0] * 100))


def marks(p, plant=True):
    """Landmarks in cm (fwd, up, side), plus 'knees' (the bends used)."""
    sk, floor, knees = solve(p, plant)
    out = {"head": cm(sk["head"].at([0, 0.13, 0]), floor), "neck": cm(sk["chest"].at([0, SHOULDER_H, 0]), floor),
           "belly": cm(sk["chest"].at([0, 0.05, 0]), floor), "hips": cm(sk["hips"].p, floor)}
    for s in "rl":
        out["sh_" + s] = cm(sk["sh_" + s].p, floor)
        out["el_" + s] = cm(sk["el_" + s].p, floor)
        out["hand_" + s] = cm(sk["el_" + s].at([0, -HAND, 0]), floor)
        out["knee_" + s] = cm(sk["kn_" + s].p, floor)
        out["foot_" + s] = cm(sk["kn_" + s].at([0, -SHIN - FOOT_DROP, 0]), floor)
        out["toe_" + s] = cm(sk["kn_" + s].at([0, -SHIN - FOOT_DROP, -0.18]), floor)
    out["knees"] = (round(knees["r"]), round(knees["l"]))
    return out


def _tr(R):
    return [[R[j][i] for j in range(3)] for i in range(3)]


_TABLE = {}


def _table(s):
    if s not in _TABLE:
        sg = 1 if s == "r" else -1
        rows = []
        for pi in range(-60, 185, 10):
            for ya in range(-90, 95, 15):
                for ro in range(-40, 185, 10):
                    R = E(pi, sg * ya, sg * ro)
                    off = [sg * SHOULDER_W, SHOULDER_H, 0]
                    el = [off[i] + mv(R, [0, -UPPER_ARM, 0])[i] for i in range(3)]
                    for eb in (0, 5, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150):
                        f = mv(mm(R, E(eb, 0, 0)), [0, -HAND, 0])
                        rows.append((pi, ya, ro, eb, el, [el[i] + f[i] for i in range(3)]))
        _TABLE[s] = rows
    return _TABLE[s]


def best_arm(p, s, hand_t, el_t=None, prev=None, w_prev=0.03, max_elbow=180, w_el=1.0):
    """(cost, pitch, yaw, roll, elbow) for arm_<s> that puts the hand (and elbow) nearest the targets (cm, as marks).
    prev = (pitch, yaw, roll, elbow) of the neighbouring key, to prefer a small change; arm angles don't move the floor."""
    sk, floor, _ = solve(p)
    chest = sk["chest"]

    def local(t):
        w = [t[2] / 100, t[1] / 100 + floor, -t[0] / 100]
        return mv(_tr(chest.R), [w[i] - chest.p[i] for i in range(3)])

    h = local(hand_t)
    e = local(el_t) if el_t else None
    best = None
    for pi, ya, ro, eb, el, ha in _table(s):
        if eb > max_elbow:
            continue
        c = sum((ha[i] - h[i]) ** 2 for i in range(3)) * 10000
        if e:
            c += w_el * sum((el[i] - e[i]) ** 2 for i in range(3)) * 10000
        if prev:
            c += w_prev * sum((v - prev[i]) ** 2 for i, v in enumerate((pi, ya, ro, eb)))
        if best is None or c < best[0]:
            best = (c, pi, ya, ro, eb)
    return best


def check(name, p):
    warn = []
    for s in "rl":
        leg = _g(p, "leg_" + s)
        raise_ = leg_raise(p, s)
        if LIFT_START < raise_ < LIFT_FULL:
            warn.append(f"leg_{s} swings {raise_} degrees: between {LIFT_START} and {LIFT_FULL} its foot half-lifts")
    if not turned_over(p):
        m = marks(p)
        for i, s in enumerate("rl"):
            asked = _g(p, "knee_" + s)[0]
            if abs(m["knees"][i] - asked) > 20:
                warn.append(f"knee_{s}: asked {asked}, the levelling bends it {m['knees'][i]}")
            if m["hand_" + s][1] < 0:
                warn.append(f"hand_{s} is {-m['hand_' + s][1]} cm below the floor")
            # A bent front leg carrying weight wants its knee over the foot, not past the toes. A back leg (its foot
            # behind the hips) always has its knee ahead of its foot, so it isn't checked.
            past = knee_past_toes(m, s)
            heel, toe, hips = m["foot_" + s], m["toe_" + s], m["hips"]
            in_front = (heel[0] - hips[0]) * (toe[0] - heel[0]) + (heel[2] - hips[2]) * (toe[2] - heel[2]) > 0
            if m["foot_" + s][1] < 3 and m["knees"][i] >= 30 and in_front and past > 5:
                warn.append(f"knee_{s} (bent {m['knees'][i]}) is {past} cm past its toes, along the foot")
    return warn


def knee_past_toes(m, s):
    """How far (cm, along the foot from heel to toe, on the floor plane) the knee sits beyond the toes. Minus = behind them."""
    heel, toe, knee = m["foot_" + s], m["toe_" + s], m["knee_" + s]
    d = (toe[0] - heel[0], toe[2] - heel[2])
    n = math.hypot(*d) or 1
    return round(((knee[0] - toe[0]) * d[0] + (knee[2] - toe[2]) * d[1]) / n)


JOINTS = ("hips", "chest", "head", "arm_r", "elbow_r", "arm_l", "elbow_l", "leg_r", "knee_r", "leg_l", "knee_l", "body")


def blend(a, b, permille):
    """Pose.Blend: each angle straight from a to b, rounded; the body angles and the hips' yaw turn the short way round."""
    out = {}
    for j in JOINTS:
        va, vb = list(_g(a, j)), _g(b, j)
        row = []
        for i in range(3):
            x, y = va[i], vb[i]
            if j == "body" or (j == "hips" and i == 1):
                while y - x > 180:
                    x += 360
                while x - y > 180:
                    x -= 360
            d = (y - x) * permille
            row.append(x + ((d + 500) // 1000 if d >= 0 else -((-d + 500) // 1000)))
        out[j] = row
    return out


def _dist(a, b):
    return math.dist(a, b)


def _seg_dist(p, a, b):
    ab = [b[i] - a[i] for i in range(3)]
    t = max(0.0, min(1.0, sum((p[i] - a[i]) * ab[i] for i in range(3)) / (sum(x * x for x in ab) or 1)))
    return _dist(p, [a[i] + ab[i] * t for i in range(3)])


def clashes(p):
    """Things a blend between two good keys can still do wrong: crossed feet, knees knocking, a hand through the body."""
    if turned_over(p):
        return []
    sk, floor, _ = solve(p)
    out = []
    # The feet in the hips' own frame (minus their yaw): the left foot should stay on the left.
    inv = _tr(sk["hips"].R)
    fr = mv(inv, sk["kn_r"].at([0, -SHIN - FOOT_DROP, 0]))
    fl = mv(inv, sk["kn_l"].at([0, -SHIN - FOOT_DROP, 0]))
    if fl[0] > fr[0] - 0.04:
        out.append(f"feet cross ({round((fl[0] - fr[0]) * 100)} cm)")
    if _dist(sk["kn_r"].p, sk["kn_l"].p) < 0.15:
        out.append(f"knees knock ({round(_dist(sk['kn_r'].p, sk['kn_l'].p) * 100)} cm apart)")
    spine = (sk["chest"].at([0, 0.14, 0]), sk["chest"].at([0, 0.34, 0]))
    for s in "rl":
        h = sk["el_" + s].at([0, -HAND, 0])
        if _seg_dist(h, *spine) < 0.12:
            out.append(f"hand_{s} inside the chest ({round(_seg_dist(h, *spine) * 100)} cm from its middle)")
        e = sk["el_" + s].p
        if _seg_dist(e, *spine) < 0.12:
            out.append(f"elbow_{s} inside the chest")
    return out


def between(poses, names, steps=10):
    """Checks the keys and the blends between each pair in order (stance first and last, as a move plays)."""
    seq = [poses[n] for n in names]
    found = []
    for k in range(len(seq) - 1):
        last = None
        for i in range(steps + 1):
            w = clashes(blend(seq[k], seq[k + 1], i * 1000 // steps))
            key = "; ".join(x.split(" (")[0] for x in w)
            if w and key != last:
                found.append(f"{names[k]} -> {names[k + 1]} at {i * 100 // steps}%: " + "; ".join(w))
            last = key
    return found


def _vec(arg):
    return tuple(int(x) for x in arg.split("=", 1)[1].split(","))


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 1
    cmd, poses = argv[1], load(argv[2])
    if cmd == "marks":
        for n in argv[3:] or poses:
            print(n)
            for k, v in marks(poses[n]).items():
                print(f"   {k:7s} " + (f"fwd {v[0]:4d}  up {v[1]:4d}  side {v[2]:4d}" if k != "knees" else f"right {v[0]}  left {v[1]}"))
    elif cmd == "check":
        for n in argv[3:] or poses:
            for w in check(n, poses[n]):
                print(f"{n}: {w}")
    elif cmd == "between":
        for w in between(poses, argv[3:]):
            print(w)
    elif cmd == "arm":
        p, s = poses[argv[3]], argv[4]
        opts = {a.split("=")[0]: a for a in argv[5:]}
        a = _g(p, "arm_" + s)
        prev = (a[0], a[1], a[2], _g(p, "elbow_" + s)[0])
        best = best_arm(p, s, _vec(opts["hand"]), _vec(opts["elbow"]) if "elbow" in opts else None, prev,
                        max_elbow=int(opts["max_elbow"].split("=")[1]) if "max_elbow" in opts else 180)
        q = dict(p)
        q["arm_" + s], q["elbow_" + s] = [best[1], best[2], best[3]], [best[4], 0, 0]
        m = marks(q)
        print(f"arm_{s},{best[1]},{best[2]},{best[3]}  elbow_{s},{best[4]},0,0   hand {m['hand_' + s]}  elbow {m['el_' + s]}")
    else:
        print(__doc__)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
