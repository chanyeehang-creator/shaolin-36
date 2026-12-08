> Saved here on 6 Dec 2026 from Chan's download. Where it differs from `.claude/skills/shaolin-3d-pipeline` (the motion plan: driving the model from poses.csv instead of Mixamo clips; the move list, which has grown since PR #38), the skill is newer.

# Handover: Shaolin 36, adding 3D character models

_For Claude Code. Written 4 Dec 2026 from the project chat, the GitHub repo and the project files. Paste this whole file into your session (or save it as `docs/handover-3d-models.md`) and read it before touching anything._

## 0. Read this first: the repo may be behind

This handover was written from `chanyeehang-creator/shaolin-36` **main as of PR #38** (merge `0bfdf6b`, "Stick-figure fighters posed from frame data, wind-ups coloured by weight", 26 Nov 2026). Chan has kept working with Claude Code locally since then, so the local checkout is probably ahead.

Before you plan anything:

1. Run `git status`, `git log --oneline -20` and `git log origin/main..HEAD` to see what is local only.
2. Re-read `README.md`, `CLAUDE.md`, `docs/playtest.md`, `game/scripts/Mannequin.cs`, `src/Shaolin36.Core/Poses/` and `game/data/poses.csv`. Where they disagree with this file, **the code wins**; this file only adds the plan and research below.
3. Tell Chan what changed since PR #38 in two or three lines, so you both agree on the starting point.

## 1. The project in one screen

