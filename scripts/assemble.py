"""Shaolin 36: put the rigged character together for Godot.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/assemble.py -- <rigged.fbx> <game.glb> <out.glb> [--chains 3] [--bones 3]

<rigged.fbx> is Mixamo's download (body, head and hands on its 65-bone skeleton); <game.glb> is
game_model.py's output, which also holds the sash tails (`zhizhu_strips`) and the texture.

1. Mixamo's file: its one-frame T-pose take is cleared, and the armature's centimetre scale and
   axis turn are applied, so Godot gets a 1-unit skeleton.
2. The sash tails are added with --chains chains of --bones bones side by side across them, each
   chain hanging from the hips (StripN_1 at the knot ... StripN_<bones> at the bottom). Weights: the
   top band stays on the hips (the knot doesn't move), then each bone takes its stretch, blended
   with its neighbours, and across the tails each vertex is shared between the two nearest chains.
   Godot swings these chains (SpringBoneSimulator3D).
3. Outline width (UV2.x) is rebuilt: head_scale on the head piece (read from the game file's UV2),
   1 elsewhere.
4. Both meshes get one material with the game texture (`<game>_tone.png`), and everything is exported
   as one GLB: armature + zhizhu_game + zhizhu_strips, no animation.
"""
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import head_swap as hs  # noqa: E402

TOP_BAND = 0.12     # the top 12% of each chain's length stays on the hips, fading into the first bone


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"chains": "3", "bones": "3"}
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
    return [os.path.abspath(p) for p in pos], {k: int(v) for k, v in opts.items()}


def world_verts(obj):
    co = np.empty(len(obj.data.vertices) * 3, np.float32)
    obj.data.vertices.foreach_get("co", co)
    m = np.array(obj.matrix_world)
    return co.reshape(-1, 3).astype(np.float64) @ m[:3, :3].T + m[:3, 3]


def select_only(*objs, active=None):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]


def load_rig(path):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=path)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    body = max(meshes, key=lambda o: len(o.data.vertices))
    take = [o.animation_data.action.name for o in [arm] + meshes if o.animation_data and o.animation_data.action]
    for o in [arm] + meshes:
        o.animation_data_clear()
    for o in meshes:
        if o is not body:
            bpy.data.objects.remove(o, do_unlink=True)
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    # apply the centimetre scale and the axis turn to the armature and the mesh
    select_only(arm, body, active=arm)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    body.name = body.data.name = "zhizhu_game"
    arm.name = "zhizhu_rig"
    return arm, body, take


def load_game(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path, merge_vertices=True)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = {o.name.split(".")[0]: o for o in new if o.type == "MESH"}
    for o in meshes.values():
        select_only(o)
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in new:
        if o.type != "MESH" and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    return meshes


def head_piece(obj):
    lab = hs.part_labels(obj.data)
    v = world_verts(obj)
    sizes = np.bincount(lab)
    others = [i for i in np.flatnonzero(sizes) if i != np.argmax(sizes)]
    best = max(others, key=lambda i: v[lab == i, 2].max())
    return lab == best


def outline_uv2(obj, w):
    me = obj.data
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    while len(me.uv_layers) > 1:
        me.uv_layers.remove(me.uv_layers[-1])
    lay = me.uv_layers.new(name="outline_width")
    lay.data.foreach_set("uv", np.column_stack([w[lv], np.zeros(len(lv))]).astype(np.float32).ravel())
    me.uv_layers.active = me.uv_layers[0]
    me.uv_layers[0].active_render = True


