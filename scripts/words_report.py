"""The Chinese still to be rewritten, with the screens' pictures, on one page.

    python scripts/words_report.py [pictures folder]     (default: docs/visual-update/ui-2026-12-22)

Writes report.html in that folder from game/text/strings.csv and tips.csv: every line marked draft, by section. Change a line in
those files and its `by` to chan, run this again, and it leaves the list.
"""
import csv
import html
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
PICTURES = [
    ("title", "Title"), ("run_choose", "First technique"), ("run_confirm", "The confirm step"), ("choose_new", "New technique"),
    ("choose_level", "Level-up"), ("choose_which", "Secret Scroll: which technique"), ("choose_scroll", "Secret Scroll"),
    ("choose_gauge", "Medicine: one gauge"), ("choose_gauges", "Elixirs: two gauges"), ("choose_knack", "窍门"),
    ("run_place", "Choose a button"), ("run_card", "Chamber card"), ("run_card_long", "Chamber card, fullest"),
    ("gauge_flow", "Third fight in a row: HP and Qi carried in"), ("run_doors", "Cleared chamber"), ("hud_low", "Fight"),
    ("run_pause", "Pause"), ("run_abandon", "Giving up"), ("run_defeat", "Defeat"), ("run_victory", "Victory"),
]


def sections(path):
    """[(heading, [(key, en, zh, by)])]: a run of # lines is the heading of the rows under it."""
    out, notes, header = [("", [])], [], True
    for line in path.read_text(encoding="utf8").splitlines():
        if line.startswith("#"):
            notes.append(line.lstrip("# "))
        elif line:
            if header:
                header, notes = False, []
                continue
            if notes:
                out.append((" ".join(notes), []))
                notes = []
            out[-1][1].append(next(csv.reader([line]))[:4])
    return out


def main():
    folder = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else ROOT / "docs/visual-update/ui-2026-12-22")
    e = html.escape
    body, count = [], 0
    for file in ("strings.csv", "tips.csv"):
        for heading, rows in sections(ROOT / "game/text" / file):
            drafts = [r for r in rows if r[3].strip() == "draft"]
            if not drafts:
                continue
            count += len(drafts)
            title = heading or "The chamber card's tips"
            body.append(f"<h3>{e(title)} <small>{file}, {len(drafts)}</small></h3><table>")
            body += [f"<tr><td class=zh>{e(zh)}</td><td>{e(en)}</td><td class=key>{e(key)}</td></tr>" for key, en, zh, _ in drafts]
            body.append("</table>")
    pictures = []
    for name, title in PICTURES:
        sizes = [s for s in ("1080p", "720p", "630p") if (folder / s / f"{name}.png").exists()]
        if sizes:
            links = " · ".join(f'<a href="{s}/{name}.png">{s}</a>' for s in sizes)
            pictures.append(f'<figure><a href="{sizes[0]}/{name}.png"><img loading=lazy src="{sizes[0]}/{name}.png"></a><figcaption>{e(title)} <small>{links}</small></figcaption></figure>')
    (folder / "report.html").write_text(f"""<!DOCTYPE html><html lang="en"><meta charset="utf-8"><title>少林卅六: screens and drafted lines</title>
<style>body{{font:16px/1.5 "Noto Sans SC","Microsoft YaHei",sans-serif;max-width:1200px;margin:32px auto;padding:0 20px;background:#f5f0e8;color:#111}}
.grid{{display:grid;grid-template-columns:1fr 1fr;gap:20px}}figure{{margin:0}}img{{width:100%;border:1px solid #111}}small,.key{{color:#666;font-size:13px}}
table{{border-collapse:collapse;width:100%}}td{{border-top:1px solid #bbb;padding:6px 10px 6px 0;vertical-align:top;width:40%}}.zh{{font-size:18px}}.key{{width:20%}}</style>
<h1>少林卅六</h1><h2>The screens</h2><div class=grid>{''.join(pictures)}</div>
<h2>{count} drafted lines to rewrite</h2><p>Change the Chinese in game/text/strings.csv (tips: game/text/tips.csv) and set its last column from draft to chan.
The game reads both files when it starts. {{0}} and {{1}} are where the game puts a name or a number.</p>{''.join(body)}</html>""", encoding="utf8")
    print(f"{count} drafts, {len(pictures)} screens: {folder / 'report.html'}")


if __name__ == "__main__":
    main()
