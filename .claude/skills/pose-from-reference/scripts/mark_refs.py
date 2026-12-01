"""Mark the skeleton on reference pictures, so the reading of each joint can be checked before posing from it.

  python mark_refs.py grid <picture> <out.png> [step]   the picture with a coordinate grid (every `step` px, default 20)
                                                       to read joint positions off
  python mark_refs.py draw marks.json                  draws every picture's skeletons into "out_dir"

marks.json:
{
  "out_dir": "pose-shots/_marks/longzhua",
  "pictures": [
    {"path": "D:/Shaolin 36 pose reference/龙爪手/Screenshot 2026-11-30 012614.png",
     "name": "012614", "note": "hit 1: left claw forward",
     "figures": [
       {"who": "Chan",
        "joints": {"head": [110, 60], "neck": [112, 95],
                   "r_shoulder": [90, 100], "r_elbow": [70, 140], "r_hand": [60, 120],
                   "l_shoulder": [135, 100], "l_elbow": [150, 150], "l_hand": [160, 180, "?"],
                   "hips": [115, 210], "r_knee": [95, 270], "r_foot": [90, 340],
                   "l_knee": [140, 270], "l_foot": [150, 345]}}],
     "arrows": [{"from": [60, 120], "via": [40, 60], "to": [90, 40], "label": "R claw"}]}
  ]
}

Coordinates are in the picture's own pixels (read them off the grid). A third item "?" marks a guess (hidden or blurred):
drawn hollow. The figure's right side is red, its left side blue, head to hips white; a second figure in the same picture
uses magenta (right) and cyan (left). Each joint gets a short label (R elb, L knee...). Arrows (optional) show the way a
part moves: "via" bends them. Pictures are scaled up so the smallest side is at least 600 px. "sheet": "<path>" also puts
them all on one sheet ("per_row", default 5; "sheet_height", default 900). "spine": [r, g, b] recolours head to hips (white by
default; dark for a line drawing). Needs Pillow.
"""
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

SIDES = [  # (right, left) colours per figure
    ((235, 45, 45), (45, 110, 255)),
    ((235, 60, 220), (30, 220, 230)),
]
SPINE = (255, 255, 255)
ARROW = (255, 220, 0)
BONES = [("head", "neck", "c"), ("neck", "hips", "c"),
         ("neck", "r_shoulder", "r"), ("r_shoulder", "r_elbow", "r"), ("r_elbow", "r_hand", "r"),
         ("neck", "l_shoulder", "l"), ("l_shoulder", "l_elbow", "l"), ("l_elbow", "l_hand", "l"),
         ("hips", "r_knee", "r"), ("r_knee", "r_foot", "r"),
         ("hips", "l_knee", "l"), ("l_knee", "l_foot", "l")]
SHORT = {"head": "head", "neck": "neck", "hips": "hips",
         "shoulder": "sh", "elbow": "elb", "hand": "hand", "knee": "knee", "foot": "foot"}


