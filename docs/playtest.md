# First playable test: how to play it

**虎鹤双形 and the command list (new, Chan 2026-12-23).** In practice (F4), put 虎形拳 and 鹤形拳 on two buttons. What to look at:

- **The finisher:** any 虎形拳 hit straight into 鹤形拳's button, or any 鹤形拳 hit (from the 1st kick on) straight into 虎形拳's, plays 虎鹤双形: left upper strike, right upper strike, double palm. Another move in between breaks it (虎形拳, 扫堂腿, 鹤形拳); one before does not (罗汉拳, 虎形拳, 鹤形拳).
- **Its price:** 30 stamina at once, and no quick step or 轻功 until just before it ends (0.38 s after the double palm; it ends at 0.53 s). Whiff it and you should feel it.
- **Its look:** a first pass from the references. The keys are `huhe_shuangxing_1` to `_3` in the hand studio.
- **The command list:** pause a run, 绝技, and go down your buttons. Presses only, with a note only for a special effect.

**Visual update, phase 4: fighters and shadows (rules, timing and data unchanged).** There are no wind-up rings: after Chan's playtest an attack is announced only by the enemy's own movement. What to look at:

- **Read the body.** Fight the novice, the monk and the master, and parry from the arms, legs and lean alone. Note any two wind-ups you mix up: the fix is the pose.
- **You:** paper skin, a flat grey robe and one black sash. **Them:** the novice mostly black, the monk mostly white, the master a mix.
- **The shadow** has a ragged brush edge. Walk, jump and get knocked down, and check the edge stays calm.
- **F5** still shows the stick figures, plain now. **F10** brings back their state colours and the legend (a debug aid); **F8** outlines a strike's reach.

**Visual update, phase 2: line (rules, timing and data unchanged).** What to look at:

- **The fighters' outline** is heavier and keeps the same thickness on screen at any distance: walk to the back of the room and back. It swells slightly underneath and to the right, like a brush.
- **Inside the outline** the lines are a third as thick: an arm across the chest, a fold in the cloth. Watch hands, kicks and punches thrown straight at the camera, and judge whether the poses read.
- **When you overlap your opponent,** your outline keeps you apart from them.
- **The room's lines** are thinner, so the fighters stand out from it.

**Visual update, phase 1: the base look (rules, timing and data unchanged).** The game is now drawn as ink on warm paper (`docs/visual-update-plan.md`). What to look at:

- **The fighters:** you and your opponent start as the 3D models (F5 goes back to the stick figures). Each is flat paper and solid ink, with no shading; your robe is one flat grey, the only grey on any fighter. The novice is mostly black, the monk mostly white, the master half and half.
- **The shadow:** a solid black pool under each fighter's feet. Jump with 纵云梯: it shrinks as you rise and grows as you land. Knocked down, it stretches under the body.
- **The room:** paper and black lines, with black only inside the racks, beyond the doors and on the iron. No window light and no soft shadows. F6 shows the plain floor, a metre grid on paper.
- **Wind-ups:** the 3D models show no wind-up colour: read the opponent's pose.
- **Still the old way:** the HUD's bars and floating text (phase 6), the coloured sparks and hit flash (until the ink marks), the see-through pause and run screens (phases 7 and 8). The HUD's words are in ink so they can be read on paper.

**Visual update, phase 0 (nothing changes in the game):** the groundwork for bringing the game in line with Chan's brand guideline (`docs/visual-update-plan.md`). The brand's colours, line weights and type sizes now live in one file, `game/scripts/Brand.cs`. `scripts\test.bat` also runs the brand check (the copy matches the brand folder's `tokens.json`, and no new colour is typed into the game). `scripts\fight-shots.bat docs\visual-update\phase-0` films a scripted fight in the real arena at set moments and checks each picture against the brand (`frame-check.md` in that folder). Play as before: the look changes from phase 1.

**New in this build: 扫堂腿, the third 外功, and the sweep (section "扫堂腿 and the sweep" below): the run now starts with three scrolls to choose from. Tap 扫堂腿 for two low kicks (press again for the second), or hold it to charge one slow, strong sweep that takes anyone's legs out, whatever their poise. This is step 5 of 5 of the poise update.** Step 4 (last build): 撞墙 walls and the kneel (section "撞墙: walls and the kneel" below): the edges of the floor are now invisible walls. A fighter pushed hard into one by an attack hits the wall: 30% of their max stamina and 3 damage, with no extra stun. If that empties their stamina they drop to one knee for 0.75 s, unable to act or escape, until the first hit. This is step 4 of 5 of the poise update. Step 3: 眩晕 dizzy and the new 狮吼功 (section "眩晕: dizzy"): 狮吼功 no longer knocks down; a roar that lands on a fighter with no poise left who isn't blocking pushes them back 80 cm as before and leaves them dizzy for 1 s, and the ring also strikes a fighter lying down. Step 2: 架势 poise (section "架势: poise"): rare enemies, 试炼 Trial mini bosses, the chamber 10 mini boss and the boss (and the monk and master in practice) no longer flinch from every hit; the hit that breaks their poise makes them stumble, and grabs only catch them once it's broken or they're staggered. Step 1: 三路 hit heights (上路, 中路, 下路), Chan's new weights, a hit pose for each height, and 下路 strikes on a fighter lying down (section "三路: hit heights"). Last build: all 12 窍门 knacks and the 顿悟之房 Awakening door, combo chain numbers and the dodge cancel; and the 20-chamber run (Chan's new roguelike design, `docs/action list.docx`). The game opens on a 20-fight run with a mini boss in chamber 10 and the boss in chamber 20 (section "The demo run" below). Press **F4** at any time between fights to switch to the old practice arena (you against an opponent brain or the training dummy, with the loadout menu), and F4 again to go back to the run.

You (the jade-green stick figure, with the camera behind you) against an opponent (the slate-grey stick figure) on a square floor in full 3D. The opponent has a brain: it watches you, comes in to attack, parries strikes it sees coming, steps aside, punishes your mistakes and backs off when it's out of breath (section 5, "The opponent brain").

## 三路: hit heights (new, Chan)

Every hit now lands somewhere: **上路** the head, **中路** the body or **下路** the legs (the `height` column in techniques.csv; DataCheck makes every move that hits say which). In this step the height changes how the hit looks and what it can reach. Poise (架势) comes in step 2.

- **How they reel (look only):** struck 上路, the head snaps back and twists aside and the arms fly up; 中路, the chest caves in and they bend back; 下路, they lose their balance, hips twisting, a knee buckling and both hands coming up in front to catch the balance. The hitstun is just as long as before. To see the poses: `scripts\pose-shots.bat hitstun.high hitstun.mid hitstun.low down_hit`.
- **下路 hits a fighter lying down.** Only a 下路 strike does, and only once they've landed from the fall (in the 0.3 s fall everything passes over). It's **damage only**: they stay down, aren't pushed along the floor, and their time down isn't extended (they rise at the same moment as if nobody had hit them). **At most 2 floor hits per knockdown** (`down_hits_max` in rules.csv); after that everything passes over again. On the floor they flinch: knees pulled up and the head lifted for 0.1 s, then easing back flat over 0.3 s. "Floor hit!" floats over them.
- **Right now the one 下路 strike that can hit the floor is 虎形拳 hit 1 (the pounce)**, and since step 3 狮吼功's ring (中路, but it strikes the floor too). Hit 2 (the roll) is 中路, so after a floor hit it rolls over them. 龙爪手's 3 strikes are 中路, 上路, 下路, but a grab never catches a fighter on the floor.
- **The opponents strike you on the floor:** each time you're knocked down, the monk (40%) and the master (70%) may come in and pounce on you with 虎形拳 hit 1 if they carry it; the novice never does (`down_hit` in brains.csv). It's one go per knockdown. Get up or roll away as soon as `down_min` lets you.

**The heights and weights on the sheet (Chan's):**

| Move | Weight | Height |
|---|---|---|
| 罗汉拳 1, 2, 3 | light | 中路 |
| 罗汉拳 4 | medium | 中路 |
| 虎形拳 1 (pounce) | medium | 下路 |
| 虎形拳 2, 3 | light | 中路 |
| 铁砂掌 | heavy | 中路 |
| 打穴冲指 | **medium** | 中路 |
| 无相劫指 1, 2 | light | 上路 |
| 小擒拿手 (the kick) | medium | 中路 |
| 龙爪手 (3 strikes) | light | 中路, 上路, 下路 |
| 狮吼功 | energy | 中路 |

**One weight per hit is used everywhere**: clashes and 硬气功's block cost now, poise in step 2. So:

- **Clashes change.** 罗汉拳 hit 1 is light now: it **loses** a clash to a 打穴冲指 wind-up (medium) and to the 罗汉拳 finisher (medium), where it used to break through or bounce off. 罗汉拳 1-3 against each other bounce off. 打穴冲指 now breaks through a light move in its plain clash frames. The opponents only go for clashes they don't lose, so the master no longer clashes your 打穴冲指 with 罗汉拳 hit 1 (it's too slow for the perfect frames).
- **Blocks get cheaper or dearer.** 硬气功 costs 6 stamina for a light hit, 10 medium, 16 heavy as before, so blocking 罗汉拳 1 now costs 6 (was 10), 虎形拳 2 and 3 cost 6 (were 10), and 打穴冲指 costs 10 (was 6).
- **Wind-up colours follow:** 罗汉拳 1 glows yellow (light) now, and 打穴冲指 orange (medium).

## 架势: poise (new, Chan)

Some enemies are hard to knock off their feet. Their **poise** is hidden (no bar): you read it from how they react.

- **Who has it in the run** (new, Chan: `poise_common` ... `poise_boss` in run.csv; the amounts in rules.csv): **only the chamber 10 mini boss and the chamber 20 boss are heavy** (4). Rare door enemies and the 试炼 Trial mini bosses in any other chamber are **medium** (2). Common and 顿悟 Awakening door enemies are **light** (none), so every hit makes them reel as before. You have none, so nothing changes for you.
- **In the practice arena** (F4) it goes by the brain (`poise` in brains.csv): the novice light, the monk medium, the master heavy, so you can try each.
- **Hits wear it down by their weight:** light 1, medium 2, heavy 4, pure energy none (`poise_damage_light/medium/heavy`). So a heavy enemy takes four light hits, two medium, or one 铁砂掌.
- **While some is left, a hit deals its damage only:** no hitstun, no push, no knockdown, and **it doesn't interrupt what they're doing**, so they can hit you back mid-string. "Unmoved" floats over them and the hit feels like a hit on hyper armor. A stagger they were already in keeps running.
- **The hit that takes the last of it is a stumble:** "Stumble!", its own hitstun (no longer, no shorter), a stumble pose (thrown back off their footing), but still **no push or knockdown**. It's a hitstun, so they can escape it like one. From the next hit on, they reel, get pushed and knocked down as usual.
- **Poise that isn't broken never comes back.** A heavy enemy you hit once has 3 left for the rest of the fight. **Broken poise fills back up** once they've been free (not reeling, down or getting up) for 0.5 s in a row (`poise_refill_frames` 30), so keep the pressure on.
- **What doesn't touch it:** a blocked hit (少林柔掌 or 硬气功) takes no poise. Hits on hyper armor take none either (it's lost, not saved for later). Seals, locks and the skill levels' debuffs go through poise.
- **A stagger works on anyone, whatever the poise:** a perfect parry, a perfect clash, a clash a heavier move wins, the wave, and 虎形拳's stagger level. A clash a heavier move wins and 虎形拳's stagger level also wear poise down by their weight, but don't push with poise left.
- **Grabs only catch a fighter with no poise left, or a staggered one.** Otherwise the grab catches nothing: **"Too heavy!"**, a miss, and you play out its recovery. This goes for parries and hyper armor too: a grab no longer beats them on an enemy with poise. **The way into a heavy enemy is a perfect parry** (it staggers them) into a grab or a quick combo. Once caught, a grab plays out in full: the throw knocks down whatever poise is left. 小擒拿手's kick takes no poise; 龙爪手's 3 strikes take 1 each (light).
- **Pure energy (狮吼功):** takes no poise. Blocked, half its damage gets through as before. Its dizzy (step 3) only comes off on a fighter with no poise left who didn't block it; otherwise it's damage only.
- **Combos count only hits that made them reel:** the HUD's hit count and the count an opponent escapes your combo at (`escape_hits`) skip hits their poise or armor held.

## 眩晕: dizzy and the new 狮吼功 (new, Chan)

