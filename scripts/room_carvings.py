"""The test chamber's carved patterns (Chan's sketches, art-source/concept/20261209_concept_chamber_1.png and _2.png), drawn
as black ink lines on white, for game/art/shaders/ink_room.gdshader:

- carving_board.png: the white board over each prison door, framed, a 卷云 cloud scroll at either end.
- carving_panel.png: the panel on each book rack's plinth, a notched frame round a 如意 cloud medallion.
  (Both carvings were the old chamber's; no room uses them since the environment brief's step E2.)
- hanging_scroll.png: the scripture hall's hanging scroll, abstract brush sweeps down the paper. They are no characters.
- far_view.png: the mountains past the moon gate, as three masks (far_view.gdshader): red the farthest ridge, green the nearer
  ones, blue the lines. Across: 1.35 radians either way; up: slopes -0.45 to 0.225 (0 is the eye's own height).

Run: python scripts/room_carvings.py   (writes into game/art/room/; then import: Godot --headless --path game --import)
"""
import math
import os
import random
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


def brush(d, rng, pts, wide, dry=0.0):
    """One brush stroke along bezier `pts`: it lands heavy, thins as it goes and ends in a flick; `dry` splits its tail."""
    path = bezier(*pts, n=160)
    for i, (x, y) in enumerate(path):
        t = i / (len(path) - 1)
        press = (0.75 + 0.35 * math.sin(math.pi * min(1, t * 2.2))) * (1 - t ** 3) + 0.06
        r = wide / 2 * press * (1 + rng.uniform(-0.04, 0.04))
        d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=0)
    # dry streaks: the hairs parting toward the end, paper showing between them
    for k in range(int(dry * 5)):
        off, start = rng.uniform(-0.32, 0.32) * wide, rng.uniform(0.35, 0.6)
        line = [(x + off * 0.7, y + off * 0.7) for i, (x, y) in enumerate(path) if i / len(path) > start]
        d.line([(x * S, y * S) for x, y in line], fill=255, width=max(1, int(wide * 0.07 * S)))


def hanging_scroll(path):
    W, H = 384, 1024
    rng = random.Random(36)
    im = Image.new("L", (W * S, H * S), 255)
    d = ImageDraw.Draw(im)
    # sweeps of a full brush one under another, all leaning the same way and none crossing, so nothing reads as a character
    for pts, wide, dry in (
        ([(286, 60), (300, 110), (250, 168), (176, 190)], 62, 0.0),
        ([(120, 168), (96, 200), (90, 236), (104, 262)], 30, 0.0),
        ([(318, 236), (262, 330), (170, 392), (52, 420)], 74, 1.0),
        ([(302, 372), (322, 410), (314, 446), (284, 470)], 34, 0.0),
        ([(226, 446), (190, 540), (132, 610), (62, 652)], 46, 0.8),
        ([(312, 560), (290, 650), (226, 742), (112, 796)], 84, 1.0),
        ([(296, 772), (290, 830), (258, 880), (204, 918)], 38, 0.6),
        ([(122, 872), (112, 898), (110, 922), (120, 944)], 28, 0.0),
    ):
        brush(d, rng, pts, wide, dry)
    im.resize((W, H), Image.LANCZOS).save(path)


def ridge(rng, W, base, every, high, low):
    """A ridge line across the picture: steep peaks about `every` pixels apart between the rows `high` and `low`, each flank broken
    by shoulders."""
    knots, x, up = [(-every, rng.uniform(high, low))], -every / 2, True
    while x < W + every:
        reach = rng.uniform(0.0, 0.55) if up else rng.uniform(0.6, 1.0)
        knots.append((x, high + (low - high) * reach))
        x += every * rng.uniform(0.32, 0.68)
        up = not up
    pts = []
    for (x0, y0), (x1, y1) in zip(knots, knots[1:]):
        for t, lean in ((0.0, 0.0), (0.3, rng.uniform(-0.16, 0.04)), (0.62, rng.uniform(-0.04, 0.16))):
            pts.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * min(1, max(0, t + lean))))
    return pts + [knots[-1], (W + every, base), (-every, base)]


def far_view(path):
    W, H = 2048, 512
    rng = random.Random(8)
    y = lambda slope: (0.225 - slope) / 0.675 * H   # a slope up from the eye, as a row
    far, near, line = (Image.new("L", (W * S, H * S), 0) for _ in range(3))
    df, dn, dl = (ImageDraw.Draw(m) for m in (far, near, line))
    big = lambda pts: [(px * S, py * S) for px, py in pts]

    def mist(cx, slope, wide, ink):
        """A bank of cloud: a scalloped top, paper from there down; a few of its lobes carry a hair line."""
        x = cx - wide / 2
        top = y(slope)
        while x < cx + wide / 2:
            r = rng.uniform(15, 34)
            edge = abs(x + r - cx) / (wide / 2)                    # lower toward its ends
            cy = top + 40 * edge * edge + rng.uniform(-5, 5)
            for d in (df, dn, dl):
                d.ellipse([(x - 4) * S, (cy - r) * S, (x + 2 * r + 4) * S, (cy + r) * S], fill=0)
                d.rectangle([(x - 4) * S, cy * S, (x + 2 * r + 4) * S, H * S], fill=0)
            if ink and rng.random() < 0.7:
                dl.arc([(x - 4) * S, (cy - r) * S, (x + 2 * r + 4) * S, (cy + r) * S], 190, rng.uniform(290, 345), fill=255, width=int(2.2 * S))
            x += r * rng.uniform(1.3, 1.7)

    # the sun: a paper disc in a hair line, standing in the gate as the fight's camera looks at it from the middle of the floor
    sx, sy, sr = 912, y(0.0), 38
    dl.ellipse([(sx - sr) * S, (sy - sr) * S, (sx + sr) * S, (sy + sr) * S], outline=255, width=int(2.2 * S))
    farthest = big(ridge(random.Random(12), W, H, 135, y(0.012), y(-0.075)))
    df.polygon(farthest, fill=255)
    dl.polygon(farthest, fill=0)   # (it hides the sun's line behind it)
    for x in range(0, W + 200, 260):
        mist(x + rng.uniform(-60, 60), -0.088 + rng.uniform(-0.008, 0.008), 250, False)
    dn.polygon(big(ridge(random.Random(21), W, H, 165, y(-0.03), y(-0.15))), fill=255)
    for x in range(0, W + 200, 230):
        mist(x + rng.uniform(-50, 50), -0.165 + rng.uniform(-0.012, 0.012), 330, True)
    # a last low spur here and there, standing out of the cloud, and the cloud before it
    dn.polygon(big(ridge(random.Random(5), W, H, 420, y(-0.2), y(-0.36))), fill=255)
    for x in range(0, W + 200, 210):
        mist(x + rng.uniform(-50, 50), -0.27 + rng.uniform(-0.015, 0.015), 300, True)
    Image.merge("RGB", (far, near, line)).resize((W, H), Image.LANCZOS).save(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    board(os.path.join(OUT, "carving_board.png"))
    panel(os.path.join(OUT, "carving_panel.png"))
    hanging_scroll(os.path.join(OUT, "hanging_scroll.png"))
    far_view(os.path.join(OUT, "far_view.png"))
    print("written:", os.path.abspath(OUT))


if __name__ == "__main__":
    sys.exit(main())
