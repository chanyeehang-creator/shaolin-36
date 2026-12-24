"""Shaolin 36: rounds the enemies' facets, as hero_round.py the hero's (Chan, 2026-12-24).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/enemy_round.py -- [easy medium boss thin]

Splits the long edges of their skulls, bodies and limbs at a point set out onto the curve between their ends. Every point they had
stays where it was, with its bones. Left alone: hands, feet, and the cloth that swings (sleeves, the master's robe: whatever hangs
from a bone that isn't Mixamo's). Edits game/art/characters/enemy_<which>/enemy_<which>.glb in place, once.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_round  # noqa: E402
import hero_sheets as hs  # noqa: E402

HEAD_LONG, BODY_LONG, FEET_Y = 0.011, 0.034, 0.11   # metres: an edge longer than this is split; below that height none is
PASSES = 2


def bending(a):
    """The way the surface bends to at each point: the mean over the points that share its place, so a painted seam or a crease
    doesn't open; and whether they agree enough to bend at all."""
    _, same = np.unique(np.round(a["POSITION"].astype(float), 5), axis=0, return_inverse=True)
    same = same.ravel()
    n = a["NORMAL"].astype(float)
    total = np.zeros((same.max() + 1, 3))
    np.add.at(total, same, n)
    mean = total / np.maximum(np.linalg.norm(total, axis=1, keepdims=True), 1e-9)
    worst = np.ones(len(total))
    np.minimum.at(worst, same, (n * mean[same]).sum(1))
    return mean[same], worst[same] > 0.75, same


def main():
    asked = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for which in ("easy", "medium", "boss", "thin", "skillful"):
        if asked and which not in asked:
            continue
        path = os.path.join(hs.ROOT, "game", "art", "characters", f"enemy_{which}", f"enemy_{which}.glb")
        m = hs.Model(path)
        if m.j["asset"].get("extras", {}).get("rounded"):
            print(f"{which}: rounded already")
            continue
        bones = np.array(m.joints)
        still = np.array([b.startswith("mixamorig:") and "Hand" not in b and "Foot" not in b and "Toe" not in b for b in bones])
        q = m.j["meshes"][0]["primitives"][0]
        data = {i: m._read(i).copy() for i in range(len(m.j["accessors"]))}
        a, faces = {name: data[i] for name, i in q["attributes"].items()}, data[q["indices"]].reshape(-1, 3).astype(int)
        was = len(faces)
        for _ in range(PASSES):
            mean, agree, same = bending(a)
            moving = ((a["WEIGHTS_0"] > 0.02) & ~still[a["JOINTS_0"].astype(int)]).any(1)
            held = np.zeros(same.max() + 1, bool)
            np.logical_or.at(held, same, moving)
            free = ~held[same]
            head = np.isin(bones[a["JOINTS_0"][np.arange(len(same)), a["WEIGHTS_0"].argmax(1)].astype(int)], ["mixamorig:Head", "mixamorig:Neck"])
            on_head = np.zeros(same.max() + 1, bool)
            np.logical_or.at(on_head, same, head)
            head = on_head[same]

            def rule(p, i, k, length):
                return free[i] & free[k] & (length > np.where(head[i] & head[k], HEAD_LONG, BODY_LONG)) & (np.minimum(p[i, 1], p[k, 1]) > FEET_Y)

            a, faces = hero_round.split(a, faces, rule, np.where(agree[:, None], mean, 0))
        for name, i in q["attributes"].items():
            assert (a[name][:len(data[i])] == data[i]).all()     # every point they had, as it was
            data[i] = a[name]
        data[q["indices"]] = faces.reshape(-1, 1)
        hero_round.write(m, data, path)
        print(f"{which}: {was} -> {len(faces)} triangles")


if __name__ == "__main__":
    main()
