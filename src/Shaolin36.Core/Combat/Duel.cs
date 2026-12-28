using System;
using System.Collections.Generic;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Combat
{
    /// <summary>Which of the two fighters in a duel.</summary>
    public enum Side
    {
        /// <summary>The player (or the first fighter in a test).</summary>
        One = 0,
        /// <summary>The opponent.</summary>
        Two = 1,
    }

    /// <summary>Where a 擒拿 grab is up to in a <see cref="HitEvent"/>.</summary>
    public enum GrabPhase
    {
        /// <summary>Not a grab.</summary>
        None = 0,
        /// <summary>The grab caught the defender: no damage yet, the hold starts.</summary>
        Caught,
        /// <summary>The hold ran out and the throw landed its damage, hitstun and knockback.</summary>
        Thrown,
        /// <summary>龙爪手: the grabber tapped and struck the held fighter (damage; the last strike knocks down and ends the hold).</summary>
        Strike,
        /// <summary>A multi-strike grab's hold ran out with no tap: the held fighter broke free by themselves. No damage.</summary>
        Released,
        /// <summary>
        /// The held fighter broke out with a grab of their own, in time (<see cref="Fighter.HoldCanBeBroken"/>): both recoil
        /// and are pushed apart. On this event the "attacker" is the one who broke out and the technique is their grab.
        /// </summary>
        Broken,
        /// <summary>
        /// Chan's poise: the grab reached a fighter with poise left who wasn't staggered. It catches nothing ("Too heavy!"):
        /// a miss, and the grabber plays out its recovery.
        /// </summary>
        TooHeavy,
    }

    /// <summary>
    /// A strike that reached the other fighter on a tick. Most deal their damage, but a strike
    /// can also be deflected by a 少林柔掌 parry or meet the defender's wind-up in a clash
    /// (<see cref="Landed"/> tells which).
    /// </summary>
    public sealed class HitEvent
    {
        public HitEvent(int tick, Side attacker, Technique technique, int damage, int hitstunFrames, int defenderHpAfter,
            Technique? defenderTechnique = null, int defenderMoveFrame = -1,
            ParryOutcome parry = ParryOutcome.NotParried, ParryEffect? parryEffect = null,
            ClashOutcome clash = ClashOutcome.NoClash, ClashEffect? clashEffect = null, bool defenderExhausted = false,
            int attackerQiGained = 0, int defenderQiGained = 0, bool empowered = false, bool defenderArmored = false,
            int knockbackCm = 0, bool justDodged = false, int sealFrames = 0, GrabPhase grab = GrabPhase.None,
            bool knockedDown = false, bool guarded = false, int crippleFrames = 0, bool earlyDodge = false, Afflictions? afflictions = null,
            bool wave = false, bool downHit = false, bool poiseHeld = false, bool stumbled = false, bool dizzied = false,
            bool wall = false, bool knelt = false, int staminaLost = 0, bool swept = false, bool fellForward = false)
        {
            FellForward = fellForward;
            Swept = swept;
            Wall = wall;
            Knelt = knelt;
            StaminaLost = staminaLost;
            Dizzied = dizzied;
            PoiseHeld = poiseHeld;
            Stumbled = stumbled;
            DownHit = downHit;
            Wave = wave;
            Afflictions = afflictions;
            EarlyDodge = earlyDodge;
            Guarded = guarded;
            CrippleFrames = crippleFrames;
            KnockedDown = knockedDown;
            Grab = grab;
            SealFrames = sealFrames;
            JustDodged = justDodged;
            KnockbackCm = knockbackCm;
            Empowered = empowered;
            DefenderArmored = defenderArmored;
            AttackerQiGained = attackerQiGained;
            DefenderQiGained = defenderQiGained;
            DefenderExhausted = defenderExhausted;
            DefenderTechnique = defenderTechnique;
            DefenderMoveFrame = defenderTechnique == null ? -1 : defenderMoveFrame;
            Tick = tick;
            Attacker = attacker;
            Technique = technique;
            Damage = damage;
            HitstunFrames = hitstunFrames;
            DefenderHpAfter = defenderHpAfter;
            Parry = parry;
            ParryEffect = parryEffect;
            Clash = clash;
            ClashEffect = clashEffect;
        }

        /// <summary>The duel tick the hit landed on (the first tick is 0).</summary>
        public int Tick { get; }
        public Side Attacker { get; }
        public Side Defender => Attacker == Side.One ? Side.Two : Side.One;
        public Technique Technique { get; }
        /// <summary>HP the defender lost. 0 when the strike was parried or lost its clash.</summary>
        public int Damage { get; }

        /// <summary>Frames the defender is frozen from this tick. 0 when the strike didn't land.</summary>
        public int HitstunFrames { get; }
        public int DefenderHpAfter { get; }

        /// <summary>What the defender was doing when the hit landed (null if idle or stunned).</summary>
        public Technique? DefenderTechnique { get; }

        /// <summary>The defender's frame within <see cref="DefenderTechnique"/> when the hit landed; -1 if none.</summary>
        public int DefenderMoveFrame { get; }

        /// <summary>How a 少林柔掌 parry dealt with the strike; <see cref="ParryOutcome.NotParried"/> if it didn't.</summary>
        public ParryOutcome Parry { get; }

        /// <summary>The parry's numbers (stamina and Qi already applied); null if not parried.</summary>
        public ParryEffect? ParryEffect { get; }

        /// <summary>The clash the strike caused against the defender's wind-up; <see cref="ClashOutcome.NoClash"/> if none.</summary>
        public ClashOutcome Clash { get; }

        /// <summary>The clash's numbers (stamina and Qi already applied); null if no clash.</summary>
        public ClashEffect? ClashEffect { get; }

        /// <summary>True when the defender was exhausted as the strike landed, so a landed hit dealt extra damage.</summary>
        public bool DefenderExhausted { get; }

        /// <summary>Qi the attacker gained from this strike (qi_per_hit if it landed, clash_perfect_qi for a perfect clash), after the cap.</summary>
        public int AttackerQiGained { get; }

        /// <summary>Qi the defender gained from this strike (parry_perfect_qi for a perfect parry), after the cap.</summary>
        public int DefenderQiGained { get; }

        /// <summary>True when the strike came from a Qi-empowered move (its damage is already multiplied).</summary>
        public bool Empowered { get; }

        /// <summary>True when the defender's hyper armor took the hit: damage dealt, but no hitstun.</summary>
        public bool DefenderArmored { get; }

        /// <summary>
        /// How far this strike pushes the defender back, in centimetres (the technique's knockback for a landed
        /// hit, clash_recoil_push for a same-weight clash, which pushes both). 0 for hyper armor, parries and lost clashes.
        /// </summary>
        public int KnockbackCm { get; }

        /// <summary>
        /// True when the defender just-dodged the strike: it reached them during a 轻功 dash's invincible frames (a dash
        /// started from a normal state, not out of hitstun). No damage; the defender gained just_dodge_qi.
        /// </summary>
        public bool JustDodged { get; }

        /// <summary>
        /// True for a just dodge earned before the strike came out: a 瞬身术 dash started inside its reach wedge late in its
        /// wind-up (its dodge_window_pct; see <see cref="Data.Technique.InDodgeWindow"/>). <see cref="JustDodged"/> is true too.
        /// </summary>
        public bool EarlyDodge { get; }

        /// <summary>Frames the defender's 外功 is sealed by this 点穴 hit (0 if it seals nothing or didn't land).</summary>
        public int SealFrames { get; }

        /// <summary>
        /// 擒拿: <see cref="GrabPhase.Caught"/> when a grab caught the defender (no damage yet; the hold starts),
        /// <see cref="GrabPhase.Thrown"/> when the throw landed. <see cref="GrabPhase.None"/> for every other strike.
        /// </summary>
        public GrabPhase Grab { get; }

        /// <summary>True when this hit (or throw) knocked the defender down.</summary>
        public bool KnockedDown { get; }

        /// <summary>
        /// True when a 硬气功 guard blocked the strike: no hitstun, knockback or debuff. Light and medium deal nothing; heavy and
        /// energy deal block_heavy_damage_pct (in <see cref="Damage"/>). The guard paid block_stamina_* for it.
        /// </summary>
        public bool Guarded { get; }

        /// <summary>Frames this 无相劫指 hit locked the defender's movement for (0 if it didn't: both hits must land).</summary>
        public int CrippleFrames { get; }

        /// <summary>
        /// True for an energy wave (易筋经 Lv2 B as its buff lands, 纵云梯's dive kick as it lands): no damage; it staggers for
        /// <see cref="HitstunFrames"/> unless <see cref="Guarded"/> (a guard or a parry blocked it) or the defender's armor held.
        /// </summary>
        public bool Wave { get; }

        /// <summary>
        /// True when the strike hit a fighter lying knocked down (a 下路 strike, Chan): damage only, no push; they stay down and
        /// their time down isn't extended.
        /// </summary>
        public bool DownHit { get; }

        /// <summary>The skill levels' debuffs this hit put on the defender (attack or defense down, no grabs, 内功 sealed, petrify); null if none.</summary>
        public Afflictions? Afflictions { get; }

        /// <summary>
        /// Chan's poise: the hit dealt its damage, but the defender had poise left and kept their footing: no hitstun, push or
        /// knockdown, and they weren't interrupted (a stagger they were in keeps running).
        /// </summary>
        public bool PoiseHeld { get; }

        /// <summary>The hit took the last of the defender's poise: they stumble (the hit's own hitstun, no push or knockdown).</summary>
        public bool Stumbled { get; }

        /// <summary>
        /// Chan's dizzy (狮吼功): the hit left the defender <see cref="FighterState.Dizzy"/> for <see cref="HitstunFrames"/> instead of
        /// hitstun (no poise left, not blocking, armored or lying down).
        /// </summary>
        public bool Dizzied { get; }

        /// <summary>
        /// Chan's sweep (扫堂腿's charged kick): the hit took the defender's legs, whatever their poise, and knocked them down face up
        /// (<see cref="KnockedDown"/> is true too). Not through a block or hyper armor, and not on the KO hit.
        /// </summary>
        public bool Swept { get; }

        /// <summary>鹤形拳 Lv4 B's groin jab: the hit doubled the defender over, whatever their poise, and they fell face down (<see cref="KnockedDown"/> too).</summary>
        public bool FellForward { get; }

        /// <summary>
        /// Chan's stun gauge (Dec 2026): true if this event emptied an enemy's stun gauge, so it's dizzy (stun_dizzy_frames): the
        /// defender's, or the attacker's when it was what happened to the attacker (your perfect parry of its strike, a clash it
        /// lost). Set by the duel once the tick's events are in. <see cref="Fighters.Fighter.StunLostThisTick"/> has the amounts.
        /// </summary>
        public bool StunBroke { get; internal set; }

        /// <summary>
        /// Chan's walls: not a strike. The defender, pushed by the attacker's <see cref="Technique"/>, hit the arena's edge (it cut off
        /// wall_min_cut or more of the push). They took <see cref="Damage"/> (wall_damage) and lost <see cref="StaminaLost"/> stamina
        /// (wall_stamina_pct of their max), with no extra stun. Not <see cref="Landed"/>: it isn't a hit of the combo.
        /// </summary>
        public bool Wall { get; }

        /// <summary>
        /// A wall collision (<see cref="Wall"/>) that exhausted the defender on their feet: they kneel
        /// (<see cref="FighterState.Kneel"/>) for <see cref="HitstunFrames"/>.
        /// </summary>
        public bool Knelt { get; }

        /// <summary>The stamina a wall collision took (<see cref="Wall"/>), before 山穷仙境 gives any back.</summary>
        public int StaminaLost { get; }

        /// <summary>
        /// True when the hit landed and made the defender reel (not one their poise or hyper armor held). Only these count in a
        /// combo (the HUD's and the one a brain escapes from, Chan).
        /// </summary>
        public bool Flinched => Landed && !PoiseHeld && !DefenderArmored;

        /// <summary>True when the strike dealt its damage and hitstun (a grab's catch doesn't; its throw does).</summary>
        public bool Landed => Grab != GrabPhase.Caught && Grab != GrabPhase.Released && Grab != GrabPhase.Broken && Grab != GrabPhase.TooHeavy
            && !JustDodged && !Guarded && !Wall
            && Parry == ParryOutcome.NotParried && (ClashEffect == null || ClashEffect.StrikerHitLands);

        public override string ToString() =>
            Grab == GrabPhase.Caught ? $"t{Tick} {Attacker} grabs {Defender} with {Technique.Id}"
            : Grab == GrabPhase.Released ? $"t{Tick} {Defender} slips free of {Attacker}'s {Technique.Id}"
            : Grab == GrabPhase.Broken ? $"t{Tick} {Attacker} breaks out of the grab with {Technique.Id}"
            : Grab == GrabPhase.TooHeavy ? $"t{Tick} {Attacker}'s {Technique.Id} can't catch {Defender}: too heavy (poise left)"
            : Wall ? $"t{Tick} {Defender} hits the wall (pushed by {Attacker}'s {Technique.Id}): {Damage} damage, -{StaminaLost} stamina{(Knelt ? $", kneels {HitstunFrames}f" : "")}, {DefenderHpAfter} HP left"
            : Wave ? $"t{Tick} {Attacker}'s {Technique.Id} sends out a wave: {Defender} {(Guarded ? "blocks it" : HitstunFrames > 0 ? $"is staggered {HitstunFrames}f" : "holds (armor)")}"
            : Guarded ? $"t{Tick} {Defender} guards {Attacker}'s {Technique.Id}: {Damage} damage"
            : JustDodged ? $"t{Tick} {Defender} just-dodged {Attacker}'s {Technique.Id}"
            : Parry != ParryOutcome.NotParried ? $"t{Tick} {Attacker}'s {Technique.Id} is {Parry}"
            : Clash != ClashOutcome.NoClash && !Landed ? $"t{Tick} {Attacker}'s {Technique.Id} clashes: {Clash}"
            : $"t{Tick} {Attacker} hits with {Technique.Id}: {Damage} damage, {HitstunFrames}f {(Dizzied ? "dizzy" : "hitstun")}, {DefenderHpAfter} HP left";
    }

    /// <summary>
    /// Two fighters on a square floor (see <see cref="FloorPoint"/>), advanced together one tick
    /// at a time. Each tick:
    /// <list type="number">
    /// <item>Both fighters advance a frame and act on their slot presses.</item>
    /// <item>Both aim (auto lock-on): a fighter not in a move faces the other; an attack started this tick
    /// from free takes its aim at where the other stands now, and its whole string keeps that aim.</item>
    /// <item>Both move: walking, then knockback (see below), then min_distance and the arena edges.</item>
    /// <item>Each fighter in the active frames of a move that hasn't hit yet checks reach and angle:
    /// if the other fighter stands within the technique's reach across the floor (centre to centre)
    /// and inside its hit_angle around the aim, the hit connects. A move hits at most once, on its
    /// first active frame that finds the target; a target who walks into it later in the active frames
    /// still gets hit, and one who stepped out of the angle during the wind-up is missed.</item>
    /// <item>All hits found this tick land together, so two hits on the same tick trade:
    /// both deal damage and both fighters go into hitstun. Hitstun counts from this tick
    /// (see <see cref="Fighter"/>).</item>
    /// </list>
    /// A technique with reach 0 (such as the 少林柔掌 parry) never hits.
    /// Once a fighter is down the duel is over and ticks do nothing.
    ///
    /// What a connecting strike does depends on what the defender was doing on that tick
    /// (all stun frames count from this tick, like hitstun):
    /// <list type="bullet">
    /// <item><b>Parry</b> (化劲, see <see cref="Combat.Parry"/>): if the defender's parry is in its
    /// window, the strike deals nothing. The defender's parry ends and they recover
    /// (<see cref="FighterState.Recoil"/>) for parry_recovery frames, or parry_perfect_recovery
    /// in the perfect frames. A plain parry (a block) doesn't interrupt the attacker at all: their
    /// move and string carry on, so the defender has to tap again for the next hit. Only a
    /// perfect parry stops the attack: the attacker is staggered for parry_perfect_stagger frames. A parry pressed too early or too late does nothing,
    /// and the strike lands as normal.</item>
    /// <item><b>Clash</b> (拼招, see <see cref="Combat.Clash"/>): if the defender is in the clash window
    /// of a wind-up, the clash table decides. Same weight: both moves stop and both recoil.
    /// Heavier striker: the hit lands with full damage and the defender is staggered for the
    /// longer of the hitstun and clash_lose_stagger. Lighter striker: no damage, the striker's
    /// move stops and they stagger, the defender's move carries on. Perfect clash: no damage, the defender's move stops and
    /// they stagger clash_perfect_stagger frames; the striker doesn't flinch (Chan): its move carries on through its hit and
    /// recovery (a hit_recovery move's recovery is cut short as on a landed hit), so it can chain its string's next hit.</item>
    /// <item>Otherwise the hit lands: damage and hitstun.</item>
    /// </list>
    /// Stamina (see <see cref="Fighter"/> for costs, regen and exhaustion): every move pays its cost
    /// when it starts, so each 少林柔掌 tap costs its stamina whether it blocks, misses or is perfect.
    /// A perfect parry refunds the defender that cost and drains the attacker parry_perfect_drain.
    /// Clashes take each side's clash stamina. A landed hit on an exhausted fighter deals
    /// exhausted_damage_pct of its damage.
    ///
    /// Qi (both fighters start a duel on qi_start, or on what they carried in; never above qi_max):
    /// a strike that deals damage (a normal hit, or a heavier move winning its clash) gives the
    /// attacker qi_per_hit; a perfect parry gives the defender parry_perfect_qi; a perfect clash gives
    /// the striker clash_perfect_qi. Blocks, lost clashes and same-weight recoils give nothing.
    /// What was gained is on the <see cref="HitEvent"/>.
    ///
    /// Empowered moves (see <see cref="Fighter.Empowered"/>): the hit deals empower_damage_pct of its
    /// damage (before the exhausted bonus). A defender with hyper armor (<see cref="Fighter.HasArmor"/>)
    /// takes the damage of a landed hit but no hitstun, so their move carries on. Armor doesn't stop
    /// parries or clashes: a perfect parry still staggers an armored attacker, and the clash table still
    /// applies to an armored wind-up.
    ///
    /// Knockback: a landed hit pushes the defender straight away from the attacker by the technique's
    /// knockback, and a same-weight clash pushes both apart by clash_recoil_push. The push is slid over
    /// knockback_frames ticks, starting the tick after the strike, in whole centimetres (larger steps
    /// first); a new push adds to what is left and restarts the slide. Hyper armor holds its ground
    /// (no knockback), and the arena ends stop a push.
    ///
    /// Walls (Chan): the arena's edges are invisible walls. When they cut off wall_min_cut or more of the push from one attack (a
    /// landed hit's knockback, a knock-back-down, a throw, 龙爪手's last strike, a won clash; not a clash recoil, a grab break-out or
    /// a grab's pull), the pushed fighter hits the wall once: wall_damage damage and wall_stamina_pct of their max stamina, with no
    /// extra stun (the hit's own hitstun runs on). If that exhausts a fighter on their feet who is reeling from the hit, they kneel
    /// (<see cref="FighterState.Kneel"/>) for kneel_frames, or as long as their stun had left if that's longer: they can't act or
    /// escape, and the first hit ends it. One already exhausted doesn't kneel again; one knocked down stays down (exhausted, so
    /// they can't get up until their stamina is back). It's a <see cref="HitEvent"/> with <see cref="HitEvent.Wall"/>, found after
    /// both fighters move and before any strike lands that tick; a wall that KOs ends the tick there.
    ///
    /// Stepping in: a move with an advance (such as each hit of 罗汉拳) steps its fighter forward along
    /// its aim by that many centimetres, slid over its startup frames from the tick it starts (whole centimetres,
    /// larger steps first), so the step is done as the hit comes out. It stops at min_distance like walking,
    /// and a hit that knocks the fighter out of the move stops it.
    ///
    /// Lunge: a move with a lunge (such as 点穴 打穴冲指) surges its fighter forward along its aim from its first active frame,
    /// slid over the active frames, so the hit connects farther out (see <see cref="LungeStep"/>). It stops at min_distance,
    /// and a lunge_stops one (虎形拳 1's pounce) also stops where its hit connects instead of chasing a fighter it knocked back.
    ///
    /// Recovery advance: a move with one carries its fighter on forward over its recovery frames (虎形拳 1 rolls on after
    /// the pounce). Chaining into the next hit, or being knocked out of the move, stops it; so does min_distance.
    ///
    /// Quick step: a fighter asked for one (see <see cref="MoveInput.QuickStep"/>) who is free slides
    /// quick_step_distance forward or back, or quick_step_side_distance left or right, over quick_step_frames, relative to the lock-on (see
    /// <see cref="QuickStepStep"/>), then recovers for quick_step_recovery frames. It costs quick_step_stamina.
    /// No invincible frames: a strike that reaches a stepping fighter lands as normal. Its use is getting out of
    /// reach, closing in, or getting off the line of a strike's hit angle before it comes out. It stops at
    /// min_distance like walking.
    ///
    /// 轻功 dash: a technique with a dash (see <see cref="Technique.DashCm"/>) slides its fighter that far over its
    /// startup and active frames (whole centimetres, larger steps first), the way the stick was held when it started,
    /// relative to the lock-on each tick (so a sideways dash curves round the other fighter), or straight at them
    /// when no direction was held. It stops at min_distance like walking, so a dash in closes to touching range.
    /// For its invincible frames (<see cref="Technique.InvincibleFrames"/>, from frame 0) strikes pass through:
    /// the strike is spent (it can't hit later in its active frames). From a dash started in a normal state that is a
    /// <b>just dodge</b>: a <see cref="HitEvent"/> with <see cref="HitEvent.JustDodged"/>, no damage, and just_dodge_qi Qi for
    /// the dodger. A dash started out of hitstun (a combo escape) still passes through strikes but never earns a just dodge,
    /// so mashing the dash while being hit gives nothing extra. A dashing fighter keeps facing the other fighter.
    /// A strike that reaches it after the invincible frames lands as normal and stops the dash.
    /// <b>Early just dodge</b> (Chan): a dash (not out of hitstun) started while its fighter stands inside a strike's reach
    /// wedge, from the last dodge_window_pct of the strike's wind-up through its hit frames (see
    /// <see cref="Data.Technique.InDodgeWindow"/>), is a just dodge on the tick it starts, judged where both stood as it was
    /// pressed (before anyone moves that tick), before the strike comes out. The strike is spent. A grab never gives a just dodge.
    ///
    /// 点穴 seal: a landed hit of a technique with a seal (see <see cref="Technique.SealFrames"/>) stops the defender starting 外功
    /// techniques for that many frames from the hit (see <see cref="Fighter.Seal"/>). Parried, dodged and clash-lost strikes seal nothing.
    ///
    /// 擒拿 grab (a technique with <see cref="Technique.HoldFrames"/>): it connects like a strike (reach and angle) but can't
    /// catch a fighter already grabbed or on the floor (one in hitstun it can, Chan: a grab chained in a combo). When it catches, a parry doesn't stop it, it can't be clashed and it goes
    /// through hyper armor: a <see cref="HitEvent"/> with <see cref="GrabPhase.Caught"/> and no damage, the defender is
    /// <see cref="FighterState.Grabbed"/> and the grabber holds (its move paused) for hold frames. Any knockback still sliding
    /// on the defender stops. On the tick the hold runs out the throw lands: damage, hitstun and knockback like a normal hit,
    /// qi_per_hit for the grabber, in a <see cref="GrabPhase.Thrown"/> event. A 轻功 dash's invincible frames slip a grab
    /// (the grab is spent, but it's no just dodge: Chan). If a strike and a grab connect on the same tick, the strike wins and the grab is spent; two grabs on the
    /// same tick both come to nothing.
    ///
    /// Knockdown: a landed hit or throw of a technique with <see cref="Technique.Knockdown"/> (the 擒拿 throw) knocks the defender
    /// down instead of putting them in hitstun (hyper armor still holds). A knocked-down fighter can only be hit by a move with
    /// <see cref="Technique.HitsDown"/> (a 下路 strike, 狮吼功), which deals its damage and leaves them down; every other strike passes
    /// over them without being spent. Grabs can't catch them. Getting up (see <see cref="Fighter"/>): a quick rise or a roll away,
    /// both invincible (a strike passing through is spent, but it's no just dodge). The roll slides roll_distance over
    /// roll_frames, the way the stick was held relative to the lock-on (see <see cref="RollStep"/>).
    ///
    /// Dizzy (Chan): a landed hit of a technique with <see cref="Technique.Dizzy"/> (狮吼功) on a fighter with no poise left
    /// leaves them <see cref="FighterState.Dizzy"/> for dizzy_frames instead of hitstun: they can't act or escape and their
    /// stamina doesn't refill. The first hit on them ends it, into that hit's own reaction.
    ///
    /// 炼气 heal: see <see cref="Fighter"/>. A heal has no reach, so it never hits; hitting the healer during its wind-up or
    /// channel knocks it out of the move like any other, and the heal is lost.
    ///
    /// Walking: each tick, a fighter who is idle walks the way their <see cref="MoveInput"/> says,
    /// relative to the other fighter (forward is straight at them, right is round their side), at the
    /// rules sheet's walk_speed scaled by how far the stick is pushed. Speeds in cm per second are
    /// exactly floor units per tick, so the same inputs always give the same positions. An exhausted
    /// fighter walks at exhausted_walk_pct of the speed. A fighter stops at the edges of the square
    /// arena (<see cref="ArenaWidthCm"/> each way, centred on 0) and can't come closer than min_distance to the other
    /// or pass through them: whoever moved gives ground along the line between them (split when both
    /// did), so walking round someone up close slides you round them.
    /// </summary>
    public sealed class Duel
    {
        private readonly Fighter[] _fighters;
        private readonly List<HitEvent> _hits = new List<HitEvent>();
        private readonly int[] _pushLeft = new int[2];
        private readonly int[] _pushTicks = new int[2];
        // Chan's walls: the attack whose push is sliding (null: a clash recoil, a grab's pull or none), how much of it the arena's
        // edge has cut off so far (floor units), whether it has already hit the wall, and a collision found this tick.
        private readonly Technique?[] _pushMove = new Technique?[2];
        private readonly long[] _wallCut = new long[2];
        private readonly bool[] _walled = new bool[2];
        private readonly bool[] _wallNow = new bool[2];
        private readonly int[] _advanceLeft = new int[2];
        private readonly int[] _advanceTicks = new int[2];
        private readonly int[] _circleLeft = new int[2];
        private readonly int[] _circleTicks = new int[2];
        private readonly double[] _circleFrom = new double[2]; // the distance the circle started at (floor units): its turn is measured there
        private readonly int[] _circleInLeft = new int[2];
        private readonly int[] _quickStepLeft = new int[2];
        private readonly int[] _quickStepTicks = new int[2];
        private readonly int[] _dashLeft = new int[2];
        private readonly int[] _dashTicks = new int[2];
        private readonly int[] _lungeLeft = new int[2];
        private readonly int[] _lungeTicks = new int[2];
        private readonly int[] _recoveryAdvanceLeft = new int[2];
        private readonly int[] _recoveryAdvanceTicks = new int[2];
        private readonly int[] _rollLeft = new int[2];
        private readonly int[] _rollTicks = new int[2];
        private readonly FloorPoint[] _jumpWay = new FloorPoint[2];
        private readonly int[] _airBase = new int[2]; // how high (cm) the current air move (double jump, dive kick) started
        private readonly bool[] _airborne = new bool[2];

        /// <param name="oneQi">Qi fighter One starts with; null for the rules sheet's qi_start. A run passes what it carried over.</param>
        /// <param name="twoQi">Qi fighter Two starts with; null for qi_start.</param>
        public Duel(Rules rules, Loadout one, Loadout two, int onePositionCm, int twoPositionCm, int? oneQi = null, int? twoQi = null)
            : this(rules, one, two, onePositionCm, twoPositionCm, FighterStats.FromRules(rules, oneQi), FighterStats.FromRules(rules, twoQi))
        {
        }

        /// <summary>A duel where each fighter brings its own max HP, stamina and Qi and what it has left (a run's fights).</summary>
        public Duel(Rules rules, Loadout one, Loadout two, int onePositionCm, int twoPositionCm, FighterStats oneStats, FighterStats twoStats)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (oneStats == null) throw new ArgumentNullException(nameof(oneStats));
            if (twoStats == null) throw new ArgumentNullException(nameof(twoStats));
            Rules = rules;
            _fighters = new[]
            {
                new Fighter(one, oneStats.MaxHp, onePositionCm, rules.InputBuffer, StaminaOf(rules, oneStats),
                    oneStats.MaxQi, oneStats.Qi, QuickStepRules.FromRules(rules), DownRules.FromRules(rules), oneStats.Hp),
                new Fighter(two, twoStats.MaxHp, twoPositionCm, rules.InputBuffer, StaminaOf(rules, twoStats),
                    twoStats.MaxQi, twoStats.Qi, QuickStepRules.FromRules(rules), DownRules.FromRules(rules), twoStats.Hp),
            };
            // An enemy (Chan, Dec 2026): a stun gauge instead of stamina.
            if (oneStats.HasStunGauge) One.UseStunGauge(StunRules.FromRules(rules, oneStats.MaxStun));
            if (twoStats.HasStunGauge) Two.UseStunGauge(StunRules.FromRules(rules, twoStats.MaxStun));
            One.GrabStrikeGap = Two.GrabStrikeGap = rules.GrabStrikeGap;
            One.DodgeCancelPct = Two.DodgeCancelPct = rules.DodgeCancelPct;
            _arenaWidth = rules.ArenaWidth;
            One.Facing = Two.Position - One.Position;
            Two.Facing = One.Position - Two.Position;
            if (One.Facing.IsZero) Two.Facing = new FloorPoint(-1, 0);
        }

        public Rules Rules { get; }

        /// <summary>The stamina numbers for a fighter with <paramref name="stats"/>: the rules' at its max, or none for an enemy with a stun gauge.</summary>
        private static StaminaRules? StaminaOf(Rules rules, FighterStats stats) =>
            stats.HasStunGauge ? null : StaminaRules.FromRules(rules).WithMax(stats.MaxStamina);

        private int _arenaWidth;

        /// <summary>
        /// How wide the square floor is each way, in cm, centred on 0: rules arena_width, or boss_arena_width for a mini boss or the
        /// boss (the run sets it, Chan). Set it before the fight starts: fighters already outside a smaller floor are only stopped
        /// at its edge when they next move.
        /// </summary>
        public int ArenaWidthCm
        {
            get => _arenaWidth;
            set
            {
                if (value < Rules.MinDistance) throw new ArgumentOutOfRangeException(nameof(value), value, "a floor narrower than min_distance");
                _arenaWidth = value;
            }
        }

        /// <summary>
        /// Roaming a cleared chamber (no fight): fighter Two isn't really there (the game hides it). Nothing can hit anybody, Two
        /// never moves, nobody bumps into anybody, and One isn't locked on: "forward" is the way One faces, which the game sets each
        /// tick from the free camera and the stick, so One walks, steps, dashes and jumps the way it faces.
        /// </summary>
        public bool Roaming
        {
            get => _roaming;
            set
            {
                _roaming = value;
                // Nobody to fight: both stand and move at ease (look only).
                One.AtEase = value;
                Two.AtEase = value;
            }
        }

        private bool _roaming;

        /// <summary>
        /// The single-player edge (Chan: the game is never PvP, so the player is favoured). Fighter One is you: you can raise 少林柔掌 or
        /// 硬气功 and 纵云梯 out of hitstun, and once a 外功 or 点穴 hit of a string connects the next hits turn to face your opponent.
        /// Fighter Two is the opponent brain: it walks back at cpu_walk_back_pct and loses you when you quick-step left or right
        /// (<see cref="Fighter.CanLoseLock"/>, set by the game, also needed). Only a boss (<paramref name="twoIsBoss"/>) may raise its
        /// 防身 out of hitstun. Both may quick-step out of hitstun: the opponent's brain does as a mini boss or the boss
        /// (<see cref="Brains.Brain.StepEscapePct"/>), and any opponent once a combo runs too long (<see cref="Brains.Brain.EscapeHits"/>).
        /// Only you act at once out of a perfect parry or clash (<see cref="Fighter.CancelsPerfect"/>), dodge-cancel (<see cref="Fighter.DodgeCancels"/>) and link two moves into the finisher they share (<see cref="Fighter.MixesMoves"/>). The opponent's charge shows from its first frame
        /// (<see cref="Fighter.ShowsChargeEarly"/>, Chan's tell). Out of breath you still walk at full speed; the opponent slows to exhausted_walk_pct.
        /// </summary>
        public void FavourOne(bool twoIsBoss)
        {
            One.DefendsInHitstun = true;
            One.JumpsInHitstun = true;
            One.StepsInHitstun = true;
            One.DodgeCancels = true;
            One.CancelsPerfect = true;
            One.MixesMoves = true;
            One.FacesOnConnect = true;
            One.WalkBackPct = 100;
            One.WalksFullSpeedExhausted = true;
            Two.DefendsInHitstun = twoIsBoss;
            Two.JumpsInHitstun = false;
            Two.StepsInHitstun = true;
            Two.DodgeCancels = false;
            Two.CancelsPerfect = false;
            Two.MixesMoves = false;
            Two.FacesOnConnect = false;
            Two.WalkBackPct = Rules.CpuWalkBackPct;
            Two.WalksFullSpeedExhausted = false;
            // Chan: an opponent's charge (扫堂腿) shows from its first frame, so you can read which version is coming.
            One.ShowsChargeEarly = false;
            Two.ShowsChargeEarly = true;
        }

        /// <summary>
        /// How high <paramref name="f"/>'s feet are off the floor in cm: a 纵云梯 leap held to the top rises to jump_height and comes
        /// down again over its time in the air (startup + active frames); let go sooner, it tops out lower and lands sooner
        /// (<see cref="JumpHeightCm"/>). 0 on the floor.
        /// </summary>
        public int HeightCm(Fighter f)
        {
            if (f == null) throw new ArgumentNullException(nameof(f));
            if (!f.IsAirborne) return 0;
            var t = f.Technique!;
            int p = f.MoveFrame + 1;
            int start = _airBase[f == One ? 0 : 1];
            // A dive kick drops straight down from where it started, evenly over its startup frames.
            if (!t.IsJump)
            {
                int s = t.StartupFrames;
                return p >= s ? 0 : start * (s - p) / s;
            }
            int total = t.DashFrames;
            if (total <= 0 || p >= total) return 0;
            // A double jump: a second, smaller arc from where it started, under the jump's own pull (its frames in the air).
            if (t.Air) return DoubleJumpHeightCm(Rules.JumpHeight, Rules.DoubleJumpPct, f.AirParent?.DashFrames ?? total, start, p);
            return JumpHeightCm(Rules.JumpHeight, Rules.JumpCutGravityPct, total, p, f.JumpRiseFrames);
        }

        /// <summary>
        /// A double jump's height in cm on its frame <paramref name="p"/> (1 = the tap), started <paramref name="startCm"/> up: it
        /// rises <paramref name="pct"/>% of <paramref name="top"/> above that, under the pull of a full jump of <paramref name="top"/>
        /// over <paramref name="frames"/>, then falls to the floor (0 once down: the Duel lands it then).
        /// </summary>
        public static int DoubleJumpHeightCm(int top, int pct, int frames, int startCm, int p)
        {
            if (frames <= 0 || p <= 0) return Math.Max(0, startCm);
            double g = 8.0 * top / ((double)frames * frames);
            double rise = top * pct / 100.0;
            double speed = Math.Sqrt(2 * g * rise);
            double h = startCm + speed * p - g * p * p / 2;
            return h <= 0 ? 0 : (int)h;
        }

        /// <summary>
        /// A 纵云梯's height in cm on its frame <paramref name="p"/> (1 = take-off) of the <paramref name="frames"/> a full jump is in
        /// the air, rising to <paramref name="top"/> halfway. With the button let go after <paramref name="rise"/> frames on the way
        /// up (-1 = held), the rest of the rise slows <paramref name="cutGravityPct"/> percent as hard as the fall, so it tops out
        /// lower and comes down sooner: 0 once it is back on the floor. A tap (1 frame) at the rules' 240 and 300 is a hop about
        /// 100 cm high, down after 15 frames.
        /// </summary>
        public static int JumpHeightCm(int top, int cutGravityPct, int frames, int p, int rise)
        {
            if (top <= 0 || frames <= 0 || p <= 0 || p >= frames) return 0;
            if (rise < 0 || p <= rise || 2 * rise >= frames || cutGravityPct <= 100)
                return (int)(4L * top * p * (frames - p) / ((long)frames * frames));
            double ff = (double)frames * frames;
            double g = 8.0 * top / ff;                          // the pull down, cm per frame per frame
            double height = 4.0 * top * rise * (frames - rise) / ff;
            double speed = 4.0 * top * (frames - 2 * rise) / ff; // still going up when let go
            double cut = g * cutGravityPct / 100.0;
            double up = speed / cut;                            // frames it still rises
            double t = p - rise;
            double h = t <= up
                ? height + speed * t - cut * t * t / 2
                : height + speed * up / 2 - g * (t - up) * (t - up) / 2;
            return h <= 0 ? 0 : (int)h;
        }

        /// <summary>
        /// 瞬身术 (look only): how far <paramref name="f"/>'s 轻功 dash lifts the body above where it stands, in cm. It floats up
        /// off the push, stays near dash_float_height through the flight (a parabola flattened at the top) and is down again on
        /// its last active frame. 0 on the floor and in a jump. Hits ignore it.
        /// </summary>
        public int DashLiftCm(Fighter f)
        {
            if (f == null) throw new ArgumentNullException(nameof(f));
            if (!f.IsInDashFlight) return 0;
            // over the flight (the active frames: 瞬身术's leap, Chan 2026-12-10), 0 at take-off and touchdown
            int total = f.Technique!.ActiveFrames;
            int p = f.MoveFrame - f.Technique.StartupFrames + 1;
            if (total <= 0 || p >= total) return 0;
            long q = 4000L * p * (total - p) / ((long)total * total); // 0 to 1000 and back
            return (int)(Rules.DashFloatHeight * (2000 - q) * q / 1_000_000);
        }

        /// <summary>
        /// A jumping strike (look only; techniques.csv hop, 鹤形拳's kick): how high <paramref name="f"/>'s leap lifts the body off
        /// the floor this tick, in cm. It leaves the floor on the move's hop_from frame, peaks halfway and is down on its first
        /// recovery frame, in an arc. 0 otherwise. Hits ignore it.
        /// </summary>
        public int HopLiftCm(Fighter f)
        {
            if (f == null) throw new ArgumentNullException(nameof(f));
            return f.HopLiftCm;
        }

        /// <summary>
        /// Knocked down (look only): how high <paramref name="f"/> flies in the fall's arc this tick, in centimetres (0 at the
        /// knockdown and on landing, down_fall_height at the top). Hits ignore it: nothing can hit a fighter who's down.
        /// </summary>
        public int FallLiftCm(Fighter f)
        {
            if (f == null) throw new ArgumentNullException(nameof(f));
            var down = f.DownRules;
            if (down == null) return 0;
            // Knocked down, or knocked out (Chan, Dec 2026: the KO falls and lands like a knockdown, counted by KoFrame).
            int p = f.IsDown && f.KoFrame >= 0 ? f.KoFrame : f.State == FighterState.KnockedDown ? f.DownFrame : -1;
            if (p < 0 || f.IsDown && f.Collapses) return 0; // (it gives way where it stands: no flight, no bounce)
            int total = down.FallFrames;
            if (p < total)
            {
                int height = (f.Swept || f.FaceDown) && !f.IsDown ? Rules.SweptFallHeight : Rules.DownFallHeight;
                return (int)(4L * height * p * (total - p) / ((long)total * total));
            }
            // The landing (down_land_frames): a small bounce off the floor (down_bounce_height) in its first half.
            int t = p - total, hop = Math.Max(1, down.LandFrames / 2);
            if (down.LandFrames == 0 || t >= hop || Rules.DownBounceHeight == 0) return 0;
            return (int)(4L * Rules.DownBounceHeight * t * (hop - t) / ((long)hop * hop));
        }

        /// <summary>
        /// One frame after the duel is over (the game calls it each frame it shows the end; look only): a fighter knocked out
        /// counts on through its fall and landing (<see cref="Fighter.KoFrame"/>), and the knockout's push carries them on
        /// back along the floor. The winner (Chan, 2026-12-14) isn't stopped mid-move: what it was doing plays out, its hit,
        /// its recovery, a step or a jump's landing, moving as the move says, then it stands in its stance. Nothing hits.
        /// </summary>
        public void TickOver()
        {
            if (!IsOver) return;
            foreach (var side in new[] { Side.One, Side.Two })
            {
                var f = this[side];
                if (!f.IsDown)
                {
                    PlayOut(side);
                    continue;
                }
                f.TickKnockedOut();
                var push = PushStep(side);
                _wallNow[(int)side] = false;
                if (!push.IsZero) f.Position = ClampToArena(f.Position + push);
            }
        }

        /// <summary>The winner's frame after the end (<see cref="TickOver"/>): its move on, and the steps it takes.</summary>
        private void PlayOut(Side side)
        {
            var f = this[side];
            if (Roaming) return;
            int high = HeightCm(f);
            f.TickPlayOut();
            if (f.AirMoveStartedThisTick) _airBase[(int)side] = high;
            TouchDownEarly(f);
            f.StopStepping();
            Run(side, MoveInput.None); // running, it brakes
            var step = RunStep(f) + AdvanceStep(side) + CircleStep(side) + LungeStep(side) + RecoveryAdvanceStep(side) + DashStep(side)
                + QuickStepStep(side) + PushStep(side);
            _wallNow[(int)side] = false;
            if (!step.IsZero) f.Position = ClampToArena(f.Position + step);
            LandJump(side);
        }

        /// <summary>True while <paramref name="f"/> is high enough in a 纵云梯 leap (feet at strike_top or above) that no strike or grab reaches.</summary>
        public bool IsAboveStrikes(Fighter f) => f.IsAirborne && HeightCm(f) >= Rules.StrikeTop;

        /// <summary>A duel with the fighters start_distance apart, centred on 0, One on the left.</summary>
        /// <param name="oneQi">Qi fighter One starts with; null for qi_start.</param>
        /// <param name="twoQi">Qi fighter Two starts with; null for qi_start.</param>
        public static Duel Start(Rules rules, Loadout one, Loadout two, int? oneQi = null, int? twoQi = null)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            int left = -(rules.StartDistance / 2);
            return new Duel(rules, one, two, left, left + rules.StartDistance, oneQi, twoQi);
        }

        /// <summary>A duel with the fighters start_distance apart, each with its own <see cref="FighterStats"/>.</summary>
        public static Duel Start(Rules rules, Loadout one, Loadout two, FighterStats oneStats, FighterStats twoStats)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            int left = -(rules.StartDistance / 2);
            return new Duel(rules, one, two, left, left + rules.StartDistance, oneStats, twoStats);
        }

        /// <summary>Ticks run so far. The next tick is numbered this.</summary>
        public int Tick { get; private set; }

        public Fighter One => _fighters[0];
        public Fighter Two => _fighters[1];
        public Fighter this[Side side] => _fighters[(int)side];

        /// <summary>Distance between the two fighters across the floor, in whole centimetres (rounded).</summary>
        public int DistanceCm => FloorPoint.DistanceCm(One.Position, Two.Position);

        public bool IsOver => One.IsDown || Two.IsDown;

        /// <summary>Every hit that has landed, in order.</summary>
        public IReadOnlyList<HitEvent> Hits => _hits;

        /// <summary>Run one tick and return the hits that landed on it (empty, one, or two for a trade).</summary>
        public IReadOnlyList<HitEvent> Step(SlotInput one, SlotInput two) => Step(one, two, MoveInput.None, MoveInput.None);

        /// <summary>
        /// Run one tick with movement: <paramref name="moveOne"/> and <paramref name="moveTwo"/> say which way
        /// each fighter walks, relative to the lock-on. Returns the hits that landed on this tick.
        /// </summary>
        public IReadOnlyList<HitEvent> Step(SlotInput one, SlotInput two, MoveInput moveOne, MoveInput moveTwo)
        {
            if (IsOver) return Array.Empty<HitEvent>();

            // How high each is before it acts: a double jump or a dive kick started this tick starts from there.
            int oneHigh = HeightCm(One), twoHigh = HeightCm(Two);
            One.Tick(one, moveOne.IsWalking, moveOne.QuickStep, moveOne);
            Two.Tick(two, moveTwo.IsWalking, moveTwo.QuickStep, moveTwo);
            if (One.AirMoveStartedThisTick) _airBase[0] = oneHigh;
            if (Two.AirMoveStartedThisTick) _airBase[1] = twoHigh;
            // 纵云梯 let go early: back on the floor sooner, it lands.
            TouchDownEarly(One);
            TouchDownEarly(Two);
            // Held by a grab and pressed a grab of your own, in time: break out (before anything else this tick).
            var broken = new List<HitEvent>(1);
            BreakOut(Side.One, broken);
            BreakOut(Side.Two, broken);
            // 小擒拿手: the lock is set, so the grabber starts dragging them down and back (hold_drag).
            Drag(Side.One);
            Drag(Side.Two);
            // A left or right quick step: a fighter who can lose you loses you for a moment (side_step_lose_frames).
            SideStepLoseLock(One, Two);
            SideStepLoseLock(Two, One);
            // A move with lose_lock (罗汉拳's side attack, Chan): the other fighter loses you as it starts.
            MoveLoseLock(One, Two);
            MoveLoseLock(Two, One);
            One.CountLost();
            Two.CountLost();
            // Running (Chan): a quick step held on runs; steered by the stick; let go, it brakes and turns back to the opponent.
            Run(Side.One, moveOne);
            Run(Side.Two, moveTwo);
            if (!Roaming)
            {
                Aim(One, Two, moveOne);
                Aim(Two, One, moveTwo);
            }
            // 瞬身术 pressed inside a strike's floor wedge in its dodge window: a just dodge now, before anyone moves this tick.
            EarlyDodge(Side.One, broken);
            EarlyDodge(Side.Two, broken);
            var stepOne = WalkStep(One, Two, moveOne) + RunStep(One) + AdvanceStep(Side.One) + CircleStep(Side.One) + LungeStep(Side.One) + RecoveryAdvanceStep(Side.One) + DashStep(Side.One) + RollStep(Side.One) + QuickStepStep(Side.One) + PushStep(Side.One);
            var stepTwo = WalkStep(Two, One, moveTwo) + RunStep(Two) + AdvanceStep(Side.Two) + CircleStep(Side.Two) + LungeStep(Side.Two) + RecoveryAdvanceStep(Side.Two) + DashStep(Side.Two) + RollStep(Side.Two) + QuickStepStep(Side.Two) + PushStep(Side.Two);
            Move(stepOne, stepTwo);
            LandJump(Side.One);
            LandJump(Side.Two);
            // Chan's walls: a push the arena's edge cut short slams its fighter into the wall, before any strike lands.
            if (_wallNow[0]) broken.Add(WallHit(Side.One));
            if (_wallNow[1]) broken.Add(WallHit(Side.Two));
            if (IsOver)
            {
                MarkStun(broken);
                _hits.AddRange(broken);
                Tick++;
                return broken;
            }

            // Find both hits before applying either, so a same-tick trade doesn't depend on order.
            // Strikes pass through a fighter in invincible frames (a 轻功 dash's start), and are spent.
            bool oneReaches = Reaches(One, Two), twoReaches = Reaches(Two, One);
            // Chan's height triangle: a 下路 strike slips a 上路 one, like invincible frames (no just dodge).
            bool oneHeld = HeightHolds(Two, One), twoHeld = HeightHolds(One, Two);
            bool oneExposes = HeightExposes(One, Two), twoExposes = HeightExposes(Two, One);
            bool oneDodged = oneReaches && (Two.IsInvincible || oneHeld && Two.Technique!.Height == HitHeight.Low);
            bool twoDodged = twoReaches && (One.IsInvincible || twoHeld && One.Technique!.Height == HitHeight.Low);
            bool oneHits = oneReaches && !oneDodged, twoHits = twoReaches && !twoDodged;
            Technique? oneMove = One.Technique, twoMove = Two.Technique;
            // A strike beats a grab on the same tick, and two grabs cancel out: the grab is spent and catches nothing.
            bool oneGrabBroken = oneHits && oneMove!.IsGrab && twoHits;
            bool twoGrabBroken = twoHits && twoMove!.IsGrab && oneHits;
            if (oneGrabBroken) { One.MarkHitLanded(); oneHits = false; }
            if (twoGrabBroken) { Two.MarkHitLanded(); twoHits = false; }
            // Two pure energy strikes going off into each other on the same tick meet once: one cancel for both.
            if (oneHits && twoHits && oneMove!.IsEnergy && twoMove!.IsEnergy) { Two.MarkHitLanded(); twoHits = false; }
            var dodges = broken;
            dodges.Capacity = Math.Max(dodges.Capacity, 2);
            if (oneDodged) { One.MarkHitLanded(); JustDodge(Side.One, oneMove!, One.Empowered, Two, dodges); }
            if (twoDodged) { Two.MarkHitLanded(); JustDodge(Side.Two, twoMove!, Two.Empowered, One, dodges); }
            bool oneEmpowered = One.Empowered, twoEmpowered = Two.Empowered;
            bool oneArmored = One.HasArmor || One.ShrugsOff(twoMove), twoArmored = Two.HasArmor || Two.ShrugsOff(oneMove);
            if (oneHits) One.MarkHitLanded();
            if (twoHits) Two.MarkHitLanded();
            // A lunge_stops lunge ends where its hit connects (a dodged hit carries on through).
            if (oneHits && oneMove!.LungeStops) _lungeLeft[(int)Side.One] = 0;
            if (twoHits && twoMove!.LungeStops) _lungeLeft[(int)Side.Two] = 0;

            // Note what each defender was doing before either hit changes it.
            int oneFrame = One.MoveFrame, twoFrame = Two.MoveFrame;
            var landed = dodges;
            HitEvent? oneLand = oneHits ? Land(Side.One, oneMove!, oneEmpowered, Two, twoMove, twoFrame, twoArmored, oneHeld, oneExposes) : null;
            HitEvent? twoLand = twoHits ? Land(Side.Two, twoMove!, twoEmpowered, One, oneMove, oneFrame, oneArmored, twoHeld, twoExposes) : null;
            if (oneLand != null) landed.Add(oneLand);
            if (twoLand != null) landed.Add(twoLand);
            // A hit that lands cuts a hit_recovery move short (点穴 打穴冲指: long recovery only on a miss). After both
            // lands, so a fighter hit on the same tick (out of their move) is left alone.
            // A perfect clash counts too: the striker's move carries on as if it had landed.
            if (oneLand != null && (oneLand.Landed || oneLand.Clash == ClashOutcome.PerfectClash)) One.CutRecoveryOnHit(oneMove!);
            if (twoLand != null && (twoLand.Landed || twoLand.Clash == ClashOutcome.PerfectClash)) Two.CutRecoveryOnHit(twoMove!);

            // A hold that ran out this tick throws (a multi-strike grab lets go instead).
            if (One.ThrewThisTick) landed.Add(Throw(Side.One));
            if (Two.ThrewThisTick) landed.Add(Throw(Side.Two));
            // 龙爪手: a tap while holding strikes.
            if (One.GrabStrikeThisTick && One.State.IsInMove() && Two.State == FighterState.Grabbed) landed.Add(GrabStrike(Side.One));
            if (Two.GrabStrikeThisTick && Two.State.IsInMove() && One.State == FighterState.Grabbed && !IsOver) landed.Add(GrabStrike(Side.Two));

            // Energy waves: a dive kick landing (on its first active frame), a 易筋经 buff with 易筋经 Lv2 B taking hold.
            if (!IsOver) Waves(Side.One, landed);
            if (!IsOver) Waves(Side.Two, landed);

            // Hit, grabbed or knocked down: a fighter who lost you finds you again (and turns back). Lost to a move's lose_lock
            // (罗汉拳's side attack, a 瞬身术 perfect dodge; Chan 2026-12-17), being hit doesn't: it stays lost for the whole time.
            foreach (var e in landed)
                if (e.Grab == GrabPhase.Caught || e.KnockedDown || e.Landed && !this[e.Defender].LostThroughHits) this[e.Defender].Relock();

            MarkStun(landed);
            _hits.AddRange(landed);
            Tick++;
            return landed;
        }

        /// <summary>
        /// Chan's stun gauge: a fighter whose gauge broke this tick marks the event that did it: the first one it was hit in, or
        /// else the first of its own (its strike perfectly parried, a clash it lost).
        /// </summary>
        private void MarkStun(List<HitEvent> events)
        {
            foreach (var side in new[] { Side.One, Side.Two })
            {
                if (!this[side].StunBrokeThisTick) continue;
                HitEvent? by = null;
                foreach (var e in events)
                    if (e.Defender == side) { by = e; break; }
                if (by == null)
                    foreach (var e in events)
                        if (e.Attacker == side) { by = e; break; }
                if (by != null) by.StunBroke = true;
            }
        }

        /// <summary>
        /// True if <paramref name="attacker"/>'s move connects with <paramref name="target"/> this tick (see <see cref="Connects"/>);
        /// a grab also needs a target it can catch: not already grabbed and not on the floor.
        /// </summary>
        private bool Reaches(Fighter attacker, Fighter target) =>
            !Roaming
            && Connects(attacker, target.Position)
            && !IsAboveStrikes(target)
            && (target.State != FighterState.KnockedDown || CanHitDown(attacker.Technique!, target))
            && (!attacker.Technique!.IsGrab || CanBeGrabbed(target));

        /// <summary>
        /// True if <paramref name="move"/> can strike <paramref name="target"/> lying knocked down (Chan): a 下路 strike (or a
        /// hits_down move) once they've landed from the fall, and fewer than the rules' down_hits_max times this knockdown.
        /// </summary>
        public bool CanHitDown(Technique move, Fighter target) =>
            move.HitsDown && target.State == FighterState.KnockedDown
            && (target.DownRules == null || !target.DownRules.IsFalling(target))
            && target.DownHitsTaken < Rules.DownHitsMax;

        /// <summary>
        /// True if a 擒拿 grab can catch <paramref name="f"/>: anyone not already held and not on the floor. In hitstun too (Chan):
        /// a grab chained in a combo (罗汉拳 1, 2, 3, then 小擒拿手 4) catches the fighter still reeling from the hits.
        /// </summary>
        public static bool CanBeGrabbed(Fighter f) =>
            f.State != FighterState.Grabbed && !f.State.IsGroundState();

        /// <summary>
        /// Chan's height triangle: <paramref name="defender"/>, in a strike's wind-up or hit frames, is safe from the strike
        /// <paramref name="striker"/> is throwing, whose height its own beats. A perfect clash on it goes first; an enemy's lucky one
        /// on you doesn't (the triangle is there so you can go for yours boldly).
        /// </summary>
        private bool HeightHolds(Fighter defender, Fighter striker) =>
            Rules.HeightTriangleOn == 1 && IsStriking(defender) && IsStriking(striker)
            && HeightTriangle.Beats(defender.Technique, striker.Technique)
            && (striker.HasStunGauge && !defender.HasStunGauge
                || Combat.Clash.Resolve(striker.Technique!, defender.Technique!, defender.MoveFrame, striker.WindowPct) != ClashOutcome.PerfectClash);

        /// <summary>True if <paramref name="striker"/>'s 上路 strike would catch <paramref name="defender"/> in a 中路 one: a quick stagger.</summary>
        private bool HeightExposes(Fighter striker, Fighter defender) =>
            Rules.HeightTriangleOn == 1 && IsStriking(defender) && IsStriking(striker)
            && striker.Technique!.Height == HitHeight.High && HeightTriangle.Beats(striker.Technique, defender.Technique);

        private static bool IsStriking(Fighter f) => f.State == FighterState.Startup || f.State == FighterState.Active;

        /// <summary>A grab caught <paramref name="defender"/>: hold them. No damage until the throw.</summary>
        private HitEvent Catch(Side attacker, Technique move, Fighter defender, Technique? defenderMove, int defenderFrame)
        {
            var grabber = this[attacker];
            int d = (int)OtherSide(attacker);
            _pushLeft[d] = 0;
            _pushTicks[d] = 0;
            _pushMove[d] = null;
            // Held one tick past the hold, so the throw (which puts them in hitstun) finds them still grabbed.
            defender.HeldBy(grabber, move.HoldFrames + 1);
            grabber.Hold(move.HoldFrames);
            // A skill level's drain hits as the grab catches, even if they break out afterwards (Chan).
            Drain(move, defender);
            // Drawn to the grab's hold distance, so the hands meet the same way wherever it caught (never inside min_distance);
            // the grabber's arm and the held forearm both come with their bodies' sizes, so it's at the two sizes averaged.
            if (move.HoldDistanceCm > 0)
                StartPush((Side)d, (int)(((long)move.HoldDistanceCm * (grabber.SizePct + defender.SizePct) + 100) / 200) - DistanceCm);
            return new HitEvent(Tick, attacker, move, 0, 0, defender.Hp, defenderMove, defenderFrame, grab: GrabPhase.Caught);
        }

        /// <summary>
        /// The held fighter on <paramref name="side"/> pressed a grab of their own (<see cref="Fighter.GrabBreakWith"/>): if the
        /// grabber's hold can still be broken, both recoil grab_break_recoil frames and are pushed grab_break_push apart, and the
        /// breaker pays their grab's stamina. Too late (龙爪手's last window, or the throw already landing), nothing happens.
        /// </summary>
        private void BreakOut(Side side, List<HitEvent> into)
        {
            var held = this[side];
            var grabber = this[OtherSide(side)];
            var with = held.GrabBreakWith;
            if (with == null || held.State != FighterState.Grabbed || !grabber.HoldCanBeBroken) return;
            var grab = grabber.Technique;
            int frame = grabber.MoveFrame;
            held.LoseStamina(with.StaminaCost);
            held.StepBack(Rules.GrabBreakRecoil);
            grabber.StepBack(Rules.GrabBreakRecoil);
            StartPush(side, Rules.GrabBreakPush);
            StartPush(OtherSide(side), Rules.GrabBreakPush);
            into.Add(new HitEvent(Tick, side, with, 0, 0, grabber.Hp, grab, frame, grab: GrabPhase.Broken, knockbackCm: Rules.GrabBreakPush));
        }

        /// <summary>
        /// The grabber on <paramref name="side"/> holds with a hold_drag grab and its lock has just set (drag_from frames into
        /// the hold): it slides back hold_drag cm over the rest of the hold, pulling the held fighter's arm out straight.
        /// </summary>
        private void Drag(Side side)
        {
            var f = this[side];
            if (!f.IsHolding) return;
            var move = f.Technique!;
            if (move.HoldDragCm <= 0 || f.HoldFrame != move.DragFrom) return;
            StartPush(side, f.Sized(move.HoldDragCm), move.HoldFrames - move.DragFrom);
        }

        /// <summary>
        /// 龙爪手: the grabber on <paramref name="attacker"/> tapped while holding: the strike deals its damage (no hitstun; the
        /// held fighter stays held). The last strike knocks down (with knockdown) and pushes them away by its knockback.
        /// It can't be blocked or dodged: the held fighter can only break out before it, in time.
        /// </summary>
        private HitEvent GrabStrike(Side attacker)
        {
            var grabber = this[attacker];
            var defender = this[OtherSide(attacker)];
            var move = grabber.Technique!;
            bool last = grabber.GrabHitsDone >= move.GrabHits;
            bool exhausted = defender.IsExhausted;
            int dealt = defender.DamageTaken(grabber.Boost(move.Damage));
            bool down = last && move.Knockdown && dealt < defender.Hp;
            defender.MarkHitHeight(move.HeightOfStrike(grabber.GrabHitsDone - 1));
            defender.MarkHitLook(move.Weight, move.SideOfStrike(grabber.GrabHitsDone - 1),
                last && Rules.PushbackMin > 0 && move.KnockbackCm >= Rules.PushbackMin);
            // Chan: 龙爪手's strikes wear poise down (a grab that caught a staggered fighter with poise left), though the grab
            // plays out in full whatever is left.
            defender.TakePoiseDamage(Rules.PoiseDamage(move.Weight));
            defender.TakeComboHit();
            defender.TakeHit(dealt, 0);
            BreakQi(grabber, dealt, defender);
            int hitstun = 0;
            if (!defender.IsDown)
            {
                if (down) defender.KnockDown();
                else if (!last) defender.HeldBy(grabber, move.HoldFrames + 1);
                else if (move.HitstunFrames > 0) defender.Stun(FighterState.Hitstun, hitstun = move.HitstunFrames);
                else defender.Release();
            }
            defender.TakeStunDamage(GrabStun(grabber, move));
            int qi = grabber.GainQi(HitQi(grabber, move));
            // 龙爪手 Lv2 B: a grab that held to the last strike costs nothing.
            if (last && move.Level.GrabRefund) grabber.GainStamina(move.StaminaCost);
            int knockback = last ? move.KnockbackCm : 0;
            StartPush(OtherSide(attacker), knockback, down ? Rules.DownFallFrames : 0, move);
            // 龙爪手 Lv3 A: the last strike's debuff.
            var afflictions = last ? Afflict(move, defender) : null;
            return new HitEvent(Tick, attacker, move, dealt, hitstun, defender.Hp,
                defenderExhausted: exhausted, attackerQiGained: qi, knockbackCm: knockback, grab: GrabPhase.Strike, knockedDown: down,
                afflictions: afflictions);
        }

        /// <summary>The hold ran out: the throw lands its damage, hitstun and knockback.</summary>
        private HitEvent Throw(Side attacker)
        {
            var grabber = this[attacker];
            var defender = this[OtherSide(attacker)];
            var move = grabber.Technique!;
            if (move.IsMultiGrab)
            {
                // 龙爪手 with no tap in time: the held fighter slips free; the grabber plays out its recovery.
                defender.Release();
                return new HitEvent(Tick, attacker, move, 0, 0, defender.Hp, grab: GrabPhase.Released);
            }
            bool exhausted = defender.IsExhausted;
            int dealt = defender.DamageTaken(grabber.Boost(StrikeDamage(move, false)));
            bool down = move.Knockdown && dealt < defender.Hp;
            int hitstun = down ? 0 : move.HitstunFrames;
            defender.MarkHitHeight(move.Height);
            defender.MarkHitLook(move.Weight, SideOf(attacker, move), Rules.PushbackMin > 0 && move.KnockbackCm >= Rules.PushbackMin);
            defender.TakeComboHit();
            defender.TakeHit(dealt, hitstun);
            BreakQi(grabber, dealt, defender);
            if (down) defender.KnockDown();
            defender.TakeStunDamage(GrabStun(grabber, move));
            int qi = grabber.GainQi(HitQi(grabber, move));
            if (move.Level.GrabRefund) grabber.GainStamina(move.StaminaCost);
            StartPush(OtherSide(attacker), move.KnockbackCm, down ? Rules.DownFallFrames : 0, move);
            // 小擒拿手 Lv3 A: the throw stops their grabs.
            var afflictions = Afflict(move, defender);
            return new HitEvent(Tick, attacker, move, dealt, hitstun, defender.Hp,
                defenderExhausted: exhausted, attackerQiGained: qi, knockbackCm: move.KnockbackCm, grab: GrabPhase.Thrown,
                knockedDown: down, afflictions: afflictions);
        }

        /// <summary>
        /// True if <paramref name="attacker"/>'s move connects this tick with a target standing at
        /// <paramref name="target"/>: in its active frames, not hit yet, the target within reach
        /// (centre to centre) and inside the hit angle around the move's aim.
        /// </summary>
        public static bool Connects(Fighter attacker, FloorPoint target) =>
            attacker.State == FighterState.Active && !attacker.HitLanded && InWedge(attacker, target);

        /// <summary>
        /// True if <paramref name="target"/> stands inside the reach wedge of <paramref name="attacker"/>'s move as it stands
        /// now (the wedge drawn on the floor): within reach (centre to centre, at the attacker's size) and inside the hit angle
        /// around its aim.
        /// </summary>
        public static bool InWedge(Fighter attacker, FloorPoint target)
        {
            var t = attacker.Technique;
            if (t == null || t.ReachCm <= 0) return false;
            var offset = target - attacker.Position;
            // 铁砂掌 Lv3 B: empowered, the palm reaches further.
            int cm = attacker.Empowered && t.Level.EmpoweredReachPct != 100 ? (t.ReachCm * t.Level.EmpoweredReachPct + 50) / 100 : t.ReachCm;
            long reach = (long)attacker.Sized(cm) * FloorPoint.UnitsPerCm;
            return offset.LengthSquared <= reach * reach && t.Covers(attacker.Facing, offset);
        }

        /// <summary>
        /// Early just dodge (Chan): <paramref name="attacker"/>'s strike is in its dodge window (<see cref="Technique.InDodgeWindow"/>),
        /// not spent, and the other fighter's 瞬身术 started this tick inside its wedge: the strike is spent and it's a just dodge.
        /// </summary>
        private void EarlyDodge(Side attacker, List<HitEvent> into)
        {
            var striker = this[attacker];
            var dodger = this[OtherSide(attacker)];
            if (Roaming || !dodger.DashStartedThisTick || !striker.State.IsInMove() || striker.HitLanded || striker.IsHolding) return;
            var move = striker.Technique!;
            if (!move.InDodgeWindow(striker.MoveFrame, dodger.WindowPct) || !InWedge(striker, dodger.Position)) return;
            striker.MarkHitLanded();
            JustDodge(attacker, move, striker.Empowered, dodger, into, early: true);
        }

        /// <summary>The damage <paramref name="move"/> deals, before the exhausted bonus.</summary>
        public static int StrikeDamage(Technique move, bool empowered) =>
            empowered ? (move.Damage * move.EmpowerDamagePct + 50) / 100 : move.Damage;

        private HitEvent? Land(Side attacker, Technique move, bool empowered, Fighter defender, Technique? defenderMove,
            int defenderFrame, bool defenderArmored, bool held = false, bool exposes = false)
        {
            var striker = this[attacker];
            // Chan's height triangle: the defender's 上路 strike powers through this 中路 one; its 中路 one blocks this 下路 one from the
            // front, like 鹤形拳 2A's guard (not an unblockable one).
            bool powers = held && defenderMove!.Height == HitHeight.High;
            bool stops = held && defenderMove!.Height == HitHeight.Mid && !move.Level.Unblockable
                && FloorPoint.Dot(defender.Facing, striker.Position - defender.Position) >= 0;
            if (powers) defenderArmored = true;

            // 擒拿: a grab goes through parries, guards, clashes and hyper armor, but (Chan's poise) it only catches a fighter with
            // no poise left, or a staggered one. Otherwise it's too heavy: a miss.
            if (move.IsGrab)
                return defender.IgnoresGrabs || defender.Poise > 0 && defender.State != FighterState.Stagger
                    ? new HitEvent(Tick, attacker, move, 0, 0, defender.Hp, defenderMove, defenderFrame, grab: GrabPhase.TooHeavy)
                    : Catch(attacker, move, defender, defenderMove, defenderFrame);

            // A 外功 or 点穴 strike connected (whatever happens next: landed, blocked, parried or clashed): with FacesOnConnect, the
            // rest of the string turns to face the defender.
            if (striker.Technique == move) striker.MarkConnected();

            // 通背拳 1a's moving block (Chan, 2026-12-28): its touch does nothing, not even a flinch, unless it meets their wind-up in the
            // frames of a perfect clash. Too early or too late it is only a block.
            if (move.BlockTouch && (defenderMove == null
                    || Combat.Clash.Resolve(move, defenderMove, defenderFrame, striker.WindowPct) != ClashOutcome.PerfectClash))
                return null;

            // 硬气功 Lv3 B: a strike from inside the guard's arc within guard_parry_frames of pressing it is a perfect parry, like
            // 少林柔掌's (an unblockable one too; a pure energy one is only blocked). The guard stays up.
            bool inGuard = defenderMove != null && defenderMove.IsGuarding(defenderFrame)
                && defenderMove.GuardCovers(defender.Facing, striker.Position - defender.Position);
            if (inGuard && defenderMove!.Level.GuardParry && !move.IsEnergy && defender.MoveTicks >= 0
                && defender.MoveTicks < Technique.Stretch(Rules.GuardParryFrames, defender.WindowPct))
            {
                var e = Combat.Parry.Effect(ParryOutcome.PerfectParry, defenderMove, Rules);
                striker.Stun(FighterState.Stagger, e.AttackerStaggerFrames);
                striker.MarkParried();
                Wear(striker, e.AttackerStaminaLoss, Rules.StunPerfectParry);
                int guardQi = defender.GainQi(e.DefenderQiGain);
                BlockEffects(striker, defender, defenderMove);
                return new HitEvent(Tick, attacker, move, 0, 0, defender.Hp, defenderMove, defenderFrame, ParryOutcome.PerfectParry, e,
                    defenderQiGained: guardQi, empowered: empowered);
            }

            // 硬气功: a strike from inside the guard's arc is blocked (not an unblockable one, Chan).
            if ((inGuard || stops) && !move.Level.Unblockable)
            {
                int blocked = defender.DamageTaken(BlockedDamage(striker, move, empowered, defenderMove!));
                defender.TakeHit(blocked, 0);
                BlockedKnockout(attacker, defender);
                // A skill level on the guard can make holding it cheaper, and so can 绝境坚金 (窍门) when low on HP.
                defender.LoseStamina(defender.GuardStamina((Rules.BlockStamina(move.Weight) * defenderMove!.Level.BlockStaminaPct + 50) / 100));
                BlockEffects(striker, defender, defenderMove);
                BreakStamina(striker, move, defender);
                return new HitEvent(Tick, attacker, move, blocked, 0, defender.Hp, defenderMove, defenderFrame,
                    empowered: empowered, guarded: true);
            }

            if (defenderMove != null)
            {
                var parry = Combat.Parry.Resolve(defenderMove, defenderFrame, move, defender.WindowPct);
                // Unblockable (Chan): a 少林柔掌 plain block lets it through like a 硬气功 guard; only a perfect parry deflects it.
                if (parry == ParryOutcome.Parried && move.Level.Unblockable) parry = ParryOutcome.NotParried;
                if (parry != ParryOutcome.NotParried)
                {
                    var e = Combat.Parry.Effect(parry, defenderMove, Rules);
                    int stagger = e.AttackerStaggerFrames > 0 ? e.AttackerStaggerFrames + defenderMove.Level.ParryStaggerAdd : 0;
                    bool atOnce = parry == ParryOutcome.PerfectParry && defender.CancelsPerfect;
                    defender.Stun(FighterState.Recoil, atOnce ? 1 : e.DefenderRecoveryFrames);
                    defender.MarkParry(parry, defenderMove, parry == ParryOutcome.PerfectParry ? stagger : Rules.ParryGuardHold);
                    if (stagger > 0) striker.Stun(FighterState.Stagger, stagger);
                    striker.MarkParried();
                    defender.GainStamina(e.DefenderStaminaRefund);
                    Wear(striker, e.AttackerStaminaLoss, parry == ParryOutcome.PerfectParry ? Rules.StunPerfectParry : 0);
                    int parryQi = defender.GainQi(e.DefenderQiGain);
                    // Every block works the same (Chan): a plain 少林柔掌 block, like 硬气功, still lets block_heavy_damage_pct of a
                    // heavy or energy strike through. A perfect parry deflects it all.
                    int through = parry == ParryOutcome.Parried ? BlockedDamage(striker, move, empowered, defenderMove) : 0;
                    int blockedDealt = defender.DamageTaken(through);
                    defender.TakeHit(blockedDealt, 0);
                    BlockedKnockout(attacker, defender);
                    BlockEffects(striker, defender, defenderMove);
                    if (parry == ParryOutcome.Parried) BreakStamina(striker, move, defender);
                    return new HitEvent(Tick, attacker, move, blockedDealt, 0, defender.Hp, defenderMove, defenderFrame, parry, e,
                        defenderQiGained: parryQi, empowered: empowered);
                }

                var clash = Combat.Clash.Resolve(move, defenderMove, defenderFrame, striker.WindowPct);
                // The height triangle comes before the weights, a perfect clash before the triangle (HeightHolds has seen to the defender's).
                if (powers || exposes && clash != ClashOutcome.PerfectClash) clash = ClashOutcome.NoClash;
                // 通背拳 Lv3 A: a light strike can't stop it in a clash either, not even a perfect one.
                if (clash != ClashOutcome.TargetWins && defender.ShrugsOff(move)) clash = ClashOutcome.NoClash;
                if (clash != ClashOutcome.NoClash)
                {
                    var e = Combat.Clash.Effect(clash, Rules);
                    Wear(striker, e.Striker.StaminaLoss, e.Striker.StunLoss);
                    if (e.StrikerHitLands)
                    {
                        // The heavier move breaks through: full damage, and the defender stays
                        // frozen for the longer of the hitstun and the clash stagger.
                        bool tired = defender.IsExhausted;
                        int damage = defender.DamageTaken(striker.Boost(StrikeDamage(move, empowered)));
                        defender.TakeHit(damage, 0);
                        // A stagger works through poise (Chan); the hit still wears it down, and only pushes them with none left.
                        bool firm = defender.Poise > 0;
                        defender.TakePoiseDamage(Rules.PoiseDamage(move.Weight));
                        int clashPush = firm ? 0 : move.KnockbackCm;
                        int frames = Math.Max(move.HitstunFrames, e.Target.StunFrames);
                        if (frames > 0 && !defender.IsDown) defender.Stun(FighterState.Stagger, frames);
                        // Chan's stun gauge: the clash it lost and the hit that broke through both wear an enemy's down.
                        Wear(defender, e.Target.StaminaLoss, e.Target.StunLoss);
                        defender.TakeStunDamage(Rules.StunOf(move));
                        int breakQi = striker.GainQi(HitQi(striker, move));
                        Drain(move, defender);
                        BreakStamina(striker, move, defender);
                        if (empowered && move.Level.EmpoweredHeal > 0) striker.RestoreHp(move.Level.EmpoweredHeal);
                        StartPush(OtherSide(attacker), clashPush, 0, move);
                        defender.Seal(move.SealFrames);
                        int sealedFor = defender.PointDuration(move.SealFrames);
                        int locked = Cripple(striker, move, defender, out int stone);
                        var broke = Afflict(move, defender, stone);
                        return new HitEvent(Tick, attacker, move, damage, frames, defender.Hp, defenderMove, defenderFrame,
                            clash: clash, clashEffect: e, defenderExhausted: tired, attackerQiGained: breakQi, empowered: empowered,
                            knockbackCm: clashPush, sealFrames: sealedFor, crippleFrames: locked, afflictions: broke);
                    }
                    ApplyClashSide(striker, e.Striker, clash == ClashOutcome.TargetWins ? FighterState.Stagger : FighterState.Recoil);
                    if (clash == ClashOutcome.PerfectClash) striker.MarkPerfectClash();
                    ApplyClashSide(defender, e.Target, clash == ClashOutcome.PerfectClash ? FighterState.Stagger : FighterState.Recoil);
                    Wear(defender, e.Target.StaminaLoss, e.Target.StunLoss);
                    int strikerQi = striker.GainQi(e.Striker.QiGain);
                    int targetQi = defender.GainQi(e.Target.QiGain);
                    int recoilPush = clash == ClashOutcome.BothRecoil || clash == ClashOutcome.EnergyCancel ? Rules.ClashRecoilPush : 0;
                    StartPush(attacker, recoilPush);
                    StartPush(OtherSide(attacker), recoilPush);
                    return new HitEvent(Tick, attacker, move, 0, 0, defender.Hp, defenderMove, defenderFrame,
                        clash: clash, clashEffect: e, attackerQiGained: strikerQi, defenderQiGained: targetQi, empowered: empowered,
                        knockbackCm: recoilPush);
                }
            }

            bool exhausted = defender.IsExhausted;
            // 无相劫指 Lv3 A: the drained HP comes on top of the damage, and goes to the striker.
            // A hit on a fighter lying down (a 下路 strike, Chan): damage only and no push; they stay down, their time down goes on.
            bool wasDown = defender.State == FighterState.KnockedDown;
            // 扫堂腿 Lv1 B: more damage on a fighter lying down.
            int strikeDamage = StrikeDamage(move, empowered);
            if (wasDown && move.Level.DownDamagePct != 100) strikeDamage = (strikeDamage * move.Level.DownDamagePct + 50) / 100;
            int dealt = defender.DamageTaken(striker.Boost(strikeDamage)) + move.Level.DrainHp;
            // Chan (2026-12-24): the hit that empties a stun gauge always makes them flinch, poise left or hyper armor, and so does
            // every hit through the dizzy. With poise left it doesn't push or knock down, like the stumble.
            bool breaks = !wasDown && defender.HasStunGauge && !defender.IsStunDizzy && dealt < defender.Hp
                && Rules.StunOf(move) > 0 && Rules.StunOf(move) >= defender.StunGauge;
            if (breaks || defender.IsStunDizzy) defenderArmored = false;
            // Chan's poise (架势): standing with poise left, a hit wears it down (not on hyper armor: that's lost; pure energy
            // takes none). The hit that takes the last of it is a stumble: its own hitstun, no push or knockdown. Until then
            // a hit deals its damage only. Only once it's gone do hits push and knock down.
            // Chan (罗汉拳's 5th hit A): a knockdown hit knocks a staggered fighter down too, whatever poise it has left.
            bool steady = !wasDown && defender.Poise > 0 && !(move.Knockdown && defender.State == FighterState.Stagger);
            bool stumbles = steady && !defenderArmored && defender.TakePoiseDamage(Rules.PoiseDamage(move.Weight));
            // Chan's sweep (扫堂腿's charged kick): it takes their legs whatever their poise (the hit still wears the poise down),
            // and they fall face up. Not through hyper armor, and not on the KO hit.
            bool sweeps = !wasDown && move.Sweep && !defenderArmored && dealt < defender.Hp;
            // 虎形拳 Lv3 A: a stagger instead of hitstun (no 轻功 escape out of it), at least stagger_frames long. A stagger works
            // through poise (Chan).
            // 鹤形拳 Lv4 B's groin jab goes through poise like a sweep, and they fall forward, face down.
            bool topples = !wasDown && move.FallForward && !defenderArmored && dealt < defender.Hp;
            bool staggers = move.HitstunFrames > 0 && (move.Level.StaggerFrames > 0 || exposes) && !defenderArmored && !wasDown && !sweeps && !topples
                && !(!steady && move.Knockdown && dealt < defender.Hp);
            bool holds = steady && !breaks && !defenderArmored && !stumbles && !staggers && !sweeps && !topples;
            bool stumbled = stumbles && !staggers && !sweeps && !topples;
            if (wasDown) defender.TakeDownHit();
            else if (!holds && !defenderArmored)
            {
                defender.MarkHitHeight(move.Height, stumbled);
                // Its reaction (look only): the weight, the hand or foot it came from, and a push of pushback_min or more.
                defender.MarkHitLook(move.Weight, SideOf(attacker, move),
                    !stumbled && !steady && Rules.PushbackMin > 0 && move.KnockbackCm >= Rules.PushbackMin);
            }
            // Knockdown: on the floor instead of hitstun (not through hyper armor or poise, and not on the KO hit). A sweep goes
            // through poise.
            bool down = sweeps || topples || !wasDown && !steady && move.Knockdown && !defenderArmored && dealt < defender.Hp;
            // Chan's dizzy (狮吼功): with no poise left, dizzy for dizzy_frames instead of hitstun (not through hyper armor, and
            // not on the KO hit; a stagger or a knockdown comes first). The first hit on a dizzy fighter ends it into that
            // hit's own reaction, so a second dizzy hit on them is plain hitstun.
            bool dizzy = !wasDown && !steady && move.Dizzy && !defenderArmored && !staggers && !down && dealt < defender.Hp
                && defender.State != FighterState.Dizzy && !defender.HasStunGauge;
            // Hyper armor (and poise left): the damage goes through, but the defender's move isn't interrupted.
            int hitstun = defenderArmored || wasDown || down || holds ? 0 : move.HitstunFrames;
            // The height triangle's stagger is a quick one on a fighter whose poise would have held.
            if (staggers && exposes && steady && move.Level.StaggerFrames == 0) hitstun = Rules.HeightStagger;
            else if (staggers) hitstun = Math.Max(hitstun, Math.Max(move.Level.StaggerFrames, exposes ? Rules.HeightStagger : 0));
            if (dizzy) hitstun = Rules.DizzyFrames;
            // Only a hit that makes them reel counts in a combo (Chan).
            if (!holds && !defenderArmored) defender.TakeComboHit();
            defender.TakeHit(dealt, staggers || dizzy ? 0 : hitstun);
            if (staggers && !defender.IsDown) defender.Stun(FighterState.Stagger, hitstun);
            if (dizzy && !defender.IsDown) defender.Stun(FighterState.Dizzy, hitstun);
            if (down) defender.KnockDown(sweeps, topples);
            // Chan's stun gauge: every landed hit wears an enemy's down (poise, hyper armor and the floor don't stop it); a block
            // or a parry takes none. Its reaction comes first (always, on the hit that empties it): the enemy is dizzy once it's over.
            defender.TakeStunDamage(Rules.StunOf(move));
            int hitQi = striker.GainQi(HitQi(striker, move));
            Drain(move, defender);
            BreakStamina(striker, move, defender);
            if (move.Level.DrainHp > 0) striker.RestoreHp(move.Level.DrainHp);
            if (empowered && move.Level.EmpoweredHeal > 0) striker.RestoreHp(move.Level.EmpoweredHeal);
            // Hyper armor and poise hold their ground (so does the stumble), and a fighter lying down isn't pushed along the floor.
            // A sweep's push goes through poise with it.
            int knockback = defenderArmored || wasDown || steady && !sweeps && !topples ? 0 : move.KnockbackCm;
            // The knockout flies back (Chan, Dec 2026): through poise and armor, at least pushback_min, over the fall.
            bool knockedOut = defender.IsDown && !wasDown;
            if (knockedOut) knockback = Math.Max(move.KnockbackCm, Rules.PushbackMin);
            StartPush(OtherSide(attacker), knockback, down || knockedOut ? Rules.DownFallFrames : 0, move);
            // 点穴: the defender's 外功 is sealed, hyper armor or not.
            defender.Seal(move.SealFrames);
            int sealFrames = defender.PointDuration(move.SealFrames);
            int crippled = Cripple(striker, move, defender, out int petrified);
            // Skill levels' debuffs (attack or defense down, no grabs, 内功 sealed), hyper armor or not.
            var afflictions = Afflict(move, defender, petrified);
            return new HitEvent(Tick, attacker, move, dealt, hitstun, defender.Hp, defenderMove, defenderFrame,
                defenderExhausted: exhausted, attackerQiGained: hitQi, empowered: empowered, defenderArmored: defenderArmored,
                knockbackCm: knockback, sealFrames: sealFrames, knockedDown: down, crippleFrames: crippled, afflictions: afflictions,
                downHit: wasDown, poiseHeld: holds, stumbled: stumbled, dizzied: dizzy, swept: sweeps, fellForward: topples);
        }

        /// <summary>
        /// The damage through a block took the last HP (look only; Chan, 2026-12-24): it staggers back pushback_min over the first third of
        /// its collapse, so it drops face down clear of the winner.
        /// </summary>
        private void BlockedKnockout(Side attacker, Fighter defender)
        {
            defender.MarkBlockedKnockout();
            if (defender.Collapses) StartPush(OtherSide(attacker), Rules.PushbackMin, Math.Max(1, Rules.KoCollapseFrames / 3));
        }

        /// <summary>
        /// What a blocked strike still deals (before the exhausted bonus), the same for every block (少林柔掌 or 硬气功): nothing from
        /// light and medium, block_heavy_damage_pct from heavy and pure energy, times the block's own
        /// <see cref="Technique.BlockThroughPct"/> (a skill level can let less through).
        /// </summary>
        private int BlockedDamage(Fighter striker, Technique move, bool empowered, Technique block)
        {
            if (move.Weight < Weight.Heavy) return 0;
            int through = (striker.Boost(StrikeDamage(move, empowered)) * Rules.BlockHeavyDamagePct + 50) / 100;
            int pct = block.Level.BlockThroughPct;
            return pct == 100 ? through : (through * pct + 50) / 100;
        }

        /// <summary>The Qi a landed hit of <paramref name="move"/> gives the striker: qi_per_hit, at its own qi_gain_pct, with its skill levels' bonus.
        /// A share that isn't a whole point (通背拳: 1.5) gives the left-over half on a later hit. An attack that costs Qi (狮吼功, 铁砂掌, the dive kick) never earns any back (Chan, 2026-12-28).</summary>
        private int HitQi(Fighter striker, Technique move)
        {
            if (move.QiCost > 0 || move.IsEnergy) return 0;
            var level = move.Level;
            int perHit = move.QiGainPct == 100 ? Rules.QiPerHit : striker.WholeQi(Rules.QiPerHit * move.QiGainPct);
            int qi = level.QiGainPct == 100 ? perHit : (perHit * level.QiGainPct + 50) / 100;
            return qi + level.HitQi;
        }

        /// <summary>
        /// 破功厉拳 (窍门): a 外功 hit of <paramref name="striker"/>'s that landed or was blocked (not parried perfectly) drains
        /// drain_stamina_pct of <paramref name="defender"/>'s max stamina, rounded half up, at least 1.
        /// </summary>
        private static void BreakStamina(Fighter striker, Technique move, Fighter defender)
        {
            var knack = striker.Loadout.KnackOf(KnackIds.PogongLiquan);
            if (knack == null || move.Category != Category.Waigong) return;
            int pct = knack.Value("drain_stamina_pct");
            // An enemy (Chan's stun gauge): that share of its stun gauge instead.
            if (defender.HasStunGauge) defender.TakeStunDamage(Math.Max(1, (defender.MaxStunGauge * pct + 50) / 100));
            else if (defender.MaxStamina > 0) defender.LoseStamina(Math.Max(1, (defender.MaxStamina * pct + 50) / 100));
        }

        /// <summary>The stun a grab's strike or throw takes: none, unless the grabber has 擒王震魄 (窍门).</summary>
        private int GrabStun(Fighter grabber, Technique move) =>
            Rules.StunOf(move, grabber.Loadout.KnackOf(KnackIds.QinlongZhenpo)?.Value("stun_pct"));

        /// <summary>
        /// 擒王气崩 (窍门): a grab hit of <paramref name="grabber"/>'s that dealt damage (a throw, a 龙爪手 strike) drains drain_qi_pct of
        /// <paramref name="defender"/>'s Qi, rounded half up.
        /// </summary>
        private static void BreakQi(Fighter grabber, int dealt, Fighter defender)
        {
            var knack = grabber.Loadout.KnackOf(KnackIds.QinwangQibeng);
            if (knack == null || dealt <= 0) return;
            defender.LoseQi((defender.Qi * knack.Value("drain_qi_pct") + 50) / 100);
        }

        /// <summary>A skill level's drain: a landed hit (a grab: its catch) of <paramref name="move"/> takes stamina and Qi from <paramref name="defender"/>.</summary>
        private static void Drain(Technique move, Fighter defender)
        {
            if (move.Level.DrainStamina > 0) Wear(defender, move.Level.DrainStamina, move.Level.DrainStamina);
            if (move.Level.DrainQi > 0) defender.LoseQi(move.Level.DrainQi);
        }

        /// <summary>
        /// Chan's stun gauge (Dec 2026): a drain on <paramref name="f"/>: <paramref name="stamina"/> from a fighter who uses stamina
        /// (you), or <paramref name="stun"/> from an enemy's stun gauge.
        /// </summary>
        private static void Wear(Fighter f, int stamina, int stun)
        {
            if (f.HasStunGauge) f.TakeStunDamage(stun);
            else f.LoseStamina(stamina);
        }

        /// <summary>
        /// A skill level on the block or parry that just stopped a strike (<paramref name="block"/>): drain the striker's stamina,
        /// heal and give Qi to the defender, deal damage back.
        /// </summary>
        private static void BlockEffects(Fighter striker, Fighter defender, Technique block)
        {
            var level = block.Level;
            if (level.BlockDrainStamina > 0) Wear(striker, level.BlockDrainStamina, level.BlockDrainStamina);
            if (level.BlockHeal > 0) defender.RestoreHp(level.BlockHeal);
            if (level.BlockQi > 0) defender.GainQi(level.BlockQi);
            if (level.BlockDamage > 0) striker.TakeHit(level.BlockDamage, 0);
        }

        /// <summary>
        /// A hit of <paramref name="move"/> landed: count it on the striker's string, and if it locks movement (无相劫指) and every
        /// hit of the string so far landed, lock the defender's movement (or, with 无相劫指 Lv3 B, petrify them: <paramref name="petrified"/>).
        /// Returns the frames locked (0 if not, or if petrified instead).
        /// </summary>
        private static int Cripple(Fighter striker, Technique move, Fighter defender, out int petrified)
        {
            petrified = 0;
            if (striker.Technique == move) striker.CountHitLanded();
            if (move.CrippleFrames <= 0 || striker.Technique != move || !striker.WholeStringLanded || defender.IsDown) return 0;
            // 解穴奇才 (窍门) on the defender shortens it: report what they got.
            if (move.Level.Petrify)
            {
                defender.Petrify(move.CrippleFrames);
                petrified = defender.PointDuration(move.CrippleFrames);
                return 0;
            }
            defender.Cripple(move.CrippleFrames);
            return defender.PointDuration(move.CrippleFrames);
        }

        /// <summary>
        /// The skill levels' debuffs a landed hit of <paramref name="move"/> (a throw, a multi-strike grab's last strike) puts on
        /// <paramref name="defender"/>, hyper armor or not; <paramref name="petrified"/> frames of petrify from <see cref="Cripple"/>.
        /// Null when it put none on (or knocked them out).
        /// </summary>
        private Afflictions? Afflict(Technique move, Fighter defender, int petrified = 0)
        {
            var level = move.Level;
            if (defender.IsDown || !level.Debuffs && petrified == 0) return null;
            defender.WeakenAttack(level.AttackDownFrames, Rules.AttackDownPct);
            defender.WeakenDefense(level.DefenseDownFrames, Rules.DefenseDownPct);
            defender.BanGrabs(level.NoGrabFrames);
            defender.SealNeigong(level.SealNeigongFrames);
            defender.Blind(level.BlindFrames);
            return new Afflictions(level.AttackDownFrames, level.DefenseDownFrames, level.NoGrabFrames, defender.PointDuration(level.SealNeigongFrames), petrified, level.BlindFrames);
        }

        /// <summary>
        /// The energy waves <paramref name="side"/> sends out this tick: its dive kick landing (its first active frame), or its
        /// 易筋经 buff taking hold with 易筋经 Lv2 B.
        /// </summary>
        private void Waves(Side side, List<HitEvent> into)
        {
            var f = this[side];
            if (!f.State.IsInMove()) return;
            var t = f.Technique!;
            bool dive = f.IsDiveKicking && f.MoveFrame == t.StartupFrames;
            bool buff = f.BuffedThisTick && t.IsBuff && t.Level.BuffWave;
            if (dive || buff) Wave(side, t, into);
        }

        /// <summary>
        /// An energy wave from <paramref name="side"/> (Chan: a small radius, no damage, it staggers, a guard blocks it): the other
        /// fighter within wave_reach all round is staggered wave_stagger frames. A 硬气功 guard facing it or a 少林柔掌 parry in its
        /// window blocks it; hyper armor holds; invincible frames, being high in the air, lying down, grabbing or being grabbed slip it.
        /// </summary>
        private void Wave(Side side, Technique move, List<HitEvent> into)
        {
            var source = this[side];
            var target = this[OtherSide(side)];
            if (Roaming || source.IsDown || target.IsDown) return;
            long reach = (long)Rules.WaveReach * FloorPoint.UnitsPerCm;
            if ((target.Position - source.Position).LengthSquared > reach * reach) return;
            if (target.IsInvincible || IsAboveStrikes(target) || target.State.IsGroundState() || target.State == FighterState.Grabbed
                || target.IsHolding) return;
            var tm = target.Technique;
            int tf = target.MoveFrame;
            bool blocked = tm != null && (tm.IsGuarding(tf) && tm.GuardCovers(target.Facing, source.Position - target.Position)
                || Combat.Parry.Resolve(tm, tf) != ParryOutcome.NotParried);
            if (blocked)
            {
                into.Add(new HitEvent(Tick, side, move, 0, 0, target.Hp, tm, tf, guarded: true, wave: true));
                return;
            }
            bool armored = target.HasArmor;
            if (!armored) target.Stun(FighterState.Stagger, Rules.WaveStagger);
            into.Add(new HitEvent(Tick, side, move, 0, armored ? 0 : Rules.WaveStagger, target.Hp, tm, tf, defenderArmored: armored, wave: true));
        }

        /// <summary>
        /// A strike passed through <paramref name="dodger"/>'s invincible frames, or <paramref name="early"/>: a 瞬身术 started in
        /// its wedge late in its wind-up. A just dodge, unless the dash was a combo escape or the strike a grab.
        /// </summary>
        private void JustDodge(Side attacker, Technique move, bool empowered, Fighter dodger, List<HitEvent> into, bool early = false)
        {
            // A dash out of hitstun, a rise or roll from a knockdown, or a quick step, slips the strike but earns nothing.
            // 纵云梯's leap has invincible frames but no just dodge (unless a skill level makes it one). A slipped grab is no just
            // dodge either (Chan). Only a dash earns one: wind-up invincibility a skill level gives a strike (虎形拳) slips the hit
            // without the Qi.
            if (dodger.EscapedHitstun || !dodger.State.IsInMove() || move.IsGrab) return;
            var dodge = dodger.Technique!;
            var level = dodge.Level;
            if (!(dodge.IsDash && !dodge.IsJump || level.JustDodges)) return;
            int qi = dodger.GainQi(level.JustDodgeQi > 0 ? level.JustDodgeQi : Rules.JustDodgeQi);
            // 瞬身术 Lv3: the striker staggers, or the dodger heals.
            var striker = this[attacker];
            if (level.JustDodgeStagger > 0 && !striker.IsDown && !striker.IsHolding) striker.Stun(FighterState.Stagger, level.JustDodgeStagger);
            if (level.JustDodgeHeal > 0) dodger.RestoreHp(level.JustDodgeHeal);
            // Chan (2026-12-17): a perfect dodge loses them for a moment (the dash's lose_lock), like 纵云梯 over their head: they
            // don't turn round on you as you land. Counted from the touchdown (the dash's leap is still under way), in ticks, so the
            // just dodge's slowdown stretches it on screen too.
            if (dodge.LoseLockFrames > 0 && striker.CanLoseLock && !striker.IsDown)
            {
                int inAir = Math.Max(0, dodge.StartupFrames + dodge.ActiveFrames - dodger.MoveFrame);
                striker.LoseLockFor(inAir + dodge.LoseLockFrames, throughHits: true);
            }
            into.Add(new HitEvent(Tick, attacker, move, 0, 0, dodger.Hp, dodger.Technique, dodger.MoveFrame,
                defenderQiGained: qi, empowered: empowered, justDodged: true, earlyDodge: early));
        }

        private static Side OtherSide(Side side) => side == Side.One ? Side.Two : Side.One;

        /// <summary>
        /// Which of the attacker's hands or feet <paramref name="move"/> lands with (its reaction, look only): the sheet's side,
        /// swapped while the attacker plays its keys mirrored (罗汉拳's side attack circling right, <see cref="Fighter.PosesMirrored"/>).
        /// </summary>
        private HitSide SideOf(Side attacker, Technique move)
        {
            var side = move.Side;
            if (!(attacker == Side.One ? One : Two).PosesMirrored) return side;
            return side == HitSide.Right ? HitSide.Left : side == HitSide.Left ? HitSide.Right : side;
        }

        /// <summary>Centimetres of knockback <paramref name="side"/> still has to slide.</summary>
        public int PushLeftCm(Side side) => _pushLeft[(int)side];

        /// <summary>
        /// Slides <paramref name="side"/> <paramref name="cm"/> away from the other fighter (minus: toward them, never inside
        /// min_distance) over <paramref name="frames"/> ticks (0 = knockback_frames). <paramref name="by"/>: the other fighter's
        /// attack that pushes them (it can slam them into a wall, Chan); null for a clash recoil, a grab break-out or a grab's pull.
        /// </summary>
        private void StartPush(Side side, int cm, int frames = 0, Technique? by = null)
        {
            if (cm == 0) return;
            int i = (int)side;
            _pushLeft[i] += cm;
            _pushTicks[i] = frames > 0 ? frames : Rules.KnockbackFrames;
            // A new push is a new chance to hit the wall.
            _pushMove[i] = cm > 0 ? by : null;
            _wallCut[i] = 0;
            _walled[i] = false;
        }

        /// <summary>
        /// Chan's walls: <paramref name="side"/> hit the wall this tick, pushed by the other fighter's attack. They take wall_damage
        /// and lose wall_stamina_pct of their max stamina, with no extra stun. If that exhausts them on their feet while they reel,
        /// they kneel for kneel_frames (or what was left of their stun, if longer).
        /// </summary>
        private HitEvent WallHit(Side side)
        {
            int i = (int)side;
            _wallNow[i] = false;
            var f = this[side];
            var move = _pushMove[i]!;
            int damage = Math.Min(f.Hp, Rules.WallDamage);
            f.TakeHit(Rules.WallDamage, 0);
            f.MarkWall();
            int stamina = 0, kneel = 0;
            if (f.HasStunGauge)
            {
                // An enemy (Chan's stun gauge): wall_stamina_pct of its stun gauge instead, and no kneel: emptied, it's dizzy.
                f.TakeStunDamage((f.MaxStunGauge * Rules.WallStaminaPct + 50) / 100);
            }
            else if (!f.IsDown)
            {
                bool wasExhausted = f.IsExhausted;
                stamina = f.UsesStamina ? Math.Min(f.Stamina, (f.MaxStamina * Rules.WallStaminaPct + 50) / 100) : 0;
                f.LoseStamina(stamina);
                // Only the collision that empties them kneels (no kneel loop on a fighter already out of breath), and only
                // one standing and reeling from the hit (lying down, they stay down; out of their stun already, they're free).
                if (!wasExhausted && f.IsExhausted && f.State.IsStunned() && f.State != FighterState.Grabbed)
                {
                    kneel = Math.Max(Rules.KneelFrames, f.StunFramesLeft);
                    f.Stun(FighterState.Kneel, kneel);
                }
            }
            return new HitEvent(Tick, OtherSide(side), move, damage, kneel, f.Hp, f.Technique, f.MoveFrame,
                defenderExhausted: f.IsExhausted, wall: true, knelt: kneel > 0, staminaLost: stamina);
        }

        /// <summary>
        /// The closest the two fighters' centres come (rules.csv min_distance, for two bodies of the stick figure's size), at their
        /// sizes: min_distance times the two <see cref="Fighter.SizePct"/>s averaged, so a bigger body takes more room.
        /// </summary>
        public int MinApartCm => (int)(((long)Rules.MinDistance * (One.SizePct + Two.SizePct) + 100) / 200);

        /// <summary>Centimetres <paramref name="side"/>'s current move still has to step forward.</summary>
        public int AdvanceLeftCm(Side side) => _advanceLeft[(int)side];

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s step forward: a move with advance slides it over the last
        /// <see cref="Technique.AdvanceFrames"/> of its startup (all of it by default; whole centimetres, larger steps first) along its aim.
        /// Being knocked out of the move (hitstun, stagger, recoil) stops the step where it is.
        /// </summary>
        private FloorPoint AdvanceStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (!f.State.IsInMove() || f.IsHolding)
            {
                _advanceLeft[i] = 0;
                return FloorPoint.Zero;
            }
            var t = f.Technique!;
            if (f.MoveFrame == 0) _advanceLeft[i] = 0;
            if (f.MoveFrame == t.StartupFrames - t.AdvanceFrames)
            {
                _advanceLeft[i] = f.Sized(t.AdvanceCm);
                _advanceTicks[i] = t.AdvanceFrames;
            }
            if (_advanceLeft[i] <= 0 || _advanceTicks[i] <= 0) return FloorPoint.Zero;
            int step = (_advanceLeft[i] + _advanceTicks[i] - 1) / _advanceTicks[i];
            _advanceLeft[i] -= step;
            _advanceTicks[i]--;
            return f.Facing.WithLength(step * FloorPoint.UnitsPerCm);
        }

        /// <summary>Centimetres <paramref name="side"/>'s lunge still has to slide.</summary>
        public int LungeLeftCm(Side side) => _lungeLeft[(int)side];

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s lunge: a move with a lunge (such as 打穴冲指) surges forward along its aim
        /// from its first active frame, slid over the active frames (whole centimetres, larger steps first). The hit is
        /// checked after the move each tick, so the hitbox goes with the body. Being knocked out of the move stops it.
        /// </summary>
        private FloorPoint LungeStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (!f.State.IsInMove() || f.IsHolding)
            {
                _lungeLeft[i] = 0;
                return FloorPoint.Zero;
            }
            if (f.MoveFrame == f.Technique!.StartupFrames)
            {
                _lungeLeft[i] = f.Sized(f.Technique.LungeCm);
                _lungeTicks[i] = f.Technique.ActiveFrames;
            }
            if (_lungeLeft[i] <= 0 || _lungeTicks[i] <= 0) return FloorPoint.Zero;
            int step = (_lungeLeft[i] + _lungeTicks[i] - 1) / _lungeTicks[i];
            _lungeLeft[i] -= step;
            _lungeTicks[i]--;
            return f.Facing.WithLength(step * FloorPoint.UnitsPerCm);
        }

        /// <summary>Centimetres <paramref name="side"/>'s recovery advance still has to slide.</summary>
        public int RecoveryAdvanceLeftCm(Side side) => _recoveryAdvanceLeft[(int)side];

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s recovery advance (<see cref="Technique.RecoveryAdvanceCm"/>): from the
        /// first recovery frame, slid over the recovery frames (whole centimetres, larger steps first) along its aim. It stops
        /// as soon as the fighter is out of its recovery: chained into the next hit, knocked out of the move, or done.
        /// </summary>
        private FloorPoint RecoveryAdvanceStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (f.State != FighterState.Recovery || f.IsHolding)
            {
                _recoveryAdvanceLeft[i] = 0;
                return FloorPoint.Zero;
            }
            var t = f.Technique!;
            if (f.MoveFrame == t.StartupFrames + t.ActiveFrames)
            {
                _recoveryAdvanceLeft[i] = f.Sized(t.RecoveryAdvanceCm);
                _recoveryAdvanceTicks[i] = t.RecoveryFrames;
            }
            if (_recoveryAdvanceLeft[i] <= 0 || _recoveryAdvanceTicks[i] <= 0) return FloorPoint.Zero;
            int done = t.RecoveryFrames - _recoveryAdvanceTicks[i], all = f.Sized(t.RecoveryAdvanceCm);
            int step = t.RecoveryAdvancedCm(all, done + 1) - t.RecoveryAdvancedCm(all, done);
            _recoveryAdvanceLeft[i] -= step;
            _recoveryAdvanceTicks[i]--;
            return f.Facing.WithLength(step * FloorPoint.UnitsPerCm);
        }

        /// <summary>Centimetres <paramref name="side"/>'s 轻功 dash still has to slide.</summary>
        public int DashLeftCm(Side side) => _dashLeft[(int)side];

        /// <summary>
        /// How far (whole cm, rounded up) a 瞬身术 dash of <paramref name="cm"/> over <paramref name="frames"/> has slid after
        /// <paramref name="done"/> frames, when its last <paramref name="ease"/> frames in the air (dash_ease_frames, Chan: it
        /// used to stop dead on landing) and <paramref name="drift"/> more on the floor after them (dash_drift_frames, Chan:
        /// inertia) slow down as one, quickly at first and then ever more gently (the speed falls as the square of the frames left),
        /// so a long drift glides out without carrying it far. The frames before them go at one full speed, so
        /// <paramref name="cm"/> is still reached on the last of <paramref name="frames"/>; the drift carries on past it
        /// (<paramref name="done"/> up to frames + drift) and comes to rest.
        /// </summary>
        internal static int EasedDashCm(int cm, int frames, int ease, int drift, int done)
        {
            long n = ease + drift + 1;                      // a full-speed frame is worth n x n; slowing, (n-1)^2, (n-2)^2 ... 1
            int full = frames - ease;                       // frames at full speed
            long Slowed(int k) => Squares(n - 1) - Squares(n - 1 - k);
            long total = full * n * n + Slowed(ease);       // in the air: cm
            long sofar = Math.Min(done, full) * n * n + Slowed(Math.Min(Math.Max(done - full, 0), ease + drift));
            return (int)((cm * sofar + total - 1) / total);
        }

        /// <summary>1 + 4 + 9 ... + m x m.</summary>
        private static long Squares(long m) => m * (m + 1) * (2 * m + 1) / 6;

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s 轻功 dash: its dash distance slid over its startup and active
        /// frames from the tick it starts (whole centimetres, larger steps first), the way it was aimed relative to where
        /// the other fighter is now. A 瞬身术 slows down over its last dash_ease_frames to touch down gently, and carries on
        /// sliding, slowing on, for dash_drift_frames of its recovery (see <see cref="EasedDashCm"/>); a 纵云梯 keeps one
        /// speed all through its arc. Being knocked out of the move (or dashing again) stops it where it is.
        /// </summary>
        private FloorPoint DashStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (!f.IsDashing)
            {
                _dashLeft[i] = 0;
                return FloorPoint.Zero;
            }
            var t = f.Technique!;
            if (f.MoveFrame == 0)
            {
                _dashLeft[i] = 0;
                _dashTicks[i] = 0;
            }
            // The slide starts on dash_from (瞬身术's run-up stays on the spot, Chan); a jump's carry starts on the press.
            int frames = t.DashSlideFrames;
            int ease = Math.Min(Rules.DashEaseFrames, frames);
            int drift = t.IsJump ? 0 : Math.Min(Rules.DashDriftFrames, t.RecoveryFrames);
            if (f.MoveFrame == (t.IsJump ? 0 : t.DashFromFrame))
            {
                _dashLeft[i] = t.IsJump ? t.DashCm : EasedDashCm(t.DashCm, frames, ease, drift, frames + drift);
                _dashTicks[i] = t.IsJump ? t.DashFrames : frames + drift;
            }
            if (t.IsJump) return JumpStep(side);
            if (_dashLeft[i] <= 0 || _dashTicks[i] <= 0) return FloorPoint.Zero;
            int done = frames + drift - _dashTicks[i];
            bool eased = ease > 0 || drift > 0;
            int step = !eased
                ? (_dashLeft[i] + _dashTicks[i] - 1) / _dashTicks[i]
                : EasedDashCm(t.DashCm, frames, ease, drift, done + 1) - EasedDashCm(t.DashCm, frames, ease, drift, done);
            // Eased, it moves in floor units, not whole cm, so the slow-down is smooth (it loses under 1 cm a frame).
            long units = !eased
                ? (long)step * FloorPoint.UnitsPerCm
                : EasedDashCm(t.DashCm * FloorPoint.UnitsPerCm, frames, ease, drift, done + 1)
                  - EasedDashCm(t.DashCm * FloorPoint.UnitsPerCm, frames, ease, drift, done);
            _dashLeft[i] -= step;
            _dashTicks[i]--;

            var toward = Forward(f, this[OtherSide(side)]);
            double len = toward.Length;
            double fx = toward.X / len, fz = toward.Z / len; // forward
            double rx = -fz, rz = fx;                          // right
            double wx = f.DashForward * fx + f.DashRight * rx, wz = f.DashForward * fz + f.DashRight * rz;
            double wlen = Math.Sqrt(wx * wx + wz * wz);
            if (wlen == 0) return FloorPoint.Zero;
            double scale = units / wlen;
            return new FloorPoint(FloorPoint.Round(wx * scale), FloorPoint.Round(wz * scale));
        }

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s 纵云梯, steered (Chan): it only travels on frames the stick is held, each
        /// such frame its share of the jump's dash distance over its frames in the air (so held all the way it goes the whole
        /// distance, as before), the way the stick was first held, fixed on the floor from then on: it flies straight over and past
        /// the other fighter. Until a direction is held it goes straight up.
        /// </summary>
        private FloorPoint JumpStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            var t = f.Technique!;
            if (f.MoveFrame == 0) _jumpWay[i] = FloorPoint.Zero;
            if (f.MoveFrame >= t.DashFrames || t.DashFrames <= 0 || !f.StickHeld) return FloorPoint.Zero;
            if (_jumpWay[i].IsZero)
            {
                if (f.DashForward == 0 && f.DashRight == 0) return FloorPoint.Zero;
                var toward = Forward(f, this[OtherSide(side)]);
                double len = toward.Length;
                double fx = toward.X / len, fz = toward.Z / len; // forward
                double rx = -fz, rz = fx;                          // right
                double wx = f.DashForward * fx + f.DashRight * rx, wz = f.DashForward * fz + f.DashRight * rz;
                _jumpWay[i] = new FloorPoint(FloorPoint.Round(wx * 1000), FloorPoint.Round(wz * 1000));
                if (_jumpWay[i].IsZero) return FloorPoint.Zero;
            }
            int k = f.MoveFrame, frames = t.DashFrames, cm = t.DashCm;
            int step = (cm * (k + 1) + frames - 1) / frames - (cm * k + frames - 1) / frames;
            return step <= 0 ? FloorPoint.Zero : _jumpWay[i].WithLength(step * FloorPoint.UnitsPerCm);
        }

        /// <summary>A 纵云梯 let go early whose lower arc is back on the floor (and the jump has a height at all) skips on to its landing frame.</summary>
        private void TouchDownEarly(Fighter f)
        {
            // A jump let go early, or a double jump (its arc ends wherever it started from): back on the floor, it lands.
            if (!f.IsAirborne || !f.Technique!.IsJump || f.JumpRiseFrames < 0 && !f.Technique.Air || Rules.JumpHeight <= 0) return;
            if (f.MoveFrame < f.Technique!.DashFrames - 1 && HeightCm(f) <= 0) f.SkipToJumpLanding();
        }

        /// <summary>
        /// After moving: a fighter whose 纵云梯 leap just ended (landed, or knocked out of it) on top of the other fighter is set
        /// down min_distance away from them, on its own side of them, so nobody is left standing inside anybody.
        /// </summary>
        private void LandJump(Side side)
        {
            int i = (int)side;
            var f = this[side];
            bool air = f.IsAirborne;
            if (_airborne[i] && !air && !Roaming)
            {
                // 纵云梯 Lv2 A: a jump that lands (not knocked out of the air) gives a short attack buff; so does its double jump
                // or dive kick (the jump's level).
                var jump = f.State.IsInMove() ? f.AirParent ?? f.Technique : null;
                if (jump != null && jump.IsJump && jump.Level.LandBuffFrames > 0) f.StartBuff(jump.Level.LandBuffFrames, jump.Level.LandBuffPct);
                var other = this[OtherSide(side)];
                // Landed behind a fighter who can lose you (纵云梯 over their head): they lose the lock-on.
                if (other.CanLoseLock && !other.IsDown && FloorPoint.Dot(other.Facing, f.Position - other.Position) < 0) other.LoseLock();
                var apart = f.Position - other.Position;
                long min = (long)MinApartCm * FloorPoint.UnitsPerCm;
                if (apart.LengthSquared < min * min)
                {
                    if (apart.IsZero) apart = _jumpWay[i].IsZero ? f.Facing : _jumpWay[i];
                    // On its own side of them; if a wall leaves no room there, beside them, else on their far side.
                    var ways = new[] { apart, new FloorPoint(-apart.Z, apart.X), new FloorPoint(apart.Z, -apart.X), FloorPoint.Zero - apart };
                    long fits = min - FloorPoint.UnitsPerCm;
                    FloorPoint best = f.Position;
                    long bestApart = -1;
                    foreach (var way in ways)
                    {
                        var spot = ClampToArena(other.Position + way.WithLength((int)min));
                        long d2 = (spot - other.Position).LengthSquared;
                        if (d2 > bestApart) { bestApart = d2; best = spot; }
                        if (d2 >= fits * fits) break;
                    }
                    f.Position = best;
                }
            }
            _airborne[i] = air;
        }

        /// <summary>Centimetres <paramref name="side"/>'s roll away still has to slide.</summary>
        public int RollLeftCm(Side side) => _rollLeft[(int)side];

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s roll away from a knockdown: roll_distance over the roll's first
        /// roll_slide_frames from the tick it starts, eased in and out (<see cref="DownRules.RollCmAfter"/>: slow rocking back, fast
        /// going over, still as the feet plant), the way the stick was held relative to where the other fighter is now.
        /// </summary>
        private FloorPoint RollStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (f.State != FighterState.Rolling)
            {
                _rollLeft[i] = 0;
                return FloorPoint.Zero;
            }
            var rules = f.DownRules!;
            if (f.GetUpFrame == 0)
            {
                _rollLeft[i] = rules.RollDistanceCm;
                _rollTicks[i] = 0;
            }
            if (_rollLeft[i] <= 0) return FloorPoint.Zero;
            _rollTicks[i]++;
            int step = Math.Max(0, rules.RollCmAfter(_rollTicks[i]) - (rules.RollDistanceCm - _rollLeft[i]));
            _rollLeft[i] -= step;
            if (step == 0) return FloorPoint.Zero;

            var toward = Forward(f, this[OtherSide(side)]);
            double len = toward.Length;
            double fx = toward.X / len, fz = toward.Z / len; // forward
            double rx = -fz, rz = fx;                          // right
            double wx = f.RollForward * fx + f.RollRight * rx, wz = f.RollForward * fz + f.RollRight * rz;
            double wlen = Math.Sqrt(wx * wx + wz * wz);
            if (wlen == 0) return FloorPoint.Zero;
            double units = step * (double)FloorPoint.UnitsPerCm / wlen;
            return new FloorPoint(FloorPoint.Round(wx * units), FloorPoint.Round(wz * units));
        }

        /// <summary>Centimetres <paramref name="side"/>'s quick step still has to slide.</summary>
        public int QuickStepLeftCm(Side side) => _quickStepLeft[(int)side];

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s quick step: quick_step_distance slid over quick_step_frames
        /// from the tick it starts (whole centimetres, larger steps first). Each tick goes the way the step was asked
        /// relative to where the other fighter is now, so a step to the side curves round them like a circling walk.
        /// Being hit stops it where it is.
        /// </summary>
        private FloorPoint QuickStepStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (f.State != FighterState.QuickStep)
            {
                _quickStepLeft[i] = 0;
                return FloorPoint.Zero;
            }
            if (f.QuickStepFrame == 0)
            {
                bool sideways = f.QuickStepDirection == StepDirection.Left || f.QuickStepDirection == StepDirection.Right;
                _quickStepLeft[i] = sideways ? f.QuickStepRules!.SideDistanceCm : f.QuickStepRules!.DistanceCm;
                _quickStepTicks[i] = f.QuickStepRules.MoveFrames;
            }
            if (_quickStepLeft[i] <= 0 || _quickStepTicks[i] <= 0) return FloorPoint.Zero;
            int step = (_quickStepLeft[i] + _quickStepTicks[i] - 1) / _quickStepTicks[i];
            _quickStepLeft[i] -= step;
            _quickStepTicks[i]--;

            var forward = Forward(f, this[OtherSide(side)]);
            FloorPoint way;
            switch (f.QuickStepDirection)
            {
                case StepDirection.Forward: way = forward; break;
                case StepDirection.Back: way = -forward; break;
                case StepDirection.Right: way = forward.RightTurn; break;
                case StepDirection.Left: way = -forward.RightTurn; break;
                default: return FloorPoint.Zero;
            }
            return way.WithLength(step * FloorPoint.UnitsPerCm);
        }

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s push (whole centimetres, larger steps first), away from the other
        /// fighter (toward them for a grab drawing them in).
        /// </summary>
        private FloorPoint PushStep(Side side)
        {
            int i = (int)side;
            if (_pushLeft[i] == 0 || _pushTicks[i] <= 0) return FloorPoint.Zero;
            int sign = _pushLeft[i] > 0 ? 1 : -1;
            int step = (sign * _pushLeft[i] + _pushTicks[i] - 1) / _pushTicks[i];
            _pushLeft[i] -= sign * step;
            _pushTicks[i]--;

            var away = this[side].Position - this[OtherSide(side)].Position;
            // If they stand on the same spot, One goes toward -X and Two toward +X.
            if (away.IsZero) away = new FloorPoint(side == Side.One ? -1 : 1, 0);
            var push = (sign > 0 ? away : -away).WithLength(step * FloorPoint.UnitsPerCm);
            // Chan's walls: how much of an attack's push the arena's edge cuts off; at wall_min_cut, it hits the wall (once a push).
            if (_pushMove[i] != null && !_walled[i] && Rules.WallMinCut > 0)
            {
                var to = this[side].Position + push;
                _wallCut[i] += (long)Math.Round((to - ClampToArena(to)).Length);
                if (_wallCut[i] >= (long)Rules.WallMinCut * FloorPoint.UnitsPerCm)
                {
                    _walled[i] = true;
                    _wallNow[i] = true;
                }
            }
            return push;
        }

        private static void ApplyClashSide(Fighter f, ClashSide side, FighterState state)
        {
            if (side.MoveCancelled && side.StunFrames > 0) f.Stun(state, side.StunFrames);
        }

        /// <summary>
        /// Lock-on: a fighter who isn't in a move faces the other fighter. An attack takes its aim on the
        /// tick it starts from free, and the whole string keeps that aim: follow-up hits don't turn to
        /// track a target who stepped aside. Turning resumes once the fighter is free (or stunned) again.
        /// </summary>
        private void Aim(Fighter me, Fighter other, MoveInput input)
        {
            if (me.HoldsFacing) return;
            // Lost you (a 纵云梯 over their head): no turning until they find you again. While you are in the air over a fighter
            // who can lose you, they don't track you either.
            // (Landing is settled after the move, so the tick they land counts as still in the air here.)
            bool otherInAir = other.IsAirborne || _airborne[other == One ? 0 : 1];
            if (me.IsBlinded && !me.CanLoseLock)
            {
                // The player blinded (Chan: aim by hand): free, you face the way the stick points; a string keeps its aim as always.
                var way = StickWay(me, other, input);
                bool free = !me.State.IsInMove() || me.MoveFrame == 0 && me.StringHit <= 1;
                if (free && !me.IsRunning && !me.IsStoppingRun && !way.IsZero) me.Facing = way;
                return;
            }
            if (!me.IsLockedOn || me.CanLoseLock && otherInAir) return;
            // Running faces the way it goes; its stop turns it back round by itself (Run).
            if (me.IsRunning || me.IsStoppingRun) return;
            // A dash keeps the lock-on: it has no strike to aim; so does a held guard that can walk (硬气功 Lv2 B), to keep you in its arc.
            // Once a hit of the string connected (FacesOnConnect: the player), the next hits keep turning to face you through their wind-up.
            bool tracking = me.FacesOnConnect && me.StringConnected && me.StringHit > 1 && me.State == FighterState.Startup;
            // Circling round them (罗汉拳's side attack) keeps facing them too, and so does a held ready stance (鹤形拳 1).
            if (me.State.IsInMove() && !me.IsDashing && !me.IsCircling && !me.CanGuardWalk && !me.IsHoldingReady
                && (me.MoveFrame > 0 || me.StringHit > 1) && !tracking) return;
            var target = other.Position - me.Position;
            if (me.IsTurning && !target.IsZero)
            {
                // Found you again: turn round at relock_turn_frames per half turn, not all at once (after a 纵云梯 over its head,
                // noticed by itself, slower: its own JumpTurnFrames).
                double have = Math.Atan2(me.Facing.Z, me.Facing.X), want = Math.Atan2(target.Z, target.X);
                double diff = want - have;
                while (diff > Math.PI) diff -= 2 * Math.PI;
                while (diff < -Math.PI) diff += 2 * Math.PI;
                double step = Math.PI / Math.Max(1, me.TurnFramesNow > 0 ? me.TurnFramesNow : Rules.RelockTurnFrames);
                if (Math.Abs(diff) > step)
                {
                    double a = have + Math.Sign(diff) * step;
                    me.Facing = new FloorPoint(FloorPoint.Round(Math.Cos(a) * 100000), FloorPoint.Round(Math.Sin(a) * 100000));
                    return;
                }
                me.FinishTurning();
            }
            me.Facing = target;
        }

        /// <summary>
        /// Running (Chan, Dec 2026; only a fighter that <see cref="Fighter.CanRun"/>, with run_speed above 0). A quick step whose
        /// direction is still held when its slide ends runs on (its recovery skipped), facing the way it goes and steered by the
        /// stick, at most run_turn degrees a tick, paying run_stamina a second. Let go (or out of stamina, or rooted), it brakes:
        /// run_stop_frames, the first run_stop_slide still sliding; then it settles, turning back to face the opponent (in a
        /// fight) by the stop's last frame. Holding the stick again while it settles walks off at once. Anything else the fighter
        /// starts (a move, a step, a guard) or a hit ends it.
        /// </summary>
        private void Run(Side side, MoveInput input)
        {
            var f = this[side];
            var other = this[OtherSide(side)];
            if (!f.IsRunning && !f.IsStoppingRun)
            {
                if (!f.CanRun || Rules.RunSpeed <= 0 || f.State != FighterState.QuickStep) return;
                if (f.QuickStepFrame < f.QuickStepRules!.MoveFrames || DoubleTap.Cardinal(input) != f.QuickStepDirection) return;
                if (f.IsExhausted || f.IsRooted || f.UsesStamina && f.Stamina <= 0) return;
                var start = StickWay(f, other, input);
                if (start.IsZero) return;
                f.StartRun(start);
                f.Facing = start;
                return;
            }
            if (f.State != FighterState.Idle || f.IsAirborne)
            {
                f.EndRun();
                return;
            }
            if (f.IsRunning)
            {
                if (!input.IsWalking || f.IsExhausted || f.IsRooted)
                {
                    f.StopRunning();
                    return;
                }
                var want = StickWay(f, other, input);
                var way = want.IsZero ? f.RunWay : Turned(f.RunWay, want, Rules.RunTurn * Math.PI / 180);
                f.KeepRunning(way, Rules.RunStamina);
                f.Facing = way;
                return;
            }
            // Stopping: count the frame (the first, 0, was the tick it let go).
            f.AdvanceRunStop(Rules.RunStopFrames);
            if (!f.IsStoppingRun) return;
            if (f.RunStopFrame < Rules.RunStopSlide) return;
            // Settling: a held stick walks off now.
            if (input.IsWalking)
            {
                f.EndRun();
                return;
            }
            // Turning back to the opponent, the same share of what's left each frame, so it faces them on the stop's last frame.
            if (Roaming || !f.IsLockedOn) return;
            var target = other.Position - f.Position;
            if (target.IsZero) return;
            int left = Rules.RunStopFrames - f.RunStopFrame;
            double have = Math.Atan2(f.Facing.Z, f.Facing.X), aim = Math.Atan2(target.Z, target.X);
            double diff = aim - have;
            while (diff > Math.PI) diff -= 2 * Math.PI;
            while (diff < -Math.PI) diff += 2 * Math.PI;
            double a = have + diff / Math.Max(1, left);
            f.Facing = new FloorPoint(FloorPoint.Round(Math.Cos(a) * 100000), FloorPoint.Round(Math.Sin(a) * 100000));
        }

        /// <summary>The way the stick points across the floor for <paramref name="f"/> (as walking reads it), long; zero if not held.</summary>
        private FloorPoint StickWay(Fighter f, Fighter other, MoveInput input)
        {
            if (!input.IsWalking) return FloorPoint.Zero;
            var toward = Forward(f, other);
            double len = toward.Length;
            if (len == 0) return FloorPoint.Zero;
            double fx = toward.X / len, fz = toward.Z / len; // forward
            double rx = -fz, rz = fx;                          // right
            double wx = input.Forward * fx + input.Right * rx, wz = input.Forward * fz + input.Right * rz;
            double wlen = Math.Sqrt(wx * wx + wz * wz);
            return wlen == 0 ? FloorPoint.Zero : new FloorPoint(FloorPoint.Round(wx / wlen * 100000), FloorPoint.Round(wz / wlen * 100000));
        }

        /// <summary><paramref name="from"/> turned toward <paramref name="to"/> by at most <paramref name="most"/> radians, long.</summary>
        private static FloorPoint Turned(FloorPoint from, FloorPoint to, double most)
        {
            if (from.IsZero) return to;
            double have = Math.Atan2(from.Z, from.X), want = Math.Atan2(to.Z, to.X);
            double diff = want - have;
            while (diff > Math.PI) diff -= 2 * Math.PI;
            while (diff < -Math.PI) diff += 2 * Math.PI;
            double a = have + Math.Max(-most, Math.Min(most, diff));
            return new FloorPoint(FloorPoint.Round(Math.Cos(a) * 100000), FloorPoint.Round(Math.Sin(a) * 100000));
        }

        /// <summary>
        /// This tick's run: run_speed along the way it runs (crippled: slower, as walking is); braking, the speed falls away
        /// evenly over run_stop_slide frames (run_speed x run_stop_slide / 2 in all).
        /// </summary>
        private FloorPoint RunStep(Fighter f)
        {
            if (f.RunWay.IsZero) return FloorPoint.Zero;
            double speed = Rules.RunSpeed;
            if (f.IsCrippled) speed = speed * Rules.CrippleWalkPct / 100.0;
            if (f.IsRunning) return f.RunWay.WithLength(speed);
            if (!f.IsStoppingRun || f.RunStopFrame >= Rules.RunStopSlide) return FloorPoint.Zero;
            int slide = Rules.RunStopSlide;
            return f.RunWay.WithLength(speed * (slide - f.RunStopFrame) / (slide + 1));
        }

        /// <summary>
        /// On the first frame of <paramref name="f"/>'s move with lose_lock (罗汉拳's side attack), <paramref name="other"/> (if it can
        /// lose the lock-on and has it) loses them for that many frames, hits included, then turns back round.
        /// </summary>
        private void MoveLoseLock(Fighter f, Fighter other)
        {
            // An attack only: a 瞬身术 dash's lose_lock waits for a just dodge (JustDodge).
            if (!f.State.IsInMove() || f.MoveFrame != 0 || f.Technique!.LoseLockFrames == 0 || f.Technique.ReachCm == 0) return;
            if (!other.CanLoseLock || other.IsDown) return;
            other.LoseLockFor(f.Technique.LoseLockFrames, throughHits: true);
        }

        /// <summary>
        /// This tick's share of <paramref name="side"/>'s circle (<see cref="Technique.CircleCm"/>, Chan's side attack): slid over the
        /// wind-up frames from the first (whole centimetres, larger steps first) round the other fighter, the way it started
        /// (<see cref="Fighter.CircleWay"/>), closing in <see cref="Technique.CircleInCm"/> the same way down to min_distance (or keeping
        /// the distance between them). Knocked out of the move, it stops where it is.
        /// </summary>
        private FloorPoint CircleStep(Side side)
        {
            int i = (int)side;
            var f = this[side];
            if (!f.IsCircling)
            {
                _circleLeft[i] = 0;
                return FloorPoint.Zero;
            }
            var rel = f.Position - this[OtherSide(side)].Position; // from them to this fighter
            double r = rel.Length;
            if (f.MoveFrame == 0)
            {
                _circleLeft[i] = f.Sized(f.Technique!.CircleCm);
                _circleTicks[i] = f.Technique.StartupFrames;
                _circleFrom[i] = r;
                _circleInLeft[i] = f.Sized(f.Technique.CircleInCm);
            }
            if (_circleTicks[i] <= 0 || r == 0) return FloorPoint.Zero;
            int ticks = _circleTicks[i];
            int step = (_circleLeft[i] + ticks - 1) / ticks;
            _circleLeft[i] -= step;
            int closer = (_circleInLeft[i] + ticks - 1) / ticks;
            _circleInLeft[i] -= closer;
            _circleTicks[i]--;
            // Facing them, this fighter's right is the right turn of (them - it): (rel.Z, -rel.X) over r. Each tick turns as far round
            // them as its share of the circle would at the distance it started from (so closing in doesn't turn it further) ...
            double s = (double)step * FloorPoint.UnitsPerCm * f.CircleWay / Math.Max(1, _circleFrom[i] > 0 ? _circleFrom[i] : r);
            double nx = rel.X + rel.Z * s, nz = rel.Z - rel.X * s;
            // ... and closes in this tick's share of circle_in (Chan 2026-12-17: the hit comes from close at their side), stopping at
            // min_distance (never out). Without it, it keeps the distance.
            double to = r - (double)closer * FloorPoint.UnitsPerCm;
            to = Math.Max(to, Math.Min(r, MinApartCm * (double)FloorPoint.UnitsPerCm));
            double k = to / Math.Sqrt(nx * nx + nz * nz);
            return new FloorPoint(FloorPoint.Round(nx * k - rel.X), FloorPoint.Round(nz * k - rel.Z));
        }

        /// <summary>
        /// On the tick <paramref name="stepper"/> starts a left or right quick step, <paramref name="other"/> (if it can lose the lock-on
        /// and has it) loses them for side_step_lose_frames, then turns back round. Forward and back steps don't. Hitting it finds you.
        /// </summary>
        private void SideStepLoseLock(Fighter stepper, Fighter other)
        {
            if (stepper.State != FighterState.QuickStep || stepper.QuickStepFrame != 0) return;
            if (stepper.QuickStepDirection != StepDirection.Left && stepper.QuickStepDirection != StepDirection.Right) return;
            if (!other.CanLoseLock || other.IsDown) return;
            other.LoseLockFor(Rules.SideStepLoseFrames);
        }

        /// <summary>
        /// Which way is "forward" for <paramref name="f"/>: at the other fighter (also while turning back round to them: it knows where
        /// you are, so walking back backs away from you), or the way they face while they've lost you.
        /// </summary>
        private FloorPoint Forward(Fighter f, Fighter other)
        {
            // (The player blinded still steers by the camera, which looks at the other fighter: Aim.)
            if (Roaming || !f.IsLockedOn && !(f.IsBlinded && !f.CanLoseLock)) return f.Facing;
            var toward = other.Position - f.Position;
            return toward.IsZero ? f.Facing : toward;
        }

        /// <summary>
        /// The floor units <paramref name="f"/> walks this tick (zero unless idle and told to walk). In a fight (Chan,
        /// 2026-12-14: the legs of Mixamo's Standing Walk clips) it walks steadily at fight_walk_speed and its walk cycle goes round
        /// by the distance over the stride that way (rules walk_stride, walk_back_stride, walk_right_stride, walk_left_stride; the
        /// keys are made for them), so a planted foot stays put and the body moves only as the legs do. Roaming, or with walk_stride 0, it walks
        /// steadily at walk_speed.
        /// </summary>
        private FloorPoint WalkStep(Fighter f, Fighter other, MoveInput input)
        {
            // Petrified (无相劫指 Lv3 B): no walking at all. A held 硬气功 guard with 硬气功 Lv2 B walks too, slower.
            // Running (and braking out of a run) moves by RunStep instead.
            if (!input.IsWalking || !(f.CanAct || f.CanGuardWalk) || f.IsPetrified || f.IsRunning || f.IsStoppingRun)
            {
                f.StopStepping();
                return FloorPoint.Zero;
            }
            // How fast, as a % of a full walk: tired (the opponents), walking backwards (the opponents walk back slower than
            // you walk forward, so you can catch them), crippled by 无相劫指's movement lock, the stick only part way over.
            double pct = f.IsExhausted && !f.WalksFullSpeedExhausted ? Rules.ExhaustedWalkPct : 100;
            if (input.Forward < 0) pct = pct * f.WalkBackPct / 100.0;
            if (f.WalkPct != 100) pct = pct * f.WalkPct / 100.0;
            if (f.IsCrippled) pct = pct * Rules.CrippleWalkPct / 100.0;
            // 佛心法 Lv3 B: fast walking.
            if (f.IsHasted) pct = pct * Rules.HasteWalkPct / 100.0;
            // 硬气功 Lv2 B: walking behind the guard.
            if (f.CanGuardWalk) pct = pct * Rules.GuardWalkPct / 100.0;
            double tilt = Math.Sqrt((double)input.Forward * input.Forward + (double)input.Right * input.Right);
            pct = pct * Math.Min(tilt, MoveInput.Full) / MoveInput.Full;

            var toward = Forward(f, other);
            double len = toward.Length;
            double fx = toward.X / len, fz = toward.Z / len; // forward
            double rx = -fz, rz = fx;                          // right
            double wx = (input.Forward * fx + input.Right * rx) / tilt, wz = (input.Forward * fz + input.Right * rz) / tilt;
            double units;
            if (Roaming || Rules.WalkStride == 0)
            {
                // Speeds are cm per second, which is exactly floor units per tick.
                f.StopStepping();
                units = Rules.WalkSpeed * pct / 100.0;
            }
            else
            {
                // A bigger body (SizePct) takes longer strides at the same speed, its feet keeping pace.
                double cm = Rules.FightWalkSpeed * pct / 100.0 / Sim.TicksPerSecond;
                f.StepWalk(input.Forward, input.Right, cm,
                    WalkStrideOf(input.Forward, input.Right, f.Sized(Rules.WalkStride), f.Sized(Rules.WalkBackStride),
                    f.Sized(Rules.WalkRightStride), f.Sized(Rules.WalkLeftStride)));
                units = cm * FloorPoint.UnitsPerCm;
            }
            return new FloorPoint(FloorPoint.Round(wx * units), FloorPoint.Round(wz * units));
        }

        /// <summary>
        /// The walk cycle's stride (cm) walking (<paramref name="forward"/>, <paramref name="right"/>), as the pose sheet's walk
        /// keys travel: forward, back, right and left their own (<paramref name="ahead"/>, <paramref name="back"/>,
        /// <paramref name="rightStride"/>, <paramref name="leftStride"/>), a diagonal's keys blending its two neighbours so its feet
        /// travel along it (sqrt 2 x a x s / (a + s)), and between the eight ways the two nearest's travel mixed as the keys are.
        /// </summary>
        public static double WalkStrideOf(int forward, int right, double ahead, double back, double rightStride, double leftStride)
        {
            double degrees = (Math.Atan2(right, forward) * 180 / Math.PI + 360) % 360;
            int a = (int)(degrees / 45) % 8, b = (a + 1) % 8;
            double t = degrees / 45 - Math.Floor(degrees / 45);
            double ax = WayStride(a, ahead, back, rightStride, leftStride), bx = WayStride(b, ahead, back, rightStride, leftStride);
            double ra = a * Math.PI / 4, rb = b * Math.PI / 4;
            double x = ax * Math.Cos(ra) * (1 - t) + bx * Math.Cos(rb) * t, y = ax * Math.Sin(ra) * (1 - t) + bx * Math.Sin(rb) * t;
            return Math.Sqrt(x * x + y * y);
        }

        private static double WayStride(int way, double ahead, double back, double rightStride, double leftStride)
        {
            double along = way == 0 || way == 1 || way == 7 ? ahead : back;
            double side = way <= 4 ? rightStride : leftStride; // 1-3 lean right, 5-7 left
            if (way == 2 || way == 6) return side;
            if (way == 0 || way == 4) return along;
            return Math.Sqrt(2) * along * side / (along + side);
        }

        /// <summary>
        /// Move both fighters by this tick's steps. If that leaves them closer than min_distance (and closer
        /// than they already were), whoever moved gives ground along the line between them, split if both
        /// moved, but never more than they moved this tick; so walking into the other fighter stops you at
        /// min_distance, and walking around them slides you round. The arena edges stop each step first, and again after.
        /// </summary>
        private void Move(FloorPoint stepOne, FloorPoint stepTwo)
        {
            if (stepOne.IsZero && stepTwo.IsZero) return;
            // Roaming: only One moves, through where Two stands, stopped by the arena edges alone.
            if (Roaming)
            {
                One.Position = ClampToArena(One.Position + stepOne);
                return;
            }
            var a0 = One.Position;
            var b0 = Two.Position;
            // The arena edges stop the steps first, so a fighter pinned at the edge can't be walked into (a long 虎形拳 leap).
            var a = ClampToArena(a0 + stepOne);
            var b = ClampToArena(b0 + stepTwo);

            double before = (a0 - b0).Length;
            double after = (a - b).Length;
            double floor = Math.Min(MinApartCm * (double)FloorPoint.UnitsPerCm, before);
            // A fighter in the air (纵云梯) passes over the other: no min_distance until it lands.
            bool flying = One.IsAirborne || Two.IsAirborne;
            if (after < floor && !flying)
            {
                double overlap = floor - after;
                double capOne = (a - a0).Length, capTwo = (b - b0).Length;
                double backOne, backTwo;
                if (capOne > 0 && capTwo > 0)
                {
                    backOne = Math.Min(capOne, overlap / 2);
                    backTwo = Math.Min(capTwo, overlap - backOne);
                    backOne = Math.Min(capOne, overlap - backTwo);
                }
                else
                {
                    backOne = Math.Min(capOne, overlap);
                    backTwo = Math.Min(capTwo, overlap);
                }
                var apart = a - b;
                if (apart.IsZero) apart = a0 - b0;
                if (apart.IsZero) apart = new FloorPoint(-1, 0);
                a = ClampToArena(a + apart.WithLength(backOne));
                b = ClampToArena(b - apart.WithLength(backTwo));
                // A fighter at the arena edge can't give its share: whoever else moved gives the rest (still no more than they moved).
                double gap = floor - (a - b).Length;
                if (gap > 0.5)
                {
                    a = ClampToArena(a + apart.WithLength(Math.Min(gap, Math.Max(0, capOne - backOne))));
                    gap = floor - (a - b).Length;
                    if (gap > 0.5) b = ClampToArena(b - apart.WithLength(Math.Min(gap, Math.Max(0, capTwo - backTwo))));
                }
                // Still too close (both pressed in, one against the edge): cancel a step, or both, so nobody ever ends up inside the other.
                if (floor - (a - b).Length > 0.5)
                {
                    if ((a0 - b).Length >= floor - 0.5) a = a0;
                    else if ((a - b0).Length >= floor - 0.5) b = b0;
                    else { a = a0; b = b0; }
                }
            }

            One.Position = a;
            Two.Position = b;
        }

        private FloorPoint ClampToArena(FloorPoint p)
        {
            int half = _arenaWidth * FloorPoint.UnitsPerCm / 2;
            return new FloorPoint(Clamp(p.X, -half, half), Clamp(p.Z, -half, half));
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
