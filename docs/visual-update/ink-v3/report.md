# Ink marks, V3: the other marks

`all.png`: one picture per event, on its frozen frame. A strip (`.png`) and a slow GIF per event, `_ink` = the inverted page.

| Event | Mark | Covers (% of the screen) |
|---|---|---|
| `throw` | the heavy burst | 3.0 |
| `empowered_hit` | the heavy burst, a few gamboge flecks | 3.3 |
| `clash_recoil`, `clash_break`, `clash_lost` | two brush arcs crossing | up to about 2 |
| `grab` | two short arcs closing in from the sides | 0.3 |
| `grab_break` | the same two thrown apart | 0.7 |
| `energy_cancel` | two bursts flat against a line of bare paper, azurite on its edges | 1.1 |
| `land` | hairlines sweeping out low over the floor, small dots | 0.1 |

`armor_hit`, `block` and `perfect_parry` were done in V2 (Chan's dots).

- `throw`'s and `empowered_hit`'s bursts use sheet `b`; the clashes and grabs use `h-arcs`; `land` uses `h-hairlines`. No stand-ins.
- The clash crosses are partly hidden by the two bodies: the arcs' ends show round them, the crossing itself mostly doesn't.
- A grab that is broken at once shows the grab's strokes and the break's together for a moment.
- Still on the old sparks: `stun_break`, `ko`, `wall`, `perfect_clash` (V4).

## Speed (GPU, 1080p, this laptop, against nothing)

| | Added a frame |
|---|---|
| Clash | +0.23 ms (give or take 0.07) |
| Energy cancel | +0.22 ms (0.04) |
| Landing | +0.14 ms (0.07) |
| Medium hit, measured again | +0.26 to +0.35 ms over five runs; limit 0.3 |
| The same with V2's shader, same evening | +0.24 and +0.27 ms |

In V1 a medium hit measured +0.18 ms. V2's shader now reads higher too, so the rise isn't V3's shader; the cause wasn't found. One draw call for all marks. Not timed: the throw, the Qi hit, the grabs, the worst single frame, the inverted page.

Films: `--ink-shots <folder> events [side] [ink] [names]`. Probes: `perf_clash`, `perf_energy`, `perf_land`.
