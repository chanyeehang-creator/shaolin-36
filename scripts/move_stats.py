# Builds "docs/move stats.xlsx" (罗汉拳 and 虎形拳: every hit, default and level variants) from game/data/*.csv.
# Usage: python scripts/move_stats.py . "docs/move stats.xlsx"   (then open it in Excel once so the formulas get values)
# Rebuilding starts from scratch: edits made in the workbook (attack types, notes, your own string rows) must be copied
# into the tables below first (HITS, STRINGS).
"""Builds docs/move stats.xlsx: every 罗汉拳 and 虎形拳 hit, default and level variants, from the game's own sheets."""
import csv
import sys

from openpyxl import Workbook
from openpyxl.comments import Comment
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
from openpyxl.utils import get_column_letter
from openpyxl.worksheet.datavalidation import DataValidation

REPO = sys.argv[1]
OUT = sys.argv[2]

# ---------------------------------------------------------------- the game's sheets
rows = {}
hdr = None
for line in open(f"{REPO}/game/data/techniques.csv", encoding="utf-8").read().splitlines():
    if line.startswith("id,name,"):
        hdr = line.split(",")
        continue
    if hdr and not line.startswith("#") and line.strip():
        r = next(csv.reader([line]))
        rows[r[0]] = dict(zip(hdr, r))

rules = {}
for line in open(f"{REPO}/game/data/rules.csv", encoding="utf-8").read().splitlines():
    if line and not line.startswith("#"):
        p = next(csv.reader([line]))
        if len(p) >= 2:
            rules[p[0]] = p[1]
runv = {}
for line in open(f"{REPO}/game/data/run.csv", encoding="utf-8").read().splitlines():
    if line and not line.startswith("#"):
        p = next(csv.reader([line]))
        if len(p) >= 2:
            runv[p[0]] = p[1]

levels = []
for line in open(f"{REPO}/game/data/upgrades.csv", encoding="utf-8").read().splitlines():
    if line.startswith("luohan_quan_1,") or line.startswith("huxing_quan_1,"):
        levels.append(next(csv.reader([line])))


def num(v):
    v = (v or "").strip()
    if v == "":
        return None
    try:
        return int(v)
    except ValueError:
        return float(v)


def yes(v):
    return "Yes" if (v or "").strip().lower() == "true" else None


# ---------------------------------------------------------------- what each hit is (read from the poses and Chan's notes)
LH, HX = "罗汉拳", "虎形拳"
SIDE = {"r": "right", "l": "left", "m": "both"}

