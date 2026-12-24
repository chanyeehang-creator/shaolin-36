"""Shaolin 36: rounds 智诛's facets (Chan, 2026-12-24: rounder shapes, his foundation untouched).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/hero_round.py

Splits the long edges of his body and skull at a new point between their ends, set out onto the curve the surface already shades
as (PN triangles), so his outline bends instead of turning corners. Every point he had stays where it was, with its bones and
paint; the new ones share their two neighbours'. Left alone: his face, hands and feet (short edges), robe and sash tails.
Edits game/art/characters/zhizhu/zhizhu.glb in place, once: it refuses a model it has already rounded (git has the one before).
"""
import json
import os
import struct
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_sheets as hs  # noqa: E402

GLB = os.path.join(hs.HERO, "zhizhu.glb")
LONG = {0: 0.022, 1: 0.009}      # metres: an edge longer than this is split (the body, the head)
FACE_Z, FEET_Y = 0.045, 0.11     # in front of this on the head, below this on the body: as it was
BULGE = 0.10                     # a new point goes out from the straight edge at most this share of its length
PASSES = 2


def long_edges(head):
    """Which of the hero's edges to split: by their ends and length."""
    def rule(p, i, k, length):
        return (length > LONG[int(head)]) & ((np.maximum(p[i, 2], p[k, 2]) < FACE_Z) if head else (np.minimum(p[i, 1], p[k, 1]) > FEET_Y))
    return rule


def split(a, faces, rule, normal=None):
    """One pass: a's arrays with the new points added, and the new faces. rule: which edges; normal: the way the surface bends to at
    each point, if not the way it is shaded."""
    p, n = a["POSITION"].astype(float), (a["NORMAL"] if normal is None else normal).astype(float)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    # which edges, by where their ends are: a painted seam's two sides must split alike
    _, same = np.unique(np.round(p, 5), axis=0, return_inverse=True)
    same = same.ravel()
    e = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    lo = np.where((e[:, 0] < e[:, 1])[:, None], e, e[:, ::-1])
    edges, back = np.unique(lo, axis=0, return_inverse=True)
    back = back.ravel()
    key = np.sort(same[edges], 1)
    _, shared, times = np.unique(np.sort(same[e], 1), axis=0, return_inverse=True, return_counts=True)
    rim = np.zeros(len(edges), bool)
    rim[back] = times[shared.ravel()] == 1                       # (the open edge of a piece: split straight, no gap to the next)
    i, k = edges.T
    d = p[k] - p[i]
    length = np.linalg.norm(d, axis=1)
    cut = rule(p, i, k, length) & (key[:, 0] != key[:, 1])
    out = -0.125 * ((d * n[i]).sum(1)[:, None] * n[i] - (d * n[k]).sum(1)[:, None] * n[k])
    size = np.linalg.norm(out, axis=1)
    out *= np.minimum(1, BULGE * length / np.maximum(size, 1e-12))[:, None]
    out[rim] = 0
    i, k, out = i[cut], k[cut], out[cut]
    new = {name: (v[i].astype(float) + v[k]) / 2 for name, v in a.items() if name not in ("JOINTS_0", "WEIGHTS_0")}
    # (the second UV is a mark, the head or not, never something between: one end's)
    mark = lambda u: (u[:, 0] <= 0) | (u[:, 0] >= 0.99)
    u, v = a["TEXCOORD_1"][i], a["TEXCOORD_1"][k]
    new["TEXCOORD_1"] = np.where((mark(u) | mark(v))[:, None], u, new["TEXCOORD_1"])
    new["POSITION"] += out
    new["NORMAL"] /= np.maximum(np.linalg.norm(new["NORMAL"], axis=1, keepdims=True), 1e-9)
    # the bones: both ends' together, the four strongest
    j8, w8 = np.concatenate([a["JOINTS_0"][i], a["JOINTS_0"][k]], 1).astype(int), np.concatenate([a["WEIGHTS_0"][i], a["WEIGHTS_0"][k]], 1).astype(float)
    for c in range(7):
        for f in range(c + 1, 8):
            hit = j8[:, c] == j8[:, f]
            w8[hit, c] += w8[hit, f]
            w8[hit, f] = 0
    best = np.argsort(-w8, 1, kind="stable")[:, :4]
    w = np.take_along_axis(w8, best, 1)
    new["WEIGHTS_0"], new["JOINTS_0"] = w / w.sum(1, keepdims=True), np.take_along_axis(j8, best, 1) * (w > 0)
    at = np.full(len(edges), -1)
    at[cut] = len(p) + np.arange(cut.sum())
    m = at[back].reshape(3, -1).T                                # each face's new points: on its edges 01, 12, 20
    faces_out = []
    for (a0, b0, c0), (x, y, z) in zip(faces.tolist(), m.tolist()):
        r = 0
        while r < 3 and not ((x >= 0, y >= 0, z >= 0) in ((False,) * 3, (True,) * 3, (True, False, False), (True, True, False))):
            a0, b0, c0, x, y, z = b0, c0, a0, y, z, x
            r += 1
        if x < 0:
            faces_out.append((a0, b0, c0))
        elif y < 0:
            faces_out += [(a0, x, c0), (x, b0, c0)]
        elif z < 0:
            faces_out += [(x, b0, y), (a0, x, y), (a0, y, c0)]
        else:
            faces_out += [(a0, x, z), (x, b0, y), (z, y, c0), (x, y, z)]
    return {name: np.concatenate([v, new[name].astype(v.dtype)]) for name, v in a.items()}, np.array(faces_out)


