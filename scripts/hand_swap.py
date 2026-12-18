"""Shaolin 36: replace a character's hands with a clean donor hand, joined up the forearm.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/hand_swap.py -- <body.glb> <checks_dir> [--scale 1.0] [--thick 1.3]
  (a preview: the body with the new hands, close-ups in the ink look)

Used by game_model.py (through head_swap.build's body hook) on the full-detail body, before the head
is joined. Hunyuan's hands came out boxy and fused, and the game version's reduction left about 230
points per hand, so fists and palms looked wrong. The donor is the realistic hand from Blender
Studio's Human Base Meshes (CC0, v1.4.1), at its base level: 820 clean four-sided faces whose rings
at the knuckles bend well.

1. His arm: the wrist (the narrowest cross-section, model_gates.arm), the forearm's axis and centre
   line (fitted through 1 cm slices of the forearm), and the hand length.
2. The donor hand: turned so it points along his forearm, palm down, thumb forward (Mixamo's
   T-pose), mirrored for his left hand, scaled to his hand length (both hands the same size) and
   placed with its wrist on his wrist.
3. The join sits SEAM_BACK up the forearm from the wrist, away from the bend: his arm is cut there,
   the donor's forearm stub reaches OVERLAP past the cut, and over the stub (up to the wrist) the
   donor is scaled per direction to sit INSET inside his forearm's surface at the cut, fading to its
   own shape at the wrist (head_swap's neck method).
4. The hands get his skin colour (the median of his forearm's texture near the wrist) as a tiny
   texture in their own material, `hand_skin`, so the ink look reads them like his skin.
"""
import json
import os
import sys

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import head_swap as hs  # noqa: E402
import model_gates as mg  # noqa: E402

DONOR = "D:/Tools/assets/human-base-meshes-v1.4.1/human-base-meshes-bundle-v1.4.1/human_base_meshes_bundle.blend"
DONOR_OBJECT = "Hand  - Realistic"
# the donor is a right hand: forearm stub along +Z, fingers toward -Z, palm facing +Y, thumb at +X
DONOR_AXES = {"fingers": (0, 0, -1), "palm": (0, 1, 0), "thumb": (1, 0, 0)}
SEAM_BACK = 0.030    # the join sits this far up the forearm from the wrist
OVERLAP = 0.002      # the donor's stub reaches this far past the cut, inside his forearm
INSET = 0.0005       # ...and sits this far inside his forearm's surface there
HAND_MATERIAL = "hand_skin"
THICK = 1.3          # the donor is slender: fingers, palm and wrist are thickened by this (not longer)


def load_donor():
    """The donor hand's base mesh (no multires detail), smooth shaded, extra attributes dropped."""
    with bpy.data.libraries.load(DONOR, link=False) as (src, dst):
        dst.objects = [DONOR_OBJECT]
    src_o = dst.objects[0]
    me = src_o.data.copy()
    bpy.data.objects.remove(src_o, do_unlink=True)
    for a in [a.name for a in me.attributes]:
        if not a.startswith(".") and a not in ("position",) and a not in me.uv_layers:
            me.attributes.remove(me.attributes[a])
    for p in me.polygons:
        p.use_smooth = True
    return me


def arm_line(v, side, wrist, tip_z, back=0.16, ahead=0.0, min_points=16):
    """His forearm's axis (unit, pointing to the hand) and its centre point at the wrist, from a line
    fitted through the centres of 1 cm slices from `back` before the wrist to `ahead` past it (a forearm hidden in a
    wide sleeve or a bracelet: fit through the bare wrist and the palm instead, back ~0, ahead ~0.05). A slice counts
    with min_points points (fewer on a reduced mesh's hand). back = ahead = 0: level (the T-pose arm straight out)
    through the middle of the wrist's own slice."""
    out = side * v[:, 0]
    near = (v[:, 2] > 1.0) & (np.abs(v[:, 2] - tip_z) < 0.25)
    if back <= 0 and ahead <= 0:
        # level: the T-pose's arm straight out, through the middle of the bare wrist (back = ahead = 0)
        p = v[near & (np.abs(out - wrist) < 0.005)]
        return np.array([float(side), 0.0, 0.0]), np.array([side * wrist, 0.5 * (p[:, 1].min() + p[:, 1].max()),
                                                           0.5 * (p[:, 2].min() + p[:, 2].max())])
    ds, cy, cz = [], [], []
    for d in np.arange(wrist - back, wrist + ahead + 0.001, 0.01):
        p = v[near & (out >= d - 0.005) & (out < d + 0.005)]
        if len(p) >= min_points:
            ds.append(d)
            cy.append(0.5 * (p[:, 1].min() + p[:, 1].max()))
            cz.append(0.5 * (p[:, 2].min() + p[:, 2].max()))
    fy, fz = np.polyfit(ds, cy, 1), np.polyfit(ds, cz, 1)
    axis = np.array([side, fy[0], fz[0]])
    return axis / np.linalg.norm(axis), np.array([side * wrist, np.polyval(fy, wrist), np.polyval(fz, wrist)])


