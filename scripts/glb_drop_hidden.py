"""Shaolin 36: drop the triangles of one material in a GLB that can't be seen from any direction (a hidden inner layer).

Head 3 (10 Dec 2026) kept part of Hunyuan's inner skin under the crown and round the neck: about 300 triangles a few
millimetres under the outer surface, many of them facing inward. The game never shows them, but its outline pass draws
the back faces of everything pushed out along the normals (ink_outline.gdshader), so where that inner layer lies close
under the skin its outline came through as black shards: a ring of them on the crown seen from above, and more round the
neck (Chan, 11 Dec 2026: "there's still weird black ink").

Under the crown the two layers weave through each other within about 4 mm: about 250 triangles face out, 320 face in.
From each of --dirs directions spread over the sphere a ray is sent from far away toward each triangle's middle, as the
game draws: only that material's own triangles block (the head piece overlaps the body at the neck by design), and only
those facing the ray (back faces are culled, so the skin under an inward-facing triangle shows through it).
- Never seen from either side: hidden: dropped.
- Seen, but only ever from its back, with skin within LAYER behind it: the inner layer poking up through the skin, which
  the game culls and outlines in black (the crown's shards): dropped, and the skin under it shows.
- Seen only from its back with nothing behind: skin wound the wrong way (slivers under the jaw and round the neck's rim),
  culled (a hole) and outlined in black: its winding is turned round (--flip 1, default).
Its triangles are rewritten; everything else in the file stays byte for byte, and the vertices stay (unused ones are
harmless).

Usage (Blender's Python, for mathutils):
  blender -b -P scripts/glb_drop_hidden.py -- <in.glb> <material name> <out.glb> [--dirs 96] [--flip 1] [--report r.json]
"""
import json
import math
import struct
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src, material, dst = argv[:3]
opts = {"dirs": "96", "flip": "1", "report": ""}
i = 3
while i < len(argv):
    opts[argv[i][2:]] = argv[i + 1]
    i += 2
n_dirs, flip = int(opts["dirs"]), opts["flip"] == "1"
LAYER = 0.004        # skin this close behind a back-only triangle makes it a doubled layer

data = open(src, "rb").read()
magic, version, _ = struct.unpack_from("<III", data, 0)
jlen, _ = struct.unpack_from("<II", data, 12)
doc = json.loads(data[20:20 + jlen])
off = 20 + jlen
blen, _ = struct.unpack_from("<II", data, off)
binary = bytearray(data[off + 8:off + 8 + blen])

COMP = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
SIZE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def read(acc_i):
    acc = doc["accessors"][acc_i]
    view = doc["bufferViews"][acc["bufferView"]]
    dt = np.dtype(COMP[acc["componentType"]])
    n, k = acc["count"], SIZE[acc["type"]]
    start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    stride = view.get("byteStride", dt.itemsize * k)
    raw = np.frombuffer(bytes(binary[start:start + stride * (n - 1) + dt.itemsize * k]), np.uint8)
    rows = np.lib.stride_tricks.as_strided(raw, shape=(n, dt.itemsize * k), strides=(stride, 1))
    return rows.copy().view(dt).reshape(n, k)


mat_index = next(i for i, m in enumerate(doc["materials"]) if m.get("name") == material)
found = [(mi, pi, p) for mi, m in enumerate(doc["meshes"]) for pi, p in enumerate(m["primitives"]) if p.get("material") == mat_index]
if len(found) != 1:
    raise SystemExit(f"{len(found)} primitives use {material}")
mesh_i, prim_i, prim = found[0]
pos = read(prim["attributes"]["POSITION"]).astype(np.float64)
idx_acc = doc["accessors"][prim["indices"]]
tri = read(prim["indices"]).reshape(-1, 3).astype(np.int64)

# the piece is open where it joins the rest (the head's neck end): in the game the body closes it, so a flat cap across
# that rim (its middle height, 90% of its radius) blocks rays from below, up the neck tube, to the inside of the crown
# the open edge: edges only one triangle uses, with the corners merged by position (glTF splits them at UV seams)
_, weld = np.unique(np.round(pos, 5), axis=0, return_inverse=True)
weld = weld.ravel()
edges = {}
for t in tri:
    for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
        k = (min(weld[a], weld[b]), max(weld[a], weld[b]))
        edges[k] = edges.get(k, 0) + 1
rim = sorted({v for k, c in edges.items() if c == 1 for v in k})
first = {}
for i, w in enumerate(weld):
    first.setdefault(w, i)
rim_pts = pos[[first[w] for w in rim]] if rim else pos[:1]
bottom = pos[np.unique(tri)][:, 1].min()
ring = rim_pts[rim_pts[:, 1] < bottom + 0.05]                      # the neck end's rim, not any small hole elsewhere
cap_c = ring.mean(0)
cap_r = float(np.percentile(np.linalg.norm((ring - cap_c)[:, [0, 2]], axis=1), 90))
cap_h = float(np.median(ring[:, 1]))
cap_pts = [Vector((cap_c[0], cap_h, cap_c[2]))] + [
    Vector((cap_c[0] + cap_r * math.cos(a), cap_h, cap_c[2] + cap_r * math.sin(a))) for a in np.linspace(0, 2 * math.pi, 33)[:-1]]
