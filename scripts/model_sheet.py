"""Build Chan's review sheets from scripts/model_gates.py output (needs Pillow; run with the system Python):

  python -I scripts/model_sheet.py <checks_dir> <concept_prefix>

Writes <checks_dir>/sheet_compare.png (concept / as generated / ink, three views),
sheet_look.png (the same model as plain 3D and in ink, and the head), and sheet_checks.png
(silhouette overlap, hands against the stick figure, the numbers).
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

WHITE = (255, 255, 255)
PAPER = (244, 239, 226)
INK = (25, 25, 25)
RED = (215, 40, 40)
BLUE = (40, 90, 220)


def font(size):
    for f in ("C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/segoeui.ttf", "C:/Windows/Fonts/arial.ttf"):
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default(size=size)


def on(bg, path):
    im = Image.open(path).convert("RGBA")
    base = Image.new("RGBA", im.size, bg + (255,))
    base.alpha_composite(im)
    return base.convert("RGB"), im.getchannel("A").getbbox()


def concept(path):
    im = Image.open(path).convert("RGB")
    lum = im.convert("L").point(lambda p: 255 if p < 240 else 0)
    return im, lum.getbbox()


def fit(im, box, w, h):
    """Crop to box, scale to fit w x h keeping the aspect, centre on a cell."""
    im = im.crop(box)
    s = min(w / im.width, h / im.height)
    return im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)


def cell(im, w, h, bg, label=None, size=26):
    c = Image.new("RGB", (w, h), bg)
    top = 46 if label else 0
    c.paste(im, ((w - im.width) // 2, top + (h - top - im.height) // 2))
    if label:
        ImageDraw.Draw(c).text((14, 8), label, fill=INK, font=font(size))
    return c


def grid(cells, cols, title, gap=8):
    w, h = cells[0].size
    rows = (len(cells) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * w + (cols + 1) * gap, rows * h + (rows + 1) * gap + 70), (200, 200, 200))
    ImageDraw.Draw(sheet).text((gap + 6, 14), title, fill=INK, font=font(34))
    for i, c in enumerate(cells):
        sheet.paste(c, (gap + (i % cols) * (w + gap), 70 + gap + (i // cols) * (h + gap)))
    return sheet


def main():
    d, cprefix = sys.argv[1], sys.argv[2]
    P = lambda n: os.path.join(d, n)
    m = json.load(open(P("metrics.json"), encoding="utf-8"))
    name = os.path.splitext(m["file"])[0]

    # 1. concept / as generated / ink
    W, H = 560, 760
    cells = []
    views = (("front", "Front"), ("left", "Left side"), ("back", "Back"))
    for v, label in views:
        if not os.path.exists(f"{cprefix}_{v}.png"):
            cells.append(cell(Image.new("RGB", (10, 10), WHITE), W, H, WHITE, f"Concept: {label} (none)"))
            continue
        im, box = concept(f"{cprefix}_{v}.png")
        cells.append(cell(fit(im, box, W - 40, H - 80), W, H, WHITE, f"Concept: {label}"))
    for v, label in views:
        im, box = on(WHITE, P(f"raw_{v}.png"))
        cells.append(cell(fit(im, box, W - 40, H - 80), W, H, WHITE, f"Model as generated: {label}"))
    for v, label in views:
        im, box = on(PAPER, P(f"ink_{v}.png"))
        cells.append(cell(fit(im, box, W - 40, H - 80), W, H, PAPER, f"Ink preview: {label}"))
    grid(cells, 3, f"{name}: concept, model as generated, ink preview (same height)").save(P("sheet_compare.png"))

    # 2. the look: plain 3D vs ink, full figure and head
    W, H = 600, 820
    cells = []
    looks = [("raw_34.png", WHITE, "As generated (plain 3D)"),
             ("line_34.png", PAPER, "Ink: line only (白描)"),
             ("ink_34.png", PAPER, "Ink: tones from its texture")]
    if os.path.exists(P("budget_34.png")):
        looks.append(("budget_34.png", PAPER, f"Ink at game budget ({m.get('budget_preview_triangles', 0) // 1000}k tris)"))
    for f, bg, label in looks:
        im, box = on(bg, P(f))
        cells.append(cell(fit(im, box, W - 40, H - 70), W, H, bg, label, 24))
    cim, cbox = concept(f"{cprefix}_front.png")
    if m.get("part") == "head":
        heads = [(cim, cbox, WHITE, "Concept front")]
        for f, bg, label in (("raw_front.png", WHITE, "Model front as generated"),
                             ("ink_front.png", PAPER, "Model front, ink preview"),
                             ("budget_front.png", PAPER, f"At head budget ({m.get('budget_preview_triangles', 0):,} tris)")):
            if os.path.exists(P(f)):
                im, box = on(bg, P(f))
                heads.append((im, box, bg, label))
        for im, box, bg, label in heads:
            cells.append(cell(fit(im, box, W - 60, H - 120), W, H, bg, label, 24))
        grid(cells, 4, f"{name}: the head as plain 3D and in an ink look (Blender preview)").save(P("sheet_look.png"))
        heads_done = True
    else:
        heads_done = False
    if not heads_done:
        fig_h = cbox[3] - cbox[1]
        head_px = 0.36 / m["size_after_scaling"]["height"] * fig_h
        cy = cbox[1] + 0.125 / m["size_after_scaling"]["height"] * fig_h
        top_rows = cim.convert("L").crop((cbox[0], cbox[1], cbox[2], cbox[1] + int(0.05 * fig_h)))
        hb = top_rows.point(lambda p: 255 if p < 240 else 0).getbbox()
        cx = cbox[0] + (hb[0] + hb[2]) / 2 if hb else (cbox[0] + cbox[2]) / 2
        head_box = (int(cx - head_px / 2), int(cy - head_px / 2), int(cx + head_px / 2), int(cy + head_px / 2))
        heads = [(cim, head_box, WHITE, "Concept face")]
        for f, bg, label in (("raw_head.png", WHITE, "Model face as generated"),
                             ("ink_head.png", PAPER, "Model face, ink preview"),
                             ("budget_head.png", PAPER, "Face at game budget")):
            if os.path.exists(P(f)):
                im, _ = on(bg, P(f))
                heads.append((im, (0, 0, im.width, im.height), bg, label))
        for im, box, bg, label in heads:
            cells.append(cell(fit(im, box, W - 60, H - 120), W, H, bg, label, 24))
        grid(cells, 4, f"{name}: the same model as plain 3D and in an ink look (Blender preview, not the game's shader yet)").save(P("sheet_look.png"))

    # 3. checks: silhouettes, hands, numbers
    cells = []
    W, H = 640, 640
    for v, label in views:
        p = P(f"sil_{v}.png")
        if os.path.exists(p):
            im = Image.open(p).convert("RGB")
            iou = m.get("silhouette_iou", {}).get(v)
            cells.append(cell(fit(im, (0, 0, im.width, im.height), W - 30, H - 90), W, H, WHITE,
                              f"{label} overlap {iou:.0%}  (red concept only, blue model only)", 22))
    stick = m["stick_figure"]
    for side_name, side in ((("right", -1), ("left", 1)) if m["arms"] else ()):
        a = m["arms"][side_name]
        c = m["cameras"]["hands"][side_name]
        k = c["res"] / c["ortho_scale"]
        for view in ("top", "front"):
            im = Image.open(P(f"hand_{side_name}_{view}.png")).convert("RGBA")
            base = Image.new("RGBA", im.size, WHITE + (255,))
            base.alpha_composite(im)
            im = base.convert("RGB")
            dr = ImageDraw.Draw(im)
            ux = lambda x: (x - c["centre_x"]) * k + c["res"] / 2
            if view == "top":
                vy = lambda y: c["res"] / 2 - y * k
                fy = vy(0)
            else:
                fy = c["res"] / 2 - (stick["shoulder_z"] - c["centre_z"]) * k
            r = stick["fist_r"] * k
            fx = ux(side * stick["fist_x"])
            dr.ellipse((fx - r, fy - r, fx + r, fy + r), outline=RED, width=3)
            wx = ux(side * stick["wrist_x"])
            dr.line((wx, 0, wx, im.height), fill=RED, width=2)
            mx = ux(side * a["wrist_reach"])
            dr.line((mx, 0, mx, im.height), fill=BLUE, width=2)
            his = "his right" if side < 0 else "his left"
            cells.append(cell(im, W, H, WHITE, f"{his} hand, {view} view", 22))
    t = Image.new("RGB", (W, H), WHITE)
    dr = ImageDraw.Draw(t)
    tp = m["topology"]
    lines = [
        "Red = stick figure: wrist line + fist circle.",
        "Blue = this model's wrist (measured).",
        "",
        f"Height scaled to {m['size_after_scaling']['height']} m (x{m['normalise']['scale_factor']})",
        f"Arm span / height: {m['size_after_scaling']['span_over_height']}",
    ] if m["arms"] else [f"Head bust scaled to {m['size_after_scaling']['height']} m tall", ""]
    for side_name in (("right", "left") if m["arms"] else ()):
        a = m["arms"][side_name]
        lines.append(f"His {side_name} arm: wrist {a['wrist_reach']} m (stick {stick['wrist_x']}),"
                     f" angle {a['arm_angle_deg']} deg")
        lines.append(f"   fingertips {a['fingertip_reach']} m, hand {a['hand_length']} m,"
                     f" finger pieces {list(a['finger_pieces_at_depth_m'].values())}")
    lines += [
        f"Triangles: {tp['triangles']:,}  (game budget ~{'10-15k' if m['arms'] else '3-4k for the head'})",
        f"Loose parts: {tp['loose_parts']}, open edges: {tp['open_edges']},"
        f" non-manifold: {tp['non_manifold_edges']}",
        f"Textures: {', '.join(str(i['size'][0]) for i in m['images']) or 'none'}",
        f"Coloured texels: {m['colour'].get('percent_coloured_texels', '-')}%",
    ] + (["Pieces across the front (legs vs robe):"] if m["front_pieces_across_by_height"] else [])
    for z, runs in m["front_pieces_across_by_height"].items():
        lines.append(f"   at {z} m: {len(runs)}")
    y = 14
    for ln in lines:
        dr.text((16, y), ln, fill=INK, font=font(20))
        y += 29
    cells.append(t)
    grid(cells, 4, f"{name}: checks against the concept" + (" and the stick figure" if m["arms"] else "")).save(P("sheet_checks.png"))

    # 4. drawn face (scripts/head_face.py output), when present
    if os.path.exists(P("face_front.png")):
        W, H = 560, 600
        cells = []
        for v, label in (("front", "Your drawing: front"), ("left", "Your drawing: side"), ("back", "Your drawing: back")):
            im, box = concept(f"{cprefix}_{v}.png")
            cells.append(cell(fit(im, box, W - 30, H - 70), W, H, WHITE, label, 24))
        for f, bg, label in (("ink_front.png", PAPER, "Before: Hunyuan's painted face"),
                             ("face_front.png", PAPER, "Drawn face: front"), ("face_left.png", PAPER, "Drawn face: side"),
                             ("face_back.png", PAPER, "Drawn face: back"), ("face_34.png", PAPER, "Drawn face: 3/4"),
                             ("face_34r.png", PAPER, "Drawn face: 3/4, other side"),
                             ("faceless_front.png", PAPER, "Faceless fallback: front"),
                             ("faceless_34.png", PAPER, "Faceless fallback: 3/4"), ("raw_34.png", WHITE, "Hunyuan as generated")):
            if os.path.exists(P(f)):
                im, box = on(bg, P(f))
                cells.append(cell(fit(im, box, W - 30, H - 70), W, H, bg, label, 24))
        grid(cells, 4, f"{name}: fitted to your drawing, with your drawing's lines projected onto it (Blender preview)").save(P("sheet_face.png"))

    # 5. a swapped-in head (scripts/head_swap.py output): the whole figure, then head close-ups
    if os.path.exists(P("ink_head_34.png")):
        W, H = 560, 760
        cells = []
        for f, label in (("ink_front.png", "Front"), ("ink_left.png", "Side"), ("ink_back.png", "Back"),
                         ("ink_34.png", "3/4"), ("ink_head.png", "Head: front"), ("ink_head_34.png", "Head: 3/4"),
                         ("ink_head_left.png", "Head: side"), ("ink_head_back.png", "Head: back")):
            im, box = on(PAPER, P(f))
            cells.append(cell(fit(im, box, W - 30, H - 70), W, H, PAPER, label, 24))
        grid(cells, 4, f"{name}: the whole figure in ink, and the head close up (Blender preview)").save(P("sheet_hero.png"))
    print("sheets written to", d)


if __name__ == "__main__":
    main()
