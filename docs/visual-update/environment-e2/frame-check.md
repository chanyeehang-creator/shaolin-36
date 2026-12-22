# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.

## fight_boss

practice arena against the master (方丈, the mini boss's and boss's model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.48% ink |
| The room: only its flat tones | passed | 4 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 64.3% |
| The room's washes | measured | 31.4%, wash-dark 0.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.8% |
| A fighter has the largest black shape | failed | the opponent's 1200 pixels, the hero's 128, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27488 pixels of it on signals |

![fight_boss](fight_boss.png)

## fight_easy

practice arena against the novice (弟子, the easy enemy model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.51% ink |
| The room: only its flat tones | passed | 4 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 64.3% |
| The room's washes | measured | 31.4%, wash-dark 0.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.8% |
| A fighter has the largest black shape | failed | the opponent's 720 pixels, the hero's 128, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27488 pixels of it on signals |

![fight_easy](fight_easy.png)

## room_corner

the fight camera into a corner, the monk near the walls

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 7.08% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 54.0% |
| The room's washes | measured | 41.3%, wash-dark 1.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.2% |
| A fighter has the largest black shape | failed | the opponent's 336 pixels, the hero's 16, the room's 3920 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27515 pixels of it on signals |

![room_corner](room_corner.png)

## room_doors

chamber 1's fight at its start: the far wall with its doors locked

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.26% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 58.1% |
| The room's washes | measured | 36.3%, wash-dark 2.8% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.8% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 128, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.01% token pigment, 21093 pixels of it on signals |

![room_doors](room_doors.png)

## room_far

the fight camera toward the way out (+X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.50% ink |
| The room: only its flat tones | passed | 4 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 64.3% |
| The room's washes | measured | 31.4%, wash-dark 0.9% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 3.8% |
| A fighter has the largest black shape | failed | the opponent's 256 pixels, the hero's 128, the room's 1856 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27488 pixels of it on signals |

![room_far](room_far.png)

## room_left

the fight camera toward the left side (-Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 7.62% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | outside the guide | 61.8% |
| The room's washes | measured | 32.9%, wash-dark 3.1% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.8% |
| A fighter has the largest black shape | failed | the opponent's 688 pixels, the hero's 16, the room's 1632 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27492 pixels of it on signals |

![room_left](room_left.png)

## room_near

the fight camera toward the way in (-X)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 7.15% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 40.9% |
| The room's washes | measured | 54.1%, wash-dark 1.7% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.5% |
| A fighter has the largest black shape | failed | the opponent's 304 pixels, the hero's 16, the room's 1632 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27562 pixels of it on signals |

![room_near](room_near.png)

## room_right

the fight camera toward the right side (+Z)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 7.22% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 53.2% |
| The room's washes | measured | 42.0%, wash-dark 1.6% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 4.3% |
| A fighter has the largest black shape | failed | the opponent's 592 pixels, the hero's 16, the room's 1632 |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27502 pixels of it on signals |

![room_right](room_right.png)

## room_shadow_edge

a close look at the shadows' edges: a rack's and a post's on the floor

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | couldn't check | the hero isn't in this frame |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 3.68% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 44.3% |
| The room's washes | measured | 53.3%, wash-dark 0.1% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 2.1% |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.32% token pigment, 27494 pixels of it on signals |

![room_shadow_edge](room_shadow_edge.png)

## run_doors

roaming chamber 1 after its fight: the doors' rarity strokes

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.23% ink |
| The room: only its flat tones | passed | 0 pixels of anything else, 0.00% |
| The room's paper (guide 40-60%) | in the guide | 52.9% |
| The room's washes | measured | 41.4%, wash-dark 3.1% of the frame |
| The room's black, lines too (guide 8-15%) | outside the guide | 5.0% |
| Colour only from tokens.json | passed | 0 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 1.43% token pigment, 30396 pixels of it on signals |

![run_doors](run_doors.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
