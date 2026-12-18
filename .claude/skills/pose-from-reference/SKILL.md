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
- `shaolin-enemy-design`, if the move is an enemy's, because its tell must read;
- `shaolin-wushu-movement`, for the Shaolin basics: stances, hand forms, where the force lands, and the small movements that make a pose read as Shaolin. It is a guideline: Chan's design wins over the real form;
- `shaolin-3d-pipeline`, once the rigged model exists. The model is driven from these same keys, so a pose fixed here is fixed on the model too.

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
| Hand forms | `game/data/hands.csv` (finger shapes); each key's `hand_r` / `hand_l` rows in poses.csv; `scripts\hand-studio.bat [key]` to shape and save them on the 3D model; `scripts\hand-sheets.bat` to see a move's hands at once |
| Rhythm tests | `tests/Shaolin36.Core.Tests/PoseTimelineTests.cs` (`PlayString`; `PlayGrab` for both fighters of a grab), `PoseTests.cs` (which keys lift a foot) |

## The pose system in brief (the things that bite)

- **Every key lists every joint.** Joints left out are 0: standing straight, arms down.
- **Angles:**
  - pitch swings forward (limbs) or bends forward (hips, chest, head);
  - for hips, chest and head, yaw + turns the right shoulder forward;
  - roll is out to the side, with the same sign on both sides, so you mirror a pose by swapping `_l` and `_r`.
