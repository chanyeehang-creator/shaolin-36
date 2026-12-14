"""Shaolin 36: try a newly generated head on the game model, without putting it in the game.

  D:\\Tools\\Blender\\blender.cmd -b -P scripts/head_preview.py -- <game.glb> <head.glb> <out.glb> <checks_dir>
        [--tex 2048] [--smooth-face 1] [--normal-iter 40]

<game.glb> is the game's rigged model (the newest art-source/work/..._body.glb, as in game/art/characters/zhizhu/).
Writes <out.glb>: the same rig, body, skirt and strips, with the game's head piece swapped for <head.glb>, ready to be
filmed in Godot with "--hero <out.glb>" (the hand studio, pose shots, room shots), and <checks_dir>/head_preview.json.

1. The game's head piece (UV2.x between 0 and 1, face_fit.head_mask) is measured: chin, crown, and the ring where it
   meets the body's neck.
2. The new head bust is scaled so its chin and crown land on the old head's (he keeps the same head size), cut level at
   the old ring, its hidden inner wall dropped (Hunyuan busts are double-walled), its neck centred on the old ring and
   blended to it per direction (head_swap.py's steps).
3. Reduced to the old head piece's triangle count, so the comparison is at the game's detail.
4. Weighted like the old piece: each point takes the bone weights of the nearest old points (Head over the face,
   Neck and Spine2 down the neck).
5. The game's outline width (UV2.x): 0.84 on the head as assemble.py gives it, 30% over the middle of the face and 10%
   over the eyes (as face_build.py does; the eyes are found from the texture's dark on the front).
   With --smooth-face 1 (default) the face's shading normals come from a smoother copy, as face_build.py did for the
   game's head, so the one light step crosses the face as one clean shape; 0 keeps the head's own normals.
6. Its texture is baked as the game's was (game_model.py): new UVs with the face as one piece projected from the front
   (x --face-uv against the rest), painted from the full-detail head in the game's three ink tones (model_gates'
   tone_socket), at --tex square, as a second material (the game's ink shader keeps each surface's texture). The
   back of the head and the neck keep the dark shading Hunyuan painted there (Chan, 2026-12-10); --clean-back 1 makes
   everything behind the ears plain paper instead (tone_clean).
   With --unlit 1 and a <draft>_unlit.png beside the draft, that mask becomes the head material's emission texture:
   the game shows it without the light's shadow step (ink.gdshader's unlit). Off by default.
   With --face-draft <draft.png> (face_draft.py, beside its mapping.json) the front of the face takes the ink drawing
   instead of the paint: a second bake projects the drawing from the front onto the game-detail head's own surface
   where it looks forward, blending back to the paint as it turns to the side (the drawing is made from the same
   paint, so the two meet without a seam). Projected onto the full-detail head instead, the eyelids and sockets, which
   don't face straight forward, kept the old paint and drew the old lashes and iris in.
   The eyes' inner walls and the mouth's slit are pushed forward onto the front surface (to_front). With
   --smooth-features 1 the eye sockets, the nose wings (not the nose's middle) and the lips are smoothed on the
   game-detail head before the bake, then the face lightly, as face_build.py did for the game's head: at 3,000
   triangles the sockets fold, and the outline shell pokes through the folds and the nostrils as black shards. The eyes'
   places come from the draft's eyes.json when there is one. The outline over the eyes and the nostrils drops to 10%,
   and (--sink 1, default) the shell is sunk 1 cm behind the face's front along the line of sight (UV2.y, read by
   ink_outline.gdshader), so it still draws the face's silhouette but can't poke through its creases.
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, kdtree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import face_build as fb  # noqa: E402
import face_fit as ff  # noqa: E402
import game_model as gm  # noqa: E402
import head_face as hf  # noqa: E402
import head_swap as hs  # noqa: E402
import model_gates as mg  # noqa: E402

OUTLINE_HEAD = fb.OUTLINE_HEAD


def parse():
    argv = sys.argv[sys.argv.index("--") + 1:]
    opts = {"tex": "1024", "smooth-face": "1", "normal-iter": "70", "face-uv": "150", "clean-back": "0", "face-draft": "",
            "smooth-features": "0", "tuck": "0", "sink": "1", "unlit": "0", "rebuild-eyes": "0"}
    pos, i = [], 0
    while i < len(argv):
        if argv[i].startswith("--") and argv[i][2:] in opts:
            opts[argv[i][2:]] = argv[i + 1]
            i += 2
        else:
            pos.append(argv[i])
            i += 1
    if len(pos) != 4:
        raise SystemExit(__doc__)
    draft = os.path.abspath(opts.pop("face-draft")) if opts["face-draft"] else None
    o = {k: int(v) for k, v in opts.items()}
    o["face-draft"] = draft
    return [os.path.abspath(p) for p in pos], o


def loop_verts(me):
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    return lv


def delete_verts(obj, mask):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(mask)], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def texture_of(obj):
    for m in obj.data.materials:
        for n in (m.node_tree.nodes if m and m.node_tree else []):
            if n.type == "TEX_IMAGE" and n.image:
                return n.image
    return None


def to_front(lo, hi, areas):
    """Push every point of `lo` inside `areas` (ellipses on the face: x, z, half width, half height) that lies behind the
    full-detail head's front surface forward onto it (rays along +Y). Head 3's eyes have deep inner walls behind the lids
    (and the lips a slit): at the game's detail the thin lids open and those walls show their backs, which the outline
    shell draws black. The lids, brows and cheeks are on the front surface already and don't move."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    deps = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(hi, deps)
    v = mg.verts(lo.data)
    inside = np.zeros(len(v), bool)
    for ex, ez, rx, rz in areas:
        inside |= ((v[:, 0] - ex) / rx) ** 2 + ((v[:, 2] - ez) / rz) ** 2 < 1
    inside &= v[:, 1] < 0
    moved = []
    for i in np.flatnonzero(inside):
        hit, _, _, _ = bvh.ray_cast(Vector((v[i, 0], -1.0, v[i, 2])), Vector((0, 1, 0)))
        if hit is not None and v[i, 1] > hit.y + 0.0005:
            moved.append(v[i, 1] - hit.y)
            v[i, 1] = hit.y
    hs.set_verts(lo, v)
    return {"points_in_areas": int(inside.sum()), "pushed_forward": len(moved),
            "pushed_mm_max": round(float(max(moved) * 1000), 1) if moved else 0.0}


