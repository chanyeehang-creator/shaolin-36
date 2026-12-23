"""Builds the ink marks' atlas from Chan's ink sheets (ink-vfx-brief.md, V1).

    python scripts/ink_atlas.py [--preview <picture.png>]

Reads every sheet in SHEETS from game/art/fx/source/ (any of .png, .jpg, .jpeg), cleans it, cuts it into its marks and writes
game/art/fx/ink_atlas.png and ink_atlas.json (where each mark lies). New pictures in the folder plus one run are
all it takes to change the look.

Red is the mark's shape with its soft edge, so its outline stays clean at any size. Green is its wear: a pixel's value says when it
disappears (0 first, 255 last). The shader draws a pixel of the shape while its wear is over one number per mark; raising that number
wears the mark away. The values are spread evenly, so half way through its life half of the mark's ink is gone. Blue is empty.
"""
import glob
import json
import math
import os
import random
import sys
from collections import deque
from concurrent.futures import ProcessPoolExecutor

from PIL import Image, ImageChops, ImageFilter

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "art", "fx")
WIDE = 2048
GAP = 8            # empty pixels round a mark, so the small mipmaps don't mix neighbours
SPREAD = GAP       # the wear runs on this far past the edge, so the outline is the shape's alone
SPECK = 5          # loose bits smaller than this many pixels are dirt
DARK = 128

# sheet: columns, rows, degrees to turn it clockwise so its throw points right, and what it is. A drop's tail points up; a stroke
# runs from its dry tail on the left to its full head on the right; an arc lies level, bulging up.
SHEETS = {
    "a-small-bursts": (3, 2, 30, "burst"),
    "b-heavy-bursts": (3, 2, 0, "burst"),
    "d-strokes": (1, 6, 0, "stroke"),
    "e-droplets": (5, 4, 0, "drop"),
    "h-arcs": (4, 3, 38, "arc"),
    "h-hairlines": (4, 3, 0, "line"),
}
# What ink.csv calls a mark's shape: its sheet's letter, but the strokes by their kind.
STROKES = ("claw", "claw", "thin", "thin", "broad", "broad")


def sheet_path(name):
    # (the newest, if a sheet was saved again under another ending)
    found = [p for p in glob.glob(os.path.join(HERE, "source", name + ".*")) if p.lower().endswith((".png", ".jpg", ".jpeg"))]
    return max(found, key=os.path.getmtime) if found else None


