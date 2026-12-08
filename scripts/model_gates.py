"""Shaolin 36 model gates: open a generated character in Blender (headless), measure it against the
stick figure (game/scripts/Mannequin.cs), compare its silhouette with the concept views, and render
check pictures, including an ink-style preview of the look in the art bible (docs/art-direction.md).

Run through the portable Blender on D: (scripts/model-gates.bat does this and then builds the sheets):

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/model_gates.py -- <model.glb|.fbx> <out_dir>
      [--concept <prefix>]   concept views <prefix>_front.png, _left.png, _back.png (white background)
      [--part body|head]     body (default): a full figure in a T-pose; head: a head-and-neck bust
      [--height 1.79]        height to scale the model to (body: the stick figure's head top; head: 0.42)
      [--budget 15000]       triangle budget for the "at game budget" preview (0 = skip; head: 3500)

Writes <out_dir>/metrics.json and PNG renders; scripts/model_sheet.py turns them into sheets.
Conventions: metres, Z up, the character faces -Y (Blender's front view), his right arm is on -X.
"""
import bpy
import json
import math
import os
import sys
import time

import numpy as np
from mathutils import Matrix, Vector

# The stick figure (Mannequin.cs, mirrored in pose_fk.py), in a T-pose, metres from the body's midline.
STICK = {
    "height": 1.79,       # hips 0.96 + chest 0.08 + head joint 0.50 + head sphere 0.13 + 0.12
    "shoulder_z": 1.48,   # chest joint (1.04) + ShoulderHeight 0.44
    "shoulder_x": 0.20,   # ShoulderWidth
    "elbow_x": 0.49,      # + UpperArmLength 0.29
    "wrist_x": 0.76,      # + ForearmLength 0.27
    "fist_x": 0.78,       # hand sphere centre, 0.29 below the elbow
    "fist_r": 0.06,
}
PAPER = (0.957, 0.937, 0.886)


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opts = {"concept": None, "height": None, "budget": None, "part": "body"}
    pos = []
    i = 0
    while i < len(argv):
        a = argv[i]
        if a in ("--concept", "--height", "--budget", "--part"):
            opts[a[2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(a)
            i += 1
    if len(pos) != 2:
        raise SystemExit("usage: -- <model.glb|.fbx> <out_dir> [--concept prefix] [--height m] [--budget tris]")
    head = opts["part"] == "head"
    opts["height"] = float(opts["height"] or (0.42 if head else STICK["height"]))
    opts["budget"] = int(opts["budget"] if opts["budget"] is not None else (3500 if head else 15000))
    if opts["concept"]:
        opts["concept"] = os.path.abspath(opts["concept"])
    return os.path.abspath(pos[0]), os.path.abspath(pos[1]), opts


# ---------------------------------------------------------------- import and normalise

def import_model(path, clear=True):
    if clear:
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o, do_unlink=True)
    before = set(bpy.data.objects)
    if path.lower().endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=path)
    else:
        bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    info = {"objects": len(new), "meshes": len(meshes), "object_types": sorted({o.type for o in new})}
    if not meshes:
        raise SystemExit("no mesh in " + path)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    keep = set(bpy.data.objects)               # the joined-away meshes are gone: don't touch them
    for o in new:
        if o in keep and o != obj and o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    return obj, info


def verts(me):
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3).astype(np.float64)


def normalise(obj, height):
    """Scale to the target height, feet on the floor, head centred on x = y = 0."""
    v = verts(obj.data)
    lo, hi = v.min(0), v.max(0)
    size = hi - lo
    raw_h = size[2]
    s = height / raw_h
    head = v[v[:, 2] > hi[2] - 0.07 * raw_h]
    cx, cy = head[:, 0].mean(), head[:, 1].mean()
    obj.data.transform(Matrix.Translation((-cx * s, -cy * s, -lo[2] * s)) @ Matrix.Scale(s, 4))
    obj.data.update()
    return {
        "raw_size": [round(float(x), 4) for x in size],
        "raw_height_is_largest": bool(raw_h >= size.max() - 1e-6),
        "scale_factor": round(float(s), 4),
    }