n_pos = len(pos)
cap_tris = [(n_pos, n_pos + 1 + i, n_pos + 1 + (i + 1) % 32) for i in range(32)]
bvh = BVHTree.FromPolygons([Vector(p) for p in pos] + cap_pts, [tuple(int(x) for x in t) for t in tri] + cap_tris,
                           all_triangles=True)
centre = pos[np.unique(tri)].mean(0)
radius = float(np.linalg.norm(pos[np.unique(tri)] - centre, axis=1).max())
# directions spread evenly over the sphere (a Fibonacci spiral)
k = np.arange(n_dirs) + 0.5
phi = np.arccos(1 - 2 * k / n_dirs)
theta = math.pi * (1 + 5 ** 0.5) * k
dirs = np.column_stack([np.cos(theta) * np.sin(phi), np.sin(theta) * np.sin(phi), np.cos(phi)])

mids = pos[tri].mean(1)
wind = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])
wind /= np.linalg.norm(wind, axis=1, keepdims=True) + 1e-12


def first_front(o, d, reach, skip=-1):
    """The first triangle facing back along the ray o + s(-d) (a camera at +d sees its front), as the game draws: back
    faces are culled, so they don't block. Returns (index, distance) or (None, None)."""
    o = Vector(o)
    ray = Vector(-d)
    gone = 0.0
    for _ in range(12):
        hit = bvh.ray_cast(o, ray, reach - gone)
        if hit[0] is None:
            return None, None
        gone += hit[3]
        if hit[2] >= len(tri):                     # the cap across the open end: always blocks
            return hit[2], gone
        if hit[2] != skip and wind[hit[2]] @ d > 0:
            return hit[2], gone
        o = hit[0] + ray * 1e-6
        gone += 1e-6
    return None, None


seen_front = np.zeros(len(tri), bool)
seen_back = np.zeros(len(tri), bool)
back_from = {}
for t in range(len(tri)):
    m = mids[t]
    faces = wind[t] @ dirs.T
    for d, f in zip(dirs, faces):
        start = m + d * (2.5 * radius)
        if f > 0:                                   # facing this camera: seen if nothing drawn lies in front
            j, _ = first_front(start, d, 4 * radius)
            if j == t:
                seen_front[t] = True
                break
        else:                                       # its back to this camera: does the camera's ray reach it?
            j, dist = first_front(start, d, 4 * radius)
            to_t = float(np.linalg.norm(start - m))
            if j is None or dist > to_t - 1e-6:
                seen_back[t] = True
                back_from.setdefault(t, d)
hidden = ~(seen_front | seen_back)
# seen only from its back (culled in the game, but its outline is drawn): with drawn skin within LAYER behind it, it is
# the inner layer: dropped; with nothing behind, it is skin wound the wrong way: turned round (--flip 1)
doubled = np.zeros(len(tri), bool)
for t, d in back_from.items():
    if seen_front[t]:
        continue
    j, dist = first_front(mids[t] - d * 1e-5, d, LAYER, skip=t)
    doubled[t] = j is not None
backonly = seen_back & ~seen_front
drop = hidden | (backonly & doubled)
turned = backonly & ~doubled if flip else np.zeros(len(tri), bool)
seen = ~drop
tri[turned] = tri[turned][:, [0, 2, 1]]

# report by height (glTF is Y up) and how many face inward
up = pos[:, 1]
bands = {}
for lo_, hi_ in ((1.73, 1.80), (1.69, 1.73), (1.62, 1.69), (1.53, 1.62)):
    s = (mids[:, 1] >= lo_) & (mids[:, 1] < hi_)
    bands[f"{lo_}-{hi_}"] = {"triangles": int(s.sum()), "hidden": int((s & hidden).sum()), "poking": int((s & backonly & doubled).sum()), "turned": int((s & turned).sum())}
rec = {"cap": {"height": round(cap_h, 3), "radius": round(cap_r, 3), "rim_points": len(ring), "rim_height_range": [round(float(ring[:, 1].min()), 3), round(float(ring[:, 1].max()), 3)]}, "material": material, "triangles": int(len(tri)), "hidden": int(hidden.sum()), "poking": int((backonly & doubled).sum()), "turned": int(turned.sum()), "by_height_m": bands,
       "directions": n_dirs}

keep = tri[seen].astype(np.dtype(COMP[idx_acc["componentType"]]))
view = doc["bufferViews"][idx_acc["bufferView"]]
start = view.get("byteOffset", 0) + idx_acc.get("byteOffset", 0)
new = keep.tobytes()
binary[start:start + len(new)] = new
idx_acc["count"] = int(keep.size)
if "min" in idx_acc:
    idx_acc["min"], idx_acc["max"] = [int(keep.min())], [int(keep.max())]

js = json.dumps(doc, separators=(",", ":")).encode("utf-8")
js += b" " * ((-len(js)) % 4)
binary += b"\0" * ((-len(binary)) % 4)
out = struct.pack("<III", magic, version, 12 + 8 + len(js) + 8 + len(binary))
out += struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(binary), 0x004E4942) + bytes(binary)
open(dst, "wb").write(out)
if opts["report"]:
    json.dump(rec, open(opts["report"], "w"), indent=1)
print("HIDDEN " + json.dumps(rec))
