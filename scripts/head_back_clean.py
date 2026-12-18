"""Shaolin 36: repaint the back of 智诛's head and neck, and give his scalp the shaved hair's faint tone again.

Head 3 (10 Dec 2026) kept the dark shading Hunyuan painted on the back of the head and the neck. In the game it read as a
dark grey slab with a hard edge where the neck meets the white back (Chan, 11 Dec 2026: "a weird black mark, it is not
the same gray bald hair color as before"). This paints the head piece's own texture, in place, on its UV layout:

1. Behind the ears (as head_preview.py --clean-back measures it: 1.5 cm behind the head's middle, fading in over 2 cm,
   on skin that doesn't face forward) the paint becomes plain paper, so the neck meets the back without an edge and the
   ears are clean from behind.
2. Above the hairline (art-source/concept/20261208_zhizhu_body_marks.json 'scalp', the line body_build.py used for the
   old head) the skin becomes one even paper tone darkened to 'tone' of itself, fading in over 'fade': the shaved head's
   faint grey, all round, as the old head had. The ears and the face below the hairline keep their paint.

The texels round each UV piece take their nearest piece's change (16 px), so mipmaps don't pull the old paint back in.

Usage (Blender): blender -b -P scripts/head_back_clean.py -- <game.glb> <body_marks.json> <out.png> <checks_dir>
Then scripts/glb_replace_image.py puts the PNG into the GLB in place of the old head texture.
"""
import bpy, json, os, sys
import numpy as np