# ---------------------------------------------------------------- measurements

def topology(me):
    n_v, n_e, n_f = len(me.vertices), len(me.edges), len(me.polygons)
    sides = np.empty(n_f, np.int32)
    me.polygons.foreach_get("loop_total", sides)
    loop_edges = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", loop_edges)
    per_edge = np.bincount(loop_edges, minlength=n_e)
    area = np.empty(n_f, np.float32)
    me.polygons.foreach_get("area", area)
    ev = np.empty(n_e * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2).astype(np.int64)
    parts = loose_parts(n_v, ev[:, 0], ev[:, 1])
    return {
        "vertices": n_v,
        "faces": n_f,
        "triangles": int((sides - 2).sum()),
        "open_edges": int((per_edge == 1).sum()),
        "non_manifold_edges": int((per_edge > 2).sum()),
        "zero_area_faces": int((area < 1e-12).sum()),
        "uv_layers": [u.name for u in me.uv_layers],
        "loose_parts": len(parts),
        "largest_parts_vertices": [int(x) for x in parts[:6]],
        "tiny_parts_under_50_vertices": int((parts < 50).sum()),
    }


def loose_parts(n, a, b):
    parent = np.arange(n)
    for _ in range(500):
        pa, pb = parent[a], parent[b]
        if np.array_equal(pa, pb):
            break
        m = np.minimum(pa, pb)
        np.minimum.at(parent, pa, m)
        np.minimum.at(parent, pb, m)
        while True:
            pp = parent[parent]
            if np.array_equal(pp, parent):
                break
            parent = pp
    counts = np.bincount(parent)
    return np.sort(counts[counts > 0])[::-1]


def clusters(vals, gap):
    if len(vals) == 0:
        return 0
    s = np.sort(vals)
    return 1 + int((np.diff(s) > gap).sum())


def arm(v, side):
    """side -1 = his right arm (-X), +1 = his left arm. Distances are outward from the midline."""
    out = side * v[:, 0]
    up = v[:, 2] > 1.0
    tip = float(out[up].max())
    tip_z = float(v[up & (out > tip - 0.01), 2].mean())
    prof = []
    d = 0.28
    while d < tip:
        sel = up & (out >= d) & (out < d + 0.01) & (np.abs(v[:, 2] - tip_z) < 0.25)
        if sel.sum() >= 8:
            p = v[sel]
            prof.append((d + 0.005, (p[:, 2].min() + p[:, 2].max()) / 2,
                         p[:, 1].max() - p[:, 1].min(), p[:, 2].max() - p[:, 2].min()))
        d += 0.01
    prof = np.array(prof)
    win = (prof[:, 0] > tip - 0.28) & (prof[:, 0] < tip - 0.08)
    w = prof[win]
    wrist = float(w[np.argmin(np.maximum(w[:, 2], w[:, 3])), 0]) if len(w) else float("nan")
    fit = prof[(prof[:, 0] > 0.30) & (prof[:, 0] < wrist - 0.03)]
    slope = np.polyfit(fit[:, 0], fit[:, 1], 1)[0] if len(fit) > 3 else float("nan")
    near_shoulder = prof[np.argmin(np.abs(prof[:, 0] - 0.30))]
    fingers = {}
    for depth in (0.02, 0.04, 0.06, 0.08):
        sel = (out > tip - depth - 0.003) & (out < tip - depth + 0.003) & (np.abs(v[:, 2] - tip_z) < 0.07) & up
        p = v[sel]
        if len(p) < 3:
            fingers[str(depth)] = 0
            continue
        axis = 1 if np.ptp(p[:, 1]) >= np.ptp(p[:, 2]) else 2
        fingers[str(depth)] = clusters(p[:, axis], 0.004)
    return {
        "fingertip_reach": round(tip, 3),
        "fingertip_z": round(tip_z, 3),
        "wrist_reach": round(wrist, 3),
        "hand_length": round(tip - wrist, 3),
        "arm_angle_deg": round(math.degrees(math.atan(slope)), 1),
        "arm_centre_z_at_30cm": round(float(near_shoulder[1]), 3),
        "finger_pieces_at_depth_m": fingers,
        "profile": [[round(float(x), 4) for x in row] for row in prof],
    }


