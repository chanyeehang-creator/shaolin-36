"""Shaolin 36: review sheet for scripts/face_fit.py (Pillow; run with the system Python).

  python -I scripts/face_fit_sheet.py <fit_out_dir> <concept_prefix> [<out.png>]

Rows: front, side, 3/4. Columns: Chan's drawing, the head before, the head after (ink look), the
head after with no texture (shape only), and an overlay of the drawing's lines (grey) with the head's
outline before (blue) and after (red). Writes <fit_out_dir>/sheet_face_fit.png by default.
"""
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

PAPER = (244, 239, 226)


def font(size):
    for f in ("C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/segoeui.ttf"):
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default(size=size)


def on_paper(path):
    im = Image.open(path).convert("RGBA")
    base = Image.new("RGBA", im.size, PAPER + (255,))
    base.alpha_composite(im)
    return base.convert("RGB")


def outline(path, width=5):
    a = Image.open(path).convert("RGBA").getchannel("A").point(lambda p: 255 if p > 128 else 0)
    return ImageChops.difference(a, a.filter(ImageFilter.MinFilter(width)))


def overlay(drawing, before, after):
    d = Image.open(drawing).convert("L")
    lines = d.point(lambda p: 255 if p < 140 else 0)
    ov = Image.new("RGB", d.size, (255, 255, 255))
    ov.paste((150, 150, 150), (0, 0), lines)
    ov.paste((60, 110, 235), (0, 0), outline(before))
    ov.paste((225, 30, 30), (0, 0), outline(after))
    return ov


def main():
    fit, prefix = sys.argv[1], sys.argv[2]
    out = sys.argv[3] if len(sys.argv) > 3 else os.path.join(fit, "sheet_face_fit.png")
    P = lambda n: os.path.join(fit, n)
    crops = {"front": (230, 60, 970, 880), "side": (190, 60, 1010, 880)}
    cw, ch, pad, head = 560, 620, 10, 64
    cols = ["Your drawing", "Head before", "Head after (ink)", "After, shape only", "Outlines: drawing grey, before blue, after red"]
    rows = []
    for view in ("front", "side"):
        drawing = f"{prefix}_{'front' if view == 'front' else 'left'}.png"
        ims = [Image.open(drawing).convert("RGB"), on_paper(P(f"before_ink_{view}.png")),
               on_paper(P(f"after_ink_{view}.png")), on_paper(P(f"after_plain_{view}.png")),
               overlay(drawing, P(f"before_plain_{view}.png"), P(f"after_plain_{view}.png"))]
        rows.append((view, [im.crop(crops[view]) for im in ims]))
    for view in ("34", "34r"):
        ims = [None, on_paper(P(f"before_ink_{view}.png")), on_paper(P(f"after_ink_{view}.png")),
               on_paper(P(f"after_plain_{view}.png")), None]
        rows.append((view, [im.crop((150, 100, 1050, 1100)) if im else None for im in ims]))
    W = len(cols) * cw + (len(cols) + 1) * pad
    H = head + len(rows) * (ch + 40 + pad) + pad
    sheet = Image.new("RGB", (W, H), (205, 205, 205))
    g = ImageDraw.Draw(sheet)
    g.text((pad, 14), "Head reshaped to your drawing (step 1: shape only; the face paint is still the old one)",
           fill=(20, 20, 20), font=font(30))
    y = head
    names = {"front": "front", "side": "side", "34": "3/4", "34r": "3/4, other side"}
    for view, ims in rows:
        for k, im in enumerate(ims):
            x = pad + k * (cw + pad)
            g.rectangle([x, y, x + cw, y + 40], fill=(255, 255, 255))
            if im is None:
                continue
            g.text((x + 8, y + 6), f"{cols[k]}: {names[view]}", fill=(20, 20, 20), font=font(19))
            im = im.copy()
            im.thumbnail((cw, ch))
            sheet.paste(im, (x + (cw - im.size[0]) // 2, y + 40))
        y += ch + 40 + pad
    sheet.save(out)
    print(out, sheet.size)


if __name__ == "__main__":
    main()
