---
name: shaolin-wushu-movement
description: Shaolin 36's kung-fu movement guide - the spirit of real Shaolin wushu as a guideline (not a 1:1 copy) - style principles (拳打一线, 曲而不曲直而不直, 滚出滚入, 进低退高, 六合, 手眼身法步, 动迅静定), hand forms 手型, stances 步型, footwork, strikes and where their force lands (力达), kicks, sweeps, falls and rolls, staff, the small movements that make a fighter read as Shaolin, and how each maps to the game's moves. Use when posing or animating any move or state, giving a 3D model hand shapes or secondary motion, placing hit effects, or designing a new move (real, invented by Chan, or from wuxia fiction).
---

<!-- Written for Shaolin 36 on 6 Dec 2026 from research for Chan: the Zhengzhou standard DB4101/T 73—2023 《少林武术基本动作要求》 (transcribed in references/db4101-t73-2023.md), traditional sayings, and how Sifu's team animated Pak Mei. Sources at the end. -->

# Shaolin wushu movement

## Chan's rule: a guideline, not a recreation

Chan, 6 Dec 2026: the game's moves mix real Shaolin names, moves Chan invented and moves from wuxia novels (无相劫指, 龙爪手 and 狮吼功 are famous from Jin Yong's books). **None of them has to follow real wushu 1:1.** This research is a guideline and a reference, so the moves carry the *spirit and impact* of Shaolin.

So:
- **Chan's design and words win** over the reference and over this skill, always. 扫堂腿 is the example: the standard's 后扫腿 puts both hands on the floor, but Chan chose one palm for kick 1 and none for the charge.
- Never "correct" an approved move toward the real form unasked. Suggest it, with the reason, and let Chan choose.
- For an invented or wuxia move, use the principles below so it still *feels* Shaolin: the rooted stance, the line, the snap, the held finish.
- Game readability beats realism. Enemy tells stay big and long (`shaolin-enemy-design`), and poses are exaggerated 20-30% so they read at play distance (`game-animation-principles`).

Use with `pose-from-reference` (the posing loop and tools), `game-animation-principles` and `shaolin-3d-pipeline` (the rigged model).

## The style in six ideas

These come from the standard's definition of Shaolin wushu (§3.1, §4) and common teaching. Each has a concrete animation meaning.

1. **拳打一线, the strike travels one line.** The fist goes straight from the waist to the target, with shoulder, hip and feet lined up behind it; no loops. Whole forms also travel along a line, and 拳打卧牛之地 says a Shaolin form fits in the space an ox lies in: compact, no wide wandering. *In the duel the line is the line between the fighters: strikes and steps stay on it.*
2. **曲而不曲，直而不直, bent but not bent, straight but not straight.** At full reach the elbow keeps a slight bend and is never locked dead straight, and a bent guard arm is still firm, never slack. *Strike keys: elbow about 5-10 degrees, not 0. Guard arms rounded.*
3. **滚出滚入, rolling out and in.** The fist or palm screws as it travels. A 冲拳 leaves the waist palm-up and turns palm-down as it lands, then turns back on the way home. The other hand pulls back to the waist at the same moment. *The stick figure has no forearm twist; the 3D rig must add it (forearm twist bone or hand roll), in the last third of the strike.*
4. **进低退高, low going in, high coming out.** The body sinks when it steps in to attack and rises a little when it steps away. *Hips drop a few cm through an advancing wind-up and strike; retreats lift slightly.*
5. **内外合一 and the 六合 (six harmonies).** The outer three: **hand with foot, elbow with knee, shoulder with hip.** The hand lands as the foot plants, the elbow sits over the knee, and the shoulders stay square over the hips. The inner three (heart with intent, intent with qi, qi with force) show as the breath, the eyes and the stillness. *On a stepping strike the front foot plants on the hit frame or the frame before (the 踩劲 stamp), never after.*
6. **动迅静定, fast in motion, settled in stillness.** Explosive movement, then a dead-still, rooted finish. This is already Chan's rhythm: a readable wind-up, an instant strike, a held finish (铁砂掌 holds 14 frames).

**手眼身法步 (hands, eyes, body, method, steps)** names the five things a teacher watches. A rhymed saying gives four of them: 拳如流星 (the fist like a meteor), 眼似电 (eyes like lightning), 腰如蛇行 (the waist like a moving snake, turning to drive the power), 步赛粘 (steps that stick to the ground). "The fist like a meteor" means no telegraph. That is right for the player's strike phase only: enemy wind-ups stay readable.

