# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.

## run_boss

the boss's fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.30% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 66.6% |
| The room's washes | measured | 20.5%, wash-dark 0.6% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.3% |
| A fighter has the largest black shape | failed | the opponent's 1200 pixels, the hero's 128, the room's 1952 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.77% token pigment, 36786 pixels of it on signals |

![run_boss](run_boss.png)

## run_common

a common door's fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.98% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 54.6% |
| The room's washes | measured | 38.8%, wash-dark 3.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 5.5% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 128, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.01% token pigment, 21096 pixels of it on signals |

![run_common](run_common.png)

## run_miniboss

a mini boss's fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.50% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 67.7% |
| The room's washes | measured | 27.6%, wash-dark 1.4% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.6% |
| A fighter has the largest black shape | failed | the opponent's 1200 pixels, the hero's 128, the room's 7824 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.55% token pigment, 32212 pixels of it on signals |

![run_miniboss](run_miniboss.png)

## run_miniboss_doors

a mini boss's chamber after the fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 2 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.03% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 68.2% |
| The room's washes | measured | 27.9%, wash-dark 1.4% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.9% |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.56% token pigment, 11764 pixels of it on signals |

![run_miniboss_doors](run_miniboss_doors.png)

## run_rare

a rare door's fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 4 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.93% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 37.2% |
| The room's washes | measured | 56.3%, wash-dark 2.4% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 5.3% |
| A fighter has the largest black shape | failed | the opponent's 256 pixels, the hero's 128, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.05% token pigment, 21765 pixels of it on signals |

![run_rare](run_rare.png)

## run_rare_doors

a rare door's chamber after the fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 57 grey pixels, 0.01% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.86% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 38.6% |
| The room's washes | measured | 55.3%, wash-dark 2.1% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.7% |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.15% token pigment, 24271 pixels of it on signals |

![run_rare_doors](run_rare_doors.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