# key: (sheet id, move, kind, unlocked by, how to do it, attack type, form, striking limb, level changes, special, notes)
HITS = [
    ("luohan_quan_1", LH, "Hit", "Default", "Press", "Punch 拳", "Straight punch under the raised arm (上架下打)",
     "Left fist", {}, "",
     "Pose: the LEFT fist strikes, the right arm arched overhead; techniques.csv side says r. Check which you want (side only picks the reaction)."),
    ("luohan_quan_1c", LH, "Hit", "Lv1 A", "Hold the button through hit 1's wind-up (the charge starts on its frame 8)",
     "Palm 掌", "Standing palm (立掌), low stance", "Left palm", {"charged_from": "luohan_quan_1", "charge_at": 8},
     "Charged: 21 charge frames, let go during them and it drops back to the tap. Its stamina is paid when the charge commits, on top of the tap's.", ""),
    ("luohan_quan_f1", LH, "Hit", "Lv3 A", "Stick toward them + press (the 1st hit)", "Kick 腿", "Forward low kick (前踹)",
     "Left foot", {}, "Slides in 80 cm over its wind-up (advance). 下路: also hits a fighter lying down.", ""),
    ("luohan_quan_s1", LH, "Hit", "Lv3 B", "Stick left or right + press (the 1st hit)", "Palm 掌", "Palm-edge chop (劈掌), spinning",
     "Right palm", {},
     "Unhittable through its whole wind-up (17 frames). Circles 170 cm round to their side (the stick's way), closing in 55 cm. The opponent loses track of you for 60 frames. 下路.",
     "Chop filed under Palm; say if you want Chop as its own type."),
    ("luohan_quan_s2", LH, "Hit", "Lv3 B", "Press again after the side chop", "Punch 拳", "Cross-legged low punch (歇步冲拳)",
     "Left fist", {}, "Comes from their side, after the circle.", ""),
    ("luohan_quan_s2+L2A", LH, "Level copy", "Lv3 B + Lv2 A", "As above", "Punch 拳", "Cross-legged low punch (歇步冲拳)",
     "Left fist", {"dmg_pct": 200}, "Lv2 A: double damage.", ""),
    ("luohan_quan_s2+L2B", LH, "Level copy", "Lv3 B + Lv2 B", "As above", "Punch 拳", "Cross-legged low punch (歇步冲拳)",
     "Left fist", {"stun_pct": 200}, "Lv2 B: double stun.", ""),
    ("luohan_quan_2", LH, "Hit", "Default", "Press in hit 1's chain window", "Palm 掌", "Swinging open hand, palm up",
     "Right open hand", {}, "",
     "Named 连拳 (punch) on the sheet, but posed as an open-hand swing (Chan, 2026-12-08: not a punch)."),
    ("luohan_quan_2+L2A", LH, "Level copy", "Lv2 A", "As above", "Palm 掌", "Swinging open hand, palm up", "Right open hand",
     {"dmg_pct": 200}, "Lv2 A: double damage.", ""),
    ("luohan_quan_2+L2B", LH, "Level copy", "Lv2 B", "As above", "Palm 掌", "Swinging open hand, palm up", "Right open hand",
     {"stun_pct": 200}, "Lv2 B: double stun.", ""),
    ("luohan_quan_3", LH, "Hit", "Default", "Press in hit 2's chain window", "Kick 腿", "High front snap kick (弹腿)",
     "Right foot", {}, "", "Named 挑掌 (rising palm) on the sheet, but posed as a high right front kick."),
    ("luohan_quan_3+L2A", LH, "Level copy", "Lv2 A", "As above", "Kick 腿", "High front snap kick (弹腿)", "Right foot",
     {"dmg_pct": 200}, "Lv2 A: double damage.", ""),
    ("luohan_quan_3+L2B", LH, "Level copy", "Lv2 B", "As above", "Kick 腿", "High front snap kick (弹腿)", "Right foot",
     {"stun_pct": 200}, "Lv2 B: double stun.", ""),
    ("luohan_quan_4", LH, "Hit", "Default", "Press in hit 3's chain window", "Palm 掌", "Pushing palm (推掌), deep bow stance",
     "Left palm", {}, "Pushes 70 cm.", "Named 收势重拳 (heavy punch) on the sheet, but posed as a pushing left palm."),
    ("luohan_quan_4c", LH, "Hit", "Lv1 B", "Hold the button through hit 4's wind-up (the charge starts on its frame 8)",
     "Elbow 肘", "Elbow strike, horse stance", "Left elbow",
     {"charged_from": "luohan_quan_4", "charge_at": 8, "qi_pct": 200},
     "Charged: 6 charge frames. Pushes 200 cm. Double Qi.",
     "No 5th hit after it: Lv4 links the 5th hit to the tap (luohan_quan_4) only."),
    ("luohan_quan_5a", LH, "Hit", "Lv4 A", "Press in hit 4's chain window", "Punch 拳", "High knockdown punch",
     "Right fist", {"qi_pct": 200}, "Knocks down (a fighter with poise left isn't knocked down). Double Qi.", ""),
    ("luohan_quan_5b1", LH, "Hit", "Lv4 B", "Press in hit 4's chain window (one press plays all three)", "Palm 掌",
     "Triple palm 1", "Right palm", {}, "Chains into the next palm by itself.", ""),
    ("luohan_quan_5b2", LH, "Hit", "Lv4 B", "Plays by itself", "Palm 掌", "Triple palm 2", "Left palm", {},
     "Chains into the next palm by itself.", ""),
    ("luohan_quan_5b3", LH, "Hit", "Lv4 B", "Plays by itself", "Palm 掌", "Triple palm 3", "Right palm", {}, "", ""),

    ("huxing_quan_1", HX, "Hit", "Default", "Press", "Claw 爪", "Pouncing dive, both claws (扑)", "Both claws", {},
     "Lunges 125 cm and stops where it connects; then rolls forward 90 cm in its recovery if nothing chains. Chains only after recovery frame 16 (the roll). 下路.",
     ""),
    ("huxing_quan_1+L2A", HX, "Level copy", "Lv2 A", "As above (not charged)", "Claw 爪", "Pouncing dive, both claws (扑)",
     "Both claws", {"iframes_whole": True}, "Lv2 A: unhittable all through its wind-up.", ""),
    ("huxing_quan_1+L2B", HX, "Level copy", "Lv2 B", "As above (not charged)", "Claw 爪", "Pouncing dive, both claws (扑)",
     "Both claws", {"unblockable": "Yes"},
     "Lv2 B: unblockable (goes through 硬气功 and a 少林柔掌 plain block; a perfect parry still deflects it).", ""),
    ("huxing_quan_1c", HX, "Hit", "Lv1 A", "Hold the button: it charges in the tiger pose (from hit 1's frame 9)", "Claw 爪",
     "Long pounce, both claws", "Both claws", {"charged_from": "huxing_quan_1", "charge_at": 9},
     "Charged: 21 charge frames. Lunges 250 cm, stops where it connects. Same animation as hit 1.", ""),
    ("huxing_quan_1h", HX, "Hit", "Lv1 B", "Hold the button: it charges in the tiger pose (from hit 1's frame 9)", "Claw 爪",
     "Heavy pounce, both claws", "Both claws", {"charged_from": "huxing_quan_1", "charge_at": 9, "qi_pct": 50},
     "Charged: 21 charge frames. Heavy, stun 80, half Qi. Same animation as hit 1.", ""),
    ("huxing_quan_2", HX, "Hit", "Default", "Press after the pounce's roll", "Claw 爪", "Forward claw, other arm overhead (剪)",
     "Left claw", {}, "", ""),
    ("huxing_quan_f2a", HX, "Hit", "Lv3 A", "Stick toward them + press for hit 2 (one press = both punches)", "Punch 拳",
     "Double punch 1, from a raised knee", "Right fist", {"qi_pct": 50}, "Chains into the 2nd punch by itself. Half Qi.", ""),
    ("huxing_quan_f2b", HX, "Hit", "Lv3 A", "Plays by itself", "Punch 拳", "Double punch 2, higher", "Right fist",
     {"qi_pct": 50}, "Half Qi.", ""),
    ("huxing_quan_s2", HX, "Hit", "Lv3 B", "Stick left or right + press for hit 2", "Claw 爪",
     "Claw sweep, right to left (head height)", "Both claws (right leads)", {"qi_pct": 150}, "1.5x Qi. Wide: 90 degrees. 上路.", ""),
    ("huxing_quan_s3", HX, "Hit", "Lv3 B", "Press again", "Claw 爪", "Claw sweep, left to right (head height)",
     "Both claws (left leads)", {"qi_pct": 150}, "1.5x Qi. Takes hit 3's place; Lv4 follows from it. 上路.", ""),
    ("huxing_quan_3", HX, "Hit", "Default", "Press in hit 2's chain window", "Claw 爪", "Stamping claw thrust (虎扑)",
     "Right claw", {}, "Pushes 70 cm.", ""),
    ("huxing_quan_4a1", HX, "Hit", "Lv4 A", "Press after hit 3 or the 2nd sweep (one press = all four)", "Claw 爪",
     "Spinning claw 1", "Left claw", {"qi_pct": 50},
     "Chains on by itself; the four can't be cut short (no dodge until the last). Half Qi.", ""),
    ("huxing_quan_4a2", HX, "Hit", "Lv4 A", "Plays by itself", "Claw 爪", "Spinning claw 2, over the top", "Right claw",
     {"qi_pct": 50}, "Half Qi.", ""),
    ("huxing_quan_4a3", HX, "Hit", "Lv4 A", "Plays by itself", "Claw 爪", "Spinning claw 3, back hand", "Left claw",
     {"qi_pct": 50}, "Half Qi.", ""),
    ("huxing_quan_4a4", HX, "Hit", "Lv4 A", "Plays by itself", "Claw 爪", "Spinning claw 4, at the chest", "Right claw",
     {"qi_pct": 50}, "Half Qi. Pushes 60 cm.", ""),
    ("huxing_quan_4b", HX, "Hit", "Lv4 B", "Press after hit 3 or the 2nd sweep", "Claw 爪", "Crouching low claw (伏虎)",
     "Right claw", {"stagger": 60}, "Staggers 60 frames (1 s) instead of hitstun: 轻功 can't escape it. Heavy. 下路.", ""),
]

# The level copies take their numbers from the hit they copy.
def sheet_id(key):
    return key.split("+")[0]


NEXT = {
    "luohan_quan_1": "luohan_quan_2", "luohan_quan_1c": "luohan_quan_2", "luohan_quan_f1": "luohan_quan_2",
    "luohan_quan_s1": "luohan_quan_s2", "luohan_quan_s2": "luohan_quan_3", "luohan_quan_s2+L2A": "luohan_quan_3+L2A",
    "luohan_quan_s2+L2B": "luohan_quan_3+L2B", "luohan_quan_2": "luohan_quan_3", "luohan_quan_2+L2A": "luohan_quan_3+L2A",
    "luohan_quan_2+L2B": "luohan_quan_3+L2B", "luohan_quan_3": "luohan_quan_4", "luohan_quan_3+L2A": "luohan_quan_4",
    "luohan_quan_3+L2B": "luohan_quan_4", "luohan_quan_5b1": "luohan_quan_5b2", "luohan_quan_5b2": "luohan_quan_5b3",
    "huxing_quan_1": "huxing_quan_2", "huxing_quan_1+L2A": "huxing_quan_2", "huxing_quan_1+L2B": "huxing_quan_2",
    "huxing_quan_1c": "huxing_quan_2", "huxing_quan_1h": "huxing_quan_2", "huxing_quan_2": "huxing_quan_3",
    "huxing_quan_f2a": "huxing_quan_f2b", "huxing_quan_f2b": "huxing_quan_3", "huxing_quan_s2": "huxing_quan_s3",
    "huxing_quan_4a1": "huxing_quan_4a2", "huxing_quan_4a2": "huxing_quan_4a3", "huxing_quan_4a3": "huxing_quan_4a4",
}

