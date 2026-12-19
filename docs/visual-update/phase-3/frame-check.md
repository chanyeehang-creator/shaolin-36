# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the robe grey off the hero in orange.

## fight_boss

practice arena against the master (方丈, the mini boss's and boss's model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 7 grey pixels, 0.05% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.29% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_boss](fight_boss.png)

## fight_down

the monk lying knocked down by your charged 扫堂腿: the shadow lies under the whole body

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 2 grey pixels, 0.02% of the opponent |
| No grey on the floor | passed | 15 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | failed | 1598 pixels elsewhere |
| Solid black under a fifth | passed | 11.45% ink |
| Colour only from tokens.json | failed | 18798 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 2 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_down](fight_down.png)

## fight_easy

practice arena against the novice (弟子, the easy enemy model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.35% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_easy](fight_easy.png)

## fight_hit

you walk in and land 罗汉拳 1 on the monk: the first frozen frame of the hit-stop

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 1 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 23 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.51% ink |
| Colour only from tokens.json | failed | 21119 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 300 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | known placeholder | 6479 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.01% token pigment, 1 pixels of it on signals |

![fight_hit](fight_hit.png)

## fight_jump

you at the top of a full 纵云梯: the shadow shrinks as you rise

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.01% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 31 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 10.93% ink |
| Colour only from tokens.json | failed | 17780 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_jump](fight_jump.png)

## fight_stance

practice arena against the monk, both in the stance, the camera settled

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.29% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_stance](fight_stance.png)

## fight_windup

the monk halfway through 铁砂掌's wind-up (a heavy strike)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 2 grey pixels, 0.01% of the opponent |
| No grey on the floor | passed | 32 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.45% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_windup](fight_windup.png)

## line_far

the fighters' contour with the monk 6.0 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.01% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 10 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.53% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 5.7 px, for 6.0 px |
| The contour is stroke-figure, the monk's | passed | 5.4 px, for 6.0 px |

![line_far](line_far.png)

## line_middle

the fighters' contour with the monk 3.0 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 13 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.62% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 5.6 px, for 6.0 px |
| The contour is stroke-figure, the monk's | passed | 5.4 px, for 6.0 px |

![line_middle](line_middle.png)

## line_near

the fighters' contour with the monk 1.2 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.01% of the hero |
| No grey on the opponent | passed | 7 grey pixels, 0.03% of the opponent |
| No grey on the floor | passed | 19 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.71% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 5.6 px, for 6.0 px |
| The contour is stroke-figure, the monk's | passed | 5.6 px, for 6.0 px |

![line_near](line_near.png)

## pause

the pause menu over the practice fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | failed | 1176875 grey pixels, 64.83% of the interface |
| The robe grey only on the hero | failed | 5039 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (11.40% ink) |
| Colour only from tokens.json | failed | 15904 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 98 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![pause](pause.png)

## plain_floor

the plain practice floor (F6)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 13 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.75% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![plain_floor](plain_floor.png)

## ring_broken

the novice's 铁砂掌 wind-up stopped by your 罗汉拳 1: the ring half broken up

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 2 grey pixels, 0.01% of the opponent |
| No grey on the floor | passed | 19 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 6 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.63% ink |
| Colour only from tokens.json | failed | 21467 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 311 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | known placeholder | 924 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.01% token pigment, 0 pixels of it on signals |

![ring_broken](ring_broken.png)

## ring_empowered

the monk winding up 铁砂掌 with Qi: the empowered ring

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 2 grey pixels, 0.01% of the opponent |
| No grey on the floor | passed | 31 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.38% ink |
| Colour only from tokens.json | failed | 26769 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 283 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.06% token pigment, 1194 pixels of it on signals |

![ring_empowered](ring_empowered.png)

## ring_energy

the monk winding up 狮吼功: the energy ring

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 1 grey pixels, 0.01% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.35% ink |
| Colour only from tokens.json | failed | 20030 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.04% token pigment, 1085 pixels of it on signals |

![ring_energy](ring_energy.png)

## ring_grab

the monk winding up 小擒拿手: the grab ring

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 21 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 6 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.26% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.42% token pigment, 9344 pixels of it on signals |

![ring_grab](ring_grab.png)

## ring_heavy

the monk winding up 铁砂掌: the heavy ring

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 2 grey pixels, 0.01% of the opponent |
| No grey on the floor | passed | 32 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.45% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![ring_heavy](ring_heavy.png)

## ring_light

the monk winding up 罗汉拳 1: the light ring

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.28% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![ring_light](ring_light.png)

## ring_medium

the monk winding up 打穴冲指: the medium ring

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 1 grey pixels, 0.01% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.34% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![ring_medium](ring_medium.png)

## run_choose

the demo run's first screen: choose a scroll

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 28 grey pixels, 0.00% of the floor |
| No grey in the interface | failed | 1329320 grey pixels, 74.50% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (11.95% ink) |
| Colour only from tokens.json | failed | 138 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 3 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![run_choose](run_choose.png)

## run_roam

the run's chamber 0 after the first scroll went on □: roaming, the doors ahead

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.01% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 18 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 10.88% ink |
| Colour only from tokens.json | failed | 9106 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![run_roam](run_roam.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
