"""Shaolin 36: the enemies' ink sheets: each drawn flat, as clean line and flat black, for game/art/shaders/ink_foe.gdshaderinc
(Chan, 2026-12-21: the enemies the same way as the hero; paper and ink only, the novice mostly black, the monk mostly white,
the master a mix).

  blender.cmd -b -P scripts/enemy_relief.py -- easy medium boss thin      (once: the sculpts seen straight on)
  blender.cmd -b -P scripts/enemy_sheets.py -- <easy|medium|boss|thin|skillful> [--only front,back,sides,head] [--fast] [--preview <folder>]
      [--look A|D] [--preview-only]  (the thin mob: A his drawing's darkest cloth black, D his trousers too)

Where the drawing comes from (nothing is invented):
- front and back: Chan's own drawings of each enemy (art-source/enemy_<which>/..._noline_front.png, _back.png), bent onto the
  model by matching points (enemy_sheets_marks.py);
- the sides and the sides of the head, of which there is no drawing: the folds, hems, belts and ears carved in the sculpt;
- every line is then laid down again as one tapered brush stroke, and the faces, ears and the monk's muscles are strokes laid by hand
  over the drawings (enemy_strokes.py, 2026-12-24);
- the eyes and brows: traced from the drawings by hand (enemy_sheets_marks.py), one side, the other the same turned over.
What is black is settled per enemy (zones_*): by the drawing's own greys, and by shapes marked by hand where they can't tell.
Inside black cloth the lines are paper, so its folds and edges still read.

A sheet's channels are distances to the edge of a shape (0.5 on the edge), as the hero's (hero_sheets.py):
  R lines (the opposite tone of what they lie on) · G black · B pale grey (shaved hair, the skillful enemy's shade), and where G and B both are the darker grey (his sash, his beard) · A fine marks, the same but left out from afar (pattern, script)
Writes game/art/characters/enemy_<which>/ink/{front,back,side,head}.png; the sizes below are repeated in ink_foe.gdshaderinc.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
import enemy_strokes  # noqa: E402
import hero_sheets as hs  # noqa: E402
from enemy_sheets_marks import (ARMS, BARE, BEADS, BEADS_SIZED, BLACK, EYES, GAME, GREY, MADE, PAPER, PLAIN, POINTS, SHOULDER, SKIN,  # noqa: E402
                                THIN_COLLAR, THIN_TROUSERS)
from hero_sheets import blur, distance, grow, joined, sample, smooth, strokes, thin, within, without_bits, without_holes  # noqa: E402

RES, HEAD_RES = 1000, 3000                       # sheet pixels per metre
RANGE, HEAD_RANGE = 0.008, 0.004
W, H, SIDE_W = 1.90, 1.80, 0.60                  # the front and back; each side
MAIN_FOLD = 330                                  # mm: a fold in black cloth at least this long is seen from the fight camera,
MAIN_LINE, FACE_LINE = 75, 24                    # and a line on paper, one on a face
HEAD_W, HEAD_H = 0.30, 0.36                      # each side of the head, from 1.80 m down
FINE = 2
RINGS = {"easy": 1712, "skillful": 1735}         # mm: the drawn 戒疤 lie above
THIN_LOOK = "D"                                  # the thin mob: see zones_thin


class Foe:
    def __init__(self, which):
        src = os.environ.get("ART_SOURCE", os.path.join(ROOT, "art-source"))
        self.which = which
        self.relief = dict(np.load(os.path.join(src, "work", f"enemy_{which}_relief.npz")))
        self.fit = json.load(open(os.path.join(src, "checks", GAME[which], "enemy_model.json"), encoding="utf-8"))
        self.drawing = {s: hs.load_grey(os.path.join(src, f"enemy_{which}", f"{MADE[which]}_concept_enemy_{which}_noline_{s}.png"))
                        for s in ("front", "back")}
        self.spread = {s: self._spread(t) for s, t in self.drawing.items()}
        self.beads = self._beads(*BEADS[which]) if which in BEADS else self._beads_sized(*BEADS_SIZED[which]) if which in BEADS_SIZED else []

    @staticmethod
    def _spread(tone):
        """How far each of the drawing's pixels lies inside the figure (px; its outline is the game's to draw), and the drawing
        with its colours carried on outward past that outline."""
        label, _, _ = hs.pieces(tone > 0.93)
        edge = np.unique(np.r_[label[0], label[-1], label[:, 0], label[:, -1]])
        deep = distance(~np.isin(label, edge[edge > 0]), 20).astype(np.float32)
        have = (deep > 7.5).astype(np.float32)
        out = np.where(have > 0, tone, 0).astype(np.float32)
        for r in (2, 4, 8, 16):
            near, n = blur(out * have, r), blur(have, r)
            fill = (have < 0.5) & (n > 0.004)
            out[fill] = near[fill] / n[fill]
            have[fill] = 1
        return deep, np.where(have > 0.5, out, 1.0).astype(np.float32)

    def bent(self, side, x, y):
        """Where points of a view (mm, x to the picture's right) lie on its drawing: column and row."""
        pts = POINTS[self.which][side] + ARMS
        c, m = (np.array([p[k] for p in pts], float) for k in (0, 1))
        n = len(m)

        def kernel(a, b):
            r2 = ((a[:, None] - b[None]) ** 2).sum(-1)
            return r2 * np.log(r2 + 1e-9) / 2

        A = np.zeros((n + 3, n + 3))
        A[:n, :n] = kernel(m, m) + np.eye(n) * 60.0
        A[:n, n:] = np.c_[np.ones(n), m]
        A[n:, :n] = A[:n, n:].T
        k = np.linalg.solve(A, np.r_[c, np.zeros((3, 2))])
        step = 16                                                # worked out on a coarse grid, filled in between
        gx, gy = (a[0] + (a[1] - a[0]) * step * np.arange(len(a) // step + 2) for a in (x, y))
        gy, gx = np.meshgrid(gy, gx, indexing="ij")
        g = np.stack([gx.ravel(), gy.ravel()], 1)
        at = (kernel(g, m) @ k[:n] + np.c_[np.ones(len(g)), g] @ k[n:]).reshape(gy.shape + (2,)).astype(np.float32)
        yy, xx = np.mgrid[0:len(y), 0:len(x)].astype(np.float32) / step
        u, v = sample(at[..., 0], yy, xx) / 1000, sample(at[..., 1], yy, xx) / 1000
        # as enemy_model.to_drawing: laid on by crown and soles, each arm stretched and lifted onto the model's
        d = self.fit["drawings"][side]
        px = (d["bottom"] - d["top"]) / 1.79
        mine = 1 if side == "front" else -1                      # (its picture's right is his left, from behind his right)
        for s, name in ((-1, "right"), (1, "left")):
            f = self.fit["arm_fit"][side][name]
            out = s * mine * u - f["shoulder_x"]
            w = np.clip(out / 0.25, 0, 1)
            w = w * w * (3 - 2 * w)
            u, v = np.where(out > 0, s * mine * (f["shoulder_x"] + out * f["stretch"]), u), np.where(out > 0, v + w * f["lift"], v)
        return d["centre"] + u * px, d["top"] + (1.79 - v) * px

    def laid(self, side, x, y, inner):
        """The drawing bent onto a view's grid: its colours carried on past the figure; the drawing itself less its outline (the
        outermost `inner` pixels); and where that is."""
        col, row = self.bent(side, x, y)
        deep, out = self.spread[side]
        t = sample(out, row, col)
        there = sample(deep, row, col, 0.0) > inner
        return t, np.where(there, sample(self.drawing[side], row, col), t).astype(np.float32), there

    def _beads(self, front, back):
        """The necklace's beads as balls (x, y, z, radius), fitted to the sculpt."""
        out = []
        for view, s, spots in (("front", 1, front), ("back", -1, back)):
            at = self.relief[view]
            for bx, by in spots:
                c, r = round((bx / 1000 + W / 2) * 1200), round((H - by / 1000) * 1200)
                p = at[r - 15:r + 16, c - 15:c + 16].reshape(-1, 3).astype(float)
                p = p[~np.isnan(p[:, 0])]
                p = p[s * p[:, 2] > (s * p[:, 2]).max() - 0.012]
                q = np.linalg.lstsq(np.c_[2 * p, np.ones(len(p))], (p ** 2).sum(1), rcond=None)[0]      # |p|2 = 2 p.c + (r2 - |c|2)
                radius = np.sqrt(max(q[3] + q[:3] @ q[:3], 0))
                if 0.012 < radius < 0.030:
                    out.append((*q[:3], radius))
        # (one the sculpt half hides comes out too small: all are about one size)
        usual = np.median([b[3] for b in out])
        out = [(*b[:3], b[3] if b[3] > 0.8 * usual else usual) for b in out]
        print("beads", len(out), "of", len(front) + len(back))
        return out


    def _beads_sized(self, front, back):
        """The same for beads whose radius was read off too: set as deep as the sculpt's surface at their middles."""
        out = []
        for view, s, spots in (("front", 1, front), ("back", -1, back)):
            for bx, by, r in spots:
                c, w = round((bx / 1000 + W / 2) * 1200), round((H - by / 1000) * 1200)
                z = np.nanmedian(self.relief[view][w - 2:w + 3, c - 2:c + 3, 2])
                out.append((s * bx / 1000, by / 1000, float(z) - s * r / 1000, r / 1000))
        return out


# ---------------------------------------------------------------- what is black

def mostly(t, below, mm, wide=2.2):
    """Where the drawing is darker than a tone across a width (mm): the cloth's own grey, whatever lines cross it."""
    return blur((t < below).astype(np.float32), wide * mm) > 0.55


def marked(shapes, x, y):
    """What lies in any of the hand-marked shapes (enemy_sheets_marks.py)."""
    out = np.zeros(x.shape, bool)
    for points in shapes:
        out |= within(np.array(points, float), x, y)
    return out


def zones_easy(t, x, y, side, mm):
    """The novice: tunic, trousers and shoes black; the sash and its tails, the collar and the patch paper, so his belt shows."""
    cloth = ((y > 400) & (y < 1600) & mostly(t, 0.915, mm, 3.0)) | ((y > 330) & (y < 401) & mostly(t, 0.76, mm)) | ((y < 105) & mostly(t, 0.74, mm))
    black = (np.abs(x) < 330) & cloth & ~((np.abs(x) > 262) & (y > 1200))            # (beyond: his arms' shade)
    black &= ~marked(SKIN["easy"][side], x, y)
    black |= (y < 62) & (np.abs(x) > 150)                                            # (his toecaps, whose shine is pale)
    return black, black & marked(PAPER["easy"][side], x, y) & (mostly(t, 0.69, mm) | ((y > 1082) & (y < 1166)))


def zones_medium(t, x, y, side, mm):
    """The monk: the sash with its tails, the armour's plates, the shoes and the tattoo black; all his other cloth paper."""
    black = marked(BLACK["medium"][side], x, y) | ((y < 90) & mostly(t, 0.66, mm))
    if side == "front":
        chest = marked([[(-160, 1545), (160, 1545), (170, 1430), (70, 1330), (30, 1240), (-30, 1240), (-70, 1330), (-170, 1430)]], x, y)
        black |= chest & (blur(t, 0.6 * mm) < 0.72) & ~((np.abs(x) < 70) & (y > 1480))
    return black, np.zeros_like(black)


def zones_boss(t, x, y, side, mm):
    """The master: the kasaya black, over a paper robe."""
    black = (y > 300) & (y < 1590) & mostly(t, 0.62, mm) & ~marked(SKIN["boss"][side], x, y)
    black |= marked(BLACK["boss"][side], x, y)
    black &= ~marked(PAPER["boss"][side], x, y)
    return black, np.zeros_like(black)


def zones_thin(t, x, y, side, mm):
    """The thin mob (Chan, 2026-12-21: a second easy enemy, only his look differs): his drawing's darkest cloth black, the collar's
    band, the sash and the shoes, on a paper tunic and trousers; look D blackens the trousers too (Chan's pick, 2026-12-21:
    "D black trousers look nicer")."""
    # where the collar's band can be (up to its top, round his neck), the sash, the shoes: the drawing's shade under his sleeves
    # is as dark, and isn't cloth
    cap = np.array(THIN_COLLAR[side], float)
    collar = (np.abs(x) < 142) & (y >= 1140) & (y < np.interp(x, cap[:, 0], cap[:, 1]))
    where = collar | ((np.abs(x) < 175) & (y > 1035) & (y < 1140)) | (y < 110)
    black = where & mostly(t, 0.68, mm) & ~marked(SKIN["thin"][side], x, y)
    if THIN_LOOK == "D":
        black |= marked(THIN_TROUSERS[side], x, y) & mostly(t, 0.80, mm, 3.0)
    return black, np.zeros_like(black)


def black_marks(which, side):
    """The shapes marked black for a view."""
    return BLACK[which][side] + (THIN_TROUSERS[side] if which == "thin" and THIN_LOOK == "D" else [])


def zones_skillful(t, x, y, side, mm):
    """The skillful enemy (Chan, 2026-12-24: mostly white or grey, with dark tones on his robe): black only down the deepest folds; his beads are
    black, his sash and the shade round the folds grey (cloth_greys)."""
    return enemy_strokes.shade(x, y, enemy_strokes.SHADE[side]) & ~marked(BARE[side] + GREY["skillful"][side], x, y), np.zeros(x.shape, bool)


ZONES = {"easy": zones_easy, "medium": zones_medium, "boss": zones_boss, "thin": zones_thin, "skillful": zones_skillful}


def settle(black, light, mm, small=260):
    """The black as clean shapes."""
    b = smooth(without_holes(without_bits(smooth(black, 1.2 * mm), 10 * mm, small * mm * mm), small * mm * mm), 1.0 * mm)
    if light.any():
        b &= ~smooth(without_holes(without_bits(smooth(light, 1.2 * mm), 14 * mm, small * mm * mm), small * mm * mm), 1.0 * mm)
    return b


def lines_on(ink, black, mm, keep=1.4, short=9):
    """Lines clear of the black's own edges (there the edge is the line), and inside it no wider than a fold."""
    inside = thin(ink & black, 2.2 * mm) & (distance(black, 3.5 * keep * mm + 1) > 3.5 * keep * mm)
    outside = ink & ~black & (distance(~black, keep * mm + 1) > keep * mm)
    return without_bits(outside, short * mm) | without_bits(inside, 1.5 * short * mm)


def eyes(which, x, y):
    """The traced eyes and brows on a grid (mm) seen from the front: their ink, and the place they take from the drawn lines."""
    e = EYES[which]
    out = np.abs(x - e["middle"])
    near = (np.abs(out - e["at"][0]) < 48) & (np.abs(y - e["at"][1]) < 40)
    c, r = e["iris"][0] - (out[near] - e["at"][0]) / e["mm"], e["iris"][1] - (y[near] - e["at"][1]) / e["mm"]
    shapes = {k: hs.outline(v) for k, v in e["shapes"].items()}
    ink = np.logical_or.reduce([within(p, c, r) for p in shapes.values()])
    lid, lower = shapes["lid"], shapes["lower"]
    under = lid[lid[:, 0].argmax():]
    under = under[np.argsort(under[:, 0])]
    low = lower[np.argsort(lower[:, 0])]
    below = r > np.interp(c, under[:, 0], under[:, 1]) - 0.3
    iris = (np.hypot(c - e["iris"][0], r - e["iris"][1]) < e["iris"][2]) & below
    white = below & (r < np.interp(c, low[:, 0], low[:, 1])) & (c > low[0, 0]) & (c < low[-1, 0])
    full, taken = np.zeros(x.shape, bool), np.zeros(x.shape, bool)
    full[near], taken[near] = ink | iris, ink | iris | white
    return full, taken


# ---------------------------------------------------------------- the sheets

def most_near(a, r):
    """The largest value within r pixels (a square)."""
    for axis in (0, 1):
        out = a.copy()
        for k in range(1, r + 1):
            for way in (k, -k):
                out = np.maximum(out, np.roll(a, way, axis))
        a = out
    return a


def carved(at, axis, sign, mm, faint, sure):
    """The sculpt's own lines seen from one side, along the bottom of every fold and the foot of every edge: how strongly each
    place belongs to one (0.5 on a line's edge), and how far it lies inside him (mm, to 8)."""
    on = ~np.isnan(at[..., 0])
    d = np.where(on, sign * at[..., axis], 0).astype(np.float32) * 1000
    part = {s: blur(d, s * mm) / np.maximum(blur(on.astype(np.float32), s * mm), 1e-3) for s in (2.6, 0.5)}
    deep = np.where(on, part[2.6] - part[0.5], 0)
    most = most_near(deep, max(1, round(2.4 * mm)))
    line = (deep > faint) & (deep > 0.55 * most)
    label, size, _ = hs.pieces(line)
    peak = np.zeros(len(size), np.float32)
    np.maximum.at(peak, label.ravel(), np.where(line, deep, 0).ravel())
    keep = peak > sure
    keep[0] = False
    # (where he was cut to look past his arms there is an edge that isn't his)
    cut = grow(on & (np.abs(at[..., 0]) > 0.296), 7 * mm)
    return blur((keep[label] & ~cut).astype(np.float32), 0.35 * mm), distance(on, 8 * mm) / mm


def folds(seen, zone, black, mm, long_mm, faint, sure):
    """The drawing's lines; in black cloth only what is darker than the cloth round it, however dark the cloth."""
    light = strokes(seen, zone & ~black, mm, long_mm, faint, sure)
    return (light & ~black) | (strokes(seen + 0.4, zone, mm, long_mm, faint, sure * 0.8) & black)


def far_folds(lines, black, mm, paper_mm=MAIN_LINE, dense=None):
    """Splits the lines: those that stay from the fight camera, and the shorter ones, which go with the fine marks: folds in black
    cloth, so the black holds together as one shape (01-world.md), short lines on paper, and all where they crowd (dense)."""
    main = without_bits(lines & black, MAIN_FOLD * mm) | without_bits(lines & ~black, paper_mm * mm)
    if dense is not None:
        main &= ~dense
    return main, lines & ~main


def body_sheet(foe, side, res):
    mm = res / 1000
    x = ((np.arange(round(W * res)) + 0.5) / res - W / 2) * 1000
    y = (H - (np.arange(round(H * res)) + 0.5) / res) * 1000
    t, seen, there = foe.laid(side, x, y, 6.5)
    X, Y = np.meshgrid(x, y)
    black = settle(*ZONES[foe.which](t, X, Y, side, mm), mm)
    whole = hs.without_holes(joined(black, 8 * mm), 1600 * mm * mm) & ~marked(PAPER["boss"]["front"], X, Y) if foe.which == "boss" else black
    script, black = whole & ~black, black | whole                # (the script on the kasaya: pattern, not paper cloth)
    zone = there & (np.abs(X) < 695)                             # (his hands are another pair)
    drawn = folds(seen, zone, black, mm, 8, 0.075, 0.22)
    if foe.which == "skillful":                                  # (the necklace is laid by the sculpt's beads)
        drawn = drawn & ~near_beads(foe, side, X, Y)
    # (the skillful enemy's drawing is hatched: where lines run together they are lines still, not a patch)
    ink = enemy_strokes.redrawn(drawn, mm, solid=18.0 if foe.which == "skillful" else 6.0)
    if foe.which == "medium":
        ink = by_hand(foe, side, x, y, ink, drawn)
    if foe.which == "skillful":
        place, laid = enemy_strokes.forearms(X, Y, side == "back")
        ink = (ink & ~(place & (np.abs(X) > (0 if side == "back" else 540)))) | laid
    fine = np.zeros_like(ink)
    if foe.which == "boss":
        # the kasaya's white pattern, and the robe's grey one
        white = (blur(seen, 0.5 * mm) - blur(seen, 4 * mm) > 0.07) & grow(black, 1 * mm) & zone
        fine = without_bits(smooth(white, 0.5 * mm) | script, 9 * mm, 10 * mm * mm)
        if side == "front":
            # (the folds of his robe are drawn with a broad brush: as lines)
            robe = marked(PAPER["boss"][side], X, Y)
            ink = (ink & ~robe) | without_bits(thin(ink & robe, 2.4 * mm), 28 * mm)
            soft = blur(seen, 0.5 * mm)
            grey = (soft < 0.86) & (soft > 0.42) & ~black & (Y < 900) & (Y > 225) & (np.abs(X) < 262)
            marks = without_bits(smooth(grey & ~grow(soft < 0.42, 2.0 * mm), 0.4 * mm), 8 * mm, 6 * mm * mm) & ~mostly(t, 0.83, mm, 6.0)
            marks &= ~marked(PLAIN["boss"]["front"], X, Y)
            ink &= ~grow(marks, 0.8 * mm)
            fine |= marks
    if side == "front":
        eye_ink, taken = eyes(foe.which, X, Y)
        ink = (ink & ~grow(taken, 1.6 * mm)) | eye_ink
    lines = lines_on(ink, black, mm)
    fine &= ~grow(lines, 0.6 * mm)
    # (the novice's sash and its tails are all small folds)
    dense = marked(PAPER["easy"][side][2:], X, Y) if foe.which == "easy" else None
    lines, short = far_folds(lines, black, mm, dense=dense)
    fine |= short
    return add_beads(foe, black, lines, fine, X, Y, side, mm)


def by_hand(foe, side, x, y, ink, drawn):
    """The monk's drawn muscles in the place of the traced ones."""
    place, laid, kept, script = enemy_strokes.monk(side, *foe.bent(side, x, y))
    return (ink & (~place | kept) & ~script) | (drawn & script) | (laid & ~script & ~grow(ink & kept & place, 2))


def near_beads(foe, view, x, y):
    """Where the skillful enemy's necklace lies in a view: the drawing's own beads, and the sculpt's, are left out there."""
    out = np.zeros(x.shape, bool)
    for bx, by, bz, r in foe.beads:
        if view in ("front", "back"):
            s = 1 if view == "front" else -1
            seen, cx = s * bz > -0.03, s * bx
        else:
            seen, cx = (bx > 0) == (view == "left"), -bz if view == "left" else bz
        if seen:
            out |= np.hypot(x - cx * 1000, y - by * 1000) < r * 1000 + 7
    return out


def add_beads(foe, black, lines, fine, X, Y, side, mm):
    """The master's necklace: black beads, each with a paper rim and a paper glint. Gives the sheet's three shapes in order."""
    for bx, by, bz, r in foe.beads:
        if side in ("front", "back"):
            s = 1 if side == "front" else -1
            cx = bx * s
            if s * bz < -0.03:
                continue
        else:
            cx = -bz if side == "left" else bz
            if (bx > 0) != (side == "left"):
                continue
        r, cx, cy = r * 1000, cx * 1000, by * 1000
        rows, cols = np.abs(Y[:, 0] - cy) < r + 4, np.abs(X[0] - cx) < r + 4
        if not rows.any() or not cols.any():
            continue
        at = np.ix_(rows, cols)
        d = np.hypot(X[at] - cx, Y[at] - cy)
        whole, core = d < r * 1.04, d < r * 1.04 - 3.2
        glint = np.hypot(X[at] - cx + 0.36 * r, Y[at] - cy - 0.40 * r) < 0.17 * r
        black[at], lines[at], fine[at] = (black[at] & ~whole) | core, (lines[at] & ~whole) | glint, fine[at] & ~whole
    return lines, black, fine


def side_sheet(foe, side, res):
    """His left or right side: the sculpt's lines, over the black marked for it."""
    mm = res / 1000
    n, m = round(SIDE_W * res), round(H * res)
    px, py = (np.arange(n) + 0.5) / res - SIDE_W / 2, H - (np.arange(m) + 0.5) / res
    line, deep = carved(foe.relief[side], 0, 1 if side == "left" else -1, 1.2, 0.28, 0.75)
    rows, cols = np.meshgrid((H - py) * 1200 - 0.5, (px + SIDE_W / 2) * 1200 - 0.5, indexing="ij")
    X, Y = np.meshgrid(px * 1000, py * 1000)
    black = smooth(marked(black_marks(foe.which, side), X, Y) & ~marked(PAPER[foe.which][side], X, Y), 2.0 * mm)
    if foe.which == "skillful":
        black |= smooth(zones_skillful(None, X, Y, side, mm)[0], 1.0 * mm)
    ink = (sample(line, rows, cols, 0.0) > 0.5) & (sample(deep, rows, cols, 0.0) > 5) & ~marked(PLAIN[foe.which][side], X, Y)
    if foe.which == "skillful":
        ink &= ~near_beads(foe, side, X, Y) & ~((np.abs(X) < 160) & (Y > 380) & (Y < 540))
    ink = enemy_strokes.redrawn(smooth(joined(ink, 1.0 * mm), 0.5 * mm), mm, short=26, gap=9, least=1.8, solid=18.0 if foe.which == "skillful" else 6.0)
    if foe.which in enemy_strokes.SIDE:
        ink |= enemy_strokes.by_side(foe.which, X, Y, side == "right")
    lines, fine = far_folds(lines_on(ink, black, mm), black, mm)
    return add_beads(foe, black, lines, fine, X, Y, side, mm)


def head_tile(foe, view, res):
    mm = res / 1000
    x = ((np.arange(round(HEAD_W * res)) + 0.5) / res - HEAD_W / 2) * 1000
    y = (H - (np.arange(round(HEAD_H * res)) + 0.5) / res) * 1000
    X, Y = np.meshgrid(x, y)
    if view in ("front", "back"):
        t, seen, there = foe.laid(view, x, y, 6.0)
        black = settle(*ZONES[foe.which](t, X, Y, view, mm), mm)
        drawn = without_bits(folds(seen, there, black, mm, 6.0, 0.10, 0.30), 9 * mm, 9 * mm * mm)
        ink = enemy_strokes.redrawn(drawn, mm, short=9, gap=4, least=1.0, most=2.4, solid=5.0, ease=1.6)
        if foe.which == "medium":
            ink = by_hand(foe, view, x, y, ink, drawn)
        if foe.which == "skillful":
            # (and his ears: laid by hand from the front, from behind their outline is enough)
            ink &= ~near_beads(foe, view, X, Y) & ~((np.abs(X) > (80 if view == "front" else 0)) & (Y > 1560))
        chin = {"easy": 1551, "medium": 1539, "boss": 0, "thin": 1536, "skillful": 0}[foe.which]
        if view == "front":
            # (under his chin the drawing is hatched and black: only the chin's own line)
            under = (np.abs(X) < 75) & (Y > chin - 42) & ~black
            ink &= ~(under & (Y < chin - 4)) & ~(under & (Y < chin + 9) & ~thin(ink, 1.3 * mm))
            place, laid = enemy_strokes.face(foe.which, *foe.bent(view, x, y))
            ink = (ink & ~place) | (laid & ~black)
            eye_ink, taken = eyes(foe.which, X, Y)
            ink = (ink & ~grow(taken, 0.8 * mm)) | eye_ink
    else:
        line, deep = carved(foe.relief["head_" + view], 0, 1 if view == "left" else -1, 3.0, 0.22, 0.6)
        rows, cols = (1800 - Y) * 3 - 0.5, (X + 150) * 3 - 0.5
        edge = np.array(SHOULDER[foe.which], float) * (1 if view == "left" else -1, 1)
        edge = edge[np.argsort(edge[:, 0])]
        black = smooth(marked(black_marks(foe.which, view), X, Y) & (Y < np.interp(x, edge[:, 0], edge[:, 1])[None]), 1.0 * mm)
        ink = (sample(line, rows, cols, 0.0) > 0.5) & (sample(deep, rows, cols, 0.0) > 2.5)
        if foe.which == "skillful":                              # (his eye there is the front tile's)
            ink &= ~near_beads(foe, view, X, Y) & ~((np.abs(X) > 45) & (Y > 1632))
        ink = enemy_strokes.redrawn(smooth(joined(ink, 0.6 * mm), 0.3 * mm), mm, short=12, gap=4, least=1.1, most=2.2, solid=14.0, ease=1.6)
        place, laid = enemy_strokes.ear(foe.which, X, Y, view == "right")
        ink = (ink & ~place) | laid
        if foe.which == "boss":                                  # (the hollow of his cheek, between the lines)
            ink = thin(ink, 1.2 * mm)
    # From afar a face is its eyes, brows, nose and mouth; the neck and the shaved head are plain.
    lines, fine = far_folds(lines_on(ink, black, mm, 1.0), black, mm, FACE_LINE)
    kept = eyes(foe.which, X, Y)[1] if view == "front" else np.zeros_like(black)
    if foe.which in RINGS:                                       # (the drawing's own rings: the 戒疤 are the shader's, on every enemy alike)
        lines, fine = lines & (Y < RINGS[foe.which]), fine & (Y < RINGS[foe.which])
    plain = (Y < {"easy": 1520, "medium": 1510, "boss": 0, "thin": 1505, "skillful": 1490}[foe.which]) | (Y > 1735)
    lines, fine = (lines | (fine & kept)) & ~plain, (fine & ~kept) | (lines & plain)
    return add_beads(foe, black, lines, fine, X, Y, view, mm)


def cloth_greys(foe, side, res):
    """The skillful enemy's two flat greys on a body sheet: the pale one where his drawing is hatched, the darker one where it is
    hatched deepest and on his sash; at his sides, broad strokes laid by hand."""
    if foe.which not in GREY:
        return None
    mm = res / 1000
    w = SIDE_W if side in ("left", "right") else W
    x, y = ((np.arange(round(w * res)) + 0.5) / res - w / 2) * 1000, (H - (np.arange(round(H * res)) + 0.5) / res) * 1000
    X, Y = np.meshgrid(x, y)
    bare = marked(BARE[side], X, Y) | near_beads(foe, side, X, Y)
    if side in ("front", "back"):
        _, seen, there = foe.laid(side, x, y, 6.5)
        soft = blur(np.where(there, seen, 1).astype(np.float32), 5 * mm)
        pale, dark = (without_bits(smooth((soft < tone) & ~bare, 2.5 * mm), 26 * mm, 420 * mm * mm) for tone in (0.905, 0.79))
    else:
        pale, dark = (enemy_strokes.shade(X, Y, strokes) & ~bare for strokes in enemy_strokes.GREYS[side])
    sash = smooth(marked(GREY[foe.which][side], X, Y), 1.5 * mm) & ~near_beads(foe, side, X, Y)
    dark = smooth(dark, 1.5 * mm) | sash
    if side == "front":                                          # (its tip hangs below the head's sheet)
        beard = enemy_strokes.beard(foe.which, *foe.bent(side, x, y))[0]
        dark |= grow(beard, 9 * mm) & (Y < 1515) & (Y > 1445) & ~near_beads(foe, side, X, Y)
    pale = smooth(pale, 2 * mm) & ~dark
    # (not as a thin rim round the darker one)
    return pale & grow(distance(pale, 5 * mm) > 4 * mm, 4.5 * mm), dark


def cap_sheet(foe):
    """The shaved hair on the head's sheet, for the enemy who shows it."""
    if foe.which not in enemy_strokes.CAP:
        return None
    outline = {v: np.array(p, float) for v, p in enemy_strokes.CAP[foe.which].items()}
    res = HEAD_RES * FINE
    x, y = np.meshgrid(((np.arange(round(HEAD_W * res)) + 0.5) / res - HEAD_W / 2) * 1000, (H - (np.arange(round(HEAD_H * res)) + 0.5) / res) * 1000)
    out = {v: within(outline[v], x, y) for v in outline}
    # (from the side, his brow and his nape take the front's and the back's hairline, by where each spot sits on him: so they meet)
    for v in ("left", "right"):
        at = foe.relief["head_" + v]
        r, c = np.clip(((1800 - y) * 3).astype(int), 0, at.shape[0] - 1), np.clip(((x + 150) * 3).astype(int), 0, at.shape[1] - 1)
        across, ahead = at[r, c, 0] * 1000, at[r, c, 2] * 1000
        for view, there in (("front", ahead > 45), ("back", (ahead < -58) & ((np.abs(across) < 72) | (foe.which != "skillful")))):
            out[v][there] = within(outline[view], across[there], y[there])
    f, b, l, r = (smooth(out[v], 2.0 * res / 1000) for v in ("front", "back", "left", "right"))
    return np.vstack([np.hstack([f, b]), np.hstack([l, r])])


def beard_sheet(foe):
    """The beard on the head's sheet (the darker grey; its front tile serves the whole face), for the enemy who has one in colour."""
    if foe.which not in enemy_strokes.BEARD:
        return None
    res = HEAD_RES * FINE
    x, y = ((np.arange(round(HEAD_W * res)) + 0.5) / res - HEAD_W / 2) * 1000, (H - (np.arange(round(HEAD_H * res)) + 0.5) / res) * 1000
    # (the beard a little past its drawn edge, so its sides are covered; the neck behind it the shader leaves out)
    beard, moustache = enemy_strokes.beard(foe.which, *foe.bent("front", x, y))
    front = (grow(beard, 5 * res / 1000) & (y < 1562)[:, None] | grow(beard, 13 * res / 1000) & (y < 1532)[:, None] | beard | moustache) & ~near_beads(foe, "front", *np.meshgrid(x, y))
    none = np.zeros_like(front)
    return np.vstack([np.hstack([smooth(front, 0.4 * res / 1000), none]), np.hstack([none, none])])


def main():
    global FINE, THIN_LOOK
    argv = sys.argv[sys.argv.index("--") + 1:]
    value = lambda k: argv[argv.index(k) + 1] if k in argv else None
    preview, only = value("--preview"), (value("--only") or "front,back,sides,head").split(",")
    THIN_LOOK = value("--look") or THIN_LOOK
    if "--fast" in argv:                                         # a rough look, for working on this script
        FINE = hs.FINE = 1
    for which in ("easy", "medium", "boss", "thin", "skillful"):
        if which not in argv:
            continue
        foe = Foe(which)
        folder = os.path.join(ROOT, "game", "art", "characters", f"enemy_{which}", "ink")
        os.makedirs(folder, exist_ok=True)

        def write(name, masks, res, rng, pale=None, dark=None):
            none = np.zeros_like(masks[1])
            pale, dark = none if pale is None else pale & ~masks[1], none if dark is None else dark & ~masks[1]
            if preview:
                tone = np.where(masks[1], 0.07, np.where(dark, 0.47, np.where(pale, 0.78, 0.96)))
                tone = np.where(masks[0] | masks[2], np.where(masks[1], 0.96, 0.07), tone)
                hs.save_png(os.path.join(preview, f"{which}{THIN_LOOK if which == 'thin' else ''}_{name}.png"), tone[::FINE, ::FINE])
            if "--preview-only" in argv:
                return
            # (the darker grey is where black and pale grey both are)
            a = [hs.field(m, res, rng) for m in (masks[0], masks[1] | dark, masks[2])]
            hs.save_png(os.path.join(folder, name + ".png"), np.stack([a[0], a[1], hs.field(pale | dark, res, rng) if (pale | dark).any() else np.zeros_like(a[0]), a[2]], -1))

        for side in ("front", "back"):
            if side in only:
                write(side, body_sheet(foe, side, RES * FINE), RES, RANGE, *(cloth_greys(foe, side, RES * FINE) or ()))
        if "sides" in only:
            two = [side_sheet(foe, s, RES * FINE) for s in ("left", "right")]
            greys = [cloth_greys(foe, s, RES * FINE) for s in ("left", "right")]
            write("side", [np.hstack(pair) for pair in zip(*two)], RES, RANGE, *([np.hstack(pair) for pair in zip(*greys)] if greys[0] else ()))
        if "head" in only:
            f, b, l, r = (head_tile(foe, v, HEAD_RES * FINE) for v in ("front", "back", "left", "right"))
            write("head", [np.vstack([np.hstack([f[k], b[k]]), np.hstack([l[k], r[k]])]) for k in range(3)], HEAD_RES, HEAD_RANGE, cap_sheet(foe), beard_sheet(foe))


if __name__ == "__main__":
    main()