def slot_images(obj):
    """The base colour texture of each material slot (None where a slot has none)."""
    def upstream_image(sock, depth=0):
        # the first image texture feeding this socket, through any mix/multiply nodes in between
        # (a glTF with vertex colours imports as texture x colour attribute)
        for link in sock.links:
            n = link.from_node
            if n.type == "TEX_IMAGE":
                return n.image
            if depth < 6:
                for inp in n.inputs:
                    img = upstream_image(inp, depth + 1)
                    if img is not None:
                        return img
        return None
    out = []
    for slot in obj.material_slots:
        mat, img = slot.material, None
        if mat and mat.node_tree:
            for node in mat.node_tree.nodes:
                if node.type == "BSDF_PRINCIPLED":
                    img = upstream_image(node.inputs["Base Color"])
                    break
        out.append(img)
    return out


def base_colour_image(obj):
    return next((im for im in slot_images(obj) if im is not None), None)


def colour_stats(img):
    if img is None:
        return {"base_colour_texture": None}
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[::4, ::4, :3].reshape(-1, 3)
    mx, mn = px.max(1), px.min(1)
    sat = np.where(mx > 1e-6, (mx - mn) / np.maximum(mx, 1e-6), 0)
    lum = px @ np.array([0.299, 0.587, 0.114])
    return {
        "base_colour_texture": img.name,
        "size": [w, h],
        "percent_coloured_texels": round(float(((sat > 0.2) & (mx > 0.1)).mean() * 100), 2),
        "luminance_percentiles_5_25_50_75_95": [round(float(x), 3) for x in np.percentile(lum, [5, 25, 50, 75, 95])],
    }


# ---------------------------------------------------------------- images (numpy, row 0 = top)

def load_png(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1]