- **Hands (the 3D model only):** each key has a `hand_r` and a `hand_l` row; the `hand` column names a form from hands.csv and the angles bend the wrist (pitch toward the palm, minus bends it back for 立掌; yaw 0 palm in, 90 palm down / 平拳, -90 palm up; roll toward the little finger). A hand a key leaves out is relaxed, and forms blend between keys like angles do.
  - Chan wants every visible moment's hand detailed: stance, wind-up keys, strike, recovery. 点穴 moves use `sword` (剑指).
  - The wrist angles depend on where the forearm points, so judge them on the model (`scripts\hand-sheets.bat <move>`), not in your head.
  - Chan shapes hands in the **hand studio** (`scripts\hand-studio.bat [key]`): the model frozen in any key, five modes (拳 fist: grip, thumb; 掌 palm: spread, bend, thumb; 剑指: the two fingers' bend and parting, the other fingers' grip, the thumb; 爪 claw: 龙爪 / 虎爪, knuckles, joints, spread, thumb; 自由 free: every joint), the wrist on every mode, the arm (where the hand is: forward, up, out in cm from the shoulder, and the elbow's swing round the shoulder-to-hand line, 0 low, + out, 180 top; or the arm and elbow angles themselves; Ctrl+drag moves the hand, Alt+drag swings the elbow), and the numbers on screen. Copy (Ctrl+C) and Paste (Ctrl+V: the whole hand, its shape, wrist, arm and elbow; Ctrl+Shift+V or "Shape only" keeps the key's own arm and elbow; changed 8 Dec 2026, Paste used to leave the arm behind) move a hand between keys and hands (right onto left comes out mirrored), in the mode and settings that made it. Save writes the key's hand row (and its arm and elbow rows when the arm changed), plus a form named `<key>_r` / `<key>_l` with a `# hand studio:` line above it when the shape isn't one of hands.csv's own forms. If Chan sends a screenshot or pasted numbers instead, copy them in as they are. Keys that copy another key's arms (`step` has the stance's) don't follow a change: say so and offer to copy it across.
  - **Legs and airborne keys (10 Dec 2026, Chan):** the studio also shapes the leg on the hand's side (leg swing, out to the side, twist, knee bend; Tab for the other side, F for the whole body), and Save writes that key's `leg_*` / `knee_*` rows (a leg alone leaves the hand row as it is). A key the game shows in the air (瞬身术's flight keys, 纵云梯's jump; its air moves at the jump's top) is frozen there as the game holds it at that frame (`PoseSheet.FrameOfKey` + a `MoveReplay` of the move), not stood on the floor, and the numbers box says how high. Chan may hand-tune 瞬身术's keys this way: read poses.csv's `qinggong.*` rows afresh before changing them, and keep what Chan set. Script settings: `set leg_pitch|leg_roll|leg_yaw|knee <value>`.
  - **Feet by place, and the body (15 Dec 2026, Chan: "better legs control, mainly the rotation angle of legs").** Above the leg angles, the studio places the foot like the hand: forward of the hip, below it, out to the side (cm from the hip joint in the hips' frame, which turns with the hips' yaw but not their bend), and the knee-and-toes turn (0 forward, + out, − in; the feet have no ankles, so the toes point where the knee does). `game/scripts/LegReach.cs` solves the angles, nearest the key's own spelling. Ctrl+Shift+drag moves the foot, Alt+Shift+drag turns the knee. A leg swung past 75 degrees gets a warning that the game will lift that foot. The body is a part of its own beside the two hands (身体 Body button, B; Chan, 15 Dec 2026: "a category of its own"): only the hips', chest's and head's turn, bend and tilt (one for the key; hips turn ±360), a drag on the figure turns the selected part (Shift: tilt), and Save, Undo, Copy and Paste work on the body alone, so one key's body pastes onto others (a copied body pastes as the body whichever part is shown). Script: `body` or `hand body`. **Five parts since 17 Dec 2026** (Chan: hands and legs saved apart): 右手 right hand, 左手 left hand, 右腿 right leg, 左腿 left leg, 身体 body, each with its own Save, Undo, Copy and Paste (a hand's paste no longer carries its leg; a leg pastes onto either leg, mirrored). Tab = the same part on the other side, T = hand or leg on this side, B = body; a Ctrl/Alt drag brings up the hand, a Ctrl+Shift/Alt+Shift drag the leg, and with a leg shown a plain drag moves the foot (Shift: turns the knee). Unsaved parts show an orange "●" on their button, before their key and move in the lists, and in a not-saved line under the part buttons; 全部保存 Save all (Ctrl+Shift+S) writes every unsaved part of every key in one go. Script: `leg r|l`, `hand r|l`, `saveall`, `unsaved` (prints the not-saved list). Script settings: `set foot_forward|foot_down|foot_out|knee_turn|hips_turn|hips_bend|hips_tilt|chest_turn|...|head_tilt <value>`; `legcheck` solves every key's legs back from their feet (1.5 cm worst when written). The same solve in Python (feet in the root frame, the knee turn searched to keep a planted leg under 75 degrees) was used to pose 罗汉拳 s1's spin chop.
  - Check the studio without a mouse: `"$GODOT" --path game -- --hand-studio <key> --do "hand l; mode fist; set grip 90; shot <file.png>; print; quit"` (commands: pose, hand, mode, set <setting> <value>, view hand|body, orbit <yaw> <pitch>, zoom <m>, shot, save, undo, copy, paste [arm], print, armcheck, quit; copy and paste use the system clipboard, so keep and put back Chan's; the arm settings are forward, up, out, elbow_swing, arm_pitch, arm_roll, arm_yaw, elbow). `armcheck` solves every key's arms back from their hands and reports the worst drift (0.9 cm when written). Back up the sheets before a scripted `save`.
  - **Arms written the long way.** Every arm turn has two spellings: pitch, yaw, roll and 180-pitch, yaw+180, roll+180 (78,179,180 is the arm 102,-1,0). Limbs blend angle by angle with no wrap (`Pose.Blend`), so a key in the long spelling next to plain keys swings the arm through a wrong place between them. The studio's arm sliders (twist ±180, out to the side to 180) can write one without any sign, and Paste (which carries the arm) takes it to the next key. After the user edits arms, look for rows whose yaw and roll are both near ±180 or ±130 and rewrite them the plain way (same pose, so the keys look the same); 罗汉拳 2's @90 and strike had this (8 Dec 2026).
  - **Legs written the long way (15 Dec 2026, Chan: "legs suddenly kick out").** The same goes for legs: 罗汉拳 s2's crossing leg was saved as 130,168,146 (the leg 50,-12,-34) next to keys written the short way, and blending into it swung the foot 33 cm up. A leg's lift is now read the short way round (`FootLift.Raise`, and `pose_fk.leg_raise`), so how it's written no longer changes whether the foot stands; the studio's foot controls and Save write legs the short way; and `PoseTests.No_leg_swings_the_long_way_round_between_two_keys_of_a_move` fails on any move whose neighbouring keys blend a leg the long way (the wind-up into the strike snaps, so it doesn't count). Arms aren't checked yet: 13 older moves blend an arm the long way somewhere (approved as they look).
  - **A foot up on its toes in a standing key:** the knee's roll keeps that foot so many cm off the floor while the other stands (`Pose.StepLift`, the walk's mechanism; the studio's "脚离地 Off the floor" row). Use it when a long-way leg had been holding a foot up by accident: 罗汉拳 s2's sit keeps the back foot 20 cm up (toes near the floor) with `knee_l,136,0,20`.
  - **A raised foot needs headroom (15 Dec 2026, 罗汉拳's 5th hits).** The levelling takes as the standing foot whichever foot is lowest *after* subtracting each foot's knee roll, and bends the *other* leg's knee to level it. If a raised foot sits exactly at its roll's height in its key, blends between keys often dip it a little lower. On those frames it counts as the standing foot, the real standing leg's knee is re-bent, and that foot flicks 5-20 cm (worst with a thigh near level, where a few degrees of knee swing the foot a long way). So pose a raised foot a few cm *higher* than its roll asks (about 1.5x + 4 cm): the levelling then lowers it to the roll's height, the look is the same, and every blend keeps it the high foot. No more headroom than the leg can straighten back down from, though: if it can't reach, the standing leg crouches to meet it, which moves that foot just the same. Check each key with `pose_fk.solve` (the standing knee as written; a foot just off the floor where it was aimed). A foot reaching out to land needs about 8-10 cm of roll to have room. A foot stepping off from flat needs a heel-peel key first (3 cm up) so its rise leads its roll. `pose_fk.py check` doesn't see this: it shows only in the blends, so measure the replay (below).
  - **Plan feet in floor terms when the body travels.** A move's `lunge` slides the body over its active frames only (a whole cm a tick, larger steps first) and `advance` over its startup. Nothing else moves the body during a wind-up. So a foot that stays down keeps its place through a wind-up and must go back by the body's travel through the strike (pose `strike` and `strike@100`, and `strike@50` for 3+ frames, at those places). A foot that changes place lifts. A run in a move with little travel (the triple palm: 25 cm a palm) has shorter steps than the reference; say so, and leave more travel to Chan (it's gameplay).
  - **Measure a chain's feet frame by frame:** play the string in a throwaway test (a `Duel` with a levelled `Loadout`, `PoseTracker.Next` each tick, the fighter's `Position` too), write each frame's pose as rows, and run `pose_fk.marks` per frame. A foot down on two frames in a row should move under 2-3 cm on the floor (its fwd plus the body's travel). Don't film those frames by adding them to poses.csv: DataCheck rejects pose names that aren't move keys, and Godot opens with "data check failed: N problems" (Chan saw it). Strips (`<move>/left`) start from the stance, not from the hit before.
  - **Pace a turn across its keys.** The timeline is straight between keys, so a key placed where only a little of the turn is left makes the spin race then crawl (s2's wind-up: 42 then 12 degrees a frame). Move the key's percent so each stretch turns about the same per frame (s2's stand-up key went from @50 to @75: 28 a frame). Measure per frame with the game's own replay (`MoveReplay.Record`, then `pose_fk.marks` on each frame) rather than by eye.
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
- **Rolls, flips and spins** use the `body` joint (±360) and turn the short way, so give a key at least every 180 degrees.
  - Body pitch flips the figure (minus = back), roll cartwheels it, and yaw spins it round the upright like a propeller.
  - The hips' yaw also goes to ±360 the short way. With the body laid flat it corkscrews the figure round its own head-to-feet line (瞬身术 does both at once).
  - To spin on past 360, carry on from the equal angle: 240, 360, then -240 (= 120 more).
- **A 轻功 dash (瞬身术, a 旋子 since 10 Dec 2026) is posed for a leap straight back**, spinning anticlockwise seen from above (body yaw climbing); `DashWay` in the core turns it for any other way:
  - the wind-up keys turn toward the way a share at a time (by their percent), the flight keys all the way round, and any way with a rightward part is mirrored (spinning clockwise). Forward is the same leap turned round (no dive any more).
  - The recovery keys are the spin on the floor: they carry on the leap's way round from the landing to facing the opponent, as near as they can to the turn as posed (within half a turn of it), spread by each key's share of the posed turn. So the last turning key must face the opponent (body yaw a whole turn), and no two keys may be 180 degrees apart.
  - Body yaw alone makes `IsTurnedOver` true, so in tests check "laid flat" by the body's pitch.
  - `pose-shots.bat qinggong_dash` with no way leaps *forward* (straight at the opponent). Film the keys as posed with `qinggong_dash+back`, and `/front` matches Chan's reference camera (filmed from where the opponent stands).
  - While the dash flies (its active frames: the leap), the figure turns round its hips at standing height instead of resting on the floor, and floats `dash_float_height` (rules.csv, look only) in an arc over the flight.
- **擒拿 grabs pose both fighters.** After the catch the move's keys stop and these take over (each stretch starts from where the last one left off; a key with no `@` snaps in on the stretch's first frame):
  - `<id>.hold@p`: the grabber through the hold (`hold` frames in techniques.csv). A multi-grab (龙爪手) restarts the hold at each tap: `.hitN` snaps in on strike N's tap, `.hitN@p` plays on through that window, and the last strike's keys play over the recovery into the stance.
  - `<id>.throw` / `.throw@p`: a single grab's throw, over the recovery into the stance (小擒拿手's is the kick).
  - `<id>.held@p`, `.heldN` / `.heldN@p`: the fighter being held, timed to the grabber's hold (no keys: the base `grabbed` pose). Nothing after the last strike: that one knocks down.
  - The held fighter stands at the move's `hold_distance`, so hands only meet there. Pose the two together with `pose_fk`: put the opponent `D` cm in front facing back, so a point in its frame is `(D - fwd, up, -side)` in the grabber's. Check hand to grip, and heads, elbows and knees well apart (heads at least 25 cm).
  - `hold_drag` (techniques.csv) slides the grabber back that many cm once the lock is set (`drag_from` frames into the hold), front-loaded a whole cm a tick, so the distance changes under the hold keys: pose each `.hold@p` / `.held@p` pair at the distance the strip's label gives for that frame (小擒拿手: 110 until the lock, 140 at the end).
  - A kick straight out of a hold (小擒拿手, no chamber) lands on the throw's first frame: pose the held fighter's last key so its head sits where the kick's heel already is, rather than reaching a low head with the kick (the heel falls short or the toes go through the head).
  - Knockdowns fall from the pose they were hit in through the base `fall` pose (at `PoseSheet.FallKeyPercent`, 30%) to `down` (face up). A grab break-out steps back through `step`.
  - A kneel needs its front thigh at 85+ (a "lifted" leg) so the levelling doesn't straighten the knee that's down; add such keys to the `lifted` list.
  - `pose_fk.py` doesn't model flight: its `marks` rest a turned-over figure on the floor. Judge flying poses by the strip.
  - To finish a flip feet first, keep turning the same way past -180 to about -330 on the last frame in the air (the recovery's 0 is the short way on); turning back up to 0 lands the feet on the wrong side.
  - The body's yaw turns about the floor's upright, outside its pitch: a yaw spin with the body flat on its back is a propeller, and the same spin while it flips toward head down becomes a twist round its own length. To keep such a spin small, tuck the knees to the belly (legs about 125-130, knees 140-145, clear of arms hugging the chest).
- **A move posed one way round and played mirrored the other (罗汉拳 Lv3 B, 15 Dec 2026).** The side attack is posed circling to the LEFT (the right leg cuts across, the hips coil anticlockwise to show the back, a right back-hand chop unwinding clockwise, s2's wind-up spinning on round). Circling right, `Fighter.PosesMirrored` plays its keys mirrored (`Pose.Mirrored`: arms and legs swap, the hips', chest's, head's and body's yaw and roll flip), and so do the upgrade-only hits it chains into (s2); 罗汉拳 3 and 4 play as posed. The struck side swaps too (Duel.SideOf). A pose-shot strip with no stick circles left (as posed); `luohan_quan_s1+right` films the mirror. For a spin on the floor use the hips' yaw (±360, short way, feet planted), not the body's (that counts as turned over and stops the feet standing), keys under 180 degrees apart.
- **A 防身 parry (少林柔掌) has look-only keys after its window** (`PoseTracker`, driven by `Fighter.Parries`/`LastParry`, which `Duel` sets when a strike meets the window):
  - `<id>.guard`: the pose its strike keys end in, held after a plain block; `<id>.guard_swapped`: the same with the hands mirrored. Each block swaps between them; a re-press keeps the hands as they are. Held `parry_guard_hold` frames (rules.csv), cut by a walk, step or move, then eased into the stance over the move's recovery.
  - `<id>.parry` (snapped in on a perfect parry, from any frame of the window) and `.parry@p`, timed over the attacker's stagger (`parry_perfect_stagger`) and held at the last key; any move cuts it.
  - The legs and body of `.guard`, `.guard_swapped` and the last strike key must match, or the feet slide on each block.
  - A 硬气功-style held guard (`guard` column) needs nothing new: `.windup` = `.strike` snaps in on its 1-frame startup and holds while the button is held.
- **A move with no snap at all** (佛心法, Chan: "flowing like water"): sample the path as several keys (`windup@35/@70/@100`, then `strike`, `strike@15/@28/@40`), make `.strike` a step *past* `windup@100` (an identical one stops the body there), and repeat the last strike key as `recovery@5` so it eases out of the still pose. A still body with only the head moving: keep every other joint identical between the keys. `PoseTimelineTests` checks no frame jumps more than 8 degrees.
- **A snap on the first recovery frame** (易筋经's 图1 as the buff lands): `recovery@5` lands on recovery frame 0 for a 20-frame recovery (`(r × p + 99) / 100 - 1`), so the pose jumps there in one frame; repeat it (`recovery@50`) to hold it before the stance.
- **One pose held in the air** (纵云梯, Chan's wuxia style): give the same key on the first frame off the floor and the last one in the air (`windup@25` and `strike@96` for its 4 + 26 frames), then the landing on the frame its feet touch (`strike@100`). A shorter jump (the button let go early) skips on to that landing frame when it touches down, so the landing key always plays. PoseShots holds the button for a jump strip (the full jump), and holds its stick all the way.
- **The feet have no ankles:** they turn with the shins, so a deep crouch with the shins tipped back pushes the toes into the floor. Bend the hips forward more and the knees less (`marks` shows `toe` below 0).
- **Walking and quick steps** (Chan's 起式 references and notes, Nov 2026) pose the legs only, on the 起式 stance:
  - Walking in a fight steps, follows and pauses (Chan: so the distance matches the legs). The duel moves the body `walk_step_distance` (57 cm; Chan: 30% further than the first 44) over a step and its follow (`walk_step_frames` 15 each), slow, fast, slow (smoothstep), then stands it still `walk_step_pause` (9) frames (`Fighter.StepWalk`, `WalkStepPermille`). Roaming, or with `walk_step_distance` 0 (most tests), it walks steadily at `walk_speed`.
  - `walk.<way>@p` is p% through the step and follow, for 8 ways (forward, forwardright, right, backright, back, backleft, left, forwardleft); `@0` is the stance (the pause shows it). The foot on the side it walks to steps out over 0-50 (the left forward or left, the right back or right and on the right-hand diagonals), the other follows it in over 50-100. The tracker plays them at the fighter's `WalkStepPermille`, so the planted foot stays put (within about 2 cm), and blends neighbouring ways only where both step with the same foot.
  - The jog (`jog@p`, the whole body, p% round a stride of each foot: the left lands at 0, the right at 50) plays with no enemy about (`Fighter.AtEase`, set by `Duel.Roaming`), moved on by the distance covered (`jog_stride`, 182 cm at `walk_speed` 260: both 30% up from 140 and 200, so the leg rhythm stays the same); standing at ease shows the hand-written `rest` pose. Both ease in and out of the stance over `PoseTracker.RestEaseFrames`.
  - `step.<way>@p` is a quick step p% through its slide + recovery (forward, back, left, right), into the stance. The foot on the side it steps to lifts first and the body sinks; the other follows.
  - A knee's roll is its foot's lift in cm (0-80, `Pose.MaxStepLift`): the levelling keeps that foot that far up. `pose_fk.py` does the same.
  - Don't edit them by hand: `python -B .claude/skills/pose-from-reference/scripts/locomotion_keys.py game/data/poses.csv` solves the walk, quick-step and jog keys from foot paths (closed-form leg IK on the current stance) and prints how far the hips drop; add `--write` to replace the generated block. Rerun it whenever the stance's legs or `walk_step_distance` / `quick_step_*` / `jog_stride` change (the arms alone don't need it: the walk keys are legs only).
  - A longer step stretches the stance and drops the hips mid-step (57 cm: up to 11 cm; 44 cm dropped up to 7). Tune `WALK_LIFT`, `WALK_SINK`, `STEP_*` and the `JOG_*` look at the top of the script.

## Workflow

1. **Read the reference.**
   - Line up Chan's pictures with the move's parts: wind-up, hit, recovery, chained hits.
   - **Mark the joints on the pictures** for Chan to check (Chan's idea): `scripts/mark_refs.py grid <picture> <out.png>` draws a coordinate grid to read positions off, then `mark_refs.py draw marks.json` dots and joins head, neck, hips, shoulders, elbows, hands, knees and feet (right red, left blue, the opponent magenta/cyan; `"?"` for a guess) with optional motion arrows, and puts them on one sheet. The marked pictures also go on the comparison sheet.
   - **Work out whether the clip is mirrored** before reading left and right: follow one limb through several pictures (a raised arm, a stepping leg, a blurred foot). 龙爪手's front-on clip wasn't, so his right side is on the picture's left. **Check each group of pictures separately**: in 少林柔掌's folder the form frames weren't mirrored but the parry frames were (the scroll text and the timestamp read backwards). Tell Chan, and ask which side to use.
   - Note what each joint does. Name the stance (马步 horse, 弓步 bow, 虚步, 仆步...), where each hand is relative to the head, chest and hip, and which side faces the opponent.
   - Decide the keys and their percentages from the pictures' order and Chan's words, for example "1-8 is the wind-up, 13-16 the recovery".
2. **Write rough keys.**
   - Copy the nearest existing move's rows as a start, hand rows included (form and wrist for both hands).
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
   - A dash goes the way named after a plus: `qinggong_dash+left/front` (forward, back, left, right, forwardleft, backright...). In the air (a jump, a dash's float) the camera rises with the fighter and the label gives the height.
   - `walk+<way>` (`walk+left/front`) films two steps, follows and pauses that way, then letting go; `step+<way>` (forward, back, left, right) a quick step; `jog+forward` roaming: standing at ease, then one and a half jog cycles, then stopping. The camera follows the body over a floor marked every 10 cm, so a planted foot shows standing on its mark. Saved as `walk_left.front.strip.png`.
   - A grab's strip films the opponent too (orange), from further back, until it has fallen: the labels give the hold frame and how far apart they are. 龙爪手 taps 18 frames into each window. `<id>!break` (`qinna_shou!break`) has the opponent break out 10 frames into the hold.
   - A 防身 strip against an opponent's 罗汉拳: `yingqi_gong!block` holds the guard through hit 1; `timed_parry!block` blocks hits 1 and 2 in the window's plain part (re-pressed between); `timed_parry!perfect` parries hit 1. Labels give BLOCK n / PARRY and the frames since.
   - To put strip frames on a comparison sheet, crop the 220 px cells (10 to a row) into their own PNGs first.
   - `scripts\hand-sheets.bat <move> ...` films the 3D model at every key of those moves and makes one sheet per move in `pose-shots\hands`, each key labelled with both hands' form and wrist (pitch/yaw/roll). Check the hands there.
   - Without the .bat: `"$GODOT" --path game -- --pose-shots "<absolute folder>" <names...> [--model]`, after `dotnet build game/Shaolin36.csproj`.
   - Keep a `_before` set when you polish an existing move.
5. **Compare.** `python -B .claude/skills/pose-from-reference/scripts/compare_sheet.py sheet.json` puts the references on the left and the game on the right; the spec format is in the script's docstring.
   - For frames that need motion or both fighters (a grab), `scripts/strip_sheet.py sheet.json` takes the frames straight from a strip by their labels.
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
