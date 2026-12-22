"""Brand check (docs/visual-update-plan.md): run by scripts/test.sh, scripts/test.bat and CI.

1. Drift: every token copied into game/scripts/Brand.cs matches the brand folder's tokens.json (colours in both themes,
   strokes, spacing, radii, type styles, font families). Skipped, with a note, when the brand folder isn't on this machine
   (CI). Set SHAOLIN_BRAND to the folder that holds tokens.json if it moved.
2. Colour literals: no colour is typed into a game script or shader outside Brand.cs. The ones that were there before the
   visual update are counted in scripts/brand_literals.json; a file may lose literals but never gain them, so each phase
   moves its colours into Brand.cs and the count only goes down. Developer tools (studios, pose shots, fight shots) are left
   out (Chan, Q25).

  python scripts/brand_check.py              both checks
  python scripts/brand_check.py --update     after a phase removed literals: write the lower counts (never raises one)
  python scripts/brand_check.py --init       once: start scripts/brand_literals.json from today's counts
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BRAND_CS = os.path.join(ROOT, "game", "scripts", "Brand.cs")
BASELINE = os.path.join(ROOT, "scripts", "brand_literals.json")
DEFAULT_BRAND = r"D:\Shaolin 36 pose reference\shaolin-36-brand\brand"

# Developer tools keep their own look (Chan, plan question Q25), and Brand.cs is the one place colours may be written.
EXEMPT = {
    "game/scripts/Brand.cs",
    "game/scripts/HandStudio.cs",
    "game/scripts/HandStudioReplay.cs",
    "game/scripts/FaceStudio.cs",
    "game/scripts/PoseShots.cs",
    "game/scripts/FightShots.cs",
}

# Values Chan approved ahead of tokens.json (the environment brief, 2026-12-22: warm cream paper). Exactly these pass, (Paper
# theme, Ink theme); each comes off the list once the brand folder has it.
APPROVED = {
    "paper": ("#fcf0d6", "#100f0d"),
    "paper-shade": ("#efdfbd", "#1f1c19"),
    "ink": ("#12100e", "#fcf0d6"),
    "on-pigment": ("#fcf0d6", "#100f0d"),
}

CS_LITERALS = [
    re.compile(r"\bnew\s+(?:Godot\s*\.\s*)?Color\s*\("),    # new Color(0.3f, ...)
    re.compile(r"\bColor\s+\w+\s*=\s*new\s*\("),            # Color X = new(...)
    re.compile(r"\bColor\s*\.\s*(FromHtml|Color8|FromHsv|FromOkHsl)\s*\("),
    re.compile(r"\bColors\s*\.\s*[A-Z]\w*"),                # Colors.White
    re.compile(r"#[0-9a-fA-F]{6}(?:[0-9a-fA-F]{2})?\b"),     # "#ffd11a" in bbcode or strings
]
SHADER_LITERALS = [
    re.compile(r"source_color\s*=\s*vec[34]\s*\("),         # uniform vec3 ink : source_color = vec3(0.05)
    re.compile(r"\b(ALBEDO|EMISSION|COLOR)\s*=\s*vec[34]\s*\(\s*[0-9.]"),
]


def strip_comments(text):
    """Literals in comments don't count: drop /* */ blocks and everything after a // that isn't inside a string."""
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    out = []
    for line in text.splitlines():
        quoted = False
        for i, ch in enumerate(line):
            if ch == '"' and (i == 0 or line[i - 1] != "\\"):
                quoted = not quoted
            elif not quoted and line.startswith("//", i):
                line = line[:i]
                break
        out.append(line)
    return "\n".join(out)


def literal_counts():
    counts = {}
    for folder, exts, patterns in (("game/scripts", (".cs",), CS_LITERALS),
                                   ("game/art/shaders", (".gdshader", ".gdshaderinc"), SHADER_LITERALS)):
        base = os.path.join(ROOT, folder)
        for dirpath, _, files in os.walk(base):
            for name in sorted(files):
                if not name.endswith(exts):
                    continue
                path = os.path.join(dirpath, name)
                rel = os.path.relpath(path, ROOT).replace("\\", "/")
                if rel in EXEMPT:
                    continue
                text = strip_comments(open(path, encoding="utf-8").read())
                n = sum(len(p.findall(line)) for line in text.splitlines() for p in patterns)
                if n:
                    counts[rel] = n
    return counts


def check_literals(update, init):
    now = literal_counts()
    if init and not os.path.exists(BASELINE):
        # Once, at the start of the visual update: today's literals are the most there will ever be.
        json.dump(dict(sorted(now.items())), open(BASELINE, "w", encoding="utf-8", newline="\n"), indent=1)
        print(f"{BASELINE}: started at {sum(now.values())} literal(s) in {len(now)} file(s).")
    base = json.load(open(BASELINE, encoding="utf-8")) if os.path.exists(BASELINE) else {}
    problems = [f"{f}: {n} colour literal(s), {base.get(f, 0)} allowed: take colours from Brand.cs"
                for f, n in sorted(now.items()) if n > base.get(f, 0)]
    if update:
        if problems:
            print("Not updated: a file gained colour literals.")
        else:
            json.dump(dict(sorted(now.items())), open(BASELINE, "w", encoding="utf-8", newline="\n"), indent=1)
            print(f"{BASELINE}: {sum(now.values())} literal(s) left in {len(now)} file(s).")
    lower = [f for f in base if now.get(f, 0) < base[f]]
    print(f"Colour literals: {sum(now.values())} left in {len(now)} file(s) (allowed {sum(base.values())})."
          + (f" Lower now, run with --update: {', '.join(lower)}." if lower and not update else ""))
    return problems


# ---------------------------------------------------------------- drift against tokens.json

def brand_cs():
    text = open(BRAND_CS, encoding="utf-8").read()
    colours = {m[0]: (m[1].lower(), m[2].lower())
               for m in re.findall(r'new\("([a-z-]+)",\s*"(#[0-9a-fA-F]{6})",\s*"(#[0-9a-fA-F]{6})"\)', text)}
    sizes = {m[0]: float(m[1]) for m in re.findall(r'new\("((?:stroke|space|radius)-[a-z0-9]+)",\s*([0-9.]+)f?\)', text)}
    types = {m[0]: (m[1].lower(), float(m[2]), float(m[3]), int(m[4]), float(m[5]))
             for m in re.findall(r'new\("([a-z-]+)",\s*Family\.(\w+),\s*([0-9.]+)f?,\s*([0-9.]+)f?,\s*(\d+),\s*(-?[0-9.]+)f?\)', text)}
    families = {m[0].lower(): [s.strip().strip('"') for s in m[1].split(",")]
                for m in re.findall(r"(Voice|Brush|System)Fonts\s*=\s*\{([^}]*)\}", text)}
    return colours, sizes, types, families


def px(value):
    value = str(value).strip()
    if value.endswith("%"):
        return float(value[:-1]) / 100
    return float(value.replace("px", "").replace("em", ""))


def check_drift():
    folder = os.environ.get("SHAOLIN_BRAND", DEFAULT_BRAND)
    path = os.path.join(folder, "tokens.json")
    if not os.path.exists(path):
        print(f"Brand drift: skipped (no tokens.json at {folder}).")
        return []
    tokens = json.load(open(path, encoding="utf-8"))
    colours, sizes, types, families = brand_cs()
    problems = []

    raw = {t["name"]: t["value"] for t in tokens["color"]["tokens"]}

    def resolve(name, theme):
        v = raw[name][theme]
        while v.startswith("{"):
            v = raw[v.strip("{}")][theme]
        return v.lower()

    for name in raw:
        want = (resolve(name, "paper"), resolve(name, "ink"))
        if name not in colours:
            problems.append(f"colour {name}: missing from Brand.cs")
        elif colours[name] != want and colours[name] == APPROVED.get(name):
            print(f"  approved exception: {name} {colours[name]}, tokens.json still has {want}")
        elif colours[name] != want:
            problems.append(f"colour {name}: Brand.cs {colours[name]}, tokens.json {want}")
    for group in ("stroke", "spacing", "radius"):
        for t in tokens[group]["tokens"]:
            if t["name"] not in sizes:
                problems.append(f"{t['name']}: missing from Brand.cs")
            elif abs(sizes[t["name"]] - px(t["value"])) > 1e-6:
                problems.append(f"{t['name']}: Brand.cs {sizes[t['name']]}, tokens.json {t['value']}")
    for g in tokens["type"]["groups"]:
        for s in g["styles"]:
            want = (g["family"], px(s["fontSize"]), float(s["lineHeight"]), int(s["fontWeight"]), px(s.get("letterSpacing", "0")))
            got = types.get(s["name"])
            if got is None:
                problems.append(f"type {s['name']}: missing from Brand.cs")
            elif got[0] != want[0] or any(abs(a - b) > 1e-6 for a, b in zip(got[1:], want[1:])):
                problems.append(f"type {s['name']}: Brand.cs {got}, tokens.json {want}")
    for fam, value in tokens["type"]["families"].items():
        want = [s.strip().strip('"') for s in value.split(",")]
        if families.get(fam) != want:
            problems.append(f"font family {fam}: Brand.cs {families.get(fam)}, tokens.json {want}")
    print(f"Brand drift: Brand.cs matches {path} (approved exceptions apart)." if not problems else f"Brand drift: {len(problems)} difference(s) from {path}.")
    return problems


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    update = "--update" in sys.argv
    problems = check_drift() + check_literals(update, "--init" in sys.argv)
    for p in problems:
        print("  " + p)
    if problems:
        print("BRAND CHECK FAILED")
        sys.exit(1)
    print("Brand check passed.")


if __name__ == "__main__":
    main()
