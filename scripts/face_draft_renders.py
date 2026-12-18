"""Shaolin 36: front views of a new head, placed as on the game model, for drawing its face in ink (face_draft.py).

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/face_draft_renders.py -- <game.glb> <head.glb> <out_dir> [--px 1600] [--width 0.22]

The head is placed exactly as head_preview.py puts it on the game model (same chin, crown and neck), so a drawing made
on these pictures projects straight back onto it. Orthographic, from the front (looking along +Y), --width metres
across, --px pixels square, centred on the face:
- paint.png: the head's own texture, no light (what Hunyuan painted: brows, liner, irises, lips, shading);
- shade.png: the shape alone, plain grey under a soft light from the upper left (to read the nose and lips);
- depth.npy, normal.npy: per pixel, the surface's distance (metres, nan = nothing) and its normal (x, y, z);
- mapping.json: px_per_m, the picture's centre (x, z) in metres, the head's landmarks, and the old head's.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import head_face as hf  # noqa: E402
import head_preview as hp  # noqa: E402
import model_gates as mg  # noqa: E402


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"px": "1600", "width": "0.22"}
    pos, i = [], 0
    while i < len(argv):
        if argv[i].startswith("--") and argv[i][2:] in opts:
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(argv[i])
            i += 1
    if len(pos) != 3:
        raise SystemExit(__doc__)
    return [os.path.abspath(p) for p in pos], {"px": int(opts["px"]), "width": float(opts["width"])}


def emission_material(name, img=None, grey=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if img is not None:
        em = nt.nodes.new("ShaderNodeEmission")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs[0], em.inputs[0])
        nt.links.new(em.outputs[0], out.inputs[0])
    else:
        bsdf = nt.nodes.new("ShaderNodeBsdfDiffuse")
        bsdf.inputs[0].default_value = (grey, grey, grey, 1)
        nt.links.new(bsdf.outputs[0], out.inputs[0])
    return mat


def main():
    (game_path, head_path, out_dir), o = parse()
    os.makedirs(out_dir, exist_ok=True)
    rec = {}
    P = hp.place(game_path, head_path, rec)
    head, game = P["head"], P["game"]
    for ob in list(bpy.data.objects):
        if ob.type == "MESH" and ob is not head:
            bpy.data.objects.remove(ob, do_unlink=True)
        elif ob.type == "ARMATURE":
            bpy.data.objects.remove(ob, do_unlink=True)
    v = mg.verts(head.data)
    lm = hf.landmarks(v)
    W, S = o["px"], o["width"]
    cx, cz = 0.0, lm["nose_z"] + 0.01
    ppm = W / S

    # the camera, orthographic from the front
    sc = bpy.context.scene
    cam_data = bpy.data.cameras.new("front")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = S
    cam = bpy.data.objects.new("front", cam_data)
    sc.collection.objects.link(cam)
    cam.location = (cx, -2.0, cz)
    cam.rotation_euler = (math.pi / 2, 0, 0)
    sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = W
    sc.render.resolution_percentage = 100
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.render.film_transparent = True
    world = sc.world or bpy.data.worlds.new("w")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (1, 1, 1, 1)
    bg.inputs[1].default_value = 0.0

    # paint: the texture, unlit
    img = hp.texture_of(head)
    head.data.materials.clear()
    head.data.materials.append(emission_material("paint", img))
    sc.render.filepath = os.path.join(out_dir, "paint.png")
    bpy.ops.render.render(write_still=True)

    # shade: plain grey under a soft key light from the upper left and front
    head.data.materials.clear()
    head.data.materials.append(emission_material("plain", grey=0.8))
    sun = bpy.data.lights.new("key", "SUN")
    sun.energy = 3.0
    sun.angle = math.radians(20)
    so = bpy.data.objects.new("key", sun)
    sc.collection.objects.link(so)
    so.rotation_euler = (math.radians(60), math.radians(-25), math.radians(-20))
    bg.inputs[1].default_value = 0.35
    sc.render.film_transparent = True
    sc.render.filepath = os.path.join(out_dir, "shade.png")
    bpy.ops.render.render(write_still=True)

    # depth and normals per pixel (rays along +Y)
    me = head.data
    bvh = BVHTree.FromPolygons([tuple(x) for x in v], [tuple(p.vertices) for p in me.polygons])
    depth = np.full((W, W), np.nan, np.float32)
    normal = np.zeros((W, W, 3), np.float32)
    xs = cx + (np.arange(W) + 0.5 - W / 2) / ppm
    zs = cz - (np.arange(W) + 0.5 - W / 2) / ppm
    for r, z in enumerate(zs):
        for c, x in enumerate(xs):
            hit, n, _, d = bvh.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
            if hit is not None:
                depth[r, c] = hit.y
                normal[r, c] = n
    np.save(os.path.join(out_dir, "depth.npy"), depth)
    np.save(os.path.join(out_dir, "normal.npy"), normal)
    mapping = {"px": W, "px_per_m": ppm, "centre_x": cx, "centre_z": cz,
               "note": "col = (x - centre_x) * px_per_m + px/2; row = (centre_z - z) * px_per_m + px/2",
               "landmarks": {k: round(float(x), 5) for k, x in lm.items()}, "placing": rec}
    with open(os.path.join(out_dir, "mapping.json"), "w", encoding="utf-8") as fh:
        json.dump(mapping, fh, indent=1)
    print("DRAFTRENDERS", json.dumps({k: mapping[k] for k in ("px_per_m", "centre_x", "centre_z", "landmarks")}))


if __name__ == "__main__":
    main()
