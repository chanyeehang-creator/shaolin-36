"""Shaolin 36: save a game model (GLB) as an FBX for Mixamo's auto-rigger, and check it reads back.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/export_fbx.py -- <model.glb> <out.fbx>

- Blender's default FBX axes (forward -Z, up Y) turn our character (facing -Y, Z up) to face
  Mixamo's front camera, standing up.
- The texture is packed into the FBX, so the upload is one file.
- Only the main UV channel goes: the second one (outline width) isn't needed by Mixamo, and it is
  rebuilt after rigging (assemble.py).
- Only the `zhizhu_game` mesh goes (body, head, hands): the sash tails (`zhizhu_strips`) get their
  own bones after rigging, so Mixamo can't glue them to the legs.
- The FBX is read back: height, facing (the nose must be at -Y), triangles, texture.
"""
import json
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_gates as mg  # noqa: E402


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    src, out = (os.path.abspath(a) for a in argv[:2])
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.gltf(filepath=src, merge_vertices=True)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    obj = next((o for o in meshes if o.name.startswith("zhizhu_game")), max(meshes, key=lambda o: len(o.data.vertices)))
    for o in list(bpy.data.objects):
        if o is not obj:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.name = os.path.splitext(os.path.basename(out))[0]
    me = obj.data
    for lay in list(me.uv_layers)[1:]:
        me.uv_layers.remove(lay)
    obj.vertex_groups.clear()
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"},
                             path_mode="COPY", embed_textures=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", add_leaf_bones=False)

    # read it back
    back, _ = mg.import_model(out)
    v = mg.verts(back.data)
    head = v[v[:, 2] > v[:, 2].max() - 0.25]
    mid = head[np.abs(head[:, 0]) < 0.02]
    imgs = mg.slot_images(back)
    rec = {"file_mb": round(os.path.getsize(out) / 1e6, 2),
           "height_m": round(float(v[:, 2].max() - v[:, 2].min()), 3),
           "feet_z": round(float(v[:, 2].min()), 3),
           "nose_side": "front (-Y), correct" if mid[:, 1].min() < -abs(mid[:, 1].max()) * 0.5 else "CHECK: face is not at -Y",
           "triangles": sum(len(p.vertices) - 2 for p in back.data.polygons),
           "texture": imgs[0].name if imgs and imgs[0] else None,
           "texture_size": list(imgs[0].size) if imgs and imgs[0] else None}
    print("FBX", json.dumps(rec))


if __name__ == "__main__":
    main()
