"""Shaolin 36: 智诛's ink sheets: his look drawn flat, as clean line and flat shape, for game/art/shaders/ink_hero.gdshader
(Chan, 2026-12-21: bring back the detail the one cut-off lost, every mark a deliberate line or shape).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/hero_sheets.py -- [--preview <folder>]

The body's painting is cut into thousands of small patches whose dirty edges made specks, and it has almost no lines on the
back, arms and legs. So the sheets don't use its layout: each is a straight-on picture of the model in its rest pose (front,
back, his two sides with his toes from above; the head from four sides), and the shader looks a point up by where it sits on him.

Where the drawing comes from (nothing is invented):
- skin, leg wraps and feet, front and back: the lines of Chan's own concept sheets (art-source/concept/..._base_front.png and
  _base_back.png), bent onto the model by matching points (FRONT, BACK), their outline left out (the game draws it);
- the bagua: the back concept, where body_build.py put it (20261208_zhizhu_body_marks.json);
- the eyes and brows: traced from Chan's front drawing of the face (EYE, below), one side mirrored to the other;
- the rest of the face, ears, sash, sash tails and ribs: the model's own paintings, seen straight on and smoothed (the left ear, painted
  fainter, takes the right one's lines);
- the toes: the foot's own shape;
- the shaved head: the hairline in the marks file, as one flat shape;
- the robe: the back concept's cloth, wrapped as body_build.py wrapped it, its strokes brought down to four flat tones (Chan's
  pick of three trials).

Every channel of a sheet is a distance to the edge of a shape (0.5 on the edge, more inside; RANGE metres either way), so an
edge is clean from any distance and a thin line can be kept from vanishing far away:
  R ink · G the trousers' cloth (the robe grey) · B shade shapes · A fine ink, never thickened (the bagua, small marks)
On the head's sheet G is the iris (the robe grey) and B the shaved hair. The robe's sheet instead holds its four tones' shares at each spot (ink, robe grey, pale grey, paper); the largest is drawn.
Writes game/art/characters/zhizhu/ink/*.png (the sizes below are repeated at the top of ink_hero.gdshader: change both).
"""
import json
import math
import os
import struct
import sys
import zlib

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
HERO = os.path.join(ROOT, "game", "art", "characters", "zhizhu")
CONCEPT = os.path.join(ROOT, "art-source", "concept")
OUT = os.path.join(HERO, "ink")

RES = 1200            # the body sheets' pixels per metre
HEAD_RES = 3600       # the head's
FINE = 2              # shapes are cut on a grid this many times finer
RANGE = 0.008         # metres from an edge a sheet can tell (body)
HEAD_RANGE = 0.004
X0, X1, Y0, Y1 = -0.95, 0.95, 0.0, 1.80                     # the front and back sheets' frame (metres, x to the picture's right)
FOOT_X, FOOT_W, FOOT_Z0, FOOT_Z1 = (-0.37, 0.15), 0.22, 0.14, 0.22     # his feet from above, on the side sheet: left edges, width, back, front
ROBE_W, ROBE_H = 0.85, 0.885                                 # the robe's sheets, about his size (round him, and down)
ROBE_U0, ROBE_U, ROBE_V0, ROBE_V = 0.42, 0.574, 0.806, 0.188  # where the panels' UVs lie in the body's painting
HX0, HX1, HY0, HY1 = -0.15, 0.15, 1.52, 1.80                # the head's frames

# Matching points: where a thing is on the concept, and on the model. Both in millimetres on the same picture: x from the left
# (950 is his middle), y down from 1.80 m; the concept laid on it at 1.35 mm a pixel, its middle column at 950 and its soles on
# the floor (CONCEPT_AT). His arms were lengthened and his shoulders raised after the concept, the rest barely moved.
CONCEPT_AT = {"front": (725, 1366), "back": (722, 1366), "mm": 1.35}
_F = [((953, 341), (950, 336)), ((900, 328), (900, 311)), ((815, 306), (800, 288)), ((670, 332), (634, 311)),
      ((757, 298), (742, 272)), ((890, 272), (872, 258)), ((722, 358), (708, 358)), ((762, 412), (752, 408)), ((740, 427), (728, 416)),
      ((855, 479), (850, 481)), ((951, 440), (949, 445)), ((846, 454), (832, 453)),
      ((905, 515), (907, 506)), ((915, 582), (905, 576)), ((915, 637), (905, 632)), ((878, 562), (874, 560)),
      ((953, 648), (949, 640)), ((817, 650), (812, 636)), ((953, 690), (949, 682)),
      ((578, 343), (498, 318)), ((565, 415), (490, 403)), ((520, 330), (405, 301)), ((640, 328), (590, 306)), ((680, 435), (625, 423)),
      ((510, 432), (400, 420)), ((370, 362), (192, 346)), ((366, 406), (192, 393)), ((462, 373), (344, 349)),
      ((735, 1160), (728, 1170)), ((860, 1160), (852, 1172)), ((682, 1340), (678, 1340)), ((832, 1340), (826, 1340)),
      ((690, 1445), (684, 1452)), ((800, 1445), (800, 1452)), ((690, 1620), (686, 1622)), ((768, 1620), (770, 1622)),
      ((676, 1700), (683, 1706)), ((768, 1700), (768, 1706)), ((609, 1785), (609, 1782)), ((768, 1760), (768, 1760))]