**The 十二型 (twelve images)** is a traditional long-fist teaching, common in wushu schools; its exact source isn't verified. It gives a vocabulary for describing a move to Chan: 动如涛 (moves like waves), 静如岳 (still as a mountain), 起如猿 (rises like an ape), 落如鹊 (lands like a magpie), 立如鸡 (stands like a rooster on one leg), 站如松 (stands like a pine), 转如轮 (turns like a wheel), 折如弓 (bends like a bow), 轻如叶 (light as a leaf), 重如铁 (heavy as iron), 缓如鹰 (slow as a hovering eagle), 快如风 (fast as wind). For example: 纵云梯's landing is 落如鹊, 铁砂掌 is 重如铁, the 起式 is 站如松, 扫堂腿's pivot is 转如轮.

## Hand forms (手型)

Built 7 Dec 2026. The stick figure has no hands; the 3D model shapes its fingers from each key's `hand_r` / `hand_l` rows in `game/data/poses.csv`: the `hand` column names a form from `game/data/hands.csv`, and the angles bend the wrist (pitch toward the palm, minus for 立掌; yaw turns the forearm: 0 palm in, 90 palm down as in 平拳, -90 palm up as a fist chambered at the waist; roll toward the little finger). The exact finger positions are in `references/db4101-t73-2023.md` §5.1.

Chan's rulings (7 Dec 2026): every visible moment gets its hand posture, not only the hit: the stance, each wind-up key, the strike and the recovery ("I will want to be very detailed on all moves' all visible moment's hand posture"). Moves with 点穴 use 剑指, not a palm or fist ("usually use index finger and middle finger to point and stab opponent").

