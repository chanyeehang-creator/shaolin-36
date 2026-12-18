"""Reads a Mixamo clip (FBX) in Blender and writes every frame's joint positions and turns to JSON, for mixamo_keys.py.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/mixamo_dump.py -- art-source/mixamo/getting_up_2.fbx art-source/mixamo/work/getting_up_2.json

The game never plays the clip: mixamo_keys.py turns a few chosen frames into poses.csv keys (Mixamo's clips may be used in the
game, but the raw files may not be shared, so they stay in art-source/, which git ignores).
Positions are world metres (Blender: Z up). For each joint: its head position per frame; for the frame bones (hips, spine,
head, hands) also the 3x3 world turn from the rest pose (posed x rest^-1), so the converter needs no bone axis conventions.
"""
import json
import os
import sys

import bpy

JOINTS = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "HeadTop_End",
          "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "LeftHandMiddle1",
          "RightShoulder", "RightArm", "RightForeArm", "RightHand", "RightHandMiddle1",
          "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase", "LeftToe_End",
          "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase", "RightToe_End"]
TURNED = ["Hips", "Spine2", "Head", "LeftHand", "RightHand"]


def rot3(m):
    """The 3x3 turn of a 4x4 matrix, scale taken out (Mixamo armatures are scaled 0.01)."""
    r = m.to_3x3()
    r.normalize()
    return r


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    src, out = (os.path.abspath(a) for a in argv[:2])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    names = {b.name.split(":")[-1]: b.name for b in arm.data.bones}
    missing = [j for j in JOINTS if j not in names]
    if missing:
        print("missing bones:", missing)
    act = arm.animation_data.action if arm.animation_data else None
    start, end = (int(act.frame_range[0]), int(act.frame_range[1])) if act else (1, 1)
    scene = bpy.context.scene
    fps = scene.render.fps / scene.render.fps_base
    mw = arm.matrix_world
    rest = {"pos": {}, "rot": {}}
    for j in JOINTS:
        if j not in names:
            continue
        b = arm.data.bones[names[j]]
        rest["pos"][j] = list(mw @ b.head_local)
        if j in TURNED:
            rest["rot"][j] = [list(r) for r in rot3(mw @ b.matrix_local)]
    frames = []
    for fr in range(start, end + 1):
        scene.frame_set(fr)
        pos, rot = {}, {}
        for j in JOINTS:
            if j not in names:
                continue
            pb = arm.pose.bones[names[j]]
            m = mw @ pb.matrix
            pos[j] = list(m.translation)
            if j in TURNED:
                r = rot3(m) @ rot3(mw @ arm.data.bones[names[j]].matrix_local).inverted()
                rot[j] = [list(row) for row in r]
        frames.append({"frame": fr, "pos": pos, "rot": rot})
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8") as f:
        json.dump({"source": os.path.basename(src), "fps": fps, "start": start, "end": end, "rest": rest, "frames": frames}, f)
    print(f"wrote {out}: {len(frames)} frames at {fps} fps")


main()
