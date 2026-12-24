# Visual update plan: bringing the game in line with the brand guideline

**Status: approved by Chan on 2026-12-19, with the decisions below.** Phases 0 to 2 are merged. **Phase 3 (wind-up rings) was
built, playtested and dropped on 2026-12-20: there are no rings in this game** (the first decision below). Each phase branch is
cut from `main` after the previous phase is merged.

## Decisions (Chan, 2026-12-19)

Where these differ from the sections below, these win.

**No wind-up signals: the enemy's movement is the cue (Chan, 2026-12-20, after playtesting the rings).** This replaces
`03-combat-ink.md`'s wind-up rings, and every ring in this plan.
- Chan's reasoning (typos fixed): "After the playtest, the ring is not necessary. Remove the entire concept of rings. We only use
  the character's actual animation, e.g. arm positions and arms winding up, or other visual cues to let the player know the
  attack is coming. No need to use rings to differentiate grab or energy type moves or hyper armor… I want to go for Devil May
  Cry style combat, where reading enemy movement is the cue, not any UI/UX signals like the ring."
- So nothing is drawn on the floor, on the body or on the HUD to announce an attack, its weight, a grab, pure energy or hyper
  armor: no rings, colours, glows, icons or words. Later phases must not bring one back in another form.
- What the art owes the animation in return: a wind-up must read by its outline. Arms, legs and head stand clear of the body and
  of what is behind them (the contour, black against white on each fighter, a quiet wall at head height). Every phase films the
  five kinds of wind-up at striking distance (the `windup_` scenes).
- Where two wind-ups look alike, the fix is the pose (`poses.csv`, the hand studio), which is Chan's and outside this visual
  update. This plan only reports what it finds.
- The brand folder still describes the rings (`03-combat-ink.md:5-20`, `README.md:30`, `01-world.md:36` and `:43`, the
  `WindUpCue` specimen). It is read-only here, so Chan changes it; until then this decision wins.
- Gone with the rings: the rings inside the hit marks (perfect parry, perfect clash, Qi strikes, grabs, the energy break;
  section 7, Q36). Q9, Q33, Q34 and Q35 no longer apply.

**Qi in icons (Chan, 2026-12-21), built with the HUD in phase 6.** A gameplay change Chan asked for, so phase 6 may touch the core
and the sheets for it (with tests and the data check), and only for it.
- One Qi icon is 10 of today's points. The sheets are written in icons too (铁砂掌 with Qi costs 3, a hit earns 0.2); inside,
  the core counts tenths of an icon, so it stays whole numbers. 狮吼功's 15 rounds up to 2, the dive kick's 5 to 1.
- Only full icons are spent. 山穷仙境 and 濒死逢生 ("all your Qi") take the full icons and leave the one still charging.
  Taking the opponent's Qi (the 铁砂掌 upgrade, 擒王气崩) may take part of an icon.
- Everyone's Qi stops at 10 icons. Once the player's max is 10, the Medicine and Elixirs doors stop offering Qi.
- On screen: one bead per icon, the charging one filling from the bottom (`02-interface.md:10`; Chan picked this over a fade-in);
  a bead that fills pops once and keeps its ink ring, with no glow. Every Qi text shows the bead ("3 ● short.", "+0.2 ●").

**Setup.** The gameplay work is committed on `claude/project-thread-r20run`, in groups, and pushed for one PR into `main`. The
罗汉拳 side-chop test is fixed. The 易筋经 test waits for Chan's answer. Chan opens every PR from the link I give; no `gh`.

**Direction**
- Q1: the brand replaces the earlier rulings, with one exception: **the hero's robe stays grey**, as one flat mid grey (no
  wash, gradient or shading). It is set by a single value in `Brand.cs` under "Look settings", so it can change as the story
  moves him toward black or white. No other fighter and nothing in the scene uses that grey. `frame_check.py` allows exactly
  that value on the hero.
- Q2: (a), one threshold per model on the existing paintings, judged in the screenshots; masks later for any model that looks
  wrong. The hero has three flat tones: paper, the robe grey, ink. Allow for later: an enemy may carry one small flat emblem in
  a token pigment on its outfit, with an ink line round it. None is added yet, but the shader and the colour check must permit
  one per model.
- Q3 (trial): easy enemies mostly black, medium enemies mostly white, the mini boss and boss a mix of black and white. The hero:
  paper skin, grey robe, black accents. Phase 4 adds a line-up shot of the hero beside each of the three types at fight
  distance.
- Q30: yes. The threshold applies to each painting's own tones, not to light. No shadow side on bodies.

**Combat signals**
- Q9: dropped with the rings (2026-12-20, above).
- Q10: today's coloured sparks and hit flashes stay as placeholders until the ink marks are built. The colour check reports
  them as a known placeholder, not a failure. (Phase 1 therefore keeps them.)
- Q11: the stick figures' state colours go behind a debug key, off by default. Q15: as suggested. Q27: yes to both.

**Line and arena**
- Q4, Q5: as suggested, judged in the phase 2 shots. The 0.84 head value stays in `Brand.cs`, one line to restore.
- Q6: (a). Phase 5 also tries drawing the far wall, and what hangs on it, in `ink-pale` beyond a set distance from the camera,
  shown with and without.
- Q7, Q8: as suggested.

**HUD**
- Q12, Q16, Q19: as suggested.
- Q13: strike through the seals for 封, 封内 and 禁擒. The other statuses show as plain `ink` words in `sys-label` under that
  fighter's gauges, until Chan designs them.
- Q14: the chain counter stays, as a plain number in `ink` at the right edge, with no colour.
- Q17: no labels beside the gauges.
- Q18: the seals go along the left edge, so the floor between the fighters stays clear.

**Menus and words**
- Q20: Boss is the super rare: four `gamboge` strokes. "New move" doors show no rarity strokes.
- Q21: I draft the full English list for approval, in the style of "LuoHan Fist" and "Iron Palm".
- Q22: ratings worked out from the data, shown to Chan as a table to adjust.
- Q23: the title shows only New Run and Quit, with the standing stance (no change to `poses.csv`). The reward confirm step is
  wanted.
- Q24: I draft them for approval. Q25, Q26: as suggested.

**The inverted page (2026-12-21).** Q37 and Q38 as suggested: Chan merged phase 7 with them (PR #46). Q37: F11, a fourth row on
the pause menu, and one line on the title's first launch. Q38: keep the KO's 20 inverted frames, and look at it in play.

**The opening theme (Chan, 2026-12-22).** "this is the game start music for the new game opening scene, player start game at the
start game menu will hear this music first, upon game start or resume, they change back to gameplay and resume the usual game
bgm loop". So the title screen comes forward from 8b into 8a: its content was settled by Q23 (New Run and Quit, the standing
stance). The theme (`game/audio/music/opening_theme.ogg`, `music_title` in `sounds.csv`) loops on the title; New Run starts the
fight loop from its start; Resume on the pause menu keeps the fight loop going. The game has no save, so the title has no
Continue (Q23).

**The hero's look goes back up in detail (Chan, 2026-12-21).** Phase 4's hero "went too far. Keep what improved and bring back the
detail that was lost." The target is the two figures in `reference/world-look-frames.png`, frames C and D. Where these differ from
`guides/01-world.md`, from Q1 or from Q3, these win:
- A fighter may carry flat grey: at most two grey tones plus paper and ink, each one value in `Brand.cs` under "Look settings".
  Flat means no gradient, no brush wash and no texture inside the shape. `frame_check.py` allows exactly those values on fighters.
- On the hero, grey is for the robe pieces, the shaved-head shape and a few small shade shapes on cloth. Skin stays paper, with
  its detail carried by line.
- The torn robe is separate pieces again, in its old painted strokes brought down to four flat tones: **Chan picked variant C**
  (2026-12-21) over one flat tone for each piece (A, B).
- Since 2026-12-24 his body's and face's lines are laid by hand as tapered strokes after Chan's drawings (`scripts/hero_strokes.py`); only
  his scars and nipples are still traced from the concept. His skull, trunk and limbs were rounded (`scripts/hero_round.py`). The robe
  stays as picked: a front for it was tried that day and dropped.
- The enemies got the same on 2026-12-24: each traced line laid down again as one tapered stroke, their faces, ears and the monk's
  muscles laid by hand after Chan's drawings (`scripts/enemy_strokes.py`), skulls and limbs rounded (`scripts/enemy_round.py`).
- Every enemy, later ones too, carries the same six 戒疤 on his crown, two columns of three (Chan, 2026-12-24; drawn by
  `ink_foe.gdshaderinc`). The hero never does: a lore reason. The monk wears the hero's pale grey as his shaved hair (Chan, same day),
  so that grey is no longer the hero's alone; the robe grey still is, but for the skillful enemy below.
- The skillful enemy (Chan, 2026-12-24; approved the same day): mostly white, his sash the hero's darker grey, both greys as shade where
  his drawings are hatched, black only down the deepest folds, on his beads and brows; his beard and moustache the darker grey; the hero's grey cap. He fights with the monk's
  numbers (brains.csv `skillful`) behind the rare doors, as the monk does, until Chan designs his own (`close_skillful_*`, `run_rare_skillful`).
- Kept from phase 4: the paper background, the brush-edged shadow pool, no light-driven shading, the overall cleanness.
- Hero first: the enemies stayed as they were until Chan approved the hero. How it is drawn: phase notes, below.

**Models (2026-12-20)**
- Q31: yes. The 3D models are the default from phase 1; F5 brings back the stick figures.
- Q32: keep the lighter racks (only their insides black).
- Q4, Q5, judged in phase 2's pictures: the head's line stays as wide as the body's, and the fold lines stay.

**Process.** Q28: yes. Q29: yes to both. Section 5: item 1 as Q9; items 2 to 4 accepted as proposed.

## Phase notes

**Phase 0 (2026-12-19).**
- `BrandTheme.cs` (the Godot theme and fonts) moves to phase 6, where it is first used. The font files aren't in yet.
- The shot tool renders each frame six ways: the picture, without the HUD, the world alone, the mask, without signals, and
  without placeholders. The fighter and floor checks read the world alone, so HUD text over the floor isn't counted as grey
  on the floor. A separate check covers grey in the interface.
- Two runs give identical pictures, except a few hundred pixels of billboard text and sparks in `fight_hit` and `run_roam`.
- Found while building the shots: **the game opens with the stick figures; the 3D models only show on F5.** The shots film
  the 3D models. **Q31 (for phase 1): should the 3D models become the default, with F5 bringing back the stick figures?**
  Suggested: yes, since the brand look is drawn on the models. (Answered: yes.)

**Phase 1 (2026-12-20).**
- **The racks are no longer solid black.** The plan left them black until phase 5 and expected the black share to fail. With
  the room's one threshold at 0.15 instead of 0.5 (`Brand.RoomInkBelow`), only the racks' insides, the doorways and the iron
  are ink: a fight frame is about 15% black instead of 23%, so it passes, and the mostly black novice stands out from the
  racks. `docs/visual-update/phase-1/compare_racks_black.png` shows 0.5. **Q32: keep the light racks, or go back to black?** (Answered: keep them.)
- The enemies' thresholds follow the Q3 trial: easy 0.7 (mostly black), medium 0.5 (mostly white, a black sash), boss 0.6
  (half and half). Phase 4 judges them side by side.
- The hero's robe grey covers his skirt, sash tails and trousers; the painting's darkest patches stay ink
  (gone since 2026-12-21: he is drawn from his ink sheets).
