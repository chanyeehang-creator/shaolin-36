# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the robe grey off the hero in orange.

## fight_hit

you walk in and land 罗汉拳 1 on the monk: the first frozen frame of the hit-stop

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | failed | 1886 grey pixels, 9.90% of the hero |
| No grey on the opponent | failed | 6496 grey pixels, 30.10% of the opponent |
| No grey on the floor | failed | 568069 grey pixels, 57.48% of the floor |
| No grey in the interface | failed | 14901 grey pixels, 9.15% of the interface |
| The robe grey only on the hero | failed | 7908 pixels elsewhere |
| Solid black under a fifth | passed | 11.09% ink |
| Colour only from tokens.json | failed | 22130 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 501 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | known placeholder | 2621 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.02% token pigment, 0 pixels of it on signals |

![fight_hit](fight_hit.png)

## fight_stance

practice arena against the monk, both in the stance, the camera settled

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | failed | 3657 grey pixels, 15.45% of the hero |
| No grey on the opponent | failed | 4525 grey pixels, 29.78% of the opponent |
| No grey on the floor | failed | 410275 grey pixels, 47.22% of the floor |
| No grey in the interface | failed | 8950 grey pixels, 6.03% of the interface |
| The robe grey only on the hero | failed | 7096 pixels elsewhere |
| Solid black under a fifth | passed | 11.07% ink |
| Colour only from tokens.json | failed | 18890 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 151 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.01% token pigment, 0 pixels of it on signals |

![fight_stance](fight_stance.png)

## fight_windup

the monk halfway through 铁砂掌's wind-up (a heavy strike)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | failed | 3657 grey pixels, 15.45% of the hero |
| No grey on the opponent | failed | 4997 grey pixels, 29.72% of the opponent |
| No grey on the floor | failed | 411252 grey pixels, 47.41% of the floor |
| No grey in the interface | failed | 10090 grey pixels, 6.61% of the interface |
| The robe grey only on the hero | failed | 7151 pixels elsewhere |
| Solid black under a fifth | passed | 11.07% ink |
| Colour only from tokens.json | failed | 18890 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 151 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.01% token pigment, 0 pixels of it on signals |

![fight_windup](fight_windup.png)

## pause

the pause menu over the practice fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | failed | 3657 grey pixels, 15.45% of the hero |
| No grey on the opponent | failed | 4525 grey pixels, 29.78% of the opponent |
| No grey on the floor | failed | 410275 grey pixels, 47.22% of the floor |
| No grey in the interface | failed | 1035586 grey pixels, 55.56% of the interface |
| The robe grey only on the hero | failed | 12127 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (24.73% ink) |
| Colour only from tokens.json | failed | 16084 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 527 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![pause](pause.png)

## run_choose

the demo run's first screen: choose a scroll

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | failed | 3745 grey pixels, 15.65% of the hero |
| No grey on the opponent | failed | 4525 grey pixels, 29.78% of the opponent |
| No grey on the floor | failed | 409911 grey pixels, 47.19% of the floor |
| No grey in the interface | failed | 1149247 grey pixels, 62.46% of the interface |
| The robe grey only on the hero | failed | 7096 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (26.27% ink) |
| Colour only from tokens.json | failed | 1029 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 23 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![run_choose](run_choose.png)

## run_roam

the run's chamber 0 after the first scroll went on □: roaming, the doors ahead

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | failed | 7098 grey pixels, 22.63% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | failed | 416750 grey pixels, 47.62% of the floor |
| No grey in the interface | failed | 7388 grey pixels, 5.09% of the interface |
| The robe grey only on the hero | failed | 7010 pixels elsewhere |
| Solid black under a fifth | passed | 11.34% ink |
| Colour only from tokens.json | failed | 37076 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 772 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.04% token pigment, 0 pixels of it on signals |

![run_roam](run_roam.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- Line weights in pixels, the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
