"""A comparison sheet from a strip: each row is a title, reference pictures on the left and strip frames on the right.

For moves whose frames only make sense in motion or with both fighters (a 擒拿 grab's strip films the opponent too),
where compare_sheet.py's single-pose shots won't do.

  python strip_sheet.py sheet.json

sheet.json:
{
  "out": "pose-shots/_qinna_vs_reference.png",
  "strip": "pose-shots/qinna_shou.strip.png",
  "order": [["wind-up", 10], ["hold", 75], ["throw", 32]],
  "height": 240,
  "rows": [
    {"title": "caught by the wrist; left hand covers his hand",
     "refs": [{"path": "D:/Shaolin 36 pose reference/小擒拿手/Screenshot 2026-11-30 011216.png", "crop": [0, 0, 601, 480],
               "label": "011216"}],
     "frames": [["hold", 8], ["hold", 14]]}
  ]
}

"order" lists the strip's parts in play order with how many frames each one actually ran (a 龙爪手 window ends at the tap,
so it runs 18 frames in a strip, not 45); a frame is ["part", n], n counted from 1 as the strip labels it. Cells are
220 px, 10 to a row; each frame's own label is cropped off. A reference can be cropped ("crop": [left, top, right,
bottom], inside the picture). Needs Pillow.
"""
import json
import sys
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
spec = json.load(open(sys.argv[1], encoding="utf-8"))
H, GAP, TITLE, LABEL = spec.get("height", 260), 12, 34, 22
TILE, COLS = 220, 10


def font(size):
    for f in ("C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/simhei.ttf"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


strip = Image.open(spec["strip"]).convert("RGB")
order = spec["order"]  # [["wind-up", 10], ["hold", 75], ["throw", 32]]


def tile(part, n):
    i = 0
    for name, count in order:
        if name == part:
            i += n - 1
            break
        i += count
    x, y = i % COLS * TILE, i // COLS * TILE
    # Drop the strip's own label (top 50 px); the sheet labels it.
    return strip.crop((x, y + 48, x + TILE, y + TILE))


rows = []
for r in spec["rows"]:
    pics = []
    for ref in r.get("refs", []):
        im = Image.open(ref["path"]).convert("RGB")
        if "crop" in ref:
            im = im.crop(tuple(ref["crop"]))
        pics.append((im.resize((im.width * H // im.height, H)), ref.get("label", "")))
    pics.append(None)
    for part, n in r["frames"]:
        im = tile(part, n)
        pics.append((im.resize((im.width * H // im.height, H)), f"{part} {n}"))
    rows.append((r["title"], pics))

W = max(sum(GAP + (p[0].width if p else 30) for p in pics) for _, pics in rows) + GAP
Ht = sum(TITLE + H + LABEL + GAP for _ in rows) + GAP
out = Image.new("RGB", (W, Ht), (250, 250, 248))
d = ImageDraw.Draw(out)
ft, fl = font(22), font(16)
y = GAP
for title, pics in rows:
    d.text((GAP, y + 4), title, fill=(20, 20, 20), font=ft)
    x = GAP
    for p in pics:
        if p is None:
            d.line((x + 15, y + TITLE, x + 15, y + TITLE + H), fill=(150, 150, 150), width=2)
            x += 30 + GAP
            continue
        im, label = p
        out.paste(im, (x, y + TITLE))
        d.text((x + 4, y + TITLE + H + 2), label, fill=(80, 80, 80), font=fl)
        x += im.width + GAP
    y += TITLE + H + LABEL + GAP
out.save(spec["out"])
print(spec["out"], out.size)