- **Game:** *Shaolin 36*, a third-person 3D roguelike of one-on-one Shaolin duels. Every win teaches the monk a technique (偷师). A demo run of 10 chambers with doors, rewards, growing enemies, a mini boss and a 200 HP boss exists.
- **Engine now:** Godot 4.7.2 **.NET (C#)**, with .NET 8 SDK.
- **Rules:** `src/Shaolin36.Core`, a plain C# library (netstandard2.1, C# 9: no records, no `init`, no C# 10+). **No Godot or Unity references.** Fixed 60 Hz tick (`Sim.TicksPerSecond`), positions in 1/60 cm integers (`FloorPoint`), seeded dice, so fights are deterministic.
- **Data:** every tunable number is in `game/data/*.csv` (`techniques.csv`, `rules.csv`, `feel.csv`, `brains.csv`, `poses.csv`, `run.csv`), validated by `tools/DataCheck`.
- **Godot side** (`game/`) only shows and drives the core: `Arena.cs`, `ArenaFeel.cs`, `ArenaRun.cs`, `Controls.cs`, `Main.cs`, `Mannequin.cs`.
- **Tests:** `scripts/test.sh` (data check + xUnit, 700+ tests at PR #38), `scripts/smoke.sh` (headless Godot boot, needs `GODOT`). CI (`.github/workflows/ci.yml`) runs all three.
- **Working rule (from CLAUDE.md, and the lesson of the YouTube reference):** one change, then test. Each brief is one change plus its tests plus one question for Chan to answer by playing.

### Moves that need animations (ids from `techniques.csv`)

| Category | Moves |
| --- | --- |
| 外功 waigong (strikes) | `luohan_quan_1..4` 罗汉拳 (冲拳 right punch, 连拳 left punch, 挑掌 rising palm, 收势重拳 finisher); `huxing_quan_1..3` 虎形拳 (扑, 剪, 虎扑) |
| 内功 neigong | `tiesha_zhang` 铁砂掌 heavy palm; `shihou_gong` 狮吼功 lion roar (energy) |
| 防身 fangshen | `timed_parry` 化绵掌; `yingqi_gong` 硬气功 held guard |
| 轻功 qinggong | `qinggong_dash` 冲步 dash; `zongyun_ti` 纵云梯 jump |
| 点穴 dianxue | `fengxue` 封穴 seal (with a 140 cm lunge on hit); `wuxiang_zhi_1..2` 无相劫指 |
| 擒拿 qinna | `qinna_shou` 小擒拿手 grab and throw; `longzhua_shou` 龙爪手 |
| 炼气 lianqi | `xianliao_shu` 仙辽术 heal; `yijinjing` 易筋经 |
| States (no technique) | stance/idle, walk (8 directions relative to lock-on), quick step (4 directions), hitstun, stagger, grabbed, thrown, knocked down, rise, roll, KO |

## 2. The engine plan: prototype in Godot, port to Unity if needed

What was actually decided, from the sources:

- **Chan's first concept doc (`Tab 1.md`) picked Unity** for its 3D animation tools, the amount of third-person combat tutorials, Humanoid retargeting, and a direct console route (consoles need Unity Pro, about US$2,310 a year per seat). It said prototyping in Godot is fine but warned you would rebuild for Unity later.
- **The build plan (thread "Plan the Shaolin 36 build", 23 Nov 2026) switched the start to Godot 4 .NET**, for three reasons:
  1. Claude Code can install and run Godot **headless in the cloud**, run tests and record clips without a person clicking. Unity can't do that there without a licence.
  2. It matches Chan's existing workflow: CSV/xlsx data, check scripts, staged briefs.
  3. **The combat rules live in an engine-free C# core, so they move to Unity unchanged.** The plan named a checkpoint at **Stage 5 (animation)**: if Godot's animation tools fall short there, port the presentation to Unity and keep the core.
- **The YouTube reference** (`Youtube AI build action game context.txt`) is the same path: a developer built the game in Godot 4.5 with capsules first, exported the frame data, rules and data as shared files, then rebuilt the presentation in Unity 6, which felt heavier and better. Unreal broke because it couldn't run without the editor open. Chan's note in that file: no Unreal; **the final game should be Godot and Unity**.

**What this means for the 3D work:** adding real models and animations *is* the Stage 5 checkpoint. So:

- Keep every art source file engine-neutral (FBX/GLB on a standard Mixamo humanoid skeleton) so the same files import into Unity as a Humanoid avatar.
- Keep animation *selection and timing* in the core or the CSVs, never in Godot-only resources (no AnimationTree state machine owning game logic). The engine only plays what the sim says.
- After the first animated duel works in Godot, ask Chan whether Godot's look and feel is good enough or whether this is the moment to start the Unity presentation layer. Don't decide that yourself.

## 3. Tools Chan wants to use

### 3.1 Tencent Hunyuan 3D (`https://hy3d.tencent.ai/`)

What I could confirm (Dec 2026):

- **Model:** Hy3D 3.6 launched 27 Nov 2026: up to about 2M faces, 8K PBR textures, aimed at characters, creatures, clothing and props from reference images ([TechNode](https://technode.com/2026/11/27/tencent-launches-hy3d-3-6-for-professional-3d-asset-generation/), [Sulat](https://news.sulat.com/2026/12/01/tencent-hy3d/)).
- **Free quota:** the global platform launched in Nov 2025 with **20 free generations a day for new creators** ([Tencent Cloud on X](https://x.com/tencentcloud/status/1993986997468156084), [PocketGamer.biz](https://www.pocketgamer.biz/tencent-rolls-out-hunyuan-3d-engine-for-ai-driven-asset-creation)); press on 3.6 mentions 5 a day on the Chinese site. **Chan sees a promo of 100 free generations a day on hy3d.tencent.ai right now.** I couldn't find it written up anywhere, so treat it as time-limited and use it while it lasts.
- **Features on the platform/API** (from the Tencent Cloud billing page): text-to-3D and image-to-3D (single or multi-view, sketch), **LowPoly** mode, **smart topology** (retopology into clean, lower-poly wiring, "Polygen 1.5"), **UV unwrap**, **texture generation**, **component splitting**, **rigging/skinning for humans and animals**, and **text-to-motion animation** ([Tencent Cloud billing](https://cloud.tencent.com/document/product/1804/123461)). Face count can be set (about 40k to 1.5M on the Pro API) ([Scenario guide](https://help.scenario.com/articles/5967392966-hunyuan-3d-models-the-essentials)).
- **Export formats:** GLB (mesh + PBR textures in one file) and OBJ are documented for the API, and Tencent offers a format-conversion step; I didn't confirm whether the site's download menu offers FBX directly. Take **GLB** (or FBX if offered); Blender converts either.
- **Topology:** raw generations are dense triangle meshes, not game-ready. Use the platform's LowPoly / smart-topology option or decimate in Blender before rigging. Hands and fingers are often fused; loose robes and long sleeves deform badly when auto-rigged.
- **Rigging:** the platform has its own rigging, but its skeleton naming isn't the Mixamo standard. **Use Mixamo for the rig** so every character shares one skeleton and every Mixamo animation fits. Try Hunyuan's rig only if Mixamo fails on a model.
- **Licence / commercial use:** I could not find the hosted platform's user agreement text. The open-source Hunyuan3D 2.x licence says Tencent **claims no rights in outputs you generate**, but it **does not apply in the EU, UK or South Korea**, and needs a separate licence above 1M monthly active users ([Hunyuan3D-2 licence](https://huggingface.co/tencent/Hunyuan3D-2/blob/main/LICENSE)). **Before shipping anything commercial, Chan should read and save a copy of the platform's terms** (link in the site footer). For a prototype, it's fine.

### 3.2 Adobe Mixamo (`https://www.mixamo.com/`)

- **Free** with an Adobe ID, no Creative Cloud needed. Characters and animations are **royalty-free for commercial use, including video games** ([Mixamo FAQ](https://helpx.adobe.com/ca/creative-cloud/faq/mixamo-faq.html)).
- ⚠️ **Mixamo excludes Enterprise/Federated IDs and accounts with a China country code** ([Mixamo FAQ](https://helpx.adobe.com/ca/creative-cloud/faq/mixamo-faq.html)). If Chan's Adobe account is set to China, it won't work; Hunyuan's own rigging + text-to-motion is the fallback.
- **Upload:** FBX (turn on *Embed Media* so textures come through), OBJ (zip the .obj, .mtl and textures together) or ZIP. One humanoid character, **T-pose (arms horizontal)**, facing **+Z (forward)**, about 1.7 to 2 m tall, transforms applied, one joined mesh with no loose or internal parts. Then place markers on chin, wrists, elbows, knees and groin ([Adobe help](https://helpx.adobe.com/creative-cloud/help/mixamo-rigging-animation.html), [Tripo guide](https://www.tripo3d.ai/blog/rig-ai-generated-character-for-mixamo)). Adobe doesn't publish a poly limit; keep characters **under about 50k vertices** for reliable rigging and real-time use.
- **Download settings:**
  - Character, once: **FBX Binary, With Skin, T-pose** (no animation).
  - Each animation: **FBX Binary, Without Skin, 30 fps** (or 60), **Keyframe Reduction: none**.
  - Tick **In Place** for anything that travels (walks, dash, lunges): the core moves the fighter, so the animation must not.
  - Use the **Overdrive** slider to speed a clip up, but final timing is set in code (see §5), so don't fight it in Mixamo.

## 4. Pipeline

### Step 1: Generate (Hunyuan 3D)
- Best results come from **image-to-3D**: make or pick a clean front-view concept image first (character centred, neutral grey or white background, even light, full body, **T-pose**, feet apart), then generate. Use multi-view (front/side/back) for the main characters.
- Download **FBX or GLB**, plus the highest-detail version as an archive.

### Step 2: Clean up (Blender 4.x, free)
1. Import, delete stray bits, **Merge by Distance**, join into one mesh.
2. If the platform didn't already make a low-poly, **Decimate** to about 20k to 40k triangles (characters) or 2k to 10k (props).
3. Fix the pose if the arms aren't horizontal; set scale to about 1.75 m; face +Z (in Blender: -Y forward); **Apply All Transforms**.
4. Export **FBX, Embed Textures** (Path Mode: Copy, embed on).

### Step 3: Rig (Mixamo)
Upload, place markers, check the preview, then download the **T-pose with skin**. Put it in the repo at `game/art/characters/<name>/<name>.fbx`.

### Step 4: Animations (Mixamo)
Download each clip **Without Skin, In Place**. Mixamo search terms to try (names change, check previews; prefer clips with a clear wind-up then snap):

| Game move | Mixamo search terms |
| --- | --- |
| stance / idle | `martial arts idle`, `fight idle`, `boxing idle` |
| walk (8-way), quick step | `walking` (fwd/back/left/right strafe), `fight step`, `dodge` |
| 罗汉拳 1-4 | `jab`, `cross punch`, `uppercut`, `punching` (finisher), `hook` |
| 虎形拳 1-3, 铁砂掌, 无相劫指 | `palm strike`, `martial arts`, `kung fu`, `elbow punch` |
| 狮吼功 | `shout`, `battlecry`, `taunt` |
| 化绵掌 / 硬气功 | `block`, `center block`, `body block` |
| 轻功 dash / 纵云梯 | `dash`, `roll`, `jump`, `flip` |
| 擒拿 grab / throw / grabbed | `grab`, `throw`, `wrestling`; victim: `thrown`, `being grabbed` |
| hitstun, stagger, knockdown, rise, KO | `head hit`, `hit reaction`, `stomach hit`, `knocked down`, `getting up`, `stand up`, `death` |
| heals (仙辽术, 易筋经) | `meditating`, `powering up`, `praying` |

Put clips in `game/art/anims/<move_id>.fbx`. Keep the Mixamo clip name in the manifest (§6).

### Step 5: Import into Godot 4.7
- Godot 4.3+ imports FBX natively (ufbx); GLB also works. In the **Advanced Import** dialog on the character:
  - **Skeleton3D → Retarget → Bone Map: new BoneMap, Profile: `SkeletonProfileHumanoid`.** Mixamo's `mixamorig:` names mostly auto-map; check the red/green dots and fix any.
  - Rest Fixer: **Overwrite Axis** on, **Fix Silhouette** on if the T-pose looks off.
- Import each animation FBX as **Animation Library** with the **same BoneMap**; Remove Tracks → *Unmapped Bones* and *Except Bone Transform*. All clips then target the unified humanoid bone names and fit every character.
- Docs: [Retargeting 3D skeletons](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/retargeting_3d_skeletons.html). Community helpers exist for Mixamo batches (e.g. *Mixamo Animation Batcher*, *MixaBridge* in the Godot Asset Library).

### Step 6 (later, if porting): Unity
Import the character FBX, **Rig → Animation Type: Humanoid**, Avatar *Create From This Model*. For each animation FBX: Humanoid, **Copy From Other Avatar** (the character's), Loop Time for idles and walks, **Bake Into Pose** root rotation/position with *Original* basis so the clip never moves the fighter ([Unity discussion](https://discussions.unity.com/t/how-to-getting-mixamo-and-unity-to-work/715933)). Same source files, no re-rigging.

## 5. How the model plugs into the game (the important part)

**The animation shows the sim; it never drives it.** Hitboxes, reach, `hit_angle`, frame data, step-in, knockback and hit-stop stay exactly where they are. A model that swings late must not make a hit land late.

Suggested approach, built in small briefs:

1. **Brief A: one model standing in.** A `FighterModel` node next to `Mannequin` that loads the rigged monk, follows the fighter's position and facing, and plays idle. Toggle with a key (like F3) so the stick figure stays available for debugging. Smoke test boots with it.
2. **Brief B: sample, don't play.** For each fighter state/move, pick a clip and **set its time from the sim each tick** (`AnimationPlayer.Seek(t, true)` or an `AnimationMixer` with manual advance), never let it free-run. Map sim frames to clip time with three keys per clip:
   - `windup_at`: the clip time of the cocked pose,
   - `impact_at`: the clip time where the fist/palm lands,
   - `end_at`: back to neutral.
   Startup frames map onto `0..impact_at` (reaching the wind-up halfway through startup, like the stick figure does now), active frames hold around `impact_at`, recovery maps onto `impact_at..end_at`. The impact pose then lands **on the first active frame**, whatever the clip's own speed.
3. **Brief C: data, not code.** Put that mapping in a new sheet, e.g. `game/data/anims.csv` (`id, clip, windup_at, impact_at, end_at, loop`), keyed by technique id or state name like `poses.csv` is, falling back to the category as `poses.csv` does. Add rows to `tools/DataCheck` so a missing clip or `impact_at > end_at` fails CI. The timing maths is pure and belongs in the core (`Poses/MoveTimeline.cs` already does this for the stick figure), so it gets xUnit tests and ports to Unity.
4. **Brief D: hit-stop and states.** During `FeelClock` hit-stop, freeze the sampled time. Add hitstun, stagger, grabbed/thrown, down, rise and roll. For grabs, snap the victim to an attach point; the throw distance (130 cm) still comes from the core.
5. **Brief E: wind-up colours on the model.** Keep the weight colours (yellow light, orange medium, crimson heavy, violet energy, white/orange flash for grabs) as an emissive rim or material overlay, since that tell is a gameplay feature. *Done 7 Dec 2026:* the ink shaders take a `tell_color` and `tell_amount` (a glow in from the rim, a tint over the paper tones, a coloured and thicker outline; the black ink stays ink), set by `FighterModel.Tell` from `Arena.ModelTell` (the stick figure's wind-up colour and glow ramp, armour included; the other state colours stay off the model). Film it with `scripts\pose-shots.bat tells --model` (on the arena's colours).
6. **Brief F: enemies.** Swap enemy archetypes and the boss to their own models on the same skeleton.

`poses.csv` stays as the fallback and the source of truth for "what the tell looks like"; when the stick figure and the model disagree, adjust the clip's keys, not the frame data.

**Testing:** headless Godot can't judge looks, so add core tests for the timing maths and the data check, keep `scripts/smoke.sh` booting with models loaded, and take a screenshot at the impact frame of each move for Chan to check.

**Repo hygiene:** binary art is big. Track `*.fbx *.glb *.png *.jpg` with **Git LFS** before the first model is committed, and keep raw high-poly downloads out of the repo (a local `art-source/` folder in `.gitignore`).

## 6. Batch-generating while the free promo lasts

Goal: spend the free quota on **many candidates now**, choose and clean later. Each day, generate in this order:

1. **Main monk (player):** 5 to 10 variants. Most important.
2. **Enemy archetypes:** one per chamber style, about 3 variants each. For example: novice monk, staff monk (staff as a separate prop), tiger-style fighter, iron-palm master, bandit, qinna grappler, female wuxia swordswoman (weapon as a prop), boss abbot / 魔僧.
3. **Arena props:** 木人桩 wooden dummy, incense burner, stone lanterns, pillars, doors (one per reward rarity), medicine bottles, scrolls, prayer beads, drums, bells.

**Prompt template (characters):**
> Full-body 3D game character, Shaolin warrior monk, **T-pose, arms straight out horizontal, legs slightly apart**, front view, **fitted** grey cotton training clothes with short sleeves and wrapped shins, cloth belt, bald head, calm face, **separate fingers**, clean silhouette, stylized realistic, game-ready, plain light grey background, even lighting, no weapon, no cape.

**Rules that save rigging pain:**
- Always say **T-pose, arms horizontal, front view, full body, plain background**.
- **Fitted clothing**: no long flowing robes, wide sleeves, capes or long hair for anything that will fight. Those can come later as cloth or separate meshes.
- **No props in hands**: weapons, beads and staffs are separate generations attached to hand bones.
- One character per image; same style words every time (pick one, e.g. "stylized realistic, hand-painted textures") so the cast matches.
- For image-to-3D, make the concept image first in an image tool with the same template, then feed it in; use front + side + back images for the hero.
- Set face count low (or LowPoly on) for enemies and props; keep one high-detail version of the hero.

**Keep a manifest** (`art-source/manifest.csv`): `date, file, prompt, type (char/prop), chosen (y/n), notes`. Name files `YYYYMMDD_<type>_<name>_<n>.glb`.

## 7. Questions for Chan (answered 7 Dec 2026)

- Is the Adobe account outside the China region (Mixamo requirement)? **No Adobe account yet; Chan is in Malaysia, so a new free account should work.** If Mixamo refuses it, use Hunyuan's rigging.
- Art style: stylized or realistic? **Stylized, after 姜云行's illustrations for 金庸's wuxia novels, in black, white and grey with 水墨 ink-wash** (`.claude/skills/shaolin-art-direction`).
- After Brief B, is Godot's animated look good enough, or start the Unity presentation layer (the Stage 5 checkpoint)? **The model moves in Godot first; Chan decides later when to move to Unity.** Brief B itself changed: the model is driven from poses.csv, not Mixamo clips (`.claude/skills/shaolin-3d-pipeline`, stage 7).

## Sources

- Repo: `README.md`, `CLAUDE.md`, `game/data/poses.csv`, `src/Shaolin36.Core/Poses/Joint.cs`, PR #38
- Project files: `Tab 1.md` (concept doc, Unity vs Godot), `Youtube AI build action game context.txt`; project thread "Plan the Shaolin 36 build" (build plan: Godot first, Stage 5 checkpoint)
- [TechNode: Tencent launches Hy3D 3.6](https://technode.com/2026/11/27/tencent-launches-hy3d-3-6-for-professional-3d-asset-generation/)
- [Sulat: Hy3D 3.6 with 8K textures](https://news.sulat.com/2026/12/01/tencent-hy3d/)
- [Tencent Cloud on X: 20 free generations a day](https://x.com/tencentcloud/status/1993986997468156084)
- [PocketGamer.biz: Hunyuan 3D engine global launch](https://www.pocketgamer.biz/tencent-rolls-out-hunyuan-3d-engine-for-ai-driven-asset-creation)
- [Tencent Cloud: Hunyuan 3D billing and features](https://cloud.tencent.com/document/product/1804/123461)
- [Scenario: Hunyuan 3D models, the essentials](https://help.scenario.com/articles/5967392966-hunyuan-3d-models-the-essentials)
- [Hunyuan3D-2 community licence](https://huggingface.co/tencent/Hunyuan3D-2/blob/main/LICENSE)
- [Adobe: Upload and rig characters with Mixamo](https://helpx.adobe.com/creative-cloud/help/mixamo-rigging-animation.html)
- [Adobe: Mixamo FAQ](https://helpx.adobe.com/ca/creative-cloud/faq/mixamo-faq.html)
- [Tripo: Rigging an AI-generated character for Mixamo](https://www.tripo3d.ai/blog/rig-ai-generated-character-for-mixamo)
- [Godot docs: Retargeting 3D skeletons](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/retargeting_3d_skeletons.html)
- [Godot Asset Library: Mixamo Animation Batcher](https://godotengine.org/asset-library/asset/5079), [MixaBridge](https://www.godotengine.org/asset-library/asset/5096)
- [Unity discussions: Getting Mixamo and Unity to work](https://discussions.unity.com/t/how-to-getting-mixamo-and-unity-to-work/715933)