def drop_hidden(obj, tilt=35.0, reach=1.0):
    """Delete every triangle that can't be seen from outside: Hunyuan built head 3 double-walled (a copy of the skin
    about 2 mm inside, joined to the outer skin, so the cut at the neck doesn't free it). At the game's detail the two
    skins cross and the inner one shows through as black and white shards. A triangle stays if any of five rays from
    it (along its normal, and tilted `tilt` degrees four ways) gets out of the head."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me = obj.data
    bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())
    c = np.empty(len(me.polygons) * 3, np.float32)
    n = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", c)
    me.polygons.foreach_get("normal", n)
    c, n = c.reshape(-1, 3), n.reshape(-1, 3)
    t = math.tan(math.radians(tilt))
    seen = np.zeros(len(c), bool)
    for i in range(len(c)):
        ni = Vector(n[i])
        a1 = ni.orthogonal().normalized()
        a2 = ni.cross(a1)
        p = Vector(c[i]) + ni * 1e-4
        for d in (ni, (ni + a1 * t).normalized(), (ni - a1 * t).normalized(), (ni + a2 * t).normalized(), (ni - a2 * t).normalized()):
            if bvh.ray_cast(p, d, reach)[0] is None:
                seen[i] = True
                break
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.flatnonzero(~seen)], context="FACES")
    bm.to_mesh(me)
    bm.free()
    me.update()
    return {"triangles": int(len(c)), "hidden_deleted": int((~seen).sum())}


def drop_backward(obj, reach=0.15):
    """Inner-skin bits drop_hidden kept (their rays got out through the eye openings): every triangle on the front half
    that faces backward and has skin in front of it (a ray from it toward the front hits the head) goes. The game hides
    backward faces, so through them the outline's inside showed as black."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me = obj.data
    bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())
    c = np.empty(len(me.polygons) * 3, np.float32)
    n = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", c)
    me.polygons.foreach_get("normal", n)
    c, n = c.reshape(-1, 3), n.reshape(-1, 3)
    gone = []
    for i in np.flatnonzero((c[:, 1] < -0.02) & (n[:, 1] > 0.05)):
        if bvh.ray_cast(Vector(c[i]) + Vector((0, -1e-4, 0)), Vector((0, -1, 0)), reach)[0] is not None:
            gone.append(i)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context="FACES")
    bm.to_mesh(me)
    bm.free()
    me.update()
    return {"backward_hidden_deleted": len(gone)}


def close_openings(obj, z_above, smallest=300):
    """After drop_hidden: loose bits of the inner skin smaller than `smallest` points go, and every opening left in the
    skin above z_above (the eyes, nostrils and mouth, whose inside was the inner skin) is closed with one surface facing
    out like the skin round it. The neck's opening (below z_above) stays."""
    me = obj.data
    lab = hs.part_labels(me)
    ids, counts = np.unique(lab, return_counts=True)
    small = np.isin(lab, ids[counts < smallest])
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(small)], context="VERTS")
    edges = [e for e in bm.edges if e.is_boundary and min(v.co.z for v in e.verts) > z_above]
    filled = bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]
    tri = bmesh.ops.triangulate(bm, faces=filled, quad_method="BEAUTY", ngon_method="BEAUTY")["faces"]
    turned = 0
    for f in tri:
        f.normal_update()
        nb = [g for e in f.edges for g in e.link_faces if g is not f and g not in tri]
        if nb:
            ref = sum((g.normal for g in nb), f.normal * 0)
            if f.normal.dot(ref) < 0:
                f.normal_flip()
                turned += 1
    left = sum(1 for e in bm.edges if e.is_boundary and min(v.co.z for v in e.verts) > z_above)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return {"loose_points_dropped": int(small.sum()), "rim_edges": len(edges), "closing_triangles": len(tri),
            "turned": turned, "open_edges_left": left}


