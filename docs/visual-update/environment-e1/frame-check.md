# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.

## fight_boss

practice arena against the master (方丈, the mini boss's and boss's model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 2 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 9.98% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 39.0% |
| The room's washes | measured | 52.7%, wash-dark 3.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 7.3% |
| A fighter has the largest black shape | passed | the opponent's 1200 pixels, the hero's 128, the room's 1184 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27507 pixels of it on signals |

![fight_boss](fight_boss.png)

## fight_easy

practice arena against the novice (弟子, the easy enemy model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 2 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 10.01% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 39.0% |
| The room's washes | measured | 52.7%, wash-dark 3.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 7.3% |
| A fighter has the largest black shape | failed | the opponent's 720 pixels, the hero's 128, the room's 1184 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27507 pixels of it on signals |

![fight_easy](fight_easy.png)

## room_corner

the fight camera into a corner, the monk near the walls

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 1 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 10.27% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 32.5% |
| The room's washes | measured | 59.2%, wash-dark 4.6% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 7.6% |
| A fighter has the largest black shape | failed | the opponent's 336 pixels, the hero's 16, the room's 2944 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27539 pixels of it on signals |

![room_corner](room_corner.png)

## room_doors

chamber 1's fight at its start: the far wall with its doors locked

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 2 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 8.89% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 38.8% |
| The room's washes | measured | 52.7%, wash-dark 4.2% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 7.4% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 128, the room's 1184 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.01% token pigment, 21165 pixels of it on signals |

![room_doors](room_doors.png)

## room_far

the fight camera toward the way out (+X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 2 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 9.99% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 39.0% |
| The room's washes | measured | 52.7%, wash-dark 3.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 7.3% |
| A fighter has the largest black shape | failed | the opponent's 256 pixels, the hero's 128, the room's 1184 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27507 pixels of it on signals |

![room_far](room_far.png)

## room_left

the fight camera toward the left side (-Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 4 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.54% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 34.9% |
| The room's washes | measured | 55.3%, wash-dark 2.8% of the frame |
| The room's black, lines too (guide 8-15%) | in the guide | 8.9% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 16, the room's 3760 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27564 pixels of it on signals |

![room_left](room_left.png)

## room_near

the fight camera toward the way in (-X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 10.23% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 28.2% |
| The room's washes | measured | 63.4%, wash-dark 3.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 7.5% |
| A fighter has the largest black shape | failed | the opponent's 304 pixels, the hero's 16, the room's 1632 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27537 pixels of it on signals |

![room_near](room_near.png)

## room_right

the fight camera toward the right side (+Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 1 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 11.33% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 30.5% |
| The room's washes | measured | 60.1%, wash-dark 2.6% of the frame |
| The room's black, lines too (guide 8-15%) | in the guide | 8.5% |
| A fighter has the largest black shape | failed | the opponent's 592 pixels, the hero's 16, the room's 3920 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27528 pixels of it on signals |

![room_right](room_right.png)

## room_shadow_edge

a close look at the shadows' edges: the railing's and a post's on the floor

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | couldn't check | the hero isn't in this frame |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.17% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 42.8% |
| The room's washes | measured | 53.1%, wash-dark 1.5% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.5% |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27420 pixels of it on signals |

![room_shadow_edge](room_shadow_edge.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
