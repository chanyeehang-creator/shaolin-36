"""The summit courtyard's three pictures (the environment brief, step E5; its reference 04-summit-courtyard.png), for
game/art/room/ (then import: Godot --headless --path game --import):

- summit_ridges.png: the mountains all the way round, as masks (cloud_sea.gdshader): red the farthest, green the nearer ones. Across:
  the whole circle, starting behind the entry (-X); up: slopes -0.17 to 0.13 from the eye (the horizon a little low, so the fight camera sees the peaks).
- summit_clouds.png: the sea of cloud, four connected rows, one under the other, nearest first (ROWS; the sizes are repeated in
  cloud_sea.gdshader: change both). Traced from Chan's two drawings of it (art-source/concept/20261222_concept_cloudsea_near.jpg and
  _middle.jpg; 2026-12-22): one wave of each, which closes on itself and on the other. Each row closes after a third of the
  circle, so the shader can slide it round for ever. Masks: red the shapes in the light tint, green the lines, blue the shapes in the
  darker tint, alpha the clouds and everything under them.
- pine.png: the old pine on its rock (pine.gdshader), as masks: red ink, green the wash, blue the whole shape.

Run: python scripts/summit_scenery.py [preview.png]
"""
import math
import os
import random
import sys

from concurrent.futures import ThreadPoolExecutor

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageOps, ImageStat

OUT = os.path.join(os.path.dirname(__file__), "..", "game", "art", "room")
S = 4  # drawn this many times larger, then shrunk (smooth edges)


def ridges(path):
    W, H, low, high = 4096, 256, -0.1, 0.2
    red, green = (Image.new("L", (W * 2, H * 2), 0) for _ in range(2))
    row = lambda slope: (high - slope) / (high - low) * H * 2

    def mountain(d, rng, turn, wide, top):
        """A mountain `turn` degrees round from the entry, `wide` degrees across, up to the slope `top`: a main peak off its middle,
        lower ones down both flanks."""
        cx, half, lean = turn / 360 * W * 2, wide / 720 * W * 2, rng.uniform(-0.25, 0.25)
        pts, n = [], 14
        for i in range(n + 1):
            t = -1 + 2 * i / n
            fall = max(0.0, 1 - abs(t - lean) / (1 - lean if t > lean else 1 + lean)) ** 1.15
            jag = (0.13 if i % 2 else -0.05) * (1 - fall * 0.7) * rng.uniform(0.5, 1.2)
            pts.append((cx + (t + rng.uniform(-0.03, 0.03)) * half, -0.09 + (top + 0.09) * max(0.0, fall + jag)))
        for wrap in (-2 * W, 0, 2 * W):
            shape = [(x + wrap, row(s)) for x, s in pts]
            d.polygon(shape + [(shape[-1][0], 2 * H), (shape[0][0], 2 * H)], fill=255)

    dr, dg = ImageDraw.Draw(red), ImageDraw.Draw(green)
    rng = random.Random(4)
    for turn, wide, top in ((20, 60, 0.07), (75, 50, 0.055), (118, 64, 0.085), (165, 50, 0.06), (205, 70, 0.09), (262, 56, 0.06), (300, 60, 0.08), (345, 50, 0.055)):
        mountain(dr, rng, turn, wide, top)
    for turn, wide, top in ((48, 40, 0.06), (140, 34, 0.05), (222, 46, 0.115), (246, 30, 0.06), (322, 44, 0.095)):
        mountain(dg, rng, turn, wide, top)
    Image.merge("RGB", (red, green, Image.new("L", red.size, 0))).resize((W, H), Image.LANCZOS).save(path)


SEA = os.path.join(os.path.dirname(__file__), "..", "art-source", "concept", "20261222_concept_cloudsea_{}.jpg")
# One wave on the drawings: its left edge, width, rows, and how much lower its right edge lies than its left.
WAVE_X, WAVE_W, WAVE_TOP, WAVE_H, WAVE_DROP = 174, 678, 184, 390, 2
BIG = 3   # traced this many times larger


