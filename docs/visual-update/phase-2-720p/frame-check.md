# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the robe grey off the hero in orange.

## fight_stance

practice arena against the monk, both in the stance, the camera settled

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 22 grey pixels, 0.01% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 13.26% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_stance](fight_stance.png)

## line_far

the fighters' contour with the monk 6.0 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 3 grey pixels, 0.03% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 23 grey pixels, 0.01% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.87% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 4.0 px, for 4.0 px |
| The contour is stroke-figure, the monk's | passed | 3.7 px, for 4.0 px |

![line_far](line_far.png)

## line_middle

the fighters' contour with the monk 3.0 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.02% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 10 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.99% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 3.9 px, for 4.0 px |
| The contour is stroke-figure, the monk's | passed | 3.8 px, for 4.0 px |

![line_middle](line_middle.png)

## line_near

the fighters' contour with the monk 1.2 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.01% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 24 grey pixels, 0.01% of the floor |
| No grey in the interface | passed | 3 grey pixels, 0.00% of the interface |
| The robe grey only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 2.07% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 4.0 px, for 4.0 px |
| The contour is stroke-figure, the monk's | passed | 3.9 px, for 4.0 px |

![line_near](line_near.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
