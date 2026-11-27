---
name: pose-from-reference
description: Shaolin 36's workflow for posing a move from Chan's reference screenshots, drawings or footage - reading the reference, writing poses.csv keys timed to the frame data, solving joint angles with the FK script, checking keys and in-betweens, rendering pose shots and strips, and building reference-versus-game comparison sheets. Use when posing a new move, matching a move to new reference pictures, fixing a pose that looks wrong, or polishing a finished move without changing its timing.
---

<!-- Written for Shaolin 36 on 27 Nov 2026 from the 罗汉拳, 虎形拳 and 铁砂掌 sessions with Chan. -->

# Pose from reference

The fighters are stick-figure mannequins, posed by key poses in `game/data/poses.csv` and timed to each move's frame data. Chan gathers reference pictures of a real Shaolin form and asks for the move to look like them.

This skill covers the loop: reference → keys → numbers checked with forward kinematics (FK) → pictures → a side-by-side sheet → tests → Chan plays it.

Use it with:
- `game-animation-principles`, for anticipation, timing and exaggeration;
- `shaolin-enemy-design`, if the move is an enemy's, because its tell must read.

## Chan's rules for moves

- **The rhythm is kung fu:** a slow, readable wind-up, then an instant strike that snaps out on the first active frame.
- **No frozen frames,** except on a hit confirm or where Chan asks for a pause. For example, 铁砂掌 pauses for 7 frames at the top, and holds its finish for 14 recovery frames.
- **Pose work never changes the frame data.** The startup, active, recovery, advance and lunge columns in `game/data/techniques.csv` stay as they are, unless Chan asks. Poses are look only.
- **Match the reference, and say where you didn't.**
  - When a reference pose can't be reached (joint limits, feet that must stay on the floor), get as close as you can and tell Chan.
  - When Chan's words and the picture disagree, Chan's words win.
- **Combos stay true.** Lengthening a wind-up must not open an escape from a combo. Ask before changing anything that affects it.
- **Show before and after.** Give Chan a comparison sheet, and let Chan play it before anything is committed. Commit only when asked.

## Where things are

| What | Where |
|---|---|
| Reference pictures | Chan's folder per move, e.g. `D:\Shaolin 36 pose reference\<move>\`. File names say the part ("1 1st hit windup", "2 1st hit hit", "3 1st hit pause"); drawings too. |
| Key poses and their rules | `game/data/poses.csv`. Read the header comments first: joints, angle signs, key names, timing. |
| Frame data | `game/data/techniques.csv` (60 frames a second) |
| Timing of keys | `src/Shaolin36.Core/Poses/MoveTimeline.cs`, `Pose.Blend` / `Pose.Ease` |
| The figure's geometry | `game/scripts/Mannequin.cs`. `scripts/pose_fk.py` copies it, so if one changes, change the other. |
| Pictures | `scripts\pose-shots.bat`, which writes to the git-ignored `pose-shots/` folder |
| Rhythm tests | `tests/Shaolin36.Core.Tests/PoseTimelineTests.cs` (`PlayString`), `PoseTests.cs` (which keys lift a foot) |

## The pose system in brief (the things that bite)

- **Every key lists every joint.** Joints left out are 0: standing straight, arms down.
- **Angles:**
  - pitch swings forward (limbs) or bends forward (hips, chest, head);
  - for hips, chest and head, yaw + turns the right shoulder forward;
  - roll is out to the side, with the same sign on both sides, so you mirror a pose by swapping `_l` and `_r`.
- **Hips yaw turns the legs too,** so where the feet point changes with it.
  - To face the opponent, hips + chest + head yaw should add up to about 0.
  - If the hips yaw changes a lot between the wind-up and the strike, the feet swivel at the snap.
- **The feet are levelled for you.**
  - The game lifts the body so the lower foot touches the floor.
  - It then changes the *higher* leg's knee until that foot is level too.
  - So a knee you write isn't always the knee you get. `pose_fk.py check` reports when the levelling changed a knee by more than 20 degrees.
  - To make a stance render as written, choose leg pitches that put both feet at the same height.
- **A leg swung 75-85 degrees half-lifts its foot,** and from 85 up it's a kick or knee raise.
  - Keep standing legs at 74 or less.
  - Add keys that lift a foot to the `lifted` list in `PoseTests.Every_stance_in_the_game_stands_on_both_feet...`.
- **Timing:**
  - A plain `.windup` is reached halfway through the startup and *held* (a freeze). Add `.windup@100` and the body keeps moving to a peak on the last startup frame, so the strike snaps out of the motion.
  - The body keeps its speed through keys and eases only where it stops.
  - A key that repeats the one before it is a hold.
  - `.strike` snaps on the first active frame. `.strike@100` carries on through the active frames.
  - `.recovery@p` keys are passed on the way back to the stance.
- **Rolls and flips** use the `body` joint (±360) and turn the short way, so give a key at least every 180 degrees.

## Workflow

