"""Frame check (docs/visual-update-plan.md): checks the pictures scripts\\fight-shots.bat takes against the brand.

  python scripts/frame_check.py docs/visual-update/phase-0

For every <scene>.png in the folder (with its _check/<scene>.nohud.png, .world.png, .mask.png, .nosignal.png,
.noplaceholder.png and .json from the shot tool) it checks:
  1. No grey on the fighters or the floor, and none in the interface. A pixel counts as grey when it is none of the theme's
     token colours (or is ink-pale, ink-faded or paper-shade, which never belong on a fighter or the floor) over a patch at
     least 3 x 3 pixels, so the one-pixel anti-aliased blend along a line doesn't count. Exception (Chan, Q1 and 2026-12-21):
     a fighter may carry at most two flat greys, each exactly one value in Brand.cs: HeroRobeGrey and HeroPaleGrey, on the hero
     only. The fighters and floor are read on the world alone (no HUD, no placeholders); the interface is where the HUD changes
     the frame.
  2. Solid black under about a fifth of a gameplay frame (README.md rule 3): the share of ink pixels in the whole frame.
  3. Colour only from tokens.json, and only on signals: colour that is no token at all; token pigment left once the signals
     (Brand.SignalGroup) and placeholders (Brand.PlaceholderGroup: today's sparks and hit flashes, Chan's Q10) are hidden; the
     placeholders' colour, reported apart as a known placeholder, not a failure; and the pigment share against the 5% budget.
     One small emblem in one pigment is allowed on the opponent, if its model has one (Brand.cs FigureInk; Chan, Q2).
  4. In the scenes filmed for it (line_near, line_middle, line_far), how wide the fighters' contour is: stroke-figure, the
     same at any distance (01-world.md).
  5. In a fight, that the largest black shape on screen is a fighter's, his foot shadow with it (README.md rule 3). Lines don't
     count: a shape is ink at least SHAPE_PX wide each way.
  6. In the line-up scenes, the black and white on each fighter (Chan, Q3): the easy enemy mostly black, the medium mostly
     white, the boss a mix, the thin mob (a second easy enemy, 2026-12-21) a white tunic over black trousers.
  7. The room alone (.room.png: no HUD, no fighters; the environment brief, 2026-12-22): nothing but its five flat tones, and
     the share of paper, washes and black. 40-60% paper and 8-15% black are a guide, reported, never a failure (Chan). On the
     floor only paper, wash-pale and line. The washes are the room's alone: none on a fighter or in the interface. (They are
     close to the hero's greys, so each is read against its own palette.)
Writes <folder>/frame-check.md and, for each scene, _check/<scene>.check.png marking what failed (grey in red, stray colour
in magenta, a hero's grey off the hero in orange) over a faded copy of the frame.
"""
import json
import os
import re
import sys
from concurrent.futures import ProcessPoolExecutor

from PIL import Image, ImageChops, ImageFilter, ImageStat

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BRAND_CS = os.path.join(ROOT, "game", "scripts", "Brand.cs")

TOL = 20                 # how far (largest channel difference, 0-255) a pixel may be from a token and still be that token
SATURATED = 50           # HSV saturation (0-255) above which a pixel that is no token counts as a colour, not a grey
GREY_ALLOWED = 0.001     # a region passes "no grey" with at most this share of grey pixels (stray specks)
STRAY_ALLOWED = 50       # pixels of stray colour forgiven (a few anti-aliased specks)
BLACK_MAX = 0.20         # README.md rule 3: solid black under about a fifth of a gameplay frame
PIGMENT_MAX = 0.05       # README.md rule 4: pigment under about 5% of a gameplay frame (12% while a form is active)

LINE_OFF = 0.15          # the contour passes within this share of its token's width (its brush swell averages out)
SHAPE_CELL = 4           # black shapes are traced on cells this many pixels wide, wholly ink, less one cell all round...
SHAPE_PX = 3 * SHAPE_CELL  # ...so anything thinner than this (every line) is left out
LINE_UP = {"easy": (0.5, 1.0, "mostly black"), "medium": (0.0, 0.5, "mostly white"), "boss": (0.3, 0.7, "a mix"),   # ink's share of the figure
           "thin": (0.2, 0.6, "a white tunic over black trousers")}
