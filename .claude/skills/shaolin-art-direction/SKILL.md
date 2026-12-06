---
name: shaolin-art-direction
description: Shaolin 36's art direction and brand method - turning Chan's vision into an art bible (docs/art-direction.md) with three directions to pick from, checkable rules, a kept-as-is list and dated rulings in Chan's words; judging every model, texture, colour and effect in the game's own renderer and camera; trials behind a switch shown as today / half way / full; the gameplay colours that art must never steal; shape-first readability; the laptop's performance budget. Use before generating, importing or changing any model, material, colour, VFX look, UI art, logo or key art, and whenever Chan shares art direction, story or character design.
---

<!-- Written for Shaolin 36 on 6 Dec 2026. The method adapts Ramza Engine's "What I've learned making games with AI - PART 2 (art direction and visual coherence)" (r/aigamedev) and Stefan3D's video "Watch This Before You Start Making Your First Game With AI", both shared by Chan in "online reference claude.docx", plus the 3D handover of 4 Dec 2026 (docs/handover-3d-models.md). -->

# Shaolin 36 art direction

AI-made games usually look stitched together: every piece is fine alone, but the pieces don't share one idea. Each session asks "what does a monk (or a temple, or a spark) look like?" and gets the most common, brightest, cleanest answer, judged alone, nicely framed, at noon. The fix is a written direction that every piece is checked against, and Chan deciding each step from real in-game pictures.

## Where we are (6 Dec 2026)

- The game is demo ready (20 chambers); the fighters are still stick figures.
- **There is no art direction yet.** Chan will share the vision, the general art direction and design theme, the main character's story and design. Then we generate **only the main character** first.
- Use `shaolin-3d-pipeline` for the model work and `shaolin-wushu-movement` for how it moves.

## The art bible: `docs/art-direction.md`

Start it from `references/art-direction-template.md` once Chan has shared the vision. It holds:

