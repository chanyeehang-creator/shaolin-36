"""Shaolin 36: hand forms (fist, palm, claws) on a rigged character, in the hand's own frame.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/hand_forms.py -- <rigged.fbx or assembled.glb> <out_dir> [form ...]

The forms are the game's own sheet, game/data/hands.csv (the game's FighterModel.cs shapes the fingers the
same way). Each form gives, per finger bone, angles in degrees, all measured in the T-pose and about axes
worked out from the skeleton itself (so the same numbers work in Godot or Unity):
  flex   curls the bone toward the palm (about the axis across the knuckles)
  spread (on the knuckle bones only) sets the finger's sideways angle from the hand's long axis, in
         the palm's plane: positive toward the little finger, negative toward the thumb. It is an
         angle to reach, not a turn: the rest splay is measured and taken out first, so a splayed
         finger (the little finger rests 25 degrees out here) curls in its own line, not sideways
  roll   turns it about the hand's long axis, carrying the thumb side under the palm
Bones: Thumb1-3, Index1-3, Middle1-3, Ring1-3, Pinky1-3 (1 = nearest the wrist). Missing = 0.
The thumb is aimed instead: a direction (along, toward the palm, across toward the little finger) in
the same frame, each bone turned the shortest way to it, nearest the wrist first. Mixamo puts the
three thumb bones on one straight line pointing forward and out (0.8, 0.3, -0.52 here), and no stack
of angles about the hand's axes laid it across a fist.
The hand frame: long axis = wrist to the middle finger's knuckle; across = index knuckle to little
finger knuckle; the palm faces down in the T-pose. Angles apply child first, each about its own joint,
so a parent's turn carries its children.

Forms follow the wushu guide (shaolin-wushu-movement, references/db4101-t73-2023.md 5.1); see hands.csv.
Renders the left hand of each form from above, the front, the little-finger side and below, plus a
punch (arm forward) for the fist and a push for the palm.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402
import rig_check as rc  # noqa: E402

FINGERS = ("Index", "Middle", "Ring", "Pinky")
HANDS_CSV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "data", "hands.csv")


def load_forms(path=HANDS_CSV):
    """game/data/hands.csv (the game's own sheet) -> {form: spec}. A finger row gives Finger1 (curl1, spread, 0),
    Finger2 (curl2, 0, 0), Finger3 (curl3, 0, 0); a thumb row gives ThumbN {"aim": (along, palm, across)}."""
    forms = {"rest": {}}
    head = None
    for line in open(path, encoding="utf-8-sig"):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        c = [x.strip() for x in line.rstrip("\n").split(",")]
        if head is None:
            head = {k: i for i, k in enumerate(c)}
            continue
        g = lambda k: c[head[k]] if head[k] < len(c) else ""
        spec = forms.setdefault(g("form"), {})
        finger = g("finger")
        if finger.startswith("thumb"):
            spec[f"Thumb{finger[-1]}"] = {"aim": tuple(float(g(k) or 0) for k in ("along", "palm", "across"))}
        else:
            name = finger.capitalize()
            n = lambda k: int(g(k) or 0)
            spec[f"{name}1"] = (n("curl1"), n("spread"), 0)
            spec[f"{name}2"] = (n("curl2"), 0, 0)
            spec[f"{name}3"] = (n("curl3"), 0, 0)
    return forms


FORMS = load_forms()


def hand_frame(p, side):
    """(long, palm normal, across, flex axis, spread axis, roll axis) in world space, at the T-pose."""
    s = "Left" if side > 0 else "Right"
    mw = p.arm.matrix_world
    g = lambda n: np.array(mw @ p.B(f"{s}{n}").head)
    L = g("HandMiddle1") - g("Hand")
    L /= np.linalg.norm(L)
    A = g("HandPinky1") - g("HandIndex1")
    A -= L * (A @ L)
    A /= np.linalg.norm(A)
    N = np.cross(L, A)
    if N[2] > 0:                     # the palm faces down in the T-pose
        N = -N
    return {"long": L, "palm": N, "across": A,
            "flex": np.cross(L, N),       # turns the long axis toward the palm
            "spread": np.cross(L, A),     # turns it toward the little finger
            "roll": np.cross(N, A)}       # turns the thumb side toward the palm


def turn_world(p, short, axis, deg):
    pb = p.B(short)
    a = p.rot.inverted() @ Vector(axis)
    m = pb.matrix.copy()
    q = m.translation.copy()
    pb.matrix = Matrix.Translation(q) @ Matrix.Rotation(math.radians(deg), 4, a) @ Matrix.Translation(-q) @ m
    bpy.context.view_layer.update()


def aim(p, short, target):
    """Turn a bone (and its children) about its head the shortest way to point at a world direction."""
    pb = p.B(short)
    mw = p.arm.matrix_world
    cur = ((mw @ pb.tail) - (mw @ pb.head)).normalized()
    axis, ang = cur.rotation_difference(Vector(target).normalized()).to_axis_angle()
    if ang > 1e-4:
        turn_world(p, short, tuple(axis), math.degrees(ang))


def apply_form(p, side, form, frame=None):
    fr = frame or hand_frame(p, side)
    s = "Left" if side > 0 else "Right"
    spec = FORMS[form] if isinstance(form, str) else form
    M = np.column_stack([fr["long"], fr["palm"], fr["across"]])
    for j in (1, 2, 3):                                  # aimed bones: nearest the wrist first
        v = spec.get(f"Thumb{j}")
        if isinstance(v, dict) and "aim" in v:
            aim(p, f"{s}HandThumb{j}", M @ np.array(v["aim"], float))
    mw = p.arm.matrix_world
    for f in FINGERS:                                    # line each finger up first (whole finger)
        if f"{f}1" in spec and not isinstance(spec[f"{f}1"], dict):
            b = p.B(f"{s}Hand{f}1")
            d = np.array((mw @ b.tail) - (mw @ b.head))
            rest = math.degrees(math.atan2(d @ fr["across"], d @ fr["long"]))
            turn_world(p, f"{s}Hand{f}1", fr["spread"], spec[f"{f}1"][1] - rest)
    for f in ("Thumb",) + FINGERS:                       # then curl, the fingertip first
        for j in (3, 2, 1):
            v = spec.get(f"{f}{j}", (0, 0, 0))
            if isinstance(v, dict):
                continue
            flex, spread, roll = v
            name = f"{s}Hand{f}{j}"
            if roll:
                turn_world(p, name, fr["roll"], roll)
            if flex:
                turn_world(p, name, fr["flex"], flex)
    return fr


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    src, out = (os.path.abspath(a) for a in argv[:2])
    forms = argv[2:] or list(FORMS)
    os.makedirs(out, exist_ok=True)
    P = lambda n: os.path.join(out, n)
    arm, mesh, _ = rc.load(src)
    skin, head = rc.skin_report(arm, mesh)
    rc.outline_group(mesh, head)
    mg.use_eevee()
    for m in [mesh] + rc.EXTRA:
        if m is not mesh:
            m.vertex_groups.new(name="outline").add(list(range(len(m.data.vertices))), 1.0, "REPLACE")
        mg.set_ink(m, [mg.ink_material(f"ink_{m.name}_{i}", im) for i, im in enumerate(mg.slot_images(m))],
                   mg.outline_material())
    p = rc.Poser(arm)
    p.reset()
    frame = hand_frame(p, +1)
    print("FRAME", json.dumps({k: [round(float(x), 3) for x in v] for k, v in frame.items()}))
    mw = arm.matrix_world
    for form in forms:
        p.reset()
        apply_form(p, +1, form, frame)
        c = np.array(mw @ p.B("LeftHandMiddle1").head) + 0.01 * frame["palm"]
        L, N, A = frame["long"], frame["palm"], frame["across"]
        views = {"top": -N, "front": -A, "pinky": A, "palm": N, "knuckles": L + 0.25 * -N}
        for v, d in views.items():
            d = d / np.linalg.norm(d)
            mg.shoot(P(f"{form}_{v}.png"), 600, tuple(c + 0.9 * d), target=tuple(c), lens=85)
        if form in ("fist", "palm"):
            # the arm straight forward (a punch / a push), seen from the 3/4 front
            p.reset()
            apply_form(p, +1, form, frame)
            if form == "palm":
                turn_world(p, "LeftHand", frame["flex"], -60)      # 立掌-like: wrist cocked back (child first)
            p.turn("LeftArm", "Z", -85)
            w = np.array(mw @ p.B("LeftHand").head)
            mg.shoot(P(f"{form}_strike.png"), 700, (w[0] + 0.55, w[1] - 0.75, w[2] + 0.25),
                     target=tuple(w + np.array([0, -0.06, 0])), lens=85)
    print("FORMS done", forms)


if __name__ == "__main__":
    main()