def wave(name):
    """One wave of a drawing, its right edge bent to meet its left: its lines, the cloud and all under it, and its shapes in the
    light and the darker tint."""
    page = Image.open(SEA.format(name)).convert("L")
    soft = page.filter(ImageFilter.GaussianBlur(1.5))
    # How far off the two edges are, every 30 rows down: the drop that matches best.
    step, look = 30, 14
    drops = []
    for y in range(0, WAVE_H, step):
        left = soft.crop((WAVE_X, WAVE_TOP + y - 6, WAVE_X + look, WAVE_TOP + y + step + 6))
        off = lambda d: ImageStat.Stat(ImageChops.difference(left, soft.crop((WAVE_X + WAVE_W, WAVE_TOP + y - 6 + d, WAVE_X + WAVE_W + look, WAVE_TOP + y + step + 6 + d)))).mean[0]
        drops.append(min(range(-5, 10), key=lambda d: (off(d) + 0.15 * abs(d - WAVE_DROP), abs(d - WAVE_DROP))))
    drop = lambda y: (lambda t: drops[int(t)] + (drops[min(int(t) + 1, len(drops) - 1)] - drops[int(t)]) * (t - int(t)))(min(max(y / step - 0.5, 0), len(drops) - 1))
    mesh, bend = [], 120                                    # (bent over the last `bend` columns)
    share = lambda x: max(0.0, (x - (WAVE_W - bend)) / bend) ** 2
    cols = [0, WAVE_W - bend] + list(range(WAVE_W - bend + 10, WAVE_W + 1, 10))
    for x0, x1 in zip(cols, cols[1:]):
        for y0 in range(0, WAVE_H, 10):
            at = lambda x, y: (WAVE_X + x, WAVE_TOP + y + drop(y) * share(x))
            mesh.append(((x0, y0, x1, y0 + 10), (*at(x0, y0), *at(x0, y0 + 10), *at(x1, y0 + 10), *at(x1, y0))))
    flat = page.transform((WAVE_W, WAVE_H), Image.MESH, mesh, Image.BICUBIC)
    # three side by side, so the blurs and the floods don't stop at the edges
    three = Image.new("L", (3 * WAVE_W, WAVE_H))
    for k in range(3):
        three.paste(flat, (k * WAVE_W, 0))
    cut = lambda m, at: m.point(lambda v: 255 if v > at else 0)
    ink = ImageOps.invert(three).resize((three.width * BIG, WAVE_H * BIG), Image.BICUBIC).filter(ImageFilter.GaussianBlur(2.4))
    line = cut(cut(ink, 95).filter(ImageFilter.GaussianBlur(2)), 127)
    shapes = line.resize((three.width, WAVE_H), Image.BILINEAR).point(lambda v: 255 if v > 60 else 0)
    shapes.paste(0, (0, 0, three.width, 1))
    ImageDraw.floodfill(shapes, (0, 0), 1)                  # the sky over the clouds
    above = shapes.point(lambda v: 255 if v == 1 else 0)
    ImageDraw.floodfill(shapes, (0, WAVE_H - 1), 2)         # what is under them stays paper
    tints = [Image.new("L", shapes.size, 0) for _ in range(2)]
    rng = random.Random(5 if name == "near" else 9)
    while True:                                             # every closed shape in turn, by its first empty pixel
        empty = shapes.point(lambda v: 255 if v == 0 else 0)
        box = empty.getbbox()
        if not box:
            break
        seed = (empty.crop((0, box[1], shapes.width, box[1] + 1)).getbbox()[0], box[1])
        ImageDraw.floodfill(shapes, seed, 100)
        shape = shapes.point(lambda v: 255 if v == 100 else 0)
        shapes.paste(3, (0, 0), shape)
        x0, _, x1, _ = shape.getbbox()
        area = shape.histogram()[255]
        inside = x0 >= WAVE_W and x1 <= 2 * WAVE_W         # (one that crosses the join stays paper, so both sides agree)
        pick = rng.random()
        if inside and area > 150 and pick < 0.42:
            tints[0 if pick < 0.32 else 1].paste(255, (0, 0), shape)
    grown = [t.filter(ImageFilter.MaxFilter(5)) for t in tints]   # (under the lines, to their middles)
    middle = (WAVE_W * BIG, 0, 2 * WAVE_W * BIG, WAVE_H * BIG)
    large = lambda m: cut(m.resize(ink.size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(2)), 127).crop(middle)
    cover = ImageChops.lighter(ImageOps.invert(large(above.filter(ImageFilter.MaxFilter(3)))), line.crop(middle))
    return line.crop(middle), cover, large(grown[0]), large(grown[1])


