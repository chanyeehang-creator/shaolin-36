"""The test chamber's carved patterns (Chan's sketches, art-source/concept/20261209_concept_chamber_1.png and _2.png), drawn
as black ink lines on white, for game/art/shaders/ink_room.gdshader:

- carving_board.png: the white board over each prison door, framed, a 卷云 cloud scroll at either end.
- carving_panel.png: the panel on each book rack's plinth, a notched frame round a 如意 cloud medallion.

Run: python scripts/room_carvings.py   (writes into game/art/room/; then import: Godot --headless --path game --import)
"""
import math
import os
import sys

from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(__file__), "..", "game", "art", "room")
S = 4  # drawn this many times larger, then shrunk (smooth lines)


def spiral(cx, cy, r0, turns, start, sign, shrink=0.78):
    """Points of a spiral curling inward: radius r0 at angle `start`, `turns` turns, `sign` +1 anticlockwise on screen."""
    pts = []
    n = int(120 * turns)
    for i in range(n + 1):
        t = i / n
        a = start + sign * t * turns * 2 * math.pi
        r = r0 * (1 - shrink * t)
        pts.append((cx + r * math.cos(a), cy - r * math.sin(a)))
    return pts


def bezier(p0, p1, p2, p3, n=60):
    pts = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        x = u ** 3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t ** 3 * p3[0]
        y = u ** 3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t ** 3 * p3[1]
        pts.append((x, y))
    return pts


def stroke(d, pts, w):
    pts = [(x * S, y * S) for x, y in pts]
    d.line(pts, fill=0, width=int(w * S), joint="curve")
    r = w * S / 2
    for x, y in (pts[0], pts[-1]):
        d.ellipse([x - r, y - r, x + r, y + r], fill=0)


def cloud(d, ox, oy, k, flip, w):
    """One 卷云 scroll (about 220 x 150 at k = 1), its big curl at (ox, oy); flip = -1 mirrors it left to right."""
    def P(x, y):
        return (ox + flip * x * k, oy + y * k)

    def curl(cx, cy, r0, turns, start, sign):
        pts = spiral(0, 0, r0, turns, start, sign)
        return [P(cx + x, cy + y) for x, y in pts]

    # the big curl, opening down and toward the middle
    stroke(d, curl(0, 0, 52, 1.35, math.radians(250), +1), w)
    # its outer lobe sweeping round from the tail
    stroke(d, [P(x, y) for x, y in bezier((150, 58), (95, 70), (40, 72), (-8, 52))], w)
    stroke(d, [P(x, y) for x, y in bezier((-8, 52), (-60, 30), (-62, -40), (-20, -58))], w)
    # the small curl below, turning the other way
    stroke(d, curl(70, 30, 26, 1.2, math.radians(90), -1), w)
    stroke(d, [P(x, y) for x, y in bezier((70, 4), (108, 0), (118, 38), (92, 52))], w)
    # the tail running toward the board's middle, tapering
    stroke(d, [P(x, y) for x, y in bezier((150, 58), (175, 50), (190, 30), (215, 26))], w * 0.8)
    stroke(d, [P(x, y) for x, y in bezier((-20, -58), (20, -72), (60, -60), (82, -40))], w * 0.8)


def board(path):
    W, H = 1024, 256
    im = Image.new("L", (W * S, H * S), 255)
    d = ImageDraw.Draw(im)
    # a double frame
    for inset, w in ((10, 7), (26, 3)):
        d.rectangle([inset * S, inset * S, (W - inset) * S, (H - inset) * S], outline=0, width=w * S)
    cloud(d, 150, 118, 1.0, +1, 7)
    cloud(d, W - 150, 118, 1.0, -1, 7)
    im.resize((W, H), Image.LANCZOS).save(path)


def arc(cx, cy, r, a0, a1, n=24):
    """Points on a circle (maths angles in degrees, y up), from a0 to a1."""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy - r * math.sin(math.radians(a0 + (a1 - a0) * i / n)))
            for i in range(n + 1)]


def notched_frame(d, x0, y0, x1, y1, notch, w):
    """A frame whose corners are cut inward in a quarter circle (a 海棠 corner)."""
    pts = []
    pts += arc(x1, y0, notch, 180, 270)      # top right: from the top edge down to the right edge
    pts += arc(x1, y1, notch, 90, 180)       # bottom right
    pts += arc(x0, y1, notch, 0, 90)         # bottom left
    pts += arc(x0, y0, notch, 270, 360)      # top left
    pts.append(pts[0])
    stroke(d, pts, w)


def ruyi(d, cx, cy, k, w):
    """A 如意 cloud head: three round lobes, a curl under each side turning inward, and tails running out along the panel."""
    def P(x, y):
        return (cx + x * k, cy + y * k)

    # the outline over the top: left lobe, top lobe, right lobe (one line)
    pts = arc(-44, -6, 24, 250, 100) + arc(0, -30, 28, 200, -20) + arc(44, -6, 24, 80, -70)
    stroke(d, [P(x, y) for x, y in pts], w)
    for f in (+1, -1):
        # the curl under each side, turning in toward the middle
        sp = spiral(0, 0, 20, 1.2, math.radians(0 if f > 0 else 180), +1 if f > 0 else -1)
        stroke(d, [P(f * 26 + x, 24 + y) for x, y in sp], w)
        # the lower edge joining lobe and curl
        stroke(d, [P(f * x, y) for x, y in bezier((46, 18), (60, 30), (52, 46), (30, 44))], w)
        # the tails running out along the panel
        stroke(d, [P(f * x, y) for x, y in bezier((66, 12), (140, 0), (220, 34), (300, 20))], w * 0.8)
        stroke(d, [P(f * x, y) for x, y in bezier((262, 24), (290, 2), (322, -4), (346, 12))], w * 0.7)
    # the middle stem under the top lobe
    stroke(d, [P(x, y) for x, y in bezier((0, -2), (-8, 14), (8, 26), (0, 40))], w * 0.8)


def panel(path):
    W, H = 1024, 256
    im = Image.new("L", (W * S, H * S), 255)
    d = ImageDraw.Draw(im)
    d.rectangle([8 * S, 8 * S, (W - 8) * S, (H - 8) * S], outline=0, width=6 * S)
    notched_frame(d, 40, 36, W - 40, H - 36, 26, 5)
    ruyi(d, W / 2, H / 2 + 4, 1.3, 7)
    im.resize((W, H), Image.LANCZOS).save(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    board(os.path.join(OUT, "carving_board.png"))
    panel(os.path.join(OUT, "carving_panel.png"))
    print("written:", os.path.abspath(OUT))


if __name__ == "__main__":
    sys.exit(main())
