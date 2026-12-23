# Ink marks, V1: hit and heavy hit

Pictures: `levels_medium.png`, `levels_heavy.png` (the four levels, behind and in front), and a strip (`.png`) and a GIF per film, named strike_level_place, with `_ink` for the inverted page. `struck` = the monk hits you. A strip is the frozen frame, then 3, 6, 9, 12 and 15 frames after the freeze. The GIFs play at about a quarter speed.

## What each level covers on the frozen frame (% of the screen, fight camera)

| Level | light, behind | medium, behind | heavy, behind | medium, front | heavy, front |
|---|---|---|---|---|---|
| 1% | 0.5 | 1.0 | 1.6 | 1.4 | 2.1 |
| 3% (quiet) | 1.8 | 2.8 | 4.3 | 3.5 | 5.4 |
| 6% (middle) | 4.1 | 5.9 | 9.0 | 7.0 | 10.7 |
| 10% (loud) | 7.2 | 9.8 | 15.5 | 11.4 | 17.9 |

Black in the whole frame on a heavy hit (brand limit 20%): 7.8, 10.6, 15.3, **21.7 (over)**.

## Speed (GPU, 1080p, this laptop, burst behind)

| | Added a frame |
|---|---|
| Old sparks and their light, paper page | +6.2 ms (give or take 0.3) |
| Old sparks and their light, inverted page | +5.4 ms (0.65) |
| Medium hit, 1% | +0.13 ms (0.07) |
| Medium hit, 10% | **+0.33 ms** (0.05): just over the 0.3 limit |
| Heavy hit, 10% | +0.27 ms (0.08) |
| Any mark, inverted page | +0.1 to +0.4 ms (0.2) |

One draw call for all marks. The worst single frames with marks (32 to 38 ms) are close to those with nothing (33 to 36) in the same runs; the old sparks reached 45. The 3% and 6% levels, the front bursts, and marks in a moving fight were not timed.

Measured with `--fight-shots <folder> --res 1920x1080 --pictures` and `perf_marks`, `perf_marks_ink`, `perf_marks_hit`, `perf_marks_heavy` (which now measure the chosen sizes). Films: `--ink-shots <folder>`, then `scripts/ink_strips.py`.

## Chan's picks, 2026-12-23

Light hits 1%; medium 3%; heavy the same size as medium for now, in its own shape. 6% and 10% are noted in `ink.csv` for moves to come. Behind the fighters for now. Smooth or stepped: no visible difference, so smooth, and the option is gone.

Bug found by Chan while playing: finished splashes came back under each new one, so repeated hits grew (one move from 1.05% to 3.7%, the heavy palm from 1.65% to 11.4%) until a new duel. Fixed: 12 hits in a row now show 1.03 to 1.10%. The pictures and speeds above are single hits, so the bug isn't in them. Check: `--ink-shots <folder> repeat`.

At the chosen sizes: light covers 0.5% of the screen, medium 2.8%, heavy 2.4%. Speed: medium hit +0.18 ms (give or take 0.05), heavy hit +0.14 ms (0.06).

Pictures: `levels_*.png` are the trial; `light_behind`, `medium_behind` and `heavy_behind` are the marks as chosen; names with `_light_` or `_quiet_` are the trial's 1% and 3%. Films of the other levels were removed to save space.
