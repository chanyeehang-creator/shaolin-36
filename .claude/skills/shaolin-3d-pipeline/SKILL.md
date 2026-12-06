---
name: shaolin-3d-pipeline
description: Shaolin 36's pipeline for 3D characters, props and their motion - concept images, Hunyuan 3D (or Tripo) generation and prompt rules, the candidate manifest, Blender clean-up and scripted gates (size, T-pose, topology, hands, silhouette against the concept, colours, proportions against the stick figure), rigging (Mixamo or Hunyuan), Godot import, driving the rigged model from the game's own poses.csv, hand forms, secondary motion, video mocap, Git LFS and licences. Use when making, checking, rigging, importing or animating any 3D model, or planning that work.
---

<!-- Written for Shaolin 36 on 6 Dec 2026 from: the 3D handover of 4 Dec 2026 (docs/handover-3d-models.md); Chan's "online reference claude.docx" (r/ClaudeCode "Why is claude so bad at model creation", r/aigamedev's art-direction post, an "AI combat animations: what you can realistically expect" post, Stefan3D's video); ideas from Joe975/mesh-jig (MIT, https://github.com/Joe975/mesh-jig); research on 6 Dec 2026. Sources at the end. -->

# Shaolin 36 3D pipeline

## Where we are (6 Dec 2026)

- No models yet. Chan will share the vision and the main character's design first; then **only the main character** is generated (`shaolin-art-direction` comes first).
- **This machine:** a laptop with Intel UHD 620 integrated graphics, an i5-8350U and 32 GB RAM, with **no NVIDIA GPU**.
  - Local generators (ComfyUI with Trellis 2, local Hunyuan) and local AI mocap (RGB Mocap) need an NVIDIA GPU, so they won't run here. Use hosted services.
  - Blender runs fine here for clean-up, scripted checks and renders (CPU or the integrated GPU), but it isn't installed yet. Ask Chan before installing it (the portable zip from blender.org needs no installer).
- **Claude can't make images.** Chan makes concept images in an image tool (Hunyuan's own text-to-image, Gemini or another) from prompts Claude writes. Claude can read and check them.
- Git LFS 3.7.1 is installed; the repo doesn't use it yet. `.gitattributes` already marks `*.glb *.fbx *.png *.jpg` as binary.

## Hard rules

1. **The animation shows the simulation; it never drives it.** Hitboxes, reach, frame data, steps, knockback and hit-stop stay in the core and the CSVs. A model that swings late must not make a hit land late.
2. **Engine-neutral sources.** GLB or FBX on a standard humanoid skeleton, so the same files import into Unity as a Humanoid if the Stage 5 checkpoint moves the presentation there (Chan decides that after the first animated duel, not Claude). Animation choice and timing live in the core or the CSVs, never in a Godot-only state machine.
3. **Judge in our renderer, from our camera** (`shaolin-art-direction`), never by the generator's own pictures.
4. **Every candidate passes the gates below before Chan sees it in the game,** and Claude reports the numbers.
5. **Each stage is reviewed by Chan before the next:** concept → model → rig → motion → effects.
6. **Binary art goes through Git LFS** (`git lfs track "game/art/**"`) before the first model is committed. Raw downloads stay in `art-source/` (git-ignored) with a manifest. Check the GitHub account's LFS quota.

## Expectations (from the posts Chan shared)

- AI plus rules (joint limits, clipping checks) gets *plausible* motion, not *polished* combat animation. One developer spent two weekly Claude Max limits on one sword swing and found it not worth it.
- Building a character from scratch in Blender code gets a stiff, toy-like result. Generate the model with a 3D generator, then clean, rig and check it with Blender scripts.
- **Shaolin 36's advantage:** weeks of Chan-approved key poses, matched to real Shaolin references and timed to the frame data. The plan below reuses them rather than starting again from generic clips.

## Stages

### 1. Concept images (Chan makes them, Claude writes the prompts and checks them)

- **Front, side and back, in a T-pose** (arms straight out level, legs a little apart), full body, one character, plain light grey background, even light, the same style words every time (from the art bible).
- **Proportions that match the stick figure** where possible: hips at 96 cm, shoulders about 1.40 m, thigh 44 cm, shin 44 cm, upper arm 29 cm, forearm 27 cm, total about 1.75 m (`game/scripts/Mannequin.cs`). The approved poses were solved for these lengths: grab contacts, palms on the floor, the hold distances. Different proportions move the hands.
- **Rig-friendly design:**
  - fitted clothes; short sleeves or sleeves wrapped at the wrist; leg wraps; a tied sash;
  - no long robes, wide sleeves, capes or long hair on a fighter yet (they deform badly when auto-rigged; they come later as separate cloth pieces on spring bones);
  - **separate, spread fingers** (hand forms need finger bones);
  - nothing in the hands (staffs, beads and props are separate models attached to bones).
