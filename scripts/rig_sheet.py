"""Shaolin 36: one review sheet from rig_check.py's renders (needs Pillow; run with the system Python):

  python -I scripts/rig_sheet.py <checks_dir> [title]
  python -I scripts/rig_sheet.py <checks_dir> --before <older checks_dir> [title]

Puts every pose_*_front.png / pose_*_34.png pair (rest, fists + head turn, front kick, horse + punch, and any extra
poses rig_check.py rendered) and the close-ups side by side on paper, and writes <checks_dir>/sheet_rig.png.
With --before: one row per pose, the older rig's front and 3/4 on the left and this one's on the right
(<checks_dir>/sheet_before_after.png).
"""
import glob
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import model_sheet as ms  # noqa: E402

ORDER = ("rest", "fists_head_turn", "front_kick", "horse_punch", "arms_down", "overhead_guard")


def pose_names(d):
    names = [os.path.basename(p)[5:-10] for p in sorted(glob.glob(os.path.join(d, "pose_*_front.png")))]
    return [n for n in ORDER if n in names] + [n for n in names if n not in ORDER]


def shot(p, label, w, h):
    im, box = ms.on(ms.PAPER, p)
    return ms.cell(ms.fit(im, box or (0, 0, im.width, im.height), w - 20, h - 60), w, h, ms.PAPER, label, 22)


def before_after(d, before, title):
    tag = lambda x: os.path.basename(os.path.normpath(x))
    title = title or f"before: {tag(before)}  |  after: {tag(d)}"
    w, h = 460, 560
    cells = []
    for n in [n for n in pose_names(d) if os.path.exists(os.path.join(before, f"pose_{n}_front.png"))]:
        for src, when in ((before, "before"), (d, "after")):
            for view, label in (("front", "front"), ("34", "3/4")):
                cells.append(shot(os.path.join(src, f"pose_{n}_{view}.png"), f"{when}: {n.replace('_', ' ')}, {label}", w, h))
    out = os.path.join(d, "sheet_before_after.png")
    ms.grid(cells, 4, title).save(out)
    print(out)


def main():
    args = sys.argv[1:]
    d = args.pop(0)
    if args[:1] == ["--before"]:
        before_after(d, args[1], args[2] if len(args) > 2 else None)
        return
    title = args[0] if args else os.path.basename(os.path.normpath(d)) + ": rig check"
    names = pose_names(d)
    shots = []
    for n in names:
        for view, label in (("front", "front"), ("34", "3/4")):
            p = os.path.join(d, f"pose_{n}_{view}.png")
            if os.path.exists(p):
                shots.append((p, f"{n.replace('_', ' ')}: {label}"))
    for n in ("close_neck_34", "close_neck_back", "close_fist"):
        p = os.path.join(d, n + ".png")
        if os.path.exists(p):
            shots.append((p, n.replace("_", " ")))
    w, h = 520, 620
    cells = []
    for p, label in shots:
        im, box = ms.on(ms.PAPER, p)
        cells.append(ms.cell(ms.fit(im, box or (0, 0, im.width, im.height), w - 20, h - 60), w, h, ms.PAPER, label, 22))
    out = os.path.join(d, "sheet_rig.png")
    ms.grid(cells, 4, title).save(out)
    print(out)


if __name__ == "__main__":
    main()