_B = [((948, 300), (949, 285)), ((800, 309), (792, 285)), ((657, 332), (632, 306)), ((742, 300), (742, 272)), ((888, 270), (870, 258)),
      ((700, 355), (688, 352)), ((760, 420), (757, 420)), ((728, 428), (728, 414)), ((820, 470), (820, 470)), ((948, 480), (949, 478)),
      ((813, 650), (809, 636)), ((948, 690), (949, 680)), ((865, 590), (865, 588)), ((790, 560), (795, 558)),
      ((548, 343), (497, 318)), ((548, 413), (492, 403)), ((480, 330), (405, 301)), ((625, 328), (590, 306)), ((660, 437), (625, 423)),
      ((470, 440), (400, 420)), ((310, 365), (192, 346)), ((306, 409), (192, 393)),
      ((735, 1160), (728, 1170)), ((860, 1160), (852, 1172)), ((682, 1340), (678, 1340)), ((835, 1340), (826, 1340)),
      ((688, 1445), (684, 1452)), ((802, 1445), (800, 1452)), ((690, 1620), (692, 1622)), ((770, 1620), (770, 1622)),
      ((685, 1715), (685, 1715)), ((766, 1750), (766, 1750)), ((612, 1780), (609, 1780))]


def mirrored(points, middle):
    """The points and their other halves (the concept's middle column, the model's 950)."""
    out = list(points)
    for (cx, cy), (mx, my) in points:
        if abs(mx - 950) > 12:
            out.append(((2 * middle - cx, cy), (1900 - mx, my)))
    return out


FRONT, BACK = mirrored(_F, 954), mirrored(_B, 949)
# The sash's upper edge on the model (mm as above): the concept's skin above it, the painting's cloth below it as far as the hem.
SASH_FRONT = [(700, 630), (797, 638), (880, 668), (948, 686), (1010, 672), (1105, 640), (1200, 630)]
SASH_BACK = [(700, 630), (790, 638), (850, 655), (948, 684), (1045, 658), (1105, 640), (1200, 630)]

# ---------------------------------------------------------------- pictures


def load_grey(path):
    """A picture's grey as painted (0..1), rows from the top."""
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.empty(w * h * img.channels, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, img.channels)[::-1]
    grey = px[..., :3].mean(-1)
    if img.channels == 4:
        grey = grey * px[..., 3] + 1 - px[..., 3]
    bpy.data.images.remove(img)
    return grey


def save_png(path, a):
    """8-bit grey, RGB or RGBA from 0..1."""
    a = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    if a.ndim == 2:
        a = a[..., None]
    h, w, c = a.shape
    # each row as the difference from the one above ("up"): the flat sheets pack small
    up = a.copy()
    up[1:] = a[1:] - a[:-1]
    raw = np.concatenate([np.full((h, 1), 2, np.uint8), up.reshape(h, -1)], 1).tobytes()
    chunk = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {1: 0, 3: 2, 4: 6}[c], 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def blur(a, sigma):
    if sigma <= 0:
        return a
    r = max(1, int(3 * sigma + 0.5))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2).astype(np.float32)
    k /= k.sum()
    for axis in (0, 1):
        p = np.pad(a, [(r, r) if i == axis else (0, 0) for i in (0, 1)], mode="edge")
        out = np.zeros_like(a, dtype=np.float32)
        for i, kv in enumerate(k):
            out += kv * (p[i:i + a.shape[0]] if axis == 0 else p[:, i:i + a.shape[1]])
        a = out
    return a


def sample(img, rows, cols, outside=1.0):
    """img between its pixels (pixel centres at whole numbers)."""
    h, w = img.shape
    r0, c0 = np.floor(rows).astype(int), np.floor(cols).astype(int)
    fr, fc = (rows - r0).astype(np.float32), (cols - c0).astype(np.float32)
    ok = (r0 >= 0) & (c0 >= 0) & (r0 < h - 1) & (c0 < w - 1)
    r0, c0 = np.clip(r0, 0, h - 2), np.clip(c0, 0, w - 2)
    v = (img[r0, c0] * (1 - fr) + img[r0 + 1, c0] * fr) * (1 - fc) + (img[r0, c0 + 1] * (1 - fr) + img[r0 + 1, c0 + 1] * fr) * fc
    return np.where(ok, v, outside)


def grow(mask, r):
    """mask with everything within r pixels of it."""
    out = np.zeros_like(mask)
    at = box_of(mask, int(r) + 3)
    if at[0].stop:
        out[at] = _distance(~mask[at], r + 1) <= r
    return out


def box_of(mask, margin):
    """The rows and columns that hold every true pixel, with a margin."""
    r, c = np.flatnonzero(mask.any(1)), np.flatnonzero(mask.any(0))
    if len(r) == 0:
        return slice(0, 0), slice(0, 0)
    return slice(max(r[0] - margin, 0), r[-1] + margin + 1), slice(max(c[0] - margin, 0), c[-1] + margin + 1)


def distance(mask, limit):
    """Pixels from each true pixel to the nearest false one (exact up to limit)."""
    out = np.zeros(mask.shape, np.float32)
    at = box_of(mask, 2)
    if at[0].stop:
        out[at] = _distance(mask[at], limit)
    return out


def _distance(mask, limit):
    h, w = mask.shape
    n = int(limit) + 1
    far = float(n + 1)
    run = np.where(mask, far, 0).astype(np.float32)
    # along each row, both ways
    idx = np.arange(w)
    last = np.maximum.accumulate(np.where(~mask, idx, -10 ** 6), axis=1)
    nxt = np.minimum.accumulate(np.where(~mask, idx, 10 ** 6)[:, ::-1], axis=1)[:, ::-1]
    run = np.minimum(np.minimum(idx - last, nxt - idx), far).astype(np.float32) ** 2
    best = run.copy()
    for d in range(1, n + 1):
        best[d:] = np.minimum(best[d:], run[:-d] + d * d)
        best[:-d] = np.minimum(best[:-d], run[d:] + d * d)
    return np.minimum(np.sqrt(best), far)


