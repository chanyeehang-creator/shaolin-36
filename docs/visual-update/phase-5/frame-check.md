# Frame check

`scripts/frame_check.py` on the pictures in this folder (taken by `scripts\fight-shots.bat`), against the brand's tokens as copied into `game/scripts/Brand.cs`. Tolerance: a pixel within 20 (of 255) of a token is that token; grey and stray colour count only in patches of 3 x 3 pixels or more, so anti-aliased edges don't. Running `scripts\fight-shots.bat` on this folder also makes `_check/<scene>.check.png` (kept out of git), marking what failed: grey in red, stray colour in magenta, the hero's greys off the hero in orange.

## fight_boss

practice arena against the master (方丈, the mini boss's and boss's model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 3.91% ink |
| A fighter has the largest black shape | passed | the opponent's 1200 pixels, the hero's 128, the room's 48 |
| Black in the top half | measured | 2.95% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_boss](fight_boss.png)

## fight_down

the monk lying knocked down by your charged 扫堂腿: the shadow lies under the whole body

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | failed | 1815 pixels elsewhere |
| Solid black under a fifth | passed | 5.06% ink |
| A fighter has the largest black shape | passed | the opponent's 2416 pixels, the hero's 0, the room's 0 |
| Black in the top half | measured | 5.38% |
| The room's black round the opponent | couldn't check | only floor round them |
| Colour only from tokens.json | failed | 18798 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 2 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_down](fight_down.png)

## fight_easy

practice arena against the novice (弟子, the easy enemy model), both in the stance

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 3.93% ink |
| A fighter has the largest black shape | passed | the opponent's 720 pixels, the hero's 128, the room's 0 |
| Black in the top half | measured | 2.84% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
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
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | failed | 2269 pixels elsewhere |
| Solid black under a fifth | passed | 5.19% ink |
| A fighter has the largest black shape | passed | the opponent's 320 pixels, the hero's 0, the room's 0 |
| Black in the top half | measured | 6.54% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 21119 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | failed | 300 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | known placeholder | 7035 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.01% token pigment, 1 pixels of it on signals |

![fight_hit](fight_hit.png)

## fight_jump

you at the top of a full 纵云梯: the shadow shrinks as you rise

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.32% ink |
| A fighter has the largest black shape | passed | the opponent's 256 pixels, the hero's 80, the room's 0 |
| Black in the top half | measured | 4.78% |
| The room's black round the opponent | measured | 3.26% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 17780 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_jump](fight_jump.png)

## fight_stance

practice arena against the monk, both in the stance, the camera settled

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 3.93% ink |
| A fighter has the largest black shape | passed | the opponent's 256 pixels, the hero's 128, the room's 0 |
| Black in the top half | measured | 2.92% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![fight_stance](fight_stance.png)

## hero_front

you from the front, as far from the camera as in a fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 2 grey pixels, 0.01% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 6.39% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![hero_front](hero_front.png)

## line_far

the fighters' contour with the monk 6.0 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.66% ink |
| A fighter has the largest black shape | passed | the opponent's 0 pixels, the hero's 32, the room's 0 |
| Black in the top half | measured | 0.34% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 5.7 px, for 6.0 px |
| The contour is stroke-figure, the monk's | passed | 5.3 px, for 6.0 px |

![line_far](line_far.png)

## line_middle

the fighters' contour with the monk 3.0 m from you, measured by frame_check.py

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.76% ink |
| A fighter has the largest black shape | passed | the opponent's 64 pixels, the hero's 16, the room's 0 |
| Black in the top half | measured | 0.55% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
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
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.86% ink |
| A fighter has the largest black shape | passed | the opponent's 272 pixels, the hero's 32, the room's 0 |
| Black in the top half | measured | 0.92% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |
| The contour is stroke-figure, your | passed | 5.6 px, for 6.0 px |
| The contour is stroke-figure, the monk's | passed | 5.6 px, for 6.0 px |

![line_near](line_near.png)

## lineup_boss

you beside the master (方丈) at striking distance, side on

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 6 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.54% ink |
| A fighter has the largest black shape | passed | the opponent's 30592 pixels, the hero's 2160, the room's 0 |
| Black in the top half | measured | 4.37% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| The boss enemy is a mix | passed | 57% of it is ink |
| The hero: paper skin, black accents, two greys | measured | 55% paper, 16% robe grey, 11% pale grey, 14% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![lineup_boss](lineup_boss.png)

## lineup_boss_play

you beside the master (方丈) at striking distance, from the fight's camera

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.92% ink |
| A fighter has the largest black shape | passed | the opponent's 2144 pixels, the hero's 32, the room's 0 |
| Black in the top half | measured | 5.80% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| The boss enemy is a mix | passed | 49% of it is ink |
| The hero: paper skin, black accents, two greys | measured | 44% paper, 9% robe grey, 16% pale grey, 22% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![lineup_boss_play](lineup_boss_play.png)

## lineup_easy

you beside the novice (弟子) at striking distance, side on

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 6 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.01% ink |
| A fighter has the largest black shape | passed | the opponent's 9856 pixels, the hero's 2160, the room's 0 |
| Black in the top half | measured | 2.80% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| The easy enemy is mostly black | passed | 63% of it is ink |
| The hero: paper skin, black accents, two greys | measured | 55% paper, 16% robe grey, 11% pale grey, 14% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![lineup_easy](lineup_easy.png)

## lineup_easy_play

