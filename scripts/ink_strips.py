"""Strips and GIFs of the ink marks from "--ink-shots" films (InkShots.cs).

    python scripts/ink_strips.py <films folder> <pictures folder>

A strip is six frames: the frozen one, then the 3rd, 6th, 9th, 12th and 15th after the freeze ends. A GIF is every frame, at a
quarter of the game's speed (GIFs can't play 60 a second).
"""
import json
import os
import sys
from concurrent.futures import ProcessPoolExecutor

from PIL import Image, ImageDraw, ImageFont

AFTER = (0, 3, 6, 9, 12, 15)
BOX = (520, 130, 1480, 1000)       # the part of the 1920 x 1080 frame shown


def font(size):
    return ImageFont.truetype("arial.ttf", size)


def small(page):
    """Few flat colours: a fraction of the size, looking the same."""
    return page.quantize(64, method=Image.Quantize.MAXCOVERAGE, dither=Image.Dither.NONE)


def film(folder):
    with open(os.path.join(folder, "film.json"), encoding="utf8") as f:
        return json.load(f)


def picture(folder, i, size):
    return Image.open(os.path.join(folder, f"{i:03}.png")).convert("RGB").crop(BOX).resize(size, Image.LANCZOS)


def labelled(image, text):
    draw = ImageDraw.Draw(image)
    f = font(20)
    draw.rectangle((0, 0, draw.textlength(text, font=f) + 16, 30), fill="white")
    draw.text((8, 4), text, fill="black", font=f)
    return image


def turn_back(folder):
    """The first frame back on paper after a knockout's inverted page."""
    def small_page(i):
        return Image.open(os.path.join(folder, f"{i:03}.png")).convert("L").resize((64, 36)).tobytes()
    before = small_page(0)
    for i in range(1, 40):
        now = small_page(i)
        if sum(abs(a - b) for a, b in zip(now, before)) > 80 * len(now):   # (nearly every pixel turned over at once)
            return i
        before = now
    return 20


def strip(job):
    folder, out = job
    name, about = os.path.basename(folder), film(folder)
    size = (480, 435)
    page = Image.new("RGB", (size[0] * 6, size[1]), "white")
    # (a big moment lasts longer: six frames over all of it, a knockout's from the inverted page to the spill)
    tail, frozen = about.get("tail", 21), about["frozen"]
    ko, dodge = about["event"] == "Ko", about["event"] == "JustDodge"
    turned = turn_back(folder) if ko else 0
    for k, after in enumerate(AFTER if tail <= 21 else (0, turned - frozen, turned + 11 - frozen, turned + 26 - frozen, turned + 43 - frozen, tail - 2) if ko else (0, 8, 20, 32, 44, 54) if dodge else (0, 6, 12, 20, 30, 45)):
        # (the frozen frame is held for the whole hit-stop)
        i = 0 if after == 0 else about["frozen"] + after
        text = f"{name}: frozen, {about['covered']:.1f}% of the screen" if k == 0 else f"frame {i}" + (", the page turns back" if k == 1 else "") if ko else f"+{after}"
        if dodge and k == 0:
            text = f"{name}: the strike passes through"
        page.paste(labelled(picture(folder, i, size), text), (k * size[0], 0))
    small(page).save(os.path.join(out, name + ".png"), optimize=True)
    count = len([n for n in os.listdir(folder) if n.endswith(".png")])
    step = 1 if tail <= 21 else 2 if tail <= 60 else 3   # (long ones at fewer frames, as slow)
    frames = [picture(folder, i, (420, 381)).quantize(24, method=Image.Quantize.MAXCOVERAGE, dither=Image.Dither.NONE) for i in range(0, count, step)]
    frames[0].save(os.path.join(out, name + ".gif"), save_all=True, append_images=frames[1:], duration=[70 * step] * (len(frames) - 1) + [700], loop=0)
    return name


def main():
    films, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    names = sorted(n for n in os.listdir(films) if os.path.isfile(os.path.join(films, n, "film.json")))
    with ProcessPoolExecutor(4) as pool:
        for name in pool.map(strip, [(os.path.join(films, n), out) for n in names]):
            print(name)


if __name__ == "__main__":
    main()