1. **Read the reference.**
   - Line up Chan's pictures with the move's parts: wind-up, hit, recovery, chained hits.
   - Note what each joint does. Name the stance (马步 horse, 弓步 bow, 虚步, 仆步...), where each hand is relative to the head, chest and hip, and which side faces the opponent.
   - Decide the keys and their percentages from the pictures' order and Chan's words, for example "1-8 is the wind-up, 13-16 the recovery".
2. **Write rough keys.**
   - Copy the nearest existing move's rows as a start.
   - Put a comment block above them that says what the move is, in Chan's words and the reference's.
3. **Get the numbers right with FK** (no Godot needed). Run it with `python -B` so no bytecode is left behind.
   ```
   python -B .claude/skills/pose-from-reference/scripts/pose_fk.py marks game/data/poses.csv <pose> ...   # where hands, elbows, knees, feet, head end up (cm)
   python -B .claude/skills/pose-from-reference/scripts/pose_fk.py check game/data/poses.csv [pose ...]   # levelling changed a knee, 75-85 band, hand below floor, front knee past toes
   python -B .claude/skills/pose-from-reference/scripts/pose_fk.py arm game/data/poses.csv <pose> r hand=fwd,up,side [elbow=fwd,up,side] [max_elbow=20]
   python -B .claude/skills/pose-from-reference/scripts/pose_fk.py between game/data/poses.csv stance <key> <key> ... stance   # blends: feet crossing, knees knocking, hands through the chest
   ```
   - In the output, fwd points toward the opponent, up is above the floor, and side is + to the fighter's right.
   - Scripts can `import pose_fk` (`load`, `marks`, `best_arm`, `blend`, `knee_past_toes`) to search for angles.
   - Levelling is slow (`marks` tries every knee bend). For a big leg search, filter candidates by raw foot height first, then call `marks` only on the survivors.
4. **Render pictures.**
   - `scripts\pose-shots.bat <pose> ...` renders keys three ways: 0 = as the opponent sees it, 1 = from its right (facing right), 2 = from its left (facing left).
   - `scripts\pose-shots.bat <technique>` renders a strip of the whole string, frame by frame, from the right. `<technique>:1` stops after hit 1. `<technique>/front` or `/left` films from that view.
   - Without the .bat: `"$GODOT" --path game -- --pose-shots "<absolute folder>" <names...>`, after `dotnet build game/Shaolin36.csproj`.
   - Keep a `_before` set when you polish an existing move.
5. **Compare.** `python -B .claude/skills/pose-from-reference/scripts/compare_sheet.py sheet.json` puts the references on the left and the game on the right; the spec format is in the script's docstring.
   - Pick the view that matches the reference camera. The references often face left, which is view 2.
   - Save the sheet as `pose-shots/_<move>_vs_reference.png`, or `_<move>_before_after.png`.
   - Open the PNG and judge it yourself before showing Chan.
6. **Check the strip,** from the side and from the front:
   - wind-ups move on every frame;
   - the strike snaps;
   - the feet don't slide or swivel unless the move steps;
   - nothing passes through the body;
   - the tell reads at a glance from the opponent's view.
7. **Pin it with a test.** Add a `PoseTimelineTests` fact that plays the string (`PlayString`) and asserts the rhythm Chan approved: no frozen wind-up frames, where holds and pauses fall, peaks on the last startup frame, and the stance the strike snaps out of. Then run `scripts/test.sh`.
8. **Clean up after Godot.** Delete:
   - data `*.csv.import` files, except `techniques.csv.import`;
   - script `*.uid` files, except `Main.cs.uid`;
   - stray files named after CSV comment lines in `game/data`.

   Never commit `game/project.godot`, `docs/action list.docx`, `game/data/techniques.csv.import` or `game/scripts/Main.cs.uid`.
9. **Hand over.**
   - Tell Chan what changed and why, with the sheet's path.
   - Ask them to play it (`scripts\play.bat`).
   - Update `docs/playtest.md` if it describes the move.

## Polishing a finished move without touching its timing

These levers change only poses:
- **Moving holds.** Replace a frozen `.windup` hold with the same tell at @50 and a deeper version at @100: the knee rises a little more, the stance sinks, the fist cocks further. 罗汉拳 does this on every hit.
- **Sink into the strike's stance during the wind-up.** The strike then snaps with the arms and shoulders, and the feet stay planted (罗汉拳 hits 2 and 4). This matches footage where the form steps and sinks first, then strikes.
- **Make stances render as written.**
  - Bow stance (弓步): the front shin is upright, its knee over the foot and not past the toes, and the back leg is straight.
  - Horse stance (马步): the knees are pushed out over the feet.
  - When the back knee should stay bent, pick leg pitches that keep the feet level (虎形拳 hit 3).
- **Match the reference's depth and length.** Hip height and stride are easy to read off `marks` and compare with the picture.
- **Torso and head.** Keep the torso as upright as the reference, and the head facing the opponent.
- **Leave alone what Chan specifically asked for.** Examples: 虎形拳's tiger hold, which a test pins, and 铁砂掌's pause and held finish. Suggest changes to those; don't make them.
