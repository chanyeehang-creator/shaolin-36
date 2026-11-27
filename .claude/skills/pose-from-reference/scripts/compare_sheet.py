"""Builds a comparison sheet: each row is a title, then reference pictures on the left and game pose shots on the right.

  python compare_sheet.py sheet.json

sheet.json:
{
  "out": "pose-shots/_luohan_vs_reference.png",
  "height": 260,
  "rows": [
    {"title": "hit 2 strike: long low bow stance, right fist forward and up",
     "refs":  [{"path": "D:/Shaolin 36 pose reference/罗汉拳/6 2nd hit hit.png"},
               {"path": "D:/refs/drawing.png", "half": "right"},
               {"path": "D:/refs/frame.png", "crop": [0, 0, 400, 300], "label": "6"}],
     "shots": [{"path": "pose-shots/_before/luohan_quan_2.strike.png", "view": 1, "label": "before"},
               {"path": "pose-shots/luohan_quan_2.strike.png", "view": 1, "label": "after"}]}
  ]
}

A pose shot (pose-shots/<pose>.png) holds three 400 px views side by side; "view" picks one:
0 = as you see an opponent, 1 = from the fighter's right (it faces right), 2 = from its left (it faces left).
A reference can be cropped ("crop": [left, top, right, bottom] in pixels) or halved ("half": "left" or "right").
Relative paths are read from the current folder. Needs Pillow (pip install pillow).
"""
import json
import sys

from PIL import Image, ImageDraw, ImageFont

GAP, TITLE, LABEL_H = 12, 34, 22


def font(size):
    for f in ("C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf", "/System/Library/Fonts/PingFang.ttc",
              "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def ref_image(r, h):
    im = Image.open(r["path"]).convert("RGB")
    if "crop" in r:
        im = im.crop(tuple(r["crop"]))
    elif r.get("half") in ("left", "right"):
        half = im.width // 2
        im = im.crop((0, 0, half, im.height) if r["half"] == "left" else (half, 0, im.width, im.height))
    return im.resize((max(1, round(im.width * h / im.height)), h), Image.LANCZOS)


def shot_image(s, h):
    im = Image.open(s["path"]).convert("RGB")
    v = int(s.get("view", 0))
    side = im.height
    if im.width >= 3 * side:
        im = im.crop((side * v, 0, side * v + side, side))
    return im.resize((h, h), Image.LANCZOS)


def main(path):
    spec = json.load(open(path, encoding="utf-8"))
    h = int(spec.get("height", 260))
    big, small = font(20), font(15)
    measure = ImageDraw.Draw(Image.new("RGB", (1, 1)))
    built = []
    for row in spec["rows"]:
        refs = [(r, ref_image(r, h)) for r in row.get("refs", [])]
        shots = [(s, shot_image(s, h)) for s in row.get("shots", [])]
        width = sum(i.width for _, i in refs) + GAP * max(0, len(refs) - 1) + (40 if refs and shots else 0)
        width += sum(i.width for _, i in shots) + GAP * max(0, len(shots) - 1)
        title = row.get("title", "") + ("   (left: reference, right: the game)" if refs and shots else "")
        width = max(width, 12 + measure.textlength(title, font=big))
        built.append((title, refs, shots, width))
    labelled = any("label" in x for _, refs, shots, _ in built for x, _ in refs + shots)
    row_h = TITLE + h + (LABEL_H if labelled else 0) + 14
    sheet = Image.new("RGB", (int(max(b[3] for b in built)) + 12, row_h * len(built)), "white")
    d = ImageDraw.Draw(sheet)
    y = 0
    for title, refs, shots, _ in built:
        d.text((6, y + 4), title, fill="black", font=big)
        x = 0
        for i, (item, im) in enumerate(refs + shots):
            if i == len(refs) and refs:
                x += 40 - GAP
            sheet.paste(im, (x, y + TITLE))
            if "label" in item:
                d.text((x + 4, y + TITLE + h + 2), str(item["label"]), fill="black", font=small)
            x += im.width + GAP
        y += row_h
    sheet.save(spec["out"])
    print(spec["out"], sheet.size)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")  # the help text and paths hold Chinese; a Windows console defaults to cp1252
    if len(sys.argv) != 2:
        print(__doc__)
        sys.exit(1)
    main(sys.argv[1])