def target_frame(axis, side):
    """Columns: fingers, palm (down), thumb (forward, -Y) for his hand on `side` (+1 left, -1 right)."""
    palm = np.array([0.0, 0.0, -1.0])
    palm -= axis * (palm @ axis)
    palm /= np.linalg.norm(palm)
    thumb = -side * np.cross(axis, palm)
    return np.column_stack([axis, palm, thumb])


def local(v, origin, axis):
    """Coordinates in a frame with z along `axis` from `origin` (x, y across it)."""
    e1 = np.cross(axis, (0, 0, 1.0))
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(axis, e1)
    basis = np.column_stack([e1, e2, axis])
    return (v - origin) @ basis, basis


def bisect(obj, point, normal, keep_positive, near=None):
    """Cut obj with a plane; keep the side the normal points to (or the other). `near` limits the cut
    to vertices it marks (the plane is infinite)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    if near is None:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    else:
        vs = {bm.verts[i] for i in np.flatnonzero(near)}
        geom = list(vs) + [e for e in bm.edges if e.verts[0] in vs and e.verts[1] in vs] + \
            [f for f in bm.faces if all(x in vs for x in f.verts)]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=tuple(point), plane_no=tuple(normal),
                           clear_inner=keep_positive, clear_outer=not keep_positive)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def flip(me):
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()


def skin_colour(obj, origin, axis):
    """Median texture colour of his forearm between 3 and 10 cm before `origin` (slot 0's image)."""
    me = obj.data
    img = mg.slot_images(obj)[0]
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    pc = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", pc)
    q, _ = local(pc.reshape(-1, 3).astype(np.float64), origin, axis)
    sel = (q[:, 2] > -0.10) & (q[:, 2] < -0.03) & (np.hypot(q[:, 0], q[:, 1]) < 0.07)
    starts = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", starts)
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)[starts[sel]]
    cols = px[np.clip((uv[:, 1] * h).astype(int), 0, h - 1), np.clip((uv[:, 0] * w).astype(int), 0, w - 1), :3]
    return np.median(cols, 0)


