# Ink marks, V4: the big moments, and ink near the walls

A strip (`.png`) and a slow GIF per moment; `_ink` = the inverted page. `wall_fix.png`: before and after.

| Moment | Mark | Covers (% of the screen) | Brief's limit |
|---|---|---|---|
| Enemy's stun gauge breaks (`stun`) | the explosion, black on paper | 15 | 25 |
| Enemy beaten (`ko`) | the explosion, white on the inverted page, held until the page turns back (frame 25; 30% longer since Chan's 2026-12-24 change, `feel.csv` `ko` 20 to 26), then black; the spill | 27 | 40 |
| You beaten (`ko_you`) | a heavy hit's burst, then the spill | 3 | |
| Perfect clash (`perfect`) | one large burst, on paper (Chan, 2026-12-24: no inverted page) | 7 | |
| Slammed into the edge (`wall`) | a splat flat against it, its runs last to dry; gone in 40 frames | 2 | |
| The same with that edge on the camera's side (`wall_you`) | the splat lies on the floor instead, or it would hide the fight | 4 with the hit's burst | |

- The spill stays until the next fight begins.
- Sheets: `f-spills`, `g-wall-splats`, `i-explosion-1/2`. No stand-ins. The explosions fill their sheets to the edge, so the script cuts their spikes to uneven points there.
- Sizes are in `game/data/ink.csv` (`stun_break`, `ko`, `spill`, `perfect_clash`, `wall`).

## Ink near the walls (Chan)

The ink stood on a sheet just behind the farther fighter, and near a wall that sheet went through it. Now each pixel lies no deeper than just inside the room, still behind both fighters. Checked in all four rooms, with a heavy hit and a stun break, back to the wall, along it and in a corner. On the summit the stone lantern in the corner still stands in front of the ink: it is nearer than a body can lean.

## Speed (GPU, 1080p, this laptop, against nothing)

| | Added a frame | Limit |
|---|---|---|
| Knockout: explosion, spill, heavy trail | +0.58 ms (give or take 0.03) | 1 |
| Stun break | +0.63 ms (0.03) | 1 |
| Perfect clash | +0.47 ms (0.10) | 1 |
| Medium hit | **+0.31 ms** (0.03) | 0.3 |

A browser was using about a quarter to a third of the graphics chip during these, so they read high. The wall fix itself costs nothing (-0.03 ms, give or take 0.07, both ways in one run). Skipping a burst's empty paper was tried and saved nothing. Not timed: the worst single frame, the wall's splat, the inverted page.

Films: `--ink-shots <folder> events [ink] [moongate|buddhahall|summit] [names]`. Probes: `perf_ko`, `perf_stun`, `perf_perfect`.