def field(mask, res, rng=RANGE):
    """A shape cut on the fine grid as a sheet channel: 0.5 on its edge, 1 from rng metres inside, 0 from rng metres outside."""
    px = rng * res * FINE + FINE
    sd = np.full(mask.shape, -px, np.float32)
    at = box_of(mask, int(px) + 4)
    if at[0].stop:
        m = mask[at]
        sd[at] = np.where(m, _distance(m, px) - 0.5, 0.5 - _distance(~m, px))
    sd /= res * FINE
    h, w = sd.shape
    sd = sd[:h - h % FINE, :w - w % FINE].reshape(h // FINE, FINE, w // FINE, FINE).mean((1, 3))
    return np.clip(0.5 + sd / (2 * rng), 0, 1)


def pieces(mask):
    """Joined pieces (8 ways) of a mask: a label per pixel (0 none) and, for each label, pixels and the box's long side."""
    h, w = mask.shape
    p = np.pad(mask, ((0, 0), (1, 1))).astype(np.int8)
    d = np.diff(p, axis=1)
    rs, cs = np.nonzero(d == 1)
    re, ce = np.nonzero(d == -1)
    n = len(rs)
    par = np.arange(n)

    def find(i):
        while par[i] != i:
            par[i] = par[par[i]]
            i = par[i]
        return i

    start = np.searchsorted(rs, np.arange(h + 1))
    for r in range(1, h):
        a, a1, b, b1 = start[r - 1], start[r], start[r], start[r + 1]
        while a < a1 and b < b1:
            if cs[a] <= ce[b] and cs[b] <= ce[a]:
                x, y = find(a), find(b)
                if x != y:
                    par[max(x, y)] = min(x, y)
            if ce[a] < ce[b]:
                a += 1
            else:
                b += 1
    root = np.array([find(i) for i in range(n)], dtype=int) if n else np.zeros(0, int)
    ids, lab = np.unique(root, return_inverse=True)
    label = np.zeros((h, w), np.int32)
    flat = label.ravel()
    lens = ce - cs
    at = np.repeat(rs * w + cs - np.concatenate([[0], np.cumsum(lens)[:-1]]) if n else np.zeros(0, int), lens) + np.arange(lens.sum())
    flat[at] = np.repeat(lab + 1, lens)
    m = len(ids)
    size = np.bincount(lab, lens, m)
    box = np.zeros(m)
    if m:
        lo_r, hi_r, lo_c, hi_c = np.full(m, 10 ** 9), np.zeros(m), np.full(m, 10 ** 9), np.zeros(m)
        np.minimum.at(lo_r, lab, rs); np.maximum.at(hi_r, lab, rs); np.minimum.at(lo_c, lab, cs); np.maximum.at(hi_c, lab, ce)
        box = np.hypot(hi_r - lo_r + 1, hi_c - lo_c)
    return label, np.concatenate([[0], size]), np.concatenate([[0], box])


def without_bits(mask, long_px=0, area_px=0):
    """mask less its pieces shorter than long_px or smaller than area_px: no specks."""
    label, size, box = pieces(mask)
    keep = (box >= long_px) & (size >= area_px)
    keep[0] = False
    return keep[label]


def without_holes(mask, area_px):
    """mask with its gaps smaller than area_px filled."""
    return ~without_bits(~mask, 0, area_px)


# ---------------------------------------------------------------- the model

KIND = {5126: "<f4", 5123: "<u2", 5125: "<u4", 5121: "u1"}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Model:
    """The game's GLB read straight: y up, facing +z, in metres."""

    def __init__(self, path):
        d = open(path, "rb").read()
        n = struct.unpack("<I", d[12:16])[0]
        self.j, self.b = json.loads(d[20:20 + n]), d[28 + n:]
        self.joints = [self.j["nodes"][k]["name"] for k in self.j["skins"][0]["joints"]]

    def _read(self, i):
        a = self.j["accessors"][i]
        v = self.j["bufferViews"][a["bufferView"]]
        return np.frombuffer(self.b, np.dtype(KIND[a["componentType"]]), count=a["count"] * WIDE[a["type"]],
                             offset=v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(a["count"], -1)

    def part(self, mesh, k):
        q = self.j["meshes"][mesh]["primitives"][k]
        at = q["attributes"]
        w = self._read(at["WEIGHTS_0"])
        bone = self._read(at["JOINTS_0"])[np.arange(len(w)), w.argmax(1)]
        return {"p": self._read(at["POSITION"]).astype(float), "uv": self._read(at["TEXCOORD_0"]).astype(float),
                "bone": np.array([self.joints[b] for b in bone]), "i": self._read(q["indices"]).reshape(-1, 3).astype(int)}


# looking at him from: the picture's x and y axes, and the axis toward the eye (a sign and which of x, y, z)
VIEWS = {"front": ((1, 0), (1, 1), (1, 2)), "back": ((-1, 0), (1, 1), (-1, 2)),
         "left": ((-1, 2), (1, 1), (1, 0)), "right": ((1, 2), (1, 1), (-1, 0)), "top": ((1, 0), (-1, 2), (1, 1))}


def seen(part, tone, view, box, res, keep=None):
    """The painting of a part as seen straight on: its tone (nan where there is nothing) and its points there."""
    (sa, a), (sb, b), (sc, c) = VIEWS[view]
    x0, x1, y0, y1 = box
    W, H = round((x1 - x0) * res), round((y1 - y0) * res)
    p = part["p"]
    xy = np.stack([(sa * p[:, a] - x0) * res, (y1 - sb * p[:, b]) * res], 1)
    z = sc * p[:, c]
    near = np.full((H, W), -9.0)
    out = np.full((H, W), np.nan, np.float32)
    where = np.zeros((H, W, 3), np.float32)
    th, tw = tone.shape
    for t in part["i"]:
        if keep is not None and not keep[t].all():
            continue
        q = xy[t]
        lo = np.maximum(np.floor(q.min(0) - 0.5), 0).astype(int)
        hi = np.minimum(np.ceil(q.max(0) + 0.5), [W - 1, H - 1]).astype(int)
        den = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
        if (hi < lo).any() or abs(den) < 1e-9:
            continue
        x = np.arange(lo[0], hi[0] + 1) + 0.5
        y = (np.arange(lo[1], hi[1] + 1) + 0.5)[:, None]
        u = ((q[1, 1] - q[2, 1]) * (x - q[2, 0]) + (q[2, 0] - q[1, 0]) * (y - q[2, 1])) / den
        v = ((q[2, 1] - q[0, 1]) * (x - q[2, 0]) + (q[0, 0] - q[2, 0]) * (y - q[2, 1])) / den
        w = 1 - u - v
        inside = (u >= -1e-6) & (v >= -1e-6) & (w >= -1e-6)
        if not inside.any():
            continue
        r, k = np.nonzero(inside)
        bary = np.stack([u[inside], v[inside], w[inside]], 1)
        r, k = r + lo[1], k + lo[0]
        d = bary @ z[t]
        front = d > near[r, k]
        r, k, bary = r[front], k[front], bary[front]
        near[r, k] = d[front]
        uv = bary @ part["uv"][t]
        out[r, k] = sample(tone, np.clip(uv[:, 1] * th - 0.5, 0, th - 1.001), np.clip(uv[:, 0] * tw - 0.5, 0, tw - 1.001))
        where[r, k] = bary @ p[t]
    return out, where


def warp(points, h, w, res):
    """Where each pixel of a sheet (res a metre) lies on the concept (mm), by the matching points: a thin-plate bend."""
    c = np.array([p[0] for p in points], float)
    m = np.array([p[1] for p in points], float)
    n = len(m)

    def kernel(a, b):
        r2 = ((a[:, None] - b[None]) ** 2).sum(-1)
        return r2 * np.log(r2 + 1e-9) / 2

    A = np.zeros((n + 3, n + 3))
    A[:n, :n] = kernel(m, m) + np.eye(n) * 400.0      # (a little slack: no sharp pulls between close points)
    A[:n, n:] = np.c_[np.ones(n), m]
    A[n:, :n] = A[:n, n:].T
    k = np.linalg.solve(A, np.r_[c, np.zeros((3, 2))])
    step = 16
    gy, gx = np.mgrid[0:h + step:step, 0:w + step:step]
    g = np.stack([gx.ravel(), gy.ravel()], 1) * 1000.0 / res
    at = (kernel(g, m) @ k[:n] + np.c_[np.ones(len(g)), g] @ k[n:]).reshape(gy.shape + (2,)).astype(np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32) / step
    return sample(at[..., 0], yy, xx), sample(at[..., 1], yy, xx)


# ---------------------------------------------------------------- what is drawn

def below(line, h, w, res):
    """True under a line across a sheet (its points in mm from the sheet's left and top)."""
    x = (np.arange(w) + 0.5) * 1000 / res
    y = np.interp(x, [p[0] for p in line], [p[1] for p in line]) * res / 1000
    return np.arange(h)[:, None] > y[None]


def thin(mask, px):
    """Only the parts of a mask no wider than about 2 px: its lines, not its patches."""
    core = distance(mask, px + 1) > px
    return mask & ~grow(core, px * 1.6)


def joined(mask, px):
    """mask with the gaps up to about twice px wide closed: a brush line's dashes become one line."""
    g = grow(mask, px)
    return mask | (g & (distance(g, 2 * px + 1) > px))


def smooth(mask, px):
    """mask with its edge's roughness rounded off."""
    return blur(mask.astype(np.float32), px) > 0.5


def strokes(drawn, zone, mm, long_mm, faint=0.07, sure=0.26):
    """The drawn lines: anything clearly darker than what is round it (never a wash, however dark), followed along its faint
    ends from where it is sure, its dashes joined, at least long_mm long."""
    soft = blur(drawn, 0.4 * mm)
    darker = blur(drawn, 3.2 * mm) - soft
    solid = soft < 0.35
    label, size, _ = pieces(((darker > faint) | solid) & zone)
    most = np.zeros(len(size), np.float32)
    np.maximum.at(most, label.ravel(), np.where(solid, 1.0, darker).ravel())
    keep = most > sure
    keep[0] = False
    return without_bits(smooth(joined(keep[label], 1.3 * mm), 0.5 * mm), long_mm * mm, 8 * mm * mm)


def hem_of(paint, top, bottom, mm):
    """The trousers' hem down a sheet: per column, the lowest of the painting's cloth grey (mm from the sheet's top)."""
    h, w = paint.shape
    grey = blur((np.abs(paint - 0.51) < 0.07).astype(np.float32), 1.5 * mm) > 0.5
    a, b = round(top * mm), round(bottom * mm)
    rows = np.where(grey[a:b].any(0), b - 1 - grey[a:b][::-1].argmax(0), -1) / mm
    # (a column at a leg's edge shows only a sliver: the nearest good one's hem)
    good = np.flatnonzero((rows > 1130) & (rows < 1205))
    line = np.interp(np.arange(w), good, rows[good])
    n = round(14 * mm) | 1
    windows = np.lib.stride_tricks.sliding_window_view(np.pad(line, n // 2, mode="edge"), n)
    return blur(np.median(windows, 1)[None].repeat(3, 0).astype(np.float32), 5 * mm)[1] + 2.0


def trousers_of(paint, rows, top, hem, mm):
    """The trousers' cloth: from under the sash (its white ties and the dark between them) down to the hem, right across."""
    grey = blur((np.abs(paint - 0.51) < 0.06).astype(np.float32), 4 * mm) > 0.6
    grey = without_bits(grey & (rows > top) & (rows < hem[None]), 80 * mm)
    # down every column from the first grey that keeps on being grey
    first = np.where(grey.any(0), grey.argmax(0), -1)
    good = np.flatnonzero(first >= 0)
    first = np.interp(np.arange(len(first)), good, first[good])
    white = without_bits(blur((paint > 0.8).astype(np.float32), 1.2 * mm) > 0.5, 25 * mm)
    body = (np.arange(paint.shape[0])[:, None] >= first[None]) & (rows < hem[None]) & ~white
    return without_bits(without_holes(smooth(body, 1.0 * mm), 300 * mm * mm), 60 * mm)


def concept_lines(tone, points, side, h, w, res):
    """The concept's inner drawing bent onto the model: its ink, and its grey patches, less the outline round the figure."""
    paper = tone > 0.9
    label, size, _ = pieces(paper)
    edge = np.unique(np.r_[label[0], label[-1], label[:, 0], label[:, -1]])
    figure = ~np.isin(label, edge[edge > 0])
    inner = distance(figure, 12) > 7.5                         # the outline is about 5 px wide
    x, y = warp(points, h, w, res)
    col0, row0 = CONCEPT_AT[side]
    mm = CONCEPT_AT["mm"]
    cols, rows = col0 + (x - 950) / mm, row0 - (1800 - y) / mm
    drawn = sample(np.where(inner, tone, 1.0).astype(np.float32), rows, cols)
    return drawn


def body_sheet(side, body, tone, concept, points, sash, res):
    """The front or the back: ink, cloth, shade and fine ink on the fine grid."""
    box = (X0, X1, Y0, Y1)
    mm = res / 1000
    paint, _ = seen(body, tone, side, box, res)
    h, w = paint.shape
    on = ~np.isnan(paint)
    # past his edge the painting goes on as it was: no dark rim there
    paint = np.where(on, paint, 0.94).astype(np.float32)
    drawn = concept_lines(concept, points, side, h, w, res)
    rows = (np.arange(h) + 0.5)[:, None] / mm
    cols = (np.arange(w) + 0.5)[None] / mm
    hem = hem_of(paint, 1080, 1215, mm)
    cloth = below(sash, h, w, res) & (rows < hem[None]) & (np.abs(cols - 950) < 260)
    wraps = (rows > 1440) & (rows < 1738)

    # skin: the concept's lines
    hand = (cols < 192) | (cols > 1708)                         # his hands are another pair: the game draws their lines
    neck = (rows < (282 if side == "front" else 316)) & (np.abs(cols - 950) < 130)            # the concept's head is turned: its chin's shadow isn't his
    skin = ~cloth & ~wraps & ~hand & ~neck & (rows < 1740) & ~((rows > hem[None] - 8) & (rows < hem[None] + 7))
    ink = strokes(drawn, skin, mm, 18, *((0.055, 0.18) if side == "front" else (0.035, 0.10)))    # (the back is drawn fainter)
    # the leg wraps: the bands' edges, and the skin between them as shade
    ink |= strokes(drawn, wraps, mm, 20, faint=0.10)
    shade = without_bits(smooth((np.abs(blur(drawn, 1.2 * mm) - 0.56) < 0.17) & wraps, 1.2 * mm) & ~ink, 12 * mm, 90 * mm * mm)

    # the sash: the painting's own, its brush streaks smoothed into shapes
    p = blur(paint, 1.1 * mm)
    dark = without_holes(without_bits(smooth((p < 0.36) & cloth, 0.8 * mm), 24 * mm, 50 * mm * mm), 40 * mm * mm)
    trousers = trousers_of(paint, rows, 760, hem, mm)
    ink |= dark & ~(trousers & (rows > 960))
    shade |= without_bits(smooth((blur(paint, 2.4 * mm) < 0.66) & cloth & ~trousers, 1.2 * mm) & ~grow(dark, 0.8 * mm), 22 * mm, 120 * mm * mm)
    # the trousers: the concept's long folds, and the painting's wide dark shapes as shade
    # (not where the concept's sash tails hang down his middle: the model's are cloth of their own)
    tails = (np.abs(cols - 950) < (135 if side == "front" else 105)) & (rows < 1110)
    folds = strokes(drawn, trousers & ~tails & (distance(trousers, 4 * mm) > 2.5 * mm), mm, 42, faint=0.09)
    ink |= without_bits(folds & ~grow(distance(folds, 6 * mm) > 3.2 * mm, 5 * mm), 36 * mm)
    shade |= without_bits(smooth(p < 0.36, 1.5 * mm) & trousers & ~thin(dark, 3 * mm), 30 * mm, 350 * mm * mm)
    # and the hem's own line
    ink |= (np.abs(rows - hem[None]) < 1.3) & (np.abs(cols - 950) < 260)
    return ink, trousers, shade, np.zeros_like(ink), drawn, paint


def bagua(concept, mark, h, w, res):
    """The tattoo from the back concept, where the marks file puts it on his back (the picture is seen from behind)."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x = X0 + (xx + 0.5) / res                                    # to the picture's right = his right hand's side... mirrored below
    y = Y1 - (yy + 0.5) / res
    cols = mark["anchor"][0] + (x + mark["model"][0]) / mark["scale"]
    rows = mark["anchor"][1] - (y - mark["model"][1]) / mark["scale"]
    tone = blur(sample(concept, rows, cols), 0.35 * res / 1000)
    r = mark["ellipse"][2]
    inside = np.hypot(cols - mark["anchor"][0], rows - mark["anchor"][1])
    return without_bits((tone < 0.62) & (inside < r), 3 * res / 1000), inside < r * 1.04


def side_sheet(body, tone, side, res):
    """His left or right side, all from the painting: ribs and lats, the sash, the trousers' seam, the wraps."""
    mm = res / 1000
    arm = np.array([any(s in b for s in ("Arm", "Hand")) for b in body["bone"]])
    paint, where = seen(body, tone, side, (-0.3, 0.3, Y0, Y1), res, ~arm)
    paint = np.where(np.isnan(paint), 0.94, paint).astype(np.float32)
    h, w = paint.shape
    rows = (np.arange(h) + 0.5)[:, None] / mm
    hem = hem_of(paint, 1080, 1215, mm)
    cloth = (rows > 634) & (rows < hem[None])
    # his ribs and lats (the legs' lines are on the front and back sheets)
    ink = thin(blur(paint, 0.5 * mm) < 0.8, 3.5 * mm) & (rows > 335) & (rows < 634)
    ink = without_bits(smooth(joined(ink, 1.3 * mm), 0.5 * mm), 24 * mm)
    p = blur(paint, 1.1 * mm)
    dark = without_holes(without_bits(smooth((p < 0.36) & cloth, 0.8 * mm), 26 * mm, 60 * mm * mm), 40 * mm * mm)
    trousers = trousers_of(paint, rows, 800, hem, mm)
    ink |= dark & ~trousers
    seam = without_bits(joined(thin(dark & trousers, 5 * mm), 3 * mm), 120 * mm)
    ink |= seam & (np.abs(np.arange(w)[None] - np.median(np.nonzero(seam)[1]) if seam.any() else 0) < 9 * mm)
    shade = without_bits(smooth((blur(paint, 2.4 * mm) < 0.66) & cloth & ~trousers, 1.2 * mm) & ~grow(dark, 0.8 * mm), 22 * mm, 120 * mm * mm)
    ink |= np.abs(rows - hem[None]) < 1.3
    return ink, trousers, shade, np.zeros_like(ink)


def toe_lines(body, res, x0):
    """One foot from above: a line down each gap between the toes, found in the foot's own shape."""
    mm = res / 1000
    foot = (body["p"][:, 1] < 0.10)
    _, at = seen(body, np.full((2, 2), 0.9, np.float32), "top", (x0, x0 + FOOT_W, -FOOT_Z1, FOOT_Z0), res, foot)
    up = at[..., 1]
    on = up > 0
    level = np.where(on, up, 0)
    around = blur(level, 5 * mm) / np.maximum(blur(on.astype(np.float32), 5 * mm), 1e-3)
    front = at[..., 2]
    toe = on & (front > front[on].max() - 0.085)
    gap = toe & (up < around - 0.0022)
    core = distance(on, 8 * mm) > 1.0 * mm                       # (the foot's own edge is no gap)
    return grow(without_bits(smooth(joined(gap & core, 1.2 * mm), 0.5 * mm), 15 * mm), 0.5 * mm)


# His eye and brow, traced from Chan's drawing of the face (D:\\Shaolin 36 pose reference\\插画reference\\front.jpg, 1440 square;
# asked for 2026-12-21): points on that picture made EYE_ZOOM times larger, its corner at EYE_CORNER. Each shape is its outline in
# smooth runs, with a corner where one run meets the next. The eye on the picture's left; the other is the same, turned over.
EYE_ZOOM, EYE_CORNER = 6, (425, 390)
EYE = {
    "brow": [[(56, 292), (140, 243), (250, 192), (370, 136), (466, 101)],
             [(466, 101), (620, 130), (800, 168), (1000, 207), (1200, 244), (1392, 284)],
             [(1392, 284), (1438, 350), (1472, 414), (1494, 470)],
             [(1494, 470), (1400, 456), (1250, 431), (1100, 403), (950, 373), (800, 337), (650, 297), (530, 262), (430, 240), (330, 238),
              (230, 245), (140, 264), (56, 292)]],
    "upper lid": [[(170, 644), (215, 660), (275, 668), (345, 665), (405, 654), (470, 637), (560, 630), (700, 626), (850, 629), (1000, 644),
                   (1100, 662), (1190, 697), (1262, 750), (1318, 822), (1368, 908)],
                  [(1368, 908), (1315, 878), (1258, 838), (1205, 795), (1145, 765), (1070, 741), (980, 728), (860, 719), (740, 713), (610, 720),
                   (500, 731), (430, 742), (375, 738), (325, 720), (268, 700), (215, 674), (170, 644)]],
    "crease": [[(384, 629), (470, 591), (570, 567), (700, 553), (850, 542), (1000, 532), (1100, 532), (1165, 541), (1210, 562), (1248, 596)],
               [(1248, 596), (1203, 570), (1160, 553), (1100, 545), (1000, 545), (850, 555), (700, 566), (570, 581), (472, 602), (384, 629)]],
    "lower lid": [[(424, 735), (462, 796), (515, 852), (585, 902), (665, 934), (755, 951), (880, 958)],
                  [(880, 958), (755, 964), (650, 952), (565, 918), (493, 868), (438, 808), (398, 737)]],
}
IRIS, IRIS_RIM, PUPIL = (909, 769, 169), 33, (909, 762, 74)     # middle and radius; the rim's width
# On him: the concept's middle column at his face's middle, the iris's middle at his own eye's height, and a millimetre for every
# so many of its pixels (by the width of the head; the eyes' distance and the brows' length then agree with the model's too).
EYE_MIDDLE, EYE_AT, EYE_MM = 722.75, (-1.1, 1660.5), 0.232
EYE_AREA = (4.0, 74.0, 1650.0, 1692.0)                         # all of it that is redrawn: out from the middle, and up (mm)


def outline(runs, n=12):
    """A traced shape's outline: a smooth curve through each run's points (Catmull-Rom)."""
    out = []
    for run in runs:
        q = np.array([run[0]] + run + [run[-1]], float)
        for a, b, c, d in zip(q, q[1:], q[2:], q[3:]):
            t = (np.arange(n) / n)[:, None]
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.concatenate(out)


def within(poly, x, y):
    """Which points lie inside an outline."""
    inside = np.zeros(x.shape, bool)
    for (x0, y0), (x1, y1) in zip(poly, np.roll(poly, -1, 0)):
        if y0 != y1:
            inside ^= ((y0 > y) != (y1 > y)) & (x < x0 + (y - y0) * (x1 - x0) / (y1 - y0))
    return inside


def eyes(at, on):
    """His eyes and brows on one of the head's tiles, by where each of its points sits on him: the area they fill, their ink, the
    iris's grey. The same drawing from the front and from the side, so it runs on round his face."""
    out, up = np.abs(at[..., 0] * 1000 - EYE_AT[0]), at[..., 1] * 1000
    area = on & (at[..., 2] > 0.015) & (out > EYE_AREA[0]) & (out < EYE_AREA[1]) & (up > EYE_AREA[2]) & (up < EYE_AREA[3])
    x = (EYE_MIDDLE - out[area] / EYE_MM - EYE_CORNER[0]) * EYE_ZOOM
    y = IRIS[1] - (up[area] - EYE_AT[1]) / EYE_MM * EYE_ZOOM
    shapes = {name: outline(runs) for name, runs in EYE.items()}
    line = np.logical_or.reduce([within(p, x, y) for p in shapes.values()])
    # the iris shows under the lid's lower edge only
    lid = shapes["upper lid"]
    under = lid[lid[:, 0].argmax():]
    below_lid = y > np.interp(x, under[::-1, 0], under[::-1, 1])
    r = np.hypot(x - IRIS[0], y - IRIS[1])
    black = (r > IRIS[2] - IRIS_RIM) | (np.hypot(x - PUPIL[0], y - PUPIL[1]) < PUPIL[2])
    iris = (r < IRIS[2]) & below_lid
    ink, grey = np.zeros_like(on), np.zeros_like(on)
    ink[area] = line | (iris & black)
    grey[area] = iris
    return area, ink, grey


def head_sheet(head, tone, view, hairline, centre, res):
    """The head from one side: every painted line as ink, the eyes and brows as traced, the shaved hair as one flat shape."""
    mm = res / 1000
    paint, at = seen(head, tone, view, (HX0, HX1, HY0, HY1), res)
    on = ~np.isnan(paint)
    paint = np.where(on, paint, 0.94).astype(np.float32)
    x, y, z = np.abs(at[..., 0]), at[..., 1], at[..., 2]
    ear = (x > 0.066) & (np.hypot((z + 0.030) / 0.034, (y - 1.648) / 0.040) < 1)
    # the shaved hair: over the hairline, whose height goes by the angle round the head from the face
    deg = np.arange(0, 181.0)
    line = np.interp(deg, [p[0] for p in hairline], [p[1] for p in hairline])
    k = np.exp(-0.5 * (np.arange(-12, 13) / 4.0) ** 2)
    line = np.convolve(np.pad(line, 12, mode="edge"), k / k.sum(), "valid")
    angle = np.degrees(np.abs(np.arctan2(at[..., 0], at[..., 2] + centre)))
    scalp = on & (y > np.interp(angle, deg, line)) & ~ear
    # (carried on past his edge, so the shape never thins there)
    high = (HY1 - (np.arange(on.shape[0]) + 0.5)[:, None] / res) > 1.70
    scalp = smooth(scalp | (~on & (high | grow(scalp, 5 * mm))), 1.0 * mm)
    # the painting's lines: anything clearly darker than the skin or the shaved hair round it
    p = blur(paint, 0.10 * mm)
    area, eye_ink, iris = eyes(at, on)
    ink = (p < 0.70) & (z > 0.035) & ~ear & ~area
    chin = y < 1.588
    ink = without_bits(joined(ink & ~chin, 0.6 * mm), 3.0 * mm, 1.0 * mm * mm)
    ink = without_holes(ink, 5 * mm * mm)
    # drawn a little bolder than painted (a hair's width was lost in the game)
    wide = grow(distance(ink, 2 * mm) > 1.0 * mm, 2.0 * mm)
    ink |= grow(ink & ~wide, 0.22 * mm)
    # the ears were painted soft: a wider brush, and only its longer strokes
    soft = blur(paint, 0.4 * mm)
    curl = ((blur(paint, 2.4 * mm) - soft > 0.045) | (soft < 0.6)) & ear & on
    ink |= without_bits(smooth(joined(curl, 0.8 * mm), 0.5 * mm), 9 * mm, 5 * mm * mm)
    # the jaw: the painting lays a black wedge under it; its upper edge is the line
    jaw = blur(paint, 0.5 * mm) < 0.45
    jaw = without_bits(jaw & chin | (jaw & (y < 1.60) & (z > -0.01) & (z < 0.035) & ~ear), 12 * mm)
    up = round(1.3 * mm)
    edge = jaw & ~np.roll(jaw, up, 0)
    ink |= without_bits(smooth(edge, 0.4 * mm), 24 * mm)
    # the eyes and brows last, exactly as traced: none of the cleaning above touches them
    ink = (ink & ~area) | eye_ink
    return ink, iris, scalp, np.zeros_like(ink), paint


def robe_picture(concept, cfg, res):
    """The back concept's torn cloth as body_build.py wrapped it round the panels: across, round him; down, to the hem."""
    import body_build as bb
    sk = cfg["skirt"]
    rgb = np.repeat(concept[..., None], 3, 2).astype(np.float32)
    hem = bb.hem_profile(rgb, sk["concept_cols"], sk["concept_top_row"])
    w, h = round(ROBE_W * res), round(ROBE_H * res)
    out = np.zeros((h, w, 4), np.float32)
    as_light = bb.linear
    bb.linear = lambda c: c                                      # as painted
    bb.skirt_texture(out, rgb, sk, hem, (0.0, 0.0, 1.0, 1.0), h, w)
    bb.linear = as_light
    return out[::-1, :, 0]


def robe_tones(p, mm):
    """The old painted strokes brought down to the four flat tones: 0 ink, 1 the robe grey, 2 the pale grey, 3 paper. Each
    tone's share of the brush's width round a point; the largest wins (so no thin grey rim lies between black and white)."""
    steps = np.digitize(blur(p, 1.0 * mm), (0.34, 0.53, 0.78))
    for k in range(4):                                           # no islands smaller than about a finger's tip
        bit = (steps == k) & ~without_bits(steps == k, 0, 220 * mm * mm)
        steps = np.where(bit, np.digitize(blur(p, 9 * mm), (0.34, 0.53, 0.78)), steps)
    return np.stack([blur((steps == k).astype(np.float32), 2.6 * mm) for k in range(4)], -1)


def main():
    global FINE
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    preview = argv[argv.index("--preview") + 1] if "--preview" in argv else None
    cfg = json.load(open(os.path.join(CONCEPT, "20261208_zhizhu_body_marks.json"), encoding="utf-8"))
    hero = Model(os.path.join(HERO, "zhizhu.glb"))
    body, head, tails = hero.part(0, 0), hero.part(0, 1), hero.part(2, 0)
    skin_tone = load_grey(os.path.join(HERO, "zhizhu_20261208_char_zhizhu_13_body_tone.png"))
    head_tone = load_grey(os.path.join(HERO, "zhizhu_20261210_char_zhizhu_17_head3_face_c_head_tone.png"))
    if "--fast" in argv:                                         # a rough look, for working on this script
        FINE = 1
    R = RES * FINE
    only = argv[argv.index("--only") + 1].split(",") if "--only" in argv else ["front", "back", "sides", "head", "robe"]

    def show(name, ink, cloth, shade, fine):
        if preview:
            pic = np.where(shade, 0.78, 0.96)
            pic = np.where(cloth, np.where(shade, 0.3, 0.5), pic)
            pic = np.where(ink | fine, 0.06, pic)
            save_png(os.path.join(preview, name + ".png"), pic[::FINE, ::FINE])

    def sheet(masks, res, rng):
        return np.stack([field(m, res, rng) for m in masks], -1)

    for side, points, sash, file in (("front", FRONT, SASH_FRONT, cfg["front_concept"]), ("back", BACK, SASH_BACK, "20261207_concept_zhizhu_base_back.png")):
        if side not in only:
            continue
        concept = load_grey(os.path.join(CONCEPT, file))
        ink, cloth, shade, fine, drawn, paint = body_sheet(side, body, skin_tone, concept, points, sash, R)
        if side == "back":
            mark = next(m for m in cfg["marks"] if m["name"] == "tattoo_bagua")
            fine, zone = bagua(load_grey(os.path.join(CONCEPT, cfg["back_concept"])), mark, *ink.shape, R)
            # (its own lines stop at the tattoo: no stubs round it)
            ink &= ~zone
            stub = ink & grow(zone, 30 * R / 1000)
            ink &= ~(stub & ~without_bits(stub, 34 * R / 1000))
            ink = without_bits(ink, 12 * R / 1000)
        show(side, ink, cloth, shade, fine)
        save_png(os.path.join(OUT, f"{side}.png"), sheet((ink, cloth, shade, fine), RES, RANGE))
    if "sides" in only:
        left, right = side_sheet(body, skin_tone, "left", R), side_sheet(body, skin_tone, "right", R)
        # the painting's right flank is blotched under the long scar: his left one's lines, turned over
        flank = slice(round(330 * R / 1000), round(634 * R / 1000))
        right[0][flank] = left[0][flank, ::-1]
        tail, _ = seen(tails, skin_tone, "front", (-0.16, 0.10, 0.57, 0.92), R)
        tail = np.where(np.isnan(tail), 0.94, tail).astype(np.float32)
        m = R / 1000
        t = without_holes(without_bits(smooth(blur(tail, 1.2 * m) < 0.4, 1.4 * m), 24 * m, 60 * m * m), 60 * m * m)
        ts = without_bits(smooth(blur(tail, 2 * m) < 0.66, 1.4 * m) & ~grow(t, 0.8 * m), 18 * m, 90 * m * m)
        H, W = round(1.8 * R), round(1.9 * R)
        masks = [np.zeros((H, W), bool) for _ in range(4)]
        for k in range(4):
            masks[k][:left[k].shape[0], :left[k].shape[1]] = left[k]
            masks[k][:right[k].shape[0], left[k].shape[1]:2 * left[k].shape[1]] = right[k]
        x = 2 * left[0].shape[1]
        masks[0][:t.shape[0], x:x + t.shape[1]] = t
        masks[2][:t.shape[0], x:x + t.shape[1]] = ts
        for k, x0 in enumerate(FOOT_X):
            toes = toe_lines(body, R, x0)
            y = round((0.40 + 0.40 * k) * R)
            masks[0][y:y + toes.shape[0], x:x + toes.shape[1]] = toes
        show("sides", *masks)
        save_png(os.path.join(OUT, "side.png"), sheet(masks, RES, RANGE))
    if "head" in only:
        sc = cfg["scalp"]
        HR = HEAD_RES * FINE
        tiles = [head_sheet(head, head_tone, v, sc["hairline"], sc["head_centre_y"], HR) for v in ("front", "back", "left", "right")]
        # his left ear is painted fainter: it takes the right one's lines, turned over
        h, w = tiles[2][0].shape
        x, y = HX0 + (np.arange(w) + 0.5)[None] / HR, HY1 - (np.arange(h) + 0.5)[:, None] / HR
        ear = np.hypot((x - 0.030) / 0.034, (y - 1.648) / 0.040) < 1
        tiles[2][0][ear] = tiles[3][0][:, ::-1][ear]
        masks = [np.vstack([np.hstack([tiles[0][k], tiles[1][k]]), np.hstack([tiles[2][k], tiles[3][k]])]) for k in range(4)]
        show("head", *masks)
        save_png(os.path.join(OUT, "head.png"), sheet(masks, HEAD_RES, HEAD_RANGE))
    if "robe" in only:
        p = robe_picture(load_grey(os.path.join(CONCEPT, cfg["back_concept"])), cfg, R)
        tones = robe_tones(p, R / 1000)
        if preview:
            save_png(os.path.join(preview, "robe_tones.png"), np.array([0.06, 0.5, 0.78, 0.96])[tones.argmax(-1)][::FINE, ::FINE])
        h, w = p.shape
        save_png(os.path.join(OUT, "robe.png"), tones[:h - h % FINE, :w - w % FINE].reshape(h // FINE, FINE, w // FINE, FINE, 4).mean((1, 3)))


if __name__ == "__main__":
    main()
