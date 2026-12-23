# Ink effects, step V0: plan and measurements (2026-12-23)

Builds section 7 of `docs/visual-update-plan.md` from Chan's `ink-vfx-brief.md`. Nothing is built yet; waiting for Chan's yes.

## Measured (UHD 620, 1920 x 1080, practice room, monk; probes run in a throwaway copy of the game)

GPU ms a frame, medians. Separate readings drift by about half a millisecond.

| Case | No sparks | Sparks, no light | Sparks and light |
| --- | --- | --- | --- |
| hit, standing still | 20.0 | 20.9 | 24.4 |
| heavy_hit | 19.8 | 20.3 | 25.3 |
| stun_break | 20.9 | 19.7 | 25.2 |
| perfect_clash | 19.7 | 20.4 | 25.6 |
| hit, page held inverted | 22.2 | 21.8 | 26.9 |
| hit, in a moving fight | 20.5 | - | 25.6 |
| perfect clash, in a moving fight | 24.7 | - | 31.2 |

- The light stays for 30 frames but is dark after 7. Making the sparks costs 0.65 ms of CPU a hit, 22 ms for the first one.
- Not measured cleanly: the KO (one only, 29 ms, no sparks-off pair) and a stun break in a moving fight.

Ways to draw the explosion sheet (`drawing-methods.png`, rows top to bottom; columns 75% and 100% of screen height):

| Method | 75% | 100% |
| --- | --- | --- |
| Cut out with the solid things | +0.3 | +0.1 |
| After the line pass, masked by the fighters | +1.2 | +1.3 |
| The same with a paper rim round the fighters | +2.3 | +2.7 |

## Drawing

- Solid cut-outs from one wear-map atlas; one MultiMesh for marks and droplets, one mesh for the explosion, one ribbon a trail.
- The explosion is a backdrop in two joined parts: upright just behind the farther fighter, and lying just above the floor. (Untested.)
- The paper rim is added in `ink_figures.gdshader`, which already searches round each fighter. (Untested; must stay in budget.)
- Marks write a number of their own in the roughness (127), so the room's line pass skips them.
- The inverted page needs no work: `ink_invert.gdshader` turns ink, paper, gamboge and azurite over already.
- Time is the fight's screen clock; randomness is seeded from the tick and the event.
- A trail's limb is worked out from the pose; it shows only from the first active frame, so it never announces a strike.

## Shapes proposed

- `grab`: two short thick strokes closing from either side, wide gaps above and below. Needs its own size: its `spark` is 0.
- `grab_break`: the same two strokes snapped and thrown outward, with three or four drops.
- `energy_cancel`: two flattened bursts meeting at a line of bare paper; ink, with azurite only along the meeting edges.
