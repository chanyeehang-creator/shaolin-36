# Ink marks, V2: trails, and dots for blows that don't go in

A strip (`.png`) and a slow GIF per film: `medium_behind`, `heavy_behind` (fight camera), `_side` (second camera), `_ink` (inverted page). `alone_*` = the trail by itself, splash hidden. `poise`, `block`, `parry` = the droplets.

## Trails

Medium: a slim stroke, 42 px wide, dry 9 frames after the hit frames. Heavy: a broad dry stroke, 72 px, 12 frames. Light and grabs: none. They start on the first hit frame at the earliest, never during the wind-up.

- **Wider than the brief** (about 12 px): at that width the trail was not visible. `ink.csv`, `trail` rows, `size`.
- **The arc is partly invented.** Our strikes jump from wind-up to hit in one frame, so there is no real path between. The stroke follows the swing round the shoulder or hip and is drawn on further back.
- From the fight camera most of the trail is inside the splash or behind the body.
- Of the thirteen medium and heavy strikes that aren't grabs, only 罗汉拳 4, 点穴 (fengxue), 铁砂掌, 虎形拳 1 and 鹤形拳 2 were looked at. On 鹤形拳 2 the trail is almost all hidden.

## Dots for blows that don't go in (Chan's idea, 2026-12-23)

Poise that held (and armor), a block, a perfect parry: small dots of ink fly off the contact point like sparks, no burst. 26, 26 and 32 dots, about 5 px in radius, gone within 9, 9 and 10 frames. Only the round and oval blots of `e-droplets`. Row `none` in `ink.csv`. The first version (big, stretched drops) was too cartoony for Chan. This was planned for V3 with other pictures (hairlines for a block, a hollow burst for the perfect parry); those are dropped unless Chan wants them.

## Heavy and medium differ (Chan, 2026-12-23)

A heavy strike's stroke comes with every swing, hit or miss: half of it as the limb drops, the rest over the next 3 frames; whole at once if it lands. A medium strike's comes only as it lands (a body, a guard, another strike). Films: `miss_heavy`, `miss_medium`.

Limit: 铁砂掌's fist is at the top on frame 35 and at the bottom on frame 36, its first hit frame. There is no drop to follow, so the stroke is brushed on just after it.

## Speed (GPU, 1080p, this laptop, against nothing)

| | Added a frame | Limit |
|---|---|---|
| One heavy trail | +0.11 ms (give or take 0.06) | |
| Heavy splash and two heavy trails | +0.20 ms (0.03) | 0.3 |
| Perfect parry's 32 dots | too small to measure (-0.01, give or take 0.15) | 0.3 |

For comparison, the old sparks: +6.2 ms (V1). Not measured this time: the worst single frame, the inverted page, a moving fight.

## Also fixed

虎形拳 1's splash was at floor level because a foot was taken for the striking limb. It now sits at the hands.

Stand-ins: none. Probes: `perf_trail`, `perf_trails_hit`, `perf_drops`.
