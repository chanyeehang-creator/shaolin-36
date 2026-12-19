# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the robe grey off the hero in orange.

## fight_boss

practice arena against the master (方丈, the mini boss's and boss's model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 7 grey pixels, 0.05% of the opponent |
| No grey on the floor | passed | 29 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 15.34% ink |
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
| The robe grey only on the hero | failed | 1497 pixels elsewhere |
| Solid black under a fifth | passed | 15.28% ink |
| Colour only from tokens.json | failed | 18800 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 3 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_down](fight_down.png)

## fight_easy

practice arena against the novice (弟子, the easy enemy model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 29 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 15.40% ink |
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
| Solid black under a fifth | passed | 15.20% ink |
| Colour only from tokens.json | failed | 21119 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 300 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | known placeholder | 7777 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.01% token pigment, 0 pixels of it on signals |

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
| Solid black under a fifth | passed | 14.43% ink |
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
| No grey on the floor | passed | 29 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 15.30% ink |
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
| No grey on the floor | passed | 31 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 15.39% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_windup](fight_windup.png)

## pause

the pause menu over the practice fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 29 grey pixels, 0.00% of the floor |
| No grey in the interface | failed | 1134643 grey pixels, 62.83% of the interface |
| The robe grey only on the hero | failed | 5039 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (15.12% ink) |
| Colour only from tokens.json | failed | 15908 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 123 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![pause](pause.png)

## plain_floor

the plain practice floor (F6)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 12 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.36% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![plain_floor](plain_floor.png)

## run_choose

the demo run's first screen: choose a scroll

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 5 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 6 grey pixels, 0.04% of the opponent |
| No grey on the floor | passed | 29 grey pixels, 0.00% of the floor |
| No grey in the interface | failed | 1279025 grey pixels, 72.18% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (16.08% ink) |
| Colour only from tokens.json | failed | 139 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 6 pixels of token pigment with the signals and placeholders hidden |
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
| Solid black under a fifth | passed | 14.97% ink |
| Colour only from tokens.json | failed | 9106 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![run_roam](run_roam.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- Line weights in pixels, the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
