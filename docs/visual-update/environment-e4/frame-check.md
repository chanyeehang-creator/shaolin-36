# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.

## buddha_close

the Buddha hall: fighting right in front of the statue

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 7.83% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 67.3% |
| The room's washes | measured | 27.0%, wash-dark 0.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.9% |
| A fighter has the largest black shape | failed | the opponent's 656 pixels, the hero's 32, the room's 16080 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27522 pixels of it on signals |

![buddha_close](buddha_close.png)

## buddha_corner

the Buddha hall: the fight camera into a corner, the monk near the walls

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.52% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 58.9% |
| The room's washes | measured | 37.4%, wash-dark 0.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.7% |
| A fighter has the largest black shape | failed | the opponent's 336 pixels, the hero's 16, the room's 720 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27487 pixels of it on signals |

![buddha_corner](buddha_corner.png)

## buddha_far

the Buddha hall: the fight camera toward the way out (+X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.31% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 71.3% |
| The room's washes | measured | 25.2%, wash-dark 0.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.5% |
| A fighter has the largest black shape | failed | the opponent's 256 pixels, the hero's 128, the room's 7824 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27490 pixels of it on signals |

![buddha_far](buddha_far.png)

## buddha_left

the Buddha hall: the fight camera toward the left side (-Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.80% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 60.8% |
| The room's washes | measured | 34.3%, wash-dark 0.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.0% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 16, the room's 5984 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27540 pixels of it on signals |

![buddha_left](buddha_left.png)

## buddha_near

the Buddha hall: the fight camera toward the way in (-X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.76% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 46.3% |
| The room's washes | measured | 49.9%, wash-dark 0.8% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.0% |
| A fighter has the largest black shape | failed | the opponent's 304 pixels, the hero's 16, the room's 1376 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27529 pixels of it on signals |

![buddha_near](buddha_near.png)

## buddha_right

the Buddha hall: the fight camera toward the right side (+Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.98% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 60.8% |
| The room's washes | measured | 35.1%, wash-dark 0.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.1% |
| A fighter has the largest black shape | failed | the opponent's 592 pixels, the hero's 16, the room's 1376 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27478 pixels of it on signals |

![buddha_right](buddha_right.png)

## hall14_corner

the scripture hall on the big floor: the fight camera into a corner, the monk near the walls

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.26% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 64.7% |
| The room's washes | measured | 31.3%, wash-dark 1.3% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.3% |
| A fighter has the largest black shape | failed | the opponent's 336 pixels, the hero's 16, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27508 pixels of it on signals |

![hall14_corner](hall14_corner.png)

## hall14_far

the scripture hall on the big floor: the fight camera toward the way out (+X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.47% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 76.6% |
| The room's washes | measured | 19.9%, wash-dark 0.5% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.6% |
| A fighter has the largest black shape | failed | the opponent's 256 pixels, the hero's 128, the room's 1376 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27499 pixels of it on signals |

![hall14_far](hall14_far.png)

## hall14_left

the scripture hall on the big floor: the fight camera toward the left side (-Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.82% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 68.0% |
| The room's washes | measured | 27.3%, wash-dark 1.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.0% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 16, the room's 1376 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27529 pixels of it on signals |

![hall14_left](hall14_left.png)

## hall14_near

the scripture hall on the big floor: the fight camera toward the way in (-X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.02% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 49.5% |
| The room's washes | measured | 46.6%, wash-dark 1.0% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.2% |
| A fighter has the largest black shape | failed | the opponent's 304 pixels, the hero's 16, the room's 1376 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27575 pixels of it on signals |

![hall14_near](hall14_near.png)

## hall14_right

the scripture hall on the big floor: the fight camera toward the right side (+Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.47% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 60.0% |
| The room's washes | measured | 35.8%, wash-dark 1.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.5% |
| A fighter has the largest black shape | failed | the opponent's 592 pixels, the hero's 16, the room's 1376 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27483 pixels of it on signals |

![hall14_right](hall14_right.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