def drop_specks(cover):
    w, h = cover.size
    left = bytearray(cover.point(lambda v: 1 if v >= DARK else 0).tobytes())
    out = cover.load()
    for start in range(w * h):
        if not left[start]:
            continue
        left[start] = 0
        bit, queue = [start], deque([start])
        while queue:
            at = queue.popleft()
            x, y = at % w, at // w
            for nx in (x - 1, x, x + 1):
                for ny in (y - 1, y, y + 1):
                    if 0 <= nx < w and 0 <= ny < h and left[ny * w + nx]:
                        left[ny * w + nx] = 0
                        bit.append(ny * w + nx)
                        queue.append(ny * w + nx)
        if len(bit) < SPECK:
            for at in bit:
                out[at % w, at // w] = 0
    return cover


def depth_of(cover):
    """How many pixels each ink pixel is from the mark's edge."""
    now = cover.point(lambda v: 1 if v >= DARK else 0)
    total = now
    while now.getextrema()[1]:
        now = now.filter(ImageFilter.MinFilter(3))
        total = ImageChops.add(total, now)
    return total


def streaks(seed, count):
    """Bristles: a value for each way out from the middle, uneven from one bristle to the next."""
    rng = random.Random(seed)
    knots = [rng.random() for _ in range(count)]

    def at(turn):
        t = turn / math.tau % 1.0 * count
        i = int(t)
        k = t - i
        return knots[i % count] * (1 - k) + knots[(i + 1) % count] * k
    return at


def mark(job):
    name, grey, turn, kind, seed = job
    cover = ImageChops.invert(grey)
    if turn:
        cover = cover.rotate(-turn, Image.BICUBIC, expand=True, fillcolor=0)
    # The page's off-white and the JPEG's dirt to clean paper; the ink's edge kept.
    cover = drop_specks(cover.point(lambda v: 0 if v < 40 else min(255, int((v - 40) * 255 / 160))))
    box = cover.point(lambda v: 255 if v >= DARK else 0).getbbox()
    cover = cover.crop((box[0] - 2, box[1] - 2, box[2] + 2, box[3] + 2))
    w, h = cover.size
    depth = depth_of(cover)
    deepest = depth.getextrema()[1]
    # The contact point: the middle of the thickest ink.
    thick = depth.point(lambda v: 255 if v >= deepest * 0.8 else 0).getbbox()
    ax, ay = (thick[0] + thick[2]) / 2, (thick[1] + thick[3]) / 2
    if kind in ("arc", "line"):
        ax, ay = w / 2, h / 2   # (placed by its middle)
    c, d = cover.tobytes(), depth.tobytes()
    ink = [i for i in range(w * h) if c[i] >= DARK]
    reach = max(math.hypot(i % w - ax, i // w - ay) for i in ink)
    coarse, fine = streaks(seed, 90), streaks(seed + 1, 260)
    along = streaks(seed + 2, 40)
    lasts = {}
    across = streaks(seed + 3, 24)
    for i in ink:
        x, y = i % w - ax, i // w - ay
        if kind in ("stroke", "line"):
            # It dries from its tail, bristle by bristle.
            line = i // w / h * math.tau
            lasts[i] = 0.62 * (i % w) / w + 0.16 * min(d[i] / (deepest * 0.6), 1.0) + 0.14 * fine(line) + 0.08 * across(line)
            continue
        way = math.atan2(y, x)
        # Thin parts and far ends go first, unevenly from bristle to bristle; the densest ink lasts longest.
        # (Each bristle also breaks along its length, so the body opens up and doesn't only shrink.)
        out_by = math.hypot(x, y)
        lasts[i] = (0.36 * min(d[i] / (deepest * 0.6), 1.0) + 0.24 * (1 - out_by / reach) + 0.24 * coarse(way + out_by * 0.0015)
                    + 0.20 * fine(way) + 0.16 * along(out_by * 0.05 + 5 * coarse(way)) + 0.05 * c[i] / 255)
    out = bytearray(w * h)
    for rank, i in enumerate(sorted(ink, key=lambda i: (lasts[i], i))):
        out[i] = 1 + rank * 255 // len(ink)
    # (with the gap round it, for the wear to run on into)
    whole = (w + 2 * GAP, h + 2 * GAP)
    wear, shape = Image.new("L", whole, 0), Image.new("L", whole, 0)
    wear.paste(Image.frombytes("L", (w, h), bytes(out)), (GAP, GAP))
    shape.paste(cover, (GAP, GAP))
    for _ in range(SPREAD):
        wear = Image.composite(wear, wear.filter(ImageFilter.MaxFilter(3)), wear.point(lambda v: 255 if v else 0))
    return name, kind, w, h, ax, ay, len(ink), Image.merge("RGB", (shape, wear, Image.new("L", whole, 0)))


def row_cuts(sheet, rows):
    """Where one stroke ends and the next begins: the middles of the widest bare bands between them (they aren't evenly spaced)."""
    w, h = sheet.size
    dark = sheet.point(lambda v: 1 if v < DARK else 0).tobytes()
    bare = [sum(dark[y * w:(y + 1) * w]) < w // 200 for y in range(h)]   # (a stray speck is still bare)
    bands, start = [], None
    for y in range(h + 1):
        if y < h and bare[y]:
            start = y if start is None else start
        elif start is not None:
            if start > 0 and y < h:
                bands.append((y - start, (start + y) // 2))
            start = None
    return [0] + sorted(middle for _, middle in sorted(bands, reverse=True)[:rows - 1]) + [h]


def jobs():
    for name, (columns, rows, turn, kind) in SHEETS.items():
        path = sheet_path(name)
        if path is None:
            print(f"MISSING: {name} (no picture in game/art/fx/source)")
            continue
        sheet = Image.open(path).convert("L")
        w, h = sheet.size
        cuts = row_cuts(sheet, rows) if kind == "stroke" else [r * h // rows for r in range(rows + 1)]
        cells = [(c * w // columns, cuts[r], (c + 1) * w // columns, cuts[r + 1]) for r in range(rows) for c in range(columns)]
        for n, box in enumerate(cells, 1):
            cell = sheet.crop(box)
            rim = Image.new("L", cell.size, 255)
            rim.paste(cell, (0, 0))
            rim.paste(255, (1, 1, cell.width - 1, cell.height - 1))
            cut = sum(rim.histogram()[:DARK])
            if cut:
                print(f"NOTE: {name} {n}: {cut} px of ink run over the edge of its square")
            yield f"{kind if name[0] == 'h' else name[0]}{n}", cell, turn, kind, 1000 * ord(name[0]) + n + (500 if kind == "line" else 0)


def main():
    with ProcessPoolExecutor(6) as pool:
        marks = list(pool.map(mark, list(jobs())))
    # Shelves, the tallest first.
    x = y = shelf = 0
    places = {}
    for m in sorted(marks, key=lambda m: (-m[3], m[0])):
        w, h = m[2] + 2 * GAP, m[3] + 2 * GAP
        if x + w > WIDE:
            x, y, shelf = 0, y + shelf, 0
        places[m[0]] = (x + GAP, y + GAP)
        x, shelf = x + w, max(shelf, h)
    tall = 256
    while tall < y + shelf:
        tall *= 2
    if tall > WIDE:
        sys.exit(f"The marks need {y + shelf} rows; the atlas holds {WIDE}.")
    atlas = Image.new("RGB", (WIDE, tall))
    cells = []
    for name, kind, w, h, ax, ay, ink, picture in marks:
        px, py = places[name]
        atlas.paste(picture, (px - GAP, py - GAP))
        shape = STROKES[int(name[1:]) - 1] if kind == "stroke" else name[0] if kind == "burst" else kind
        cells.append(dict(name=name, kind=kind, shape=shape, x=px, y=py, w=w, h=h, ax=round(ax, 1), ay=round(ay, 1), ink=ink))
    atlas.save(os.path.join(HERE, "ink_atlas.png"), optimize=True)
    with open(os.path.join(HERE, "ink_atlas.json"), "w", encoding="utf8", newline="\n") as f:
        f.write('{"width": %d, "height": %d, "cells": [\n' % (WIDE, tall))
        f.write(",\n".join("  " + json.dumps(c) for c in cells) + "\n]}\n")
    print(f"{len(cells)} marks in {WIDE} x {tall}")
    if "--preview" in sys.argv:
        # One mark of each burst sheet, worn from whole to gone.
        shown = [c for c in cells if c["name"] in ("a1", "b1", "d2", "d4", "d6")]
        page = Image.new("L", (6 * 800, len(shown) * 420), 255)
        for r, c in enumerate(shown):
            piece = atlas.crop((c["x"], c["y"], c["x"] + c["w"], c["y"] + c["h"]))
            for k in range(6):
                shape, wear, _ = piece.split()
                left = ImageChops.darker(shape.point(lambda v: 255 if v >= DARK else 0), wear.point(lambda v: 255 if v > 255 * k / 6 else 0))
                page.paste(ImageChops.invert(left), (k * 800 + 10, r * 420 + 10))
        page.save(sys.argv[sys.argv.index("--preview") + 1])


if __name__ == "__main__":
    main()
