"""Shaolin 36: the sash tails as their own piece, so they hang and swing instead of being dragged by
the legs.

Hunyuan made the body one connected surface, but below the sash knot the tails are already separate
(slices at 5 cm steps: they hang in front of the shorts and touch them nowhere). So the cut is simple:
take the surface below Z_TOP, find its connected pieces, and the large one in front that isn't the
legs is the tails. Their faces move to their own material slot (`sash_strips`, the body's texture),
which game_model.py turns into a separate object. The two tiny folds at the back stay on the body.

Rigging (after Mixamo, in assemble.py): CHAINS bone chains side by side across the tails, each of
BONES_PER_CHAIN bones from the knot down, parented to the hips; the top band stays on the hips.
"""
import json

import bmesh
import bpy
import numpy as np

import model_gates as mg

Z_TOP = 0.90            # just under the knot (the knot itself stays on the body)
MIN_VERTS = 1000        # pieces smaller than this are folds, not tails
MATERIAL = "sash_strips"


def mark(body, z_top=Z_TOP):
    """Give the tails' faces their own material slot. Returns a record."""
    me = body.data
    v = mg.verts(me)
    n = len(v)
    ev = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    a, b = ev[0::2].astype(np.int64), ev[1::2].astype(np.int64)
    below = v[:, 2] < z_top
    keep = below[a] & below[b]
    a, b = a[keep], b[keep]
    parent = np.arange(n)
    while True:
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
    ids, counts = np.unique(parent[below], return_counts=True)
    legs = ids[np.argmax(counts)]
    tails = [i for i, c in zip(ids, counts) if i != legs and c >= MIN_VERTS
             and v[parent == i, 1].max() < 0]                     # in front of the body's centre
    if not tails:
        raise SystemExit("no sash tails found below z %.2f" % z_top)
    in_tails = below & np.isin(parent, tails)
    # faces wholly on the tails
    lv = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", lv)
    totals = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", totals)
    face_of_loop = np.repeat(np.arange(len(me.polygons)), totals)
    face_all = np.bincount(face_of_loop, weights=in_tails[lv].astype(float), minlength=len(me.polygons)) == totals
    base = body.material_slots[0].material
    mat = base.copy()
    mat.name = MATERIAL
    me.materials.append(mat)
    mi = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("material_index", mi)
    mi[face_all] = len(me.materials) - 1
    me.polygons.foreach_set("material_index", mi)
    me.update()
    p = v[in_tails]
    rec = {"z_top": z_top, "pieces_below": int(len(ids)), "tail_pieces": len(tails),
           "tail_vertices": int(in_tails.sum()), "tail_faces": int(face_all.sum()),
           "box_min": [round(float(x), 3) for x in p.min(0)], "box_max": [round(float(x), 3) for x in p.max(0)]}
    print("STRIPS", json.dumps(rec))
    return rec