EMBLEM_MAX = 0.02        # an enemy may carry one small flat emblem in one pigment (Chan, Q2): at most this share of the figure

HERO_GREYS = {"HeroRobeGrey": "hero-robe", "HeroPaleGrey": "hero-pale"}   # Brand.cs: the only greys a fighter may carry

WASHES = ["wash-pale", "wash-mid", "wash-dark"]   # Brand.cs: rooms only
ROOM_PAPER, ROOM_BLACK = (0.40, 0.60), (0.08, 0.15)   # the brief's guide for a fight frame

PIGMENTS = ["cinnabar", "azurite", "malachite", "gamboge", "malachite-pale", "ochre"]
NEVER_ON_FIGHTERS_OR_FLOOR = ["ink-pale", "ink-faded", "paper-shade"]


def brand_colours():
    """The theme colours and the hero's two greys, from the project's own copy (game/scripts/Brand.cs)."""
    text = open(BRAND_CS, encoding="utf-8").read()
    tokens = {}
    for name, paper, ink in re.findall(r'new\("([a-z-]+)",\s*"(#[0-9a-fA-F]{6})",\s*"(#[0-9a-fA-F]{6})"\)', text):
        tokens[name] = {"paper": rgb(paper), "ink": rgb(ink)}
    greys = {name: re.search(r'%s\s*=\s*Color\.FromHtml\("(#[0-9a-fA-F]{6})"\)' % name, text) for name in HERO_GREYS}
    return tokens, {HERO_GREYS[name]: rgb(found.group(1)) for name, found in greys.items() if found}


def ink_grey(colour, tokens):
    """A grey's value on the Ink page: ink_invert.gdshader's mapping along the neutral tokens (Brand.InkNeutrals), in 0-255."""
    text = open(BRAND_CS, encoding="utf-8").read()
    names = [re.sub(r"(?<!^)([A-Z])", r"-\1", n.strip()).lower()
             for n in re.search(r"InkNeutrals\s*=\s*\{([^}]*)\}", text).group(1).split(",") if n.strip()]
    paper = [tokens[n]["paper"] for n in names]
    ink = [tokens[n]["ink"] for n in names]
    axis = [b - a for a, b in zip(paper[0], paper[-1])]
    along = lambda c: max(0.0, min(1.0, sum((x - a) * d for x, a, d in zip(c, paper[0], axis)) / sum(d * d for d in axis)))
    at, t = [along(p) for p in paper], along(colour)
    for i in range(1, len(names)):
        if t <= at[i]:
            k = (t - at[i - 1]) / max(at[i] - at[i - 1], 1e-5)
            return tuple(round(a + (b - a) * k) for a, b in zip(ink[i - 1], ink[i]))
    return ink[-1]


def stroke(name):
    """A stroke token's pixels at 1080 lines, from Brand.cs."""
    return float(re.search(r'new\("' + name + r'",\s*([0-9.]+)f?\)', open(BRAND_CS, encoding="utf-8").read()).group(1))


def rgb(hexstr):
    h = hexstr.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def max_channel(img):
    r, g, b = img.split()
    return ImageChops.lighter(ImageChops.lighter(r, g), b)


def threshold(img_l, above):
    return img_l.point(lambda v: 255 if v > above else 0)


def count(mask_l):
    return mask_l.histogram()[255]


def both(a, b):
    return ImageChops.multiply(a, b)


def either(a, b):
    return ImageChops.lighter(a, b)


def without(a, b):
    return ImageChops.subtract(a, b)


def erode(mask_l):
    """Keeps only patches at least 3 x 3 (a one- or two-pixel anti-aliased edge goes)."""
    return mask_l.filter(ImageFilter.MinFilter(3))