- **狮吼功 no longer knocks down.** It's still a 220 cm ring all round you, 20 damage, 15 Qi, pure energy (no poise damage), and its skill levels are unchanged. It hits as a **中路** strike: the body bends back. **It still pushes them back 80 cm, together with the dizzy** (Chan), and like every push only once they have no poise left.
- **On a standing fighter with no poise left who isn't blocking, it leaves them dizzy** for 1 s (`dizzy_frames` 60 in rules.csv). "Dizzy!" floats over them and they turn **pale gold**. They first bend back from the 中路 hit, then the guard drops, the body slumps and the head shakes slowly side to side. To see the poses: `scripts\pose-shots.bat dizzy@0 dizzy@25 dizzy@50` (the loop is `dizzy@p` in poses.csv).
- **While dizzy they can't act or escape:** no dash, quick step, jump or parry out of it (not even the boss or you), and their **stamina doesn't refill**. Broken poise doesn't fill back up either.
- **The first hit ends it**, into that hit's own reaction (hitstun, a push, a knockdown, a grab). The combo carries on through it. A second roar on a dizzy fighter is a plain hitstun, not more dizzy.
- **No dizzy through poise** (damage only, "Unmoved"), **a block** (half damage), **hyper armor**, or on the KO hit.
- **It also strikes a fighter lying down in range:** damage only, like a 下路 floor hit (it counts toward the 2 floor hits per knockdown). Their time down isn't extended.
- **The opponents** punish you dizzy like any other opening (an opponent roaring has the same 12 frames, so it rarely gets a hit in). Since 狮吼功 now hits the floor, an opponent that knows it may roar at you lying down (with 15 Qi), the way the monk and master pounce with 虎形拳 hit 1 (`down_hit` in brains.csv; it uses the first such move on its buttons).
- **How much it gives you:** the roar has 0.8 s (48 frames) to play out after its first live frame, and the dizzy lasts 1 s from the hit, so **a roar that catches them on its first live frame leaves you 12 frames (0.2 s)**, and by then the push has put them 80 cm further away (at least 160 cm apart). **At 1 s nothing of yours reaches them in time:** 罗汉拳 1, the grabs and 无相劫指 are too short, and the lunges are too slow. So for now the dizzy mostly makes the roar safe when it lands (they can't hit back while you recover). If you want a free hit after it, raise `dizzy_frames` (I measured, pressing on the first free frame): **72 lets 虎形拳 1's pounce** (it leaps 125 cm) land on a roar from 150 cm or closer (about 90 from the edge of the ring, 210 cm); **85 also 打穴冲指's lunge** from 150 cm or closer. A roar that catches them later in its ring leaves you more.

## 扫堂腿 and the sweep (new, Chan)

扫堂腿 (sweeping kick) is the third 外功: pick it from the three scrolls at the start of a run, or cycle □ to it in the practice pause menu (罗汉拳 → 虎形拳 → 扫堂腿 → 鹤形拳). Both kicks and the charged sweep are 下路, so they also strike a fighter lying down. Its poses follow your reference (`D:\Shaolin 36 pose reference\扫堂腿`); see `pose-shots\_saotang_vs_reference.png`.

**2nd round (Dec 2026, after your playtest):** a shorter wind-up that flows into kick 1, kick 2 whenever you press it during kick 1 (it waits for kick 1's spin to finish), a 30% shorter charge with no hands on the floor, all kicks reaching 30% further and the tap kicks lunging further, the left palm on the floor through kick 1, and the charged sweep stopping short of the right hand. Before and after: `pose-shots\_saotang_before_after.png`.

**3rd round (Dec 2026, your sketch "2nd kick correction"):** kick 2 carries straight on from kick 1's finished spin and turns back the other way, one full turn, the right leg trailing behind so the foot sweeps one big circle; the two kicks land 25 frames apart (was 36); and kick 2 no longer sits down in 坐盘. Before and after, with the reference and your sketch: `pose-shots\_saotang_kick2_before_after.png`.

**4th round (Dec 2026):** after kick 2 you just stand up smoothly into your stance (no more hand movements left over from the old seat), and each kick itself, the leg sweeping across the front, lasts 40% longer (6 hit frames, was 4), so its hit is out longer. The time between the two kicks and the charge are unchanged.

- **Tap: two kicks.** Press once: the wind-up is half as long (8 frames, to the crouch), then 4 frames flow from the crouch into the kick, so it **hits on frame 12** (was 15). It's a front sweep that spins round a full turn on the crouched leg, the **left palm pressed on the floor behind the left foot** as a support (it comes back up as you face them again), lunging 20 cm (was 10) and reaching 156 cm (was 120) (light, 下路, chain 1, 7 damage).
- **Press again any time during kick 1**, from its hit to the end of its recovery, for the back sweep (no rushed double tap). Kick 1 always finishes its spin and faces them first (now a little quicker: 15 frames after its hit, was 21), and kick 2 starts on the very next frame, straight from that pose: the right leg slides straight back along the floor, the body sinks and bends down (it never stands up on that leg), and you turn back the other way (clockwise seen from above, the left shoulder leading), the right hand then both hands going to the floor. The straight leg trails behind the turning body, so the foot sweeps one big circle: from behind you, round your left side, across the front (the hit, your back to them) and on to your right, as in the reference's backward kick 2-5 (light, 下路, chain 2, 7 damage, 156 cm, lunging 20 cm). **Pressed by the end of the spin, kick 2 lands 27 frames after kick 1** (25 in the 3rd round, 30% sooner than 36, with its wind-up now 10 frames, was 13; kick 1's own longer sweep adds 2), inside kick 1's hitstun (40), so it's a true combo; pressed as late as kick 1's recovery frame 23 it still is. Pressed later, it starts at once but they've recovered. Without the second press, kick 1 stays low a moment, then stands up slowly, and leaves nobody ahead on hit.
- **Each kick lasts longer** (4th round): the hit frames, where the leg sweeps across the front, are 6 on all three kicks (were 4), the same sweep 40% slower, so the hit is out longer. The 2 extra frames come out of each recovery, so every move still takes as long in all, and kick 1 alone still leaves nobody ahead on hit.
- **The tap's recovery** (50 frames, a little under 打穴冲指's missed 60): once the sweep is done you simply stand up smoothly into your stance, turning on round to face them, nothing else on the way (no seat, no crossed legs, no hand movements). **A quick step cuts it short half way through** (the usual dodge cancel).
- **Hold: the charged sweep.** Keep holding to the crouch (8 frames) and the charge starts there: you sink slowly into a deeper coil, **hands off the floor**, for 0.35 s (21 frames, was 30). Then without stopping: the hands reach down, lower and further round, then the fast drop onto both hands and one leg sweeping across the front (medium, 下路, chain 5 since 2026-12-24 so nothing follows it, was 1, **15 damage, as much as 铁砂掌 without Qi**, 163 cm). The upper body turns further to the left with the face still on them, and the leg sweeps a wide arc from your right side, **stopping just short of your right hand**. It lands **42 frames (0.7 s) after you press** (was 49). It costs 8 more stamina (14 in all), paid only when the charge commits; if you're too tired the first kick just comes out on time.
- **Let go during the charge** and kick 1's flow plays on from wherever the charge had got to, landing 4 frames later (never sooner than a plain tap; no extra stamina). Let go after the charge commits and the sweep still comes.
- **Its finish is held** as the recovery (no recovery pose of its own), and **a quick step cuts it from its first frame**. Then tap twice and both kicks hit them lying down: measured, the floor kicks land 34 and 61 frames after the sweep (35 and 48 at first, 32 and 68 in the 2nd round, 32 and 57 in the 3rd; the longer sweeps add 2 each). The novice and the monk lie 60-90 frames, so kick 1 always lands and **kick 2 lands unless they get up at 60 (almost always)**; **the master lies 30-60 frames, so kick 1 usually lands and kick 2 never does.**
- **The sweep (swept):** a charged sweep that lands **knocks them down face up whatever their poise** (their poise still takes the hit: they come back up with less), with the knockdown's fall through a new "swept" pose (legs out from under, lower than a knock-back-down). "Swept!" floats up instead of "Down!". It **can be blocked**, **hyper armor ignores it** (damage only), the KO hit just KOs, a fighter already down just takes a floor hit, and a clash it wins only staggers as usual.
- **Opponents charge too, looking exactly like you for now.** An opponent carrying 扫堂腿 charges 25% (novice), 35% (monk) or 45% (master) of the time (`charge` in brains.csv). As you asked, the early tell (hunched, hands reaching down from the first frame) is gone: its charge looks just like yours, and the deep coil and the hands reaching down before the drop are the warning. If that's too little, adding `saotang_tui_1.tell.windup@p` keys to poses.csv brings back an opponent-only tell; the code for it is still there.
- **Skill levels (力之房):** Lv1 A both kicks reach 25% further (195 cm) / B both kicks deal double damage to a fighter lying down. Lv2 A the charged sweep has hyper armor / B half the charge's wind-up (the sweep lands 17 frames sooner, 25 after the press; the charge itself is 11 frames). Lv3 A kick 2 pushes 4 times as far (200 cm) / B the charged sweep drains 40 stamina.
- **Numbers to tune** (techniques.csv): `saotang_tui_1` / `_2` / `_c` (startup 12 / 10 / 34, active 6 / 6 / 6, recovery 34 / 50 / 28, reach 156 / 156 / 163, lunge 20 / 20 / 15), on kick 1 `charge` (the charged hit's id), `charge_at` (8: the wind-up frame the charge starts on; empty = the last) and `chain_at` (11: the recovery frame kick 2 waits for, the frame after kick 1's spin ends facing them; a press before it is kept until then), on the charged hit `charge_frames` (21: the slow charge, then 13 frames of flow and drop). rules.csv `swept_fall_height` (8 cm, how high a swept fighter is lifted as it falls). To see the poses: `scripts\pose-shots.bat saotang_tui_1/front` (the tap string), `saotang_tui_1!charge` (held, with the opponent's fall).

## 撞墙: walls and the kneel

- **The edges of the floor are invisible walls** (980 cm across for normal fights, 1400 for the mini boss and the boss: the walls are 4.9 m or 7 m from the centre). They always stopped fighters; now a fighter pushed into one by an attack **hits the wall**.
- **When it counts:** when the wall cuts off **at least 20 cm** of the push from one attack (`wall_min_cut` in rules.csv). The pushes that count are a landed hit's knockback, a knock-back-down (the 小擒拿手 throw), 龙爪手's last strike and a heavier move winning a clash. A clash where both bounce off, a grab break-out and a grab pulling you in don't count. Each push hits the wall at most once; the next push can hit it again.
- **What it does:** **30% of their max stamina** (`wall_stamina_pct`) and **3 damage** (`wall_damage`). "Wall! -3" and "-30 stamina" float over them, with a dusty spark, a thud and a short hit-stop. **No extra stun:** the hit's own hitstun just runs on, so they can act again as soon as it ends. It isn't a hit of the combo: it neither adds to the combo count nor breaks it. A wall that takes their last HP is a KO.
- **The kneel:** if the wall **empties their stamina** while they're on their feet and still reeling from the hit, they **drop to one knee for 0.75 s** (`kneel_frames` 45): head hanging, the left forearm on the front knee, panting. They turn **dark orange** and "Kneel!" floats up. They **can't act or escape** (no dash, quick step, jump or parry out of it, not even the boss or you), but **their stamina refills as usual** (unlike dizzy), and they stand back up over the last 0.2 s, still out of breath. **The first hit ends it**, into that hit's own reaction. If their stun had more than 0.75 s left (a 狮吼功 dizzy), the kneel lasts that long instead. To see the pose: `scripts\pose-shots.bat kneel@0 kneel@50`.
- **No kneel loop:** only the collision that empties the stamina kneels. A fighter who is already exhausted and hits the wall again loses the 3 HP but doesn't kneel again (they have no stamina left to lose). 山穷仙境 with 30 Qi or more refills you instead, so you don't kneel.
- **A knock-back-down into the wall** counts the same (stamina and damage), but they stay on the floor instead of kneeling; out of breath, they can't get up until their stamina is back to 50.
- **Which moves can do it** (only on a fighter with **no poise left**, since a fighter with poise isn't pushed at all). How close to the wall they must be is the push minus 20 cm: 虎形拳 1 (90 cm push: within 70 cm of the wall), 罗汉拳 4 and 虎形拳 3 (70: within 50), 狮吼功 (80: within 60), 铁砂掌 (50: within 30), 龙爪手's last strike (40: within 20), the 小擒拿手 throw (130: within 110). 无相劫指 2 (20) only with them already against the wall. 罗汉拳 1-3, 虎形拳 2, 无相劫指 1 and 打穴冲指 push too little to ever count.
- **The opponents** get walled too, and so can you. They don't yet steer you toward a wall or keep away from one; they punish you kneeling like any other opening.
- **Also changed:** the combo count now carries on through a hit on a dizzy or kneeling fighter (before, the hit after a dizzy started a new count).

## The demo run

A quick test of the roguelike loop. Every number below is in `game\data\run.csv` (open it in Excel, save as CSV UTF-8).

1. **Read a scroll:** 罗汉拳, 虎形拳 or 扫堂腿 (↑/↓ or W/S, then any button or Enter), then press the button you want it on. It stays there all run. You start with **100 HP, 100 stamina and a 50 Qi bar that starts empty** (new, Chan): build Qi in fights. **There is no cap** on max HP, stamina or Qi any more.
2. **Chamber 0 has no enemy and no dummy:** you start facing the **doors** on the far side. The camera is free here: the left stick (or W/A/S/D) walks the way the camera looks and the right stick (or Z / C) turns it. Walk up to a door and a **□** shows over it: press **□** to go through (at a door □ enters it instead of doing its move; Enter still works too). Each door's name and rarity float above it, coloured by rarity. Cleared chambers work the same way.
3. **Fight the chamber's enemy.** The screen before each fight shows the door you took and the enemy: its brain, HP, stamina, Qi and its moves. Press any button to start. **Winning no longer heals you (new, Chan):** your HP and Qi carry over (stamina is always full at the start of a fight). Only 药之房 Medicine and 秘药之房 Elixirs heal you, fully. Then you take the door's reward and roam the cleared chamber the same way, until you pick the next door.
4. **The doors into chamber 1** (gold) each **name the move they teach** (new, Chan, like Hades): one from 轻功, 防身 or 炼气, the other from 内功, 擒拿 or 点穴. You fight the same first enemy either way. Win and you learn that move, then press an **empty** button for it.
5. **Chamber 10 is always a mini boss and chamber 20 the boss:** the chamber before each has just that one door. Every other chamber has **2 doors**, and **once in chambers 1-8 and once in 11-18 you get 3** (by chance, 20% a chamber, or for certain in chamber 8 or 18 if it hasn't happened yet). Two doors in one choice are never the same kind, and **the same pair (or three) never comes up twice in a row** (unless no other set can be made, say when only Medicine and Elixirs are open). Each door rolls a rarity:
   - **Common (50%, grey):** **药之房 Medicine** (choose 1: max HP +20, max stamina +20 or max Qi +10, and heal fully); **力之房 Strength** (level up one of your 外功 or 内功, picked at random); **技之房 Skill** (one of your 点穴 or 擒拿); **心之房 Mental** (one of your 轻功 or 防身); **气之房 Spirit** (your 炼气). Each only shows when you know a move of its categories that can level up. **Levelling up (new, Chan):** each move goes **Lv1 → Lv2 → Lv3**, and at each level you take **option A or B**; the other is gone for the run. See *Skill levels* below for what is in this build.
   - **Uncommon (30%, green):** **试炼之房 Trial**: a mini boss (+40 HP, the 方丈 brain, the big floor). Win and pick 1 of 2 new moves. **顿悟之房 Awakening (new, Chan):** an uncommon enemy (4 / 5 / 6 / 7 moves, the 弟子 novice brain, the normal floor). Win and **pick 1 of 2 窍门** you don't have yet (below). When both uncommon doors are open, each is half the uncommon roll; the Awakening stops coming up once you have every 窍门 it can give.
   - **Rare (20%, blue):** a normal enemy with the 武僧 (monk) brain. **秘卷之房 Secret Scroll:** learn a new move, or level up a move you choose (pick the move, then A or B). It also shows when you can't learn a move but can level one; then it only offers the level. **秘药之房 Elixirs:** raise two of max HP, stamina and Qi (the same amounts as Medicine) and heal fully.
   - **New moves are rationed (hidden, Chan):** you can know at most **4 moves before chamber 10**, so its mini boss teaches at most your 5th. Until then, Trial doors stay away once you know 4, and a Secret Scroll offers no move. A move is never replaced: with all 8 buttons full no door teaches a move again.
6. **The enemies follow Chan's table:** the door's rarity sets the brain and how many moves the enemy knows on each floor band (chambers 1-5 / 6-10 / 11-15 / 16-20). A common enemy knows 2 / 3 / 4 / 5 moves with the 弟子 (novice) brain; a rare enemy 4 / 5 / 6 / 7 with the 武僧 (monk) brain; a mini boss 4 / 5 / 6 / 7 with the 方丈 (master) brain. **The boss knows 8 moves, has the master brain and 300 HP.** Always one 外功 and the rest a random set from the other categories; from chamber 3 on the 外功 can be 虎形拳 or 扫堂腿. HP is 80 in chamber 1 and 6 more each chamber (188 by chamber 19); a mini boss has 40 more. Every enemy has 100 stamina and 100 max Qi, and starts each fight with 0 Qi.
7. **Lose any fight and the run is over:** press any button to start again from the scroll.

**窍门 knacks (new, Chan):** passive effects for the rest of the run, found only at Awakening doors, and gone when a new run starts. Enemies never have them. Yours are listed in gold under your buttons on the run screens. The Awakening offers ones that work with the moves you know first. **All 12 are in** (numbers on `game/data/knacks.csv`):
- **无招如意:** in a chain window, an attack that the chain numbers don't allow **chains anyway, from its first hit, for 10 Qi** (on top of what the move costs: 狮吼功 after 铁砂掌 needs 25). That means after a finisher (罗汉拳 1-4, 狮吼功 5, then 罗汉拳 1 again ...), a lower or equal number (罗汉拳 1-3, then 打穴冲指), or the same string over. It fires by itself whenever such a press would otherwise fail and you have the Qi ("Qi chain! -10 Qi"), so mashing past a finisher spends Qi. A chain by the numbers always comes first and stays free. **Never after a grab.** The counter shows a Qi link in gold with 气 (1 › 2 › 3 › 4 › 5 › 气1 ›...).
- **山穷仙境 (changed, Chan: it refilled you forever on a few Qi from each hit):** when you become exhausted with **30 Qi or more**, **all** your Qi is instantly converted into half as much stamina (rounded down) and you're **not exhausted** ("山穷仙境 +N stamina"). Under 30 Qi you're exhausted as usual and keep your Qi. A move that costs Qi pays it first, so it's the Qi left after that which counts.
- **身轻如燕:** the quick step (6 → 3) and 轻功 (瞬身术 and 纵云梯 15 → 8) cost half the stamina.
- **破功厉拳:** each of your 外功 hits that lands, or is blocked (a guard or a 少林柔掌 plain block; not a perfect parry), takes 2% of your opponent's max stamina (2 of 100).
- **擒王气崩:** each of your grab hits that deals damage (a throw, each 龙爪手 strike) takes 30% of your opponent's Qi.
- **阳气神功:** each win heals 10% of your max HP (the win screen says so).
- **濒死逢生:** once a chamber, when a hit would knock you out, all your Qi drains and you're left on half of it in HP, rounded down ("濒死逢生 +N HP"). Under 2 Qi it can't, and you lose.
- **内劲惊天:** with your Qi at half your max or more (before the move pays its own Qi), 内功 (铁砂掌, 狮吼功) costs no stamina. Exhausted, you still can't use it.
- **解穴奇才:** 点穴 effects on you (a 外功 seal, a 内功 seal, 无相劫指's lock or petrify) last half as long.
- **绝境坚金:** at 30% of your max HP or less, 防身 costs 30% less stamina: starting 少林柔掌, and each block a 硬气功 guard takes.
- **气若泰山:** hits during a 炼气's wind-up and channel (佛心法, 易筋经) deal 30% less damage. A hit still cuts 佛心法 short.
- **睿眼看破:** the perfect parry (少林柔掌, and 硬气功 Lv3 B's), perfect clash and early just dodge windows are 50% longer. Most strikes' early just dodge window already covers their whole wind-up, so that part only helps against 铁砂掌.

During a fight or while roaming, Tab / Esc / pad Start pauses (your stats and each move's levels and picks are on the pause screen). Paused, **Enter gives the run up** and starts over. There is no restart key or "opponent stands still" in the run. The HUD's button line shows `Lv N` after a move with N levels.

**Combo chains (new, Chan).** Every attack hit has a **chain number** from 1 (a starter) to 5 (a finisher): 罗汉拳 1, 2, 3, 4 · 虎形拳 1, 2, 3 · 扫堂腿 1, 2 (its charged sweep 5) · 打穴冲指 1 · 无相劫指 2, 3 · 龙爪手 2 · 小擒拿手 4 · 铁砂掌 5 · 狮吼功 5. Right after a hit (its chain window, the first 0.1 s of its recovery, as before), **press any attack whose next hit in line has a higher number** and you go straight into that hit, from its starting pose (it may look sudden for now: tell me where it looks wrong):
- 罗汉拳 1, 2, 3, 4, then 铁砂掌 5; or 罗汉拳 1, 2, 3 then straight to 铁砂掌 (skipping 4).
- 虎形拳 1, 罗汉拳 2, 虎形拳 3, 罗汉拳 4, 狮吼功 5: each move comes in at its next number in line.
- 打穴冲指 1, 无相劫指 2 and 3, 小擒拿手 4.
- **Lower or equal doesn't chain:** after 罗汉拳 4 only a 5 follows; 无相劫指, 虎形拳 or 小擒拿手 then does nothing and you stay in the recovery (start a new chain afterwards).
- **A grab ends the chain** (nothing chains after it), and **a chained grab now catches someone still reeling from your hits** (Chan): 罗汉拳 1, 2, 3 then 小擒拿手 4 throws them.
- Chaining doesn't check that a hit landed or that the next one reaches or combos: **a chain isn't always a true combo** (Chan: find the ones that work). 罗汉拳 4 into 铁砂掌 gives them about 0.27 s to escape, and 罗汉拳 4's knockback usually leaves 铁砂掌 out of reach; 狮吼功 (220 cm) after it usually lands.
- **On screen:** the chain's numbers show at the right (1 › 2 › 3 ..., the hit under way in white), with **"N hits"** under them once 2 or more of your hits land in a row.

**Dodge cancel (new, Chan):** once a move's hit is done and **half its recovery** has passed (`dodge_cancel_pct` 50 in rules.csv), a **quick step or a 轻功 (瞬身术, 纵云梯)** cuts the rest short. That halves a missed 打穴冲指's long recovery, at a dodge's stamina. Every attack and 防身 can; **铁砂掌 and 狮吼功 never** (techniques.csv `dodge_cancel` false), nor 轻功 (no dash out of a dash: that's 瞬身术 Lv2 A) or 炼气. 无相劫指 hit 1 still cuts its whole recovery short, and so do 打穴冲指 Lv2 A and 佛心法 Lv2 A. A dodge cancel ends the chain. Opponents never dodge-cancel.

**Opponents get out of long combos (new, Chan):** once your combo has hit them a number of times in a row, they quick-step straight back out of the hitstun (a dash if they can't step; not while out of breath or locked by 无相劫指). Sooner if your combo caught them doing nothing than if you punished or interrupted their own attack (brains.csv `escape_hits` / `escape_hits_free`): novice 12 / 9, monk 10 / 7, master (and the mini boss) 8 / 6, **the boss 6 / 4** (run.csv `boss_escape_hits` / `boss_escape_hits_free`). A plain 1-5 chain always lands; it's the longer ones that get escaped. **They chain too:** at the end of their own string the monk (35%) and the master (60%) may go on into a higher number they know that reaches (brains.csv `cross_chain`; the novice never): mostly 罗汉拳 1-4 into 狮吼功.

**Skill levels in this build.** All 15 moves have their Lv1-3 A and B on the sheet, and **every option now works** (new: the new actions, below: dash twice, double jump, dive kick, walk while guarding, a guard raised just in time parries, cutting a channel short, 易筋经's stagger wave). Hit, block, parry, dodge and grab effects, the debuffs and the buffs were already in. Levels go in order:

| Move | Levels |
|---|---|
| 罗汉拳 | **Lv1-3.** Lv1: A 1st hit has hyper armor / B 1st hit is unblockable. Lv2: A hits 2 and 3 deal double damage / B hits 2 and 3 give double Qi. Lv3: A 4th hit knocks down / B 4th hit pushes 50% further |
| 虎形拳 | **Lv1-4 (new, Chan 2026-12-17, from the action list).** Lv1: hold □ through the tiger pose to charge the pounce (0.35 s more): A it leaps twice as far (250 cm) / B a heavy pounce with high stun and +50% Qi. Lv2: A i-frames all through the 1st hit's wind-up / B the 1st hit is unblockable. Lv3: A hold the stick toward them for hit 2: a double punch (right fist twice, +50% Qi each) / B hold it to the side: two claw sweeps, right to left then left to right (+150% Qi each), the second taking the place of hit 3. Lv4 (after hit 3, or after the sweeps): A a spiral, 4 quick claws turning twice (+50% Qi each, can't be cut short) / B a crouching heavy blow, 下路, staggers 1 s. Rough first poses from Chan's reference pictures (`D:\Shaolin 36 pose reference\虎形拳\update`), to be tuned in the hand studio |
| 扫堂腿 | **Lv1-4.** Lv1: A both kicks reach 25% further / B both kicks deal double damage to a fighter lying down. Lv2: A the charged sweep has hyper armor / B half the charge. Lv3 (new, Chan 2026-12-24): A both kicks deal double stun / B both kicks are unhittable through their wind-ups. Lv4 (new, a 3rd kick, press again after kick 2): A a jumping outward kick, 上路, fast, that knocks down an enemy whose poise is already gone / B a stepping side kick, 中路, heavy, 18 damage, pushes 200 cm, half Qi. First poses from Chan's reference frames, to be tuned in the hand studio |
| 铁砂掌 | **Lv1-3.** Lv1: A drains 25 stamina / B drains 15 Qi. Lv2: A take 50% less damage while doing it / B costs 50% less stamina. Lv3 (with 30 Qi, empowered): A heals 10 on hit / B double reach |
| 少林柔掌 | **Lv1-3.** Lv1: A stamina 10 → 5 / B heavy and energy hits let 50% less through. Lv2: A a block or parry drains 15 stamina / B a perfect parry staggers 1 s longer. Lv3: A a block or parry heals 5 / B deals 10 back |
| 小擒拿手 | **Lv1-3.** Lv1: A reach +25% / B damage +30%. Lv2: A a grab drains 20 stamina as it catches / B i-frames all through the wind-up. Lv3: A the throw stops their grabs for 3 s / B +5 Qi on a throw |
| 龙爪手 | **Lv1-3.** Lv1: A reach +25% / B each strike +30%. Lv2: A drains 20 stamina as it catches / B a grab that holds to the 3rd strike costs no stamina. Lv3: A 3rd strike: attack down 3 s / B 3rd strike knocks down |
| 打穴冲指 | **Lv1-3.** Lv1: A lunges 30% further / B double damage. Lv2: A a quick step or 轻功 can cut its recovery short / B unblockable. Lv3: A the seal lasts twice as long / B also seals 内功 for 5 s |
| 无相劫指 | **Lv1-3.** Lv1: A both hits +40% damage / B stamina 12 → 8. Lv2: A i-frames through the 1st hit's wind-up / B 2nd hit pushes 3x as far. Lv3: A 2nd hit drains 5 HP / B both hits petrify for 5 s instead of the lock |
| 纵云梯 | **Lv1-3.** Lv1: A stamina 15 → 10 / B i-frames 50% longer. Lv2: A landing gives a 1 s +50% attack buff / B a well-timed jump is a just dodge. Lv3: A tap again in the air: double jump / B tap again in the air: dive kick (5 Qi) |
| 瞬身术 | **Lv1-3.** Lv1: A stamina 15 → 10 / B dashes 30% further. Lv2: A dash twice / B a just dodge gives 10 Qi. Lv3: A a just dodge staggers them 1 s / B a just dodge heals 5 |
| 硬气功 | **Lv1-3.** Lv1: A each block costs 50% less stamina / B heavy and energy hits let 50% less through. Lv2: A each block gives 3 Qi / B walk while guarding. Lv3: A each block deals 2 chip damage / B a guard raised just in time parries |
| 佛心法 | **Lv1-3.** Lv1: A channel 20% shorter / B heals 20% more. Lv2: A a quick step or 轻功 cuts the channel short / B a finished heal clears your debuffs. Lv3: A 5 s hyper armor / B 5 s double walking speed |
| 易筋经 | **Lv1-3.** Lv1: A buff +10% damage / B buff 1 s longer. Lv2: A hyper armor while channelling / B the finished buff sends out a stagger wave. Lv3: A 50% stamina back / B usable while exhausted |
| 狮吼功 | **Lv1-3.** Lv1: A hit: attack down 5 s / B hit: defense down 5 s. Lv2: A hyper armor while roaring / B costs 10 Qi. Lv3: A unblockable / B reaches 50% further |

**New actions (new):**
- **瞬身术 Lv2 A, dash twice:** press ✕ again any time in the dash's recovery and it dashes once more, the way you hold the stick then (another 15 stamina, invincible again). Not a third time.
- **纵云梯 Lv3 A, double jump:** let go of ✕ and tap it again in the air: a second, smaller jump with a forward somersault, rising half a full jump's height above where you tapped (`double_jump_pct` 50) and going up to 150 cm the way you hold the stick then. Free (the jump paid for it), but no invincible frames. Once a jump. Landing still gives Lv2 A's buff.
- **纵云梯 Lv3 B, dive kick:** tap ✕ again in the air (5 Qi): you drop straight down in 0.13 s and land like a superhero with an **energy wave**. 0.4 s to stand back up, so a miss can be punished. With less than 5 Qi the tap does nothing.
- **硬气功 Lv2 B, walk while guarding:** hold the guard and walk at half speed (`guard_walk_pct` 50); the legs step and the guard keeps turning to face your opponent, so it keeps covering you.
- **硬气功 Lv3 B, a guard raised just in time:** if a strike meets your guard within 0.1 s of pressing it (`guard_parry_frames` 6), it's a **perfect parry** like 少林柔掌's: the striker is staggered and loses stamina, and your guard stays up. It parries an unblockable strike too; pure energy (狮吼功) is still only blocked. Raised earlier, it's the usual block.
- **佛心法 Lv2 A:** a quick step or 轻功 (dash or jump) cuts the whole move short, channel and all: you get away, but nothing heals and the Qi is gone.
- **易筋经 Lv2 B:** as the buff goes up it sends out the same **energy wave**.

**The energy wave** (the dive kick and 易筋经 Lv2 B): whoever is within 150 cm all round (`wave_reach`) is staggered 1 s (`wave_stagger`), with no damage: "Wave!" over you, "Stagger!" over them. A 硬气功 guard facing it or 少林柔掌 in its window blocks it ("Blocked!"), hyper armor holds ("Armor!"), and a dodge's invincible frames, being high in a jump, lying down or a grab slip it. All five numbers are in `rules.csv`.

**Debuffs (new):** a landed hit puts them on (a blocked, parried or dodged one doesn't), hyper armor or not; a grab's comes with its throw or 龙爪手's 3rd strike. Each shows by the HP bar with its seconds left: 【弱】 attack down (their hits deal `attack_down_pct` 70%), 【破】 defense down (they take `defense_down_pct` 130%), 【禁擒】 no grabs (no 擒拿, not even to break out of one), 【封内】 内功 sealed, 【石】 petrified (no walking, quick step or 轻功; attacks still work and it still turns to face you), next to the old 【封】 and 【困】. The same debuff again refreshes it to the longer time; nothing stacks. Buffs show in gold: 【金刚】 hyper armor (hits deal damage but never stop you, whatever you're doing), 【疾】 fast walking (`haste_walk_pct` 200%). The three percentages are in `rules.csv`.

**Unblockable (Chan):** it goes through a 硬气功 guard and a 少林柔掌 plain block; only a 少林柔掌 **perfect parry** still deflects it. **Hyper armor:** hits still deal damage but don't stop the move. **Stagger** is like hitstun but a 轻功 escape can't get you out of it. Only a dash (瞬身术), or a jump with 纵云梯 Lv2 B, earns a just dodge: i-frames a level gives a strike slip the hit without the Qi. The levels are in `game/data/upgrades.csv` (one row per option: move, level, A/B, the text you see, and its effects, such as `damage_pct=200` or `drain_stamina@huxing_quan_2=15`; the file's top lists every effect); `tools/DataCheck` checks it. Enemies never level.

The run sheet's keys: `fights`, `miniboss_room`, `player_hp`, `player_stamina`, `player_qi`, `hp_up`, `stamina_up`, `qi_up`, `rarity_common`/`rarity_uncommon`/`rarity_rare` (must add up to 100), `three_door_windows` (pairs of chambers) and `three_doors_pct`, `moves_before_miniboss` (the hidden cap), `trial_choices`, Chan's enemy table (`band_rooms`, `enemy_moves_common`/`_uncommon`/`_rare`/`_miniboss` with one number per band, `boss_moves`, `brain_common`/`brain_uncommon`/`brain_rare`/`miniboss_brain`/`boss_brain`), `enemy_hp`, `enemy_hp_step`, `miniboss_hp_bonus`, `boss_hp`, `enemy_stamina`, `enemy_qi`, `enemy_qi_start`, `enemy_tiger_from`, `miniboss_opening`/`boss_opening`, `miniboss_step_escape`/`boss_step_escape`, the door lists `first_doors_a`/`first_doors_b`, and the lists `starters`, `enemy_first` and `enemy_waigong`.
## 1. Get the new version on your PC

You already have the repo at `D:\GitHub\shaolin-36` in GitHub Desktop.

1. Open **GitHub Desktop**.
2. Click **Fetch origin** (top bar).
3. To play **before** the pull request is merged: click **Current branch** (top bar), find `claude/project-thread-xjwa4z` in the list and click it. If it isn't listed, click Fetch origin again.
   To play **after** it is merged: switch to `main` and click **Pull origin**.

## 2. Start the game

1. Open the folder `D:\GitHub\shaolin-36\scripts` in File Explorer.
2. Double-click **`play.bat`**.
3. A black window builds the code for a few seconds, then the game window opens.

If the black window says Godot can't be found, your `GODOT` setting points at the wrong file. In a Command Prompt, run this once (change the file name if yours is different), then close and reopen File Explorer:

```bat
setx GODOT "D:\Tools\Godot-dotnet\Godot_v4.7.2-stable_mono_win64.exe"
```

If it says the build failed, double-click `scripts\test.bat` and send Claude a screenshot of what it prints.

## 3. Connect the Logitech Dual Action gamepad

1. Plug the pad into a USB port **before** you start the game. Windows sets it up by itself the first time (wait for the "device is ready" message, about 10 seconds).
2. Optional check that Windows sees it: press **Win + R**, type `joy.cpl`, press Enter. "Logitech Dual Action" should be listed with status OK. Click **Properties** and press buttons: the matching numbers light up.
3. Look at the small **MODE** light on the pad. When it is **off**, the left stick is the stick and the D-pad is the D-pad. When it's on they swap. Either way both of them walk, so leave it how you like.
4. Start the game. The grey line under the fight text should say **"Gamepad: Logitech Dual Action"**. Press a few buttons: the same line shows "last pad input: …" so you can see the game hears them.

If that line says "unknown layout", or a button does the wrong thing, send Claude a screenshot of that line after pressing the button. Keyboard and mouse always work at the same time as the pad, so you can keep playing either way.

## 4. Controls

Every fight button is a **slot**. Slots don't mean anything on their own: whatever technique you put on a slot is what that button does. The table's starting set is the **practice arena's** (F4); in the demo run you pick your own buttons.

| Slot | Gamepad (Dual Action) | Keyboard + mouse | Starts with | Its other move (switch in the pause menu) |
| --- | --- | --- | --- | --- |
| □ | 1 (left face button) | J or left click | 外功 罗汉拳 | 虎形拳, then 扫堂腿 (hold it to charge) |
| △ | 4 (top) | I | 内功 铁砂掌 | 狮吼功 |
| ○ | 3 (right) | L | 点穴 打穴冲指 | 无相劫指 |
| ✕ | 2 (bottom) | K or Space | 轻功 瞬身术 (dash) | 纵云梯 |
| L1 | 5 | Q or right click | 防身 少林柔掌 | 硬气功 (hold) |
| L2 | 7 | Left Shift | | |
| R1 | 6 | E | 炼气 佛心法 | 易筋经 |
| R2 | 8 | F | 擒拿 小擒拿手 (grab) | 龙爪手 |

| Other | Gamepad | Keyboard |
| --- | --- | --- |
| Walk (any direction) | Left stick or D-pad | W / A / S / D or the arrow keys |
| Quick step | Tap the stick or D-pad twice the same way | Tap W, A, S or D twice |
| Opponent stands still / fights again | 9 (Back / Select) | T |
| Loadout screen (pauses) | 10 (Start) | Tab or Esc |
| Restart the duel | Start after a KO, or the loadout screen's last row | Enter |
| Half speed on/off | | F1 |
| Floating text on/off | | F2 |
| Feel kit on/off (hit-stop, sparks, sound, camera) | | F3 |
| Demo run / practice arena | | F4 |

On the **pause menu** (it scrolls now (new): ↑/↓ moves the highlight and the list follows it, so the rows at the bottom are never off the screen), the top seven rows are the categories. **鹤形拳 is the 4th 外功 choice** (new): cycle the 外功 row to it and it goes on □ (J / left click) in place of the 外功 there; ←/→ on a technique's row tries its skill levels (none, then every A/B build). Highlight one and press ←/→ (or any button) to switch to its next move (外功 goes round four: 罗汉拳, 虎形拳, 扫堂腿, 鹤形拳): the new one goes on the same button. The next row, **Opponent's moves**, is "the same as yours" by default, so your opponent always fights with whatever you picked (←/→ switches it back to the starting set). Below that is the button list as before: move up and down to pick a technique (W/S, ↑/↓ or the D-pad), then press the button you want it on. Want 少林柔掌 on ✕ instead of L1? Highlight 少林柔掌 and press ✕. If something was already on that button, the two swap. Below the techniques, the **Opponent** row picks who you fight: press any button or ←/→ on it to go through 弟子 (novice), 武僧 (monk), 方丈 (master) and the old training dummy. Changing it starts a new duel. Select or T makes the opponent stand still (and fight again). The last row restarts the duel.

## 5. Reading the screen

The fighters are jointed stick figures. Every move has a **wind-up pose** and a **strike pose** (in `game/data/poses.csv`), timed to its frame data: the body reaches the wind-up halfway through the startup and holds it, cocked (that's the tell to read), snaps into the strike on the first active frame, exactly when the hit can land, and eases back to the stance over the recovery. A move can also have more key poses: a wind-up that never holds still and peaks on its last frame (so the strike snaps out of the motion), a hit that carries on through its active frames, a recovery that passes through poses on the way back. The whole figure can turn over, too (rolls, flips, cartwheels), resting on whatever part of it is lowest. The notes at the top of poses.csv explain both. The hitboxes don't change: the pose only shows them. Hits, staggers, grabs, knockdowns and quick steps have poses of their own. 罗汉拳 is posed from reference footage of the form: 1 a knee raise with the right arm arched overhead, then a side-on horse stance strike under the arch; 2 the right fist (down from the arch) cocked by the head, then a bow-stance right hook that swings out round the right and in, forward and up; 3 the right knee chambered, then a high right front kick; 4 the palm drawn back as it steps in, then a deep bow-stance palm strike. 瞬身术 (the 轻功 dash) is a 旋子 (butterfly twist), posed from Chan's reference clip (Dec 2026): it leaps at once (a 2-frame coil, the right leg swung high), lies out flat at about chest height with its legs scissored and its arms out like wings, and turns once in the air (23 frames, 0.38 s), touching down lightly on its left leg, side on, bent over with the right leg kicked up behind (the last 8 frames of the slide ease off, `dash_ease_frames` in rules.csv). Then it spins on round on the floor, still sliding on about 50 cm the way it dashed and slowing to a stop (inertia, `dash_drift_frames`), about a turn and a quarter, its head leading, and sinks into a low crouch facing you and, without stopping, rises on into its stance (a 32-frame recovery, 0.53 s: a missed dodge can be punished). It is the same leap whichever way it goes: turned round to go that way, mirrored (spinning the other way) for any way to the right, and the floor spin always ends facing you. The float and the spin are look only: it slides, stays invincible for its first 10 frames and can be hit exactly as before (from about halfway through the leap). None of its wind-ups freezes: each one keeps moving to a deeper peak on its last frame, and hits 2 and 4 sink into a long, low bow stance (the front shin upright) as they wind up, so the strike snaps out with the arm and shoulders while the feet stay planted. A leg raised to about hip level (a kick, a knee raise) stays off the floor. To check poses without playing, double-click `scripts\pose-shots.bat`: it saves a picture of every pose (as you see an opponent, from its right and from its left) in the `pose-shots` folder and opens it. Add pose names after it to picture just those, e.g. `scripts\pose-shots.bat luohan_quan_3.windup luohan_quan_3.strike` from a Command Prompt. Name a technique instead to see the whole string in motion: `scripts\pose-shots.bat huxing_quan_1` saves `huxing_quan_1.strip.png`, one picture per frame (60 a second) from the fighter's right, each hit chained as soon as a fight allows. Each frame is labelled with the hit, the part of the move (wind-up, HIT in red on the frames the hit can land, recovery) and how far the body has moved. `huxing_quan_1:1` stops after the first hit, to see its recovery. A dash goes the way named after a plus: `qinggong_dash+left/front` films a dash to the left as you see an opponent (forward, back, left, right, or a diagonal such as backleft). In the air the camera rises with the fighter and the label gives the height.

**Standing, walking, quick steps and jogging (new, Chan's 起式 references and notes):** standing still in a fight, both fighters hold the 起式: upright and square on, a short staggered stance with the left foot forward and the knees soft, the **left** upper arm reaching forward with the forearm leaning in so the hand, at eye height, points at the opponent's chest and head, and the right forearm forward and turned out a little, clear of the belly. Walking in a fight now **steps, follows and pauses**: the foot on the side you walk to steps out (the left walking forward or left, the right walking back or right), the other closes in back into the 起式, then it stands still a moment (0.15 s) and steps again. **The body only moves while a foot does**, so the feet stay planted: 57 cm per step and follow (rules.csv `walk_step_distance`, `walk_step_frames` 15 each, `walk_step_pause` 9). **Fight walking averages about 88 cm/s (new, Chan: each step goes 30% further, 57 cm instead of 44, in the same time; it was 68 cm/s)**, and the stride is longer to match; quick steps, dashes and the opponents' reactions are unchanged. Let go mid-step and you stop at once, the feet settling back into the 起式. The opponents step the same way (still slower walking back, and when tired); stepping in to their reach still gets one step-in pause per walk in, not one per step. With **no enemy about** (roaming a cleared chamber) you stand at ease, arms loose, and **jog** at 260 cm/s (new, Chan: 30% faster than 200, with 30% longer strides at the same leg rhythm, so the feet still match the ground) wherever you go; when a fight starts you ease back into the 起式 (a quarter of a second). A quick step is one big low stride: the foot on that side reaches out, the body sinks, the other foot follows, and it rises back into the stance over the recovery. To see them without playing: `scripts\pose-shots.bat walk+left/front step+back jog+forward/right` (any of the 8 ways for walking; forward, back, left or right for a quick step). Still too slow? A shorter `walk_step_frames` and `walk_step_pause` (say 12 and 7, about 110 cm/s) keeps the step and pause but brisker; that needs no new leg keys.

They also change colour with what they are doing:

- **Wind-up, by weight**: **yellow** light, **orange** medium, **crimson-magenta** heavy, **violet** pure energy (狮吼功). The glow builds as the strike nears. A **grab flashes white and orange**: no parry or guard stops it, so strike it or step back. A faint wedge in the same colour on the floor shows where the move will hit: as long as its reach and as wide as its hit angle. (Other wind-ups, such as a heal, are plain yellow.)
- **Early just dodge (new, Chan): read the wedge and dash.** Press 瞬身术 while you're standing inside a strike's wedge and it's a **just dodge at once**, before the hit even comes out: +5 Qi, "Just dodge!", the half-speed moment, and the strike is spent (it can't catch you later in its swing). This works through the whole wind-up of every strike, and on its hit frames as before. The exception is **铁砂掌**: its wind-up is long, so only its **last half** counts (from 0.3 s into its 0.6 s wind-up), and a dash in the first half only has its invincible frames to save you. Outside the wedge (too far, or off to its side) a dash is just a dash. **Grabs never give a just dodge**: a dash's invincible frames still slip one, but you get no Qi and no slow-down. A dash out of hitstun (a combo escape) still never gives one. The opponents get the same rule when they dash through your strikes. Each strike's share of its wind-up is the `dodge_window_pct` column in techniques.csv (empty = all of it, 50 = the last half).
- **Red**: active, the hit is live. The floor wedge turns red.
- **Green / light blue**: your 少林柔掌 window. Green is the perfect part (4 frames, after a 3-frame block), light blue the block parts either side.
- **Dark blue**: recovery, can't act.
- **White**: hit and frozen (hitstun).
- **Purple**: staggered after a perfect parry or a lost clash. Wide open: hit them!
- **Pale gold**: dizzy (a 狮吼功 roar with no poise left). Can't act: hit them before it wears off.
- **Grey**: recoil (a same-weight clash) or the short recovery after a successful parry.
- **Pale mint**: a quick step.

**Floating text** over the capsules shows what just happened: damage like **-6**, **Blocked!**, **Parried!** (perfect), **Stagger!**, **CLASH!**, **Too early! / Too late!** for a missed parry, and the stamina ones: **+10 stamina**, **-15 stamina**, **Exhausted!**, **Breath back**, **No stamina!** (you pressed a move while exhausted). It's a playtest aid only: press **F2** to switch it off or on.

The top lines show both HP bars and stamina bars, what each fighter is doing with its frame number, and **"chain now!"** while you are in the window where pressing the same button again starts the next hit. When the same fighter lands hits in a row before the other recovers, you see **"N hit combo"**.

**About 少林柔掌 (the parry):** it is a tap, not a hold. Each press winds up for 2 frames, opens a 17-frame window (about 0.28 s), then has a 10-frame cooldown if nothing hit it, so to block a whole string you tap once for each hit. When the dummy's hit lands in your window:

- **First 3 frames: Blocked (early).** Leeway for pressing a little early: a plain block instead of a hit.
- **Next 4 frames: PERFECT PARRY.** No damage, the dummy's attack is stopped and it is staggered (purple) for 30 frames, and you recover in 4. Hit it straight away. (Press 5 to 8 frames before the hit lands.)
- **The last 10 frames: Blocked.** No damage, but the dummy isn't interrupted: its string carries on, so tap again for its next hit. After any block you recover in 5 frames, then you can tap again.
- **Outside the window**, the hit lands as normal and the screen tells you whether you were too early or too late, and by how many frames.

**How 少林柔掌 looks (new, Chan's reference clip; look only, the frame data is unchanged):** left foot forward in a long bow stance. Each press plays the form: the right hand rises by the head with the left arm out low, then circles over the top to the front, palm up in front of the face, while the left hand draws in low to the belly, a little behind it. That's the guard, held to the end of the window; the legs and body stay still from here on.

- **A block swaps the hands**: the left palm comes up front and the right drops low (a mirror of the guard, the legs as they were). It holds 0.5 s (`parry_guard_hold` in rules.csv), unless you walk, step or press a move, then eases back into the stance.
- **Tap again while it's swapped** and the hands stay as they are; the next block swaps them back.
- **A perfect parry, from any frame of the window,** snaps into the follow-through: a lunge with both palms forward, turning side-on into a horse stance on the same feet, the left palm straight out at them and the right hand palm down at the belly. You hold it while they're staggered. **Press any move to cut it short** and strike (罗汉拳 comes straight out of it), or walk or step away.
- The follow-through pictures (parry 1 to parry end) are mirrored in Chan's folder, so the real video pushes with the right palm. The game plays them as they show: the left palm (Chan's choice).

**Stamina:** the blue bar next to each HP bar (100 to start). Both you and the dummy play by the same rules:

- **Every move costs stamina when you press it.** Each 罗汉拳 hit costs its own (8, 8, 9, 14: 39 for the whole string). Each 少林柔掌 tap costs 10, whether it blocks, misses or is perfect, so blocking a full string costs 40.
- **A perfect parry gives your 10 back** and the attacker loses 15 more ("+10 stamina" / "-15 stamina" float up).
- **Clashes cost a little:** 5 each for a same-weight clash, 8 for the side that loses.
- **Getting it back:** nothing while you're doing a move. Half a second (30 frames) after your last move, it refills at 40 per second standing still, or 25 per second while walking or reeling from a hit.
- **At 0 you're exhausted** (the bar turns orange, "Exhausted!" floats up): you can't use any move that costs stamina, so **no 少林柔掌, your guard is broken**, and no quick step or 轻功 either. You still walk at full speed (new: only opponents slow to half speed when out of breath), but you take 20% extra damage (a 6-damage hit does 7, the 12-damage finisher does 14). It lasts until the bar is back to 50: about 1.75 s if you stand still. Then "Breath back".
- The dummy gets exhausted too: its 3rd string in a row empties it (on the finisher), and it rests about 2.5 s before attacking again. That's your moment: it can't attack or parry and takes extra damage.

**Qi (气):** the gold bar after stamina, 0 to 100. Every duel starts you on 0, and it never refills by itself: you earn it by fighting well.

- **+2 for every hit that deals damage** (a full 罗汉拳 string is +8). A heavy move that wins its clash counts too.
- **+10 for a perfect parry** and **+10 for a perfect clash** ("+10 Qi" floats up in gold). A plain block, a same-weight clash or a lost clash gives nothing.
- It stops at 100.
- **铁砂掌 spends it** (below), and so does **佛心法** (20 Qi for 20 HP). In a run your Qi will carry over from one duel to the next.

**铁砂掌 (iron palm), on △:** one heavy palm strike instead of a string.

- Wind-up 36 frames (0.6 s), hit 3 frames, recovery 32 frames (0.53 s): 71 frames in all, about 1.2 s. Easy to see coming and very punishable if it misses. It stands its ground through the wind-up and steps 20 cm in with the palm, over the hit frames.
- **Its poses (from reference footage of the form and an iron-palm training drawing):** square on to the opponent, the arms rise out to the sides and up overhead, the hands come down past the face to the chest and press down to the belly (gathering Qi). Then the body turns side on, right side to the opponent, and sinks into a wide horse stance with the knees pushed out, the right hand rising to above the head. The wind-up moves quickly through all of that, then pauses for a moment (7 frames) with the palm raised before it strikes. On the hit the palm chops down, arm all but straight, and strikes forward at chest height while the left hand draws back to the hip. That finish is held still for 14 frames (0.23 s), then the body eases back to the fighting stance over the last 18 (0.3 s). `scripts\pose-shots.bat tiesha_zhang` shows it frame by frame.
- Costs 20 stamina, deals 15 damage, freezes the dummy for 40 frames, reaches 130 cm. It's heavy, so it wins normal clashes against every 罗汉拳 hit.
- **With 30 Qi or more, it powers up automatically:** it spends 30 Qi ("Qi 铁砂掌!" and "-30 Qi" float up), deals **double damage (30)**, and has **hyper armor** until it lands: the capsule winds up in deep gold instead of yellow, and if the dummy hits you then, you still lose the HP ("Armor!") but your palm keeps going. The armor ends once the palm has struck, so the 0.53 s recovery is still open.
- Armor doesn't beat 少林柔掌: a perfect parry still staggers it. Clashes still work the normal way.
- Under 30 Qi it's the plain palm and your Qi is kept.

**点穴 打穴冲指 (was 封穴), on ○:** one finger strike that seals your opponent's 外功.

- Wind-up 30 frames (0.5 s, standing still), then a **140 cm lunge** over 8 frames (0.13 s) with the hit going along with your body, then recovery 60 frames (1 s) if it misses: 98 frames in all. **If it hits, you're free 24 frames (0.4 s) after the hit**, a few frames before their 30-frame hitstun ends, so a landed 打穴冲指 doesn't leave you open; a miss (or a block) does. The lunge sits between the quick step (70 / 90 cm) and the 轻功 dash (260 cm), so 打穴冲指 connects from up to 255 cm away. The wind-up is long enough to parry or step on reaction, and a miss leaves you open for a second (a hit during the recovery interrupts it like any move).
- **Its poses (new, from Chan's reference frames 1-5):** standing naturally, the right hand draws back by the ear while the left forearm bends across in front of it, a ready pose it **holds dead still for the last 8 wind-up frames (0.13 s)**. Then the right hand thrusts straight out as the whole body shoots forward in one huge, unnatural step into a long bow stance, and it pulls back into its guard as it recovers.
- Costs 25 stamina (a 罗汉拳 hit costs 8), deals only 4 damage, freezes for 30 frames, reaches 115 cm from your body. It's light and can be clashed (Chan): read its long wind-up and clash it back.
- **On a landed hit the target can't use 外功 (罗汉拳) for 5 s.** 铁砂掌 is 内功 (a heavy strike), so it still works. A purple **【封】** icon and the seconds left show by their HP bar. 铁砂掌, parry, 轻功, quick step, 点穴 and 佛心法 still work. A blocked, parried or dodged 点穴 seals nothing.

**佛心法 (healing 炼气), on R1** (new name, was 仙辽术): spend **20 Qi to heal 20 HP** (new, Chan: was 10 for 10; you need at least 20 Qi).

- **Its look (new, Chan's reference clip):** a monk's 双手合十 prayer, calm, with no snap anywhere. The feet come in together and the legs straighten while the hands drop to the belly, palms up; they rise and close palm to palm against the chest, fully together halfway through. From there nothing moves but the head, bowing slowly until the heal lands; then it eases back into the stance.

- Wind-up 30 frames (0.5 s), channel 60 frames (1 s, the capsule glows green), then the heal lands ("+20 HP"), then 20 frames (0.33 s) to finish. 1.8 s in all.
- Placeholder sounds (made in code until there are real ones): a soft rising hum through the wind-up and channel, and a bright chime when the heal lands. A broken heal cuts the hum. F3 turns them off with the rest of the feel kit.
- No armor: **any hit in the first 1.5 s breaks it** ("Heal broken!"), no HP back, and the 20 Qi is gone. Use it when you've made space. Costs 5 stamina.

**The opponent uses both:** it throws 打穴冲指 like its other light attacks, but not while you're already sealed (and it can't use 外功 while you have it sealed). It heals when it's hurt, has the Qi, and is well out of your reach (the brain sheet's `heal` chance: novice 20, monk 40, master 60). It also counts your heal as an opening and runs in to punish it.

**擒拿手 (grab), on R2:** a fast, short grab that beats a parry, and a throw that knocks down.

- Reach in 10 frames (0.17 s, stepping 15 cm), then 4 frames to catch. It only reaches 100 cm (the capsules touch at 80), so you have to be close. Costs 15 stamina. No cooldown: the wind-up and recovery are the cost.
- **Caught:** you hold them while the wrist lock plays out (0.67 s now: see 小擒拿手 below), then the throw kicks them **130 cm for 14 damage** and **knocks them down**. You're free 32 frames after the kick; they can be up 40 frames after it at the soonest, so you're a little ahead, but too far away for a free hit.
- **Missed:** 32 frames (0.53 s) of recovery. A sure punish.
- **What it beats:** a 少林柔掌 parry, even a perfect one ("Parry can't stop a grab!"); hyper armor (a Qi 铁砂掌 wind-up); clashes (a grab never clashes). **But only on a fighter with no poise left, or a staggered one (new, Chan):** the monk, the master and the bosses have poise, and a grab on them is "Too heavy!" until it's broken (section "架势: poise").
- **What beats it:** a strike that lands on the same tick or earlier (your 罗汉拳 hit 1 out-speeds it if you press first), stepping back out of its 100 cm, or a 轻功 dash's invincible frames (it slips the grab, but **no just dodge**: no Qi, no slow-down; Chan). It can't catch a fighter in hitstun or on the floor. So it's rock-paper-scissors: **strike beats grab, grab beats parry, parry beats strike.**
- Held, you can't do anything, not even the dash.

**Knocked down:** the thrown fighter falls onto its back and lies face up. **Only a 下路 strike can hit you while you're down** (new, Chan: today that's 虎形拳 hit 1), at most 2 times a knockdown, damage only; every other move passes over you (section "三路: hit heights").

- For the first 20 frames (0.33 s) you can't do anything. Then **press any button to rise** (20 frames, 0.33 s, the capsule tips back up) or **hold a direction to roll away** (150 cm over 24 frames, 0.4 s, the capsule spins along the floor; hold back to roll away from your opponent). Both are invincible. The button that rises doesn't also start a move.
- Do nothing and you rise by yourself after 90 frames (1.5 s).
- **Exhausted (stamina hit 0 and hasn't refilled to 50 yet): you stay down** until it has, however long that takes.
- **The opponent stays down a while (new, Chan)**, even with stamina to spare, so you have time to reposition, get your breath back or line up a sweep for later: the novice and the monk lie there 1 to 1.5 s (60-90 frames), the master, mini bosses and boss 0.5 to 1 s (30-60), a different time within that each knockdown (`get_up_min` and `get_up_max` in brains.csv). Then it rolls back with its `step` chance, otherwise it rises. It doesn't attack you while you're getting up; while you're down the monk and the master may pounce on you with a 下路 strike (new, see "三路: hit heights"). You still rise whenever you like.
- The numbers are `down_min`, `down_max`, `rise_frames`, `roll_frames` and `roll_distance` in rules.csv.

**The opponent grabs too:** at each choice in grab reach it rolls the brain sheet's `grab` chance first (novice 10, monk 20, master 30). It never tries to parry your grab; it steps or dashes if it reacts in time, but at 10 frames most grabs are too fast to react to.

**Clashes (拼招):** if your hit lands in the last frames of the dummy's wind-up, the moves clash. Same weight: both bounce off (grey). Heavier move: it breaks through. Lighter move: it gets knocked aside. Hit the very first frames of that window and it's a **PERFECT CLASH**: the dummy is staggered (40 frames) whatever the weights. **You don't flinch (new, Chan):** your move carries on, holding its strike and playing its recovery (the clash takes the hit's damage, but you get +10 Qi), so you can **chain the next hit of your string straight onto the staggered opponent** (罗汉拳 1 into 2 lands about 22 frames after the clash, well inside the stagger). A single move just finishes and you're free well before them. 打穴冲指 gets its short on-hit recovery, as if it had landed. Weights (Chan's new ones, see "三路: hit heights"): 罗汉拳 hits 1-3 light, hit 4 medium; 铁砂掌 heavy (with or without Qi); 打穴冲指 medium. So hit 1 into the finisher's wind-up gets knocked aside, and so does hit 1 into a 打穴冲指 wind-up, unless you make the perfect frames.

**Feel kit (Stage 2):** every strike now lands with a short freeze (**hit-stop**), a burst of sparks with a flash of light, a sound, and a camera shake. The big moments also push the camera in a little. Press **F3** to switch it all off and on, so you can feel the difference.

- **Hit-stop** freezes the whole fight for a few frames right after a strike: both fighters, every timer, stamina regen. Nothing in the frame data changes. 罗汉拳 hit 1 still stuns for exactly 27 frames, but those 27 frames start after the freeze. The top line says **(hit-stop)** while it's frozen.
- **Buttons pressed during the freeze are kept** and used straight after it, so chaining the string on the "chain now!" beat works the same.
- Starting values (1 frame = 1/60 s):

| What happened | Freeze | Sound | Sparks |
| --- | --- | --- | --- |
| 罗汉拳 hits 1 to 3 land | 5 frames (0.08 s) | smack | small, pale orange |
| Heavy hit (罗汉拳 finisher, plain 铁砂掌) | 8 frames (0.13 s) | thud | orange |
| Qi 铁砂掌 lands | 12 frames (0.2 s) | crack | big, gold, camera push |
| A hit on hyper armor | 4 frames | thud | gold |
| 少林柔掌 blocks | 3 frames (0.05 s) | dull block | small, blue |
| PERFECT PARRY | 10 frames (0.17 s) | bright ring | green, camera push |
| Clash (any kind) | 6 to 9 frames | clang | yellow-white, camera push |
| PERFECT CLASH | 14 frames (0.23 s) | clang | the biggest burst, biggest push |
| The finishing hit (KO) | 20 frames (0.33 s) | gong | red |

The sounds are placeholders made in code (no sound files yet), so judge their timing and weight, not their quality.

**Hit reactions and knockback (Stage 2):** a fighter who gets hit leans back, holds that lean through the hit-stop, then springs upright in about 0.3 s. Bigger hits lean further (a 罗汉拳 jab 10°, a heavy hit 18°, Qi 铁砂掌 26°). A staggered fighter wobbles, and the loser of the duel tips over. Hyper armor barely flinches.

Hits also **push the defender back** (knockback). This is a rule, not just a look, so F3 doesn't turn it off. The push slides over 8 frames (0.13 s) once the hit-stop ends.

| What happened | Pushed back |
| --- | --- |
| 罗汉拳 hits 1 to 3 | 4 cm each |
| 罗汉拳 finisher | 70 cm (its lunge follows them 10 cm), so the string ends with them out of reach |
| 铁砂掌 (plain or Qi) | 50 cm |
| Same-weight clash | both fighters 25 cm, a real reset (110 cm apart becomes 160) |
| Hit on hyper armor, a parry, a lost clash | nobody moves |

Because of the small pushes, the full 罗汉拳 string only stays in reach if you start it **135 cm away or closer** (hit 1's 125 cm reach plus its 10 cm step in; hits 2 and 3 each step 15 cm to keep up).

**The opponent brain (Stage 3).** The opponent is now played by a brain that uses the same buttons and stick you do: the same three techniques (罗汉拳 on □, 铁砂掌 on △, 少林柔掌 on L1), the same stamina, Qi and frame data, and the quick step. It never reads your buttons. It only "sees" what you do a little late, like a person reacting. What it does, in order of priority:

1. **Carries on its string:** at each link of its 罗汉拳 it decides whether to press for the next hit. When it does, it presses on the first chain frame, so the rest of the string is a true combo once hit 1 lands.
   - **Getting out of your combo (new).** Once it notices it's been hit (its reaction time), it may dash out with a 轻功 dash if it has one (its `step` chance), and only if your combo caught it **doing nothing**: hit during its own attack, its string or just after one (its opening), it always takes the rest of your combo. Ordinary opponents never quick-step out. The mini boss and the boss can, also only when caught doing nothing: the mini boss 30% of the time, the boss 60% (`miniboss_step_escape` and `boss_step_escape` in `run.csv`). The top line says "stepped out of your combo".
2. **Answers a strike it sees coming:** a clash (拼招) when it can: it times its own strike to land in your move's clash window (the perfect frames when it can, which break your move and give it 10 Qi; the plain frames only with a move at least as heavy as yours). Otherwise a parry timed for your hit frame (sometimes aiming for the perfect part, sometimes the plain block part), or else a quick step to the side.
3. **Backs off to breathe** when its stamina is low (it walks back to 250 cm and waits). It still parries if it can pay for it.
4. **Punishes:** if it sees you recovering from a move, staggered or recoiling while you're in its reach, it may attack straight away.
5. **Otherwise it watches you, and only comes in when it means to attack (new, Chan).** Every so often it chooses: attack (it picks the move then; with enough Qi it always picks the Qi 铁砂掌), throw its parry on a guess, or watch (circle round you, or stand its ground). Watching, it never walks in. Once it decides to attack it comes straight in (with the odd quick step or dash forward to close a long gap) and **presses the move the moment you're in its reach**: the move's full reach, or up to 15 cm beyond it when the string's next hits step far enough forward to still catch you (罗汉拳 hit 1 reaches 135 cm, but it presses from 150). After each of its attacks it backs off to just outside its shortest move's reach before it watches again, so it's never left face to face with you doing nothing (a mini boss or the boss first stands through its opening, for you to punish). It never backs away from you: **step in to the reach of one of its attacks while it watches and it attacks**, as soon as it notices (its reaction time: the novice is slow to see you coming, the master almost instant), but **not before a very small pause (new, Chan)**:
   - **The step-in pause.** Each time you walk, quick-step or dash in on it inside the reach of one of its attacks, it first stands still and holds its attacks for 0.33 s (`step_in_pause` in brains.csv, 20 frames for the novice, monk and master). That's enough for **a quick step in and 罗汉拳** to land before it can hit you, even if it had already decided to attack. Then it is free to attack or move away. The HUD says "you stepped in: it waits a moment, strike first!".
   - It still **parries, guards, clashes, dodges and punishes** in the pause: it only holds its attacks. It walking in to you doesn't count (it attacks as it reaches you), and circling round it doesn't either.
   - One pause per approach: a steady walk in gets one, not one every frame. The next pause comes once you've been out of its reach, or stood without coming closer for 0.33 s. So stopping at the edge of a long reach (打穴冲指 lunges from 255 cm) and then quick-stepping in still gets you a pause.
   - **The mini boss and the boss never pause** (they have their opening after each attack instead).

   Stand still in its reach and it keeps watching and decides in its own time. During a mini boss's or the boss's opening it doesn't, so you can still walk in to punish.

The top line shows what it is up to, for example "watching you", "coming in to attack", "backing off to watch you", "circling you, watching", "saw your strike, parrying", "parrying on a guess" or "backing off to breathe".

Three brains to pick from on the loadout screen (you start against the monk):

| Brain | Reaction | Clashes what it sees | Parries what it sees | Aims for perfect | Guesses | Punishes | Attacks when it chooses |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 弟子 (novice) | 24 frames (0.4 s) | 5% | 15% | 20% | 5% | 30% | 35%, every 30 frames (0.5 s) |
| 武僧 (monk) | 18 frames (0.3 s) | 15% | 40% | 35% | 15% | 60% | 50%, every 20 frames (0.33 s) |
| 方丈 (master) | 12 frames (0.2 s) | 35% | 65% | 60% | 25% | 90% | 60%, every 12 frames (0.2 s) |

Things worth knowing when you fight it:

- **Every duel starts 300 cm apart** and the brain waits half a second (30 frames) before it moves, so a new duel or a restart never opens with you getting hit. Walking in at 200 cm per second, it needs about 1.4 s in all to reach you. (The training dummy never moves, turns or attacks; knocked down, it gets up. Walk up to it.)
- **罗汉拳 hit 1 lands 13 frames (0.22 s) after you press**, faster than any of the brains can react (12 frames to see it plus 2 to open a parry is already 14). So your opening jab only gets parried when the brain **guesses**. Its slow moves are different: your 铁砂掌 winds up for 36 frames (0.6 s), and every brain sees that coming in time.
- **It clashes on reaction, so only slow strikes.** Your 铁砂掌's clash window is frames 28-35 of its 36-frame wind-up (perfect on 28-29). Its quickest clashable move is 罗汉拳 hit 1 (13 frames), and 罗汉拳 is lighter, so it has to hit the perfect frames: it must press by frame 16. The master sees your palm on frame 12 and can; the monk (18) and the novice (24) see it too late. Your 打穴冲指 (30-frame wind-up, window frames 24-29, perfect 24-25) is medium now and 罗汉拳 hit 1 light, so only the perfect frames would win, and the master (reaction 12) is too slow for those: it no longer clashes your 打穴冲指 at all, as it would lose in the plain frames. The top line shows "clashing into it (拼招)" while it waits for its frame. 擒拿手 can't be clashed.
- **A wrong guess is your chance.** When it throws 少林柔掌 and nothing comes, it's stuck for 29 frames (0.48 s) and paid 10 stamina. Wait for the parry colours to pass, then hit it.
- **After it blocks one hit, it can block the next only if the gap is long enough.** A block costs 5 frames of recovery, a new parry takes 2 frames to open and its window starts with 3 block frames. 罗汉拳 hit 3 lands 9 frames after hit 2, so a parry re-pressed straight after a block is in time to block it. The same is true for you when it attacks you.
- **It gets tired like you do.** Every parry costs it 10 stamina and every strike its own cost. When it backs off to breathe, chase it.
- Its choices come from a random roll that starts the same way every time (a "seed"), and the seed changes each new duel, so duels differ but the game stays fully repeatable for testing.

**Full 3D: the floor, the camera and walking.** The fight is no longer on a line. You and the dummy stand on a square floor (the grid lines are 1 m apart, out from the middle), and you can walk in any direction. **The floor is 9.8 m each way (new, Chan: 30% smaller than the old 14 m)** for every fight and the practice arena; **a mini boss or the boss fights on the old 14 m floor**. A cleared chamber you walk about keeps the floor its fight was on, with the doors just inside its far edge.

- **The camera** sits behind you (4.4 m back, 3.5 m up) and a little to your right (2.2 m), always looking at the dummy (lock-on). Each fighter has a small dark "nose" on its face that shows which way it looks.
- **Walking is relative to the dummy:** W / stick up walks straight at it, S / stick down backs away, A and D (stick left and right) circle round it. Up close, walking into it slides you round its side. The stick walks as fast as you push it; full speed is 200 cm per second, diagonals included.
- **Both fighters turn to face each other** while they're free (standing, walking, quick-stepping or reeling from a hit). **Once a fighter attacks, the turning stops:** the attack aims where the other fighter stood on the frame it started, and every follow-up hit of that string goes the same way. Turning comes back when the string is over. So if you side-step the dummy's first punch, the rest of its 罗汉拳 string carries on into empty air.
- **Hits have a width now (hit angle).** A strike only lands if you're inside its wedge, not just inside its reach. Step to the side during the wind-up and it can miss you.

| Move | Reach | Hit angle (wedge) |
| --- | --- | --- |
| 罗汉拳 hit 1 | 125 cm | 60° (30° either side) |
| 罗汉拳 hit 2 | 120 cm | 60° |
| 罗汉拳 hit 3 | 125 cm | 70° |
| 罗汉拳 finisher | 140 cm | 90°: a wide hook, harder to step round |
| 铁砂掌 | 130 cm | 60° |

**Attacks step in (外功).** Fighters no longer punch from where they stand: each 外功 strike moves the attacker forward along its aim during the wind-up, so the step is done as the hit comes out. This is the same for you and the dummy. It stops when the two of you are touching (80 cm apart). **罗汉拳 is different (new):** it holds its ground through the wind-up and its step comes on the hit instead (a 10-15 cm lunge over the active frames), so the punch or kick drives the body forward. Same distance as before, so its reach is unchanged.

| Move | Steps forward | Over |
| --- | --- | --- |
| 罗汉拳 hit 1 | 10 cm | 13 frames (0.22 s) |
| 罗汉拳 hit 2 | 8 cm | 19 frames (0.32 s) |
| 罗汉拳 hit 3 | 8 cm | 6 frames (0.1 s) |
| 罗汉拳 finisher | 15 cm | 19 frames (0.32 s) |
| 铁砂掌 | 20 cm | its 3 hit frames, with the palm (it stands still through the wind-up) |

So the whole 罗汉拳 string walks 41 cm forward, and it now reaches if you start it **130 cm away or closer** (it used to be 116). If a hit is knocked out of its wind-up, its step stops too.

**Quick step (everyone has it, no slot needed).** Tap a direction twice quickly (W W, S S, A A or D D, or the stick or D-pad the same way twice) for a short, quick step that way: forward to close in, back to get out of reach, left or right to get off the line of an attack and reach the dummy's side.

- **70 cm forward or back, 90 cm left or right**, in **8 frames (0.13 s)**, then **6 frames (0.1 s)** before you can act again: 14 frames (0.23 s) in all. Walking covers 70 cm in 0.35 s, so it's about three times as fast, but it's a step, not a roll or a dash.
- The second tap must come within **14 frames (0.23 s)** of the first. Only the four straight directions count: a diagonal does nothing.
- Costs **6 stamina**. You can't quick step while exhausted.
- **Quick step out of a combo (new).** Caught by a string? Double-tap a direction while you're still reeling (white) and you step out of the hitstun at once, like the 轻功 dash escape: same 6 stamina, same invincible slide, and it never gives a just dodge. Not while exhausted, and not while 点穴-locked (【困】). "Escaped!" floats up when it works.
- **Invincible while it slides, open in its recovery (new).** The whole 8-frame slide (0.13 s) is invincible: a strike that lands then passes through you. The 6-frame recovery is not, so a strike that lands after the slide hits you as normal. That's fewer invincible frames than the 轻功 dash (10 frames, 0.17 s), and unlike the dash a strike it slips gives **no just dodge and no Qi**. The capsule turns pale cyan while it's invincible. A side step as the dummy starts its 罗汉拳 wind-up (yellow) still takes you out of the punch's wedge, and you end up at its side, in reach for your own punch. The number is `quick_step_invincible` in `rules.csv` (at most `quick_step_frames`).
- Left and right steps curve round the dummy, so you stay about the same distance away.
- Pressed while you're busy (in a move, or just hit), it waits up to 6 frames (the input buffer) and comes out as soon as you're free, like a button press.
- It isn't a 轻功 technique. Later 轻功 slot techniques will be the real dodges; the quick step is the bare minimum everyone keeps.

## 6. Tuning while you play

All the numbers are in two sheets you can open in Excel (save as **CSV UTF-8**), then close the game and double-click `play.bat` again:

- `game\data\techniques.csv`: each technique's frames, damage, reach, chain window, perfect parry frames.
- `game\data\rules.csv`: HP, input buffer, and the test settings added for this step:
  - `walk_speed`: how fast you jog with no enemy about, in cm per second (260). In a fight you walk in steps instead: `walk_step_distance` (57 cm a step and follow), `walk_step_frames` and `walk_step_pause`. Change `walk_step_distance` or `jog_stride` and the leg keys must be made again (`locomotion_keys.py --write`), or the feet slide; a test reminds you.
  - `start_distance`: how far apart the duel starts (300 cm, out of every attack's reach, so nobody is hit the moment a duel starts or restarts).
  - `opponent_ready`: frames the opponent brain waits at the start of a duel before it moves (30, half a second).
  - `brain_press_beyond`: how far beyond a move's full reach an opponent going in to attack still presses it, when the string's next hits step far enough forward to catch you (15 cm; 0 = only from inside the first hit's reach).
  - `min_distance`, `arena_width`, `boss_arena_width`: how close the capsules can get, and how big the square floor is (980 = 9.8 m each way; 1400 = 14 m for a mini boss or the boss).
  - `quick_step_distance` (70 cm forward/back), `quick_step_side_distance` (90 cm left/right), `quick_step_frames` (8), `quick_step_recovery` (6), `quick_step_invincible` (8, the whole slide), `quick_step_stamina` (6), `quick_step_tap_window` (14): the quick step.
  - `parry_recovery`, `parry_perfect_recovery`, `parry_perfect_stagger`: how long you recover after a block or a perfect parry, and how long a perfect parry staggers the attacker.
  - `clash_recoil_frames`, `clash_lose_stagger`, `clash_perfect_stagger`: the clash results (`clash_perfect_recovery` is gone: the striker no longer recoils from a perfect clash).
  - `stamina_max`, `stamina_regen`, `stamina_regen_still`, `stamina_regen_delay`: max stamina and how fast it comes back.
  - `exhausted_until`, `exhausted_damage_pct`, `exhausted_walk_pct`: how long exhaustion lasts, the extra damage and the opponents' slower walk (you always walk at full speed).
  - `parry_perfect_drain`: how much stamina a perfect parry takes from the attacker. Each move's own cost is the `stamina` column of `techniques.csv`.
  - 铁砂掌's power-up is three columns in `techniques.csv`: `empower_qi` (30), `empower_damage_pct` (200 = double) and `empower_armor` (true). Any technique can get them.
  - `qi_max`, `qi_start`, `qi_per_hit`, `parry_perfect_qi`, `clash_perfect_qi`: the Qi bar's size, what you start on, and what a hit, a perfect parry and a perfect clash give.

- `game\data\feel.csv`: the feel kit, one row per kind of strike (hit, heavy_hit, empowered_hit, armor_hit, block, perfect_parry, clash_recoil, clash_break, clash_lost, perfect_clash, ko):
  - `hitstop`: frames the fight freezes (0 to 30).
  - `shake`: camera shake in cm (0 to 50). `push`: how far the camera moves in, in cm (0 to 100).
  - `spark`: size of the spark burst in cm (0 = none, up to 200).
  - `sound`: none, thud, smack, crack, block, ring, clang or gong.

- Knockback: the `knockback` column of `techniques.csv` (cm per hit), and in `rules.csv` `knockback_frames` (how long the slide takes) and `clash_recoil_push` (how far a same-weight clash pushes each fighter). The test script prints how close a string must start for every hit to stay in reach.
- Stepping in and hit width: the `advance` column of `techniques.csv` (cm the attacker steps forward) and `hit_angle` (how wide the strike is, in degrees; 360 or empty = all round).

- `game\data\brains.csv`: the opponent brains, one row each (novice, monk, master). Add a row to make a new opponent; it appears on the loadout screen.
  - `reaction`: frames before it notices what you do (0 to 60; a person takes 15 to 20).
  - `think_every`: in reach with nothing to react to, how often it makes a new choice, in frames.
  - Chances out of 100: `aggression` (attack at a choice), `punish` (attack when it sees you open), `chain` (press for the next hit of its string), `parry` (parry a strike it sees coming), `perfect` (aim that parry at the perfect frames), `step` (quick step aside from a strike it didn't parry, or forward to close a long gap), `circle` (circle round you instead of waiting), `guess` (throw its parry on a guess), `heavy` (pick 铁砂掌 over 罗汉拳).
  - `rest_below`: below this much stamina it backs off to breathe.

Run `scripts\test.bat` after editing to check the sheets.

## The second move in each category

Switch them in the pause menu (Tab, Esc or pad Start). The numbers are in `techniques.csv` and `rules.csv`.

- **虎形拳 (外功, □).** Three hits (the pounce medium 下路, the roll and the stamp light 中路, new, Chan), 8 + 8 + 10 = 26 damage (罗汉拳: 31). Each hit leaps: hit 1 springs **125 cm** forward (打穴冲指's lunge is 140), hit 2 rolls 95 cm and hit 3 leaps 45 cm (罗汉拳 steps 10 to 15). Hit 1 winds up 18 frames, then a slow roll into hit 2 (it lands about 23 frames after hit 1), then a quick stamp (17 frames after hit 2), against 罗汉拳's hit, hithit, hit. Tap □ in each chain window like 罗汉拳; it connects from 245 cm away.
  **Its poses (from the reference footage), in a slow - instant - slow - instant rhythm:** hit 1 moves into the tiger form (square on in a horse stance, both claws close to the chest: one forearm across it at shoulder height, the other claw in front of the lower chest) and holds it, then **pounces**: a diving lunge with both claws out, the hit carried along with the body. The pounce **stops where it lands** and knocks the opponent back **90 cm**; the dive carries on down until the head reaches the floor as the hit ends (its 6 active frames, 0.1 s). It goes straight on into a **forward roll** after them, a little slower (18 frames, 0.3 s), moving forward on every frame for 95 cm: over the back tucked, sitting up, and rising into a low crouch on the left knee, then the left claw strikes instantly from a bow stance, the right arm arched over the head. Hit 3's wind-up never holds still: standing on the left leg, the right knee keeps rising while the left hand reaches out to aim and the right draws back to the waist, and at the peak it **stamps forward** 45 cm as the right hand shoots out. From the pounce to hit 2 landing, and all through hit 3's wind-up, the body never stops for a frame; it only holds still on the hits themselves. **The roll still combos:** hit 1 stuns for 26 frames, and even when the pounce lands on its first frame (close range) hit 2 lands with 2 frames of that stun to spare, if you chain on the first 2 of the 6 chain frames. Press □ as the pounce lands and the press is kept until the window opens. Chain later and hit 2 still comes out, but the opponent gets 1-4 free frames, enough for a fast parry or quick step and nothing else. Without hit 2, hit 1's own recovery rolls you on 90 cm and stands you back up, so you finish just in front of the opponent you knocked back, a few frames before they can act. A pounce that misses rolls on too: it carries you about 2 m and leaves you recovering close to them.
- **狮吼功 (内功, △).** Stand still and roar: 0.4 s wind-up, then a ring 220 cm all round you that stays live for 0.2 s (12 frames), so a roar a little early still catches someone stepping in. The wind-up gathers Qi: a deep breath, leaning back with the hands gathering at the 丹田, then the hands drawn up to the chest, elbows wide; on the roar both palms are pushed right out at once and held there while the ring is live. Needs 15 Qi and spends it; you can't use it with less. 20 damage; **since step 3 of the poise update it no longer knocks down: it pushes a fighter with no poise left 80 cm and leaves them dizzy, and strikes a fighter lying down** (section "眩晕: dizzy"). It's **pure energy**: no light, medium or heavy move can clash it (a strike into its wind-up just hits you), and two energy moves that meet cancel out ("Cancelled!"), whatever they cost. 少林柔掌 can block it but never perfect-parry it; 硬气功 takes half. 0.6 s recovery if it misses.
- **纵云梯 (轻功, ✕).** A high jump, **now under your control (new, Chan)**:
  - **Height: hold ✕.** Hold it to the top (0.25 s) for the full 240 cm. Let go sooner and it stops rising and lands sooner: a tap is a hop about 1 m high that is down again after about 0.25 s (never above the strikes); let go a little way up and it still clears them for a moment. Pressing again in the air does nothing. (`jump_cut_gravity_pct` in rules.csv: how hard the rise is cut, 300.)
  - **Distance: hold the stick.** It only travels while you hold a direction: hold it the whole jump for the full 300 cm (so from 150 cm away you land 150 cm behind them), let go mid-air and it drops straight down from there. With no direction it goes straight up and lands where it took off. The way is set the first frame you hold a direction (on take-off or in the air) and stays: it doesn't follow the stick round after that.
  - So a held jump with the stick held is the old jump; a tap with the stick held is a short low hop (about 1.6 m); hold ✕ with no stick to go straight up.
  - Invincible for its first 6 frames but never a just dodge, and you can be hit in the air after that. 15 stamina like the dash. It can't break out of a combo (only the dash can). It holds one pose in the air, like a wuxia film: from the moment its feet leave the floor it's already in it, arms spread like wings, knees out wide with the soles touching (Chan's sketch), head tilted down, and it doesn't move until its feet touch the floor again. Then it snaps to a soft landing and rises into its stance.
  **Landing behind them loses you:** the opponent stays facing where you took off and keeps going the way it was moving or attacking for its reaction time (the novice 0.4 s, the monk 0.3 s, the master 0.2 s). **Then it notices and turns round to you gradually (new, Chan: no more freezing)**: over 1 s for the novice, 0.75 s for the monk, 0.5 s for the master (`relock` in brains.csv, frames per half turn), **backing away from you as it turns** to keep its distance, and pressing nothing. You walk faster than it backs off, so chase it and hit it before it faces you; the HUD says "turning round to find you". Hitting it, grabbing it or knocking it down turns it the rest of the way at once (over 0.3 s, `relock_turn_frames`). You never lose your opponent yourself.
- **无相劫指 (点穴, ○).** Tap ○ twice: two light finger strikes (tap again any time while hit 1 holds its finish). **Hit 1 is instant** (3-frame wind-up): the body drops into a deep crouch, the left foot on its toes, as the right hand whips up from below in an arc and the left hand pulls back and up. **Not followed up, hit 1 holds its finish** (new, Chan): it stays down in the crouch for 0.2 s, then eases back up into the stance over 0.2 s (a 24-frame recovery, was 6). All that time a second tap is still hit 2 (before, a slightly late tap started hit 1 over again), and **a quick step, the 瞬身术 dash or 纵云梯 cuts the hold short** to get away from a miss; any other attack has to wait until it's over. **Hit 2 comes after a slight pause, like 罗汉拳's** (new, Chan: a 20-frame wind-up, 22 frames from hit 1 to hit 2 as with 罗汉拳's first two hits): still low for a moment, then the body rises onto the straight left leg with the right knee raised high, the left hand arcs up and forward and the right hand pulls back in front of the chest, and the right foot stamps down as it recovers. Hit 1 now stuns 27 frames (like 罗汉拳 hit 1), so tapped in the first 5 frames of the hold it's still a true combo (tap later and hit 2 still comes out, but they get free frames to block or step away), and caught by hit 1 you have one last chance in the pause: quick-step out, or raise 少林柔掌 or 硬气功. Hit 2 lunges 10 cm. 5 + 5 damage. Very close: 95 cm (touching is 80). If **both** land, your opponent is locked for 5 s: no quick step, no 轻功 at all, and half walking speed (【困】 by the HP bar). **Hit 2 goes back to the stance more slowly** (new, Chan): it holds the raised knee a moment, stamps the foot down with the hands still out, then draws the hands back into the guard (a 30-frame recovery, 0.5 s, was 21). Its stun went up to match (33 frames, was 24), so a landed hit 2 still leaves you free first; a whiffed or blocked one leaves you open a little longer.
- **硬气功 (防身, L1).** Press and **hold**: the guard is up from the first frame and stays while you hold. Light and medium strikes deal nothing; heavy (铁砂掌) and energy (狮吼功) deal half. No hitstun, no knockback, no knockdown, no 点穴 seal or lock gets through. **New look (Chan's picture):** it snaps straight into a brace on the first frame, right foot forward in a deep bow stance, leaning in a little with the chin down, both fists in front of the middle and the elbows tucked to the ribs, and stays in it while you hold. Raising it is free; each block costs stamina (6 light, 10 medium, 16 heavy), and at 0 stamina the guard drops and you're exhausted. No parry. Grabs go through it, and it stays facing the way it was raised, so a quick step or 纵云梯 round to its back gets through. Let go: 8 frames to lower it.
- **龙爪手 (擒拿, R2).** A grab like 小擒拿手 (0.2 s reach-in, 100 cm). Once it catches, **tap R2** to strike, up to 3 times, 7 damage each (21 in all; 小擒拿手's throw does 14). The 3rd knocks down and sends them 100 cm. Taps closer than 0.2 s apart wait their turn. Each window is 0.75 s: tap nothing and they slip free while you finish your recovery. **New look (Chan's notes and drawing):** the wind-up starts low, coiled with the right claw down by the hip, and the claw sweeps forward and up onto their shoulder; left foot forward through the catch, then **the right foot steps in with strike 1** and stays forward to the end. On strike 3 you bend over a little to your left, and your left hand drops toward the floor with the swing instead of flying out behind. Timing and damage unchanged.
  **Its poses (new, Chan's reference clip, turned side-on):** low, knees bent, left foot forward the whole way. The reach-in raises the right knee and sweeps the right claw up overhead, then drops into the low stance as the claw comes down on their shoulder (they're drawn to 85 cm). Strike 1: the left claw into the chest, and they double over. Strike 2: the right claw rises under the chin and snaps their head back. Then the elbow comes forward with the forearm straight up, and strike 3 swings the forearm over and down into the belly with the elbow staying where it was (Chan's drawing), bent over with the left arm thrown out behind; they're knocked flying onto their back.
- **小擒拿手 is a wrist lock now (new, Chan's reference clip).** The reach-in is a stepping right punch to the middle section. Caught, they're set at 110 cm, their left hand on your wrist, and you hold them **0.67 s (40 frames; was 1.25 s, now 30% faster, Chan)** while the lock plays out: your left hand traps their hand, the fist opens and rises, turns in and cuts down on their wrist with the palm's edge. Then you drop into a long low lunge and **drag them out by their straight arm** (new): you slide back 30 cm as the lock is set (`hold_drag` in techniques.csv, a new column), so you end up 140 cm apart, their arm pulled straight and down and them down on one knee, bowed. **The kick comes straight out of the drag** (new, no rising or chambering first): 罗汉拳 3's kick, in the face, on the first frame of the throw. 14 damage, and they fly back 130 cm onto their back. **They can break out any time before the kick** (new, Chan: all 0.67 s of the hold, the lock and the drag too; was only the first 0.35 s). The drag still starts 0.35 s in (`drag_from` 21).
- **Breaking out of a grab (new, any grab).** Grabbed? Press **your own grab button** (whichever grab you have) to break out: both of you take a quick step back, 40 cm each, and are straight back in the stance (0.23 s, `grab_break_recoil` 14, was a 0.33 s reel), Street Fighter style (out of 小擒拿手 you end up about 190 cm apart, out of 龙爪手 about 165). Against 小擒拿手 you can do it any time before the kick; against 龙爪手 only before its 1st or 2nd strike: the 3rd window is too late. The novice has no grab, so it never breaks out; the monk sometimes does in time; the master usually does.
- **Knockdowns fall now (new).** A knocked-down fighter is thrown off its feet: it tips back at once, arcs through the air (30 cm high over 0.3 s, `down_fall_frames` and `down_fall_height` in rules.csv, look only) while the knockback carries it, and lands face up. A KO still drops flat at once. Rising tips the body back up into the stance; rolling away corkscrews along the floor.
- **易筋经 (炼气, R1).** **Powers up 40% quicker** (new, Chan): a 0.3 s wind-up and a 0.6 s channel (佛心法's are 0.5 s and 1 s), then the same 0.33 s finish, for 10 Qi. **Its look (new, Chan's drawing, 图2 then 图3 then 图1):** the arms sweep out to the sides and flow on up overhead into a ring, held a moment; then, as the buff goes up, it snaps down into 图1, forearms level across the chest with the hands meeting, held a moment before the stance. When the channel ends, all your damage is x1.5 for **10 s** (【气 x1.5】 by the HP bar). Hit before then, nothing, and the Qi is gone.

**Every block works the same** (少林柔掌's block frames or 硬气功): light and medium strikes deal nothing, heavy and energy strikes deal half, and a blocked 点穴 applies no seal or lock. A 少林柔掌 perfect parry still stops everything except energy.

**Renames:** the parry category 化劲 is now **防身** (the sheet still accepts `huajin`), the old grab is **小擒拿手**, the parry 化绵掌 is now **少林柔掌**, and the heal 仙辽术 is now **佛心法** (new, Chan).

## 7. The questions for this build

**First, 撞墙 walls and the kneel (step 4):** back the novice into a wall and finish a string with 罗汉拳 4 or 虎形拳 3 (or roar or pounce), then try it on the monk once its poise is broken. Can you tell when you hit the wall (the spark, the thud, "Wall!")? Is 30% stamina a hit the right amount, and 20 cm cut off the right amount of wall? Does the kneel read at a glance, and is 0.75 s long enough to get a hit in? Does being cornered yourself feel fair, or too punishing? Should the opponents learn to push you toward walls, or to keep off them?

**Then, 眩晕 dizzy and the new 狮吼功 (step 3):** roar at the novice, then the monk and master once their poise is broken (in a combo: 罗汉拳 1-4 into 狮吼功 5). Does the dizzy read at a glance (the slump and the head shake)? Is 1 s right, or too short to get a hit in after the roar (see "How much it gives you")? Does the roar feel right without its knockdown, and is striking a fighter on the floor with it useful? When the monk or master roars at you, is being dizzy fair?

**Then, 架势 poise (step 2):** fight the monk (medium) and the master (heavy) in the practice arena (F4), then a run to the chamber 10 mini boss (heavy). Can you tell when an enemy is holding its footing and when it stumbles? Are 2 and 4 poise the right amounts, and 0.5 s the right time for broken poise to come back? Does a perfect parry into a grab or a combo feel like the right way into a heavy enemy, and is "Too heavy!" clear? Is the stumble pose readable? Do the novice and the common enemies still feel the same?

**Then, 三路 (hit heights, step 1 of the poise update):** do the three hit poses read at a glance in a fight: can you tell a 上路 from a 中路 from a 下路 hit? Which pose looks wrong? Does pouncing on a fighter lying down with 虎形拳 hit 1 feel good, and are 2 floor hits per knockdown the right cap? Is the monk's 40% and the master's 70% chance of pouncing on you too much? Do the new weights change your clashes the way you wanted (罗汉拳 1 now loses to 打穴冲指)?


**Then, the 20-chamber run (from the last build):** play a few runs. Does the pace of 20 chambers feel right, and does the door mix (50 / 30 / 20) give you real choices? With no heal after a win, do Medicine and Elixirs come up often enough to keep you alive, and how high do your max HP, stamina and Qi get by the boss with no cap? Is the 300 HP, 8-move boss the right last fight?

0. **The second moves:** switch each category in the pause menu and try it against an opponent using the same move. Which numbers feel off (虎形拳's leaps, 狮吼功's ring and Qi cost, 纵云梯's distance, 无相劫指's lock time, 硬气功's stamina per block, 龙爪手's tap window, 小擒拿手's 0.67 s lock, breakable all the way, 易筋经's 1.5x)?
1. **Does it feel like a fight now?** Against the monk, does the opponent close in, attack and defend in a way you can read? Anything it does that looks robotic or unfair?
2. **Difficulty:** is the novice easy enough to learn on, and the master hard but beatable? Which numbers would you change first (reaction, parry chance, how often it attacks)?
3. **Guessing:** can you spot its guessed parries and punish them? Does it guess too often or too rarely?
4. **What should it learn next?** For example: clashing on purpose, keeping its distance with quick steps, or holding back its string when you block.

5. **The Awakening and 窍门:** does the Awakening come up about as often as you'd like next to the Trial? With 无招如意, is 10 Qi a chain the right price: does stamina stop the loops, or do they go on too long (and with 山穷仙境 at its new 30 Qi)? Does firing by itself when you mash feel right, or should it need a deliberate press? Which 窍门 feel too strong or too weak to pick?

6. **Combo chains and dodge cancels:** which chains did you find that really combo? Do the instant pose switches between moves look too sudden, and which ones worst? Is half the recovery right for the dodge cancel? Do the escape counts (novice 12 / 9 down to the boss 6 / 4) stop long combos at about the right time?

7. **The new actions (skill levels):** take them in a run (or a 秘卷 Secret Scroll). Does the second dash, the double jump or the dive kick feel worth a level? Is half-speed guard walking useful, and is 0.1 s for a guard parry too strict or too easy? Is the wave's 150 cm and 1 s stagger right?

Anything else that feels off is useful too, with roughly which move and what you expected.