def strip_chains(arm, strips, n_chains, n_bones, hips_name):
    """Add the chains in edit mode; returns [(chain x, [bone names], top z, bottom z)]."""
    v = world_verts(strips)
    z_top = float(v[:, 2].max())
    xs = np.quantile(v[:, 0], (np.arange(n_chains) + 0.5) / n_chains)
    half = 0.5 * (xs[1] - xs[0]) if n_chains > 1 else 0.05
    inv = arm.matrix_world.inverted()
    select_only(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    chains = []
    for c, x in enumerate(xs):
        band = v[np.abs(v[:, 0] - x) < max(half, 0.02)]
        z_bot = float(np.quantile(band[:, 2], 0.02))
        zs = np.linspace(z_top, z_bot, n_bones + 1)
        pts = []
        for z in zs:
            sl = band[np.abs(band[:, 2] - z) < 0.03]
            pts.append(np.array([x, float(np.median(sl[:, 1])) if len(sl) else float(np.median(band[:, 1])), z]))
        names, parent = [], eb[hips_name]
        for j in range(n_bones):
            b = eb.new(f"Strip{c}_{j + 1}")
            b.head = inv @ Vector(pts[j])
            b.tail = inv @ Vector(pts[j + 1])
            b.roll = 0.0
            b.parent = parent
            b.use_connect = j > 0
            parent = b
            names.append(b.name)
        chains.append((float(x), names, z_top, z_bot))
    bpy.ops.object.mode_set(mode="OBJECT")
    return chains


def strip_weights(strips, chains, hips_name):
    v = world_verts(strips)
    n = len(v)
    xs = np.array([c[0] for c in chains])
    # across: share between the two nearest chains
    across = np.zeros((n, len(chains)))
    if len(chains) == 1:
        across[:, 0] = 1
    else:
        f = np.clip(np.interp(v[:, 0], xs, np.arange(len(chains))), 0, len(chains) - 1)
        i0 = np.minimum(np.floor(f).astype(int), len(chains) - 2)
        t = f - i0
        across[np.arange(n), i0] = 1 - t
        across[np.arange(n), i0 + 1] += t
    groups = {hips_name: np.zeros(n)}
    for c, (x, names, z_top, z_bot) in enumerate(chains):
        t = np.clip((z_top - v[:, 2]) / (z_top - z_bot), 0, 1)
        hips = np.clip(1 - t / TOP_BAND, 0, 1)
        nb = len(names)
        pos = t * nb - 0.5
        w = np.stack([np.clip(1 - np.abs(pos - j), 0, 1) for j in range(nb)], 1)
        w[pos < 0, 0] = 1                  # above the first bone's middle: the first bone
        w[pos > nb - 1, nb - 1] = 1        # below the last bone's middle: the last bone
        w /= w.sum(1, keepdims=True)
        w *= (1 - hips)[:, None]
        groups[hips_name] += across[:, c] * hips
        for j, name in enumerate(names):
            groups[name] = across[:, c] * w[:, j]
    strips.vertex_groups.clear()
    for name, wt in groups.items():
        vg = strips.vertex_groups.new(name=name)
        for val in np.unique(np.round(wt, 3)):
            if val > 0.001:
                vg.add(np.flatnonzero(np.round(wt, 3) == val).tolist(), float(val), "REPLACE")
    total = sum(groups.values())
    return {"vertices": n, "weight_sum_min": round(float(total.min()), 3), "weight_sum_max": round(float(total.max()), 3)}


def game_material(tone_path):
    img = bpy.data.images.load(tone_path)
    mat = bpy.data.materials.new("zhizhu_game")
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


def main():
    (rig_path, game_path, out), o = parse()
    arm, body, take = load_rig(rig_path)
    hips = next(b.name for b in arm.data.bones if b.name.endswith("Hips"))
    game = load_game(game_path)
    gm, strips = game["zhizhu_game"], game.get("zhizhu_strips")
    tr = lambda ob: sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if abs(tr(body) - tr(gm)) > 0.01 * tr(gm):
        raise SystemExit(f"the rigged body ({tr(body)} triangles) is not this game file's ({tr(gm)}): its texture "
                         "layout won't match. Rig the FBX that export_fbx.py made from this game file.")
    # the game file's head piece: the vertices whose outline width (UV2.x) is below 1
    uv2 = gm.data.uv_layers.get("outline_width") or gm.data.uv_layers[-1]
    lw = np.empty(len(gm.data.loops) * 2, np.float32)
    uv2.data.foreach_get("uv", lw)
    head_scale = float(lw[0::2].min())
    lv = np.empty(len(gm.data.loops), np.int32)
    gm.data.loops.foreach_get("vertex_index", lv)
    g_head = np.zeros(len(gm.data.vertices), bool)
    g_head[lv[lw[0::2] < 0.99]] = True
    # Mixamo may move or rescale a little: fit the game file onto the rigged body by height and floor,
    # and across by the head (the same piece in both files)
    vb, vg = world_verts(body), world_verts(gm)
    head = head_piece(body)
    s = float(np.ptp(vb[:, 2]) / np.ptp(vg[:, 2]))
    hb, hg = vb[head], vg[g_head]
    shift = np.array([0.5 * (hb[:, 0].min() + hb[:, 0].max()) - s * 0.5 * (hg[:, 0].min() + hg[:, 0].max()),
                      0.5 * (hb[:, 1].min() + hb[:, 1].max()) - s * 0.5 * (hg[:, 1].min() + hg[:, 1].max()),
                      vb[:, 2].min() - s * vg[:, 2].min()])
    rec = {"rig": os.path.basename(rig_path), "game": os.path.basename(game_path), "take_cleared": take,
           "fit_scale": round(s, 4), "fit_shift": [round(float(x), 4) for x in shift],
           "head_scale": round(head_scale, 4), "bones_from_mixamo": len(arm.data.bones)}
    bpy.data.objects.remove(gm, do_unlink=True)

    outline_uv2(body, np.where(head, head_scale, 1.0).astype(np.float32))
    rec["head_piece_vertices"] = int(head.sum())
    mat = game_material(os.path.splitext(game_path)[0] + "_tone.png")
    body.data.materials.clear()
    body.data.materials.append(mat)

    if strips is not None:
        sv = world_verts(strips) * s + shift
        strips.data.vertices.foreach_set("co", sv.astype(np.float32).ravel())
        strips.matrix_world.identity()
        strips.data.update()
        strips.name = strips.data.name = "zhizhu_strips"
        chains = strip_chains(arm, strips, o["chains"], o["bones"], hips)
        rec["strip_chains"] = [{"x": round(x, 3), "bones": names, "top_z": round(zt, 3), "bottom_z": round(zb, 3)}
                               for x, names, zt, zb in chains]
        rec["strip_weights"] = strip_weights(strips, chains, hips)
        outline_uv2(strips, np.ones(len(strips.data.vertices), np.float32))
        strips.data.materials.clear()
        strips.data.materials.append(mat)
        strips.parent = arm
        mod = strips.modifiers.new("Armature", "ARMATURE")
        mod.object = arm
    rec["bones"] = len(arm.data.bones)

    objs = [arm, body] + ([strips] if strips is not None else [])
    select_only(*objs, active=arm)
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_animations=False,
                              export_skins=True, export_image_format="AUTO")
    rec["glb_mb"] = round(os.path.getsize(out) / 1e6, 2)
    rec["triangles"] = sum(len(p.vertices) - 2 for ob in objs[1:] for p in ob.data.polygons)
    print("ASSEMBLE", json.dumps(rec))
    with open(os.path.splitext(out)[0] + "_assemble.json", "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)


if __name__ == "__main__":
    main()