def write(m, data, path):
    """The model's file again with its accessors' new contents, one after another, its pictures as they were."""
    out, views = bytearray(), []

    def put(raw, **more):
        while len(out) % 4:
            out.append(0)
        views.append({"buffer": 0, "byteOffset": len(out), "byteLength": len(raw), **more})
        out.extend(raw)
        return len(views) - 1

    old = m.j["bufferViews"]
    for i, acc in enumerate(m.j["accessors"]):
        v = data[i]
        if acc["type"] == "SCALAR" and len(v) != acc["count"]:
            acc["componentType"] = 5125
        raw = np.ascontiguousarray(v.astype(hs.KIND[acc["componentType"]])).tobytes()
        target = old[acc["bufferView"]].get("target")
        acc["count"], acc["bufferView"] = len(v), put(raw, **({"target": target} if target else {}))
        acc.pop("byteOffset", None)
        if "min" in acc:
            acc["min"], acc["max"] = [float(x) for x in v.min(0)], [float(x) for x in v.max(0)]
    for img in m.j.get("images", []):
        v = old[img["bufferView"]]
        img["bufferView"] = put(m.b[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
    while len(out) % 4:
        out.append(0)
    m.j["bufferViews"], m.j["buffers"] = views, [{"byteLength": len(out)}]
    m.j["asset"].setdefault("extras", {})["rounded"] = True
    text = json.dumps(m.j, separators=(",", ":"), ensure_ascii=False).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(text) + len(out)) + struct.pack("<II", len(text), 0x4E4F534A) + text
                + struct.pack("<II", len(out), 0x004E4942) + bytes(out))


def main():
    m = hs.Model(GLB)
    if m.j["asset"].get("extras", {}).get("rounded"):
        sys.exit("hero_round: this model is rounded already")
    data = {i: m._read(i).copy() for i in range(len(m.j["accessors"]))}
    for k, q in enumerate(m.j["meshes"][0]["primitives"]):
        a = {name: data[i] for name, i in q["attributes"].items()}
        faces = data[q["indices"]].reshape(-1, 3).astype(int)
        was = len(faces)
        for _ in range(PASSES):
            a, faces = split(a, faces, long_edges(k == 1))
        for name, i in q["attributes"].items():
            assert (a[name][:len(data[i])] == data[i]).all()     # every point he had, as it was
            data[i] = a[name]
        data[q["indices"]] = faces.reshape(-1, 1)
        print(f"part {k}: {was} -> {len(faces)} triangles")
    write(m, data, GLB)


if __name__ == "__main__":
    main()