hands.csv's forms so far: `fist` (平拳 and 立拳 are the same fist; the wrist's yaw makes the difference), `palm` (柳叶掌), `open` (fingers straight and a little spread: 立掌 with the wrist bent back, the floor palm of 扫堂腿, open hands in 轻功), `sword` (剑指), `dragon` (龙爪), `tiger` (虎爪), `relaxed` (loose; the default). Still to add if Chan wants them: 勾 hook, 钳子手 / 鹰爪 grip for 小擒拿手, 一指禅 for 无相劫指 (金剪指 is the hand studio's 剑指 mode with the two fingers parted). 合十 is two `palm` hands with the wrists bent back.

Chan shapes the hands key by key in the hand studio (`scripts\hand-studio.bat [key]`), starting with the stance (7 Dec 2026).

| Form | Shape in short | Fits in the game |
|---|---|---|
| 平拳 flat fist | tight fist, thumb over index and middle fingers, flat face | 罗汉拳 冲拳 hits, 硬气功 |
| 立拳 vertical fist | thumb side up | 罗汉拳 finisher, chambered fists |
| 立掌 upright palm | fingers up, wrist bent back | 铁砂掌 strike, 少林柔掌 guard |
| 柳叶掌 willow-leaf palm | four fingers together, thumb tucked | most palm strikes and guards |
| 瓦棱掌 / 钳子手 | hollow palm / pincer grip | 小擒拿手 wrist lock grip |
| 勾 hook hand | fingertips together, wrist hooked down | crane-style tells, balance poses |
| 剑指 sword fingers | index and middle straight | 打穴冲指 |
| 金剪指 scissor fingers | index and middle, may part | 无相劫指 (or 一指禅, a single finger) |
| 龙爪 dragon claw | palm down, fingers curled at the 2nd and 3rd joints, web open | 龙爪手 |
| 虎爪 tiger claw | fingers spread and hooked hard, palm pushed out | 虎形拳 |
| 鹰爪 eagle claw | every joint hooked, palm hollow | a future qinna enemy |
| 合十 joined palms | Buddhist prayer (not a fighting form) | 佛心法, a monk's bow |

**Salutes** for a fight's start or end: 抱拳礼 is the general wushu salute (right fist against the open left palm). Monks also bow with 合十, and a one-palm salute (right palm upright before the chest) is often seen from Shaolin monks; I couldn't find a source that confirms it is *the* Shaolin salute. Chan chooses.

## Stances (步型)

The standard's definitions are in the reference file §5.3. In short, with the checks we already use in `pose-from-reference`:

- **弓步 bow:** front knee half squat, toes slightly in, knee over the foot (not past the toes); back leg pushed straight, toes angled forward.
- **马步 horse:** feet a bit wider than the shoulders, thighs nearly level, toes forward, torso upright, hips tucked (敛臀).
- **仆步 drop:** one leg in a full squat, the other straight along the floor, both feet flat.
- **歇步 rest:** legs crossed in a squat, seat near the back heel.
- **虚步 empty:** weight on the back leg, the front toes just touching.
- **丁步 T-step, 椅子步 chair, 七星步 seven-star:** compact closed stances.
- **坐盘 seated cross:** sitting on the floor, legs crossed (扫堂腿 once ended in it; Chan removed it).
- **鸡形步 rooster:** on one bent leg, the other foot hooked over the standing knee (立如鸡).

Stances in the game now: the 起式 idle (Chan's references), bow stances in 罗汉拳 2 and 4, 打穴冲指 and 硬气功, the side-on horse stance of 铁砂掌, 少林柔掌's bow-to-horse parry, 龙爪手's low bent knees, 扫堂腿's full-squat pivot.

## Footwork (步法)

- **进步 stepping in:** the ball of the foot lands first, with a stamp (踩劲). **退步 stepping back:** ball first too, a treading force.
- **盖步 / 插步:** a cross step in front / behind, for circling sideways.
- **垫步:** the front foot lifts and the back one follows, skimming forward level (a lunge step).
- *Game use:* walk and quick-step keys should land ball-first. A stamp on an attacking step is a good place for a small dust ring and a sound. The fight walk doesn't cross its feet today; 盖步/插步 is the option if Chan wants circling to look more kung fu.

## Strikes and where the force lands (力达)

力达 is where the hit lands on the striker's body. It is the anchor for the impact flash and spark, and the part to light up during a tell. The full list is in the reference file §5.2.

| Strike | Path | 力达 |
|---|---|---|
| 冲拳 straight punch | from the waist, screwing out | fist face |
| 贯拳 hook (罗汉拳 2) | arc from outside in, arm slightly bent | fist face |
| 抄拳 uppercut / 撩拳 | from below, up and forward | fist face |
| 劈拳 / 砸拳 | chop / pound downward | bottom / back of the fist |
| 推掌 push (铁砂掌, 狮吼功) | rolling out, bent-not-bent | palm heel |
| 挑掌 rising palm | wrist cocked upright, rising | the four fingers |
| 插掌 / 穿掌 spear hand | straight wrist / palm up | fingertips |
| 劈掌 / 砍掌 chop | upright palm down / level cut | outer edge of the palm |
| 按掌 press | down, palm down | whole palm |
| 顶肘 / 挑肘 elbow | driving / rising | elbow tip |
| 剑指 thrust (打穴冲指) | straight | fingertips |
| claws (虎爪, 龙爪) | rake or grip | fingertips and palm heel |

## Kicks, sweeps, jumps, falls

- **弹腿 snap kick** (罗汉拳 3, 小擒拿手's throw): bent to straight, instep flat, crisp; force to the toes. The standard says no higher than the waist; Chan's is a high kick, which is a game choice.
- **蹬腿 / 踹腿 / 铲腿:** heel / sole / outer edge of the foot.
- **正踢腿 straight-leg kick:** toward the forehead, upper body upright (立腰). Kicks keep the torso upright unless the move says otherwise.
- **前扫腿 front sweep** (扫堂腿 1): torso upright, standing leg in a full squat as the pivot, sweeping leg straight with the toes turned in and the sole brushing the floor, **at least a full turn**.
- **后扫腿 back sweep** (扫堂腿 2): torso bent forward, **both hands on the floor**, full-squat pivot, one fast turn backward. (Chan's version differs; Chan's wins.)
- **Jumps:** 腾空飞脚 (flying slap kick), 旋风脚 (whirlwind kick: one turn in the air, the opposite hand slapping the sole), 腾空侧踹 (flying side kick), 腾空摆莲 (flying lotus). For 纵云梯's dive kick and future air moves. A slap on the foot is a sound cue.
- **Falls and rolls:**
  - 抢背 dive roll: shoulder, back, waist, seat touch in order, light and round, up fast. For rolls and the roll-away after a knockdown.
  - 鲤鱼打挺 kip-up: legs up, swing down, thrust the belly up, stand. A stylish get-up for the master, a boss or a 窍门.
  - 虎扑 tiger pounce: leap and land hands, chest, belly, knees in order. Also the name of 虎形拳 3.
  - 前倒 forward fall: body straight, legs together, landing on the forearms or palms. **The reference for the forward-down knockdown** still to come in the poise update.
  - 乌龙绞柱: legs scissoring round in the air to rise off the shoulders. A boss get-up flourish.
- **Staff (棍)** for a staff monk: 云 overhead circles, 扫 sweep, 劈 chop, 戳 jab, 点 peck, 撩 rising circle, 架 overhead block, 格 vertical parry, 立舞花 figure-eights. The traditional Shaolin staff is cut to eyebrow height (齐眉棍). Reference file §6.4.

## The small movements that make it read as Shaolin

These follow from the principles above, plus how Sifu's animators worked: they picked techniques from a real Pak Mei master's demonstrations and **keyframed** them, using motion capture only for two-person takedowns. They are craft guidance for Claude to propose, and Chan judges each.

1. **The other hand works too.** As one hand strikes, the other pulls back to the waist (a chambered fist, palm up) or guards the face. They move on the same frames: push and pull together.
2. **Screw the forearm** (滚出滚入) over the last third of a punch or push.
3. **Never lock the elbow** at full reach (曲而不曲).
4. **Plant with the hit** (手与足合). The front foot lands ball-first on the hit frame or the one before; add the stamp sound.
5. **Sink going in, rise coming out** (进低退高).
6. **The eyes lead** (眼似电). The head turns to the target a few frames before the body, and in a finish the gaze locks on the opponent. On a 3D face the eyes always look at the opponent, never into space.
7. **Freeze the finish** (动迅静定, the opera 亮相). After a finisher, a brief, completely still hold with the gaze fixed, then ease out.
8. **Breathe in the stance.** The idle 起式 breathes slowly: the belly and chest move, the shoulders stay down (沉肩坠肘, "sink the shoulders, drop the elbows", is common wushu teaching).
9. **Rooted and upright.** Waist upright (立腰) in stances and kicks, hips tucked (敛臀) in a horse stance, weight sunk; never stiff-legged.
10. **The hand sets during the wind-up.** A claw curls and tenses through the tell (虎形拳's tiger hold), so the form is ready before the strike, not snapped on at impact.
11. **Cloth follows through.** Sleeves, a sash, beads and leg wraps lag and settle after a snap (secondary motion, look only).
12. **Readability first.** "No telegraph" (拳如流星) is for the strike phase. The wind-up an opponent reads stays big, clear and the same every time.

## The game's moves at a glance

Suggestions for Chan to confirm, not decisions. The first pass of hand rows (7 Dec 2026) follows this table, for Chan to refine key by key (`scripts\hand-sheets.bat <move>`).

| Move | Real or story reference | Hand form | 力达 (effect anchor) |
|---|---|---|---|
| 罗汉拳 1-4 | 罗汉拳, a real Shaolin family; 冲拳, 贯拳 (hit 2's hook), 弹腿 (hit 3), finisher | 平拳, 立拳 | fist face; toes on hit 3 |
| 虎形拳 1-3 | tiger style; 虎扑 | 虎爪 | fingertips and palm heel |
| 扫堂腿 1, 2, charged | 前扫腿, 后扫腿 | palm on the floor | the sweeping shin and sole |
| 铁砂掌 | real hard-training palm | 立掌 | palm heel |
| 狮吼功 | 狮子吼, wuxia fame | two pushing palms | palm heels; the roar from the mouth |
| 少林柔掌 | Chan's parry | 柳叶掌 / 立掌 | palm |
| 硬气功 | real hard qigong ("iron shirt") | fists, chest full of breath | the struck forearms |
| 打穴冲指 | 点穴 acupoint striking | 剑指 | fingertips |
| 无相劫指 1-2 | wuxia (one of the novels' 七十二绝技) | 金剪指 or 一指禅 | fingertip |
| 小擒拿手 | real 擒拿 joint locks | 钳子手 / 鹰爪 grip | the grip, then the kick's toes |
| 龙爪手 | wuxia fame; the standard's 龙爪 | 龙爪 | fingertips |
| 瞬身术, 纵云梯 | 轻功 (wuxia) | open hands | none; 轻如叶, 落如鹊 |
| 佛心法 | Buddhist prayer | 合十 | none |
| 易筋经 | real qigong classic (12 postures) | open palms | none |
| hitstun, down, rise | 前倒, 抢背, 鲤鱼打挺 | loose | none |

## Sources

- Zhengzhou standard DB4101/T 73—2023, [PDF on shaolinkungfu.edu.cn](https://www.shaolinkungfu.edu.cn/ueditor/php/upload/file/20231229/1703820828137111.pdf) (transcribed in references/)
- 六合 definitions: [ihchina.cn, 六合门](https://www.ihchina.cn/project_details/23514.html), [Taiping Institute, Xingyi principles](https://taipinginstitute.com/?p=3517)
- 八法 rhyme (拳如流星…): [Kung Fu Today, the Eight Methods in Long Fist](https://www.kungfutoday.com/the-eight-methods-and-five-quicknesses-in-traditional-long-fist/)
- 十二型 as twelve images: [VU Amsterdam wushu notes](https://math.vu.nl/~eliens/research/projects/media/element-wushu.html), [Ottawa Chinese Martial Arts](https://www.oocities.org/ottawakungfu/400Others003.htm)
- Shaolin style, 拳打卧牛之地: [Sohu, Shaolin styles](https://www.sohu.com/a/195037073_684482)
- Salutes: [UNESCO ICM, salutes in Chinese martial arts](https://www.unescoicm.org/en/newsletter/view/171-Variation-in-Salutes-within-Chinese-Martial-Arts)
- Sifu's keyframing and motion capture: [Digital Trends interview](https://digitaltrends.com/gaming/sloclap-sifu-animation-interview), [Unreal Engine, the design of a Pak Mei master](https://www.unrealengine.com/en-US/developer-interviews/old-boy-john-wick-sifu-the-design-of-a-pak-mei-master)