- Check each image before generating: `pose-from-reference/scripts/mark_refs.py grid` puts a grid on it to read the proportions off.

Prompt starting point (the art bible replaces the style words):
> Full-body character sheet, front view / side view / back view, Shaolin warrior monk, T-pose with arms straight out horizontal, legs slightly apart, fitted grey cotton training clothes, sleeves wrapped at the wrists, wrapped shins, cloth sash, cloth shoes, bald head, calm focused face, separate spread fingers, no weapon, no cape, nothing in the hands, <style words>, plain light grey background, even lighting.

### 2. Generate (Hunyuan 3D first; Tripo as a second opinion)

- **Image-to-3D from the multi-view concept.** Generate several variants while the free quota lasts. Keep the high-detail version as well as a low-poly or smart-topology one.
- If the face or hands come out poor: generate the head (or hands) separately at higher detail, put the parts together in Blender and bake the fine detail into normal maps (Stefan3D's approach).
- **Name and log every file:** `art-source/YYYYMMDD_char_<name>_<n>.glb`, and a row in `art-source/manifest.csv` (`date,file,tool,prompt_or_image,type,chosen,notes`).

### 3. Gates: scripted checks in Blender (headless), numbers to Chan

Run with `blender -b -P <script> -- <args>`. Write the scripts into `scripts/` here the first time they're needed, and test them on a real download. Ideas adapted from mesh-jig: freeze the concept crops and cameras before comparing; keep every candidate's result in a ledger; keep the numbers apart from a visual critique.

| Gate | Check (starting thresholds, tune with Chan) |
|---|---|
| Opens | file imports; count of objects, meshes, materials, textures and their sizes |
| Contract | one body mesh (named extras allowed: eyes, beads); transforms applied; feet on the floor; height 1.70-1.80 m (hero 1.75); faces the expected way |
| T-pose | upper arms within 10 degrees of level; legs apart |
| Topology | triangles within budget (hero about 20-30k after clean-up); no non-manifold edges, loose parts, hidden inner faces or zero-area slivers; normals consistent; UVs present |
| Hands | five separate fingers on each hand (no mittens); close-up renders front and back |
| Silhouette | orthographic front, side and back renders framed like the concept; silhouette overlap (IoU) per view against the concept |
| Colour as drawn | rendered in the game's light; big areas measured against the reserved gameplay colours (`shaolin-art-direction`) |
| Proportions | after rigging: joint heights and limb lengths against Mannequin.cs |
| Deformation | after rigging: the rig driven into the hardest approved poses, rendered front and side (below) |
| In game | imports in Godot with every bone mapped; stands in the arena; a picture from the game camera; frame rate with two models on this laptop |

**The deformation set** (the hardest keys in poses.csv): 铁砂掌's horse stance with an arm overhead, 罗汉拳 3's high kick, 扫堂腿's full-squat pivot and floor palm, 龙爪手's low crouch, 瞬身术's tuck, the kneel, `down` and `down_hit`, 硬气功's deep bow. Look for collapsing elbows, knees and hips, twisted wrists (candy-wrapper), torn sleeves or belt, and hands passing through the body.

### 4. Clean up (Blender)

Delete stray bits, merge by distance, join into one mesh, reduce to the budget (or use Hunyuan's smart topology), fix the T-pose if needed, scale to 1.75 m, apply all transforms, export FBX with embedded textures (or GLB).

### 5. Rig

- **Mixamo** gives one shared skeleton that Godot and Unity both map. Upload FBX (embedded textures) or a zipped OBJ, place the markers, and choose the skeleton **with fingers** (Standard, 65 bones). Download once: FBX Binary, With Skin, T-pose.
  - Mixamo refuses Adobe accounts with a China country code. If Chan's is one, use Hunyuan's auto-rig (FBX with skin weights) and map its bone names instead.
- Neither auto-rig gives a jaw or eye bones. The face (eyes that look at the opponent, a blink, the roar's open mouth) needs eye meshes parented to the head, or blend shapes. Plan it with the art bible.
- Put the rigged character at `game/art/characters/<name>/<name>.fbx` (or .glb).

### 6. Import into Godot 4.7

Advanced Import on the character: Skeleton3D → Retarget → a new BoneMap with the profile `SkeletonProfileHumanoid` (Mixamo's names mostly map themselves; fix any red dots); Rest Fixer with Overwrite Axis on, so every character's bones share the same axes. Docs: [Retargeting 3D skeletons](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/retargeting_3d_skeletons.html).

### 7. Motion: drive the model from our own poses (recommended; needs Chan's OK)

The handover proposed Mixamo clips sampled by the simulation (Brief B: `windup_at`, `impact_at`, `end_at` per clip). The research changes the recommendation: **drive the skeleton from the poses Chan already approved,** and use clips only where they add something.

Why:
- Mixamo has no Shaolin forms. Its "martial arts" and boxing clips would replace weeks of reference-matched poses with generic ones.
- The poses are already timed to the frame data by `MoveTimeline`, so the impact pose lands on the first active frame, hit-stop freezes it, and grabs line up both fighters. All of that comes for free.
- One source of truth: tuning a pose in poses.csv changes the stick figure and the model together, and the pose tools (pose_fk, strips, comparison sheets) keep working.
- It ports: poses.csv and the core move to Unity unchanged; only the bone mapping is redone there.

How (small briefs, one change then test, as CLAUDE.md says):
- **A. One model standing in.** A `FighterModel` node beside `Mannequin`, following the fighter's position and facing, toggled with a key so the stick figure stays for debugging. Smoke test boots with it.
- **B. Joints to bones.** Each frame, take the same joint angles the Mannequin gets from the pose tracker and set the bones (a `SkeletonModifier3D` or bone poses set after any animation): hips → Hips (and `body` turns the whole figure); chest → spread over the spine bones (for example 30/35/35%) so the back bends smoothly; head → Neck and Head (for example 30/70%); arm → UpperArm (with a little shoulder lift above about 90 degrees); elbow → LowerArm; leg → UpperLeg; knee → LowerLeg. Keep the game's foot levelling first, so the model and the stick figure stand the same way.
- **C. Match the proportions.** Measure the model's bone lengths, set Mannequin.cs and `pose_fk.py` to them (they must stay copies of each other), and re-run `pose_fk.py check` and the pose tests, so floor palms, grab contacts and feet are right on the model.
- **D. What the stick figure never had:**
  - **hand forms** per key (a new pose field: fist, palm, claw... see `shaolin-wushu-movement`), eased in during the wind-up;
  - **forearm twist** for 滚出滚入;
  - **ankles and toes:** level the foot with the ankle where that looks better than the knee (it fixes toes digging into the floor in deep crouches);
  - **eyes** on the opponent (Godot's LookAtModifier3D), a breath in the idle.
- **E. Secondary motion, look only:** sleeves, sash, beads and leg-wrap ends on spring bones (Godot's SpringBoneSimulator3D), lagging and settling after each snap.
- **F. Wind-up colours on the model:** an emissive rim or overlay per cue, tested on the costume (`shaolin-art-direction`).
- **G. Enemies** on the same skeleton, then the boss.

Clips still have uses: as a reference for weight and follow-through, for moments that have no poses (an entrance, a salute, a victory), or if a key-posed move still looks stiff after polish.

**Video mocap** of Chan's reference footage is a polish option for a move that key poses can't make fluid. Hosted tools only on this laptop (Rokoko Vision, Plask, QuickMagic, PINOC export FBX; check each one's licence for commercial use; free tiers are often personal-use only). Fast strikes, spins and self-occlusion are their weak spot. Prefer reading key poses off the capture back into poses.csv over shipping the raw clip, so there is still one source of truth.

### 8. Testing

- Core tests for any timing or mapping maths that lives in the core; `scripts/test.sh`.
- `scripts/smoke.sh` boots with the model loaded.
- Pictures for Chan: the deformation sheet, the impact frame of each move from the game camera and the opponent's view, and a strip (`scripts\pose-shots.bat`) once the pose shots can render the model.

## Licences and terms

- **Hunyuan 3D:** save a dated copy of the hosted platform's terms before anything ships. The open-source Hunyuan3D licence claims no rights in your outputs but doesn't apply in the EU, UK or South Korea, and needs another licence above 1M monthly users.
- **Mixamo:** free, royalty-free for games; not for China-region or enterprise Adobe IDs.
- **Tripo, mocap tools:** read each plan's commercial terms.
- Note in the manifest which tool made each file; stores may ask about AI use, and the honest answer comes from the manifest.

## Sources

- Handover: docs/handover-3d-models.md (Hunyuan 3D features, Mixamo settings, Godot import, the Unity checkpoint)
- [Tencent Cloud: Hunyuan 3D auto rigging](https://www.tencentcloud.com/techpedia/148272?lang=en), [smart topology](https://www.tencentcloud.com/techpedia/148294?lang=en)
- [Adobe: Mixamo FAQ](https://helpx.adobe.com/ca/creative-cloud/faq/mixamo-faq.html)
- [Joe975/mesh-jig](https://github.com/Joe975/mesh-jig) (MIT): reference views, silhouette overlap, ledgers and gates
- [r/ClaudeCode: Why is Claude so bad at model creation](https://www.reddit.com/r/ClaudeCode/comments/1y0f0k2/why_is_claude_so_bad_at_model_creation_and_how/)
- [Godot: the design of SkeletonModifier3D](https://godotengine.org/article/design-of-the-skeleton-modifier-3d/)
- Video mocap: [Rokoko Vision](https://www.rokoko.com/products/vision), [Plask](https://plask.ai/en-US), [PINOC](https://viggle.ai/pinoc), [ActionVFX on RGB Mocap](https://www.actionvfx.com/blog/rgb-mocap-free-ai-motion-capture)
