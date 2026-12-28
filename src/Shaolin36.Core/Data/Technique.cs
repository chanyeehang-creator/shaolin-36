using System;
using System.Collections.Generic;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// One row of the technique sheet. Frames are sim ticks (see <see cref="Sim"/>).
    ///
    /// Timeline of a technique, frame index starting at 0:
    /// <code>
    ///   [ startup ........ ][ active ][ recovery ...... ]
    ///          [ clash window ]   ← the last ClashWindowFrames frames of startup
    ///          [perfect]          ← the first PerfectClashFrames of that window
    /// </code>
    /// For a 化劲 parry the active frames are the parry window: EarlyBlockFrames of plain block first,
    /// then PerfectParryFrames of perfect parry, then plain block to the end of the window.
    ///
    /// Empowered version (optional, <see cref="EmpowerQi"/> above 0): if the fighter has at least
    /// EmpowerQi Qi when the technique starts, it spends that Qi and the move is empowered: its hit
    /// deals <see cref="EmpowerDamagePct"/> of its damage and, with <see cref="EmpowerArmor"/>, it has
    /// hyper armor through its startup and active frames. A move with a <see cref="QiCost"/> instead of an EmpowerQi is always
    /// empowered (<see cref="AlwaysEmpowered"/>).
    /// </summary>
    public sealed class Technique
    {
        public Technique(
            string id,
            string name,
            Category category,
            Weight weight,
            bool isWeapon,
            int startupFrames,
            int activeFrames,
            int recoveryFrames,
            int clashWindowFrames,
            int perfectClashFrames,
            int staminaCost,
            int qiCost,
            int damage,
            bool clashable,
            int hitstunFrames = 0,
            int reachCm = 0,
            string next = "",
            int chainWindowFrames = 0,
            int perfectParryFrames = 0,
            int empowerQi = 0,
            int empowerDamagePct = 100,
            bool empowerArmor = false,
            int knockbackCm = 0,
            int hitAngle = FullCircle,
            int advanceCm = 0,
            int dashCm = 0,
            int invincibleFrames = 0,
            bool canEscape = false,
            int sealFrames = 0,
            int heal = 0,
            int lungeCm = 0,
            int holdFrames = 0,
            bool knockdown = false,
            bool hitsDown = false,
            int earlyBlockFrames = 0,
            int hitRecoveryFrames = 0,
            bool jump = false,
            int crippleFrames = 0,
            bool autoChain = false,
            bool guard = false,
            int grabHits = 0,
            int buffFrames = 0,
            int buffDamagePct = 100,
            bool lungeStops = false,
            int recoveryAdvanceCm = 0,
            bool evadeCancel = false,
            int holdDistanceCm = 0,
            int breakFrames = 0,
            int holdDragCm = 0,
            int dragFrom = 0,
            int dodgeWindowPct = 100,
            string doubleJump = "",
            string diveKick = "",
            bool air = false,
            int chainNumber = 0,
            bool dodgeCancel = false,
            IReadOnlyList<HitHeight>? heights = null,
            bool dizzy = false,
            bool sweep = false,
            string charge = "",
            int chargeFrames = 0,
            int chargeAt = 0,
            int chainAt = 0,
            bool headLock = false,
            int gripHand = 0,
            int grippedArm = 0,
            int handoverHand = 0,
            int handoverFromPct = 0,
            int handoverToPct = 0,
            int dashFrom = 0,
            IReadOnlyList<HitSide>? sides = null,
            int stun = -1,
            string upgradeOf = "",
            string forward = "",
            string sideways = "",
            int circleCm = 0,
            int loseLockFrames = 0,
            int circleInCm = 0,
            bool ready = false,
            int hopCm = 0,
            int hopFrom = 0,
            IReadOnlyList<string>? mixOf = null,
            int qiGainPct = 100,
            int dodgeCancelFrom = 0,
            string back = "",
            int strikeGuardAngle = 0,
            bool fallForward = false,
            bool enemyOnly = false,
            int advanceFrames = 0,
            int recoveryAdvanceFrames = 0,
            bool blockTouch = false,
            int nextStartupPct = 100)
        {
            NextStartupPct = nextStartupPct;
            BlockTouch = blockTouch;
            AdvanceFramesOnSheet = advanceFrames;
            RecoveryAdvanceFramesOnSheet = recoveryAdvanceFrames;
            EnemyOnly = enemyOnly;
            Back = back ?? "";
            StrikeGuardAngle = strikeGuardAngle;
            FallForward = fallForward;
            _cosHalfGuard = System.Math.Round(System.Math.Cos(strikeGuardAngle * System.Math.PI / 360.0), 6);
            DodgeCancelFromPct = dodgeCancelFrom;
            MixOf = mixOf == null || mixOf.Count == 0 ? System.Array.Empty<string>() : new List<string>(mixOf).ToArray();
            QiGainPct = qiGainPct;
            StunOnSheet = stun < 0 ? -1 : stun;
            UpgradeOf = upgradeOf ?? "";
            Forward = forward ?? "";
            Sideways = sideways ?? "";
            CircleCm = circleCm;
            LoseLockFrames = loseLockFrames;
            CircleInCm = circleInCm;
            Ready = ready;
            HopCm = hopCm;
            HopFromFrame = hopFrom;
            _sides = sides == null || sides.Count == 0 ? NoSides : new List<HitSide>(sides).ToArray();
            DashFromFrame = dashFrom;
            HandoverHand = handoverHand;
            HandoverFromPct = handoverFromPct;
            HandoverToPct = handoverToPct;
            _chargeAt = chargeAt;
            ChainAt = chainAt;
            HeadLock = headLock;
            GripHand = gripHand;
            GrippedArm = grippedArm;
            Dizzy = dizzy;
            Sweep = sweep;
            Charge = charge ?? "";
            ChargeFrames = chargeFrames;
            _heights = heights == null || heights.Count == 0 ? NoHeights : new List<HitHeight>(heights).ToArray();
            ChainNumber = chainNumber;
            DodgeCancel = dodgeCancel;
            DoubleJump = doubleJump ?? "";
            DiveKick = diveKick ?? "";
            Air = air;
            DodgeWindowPct = dodgeWindowPct;
            HoldDragCm = holdDragCm;
            DragFrom = dragFrom;
            EvadeCancel = evadeCancel;
            HoldDistanceCm = holdDistanceCm;
            BreakFrames = breakFrames;
            LungeStops = lungeStops;
            RecoveryAdvanceCm = recoveryAdvanceCm;
            Jump = jump;
            CrippleFrames = crippleFrames;
            AutoChain = autoChain;
            Guard = guard;
            GrabHits = grabHits;
            BuffFrames = buffFrames;
            BuffDamagePct = buffDamagePct;
            EarlyBlockFrames = earlyBlockFrames;
            HitRecoveryFrames = hitRecoveryFrames;
            Knockdown = knockdown;
            _hitsDown = hitsDown;
            HoldFrames = holdFrames;
            LungeCm = lungeCm;
            SealFrames = sealFrames;
            Heal = heal;
            CanEscape = canEscape;
            DashCm = dashCm;
            InvincibleFrames = invincibleFrames;
            KnockbackCm = knockbackCm;
            AdvanceCm = advanceCm;
            HitAngle = hitAngle;
            // Worked out once from whole degrees and rounded to 1/1,000,000, so the arc is the same on every machine.
            _cosHalfAngle = System.Math.Round(System.Math.Cos(hitAngle * System.Math.PI / 360.0), 6);
            EmpowerQi = empowerQi;
            EmpowerDamagePct = empowerDamagePct;
            EmpowerArmor = empowerArmor;
            Id = id;
            Name = name;
            Category = category;
            Weight = weight;
            IsWeapon = isWeapon;
            StartupFrames = startupFrames;
            ActiveFrames = activeFrames;
            RecoveryFrames = recoveryFrames;
            ClashWindowFrames = clashWindowFrames;
            PerfectClashFrames = perfectClashFrames;
            StaminaCost = staminaCost;
            QiCost = qiCost;
            Damage = damage;
            Clashable = clashable;
            HitstunFrames = hitstunFrames;
            ReachCm = reachCm;
            Next = next;
            ChainWindowFrames = chainWindowFrames;
            PerfectParryFrames = perfectParryFrames;
        }

        public string Id { get; }
        public string Name { get; }
        public Category Category { get; }
        public Weight Weight { get; }
        public bool IsWeapon { get; }
        public int StartupFrames { get; }
        public int ActiveFrames { get; }
        public int RecoveryFrames { get; }
        public int ClashWindowFrames { get; }
        public int PerfectClashFrames { get; }
        public int StaminaCost { get; }
        public int QiCost { get; }
        public int Damage { get; }

        /// <summary>False for 擒拿 grabs, unblockable moves and 点穴 Qi strikes.</summary>
        public bool Clashable { get; }

        /// <summary>How long the defender is frozen after this hit lands, counted from the hit frame.</summary>
        public int HitstunFrames { get; }

        /// <summary>How far the hit reaches, in whole centimetres.</summary>
        public int ReachCm { get; }

        /// <summary>Id of the next hit in the string, or empty if this hit ends it.</summary>
        public string Next { get; }

        /// <summary>The first N recovery frames in which pressing again starts <see cref="Next"/>.</summary>
        public int ChainWindowFrames { get; }

        /// <summary>化劲 only: N active frames that count as a perfect parry, right after the <see cref="EarlyBlockFrames"/>.</summary>
        public int PerfectParryFrames { get; }

        /// <summary>
        /// 化劲 only: the first N active frames are a plain block, before the perfect parry starts. Leeway for a parry
        /// pressed a little early: it still blocks. 0 = the window opens straight into the perfect parry.
        /// </summary>
        public int EarlyBlockFrames { get; }

        /// <summary>
        /// If above 0: once this move's hit lands (damage, not blocked, parried or dodged), the attacker can act again
        /// this many frames later, cutting the rest of the move short. A miss keeps the full recovery.
        /// 0 = the recovery is the same either way.
        /// </summary>
        public int HitRecoveryFrames { get; }

        /// <summary>Qi needed (and spent) for the empowered version when the move starts; 0 means it has none.</summary>
        public int EmpowerQi { get; }

        /// <summary>Damage of the empowered version as a percentage of <see cref="Damage"/> (200 = double).</summary>
        public int EmpowerDamagePct { get; }

        /// <summary>True if the empowered version has hyper armor: hits still deal damage but don't interrupt it.</summary>
        public bool EmpowerArmor { get; }

        /// <summary>How far a landed hit pushes the defender back, in whole centimetres (slid over knockback_frames).</summary>
        public int KnockbackCm { get; }

        /// <summary>
        /// How far the attacker steps forward during the move, in whole centimetres: along the aim, slid over the
        /// startup frames so the step is done as the hit comes out. The step stops at min_distance like walking.
        /// </summary>
        public int AdvanceCm { get; }

        /// <summary>
        /// The last frames of the wind-up the <see cref="AdvanceCm"/> step takes (Chan, 2026-12-26: a fighter moves only in the
        /// wind-up and stands still through the hit and the recovery): a quick step into the blow, over as it comes out, instead
        /// of a creep through a long wind-up. techniques.csv advance_frames; empty (0 here) = the whole wind-up.
        /// </summary>
        public int AdvanceFramesOnSheet { get; }

        /// <summary>Frames the <see cref="AdvanceCm"/> step slides over (<see cref="AdvanceFramesOnSheet"/>, at most the wind-up).</summary>
        public int AdvanceFrames => AdvanceFramesOnSheet <= 0 ? StartupFrames : Math.Min(AdvanceFramesOnSheet, StartupFrames);

        /// <summary>
        /// 轻功 dash: how far the move carries the fighter, in whole centimetres, slid over its startup and active
        /// frames. The way it goes is the stick held on the tick it starts (relative to the lock-on), or straight at
        /// the other fighter when no direction is held. 0 = not a dash.
        /// </summary>
        public int DashCm { get; }

        /// <summary>Invincible frames: for the first N frames of the move, strikes pass through the fighter. 0 = none.</summary>
        public int InvincibleFrames { get; }

        public bool IsDash => DashCm > 0;

        /// <summary>
        /// True if this move can be started while in hitstun, to get out of a combo (the default 轻功 dash). It is the
        /// only kind of move that can: everything else waits for the hitstun to end.
        /// </summary>
        public bool CanEscape { get; }

        /// <summary>
        /// 点穴: when this hit lands, the defender can't start 外功 (waigong) techniques for this many frames, counted
        /// from the hit frame (0 = no seal). A blocked, parried or dodged hit seals nothing.
        /// </summary>
        public int SealFrames { get; }

        /// <summary>
        /// 炼气: HP restored when the move finishes its active frames (the channel), never above max HP (0 = no heal).
        /// Interrupted before then, it heals nothing and the Qi it cost is gone.
        /// </summary>
        public int Heal { get; }

        public bool IsHeal => Heal > 0;

        /// <summary>
        /// Lunge: how far the attacker's body surges forward along its aim as the hit comes out, in whole centimetres,
        /// slid over the active frames (the hitbox goes with the body, so it connects farther out). Unlike
        /// <see cref="AdvanceCm"/> (a step during the wind-up) it starts on the first active frame: wind-up, then lunge and hit.
        /// Stops at min_distance like walking. 0 = no lunge.
        /// </summary>
        public int LungeCm { get; }

        /// <summary>
        /// True: the lunge stops where its hit connects (landed, blocked, parried or clashed), like a pounce landing on its
        /// target, instead of carrying on after a fighter it knocked back. So the gap after the hit is the same however
        /// early in the lunge it connected (虎形拳 1: its roll always has the knockback's room to travel). A dodged hit
        /// carries on. Needs <see cref="LungeCm"/>.
        /// </summary>
        public bool LungeStops { get; }

        /// <summary>
        /// Early just dodge: how much of the wind-up, counted back from the hit, a 瞬身术 dash started inside this strike's reach
        /// wedge counts as a just dodge, in percent (100 = the whole wind-up, 50 = its last half, 0 = only the hit frames). The
        /// hit frames always count. Grabs never give a just dodge, whatever this says. See <see cref="InDodgeWindow"/>.
        /// </summary>
        public int DodgeWindowPct { get; }

        /// <summary>Frames at the end of the wind-up in the early just dodge window (<see cref="DodgeWindowPct"/>, rounded).</summary>
        public int DodgeWindowFrames => (StartupFrames * DodgeWindowPct + 50) / 100;

        /// <summary>
        /// True if a 瞬身术 dash started on frame <paramref name="moveFrame"/> of this move, inside its reach wedge, is a just
        /// dodge at once (Chan): the last <see cref="DodgeWindowFrames"/> of the wind-up and the hit frames. Never for a grab or
        /// for a move that doesn't hit. <paramref name="windowPct"/>: the dodger's 睿眼看破 (窍门) stretches the wind-up part, at
        /// most to the whole wind-up.
        /// </summary>
        public bool InDodgeWindow(int moveFrame, int windowPct = 100) =>
            !IsGrab && ReachCm > 0 && moveFrame >= StartupFrames - Math.Min(StartupFrames, Stretch(DodgeWindowFrames, windowPct))
            && moveFrame < StartupFrames + ActiveFrames;

        /// <summary><paramref name="frames"/> times <paramref name="pct"/> / 100, rounded half up (睿眼看破's longer windows).</summary>
        public static int Stretch(int frames, int pct) => pct == 100 ? frames : (frames * pct + 50) / 100;

        /// <summary>
        /// True: a quick step or a 轻功 move (a dash or a 纵云梯 jump) can cut its recovery short, so you can get away while it
        /// holds its finish (Chan: 无相劫指 hit 1). Another attack still has to wait for the recovery to end; the string's
        /// next hit chains in its chain window as usual.
        /// </summary>
        public bool EvadeCancel { get; }

        /// <summary>
        /// How far the attacker carries on forward along its aim during the recovery, in whole centimetres, slid over the
        /// recovery frames from the first (虎形拳 1: the forward roll after the pounce, when hit 2 doesn't follow). Stops at
        /// min_distance like walking, and stops when the move ends early: chained into the next hit, knocked out of it, or cut
        /// short by <see cref="HitRecoveryFrames"/>. <see cref="StringReachFrom"/> counts only the part slid before the next hit
        /// can start (<see cref="RecoveryAdvanceBeforeChainCm"/>): none if it chains at once, most of it with a late
        /// <see cref="ChainAt"/> (虎形拳 1's roll, Chan 2026-12-10). 0 = stands still.
        /// </summary>
        public int RecoveryAdvanceCm { get; }

        /// <summary>
        /// The first frames of the recovery the <see cref="RecoveryAdvanceCm"/> takes, slowing to a stop (Chan, 2026-12-26: 鹤形拳's
        /// jumping kick carries on over its landing); techniques.csv recovery_advance_frames. Empty (0) = the whole recovery at one
        /// speed (虎形拳 1's roll).
        /// </summary>
        public int RecoveryAdvanceFramesOnSheet { get; }

        /// <summary>Whole cm of the <see cref="RecoveryAdvanceCm"/> slid once <paramref name="done"/> recovery frames have passed, at <paramref name="cm"/> in all.</summary>
        public int RecoveryAdvancedCm(int cm, int done)
        {
            if (done <= 0 || cm <= 0) return 0;
            if (RecoveryAdvanceFramesOnSheet > 0)
            {
                // Slowing evenly: what is left falls as the square of the frames left.
                int n = Math.Min(RecoveryAdvanceFramesOnSheet, RecoveryFrames), left = Math.Max(0, n - done);
                return cm - (int)((long)cm * left * left / ((long)n * n));
            }
            int rest = cm;
            for (int ticks = RecoveryFrames; done > 0 && ticks > 0 && rest > 0; done--, ticks--) rest -= (rest + ticks - 1) / ticks;
            return cm - rest;
        }

        /// <summary>
        /// Centimetres of the <see cref="RecoveryAdvanceCm"/> slid before the next hit can start: the first
        /// <see cref="ChainAt"/> recovery frames' shares (whole centimetres, larger steps first, as the duel slides it).
        /// </summary>
        public int RecoveryAdvanceBeforeChainCm => RecoveryAdvancedCm(RecoveryAdvanceCm, ChainAt);

        /// <summary>
        /// 擒拿 grab: how long the attacker holds the defender once the grab catches them, in frames, before the throw
        /// lands its damage, hitstun and knockback. 0 = not a grab. A grab can't be parried or clashed, goes through
        /// hyper armor, and catches a fighter in hitstun too (Chan: a grab chained in a combo), but ends the chain. While holding, the attacker's
        /// move is paused on the frame it caught, so the hold adds to the move's length.
        /// </summary>
        public int HoldFrames { get; }

        public bool IsGrab => HoldFrames > 0;

        /// <summary>
        /// 擒拿 grab: once it catches, the held fighter is drawn to this many centimetres from the grabber (centre to
        /// centre, over knockback_frames), so the two figures' hands meet the same way wherever it caught them (Chan:
        /// 小擒拿手's wrist lock). Never closer than min_distance. 0 = they stay where they were caught.
        /// </summary>
        public int HoldDistanceCm { get; }

        /// <summary>
        /// 擒拿 grab: frames from the catch in which the held fighter can still break out with a grab of their own; after
        /// them it's too late. 0 = the whole hold (Chan: 小擒拿手 can be broken any time before its kick). A multi-strike grab (龙爪手) has its own
        /// rule instead: before its last strike.
        /// </summary>
        public int BreakFrames { get; }

        /// <summary>
        /// 擒拿 grab: once the lock is set (<see cref="DragFrom"/> frames into the hold), the grabber drags the held fighter down
        /// and back, sliding back this many centimetres over the rest of the hold (Chan: 小擒拿手's 下蹲回拉, their arm pulled out
        /// straight). The held fighter stays where it is, so they end this much further apart. 0 = no drag.
        /// </summary>
        public int HoldDragCm { get; }

        /// <summary>
        /// 擒拿 grab with a <see cref="HoldDragCm"/>: the frame of the hold the lock sets and the drag starts (小擒拿手: 21). The
        /// held fighter can still break out after it, until <see cref="BreakFrames"/> runs out (Chan: all the hold, up to the kick).
        /// </summary>
        public int DragFrom { get; }

        /// <summary>
        /// True if a landed hit (or a grab's throw) knocks the defender down (<see cref="Fighters.FighterState.KnockedDown"/>)
        /// instead of putting them in hitstun. Hyper armor still holds its ground.
        /// </summary>
        public bool Knockdown { get; }

        /// <summary>
        /// Chan's dizzy (狮吼功): a landed hit on a fighter with no poise left leaves them <see cref="Fighters.FighterState.Dizzy"/>
        /// for the rules' dizzy_frames instead of hitstun. Not through a block, hyper armor or poise, and not on the KO hit.
        /// </summary>
        public bool Dizzy { get; }

        /// <summary>
        /// Chan's sweep (扫堂腿's charged kick): a landed hit takes the defender's legs from under them, whatever their poise, and they
        /// fall face up (knocked down, <see cref="Fighters.Fighter.Swept"/>). Not through a block or hyper armor, and not on the KO hit.
        /// Only a 下路 hit sweeps.
        /// </summary>
        public bool Sweep { get; }

        /// <summary>
        /// Chan's groin jab (鹤形拳 Lv4 B, 2026-12-24): a landed hit doubles the defender over, whatever their poise, and they fall
        /// forward, face down (knocked down, <see cref="Fighters.Fighter.FaceDown"/>). Not through a block or hyper armor, and not
        /// on the KO hit. Only a 下路 hit does.
        /// </summary>
        public bool FallForward { get; }

        /// <summary>
        /// Chan's stun gauge (Dec 2026): the stun a landed hit takes from an enemy's gauge, from the sheet's stun cell; -1 (empty) =
        /// by its weight (<see cref="Rules.StunOf"/>: stun_light, stun_medium, stun_heavy, stun_energy).
        /// </summary>
        public int StunOnSheet { get; }

        /// <summary>
        /// Chan's 罗汉拳 rework (Dec 2026): the move on the button whose skill levels add this hit (techniques.csv upgrade_of), or ""
        /// for a move of its own. Such a hit is never learnt or put on a button: a level links it in (upgrades.csv next=, charge=,
        /// forward=, sideways=), and the move's levels change it like the rest of its string (<see cref="TechniqueBook.HitsOf"/>).
        /// </summary>
        public string UpgradeOf { get; }

        /// <summary>
        /// A finisher two moves share (Chan, 2026-12-23, 虎鹤双形): the two moves on buttons (techniques.csv mix_of) that make it.
        /// Chaining from any hit of one straight into the other's button, either way round, plays this row instead of the other
        /// move's next hit in line (<see cref="Fighters.Fighter.ChainInto"/>). Empty for every other hit.
        /// </summary>
        public IReadOnlyList<string> MixOf { get; }

        /// <summary>True for the first hit of a finisher two moves share (<see cref="MixOf"/>): never on a button.</summary>
        public bool IsMix => MixOf.Count > 0;

        /// <summary>
        /// This move's own % of the recovery that must pass before a dodge cancel (techniques.csv dodge_cancel_from), or 0 for
        /// rules dodge_cancel_pct (Chan, 2026-12-23: 虎鹤双形's last hit, only near its end).
        /// </summary>
        public int DodgeCancelFromPct { get; }

        /// <summary>The Qi its landed hit gives, as a % of rules qi_per_hit (techniques.csv qi_gain_pct; 100 = as usual).</summary>
        public int QiGainPct { get; }

        /// <summary>
        /// A block that moves (通背拳 1a, Chan 2026-12-28; techniques.csv block_touch): it guards from the press to its last active frame (not the
        /// recovery), and its hit does nothing at all unless it meets a wind-up in the frames of a perfect clash.
        /// </summary>
        public bool BlockTouch { get; }

        /// <summary>
        /// The wind-up of <see cref="Next"/> when it is chained straight from this hit, as a % of its own (techniques.csv
        /// next_startup_pct; 100 = as usual). 通背拳 1a (Chan, 2026-12-28): hit 2 comes out quicker after the block, and only then.
        /// </summary>
        public int NextStartupPct { get; }

        /// <summary>
        /// A generic punch, kick or headbutt only enemies throw (Chan, 2026-12-25; techniques.csv enemy_only): never learnt or offered.
        /// An enemy's strings are rolled from these (<see cref="Runs.EnemyStrings"/>).
        /// </summary>
        public bool EnemyOnly { get; }

        /// <summary>True for a hit only a skill level adds (<see cref="UpgradeOf"/>).</summary>
        public bool IsUpgradeHit => UpgradeOf.Length > 0;

        /// <summary>
        /// 罗汉拳 Lv3 A (Chan): the hit this one becomes when it starts from a press with the stick held toward the opponent, or "".
        /// Only a skill level sets it (upgrades.csv forward=).
        /// </summary>
        public string Forward { get; }

        /// <summary>
        /// 罗汉拳 Lv3 B (Chan): the hit this one becomes when it starts from a press with the stick held to the left or right, or "".
        /// Only a skill level sets it (upgrades.csv sideways=).
        /// </summary>
        public string Sideways { get; }

        /// <summary>
        /// The hit a press with the stick held away from the opponent starts instead of this one (鹤形拳 Lv1 A, Chan 2026-12-24), or
        /// "" for none. Set by a skill level's back link, like <see cref="Forward"/>.
        /// </summary>
        public string Back { get; }

        /// <summary>
        /// Chan's side attack (罗汉拳 Lv3 B): centimetres the fighter circles round the other fighter over the wind-up, to the side the
        /// stick was held (techniques.csv circle; 0 = none), still facing them: measured at the distance it started from, so the turn
        /// round them is the same however far it closes in (<see cref="CircleInCm"/>).
        /// </summary>
        public int CircleCm { get; }

        /// <summary>
        /// Chan's side attack (2026-12-17): centimetres the circle closes in toward them over the wind-up, a share each frame (larger
        /// first) as it goes round, stopping at min_distance (techniques.csv circle_in; 0 = it keeps the distance it started at), so
        /// the hit comes from close at their side.
        /// </summary>
        public int CircleInCm { get; }

        /// <summary>
        /// A ready stance (techniques.csv ready; Chan 2026-12-17, 鹤形拳 1): no hit; it plays its startup into the stance and holds
        /// there, on its first recovery frame, until its button is pressed again (its next hit), a quick step or a 轻功 move takes
        /// you out of it (evade_cancel), or a hit interrupts it. It carries no chain number, so nothing chains from it but its own
        /// next hit, and it turns to keep facing them while held.
        /// </summary>
        public bool Ready { get; }

        /// <summary>
        /// Look only (techniques.csv hop; Chan 2026-12-17, 鹤形拳's jumping kick): how high in cm the body leaps off the floor. It
        /// leaves the floor on startup frame <see cref="HopFromFrame"/>, peaks halfway and is down again on the first recovery
        /// frame, in an arc. 0 = it stays on the floor. Hits ignore it: it is no 纵云梯, and low attacks still reach.
        /// </summary>
        public int HopCm { get; }

        /// <summary>The frame of the move its <see cref="HopCm"/> leap leaves the floor on (techniques.csv hop_from; 0 = the press).</summary>
        public int HopFromFrame { get; }

        /// <summary>
        /// Frames the other fighter loses you for (techniques.csv lose_lock; 0 = none): an attack's from its first frame (罗汉拳's side
        /// attack); a 瞬身术 dash's after it touches down, when it just-dodged their strike (Chan 2026-12-17: the perfect dodge). One who can lose you (an
        /// enemy) keeps facing where you were for the whole time, this move's own hits and yours after it too (Chan: like 纵云梯,
        /// it loses track of you for a moment), then turns back round at relock_turn_frames.
        /// </summary>
        public int LoseLockFrames { get; }

        /// <summary>
        /// The charged version of this hit (扫堂腿, Chan), or "" for none: still holding the button on this hit's wind-up frame
        /// <see cref="ChargeAt"/> (never let go since the press) turns the move into that one, from its first frame. Letting go
        /// during its <see cref="ChargeFrames"/> drops back to this hit, on frame <see cref="ChargeAt"/>, so the rest of the
        /// wind-up plays out and a short hold never strikes sooner than a tap.
        /// </summary>
        public string Charge { get; }

        private readonly int _chargeAt;

        /// <summary>
        /// A hit with a <see cref="Charge"/>: the frame of its wind-up on which a button held since the press turns it into the
        /// charged hit (techniques.csv charge_at; empty = <see cref="StartupFrames"/>, the end of the wind-up). 扫堂腿 1 (Chan):
        /// the charge starts from the crouch, before the tap flows into the kick. 0 for a hit with no charge.
        /// </summary>
        public int ChargeAt => !HasCharge ? 0 : _chargeAt > 0 ? _chargeAt : StartupFrames;

        /// <summary>The charge_at cell as the sheet gave it (0 = empty).</summary>
        public int ChargeAtOnSheet => _chargeAt;

        /// <summary>
        /// Chan (扫堂腿 1): the hit plays out this many recovery frames before anything chains from it (techniques.csv chain_at;
        /// 0 = at once). An attack pressed from its first hit frame on is kept until then; pressed later in the chain window, the
        /// next hit starts at once as usual.
        /// </summary>
        public int ChainAt { get; }

        /// <summary>
        /// Look only (Chan, 2026-12-08: 扫堂腿 for now): through the move the head turns to look at the opponent, unless they are
        /// behind (rules.csv head_lock_turn, head_lock_behind). The game turns the head; the pose sheet is unchanged.
        /// </summary>
        public bool HeadLock { get; }

        /// <summary>
        /// Look only (Chan, 2026-12-10, 小擒拿手): a grab that holds the opponent by the forearm. Through the hold, the held
        /// fighter's <see cref="GrippedArm"/> reaches so its forearm lies in the grabber's <see cref="GripHand"/>, and when it
        /// can't reach, the held fighter is drawn toward the grip. +1 = the right hand or arm, -1 = the left, 0 = no grip
        /// (a grab by the collar, 龙爪手). techniques.csv grip, "r>l": the grabber's right hand holds the held fighter's left forearm.
        /// </summary>
        public int GripHand { get; }

        /// <summary>The held fighter's arm that <see cref="GripHand"/> holds (+1 right, -1 left, 0 none).</summary>
        public int GrippedArm { get; }

        /// <summary>True if the grab holds the opponent by a forearm (<see cref="GripHand"/>).</summary>
        public bool HasGrip => GripHand != 0 && GrippedArm != 0;

        /// <summary>
        /// Look only (Chan, 2026-12-10, 小擒拿手): the hand the grip passes to during the hold (+1 right, -1 left, 0 = it stays in
        /// <see cref="GripHand"/>). techniques.csv grip "r>l;l@15-37": from 15% of the hold (the hold@15 key) the held forearm
        /// goes to the grabber's left hand, there by 37% (hold@37), and stays until the hold ends. "l@15" passes it at once.
        /// </summary>
        public int HandoverHand { get; }

        /// <summary>The percent of the hold the handover starts at (see <see cref="HandoverHand"/>).</summary>
        public int HandoverFromPct { get; }

        /// <summary>The percent of the hold the handover is done by (see <see cref="HandoverHand"/>).</summary>
        public int HandoverToPct { get; }

        /// <summary>True if holding the button through this hit's wind-up charges it (see <see cref="Charge"/>).</summary>
        public bool HasCharge => Charge.Length > 0;

        /// <summary>
        /// A charged hit (some move's <see cref="Charge"/>): the first frames of its wind-up that are the charge (the tension). Let go
        /// of the button during them and the move drops back to the hit it was charged from; after them it's committed. 0 for others.
        /// </summary>
        public int ChargeFrames { get; }

        private readonly bool _hitsDown;
        private readonly HitHeight[] _heights;
        private static readonly HitHeight[] NoHeights = new HitHeight[0];

        /// <summary>
        /// True if this strike can hit a fighter lying knocked down (damage only: they stay down, see rules down_hits_max): every
        /// 下路 strike (Chan), and any move with 'hits_down' true on the sheet. Never a grab.
        /// </summary>
        public bool HitsDown => !IsGrab && (_hitsDown || Height == HitHeight.Low);

        /// <summary>The sheet's own 'hits_down' (a move that isn't 下路 but still hits a downed fighter).</summary>
        public bool HitsDownOnSheet => _hitsDown;

        /// <summary>
        /// Where the hit lands (Chan's 上路 / 中路 / 下路; the sheet's 'height'). A multi-strike grab (龙爪手) has one per strike
        /// (<see cref="HeightOfStrike"/>); this is the first. 中路 if the sheet gives none.
        /// </summary>
        public HitHeight Height => _heights.Length == 0 ? HitHeight.Mid : _heights[0];

        /// <summary>True if the sheet gives this move a 'height'.</summary>
        public bool HasHeight => _heights.Length > 0;

        /// <summary>Every height the sheet gives, in order (one, or one per strike of a multi-strike grab).</summary>
        public IReadOnlyList<HitHeight> Heights => _heights;

        /// <summary>
        /// Where strike <paramref name="n"/> (0 = the first) of a multi-strike grab lands: its own height on the sheet, or the
        /// last one given (one height covers them all).
        /// </summary>
        private static readonly HitSide[] NoSides = new HitSide[0];
        private readonly HitSide[] _sides;

        /// <summary>
        /// Which of the attacker's hands or feet the hit comes from (Chan's sides, techniques.csv side; look only: the reaction
        /// turns away from it). <see cref="HitSide.Middle"/> if none is given.
        /// </summary>
        public HitSide Side => _sides.Length == 0 ? HitSide.Middle : _sides[0];

        /// <summary>The side of a multi-strike grab's strike <paramref name="n"/> (0 = the first); the one side for all if it gives one.</summary>
        public HitSide SideOfStrike(int n) =>
            _sides.Length == 0 ? HitSide.Middle : _sides[Math.Min(Math.Max(n, 0), _sides.Length - 1)];

        public HitHeight HeightOfStrike(int n) =>
            _heights.Length == 0 ? HitHeight.Mid : _heights[Math.Min(Math.Max(n, 0), _heights.Length - 1)];

        /// <summary>
        /// 轻功 jump (纵云梯): a dash that leaps. While it slides (its startup and active frames) the fighter is in the air:
        /// it passes over the other fighter (no min_distance) and so can land behind them. Steered (Chan): it only travels
        /// on frames the stick is held, its <see cref="DashCm"/> for a whole jump with the stick held all the way, the way the
        /// stick was first held, fixed on the floor from then on (it doesn't curve round the lock-on); no direction is straight
        /// up. The button held to the top gives the full height; let go sooner for a lower jump that lands sooner (rules
        /// jump_cut_gravity_pct). Its invincible frames never give a just dodge.
        /// </summary>
        public bool Jump { get; }

        public bool IsJump => Jump && DashCm > 0;

        /// <summary>
        /// A 纵云梯 jump: the id of its double jump, the move a fresh tap of its button in the air starts once 纵云梯 Lv3 A
        /// (<see cref="LevelEffects.DoubleJump"/>) is taken. Empty for none.
        /// </summary>
        public string DoubleJump { get; }

        /// <summary>
        /// A 纵云梯 jump: the id of its dive kick, the move a fresh tap of its button in the air starts once 纵云梯 Lv3 B
        /// (<see cref="LevelEffects.DiveKick"/>) is taken. Empty for none.
        /// </summary>
        public string DiveKick { get; }

        /// <summary>
        /// Starts only in the air, out of its jump (a double jump, or a dive kick): never on a button, never learnt on its own.
        /// A double jump (also a jump) is a second, smaller arc from where it started (rules double_jump_pct); a dive kick drops
        /// straight down over its startup frames, lands on its first active frame with an energy wave (rules wave_*), and
        /// recovers.
        /// </summary>
        public bool Air { get; }

        /// <summary>The ids of the moves this one leads to: its string's next hit, its charged version, its double jump and its dive kick (if any).</summary>
        public IEnumerable<string> FollowUps
        {
            get
            {
                if (HasNext) yield return Next;
                if (HasCharge) yield return Charge;
                if (DoubleJump.Length > 0) yield return DoubleJump;
                if (DiveKick.Length > 0) yield return DiveKick;
            }
        }

        /// <summary>
        /// 点穴 (无相劫指): when this hit lands and every earlier hit of its string landed too, the defender can't quick step or
        /// use 轻功 for this many frames, and walks at cripple_walk_pct speed. 0 = none.
        /// </summary>
        public int CrippleFrames { get; }

        /// <summary>
        /// True: once this hit's active frames end, the next hit of the string starts by itself on the first chain frame,
        /// with no press (无相劫指's double strike). Needs <see cref="Next"/>.
        /// </summary>
        public bool AutoChain { get; }

        /// <summary>
        /// 防身 guard (硬气功): press and hold. It guards from its first frame (no wind-up); while its slot is held it stays on
        /// its last active frame, and once let go it plays its recovery. Strikes from inside its <see cref="HitAngle"/>
        /// (around where it was aimed when it started) are blocked: light and medium deal nothing, heavy and energy deal
        /// block_heavy_damage_pct, and no 点穴 debuff or knockdown gets through. Each block costs block_stamina_* stamina;
        /// at 0 stamina the guard drops. It can't be started while exhausted, and it never parries. Grabs go through it.
        /// </summary>
        public bool Guard { get; }

        public bool IsGuard => Guard && Category == Category.Fangshen;

        /// <summary>True on the frames this guard blocks: from frame 0 to the end of its active frames.</summary>
        public bool IsGuarding(int frame) => (IsGuard || StrikeGuardAngle > 0) && frame >= 0 && frame < StartupFrames + ActiveFrames;

        /// <summary>
        /// Block and attack (techniques.csv strike_guard; Chan 2026-12-24, 鹤形拳 2A): a strike that is also a guard this many degrees
        /// wide from its first frame to its last active frame, so a strike met on the way is blocked like a 硬气功 guard's (the
        /// same stamina, the same share of a heavy one through) and it carries on into its own hit. Its recovery is open. 0 = none.
        /// </summary>
        public int StrikeGuardAngle { get; }

        private readonly double _cosHalfGuard;

        /// <summary>True if a strike from <paramref name="offset"/> comes from inside this move's guard, aimed along <paramref name="facing"/>.</summary>
        public bool GuardCovers(FloorPoint facing, FloorPoint offset)
        {
            if (StrikeGuardAngle == 0) return Covers(facing, offset);
            if (StrikeGuardAngle >= FullCircle || offset.IsZero || facing.IsZero) return true;
            return FloorPoint.Dot(facing, offset) >= _cosHalfGuard * facing.Length * offset.Length;
        }

        /// <summary>
        /// 擒拿 (龙爪手): once the grab catches, each press of its slot during the hold strikes the held fighter (its damage,
        /// no hitstun) and restarts the hold, up to this many strikes; the last one knocks down (with knockdown) and ends
        /// the hold. If the hold runs out first, the held fighter breaks free. 0 = an ordinary grab with one throw.
        /// </summary>
        public int GrabHits { get; }

        public bool IsMultiGrab => IsGrab && GrabHits > 0;

        /// <summary>炼气 (易筋经): when the channel finishes, every hit the fighter deals does <see cref="BuffDamagePct"/> damage for this many frames.</summary>
        public int BuffFrames { get; }

        /// <summary>Damage of the fighter's hits while the buff runs, as a percentage (150 = 1.5x).</summary>
        public int BuffDamagePct { get; }

        public bool IsBuff => BuffFrames > 0;

        /// <summary>
        /// What a fighter's skill levels add to this hit (armor, drains, parry effects ...). <see cref="LevelEffects.None"/> on the
        /// sheet; only an upgraded copy (<see cref="TechniqueUpgrades.Apply"/>) has anything else.
        /// </summary>
        public LevelEffects Level { get; internal set; } = LevelEffects.None;

        /// <summary>Pure energy (狮吼功): see <see cref="Weight.Energy"/>.</summary>
        public bool IsEnergy => Weight == Weight.Energy;

        /// <summary>The farthest this strike can connect when started: its reach plus any step-in and lunge.</summary>
        public int FullReachCm => ReachCm + AdvanceCm + LungeCm;

        /// <summary>Frames a dash's startup and active frames take: where its slide ends.</summary>
        public int DashFrames => StartupFrames + ActiveFrames;

        /// <summary>
        /// The frame of the move a 轻功 dash's slide starts on (techniques.csv dash_from; 0 = on the press). Chan, 2026-12-10,
        /// 瞬身术: the run-up crouches and swings on the spot, and the slide starts as the leap gathers.
        /// </summary>
        public int DashFromFrame { get; }

        /// <summary>Frames a dash slides over: from <see cref="DashFromFrame"/> to the end of its active frames.</summary>
        public int DashSlideFrames => DashFrames - DashFromFrame;

        public bool IsInvincible(int frame) => frame >= 0 && frame < InvincibleFrames;

        /// <summary>A hit angle this wide covers every direction: no angle check.</summary>
        public const int FullCircle = 360;

        private readonly double _cosHalfAngle;

        /// <summary>
        /// How wide the hit is, in degrees, centred on where the move is aimed (90 = 45 degrees to either side).
        /// A target outside it is missed even inside the reach, so a step to the side can slip a strike.
        /// <see cref="FullCircle"/> (360) hits all round.
        /// </summary>
        public int HitAngle { get; }

        /// <summary>
        /// True if a target at <paramref name="offset"/> from the attacker is inside the hit angle of a move
        /// aimed along <paramref name="facing"/>. Reach is checked separately. A target on the very same spot is covered.
        /// </summary>
        public bool Covers(FloorPoint facing, FloorPoint offset)
        {
            if (HitAngle >= FullCircle || offset.IsZero || facing.IsZero) return true;
            double dot = FloorPoint.Dot(facing, offset);
            return dot >= _cosHalfAngle * facing.Length * offset.Length;
        }

        public bool CanEmpower => EmpowerQi > 0;

        /// <summary>
        /// A move that needs its Qi (<see cref="QiCost"/>) and is always its empowered version: 铁砂掌 (Chan, 2026-12-28: like 狮吼功,
        /// it can't be used without the Qi). It has no empower_qi of its own.
        /// </summary>
        public bool AlwaysEmpowered => EmpowerQi == 0 && QiCost > 0 && (EmpowerArmor || EmpowerDamagePct != 100);

        public bool HasNext => Next.Length > 0;

        /// <summary>The highest chain number: a finisher (Chan: 1 starts a chain, 5 finishes it).</summary>
        public const int MaxChainNumber = 5;

        /// <summary>
        /// Combo chain (Chan): this hit's place in a chain, 1 (a starter) to <see cref="MaxChainNumber"/> (a finisher); 0 = not an
        /// attack that chains (轻功, 防身, 炼气). In this hit's chain window a fighter may press any attack whose next hit in line
        /// has a higher number, and goes straight into that hit (罗汉拳 1 then 虎形拳 enters 虎形拳 at its hit 2). A lower or equal
        /// number doesn't chain. A 擒拿 grab's number says where in a chain it may come; a grab ends the chain.
        /// </summary>
        public int ChainNumber { get; }

        /// <summary>True for a hit that takes part in combo chains (<see cref="ChainNumber"/> above 0).</summary>
        public bool Chains => ChainNumber > 0;

        /// <summary>
        /// Dodge cancel (Chan): true if a quick step or a 轻功 move can cut this move's recovery short once its hit is done and
        /// rules dodge_cancel_pct of the recovery has passed, for a fighter allowed to (the player). Every attack and 防身 but
        /// 铁砂掌 and 狮吼功; never 轻功 or 炼气. <see cref="EvadeCancel"/> opens the whole recovery instead.
        /// </summary>
        public bool DodgeCancel { get; }

        /// <summary>
        /// The hit a chain from a hit numbered <paramref name="after"/> goes into when this move's button is pressed: the first
        /// hit of this move's string (this hit, then its next hits) with a higher <see cref="ChainNumber"/>. Null if none has.
        /// <paramref name="find"/> looks up the next hits by id.
        /// </summary>
        public Technique? ChainEntryAfter(int after, System.Func<string, Technique?> find)
        {
            int guard = 0;
            for (Technique? t = this; t != null && guard < 32; t = t.HasNext ? find(t.Next) : null, guard++)
                if (t.Chains && t.ChainNumber > after) return t;
            return null;
        }

        public int TotalFrames => StartupFrames + ActiveFrames + RecoveryFrames;

        /// <summary>First frame of the clash window (inclusive).</summary>
        public int ClashWindowStart => StartupFrames - ClashWindowFrames;

        public bool IsInClashWindow(int frame) =>
            Clashable && ClashWindowFrames > 0 && frame >= ClashWindowStart && frame < StartupFrames;

        /// <summary>
        /// The first <see cref="PerfectClashFrames"/> of the clash window: a strike landing here is a perfect clash.
        /// <paramref name="windowPct"/>: the striker's 睿眼看破 (窍门) stretches it, inside the clash window.
        /// </summary>
        public bool IsInPerfectClash(int frame, int windowPct = 100) =>
            IsInClashWindow(frame) && frame < ClashWindowStart + Stretch(PerfectClashFrames, windowPct);

        public bool IsActive(int frame) => frame >= StartupFrames && frame < StartupFrames + ActiveFrames;

        /// <summary>A parry deflects strikes during its active frames.</summary>
        public bool IsParrying(int frame) => Category == Category.Fangshen && PerfectParryFrames > 0 && IsActive(frame);

        /// <summary>First frame of the perfect parry (inclusive).</summary>
        public int PerfectParryStart => StartupFrames + EarlyBlockFrames;

        /// <summary>
        /// The parry's perfect frames. <paramref name="windowPct"/>: the parrier's 睿眼看破 (窍门) stretches them, inside its active
        /// frames.
        /// </summary>
        public bool IsInPerfectParry(int frame, int windowPct = 100) =>
            IsParrying(frame) && frame >= PerfectParryStart && frame < PerfectParryStart + Stretch(PerfectParryFrames, windowPct);

        /// <summary>
        /// How many of the chain window's frames give a true combo into <paramref name="next"/>:
        /// chaining on recovery frame c lands the next hit (ActiveFrames + c + next.StartupFrames)
        /// frames after this one, which must be before this hit's hitstun ends. With <see cref="ChainAt"/>, c is at least ChainAt.
        /// 0 means the string never links, so the defender always gets a gap.
        /// </summary>
        public int LinkFramesInto(Technique next)
        {
            // A hit that plays out first (ChainAt): every press before then starts the next hit on recovery frame ChainAt.
            int frames = HitstunFrames - ActiveFrames - next.StartupFrames;
            if (ChainAt >= frames) return 0;
            if (frames < 0) frames = 0;
            return frames < ChainWindowFrames ? frames : ChainWindowFrames;
        }

        /// <summary>
        /// For a string starting with this technique: the farthest away the defender can stand when it starts
        /// for every hit to stay in reach, given each hit's step forward (advance or lunge) and each landed hit's knockback (which
        /// has finished sliding by the next hit when knockback_frames is shorter than the gaps). Assumes the
        /// defender stands still on the line of the aim. A <see cref="LungeStops"/> hit is taken to connect at the very
        /// edge of its reach (the most the gap can be after it). <paramref name="find"/> looks up the next hits by id.
        /// Hits whose next id is missing end the string.
        /// </summary>
        public int StringReachFrom(System.Func<string, Technique?> find)
        {
            // A ready stance (鹤形拳 1) stands where it is: the string's reach is its unleashed hit's.
            if (Ready) return HasNext ? find(Next)?.StringReachFrom(find) ?? 0 : 0;
            // Every step only ever shrinks or keeps the gap as the start comes closer, so count down to the first start that works.
            int far = ReachCm + AdvanceCm + LungeCm;
            while (far > 0 && !StringReaches(far, find)) far--;
            return far;
        }

        private bool StringReaches(int startCm, System.Func<string, Technique?> find)
        {
            int gap = startCm, guard = 0;
            for (Technique? t = this; t != null && guard < 32; t = t.HasNext ? find(t.Next) : null, guard++)
            {
                gap -= t.AdvanceCm;
                if (gap - t.LungeCm > t.ReachCm) return false;
                gap = t.LungeStops ? System.Math.Min(gap, t.ReachCm) : gap - t.LungeCm;
                gap += t.KnockbackCm;
                if (t.HasNext) gap -= t.RecoveryAdvanceBeforeChainCm;
            }
            return true;
        }

        public override string ToString() => $"{Id} ({Name})";
    }
}
