using System;
using System.Collections.Generic;
using System.Globalization;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// The rules sheet (game/data/rules.csv): base fighter stats and the numbers
    /// behind every clash and parry result. Frames are sim ticks, stamina is points, rates are points per second. Qi is
    /// written in icons and read in tenths of an icon (<see cref="QiKeys"/>).
    /// </summary>
    public sealed class Rules
    {
        /// <summary>Every key the sheet must have, in sheet order.</summary>
        public static readonly string[] Keys =
        {
            "hp_max", "stamina_max", "stamina_regen", "stamina_regen_still", "stamina_regen_delay",
            "exhausted_until", "exhausted_damage_pct", "exhausted_walk_pct", "qi_max", "qi_start", "qi_per_hit",
            "clash_recoil_frames", "clash_recoil_stamina", "clash_lose_stagger", "clash_lose_stamina",
            "clash_perfect_stagger", "clash_perfect_qi", "clash_recoil_push",
            "parry_recovery", "parry_perfect_recovery", "parry_perfect_stagger", "parry_perfect_drain", "parry_perfect_qi",
            "input_buffer", "knockback_frames",
            "walk_speed", "min_distance", "start_distance", "arena_width",
            "dummy_pause", "dummy_chain_frame",
            "quick_step_distance", "quick_step_frames", "quick_step_recovery", "quick_step_stamina", "quick_step_tap_window",
            "quick_step_side_distance", "opponent_ready", "just_dodge_qi",
            "down_min", "down_max", "rise_frames", "roll_frames", "roll_distance",
            "block_stamina_light", "block_stamina_medium", "block_stamina_heavy", "block_heavy_damage_pct",
            "cripple_walk_pct", "grab_strike_gap", "grab_break_recoil", "grab_break_push", "relock_turn_frames", "quick_step_invincible",
            "side_step_lose_frames", "cpu_walk_back_pct", "jump_height", "strike_top", "dash_float_height", "dash_ease_frames", "dash_drift_frames",
            "brain_press_beyond", "down_fall_frames", "down_fall_height", "parry_guard_hold", "jump_cut_gravity_pct", "boss_arena_width",
            "walk_stride", "walk_back_stride", "walk_right_stride", "walk_left_stride", "fight_walk_speed", "jog_stride", "guard_lock_steps", "guard_lock_turn",
            "attack_down_pct", "defense_down_pct", "haste_walk_pct",
            "guard_walk_pct", "guard_parry_frames", "wave_reach", "wave_stagger", "double_jump_pct",
            "dodge_cancel_pct", "down_hits_max",
            "poise_light", "poise_medium", "poise_heavy", "poise_damage_light", "poise_damage_medium", "poise_damage_heavy",
            "poise_refill_frames", "dizzy_frames",
            "wall_min_cut", "wall_stamina_pct", "wall_damage", "kneel_frames",
            "swept_fall_height", "head_lock_turn", "head_lock_behind",
            "run_speed", "run_stride", "run_stamina", "run_stop_frames", "run_stop_slide", "run_turn",
            "rise_natural_frames", "down_land_frames", "down_bounce_height", "ko_collapse_frames", "pushback_min", "hit_return_frames", "roll_slide_frames",
            "stun_max", "stun_regen", "stun_dizzy_frames", "stun_light", "stun_medium", "stun_heavy", "stun_energy",
            "stun_perfect_parry", "stun_perfect_clash", "stun_clash_recoil", "stun_clash_lost",
            "stun_grab_pct", "height_triangle", "height_stagger",
        };

        private readonly Dictionary<string, int> _values;

        internal Rules(Dictionary<string, int> values) => _values = values;

        private int V(string key) => _values[key];

        /// <summary>
        /// The keys the sheet writes in Qi icons (<see cref="QiIcons"/>, such as 0.2); this class gives them in tenths of an icon.
        /// </summary>
        public static readonly HashSet<string> QiKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "qi_max", "qi_start", "qi_per_hit", "clash_perfect_qi", "parry_perfect_qi", "just_dodge_qi",
        };

        public int HpMax => V("hp_max");
        public int StaminaMax => V("stamina_max");
        /// <summary>Stamina regained per second while not acting.</summary>
        public int StaminaRegen => V("stamina_regen");
        /// <summary>Stamina regained per second while standing still.</summary>
        public int StaminaRegenStill => V("stamina_regen_still");
        /// <summary>Frames after the last action before stamina starts to regenerate.</summary>
        public int StaminaRegenDelay => V("stamina_regen_delay");
        /// <summary>An exhausted fighter stays exhausted until stamina refills to this.</summary>
        public int ExhaustedUntil => V("exhausted_until");
        /// <summary>Damage taken while exhausted, as a percentage of normal (125 = +25%).</summary>
        public int ExhaustedDamagePct => V("exhausted_damage_pct");
        /// <summary>Walking speed while exhausted, as a percentage of walk_speed (50 = half speed).</summary>
        public int ExhaustedWalkPct => V("exhausted_walk_pct");
        /// <summary>Max Qi, in tenths of an icon: no fighter's Qi goes past it (Chan: 10 icons), however a run raises it.</summary>
        public int QiMax => V("qi_max");
        public int QiStart => V("qi_start");
        public int QiPerHit => V("qi_per_hit");

        public int ClashRecoilFrames => V("clash_recoil_frames");
        public int ClashRecoilStamina => V("clash_recoil_stamina");
        public int ClashLoseStagger => V("clash_lose_stagger");
        public int ClashLoseStamina => V("clash_lose_stamina");
        public int ClashPerfectStagger => V("clash_perfect_stagger");
        public int ClashPerfectQi => V("clash_perfect_qi");
        /// <summary>Same-weight clash: each fighter is pushed back this many centimetres.</summary>
        public int ClashRecoilPush => V("clash_recoil_push");

        /// <summary>Knockback (and clash push) slides the fighter back over this many frames.</summary>
        public int KnockbackFrames => V("knockback_frames");

        public int ParryRecovery => V("parry_recovery");
        public int ParryPerfectRecovery => V("parry_perfect_recovery");
        public int ParryPerfectStagger => V("parry_perfect_stagger");
        public int ParryPerfectDrain => V("parry_perfect_drain");
        public int ParryPerfectQi => V("parry_perfect_qi");

        /// <summary>
        /// Look only: after a plain 少林柔掌 block the guard holds, hands swapped, this many frames from the block (unless you walk or
        /// act) before easing back into the stance; press the parry again in that time and it keeps the hands as they are (Chan).
        /// </summary>
        public int ParryGuardHold => V("parry_guard_hold");

        /// <summary>
        /// A press that can't be used on the tick it's made (the fighter is busy) is kept and
        /// tried again on each of the next this-many ticks. 0 turns the buffer off.
        /// </summary>
        public int InputBuffer => V("input_buffer");

        /// <summary>Walking speed in centimetres per second. Fighters only walk while idle.</summary>
        public int WalkSpeed => V("walk_speed");

        /// <summary>Fighters can't walk closer together than this, in centimetres.</summary>
        public int MinDistance => V("min_distance");

        /// <summary>How far apart the two fighters start a duel, in centimetres.</summary>
        public int StartDistance => V("start_distance");

        /// <summary>
        /// The fight floor: a square this many centimetres each way, centred on 0, for every fight but a mini boss's or the
        /// boss's (and the practice arena). Fighters can't walk past its edges.
        /// </summary>
        public int ArenaWidth => V("arena_width");

        /// <summary>The bigger floor a mini boss or the boss fights on, in centimetres each way (Chan).</summary>
        public int BossArenaWidth => V("boss_arena_width");

        /// <summary>Playtest dummy: idle frames it waits between strings.</summary>
        public int DummyPause => V("dummy_pause");

        /// <summary>
        /// Playtest dummy: which chain-window frame it presses on to chain the next hit (0 = the first,
        /// a true combo). At or past a technique's chain window it never chains.
        /// </summary>
        public int DummyChainFrame => V("dummy_chain_frame");

        /// <summary>How far a forward or back quick step goes, in centimetres.</summary>
        public int QuickStepDistance => V("quick_step_distance");

        /// <summary>How far a left or right quick step goes, in centimetres.</summary>
        public int QuickStepSideDistance => V("quick_step_side_distance");
        /// <summary>Quick step: its first this many frames are invincible (never more than quick_step_frames: the recovery never is).</summary>
        public int QuickStepInvincible => V("quick_step_invincible");

        /// <summary>Frames a quick step slides over.</summary>
        public int QuickStepFrames => V("quick_step_frames");

        /// <summary>Frames after a quick step's slide before the fighter is free again.</summary>
        public int QuickStepRecovery => V("quick_step_recovery");

        /// <summary>Stamina a quick step costs.</summary>
        public int QuickStepStamina => V("quick_step_stamina");

        /// <summary>Frames the opponent brain waits at the start of a duel before it does anything.</summary>
        public int OpponentReady => V("opponent_ready");

        /// <summary>Qi for a just dodge: a strike passing through a dash's invincible frames (not one started out of hitstun).</summary>
        public int JustDodgeQi => V("just_dodge_qi");

        /// <summary>Knocked down: frames on the floor before you can rise or roll.</summary>
        public int DownMin => V("down_min");

        /// <summary>Knocked down: after this many frames on the floor you rise by yourself (unless exhausted).</summary>
        public int DownMax => V("down_max");

        /// <summary>Frames a quick rise takes (invincible) before you're free.</summary>
        public int RiseFrames => V("rise_frames");

        /// <summary>Frames a roll away takes (invincible) before you're free.</summary>
        public int RollFrames => V("roll_frames");

        /// <summary>How far a roll away goes, in centimetres.</summary>
        public int RollDistance => V("roll_distance");

        /// <summary>
        /// Roll away (Chan, 2026-12-14: it skated along on its feet): of the roll's frames, how many the body travels, slow as it
        /// rocks back, fastest going over, slowing to a stop as the feet plant; it rises on the spot after.
        /// </summary>
        public int RollSlideFrames => V("roll_slide_frames");

        /// <summary>硬气功 guard: stamina a blocked light strike costs the guard.</summary>
        public int BlockStaminaLight => V("block_stamina_light");

        /// <summary>硬气功 guard: stamina a blocked medium strike costs the guard.</summary>
        public int BlockStaminaMedium => V("block_stamina_medium");

        /// <summary>硬气功 guard: stamina a blocked heavy or energy strike costs the guard.</summary>
        public int BlockStaminaHeavy => V("block_stamina_heavy");

        /// <summary>硬气功 guard: damage a heavy or energy strike still deals through it, as a percentage (50 = half).</summary>
        public int BlockHeavyDamagePct => V("block_heavy_damage_pct");

        /// <summary>Stamina a blocked strike of <paramref name="weight"/> costs a 硬气功 guard.</summary>
        public int BlockStamina(Weight weight) =>
            weight == Weight.Light ? BlockStaminaLight : weight == Weight.Medium ? BlockStaminaMedium : BlockStaminaHeavy;

        /// <summary>无相劫指's movement lock: walking speed while crippled, as a percentage of walk_speed.</summary>
        public int CrippleWalkPct => V("cripple_walk_pct");

        /// <summary>龙爪手: the fewest frames between two strikes of a multi-strike grab (taps sooner wait in the input buffer).</summary>
        public int GrabStrikeGap => V("grab_strike_gap");

        /// <summary>Grab break-out: frames both fighters recoil when the held one breaks free with a grab of their own.</summary>
        public int GrabBreakRecoil => V("grab_break_recoil");

        /// <summary>Grab break-out: how far each fighter is pushed apart, in centimetres.</summary>
        public int GrabBreakPush => V("grab_break_push");

        /// <summary>After finding a lost opponent again (a 纵云梯 over their head), frames a half turn back round takes.</summary>
        public int RelockTurnFrames => V("relock_turn_frames");

        /// <summary>A left or right quick step makes an opponent brain lose you for this many frames (0 = never), then it turns back round.</summary>
        public int SideStepLoseFrames => V("side_step_lose_frames");

        /// <summary>An opponent brain walks backwards at this % of walk_speed (100 = as fast as forward), so you can catch it.</summary>
        public int CpuWalkBackPct => V("cpu_walk_back_pct");

        /// <summary>纵云梯: how high the feet rise at the top of the jump, in centimetres.</summary>
        public int JumpHeight => V("jump_height");

        /// <summary>
        /// 纵云梯 (Chan: hold for the full height): let go of the button on the way up and the rest of the rise is slowed this
        /// many percent as hard as the jump's own fall, so it tops out lower and lands sooner. 100 = letting go changes nothing.
        /// </summary>
        public int JumpCutGravityPct => V("jump_cut_gravity_pct");

        /// <summary>Strikes reach up to this height in centimetres: a jumper whose feet are this high or higher can't be hit or grabbed.</summary>
        public int StrikeTop => V("strike_top");

        /// <summary>
        /// 瞬身术 (look only): how far a 轻功 dash lifts the body at the top of its flight, in centimetres above where it stands.
        /// Hits ignore it.
        /// </summary>
        public int DashFloatHeight => V("dash_float_height");

        /// <summary>
        /// Walking in a fight (Chan, 2026-12-14: the legs of Mixamo's fighting walks): one walk cycle (a step of each foot)
        /// forward carries the body this many cm, the clip's own stride; the pose sheet's walk keys are made for it
        /// (mixamo_keys.py block), so the body walking steadily keeps the planted foot put. 0 = a steady walk at walk_speed
        /// with the legs still.
        /// </summary>
        public int WalkStride => V("walk_stride");

        /// <summary>Walking backwards in a fight: one walk cycle's cm (see <see cref="WalkStride"/>).</summary>
        public int WalkBackStride => V("walk_back_stride");

        /// <summary>Walking right in a fight: one walk cycle's cm (see <see cref="WalkStride"/>).</summary>
        public int WalkRightStride => V("walk_right_stride");

        /// <summary>Walking left in a fight: one walk cycle's cm (see <see cref="WalkStride"/>).</summary>
        public int WalkLeftStride => V("walk_left_stride");

        /// <summary>
        /// Walking in a fight: the body's speed in cm per second, every way (the cycle turns faster where its stride is
        /// shorter). The opponents walk back at cpu_walk_back_pct of it.
        /// </summary>
        public int FightWalkSpeed => V("fight_walk_speed");

        /// <summary>
        /// Jogging (look only): with no enemy about, the fighter jogs; how far in cm one jog cycle (a stride of each foot)
        /// carries it. The jog keys are made for it.
        /// </summary>
        public int JogStride => V("jog_stride");

        /// <summary>
        /// The guard hand's lock on the enemy's head (Chan, look only): how many steps (a step and its follow) of walking in the
        /// stance it takes the guard hand to lock on fully. 0 = off.
        /// </summary>
        public int GuardLockSteps => V("guard_lock_steps");

        /// <summary>The guard hand's lock (look only): the most it turns the guard arm at the shoulder, in degrees.</summary>
        public int GuardLockTurn => V("guard_lock_turn");

        /// <summary>Attack down (a skill level's debuff, 狮吼功 and 龙爪手): the debuffed fighter's hits deal this % of their damage.</summary>
        public int AttackDownPct => V("attack_down_pct");

        /// <summary>Defense down (a skill level's debuff, 狮吼功): the debuffed fighter takes this % of a hit's damage.</summary>
        public int DefenseDownPct => V("defense_down_pct");

        /// <summary>Fast walking (佛心法 Lv3 B's buff): walking speed while it lasts, as a % of the usual.</summary>
        public int HasteWalkPct => V("haste_walk_pct");

        /// <summary>硬气功 Lv2 B: walking while the guard is held, as a % of the usual walk.</summary>
        public int GuardWalkPct => V("guard_walk_pct");

        /// <summary>硬气功 Lv3 B: a strike that meets the guard within this many frames of pressing it is a perfect parry.</summary>
        public int GuardParryFrames => V("guard_parry_frames");

        /// <summary>The energy wave (易筋经 Lv2 B, 纵云梯's dive kick): how far it reaches all round, centre to centre, in cm.</summary>
        public int WaveReach => V("wave_reach");

        /// <summary>The energy wave: frames it staggers whoever it catches (no damage; a guard or parry blocks it).</summary>
        public int WaveStagger => V("wave_stagger");

        /// <summary>
        /// Dodge cancel (Chan): how much of a move's recovery must pass, in %, before a quick step or a 轻功 move can cut the rest
        /// short (the player only; never 铁砂掌, 狮吼功, 轻功 or 炼气). 50 = from the middle of the recovery.
        /// </summary>
        public int DodgeCancelPct => V("dodge_cancel_pct");

        /// <summary>纵云梯 Lv3 A: the double jump rises this % of jump_height above where it starts, and goes this % of the jump's distance.</summary>
        public int DoubleJumpPct => V("double_jump_pct");

        /// <summary>
        /// 瞬身术: the last this-many frames of a 轻功 dash's slide slow down evenly to a gentle touchdown, the frames before
        /// them going a little faster so the whole distance still takes the same frames. 0 = one speed all the way (it stops
        /// dead on landing). A 纵云梯 always keeps one speed.
        /// </summary>
        public int DashEaseFrames => V("dash_ease_frames");

        /// <summary>
        /// 瞬身术 (Chan, 2026-12-11: inertia): the slide carries on this many frames into the recovery, on the floor as it
        /// spins, slowing down ever more gently: one slow-down with <see cref="DashEaseFrames"/>, so it touches down still moving
        /// and comes to rest after. The distance in the air stays the dash's; this adds to it. 0 = it stops on touchdown. Never
        /// more than the recovery; a 纵云梯 never drifts.
        /// </summary>
        public int DashDriftFrames => V("dash_drift_frames");

        /// <summary>
        /// Opponent brains: an opponent going in to attack presses its move as soon as you are in its full reach, or up to this
        /// many centimetres beyond it when the string's later hits step far enough forward to catch you there (Chan). 0 = only
        /// from inside the first hit's reach.
        /// </summary>
        public int BrainPressBeyond => V("brain_press_beyond");

        /// <summary>
        /// Knocked down: the fall. A knockdown's knockback slides the fighter over this many frames (instead of
        /// knockback_frames), and the body falls back through the air over them to lie face up (Chan: 小擒拿手's kick sends
        /// them flying). Counted in down_min. 0 = it slides over knockback_frames and lies down at once.
        /// </summary>
        public int DownFallFrames => V("down_fall_frames");

        /// <summary>
        /// Most 下路 hits (or other hits_down moves) a fighter lying knocked down can take in one knockdown (Chan); after that
        /// strikes pass over them again. Each deals damage only: they stay down, and their time down isn't extended.
        /// </summary>
        public int DownHitsMax => V("down_hits_max");

        /// <summary>
        /// Chan's 架势 (poise, hidden): how much a fighter of <paramref name="kind"/> has (poise_light, poise_medium, poise_heavy;
        /// light 0 = every hit makes them flinch). Energy counts as light.
        /// </summary>
        public int PoiseOf(Weight kind) =>
            kind == Weight.Heavy ? PoiseHeavy : kind == Weight.Medium ? PoiseMedium : PoiseLight;

        /// <summary>A light fighter's poise (yours, the novice's): 0 = every hit makes them flinch.</summary>
        public int PoiseLight => V("poise_light");

        /// <summary>A medium enemy's poise (the monk's).</summary>
        public int PoiseMedium => V("poise_medium");

        /// <summary>A heavy enemy's poise (the master's, the mini bosses' and the boss's).</summary>
        public int PoiseHeavy => V("poise_heavy");

        /// <summary>Poise a light hit takes away.</summary>
        public int PoiseDamageLight => V("poise_damage_light");

        /// <summary>Poise a medium hit takes away.</summary>
        public int PoiseDamageMedium => V("poise_damage_medium");

        /// <summary>Poise a heavy hit takes away.</summary>
        public int PoiseDamageHeavy => V("poise_damage_heavy");

        /// <summary>
        /// The poise a hit of <paramref name="weight"/> takes away (poise_damage_light, _medium, _heavy). Pure energy takes none (Chan).
        /// </summary>
        public int PoiseDamage(Weight weight) =>
            weight == Weight.Energy ? 0
            : weight == Weight.Heavy ? PoiseDamageHeavy : weight == Weight.Medium ? PoiseDamageMedium : PoiseDamageLight;

        /// <summary>Broken poise fills back up once its fighter has been free (not reeling, down or getting up) this many frames in a row.</summary>
        public int PoiseRefillFrames => V("poise_refill_frames");

        /// <summary>
        /// Chan's dizzy: how long a dizzy hit (狮吼功) leaves you dizzy, in frames (an enemy has a stun gauge instead and isn't
        /// dizzied by it). You can't act or escape and your stamina doesn't refill; the first hit ends it (into that hit's own reaction).
        /// </summary>
        public int DizzyFrames => V("dizzy_frames");

        /// <summary>
        /// Chan's stun gauge (Dec 2026): an enemy's (a practice opponent's, the dummy's) max stun gauge. Enemies have no stamina; a
        /// run's enemies get theirs from run.csv (enemy_stun, miniboss_stun, boss_stun).
        /// </summary>
        public int StunMax => V("stun_max");

        /// <summary>Stun gauge an enemy gets back per second, only while standing idle or walking (anything else freezes it).</summary>
        public int StunRegen => V("stun_regen");

        /// <summary>
        /// An enemy whose stun gauge reaches 0 is dizzy this many frames (Chan: 5 s): hits react as usual and the time runs on
        /// through them, on the floor too; it can't act or escape, takes exhausted_damage_pct damage, and its gauge refills at the end.
        /// </summary>
        public int StunDizzyFrames => V("stun_dizzy_frames");

        /// <summary>Stun a light hit takes from an enemy's gauge (unless its techniques.csv stun cell says otherwise).</summary>
        public int StunLight => V("stun_light");

        /// <summary>Stun a medium hit takes (Chan: 罗汉拳 4's 40 is the middle every move is measured against).</summary>
        public int StunMedium => V("stun_medium");

        /// <summary>Stun a heavy hit takes.</summary>
        public int StunHeavy => V("stun_heavy");

        /// <summary>Stun a pure energy hit takes (狮吼功: it no longer dizzies an enemy, Chan; it takes a lot of stun instead).</summary>
        public int StunEnergy => V("stun_energy");

        /// <summary>Stun an enemy loses when you parry its strike perfectly (少林柔掌, or 硬气功's guard parry).</summary>
        public int StunPerfectParry => V("stun_perfect_parry");

        /// <summary>Stun an enemy loses when your strike meets its move in a perfect clash.</summary>
        public int StunPerfectClash => V("stun_perfect_clash");

        /// <summary>Stun an enemy loses in a same-weight clash, both bouncing off (instead of clash_recoil_stamina).</summary>
        public int StunClashRecoil => V("stun_clash_recoil");

        /// <summary>Stun an enemy loses when its lighter move loses a clash (instead of clash_lose_stamina).</summary>
        public int StunClashLost => V("stun_clash_lost");

        /// <summary>What a grab's strikes and throw take of the stun their weight would (Chan, 2026-12-25: 0; a 窍门 gives them some).</summary>
        public int StunGrabPct => V("stun_grab_pct");

        /// <summary>Chan's height triangle (<see cref="HeightTriangle"/>): 1 = on.</summary>
        public int HeightTriangleOn => V("height_triangle");

        /// <summary>Frames a 上路 strike staggers a fighter caught in a 中路 one, through poise.</summary>
        public int HeightStagger => V("height_stagger");

        /// <summary>
        /// The stun a landed hit of <paramref name="move"/> takes from an enemy's gauge: its techniques.csv stun cell, or by its
        /// weight (stun_light, stun_medium, stun_heavy, stun_energy); times a skill level's stun_pct (rounded half up).
        /// A grab's takes stun_grab_pct of that, or <paramref name="grabPct"/> (a 窍门).
        /// </summary>
        public int StunOf(Technique move, int? grabPct = null)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            int stun = move.StunOnSheet >= 0 ? move.StunOnSheet
                : move.Weight == Weight.Energy ? StunEnergy
                : move.Weight == Weight.Heavy ? StunHeavy : move.Weight == Weight.Medium ? StunMedium : StunLight;
            if (move.IsGrab) stun = (stun * (grabPct ?? StunGrabPct) + 50) / 100;
            return move.Level.StunPct == 100 ? stun : (stun * move.Level.StunPct + 50) / 100;
        }

        /// <summary>
        /// Chan's walls: the arena's edges are invisible walls. When they cut off at least this many centimetres of the push from
        /// one attack (a landed hit's knockback, a knock-back-down, a throw), the pushed fighter hits the wall
        /// (<see cref="WallStaminaPct"/>, <see cref="WallDamage"/>). 0 = no wall collisions (the edges still stop a push).
        /// </summary>
        public int WallMinCut => V("wall_min_cut");

        /// <summary>A wall collision takes this share of the fighter's max stamina, in percent (Chan: very high stamina damage).</summary>
        public int WallStaminaPct => V("wall_stamina_pct");

        /// <summary>A wall collision deals this much damage (Chan: small). No extra stun: the hit's own hitstun still runs.</summary>
        public int WallDamage => V("wall_damage");

        /// <summary>
        /// A wall collision that exhausts a standing fighter makes them kneel this many frames (<see cref="Fighters.FighterState.Kneel"/>):
        /// they can't act or escape; the first hit ends it, into that hit's own reaction.
        /// </summary>
        public int KneelFrames => V("kneel_frames");

        /// <summary>Knocked down (look only): how high the body flies at the top of its fall, in centimetres. Hits ignore it.</summary>
        public int DownFallHeight => V("down_fall_height");

        /// <summary>
        /// Swept (look only, Chan's sweep): how high the body is taken off its feet at the top of a swept fall, in centimetres (the
        /// legs fly out and it drops onto its back, lower than a knock-back-down's arc). Hits ignore it.
        /// </summary>
        public int SweptFallHeight => V("swept_fall_height");

        /// <summary>
        /// The head's lock on the opponent (Chan, look only; techniques.csv head_lock moves): the most the head turns from where
        /// the pose points it, to look the opponent's way, level, in degrees.
        /// </summary>
        public int HeadLockTurn => V("head_lock_turn");

        /// <summary>
        /// The head's lock (look only): past this many degrees round from where the body faces (the opponent behind it), the head
        /// doesn't look; it eases off over the last 30 degrees before.
        /// </summary>
        public int HeadLockBehind => V("head_lock_behind");

        /// <summary>The most frames from the first tap of a direction to the second that still makes a quick step.</summary>
        public int QuickStepTapWindow => V("quick_step_tap_window");

        /// <summary>
        /// Running (Chan, Dec 2026; <see cref="Fighters.Fighter.CanRun"/>): its speed in cm per second (floor units per tick).
        /// 0 = no running.
        /// </summary>
        public int RunSpeed => V("run_speed");

        /// <summary>Running (look only): one run cycle (a stride of each foot) carries the body this many cm.</summary>
        public int RunStride => V("run_stride");

        /// <summary>Running: stamina it costs per second (no refill while running). Out of stamina, the run stops.</summary>
        public int RunStamina => V("run_stamina");

        /// <summary>Running: frames the stop takes once the stick is let go (braking, then settling back into the stance).</summary>
        public int RunStopFrames => V("run_stop_frames");

        /// <summary>Running: of the stop's frames, how many the body still slides, slowing from the run's speed to nothing.</summary>
        public int RunStopSlide => V("run_stop_slide");

        /// <summary>Running: the most degrees per frame the run turns toward the way the stick is held.</summary>
        public int RunTurn => V("run_turn");

        /// <summary>
        /// Knocked down: frames the natural rise takes (no button pressed, after down_max: rolling to the side, a hand and a
        /// knee, then up). Invincible, like the quick rise (rise_frames, a button).
        /// </summary>
        public int RiseNaturalFrames => V("rise_natural_frames");

        /// <summary>Knocked down (look only): frames the landing takes after the fall: the thud, one small bounce, settling flat.</summary>
        public int DownLandFrames => V("down_land_frames");

        /// <summary>
        /// Knocked out by a blow it blocked (look only; Chan, 2026-12-24): frames it takes to give way where it stands and drop face down.
        /// </summary>
        public int KoCollapseFrames => V("ko_collapse_frames");

        /// <summary>
        /// Hit reactions (look only; Chan, 2026-12-24): frames the body goes on easing back into the stance after the fighter is
        /// free again. It can already act: walking, the arms finish while the legs step; a move starts from wherever they are.
        /// </summary>
        public int HitReturnFrames => V("hit_return_frames");

        /// <summary>Knocked down (look only): how high the body bounces off the floor on landing, in cm.</summary>
        public int DownBounceHeight => V("down_bounce_height");

        /// <summary>
        /// Hit reactions (look only): a landed hit that pushes its target back at least this many cm shows the push-back stumble
        /// (skidding, losing balance, catching it) instead of its plain hit reaction. 0 = never.
        /// </summary>
        public int PushbackMin => V("pushback_min");
    }

    /// <summary>Reads and checks the rules sheet: columns key,value,note. Bad rows are reported, never loaded.</summary>
    public static class RulesCsv
    {
        public sealed class Result
        {
            public Result(Rules? rules, List<string> errors)
            {
                Rules = rules;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public Rules? Rules { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var lines = CsvText.SplitLines(text);
            var known = new HashSet<string>(Rules.Keys, StringComparer.Ordinal);
            var values = new Dictionary<string, int>(StringComparer.Ordinal);
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);

            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add("line 1: file is empty, expected a header row 'key,value,note'");
                return new Result(null, errors);
            }

            var header = CsvText.SplitRow(lines[headerIndex]);
            if (header.Count < 2 || header[0].Trim() != "key" || header[1].Trim() != "value")
            {
                errors.Add($"line {headerIndex + 1}: header must start with 'key,value'");
                return new Result(null, errors);
            }

            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                var key = cells[0].Trim();
                var raw = cells.Count > 1 ? cells[1].Trim() : string.Empty;

                if (!known.Contains(key)) { errors.Add($"line {lineNo}: unknown key '{key}'"); continue; }
                if (values.ContainsKey(key)) { errors.Add($"line {lineNo}: duplicate key '{key}' (first on line {lineOf[key]})"); continue; }
                int v;
                if (Rules.QiKeys.Contains(key))
                {
                    if (!QiIcons.TryParse(raw, out v))
                    {
                        errors.Add($"line {lineNo} ({key}): value must be {QiIcons.Expected}, got '{raw}'");
                        continue;
                    }
                }
                else if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) || v < 0)
                {
                    errors.Add($"line {lineNo} ({key}): value must be a whole number 0 or more, got '{raw}'");
                    continue;
                }

                values[key] = v;
                lineOf[key] = lineNo;
            }

            foreach (var key in Rules.Keys)
            {
                if (!values.ContainsKey(key)) errors.Add($"line {lines.Count}: missing key '{key}'");
            }

            if (errors.Count == 0)
            {
                void Check(bool ok, string key, string message)
                {
                    if (!ok) errors.Add($"line {lineOf[key]} ({key}): {message}");
                }

                Check(values["hp_max"] > 0, "hp_max", "must be at least 1");
                Check(values["stamina_max"] > 0, "stamina_max", "must be at least 1");
                Check(values["exhausted_until"] <= values["stamina_max"], "exhausted_until",
                    $"({values["exhausted_until"]}) cannot be more than 'stamina_max' ({values["stamina_max"]})");
                Check(values["qi_start"] <= values["qi_max"], "qi_start",
                    $"({values["qi_start"]}) cannot be more than 'qi_max' ({values["qi_max"]})");
                Check(values["input_buffer"] <= 30, "input_buffer", "must be 30 frames or fewer (half a second), or presses fire long after the player meant them");
                Check(values["knockback_frames"] >= 1, "knockback_frames", "must be at least 1 frame");
                Check(values["walk_speed"] <= 2000, "walk_speed", "must be 2000 cm per second or less");
                Check(values["min_distance"] > 0, "min_distance", "must be at least 1, or the fighters walk through each other");
                Check(values["start_distance"] >= values["min_distance"], "start_distance",
                    $"({values["start_distance"]}) cannot be less than 'min_distance' ({values["min_distance"]})");
                Check(values["start_distance"] <= values["arena_width"], "start_distance",
                    $"({values["start_distance"]}) cannot be more than 'arena_width' ({values["arena_width"]})");
                Check(values["boss_arena_width"] >= values["arena_width"], "boss_arena_width",
                    $"({values["boss_arena_width"]}) cannot be less than 'arena_width' ({values["arena_width"]})");
                Check(values["arena_width"] <= 10000 && values["boss_arena_width"] <= 10000, "arena_width", "floors must be 10000 cm (100 m) or less");
                Check(values["exhausted_walk_pct"] <= 100, "exhausted_walk_pct", "must be 100 or less (100 = normal speed)");
                Check(values["exhausted_damage_pct"] >= 100, "exhausted_damage_pct", "must be 100 or more (100 = normal damage)");
                Check(values["quick_step_distance"] <= 300, "quick_step_distance", "must be 300 cm or less: it's a step, not a dash");
                Check(values["quick_step_side_distance"] <= 300, "quick_step_side_distance", "must be 300 cm or less: it's a step, not a dash");
                Check(values["opponent_ready"] <= 600, "opponent_ready", "must be 600 frames (10 s) or fewer");
                Check(values["down_max"] >= values["down_min"], "down_max", $"({values["down_max"]}) cannot be less than 'down_min' ({values["down_min"]})");
                Check(values["rise_frames"] >= 1, "rise_frames", "must be at least 1 frame");
                Check(values["roll_frames"] >= 1, "roll_frames", "must be at least 1 frame");
                Check(values["roll_distance"] <= 600, "roll_distance", "must be 600 cm or less");
                Check(values["block_heavy_damage_pct"] <= 100, "block_heavy_damage_pct", "must be 100 or less (100 = the guard doesn't soften heavy hits)");
                Check(values["cripple_walk_pct"] <= 100, "cripple_walk_pct", "must be 100 or less (100 = normal speed)");
                Check(values["relock_turn_frames"] >= 1 && values["relock_turn_frames"] <= 120, "relock_turn_frames", "must be between 1 and 120 frames");
                Check(values["grab_break_recoil"] >= 1, "grab_break_recoil", "must be at least 1 frame");
                Check(values["grab_break_push"] <= 300, "grab_break_push", "must be 300 cm or less");
                Check(values["quick_step_frames"] >= 1, "quick_step_frames", "must be at least 1 frame");
                Check(values["quick_step_invincible"] <= values["quick_step_frames"], "quick_step_invincible",
                    $"({values["quick_step_invincible"]}) cannot be more than 'quick_step_frames' ({values["quick_step_frames"]}): the recovery is never invincible");
                Check(values["side_step_lose_frames"] <= 300, "side_step_lose_frames", "must be 300 frames (5 s) or fewer");
                Check(values["cpu_walk_back_pct"] >= 1 && values["cpu_walk_back_pct"] <= 100, "cpu_walk_back_pct", "must be between 1 and 100 (100 = as fast as walking forward)");
                Check(values["jump_height"] <= 600, "jump_height", "must be 600 cm or less");
                Check(values["jump_cut_gravity_pct"] >= 100 && values["jump_cut_gravity_pct"] <= 1000, "jump_cut_gravity_pct",
                    "must be between 100 (letting go changes nothing) and 1000");
                Check(values["strike_top"] >= 1, "strike_top", "must be at least 1 cm");
                Check(values["dash_float_height"] <= 300, "dash_float_height", "must be 300 cm or less");
                Check(values["walk_stride"] <= 250, "walk_stride", "must be 250 cm or less (0 = a steady walk)");
                Check(values["walk_back_stride"] >= 10 && values["walk_back_stride"] <= 250, "walk_back_stride", "must be between 10 and 250 cm");
                Check(values["walk_right_stride"] >= 10 && values["walk_right_stride"] <= 250, "walk_right_stride", "must be between 10 and 250 cm");
                Check(values["walk_left_stride"] >= 10 && values["walk_left_stride"] <= 250, "walk_left_stride", "must be between 10 and 250 cm");
                Check(values["fight_walk_speed"] >= 10 && values["fight_walk_speed"] <= 600, "fight_walk_speed", "must be between 10 and 600 cm per second");
                Check(values["jog_stride"] >= 20 && values["jog_stride"] <= 300, "jog_stride", "must be between 20 and 300 cm");
                Check(values["guard_lock_steps"] >= 0 && values["guard_lock_steps"] <= 20, "guard_lock_steps", "must be between 0 (off) and 20 steps");
                Check(values["guard_lock_turn"] >= 0 && values["guard_lock_turn"] <= 60, "guard_lock_turn", "must be between 0 and 60 degrees");
                Check(values["attack_down_pct"] >= 1 && values["attack_down_pct"] <= 100, "attack_down_pct", "must be between 1 and 100 (100 = no change)");
                Check(values["defense_down_pct"] >= 100 && values["defense_down_pct"] <= 300, "defense_down_pct", "must be between 100 (no change) and 300");
                Check(values["haste_walk_pct"] >= 100 && values["haste_walk_pct"] <= 400, "haste_walk_pct", "must be between 100 (no change) and 400");
                Check(values["guard_walk_pct"] >= 1 && values["guard_walk_pct"] <= 100, "guard_walk_pct", "must be between 1 and 100 (100 = the usual walk)");
                Check(values["guard_parry_frames"] >= 1 && values["guard_parry_frames"] <= 30, "guard_parry_frames", "must be between 1 and 30 frames");
                Check(values["wave_reach"] >= 1 && values["wave_reach"] <= 500, "wave_reach", "must be between 1 and 500 cm");
                Check(values["wave_stagger"] >= 1 && values["wave_stagger"] <= 300, "wave_stagger", "must be between 1 and 300 frames (5 s)");
                Check(values["double_jump_pct"] >= 1 && values["double_jump_pct"] <= 100, "double_jump_pct", "must be between 1 and 100");
                Check(values["dodge_cancel_pct"] <= 100, "dodge_cancel_pct", "must be between 0 (the whole recovery) and 100 (never)");
                Check(values["dash_ease_frames"] <= 60, "dash_ease_frames", "must be 60 frames (1 s) or fewer");
                Check(values["dash_drift_frames"] <= 60, "dash_drift_frames", "must be 60 frames (1 s) or fewer");
                Check(values["brain_press_beyond"] <= 100, "brain_press_beyond", "must be 100 cm or less");
                Check(values["down_fall_frames"] <= values["down_min"], "down_fall_frames",
                    $"({values["down_fall_frames"]}) cannot be more than 'down_min' ({values["down_min"]}): nobody gets up in mid-air");
                Check(values["down_fall_height"] <= 200, "down_fall_height", "must be 200 cm or less");
                Check(values["swept_fall_height"] <= 200, "swept_fall_height", "must be 200 cm or less");
                Check(values["head_lock_turn"] >= 0 && values["head_lock_turn"] <= 120, "head_lock_turn", "must be between 0 (off) and 120 degrees");
                Check(values["head_lock_behind"] >= 30 && values["head_lock_behind"] <= 180, "head_lock_behind", "must be between 30 and 180 degrees");
                Check(values["down_hits_max"] <= 10, "down_hits_max", "must be 10 or fewer (0 = a fighter lying down can't be hit)");
                foreach (var key in new[] { "poise_light", "poise_medium", "poise_heavy", "poise_damage_light", "poise_damage_medium", "poise_damage_heavy" })
                    Check(values[key] <= 100, key, "must be 100 or less");
                Check(values["poise_light"] <= values["poise_medium"] && values["poise_medium"] <= values["poise_heavy"], "poise_medium",
                    "poise must go up from light to medium to heavy");
                Check(values["poise_refill_frames"] <= 600, "poise_refill_frames", "must be 600 frames (10 s) or fewer");
                Check(values["dizzy_frames"] >= 1 && values["dizzy_frames"] <= 300, "dizzy_frames", "must be between 1 and 300 frames (5 s)");
                Check(values["wall_min_cut"] <= 500, "wall_min_cut", "must be 500 cm or less (0 = no wall collisions)");
                Check(values["wall_stamina_pct"] <= 100, "wall_stamina_pct", "must be between 0 and 100 (% of max stamina)");
                Check(values["wall_damage"] <= 100, "wall_damage", "must be 100 or less");
                Check(values["kneel_frames"] >= 1 && values["kneel_frames"] <= 300, "kneel_frames", "must be between 1 and 300 frames (5 s)");
                Check(values["parry_guard_hold"] <= 300, "parry_guard_hold", "must be 300 frames (5 s) or fewer");
                Check(values["quick_step_tap_window"] >= 1 && values["quick_step_tap_window"] <= 30, "quick_step_tap_window",
                    "must be between 1 and 30 frames (half a second)");
                Check(values["run_speed"] <= 2000, "run_speed", "must be 2000 cm a second or less (0 = no running)");
                Check(values["run_stride"] >= 20 && values["run_stride"] <= 600, "run_stride", "must be between 20 and 600 cm");
                Check(values["run_stamina"] <= 100, "run_stamina", "must be 100 a second or less");
                Check(values["run_stop_frames"] >= 1 && values["run_stop_frames"] <= 120, "run_stop_frames", "must be between 1 and 120 frames (2 s)");
                Check(values["run_stop_slide"] <= values["run_stop_frames"], "run_stop_slide",
                    $"({values["run_stop_slide"]}) cannot be more than 'run_stop_frames' ({values["run_stop_frames"]})");
                Check(values["run_turn"] >= 1 && values["run_turn"] <= 180, "run_turn", "must be between 1 and 180 degrees a frame");
                Check(values["rise_natural_frames"] >= 1 && values["rise_natural_frames"] <= 300, "rise_natural_frames",
                    "must be between 1 and 300 frames (5 s)");
                Check(values["down_land_frames"] <= 60, "down_land_frames", "must be 60 frames (1 s) or fewer");
                Check(values["hit_return_frames"] <= 60, "hit_return_frames", "must be 60 frames (1 s) or fewer");
                Check(values["ko_collapse_frames"] <= 300, "ko_collapse_frames", "must be 300 frames (5 s) or fewer");
                Check(values["roll_slide_frames"] >= 1 && values["roll_slide_frames"] <= values["roll_frames"], "roll_slide_frames",
                    $"must be between 1 and 'roll_frames' ({values["roll_frames"]})");
                Check(values["down_bounce_height"] <= 100, "down_bounce_height", "must be 100 cm or less");
                Check(values["pushback_min"] <= 500, "pushback_min", "must be 500 cm or less (0 = never)");
                Check(values["stun_max"] >= 1 && values["stun_max"] <= 1000, "stun_max", "must be between 1 and 1000");
                Check(values["stun_regen"] <= 1000, "stun_regen", "must be 1000 a second or less (0 = it never comes back)");
                Check(values["stun_dizzy_frames"] >= 1 && values["stun_dizzy_frames"] <= 1200, "stun_dizzy_frames",
                    "must be between 1 and 1200 frames (20 s)");
                foreach (var key in new[] { "stun_light", "stun_medium", "stun_heavy", "stun_energy", "stun_perfect_parry", "stun_perfect_clash",
                             "stun_clash_recoil", "stun_clash_lost", "stun_grab_pct" })
                    Check(values[key] <= 1000, key, "must be 1000 or less");
                Check(values["height_stagger"] <= 1200, "height_stagger", "must be 1200 frames (20 s) or fewer");
            }

            return new Result(errors.Count == 0 ? new Rules(values) : null, errors);
        }
    }
}