def font(size):
    # Microsoft YaHei first: it has the Chinese move names as well as Latin letters.
    for name in ("msyhbd.ttc", "msyh.ttc", "arialbd.ttf", "arial.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def outlined(d, xy, text, fill, f):
    x, y = xy
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            if dx or dy:
                d.text((x + dx, y + dy), text, fill=(0, 0, 0), font=f)
    d.text((x, y), text, fill=fill, font=f)


def scaled(path, min_side=600):
    im = Image.open(path).convert("RGB")
    k = max(1.0, min_side / min(im.size))
    if k > 1:
        im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    return im, k


def grid(path, out, step=20):
    im, k = scaled(path, 800)
    d = ImageDraw.Draw(im, "RGBA")
    f = font(11)
    w, h = Image.open(path).size
    for x in range(0, w + 1, step):
        strong = x % (step * 5) == 0
        d.line([(x * k, 0), (x * k, im.height)], fill=(255, 255, 0, 150 if strong else 70), width=1)
        outlined(d, (x * k + 2, 2), str(x), (255, 255, 0), f)
        outlined(d, (x * k + 2, im.height - 14), str(x), (255, 255, 0), f)
    for y in range(0, h + 1, step):
        strong = y % (step * 5) == 0
        d.line([(0, y * k), (im.width, y * k)], fill=(0, 255, 255, 150 if strong else 70), width=1)
        outlined(d, (2, y * k + 1), str(y), (0, 255, 255), f)
        outlined(d, (im.width - 26, y * k + 1), str(y), (0, 255, 255), f)
    im.save(out)


def arrow(d, pts, colour, width):
    d.line(pts, fill=colour, width=width, joint="curve")
    (x1, y1), (x2, y2) = pts[-2], pts[-1]
    a = math.atan2(y2 - y1, x2 - x1)
    size = 5 * width
    d.polygon([(x2, y2), (x2 - size * math.cos(a - 0.45), y2 - size * math.sin(a - 0.45)),
               (x2 - size * math.cos(a + 0.45), y2 - size * math.sin(a + 0.45))], fill=colour)


def curve(a, via, b, n=24):
    if via is None:
        return [a, b]
    return [((1 - t) ** 2 * a[0] + 2 * (1 - t) * t * via[0] + t * t * b[0],
             (1 - t) ** 2 * a[1] + 2 * (1 - t) * t * via[1] + t * t * b[1]) for t in (i / n for i in range(n + 1))]


def draw(spec_path):
    spec = json.load(open(spec_path, encoding="utf-8"))
    os.makedirs(spec["out_dir"], exist_ok=True)
    done = []
    for pic in spec["pictures"]:
        im, k = scaled(pic["path"])
        d = ImageDraw.Draw(im, "RGBA")
        w = max(2, round(min(im.size) / 200))
        f = font(max(14, round(min(im.size) / 30)))
        for arr in pic.get("arrows", []):
            pts = curve([c * k for c in arr["from"]], [c * k for c in arr["via"]] if "via" in arr else None,
                        [c * k for c in arr["to"]])
            arrow(d, pts, ARROW, w)
            if arr.get("label"):
                mx, my = pts[len(pts) // 2]
                outlined(d, (mx + 4, my - 6), arr["label"], ARROW, f)
        for n, fig in enumerate(pic["figures"]):
            right, left = SIDES[n % len(SIDES)]
            colour = {"r": right, "l": left, "c": tuple(spec.get("spine", SPINE))}
            j = {name: (p[0] * k, p[1] * k, len(p) > 2) for name, p in fig["joints"].items()}
            for a, b, side in BONES:
                if a in j and b in j:
                    d.line([j[a][:2], j[b][:2]], fill=colour[side] + (220,), width=w)
            r = w * 2.2
            for name, (x, y, guess) in j.items():
                side = name[0] if name[:2] in ("r_", "l_") else "c"
                c = colour[side]
                box = [x - r, y - r, x + r, y + r]
                if guess:
                    d.ellipse(box, outline=c, width=w)
                else:
                    d.ellipse(box, fill=c, outline=(0, 0, 0))
                part = name[2:] if side != "c" else name
                label = (side.upper() + " " if side != "c" else "") + SHORT.get(part, part) + ("?" if guess else "")
                if name == "head" and fig.get("who"):
                    label = fig["who"]
                outlined(d, (x + r + 2, y - r - 2), label, c, f)
        title = pic.get("name", "") + ("   " + pic["note"] if pic.get("note") else "")
        if title:
            outlined(d, (6, 6), title, (255, 255, 255), font(max(13, round(im.width / 35))))
        out = os.path.join(spec["out_dir"], pic.get("name", os.path.splitext(os.path.basename(pic["path"]))[0]) + ".marked.png")
        im.save(out)
        print(out)
        done.append(im)
    if spec.get("sheet"):
        per_row = spec.get("per_row", 5)
        h = spec.get("sheet_height", 900)
        cells = [i.resize((round(i.width * h / i.height), h), Image.LANCZOS) for i in done]
        rows = [cells[n:n + per_row] for n in range(0, len(cells), per_row)]
        sheet = Image.new("RGB", (max(sum(c.width + 6 for c in r) for r in rows), len(rows) * (h + 6)), (40, 40, 40))
        for y, row in enumerate(rows):
            x = 0
            for c in row:
                sheet.paste(c, (x, y * (h + 6)))
                x += c.width + 6
        sheet.save(spec["sheet"])
        print(spec["sheet"])


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if sys.argv[1] == "grid":
        grid(sys.argv[2], sys.argv[3], int(sys.argv[4]) if len(sys.argv) > 4 else 20)
    elif sys.argv[1] == "draw":
        draw(sys.argv[2])
    else:
        sys.exit(__doc__)