- The fighter shader makes four spots in each pixel flat before it averages them, so thin painted lines (the trigrams on his
  back) survive at the fight camera's distance.
- The hit flash stays (Q10), so the room keeps a light branch for it alone; it tints the paper as softly as before.
- Found and fixed: the room's line pass misread about a quarter of the part numbers, so some pillars and books never had
  lines. The old grey shading hid it.
- With the models on, the colour legend is hidden (it describes the stick figures). **A model's wind-up
  shows only in its pose.**
- The hand and face studios and pose-shots keep their old shaded look (Q25; `FighterModel.StudioLook`).
- Doors already use the rarity pigments, flat and inside an ink line (Q20: the boss is gamboge, "New move" has none), since the
  glow had to go. Their strokes and layout come in phase 8.
- The shot tool films five more scenes: the easy and boss models, the top of a full jump, a knockdown, and the plain floor.
- Frame time in the chamber on this laptop at 1280 x 720: about 8 ms, from about 14 ms (no shadow maps).

**Phase 2 (2026-12-20).**
- **The fighters' lines are a screen pass, not the outline shell the plan named.** At 6 px the shell drew every overlap at full
  weight, so hands and faces clogged into black. `ink_figures.gdshader` with `FigureLines.cs` draws `stroke-figure` round the
  silhouette only and `stroke-line` inside it (an arm across the chest, a sharp fold in cloth), over just the part of the
  screen each fighter covers. The hand and face studios and pose-shots keep the shell.
- The contour measures 5.4 to 5.7 px at 1920 x 1080 (for 6) and 3.7 to 4.0 px at 1280 x 720 (for 4), the same at 1.2, 3 and
  6 m. `frame_check.py` measures it in the three `line_` scenes.
- Found: the old outline was never held to a least width on screen (a sign error), which is why it thinned with distance.
- The room's lines are now `stroke-hair` and `stroke-line` at 1080 lines (they were about 2 and 3 px).
- Q4: the head's line is as wide as the body's (`Brand.HeadLine`; 0.84 restores the earlier pick). Q5: fold lines are on, on
  cloth only, so the bagua stays clear (`Brand.FoldCreaseDegrees`). `docs/visual-update/phase-2/compare_lines.png` shows both
  choices.
- The line pass can already draw far scenery in `ink-pale` (`pale_beyond` in `ink_lines.gdshader`); nothing uses it until phase 5.
- Frame time in the chamber: about 8.4 ms at 1280 x 720 (about 8 in phase 1).

**Phase 3 (2026-12-20): built, playtested, dropped.**
- The rings (`claude/visual-3-wind-up-rings`) were never merged into `main`; that branch is only a record now. Why: the first
  decision above.
- Kept from that work, in phase 4's branch: the stick figures (F5) are plain paper and ink with the models' contour; their state
  colours and the legend are a debug aid behind F10, off (Q11); the reach wedge (F8, off) is a one-pixel outline (G26).

**Phase 4, the enemies reworked (2026-12-21): the same way as the hero, approved by Chan the same day; phase 4 merged as PR #43.** Concept, before and after are in
`docs/visual-update/enemy-rework/`.
- **How.** `scripts/enemy_sheets.py` draws each enemy flat, straight on from each side (`game/art/characters/enemy_<which>/ink/`),
  and `ink_foe.gdshaderinc` looks every spot up there, as `ink_hero.gdshader` does for the hero. This replaces the one threshold
  per painting (Q2, phase 1's 0.7 / 0.5 / 0.6); the balance asked for in Q3 stays. The hero is unchanged, to the pixel.
- **Paper and ink only.** The two greys stay the hero's alone (`frame_check.py` checks it; since 2026-12-24 the monk's shaved hair is pale grey). Inside black cloth the lines are paper,
  so folds, edges and an arm in front of black cloth still read.
- **Where the lines come from.** Front and back: Chan's own drawings of the three enemies
  (`20261211_concept_enemy_<which>_noline_front.png`, `_back.png`), bent onto the models by matching points. The sides, of which
  there is no drawing: the folds, hems, belts and ears carved in the original sculpts (`scripts/enemy_relief.py`). Eyes and brows:
  traced from the drawings.
- **What is black.** The novice: tunic, trousers, shoes. The monk: sash, armour plates, shoes, tattoos. The master: the kasaya and
  the beads, over a paper robe.
- **One change from the drawings:** the novice's sash, collar and patch are paper. In the drawing the sash is darker than the
  tunic, and black on black his belt would vanish.
- **Near and far.** Up close every line is there. Once a screen pixel covers more than 3 mm of them (the fight camera), the short
  folds in black cloth, the crowded lines of the novice's sash, the small face and neck lines and the master's script drop out
  together, so the black holds as one shape. `MAIN_FOLD`, `MAIN_LINE` and `FACE_LINE` in `enemy_sheets.py` set what counts as short.
- New fight shots, by name only: `close_<easy|medium|boss>_<front|quarter|left|right|back|face>`.
- **Thinnest source:** the sides, taken from the sculpts and not from a drawing, and the master's cheek seen from the side, where
  his front wrinkles wrap round. Only a side drawing would add more.
- **Checked:** the hero is the same to the pixel; no grey on any enemy; the novice mostly black (61-63% ink), the monk mostly
  white (25-36%), the master a mix (49-55%). Frame time about the same as the old look (12.0 against 11.9 ms in `line_far`,
  measured back to back). `frame_check.py` fails the same number of checks as phase 4's first report (44), with one swap: the
  novice no longer has the largest black shape at the fight's start (`fight_easy`: 720 pixels against the racks' 1,248; his white
  sash parts his black in two), and the master now does in `lineup_boss_play`. Both wait on phase 5's racks.
- `docs/visual-update/phase-4/` is refilmed with the new enemies (`lineup.png`, `windups.png`, `frame-check.md`).

**Phase 4, the hero reworked (2026-12-21): Chan picked C.** The three variants side by side are in `docs/visual-update/hero-rework/`.
- **Why the detail went.** Chan's guess holds, with two additions. The one cut-off dropped every line lighter than it: the face's
  were all still in the painting, one or two dots wide. The specks were never drawn: the body's painting is cut into thousands of
  small patches, and the cut-off turned their dirty edges black. And the back, arms, legs and feet have almost no lines in the
  painting at all: what showed there in the old look was the light.
- **How it is drawn now.** `scripts/hero_sheets.py` draws him flat, straight on from each side, as clean line and flat shape
  (`game/art/characters/zhizhu/ink/`), and `ink_hero.gdshader` looks every spot of him up there by where it sits in his rest pose.
  The sheets store distances to an edge, so edges stay sharp at any size and a thin line never drops out far away. They are plain
  pictures of him from the front, back and sides.
- **Where the lines come from.** Nothing was invented: the face, ears, sash and robe from the model's own paintings; the muscles,
  scars, trouser folds and leg wraps from Chan's own concept sheets (`20261207_concept_zhizhu_base_front.png` and `_base_back.png`),
  bent onto the model by matching points; the bagua from the back concept; the shaved head from the hairline he set on 2026-12-08;
  the toes from the foot's own shape. His left ear is painted fainter, so it takes the right one's lines, turned over.
  Lines between fingers and between robe pieces are drawn on screen (`ink_figures.gdshader`, for the enemies too, since their own rework).
- **The eyes and brows (2026-12-21), approved by Chan the same day.** Redrawn after `插画reference/front.jpg`: one eye and brow traced as
  clean shapes (`EYE` in `scripts/hero_sheets.py`), placed at the model's own eyes at the scale of its head, the other eye the same
  turned over, and put on the sheet after the line clean-up, which had thinned the lids and made the iris a ring. The iris is
  `Brand.HeroRobeGrey`. Left out: the drawing's lashes, catchlights and soft shading. Pictures, and the proof that nothing else
  moved: `docs/visual-update/hero-eyes/`.
- **The robe has nine panels, not eight** (and three sash tails). It always had: the previous design's setting is
  `skirt.panels: 9`. They never stopped swinging apart; one grey with no line between them made them look like one skirt. A
  line parts them now.
- **The variants:** A was lines only, each robe piece one flat tone; B was A with a few small flat shade shapes on the cloth; C, the
  pick, is B with the robe's old painted strokes brought down to four flat tones. C is the game's look and the hand studio's
  Game look. The trial switches, the other two looks and the code for the hero's earlier look are gone.
