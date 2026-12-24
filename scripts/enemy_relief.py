"""Shaolin 36: an enemy's full-detail sculpt seen straight on, as where each pixel's surface lies (enemy_sheets.py reads it).

  blender.cmd -b -P scripts/enemy_relief.py -- <easy|medium|boss|thin|skillful> [...]

Hunyuan's 1.5M-triangle shape, made from Chan's drawings, has the folds, ears and belts carved in that the game's 10,000 triangles
lost, and there are no drawings of the enemies from the side: so the sides' lines are taken from it.
Writes art-source/work/enemy_<which>_relief.npz: for each view (front, back, left, right, and the same four of the head) a
picture of points, x to their left, y up, z ahead, in metres (as the game's GLB), nan where there is nothing.
"""
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
SRC = os.environ.get("ART_SOURCE", os.path.join(ROOT, "art-source"))
sys.path.insert(0, HERE)
import model_gates as mg  # noqa: E402
import model_cleanup as mc  # noqa: E402
from enemy_sheets_marks import GAME, MADE, SCULPT  # noqa: E402

RES, HEAD_RES = 1200, 3000                       # pixels per metre
# which way the camera looks from, with its picture's frame in metres: middle x, middle height, width, height
VIEWS = {"front": 0, "back": 180, "left": 90, "right": -90}   # degrees round the figure (Blender: it faces -Y, its left is +X)
BODY = {"front": (1.90, 1.80), "back": (1.90, 1.80), "left": (0.60, 1.80), "right": (0.60, 1.80)}
HEAD = (0.30, 0.36)                              # from 1.80 m down
CUT = 0.30                                       # from the side: only what lies this near his middle (the arms would hide him)


def points_material():
    mat = bpy.data.materials.new("points")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    geo, emit, clear, mix, out = (nt.nodes.new(k) for k in ("ShaderNodeNewGeometry", "ShaderNodeEmission", "ShaderNodeBsdfTransparent",
                                                            "ShaderNodeMixShader", "ShaderNodeOutputMaterial"))
    nt.links.new(geo.outputs["Position"], emit.inputs["Color"])
    nt.links.new(geo.outputs["Backfacing"], mix.inputs[0])       # (inside a cut-off arm there is nothing)
    nt.links.new(emit.outputs["Emission"], mix.inputs[1])
    nt.links.new(clear.outputs["BSDF"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    return mat


def film(view, size, middle, res, path):
    s = bpy.context.scene
    w, h = size
    s.render.resolution_x, s.render.resolution_y = round(w * res), round(h * res)
    cam = s.camera
    cam.data.ortho_scale = max(w, h)
    cam.data.clip_start = 3 - CUT if view in ("left", "right") and size != HEAD else 0.1
    turn = Matrix.Rotation(np.radians(VIEWS[view]), 4, "Z")
    cam.matrix_world = turn @ Matrix.Translation((0, -3, middle)) @ Matrix.Rotation(np.radians(90), 4, "X")
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    px = np.empty(img.size[0] * img.size[1] * img.channels, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(img.size[1], img.size[0], img.channels)[::-1].copy()
    bpy.data.images.remove(img)
    os.remove(path)
    at = np.stack([px[..., 0], px[..., 2], -px[..., 1]], -1)     # to y up, facing +z
    at[px[..., 3] < 0.5] = np.nan
    return at


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    again = argv.pop(argv.index("--only") + 1).split(",") if "--only" in argv else None      # just these views, the rest as they were
    for which in (a for a in argv if not a.startswith("--")):
        obj, _ = mg.import_model(os.path.join(SRC, f"enemy_{which}", SCULPT.get(which, f"{MADE[which]}_char_enemy_{which}_1.fbx")))
        mg.normalise(obj, mg.STICK["height"])
        # (the game model's arms stretched as enemy_model.py --wrist did: the thin mob's)
        made = json.load(open(os.path.join(SRC, "checks", GAME[which], "enemy_model.json"), encoding="utf-8"))
        wrist = float(made["opts"].get("wrist") or 0)
        if wrist > 0:
            v = mg.verts(obj.data)
            print("STRETCH", {side: mc.fit_arm(v, side, mg.arm(v, side), wrist, 0) for side in (-1, 1)})
            obj.data.vertices.foreach_set("co", v.astype(np.float32).ravel())
            obj.data.update()
        obj.data.materials.clear()
        obj.data.materials.append(points_material())
        s = bpy.context.scene
        s.render.engine = "CYCLES"
        s.cycles.device, s.cycles.samples, s.cycles.max_bounces = "CPU", 1, 0
        s.cycles.use_denoising = s.cycles.use_adaptive_sampling = False
        s.cycles.pixel_filter_type, s.cycles.filter_width = "BOX", 0.01
        s.render.threads_mode, s.render.threads = "FIXED", 2
        s.render.use_persistent_data = s.render.film_transparent = True
        s.view_settings.view_transform = "Raw"
        s.render.image_settings.file_format = "OPEN_EXR"
        s.render.image_settings.color_mode, s.render.image_settings.color_depth = "RGBA", "32"
        cam = bpy.data.cameras.new("eye")
        cam.type = "ORTHO"
        s.camera = bpy.data.objects.new("eye", cam)
        s.collection.objects.link(s.camera)
        out = os.path.join(SRC, "work", f"enemy_{which}_relief")
        got = dict(np.load(out + ".npz")) if again else {}
        for v in VIEWS:
            if not again or v in again:
                got[v] = film(v, BODY[v], 0.90, RES, out + ".exr")
            if not again or "head_" + v in again:
                got["head_" + v] = film(v, HEAD, 1.80 - HEAD[1] / 2, HEAD_RES, out + ".exr")
        np.savez_compressed(out + ".npz", **got)
        print("RELIEF", which, {k: v.shape[:2] for k, v in got.items()})


if __name__ == "__main__":
    main()
