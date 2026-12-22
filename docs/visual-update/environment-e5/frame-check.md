# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.

## summit_corner

the summit courtyard: the fight camera into a corner, the monk near the walls

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.46% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 63.7% |
| The room's washes | measured | 24.4%, wash-dark 1.3% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.5% |
| A fighter has the largest black shape | failed | the opponent's 336 pixels, the hero's 16, the room's 2768 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27428 pixels of it on signals |

![summit_corner](summit_corner.png)

## summit_far

the summit courtyard: the fight camera toward the way out (+X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.88% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 66.6% |
| The room's washes | measured | 20.5%, wash-dark 0.6% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.3% |
| A fighter has the largest black shape | failed | the opponent's 240 pixels, the hero's 128, the room's 1952 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27559 pixels of it on signals |

![summit_far](summit_far.png)

## summit_left

the summit courtyard: the fight camera toward the left side (-Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 7.29% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 65.7% |
| The room's washes | measured | 22.9%, wash-dark 1.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 5.0% |
| A fighter has the largest black shape | failed | the opponent's 672 pixels, the hero's 16, the room's 6640 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27465 pixels of it on signals |

![summit_left](summit_left.png)

## summit_near

the summit courtyard: the fight camera toward the way in (-X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.35% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 65.0% |
| The room's washes | measured | 23.5%, wash-dark 1.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.6% |
| A fighter has the largest black shape | failed | the opponent's 288 pixels, the hero's 16, the room's 1600 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27662 pixels of it on signals |

![summit_near](summit_near.png)

## summit_right

the summit courtyard: the fight camera toward the right side (+Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.48% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 68.5% |
| The room's washes | measured | 21.8%, wash-dark 0.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.7% |
| A fighter has the largest black shape | failed | the opponent's 576 pixels, the hero's 16, the room's 1600 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27505 pixels of it on signals |

![summit_right](summit_right.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