def front_depth(bvh, ex, ez, rx, rz, step=0.001, blur=0.0035):
    """The full-detail head's front surface (rays along +Y) over an ellipse's box, softened over `blur` metres:
    returns a function (x, z) -> y."""
    from mathutils import Vector
    xs = np.arange(ex - rx - 3 * blur, ex + rx + 3 * blur, step)
    zs = np.arange(ez - rz - 3 * blur, ez + rz + 3 * blur, step)
    depth = np.full((len(zs), len(xs)), np.nan)
    for r_, z in enumerate(zs):
        for c_, x in enumerate(xs):
            hit, _, _, _ = bvh.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
            if hit is not None:
                depth[r_, c_] = hit.y
    depth = np.where(np.isnan(depth), np.nanmax(depth), depth)
    k = np.exp(-0.5 * (np.arange(-3 * blur, 3 * blur + step / 2, step) / blur) ** 2)
    k /= k.sum()
    depth = np.apply_along_axis(lambda r_: np.convolve(np.pad(r_, len(k) // 2, mode="edge"), k, "valid"), 1, depth)
    depth = np.apply_along_axis(lambda c_: np.convolve(np.pad(c_, len(k) // 2, mode="edge"), k, "valid"), 0, depth)

    def at(x, z):
        fx = np.interp(x, xs, np.arange(len(xs)))
        fz = np.interp(z, zs, np.arange(len(zs)))
        x0, z0 = int(np.clip(np.floor(fx), 0, len(xs) - 2)), int(np.clip(np.floor(fz), 0, len(zs) - 2))
        tx, tz = fx - x0, fz - z0
        return (depth[z0, x0] * (1 - tx) * (1 - tz) + depth[z0, x0 + 1] * tx * (1 - tz)
                + depth[z0 + 1, x0] * (1 - tx) * tz + depth[z0 + 1, x0 + 1] * tx * tz)
    return at


def rebuild_eyes(lo, hi, areas):
    """Replace each eye opening's mesh: at the game's detail head 3's eyelids fold, and the socket walls behind them
    show through or (pushed forward) lie on top of the lids and flicker. The triangles inside each area (an ellipse on
    the face: x, z, half width, half height; the front only) are deleted, the hole filled, divided evenly, and the new
    patch laid on the full-detail head's front surface, softened. One clean layer; the drawing draws the eye."""
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromObject(hi, bpy.context.evaluated_depsgraph_get())
    me = lo.data
    bm = bmesh.new()
    bm.from_mesh(me)
    rec = {"deleted": 0, "patch_points": 0}
    surf = [front_depth(bvh, *a_) for a_ in areas]

    def which(co, grow=1.0):
        for i, (ex, ez, rx, rz) in enumerate(areas):
            if co.y < -0.02 and ((co.x - ex) / (rx * grow)) ** 2 + ((co.z - ez) / (rz * grow)) ** 2 < 1:
                return i
        return -1

    old = bm.faces.layers.int.new("old")
    for f in bm.faces:
        f[old] = 1
    gone = [f for f in bm.faces if which(f.calc_center_median()) >= 0]
    rec["deleted"] = len(gone)
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    edges = [e for e in bm.edges if e.is_boundary and which((e.verts[0].co + e.verts[1].co) / 2, 1.8) >= 0]
    rec["rim_edges"] = len(edges)
    rim = {v for e in edges for v in e.verts}
    rim_at = {tuple(round(c_, 6) for c_ in v.co) for v in rim}      # (the fill's operations invalidate the references)
    filled = bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]
    for f in filled:
        f[old] = 0
    tri = bmesh.ops.triangulate(bm, faces=filled, quad_method="BEAUTY", ngon_method="BEAUTY")["faces"]
    hole = set(edges)
    inner = list({e for f in tri for e in f.edges if e not in hole})      # the rim's own edges stay as they are
    bmesh.ops.subdivide_edges(bm, edges=inner, cuts=2, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if f[old] == 0], quad_method="BEAUTY", ngon_method="BEAUTY")
    rim = {v for v in bm.verts if tuple(round(c_, 6) for c_ in v.co) in rim_at}
    new = [v for v in bm.verts if v not in rim and v.link_faces and all(f[old] == 0 for f in v.link_faces)]
    # the patch's depth: a smooth surface (quadratic in x and z) fitted through its own rim, so it carries the skin
    # evenly across the opening (the closed full-detail head is uneven there: one eye came out sunk, and the drawing
    # slid against the lids when seen a little off the front)
    fits = []
    for i in range(len(areas)):
        pts = np.array([tuple(v.co) for v in rim if which(v.co, 1.8) == i])
        if len(pts) < 6:
            fits.append(None)
            continue
        A = np.column_stack([np.ones(len(pts)), pts[:, 0], pts[:, 2], pts[:, 0] ** 2, pts[:, 0] * pts[:, 2], pts[:, 2] ** 2])
        fits.append(np.linalg.lstsq(A, pts[:, 1], rcond=None)[0])
    surf = [(lambda c_: (lambda x, z: float(c_ @ [1, x, z, x * x, x * z, z * z])))(c_) if c_ is not None else surf[i]
            for i, c_ in enumerate(fits)]
    rec["rim_fit_points"] = [int(sum(1 for v in rim if which(v.co, 1.8) == i)) for i in range(len(areas))]
    # relax the new points across the patch (the rim stays), then lay them on that surface
    for _ in range(25):
        moves = {}
        for v in new:
            nb = [e.other_vert(v).co for e in v.link_edges]
            if nb:
                moves[v] = sum(nb, v.co * 0) / len(nb)
        for v, c in moves.items():
            v.co.x, v.co.z = c.x, c.z
    for v in new:
        i = which(v.co, 1.8)
        if i >= 0:
            v.co.y = surf[i](v.co.x, v.co.z)
    # the border: the rim stays where it is; the rim and the ring round it eased into each other (no step)
    # the patch looks forward (it is a surface seen from the front): any triangle the fill wound the other way is turned
    flipped = 0
    for f in bm.faces:
        if f[old] == 0:
            f.normal_update()
            if f.normal.y > 0:
                f.normal_flip()
                flipped += 1
    rec["patch_turned"] = flipped
    bm.faces.layers.int.remove(old)
    rec["patch_points"] = len(new)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return rec


def eye_surface(lo, hi, areas, step=0.001, blur=0.0025, relax=12):
    """Rebuild the eye openings as clean surfaces: at the game's detail head 3's eyelid triangles cross over each other,
    so single triangles caught the light (white shards) or turned their backs (the outline shell showed black). Inside
    each area (an ellipse on the face: x, z, half width, half height; full within half of it, easing out) the points are
    relaxed sideways (so no triangle overlaps another, seen from the front), then take their depth from the full-detail
    head's front surface, softened over `blur` metres. The eye keeps head 3's own depth, without the folds; the drawing
    draws it, as on the game's current head."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromObject(hi, bpy.context.evaluated_depsgraph_get())
    me = lo.data
    v = mg.verts(me)
    edges = fb.group_edges(me, np.arange(len(v)), np.ones(len(v), bool))
    w = np.zeros(len(v))
    for ex, ez, rx, rz in areas:
        w = np.maximum(w, fb.ellipse_w(v[:, [0, 2]], ex, ez, rx, rz, 0.5))
    w *= v[:, 1] < 0
    relaxed = fb.smooth(v, edges, w, relax)
    v[:, 0] += (relaxed[:, 0] - v[:, 0]) * w
    v[:, 2] += (relaxed[:, 2] - v[:, 2]) * w
    moved = []
    for ex, ez, rx, rz in areas:
        xs = np.arange(ex - rx - 3 * blur, ex + rx + 3 * blur, step)
        zs = np.arange(ez - rz - 3 * blur, ez + rz + 3 * blur, step)
        depth = np.full((len(zs), len(xs)), np.nan)
        for r_, z in enumerate(zs):
            for c_, x in enumerate(xs):
                hit, _, _, _ = bvh.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
                if hit is not None:
                    depth[r_, c_] = hit.y
        fill = np.nanmax(depth)
        depth = np.where(np.isnan(depth), fill, depth)
        k = np.exp(-0.5 * (np.arange(-3 * blur, 3 * blur + step / 2, step) / blur) ** 2)
        k /= k.sum()
        depth = np.apply_along_axis(lambda r_: np.convolve(np.pad(r_, len(k) // 2, mode="edge"), k, "valid"), 1, depth)
        depth = np.apply_along_axis(lambda c_: np.convolve(np.pad(c_, len(k) // 2, mode="edge"), k, "valid"), 0, depth)
        sel = np.flatnonzero((((v[:, 0] - ex) / rx) ** 2 + ((v[:, 2] - ez) / rz) ** 2 < 1) & (w > 0))
        for i in sel:
            fx = np.interp(v[i, 0], xs, np.arange(len(xs)))
            fz = np.interp(v[i, 2], zs, np.arange(len(zs)))
            x0, z0 = int(np.clip(np.floor(fx), 0, len(xs) - 2)), int(np.clip(np.floor(fz), 0, len(zs) - 2))
            tx, tz = fx - x0, fz - z0
            y = (depth[z0, x0] * (1 - tx) * (1 - tz) + depth[z0, x0 + 1] * tx * (1 - tz)
                 + depth[z0 + 1, x0] * (1 - tx) * tz + depth[z0 + 1, x0 + 1] * tx * tz)
            moved.append(abs(y - v[i, 1]) * w[i])
            v[i, 1] += (y - v[i, 1]) * w[i]
    hs.set_verts(lo, v)
    return {"points": int((w > 0.01).sum()), "depth_moved_mm_max": round(float(max(moved) * 1000), 1) if moved else 0.0}


def draft_material(name, paint_img, draft_path, uv_paint=False):
    """The bake's paint: the texture's three tones (tone_socket; or, with uv_paint, an already baked three-tone image as
    it is), with face_draft.py's drawing over the front of the face, projected from the front with its mapping.json."""
    mp = json.load(open(os.path.join(os.path.dirname(draft_path), "mapping.json"), encoding="utf-8"))
    mat = gm.new_material(name)
    nt = mat.node_tree
    nt.nodes.clear()
    out = fb.node(nt, "ShaderNodeOutputMaterial")
    emit = fb.node(nt, "ShaderNodeEmission")
    nt.links.new(emit.outputs[0], out.inputs[0])
    if paint_img is None:
        paint = fb.node(nt, "ShaderNodeRGB").outputs[0]            # black: a mask's outside
        paint.node.outputs[0].default_value = (0, 0, 0, 1)
    elif uv_paint:
        pt = fb.node(nt, "ShaderNodeTexImage", image=paint_img, interpolation="Closest")
        paint = pt.outputs[0]
    else:
        paint = mg.tone_socket(nt, paint_img)
    geo = fb.node(nt, "ShaderNodeNewGeometry")
    sep = fb.node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    k = mp["px_per_m"] / mp["px"]
    u = fb.math_op(nt, "ADD", fb.math_op(nt, "MULTIPLY", sep.outputs[0], k), 0.5 - mp["centre_x"] * k)
    v = fb.math_op(nt, "ADD", fb.math_op(nt, "MULTIPLY", sep.outputs[2], k), 0.5 - mp["centre_z"] * k)
    comb = fb.node(nt, "ShaderNodeCombineXYZ")
    nt.links.new(u, comb.inputs[0])
    nt.links.new(v, comb.inputs[1])
    tex = fb.node(nt, "ShaderNodeTexImage", image=bpy.data.images.load(draft_path), interpolation="Linear", extension="EXTEND")
    nt.links.new(comb.outputs[0], tex.inputs[0])
    # where the face looks forward (normal towards -Y), fading out as it turns to the side
    nsep = fb.node(nt, "ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Normal"], nsep.inputs[0])
    w = fb.math_op(nt, "MULTIPLY", nsep.outputs[1], -5.0)
    w = fb.math_op(nt, "SUBTRACT", w, 0.5, clamp=True)
    # inside the front of the face (eyes, nose, mouth) every surface takes the drawing, whichever way it faces: the
    # eyelids' and nostrils' folds face up or down at the game's detail, and kept the paint's black there
    nz = mp["landmarks"]["nose_z"]
    ex = fb.math_op(nt, "MULTIPLY", sep.outputs[0], 1 / 0.072)
    ez = fb.math_op(nt, "MULTIPLY", fb.math_op(nt, "SUBTRACT", sep.outputs[2], nz + 0.025), 1 / 0.085)
    r2 = fb.math_op(nt, "ADD", fb.math_op(nt, "MULTIPLY", ex, ex), fb.math_op(nt, "MULTIPLY", ez, ez))
    inside = fb.math_op(nt, "MULTIPLY", fb.math_op(nt, "SUBTRACT", 1.0, r2), 6.0)
    inside = fb.math_op(nt, "MINIMUM", fb.math_op(nt, "MAXIMUM", inside, 0.0), 1.0)
    front = fb.math_op(nt, "LESS_THAN", sep.outputs[1], -0.04)
    w = fb.math_op(nt, "MAXIMUM", w, fb.math_op(nt, "MULTIPLY", inside, front))
    colour = fb.mix_rgb(nt, w, paint, tex.outputs[0])
    nt.links.new(colour, emit.inputs[0])
    return mat


def place(game_path, head_path, rec):
    """Steps 1 and 2: loads the game model and puts the new head (full detail) where its head piece is.
    Returns the game mesh, the new head object and what the later steps need about the old piece."""
    # 1. the game's head piece
    game, meshes = ff.load(game_path)
    me = game.data
    v = mg.verts(me)
    old = ff.head_mask(me)
    hv = v[old]
    lm = hf.landmarks(hv)
    z_ring = float(hv[:, 2].min())
    rb = hv[hv[:, 2] < z_ring + 0.0015]
    cb = 0.5 * (rb[:, :2].min(0) + rb[:, :2].max(0))
    lv = loop_verts(me)
    me.calc_loop_triangles()
    tri = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", tri)
    old_tris = int(old[tri.reshape(-1, 3)].all(1).sum())
    names = {g.index: g.name for g in game.vertex_groups}
    old_idx = np.flatnonzero(old)
    old_w = [{names[g.group]: g.weight for g in me.vertices[i].groups if g.weight > 1e-4} for i in old_idx]
    rec["old_head"] = {"points": int(old.sum()), "triangles": old_tris, "chin_z": round(lm["chin_z"], 4),
                       "crown_z": round(lm["crown_z"], 4), "ring_z": round(z_ring, 4)}

    # 2. the new head: size, cut, neck
    head, _ = mg.import_model(head_path, clear=False)
    head.name = "zhizhu_game_head3"
    mg.normalise(head, hf.BUST_HEIGHT)
    mh = hf.landmarks(mg.verts(head.data))
    k = (lm["crown_z"] - lm["chin_z"]) / (mh["crown_z"] - mh["chin_z"])
    dz = lm["chin_z"] - k * mh["chin_z"]
    head.data.transform(Matrix.Translation((0, 0, dz)) @ Matrix.Scale(k, 4))
    head.data.update()
    hs.cut(head, z_ring, keep_above=True)
    rec["inner_walls"] = hs.drop_inner_walls(head)
    vh = mg.verts(head.data)
    rh, ch = hs.rim(vh, z_ring)
    vh[:, :2] += cb - ch
    rh[:, :2] += cb - ch
    tb, th_ = hs.radius_by_angle(rb, cb), hs.radius_by_angle(rh, cb)
    ratio = hs.circular_smooth(tb / th_, 6)
    reach = hs.blend_heights(vh, cb, z_ring, th_)
    low = vh[:, 2] < z_ring + hs.BLEND_MAX + 0.003
    d = vh[low, :2] - cb
    ang = np.arctan2(d[:, 1], d[:, 0])
    t = np.clip((vh[low, 2] - z_ring) / (hs.lookup(reach, ang) + hs.OVERLAP), 0, 1)
    w = 1 - t * t * (3 - 2 * t)
    vh[low, :2] = cb + d * (1 + w * (hs.lookup(ratio, ang) - 1))[:, None]
    hs.set_verts(head, vh)
    sides = {"front": -math.pi / 2, "back": math.pi / 2, "right": math.pi, "left": 0.0}
    rec["head_scale"] = round(k, 4)
    rec["neck_shift_xy"] = [round(float(x), 4) for x in cb - ch]
    rec["neck_radius_game"] = {s: round(float(hs.lookup(tb, np.array([a]))[0]), 4) for s, a in sides.items()}
    rec["neck_radius_new"] = {s: round(float(hs.lookup(th_, np.array([a]))[0]), 4) for s, a in sides.items()}
    rec["new_landmarks"] = {kk: round(float(x), 4) for kk, x in hf.landmarks(vh).items()}
    rec["old_landmarks"] = {kk: round(float(x), 4) for kk, x in lm.items()}

    return {"game": game, "head": head, "vh": vh, "hv": hv, "lm": lm, "old_tris": old_tris, "old_w": old_w}


def main():
    (game_path, head_path, out, checks), o = parse()
    os.makedirs(checks, exist_ok=True)
    rec = {"game": os.path.basename(game_path), "head": os.path.basename(head_path)}

    P = place(game_path, head_path, rec)
    game, head, vh, hv, lm, old_tris, old_w = (P[k] for k in ("game", "head", "vh", "hv", "lm", "old_tris", "old_w"))

    # the hidden inner skin out (on a 300k copy: quick, and fine enough to bake from)
    gm.reduce(head, 300000)
    rec["hidden"] = drop_hidden(head)
    rec["backward"] = drop_backward(head)
    rec["closed"] = close_openings(head, float(mg.verts(head.data)[:, 2].min()) + 0.015)
    vh = mg.verts(head.data)
    # the full-detail copy the texture is baked from; behind the ears goes plain paper
    hi = head.copy()
    hi.data = head.data.copy()
    hi.name = "bake_hi"
    bpy.context.scene.collection.objects.link(hi)
    hn = gm.vertex_normals(hi.data)
    clean = np.clip((vh[:, 1] - 0.015) / 0.02, 0, 1) * np.clip((hn[:, 1] + 0.3) / 0.2, 0, 1) * o["clean-back"]
    hi.data.attributes.new("tone_clean", "FLOAT", "POINT").data.foreach_set("value", clean.astype(np.float32))
    rec["clean_points"] = int((clean > 0.5).sum())

    # 3. the game's detail, its folds relaxed over the face
    gm.reduce(head, old_tris)
    rec["new_triangles"] = gm.triangles(head)


    # 4. bone weights from the nearest old points (inverse distance over four)
    vh = mg.verts(head.data)
    tree = kdtree.KDTree(len(hv))
    for i, p in enumerate(hv):
        tree.insert(p, i)
    tree.balance()
    head.vertex_groups.clear()
    groups = {}
    for i, p in enumerate(vh):
        acc, tot = {}, 0.0
        for _, j, dist in tree.find_n(p, 4):
            wj = 1.0 / max(dist, 1e-4)
            tot += wj
            for g, wg in old_w[j].items():
                acc[g] = acc.get(g, 0.0) + wj * wg
        for g, wg in acc.items():
            if wg / tot > 1e-3:
                vg = groups.get(g) or head.vertex_groups.new(name=g)
                groups[g] = vg
                vg.add([i], wg / tot, "REPLACE")
    rec["new_bones"] = sorted(groups)

    # 5. outline width (UV2) and the face's normals
    hme = head.data
    img = texture_of(head)
    hlv = loop_verts(hme)
    uv = np.empty(len(hme.loops) * 2, np.float32)
    hme.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    px = mg.load_png(bpy.path.abspath(img.filepath)) if img.filepath else None
    if px is None:
        W, H = img.size
        flat = np.empty(W * H * 4, np.float32)
        img.pixels.foreach_get(flat)
        px = flat.reshape(H, W, 4)[::-1]
    H_, W_ = px.shape[:2]
    lum_loop = px[np.clip(((1 - uv[:, 1]) * H_).astype(int), 0, H_ - 1), np.clip((uv[:, 0] * W_).astype(int), 0, W_ - 1), :3].mean(1)
    lum = np.ones(len(vh))
    np.minimum.at(lum, hlv, lum_loop)
    nrm = gm.vertex_normals(hme)
    nose_z = rec["new_landmarks"]["nose_z"]
    front = (nrm[:, 1] < -0.3) & (vh[:, 1] < -0.02)
    eyes = front & (lum < 0.4) & (vh[:, 2] > nose_z + 0.012) & (vh[:, 2] < nose_z + 0.05) & (np.abs(vh[:, 0]) > 0.012) & (np.abs(vh[:, 0]) < 0.06)
    z_eye = float(np.median(vh[eyes, 2])) if eyes.sum() >= 4 else nose_z + 0.03
    x_eye = float(np.median(np.abs(vh[eyes, 0]))) if eyes.sum() >= 4 else 0.032
    rec["eyes_found"] = {"points": int(eyes.sum()), "z": round(z_eye, 4), "x": round(x_eye, 4)}
    xz = vh[:, [0, 2]]
    # the eyes as ellipses on the face (x, z centre, half width, half height): from the draft if there is one
    eye_areas = [(x_eye, z_eye, 0.026, 0.017), (-x_eye, z_eye, 0.026, 0.017)]
    if o["face-draft"]:
        d = os.path.dirname(o["face-draft"])
        mp = json.load(open(os.path.join(d, "mapping.json"), encoding="utf-8"))
        ej = json.load(open(os.path.join(d, "eyes.json"), encoding="utf-8"))["eyes"]
        to_x = lambda col: (col - mp["px"] / 2) / mp["px_per_m"] + mp["centre_x"]
        to_z = lambda row: mp["centre_z"] - (row - mp["px"] / 2) / mp["px_per_m"]
        eye_areas = [((to_x(e["columns"][0]) + to_x(e["columns"][1])) / 2, to_z((e["upper_lid_mid"] + e["lower_lid_mid"]) / 2),
                      (e["columns"][1] - e["columns"][0]) / 2 / mp["px_per_m"] + 0.003, 0.009) for e in ej]
    rec["eye_areas"] = [[round(float(a_), 4) for a_ in e] for e in eye_areas]
    w_eye = np.maximum.reduce([fb.ellipse_w(xz, *e, 0.4) for e in eye_areas]) * front
    chin_z = rec["new_landmarks"]["chin_z"]
    mouth_z = nose_z - 0.4 * (nose_z - chin_z)
    w_mouth = fb.ellipse_w(xz, 0, mouth_z, 0.028, 0.012, 0.4) * front
    w_nostrils = fb.ellipse_w(xz, 0, nose_z - 0.004, 0.022, 0.014, 0.4) * front
    # the eyes' inner walls and the mouth's slit onto the front surface (the folds that drew black shards)
    rec["to_front"] = to_front(head, hi, [(0.0, nose_z - 0.4 * (nose_z - rec["new_landmarks"]["chin_z"]), 0.03, 0.007)])
    # (each area kept off the nose bridge: its inner edge 12 mm from the middle)
    if o["rebuild-eyes"]:
        rec["eyes_rebuilt"] = rebuild_eyes(head, hi, [(ex + np.sign(ex) * 0.004, ez + 0.003, rx + 0.004, 0.017) for ex, ez, rx, _ in eye_areas])
    hme = head.data
    hlv = loop_verts(hme)
    vh = mg.verts(hme)
    nrm = gm.vertex_normals(hme)
    front = (nrm[:, 1] < -0.3) & (vh[:, 1] < -0.02)
    xz = vh[:, [0, 2]]
    # (the rebuild changed the points: the areas' weights again)
    w_eye = np.maximum.reduce([fb.ellipse_w(xz, *e, 0.4) for e in eye_areas]) * front
    w_mouth = fb.ellipse_w(xz, 0, mouth_z, 0.028, 0.012, 0.4) * front
    w_nostrils = fb.ellipse_w(xz, 0, nose_z - 0.004, 0.022, 0.014, 0.4) * front
    if o["smooth-features"]:
        gid = np.arange(len(vh))
        edges = fb.group_edges(hme, gid, np.ones(len(vh), bool))
        t = np.clip((np.abs(xz[:, 0]) - 0.006) / 0.006, 0, 1)
        w_soc = np.maximum.reduce([w_eye, 0.8 * w_mouth, 0.6 * w_nostrils * t * t * (3 - 2 * t)])
        before = vh.copy()
        vs = fb.smooth(vh, edges, w_soc, 14)
        vs = fb.smooth(vs, edges, w_eye, 20)
        vs = fb.smooth(vs, edges, 0.6 * fb.ellipse_w(xz, 0, nose_z, 0.07, 0.1, 0.6) * front, 6)
        hs.set_verts(head, vs)
        vh = vs
        rec["features_smoothed_mm_max"] = round(float(np.linalg.norm(vs - before, axis=1).max() * 1000), 2)

    # 6. new UVs (the face one piece from the front) and the three-tone bake from full detail
    def in_eyes(pc):
        hit = np.zeros(len(pc), bool)
        for ex, ez, rx, _ in eye_areas:
            hit |= (((pc[:, 0] - ex) / (rx + 0.008)) ** 2 + ((pc[:, 2] - ez - 0.003) / 0.017) ** 2 < 1) & (pc[:, 1] < -0.02)
        return hit
    rec["uv"] = gm.uv_layout(head, np.ones(len(vh), bool), 1.0, o["face-uv"] / 100, lm["chin_z"], force=in_eyes)
    tex_path = os.path.splitext(out)[0] + "_head_tone.png"
    # the empty texture space paper white, not black: the game samples smaller copies (mipmaps) on steep little
    # triangles (eyelids), and black round the pieces bled in as jagged dark marks
    target = bpy.data.images.new("zhizhu_head3_tone", o["tex"], o["tex"], alpha=False)
    target.generated_color = (mg.PAPER_WHITE, mg.PAPER_WHITE, mg.PAPER_WHITE, 1)
    mat = bpy.data.materials.new("zhizhu_head3")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = target
    nt.links.new(tn.outputs[0], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0
    nt.nodes.active = tn
    head.data.materials.clear()
    head.data.materials.append(mat)
    for i, slot in enumerate(hi.material_slots):
        slot.material = gm.bake_material(f"bake_tone_{i}", img, False)
    rec["face_draft"] = os.path.basename(o["face-draft"]) if o["face-draft"] else None
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 4
    gm.select_only(hi, head, active=head)
    bpy.ops.object.bake(type="EMIT", use_selected_to_active=True, cage_extrusion=0.012, max_ray_distance=0.03,
                        margin=16, use_clear=False)
    bpy.data.objects.remove(hi, do_unlink=True)
    if o["face-draft"]:
        # the second bake, on the head itself: the paint just baked, with the drawing projected from the front over it
        final = bpy.data.images.new("zhizhu_head3_face", o["tex"], o["tex"], alpha=False)
        final.generated_color = (mg.PAPER_WHITE, mg.PAPER_WHITE, mg.PAPER_WHITE, 1)
        dm = draft_material("bake_face", target, o["face-draft"], uv_paint=True)
        out_node = dm.node_tree.nodes.new("ShaderNodeTexImage")
        out_node.image = final
        dm.node_tree.nodes.active = out_node
        head.data.materials.clear()
        head.data.materials.append(dm)
        gm.select_only(head)
        bpy.ops.object.bake(type="EMIT", use_selected_to_active=False, margin=16, use_clear=False)
        tn.image = final
        mask_path = os.path.splitext(o["face-draft"])[0] + "_unlit.png"
        if o["unlit"] and os.path.exists(mask_path):
            # the eyes' unlit mask, baked the same way, as the material's emission texture (FighterModel -> ink.gdshader)
            unlit_img = bpy.data.images.new("zhizhu_head3_unlit", o["tex"], o["tex"], alpha=False)
            mm = draft_material("bake_unlit", None, mask_path)
            mn = mm.node_tree.nodes.new("ShaderNodeTexImage")
            mn.image = unlit_img
            mm.node_tree.nodes.active = mn
            head.data.materials.clear()
            head.data.materials.append(mm)
            gm.select_only(head)
            bpy.ops.object.bake(type="EMIT", use_selected_to_active=False, margin=6, use_clear=True)
            unlit_path = os.path.splitext(out)[0] + "_head_unlit.png"
            unlit_img.filepath_raw = unlit_path
            unlit_img.file_format = "PNG"
            unlit_img.save()
            un = nt.nodes.new("ShaderNodeTexImage")
            un.image = unlit_img
            nt.links.new(un.outputs[0], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.0
            rec["unlit_mask"] = os.path.basename(unlit_path)
        head.data.materials.clear()
        head.data.materials.append(mat)
        target = final
    target.filepath_raw = tex_path
    target.file_format = "PNG"
    target.save()
    rec["texture"] = [o["tex"], o["tex"]]
    xz = vh[:, [0, 2]]
    w_core = fb.ellipse_w(xz, 0, nose_z + 0.005, 0.055, 0.07, 0.45) * front
    width = OUTLINE_HEAD * np.minimum(1 - fb.CORE_THIN * w_core, 1 - fb.EYE_THIN * np.maximum(w_eye, w_nostrils))
    # head 3's eye sockets and nostrils fold at the game's detail, and even a thin shell pokes through as black shards:
    # there the outline is tucked inside the skin (a negative width, as body_build.py does along the chest scar)
    if o["tuck"]:
        sockets = np.maximum.reduce([fb.ellipse_w(xz, ex, ez, rx + 0.004, 0.013, 0.5) for ex, ez, rx, _ in eye_areas]) * front
        under_nose = w_nostrils * np.clip((-nrm[:, 2] - 0.2) / 0.2, 0, 1)
        tuck = (sockets > 0.3) | (under_nose > 0.3)
        width[tuck] = -0.3
        rec["outline_tucked_points"] = int(tuck.sum())
    rec["outline_min"] = round(float(width.min()), 3)
    uv2 = hme.uv_layers.new(name="UVMap.001")
    w2 = np.zeros((len(hme.loops), 2), np.float32)
    w2[:, 0] = width[hlv]
    if o["sink"]:
        # the outline shell sunk behind the face's front (ink_outline.gdshader's UV2.y): full over the eyes, nose and
        # mouth, fading out to the cheeks, only where the face looks forward
        # (whichever way the skin faces: the eyelid creases face up or down, and the shell showed along them; on a
        # silhouette edge sinking along the line of sight doesn't move the line, so the face keeps its outline)
        sink = fb.ellipse_w(xz, 0, nose_z + 0.015, 0.08, 0.095, 0.7) * np.clip((-0.02 - vh[:, 1]) / 0.01, 0, 1)
        w2[:, 1] = sink[hlv]
        rec["sunk_points"] = int((sink > 0.5).sum())
    uv2.data.foreach_set("uv", w2.ravel())
    if o["smooth-face"]:
        gid = np.arange(len(vh))
        edges = fb.group_edges(hme, gid, np.ones(len(vh), bool))
        tris = fb.tri_groups(hme, gid)
        w_face = np.maximum(fb.ellipse_w(xz, 0, nose_z, 0.07, 0.1, 0.6) * front,
                            np.maximum.reduce([fb.ellipse_w(xz, ex, ez + 0.003, rx + 0.014, 0.024, 0.7) for ex, ez, rx, _ in eye_areas]))
        proxy = fb.smooth(vh, edges, w_face, o["normal-iter"])
        n_geo, n_prx = fb.group_normals(vh, tris), fb.group_normals(proxy, tris)
        nmix = n_geo + (n_prx - n_geo) * w_face[:, None]
        nmix /= np.maximum(np.linalg.norm(nmix, axis=1), 1e-9)[:, None]
        hme.normals_split_custom_set([tuple(x) for x in nmix[hlv]])
        hme.update()
        rec["face_normals_smoothed"] = int((w_face > 0.01).sum())

    # swap: the old piece out of the game mesh, the new head in (one skinned mesh, two materials)
    delete_verts(game, ff.head_mask(game.data))
    arm = next(ob for ob in bpy.data.objects if ob.type == "ARMATURE")
    gm.select_only(game, head, active=game)
    bpy.ops.object.join()
    game = bpy.context.view_layer.objects.active
    assert game.modifiers and game.modifiers[0].type == "ARMATURE"
    bpy.ops.object.select_all(action="DESELECT")
    for ob in [arm] + [m for m in bpy.data.objects if m.type == "MESH" and m.name.startswith("zhizhu")]:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_animations=False,
                              export_skins=True, export_image_format="AUTO")
    rec["glb_mb"] = round(os.path.getsize(out) / 1e6, 2)
    with open(os.path.join(checks, "head_preview.json"), "w", encoding="utf-8") as fh:
        json.dump(rec, fh, indent=1)
    print("HEADPREVIEW", json.dumps(rec))


if __name__ == "__main__":
    main()
