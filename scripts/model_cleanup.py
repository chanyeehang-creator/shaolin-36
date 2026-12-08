"""Shaolin 36 model clean-up, step 1: scale the generated character to the stick figure's height and
fit its arms to the stick figure (game/scripts/Mannequin.cs), so the approved poses in poses.csv put
the hands where they were solved to be (grabs, palms on the floor, fist reach).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/model_cleanup.py -- <in.glb> <out.glb>
      [--wrist 0.76]   wrist distance from the body's midline in a T-pose (the stick figure's)
      [--hand 0.20]    hand length, wrist to middle fingertip (0 = keep the generated size)

Each arm is stretched along its length between the shoulder (from 0.24 m out) and the wrist, so the
upper arm and forearm lengthen together and the torso doesn't move; then the hand is scaled about
the wrist. Check the result with scripts/model-gates.bat. Later steps (head swap, budget, rig) follow.
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402

SHOULDER_START = 0.24   # the stretch starts here (zero at the deltoid), so the chest stays put
ARM_MIN_Z = 1.10        # only the raised arms; the feet in a wide stance reach |x| 0.26 near the floor


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"wrist": 0.76, "hand": 0.20}
    pos = []
    i = 0
    while i < len(argv):
        if argv[i] in ("--wrist", "--hand"):
            opts[argv[i][2:]] = float(argv[i + 1])
            i += 2
        else:
            pos.append(os.path.abspath(argv[i]))
            i += 1
    return pos[0], pos[1], opts


def fit_arm(v, side, a, wrist_to, hand_to):
    """side -1 = his right arm (-X), +1 = his left. Moves rows of v in place."""
    out = side * v[:, 0]
    arm_sel = (v[:, 2] > ARM_MIN_Z) & (out > SHOULDER_START)
    w0 = a["wrist_reach"]
    delta = wrist_to - w0
    # wrist centre (y, z) from the slice at the wrist
    ws = arm_sel & (np.abs(out - w0) < 0.006)
    wy, wz = float(v[ws, 1].mean()), float(v[ws, 2].mean())
    t = np.clip((out - SHOULDER_START) / (w0 - SHOULDER_START), 0.0, 1.0)
    v[arm_sel, 0] += side * delta * t[arm_sel]
    if hand_to > 0:
        k = hand_to / a["hand_length"]
        s = np.clip((out - (w0 - 0.02)) / 0.02, 0.0, 1.0)      # blend in over the last 2 cm before the wrist
        f = (1.0 + (k - 1.0) * s)[:, None]
        centre = np.array([side * wrist_to, wy, wz])
        hand = arm_sel & (s > 0)
        v[hand] = centre + (v[hand] - centre) * f[hand]
    return {"wrist_before": w0, "delta": round(delta, 3),
            "hand_scale": round(hand_to / a["hand_length"], 3) if hand_to > 0 else 1.0}


def main():
    src, dst, opts = parse()
    obj, _ = mg.import_model(src)
    mg.normalise(obj, mg.STICK["height"])
    v = mg.verts(obj.data)
    report = {}
    for name, side in (("right", -1), ("left", 1)):
        a = mg.arm(v, side)
        report[name] = fit_arm(v, side, a, opts["wrist"], opts["hand"])
    obj.data.vertices.foreach_set("co", v.astype(np.float32).ravel())
    obj.data.update()
    for name, side in (("right", -1), ("left", 1)):
        a = mg.arm(mg.verts(obj.data), side)
        report[name].update(wrist_after=a["wrist_reach"], fingertip_after=a["fingertip_reach"],
                            hand_after=a["hand_length"], angle_after=a["arm_angle_deg"])
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True, export_image_format="AUTO")
    print("CLEANUP", report)


if __name__ == "__main__":
    main()