1. **The idea in Chan's words first**, then one paragraph: what this world is made of and why, tied to the story. For example, who builds clean and who builds rough: the temple's cut stone and timber against a rival's patched camp. One decision like that answers "which side is this from?" for every piece.
2. **Three directions** before any rules. Each: what it's made of, the feel, 3-5 references (films, games, real places), one honest line for it and one against. Chan picks ("that one, not those" is easier than describing a look from nothing).
3. **Rules for the picked direction**, each one checkable, with numbers where possible.
4. **Dials:** the look split into parts Chan can turn separately (character surface, effects, environment, light and grade, interface), so "less glow" is one dial, not a new direction.
5. **Kept as they are:** what already works and must not be "improved" (for now: the frame data and rhythm, the wind-up colour meanings, Chan's approved poses).
6. **Rulings,** dated, in Chan's own words, including "no, keep it": `- 2026-12-06 <piece>: <decision>. "<Chan's words>". Don't propose <x> again.` Read them before proposing anything.
7. **Open questions,** listed apart. **Never leave "maybe X or Y" inside a rule:** a later session will pick one at random. Rules are decided; everything undecided goes in Open.

## Rules that apply whatever direction Chan picks

- **Nothing from another culture or era by accident.** Shaolin is Chinese Chan Buddhism on 嵩山 in Henan. Watch for the AI's usual mash: Japanese torii, katanas, kimono collars, ninja or samurai looks, Tibetan or Thai monk robes, "generic Asian fantasy". If Chan sets a period (for example Ming or Qing), name what each wrong thing becomes.
- **One surface language** for everything: the same wear, dirt from the ground up and material grain at the same strength. Nothing glossy and toy-clean beside something worn.
- **Detail matches the most detailed thing on screen,** which will be the fighters at the lock-on camera's distance.
- **Real sizes in every brief.** The hero is about 1.75 m (the stick figure's hips are at 96 cm, shoulders about 1.40 m). A Shaolin staff is eyebrow height (齐眉棍). Doors, lanterns, dummies (木人桩) and props get sizes in the brief, or the AI invents them.
- **The movement side** (stances, hand forms, the Shaolin feel) is `shaolin-wushu-movement`: a guideline, not a 1:1 copy; Chan's design wins.

## The gameplay colours art must not steal

The colours below are game rules, not decoration (`game/scripts/Arena.cs`, `ArenaFeel.cs`). A player reads them in a split second, so no costume, prop, light or effect may use them in a big, saturated area that competes:

| Signal | Colour now |
|---|---|
| light wind-up | yellow (1.00, 0.88, 0.20) |
| medium wind-up | orange (1.00, 0.50, 0.05) |
| heavy wind-up | crimson (0.80, 0.04, 0.42) |
| energy wind-up | violet (0.42, 0.25, 1.00) |
| grab wind-up | orange (0.90, 0.45, 0.20) flashing white |
| block spark / perfect parry spark | light blue / green |
| KO spark | red |
| player body | teal green (0.30, 0.62, 0.50) |

**The conflict to raise with Chan:** the iconic Shaolin colours (saffron and yellow-orange robes) sit right on the light and medium wind-up colours. Until Chan rules, options to offer:
- (a) grey or earth-tone training clothes (what monks actually train in), with saffron only as small accents;
- (b) show the tells as an emissive rim plus a pulse, so they differ from the costume in brightness and motion, not only hue;
- (c) recolour the tells to fit the palette.

Whatever the pick, **test it:** render each wind-up cue on the final costume, from the opponent's view and the player's camera, in each chamber's light, and check it reads at a glance. Check colour-blind pairs too (the parry spark's green against the KO red).

## Readable at a glance

- **Tell kinds apart by shape first,** then clothing and movement, and colour last. A staff monk carries a staff; a tiger stylist stands wide and low; an iron-palm master is heavy-built; a bandit wears a hood. A colour code fights the palette and fails colour-blind players.
- **Every colour has a job,** checked against what's behind it. If an arena's light changes, look at the tells and the interface again.
- The player and the opponent must never be confused in a clinch or a grab, from the player's camera or the opponent's side.

## How to judge art

- **In the game's own renderer, from the game's camera,** never by the generator's pictures or on a white background. The camera is third person behind the player, locked on to the opponent (FOV 55). Add a low angle and full-size close-ups of hands, face and feet.
- **In every state:** idle, each wind-up colour on, the strike, hit reactions, down, dizzy, kneeling, a grab, the win.
- **In every chamber's light,** not just one.
- **Motion needs motion.** Stills come from strips at the impact frame; effects are shot at 0.4 speed to catch their peak; for how something moves, give Chan a short clip or let Chan play it.
- **Before and after differ only by the change:** the same camera, light and settings, one picture job at a time, everything loaded at full detail.
- **Look at every picture yourself before sending it.** If a picture can't show the thing (an effect too small), say so instead of sending it.

## One change at a time, and Chan says go

- **Each look change is a trial behind a switch,** off by default (like the F3 feel kit).
- **Show three columns: today, half way, full.** The AI tends to go too far or not far enough; a middle column gets a decision in one round.
- **Give the cost before asking:** triangles by part, texture memory, and frame time measured on this machine.
- **Each stage is reviewed before the next:** concept image → model → rig → animation → effects. Nothing skips a stage.
- **Real options only when it's really a choice;** drop options that came out nearly the same. "Keep what we have" is always an option.
- Write each decision into the rulings.

## Performance budget

The development machine is a laptop with **Intel UHD 620 integrated graphics** (i5-8350U, 32 GB RAM; checked 6 Dec 2026). Until Chan names a target PC, treat it as the floor: the duel has two fighters plus effects and must hold its frame rate there.

- **Starting targets, to be measured, not trusted:** the hero about 20-30k triangles, enemies about 15-20k, one material each, 2K textures for the hero and 1-2K for enemies.
- **Every look change reports its cost** before and after, worst frames included, measured here.
- **Heavy effects follow a quality setting** (full, half, none); the lowest setting stays today's picture.
- **Prefer light, air and surface** (tone curve, colour grade, shadows, haze) over heavy geometry or photo textures.

## Models from other AIs or packs

- **Rebuild them in our look** and check them in our renderer with scripts that count, never the maker's claims or pictures (Hunyuan, Tripo, Mixamo, packs). `shaolin-3d-pipeline` has the checks.
- **One version of each thing.** A monk in the menu, the run map and the fight is the same model, never a prettier second copy.

## The brand

Chan decides the brand; Claude drafts and keeps it consistent with the art bible:
- the name in both scripts (少林三十六 / Shaolin 36), a logo or wordmark, the key art of the hero, the palette and the type;
- the human story: the Stefan3D video's point that players look for the person behind a game. Chan's own story of making Shaolin 36 is part of the brand. Sharing progress early (devlogs, clips) is how people find it; when and where is Chan's call.

## References to draw directions from (mood only, never traced)

- **Sifu** (Sloclap): a painterly "speed painting" look where the smallest detail is a brushstroke; Pak Mei taught by a real master; keyframed moves.
- **Phantom Blade Zero** (S-GAME): "kungfupunk"; ink-wash maps; temple-dawn light with volumetric light on ink particles.
- **Where Winds Meet:** separates wuxia (martial skill plus philosophy and elegance) from grounded kung fu. Shaolin 36 sits between the two: grounded strikes with wuxia 轻功 and 内功. How much fantasy shows is a direction for Chan to pick.
- **Ink-wash effects:** brush-stroke trails, ink stains where feet and strikes land (80.lv showcases); Shenzhou Saga's ink-wash look.
- **9 Monkeys of Shaolin:** another Shaolin monk fighting game, to know what already exists.
- **The real place:** 嵩山 Shaolin Temple's grey brick, timber halls, the pagoda forest (塔林) and stone steles (碑). Monks train in plain grey or earth-tone suits, not the ceremonial robes; leg wraps, cloth shoes and prayer beads are common. Some designs put burn marks (戒疤) on monks' heads: sources disagree on their history, so ask Chan.

## Sources

- Ramza Engine, *What I've learned making games with AI, part 2*, [r/aigamedev](https://www.reddit.com/r/aigamedev/comments/1yco6xd/what_ive_learned_making_games_with_ai_part_2_art/)
- Stefan3D, *Watch This Before You Start Making Your First Game With AI* (transcript in Chan's docx)
- [Game Developer: building the world of Sifu](https://www.gamedeveloper.com/design/from-inspiration-to-coherence-building-the-world-of-i-sifu-i-), [GDC: Kung-fu and Speed Painting](https://www.gdcvault.com/play/1028808/Kung-fu-and-Speed-Painting)
- [Epic Games Store: Phantom Blade Zero interview](https://store.epicgames.com/news/phantom-blade-zero-interview-kung-fu-combat-approachability-authentic-wuxia-homage), [PlayStation Blog: Where Winds Meet](https://blog.playstation.com/?p=410133)
- [80.lv: ink-style VFX in UE5](https://80.lv/articles/impressive-ink-style-vfx-created-in-unreal-engine-5), [80.lv: attack animations with ink VFX](https://80.lv/articles/check-out-these-awesome-attack-cloth-animations-featuring-ink-vfx)
- [Xbox Wire: 9 Monkeys of Shaolin's visual style](https://news.xbox.com/en-us/?p=144552)
- Monk clothing: [shaolin-kungfu.com, the kung fu uniform](https://shaolin-kungfu.com/kung-fu-uniform-significance-tradition-practicality-discipline/); 戒疤: [Wikipedia, Jieba](https://en.wikipedia.org/wiki/Jieba)