you beside the novice (弟子) at striking distance, from the fight's camera

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.94% ink |
| A fighter has the largest black shape | passed | the opponent's 1792 pixels, the hero's 32, the room's 0 |
| Black in the top half | measured | 5.65% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| The easy enemy is mostly black | passed | 61% of it is ink |
| The hero: paper skin, black accents, two greys | measured | 44% paper, 9% robe grey, 16% pale grey, 22% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![lineup_easy_play](lineup_easy_play.png)

## lineup_medium

you beside the monk (武僧) at striking distance, side on

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 6 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.36% ink |
| A fighter has the largest black shape | passed | the opponent's 3760 pixels, the hero's 2160, the room's 0 |
| Black in the top half | measured | 2.83% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| The medium enemy is mostly white | passed | 25% of it is ink |
| The hero: paper skin, black accents, two greys | measured | 55% paper, 16% robe grey, 11% pale grey, 14% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![lineup_medium](lineup_medium.png)

## lineup_medium_play

you beside the monk (武僧) at striking distance, from the fight's camera

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.93% ink |
| A fighter has the largest black shape | passed | the opponent's 480 pixels, the hero's 32, the room's 0 |
| Black in the top half | measured | 5.75% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| The medium enemy is mostly white | passed | 36% of it is ink |
| The hero: paper skin, black accents, two greys | measured | 44% paper, 9% robe grey, 16% pale grey, 22% ink |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![lineup_medium_play](lineup_medium_play.png)

## pause

the pause menu over the practice fight

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | failed | 1398033 grey pixels, 75.18% of the interface |
| The two greys only on the hero | failed | 5047 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (4.43% ink) |
| Colour only from tokens.json | failed | 15898 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 33 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![pause](pause.png)

## plain_floor

the plain practice floor (F6)

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 1.83% ink |
| A fighter has the largest black shape | passed | the opponent's 112 pixels, the hero's 128, the room's 0 |
| Black in the top half | measured | 0.55% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![plain_floor](plain_floor.png)

## run_choose

the demo run's first screen: choose a scroll

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | failed | 1586221 grey pixels, 86.47% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | doesn't apply | a menu screen (4.42% ink) |
| Colour only from tokens.json | failed | 138 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 4 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |

![run_choose](run_choose.png)

## run_roam

the run's chamber 0 after the first scroll went on □: roaming, the doors ahead

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | couldn't check | the opponent isn't in this frame |
| No grey on the floor | passed | 2 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 3.79% ink |
| Colour only from tokens.json | failed | 9106 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![run_roam](run_roam.png)

## windup_energy

the monk winding up 狮吼功, read from the body alone

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.06% ink |
| A fighter has the largest black shape | passed | the opponent's 384 pixels, the hero's 0, the room's 0 |
| Black in the top half | measured | 5.68% |
| The room's black round the opponent | measured | 0.03% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 20030 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![windup_energy](windup_energy.png)

## windup_grab

the monk winding up 小擒拿手, read from the body alone

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | failed | 92 pixels elsewhere |
| Solid black under a fifth | passed | 4.68% ink |
| A fighter has the largest black shape | passed | the opponent's 288 pixels, the hero's 0, the room's 0 |
| Black in the top half | measured | 5.24% |
| The room's black round the opponent | measured | 2.10% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![windup_grab](windup_grab.png)

## windup_heavy

the monk winding up 铁砂掌, read from the body alone

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.10% ink |
| A fighter has the largest black shape | passed | the opponent's 256 pixels, the hero's 64, the room's 0 |
| Black in the top half | measured | 5.77% |
| The room's black round the opponent | measured | 1.13% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![windup_heavy](windup_heavy.png)

## windup_light

the monk winding up 罗汉拳 1, read from the body alone

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 0 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 0 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 4.64% ink |
| A fighter has the largest black shape | passed | the opponent's 368 pixels, the hero's 0, the room's 0 |
| Black in the top half | measured | 5.31% |
| The room's black round the opponent | measured | 0.00% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![windup_light](windup_light.png)

## windup_medium

the monk winding up 打穴冲指, read from the body alone

| Check | Result | Measured |
| --- | --- | --- |
| No grey on the hero | passed | 1 grey pixels, 0.00% of the hero |
| No grey on the opponent | passed | 0 grey pixels, 0.00% of the opponent |
| No grey on the floor | passed | 1 grey pixels, 0.00% of the floor |
| No grey in the interface | passed | 0 grey pixels, 0.00% of the interface |
| The two greys only on the hero | passed | 0 pixels elsewhere |
| Solid black under a fifth | passed | 5.05% ink |
| A fighter has the largest black shape | passed | the opponent's 416 pixels, the hero's 32, the room's 0 |
| Black in the top half | measured | 5.67% |
| The room's black round the opponent | measured | 1.23% of a 28-pixel ring round them |
| Colour only from tokens.json | failed | 18230 pixels of colour that is no token (placeholders hidden) |
| Pigment only on signals | passed | 0 pixels of token pigment with the signals and placeholders hidden |
| Placeholders (sparks, hit flashes) | none in frame | 0 pixels of colour (Chan's Q10: kept until the ink marks) |
| Pigment under 5% of the frame | passed | 0.00% token pigment, 0 pixels of it on signals |

![windup_medium](windup_medium.png)

## Not checked by this script

- Whether every pigment shape has an ink line beside it (README.md colour rules).
- The thin lines' weights (the contour's is measured in the line_ scenes), the brush feel, and whether a frame reads like a plate from a paperback.
- Motion: stamps in 5 to 7 frames, strokes in 12 to 18, nothing fading (README.md, Motion).
- Whether `ink-pale` is used only for far scenery: the check allows it anywhere off the fighters and the floor.