# Every chained link, the level links included: (from, to, how, unlocked by)
LINKS = [
    ("luohan_quan_1", "luohan_quan_2", "Press in the chain window", "Default"),
    ("luohan_quan_1c", "luohan_quan_2", "Press in the chain window", "Lv1 A"),
    ("luohan_quan_f1", "luohan_quan_2", "Press in the chain window", "Lv3 A"),
    ("luohan_quan_s1", "luohan_quan_s2", "Press in the chain window", "Lv3 B"),
    ("luohan_quan_s2", "luohan_quan_3", "Press in the chain window", "Lv3 B"),
    ("luohan_quan_2", "luohan_quan_3", "Press in the chain window", "Default"),
    ("luohan_quan_3", "luohan_quan_4", "Press in the chain window", "Default"),
    ("luohan_quan_4", "luohan_quan_5a", "Press in the chain window", "Lv4 A"),
    ("luohan_quan_4", "luohan_quan_5b1", "Press in the chain window", "Lv4 B"),
    ("luohan_quan_5b1", "luohan_quan_5b2", "By itself (auto chain)", "Lv4 B"),
    ("luohan_quan_5b2", "luohan_quan_5b3", "By itself (auto chain)", "Lv4 B"),
    ("huxing_quan_1", "huxing_quan_2", "Press (kept until recovery frame 16)", "Default"),
    ("huxing_quan_1", "huxing_quan_f2a", "Stick toward them + press", "Lv3 A"),
    ("huxing_quan_1", "huxing_quan_s2", "Stick to the side + press", "Lv3 B"),
    ("huxing_quan_1c", "huxing_quan_2", "Press (kept until recovery frame 16)", "Lv1 A"),
    ("huxing_quan_1h", "huxing_quan_2", "Press (kept until recovery frame 16)", "Lv1 B"),
    ("huxing_quan_2", "huxing_quan_3", "Press in the chain window", "Default"),
    ("huxing_quan_f2a", "huxing_quan_f2b", "By itself (auto chain)", "Lv3 A"),
    ("huxing_quan_f2b", "huxing_quan_3", "Press in the chain window", "Lv3 A"),
    ("huxing_quan_s2", "huxing_quan_s3", "Press in the chain window", "Lv3 B"),
    ("huxing_quan_3", "huxing_quan_4a1", "Press in the chain window", "Lv4 A"),
    ("huxing_quan_3", "huxing_quan_4b", "Press in the chain window", "Lv4 B"),
    ("huxing_quan_s3", "huxing_quan_4a1", "Press in the chain window", "Lv3 B + Lv4 A"),
    ("huxing_quan_s3", "huxing_quan_4b", "Press in the chain window", "Lv3 B + Lv4 B"),
    ("huxing_quan_4a1", "huxing_quan_4a2", "By itself (auto chain)", "Lv4 A"),
    ("huxing_quan_4a2", "huxing_quan_4a3", "By itself (auto chain)", "Lv4 A"),
    ("huxing_quan_4a3", "huxing_quan_4a4", "By itself (auto chain)", "Lv4 A"),
]