args = sys.argv[sys.argv.index("--") + 1:]
glb, marks_path, out_png, checks = args[:4]
os.makedirs(checks, exist_ok=True)
HEAD_MAT = "zhizhu_head3"
MARGIN = 16


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
obj = next(o for o in bpy.data.objects if o.type == "MESH" and HEAD_MAT in [m.name for m in o.data.materials])
me = obj.data
mat_index = [m.name for m in me.materials].index(HEAD_MAT)
image = next(n.image for n in me.materials[mat_index].node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
W, H = image.size
old = np.array(image.pixels[:], dtype=np.float32).reshape(H, W, 4)  # rows from the bottom, as UV v
lum = old[..., :3].mean(-1)
paper = float(np.percentile(lum, 95))

# per point: behind the ears, and above the hairline
rot = obj.matrix_world.to_3x3()
co = np.array([obj.matrix_world @ v.co for v in me.vertices])
nr = np.array([(rot @ v.normal).normalized() for v in me.vertices])
behind = smoothstep((co[:, 1] - 0.015) / 0.02) * np.clip((nr[:, 1] + 0.3) / 0.2, 0, 1)
# beside and behind the ears, above the jaw's corner, the clean starts at the head's middle: Hunyuan's grey reached
# forward round the skull there. The front of each ear (its outside and what faces forward) keeps its drawing.
ear_box = (np.abs(co[:, 0]) > 0.074) & (co[:, 2] > 1.60) & (co[:, 2] < 1.70) & (co[:, 1] > -0.015) & (co[:, 1] < 0.06)
ear_front = ear_box & ((nr[:, 0] * np.sign(co[:, 0]) > 0.3) | (nr[:, 1] < -0.2))
# below the ear, down the neck, it starts a little further back (8 mm), clear of the jaw's corner
lift = 0.008 * (1 - smoothstep((co[:, 2] - 1.593) / 0.012))
side = smoothstep((co[:, 1] - lift) / 0.015) * ~ear_front
behind = np.maximum(behind, side)
sc = json.load(open(marks_path, encoding="utf-8"))["scalp"]
hl = np.array(sc["hairline"], float)
theta = np.degrees(np.abs(np.arctan2(co[:, 0], -(co[:, 1] - sc["head_centre_y"]))))
z_line = np.interp(theta, hl[:, 0], hl[:, 1])
# the ears: out at the side, between the ear's top and bottom, facing sideways (they keep their paint in front)
ear = (np.abs(co[:, 0]) > 0.062) & (co[:, 2] > 1.60) & (co[:, 2] < 1.70) & (np.abs(nr[:, 0]) > 0.35) & (co[:, 1] < 0.06)
scalp = smoothstep((co[:, 2] - z_line) / sc["fade"]) * ~ear

# rasterise the two weights into the head's texture space
me.calc_loop_triangles()
uv = me.uv_layers[0].data
w_back = np.zeros((H, W), np.float32)
w_scalp = np.zeros((H, W), np.float32)
cover = np.zeros((H, W), bool)
for tri in me.loop_triangles:
    if tri.material_index != mat_index:
        continue
    p = np.array([uv[l].uv[:] for l in tri.loops]) * [W, H] - 0.5
    vb = behind[list(tri.vertices)]
    vs = scalp[list(tri.vertices)]
    x0, y0 = np.floor(p.min(0)).astype(int)
    x1, y1 = np.ceil(p.max(0)).astype(int)
    x0, y0 = max(x0, 0), max(y0, 0)
    x1, y1 = min(x1, W - 1), min(y1, H - 1)
    if x1 < x0 or y1 < y0:
        continue
    X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
    d = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
    if abs(d) < 1e-12:
        continue
    a = ((p[1, 1] - p[2, 1]) * (X - p[2, 0]) + (p[2, 0] - p[1, 0]) * (Y - p[2, 1])) / d
    b = ((p[2, 1] - p[0, 1]) * (X - p[2, 0]) + (p[0, 0] - p[2, 0]) * (Y - p[2, 1])) / d
    c = 1 - a - b
    inside = (a >= -0.02) & (b >= -0.02) & (c >= -0.02)
    ys, xs = Y[inside], X[inside]
    w_back[ys, xs] = (a * vb[0] + b * vb[1] + c * vb[2])[inside]
    w_scalp[ys, xs] = (a * vs[0] + b * vs[1] + c * vs[2])[inside]
    cover[ys, xs] = True

# the margin: uncovered texels take a covered neighbour's weights, MARGIN times over
for _ in range(MARGIN):
    grown = cover.copy()
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        src = np.roll(np.roll(cover, dy, 0), dx, 1)
        take = src & ~grown
        w_back[take] = np.roll(np.roll(w_back, dy, 0), dx, 1)[take]
        w_scalp[take] = np.roll(np.roll(w_scalp, dy, 0), dx, 1)[take]
        grown |= take
    cover = grown

new = old.copy()
rgb = new[..., :3]
rgb[:] = rgb * (1 - w_back[..., None]) + paper * w_back[..., None]
rgb[:] = rgb * (1 - w_scalp[..., None]) + paper * w_scalp[..., None]
rgb[:] = rgb * (1 - w_scalp * (1 - sc["tone"]))[..., None]

out = bpy.data.images.new("head_back_clean", W, H, alpha=True)
out.pixels = new.ravel().tolist()
out.filepath_raw = out_png
out.file_format = "PNG"
out.save()

# a check picture: old | new | where it changed (behind red, scalp green), top row first
def flip(a):
    return a[::-1]
change = np.zeros((H, W, 4), np.float32)
change[..., 0] = w_back
change[..., 1] = w_scalp
change[..., 3] = 1
sheet = np.concatenate([flip(old), flip(new), flip(change)], axis=1)
chk = bpy.data.images.new("check", sheet.shape[1], H, alpha=True)
chk.pixels = sheet[::-1].ravel().tolist()
chk.filepath_raw = os.path.join(checks, "head_texture_before_after.png")
chk.file_format = "PNG"
chk.save()
rec = {"image": image.name, "size": [W, H], "paper": round(paper, 3), "tone": sc["tone"],
       "points_behind": int((behind > 0.5).sum()), "points_scalp": int((scalp > 0.5).sum()), "points_ear": int(ear.sum()),
       "texels_behind": int((w_back > 0.5).sum()), "texels_scalp": int((w_scalp > 0.5).sum())}
json.dump(rec, open(os.path.join(checks, "head_back_clean.json"), "w"), indent=1)
print("HEADCLEAN " + json.dumps(rec))