- **Frame time** in the chamber at 1280 x 720: about the same as before (10 ms a frame, measured back to back).
- **Checked:** the enemies are unchanged (the same pixels as in phase 4's first pictures), the robe swings as before
  (`robe_moving.png`), and `frame_check.py` finds only the allowed tones on him. What still fails failed before it too: the HUD's
  colours (phase 6) and the bookshelves' black gaps (phase 5).
- **Thinnest source:** his outer arms, where the concepts have few lines, and the inside of the ear, painted soft. They look a
  little sparse close up; only a new drawing of them would add more.
- The second grey is `Brand.HeroPaleGrey`. `hero_front` is a new fight shot: you from the front at the fight's size.

**Phase 4 (2026-12-20).**
- **The hero** (replaced on 2026-12-21, above) had one large black shape: his sash, with its knot and tails. His robe is flat grey with no dark patches (the
  painting's blotches went). Settings then: `Brand.HeroInk` (`inkSash`, `robeInkBelow`), both gone since.
  `docs/visual-update/phase-4/compare_hero.png` shows before and after.
- **The enemies** (replaced on 2026-12-21, above) kept phase 1's thresholds. Tried and rejected: the novice at 0.8 (one black blob, his belt and folds gone), the
  master at 0.5 (nearly all white, so no longer a mix). `lineup.png` shows the hero beside each type at 1.5 m, side on and from the
  fight's camera.
- **The foot shadow** is one brush load: its ends break into bristles, its long sides stay nearly clean. The edge is made in the
  shader (`Brand.ShadowRagged`, `ShadowWobble`, `ShadowBristles`) and keeps its shape as the feet move, instead of crawling.
- `frame_check.py` now weighs ink against paper on each fighter in the line-up, and checks that a fighter has the largest black
  shape on screen (`README.md:9`). The novice did (since the enemy rework, only in the line-up). Beside the monk and the master
  the black gaps in the bookshelves are bigger, so that check fails until phase 5 clears them.
- **The wind-ups** (`windups.png`) read by outline on all three enemy types. Two findings for
  Chan's pose and timing work, not changed here:
  - 打穴冲指 and the grab 小擒拿手 look alike for the first half: one hand drawn up by the shoulder, the other arm across the chest.
    One can be parried, the other can't. The grab's wind-up is also only 10 frames (0.17 s), short for reading by eye; 打穴冲指
    has 30.
  - 铁砂掌 with Qi (hits can't stop it) has exactly the same wind-up as plain 铁砂掌.
- **The hand studio shows both looks** (Chan, 2026-12-20, to compare them and give notes; it changes Q25 for this one
  tool): 新 Game, the model as a fight draws him (flat ink, the lines, the plain floor, the brush shadow), which it opens with,
  and 旧 Old, the shaded look from before. Two buttons beside the title, or G (`HandStudioLook.cs`, `FighterModel.Shaded`).
  The face studio and pose-shots still have only the old look.
- Masks (Q2's option b) were never needed: the ink sheets do their work.

**Phase 5 (2026-12-21): skipped; the room is Chan's own homework.** Built on `claude/visual-5-arena` (paper racks, sparser
shelves, the far room in `ink-pale`) and shown; Chan: "not very happy with the environment, but I am not sure how to improve on it
now and I need to do some survey and research on it." The room stays as phase 4 left it, the branch stays unmerged, and its
checks that fail on the room (the largest black shape, the black share) keep failing until Chan's own room work.
- **One fix kept (Chan's ask): what a fighter touches no longer vanishes.** The cut-away hid any piece whose box, grown 12 cm for
  the fighter's width, met the line from the camera to a fighter's chest; a fighter pressed to a door or a rack has their chest
  inside that grown box, so the door or rack vanished. Every piece stands beyond the floor's edge and every chest is over the
  floor, so while the camera is over the floor too, nothing can come between them: the test now runs only once the camera is out
  past the floor's edge on that piece's side (`ChamberRoom.Cutaway`). Pictures: `docs/visual-update/room-touch/before_after.png`,
  from three new room-shot spots (`15_you_touch_the_way_out`, `16_your_shoulder_to_the_racks`, `17_them_pressed_into_the_racks`).
- Still cut away, as before: the near wall when your back is to it (the camera stands behind it, so it would fill the screen), and
  anything once the camera is out past the floor's edge.
- Now shown where it was hidden: a pillar further along a wall you walk beside can stand in view; it can't cover a fighter.

**Phase 6 (2026-12-21): the HUD, and Qi in icons.** On `claude/visual-6-hud`, cut from the touch fix.
- **Qi in icons** (the decision above): `QiIcons` in the core reads and writes icons to one decimal; the rules, run, techniques,
  upgrades and knacks sheets are in icons, the data check names the unit, and 18 new tests hold Chan's values, the cap and the
  doors at the cap. Only full icons are spent: 山穷仙境 and 濒死逢生 now take the full icons and leave the one charging. Every
  Qi text in the game goes through `QiText` ("3 ●", "+0.2 ●", "0.5 ● short.").
- **The HUD** (`game/scripts/Hud/FightHud.cs`, one drawn control instead of the four files the plan named): laid out at 1920 ×
  1080 and scaled by the screen's height, in place of a stretch setting in `project.godot`, which would have moved every old text
  line too. Type never drops under the README's floors (20 px running text, 14 px any text). Every size is in `Brand.cs`.
  - Health: the specimen's brush stroke (its wobbly edges and torn tip copied, then stretched) in `cinnabar` on a hair track,
    2.6 px a point up to 720 px (Q16). Damage leaves the specimen's four dry bristles, which shrink away over half a second.
  - Stamina: the thin `malachite` stroke, drawn as an outline while exhausted. The enemy's stun gauge in its place: a `gamboge`
    hairline as long as its health track, emptying and refilling over the dizzy time (Q15).
  - Qi: one bead per icon, `azurite` in an ink ring, the charging one filled from the bottom. A bead that fills lands from 1.35×
    in 6 frames, no bounce, no glow. Beads carried into a fight don't pop.
  - The opponent mirrored at the top right, its rank above (Disciple, Monk, Abbot; no names yet, Q21).
  - The eight seals down the left edge (Q18): ink field and paper character when ready; paper field and ink frame when short of
    stamina or Qi; the specimen's `cinnabar` stroke through when sealed (封, 封内, 禁擒: Q13); a second frame while its move is
    on; the corner bead on a move with a Qi version (`gamboge` when you have the full icons for it, empty when not); a dashed
    square on an empty button. Each seal's glyph to its right: the keyboard's key in a box, or the PlayStation marks in a ring
    (the specimen's), following the last device touched; shots always show the keyboard's unless the scene asks.
  - Other statuses as plain words under that fighter's gauges (Q13). The chain counter in plain ink at the right edge (Q14).
  - The event line under your gauges, in the game's voice (04-voice.md): short, no exclamation marks, nothing the gauges
    already show (no damage numbers). It holds two seconds, or while you stand at a door, then goes (no fade). The opponent's
    Qi version is never announced (no word may warn of an attack). Ink text has a thin paper edge so it reads over the racks.
- **The old text behind F9** (Q12, off): the status lines, numbers by the gauges, the pad line, the help line, the long event
  text and the brain's intent. **F2** floating text is now off by default too.
- **Pictures:** `docs/visual-update/phase-6/`: the 25 standard scenes, five HUD scenes filmed by name (`hud_full`, `hud_half`,
  `hud_low`, `hud_damage`, `hud_pad`), `hud_closeups.png` (the five side by side, enlarged) and two at Godot's default 1152 × 648
  window. Frame check on the standard 25: 18 failures, down from phase 4's 44. The 26 gone are the old playtest text's colours
  (its gold and grey bars). None is new. What is left: the room's black shapes (11, the room homework), the pause and run
  screens (6, phase 7), and the grab wind-up's 92 grey pixels (as before). The HUD scenes pass every colour and pigment check.
- **Round 2 (2026-12-21, after Chan's playtest).** Chan: "after awhile it starting become laggy, I restart the game also it lags
  quite bad ... a demo run would freeze the game at the info page upon entering a new door and the fight won't start", and the
  HP and stamina gauges "look great but abit too small and hard to read, need to increase their width and length, and maybe
  give some more highlights so they stand out just abit more".
  - **The slowdown.** The first build drew the HUD twice a frame, made new style boxes and polygon arrays each time (engine
    objects swung between 2,100 and 3,300), set the event line's size every frame (which lays its text out again), and rebuilt
    every hidden playtest string and the HUD on every physics step. On a slow frame Godot runs up to 8 physics steps to catch
    up, so a slow frame made the next one slower: the spiral Chan felt, worst on a warm laptop or with the editor open. Fixed:
    the HUD redraws only when something it shows changes or moves, makes no engine objects while drawing, and touches the event
    line only on a change; the text and HUD are brought up to date once a drawn frame, the playtest text only while F9 shows it;
    and `project.godot` caps the catch-up at 3 steps (past that the game runs a little slow instead of snowballing; the rules'
    ticks are unchanged). Measured on this laptop in a real window with vsync off, the same practice fight: the build Chan
    played 73 fps with frames up to 149 ms; now 96 fps, worst 41 ms; the build before the HUD 98 fps, worst 67 ms. Engine
    objects now hold at about 2,110. The door, the chamber page and the fight's start were driven through in a real window
    and work; the freeze at the page is put down to the slowdown, and Chan is asked to say if it comes back.
  - **Bigger gauges, a departure from `02-interface.md:7`, `:9` and `:13`, on Chan's word.** The guideline's weights
    (`stroke-brush` health, `stroke-contour` stamina, `stroke-line` stun on a `stroke-hair` track) read too small at play
    distance on a laptop screen. Now (`Brand.GaugesBig`): 4 px a point (half as long again, the longest track 800 px), health
    20 px tall, stamina and the stun gauge 10 px, the specimen's edges and torn tip scaled with them. In place of the hair
    track, each gauge sits on a `paper` band with a `stroke-line` `ink` edge and cut corners (`radius-none`, as gauges take):
    that is the "highlight", made of line and paper only, so `README.md:8` (no grey, gradient, shadow or glow) still holds,
    and `README.md:28` too (health stays the heavy stroke, stamina the thin one). The other two looks stay in `Brand.cs` for
    comparing (`GaugesSpecimen`, as built; `GaugesHalfWay`), filmed as `hud_half_built`, `hud_low_built`,
    `hud_half_halfway` and `hud_low_halfway` beside `hud_half` and `hud_low` in `hud_gauges_compare.png`.
  - **Pictures and checks:** everything in `docs/visual-update/phase-6/` filmed again with the bigger gauges, `hud_closeups.png`
    remade, `hud_gauges_compare.png` new. Frame check over all 34 shots: the standard 25 unchanged (the same 18 failures), and
    every HUD shot passes the colour and pigment checks; each fails only "a fighter has the largest black shape", to the
    room's racks (the room homework), as before. Tests, brand check and smoke pass.

**Phase 7 (2026-12-21): the inverted page.** On `claude/visual-7-invert`, cut from `main` after PR #45.
- **How:** `game/art/shaders/ink_invert.gdshader`, a screen pass over the 3D world on a canvas layer just under the HUD's
  (`ArenaInk.cs`). Each pixel is read as a Paper-theme colour and given its Ink value from `tokens.json`: paper, paper-shade,
  ink-pale, ink-faded and ink lie on one line, and every tone on it is mapped piece by piece through those five
  (`Brand.InkNeutrals`), so each token lands exactly on its Ink value and an anti-aliased edge stays an edge, with no fringe
  (the plan's risk). A pigment, or its edge against paper or ink, becomes its Ink value over the background's
  (`Brand.InkPigments`). Anything else, today only the placeholder sparks and hit flashes (Q10), keeps its hue with its
  lightness turned over, as the pigments do (a red glow stays red; turning each channel over made the KO's glow cyan). The
  shader holds no colour of its own: every value comes from `Brand.cs`. The HUD is never turned pixel by pixel: it draws
  itself in the tokens' Ink values (`FightHud.Page`), so a ready seal becomes a light field with a dark character.
- **When:** while paused (practice and the run), on the run's defeat screen, for a perfect clash's frozen frames, and for a
  KO's first 20 frames. Hard cut in and out, on single frames. `stun_break` never inverts (Q15). With the feel kit off (F3)
  there is no freeze, so nothing flashes.
- **The KO has no freeze in today's game.** Its row in `feel.csv` has 20 hit-stop frames, but once HP reaches 0 the fight is
  over and the clock is no longer stepped, so the KO goes straight into Chan's quarter-speed slowdown. The page therefore
  inverts for the first 20 drawn frames of that slowdown (a third of a second), the length its hit-stop names (Q38).
- **Flashing (Q27):** at most one flash a second (`Brand.InkFlashGapFrames`, 60 drawn frames from the start of the last;
  pause and defeat hold, so they aren't flashes). **Reduce flashing** turns the clash's and the KO's inversion off: F11 for
  now, saved in `user://settings.cfg`, shown on both pause screens and in the F9 help line. The guideline has no settings
  screen to put it on (Q37).
- **Changed by Chan (2026-12-24):** a perfect clash no longer inverts the page (its large ink burst carries it), and a KO's page
  stays inverted 30% longer: 26 frames (`feel.csv`, `ko`). Reduce flashing now concerns the KO only.
- **Cost** (`perf_ink`, by name: the viewport's GPU time at 1920 x 1080 in the shot tool on this laptop): 19.2 ms a frame on
  paper, 21.2 ms with the pass, so 2.0 ms while the page is inverted and nothing otherwise (the pass is hidden). The first try
  cost 4.7 ms; the pigment search now runs only on pixels with colour. At Godot's default 1152 x 648 window it is about a third
  of that.
- **Also fixed:** F9 (playtest text) did nothing on the run's screens (phase 6): it now passes through like the other F keys.
- **Pictures:** `docs/visual-update/phase-7/`: the 25 standard scenes (`pause` is now inverted), and five filmed by name:
  `ink_clash` (your 罗汉拳 1 meeting the monk's 铁砂掌 in a perfect clash, the 3rd frozen frame), `ink_clash_calm` (the same
  with reduce flashing on: paper), `ink_ko` (the 3rd inverted frame of a knockout), `run_defeat`, and `ink_gap` (four flashes
  asked for at frames 10, 40, 72 and 100: only the 1st and 3rd go through). `frame_check.py` checks a shot against the Ink
  palette when the shot tool records it was taken on the inverted page, with the hero's greys mapped the same way as the
  shader (the robe grey 128 stays mid, 134; the pale grey 201 becomes 60). `ink_overview.png` puts the moments side by side.
  Frame check on all 30: the standard 25 as in phase 6 except `pause`, whose interface no longer fails for grey (17 failures,
  was 18); the inverted fight shots pass every colour and grey check against the Ink palette and, like every fight shot, fail
  only "a fighter has the largest black shape", to the room's racks; the defeat screen fails two colour checks for the old
  menu text and panel (phase 8). Tests, brand check and smoke pass.

**Chan's UI changes (2026-12-22): Chinese, the choice menus, the card, the gauges.** On `claude/ui-chinese`, cut from
`claude/visual-8a-menus`. These follow `ui-changes.md` in the 2026-12-22 brand update and replace what this plan says below about
English screens, the chamber card and the "Choose one" rows.

- **Words:** every screen is Chinese. `game/text/strings.csv` holds each line's English, its Chinese and whose Chinese it is
  (`chan`, `draft`, or `sheet` for a data sheet's name). `scripts/words_report.py` lists the drafts beside the screens' pictures
  (`docs/visual-update/ui-2026-12-22/report.html`). F9's text and the practice arena's menu stay English.
- **Fonts:** Noto Serif SC, Noto Sans SC and Ma Shan Zheng are in `game/art/fonts` with their OFL files (Git LFS), cut down to
  the weights in use. The boot check lists any character a font lacks.
- **Choice menus and chamber card** follow Chan's pictures, with their own bigger type (Brand.cs, Look settings). The card shows
  one tip from `game/text/tips.csv`. No screen says how many chambers there are.
- **Gauges** never empty and refill between fights. The `gauge_flow` scene of the shot tool checks them on every drawn frame.
- **Small windows:** spacing is measured from the size the type is really drawn at.

**Phase 8a (2026-12-22): the menus, and the title with the opening theme.** On `claude/visual-8a-menus`, cut from `main` after
PR #47.
- **One page for every run screen** (`game/scripts/Menus/`): `MenuPage` draws a `MenuView` at 1920 x 1080, scaled to the
  screen's height and centred across it, in the tokens' paper or Ink values, and redraws only when it gets a new view or the
  screen changes size. `ArenaMenus.cs` builds the views from the run and takes the input. The run core is unchanged.
  - **Title** (`menus/01`, `TitleLockup`): the lockup at the top left (Shaolin 36, a hair rule, 少林卅六 down a column, the
    卅六 seal), New Run and Quit on the right, the hero in the standing stance between them on the Ink page (the room and the
    opponent hidden, the camera in front of him). It comes up at launch, and after a defeat, a victory or Abandon Run. On the
    first launch only, one line under it: clashes and knockouts flash the screen, and where Reduce Flashing lives (Q37; saved
    as `title_seen` in `user://settings.cfg`).
  - **First technique and rewards** (`menus/07`, `08`): rows with their seal or icon, the chosen one on paper-shade with the
    cinnabar dot, a plate on the right describing it (stat offers show their stroke or beads NOW and AFTER), then the confirm
    step in the same plate: "Take this one?", Confirm and Back.
  - **Choose a button** (`menus/04` to `06` without the scroll's art): the technique's seal and name, then the bagua with its
    eight dashed places, each with its key; a filled place shows its seal.
  - **The chamber card** (`ChamberCard`) before each fight: 第N房 down the left, the chamber and door as the kicker, the
    opponent's rank (Disciple, Monk, Abbot), the tier tag for a mini boss or boss, what it knows and what winning gives, the
    chamber's brush numeral and the seal.
  - **Pause** (`menus/09`) on the Ink page: Resume, Techniques, Reduce Flashing (Q37) and Abandon Run, with the bagua and your
    eight buttons. Techniques moves a cursor down the list and shows the chosen technique's levels under the rows. Abandon Run
    asks first, on a plate over the bagua. The practice arena keeps its old loadout menu (Q25).
  - **Defeat** on the Ink page and **victory** on paper: the word with the seal, one line, and your eight buttons.
  - **Doors** while roaming: their rarity in strokes above the name (Q20: common 1 ink, uncommon 2 malachite, rare 3 azurite,
    boss 4 gamboge; new-technique doors none), in the signal group.
- **Words:** `game/text/strings.csv` (key, en), read by `Words.cs`, with English names for every technique on a button,
  category, knack and door, and the screens' words. **A draft for Chan (Q21, Q24).** Godot is told to leave it as it is
  (`importer="keep"`), so no translation files are made from it. The smoke check looks up every name and fails on a missing one.
  The run's event lines are in English too.
- **Controls:** up and down move the rows; any button but ○ (or Enter) chooses; ○ (or Esc on the keyboard) goes back; Start or
  Esc opens and closes the pause. Enter no longer gives the run up: Abandon Run on the pause menu does, after asking.
- **Music:** `music_title` (Chan's opening theme, looped from the top, -10 dB like the fight loop, a guess) on the title, then
  `music_fight` (and `music_boss`) as before. The shot tool now writes the music playing into each shot's note: `music_title`
  on the title, `music_fight` on the screens after New Run.
- **The frame check:** the page's pigment marks (focus dots, seals, gauge strokes and beads) are in the signal group, like the
  HUD; the title is checked as its own theme (`title`: the world as on paper, the page's pigments the Ink theme's).
- **Pictures:** `docs/visual-update/phase-8a/`: the standard set, now with the menu screens (`title`, `run_confirm`,
  `run_place`, `run_card`, `run_pause`, `run_reward`, `run_defeat`), plus `run_abandon` and `run_doors` filmed by name, and
  `menus_overview.png` with all ten. Frame check on all 34: every menu screen passes; the 15 failures are phase 7's (the room's
  racks as the largest black shape on 11 fight shots, the practice loadout in `pause`, and 92 grey pixels in `windup_grab`).
  Tests (1518), brand check and smoke pass.
- **Not filmed:** the victory screen (it needs all 20 chambers won); the confirm of Abandon Run (the ask is filmed).
- **Still to come in 8b:** the technique scroll's art and ratings (Q22), the command list, the run's opening, and a
  description for each technique (the choose rows show the category's line for now, so the three starters read the same).

**Brand folder:** `D:\Shaolin 36 pose reference\shaolin-36-brand\brand` (the folder that holds `NOTES.md`). It is read-only.
Everything in it was read: `NOTES.md`, `README.md`, `guides/01-world.md` to `05-forms.md`, `tokens.json`, the 11 renders in
`menus/`, the 3 pictures in `reference/`, and the notes and inline SVG in `specimens/`.

**How citations read:** `README.md:8` means line 8 of the brand folder's `README.md`. Paths like `game/scripts/Arena.cs:342`
are in this repo.

**Which brand file wins** (`NOTES.md:19`): the guides, then `tokens.json`, then `menus/`, then `specimens/`, then `reference/`.

---

## 1. Three things to settle before any phase starts

These are not visual questions, but every phase depends on them.

1. **P1. The working tree has 104 changed or new files that aren't committed.** They include gameplay work in
   `src/Shaolin36.Core` and `game/data/*.csv`: the stun gauge, the 罗汉拳 rework, 鹤形拳, the 虎形拳 levels and the move
   stats sheet. A visual branch cut from this tree would carry all of it. Those changes need committing first, grouped the
   way you want.
2. **P2. The tests are not green today.** `scripts/test.sh` on the current tree: the data check passes, and the core tests show
   1,496 passed and **2 failed**:
   - `PoseTests.Every_stance_in_the_game_stands_on_both_feet_and_the_luohan_kick_lifts_the_right_foot`: "luohan_quan_s1.strike
     lifts a foot" (`tests/Shaolin36.Core.Tests/PoseTests.cs:423`).
   - `PoseTimelineTests.Yijinjing_plays_tu2_then_tu3_held_a_moment_then_snaps_into_tu1_as_the_buff_goes_up`: "stopped on frame
     18" (`tests/Shaolin36.Core.Tests/PoseTimelineTests.cs:1023`).

   Both come from pose data in the uncommitted work. Fixing them means changing `poses.csv` or the tests, which this visual
   task may not do. The rule "test.sh passes before moving on" can only hold once they are fixed in the gameplay work, or once
   you tell me to treat them as known failures.
3. **P3. Branches and pull requests.** `main` is at PR #38 (`0bfdf6b`). The current branch `claude/project-thread-r20run` is
   several commits ahead of it (`ce6b2b3` is pushed, `3403be1` is local only). A phase PR opened against `main` would show all
   of that too. Also, the GitHub CLI (`gh`) isn't installed on this machine. I can push each phase's branch and give you the
   link to open the PR on GitHub yourself, unless you install `gh`.

---

## 2. Audit: how the game is drawn today

| Area | Where | What it does now |
| --- | --- | --- |
| Scene | `game/scenes/Main.tscn` | Holds only the `Main` node. Everything else is built in code by `Arena` (`game/scripts/Arena.cs:340-440`). |
| Background and ambient light | `Arena.cs:342-348`, `Arena.cs:452-462` | Dark blue-grey background (0.16, 0.17, 0.20) and grey ambient light. With the chamber on (the default), a 0.95 grey background and 0.78 grey ambient. |
| Light and shadows | `Arena.cs:350`, `ChamberRoom.cs:39`, `Arena.cs:461` | One sun (`DirectionalLight3D`) with shadow maps. The fighters and the room cast soft grey shadows across the floor. |
| Post-processing | `Arena.cs:342`, `game/project.godot` | None is switched on (no glow, ambient occlusion, depth of field or fog). Renderer: Forward Plus. The screen-space roughness limiter is off because the room's line pass needs it off. |
| Fighter materials | `FighterModel.cs:1286-1313`, `art/shaders/ink.gdshaderinc:11-34`, `ink.gdshader`, `ink_cloth.gdshader` | Every model surface gets the ink shader. It is unlit, but it fakes a light: a hard step darkens the side facing away from the sun to 50% (grey). A rim glow and tint for wind-up tells exist but have been off since 2026-12-08 (`Arena.cs`, `ShowModelTells = false`). |
| Fighter textures | `game/art/characters/*/…_tone.png` | Painted in black, grey and white with grey washes: the hero's trousers are mid-grey, his robe strips are a heavy grey wash, his face has soft grey shading, and the enemies' robes are grey. |
| Fighter outline | `art/shaders/ink_outline.gdshader:11-23` | An "inverted hull": a black copy of the model, pushed out a little and drawn from behind, so it shows as a line round the figure. It is 6 mm wide in the world and never thinner than 1.6 px, so it gets thinner as a fighter walks away. The head's line is 0.84 as wide (a look you picked). |
| Room | `ChamberRoom.cs` (894 lines), `art/shaders/ink_room.gdshader`, `art/shaders/ink_lines.gdshader` | The 藏经阁 hall: tones from 0.02 to 0.96 (`ChamberRoom.cs:53-55`: pale timber 0.85, panels 0.62, near-black racks 0.2, books 0.3 to 0.96). The shadow side is 80% with a soft edge (`ink_room.gdshader:14-16`, `137-145`). Floor slabs vary in tone and grey toward the walls, with the window light and its lattice on the floor (`ink_room.gdshader:70-101`). Timber has grey grain (`62-70`), lanterns light themselves, and hit flashes light the room (`143-145`). Lines: 1 px detail and 2 px contours at 720 lines, so about 2 px and 3 px at 1080 (`ink_lines.gdshader:14-17`, `52`), in a fixed near-black. Fighters are left out of the line pass. F7 shows the grey blocks. |
| Plain floor (F6) | `Arena.cs:477-519` | Brown floor with a brown 1 m grid. |
| Stick figures | `Mannequin.cs:25-26`, `107-113`; painted at `Arena.cs:1745-1749` | Lit capsules painted by state: wind-up yellow, orange, crimson or violet, glowing brighter as the hit nears; active red, parry blue or green, recovery blue, stagger purple, and so on (`Arena.cs:26-56`). They show for the training dummy, when the opponent has no model, and when F5 turns the model off. |
| Wind-up cues | `Arena.cs:1745-1756`, `1784-1802` | Only the stick figure's colour. The 3D models show no wind-up at all since 2026-12-08. |
| Reach wedge (F8, off by default) | `Arena.cs:597-612`, `1757-1770` | A filled, see-through white, yellow or red wedge on the floor. |
| Hit effects | `ArenaFeel.cs:111-125`, `676-716`, `759` | Coloured sphere particles and a coloured point light (`OmniLight3D`) per hit, fading over 0.12 s. "Ink dust" in grey on landing. The camera shakes and pushes in, and the fighters lean back. |
| HUD | `Arena.cs:372-440`, `1692-1712`, `1830-1940`, `1892` | Lines of text: █ block bars for HP (green), stamina (blue), stun (amber) and Qi (gold), with numbers; status tags like 【封】 in purple or gold boxes; event, pad and help lines; a colour legend; a chain counter on the right. Floating 3D text ("-6", "Blocked!") is on by default (`Arena.cs:69`, `1633`). Font: the Windows system font Microsoft YaHei at 18 px (`Arena.cs:376`). Text is mostly white, which is hard to read over the near-white chamber. |
| Screen size | `game/project.godot` | No `[display]` settings, so the window is Godot's default 1152 × 648. The HUD is placed in fixed pixels. |
| Pause and run screens | `Arena.cs:416`, `ArenaRun.cs:495-565` | One block of text over a black panel at 80% opacity. |
| Doors (roaming) | `ArenaRun.cs:243-313`, `389-395` | Posts, see-through floor pads and billboard labels coloured and glowing by rarity, with Chinese and English on one label. |
| Button names | `Controls.cs:70-77` | Text such as "J / left click · pad 1 (left)", plus □ △ ○ ✕ characters. No glyph pictures, and nothing switches by device. |
| Fonts | (none in the repo) | System fonts only. |
| Colour literals | `game/scripts`, `game/art/shaders` | Arena.cs 148, ArenaRun.cs 23, ArenaFeel.cs 13, FaceStudio.cs 12, HandStudio.cs 11, PoseShots.cs 10, RoomShots.cs 4, HandStudioReplay.cs 3, Mannequin.cs 1, ChamberRoom.cs 1 (plus about 20 tone numbers), shaders 6. |
| Developer tools | `PoseShots.cs`, `RoomShots.cs`, `HandStudio.cs`, `HandStudioReplay.cs`, `FaceStudio.cs` | Each sets up its own background and lights. `RoomShots.cs:42-56` copies the arena's colours by hand. |
| Earlier rulings | `docs/art-direction.md` | 2026-12-07: "black, white and gray" with yellow, orange and red tells by weight, and a grey robe. Later: a grey iris (12-10) and dark painted shading on the back of the head (12-11). **The brand guideline reverses these** (see question Q1). |

---

## 3. Gap list: what the game does against what the guideline asks

The last column is the phase that closes the gap (section 6).

### Base look

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G1 | Grey or blue-grey background | Every screen's ground is `paper` (#f5f1e8) | `README.md:7`, `README.md:17`, `tokens.json:17-23` | 1 |
| G2 | Sun lighting, grey ambient, the room's soft 80% shade side | Light is binary: each surface is `paper` or `ink` by one threshold, with no ramp | `01-world.md:28`, `README.md:8` | 1 |
| G3 | Soft grey shadow-map shadows, long across the floor | A cast shadow is a solid `ink` pool under the feet with a ragged brush edge, never soft or graded | `01-world.md:29`, `README.md:8` | 1 (plain pool), 4 (brush edge) |
| G4 | The fighter shader darkens one side to 50% and has a rim tint | Skin and cloth are the same flat `paper`, with no shading and no shadow on the body | `01-world.md:19`, `01-world.md:50` | 1 |
| G5 | Fighter textures hold grey washes | No grey on fighters | `README.md:69`, `01-world.md:13` | 1 (threshold), 4 (balance) |
| G6 | The room has many greys: timber, panels, books, slab tones, greying walls, window light, grain | Paper and line only. The floor has no stains or surface noise. | `README.md:7-8`, `01-world.md:34` | 1 (greys removed), 5 (pattern and sparseness) |
| G7 | Coloured point-light flashes on every hit | No glow and no lens effects | `README.md:8`, `README.md:69` | 1 |
| G8 | Coloured sparks | Impacts are ink marks (built later, on your word) | `03-combat-ink.md:33-46`, `README.md:30` | 1 (stopgap, Q10), hit marks later |
| G9 | Brown practice floor with a grid | Paper with one quiet line pattern | `README.md:7`, `01-world.md:34` | 1 |
| G10 | Glowing lanterns and door posts | No glow | `README.md:69` | 1 |

### Line

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G11 | The outline is 6 mm in the world, so it thins with distance; the head is ×0.84 | The contour is `stroke-figure` (6 px at 1080p), the same width on screen at any distance, with a slight brush swell | `01-world.md:9`, `01-world.md:15`, `01-world.md:20`, `tokens.json:302-306` | 2 |
| G12 | Interior lines exist only as paint in the textures, so they scale with distance | Interior fold lines in `stroke-line` (2 px), about a third of the contour, and sparse | `01-world.md:20`, `tokens.json:292-296` | 2 |
| G13 | Room lines about 2 px and 3 px at 1080p | Middle depth: `stroke-hair` (1 px) to `stroke-line` (2 px) | `01-world.md:10`, `tokens.json:288-296` | 2 |
| G14 | One line colour for everything, and no far scenery | Far scenery in `ink-pale` line with a little flat wash; line colour set per depth | `01-world.md:11-14`, `01-world.md:50` | 2 (colour per depth), 5 (far pieces) |
| G15 | Line colours are fixed numbers (0.05, 0.01) | `ink` #12100e | `tokens.json:32-39`, `README.md:74` | 1 |

### Fighters

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G16 | Black only where a texture happens to be painted dark | One or two large black shapes per fighter (hair, a robe panel, a sash, shoes), and the fighters carry the largest black shapes on screen | `01-world.md:23`, `README.md:9` | 4 |
| G17 | Hero and enemies have a similar grey and white balance | Player and opponent have opposite balances (one mostly paper, the other mostly black) | `01-world.md:24` | 4 |
| G18 | Painted fabric and grey washes on the robe strips | Cloth has no texture, except one band of trim | `01-world.md:21` | 4 (Q2) |
| G19 | Painted face with a grey iris | A face in a few lines: brows, eyes, nose, mouth | `01-world.md:22` | 4 |

### Arena

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G20 | Walls, racks, windows and beams fill the top half of the frame | The top half stays empty; dress the edges, not the middle | `README.md:7`, `01-world.md:37-38` | 5 (Q6, Q8) |
| G21 | Near-black racks, railings and brackets all round | Black only under eaves, in doorways and under beams, and never where a fighter usually stands; all solid black under about a fifth of the frame | `01-world.md:30`, `README.md:9` | 5 |
| G22 | Stone slabs with soft grey joints | One regular line pattern, thinner than a fighter's contour. The only black on the floor is shadow and the platform's edge. | `01-world.md:34-35` | 5 |
| G23 | Depth isn't designed | Three depths: near (fighters), middle (floor, walls), far (distant trees, roofs, hills) | `01-world.md:5-14` | 5 (Q7) |

### Combat signals

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G24 | Wind-up shows only as the stick figure's colour; nothing on the 3D models | A ring on the floor | `03-combat-ink.md:7`, `03-combat-ink.md:18` | Not followed: the body is the cue (Chan, 2026-12-20) |
| G25 | Weight shown by hue (yellow, orange, crimson), energy violet, grabs flash white and orange | Weight, energy, grabs and Qi strikes told apart by the ring | `03-combat-ink.md:11-16`, `README.md:30` | Not followed (Chan, 2026-12-20). The hues are a debug aid (F10) |
| G26 | The reach wedge is filled | A `stroke-hair` outline only, no fill | `03-combat-ink.md:19` | 4 |
| G27 | Stick figures tinted by every state, with a colour legend on the HUD | Never tint or glow a fighter's body | `03-combat-ink.md:18` | 4 (Q11) |
| G28 | An interrupted wind-up just stops | The ring breaks up | `03-combat-ink.md:20` | Not followed (Chan, 2026-12-20) |
| G29 | Perfect clash: sparks and shake | The page inverts to the Ink theme for its 14 frozen frames, with one burst (no ring: Chan, 2026-12-20) | `03-combat-ink.md:42`, `README.md:32`, `02-interface.md:51` | 7 |
| G30 | KO: sparks, then the slowdown | The page inverts for the freeze, the largest burst lands, then the `cinnabar` seal is stamped | `03-combat-ink.md:43` | 7 |
| G31 | Pause: an 80% black panel you can see the fight through | The Ink theme, entered and left with a hard cut; panels are never see-through | `README.md:32`, `README.md:58`, `02-interface.md:51`, `menus/09-pause.png` | 7, 8 |
| G32 | No trails; coloured sparks | One brush trail per strike and one ink mark per feel-sheet event | `03-combat-ink.md:22-58` | Planned only (section 7) |

### HUD

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G33 | HP as a green text bar with numbers | One `stroke-brush` stroke of `cinnabar` on a `stroke-hair` track, as long as the fighter's maximum | `02-interface.md:7` | 6 (Q16) |
| G34 | No recent-damage mark | A dry bristle end that wears away over about half a second | `02-interface.md:8` | 6 |
| G35 | Stamina as a blue text bar, with an orange EXHAUSTED tag | One `stroke-contour` stroke of `malachite` under the health stroke, drawn hollow while exhausted | `02-interface.md:9` | 6 |
| G36 | Qi as a gold text bar | `azurite` beads, one per 10 Qi; the bead being filled rises from the bottom | `02-interface.md:10` | 6 |
| G37 | Stun as an amber text bar, then a red DIZZY tag | A `stroke-line` stroke of `gamboge` under the opponent's health | `02-interface.md:13` | 6 (Q15) |
| G38 | "Foe" and the brain's name | The opponent's name in `text-name` and rank (弟子, 武僧, 方丈) in `sys-label` | `02-interface.md:11`, `04-voice.md:42` | 6 (Q21) |
| G39 | Numbers always on | Numbers off by default, in `sys-data` when on | `02-interface.md:12` | 6 (Q12) |
| G40 | A help line names the buttons | Eight 72 px skill seals with the category character and states (ready, short, sealed, held, Qi bead, empty) | `02-interface.md:15-36` | 6 |
| G41 | Text button names | `ink` glyphs on `paper` in a ring; one set per device family; switch to the last device touched | `02-interface.md:40-41`, `README.md:71` | 6 (Q19) |
| G42 | Event text and floating text over the fighters, across the middle | The centre of the screen and the floor between the fighters carry no interface | `README.md:57` | 6 |
| G43 | Test wording ("JUST DODGE!") | The game's voice ("Just dodge.") | `04-voice.md:5-20` | 6 |
| G44 | A system font at 18 px | Three voices (Voice, Brush, System) at the token sizes, in the named fonts | `README.md:36-46`, `tokens.json:122-229` | 0 (fonts), 6 |
| G45 | No design resolution; fixed pixels for a 1152 × 648 window | Design at 1920 × 1080 with a `space-6` (64 px) margin | `README.md:42`, `README.md:56` | 6 |
| G46 | Status tags 【封】【困】【气】 and others | Only the sealed seal (a `cinnabar` stroke through it) is defined | `02-interface.md:31` | 6 (Q13) |
| G47 | Chinese and English on one screen (door labels, the 连招 chain label, menus) | One language per screen | `README.md:44`, `04-voice.md:24` | 6, 8 |

### Menus

| # | Game now | Guideline asks | Source | Phase |
| --- | --- | --- | --- | --- |
| G48 | Run screens are text lists | Screens laid out as `menus/01` to `11` | `menus/` | 8 |
| G49 | Door rarity shown by a glowing colour | Rarity is a count of short `ink` strokes, with the pigment as a second signal | `02-interface.md:47` | 8 (Q20) |
| G50 | No panels | Book-plate panels: an outer rule in `stroke-contour`, an inner rule in `stroke-hair` inset `space-2` | `README.md:58`, `02-interface.md:45` | 8 |
| G51 | The chosen row is yellow with ▶ | A `cinnabar` dot and a `stroke-brush` underline; focus never moves or resizes a row | `README.md:59` | 8 |
| G52 | Technique names in Chinese with English in brackets | English names only, on an English screen | `04-voice.md:24` | 8 (Q21) |
| G53 | No technique ratings | Five lines of up to five brush marks: Power, Stun, Speed, Range, Qi gain | `04-voice.md:30` | 8b (Q22) |
| G54 | No title screen: the game opens straight into the run | A title screen | `menus/01-title.png` | 8 (Q23) |
| G55 | Screens change instantly; floating text fades | Panels cut or wipe in; a stamp lands in 5 to 7 frames; a stroke draws in 12 to 18; nothing fades | `README.md:63-65` | 6, 8 |
| G56 | Colours typed into 10 scripts and 5 shaders | One copy of `tokens.json`; no colour that isn't a token | `README.md:74`, `tokens.json` | 0 onward |

---

## 4. Places where the brand folder disagrees with itself or with the game

The first group I settled by the order in `NOTES.md:19`. The second group needs a decision from you, and each item points to its
question in section 8.

**Settled by the order of authority:**
- The `Gauges` specimen leaves 8 px between Qi beads; `tokens.json:235-238` says `space-1` (4 px). The tokens win.
- Several specimens show English and Chinese together; `NOTES.md:22` says the one-language rule in `04-voice.md` wins.

**Needs your decision (the game's data differs from the guide):**
- `02-interface.md:7` says HP is 100 at the start and 200 at the cap. `game/data/run.csv` has `player_hp` 100 with **no cap**,
  and enemies have 80 to 188 HP, with 300 for the boss. The track length needs a rule (Q16).
- `02-interface.md:10` says 8 beads at the start and 13 at the cap. The game starts the player at 50 Qi (5 beads) with no cap,
  and enemies have 100 (10 beads). The beads will follow the data.
- `02-interface.md:9` gives every fighter a stamina stroke. Since the 2026-12-15 redesign, enemies have no stamina; they have
  the stun gauge (`02-interface.md:13` already covers that).
- `menus/07-reward-choose.png` shows "Max Qi 80 → 100" and "Max Stamina 100 → 110". The game's `qi_up` is 10 and `stamina_up`
  is 20. The screens will show the game's numbers.
- `04-voice.md:20` writes "冲步. You are out." as an English line. That puts Chinese on an English screen, and the move is called
  瞬身术 now. I'll use its English name once you give one (Q21).

---

## 5. Guideline rules I think are wrong for this game

You asked me to say so here rather than work round them quietly. Nothing below is built until you decide.

1. **The wind-up rings** (`03-combat-ink.md:5-20`). Chan's call after playing with them: dropped, so the enemy's movement is the
   only cue (Decisions).
2. **"Keep the upper half of the screen blank"** (`README.md:7`, `01-world.md:37`). I think the rule is right for reading the
   fight, but it collides with two things you approved: the 藏经阁 layout with full-height walls, racks and clerestory windows
   (2026-12-09), and the fight camera at 3.5 m up looking down at the opponent. That camera puts the far wall in the top half of
   every frame. Something has to give (Q6, Q8).
3. **The full-screen inversion for 14 frames** (`03-combat-ink.md:42`, `02-interface.md:51`). Each perfect clash flips the
   whole screen from white to black and back within a quarter of a second. Two or three clashes close together come near the
   usual photosensitivity limit (no more than three full-screen flashes a second). I suggest a
   "reduce flashing" option, and never inverting more than once a second (Q27).
4. **Binary light on 3D figures** (`01-world.md:19`, `01-world.md:28`). This is not wrong, but it costs something. Without
   shading, a fist or foot coming straight at the camera is white on white, separated only by the outline. The guideline answers
   that with line weight and black shapes (phases 2 and 4), so I'll follow it. You should judge the poses in the phase 2
   screenshots before phase 3 goes ahead.

---

## 6. The phases

### Why the order differs from your suggestion

- **Phase 0 is added.** Every later phase needs the copied tokens, the fonts, and a repeatable way to take and check
  screenshots. Building them first, with no visible change, means each later phase's screenshots compare like with like.
- **The plain foot shadow moves into phase 1.** Phase 1 has to remove the shadow maps, because they are the biggest source of
  grey. Without a replacement the fighters would float, and the height of a 纵云梯 jump is read from the shadow. Phase 1 adds a
  plain hard-edged ink pool, and phase 4 gives it the brush edge.
- **The wind-up rings were phase 3,** moved up because the 3D models showed no wind-up at all. Chan played with them and dropped
  them: the movement is the cue. The phase numbers stay as they were, so phase 4 follows phase 2.
- **The inverted page is its own phase (7).** It is a whole-screen effect. It also
  carries the plan for hit marks and trails, which you asked me to plan but not build yet.
- **The menus split in two.** 8a holds the screens whose content already exists in the game. 8b holds the screens that need
  English names, descriptions, ratings and form lists from you.

### What every phase does to check itself

1. `scripts/test.sh` passes (the data check plus all core tests, including the determinism tests in `DashTests` and
   `PlaytestTests`). A phase never touches `src/Shaolin36.Core` or `game/data/*.csv`; `git diff --stat -- src game/data`
   must be empty on its branch.
2. `scripts/smoke.sh` prints `SMOKE OK`, with `GODOT` set to
   `D:\Tools\Godot-dotnet\Godot_v4.7.2-stable_mono_win64_console.exe`.
3. `scripts\fight-shots.bat` (built in phase 0) saves 1920 × 1080 pictures to `docs/visual-update/phase-N/`. They always
   include a paused fight frame, plus every screen the phase changed. The fight is scripted with a fixed seed, so the same frame
   is taken every time.
4. `scripts/frame_check.py` (phase 0) checks each picture and writes a report next to it:
   - **No grey on fighters or the floor:** it counts pixels that aren't a token colour, ignoring the one-pixel anti-aliased
     blend along edges. It looks only inside the fighter and floor areas, which the shot tool finds by rendering the same frame
     again with those parts hidden.
   - **Solid black under about a fifth:** the share of `ink` pixels in the whole frame.
   - **Colour only from tokens, and only on signals:** it renders the frame again with the signals hidden (gauges,
     seals). Any pigment left over is colour in the wrong place. It also reports the pigment share against the 5% budget
     (`README.md:10`).
   - Each check is reported as **passed**, **failed** (with a picture marking where), or **couldn't check**.
5. `scripts/brand_check.py` (phase 0) confirms the project's copy of the tokens still matches `tokens.json`. It also fails if a
   colour literal appears in a game script or shader outside the theme file. The developer tools (pose-shots, hand studio, face
   studio) are left out until you say otherwise (Q25).
6. Things no script can judge: the brush feel, whether a frame "passes for a plate from a paperback", and motion timing. For
   those I'll name exactly what to look at in the game.
7. `docs/playtest.md` gets a short "New in this build" note on what changed and what to look at.

Branch names: `claude/visual-0-groundwork`, `claude/visual-1-base-look`, and so on, one per phase, each cut from the previous
phase once you merge it (base depends on question P3 in section 1).

---

### Phase 0: groundwork (no visible change)

**Files**
- New `game/scripts/Brand.cs`: the one copy of the tokens (both themes' colours, strokes, spacing, radii, type styles, font
  files). Its header names the source, `…\shaolin-36-brand\brand\tokens.json` version 1, and the date it was copied. A second,
  clearly separate section, "Look settings (not from tokens.json)", holds the numbers the guideline doesn't give (thresholds,
  shadow size, pixels per HP and so on), each with a note on where it came from. Shaders get every colour and width from here
  as a uniform, so the shaders themselves hold no colours.
- New `game/scripts/BrandTheme.cs`: builds the Godot `Theme` and font variations (weight, letter spacing, line height) from
  `Brand.cs`.
- New `game/scripts/FightShots.cs` and `scripts/fight-shots.bat`, plus a hook in `game/scripts/Main.cs` for
  `-- --fight-shots <folder>`. This is a developer mode like `--room-shots`: a fixed-seed fight, frozen at set ticks (stance,
  each wind-up cue at 50%, a hit's freeze, a perfect clash, the KO, pause, roaming at the doors, each run screen), rendered
  offscreen at 1920 × 1080, with the mask renders for the checks.
- New `scripts/frame_check.py` (Python with Pillow, already installed; numpy isn't, so it won't need it) and
  `scripts/brand_check.py`.
- `scripts/test.sh`: add the colour-literal part of `brand_check.py` (it needs no brand folder, so it also works on CI), if you
  agree (Q28).
- `docs/art-direction.md`: record the brand guideline as the new direction once you confirm Q1.
- Fonts in `game/art/fonts/`, if you provide them (section 9).

**What you will see:** the game looks and plays exactly as now. `docs/visual-update/phase-0/` holds "before" pictures of today's
look, with their check reports, which will fail on purpose: they are the baseline.

**How I verify:** test.sh, smoke.sh, the drift check passes, and the shots tool produces the same picture twice in a row.

**Risks:** Godot can't render in headless mode, so the shots need a window on this machine. That has worked before for
pose-shots and room-shots.

### Phase 1: base look (paper, flat white figures, binary light, no grey)

**Files:** `Arena.cs` (background `paper`; ambient light and sun shadows off; the plain floor in paper with hair lines; the playtest
text switched to `ink` so it can be read on paper, as a stopgap until phase 6; the stick figures stay coloured until phase 3,
because they are the only wind-up signal before then), `ArenaFeel.cs` (no point-light flash; sparks per Q10),
`ArenaRun.cs` (no glow on doors and pads), `art/shaders/ink.gdshaderinc` (no light step and no rim: each texture tone becomes
`paper` or `ink` by one threshold), `ink_outline.gdshader` (colour from `Brand.cs`), `ink_room.gdshader` and `ChamberRoom.cs`
(each surface is `paper` or `ink`; the shade side, slab tones, wall greying, window light, grain and point-light branch are
removed), `FighterModel.cs` (each model's threshold from `Brand.cs`), new `game/scripts/FootShadow.cs` with
`art/shaders/ink_shadow.gdshader` (a plain hard-edged `ink` pool under each fighter, shrinking as they rise), and `RoomShots.cs`
(its background and light from `Brand.cs`).

**What you will see:** the whole page is warm paper-white. The fighters are flat white with black only where their paintings
are darkest, the room is white shapes with black lines, there are no grey shadows, no window light and no coloured flashes, and
each fighter stands on a small black pool. The HUD text is dark.

**How I verify:** the standard checks. "No grey on fighters or floor" should pass. The black share and the colour checks may
still fail (the racks are black until phase 5, and the HUD's colours remain until phase 6), and the report will say so.

**Risks:**
- Thresholding paintings that were made with grey washes can leave black blotches (the hero's robe strips are the worst case)
  or lose detail like scars. One threshold per model can be tuned, but painted masks are the clean answer (Q2).
- Without shading, poses read only by outline until phase 2. Expect phase 1 to look flat.
- Frame time should improve: no shadow maps.

### Phase 2: line

**Files:** `ink_outline.gdshader` and `FighterModel.cs` (the contour is `stroke-figure` scaled by window height ÷ 1080 and never
under 1 px, so it is the same on screen at any distance; a slight swell along the line; the head's 0.84 per Q4),
`ink_lines.gdshader` (widths based on 1080 lines: detail `stroke-hair`, outer edges `stroke-line`; line colour per depth, `ink`
or `ink-pale`), `ChamberRoom.cs` (tags far pieces), and for fold lines on the fighters (Q5) a fighter version of the line pass
at `stroke-line`.

**What you will see:** every fighter has an even, heavier black outline that stays the same thickness when they walk to the back
of the room. Room lines are thinner and cleaner. If Q5 is yes, the fighters get a few thin interior lines.

**How I verify:** the standard checks, plus a measured line width on a fighter placed near, at the middle and far (the report
lists the pixel widths), at 1920 × 1080 and 1280 × 720.

**Risks:** an inverted-hull outline can split at hard edges or poke through close to the camera. The fighters' shader is
"unlit", and unlit materials may not write the surface-direction (normal) buffer that a line pass reads; if so, the fighter
shader needs a small change to write it. A second line pass costs frame time on the UHD 620; I'll measure it like the room's.

### Phase 3: wind-up rings (dropped)

Built, playtested and dropped on 2026-12-20: the enemy's movement is the only cue (Decisions). The stick figures' plain look and
the outlined reach wedge moved into phase 4.

### Phase 4: fighters and shadows

**Files:** `FighterModel.cs` and the ink shader (black shapes per model, by threshold: Q2), `Brand.cs` (each model's settings),
`FootShadow.cs` and `ink_shadow.gdshader` (the ragged brush edge, made in the shader); from phase 3's work, `Mannequin.cs` (plain
paper and ink) and `Arena.cs` (the outlined reach wedge, the debug colours behind F10); `FightShots.cs` (the line-up and the
wind-up scenes) and `frame_check.py` (the two checks below).

**What you will see:** the hero in paper skin, a flat grey robe and one black sash; the easy enemy mostly black, the medium mostly
white, the boss a mix (Q3). The pool under each fighter has a ragged brush edge. Nothing warns of an attack but the body.

**How I verify:** the standard checks, plus the share of black on each fighter in the line-up, and the biggest joined black shapes:
a fighter's should be the largest on screen (`README.md:9`). The five kinds of wind-up, filmed on all three enemy types.

**Risks:** an opponent dressed mostly black merges with the black doorways behind them (phase 5 has to keep doorways away from
where they stand) and with their own foot pool. The boss's white beard and robe need their own choice. Your grey-iris and
back-of-head rulings change (Q1).

### Phase 5: arena

**Skipped (Chan, 2026-12-21).** Built and shown on `claude/visual-5-arena` (never merge it); Chan wasn't happy with the
room and will research its look themselves. The room stays as phase 4 left it. See the phase notes.

**Files:** `ChamberRoom.cs`, `ink_room.gdshader`, `ink_lines.gdshader`, and far scenery in `game/art/room/far/` if Q7 is yes and
you provide it.

**What the wind-ups need from it:** the enemy's arms are the player's warning, so what stands behind an opponent's head and arms
has to be quiet: thin, pale or empty, with no black there.

**What you will see:** the floor is one regular flagstone pattern in hair lines, with black only in the shadows and on the
floor's edge. Racks, pillars and railings are line drawings on paper with sparse books. Solid black is only in doorways and under
beams, away from where the fighters stand. The top of the frame is mostly empty paper (how empty depends on Q6 and Q8). If Q7
is yes, one or two far things (a pine, a far roof) in pale ink.

**How I verify:** the standard checks, plus the black share in the top half alone. Shots from the same spots as
`art-source/checks/20261210_chamber_ink` for before and after.

**Risks:** it reverses parts of the room you approved on 2026-12-09 and 2026-12-10. The camera cut-away has to keep working
when pieces are rebuilt.

### Phase 6: HUD

**Built 2026-12-21 on `claude/visual-6-hud`, with the Qi-in-icons change; see "Phase 6" under Phase notes. Round 2 the same day: the slowdown fixed, and the gauges bigger on paper bands (Chan).**

**Files:** new `game/scripts/Hud/` (`Gauges.cs`, `SkillSeals.cs`, `Glyphs.cs`, `HudRoot.cs`), `Arena.cs` (the playtest text
moves to a debug layer, per Q12), `Controls.cs` (remembers the last device used, for glyphs), `game/project.godot` (design size
1920 × 1080, interface scaled to the window), `BrandTheme.cs`, the fonts.

**What you will see:** top left, your health as a red brush stroke on a hair-thin track, whose dry end shows the damage you just
took and wears away; a thin green stamina stroke under it, hollow while exhausted; and blue Qi beads with the next one filling
from the bottom. Top right is the same, mirrored, with the opponent's name and rank, and their stun gauge as a thin gold stroke
instead of stamina. Along the left edge or the bottom (Q18), the eight seals with their category characters and button glyphs,
cut (black) when ready, plain when you can't afford them, struck through in red when sealed. Nothing in the middle of the screen.
Event lines in the game's voice. The old text behind a debug key
(with it the line that names what the opponent's brain is about to do). Nothing on the HUD announces an attack.

**How I verify:** shots at full, half and low HP; during recent damage; while exhausted; with a bead half filled; with a sealed
seal; with the Qi version ready; on keyboard and on a pad. Colour check: pigment only in gauges and seals. Text sizes checked
against the floors (`sys-caption` 14 px, `text-body` 20 px) in code.

**Risks:** you lose the numbers and state text you tune with unless the debug key keeps them (Q12). Status effects other than
sealing have no design yet (Q13). Changing the design size moves every old text line.

### Phase 7: the inverted page (perfect clash, KO, pause, defeat)

**Built 2026-12-21 on `claude/visual-7-invert`; see "Phase 7" under Phase notes, and Q37 and Q38.**

**Files:** new `art/shaders/ink_invert.gdshader` (a whole-screen pass that turns each paper-theme colour into its Ink-theme
value from `tokens.json`: paper to `#100f0d`, ink to `#f5f1e8`, each pigment to its Ink value), `Arena.cs` and `ArenaFeel.cs`
(switched on for the clock's freeze on `perfect_clash` (14 frames) and `ko` (20 frames), while paused, and on the defeat
screen; the HUD switches to its Ink colours rather than being inverted as pixels), `Brand.cs`.

**What you will see:** on a perfect clash, the whole picture becomes white line on black for the freeze, with a hard cut in and a
hard cut out. The same for the KO freeze, before the slowdown. Pausing shows the frozen fight inverted under the pause menu (the
menu itself is restyled in phase 8).

**How I verify:** shots during each freeze and while paused, checked against the Ink theme's colours.

**Risks:** the photosensitivity point (section 5, item 3). Anti-aliased edges inverted pixel by pixel may show a thin fringe.
`stun_break` also freezes, and the guideline doesn't say whether it inverts (Q15).

### Phase 8a: menus whose content exists

**Built 2026-12-22 on `claude/visual-8a-menus`, with the title brought forward from 8b (the opening theme); see "Phase 8a"
under Phase notes.**

Screens: the chamber card before a fight (from the `ChamberCard` specimen; today the run's "Fight" screen), rewards (choose and
confirm, `menus/07`, `08`), door labels while roaming (rarity marks), defeat and victory, and the pause menu (`menus/09`) with
Resume, Techniques and Abandon Run. English only.

**Files:** new `game/scripts/Menus/` (plates, rows, focus mark, buttons with glyphs, the bagua with seals), `ArenaRun.cs` (run
screens moved onto the new menus), `Arena.cs` (pause), and Godot's translation file `game/text/strings.csv` (a key, en, and later
zh, so the language can be switched later; this is not in `game/data`).

**What you will see:** the run's screens as in the renders: paper pages with book-plate panels, a red dot and a brush underline on
the chosen row, glyphs on the buttons, and the pause screen on the black Ink page with the bagua.

**How I verify:** a shot of each screen next to its render in `menus/`, plus the colour and text-size checks.

**Risks:** the reward confirm step (`menus/08`) is a new step in the flow; it is screen-side only (the run core is unchanged).

### Phase 8b: menus that need content from you

Screens: the title (`menus/01`), the run's opening (`menus/02`), the new technique scroll (`menus/03`), choosing its button
(`menus/04` to `06`), and the command list (`menus/10`, `11`). They need English technique names, a description for each, the
five ratings, form names and inputs, opponent names, and a decision on the title's missing parts (Q21 to Q24).

---

## 7. Hit marks and strike trails: planned, not built

Nothing here is built until you say so.

- **Impact marks** (`03-combat-ink.md:31-46`): one mark per feel-sheet event, sized from that row's `spark` value in
  centimetres (so `feel.csv` tunes the picture, and its values stay untouched). A small `ink` burst with 3 to 5 droplets for
  `hit`; 6 to 8 along the strike's direction for `heavy_hit` and `throw`; the heavy burst for `empowered_hit`;
  a burst cut flat on the defender's side for `armor_hit`; two or three hair arcs for `block`; a hollow burst for
  `perfect_parry`; two crossing strokes for the clashes. The guide's marks for `grab`, `grab_break` and `energy_cancel` are only
  rings, so they need another shape (Q36). Droplets fly in a 120° cone (`:53`), capped at 5,
  8 and 12 for a KO (`:54`), covering at most 3% of the screen (10% for a KO, `:55`). The mark is complete on the first frozen
  frame (`:52`), shrinks or breaks into bristles (never fades, `:57`), and is gone within 20 frames (`:56`).
- **Trails** (`03-combat-ink.md:22-27`): one per strike along the striking hand's or foot's path (from the pose's hand and foot
  points), tapering from nothing to full width: two or three hairlines for light, a thin brush arc for medium, a `stroke-brush`
  arc splitting into bristles for heavy. It lives 8 to 12 frames after the hit frames and breaks up from the tail. It is clipped
  behind both figures, so it never crosses a head.
- **Just dodge** (`03-combat-ink.md:44`): an outline-only afterimage of the dodger for the half-second slowdown.
- **Not covered by the guideline** (questions when we get there): `wall`, `land` and `stun_break` have no mark in the table.
- **Files when built:** new `game/scripts/InkMarks.cs` and `StrikeTrail.cs`, shaders in `game/art/shaders/`, shapes in
  `game/art/fx/` (section 9), replacing `SpawnSpark` in `ArenaFeel.cs`.

---

## 8. Open questions

The numbers match the ones used earlier in this plan, so they are grouped by phase rather than in order. Each question has my
suggestion in **bold** so you can just answer "as suggested". Where a question blocks only part of a phase,
the rest of that phase goes ahead.

### Direction (needed before phase 1)

- **Q1.** Does the brand folder replace the earlier rulings in `docs/art-direction.md`: the grey robe, the grey washes, the
  yellow/orange/red tells by weight, the grey iris and the dark back of the head? **Yes; I record it there in phase 0.**
- **Q2.** How do the fighters' paintings become pure black and white? (a) One threshold per model on the existing paintings: no
  new art, but grey washes may turn into blotches. (b) You paint a black-and-white mask for each model. **(a) now, (b) later for
  any model that looks wrong.**
- **Q3.** Which way round is the balance, and what are the black shapes? **The hero mostly paper (the sash and the leg wraps or
  trousers black); every opponent mostly black (robe black, skin paper).** And the boss, with its white beard and robe?
- **Q30.** `01-world.md:50` says "unlit white materials with a two-step threshold". I read the threshold as applying to each
  painting's own tones, not to the light (a light threshold would put a black shadow side on every body, which `01-world.md:19`
  forbids). **Is that your meaning?**

### Line and fighters (phases 2 and 4)

- **Q4.** The head's outline at 0.84 (your pick) or the same `stroke-figure` as the body, as `01-world.md:15` asks? **The same as
  the body.**
- **Q5.** Interior fold lines: drawn by a new line pass over the fighters at `stroke-line`, or only the lines already painted in
  the textures? **Try the line pass and judge it in the phase 2 pictures.**

### Arena and camera (phase 5)

- **Q6.** The room against "top half empty": (a) keep your approved layout but draw it as thin line on paper, or (b) lower the
  walls and racks and drop the clerestory windows and lanterns? **(a) first, then judge.**
- **Q7.** The chamber is closed, so it has no far depth. Add one or two far things (a pine, a far roof) seen through the
  clerestory or over a lower wall, in `ink-pale`, or accept two depths indoors? Far scenery needs art from you (section 9).
  **Two depths for now.**
- **Q8.** Keep the fight camera as it is (3.5 m up, 4.4 m back), knowing it shows the far wall in the top half? **Keep it; the
  camera is part of the feel you tuned.**

### Combat signals (phases 1, 3, 7)

- **Q9.** (Ring weights: no longer applies, the rings were dropped.)
- **Q10.** Until the ink marks are built, what do hits show? (a) today's coloured sparks, which break the colour rule; (b) the
  same sparks in `ink`, without the light flash; (c) nothing. **(b).**
- **Q11.** The stick figures' state colours (recovery blue, stagger purple and so on) and the colour legend: remove them in phase 3,
  or keep them behind a debug key that starts off? **Debug key, off by default.**
- **Q15.** The stun gauge: when it empties, how is the 3 s of dizzy shown (the guideline is silent)? And does `stun_break`'s
  freeze invert the page like a perfect clash? **The gold stroke empties and refills over the dizzy time; no inversion.**
- **Q27.** A "reduce flashing" option, and at most one inversion per second? **Yes to both.**

### HUD (phase 6)

- **Q12.** The playtest text (state, frame counters, the brain's intent, distance, tick, help and pad lines) and the floating
  text: move them behind one debug key, off by default? Which key? **F9, off by default; F2 floating text off by default.**
- **Q13.** Status effects other than sealing (封内, 禁擒, 困, 石, 弱, 破, and the buffs 气, 金刚, 疾): how should they show? The
  guideline only covers a sealed seal. **Strike through the affected category's seals for 封, 封内 and 禁擒; the others need a
  design from you.**
- **Q14.** The combo chain counter (1 › 2 › 3 and "N hits"): keep it, and how should it look? It sits at the right edge today.
- **Q16.** Pixels per HP, and a limit: the `Gauges` specimen implies about 2.6 px per HP (260 px for 100). The boss's 300 HP would
  be 780 px, which runs past the middle of the screen, and your HP has no cap. **2.6 px per HP up to a 720 px track (about
  277 HP); past that, both tracks scale down together so the longer one stays 720 px and clear of the middle.**
- **Q17.** Labels beside the gauges (HP, STAMINA, QI in `sys-label`) as in the specimen, or none? **Labels in English.**
- **Q18.** The seals along the left edge or along the bottom (`README.md:57` allows both)? **The bottom.**
- **Q19.** Which glyph sets now? The game reads pads by Xbox layout but labels slots □ △ ○ ✕. **Keyboard and PlayStation now;
  Xbox and Steam Deck later.**

### Menus and words (phase 8)

- **Q20.** Door rarity: the game has Common, Uncommon, Rare and Boss, plus chamber 1's "new move" doors. The guide has common,
  uncommon, rare and super rare. Is Boss the super rare (4 `gamboge` strokes)? What do the "new move" doors get?
- **Q21.** English names: every technique (LuoHan Fist, Iron Palm, and the rest), the door kinds, opponents' personal names
  (like "Elder Xuán Yi"; the game has none), and the mini boss's rank. Do you write them, or shall I draft a list for your
  approval?
- **Q22.** Technique ratings (Power, Stun, Speed, Range, Qi gain, 0 to 5 marks): worked out from the data (for example from
  `docs/move stats.xlsx`), or written by you?
- **Q23.** Title screen: the game has no save (so no "Continue"), no Options and no Credits. Show only "New Run" and "Quit"? The
  run-opening picture (`menus/02`) shows the monk seated; there is no seated pose, and adding one changes `poses.csv`. Skip it,
  or use the stance? Is the reward confirm step (`menus/08`) wanted?
- **Q24.** The English verdict words (`04-voice.md:7` says one word, but not which), and the one-line description of each
  opponent for the chamber card.
- **Q25.** The practice arena's pause menu (switching moves, picking the opponent), the F-key toggles, the hand and face
  studios, and pose-shots: restyle them, or leave them as developer tools? **Leave them.**
- **Q26.** The handheld rule (`README.md:42`: on 1280 × 800, scale so the type floors hold): now or later? **Later.**

### Process

- **Q28.** Add the colour-literal check to `scripts/test.sh` so it runs on every test and on CI? **Yes.**
- **Q29.** May I copy the brush shapes from the specimens' inline SVG (the health stroke and its dry end, the
  ink marks) into the project? And is `docs/Shaolin 36 menus.html` (untracked in the repo, 1.3 MB) the source of the menu
  renders, so I may take the bagua's brush trigrams and the rating marks from it? **Yes to both would save you drawing them.**
- **Q36.** (For when the hit marks are built, not now.) With no rings, what marks a grab, a grab broken and an energy break, and does
  a Qi strike or a perfect parry still carry `gamboge` anywhere in its burst? These land with the hit, so they don't warn of
  anything. **I'd draw two or three options when we get there.**

### The inverted page (phase 7)

- **Q37.** Reduce flashing has no home in the guideline: there is no settings screen, and the pause menu in `menus/09` has only
  Resume, Techniques and Abandon Run. Where should it live, and should a new player be asked before the first fight?
  **For now F11, saved between launches and shown on the pause screens; in phase 8, a fourth row on the pause menu, and one
  line on the title screen's first launch.**
- **Q38.** The KO has no freeze in today's game (it goes straight into its slowdown). The page inverts for its first 20 frames,
  a third of a second. Keep that, invert for the whole slowdown (about a second), or give the KO a real 20-frame freeze before
  the slowdown, as the guideline pictures it (a feel change)? **Keep the 20 frames; look at it in play first.**

- Also section 1: P1 (commit the gameplay work), P2 (the 2 failing tests), P3 (the PR base and `gh`).

---

## 9. Assets I need that you haven't provided

Nothing here will be made up. Until an asset arrives, its part of a phase waits.

| Asset | Needed by | Put it in |
| --- | --- | --- |
| **Fonts** (all SIL OFL, `NOTES.md:25`): Source Serif 4 (variable, with weights 400 to 900), Source Sans 3 (variable, 400 to 600), Ma Shan Zheng Regular. Later, for Chinese screens: Noto Serif SC and Noto Sans SC. Include each font's `OFL.txt`. **Still needed:** phase 6 runs on the system fallbacks in `Brand.cs` (on this Windows 11 machine: KaiTi for the seals, Noto Serif SC for the event line, Noto Sans SC for labels; another machine may pick others), which change the look until the real fonts arrive. | Phase 6 (seals, gauges), phase 8 | `game/art/fonts/` |
| **Brush shapes:** the health stroke and its dry bristle end, the stamina stroke, the rating mark, the bagua's trigram bars, the focus underline. These come from the specimens or `menus.html` if Q29 is yes, otherwise as SVG from you. **Phase 6:** the health stroke, its dry end and the stamina stroke are copied from the Gauges specimen into code (Q29 yes); nothing needed. | Phases 6, 8 | `game/art/ui/brush/` |
| **Button glyphs**, one set per device (PlayStation now; Xbox, keyboard and Steam Deck later), as SVG. Or permission to draw the simple ones (ring, □ △ ○ ✕, a box with L1 to R2) in code from the tokens. **Phase 6:** drawn in code from the SkillSeal specimen (Q29), keyboard and PlayStation (Q19); SVGs only if you want other shapes. | Phase 6 | `game/art/ui/glyphs/<device>/` |
| **The cinnabar seal** for the title and the KO verdict (its two characters are provisional, `README.md:50`), as SVG. Or permission to set it in Ma Shan Zheng inside a `radius-seal` square. | Phases 7, 8 | `game/art/ui/seal/` |
| **Black-and-white masks**, one per model, the same size as its tone texture (only if Q2 is (b)). | Phase 4 | `game/art/characters/<model>/<model>_mask.png`, source in `art-source/` |
| **The foot shadow's ragged edge** as a picture, or permission to make the edge in the shader from noise. | Phase 4 | `game/art/fx/foot_shadow.png` |
| **Far scenery** (a pine, a far roof or pavilion), as a model or a flat drawing (only if Q7 is yes). | Phase 5 | `game/art/room/far/` |
| **Technique illustrations** for the new technique scroll (none exist yet, `NOTES.md:24`). Until then, the empty plate as in the render. | Phase 8b | `game/art/ui/techniques/<technique_id>.png` |
| **Title art** (the seated monk in `menus/01`), or a seated pose (which changes `poses.csv`). | Phase 8b | `game/art/ui/title/` |
| **Ink marks and trails** (bursts, droplets, bristle tails), when you say go. From the `InkMarks` specimen if Q29 is yes. | Later | `game/art/fx/` |
| **Words** (not art): English names, descriptions, ratings, form lists, opponent names, verdict words (Q21 to Q24). | Phase 8 | `game/text/strings.csv` |

---

## 10. What happens next

1. You answer what you can in sections 1 and 8, and approve or change this plan.
2. I start phase 0 on its own branch, run the checks, take the "before" pictures, tell you exactly what to look at, and stop.
3. After your "go", the next phase, one at a time.
