"""Hand review sheets: one picture per move of the hero's 3D model, every key in order, three views cropped to the figure, each
labelled with both hands' form and wrist angles (poses.csv hand_r / hand_l rows). Run by scripts/hand-sheets.bat.

  python -I scripts/hand_sheets.py --keys [moves...]               the pose names to film (one line), for these moves or all
  python -I scripts/hand_sheets.py <shots> <out> [moves...]         the sheets, from pose shots filmed with --model into <shots>

A move is a technique id (fengxue), a fallback category (waigong) or "states" (stance, step, hit reactions, falls). Walking,
stepping and jogging keys are left out: they move only the legs, so their hands are the stance's.
Needs Pillow (the system Python has it).
"""
import os
import re
import sys
from collections import OrderedDict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
POSES = os.path.join(ROOT, "game", "data", "poses.csv")
TECHNIQUES = os.path.join(ROOT, "game", "data", "techniques.csv")
TILE_H = 420
MAX_W = 2800
STATES = re.compile(r"^(stance|step|rest|hitstun|stagger|grabbed|down|stumble|down_hit|dizzy|kneel|fall|swept)\b")
LEGS_ONLY = re.compile(r"^(walk|step)\.|^jog@")


def read_poses():
    names, hands = OrderedDict(), {}
    for line in open(POSES, encoding="utf-8"):
        if not line.strip() or line.startswith("#") or line.startswith("pose,"):
            continue
        c = line.rstrip("\n").split(",")
        if LEGS_ONLY.search(c[0]):
            continue
        names.setdefault(c[0], True)
        if c[1] in ("hand_r", "hand_l"):
            form = c[5] if len(c) > 5 and c[5] else "relaxed"
            hands[(c[0], c[1])] = f"{form} {c[2] or 0}/{c[3] or 0}/{c[4] or 0}"
    return list(names), hands


def move_of(name):
    return "states" if STATES.match(name) else re.split(r"[.@]", name)[0]


def wanted(names, moves):
    return [n for n in names if not moves or move_of(n) in moves]


def titles():
    t = {}
    for line in open(TECHNIQUES, encoding="utf-8"):
        c = line.split(",")
        if len(c) > 2 and re.match(r"^[a-z_0-9]+$", c[0]):
            t[c[0]] = c[1]
    t.update({"states": "站架与受击 stance and states", "waigong": "外功 (fallback)", "neigong": "内功 (fallback)",
              "dianxue": "点穴 (fallback)", "qinna": "擒拿 (fallback)", "qinggong": "瞬身术 (flash step dash)"})
    return t


def crop_view(Image, im, v, size):
    """View v of a pose picture, cropped to the figure (found by its ink outline) and scaled to the tile's height."""
    view = im.crop((v * size, 0, v * size + size, size))
    px = view.load()
    xs, ys = [], []
    for y in range(0, size, 2):
        for x in range(0, size, 2):
            r, g, b = px[x, y][:3]
            if r + g + b < 120:
                xs.append(x)
                ys.append(y)
    h = TILE_H - 60
    if not xs:
        return view.resize((h, h))
    pad = 30
    c = view.crop((max(min(xs) - pad, 0), max(min(ys) - pad, 0), min(max(xs) + pad, size), min(max(ys) + pad, size)))
    return c.resize((max(1, round(c.width * h / c.height)), h), Image.LANCZOS)


def sheets(shots, out, moves):
    from PIL import Image, ImageDraw, ImageFont
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 22)
    big = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", 34)
    names, hands = read_poses()
    title = titles()
    groups = OrderedDict()
    for n in wanted(names, moves):
        if os.path.exists(os.path.join(shots, n + ".png")):
            groups.setdefault(move_of(n), []).append(n)
    os.makedirs(out, exist_ok=True)
    order = list(OrderedDict((move_of(n), True) for n in names))
    for g, keys in groups.items():
        tiles = []
        for n in keys:
            im = Image.open(os.path.join(shots, n + ".png")).convert("RGB")
            views = [crop_view(Image, im, v, im.height) for v in range(3)]
            tile = Image.new("RGB", (max(sum(v.width for v in views) + 20, 560), TILE_H), (255, 255, 255))
            d = ImageDraw.Draw(tile)
            d.text((8, 4), n, fill=(0, 0, 0), font=font)
            d.text((8, 30), f"R {hands.get((n, 'hand_r'), 'relaxed 0/0/0')}    L {hands.get((n, 'hand_l'), 'relaxed 0/0/0')}",
                   fill=(160, 30, 30), font=font)
            x = 5
            for v in views:
                tile.paste(v, (x, 60))
                x += v.width + 5
            tiles.append(tile)
        # Tiles flow left to right in key order, a new row when the next one would pass MAX_W.
        places, x, row = [], 0, 0
        for t in tiles:
            if x > 0 and x + t.width > MAX_W:
                x, row = 0, row + 1
            places.append((x, 60 + row * (TILE_H + 10)))
            x += t.width + 10
        width = max(px + t.width for (px, _), t in zip(places, tiles))
        sheet = Image.new("RGB", (max(width, 900), 60 + (row + 1) * (TILE_H + 10)), (235, 235, 230))
        ImageDraw.Draw(sheet).text((10, 8), f"{title.get(g, g)}  ({g}, {len(keys)} keys)   form pitch/yaw/roll",
                                   fill=(0, 0, 0), font=big)
        for t, place in zip(tiles, places):
            sheet.paste(t, place)
        path = os.path.join(out, f"hands_{order.index(g) + 1:02d}_{g}.jpg")
        sheet.save(path, quality=85)
        print(path)


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "--keys":
        moves = set(sys.argv[2:])
        keys = wanted(read_poses()[0], moves)
        if not keys:
            sys.exit(f"no poses for {' '.join(sorted(moves))} (a technique id, a category or 'states')")
        print(" ".join(keys))
        return
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    sheets(sys.argv[1], sys.argv[2], set(sys.argv[3:]))


if __name__ == "__main__":
    main()