def save_rgb(path, rgb):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new("tmp_save", w, h, alpha=False)
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = rgb[::-1]
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def block(a, k, fn):
    h, w = a.shape
    a = a[: h // k * k, : w // k * k]
    return fn(a.reshape(h // k, k, w // k, k), axis=(1, 3))


def concept_mask(path):
    """Everything not connected to the white border is the figure (the skin is drawn white too)."""
    px = load_png(path)
    lum = px[..., :3].mean(-1)
    small = block(lum, 4, np.min)
    bg = small >= 0.9
    out = np.zeros_like(bg)
    out[0, :], out[-1, :], out[:, 0], out[:, -1] = bg[0, :], bg[-1, :], bg[:, 0], bg[:, -1]
    while True:
        d = out.copy()
        d[1:] |= out[:-1]
        d[:-1] |= out[1:]
        d[:, 1:] |= out[:, :-1]
        d[:, :-1] |= out[:, 1:]
        d &= bg
        if np.array_equal(d, out):
            break
        out = d
    return ~out


def fit_height(mask, h):
    rows = np.where(mask.any(1))[0]
    cols = np.where(mask.any(0))[0]
    m = mask[rows[0]: rows[-1] + 1, cols[0]: cols[-1] + 1]
    sh, sw = m.shape
    w = max(1, int(round(sw * h / sh)))
    return m[(np.arange(h) * sh / h).astype(int)][:, (np.arange(w) * sw / w).astype(int)]


def silhouette_match(concept, model, out_png):
    H, W, pad = 500, 900, 10
    c, m = fit_height(concept, H), fit_height(model, H)
    canvas = lambda: np.zeros((H + 2 * pad, W), bool)
    C = canvas()
    cl = W // 2 - c.shape[1] // 2
    C[pad: pad + H, cl: cl + c.shape[1]] = c
    best = (-1.0, 0)
    for dx in range(-80, 81):
        M = canvas()
        ml = W // 2 - m.shape[1] // 2 + dx
        if ml < 0 or ml + m.shape[1] > W:
            continue
        M[pad: pad + H, ml: ml + m.shape[1]] = m
        iou = (C & M).sum() / max(1, (C | M).sum())
        if iou > best[0]:
            best = (iou, dx, M)
    iou, dx, M = best
    rgb = np.ones(C.shape + (3,), np.float32)
    rgb[C & ~M] = (0.90, 0.25, 0.25)
    rgb[M & ~C] = (0.25, 0.45, 0.95)
    rgb[C & M] = (0.18, 0.18, 0.18)
    save_rgb(out_png, rgb)
    return round(float(iou), 3)


# ---------------------------------------------------------------- rendering

def scene_basics(res):
    sc = bpy.context.scene
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    if sc.camera is None:
        cam = bpy.data.objects.new("check_cam", bpy.data.cameras.new("check_cam"))
        sc.collection.objects.link(cam)
        sc.camera = cam
    return sc


def shoot(path, res, loc, target=None, rot=None, ortho=None, lens=None):
    sc = scene_basics(res)
    cam = sc.camera
    cam.location = Vector(loc)
    if target is not None:
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    else:
        cam.rotation_euler = [math.radians(a) for a in rot]
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = "PERSP"
        cam.data.lens = lens or 85
    cam.data.clip_start, cam.data.clip_end = 0.05, 50
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def use_workbench(colour):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = "STUDIO"
    sh.color_type = colour
    sh.single_color = (0.8, 0.8, 0.8)
    sh.show_cavity = colour == "SINGLE"
    sh.show_object_outline = False


def use_eevee():
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    try:
        sc.eevee.taa_render_samples = 16
    except AttributeError:
        pass
    world = bpy.data.worlds.get("ink_world") or bpy.data.worlds.new("ink_world")
    world.color = (0, 0, 0)
    if world.node_tree:
        for n in world.node_tree.nodes:
            if n.type == "BACKGROUND":
                n.inputs["Strength"].default_value = 0.0
    sc.world = world
    if "ink_sun" not in bpy.data.objects:
        sun = bpy.data.objects.new("ink_sun", bpy.data.lights.new("ink_sun", "SUN"))
        sun.data.energy = 3.0
        sun.data.angle = math.radians(1.0)
        sun.rotation_euler = (math.radians(50), 0, math.radians(30))
        sc.collection.objects.link(sun)


INK_BLACK, WASH_GREY, PAPER_WHITE = 0.012, 0.22, 0.88


def _mix_to(nt, colour_out, attribute, value):
    """Mix colour_out towards a flat grey `value` by a per-vertex attribute (0 where it is absent)."""
    att = nt.nodes.new("ShaderNodeAttribute")
    att.attribute_type = "GEOMETRY"
    att.attribute_name = attribute
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    sock = lambda socks, ident: next(x for x in socks if x.identifier == ident)
    nt.links.new(att.outputs["Fac"], sock(mix.inputs, "Factor_Float"))
    nt.links.new(colour_out, sock(mix.inputs, "A_Color"))
    sock(mix.inputs, "B_Color").default_value = (value, value, value, 1)
    return sock(mix.outputs, "Result_Color")


def tone_socket(nt, base_img):
    """The texture as three ink tones (black / grey / white). Two per-vertex attributes adjust it:
    `tone_clean` whitens (the band around a head join), `ink_black` blackens (marks carried over
    from the full-detail model, e.g. the eyes). Used by the ink preview and by the game texture bake."""
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = base_img
    bw = nt.nodes.new("ShaderNodeRGBToBW")
    tone = nt.nodes.new("ShaderNodeValToRGB")
    cr = tone.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position, cr.elements[0].color = 0.0, (INK_BLACK, INK_BLACK, INK_BLACK, 1)
    cr.elements[1].position, cr.elements[1].color = 0.035, (WASH_GREY, WASH_GREY, WASH_GREY, 1)
    e = cr.elements.new(0.40)
    e.color = (PAPER_WHITE, PAPER_WHITE, PAPER_WHITE, 1)
    nt.links.new(tex.outputs[0], bw.inputs[0])
    nt.links.new(bw.outputs[0], tone.inputs[0])
    out = _mix_to(nt, tone.outputs[0], "tone_clean", PAPER_WHITE)
    return _mix_to(nt, out, "ink_black", INK_BLACK)


def ink_material(name, base_img):
    """Flat ink look: 2 light steps (lit / shadow) times 3 tones from the texture (black / grey / white).
    With no texture, the figure is white paper and only the outline and the shadow step draw it."""
    mat = bpy.data.materials.new(name)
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
    light.color_ramp.elements[0].position = 0.0
    light.color_ramp.elements[0].color = (0.50, 0.50, 0.50, 1)
    light.color_ramp.elements[1].position = 0.10
    light.color_ramp.elements[1].color = (1, 1, 1, 1)
    mul = nt.nodes.new("ShaderNodeVectorMath")
    mul.operation = "MULTIPLY"
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], light.inputs[0])
    nt.links.new(light.outputs[0], mul.inputs[0])
    if base_img is not None:
        nt.links.new(tone_socket(nt, base_img), mul.inputs[1])
    else:
        mul.inputs[1].default_value = (0.88, 0.88, 0.88)
    nt.links.new(mul.outputs[0], emit.inputs[0])
    nt.links.new(emit.outputs[0], out.inputs[0])
    return mat


def outline_material():
    mat = bpy.data.materials.get("ink_outline")
    if mat:
        return mat
    mat = bpy.data.materials.new("ink_outline")
    try:
        mat.use_nodes = True
    except Exception:
        pass
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs[0].default_value = (0.01, 0.01, 0.01, 1)
    nt.links.new(emit.outputs[0], out.inputs[0])
    mat.use_backface_culling = True
    # The hull wraps the whole body: without this it shadows everything inside it.
    if hasattr(mat, "use_backface_culling_shadow"):
        mat.use_backface_culling_shadow = True
    return mat


def set_ink(obj, mat, outline_m):
    """Swap every slot to the ink material (or mat[i] per slot, when mat is a list) and add an
    inverted-hull outline (a game-ready technique)."""
    me = obj.data
    n = len(me.materials)
    for i in range(n):
        me.materials[i] = mat[i] if isinstance(mat, list) else mat
    if n == 0:
        me.materials.append(mat[0] if isinstance(mat, list) else mat)
        n = 1
    if outline_m.name not in [m.name for m in me.materials if m]:
        me.materials.append(outline_m)
    if "ink_outline" not in obj.modifiers:
        sol = obj.modifiers.new("ink_outline", "SOLIDIFY")
        sol.thickness = 0.006
        sol.offset = 1.0
        sol.use_flip_normals = True
        sol.use_rim = False
        sol.material_offset = n
        if "outline" in obj.vertex_groups:      # per-vertex outline weight (e.g. a head from a smaller bust)
            sol.vertex_group = "outline"
            sol.thickness_vertex_group = 0.0


def main():
    src, out_dir, opts = parse_args()
    obj, info = import_model(os.path.abspath(src))
    check(obj, info, src, out_dir, opts)


def check(obj, info, src, out_dir, opts):
    """All checks and renders for one imported model (obj); scripts that build a model call this too."""
    os.makedirs(out_dir, exist_ok=True)
    t0 = time.time()
    P = lambda name: os.path.join(out_dir, name)
    H = opts["height"]
    body = opts["part"] == "body"
    metrics = {"file": os.path.basename(src), "part": opts["part"], "import": info, "seconds": {}}
    metrics["seconds"]["import"] = round(time.time() - t0, 1)
    metrics["normalise"] = normalise(obj, H)
    v = verts(obj.data)
    lo, hi = v.min(0), v.max(0)
    metrics["size_after_scaling"] = {"height": round(float(hi[2] - lo[2]), 3),
                                     "span": round(float(hi[0] - lo[0]), 3),
                                     "span_over_height": round(float((hi[0] - lo[0]) / (hi[2] - lo[2])), 3),
                                     "depth": round(float(hi[1] - lo[1]), 3)}
    metrics["stick_figure"] = STICK
    metrics["arms"] = {"right": arm(v, -1), "left": arm(v, +1)} if body else None
    metrics["topology"] = topology(obj.data)
    metrics["materials"] = [m.name for m in obj.data.materials if m]
    metrics["images"] = [{"name": im.name, "size": list(im.size)} for im in bpy.data.images
                         if im.size[0] > 0 and im.type == "IMAGE"]
    base_img = base_colour_image(obj)
    metrics["colour"] = colour_stats(base_img)
    metrics["seconds"]["measure"] = round(time.time() - t0, 1)

    # --- as generated (Workbench, the file's own texture)
    use_workbench("TEXTURE")
    view_scale, view_cz = 1.12 * H, 0.5 * H
    views = {"front": ((0, -10, view_cz), (90, 0, 0)),
             "left": ((10, 0, view_cz), (90, 0, 90)),
             "back": ((0, 10, view_cz), (90, 0, 180))}
    cams = {"views": {"ortho_scale": view_scale, "centre_z": view_cz, "res": 1080}}
    for name, (loc, rot) in views.items():
        shoot(P(f"raw_{name}.png"), 1080, loc, rot=rot, ortho=view_scale)
    k = H / STICK["height"]
    three_q = dict(loc=(2.4 * k, -4.4 * k, 1.55 * k), target=(0, 0, 0.93 * k), lens=85)
    shoot(P("raw_34.png"), 1080, three_q["loc"], target=three_q["target"], lens=three_q["lens"])
    head_z = H - 0.125
    if body:
        shoot(P("raw_head.png"), 700, (0, -10, head_z), rot=(90, 0, 0), ortho=0.36)
        cams["head"] = {"centre_z": head_z, "ortho_scale": 0.36, "res": 700}

    # hands, plain grey so the shape shows, from the top and the front
    use_workbench("SINGLE")
    cams["hands"] = {}
    for side_name, side in ((("right", -1), ("left", 1)) if body else ()):
        a = metrics["arms"][side_name]
        cx = side * (a["fingertip_reach"] - 0.10)
        cz = a["fingertip_z"]
        shoot(P(f"hand_{side_name}_top.png"), 540, (cx, 0, cz + 5), rot=(0, 0, 0), ortho=0.34)
        shoot(P(f"hand_{side_name}_front.png"), 540, (cx, -10, cz), rot=(90, 0, 0), ortho=0.34)
        cams["hands"][side_name] = {"centre_x": cx, "centre_z": cz, "ortho_scale": 0.34, "res": 540}
    metrics["cameras"] = cams
    metrics["seconds"]["renders_raw"] = round(time.time() - t0, 1)

    # --- silhouettes against the concept, and the legs/robe check across the front
    front = load_png(P("raw_front.png"))[..., 3] > 0.5
    runs = {}
    for z in ((0.10, 0.25, 0.40, 0.55, 0.70, 0.85) if body else ()):
        r = int(540 - (z - view_cz) * 1080 / view_scale)
        row = front[r].astype(np.int8)
        edges = np.flatnonzero(np.diff(np.concatenate(([0], row, [0]))))
        pieces = [((s - 540) * view_scale / 1080, (e - 540) * view_scale / 1080)
                  for s, e in zip(edges[::2], edges[1::2]) if e - s >= 3]
        runs[f"{z:.2f}"] = [[round(a, 3), round(b, 3)] for a, b in pieces]
    metrics["front_pieces_across_by_height"] = runs
    if opts["concept"]:
        metrics["silhouette_iou"] = {}
        for name in views:
            cpath = f"{opts['concept']}_{name}.png"
            if not os.path.exists(cpath):
                continue
            model_mask = block((load_png(P(f"raw_{name}.png"))[..., 3] > 0.5), 2, np.max)
            metrics["silhouette_iou"][name] = silhouette_match(concept_mask(cpath), model_mask,
                                                               P(f"sil_{name}.png"))
    metrics["seconds"]["silhouettes"] = round(time.time() - t0, 1)

    # --- ink previews (EEVEE): tones from the texture, and pure line (white figure, outline, shadow step)
    use_eevee()
    outline_m = outline_material()
    imgs = slot_images(obj) or [base_img]
    tones = [ink_material(f"ink_tones_{i}", im) for i, im in enumerate(imgs)]   # one per texture
    line = ink_material("ink_line", None)
    set_ink(obj, tones, outline_m)
    for name, (loc, rot) in views.items():
        shoot(P(f"ink_{name}.png"), 1080, loc, rot=rot, ortho=view_scale)
    shoot(P("ink_34.png"), 1080, three_q["loc"], target=three_q["target"], lens=three_q["lens"])
    if body:
        shoot(P("ink_head.png"), 700, (0, -10, head_z), rot=(90, 0, 0), ortho=0.36)
    for i, m in enumerate(obj.data.materials):
        if m and m.name.startswith("ink_tones"):
            obj.data.materials[i] = line
    shoot(P("line_34.png"), 1080, three_q["loc"], target=three_q["target"], lens=three_q["lens"])
    shoot(P("line_front.png"), 1080, views["front"][0], rot=views["front"][1], ortho=view_scale)
    metrics["seconds"]["renders_ink"] = round(time.time() - t0, 1)

    # --- the same ink look at the game's triangle budget (a quick automatic reduce, not a clean-up)
    if opts["budget"] and metrics["topology"]["triangles"] > opts["budget"]:
        for i, m in enumerate(obj.data.materials):
            if m and m.name == line.name:
                obj.data.materials[i] = tones[i]
        dec = obj.modifiers.new("budget", "DECIMATE")
        dec.ratio = opts["budget"] / metrics["topology"]["triangles"]
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_move_to_index(modifier="budget", index=0)
        sol = obj.modifiers["ink_outline"]
        sol.show_viewport = False
        dg = bpy.context.evaluated_depsgraph_get()
        ev = obj.evaluated_get(dg)
        metrics["budget_preview_triangles"] = sum(len(p.vertices) - 2 for p in ev.data.polygons)
        sol.show_viewport = True
        shoot(P("budget_34.png"), 1080, three_q["loc"], target=three_q["target"], lens=three_q["lens"])
        shoot(P("budget_front.png"), 1080, views["front"][0], rot=views["front"][1], ortho=view_scale)
        if body:
            shoot(P("budget_head.png"), 700, (0, -10, head_z), rot=(90, 0, 0), ortho=0.36)
    metrics["seconds"]["total"] = round(time.time() - t0, 1)

    with open(P("metrics.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, indent=1, ensure_ascii=False)
    show = {k: metrics[k] for k in ("size_after_scaling", "topology", "colour", "front_pieces_across_by_height")}
    show["silhouette_iou"] = metrics.get("silhouette_iou")
    show["arms"] = ({s: {k: v for k, v in a.items() if k != "profile"} for s, a in metrics["arms"].items()}
                    if metrics["arms"] else None)
    show["budget_preview_triangles"] = metrics.get("budget_preview_triangles")
    show["seconds"] = metrics["seconds"]
    print("GATES " + json.dumps(show, ensure_ascii=False))


if __name__ == "__main__":
    main()