class Classified:
    """A frame's pixels sorted by the nearest palette colour, and how far from it they are."""

    def __init__(self, img, palette):
        self.img = img
        names = list(palette)
        flat = []
        for n in names:
            flat += list(palette[n])
        flat += list(palette[names[0]]) * (256 - len(names))
        pal = Image.new("P", (1, 1))
        pal.putpalette(flat)
        near = img.quantize(palette=pal, dither=Image.Dither.NONE).convert("RGB")
        self.close = threshold(max_channel(ImageChops.difference(img, near)), TOL).point(lambda v: 255 - v)
        self.masks = {}
        for n in names:
            solid = Image.new("RGB", img.size, palette[n])
            exact = threshold(max_channel(ImageChops.difference(near, solid)), 0).point(lambda v: 255 - v)
            self.masks[n] = both(exact, self.close)
        self.off = self.close.point(lambda v: 255 - v)
        sat = img.convert("HSV").split()[1]
        self.off_colour = both(self.off, threshold(sat, SATURATED))
        self.off_grey = without(self.off, self.off_colour)

    def token(self, *names):
        out = Image.new("L", self.img.size, 0)
        for n in names:
            if n in self.masks:
                out = either(out, self.masks[n])
        return out


def regions(mask_img):
    r, g, b = [threshold(c, 128) for c in mask_img.convert("RGB").split()]
    not_g = g.point(lambda v: 255 - v)
    not_r = r.point(lambda v: 255 - v)
    not_b = b.point(lambda v: 255 - v)
    player = both(both(r, not_g), not_b)
    opponent = both(both(r, g), not_b)
    floor = both(both(g, not_r), not_b)
    world = either(either(either(player, opponent), floor), both(both(b, not_r), not_g))
    return player, opponent, floor, world


def contour_width(img, ink, paper, figure, others, want):
    """The contour's average width in pixels all round a figure: how inked each one-pixel ring outside it is, added up."""
    box = figure.getbbox()
    if not box:
        return None
    reach = int(want * 2) + 3
    box = (max(box[0] - reach, 0), max(box[1] - reach, 0), min(box[2] + reach, figure.size[0]), min(box[3] + reach, figure.size[1]))
    dark, light = sum(ink) / 3, sum(paper) / 3
    inked = img.convert("L").crop(box).point(lambda v: max(0, min(255, round(255 * (light - v) / (light - dark)))))
    inside, others = figure.crop(box), others.crop(box)
    width = 0.0
    for step in range(reach):
        # (square and diamond steps by turns: close to a true distance)
        if step % 2:
            grown = inside.filter(ImageFilter.MaxFilter(3))
        else:
            grown = inside
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                grown = either(grown, ImageChops.offset(inside, dx, dy))
        ring = without(without(grown, inside), others)
        if count(ring) == 0:
            break
        share = ImageStat.Stat(inked, ring).mean[0] / 255
        if share < 0.15:      # past the line: only the floor's hair lines are left
            break
        width += share
        inside = grown
    return width


def black_shapes(ink, player, opponent, floor):
    """The largest joined black shape that is (or touches) the hero, the opponent and the room, in pixels, less a cell
    all round. Black lying on the floor is a fighter's shadow, not the room's."""
    w, h = ink.size[0] // SHAPE_CELL, ink.size[1] // SHAPE_CELL
    box = (0, 0, w * SHAPE_CELL, h * SHAPE_CELL)
    small = lambda m: m.resize((w, h), Image.Resampling.BOX, box)
    cells = erode(threshold(small(ink), 250)).tobytes()
    hero, foe, ground = (threshold(small(m), 100).tobytes() for m in (player, opponent, floor))
    seen = bytearray(len(cells))
    largest = {"hero": 0, "opponent": 0, "elsewhere": 0}
    for start in range(len(cells)):
        if not cells[start] or seen[start]:
            continue
        seen[start] = 1
        stack, size, on_hero, on_foe, on_floor = [start], 0, 0, 0, 0
        while stack:
            i = stack.pop()
            size += 1
            on_hero += hero[i] > 0
            on_foe += foe[i] > 0
            on_floor += ground[i] > 0
            x = i % w
            for j in (i - 1 if x else -1, i + 1 if x < w - 1 else -1, i - w, i + w):
                if 0 <= j < len(cells) and cells[j] and not seen[j]:
                    seen[j] = 1
                    stack.append(j)
        if on_hero + on_foe == 0 and on_floor * 2 > size:
            continue
        whose = "elsewhere" if on_hero + on_foe == 0 else "hero" if on_hero >= on_foe else "opponent"
        largest[whose] = max(largest[whose], size * SHAPE_CELL * SHAPE_CELL)
    return largest


