"""Shaolin 36: check a rigged character (e.g. Mixamo's auto-rig) and pose it in the ink look.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/rig_check.py -- <rigged.fbx or assembled.glb> <out_dir>

Writes rig.json (bones, skinning, the head piece's bones) and renders a few test poses in the ink
preview: the rest T-pose, fists at the hips with the head turned, a front kick, a horse stance
with a punch, both arms down, and one arm overhead with a guard, plus close-ups of the neck join and
a fist. The poses are set bone by bone in the T-pose frame (children first, then parents), so no
animation file is needed. Sleeve chains (enemy_assemble.py --sleeves) are hung as the game hangs them.
Mixamo's 65-bone skeleton is assumed (mixamorig:Hips ... LeftHandIndex1-4); any prefix works.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import head_swap as hs  # noqa: E402
import model_gates as mg  # noqa: E402

FINGERS = ("Index", "Middle", "Ring", "Pinky")
HEAD_OUTLINE = 0.84      # head_swap's head scale: the head's outline width (see game_model.py)


EXTRA = []      # other meshes on the rig (the sash strips of an assembled file)
HANG_UP_KEEP = 0.5   # a sleeve on an arm pointing straight up keeps half its own turn (see Poser.hang; FighterModel)


def load(path):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    # skinned meshes only (Blender's glTF importer adds an icosphere to draw bones with)
    meshes = sorted((o for o in bpy.data.objects if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)),
                    key=lambda o: -len(o.data.vertices))
    mesh = meshes[0]
    EXTRA[:] = meshes[1:]
    actions = [o.animation_data.action.name for o in [arm] + meshes if o.animation_data and o.animation_data.action]
    # Mixamo's download carries a one-frame T-pose take; left on, it overwrites every pose at render
    for o in [arm] + meshes:
        o.animation_data_clear()
    return arm, mesh, actions


def bone_finder(arm):
    names = {b.name.split(":")[-1]: b.name for b in arm.pose.bones}
    return lambda short: arm.pose.bones[names[short]]


def world_verts(mesh):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(dg)
    me = ev.to_mesh()
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    ev.to_mesh_clear()
    co = co.reshape(-1, 3).astype(np.float64)
    m = np.array(mesh.matrix_world)
    return co @ m[:3, :3].T + m[:3, 3]


def skin_report(arm, mesh):
    me = mesh.data
    bones = {b.name for b in arm.data.bones}
    gi = {g.index: g.name for g in mesh.vertex_groups}
    n = len(me.vertices)
    top = np.full(n, -1)
    topw = np.zeros(n)
    count = np.zeros(n, int)
    for v in me.vertices:
        for g in v.groups:
            if gi.get(g.group) in bones and g.weight > 1e-4:
                count[v.index] += 1
                if g.weight > topw[v.index]:
                    topw[v.index], top[v.index] = g.weight, g.group
    lab = hs.part_labels(me)
    sizes = np.bincount(lab)
    v = np.array([vx.co[:] for vx in me.vertices])
    pieces = [i for i in np.flatnonzero(sizes) if i != np.argmax(sizes)]
    # the head: of the pieces other than the body, the one reaching highest (mesh space: Y or Z up)
    up = 2 if np.ptp(v[:, 2]) > np.ptp(v[:, 1]) else 1
    head_label = max(pieces, key=lambda i: v[lab == i, up].max()) if pieces else None
    head = lab == head_label if head_label is not None else np.zeros(n, bool)
    head_bones = {}
    for g, c in zip(*np.unique(top[head], return_counts=True)):
        head_bones[gi.get(int(g), "none").split(":")[-1]] = int(c)
    return {
        "bones": len(arm.data.bones),
        "finger_bones": sum(1 for b in arm.data.bones if any(f in b.name for f in FINGERS + ("Thumb",))),
        "vertices": n, "unweighted_vertices": int((count == 0).sum()),
        "max_bones_per_vertex": int(count.max()), "pieces": int((sizes > 0).sum()),
        "head_piece_vertices": int(head.sum()), "head_piece_main_bone": head_bones,
    }, head


def outline_group(mesh, head):
    vg = mesh.vertex_groups.new(name="outline")
    vg.add(np.flatnonzero(~head).tolist(), 1.0, "REPLACE")
    vg.add(np.flatnonzero(head).tolist(), HEAD_OUTLINE, "REPLACE")


# ---------------------------------------------------------------- posing in the T-pose frame

class Poser:
    def __init__(self, arm):
        self.arm = arm
        self.B = bone_finder(arm)
        self.rot = arm.matrix_world.to_quaternion()

    def reset(self):
        for pb in self.arm.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()

    def turn(self, short, axis, deg, side=+1):
        """Rotate a bone (and its children) about a world axis through its head. side=-1 mirrors the
        angle for his right side (rotations about Y and Z flip in a left-right mirror; X doesn't)."""
        if side < 0 and axis in ("Y", "Z"):
            deg = -deg
        pb = self.B(short)
        a = self.rot.inverted() @ Vector({"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}[axis])
        m = pb.matrix.copy()
        p = m.translation.copy()
        pb.matrix = Matrix.Translation(p) @ Matrix.Rotation(math.radians(deg), 4, a) @ Matrix.Translation(-p) @ m
        bpy.context.view_layer.update()

    def hang(self):
        """Wide sleeves' chains (SleeveL0_1 ..., enemy_assemble.py) turned at their root, the shortest way, to hang
        down from where they hang on the arm, as the game does before swinging them (FighterModel.HangSleeves). With the
        arm bone it hangs from pointing up, the chain keeps up to HANG_UP_KEEP of its own turn, so a raised arm's sleeve
        falls off the arm outward instead of straight down along it."""
        mw = self.arm.matrix_world
        down = Vector((0, 0, -1))
        for pb in self.arm.pose.bones:
            short = pb.name.split(":")[-1]
            if not (short.startswith("Sleeve") and short.endswith("_1")):
                continue
            d = ((mw @ pb.tail) - (mw @ pb.head)).normalized()
            par = pb.parent
            up = max(0.0, ((mw @ par.tail) - (mw @ par.head)).normalized().z)
            axis, ang = d.rotation_difference(down).to_axis_angle()
            ang *= 1 - HANG_UP_KEEP * up
            if ang < 1e-5:
                continue
            a = self.rot.inverted() @ axis
            m = pb.matrix.copy()
            p = m.translation.copy()
            pb.matrix = Matrix.Translation(p) @ Matrix.Rotation(ang, 4, a) @ Matrix.Translation(-p) @ m
            bpy.context.view_layer.update()

    def lift(self, short, dz):
        pb = self.B(short)
        mw = self.arm.matrix_world
        m = pb.matrix.copy()
        m.translation = mw.inverted() @ (mw @ m.translation + Vector((0, 0, dz)))
        pb.matrix = m
        bpy.context.view_layer.update()

    def length(self, short):
        b = self.B(short).bone
        mw = self.arm.matrix_world
        return ((mw @ b.tail_local) - (mw @ b.head_local)).length

    def fist(self, side):
        """平拳, from hand_forms.py (the hand's own frame, so it is right on either hand)."""
        import hand_forms
        try:
            hand_forms.apply_form(self, side, "fist")
        except KeyError as e:               # a rig without all the finger bones (Mixamo's smaller skeletons)
            print("FIST skipped: no bone", e)

    def chamber(self, side):
        """Fist at the hip: forearm forward, upper arm down by the side."""
        s = "Left" if side > 0 else "Right"
        self.fist(side)
        self.turn(f"{s}ForeArm", "Z", -90, side)
        self.turn(f"{s}Arm", "Y", 75, side)

    def punch(self, side):
        s = "Left" if side > 0 else "Right"
        self.fist(side)
        self.turn(f"{s}Arm", "Z", -85, side)
        self.turn(f"{s}Arm", "Y", 8, side)


def pose(p, name):
    p.reset()
    if name == "rest":
        return
    if name == "fists_head_turn":
        p.chamber(+1)
        p.chamber(-1)
        p.turn("Head", "Z", 30)
        p.turn("Neck", "X", -8)
    elif name == "front_kick":
        p.turn("RightLeg", "X", 10)
        p.turn("RightUpLeg", "X", -85)
        for c in range(9):                      # the sash strips (if any) swing forward with the kick
            try:
                p.turn(f"Strip{c}_1", "X", -30)
                p.turn(f"Strip{c}_2", "X", -10)
            except KeyError:
                break
        p.turn("Spine", "X", 8)
        p.punch(+1)
        p.chamber(-1)
    elif name == "horse_punch":
        knee = 75
        for side in (+1, -1):
            s = "Left" if side > 0 else "Right"
            p.turn(f"{s}Leg", "X", knee)
            p.turn(f"{s}UpLeg", "X", -knee)
            p.turn(f"{s}UpLeg", "Y", 12, side)
        p.lift("Hips", -p.length("LeftUpLeg") * (1 - math.cos(math.radians(knee))))
        p.punch(+1)
        p.chamber(-1)
        p.turn("Head", "Z", 20)
    elif name == "arms_down":                   # standing at ease: both arms down by the sides
        for side in (+1, -1):
            s = "Left" if side > 0 else "Right"
            p.turn(f"{s}Arm", "Y", 80, side)
            p.turn(f"{s}Arm", "Z", -10, side)
    elif name == "overhead_guard":              # 铁砂掌's raised hand on the right, a guard on the left
        p.turn("RightArm", "Y", -75, -1)
        p.turn("RightForeArm", "Y", -20, -1)
        p.turn("LeftArm", "Y", 35)
        p.turn("LeftArm", "Z", -60)
        p.turn("LeftForeArm", "Z", -70)
        p.turn("Head", "Z", 15)
    p.hang()


POSES = ("rest", "fists_head_turn", "front_kick", "horse_punch", "arms_down", "overhead_guard")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    src, out = (os.path.abspath(a) for a in argv[:2])
    os.makedirs(out, exist_ok=True)
    P = lambda n: os.path.join(out, n)
    arm, mesh, actions = load(src)
    v = world_verts(mesh)
    rec = {"file": os.path.basename(src), "height_m": round(float(v[:, 2].max() - v[:, 2].min()), 3),
           "feet_z": round(float(v[:, 2].min()), 3),
           "armature_scale": [round(x, 4) for x in arm.matrix_world.to_scale()],
           "actions_cleared": actions,
           "modifiers": [m.type for m in mesh.modifiers]}
    skin, head = skin_report(arm, mesh)
    rec.update(skin)
    print("RIG", json.dumps(rec))
    with open(P("rig.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)

    outline_group(mesh, head)
    mg.use_eevee()
    for m in [mesh] + EXTRA:
        if m is not mesh:
            m.vertex_groups.new(name="outline").add(list(range(len(m.data.vertices))), 1.0, "REPLACE")
        mg.set_ink(m, [mg.ink_material(f"ink_tones_{m.name}_{i}", im) for i, im in enumerate(mg.slot_images(m))],
                   mg.outline_material())
    rec["extra_meshes"] = [m.name for m in EXTRA]
    p = Poser(arm)
    H = 1.79
    three_q = dict(loc=(2.4, -4.4, 1.55), target=(0, 0, 0.93), lens=85)
    rest = world_verts(mesh)
    moved = {}
    for name in POSES:
        pose(p, name)
        moved[name] = round(float(np.linalg.norm(world_verts(mesh) - rest, axis=1).max()), 3)
        mg.shoot(P(f"pose_{name}_front.png"), 900, (0, -10, 0.5 * H), rot=(90, 0, 0), ortho=1.12 * H)
        mg.shoot(P(f"pose_{name}_34.png"), 900, three_q["loc"], target=three_q["target"], lens=85)
        if name == "fists_head_turn":
            hz = H - 0.125
            mg.shoot(P("close_neck_34.png"), 700, (0.43, -0.72, hz + 0.08), target=(0, 0.02, hz - 0.01), lens=85)
            mg.shoot(P("close_neck_back.png"), 700, (0, 10, hz), rot=(90, 0, 180), ortho=0.36)
            hand = p.arm.matrix_world @ p.B("LeftHand").head
            mg.shoot(P("close_fist.png"), 700, (hand.x + 0.9, hand.y - 1.6, hand.z + 0.2),
                     target=(hand.x, hand.y - 0.05, hand.z - 0.02), lens=85)
    print("POSES moved_m", json.dumps(moved))
    rec["poses_max_vertex_move_m"] = moved
    with open(P("rig.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)


if __name__ == "__main__":
    main()