STRINGS = [
    ("罗汉拳 default", "Default", ["luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4"]),
    ("罗汉拳 charged palm start", "Lv1 A", ["luohan_quan_1c", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4"]),
    ("罗汉拳 charged elbow finish", "Lv1 B", ["luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4c"]),
    ("罗汉拳 double damage", "Lv2 A", ["luohan_quan_1", "luohan_quan_2+L2A", "luohan_quan_3+L2A", "luohan_quan_4"]),
    ("罗汉拳 double stun", "Lv2 B", ["luohan_quan_1", "luohan_quan_2+L2B", "luohan_quan_3+L2B", "luohan_quan_4"]),
    ("罗汉拳 forward kick start", "Lv3 A", ["luohan_quan_f1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4"]),
    ("罗汉拳 side circle start", "Lv3 B", ["luohan_quan_s1", "luohan_quan_s2", "luohan_quan_3", "luohan_quan_4"]),
    ("罗汉拳 + knockdown punch", "Lv4 A", ["luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4", "luohan_quan_5a"]),
    ("罗汉拳 + triple palm", "Lv4 B", ["luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4", "luohan_quan_5b1",
                                      "luohan_quan_5b2", "luohan_quan_5b3"]),
    ("罗汉拳 example: charged start, double damage, knockdown punch", "Lv1 A, Lv2 A, Lv4 A",
     ["luohan_quan_1c", "luohan_quan_2+L2A", "luohan_quan_3+L2A", "luohan_quan_4", "luohan_quan_5a"]),
    ("虎形拳 default", "Default", ["huxing_quan_1", "huxing_quan_2", "huxing_quan_3"]),
    ("虎形拳 long pounce start", "Lv1 A", ["huxing_quan_1c", "huxing_quan_2", "huxing_quan_3"]),
    ("虎形拳 heavy pounce start", "Lv1 B", ["huxing_quan_1h", "huxing_quan_2", "huxing_quan_3"]),
    ("虎形拳 double punch", "Lv3 A", ["huxing_quan_1", "huxing_quan_f2a", "huxing_quan_f2b", "huxing_quan_3"]),
    ("虎形拳 claw sweeps", "Lv3 B", ["huxing_quan_1", "huxing_quan_s2", "huxing_quan_s3"]),
    ("虎形拳 + spinning claws", "Lv4 A", ["huxing_quan_1", "huxing_quan_2", "huxing_quan_3", "huxing_quan_4a1", "huxing_quan_4a2",
                                        "huxing_quan_4a3", "huxing_quan_4a4"]),
    ("虎形拳 + crouching blow", "Lv4 B", ["huxing_quan_1", "huxing_quan_2", "huxing_quan_3", "huxing_quan_4b"]),
    ("虎形拳 example: heavy pounce, claw sweeps, spinning claws", "Lv1 B, Lv3 B, Lv4 A (Lv2 either)",
     ["huxing_quan_1h", "huxing_quan_s2", "huxing_quan_s3", "huxing_quan_4a1", "huxing_quan_4a2", "huxing_quan_4a3",
      "huxing_quan_4a4"]),
]

LEVEL_PLAIN = {
    ("luohan_quan_1", "1", "A"): "Hold hit 1: a heavy charged palm (luohan_quan_1c).",
    ("luohan_quan_1", "1", "B"): "Hold hit 4: a charged elbow (luohan_quan_4c) with double Qi.",
    ("luohan_quan_1", "2", "A"): "Hits 2 and 3 (and the side punch s2) deal double damage.",
    ("luohan_quan_1", "2", "B"): "Hits 2 and 3 (and the side punch s2) deal double stun.",
    ("luohan_quan_1", "3", "A"): "Stick toward them on the 1st hit: the forward low kick (luohan_quan_f1).",
    ("luohan_quan_1", "3", "B"): "Stick to the side on the 1st hit: the side circle chop then a low punch (s1, s2).",
    ("luohan_quan_1", "4", "A"): "A 5th hit after hit 4: the knockdown punch (5a), double Qi.",
    ("luohan_quan_1", "4", "B"): "A 5th hit after hit 4: the triple palm (5b1-5b3) from one press.",
    ("huxing_quan_1", "1", "A"): "Hold hit 1 in the tiger pose: the long pounce (huxing_quan_1c), lunge 250 cm.",
    ("huxing_quan_1", "1", "B"): "Hold hit 1 in the tiger pose: the heavy pounce (huxing_quan_1h), stun 80, half Qi.",
    ("huxing_quan_1", "2", "A"): "Hit 1 (the tap) is unhittable through its whole wind-up.",
    ("huxing_quan_1", "2", "B"): "Hit 1 (the tap) is unblockable.",
    ("huxing_quan_1", "3", "A"): "Stick toward them on hit 2: the double punch (f2a, f2b), half Qi each.",
    ("huxing_quan_1", "3", "B"): "Stick to the side on hit 2: two claw sweeps (s2, s3), 1.5x Qi each; s3 takes hit 3's place.",
    ("huxing_quan_1", "4", "A"): "A 4th hit after hit 3 or s3: four spinning claws (4a1-4a4), half Qi each.",
    ("huxing_quan_1", "4", "B"): "A 4th hit after hit 3 or s3: the crouching heavy blow (4b), staggers 1 s.",
}

# ---------------------------------------------------------------- styles
FONT = "Arial"
F_IN = Font(name=FONT, size=10, color="0000FF")
F_FX = Font(name=FONT, size=10, color="000000")
F_TXT = Font(name=FONT, size=10, color="000000")
F_HEAD = Font(name=FONT, size=10, bold=True, color="FFFFFF")
F_SEC = Font(name=FONT, size=10, bold=True, color="1F1F1F")
F_TITLE = Font(name=FONT, size=14, bold=True)
F_BOLD = Font(name=FONT, size=10, bold=True)
FILL_HEAD = PatternFill("solid", fgColor="44546A")
FILL_SEC = PatternFill("solid", fgColor="D9E1F2")
FILL_TYPE = PatternFill("solid", fgColor="FFFF00")
FILL_LH = PatternFill("solid", fgColor="FFF8EC")
FILL_HX = PatternFill("solid", fgColor="EEF6EE")
THIN = Side(style="thin", color="BFBFBF")
BORDER = Border(left=THIN, right=THIN, top=THIN, bottom=THIN)
WRAP = Alignment(wrap_text=True, vertical="top")
CENTER = Alignment(horizontal="center", vertical="top", wrap_text=True)

wb = Workbook()

# ---------------------------------------------------------------- Rules
ru = wb.active
ru.title = "Rules"
ru["A1"] = "Game rules the hit stats use (from game/data/rules.csv and run.csv)"
ru["A1"].font = F_TITLE
ru["A2"] = "Blue = copied from the game's sheets. Change one here and every formula on the other tabs follows."
ru["A2"].font = Font(name=FONT, size=10, italic=True)
heads = ["Weight", "Stun (enemy gauge)", "Defender's 硬气功 stamina per block", "Damage through any block (%)",
         "Poise damage"]
for i, h in enumerate(heads):
    c = ru.cell(row=4, column=2 + i, value=h)
    c.font, c.fill, c.alignment, c.border = F_HEAD, FILL_HEAD, CENTER, BORDER
W_ROWS = {}
for j, w in enumerate(["light", "medium", "heavy"]):
    r = 5 + j
    W_ROWS[w] = r
    vals = [w, int(rules[f"stun_{w}"]), int(rules[f"block_stamina_{w}"]),
            int(rules["block_heavy_damage_pct"]) if w == "heavy" else 0, int(rules[f"poise_damage_{w}"])]
    for i, v in enumerate(vals):
        c = ru.cell(row=r, column=2 + i, value=v)
        c.font = F_TXT if i == 0 else F_IN
        c.border = BORDER
        c.alignment = CENTER
ru["G5"] = "rules.csv stun_light/medium/heavy, block_stamina_*, block_heavy_damage_pct (heavy only), poise_damage_*"
ru["G5"].font = Font(name=FONT, size=9, italic=True)
W_RANGE = "Rules!$B$5:$B$7"
STUN_RANGE = "Rules!$C$5:$C$7"
BLOCK_RANGE = "Rules!$D$5:$D$7"
THROUGH_RANGE = "Rules!$E$5:$E$7"
POISE_RANGE = "Rules!$F$5:$F$7"

scal = [
    ("Qi for a landed hit (qi_per_hit)", int(rules["qi_per_hit"]), "rules.csv qi_per_hit. A level's Qi % scales this."),
    ("Frames per second", 60, "The sim runs at 60 ticks a second (Sim.TicksPerSecond)."),
    ("Practice opponent's stun gauge", int(rules["stun_max"]), "rules.csv stun_max (three whole 罗汉拳 strings)."),
    ("Common enemy's stun gauge", int(runv["enemy_stun"]), "run.csv enemy_stun"),
    ("Rare enemy's stun gauge", int(runv["rare_stun"]), "run.csv rare_stun"),
    ("Mini boss's stun gauge", int(runv["miniboss_stun"]), "run.csv miniboss_stun"),
    ("Boss's stun gauge", int(runv["boss_stun"]), "run.csv boss_stun"),
    ("Dizzy when the gauge empties (frames)", int(rules["stun_dizzy_frames"]), "rules.csv stun_dizzy_frames"),
    ("Your max stamina", int(rules["stamina_max"]), "rules.csv stamina_max (enemies have no stamina)"),
    ("Enemy poise: novice / monk / master", f'{rules["poise_light"]} / {rules["poise_medium"]} / {rules["poise_heavy"]}',
     "rules.csv poise_light/medium/heavy: hits taken before they flinch"),
    ("Hits on a fighter lying down, per knockdown", int(rules["down_hits_max"]), "rules.csv down_hits_max (下路 strikes)"),
    ("Perfect clash: their stagger (frames) / your Qi", f'{rules["clash_perfect_stagger"]} / {rules["clash_perfect_qi"]}',
     "rules.csv clash_perfect_stagger, clash_perfect_qi"),
    ("Dodge cancel: recovery % before a dodge can cut it", int(rules["dodge_cancel_pct"]), "rules.csv dodge_cancel_pct"),
]
for i, h in enumerate(["Rule", "Value", "Source"]):
    c = ru.cell(row=9, column=2 + i, value=h)
    c.font, c.fill, c.border = F_HEAD, FILL_HEAD, BORDER
SC = {}
for i, (label, v, src) in enumerate(scal):
    r = 10 + i
    ru.cell(row=r, column=2, value=label).font = F_TXT
    c = ru.cell(row=r, column=3, value=v)
    c.font, c.alignment = F_IN, Alignment(horizontal="center")
    ru.cell(row=r, column=4, value=src).font = Font(name=FONT, size=9, italic=True)
    for col in (2, 3, 4):
        ru.cell(row=r, column=col).border = BORDER
    SC[label] = f"Rules!$C${r}"
QI_PER_HIT = SC["Qi for a landed hit (qi_per_hit)"]
FPS = SC["Frames per second"]
ru.column_dimensions["A"].width = 3
ru.column_dimensions["B"].width = 46
ru.column_dimensions["C"].width = 18
ru.column_dimensions["D"].width = 30
ru.column_dimensions["E"].width = 22
ru.column_dimensions["F"].width = 14

# ---------------------------------------------------------------- Hits
hs = wb.create_sheet("Hits", 0)
# (id, header, section, width, input?, note)
COLS = [
    ("key", "Key", "Identity", 20, True, "Unique name of this row. Type it on the Strings tab. A '+L2A' ending = the same hit with a level's change (Lv2 A)."),
    ("move", "Move", "Identity", 8, True, None),
    ("name", "Hit", "Identity", 26, True, "The name on game/data/techniques.csv (plus the level for a level copy)."),
    ("sid", "techniques.csv id", "Identity", 16, True, None),
    ("kind", "Row kind", "Identity", 10, True, "Hit = a hit of its own. Level copy = a hit already listed, as a level changes it (counted once on Attack types)."),
    ("unlock", "Unlocked by", "Identity", 11, True, "Default = without levels. Lv1 A = the A option of level 1, and so on (see Levels)."),
    ("how", "How to do it", "Identity", 30, True, None),
    ("atype", "Attack type", "Attack type", 11, True, "Yellow: your call. For 窍门 that affect a type of attack later (e.g. 'punch-type attacks gain hyper armor'). Types used: Punch 拳, Palm 掌, Claw 爪, Kick 腿, Elbow 肘."),
    ("form", "Form", "Attack type", 26, True, "What the hit looks like (from the poses)."),
    ("limb", "Striking limb", "Attack type", 13, True, "The hand or foot that lands it, read from the strike pose."),
    ("weight", "Weight", "Basics", 8, True, "light / medium / heavy. Sets the stun by default, the block cost, poise damage and who wins a clash."),
    ("height", "Height 三路", "Basics", 8, True, "上路 high (head), 中路 mid (body), 下路 low (legs; also hits a fighter lying down)."),
    ("chain", "Chain no.", "Basics", 7, True, "Combo chain number 1 (starter) to 5 (finisher). In a hit's chain window you can go into any attack whose next hit has a higher number."),
    ("dmg_base", "Base damage", "Damage & stun", 8, True, None),
    ("dmg_pct", "Damage % (level)", "Damage & stun", 8, True, "A level's damage_pct. 100% = unchanged."),
    ("dmg", "Damage", "Damage & stun", 8, False, "Base damage x Damage %, rounded."),
    ("stun_set", "Stun on the sheet", "Damage & stun", 8, True, "techniques.csv stun. Blank = by weight (Rules tab)."),
    ("stun_pct", "Stun % (level)", "Damage & stun", 8, True, "A level's stun_pct. 100% = unchanged."),
    ("stun", "Stun", "Damage & stun", 8, False, "Stun taken from an enemy's stun gauge when it lands (blocked or parried: none). Gauge sizes on the Rules tab."),
    ("stam", "Stamina (this row)", "Cost & Qi", 8, True, "Your stamina this hit costs. Enemies have no stamina."),
    ("cfrom", "Charged from", "Cost & Qi", 14, True, "For a charged hit: the tap it charges from. Both stamina costs are paid."),
    ("cat", "Charge starts on tap frame", "Cost & Qi", 8, True, "The tap's wind-up frame the charge starts on (upgrades.csv charge_at)."),
    ("stam_all", "Stamina paid in all", "Cost & Qi", 8, False, "This row's stamina, plus the tap's for a charged hit (paid on the press; the charge's when it commits)."),
    ("qi_pct", "Qi gain % (level)", "Cost & Qi", 8, True, "A level's qi_gain_pct. 100% = unchanged."),
    ("qi", "Qi on hit", "Cost & Qi", 7, False, "qi_per_hit (Rules) x Qi gain %, rounded. None of these hits costs Qi."),
    ("startup", "Startup", "Speed (frames, 60 = 1 s)", 7, True, "Wind-up frames. A chained or pressed hit lands this many frames after it starts."),
    ("active", "Active", "Speed (frames, 60 = 1 s)", 7, True, "Frames the hit can land."),
    ("recovery", "Recovery", "Speed (frames, 60 = 1 s)", 8, True, None),
    ("total", "Total", "Speed (frames, 60 = 1 s)", 7, False, "Startup + active + recovery (this row only)."),
    ("lands", "Lands (frames from press)", "Speed (frames, 60 = 1 s)", 8, False, "Frames from the press to the hit. A charged hit adds the tap's frames before the charge starts."),
    ("lands_s", "Lands (s)", "Speed (frames, 60 = 1 s)", 7, False, None),
    ("whole_s", "Press to free (s)", "Speed (frames, 60 = 1 s)", 8, False, "Seconds from the press until you can act again, if nothing is chained."),
    ("cframes", "Charge frames", "Speed (frames, 60 = 1 s)", 7, True, "A charged hit: the first frames of its wind-up that are the charge. Let go in them and it drops back to the tap."),
    ("hitstun", "Hitstun", "On hit", 7, True, "Frames the defender is frozen after the hit."),
    ("stagger", "Stagger (instead)", "On hit", 8, True, "A level's stagger_frames: a stagger in place of the hitstun; 轻功 can't escape it."),
    ("adv", "Frame advantage on hit", "On hit", 9, False, "Frames you are free before them, the hit landing on its first active frame and nothing chained: (stagger or hitstun) - active - recovery. Measured in the game, 2026-12-17. Plus = your turn."),
    ("kb", "Knockback (cm)", "On hit", 8, True, "How far a landed hit pushes them."),
    ("kd", "Knockdown", "On hit", 8, True, None),
    ("floor", "Hits someone lying down", "On hit", 8, False, "下路 strikes hit a knocked-down fighter (at most 2 per knockdown)."),
    ("reach", "Reach (cm)", "Range & movement", 7, True, None),
    ("advance", "Advance (cm)", "Range & movement", 8, True, "Steps forward over the wind-up (stops at touching distance)."),
    ("lunge", "Lunge (cm)", "Range & movement", 7, True, "Surges forward over the active frames, carrying the hit."),
    ("full", "Full reach (cm)", "Range & movement", 8, False, "Reach + advance + lunge: the farthest it can land (the game's FullReachCm)."),
    ("angle", "Hit angle (deg)", "Range & movement", 7, True, "How wide the strike is (60 = 30 either side). Stepping aside in the wind-up can slip it."),
    ("lstop", "Lunge stops on contact", "Range & movement", 8, True, None),
    ("radv", "Recovery advance (cm)", "Range & movement", 8, True, "Carries on forward through the recovery (虎形拳 1's roll)."),
    ("circle", "Circles round (cm)", "Range & movement", 8, True, "罗汉拳 s1: circles to their side over the wind-up (closing in 55 cm)."),
    ("next", "Next hit (key)", "Combo", 16, True, "The hit a press in the chain window goes on to (levels add more: Links tab)."),
    ("cw", "Chain window", "Combo", 7, True, "First recovery frames where a press starts the next hit."),
    ("cat2", "Chain at", "Combo", 7, True, "Recovery frames that play out before anything chains (a press earlier is kept)."),
    ("auto", "Auto chain", "Combo", 7, True, "The next hit starts by itself: one press plays the whole run of them."),
    ("link", "True-combo frames into next", "Combo", 9, False, "How many frames of the chain window still combo into the next hit (the game's LinkFramesInto). 0 = they always get a gap."),
    ("iframes", "Invincible frames", "Defence", 8, True, "Frames from the press that strikes pass through you."),
    ("unblock", "Unblockable", "Defence", 8, True, None),
    ("armor", "Hyper armor", "Defence", 7, True, "None of these hits has it yet."),
    ("clash", "Clash window", "Defence", 7, True, "The last frames of the wind-up where a strike meeting it clashes (拼招)."),
    ("pclash", "Perfect clash frames", "Defence", 7, True, "The first frames of the clash window: a strike landing there is a perfect clash."),
    ("block", "Their 硬气功 stamina per block", "Defence", 8, False, "By weight (Rules)."),
    ("through", "Damage through a block", "Defence", 8, False, "Heavy hits still deal part of their damage through any block (Rules)."),
    ("poise", "Poise damage", "Defence", 7, False, "By weight (Rules). The hit that takes the last poise makes them stumble."),
    ("lock", "They lose you (frames)", "Defence", 8, True, "The opponent keeps facing where you were this long."),
    ("special", "Special properties", "Notes", 44, True, None),
    ("notes", "Notes / to check", "Notes", 40, True, None),
]
L = {c[0]: get_column_letter(i + 1) for i, c in enumerate(COLS)}
FIRST, HEAD_SEC, HEAD = 4, 2, 3
LAST = FIRST + len(HITS) - 1


def rng(cid):
    return f"${L[cid]}${FIRST}:${L[cid]}${LAST}"


hs["A1"] = "罗汉拳 and 虎形拳: every hit, default and level variants"
hs["A1"].font = F_TITLE
# section header row
sec_start = {}
for i, c in enumerate(COLS):
    sec_start.setdefault(c[2], i + 1)
secs = list(dict.fromkeys(c[2] for c in COLS))
for s in secs:
    cols = [i + 1 for i, c in enumerate(COLS) if c[2] == s]
    a, b = min(cols), max(cols)
    hs.merge_cells(start_row=HEAD_SEC, start_column=a, end_row=HEAD_SEC, end_column=b)
    cell = hs.cell(row=HEAD_SEC, column=a, value=s)
    cell.font, cell.fill, cell.alignment = F_SEC, FILL_SEC, Alignment(horizontal="center")
    for col in range(a, b + 1):
        hs.cell(row=HEAD_SEC, column=col).border = BORDER
for i, (cid, h, s, w, is_in, note) in enumerate(COLS):
    cell = hs.cell(row=HEAD, column=i + 1, value=h)
    cell.font, cell.fill, cell.alignment, cell.border = F_HEAD, FILL_HEAD, CENTER, BORDER
    if note:
        cell.comment = Comment(note, "Claude")
        cell.comment.width, cell.comment.height = 300, 120
    hs.column_dimensions[get_column_letter(i + 1)].width = w
hs.row_dimensions[HEAD].height = 54

ROW_OF = {}
for n, (key, move, kind, unlock, how, atype, form, limb, ch, special, notes) in enumerate(HITS):
    r = FIRST + n
    ROW_OF[key] = r
    t = rows[sheet_id(key)]
    lvl = {"+L2A": " · Lv2 A", "+L2B": " · Lv2 B"}.get(key[len(sheet_id(key)):], "")
    v = {
        "key": key, "move": move, "name": t["name"] + lvl, "sid": sheet_id(key), "kind": kind, "unlock": unlock,
        "how": how, "atype": atype, "form": form, "limb": limb, "weight": t["weight"], "height": t.get("height") or None,
        "chain": num(t.get("chain")), "dmg_base": num(t["damage"]), "dmg_pct": ch.get("dmg_pct", 100),
        "stun_set": num(t.get("stun")), "stun_pct": ch.get("stun_pct", 100), "stam": num(t["stamina"]),
        "cfrom": ch.get("charged_from"), "cat": ch.get("charge_at"), "qi_pct": ch.get("qi_pct", 100),
        "startup": num(t["startup"]), "active": num(t["active"]), "recovery": num(t["recovery"]),
        "cframes": num(t.get("charge_frames")), "hitstun": num(t["hitstun"]), "stagger": ch.get("stagger"),
        "kb": num(t.get("knockback")), "kd": yes(t.get("knockdown")), "reach": num(t["reach"]),
        "advance": num(t.get("advance")) or 0, "lunge": num(t.get("lunge")) or 0, "angle": num(t.get("hit_angle")),
        "lstop": yes(t.get("lunge_stops")), "radv": num(t.get("recovery_advance")), "circle": num(t.get("circle")),
        "next": NEXT.get(key), "cw": num(t.get("chain_window")), "cat2": num(t.get("chain_at")),
        "auto": yes(t.get("auto_chain")), "iframes": num(t.get("invincible")) or None,
        "unblock": ch.get("unblockable"), "armor": None, "clash": num(t.get("clash_window")),
        "pclash": num(t.get("perfect_clash")), "lock": num(t.get("lose_lock")), "special": special or None,
        "notes": notes or None,
    }
    c = lambda cid: f"{L[cid]}{r}"
    hit_eff = f'IF({c("stagger")}>0,{c("stagger")},{c("hitstun")})'
    nxt_start = f'INDEX({rng("startup")},MATCH({c("next")},{rng("key")},0))'
    f = {
        "dmg": f'=ROUND({c("dmg_base")}*{c("dmg_pct")}/100,0)',
        "stun": f'=ROUND(IF({c("stun_set")}="",INDEX({STUN_RANGE},MATCH({c("weight")},{W_RANGE},0)),{c("stun_set")})*{c("stun_pct")}/100,0)',
        "stam_all": f'={c("stam")}+IF({c("cfrom")}="",0,INDEX({rng("stam")},MATCH({c("cfrom")},{rng("key")},0)))',
        "qi": f'=ROUND({QI_PER_HIT}*{c("qi_pct")}/100,0)',
        "total": f'={c("startup")}+{c("active")}+{c("recovery")}',
        "lands": f'=IF({c("cfrom")}="",0,{c("cat")})+{c("startup")}',
        "lands_s": f'={c("lands")}/{FPS}',
        "whole_s": f'=({c("lands")}+{c("active")}+{c("recovery")})/{FPS}',
        "adv": f'={hit_eff}-{c("active")}-{c("recovery")}',
        "floor": f'=IF({c("height")}="下路","Yes","")',
        "full": f'={c("reach")}+{c("advance")}+{c("lunge")}',
        "link": f'=IF({c("next")}="","",IF({c("cat2")}>={c("hitstun")}-{c("active")}-{nxt_start},0,'
                f'MIN({c("cw")},MAX(0,{c("hitstun")}-{c("active")}-{nxt_start}))))',
        "block": f'=INDEX({BLOCK_RANGE},MATCH({c("weight")},{W_RANGE},0))',
        "through": f'=ROUND({c("dmg")}*INDEX({THROUGH_RANGE},MATCH({c("weight")},{W_RANGE},0))/100,0)',
        "poise": f'=INDEX({POISE_RANGE},MATCH({c("weight")},{W_RANGE},0))',
    }
    if ch.get("iframes_whole"):
        f["iframes"] = f'={c("startup")}'
    fill = FILL_LH if move == LH else FILL_HX
    for i, (cid, h, s, w, is_in, note) in enumerate(COLS):
        cell = hs.cell(row=r, column=i + 1)
        if cid in f:
            cell.value = f[cid]
            cell.font = F_FX
        else:
            cell.value = v.get(cid)
            cell.font = F_IN if is_in and cid not in ("special", "notes") else F_TXT
        cell.border = BORDER
        cell.alignment = WRAP if w >= 13 else CENTER
        cell.fill = FILL_TYPE if cid == "atype" else fill
        if cid in ("dmg_pct", "stun_pct", "qi_pct"):
            cell.number_format = '0"%"'
        if cid in ("lands_s", "whole_s"):
            cell.number_format = "0.00"
        if cid == "adv":
            cell.number_format = '+0;-0;0'
hs.freeze_panes = hs.cell(row=FIRST, column=5)
hs.auto_filter.ref = f"A{HEAD}:{get_column_letter(len(COLS))}{LAST}"
hs.sheet_view.zoomScale = 90

# Attack type picker on the yellow column
dv = DataValidation(type="list", formula1='"Punch 拳,Palm 掌,Claw 爪,Kick 腿,Elbow 肘,Knee 膝,Chop 劈"', allow_blank=True)
hs.add_data_validation(dv)
dv.add(f"{L['atype']}{FIRST}:{L['atype']}{LAST}")

# ---------------------------------------------------------------- Links
lk = wb.create_sheet("Links", 1)
lk["A1"] = "Every chained link: does the next hit combo (land before their hitstun ends)?"
lk["A1"].font = F_TITLE
lk["A2"] = ("Chained at the first chance. 'Hitstun left' = frames of hitstun they still have when the next hit lands: 1 or more is a "
            "true combo. A 'Gap' lets them act (block, dodge, clash) between the hits.")
lk["A2"].font = Font(name=FONT, size=10, italic=True)
LH_HEAD = ["From", "To", "How", "Unlocked by", "From: hitstun", "From: active", "From: chain at", "To: startup",
           "Next hit lands (frames after this hit)", "Hitstun left when it lands", "True-combo frames (chain window)", "Result"]
LW = [18, 18, 30, 14, 9, 9, 9, 9, 13, 12, 12, 11]
for i, h in enumerate(LH_HEAD):
    cell = lk.cell(row=4, column=i + 1, value=h)
    cell.font, cell.fill, cell.alignment, cell.border = F_HEAD, FILL_HEAD, CENTER, BORDER
    lk.column_dimensions[get_column_letter(i + 1)].width = LW[i]
lk.row_dimensions[4].height = 45
H = "Hits!"
for n, (a, b, how, unlock) in enumerate(LINKS):
    r = 5 + n
    look = lambda col, ref: f'INDEX({H}${L[col]}${FIRST}:${L[col]}${LAST},MATCH({ref},{H}${L["key"]}${FIRST}:${L["key"]}${LAST},0))'
    vals = [a, b, how, unlock,
            f"={look('hitstun', f'$A{r}')}", f"={look('active', f'$A{r}')}", f"={look('cat2', f'$A{r}')}",
            f"={look('startup', f'$B{r}')}",
            f"=F{r}+G{r}+H{r}", f"=E{r}-I{r}",
            f'=IF(G{r}>=E{r}-F{r}-H{r},0,MIN({look("cw", f"$A{r}")},MAX(0,E{r}-F{r}-H{r})))',
            f'=IF(K{r}>0,"True combo","Gap")']
    for i, val in enumerate(vals):
        cell = lk.cell(row=r, column=i + 1, value=val)
        cell.font = F_IN if i < 4 else F_FX
        cell.border = BORDER
        cell.alignment = WRAP if i < 4 else CENTER
        cell.fill = FILL_LH if a.startswith("luohan") else FILL_HX
lk.freeze_panes = "C5"

# ---------------------------------------------------------------- Strings
st = wb.create_sheet("Strings", 1)
st["A1"] = "Whole strings: totals for a run of hits, chained at the first chance"
st["A1"].font = F_TITLE
st["A2"] = ("Type Keys from the Hits tab into Hit 1, Hit 2... left to right, no gaps (each cell has a drop-down). "
            "The rows at the bottom are empty for your own builds. 'Hit lands' times assume every press comes at the first chance.")
st["A2"].font = Font(name=FONT, size=10, italic=True)
MAXH = 9
SH = ["String", "Unlocked by"] + [f"Hit {i + 1}" for i in range(MAXH)] + [
    "Hits", "Damage", "Stun", "Stamina", "Qi", "Last hit lands (frames from press)", "Last hit lands (s)",
    "Press to free (s)", "% of a common enemy's stun gauge"]
SW = [30, 16] + [15] * MAXH + [6, 8, 7, 8, 6, 11, 9, 9, 11]
for i, h in enumerate(SH):
    cell = st.cell(row=4, column=i + 1, value=h)
    cell.font, cell.fill, cell.alignment, cell.border = F_HEAD, FILL_HEAD, CENTER, BORDER
    st.column_dimensions[get_column_letter(i + 1)].width = SW[i]
st.row_dimensions[4].height = 45
KEYS = f"Hits!${L['key']}${FIRST}:${L['key']}${LAST}"


def hcol(cid):
    return f"Hits!${L[cid]}${FIRST}:${L[cid]}${LAST}"


first_h, last_h = get_column_letter(3), get_column_letter(2 + MAXH)
dv2 = DataValidation(type="list", formula1=f"={KEYS}", allow_blank=True)
st.add_data_validation(dv2)
n_rows = len(STRINGS) + 6
for n in range(n_rows):
    r = 5 + n
    hit_rng = f"${first_h}{r}:${last_h}{r}"
    if n < len(STRINGS):
        name, unlock, keys = STRINGS[n]
    else:
        name, unlock, keys = None, None, []
    st.cell(row=r, column=1, value=name)
    st.cell(row=r, column=2, value=unlock)
    for i in range(MAXH):
        st.cell(row=r, column=3 + i, value=keys[i] if i < len(keys) else None)
    cnt = f"COUNTA({hit_rng})"
    s = lambda cid: f"SUMPRODUCT(SUMIF({KEYS},{hit_rng},{hcol(cid)}))"
    first_key = f"${first_h}{r}"
    last_key = f"INDEX({hit_rng},{cnt})"
    at = lambda cid, k: f"INDEX({hcol(cid)},MATCH({k},{KEYS},0))"
    tot = 3 + MAXH
    lands = (f'{at("lands", first_key)}-{at("startup", first_key)}+{s("startup")}+{s("active")}+{s("cat2")}'
             f'-{at("active", last_key)}-{at("cat2", last_key)}')
    fx = [
        f"=IF({cnt}=0,\"\",{cnt})",
        f'=IF({cnt}=0,"",{s("dmg")})',
        f'=IF({cnt}=0,"",{s("stun")})',
        f'=IF({cnt}=0,"",{s("stam_all")})',
        f'=IF({cnt}=0,"",{s("qi")})',
        f'=IF({cnt}=0,"",{lands})',
        f'=IF({cnt}=0,"",{get_column_letter(tot + 5)}{r}/{FPS})',
        f'=IF({cnt}=0,"",({get_column_letter(tot + 5)}{r}+{at("active", last_key)}+{at("recovery", last_key)})/{FPS})',
        f'=IF({cnt}=0,"",{get_column_letter(tot + 2)}{r}/{SC["Common enemy" + chr(39) + "s stun gauge"]})',
    ]
    for i, val in enumerate(fx):
        st.cell(row=r, column=tot + i, value=val)
    for col in range(1, len(SH) + 1):
        cell = st.cell(row=r, column=col)
        cell.border = BORDER
        cell.font = F_IN if col <= 2 + MAXH else F_FX
        cell.alignment = WRAP if col <= 2 + MAXH else CENTER
        if name and col <= 2 + MAXH:
            cell.fill = FILL_LH if name.startswith(LH) else FILL_HX
    st.cell(row=r, column=tot + 6).number_format = "0.00"
    st.cell(row=r, column=tot + 7).number_format = "0.00"
    st.cell(row=r, column=tot + 8).number_format = "0%"
    dv2.add(f"{first_h}{r}:{last_h}{r}")
st.freeze_panes = "C5"
note_r = 5 + n_rows + 1
st.cell(row=note_r, column=1, value=(
    "Stamina counts a charged hit's tap too. Damage and stun are what lands if every hit connects (no poise, block or escape): "
    "the enemies quick-step out of long combos after a set number of hits (brains.csv escape_hits).")).font = Font(name=FONT, size=9, italic=True)

# ---------------------------------------------------------------- Attack types
at_ = wb.create_sheet("Attack types", 3)
at_["A1"] = "Attack types: how many hits of each (level copies counted once)"
at_["A1"].font = F_TITLE
at_["A2"] = ("For future 窍门 such as 'punch-type attacks gain hyper armor'. Change a hit's type in the yellow column on the Hits "
             "tab and these counts follow. Filter the Hits tab's Attack type column to list them.")
at_["A2"].font = Font(name=FONT, size=10, italic=True)
for i, h in enumerate(["Attack type", "罗汉拳", "虎形拳", "Both", "What counts"]):
    cell = at_.cell(row=4, column=i + 1, value=h)
    cell.font, cell.fill, cell.alignment, cell.border = F_HEAD, FILL_HEAD, CENTER, BORDER
TYPES = [
    ("Punch 拳", "A closed fist: straight, hooking or rising punches."),
    ("Palm 掌", "An open hand: pushing, standing or swinging palms, and palm-edge chops (劈掌)."),
    ("Claw 爪", "Tiger claws: clawing, raking and sweeping hands."),
    ("Kick 腿", "A foot or leg strike."),
    ("Elbow 肘", "An elbow strike."),
    ("Knee 膝", "A knee strike (none yet)."),
    ("Chop 劈", "Spare, if you want chops apart from palms (none yet)."),
]
for n, (tname, what) in enumerate(TYPES):
    r = 5 + n
    at_.cell(row=r, column=1, value=tname).font = F_TXT
    at_.cell(row=r, column=2, value=f'=COUNTIFS({hcol("move")},"{LH}",{hcol("atype")},$A{r},{hcol("kind")},"Hit")').font = F_FX
    at_.cell(row=r, column=3, value=f'=COUNTIFS({hcol("move")},"{HX}",{hcol("atype")},$A{r},{hcol("kind")},"Hit")').font = F_FX
    at_.cell(row=r, column=4, value=f"=B{r}+C{r}").font = F_FX
    at_.cell(row=r, column=5, value=what).font = F_TXT
    for col in range(1, 6):
        at_.cell(row=r, column=col).border = BORDER
        at_.cell(row=r, column=col).alignment = CENTER if 2 <= col <= 4 else WRAP
tr = 5 + len(TYPES)
at_.cell(row=tr, column=1, value="All hits").font = F_BOLD
for col, letter in ((2, "B"), (3, "C"), (4, "D")):
    cell = at_.cell(row=tr, column=col, value=f"=SUM({letter}5:{letter}{tr - 1})")
    cell.font, cell.border, cell.alignment = F_BOLD, BORDER, CENTER
at_.column_dimensions["A"].width = 14
at_.column_dimensions["B"].width = 9
at_.column_dimensions["C"].width = 9
at_.column_dimensions["D"].width = 9
at_.column_dimensions["E"].width = 70

# ---------------------------------------------------------------- Levels
lv = wb.create_sheet("Levels", 4)
lv["A1"] = "Skill levels (game/data/upgrades.csv): one option per level, A or B, taken in order"
lv["A1"].font = F_TITLE
for i, h in enumerate(["Move", "Level", "Option", "In-game text", "What it does", "Effects (as on the sheet)"]):
    cell = lv.cell(row=3, column=i + 1, value=h)
    cell.font, cell.fill, cell.alignment, cell.border = F_HEAD, FILL_HEAD, CENTER, BORDER
for n, row in enumerate(levels):
    r = 4 + n
    move = LH if row[0].startswith("luohan") else HX
    vals = [move, int(row[1]), row[2], row[3], LEVEL_PLAIN.get((row[0], row[1], row[2]), ""), row[4]]
    for i, val in enumerate(vals):
        cell = lv.cell(row=r, column=i + 1, value=val)
        cell.font = F_IN if i in (1, 2, 5) else F_TXT
        cell.border = BORDER
        cell.alignment = WRAP
        cell.fill = FILL_LH if move == LH else FILL_HX
for i, w in enumerate([8, 6, 7, 48, 52, 60]):
    lv.column_dimensions[get_column_letter(i + 1)].width = w
lv.freeze_panes = "A4"

# ---------------------------------------------------------------- Read me
rm = wb.create_sheet("Read me", 0)
rm["A1"] = "Move stats: 罗汉拳 and 虎形拳"
rm["A1"].font = F_TITLE
lines = [
    ("What this is", "Every hit of 罗汉拳 and 虎形拳, without levels and with each level option, to keep track of the numbers "
                     "while polishing and to spot a hit that is too strong. Built 2026-12-17 from the game's sheets: "
                     "game/data/techniques.csv (hits), upgrades.csv (levels), rules.csv and run.csv (rules). The game reads those "
                     "sheets, not this file: a number changed here doesn't change the game."),
    ("Tabs", "Hits: one row per hit, every stat (hover a column header for what it means). "
             "Strings: totals for whole strings; type your own builds in the empty rows. "
             "Links: whether each chained hit combos. Attack types: counts per type. Levels: every level option. "
             "Rules: the game rules the formulas use."),
    ("Colours", "Blue text = a number copied from the game's sheets (an input). Black text = a formula (don't type over it). "
                "Yellow = the attack type, your call. Rows are tinted by move: warm = 罗汉拳, green = 虎形拳."),
    ("Rows", "A '+L2A' or '+L2B' key is the same hit as it plays with Lv2 A or Lv2 B taken (罗汉拳 2, 3 and s2; 虎形拳 1). "
             "Hits a level adds (charged, stick and extra hits) have rows of their own."),
    ("Frames", "60 frames = 1 second. Frame advantage on hit = (stagger or hitstun) - active - recovery, measured in the game "
               "(a hit landing on its first active frame, nothing chained): plus means you act first."),
    ("Not in here", "Animations, hit reactions and sounds. Qi cost (none of these hits costs Qi). Hyper armor (none has it yet)."),
    ("To check (Chan)", "1) 罗汉拳 1: the pose strikes with the LEFT fist but techniques.csv side says r. "
                        "2) Three 罗汉拳 names don't match their poses: 2 连拳 is an open-hand swing, 3 挑掌 is a front kick, "
                        "4 收势重拳 is a pushing palm. The attack types here follow the poses. "
                        "3) The side chop (s1) is filed as Palm; there is a spare Chop type if you want it apart. "
                        "4) With Lv1 B and Lv4 both taken, the charged elbow (4c) has no 5th hit after it: the 5th hit links to the tap only."),
    ("Keeping it current", "Ask Claude to refresh this file after numbers change in the game's sheets, and say if you've "
                           "edited it (attack types, notes, your own string rows) so those edits are carried over."),
]
for n, (h, t) in enumerate(lines):
    r = 3 + n
    a = rm.cell(row=r, column=1, value=h)
    a.font, a.alignment = F_BOLD, WRAP
    b = rm.cell(row=r, column=2, value=t)
    b.font, b.alignment = F_TXT, WRAP
rm.column_dimensions["A"].width = 18
rm.column_dimensions["B"].width = 120

wb.active = 0
wb.save(OUT)
print("saved", OUT, "hits", len(HITS), "links", len(LINKS), "strings", len(STRINGS))