def hand_material(rgb):
    img = bpy.data.images.new(HAND_MATERIAL, 4, 4, alpha=False)
    img.pixels.foreach_set(np.tile(np.append(rgb, 1.0), 16).astype(np.float32))
    img.pack()
    mat = bpy.data.materials.new(HAND_MATERIAL)
    try:
        mat.use_nodes = True
    except Exception:
        pass
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.links.new(tex.outputs[0], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0
    return mat


def attach(body, scale=1.0, thick=THICK, seam_back=None, fit=(0.16, 0.0, 16)):
    """Replace both hands of `body` (normalised, T-pose, facing -Y) with the donor's; returns a record.
    The hands are joined into `body` with their own material slot (HAND_MATERIAL). seam_back: the join this far up the
    forearm from the wrist (SEAM_BACK; the boss's sleeve and bracelet leave only the bare wrist); fit: arm_line's
    (back, ahead, min_points)."""
    seam_back = SEAM_BACK if seam_back is None else seam_back
    v = mg.verts(body.data)
    arms = {s: mg.arm(v, s) for s in (+1, -1)}
    his_len = float(np.mean([a["hand_length"] for a in arms.values()]))
    donor_me = load_donor()
    D = np.column_stack([DONOR_AXES[k] for k in ("fingers", "palm", "thumb")]).astype(float)
    dv0 = mg.verts(donor_me)
    stub = dv0[dv0[:, 2] > dv0[:, 2].max() - 0.003, :2].mean(0)     # the stub's centre line (along Z)
    dv0[:, :2] = stub + (dv0[:, :2] - stub) * thick
    rec = {"his_hand_length": round(his_len, 4), "scale": scale, "thick": thick, "sides": {}}
    mat = None
    hands = []
    for side, name in ((+1, "left"), (-1, "right")):
        a = arms[side]
        axis, wrist_c = arm_line(v, side, a["wrist_reach"], a["fingertip_z"], *fit)
        R = target_frame(axis, side) @ D.T          # det -1 for his left hand: a mirrored right hand
        # measure the turned donor the same way as him: its wrist and hand length
        dv = dv0 @ R.T
        tip = dv[np.argmax(dv @ axis)]
        dv += np.array([side * a["fingertip_reach"], 0, a["fingertip_z"]]) - tip
        da = mg.arm(dv, side)
        d_axis_ok = abs(float(axis @ (R @ np.array([0, 0, -1.0])))) > 0.999
        sl = dv[np.abs(side * dv[:, 0] - da["wrist_reach"]) < 0.006]
        d_wrist = np.array([side * da["wrist_reach"], 0.5 * (sl[:, 1].min() + sl[:, 1].max()),
                            0.5 * (sl[:, 2].min() + sl[:, 2].max())])
        k = scale * his_len / da["hand_length"]
        dv = wrist_c + k * (dv - d_wrist)
        hand = bpy.data.objects.new(f"hand_{name}", donor_me.copy())
        bpy.context.scene.collection.objects.link(hand)
        hs.set_verts(hand, dv)
        if np.linalg.det(R) < 0:
            flip(hand.data)
        seam = wrist_c - seam_back * axis
        if mat is None:
            mat = hand_material(skin_colour(body, seam, axis))
            rec["skin_rgb"] = [round(float(x), 3) for x in mat.node_tree.nodes["Image Texture"].image.pixels[:3]]
        # cut: his arm keeps the body side of the seam, the donor keeps the hand side of seam - OVERLAP
        vb = mg.verts(body.data)
        bisect(body, seam, axis, keep_positive=False, near=(side * vb[:, 0] > 0.5) & (vb[:, 2] > 1.0))
        bisect(hand, seam - OVERLAP * axis, axis, keep_positive=True)
        # meet his forearm: per direction, scale the donor's stub about the centre line
        vb, vh = mg.verts(body.data), mg.verts(hand.data)
        qb, basis = local(vb, seam, axis)
        qh, _ = local(vh, seam, axis)
        rb = qb[(np.abs(qb[:, 2]) < 1e-4) & (np.hypot(qb[:, 0], qb[:, 1]) < 0.08)]
        rh = qh[np.abs(qh[:, 2] + OVERLAP) < 1e-4]
        cb = 0.5 * (rb[:, :2].min(0) + rb[:, :2].max(0))
        ch = 0.5 * (rh[:, :2].min(0) + rh[:, :2].max(0))
        qh[:, :2] += cb - ch
        rh = rh.copy()
        rh[:, :2] += cb - ch
        tb, th = hs.radius_by_angle(rb, cb), hs.radius_by_angle(rh, cb)
        ratio = hs.circular_smooth((tb - INSET) / th, 6)
        low = qh[:, 2] < seam_back
        d = qh[low, :2] - cb
        ang = np.arctan2(d[:, 1], d[:, 0])
        t = np.clip((qh[low, 2] + OVERLAP) / (seam_back + OVERLAP), 0, 1)
        wgt = 1 - t * t * (3 - 2 * t)
        qh[low, :2] = cb + d * (1 + wgt * (hs.lookup(ratio, ang) - 1))[:, None]
        hs.set_verts(hand, seam + qh @ basis.T)
        hand.data.materials.clear()
        hand.data.materials.append(mat)
        hands.append(hand)
        rec["sides"][name] = {
            "wrist": [round(float(x), 4) for x in wrist_c], "axis": [round(float(x), 4) for x in axis],
            "his_hand_length": a["hand_length"], "donor_scale": round(k, 4), "donor_axis_ok": d_axis_ok,
            "mirrored": bool(np.linalg.det(R) < 0),
            "forearm_radius_at_seam": [round(float(tb.min()), 4), round(float(tb.max()), 4)],
            "donor_radius_at_seam": [round(float(th.min()), 4), round(float(th.max()), 4)],
            "hand_faces": len(hand.data.polygons),
        }
    bpy.data.meshes.remove(donor_me)
    # join the hands into the body: the body's material first, the hands' second
    bpy.ops.object.select_all(action="DESELECT")
    for o in [body] + hands:
        o.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    rec["hand_triangles"] = sum(len(p.vertices) - 2 for p in body.data.polygons
                                if body.material_slots[p.material_index].material == mat)
    print("HANDS", json.dumps(rec))
    return rec


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    src, out = (os.path.abspath(a) for a in argv[:2])
    scale = float(argv[argv.index("--scale") + 1]) if "--scale" in argv else 1.0
    thick = float(argv[argv.index("--thick") + 1]) if "--thick" in argv else THICK
    os.makedirs(out, exist_ok=True)
    P = lambda n: os.path.join(out, n)
    body, _ = mg.import_model(src)
    mg.normalise(body, mg.STICK["height"])
    rec = attach(body, scale, thick)
    with open(P("hands.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    mg.use_eevee()
    mg.set_ink(body, [mg.ink_material(f"ink_tones_{i}", im) for i, im in enumerate(mg.slot_images(body))],
               mg.outline_material())
    for name, s in rec["sides"].items():
        c = np.array(s["wrist"]) + 0.07 * np.array(s["axis"])
        mg.shoot(P(f"hand_{name}_top.png"), 800, (c[0], c[1], c[2] + 1.4), target=tuple(c), lens=85)
        mg.shoot(P(f"hand_{name}_front.png"), 800, (c[0], c[1] - 1.4, c[2]), target=tuple(c), lens=85)
        mg.shoot(P(f"hand_{name}_palm.png"), 800, (c[0], c[1], c[2] - 1.4), target=tuple(c), lens=85)
        mg.shoot(P(f"hand_{name}_34.png"), 800, (c[0] + 0.5 * np.sign(c[0]), c[1] - 1.0, c[2] + 0.6),
                 target=tuple(c), lens=85)
    mg.shoot(P("hands_body_front.png"), 1000, (0, -10, 0.5 * mg.STICK["height"]), rot=(90, 0, 0),
             ortho=1.12 * mg.STICK["height"])


if __name__ == "__main__":
    main()
