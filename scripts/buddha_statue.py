"""The Buddha hall's statue (the environment brief, step E4), from Chan's own model (an .fbx of 1.5 million triangles, kept as it
is, outside the repo): a light copy for the game, and pictures of the full model from the front to draw its paper lines from.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/buddha_statue.py -- <model.fbx> [triangles]
  python scripts/buddha_lines.py

Writes game/art/room/buddha.glb (one metre tall, standing on y = 0, facing +Z) and, for buddha_lines.py,
art-source/buddha/normal.png (the way each spot faces, from the front) and height.png (how far forward it is).
Its UV is where a spot lies in those pictures; spots that face away from the front get the picture's empty corner.
"""
import math
import os
import sys

import bpy
import mathutils

SPAN = 1.1       # what the pictures take in, in statue heights (square, its foot 0.05 above the bottom edge)
PIXELS = 2048
FRONT = 0.12     # a triangle facing the front less than this (cosine) has no lines


def picture(statue, path, colour):
    """Renders the statue from the front with the colour each spot is given by `colour` (nodes, a socket), nothing added."""
    mat = bpy.data.materials.new(os.path.basename(path))
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    glow, out = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeOutputMaterial")
    links.new(colour(nodes, links), glow.inputs["Color"])
    links.new(glow.outputs[0], out.inputs["Surface"])
    statue.data.materials.clear()
    statue.data.materials.append(mat)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def scaled(nodes, links, socket, scale, add):
    node = nodes.new("ShaderNodeVectorMath")
    node.operation = "MULTIPLY_ADD"
    links.new(socket, node.inputs[0])
    node.inputs[1].default_value, node.inputs[2].default_value = scale, add
    return node.outputs[0]


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    triangles = int(args[1]) if len(args) > 1 else 16000
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    raw = os.path.join(root, "art-source", "buddha")
    os.makedirs(raw, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=args[0])
    statue = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    bpy.context.view_layer.objects.active = statue
    statue.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    low = [min(v.co[i] for v in statue.data.vertices) for i in range(3)]
    high = [max(v.co[i] for v in statue.data.vertices) for i in range(3)]
    size = 1 / (high[2] - low[2])
    statue.data.transform(mathutils.Matrix.Scale(size, 4)
                          @ mathutils.Matrix.Translation((-(low[0] + high[0]) / 2, -(low[1] + high[1]) / 2, -low[2])))
    statue.data.polygons.foreach_set("use_smooth", [True] * len(statue.data.polygons))

    # The full model from the front (Blender's -Y).
    scene = bpy.context.scene
    camera = bpy.data.objects.new("front", bpy.data.cameras.new("front"))
    scene.collection.objects.link(camera)
    camera.data.type, camera.data.ortho_scale = "ORTHO", SPAN
    camera.location, camera.rotation_euler = (0, -5, 0.5), (math.pi / 2, 0, 0)
    scene.camera = camera
    scene.render.engine, scene.cycles.samples, scene.cycles.use_denoising = "CYCLES", 8, False
    scene.render.resolution_x = scene.render.resolution_y = PIXELS
    scene.render.image_settings.color_depth = "16"
    scene.view_settings.view_transform = "Raw"
    geometry = lambda nodes, out: nodes.new("ShaderNodeNewGeometry").outputs[out]
    picture(statue, os.path.join(raw, "normal.png"), lambda n, l: scaled(n, l, geometry(n, "Normal"), (0.5,) * 3, (0.5,) * 3))

    def forward(n, l):   # 0.5 half way back, more toward the front
        split = n.new("ShaderNodeSeparateXYZ")
        l.new(scaled(n, l, geometry(n, "Position"), (-1,) * 3, (0.5,) * 3), split.inputs[0])
        return split.outputs[1]
    picture(statue, os.path.join(raw, "height.png"), forward)

    # The light copy.
    statue.data.materials.clear()
    fewer = statue.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = triangles / len(statue.data.polygons)
    bpy.ops.object.modifier_apply(modifier="fewer")
    mesh = statue.data
    uv = mesh.uv_layers.new(name="front") if not mesh.uv_layers else mesh.uv_layers[0]
    for face in mesh.polygons:      # (a whole triangle at a time, so none stretches from the picture to its corner)
        front = -face.normal.y > FRONT
        for i in face.loop_indices:
            x, _, z = mesh.vertices[mesh.loops[i].vertex_index].co
            uv.data[i].uv = (x / SPAN + 0.5, (z + (SPAN - 1) / 2) / SPAN) if front else (0.002, 0.002)
    out = os.path.join(root, "game", "art", "room", "buddha.glb")
    bpy.ops.export_scene.gltf(filepath=out, use_selection=True, export_animations=False, export_materials="NONE")
    print(f"buddha: {len(mesh.polygons)} triangles, {mesh.vertices[0].co[:]} -> {out}")


main()
