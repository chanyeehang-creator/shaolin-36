# Ink marks, V5: the just dodge's afterimage, and no more sparks

A strip (`.png`) and a slow GIF each, from the frame the strike passes through: `dodge_side` and `dodge_back` (瞬身术 to the side, backwards), `dodge` (no direction held: it spins on the spot, so the outline is mostly hidden), `dodge_side_ink` (the inverted page).

- **The afterimage:** your outline stays where you stood, one contour with nothing inside, as thick as the fighters' own. It stands whole for a little under half of the slow motion, then breaks into dashes and specks and is gone as the slow motion ends (30 ticks, 60 frames on screen). No ink where the strike passed.
- **Only yours:** an enemy's just dodge has no slow motion, so it leaves no outline.
- It stands behind whatever is nearer the camera.
- **To tune:** `game/data/ink.csv`, row `just_dodge`: `size` = the line's width (% of the fighters' own), `life` = ticks.
- **The old coloured sparks and their lights are gone.** Every event with a spark size in `feel.csv` has its ink, and a test keeps it so. The picture checks no longer make room for them.

## Speed (GPU, 1080p, this laptop, against nothing)

| | Added a frame | Limit |
|---|---|---|
| Afterimage | +0.23 ms (give or take 0.04) | 1 for a big moment, 0.3 for an ordinary hit |
| Medium hit, measured again | **+0.31 ms** (0.05) | 0.3 |

It draws the hero's body twice more while it lasts, and nothing otherwise. Not timed: the worst single frame.

Films: `--ink-shots <folder> events [ink] dodge dodge_back dodge_side`. Probe: `perf_dodge`.
