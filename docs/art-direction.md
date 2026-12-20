# Shaolin 36: art direction

<!-- The art bible (method: .claude/skills/shaolin-art-direction). Started 7 Dec 2026 from Chan's messages. Rules here are decided; anything undecided is under Open questions. Read the Rulings before proposing anything. -->

**Status (7 Dec 2026):** draft. Chan has set the style, colours, hero and story. **The direction (A, B or C below) is not picked yet.**

**Since 19 Dec 2026 the brand guideline leads.** Chan's brand folder (`D:\Shaolin 36 pose reference\shaolin-36-brand\brand`:
`NOTES.md`, `README.md`, `guides/`, `tokens.json`, `menus/`) replaces the earlier rulings below wherever they differ: no grey on
fighters, the floor or the interface; colour only on signals and symbols. Two exceptions, Chan's: **an attack is announced only by
the enemy's own movement** (20 Dec 2026: no rings, tell colours, glows, icons or words; see the Rulings), and the hero's robe stays grey, as one flat mid grey (`Brand.HeroRobeGrey`). How the game
gets there, phase by phase, with Chan's decisions: `docs/visual-update-plan.md`. The tokens live in `game/scripts/Brand.cs`.

## Chan's vision, in Chan's words

(Quoted from Chan's messages of 7 Dec 2026, typos fixed.)

**Style.** "The art style would be more stylized. I want it to follow the 金庸 wuxia novel's illustration made by 姜云行, and capture a Chinese wuxia 2D illustration feel." "These illustrations are classic 金庸 illustration and they are clean, recognizable, and well represent the story style and theme."

The review Chan quoted: 姜云行擅长工笔，金庸曾表示姜云行在笔法上偏好工笔白描，讲究留白，喜好把重心放在图案中上部，曾夸他笔下的男子，"或冲逸不羁、或狷狂恣意、或恭肃鄙野"，女子则"身影袅娜，长发如云，人物表情衣饰精工完备"，不一而足。就连画间的衣带褶皱、花鸟山石也"气韵流畅"，是中国传统绘画技巧对古今武侠小说人物形象几乎完美的展示，也上最让国人熟悉的插画风格。

**Colour.** "I want the game background, environment, and characters to be mostly in black, white, and gray, which also follow 姜云行 illustration art color as well as a Chinese 水墨 painting style, but yes the attack warning colors will be bright colored. I am thinking light attack is yellow, medium attack is orange, and heavy attack is red. Not only the warning colors, but also on the VFX for punch or kick's trajectory arc." "Crimson red is ok but may need to be more bright and warning-alerting red color. I am thinking eventually the real game's actual impact flare and spark can be like ink splash or dots so to enhance the Chinese painting aesthetic."

**The hero.** "He is a monk that is seeking revenge. His monk name is 智诛, which is a word play on spider 蜘蛛. On his back there's a 阴阳八卦 tattoo, which will later be incorporated into gameplay. The 8 八卦 logo will represent the 8 buttons, and once player learn a new move, it will be embedded on the character's back magically, visually showing the move he currently possesses." "My main character upper body is naked, lower body is a messy broke monk robe, and it does have quite some long flowing robes. Will see if I need to modify and simplify the effect later once we start." "The main character default outfit is a gray monk robe, but I want to add some mechanics that the robe may change to bright white or dark black color, that will be discussed in future."

**The world and story.** "The entire game will be set in a Shaolin 藏经阁, the fight take place mostly indoors. In this setting, the 藏经阁 is where all Shaolin wushu art and scriptures are recorded and hidden, but it also serves as a prison of trial and ritual. Not only the monks of Shaolin, but legendary martial artists of other factions are lured and trapped in the 藏经阁 that became a maze of arenas, and they must keep fighting and defeat other opponents to proceed to the next chamber and escape. We won't reveal the reason the Shaolin are doing this yet, but the main character had his parents killed by a monk who is now hiding deep within the 藏经阁, so he purposely entered as a Shaolin disciple, committed a crime, and was thrown into the 藏经阁 for a never-ending hellish battle royale. In the game, those who are defeated in a fight within the 藏经阁 are not dead, but instead will be eliminated of all their kung fu, qi and 内功, and have to start fresh from the bottom again. This is the foundation of the roguelike gameplay."

**Tone.** "I intend for the world and settings to be serious, hardcore, and dark, but depending on how well I generate the models, I may compromise with a more cartoon-anime simple theme, and tune down the story."

**The spider.** "You are correct on the spider 8 legs and eight trigrams + eight buttons relation. I also want to incorporate the 蜘蛛丝救度地狱罪人，因一念自私而断 classic story in the plot and ending somehow, so the spider theme and design can be subtly incorporated in the game, like cobwebs in chambers and the 藏经阁 maze is like a spider web. I am still polishing the story, so can leave it for later."

## The idea in one paragraph

Shaolin 36 is a 金庸 illustration come alive: ink on paper, black, white and grey, where **the only colour on screen is danger**. A strike's warning and its trail are lit in yellow, orange or red; everything else is ink. The 藏经阁 is the most ordered place in Shaolin, carved timber, stone, scripture shelves, drawn with clean 工笔 lines, and also a prison: a maze of chambers spun like a web, with cobwebs gathering in its corners. The people trapped inside are rough against that order: torn cloth, scars, ink splashed where blows land. 智诛 is the roughest of all, half naked, his robe in rags, and the cleanest thing about him is the 阴阳八卦 on his back. Its eight trigrams are his eight legs and the player's eight buttons, filling with ink as he learns moves, until he reaches the man who killed his parents. The player should feel trapped and hunted, and each won chamber should feel like a line of ink added to the page.

## What the references show

Chan's folder: `D:\Shaolin 36 pose reference\插画reference\`. Six 姜云行 illustrations for 金庸's novels, Chan's concept sheet of 智诛, and the bagua button picture.

| File | Shows | Take from it |
|---|---|---|
| `093d8fd35368fc86750f54662eadc600.jpg` | an old master in a hall, sleeve flying, pointing a finger strike | **indoor architecture**: lattice doors, pillars, hanging scrolls, a tiled floor in a few lines |
| `ae936bd34cbebfdbfa7fbe74425a8f0c.jpg` | a young man in a rock corridor with writing on the walls and cobwebs | **the 藏经阁 maze mood**: cobwebs, carved script, solid black recesses |
| `641.jpeg` | a fighter leaps over a monk swinging a staff; rows of monks watching | crowds drawn small and light; cloth trailing the motion |
| `reference illus 1.jpeg` | a rooftop fight; a woman leaps with iron hooks | **solid black shadow shapes** with no grey; a tiled roof in line |
| `unnamed.jpg` | a whip fighter against a high kick, the whip's path drawn as a few clean arcs | **strike trails**: motion drawn as a few confident lines |
| `w700d1q75cms (1).jpg` | a couple walking among rocks and pines with a great eagle | rocks and pines as line and black; 留白 sky |
| `Shaolin 36 main character concept 2.png` | 智诛, front, left side and back T-pose sheet | the hero's design (below) |
| `Hailuo_Image_Change the reference image_s b_586032038420262922.jpg` | the bagua with a button on each trigram | the tattoo as the move layout |

What 姜云行's pages have in common (the checkable part):
- **Line:** clean, unbroken outlines, heavier on the outer contour, fine lines for cloth folds (工笔白描). No sketchy hatching.
- **Black:** solid black areas (hair, belts, shoes, collars, deep shadows in rocks and recesses), never a grey gradient. The greys in Chan's concept sheet are Chan's addition, not 姜云行's.
- **留白:** most of the page is white. Detail gathers around the figures and fades out towards the edges. The ground is a few strokes.
- **Cloth:** long hems and sleeves trail behind the motion, so the follow-through is drawn.
- **Weight:** the figures sit in the upper middle of the frame (the review's 重心放在图案中上部).

## The three directions (pick one)

All three are 姜云行 ink in black, white and grey with coloured tells. They differ in how far the ink goes, and in what it costs on this laptop.

| | **A. 白描 Line** | **B. 水墨 Wash** | **C. 浓墨 Dark ink** |
|---|---|---|---|
| Made of | clean outlines (thick outside, fine folds), flat white surfaces, solid black areas, at most one grey; white 留白 backgrounds with detail only near the fighters | the same lines plus soft grey washes that pool in shadows and fade into the paper; brush texture in the shadows; rice-paper grain; the far chambers fade into white mist | lines and large solid blacks; the 藏经阁 sunk in darkness, lit by oil lamps and candles in pools of light; white used sparingly |
| In 3D | a two-tone toon shader plus an outline | a 3-4 tone shader with brush-stroke shadow textures, a paper overlay and soft edges | a hard light/shadow split with real lamp lights and shadows |
| The feel | the 姜云行 page come alive: crisp, classical, the calm before violence | painterly and alive, closest to Chan's concept sheet | dread, a prison, revenge; the tells glow like warnings in the dark |
| References | Chan's six 姜云行 illustrations; Chinese 连环画 picture-story books; *Sable* (Shedworks, 2021) for line-and-flat 3D; *MadWorld* (PlatinumGames, 2009) for black and white with one warning colour | Chan's concept sheet; 《山水情》 (Shanghai Animation Film Studio, 1988) ink-wash animation; *Phantom Blade Zero*'s ink-wash maps and ink effects; *Shenzhou Saga*'s ink-wash look | the cobweb corridor and the rooftop fight's black shadows in Chan's folder; *Sin City* (2005) for black and white with selective colour; 《刺客聂隐娘》 (2015) for candle-lit interiors and stillness |
| For | truest to the references; the tells stand out most on white; the cheapest on the laptop | the most "Chinese painting"; ink-splash hits fit naturally; matches the robe's grey washes | fits the hardcore revenge story and the prison best; the most dramatic tells |
| Against | can look flat, or like a cheap cel shade, if the lines are poor; the concept's grey robe washes go flat | greys can muddy the read in a fast fight; the paper and wash screen effects cost frame time on the UHD 620 | darkness hides poses, and the game lives on reading them; real lights and shadows are the most expensive choice here; gives up the white paper that defines 姜云行 |

**Claude's lean (Chan decides):** A for the fighters, because the game is about reading poses and tells, and white paper reads best. Use the dials to borrow from the others: B's ink splashes for hits, and C's lamp-lit darkness for the deeper chambers as the story darkens.

Picked: (letter, date, Chan's words)

## Rules that hold whatever the pick (decided)

1. **Ink only.** Backgrounds, environments, characters and props are black, white and grey. No other colour without asking Chan. The exceptions are the tells, the defence sparks (until the ink-splash pass) and the interface.
2. **The tells are the only strong colours:** light = yellow, medium = orange, heavy = a bright alarm red (brighter than today's crimson), energy = violet, grab = orange flashing white. The arc a punch or kick traces takes its move's tell colour. Test every tell on the hero's costume, in every chamber's light, from both fighters' cameras.
3. **Hits are ink:** the final impact flares and sparks are ink splashes or ink dots (built in the effects pass).
4. **Chinese, and Shaolin's 藏经阁:** carved timber, stone, scripture shelves and cases, lattice doors, hanging scrolls, lamps and candles (see the reference table). Nothing Japanese, Tibetan, Thai or "generic Asian". The 阴阳八卦 (a Daoist sign on a Shaolin monk) and the spider-thread story are deliberate choices of Chan's, not mistakes to fix.
5. **The hero, 智诛:** bald; upper body bare, with X-shaped scars and one long slash across the chest; a torn grey monk-robe skirt with long ragged strips; a wrapped sash; leg wraps; bare feet; the 阴阳八卦 tattoo on the back. Strong, not bulky. Built in two parts: a base body in short grey trousers (the strips must never join the legs, or kicks stretch them) and the ragged strips as separate swinging pieces hung from the sash.
6. **Player against opponent:** the player is half naked and every opponent is fully clothed, so the shape tells them apart. Until opponents get models, they stay stick figures.
7. **Proportions match the stick figure,** because the approved poses were solved for it: hips 0.96 m, shoulders 1.48 m, hand centres 0.78 m out from the middle in the T-pose, head top about 1.79 m (`game/scripts/Mannequin.cs`).
8. **The tattoo is its own layer,** with its eight trigrams addressable one at a time, so a learned move can appear on his back. It is drawn clean, not copied from the generator's texture.
9. **Budget:** hero about 10-15k triangles, one material, a 1K texture; enemies later about 6-10k. Screen effects (outline, paper, wash) are measured first, because they cost more than triangles on the UHD 620.
10. **Judge it in the game:** in our renderer, from the lock-on camera, in every state (idle, each tell, the strike, hit, down, dizzy, a grab, the win). Never judge by the generator's pictures.

Rules for the picked direction: (written after the pick: line weights, the grey levels allowed, black fill rules, paper and wash strength, lighting, numbers a check enforces).

## Dials

Each part of the look turns separately, so "less wash" is one dial, not a new direction.

| Dial | Today | Picked |
|---|---|---|
| Outline (thickness, inside lines) | none (stick figures) | |
| Shading (flat, tones, wash) | default lit | |
| Black fill (how much solid black) | none | |
| Paper (grain, edges, mist) | none | |
| Effects (ink splash size and count, trail style) | coloured flashes and sparks | |
| Environment (detail, darkness by chamber) | the test chamber in ink paint (F7: its grey blocks), after Chan's two sketches | |
| Light and grade | one default light | |
| Interface | today's HUD | |

## Motifs

- **The spider (Chan, 7 Dec 2026):** 智诛 / 蜘蛛; eight legs = eight trigrams = eight buttons; the 藏经阁 maze as a web; cobwebs in the chambers. Keep it subtle. The spider-thread story belongs in the plot and ending; Chan is still writing it.
- **Ink filling the page:** moves learned appear on his back; ink splashes where blows land.
- **Losing everything:** the defeated lose all their kung fu, qi and 内功 (the roguelike loop). A natural picture for it is ink washing off the back. That's an idea for Chan, not a rule.

## Budget

Baseline: measure today's stick-figure duel on this laptop before the model lands. Every look change then reports its cost against that baseline, worst frames included. The lowest quality setting stays today's picture.

## Kept as they are (don't "improve")

- Frame data, rhythm and Chan's approved poses. Chan keeps adding real Shaolin and Chinese martial-arts references.
- The meanings of the wind-up colours.
- Opponents as stick figures until Chan says otherwise.

## Open questions (undecided; never inside a rule)

- **The direction:** A, B or C.
- **Heavy red's exact shade:** brighter than the crimson, set against the grey world once it exists. The KO spark is red too; it probably becomes an ink splash.
- **The robe strips:** settled as a separate build (ruling below). Still open: how many strips, their length, and whether they are drawn flat pieces or modelled cloth.
- **The face:** the concept's face is modern manga style; 姜云行's faces are classical. Keep it, or move it towards 姜云行? Next try: a head-only generation from a head turnaround. In the ink look the eyes, brows and mouth are drawn lines on the texture, so the head's shape matters most and the drawn face can follow the concept. **Fallback (Chan, 7 Dec 2026):** if the head still disappoints, every character goes faceless for the demo (a smooth head with no features, like the Wii Fit trainer). **Settled for the hero (7 Dec 2026, ruling below):** head 2 of the head-only generations, in its own ink look: longer face and nose than the drawing, slim dark eyes. **Changed 8 Dec 2026 (ruling below):** the face's silhouette, eyes and mouth now follow the drawing exactly; built 8 Dec 2026 in Blender on the rigged game head (scripts/face_fit.py for the shape, which Chan approved; scripts/face_build.py for the drawn face), no new generation and no re-rig. Still open: whether the opponents' faces follow the same look.
- **The period** (for example Ming or Qing) sets the 藏经阁's architecture. Not set yet.
- **The robe colour mechanic** (bright white or dark black): later. A white robe meets the grab's white flash; a black robe meets the darkest ink.
- **The tattoo's layout:** which trigram is which button, and the arrangement (先天 or 后天). Chan's picture uses gamepad names (△ R2 ○ R1 X L1 □ L2, clockwise from the top); the game is PC first, with a keyboard and a gamepad.
- **The spider-thread story:** Chan is writing it. The classic version is 芥川龙之介's 《蜘蛛之糸》 (1918), built on a Buddhist parable, so it suits a Buddhist setting; the original text is public domain. Write our own telling rather than quote a translation.
- **Brand:** the name in both scripts (少林三十六 / Shaolin 36), a logo, and key art of 智诛. Later.

## Rulings (date, Chan's words)

- 2026-12-07 style: stylized, after 姜云行's 金庸 illustrations. "I want it to follow the 金庸 wuxia novel's illustration made by 姜云行, and capture a Chinese wuxia 2D illustration feel." Don't propose a realistic look.
- 2026-12-07 colour: black, white and grey; the tells are the bright colours, also on strike trails. "Mostly in black, white, and gray… the attack warning colors will be bright colored." Don't add colour to costumes or scenery; saffron robes are out.
- 2026-12-07 heavy tell: brighter red. "Crimson red is ok but may need to be more bright and warning-alerting red color."
- 2026-12-07 hits: ink splashes or dots. "The real game's actual impact flare and spark can be like ink splash or dots."
- 2026-12-07 hero: half naked, ragged robe skirt, bagua tattoo. "My main character upper body is naked, lower body is a messy broke monk robe."
- 2026-12-07 opponents: fully clothed later; stick figures for now. "Player is half naked, all enemies can be fully clothed."
- 2026-12-07 motion: the model takes Chan's approved poses, not Mixamo clips. "Use the poses I already done."
- 2026-12-07 target: this laptop. "Keep the polygon count and texture the minimum acceptable amount for the style I want to go for that this computer can still handle."
- 2026-12-07 engine: Godot first. "We can let the model move in Godot first, then I will decide when it is time to move to Unity."
- 2026-12-07 spider: the motif is in. "You are correct on the spider 8 legs and eight trigrams + eight buttons relation."
- 2026-12-07 robe build: body and robe separate (option A). The first 3D try welded the long robe to the legs; the base body wears short grey trousers, the sash and shin wraps, and the robe strips come back as separate swinging pieces. Chan: "I go with option A."
- 2026-12-07 hero head: head 2 (`art-source/20261207_char_zhizhu_head_2.glb`) in its own ink look, not reshaped to the drawing and not the drawing's lines projected onto head 1. Chan: "I actually like the head 2 sheet_compare's Ink preview: Front and Ink preview: Left side the best. It is fine the face and nose is a bit longer… head 1's eye shadows are too thick and simply uncomfortable to look at, we can go with head 2's art style. On top of looking better, it also creates a distinctive look that is not generic Chinese wuxia, and also not similar to other generic anime action games." So the drawing is a guide, not a target: a result that looks better and more distinctive wins. Don't "fix" his face towards the drawing or towards generic manga.
- 2026-12-07 face fallback: "If in the end the head is not match my expectation, I may choose to make all character faceless like Wii trainer for the demo."
- 2026-12-08 wind-up colours on the hero model: off. "We've added color to the player character to indicate light, medium, and heavy attack, honestly that is kinda unnecessary and not good looking after some test. We can remove it for now." The model stays plain ink in every state; the stick figures keep their wind-up colours (the opponents' tells are unchanged). The code stays, switched off (`Arena.ShowModelTells`). Don't turn it back on without Chan.
- 2026-12-08 hero face: Chan wants the face silhouette, eyes and mouth to match the head drawing (`art-source/concept/Hailuo_Image_Update the face design for the_586182286379663362.png`) exactly. "I want to change it, and make the face silhouette and the eyes and mouth exactly same as reference." This replaces the 2026-12-07 head-2 ruling's "don't fix his face towards the drawing". The cause of head 1's rejected drawn face (thick eye shadows from deep sockets, the outline shell in the hollows and the generator's own dark eye paint under the lines) must not come back.
- 2026-12-08 hero face, front width: the model's own, not the drawing's. "For the front view, the cheek is too thin and the head is too big. Frontview wise, the head before: front is better. Can you keep the nose length and mouse length but adjust the cheek bone size so it returns to Head before: front's facial structure, while keeping current eyes, mouth, nose, ears." Built with face_fit.py --front model: the side view (profile, nose length, mouth, chin) and the ears follow the drawing; the skull's and jaw's width from the front are head 2's own; the drawn eyes, brows, nose and mouth are unchanged. Don't widen the skull or narrow the cheeks towards the drawing again.
- 2026-12-09 test chamber: Chan's two sketches (`art-source/concept/20261209_concept_chamber_1.png`, `_2.png`): a 藏经阁 scripture hall, open stone floor, round pillars, old book racks, hanging and standing lanterns, an incense table, clerestory windows. The doors are prison-cell doors, not traditional Chinese doors. "The door is a design choice where instead of the traditional chinese door, it is like an ancient chinese prison cell wooden door, to indicate this entire area is a big prison maze. It unlocks when an opponent is defeated and open outward (player push open 1 side of the wooden prison door)." So every chamber is a cell of one prison maze: locked doors in a fight, unlocked after the win, one leaf pushed outward to go through. Don't swap them for ornate 格扇 doors. The first block version is `game/scripts/ChamberRoom.cs` (F6), the layout for Chan to approve before any detail.
- 2026-12-09 test chamber layout: approved ("layout is ok"). Doors: exactly the ways out, never more. "When there's only 2 options, it should only show 2 doors, same for when there's only 1 door. Never show a door that can't enter and no option." The far wall has as many prison doors as the run offers (Run.ExitDoorCount, decided as the chamber is entered, so the fight already shows them, locked): 1 before the mini boss and the boss, 2 or 3 otherwise, none in the boss's chamber and the practice arena. Don't add spare or decorative locked doors.
- 2026-12-10 test chamber: the door you came in by stays ("door behind stay"), and the room's ink paint follows the sketches closely: "proceed to add the ink feel, make sure to follow closely to reference image." Built: `game/art/shaders/ink_room.gdshader` (flat tones read off the sketches: paper-white plaster and stone, pale grained timber for pillars, beams and the door bars, near-black racks, railings and brackets, white volumes and scroll pyramids; a soft grey shadow side; carved cloud boards over the doors and 如意 panels on the rack plinths from `scripts/room_carvings.py`; six-sided paper lanterns; the clerestory windows' light and lattice on the floor) and `ink_lines.gdshader` (a black line on every edge of the room, one pixel for detail and wider for outer contours; the fighters keep their own lines). F7 switches to the grey blocks to compare. Pictures: `art-source/checks/20261210_chamber_ink/sheet_ink_vs_sketch.png`.
- 2026-12-10 hero head: head 3 replaces head 2 (`art-source/20261210_char_zhizhu_head_3.glb`; "this face has the best shape outline ... as well as better facial structures"). Its own facial structure is kept exactly, translated to the ink style: "keep it exactly as raw_front's facial structure, just translate to ink paint style but the eyes should not be fully black, but keep the same small black pupil in the white eye, and the nose need to be simplify with just simple lines". The back of the head and neck keep the dark painted shading. Eyes: Chan picked draft A (grey iris, small pupil), then asked for cleaner, thinner eye lines from his own edit; his pure-white eye whites were only a draft ("might be too 'out there' in the game art, so no need to follow exact, most important is the cleaner eye lines"). Don't fill the eyes black or bring back the thick frayed liner. In the game since 2026-12-10 ("looks ok, let's try put it into game"); face.csv set to 0 for it. This supersedes the 2026-12-08 face rulings for the game's head.
- 2026-12-19 brand: Chan's brand guideline replaces the earlier rulings on colour, grey and tells (the 2026-12-07 colour and heavy tell rulings above, the grey robe, the grey iris and the dark back of the head). "Yes, the brand replaces the earlier rulings, with one exception: the hero's robe stays grey. Make it one flat mid grey (no wash, no gradient, no shading), set from a single value in Brand.cs under 'Look settings' so it can change as the story moves him toward black or white. No other fighter and nothing in the scene uses that grey." The plan and the rest of Chan's decisions: `docs/visual-update-plan.md`.
- 2026-12-20 models by default: the game opens with the 3D models, and F5 brings back the stick figures. "Should the 3D models become the default look in phase 1, with F5 bringing back the stick figures? < Yes to this." The base look is built (phase 1 of `docs/visual-update-plan.md`): flat paper and ink, the hero's one grey robe, an ink pool for a shadow, no light on bodies or the room. It replaces the 2026-12-10 room paint's grey shade side, grain, window light and near-black racks, and the 2026-12-10 grey iris.
- 2026-12-20 racks: only their insides are black, the frames and railings paper and line. Chan: "can keep the lighter racks". Don't make them solid black again.
- 2026-12-20 wind-ups: no signals at all, replacing the tell colours (2026-12-07) and the brand guideline's floor rings, which Chan playtested and dropped. "We only use the character's actual animation, e.g. arm positions and arms winding up, or other visual cues to let the player know the attack is coming. No need to use rings to differentiate grab or energy type moves or hyper armor… I want to go for Devil May Cry style combat, where reading enemy movement is the cue, not any UI/UX signals like the ring." Weight, grabs, pure energy and hyper armor are all read from the pose. The stick figures' state colours stay as a debug aid (F10, off).