# The rows, nearest first: the strip's top row and height in the picture; how much thicker the lines are drawn (they shrink with the
# row); where down the strip they begin to thin away into the mist, and where they are gone (shares of its height); and its waves
# round the third of a circle: which drawing, and how wide against the others.
CLOUD_W, CLOUD_H = 3072, 896
ROWS = ((0, 352, 0, None, (("near", 1.1), ("middle", 0.95), ("near", 0.9), ("middle", 1.08), ("near", 0.97))),
        (352, 270, 0, (0.4, 0.72), (("middle", 1.0), ("near", 1.15), ("middle", 0.88), ("near", 0.95), ("middle", 1.12), ("near", 0.92))),
        (622, 160, 0, (0.25, 0.6), (("near", 1.1), ("middle", 0.9), ("near", 0.95), ("near", 1.12), ("middle", 0.96), ("near", 0.88), ("middle", 1.08), ("near", 1.0), ("middle", 0.9), ("near", 1.06))),
        (782, 112, 0, (0.0, 0.01), (("near", 1.1), ("near", 0.86), ("near", 1.0), ("near", 1.2), ("near", 0.9)) * 3))


def clouds(path):
    with ThreadPoolExecutor(2) as pool:
        waves = dict(zip(("near", "middle"), pool.map(wave, ("near", "middle"))))
    sheets = [Image.new("L", (CLOUD_W, CLOUD_H), 0) for _ in range(4)]
    for top, high, thicker, mist, order in ROWS:
        total, x = sum(w for _, w in order), 0.0
        for name, w in order:
            x0, x1 = round(x), round(x + CLOUD_W * w / total)
            x += CLOUD_W * w / total
            for i, (sheet, m) in enumerate(zip(sheets, waves[name])):
                if i == 0 and thicker:
                    m = m.filter(ImageFilter.MaxFilter(2 * thicker + 1))
                if i != 1 and mist:
                    # (a stroke's edge is where its soft mask passes half: pulled down, the stroke thins to a point)
                    a, b = (round(v * m.height) for v in mist)
                    ramp = Image.new("L", (1, m.height), 0)
                    ramp.putdata([255 if y < a else 0 if y >= b else round(255 - 130 * (y - a) / (b - a)) for y in range(m.height)])
                    m = ImageChops.multiply(m.filter(ImageFilter.GaussianBlur(4 if i == 0 else 1)), ramp.resize(m.size)).point(lambda v: 255 if v > 118 else 0)
                m = m.resize((x1 - x0, high - 4), Image.LANCZOS)
                sheet.paste(m, (x0, top + 4))
    line, cover, light, dark = sheets
    Image.merge("RGBA", (light, line, dark, cover)).save(path)