def pct(n, total):
    return f"{100.0 * n / total:.2f}%" if total else "n/a"


def check_scene(folder, scene, tokens, greys):
    check = os.path.join(folder, "_check", scene)
    note = json.load(open(check + ".json", encoding="utf-8"))
    theme = note.get("theme", "paper")
    if theme == "ink":   # the hero's greys, turned over with the page
        greys = {name: ink_grey(value, tokens) for name, value in greys.items()}
    # The title (phase 8a): the hero and the world as on paper, over the Ink page, whose words and pigments are the Ink
    # theme's; both themes' pigments count as pigment.
    page = "paper" if theme == "title" else theme
    palette = {n: v[page] for n, v in tokens.items() if n not in ("on-pigment", "on-pale")}
    pigments = list(PIGMENTS)
    if theme == "title":
        for n in PIGMENTS:
            if n in tokens and tokens[n]["ink"] != tokens[n]["paper"]:
                palette[n + "@ink"] = tokens[n]["ink"]
                pigments.append(n + "@ink")
    palette.update(greys)
    # The washes belong to the room: a fighter or the interface is read without them, and the room without the hero's greys.
    washes = {n: palette.pop(n) for n in WASHES if n in palette}
    room_palette = {n: palette[n] for n in ("paper", "paper-shade", "ink", "ink-pale")} | washes   # (paper-shade: the farthest ridge)
    whole = palette | washes
    frame = Image.open(os.path.join(folder, scene + ".png")).convert("RGB")
    total = frame.size[0] * frame.size[1]
    a = Classified(frame, whole)
    nohud = Image.open(check + ".nohud.png").convert("RGB")
    w = Classified(Image.open(check + ".world.png").convert("RGB"), palette)
    c1 = Classified(Image.open(check + ".nosignal.png").convert("RGB"), palette)
    c2 = Classified(Image.open(check + ".noplaceholder.png").convert("RGB"), palette)
    w_room = Classified(Image.open(check + ".world.png").convert("RGB"), whole)
    player, opponent, floor, world = regions(Image.open(check + ".mask.png"))
    rows = []

    # 1. No grey on the fighters or the floor (the world alone: no HUD, and no placeholders, since a hit flash tints the floor).
    grey = erode(either(w.off_grey, w.token(*NEVER_ON_FIGHTERS_OR_FLOOR)))
    # On the floor: paper, wash-pale and line. Nothing darker, and no tone that is none of the page's.
    floor_grey = erode(either(w_room.off_grey, w_room.token("wash-mid", "wash-dark", *NEVER_ON_FIGHTERS_OR_FLOOR)))
    grey = either(both(grey, either(player, opponent)), both(floor_grey, floor))
    # His greys are allowed on the hero alone. (In the room a grey is his only if it is nearer his value than any wash.)
    robe_world = either(both(erode(w.token(*greys)), either(player, opponent)), erode(w_room.token(*greys)))
    grey = either(grey, without(robe_world, player))
    # The interface: wherever the HUD changes the frame (and a couple of pixels round it).
    hud = threshold(max_channel(ImageChops.difference(frame, nohud)), 8).filter(ImageFilter.MaxFilter(5))
    # (His robe's tails can swing a hair between the two pictures, which would pass for interface: not on him.)
    robe_off_hero = either(both(robe_world, without(world, player)), both(erode(a.token(*greys)), without(hud, player)))
    grey_problems = Image.new("L", frame.size, 0)
    for label, region in (("the hero", player), ("the opponent", opponent), ("the floor", floor)):
        size = count(region)
        if size == 0:
            rows.append(("No grey on " + label, "couldn't check", f"{label} isn't in this frame"))
            continue
        found = both(grey, region)
        n = count(found)
        grey_problems = either(grey_problems, found)
        ok = n <= GREY_ALLOWED * size
        rows.append(("No grey on " + label, "passed" if ok else "failed", f"{n} grey pixels, {pct(n, size)} of {label}"))
    hud_size = count(hud)
    if hud_size:
        hud_grey = both(erode(a.off_grey), hud)
        n = count(hud_grey)
        grey_problems = either(grey_problems, hud_grey)
        rows.append(("No grey in the interface", "passed" if n <= GREY_ALLOWED * hud_size else "failed",
                     f"{n} grey pixels, {pct(n, hud_size)} of the interface"))
    else:
        rows.append(("No grey in the interface", "couldn't check", "no interface in this frame"))
    n_robe = count(robe_off_hero)
    if greys:
        rows.append(("The two greys only on the hero", "passed" if n_robe == 0 else "failed", f"{n_robe} pixels elsewhere"))

    # 2. Solid black under about a fifth.
    ink = count(a.token("ink"))
    if note.get("gameplay", True):
        rows.append(("Solid black under a fifth", "passed" if ink <= BLACK_MAX * total else "failed", f"{pct(ink, total)} ink"))
    else:
        rows.append(("Solid black under a fifth", "doesn't apply", f"a menu screen ({pct(ink, total)} ink)"))

    # 7. The room alone.
    if os.path.exists(check + ".room.png") and note.get("gameplay", True):
        r = Classified(Image.open(check + ".room.png").convert("RGB"), room_palette)
        off = count(erode(r.off))
        rows.append(("The room: only its flat tones", "passed" if off <= GREY_ALLOWED * total else "failed", f"{off} pixels of anything else, {pct(off, total)}"))
        share = {n: count(r.token(*names)) / total for n, names in (("paper", ["paper"]), ("wash", WASHES), ("black", ["ink"]))}
        dark = count(r.token("wash-dark")) / total
        inside = lambda v, span: "in the guide" if span[0] <= v <= span[1] else "outside the guide"
        rows.append(("The room's paper (guide 40-60%)", inside(share["paper"], ROOM_PAPER), f"{100 * share['paper']:.1f}%"))
        rows.append(("The room's washes", "measured", f"{100 * share['wash']:.1f}%, wash-dark {100 * dark:.1f}% of the frame"))
        rows.append(("The room's black, lines too (guide 8-15%)", inside(share["black"], ROOM_BLACK), f"{100 * share['black']:.1f}%"))

    # 5. The largest black shape is a fighter's (the world alone: no HUD).
    if note.get("gameplay", True) and count(player) and count(opponent):
        big = black_shapes(w.token("ink"), player, opponent, floor)
        rows.append(("A fighter has the largest black shape", "passed" if max(big["hero"], big["opponent"]) > big["elsewhere"] else "failed",
                     f"the opponent's {big['opponent']} pixels, the hero's {big['hero']}, the room's {big['elsewhere']}"))

    # 6. Black against white in a line-up.
    if note.get("lineup"):
        low, high, want = LINE_UP[note["lineup"]]
        share = count(both(w.token("ink"), opponent)) / max(count(opponent), 1)
        rows.append((f"The {note['lineup']} enemy is {want}", "passed" if low <= share <= high else "failed", f"{100 * share:.0f}% of it is ink"))
        n = max(count(player), 1)
        rows.append(("The hero: paper skin, black accents, two greys", "measured", ", ".join(
            f"{100 * count(both(w.token(t), player)) / n:.0f}% {name}"
            for t, name in (("paper", "paper"), ("hero-robe", "robe grey"), ("hero-pale", "pale grey"), ("ink", "ink")))))

    # 3. Colour only from tokens, and only on signals.
    stray_off = erode(c2.off_colour)
    n_off = count(stray_off)
    rows.append(("Colour only from tokens.json", "passed" if n_off <= STRAY_ALLOWED else "failed",
                 f"{n_off} pixels of colour that is no token (placeholders hidden)"))
    stray_pig = c2.token(*pigments)
    if note.get("emblem"):
        emblem = both(c2.token(note["emblem"]), opponent)
        small = count(emblem) <= EMBLEM_MAX * count(opponent)
        rows.append(("The opponent's one emblem is small", "passed" if small else "failed",
                     f"{pct(count(emblem), count(opponent))} of the opponent in {note['emblem']}"))
        stray_pig = without(stray_pig, emblem)
    n_stray = count(stray_pig)
    rows.append(("Pigment only on signals", "passed" if n_stray <= STRAY_ALLOWED else "failed",
                 f"{n_stray} pixels of token pigment with the signals and placeholders hidden"))
    colour_a = either(a.token(*pigments), a.off_colour)
    colour_c1 = either(c1.token(*pigments), c1.off_colour)
    colour_c2 = either(c2.token(*pigments), c2.off_colour)
    n_placeholder = count(erode(without(colour_c1, colour_c2)))
    rows.append(("Placeholders (sparks, hit flashes)", "known placeholder" if n_placeholder else "none in frame",
                 f"{n_placeholder} pixels of colour (Chan's Q10: kept until the ink marks)"))
    n_signal = count(without(colour_a, colour_c1))
    pig_total = count(a.token(*pigments))
    if note.get("gameplay", True):
        rows.append(("Pigment under 5% of the frame", "passed" if pig_total <= PIGMENT_MAX * total else "failed",
                     f"{pct(pig_total, total)} token pigment, {n_signal} pixels of it on signals"))

    # 4. The contour's width, where the scene was filmed for it.
    if note.get("measure_lines"):
        want = stroke("stroke-figure") * frame.size[1] / 1080
        for label, region, others in (("your", player, opponent), ("the monk's", opponent, player)):
            got = contour_width(w.img, palette["ink"], palette["paper"], region, others, want)
            ok = got is not None and abs(got - want) <= LINE_OFF * want
            rows.append((f"The contour is stroke-figure, {label}", "couldn't check" if got is None else "passed" if ok else "failed",
                         f"{got:.1f} px, for {want:.1f} px" if got is not None else "not in frame"))

    # The picture: what failed, over a faded copy of the frame.
    faded = Image.blend(frame.convert("L").convert("RGB"), Image.new("RGB", frame.size, (255, 255, 255)), 0.6)
    faded.paste((230, 0, 0), mask=grey_problems)
    faded.paste((230, 0, 230), mask=either(stray_off, stray_pig))
    faded.paste((255, 140, 0), mask=robe_off_hero)
    faded.save(check + ".check.png")
    return note, rows


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    folder = sys.argv[1] if len(sys.argv) > 1 else "."
    tokens, greys = brand_colours()
    scenes = sorted(f[:-4] for f in os.listdir(folder)
                    if f.endswith(".png") and os.path.exists(os.path.join(folder, "_check", f[:-4] + ".json")))
    if not scenes:
        print(f"frame_check: no filmed scenes in {folder}")
        sys.exit(1)
    lines = ["# Frame check", "",
             f"`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\\fight-shots.bat`), against the brand's "
             f"tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within {TOL} (of 255) of a token is that token; "
             "grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. "
             "Running `scripts\\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking "
             "what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.", ""]
    failed = 0
    # The scenes are checked side by side, on at most four cores.
    with ProcessPoolExecutor(max_workers=min(4, os.cpu_count() or 1)) as pool:
        results = list(pool.map(check_scene, [folder] * len(scenes), scenes, [tokens] * len(scenes), [greys] * len(scenes)))
    for scene, (note, rows) in zip(scenes, results):
        failed += sum(1 for r in rows if r[1] == "failed")
        lines += [f"## {scene}", "", note.get("note", ""), "", "| Check | Result | Measured |", "| --- | --- | --- |"]
        lines += [f"| {c} | {r} | {m} |" for c, r, m in rows]
        lines += ["", f"![{scene}]({scene}.png)", ""]
        print(f"{scene}: " + ", ".join(f"{c}: {r}" for c, r, _ in rows))
    lines += ["## Not checked by this script", "",
              "- Whether every pigment shape has an ink line beside it (README.md colour rules).",
              "- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.",
              "- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).",
              "- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.", ""]
    open(os.path.join(folder, "frame-check.md"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
    print(f"frame_check: {len(scenes)} scene(s), {failed} failed check(s). Report: {os.path.join(folder, 'frame-check.md')}")


if __name__ == "__main__":
    main()
