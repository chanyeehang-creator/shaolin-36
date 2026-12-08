"""Shaolin 36: fit a generated head to Chan's head drawing, then draw the face with the drawing itself.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/head_face.py -- <head.glb> <out_dir> --concept <prefix>

<prefix>_front.png, _left.png, _back.png are the head turnaround cuts and <prefix>_landmarks.json holds
their pixel landmarks (crown, chin, skull width, nose tip). The script:
  1. scales the head to the 0.42 m bust height used by model_gates.py, then finds the model's crown, nose
     tip and chin from its midline profile;
  2. scales it across (X) and front-to-back (Y) so the skull matches the drawing's width and depth;
  3. saves the fitted head (original texture) to <out_dir>/head_fit.glb for the swap onto the body;
  4. renders an ink preview where the drawing's lines are projected onto the head from the front, side
     and back (blended by which way each surface faces), and a faceless version (Chan's fallback).
The projection is a preview; the game version bakes the lines into the head's texture.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402

BUST_HEIGHT = 0.42


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    i = argv.index("--concept")
    prefix = os.path.abspath(argv[i + 1])
    pos = [os.path.abspath(a) for j, a in enumerate(argv) if j not in (i, i + 1)]
    return pos[0], pos[1], prefix


def profile(v):
    """Front-most y (the face is at -Y) per 2 mm of height along the midline strip."""
    crown = v[:, 2].max()
    mid = v[np.abs(v[:, 0]) < 0.015]
    zs = np.arange(crown, crown - 0.40, -0.002)
    yf = np.array([mid[(mid[:, 2] <= z) & (mid[:, 2] > z - 0.002), 1].min()
                   if ((mid[:, 2] <= z) & (mid[:, 2] > z - 0.002)).any() else np.nan for z in zs])
    return crown, zs, yf


def landmarks(v):
    crown, zs, yf = profile(v)
    band = (zs < crown - 0.12) & (zs > crown - 0.26)
    i_nose = np.nanargmin(np.where(band, yf, np.nan))
    nose_z, nose_y = zs[i_nose], yf[i_nose]
    chin_z = None
    for i in range(i_nose + 15, len(zs)):
        if not np.isnan(yf[i]) and not np.isnan(yf[i - 2]) and yf[i] - yf[i - 2] > 0.02:
            chin_z = zs[i - 2]
            break
    return {"crown_z": float(crown), "nose_z": float(nose_z), "nose_y": float(nose_y), "chin_z": float(chin_z)}


def width_at(v, z):
    s = v[np.abs(v[:, 2] - z) < 0.002]
    return float(s[:, 0].max() - s[:, 0].min())


def fit(obj, lm, c):
    v = mg.verts(obj.data)
    m = landmarks(v)
    head_h = m["crown_z"] - m["chin_z"]
    f, l = c["front"], c["left"]
    z_w = m["crown_z"] - (f["skull_row"] - f["crown"]) / (f["chin"] - f["crown"]) * head_h
    w_now = width_at(v, z_w)
    w_want = f["skull_width"] / (f["chin"] - f["crown"]) * head_h
    back_y = float(v[v[:, 2] > m["chin_z"], 1].max())
    d_now = back_y - m["nose_y"]
    d_want = (l["back_x"] - l["nose_tip_x"]) / (l["chin"] - l["crown"]) * head_h
    sx, sy = w_want / w_now, d_want / d_now
    obj.data.transform(Matrix.Diagonal((sx, sy, 1.0, 1.0)))
    obj.data.update()
    m2 = landmarks(mg.verts(obj.data))
    m2.update(head_height=round(head_h, 4), scale_x=round(sx, 3), scale_y=round(sy, 3),
              skull_width_before=round(w_now, 4), skull_width_after=round(w_want, 4),
              depth_before=round(d_now, 4), depth_after=round(d_want, 4))
    return m2


# ---------------------------------------------------------------- the drawn-face material

def math_node(nt, op, a=None, b=None, c=None):
    n = nt.nodes.new("ShaderNodeMath")
    n.operation = op
    for i, x in enumerate((a, b, c)):
        if x is None:
            continue
        if isinstance(x, (int, float)):
            n.inputs[i].default_value = x
        else:
            nt.links.new(x, n.inputs[i])
    return n.outputs[0]


def drawn_face_material(prefix, c, m, lines=True):
    N = c["size"]
    crown_z, head_h = m["crown_z"], m["crown_z"] - m["chin_z"]
    s_f = head_h / (c["front"]["chin"] - c["front"]["crown"])
    s_l = head_h / (c["left"]["chin"] - c["left"]["crown"])
    s_b = s_f
    mat = bpy.data.materials.new("drawn_face" if lines else "faceless")
    try:
        mat.use_nodes = True
    except Exception:
        pass
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    light = nt.nodes.new("ShaderNodeValToRGB")
    light.color_ramp.interpolation = "CONSTANT"
    light.color_ramp.elements[0].color = (0.55, 0.55, 0.55, 1)
    light.color_ramp.elements[1].position = 0.10
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], light.inputs[0])
    shade = nt.nodes.new("ShaderNodeVectorMath")
    shade.operation = "SCALE"
    nt.links.new(light.outputs[0], shade.inputs[0])
    shade.inputs["Scale"].default_value = 0.88
    if not lines:
        nt.links.new(shade.outputs[0], emit.inputs[0])
        nt.links.new(emit.outputs[0], out.inputs[0])
        return mat
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sp = nt.nodes.new("ShaderNodeSeparateXYZ")
    sn = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sp.inputs[0])
    nt.links.new(geo.outputs["Normal"], sn.inputs[0])
    x, y, z = sp.outputs[0], sp.outputs[1], sp.outputs[2]
    nx, ny = sn.outputs[0], sn.outputs[1]

    def projected(view, u_src, a_u, b_u, a_v, b_v):
        img = bpy.data.images.load(f"{prefix}_{view}.png", check_existing=True)
        img.colorspace_settings.name = "Non-Color"
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.extension = "EXTEND"
        comb = nt.nodes.new("ShaderNodeCombineXYZ")
        nt.links.new(math_node(nt, "MULTIPLY_ADD", u_src, a_u, b_u), comb.inputs[0])
        nt.links.new(math_node(nt, "MULTIPLY_ADD", z, a_v, b_v), comb.inputs[1])
        nt.links.new(comb.outputs[0], tex.inputs[0])
        bw = nt.nodes.new("ShaderNodeRGBToBW")
        nt.links.new(tex.outputs[0], bw.inputs[0])
        return bw.outputs[0]

    f, l, b = c["front"], c["left"], c["back"]
    # image U, V in 0..1 (V up) from world x / y and z; see the docstring for the geometry
    lf = projected("front", x, 1 / (s_f * N), f["centre_x"] / N,
                   1 / (s_f * N), 1 - (f["crown"] + crown_z / s_f) / N)
    ll = projected("left", y, 1 / (s_l * N), (l["nose_tip_x"] - m["nose_y"] / s_l) / N,
                   1 / (s_l * N), 1 - (l["crown"] + crown_z / s_l) / N)
    lb = projected("back", x, -1 / (s_b * N), b["centre_x"] / N,
                   1 / (s_b * N), 1 - (b["crown"] + crown_z / s_b) / N)
    wf = math_node(nt, "POWER", math_node(nt, "MAXIMUM", math_node(nt, "MULTIPLY", ny, -1.0), 0.0), 4.0)
    wb = math_node(nt, "POWER", math_node(nt, "MAXIMUM", ny, 0.0), 4.0)
    ws = math_node(nt, "POWER", math_node(nt, "ABSOLUTE", nx), 4.0)
    num = math_node(nt, "ADD", math_node(nt, "ADD", math_node(nt, "MULTIPLY", wf, lf),
                                          math_node(nt, "MULTIPLY", ws, ll)), math_node(nt, "MULTIPLY", wb, lb))
    den = math_node(nt, "ADD", math_node(nt, "ADD", math_node(nt, "ADD", wf, ws), wb), 1e-4)
    lum = math_node(nt, "DIVIDE", num, den)
    ink = nt.nodes.new("ShaderNodeValToRGB")
    cr = ink.color_ramp
    cr.interpolation = "LINEAR"
    cr.elements[0].position, cr.elements[0].color = 0.30, (0.015, 0.015, 0.015, 1)
    cr.elements[1].position, cr.elements[1].color = 0.85, (1, 1, 1, 1)
    nt.links.new(lum, ink.inputs[0])
    mul = nt.nodes.new("ShaderNodeVectorMath")
    mul.operation = "MULTIPLY"
    nt.links.new(shade.outputs[0], mul.inputs[0])
    nt.links.new(ink.outputs[0], mul.inputs[1])
    nt.links.new(mul.outputs[0], emit.inputs[0])
    nt.links.new(emit.outputs[0], out.inputs[0])
    return mat


def outline_mask(obj, m, thickness=0.003):
    """The inverted-hull outline pokes through wherever the surface dips (eye sockets, lip corners,
    neck grooves) and draws black bars there. Keep it thin, and fade it to 30% over the front of the
    face (anything within 4.5 cm of the nose tip's depth): fine enough to stay out of the eyes, still a
    line along the nose, lips and chin in profile."""
    v = mg.verts(obj.data)
    w = np.clip((v[:, 1] - (m["nose_y"] + 0.045)) / 0.025, 0.3, 1.0)   # 0.3 keeps a fine line on the profile
    w[v[:, 2] < m["chin_z"] - 0.01] = np.clip(w[v[:, 2] < m["chin_z"] - 0.01], 0.35, 1.0)
    vg = obj.vertex_groups.get("outline") or obj.vertex_groups.new(name="outline")
    levels = np.round(w * 10).astype(int)
    for lv in range(11):
        idx = np.flatnonzero(levels == lv).tolist()
        if idx:
            vg.add(idx, lv / 10.0, "REPLACE")
    sol = obj.modifiers["ink_outline"]
    sol.thickness = thickness
    sol.vertex_group = "outline"
    sol.thickness_vertex_group = 0.0


def main():
    src, out_dir, prefix = parse()
    os.makedirs(out_dir, exist_ok=True)
    P = lambda n: os.path.join(out_dir, n)
    c = json.load(open(prefix + "_landmarks.json", encoding="utf-8"))
    obj, _ = mg.import_model(src)
    mg.normalise(obj, BUST_HEIGHT)
    m = fit(obj, None, c)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(filepath=P("head_fit.glb"), export_format="GLB", use_selection=True,
                              export_image_format="AUTO")
    mg.use_eevee()
    outline = mg.outline_material()
    H = BUST_HEIGHT
    k = H / mg.STICK["height"]
    scale, cz = 1.12 * H, 0.5 * H
    views = {"front": ((0, -10, cz), (90, 0, 0)), "left": ((10, 0, cz), (90, 0, 90)),
             "back": ((0, 10, cz), (90, 0, 180))}
    q_left = dict(loc=(2.4 * k, -4.4 * k, 1.55 * k), target=(0, 0, 0.93 * k), lens=85)
    q_right = dict(loc=(-2.4 * k, -4.4 * k, 1.55 * k), target=(0, 0, 0.93 * k), lens=85)
    mg.set_ink(obj, drawn_face_material(prefix, c, m, lines=True), outline)
    outline_mask(obj, m)
    for name, (loc, rot) in views.items():
        mg.shoot(P(f"face_{name}.png"), 1080, loc, rot=rot, ortho=scale)
    mg.shoot(P("face_34.png"), 1080, q_left["loc"], target=q_left["target"], lens=85)
    mg.shoot(P("face_34r.png"), 1080, q_right["loc"], target=q_right["target"], lens=85)
    faceless = drawn_face_material(prefix, c, m, lines=False)
    for i, mt in enumerate(obj.data.materials):
        if mt and mt.name.startswith("drawn_face"):
            obj.data.materials[i] = faceless
    mg.shoot(P("faceless_front.png"), 1080, views["front"][0], rot=views["front"][1], ortho=scale)
    mg.shoot(P("faceless_34.png"), 1080, q_left["loc"], target=q_left["target"], lens=85)
    with open(P("head_fit.json"), "w", encoding="utf-8") as fh:
        json.dump(m, fh, indent=1)
    print("HEADFIT", json.dumps(m))


if __name__ == "__main__":
    main()