def pine(path):
    """Traced by eye from the reference picture, in its own pixels (the pine there is about 320 x 420)."""
    W, H, ox, oy, k = 768, 1024, 14, 92, 2.3
    ink, wash, whole = (Image.new("L", (W * S, H * S), 0) for _ in range(3))
    di, dw, dall = (ImageDraw.Draw(m) for m in (ink, wash, whole))
    rng = random.Random(3)
    P = lambda x, y: ((x - ox) * k * S, (y - oy) * k * S)

    def blob(ds, x, y, r, fill=255):
        for d in ds:
            d.ellipse([*P(x - r, y - r), *P(x + r, y + r)], fill=fill)

    def limb(pts, w0, w1, ds, fill=255):
        """A limb through its points (a smooth curve), from w0 to w1 thick, its edge a little rough."""
        pts = [pts[0]] + pts + [pts[-1]]
        for i in range(1, len(pts) - 2):
            (ax, ay), (bx, by), (cx, cy), (ex, ey) = pts[i - 1:i + 3]
            for j in range(40):
                t = j / 40
                c = lambda a, b, c, e: 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - e) * t * t + (3 * b - a - 3 * c + e) * t ** 3)
                along = (i - 1 + t) / (len(pts) - 3)
                blob(ds, c(ax, bx, cx, ex), c(ay, by, cy, ey), (w0 + (w1 - w0) * along) / 2 * rng.uniform(0.93, 1.07), fill)

    def poly(ds, pts, fill=255):
        for d in ds:
            d.polygon([P(x, y) for x, y in pts], fill=fill)

    # the rock it grows from: paper with a wash side, ink lines down its faces
    rock = [(26, 398), (60, 384), (112, 392), (168, 390), (186, 404), (180, 440), (172, 480), (160, 530), (60, 530), (40, 500), (24, 480), (36, 440)]
    poly([dall], rock)
    poly([dw], [(26, 398), (60, 392), (80, 420), (66, 455), (88, 490), (80, 530), (60, 530), (40, 500), (24, 480), (36, 440)])
    poly([dw], [(150, 410), (186, 404), (180, 440), (172, 480), (160, 530), (140, 530), (152, 470)])
    for line in ([*rock, rock[0]], [(80, 420), (66, 455), (88, 490), (80, 530)], [(120, 412), (112, 450), (126, 490), (118, 530)], [(150, 410), (152, 470), (140, 530)]):
        di.line([P(*p) for p in line], fill=255, width=int(1.9 * k * S), joint="curve")

    both = [di, dall]
    # the trunk, its roots and its branches; a strip of paper bark up the lit side
    trunk = [(122, 388), (126, 370), (146, 342), (162, 316), (150, 284), (138, 256), (148, 226), (164, 200), (160, 160), (160, 116)]
    for root in ([(122, 384), (92, 390), (62, 392), (34, 410)], [(124, 384), (104, 404), (78, 410)], [(132, 380), (150, 392), (158, 420), (150, 462)], [(130, 384), (134, 410), (128, 440)]):
        limb(root, 17, 2, both)
    limb(trunk, 38, 9, both)
    poly(both, [(97, 402), (103, 380), (120, 356), (150, 364), (142, 384), (146, 404), (120, 408)])
    limb([(134, 384), (142, 362), (160, 338), (172, 316), (162, 290)], 9, 3, [di], 0)
    limb([(146, 262), (150, 244), (160, 222)], 4, 1.5, [di], 0)
    for branch in ([(140, 262), (118, 244), (96, 226), (66, 218)], [(148, 226), (134, 200), (118, 176), (92, 170)], [(162, 200), (184, 190), (214, 182)],
                   [(150, 240), (186, 236), (212, 244), (240, 262), (284, 266)], [(196, 238), (222, 226), (246, 220)], [(152, 286), (120, 290), (84, 282)],
                   [(162, 306), (186, 296), (214, 300)], [(186, 302), (206, 316), (226, 322)]):
        limb(branch, 10, 3, both)

    # the needles: each pad a low cloud of clumps, highest in its middle, each clump a fan of tapering needles that lean up and out
    def needle(x, y, lean, far, thick, ds, fill=255):
        nx, ny = -math.sin(lean) * thick / 2, math.cos(lean) * thick / 2
        poly(ds, [(x + nx, y + ny), (x + far * math.cos(lean), y + far * math.sin(lean)), (x - nx, y - ny)], fill)

    for cx, cy, a, b in ((160, 122, 56, 20), (118, 170, 54, 16), (218, 180, 46, 15), (82, 216, 54, 16), (242, 221, 54, 16), (70, 282, 46, 14),
                         (278, 266, 48, 14), (192, 292, 58, 15), (228, 321, 22, 8)):
        clumps = max(3, round(a / 9))
        for i in range(clumps):
            t = (i + 0.5) / clumps * 2 - 1
            x = cx + t * a * 0.8 + rng.uniform(-3, 3)
            y = cy - b * 0.55 * (1 - t * t) + rng.uniform(-3, 3)
            wide, tall = a * rng.uniform(0.2, 0.3), b * rng.uniform(0.42, 0.62)
            poly(both, [(x + wide * math.cos(q / 24 * math.tau), y + tall * math.sin(q / 24 * math.tau) * (1 if q < 12 else 1.1)) for q in range(24)])
            for _ in range(26):
                q = rng.uniform(-math.pi * 1.08, math.pi * 0.08)       # over the top, and out at both ends
                needle(x + wide * 0.8 * math.cos(q), y + tall * 0.8 * math.sin(q), math.atan2(math.sin(q) * 0.8 - 0.25, math.cos(q)) + rng.uniform(-0.25, 0.25),
                       rng.uniform(6, 11), 3.0, both)
            for _ in range(5):                                         # a few hang below
                needle(x + rng.uniform(-0.8, 0.8) * wide, y + tall * 0.7, math.pi / 2 + rng.uniform(-1.1, 1.1), rng.uniform(5, 8), 2.8, both)
        for _ in range(int(a / 7)):                                    # paper flecks, so it is needles and not a stone
            needle(cx + rng.uniform(-0.65, 0.65) * a, cy + rng.uniform(-0.5, 0.3) * b, rng.uniform(-2.5, -0.6), rng.uniform(6, 9), 1.8, [di], 0)
    Image.merge("RGB", (ink, wash, whole)).resize((W, H), Image.LANCZOS).save(path)


def main():
    ridges(os.path.join(OUT, "summit_ridges.png"))
    clouds(os.path.join(OUT, "summit_clouds.png"))
    pine(os.path.join(OUT, "pine.png"))
    if len(sys.argv) > 1:
        r, g, b = Image.open(os.path.join(OUT, "pine.png")).split()
        page = Image.new("RGB", r.size, (252, 240, 214))
        page.paste((205, 191, 165), mask=Image.composite(g, Image.new("L", g.size, 0), b))
        page.paste((18, 16, 14), mask=r)
        page.save(sys.argv[1])


if __name__ == "__main__":
    main()
