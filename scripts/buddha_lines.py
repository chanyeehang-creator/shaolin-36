"""The Buddha statue's few paper lines (the environment brief, step E4): the deepest folds of the robe, the face, the hands and
legs, found on the full model's front (scripts/buddha_statue.py) as valleys: spots lying lower than what is round them.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/buddha_lines.py

Writes game/art/room/buddha_lines.png: a distance to the lines' edge (0.5 on it, more inside), for ink_room.gdshader.
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hero_sheets as hs  # noqa: E402

ROOT = os.path.dirname(HERE)
SPAN, FOOT = 1.1, 0.05      # as in buddha_statue.py
OUT = 1024                  # the picture's size
EDGE = 8                    # pixels of the big picture from 0.5 to 0 or 1
HAIR = 0.848                # above this height (of 1) the curls stay plain black, as in the reference picture
BASE = 0.09               # and the statue's own slab below this


def height():
    img = bpy.data.images.load(os.path.join(ROOT, "art-source", "buddha", "height.png"))
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    px = np.empty(w * h * img.channels, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, img.channels)[::-1]
    return px[..., 0], px[..., 0] > 0.02   # (nothing there is black; the statue starts at about a quarter)


def valleys(z, on, fine, wide, deep, long_px):
    """Where the surface, smoothed over `fine` pixels, lies more than `deep` (statue heights) under its surroundings (`wide`)."""
    share = lambda s: hs.blur(np.where(on, z, 0), s) / np.maximum(hs.blur(on.astype(np.float32), s), 1e-3)
    return hs.without_bits((share(wide) - share(fine) > deep) & on, long_px=long_px)


def main():
    z, on = height()
    h, w = z.shape
    up = (1 - (np.arange(h) + 0.5) / h) * SPAN - FOOT          # each row's height on the statue
    up = np.repeat(up[:, None], w, 1)
    across = np.repeat(((np.arange(w) + 0.5) / w * SPAN - SPAN / 2)[None], h, 0)
    inside = hs.distance(on, 30) > 14                           # never along the outline
    # the brows, eyes, nose and mouth are small: finer than the folds
    face = (abs(across) < 0.088) & (up > 0.7) & (up < HAIR)
    body = (up < 0.66) & (up > BASE)
    lines = hs.thin(valleys(z, on, 3, 10, 0.0008, 40), 9) & face
    # the folds: long narrow valleys; and where one big shape lies on another (arms, hands, legs)
    lines |= hs.thin(valleys(z, on, 4, 13, 0.0011, 40), 11) & body
    lines |= hs.thin(valleys(z, on, 6, 22, 0.0045, 120), 26) & body
    lines = hs.grow(hs.smooth(hs.joined(lines & inside, 3), 2.5), 1.5)
    lines = hs.without_bits(lines & face, long_px=40) | hs.without_bits(lines & ~face, long_px=230)
    d = np.where(lines, hs.distance(lines, EDGE), -hs.distance(~lines, EDGE))
    field = np.clip(0.5 + d / (2 * EDGE), 0, 1)
    k = h // OUT
    hs.save_png(os.path.join(ROOT, "game", "art", "room", "buddha_lines.png"), field.reshape(OUT, k, OUT, k).mean((1, 3)))
    if "--" in sys.argv:                                        # a preview: the statue black, its lines paper
        hs.save_png(sys.argv[-1], np.where(on, lines * 1.0, 0.75)[::2, ::2])
    print("buddha lines:", int(lines.sum()), "pixels")


main()
