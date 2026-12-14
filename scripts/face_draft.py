"""Shaolin 36: draw a new head's face in the game's ink style, from its own paint (face_draft_renders.py's pictures).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/face_draft.py -- <draft_dir>

Chan, 2026-12-10, on head 3: keep its facial structure exactly as painted (raw_front), translated to the ink style of
the current head: the eyes not black, a small black pupil in the white eye; the nose simplified to simple lines.

Reads <draft_dir>/paint.png (the texture seen from the front, unlit) and writes, in the game's three tones (ink black,
wash grey, paper; model_gates' INK_BLACK, WASH_GREY, PAPER_WHITE as seen):
- today.png: the paint as the game's three-tone bake turns it today (what made the eyes black);
- draft_a.png: the ink face. Brows, the upper liner and its wing, the lid crease, the lower lid, the lips, ears and the
  lines under the jaw are the paint's own (black where it is dark). The fine lower lashes and the grey shading round the
  eyes go. Each eye is redrawn inside its own lids: white, a grey iris (the paint's own size and place) with a fine
  black rim, a small black pupil and a white catch light. The nose is two simple lines: the paint's bridge line on the
  left and the top curve of each nostril wing, no fill;
- draft_b.png: the same with no grey iris: a white eye with a slightly bigger black pupil;
- draft_c.png (Chan, 2026-12-10: A, cleaned up after his own edit, "change suggestion.png": the eye lines less messy and
  thinner): the paint's thick liner and wing are replaced by one clean stroke along the upper lid, 3 px at the inner
  corner swelling to 9 px, turning off into a wing that tapers to the paint's wing tip (the paint's was up to 25 px);
  the lower lid a fine line, no black rim round the iris, no stray specks. The eye's white is paper like the face
  (Chan: his pure white "might be too out there ... most important is the cleaner eye lines"); draft_c_unlit.png marks
  the eye opening for the optional unlit eyes (head_preview --unlit 1: never in the light's shadow);
- eyes.json: the eyes found (iris centre and radius, the lids).
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402

# The game's three-tone bake (model_gates.tone_socket) cuts at 0.035 and 0.40 in linear light: 0.21 and 0.665 as seen.
BLACK_AT = 0.21     # paint darker than this is ink
GREY_AT = 0.665     # and up to this, wash grey
SEEN = {"black": 0.10, "grey": 0.51, "paper": 0.95, "white": 1.0}   # the tones as seen (sRGB); white: the eyes' own

# Where things are in the 1600 px front picture (read off head 3's paint column by column, 2026-12-10): iris centre and
# radius (its top is under the liner), the two corners, and points on the upper lid (the liner's lower edge) and on
# the lower lid line's top, between them. The lids are smooth curves through these points.
EYES = [
    {"c": (559, 554), "r": 54, "corners": ((438, 578), (686, 584)), "wing": ((476, 550), (350, 512)),
     "upper": [(452, 556), (476, 549), (500, 547), (530, 547), (560, 548), (590, 549), (620, 553), (644, 562), (668, 573)],
     "lower": [(456, 586), (476, 594), (500, 605), (530, 609), (560, 610), (590, 608), (632, 602), (660, 599), (676, 594)]},
    {"c": (1033, 551), "r": 56, "corners": ((900, 583), (1180, 572)), "wing": ((1124, 560), (1238, 508)),
     "upper": [(914, 566), (932, 552), (956, 552), (980, 549), (1004, 547), (1030, 546), (1060, 548), (1090, 553),
               (1112, 559), (1136, 562), (1160, 566)],
     "lower": [(912, 594), (932, 600), (968, 603), (992, 606), (1016, 610), (1040, 610), (1064, 610), (1088, 607),
               (1112, 598), (1136, 586), (1160, 578)]},
]
NOSE_BOX = (690, 640, 900, 950)          # x0, y0, x1, y1: the paint's nose, redrawn
BRIDGE_X = (760, 776)                     # the left bridge line's columns (kept)
WING_BAND = (868, 940)                    # rows where the nostril wings' top curves are found


def lum(px):
    a = px[..., 3]
    return px[..., :3].mean(-1) * a + (1 - a), a


def tones(L):
    t = np.full(L.shape, SEEN["paper"], np.float32)
    t[L < GREY_AT] = SEEN["grey"]
    t[L < BLACK_AT] = SEEN["black"]
    return t


def disc(shape, c, r):
    yy, xx = np.mgrid[:shape[0], :shape[1]]
    return (xx - c[0]) ** 2 + (yy - c[1]) ** 2 <= r * r


def runs(col):
    """(start, end) of each run of True in a 1-D mask."""
    d = np.diff(np.concatenate([[0], col.astype(np.int8), [0]]))
    return list(zip(np.flatnonzero(d == 1), np.flatnonzero(d == -1)))


def smooth_fit(xs, ys, deg=2, keep=0.8):
    """A polynomial through (xs, ys), refitted on the closest `keep` share (stray columns left out)."""
    p = np.polyfit(xs, ys, deg)
    err = np.abs(np.polyval(p, xs) - ys)
    good = err <= np.quantile(err, keep)
    return np.polyfit(xs[good], ys[good], deg)


def curve(points):
    """A smooth curve through the points (Catmull-Rom), sampled at every whole column between the first and the last."""
    p = np.array(points, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    xs, ys = [], []
    for i in range(1, len(p) - 2):
        t = np.linspace(0, 1, 40, endpoint=False)[:, None]
        p0, p1, p2, p3 = p[i - 1], p[i], p[i + 1], p[i + 2]
        q = 0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
        xs.append(q[:, 0])
        ys.append(q[:, 1])
    xs, ys = np.concatenate(xs + [[p[-2, 0]]]), np.concatenate(ys + [[p[-2, 1]]])
    cols = np.arange(int(np.ceil(xs.min())), int(np.floor(xs.max())) + 1)
    order = np.argsort(xs)
    return cols, np.interp(cols, xs[order], ys[order])


def eye_lids(L, eye):
    """The upper and lower lids as curves over every column from corner to corner."""
    a, b = sorted(eye["corners"])
    cols, up = curve([a] + sorted(eye["upper"]) + [b])
    _, lo = curve([a] + sorted(eye["lower"]) + [b])
    return cols, up, lo


def stroke(L2, pts, widths):
    """Ink a line through `pts` (x, y), its width (px) going from point to point as `widths`."""
    pts = np.asarray(pts, float)
    widths = np.asarray(widths, float)
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        wa, wb = widths[i], widths[i + 1]
        pad = max(wa, wb) / 2 + 2
        x0, x1 = int(min(a[0], b[0]) - pad), int(max(a[0], b[0]) + pad) + 1
        y0, y1 = int(min(a[1], b[1]) - pad), int(max(a[1], b[1]) + pad) + 1
        yy, xx = np.mgrid[y0:y1, x0:x1] + 0.5
        d = b - a
        ln = max(float(d @ d), 1e-9)
        t = np.clip(((xx - a[0]) * d[0] + (yy - a[1]) * d[1]) / ln, 0, 1)
        dist = np.hypot(xx - (a[0] + t * d[0]), yy - (a[1] + t * d[1]))
        L2[y0:y1, x0:x1][dist <= (wa + (wb - wa) * t) / 2] = 0.0


def redraw_liner(L2, eye, xs, up, x0, x1, top, bottom, inner_px=3.0, mid_px=9.0):
    """The paint's thick liner and wing go; a clean liner is drawn instead: along the upper lid from the inner corner,
    inner_px thick there, swelling to mid_px two thirds of the way, then turning off at eye["wing"][0] into a wing that
    tapers to a point at the paint's own wing tip (eye["wing"][1]). Chan's edit: thin, clean lines."""
    centre = 800
    inner_left = abs(x0 - centre) < abs(x1 - centre)
    for x in range(x0 - 110, x1 + 111):
        rs = runs(L2[top:bottom, x] < BLACK_AT)
        if not rs:
            continue
        if x0 <= x <= x1:
            u = float(np.interp(x, xs, up)) - top
            for s_, e_ in rs:
                if e_ >= u - 26 and s_ <= u + 4:                         # the liner (the crease lines sit higher)
                    L2[top + s_:top + e_, x] = 1.0
        elif (x > x1) if inner_left else (x < x0):                  # past the outer corner: the paint's wing
            for s_, e_ in rs:
                L2[top + s_:top + e_, x] = 1.0
    (wx, wy), tip = eye["wing"]
    inner_x = x0 if inner_left else x1
    path_x = np.linspace(inner_x, wx, 40)
    path = np.column_stack([path_x, np.interp(path_x, xs, up) - 0.5])
    share = np.linspace(0, 1, len(path))
    widths = inner_px + (mid_px - inner_px) * np.clip(share / 0.66, 0, 1)
    # the wing: a gentle curve from where it turns off to the tip, tapering
    t = np.linspace(0, 1, 16)[1:]
    ctrl = np.array([wx + (tip[0] - wx) * 0.55, wy - 6])
    wing = ((1 - t)[:, None] ** 2 * np.array([wx, wy]) + 2 * ((1 - t) * t)[:, None] * ctrl + (t ** 2)[:, None] * np.array(tip))
    path = np.vstack([path, wing])
    widths = np.concatenate([widths, mid_px * (1 - t) + 0.8 * t])
    stroke(L2, path, widths)


def drop_specks(L2, area, smallest=60):
    """Black specks in `area` smaller than `smallest` pixels go (the liner's frayed bits, hatching ends)."""
    ys, xs_ = np.nonzero(area)
    if len(ys) == 0:
        return
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs_.min(), xs_.max() + 1
    sub = (L2[y0:y1, x0:x1] < BLACK_AT) & area[y0:y1, x0:x1]
    lab = np.where(sub, np.arange(sub.size).reshape(sub.shape), -1)
    big = sub.size + 1
    while True:
        m = np.where(sub, lab, big)
        n = m.copy()
        n[1:] = np.minimum(n[1:], m[:-1]); n[:-1] = np.minimum(n[:-1], m[1:])
        n[:, 1:] = np.minimum(n[:, 1:], m[:, :-1]); n[:, :-1] = np.minimum(n[:, :-1], m[:, 1:])
        n = np.where(sub, n, -1)
        if np.array_equal(n, lab):
            break
        lab = n
    ids, counts = np.unique(lab[sub], return_counts=True)
    small = np.isin(lab, ids[counts < smallest]) & sub
    L2[y0:y1, x0:x1][small] = 1.0


def main():
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    px = mg.load_png(os.path.join(out, "paint.png"))
    L, alpha = lum(px)
    H, W = L.shape
    today = tones(L)
    rec = {"eyes": []}

    def picture(t, name):
        rgb = np.repeat(t[..., None], 3, -1)
        rgb = rgb * alpha[..., None] + (1 - alpha[..., None])     # outside the head: white
        mg.save_rgb(os.path.join(out, name), rgb.astype(np.float32))

    picture(today, "today.png")

    for variant in ("a", "b", "c"):
        rec["eyes"] = []
        L2 = L.copy()
        iris_draw = []
        unlit = np.zeros((H, W), bool)
        for eye in EYES:
            (cx, cy), r = eye["c"], eye["r"]
            xs, up, lo = eye_lids(L, eye)
            U = np.full(W, np.nan)
            Lo = np.full(W, np.nan)
            U[xs], Lo[xs] = up, lo
            yy, xx = np.mgrid[:H, :W]
            x0, x1 = xs.min(), xs.max()
            box = (xx > x0 - 90) & (xx < x1 + 40) & (yy > cy - r - 50) & (yy < cy + r + 70)
            span = (xx >= x0) & (xx <= x1)
            Ux = np.where(span, U[np.clip(xx, x0, x1)], np.inf)
            Lx = np.where(span, Lo[np.clip(xx, x0, x1)], -np.inf)
            # 1. round the eye: everything but the paint's black goes (lashes, the grey round the eye); under the lower
            #    lid (and below the wing beyond the corners) everything goes
            L2[box & (L2 >= BLACK_AT)] = 1.0
            L2[box & span & (yy > Lx + 4)] = 1.0
            corner_y = np.interp(np.clip(xx, x0, x1), xs, (up + lo) / 2)
            L2[box & ~span & (yy > corner_y + 2)] = 1.0
            # 2. inside the lids: the eye's white, and the lower lid as a clean line (3 px)
            inside = box & span & (yy > Ux) & (yy < Lx)
            L2[inside] = 1.0
            if variant == "c":
                redraw_liner(L2, eye, xs, up, x0, x1, int(cy - r - 50), int(cy + r))
                drop_specks(L2, box & ~inside)
            t = np.clip((xx - x0) / max(x1 - x0, 1), 0, 1)
            thick = 1.0 + 2.2 * np.sin(np.pi * t)            # 3 px in the middle, tapering to 1 at the corners
            if variant == "c":
                thick = 0.8 + 1.2 * np.sin(np.pi * t)        # a fine line: 2 px in the middle
            lid = box & span & (yy >= Lx - 0.5) & (yy < Lx + thick)
            L2[lid] = 0.0
            iris_draw.append((inside, eye))
            rec["eyes"].append({"centre": [cx, cy], "radius": r, "columns": [int(x0), int(x1)],
                                "upper_lid_mid": round(float(np.interp(cx, xs, up)), 1),
                                "lower_lid_mid": round(float(np.interp(cx, xs, lo)), 1)})
        # 3. the nose: cleared, then the bridge line and the nostril wings' top curves as lines
        x0, y0, x1, y1 = NOSE_BOX
        nose = L[y0:y1, x0:x1].copy()
        L2[y0:y1, x0:x1] = 1.0
        bx0, bx1 = BRIDGE_X
        bridge = L[y0:WING_BAND[0] - 20, bx0:bx1] < 0.8
        L2[y0:WING_BAND[0] - 20, bx0:bx1][bridge] = 0.0
        wing_rows = slice(WING_BAND[0], WING_BAND[1])
        dark = L[wing_rows, x0:x1] < 0.35
        for c in range(x1 - x0):
            rs = runs(dark[:, c])
            if rs:
                y = WING_BAND[0] + rs[0][0]
                L2[y:y + 3, x0 + c] = 0.0                                 # the top edge, 3 px (about 0.4 mm)
        t = tones(L2)
        # 4. the eyes drawn in: grey iris (a) or none (b), a fine rim, the pupil, a catch light
        for inside, eye in iris_draw:
            (cx, cy), r = eye["c"], eye["r"]
            iris = disc(t.shape, (cx, cy), r) & inside
            if variant == "c":
                t[inside] = SEEN["paper"]
                t[iris] = SEEN["grey"]
                t[disc(t.shape, (cx, cy + 4), 0.32 * r) & inside] = SEEN["black"]
                t[disc(t.shape, (cx - 0.28 * r, cy - 0.12 * r), 0.11 * r) & inside] = SEEN["paper"]
                unlit |= inside
                continue
            if variant == "a":
                t[iris] = SEEN["grey"]
                rim = iris & ~disc(t.shape, (cx, cy), r - 4)
                t[rim] = SEEN["black"]
                t[disc(t.shape, (cx, cy + 4), 0.32 * r) & inside] = SEEN["black"]
            else:
                t[disc(t.shape, (cx, cy + 4), 0.42 * r) & inside] = SEEN["black"]
            t[disc(t.shape, (cx - 0.28 * r, cy - 0.12 * r), 0.11 * r) & inside] = SEEN["paper"]
        picture(t, f"draft_{variant}.png")
        if variant == "c":
            mg.save_rgb(os.path.join(out, "draft_c_unlit.png"), np.repeat(unlit[..., None], 3, -1).astype(np.float32))

    with open(os.path.join(out, "eyes.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    print("FACEDRAFT", json.dumps({"eyes": [{k: e[k] for k in ("centre", "radius", "columns")} for e in rec["eyes"]]}))


if __name__ == "__main__":
    main()
