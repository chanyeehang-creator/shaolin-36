using System;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Fighters
{
    /// <summary>
    /// One fighter's rules state, advanced one frame per <see cref="Tick"/> at
    /// <see cref="Sim.TicksPerSecond"/>. It knows nothing about buttons or devices:
    /// input arrives as "slot N pressed", and the slot's technique decides what happens.
    ///
    /// Timing, with the tick a move starts on counted as its frame 0:
    /// <list type="bullet">
    /// <item>An idle fighter pressing a filled slot starts that technique on the same tick.</item>
    /// <item>The move then runs exactly startup + active + recovery ticks, and on the next
    /// tick the fighter is idle and may start another move on that very tick.</item>
    /// <item>A stun of N frames applied on tick t (the hit frame) ends on tick t + N, when the
    /// fighter is idle again and may act.</item>
    /// </list>
    ///
    /// Strings: during the first <see cref="Data.Technique.ChainWindowFrames"/> recovery frames of
    /// a technique that has a next hit, pressing the slot the string started from starts the
    /// next hit on that tick, cutting the rest of the recovery. The next hit comes from
    /// <see cref="Fighters.Loadout.Book"/>. Chaining doesn't need the hit to have landed: a
    /// whiffed string still plays out. Once the window passes, the string is over.
    ///
    /// Combo chains (Chan): every attack hit has a chain number (<see cref="Data.Technique.ChainNumber"/>, 1 a starter to 5 a
    /// finisher). In a numbered hit's chain window, pressing another attack's slot goes straight into that move's next hit in
    /// line with a higher number (<see cref="ChainInto"/>): 罗汉拳 1, then 虎形拳 enters 虎形拳 at its hit 2, then 罗汉拳 at its
    /// hit 3 ... A lower or equal number doesn't chain (the press waits in the buffer as before). A 擒拿 grab ends the chain: no
    /// chain window after it. <see cref="Chain"/> lists the chain's numbers for the HUD. Two moves that share a finisher
    /// (<see cref="Data.Technique.MixOf"/>, 虎形拳 and 鹤形拳) chain into it instead, from any hit, for a fighter that <see cref="MixesMoves"/>.
    ///
    /// Dodge cancel (Chan, for a fighter that <see cref="DodgeCancels"/>: the player): once a move's hit is done and
    /// <see cref="DodgeCancelPct"/> of its recovery has passed, a quick step or a 轻功 move cuts the rest short
    /// (<see cref="Data.Technique.DodgeCancel"/>: every attack and 防身 but 铁砂掌 and 狮吼功; never 轻功 or 炼气).
    ///
    /// Input buffer: a press that can't be used on its tick (busy, or a different slot
    /// during a chain window) is kept and tried again on each of the next
    /// <see cref="InputBufferFrames"/> ticks, so mashing a little early still chains on the
    /// first chain frame. Only the newest unused press is kept. A new press on a tick is tried
    /// before the buffered one. With a buffer of 0, presses made while busy are dropped.
    ///
    /// Stamina (only when the fighter is given <see cref="StaminaRules"/>; a <see cref="Combat.Duel"/> always does):
    /// <list type="bullet">
    /// <item>Starting a technique, or chaining to the next hit, pays its stamina cost on that tick.
    /// Any amount left is enough: a move that costs more than you have still comes out and leaves you at 0.</item>
    /// <item>Reaching 0 makes the fighter <see cref="IsExhausted"/> until stamina is back up to
    /// <see cref="Fighters.StaminaRules.ExhaustedUntil"/>. While exhausted, techniques that cost stamina
    /// can't be started (so no parry: the guard is broken); presses wait in the buffer as usual.</item>
    /// <item>Regen: none on ticks spent in a move. After <see cref="Fighters.StaminaRules.RegenDelayFrames"/>
    /// ticks with no move and no stamina lost, stamina comes back at the still rate while idle and not
    /// walking, else (walking, hitstun, stagger, recoil) at the normal rate.</item>
    /// </list>
    ///
    /// Qi (only when the fighter is given a max Qi above 0; a <see cref="Combat.Duel"/> always does):
    /// Qi is earned in the fight (<see cref="GainQi"/>, never above <see cref="MaxQi"/>) and spent by
    /// techniques with a Qi cost: such a technique only starts with at least its cost in Qi, and pays it
    /// on the tick it starts. Qi does not regenerate. A technique with an empowered version
    /// (<see cref="Data.Technique.EmpowerQi"/>) is empowered automatically when, after paying any Qi
    /// cost, the fighter still has EmpowerQi Qi: it spends that too (see <see cref="Empowered"/>).
    ///
    /// Quick step (only when the fighter is given <see cref="QuickStepRules"/>; a <see cref="Combat.Duel"/> always does):
    /// an idle fighter asked for a quick step starts it on that tick, pays its stamina, and is in
    /// <see cref="FighterState.QuickStep"/> for its slide and recovery frames, then idle again. The
    /// <see cref="Combat.Duel"/> does the sliding. Like a move: it can't start while exhausted (unless it costs
    /// nothing), stamina doesn't regenerate during it, an ask made while busy waits in the input buffer (its own,
    /// beside the slot one), and a slot press on the same tick goes first. Unlike a 轻功 dodge it has no
    /// invincible frames: a hit during a quick step lands as normal and stops it.
    ///
    /// 轻功 dash (a technique with <see cref="Data.Technique.DashCm"/>, on a slot like any other): it starts like any
    /// move and pays its stamina. The way it goes is fixed on the tick it starts from the stick held then
    /// (<see cref="DashForward"/>, <see cref="DashRight"/>), or straight at the other fighter when no direction is
    /// held. A 纵云梯 jump is steered instead (Chan): with no direction held it goes straight up, its way is fixed the first
    /// frame a direction is held (on take-off or in the air), and the <see cref="Combat.Duel"/> only carries it on while the stick
    /// is held. Hold the button to the top for the full height; let go sooner and it lands sooner (<see cref="JumpRiseFrames"/>). Its first <see cref="Data.Technique.InvincibleFrames"/> frames are invincible (<see cref="IsInvincible"/>):
    /// strikes pass through. The <see cref="Combat.Duel"/> does the sliding.
    ///
    /// Combo escape: a technique that <see cref="Data.Technique.CanEscape"/> (the default 轻功 dash) can be started
    /// while in hitstun, which ends the hitstun on that tick (<see cref="EscapedHitstun"/>). So can a 纵云梯 jump for a fighter that
    /// <see cref="JumpsInHitstun"/>, and a 防身 parry or guard for one that <see cref="DefendsInHitstun"/> (<see cref="CanStartInHitstun"/>).
    /// A fighter that <see cref="StepsInHitstun"/> can also quick-step out (<see cref="CanQuickStepOutOfHitstun"/>), paying its stamina
    /// as usual. Nothing else can. Presses of other slots during hitstun wait in the buffer as before.
    ///
    /// 点穴 seal: while <see cref="SealedFrames"/> is above 0 (set by <see cref="Seal"/> when a 点穴 hit lands), no 外功
    /// (waigong) technique can be started or chained. Other categories still work. A 外功 move already under way carries on.
    ///
    /// 炼气 heal: a technique with <see cref="Data.Technique.Heal"/> restores that much HP (never above max) on the tick
    /// its active frames end (its first recovery frame), and <see cref="HealedThisTick"/> says how much. Knocked out
    /// of the move before then (a hit during the wind-up or the channel), it heals nothing; its Qi is spent anyway.
    ///
    /// 擒拿 grab: when a grab catches, the <see cref="Combat.Duel"/> calls <see cref="Hold"/> on the grabber and stuns the other
    /// fighter in <see cref="FighterState.Grabbed"/>. While holding, the grabber's move is paused on the frame it caught;
    /// on the tick the hold runs out <see cref="ThrewThisTick"/> is true (the Duel lands the throw), and the move goes
    /// straight into its recovery on that tick (<see cref="AfterHold"/> says how the hold ended, for the poses).
    ///
    /// Knocked down (<see cref="KnockDown"/>, needs <see cref="DownRules"/>; a <see cref="Combat.Duel"/> always gives them):
    /// the fighter lies in <see cref="FighterState.KnockedDown"/> and can't act. Once <see cref="Fighters.DownRules.MinFrames"/>
    /// have passed (<see cref="CanGetUp"/>), a direction held rolls away (<see cref="FighterState.Rolling"/>, aimed like a dash,
    /// relative to the lock-on) and any slot button rises (<see cref="FighterState.Rising"/>); after
    /// <see cref="Fighters.DownRules.MaxFrames"/> they rise by themselves. While exhausted they can do neither, and stay down
    /// until stamina is back up to exhausted_until. Rising and rolling are invincible and cost nothing; the button that rises
    /// is used up (it doesn't also start a move). Presses on the floor aren't buffered.
    ///
    /// 硬气功 guard (<see cref="Data.Technique.IsGuard"/>): guards from the tick it is pressed; while its slot is held
    /// (<see cref="SlotInput.IsHeld"/>) it stays on its last active frame, then plays its recovery once let go. It can't
    /// start while exhausted, and running out of stamina mid-guard drops it.
    ///
    /// 无相劫指 double strike (<see cref="Data.Technique.AutoChain"/>): the next hit starts by itself on the first chain frame.
    /// Its movement lock (<see cref="Cripple"/>): no quick step and no 轻功 while <see cref="CrippledFrames"/> is above 0.
    ///
    /// 龙爪手 (<see cref="Data.Technique.IsMultiGrab"/>): while holding, each press of the grab's slot (at least
    /// <see cref="GrabStrikeGap"/> frames apart) is a strike (<see cref="GrabStrikeThisTick"/>) and restarts the hold; the
    /// last one ends it. Held by any grab, pressing a slot with a grab of your own asks to break out (<see cref="GrabBreakWith"/>);
    /// the <see cref="Combat.Duel"/> decides if it is still in time.
    ///
    /// 易筋经 buff (<see cref="Data.Technique.IsBuff"/>): when the channel finishes, the fighter's hits deal
    /// <see cref="BuffDamagePct"/> damage for <see cref="BuffFramesLeft"/> frames (<see cref="Boost"/>).
    /// </summary>
    public sealed class Fighter
    {
        /// <param name="loadout">What sits on the 8 slots; empty if null.</param>
        /// <param name="maxHp">Starting and max HP. A <see cref="Combat.Duel"/> passes the rules sheet's hp_max.</param>
        /// <param name="positionCm">Where the fighter stands along X, in whole centimetres (Z starts at 0; set <see cref="Position"/> for anywhere else).</param>
        /// <param name="inputBufferFrames">How long an unused press is kept. A <see cref="Combat.Duel"/> passes the rules sheet's input_buffer.</param>
        /// <param name="stamina">The stamina numbers. Null turns stamina off: moves are free and the fighter is never exhausted.</param>
        /// <param name="maxQi">Max Qi. 0 turns Qi off: nothing is gained and techniques that cost Qi can't start.</param>
        /// <param name="qi">Qi to start with (a <see cref="Combat.Duel"/> passes qi_start, or what a run carried over).</param>
        /// <param name="quickStep">The quick step's numbers. Null means this fighter can't quick-step.</param>
        /// <param name="hp">HP to start with, from 1 to <paramref name="maxHp"/>; null for full (a run passes what it carried over).</param>
        public Fighter(Loadout? loadout = null, int maxHp = 1, int positionCm = 0, int inputBufferFrames = 0, StaminaRules? stamina = null,
            int maxQi = 0, int qi = 0, QuickStepRules? quickStep = null, DownRules? down = null, int? hp = null)
        {
            DownRules = down;
            QuickStepRules = quickStep;
            if (maxQi < 0) throw new ArgumentOutOfRangeException(nameof(maxQi), maxQi, "max Qi cannot be negative");
            if (qi < 0 || qi > maxQi) throw new ArgumentOutOfRangeException(nameof(qi), qi, $"starting Qi must be between 0 and max Qi ({maxQi})");
            MaxQi = maxQi;
            Qi = qi;
            StaminaRules = stamina;
            Stamina = stamina?.Max ?? 0;
            if (maxHp < 1) throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "a fighter has at least 1 HP");
            if (inputBufferFrames < 0) throw new ArgumentOutOfRangeException(nameof(inputBufferFrames), inputBufferFrames, "the input buffer cannot be negative");
            InputBufferFrames = inputBufferFrames;
            Loadout = loadout ?? new Loadout();
            if (hp != null && (hp < 1 || hp > maxHp)) throw new ArgumentOutOfRangeException(nameof(hp), hp, $"starting HP must be between 1 and max HP ({maxHp})");
            MaxHp = maxHp;
            Hp = hp ?? maxHp;
            Position = FloorPoint.FromCm(positionCm, 0);
        }

        public Loadout Loadout { get; }

        /// <summary>Frames left in which this fighter can't start 外功 techniques (a 点穴 seal). 0 when free.</summary>
        public int SealedFrames { get; private set; }

        public bool IsSealed => SealedFrames > 0;

        /// <summary>Frames left of a 擒拿 hold: the grabber's move is paused while this is above 0.</summary>
        public int HoldFramesLeft { get; private set; }

        /// <summary>True while this fighter is holding someone it grabbed.</summary>
        public bool IsHolding => HoldFramesLeft > 0;

        /// <summary>True on the tick the hold ran out: the throw lands on this tick.</summary>
        public bool ThrewThisTick { get; private set; }

        /// <summary>
        /// Frames since the hold (or, for a multi-strike grab, its latest strike) began: 0 on the tick it caught or struck.
        /// -1 when not holding.
        /// </summary>
        public int HoldFrame => IsHolding ? Technique!.HoldFrames - HoldFramesLeft : -1;

        /// <summary>
        /// How the current grab's hold ended, once it has: thrown, its last strike, or let go (a multi-strike grab with no tap
        /// in time). <see cref="HoldEnd.None"/> while holding, for a grab that caught nothing, and outside a grab. The recovery
        /// that follows shows the throw, the strike or the letting go (the pose sheet's ".throw", ".hitN" keys).
        /// </summary>
        public HoldEnd AfterHold { get; private set; }

        private Fighter? _grabbedBy;

        /// <summary>While <see cref="FighterState.Grabbed"/>: the fighter holding this one (for the poses). Null otherwise.</summary>
        public Fighter? GrabbedBy => State == FighterState.Grabbed ? _grabbedBy : null;

        /// <summary>A grab caught this fighter: held by <paramref name="grabber"/> for <paramref name="frames"/> ticks.</summary>
        public void HeldBy(Fighter grabber, int frames)
        {
            Stun(FighterState.Grabbed, frames);
            _grabbedBy = grabber ?? throw new ArgumentNullException(nameof(grabber));
        }

        private bool _steppingBack;

        /// <summary>True while recoiling from a grab break-out: a step back to the stance, not a reel (Chan).</summary>
        public bool SteppingBack => State == FighterState.Recoil && _steppingBack;

        /// <summary>A grab break-out: can't act for <paramref name="frames"/> while stepping back (the Duel pushes).</summary>
        public void StepBack(int frames)
        {
            Stun(FighterState.Recoil, frames);
            _steppingBack = true;
        }

        /// <summary>The hold ended (<paramref name="end"/>): the move goes straight into its recovery, from its first frame.</summary>
        private void EndHold(HoldEnd end)
        {
            HoldFramesLeft = 0;
            AfterHold = end;
            var t = Technique!;
            // No recovery: it stays on its last frame this tick (the Duel still reads the move to land the throw) and ends on the next.
            MoveFrame = Math.Min(t.StartupFrames + t.ActiveFrames, MoveEndFrame - 1);
            State = PhaseAt(t, MoveFrame);
        }

        /// <summary>
        /// The current grab caught: pause the move here for <paramref name="frames"/> ticks (counted from the next tick),
        /// then throw. Only a fighter in a move can hold.
        /// </summary>
        public void Hold(int frames)
        {
            if (!State.IsInMove()) throw new InvalidOperationException("only a fighter in a move can hold a grab");
            if (frames < 1) throw new ArgumentOutOfRangeException(nameof(frames), frames, "a hold lasts at least 1 frame");
            HoldFramesLeft = frames;
        }

        /// <summary>
        /// True while this fighter has the other one locked on (the usual case). A fighter that <see cref="CanLoseLock"/> loses
        /// it when the other lands a 纵云梯 behind them: they keep facing, walking and attacking the way they were for
        /// <see cref="RelockFrames"/> (they haven't noticed yet), whatever they do, or until they are hit, grabbed or knocked down.
        /// Then they turn back round (<see cref="IsTurning"/>): having noticed by themselves, slowly, <see cref="JumpTurnFrames"/>
        /// per half turn (<see cref="IsTurningFromJump"/>; Chan: 0.5-1 s, not a snap); hit, or after a side quick step, over the
        /// rules' relock_turn_frames per half turn.
        /// </summary>
        public bool IsLockedOn { get; private set; } = true;

        /// <summary>True while turning back round after finding the other fighter again.</summary>
        public bool IsTurning { get; private set; }

        /// <summary>
        /// True while it turns back round after noticing by itself that it lost you to a 纵云梯: the slow turn, at <see cref="JumpTurnFrames"/>
        /// per half turn (its brain backs away from you meanwhile). Getting hit then turns it the rest of the way at the usual speed.
        /// </summary>
        public bool IsTurningFromJump { get; private set; }

        /// <summary>Frames per half turn of the turn under way: <see cref="JumpTurnFrames"/> for the slow turn, else 0 (the rules' relock_turn_frames).</summary>
        public int TurnFramesNow => IsTurningFromJump ? JumpTurnFrames : 0;

        /// <summary>True for a fighter that never turns to face the other one (the practice training dummy; set by the game).</summary>
        public bool HoldsFacing { get; set; }

        /// <summary>True if a 纵云梯 over this fighter's head can make them lose the lock-on (the opponent brains; set by the game).</summary>
        public bool CanLoseLock { get; set; }

        /// <summary>
        /// Frames after losing the other fighter to a 纵云梯 before it notices and starts turning round, whatever it is doing meanwhile
        /// (the game gives a brain opponent its reaction time; 0 = the next frame).
        /// </summary>
        public int RelockFrames { get; set; }

        /// <summary>
        /// Frames per half turn it takes to turn back round once it notices it lost you to a 纵云梯 (the game gives a brain opponent its
        /// brains.csv relock; 0 = the rules' relock_turn_frames, like any other turn).
        /// </summary>
        public int JumpTurnFrames { get; set; }

        /// <summary>Frames left before it finds the other fighter again, while it has lost them.</summary>
        public int LostFramesLeft { get; private set; }

        private bool _lostToJump; // lost to a 纵云梯 (not a side quick step): it turns round slowly when it notices

        /// <summary>
        /// True while it has lost the other fighter to a move's lose_lock (罗汉拳's side attack, a 瞬身术 perfect dodge): being hit
        /// doesn't find them before the time runs out (a grab or a knockdown still does).
        /// </summary>
        public bool LostThroughHits { get; private set; }

        /// <summary>Lost the other fighter to a 纵云梯: keep facing this way for <see cref="RelockFrames"/>, then turn round slowly.</summary>
        public void LoseLock()
        {
            IsLockedOn = false;
            IsTurning = false;
            IsTurningFromJump = false;
            _lostToJump = true;
            LostThroughHits = false;
            LostFramesLeft = RelockFrames;
        }

        /// <summary>
        /// Lost the other fighter for <paramref name="frames"/> frames (a left or right quick step; a move's lose_lock, which
        /// <paramref name="throughHits"/>): it keeps facing this way and finds them again when the time runs out, standing still or
        /// not. Does nothing if already lost or for 0 frames.
        /// </summary>
        public void LoseLockFor(int frames, bool throughHits = false)
        {
            if (!IsLockedOn || frames <= 0) return;
            LoseLock();
            _lostToJump = false;
            LostThroughHits = throughHits;
            LostFramesLeft = frames;
        }

        /// <summary>True if this fighter can raise its 防身 (少林柔掌 or 硬气功) while in hitstun: the player and the boss (set by the game).</summary>
        public bool DefendsInHitstun { get; set; }

        /// <summary>True if this fighter can start a 纵云梯 jump while in hitstun, like the dash escape: the player (set by the game).</summary>
        public bool JumpsInHitstun { get; set; }

        /// <summary>
        /// True if this fighter can quick-step out of hitstun, like the dash escape (Chan): the player, and the opponent, whose brain
        /// does it as a mini boss or the boss (<see cref="Brains.Brain.StepEscapePct"/>) and, any opponent, once a combo runs too long
        /// (<see cref="Brains.Brain.EscapeHits"/>). Set by the game.
        /// </summary>
        public bool StepsInHitstun { get; set; }

        /// <summary>
        /// Dodge cancel (Chan): true if this fighter may cut a move's recovery short with a quick step or a 轻功 move once
        /// <see cref="DodgeCancelPct"/> of it has passed (<see cref="Data.Technique.DodgeCancel"/>): the player. Set by the game.
        /// </summary>
        public bool DodgeCancels { get; set; }

        /// <summary>
        /// True if chaining straight from one move into another they share a finisher with plays that finisher
        /// (<see cref="Data.Technique.MixOf"/>, 虎鹤双形): the player. Set by the game.
        /// </summary>
        public bool MixesMoves { get; set; }

        /// <summary>Rules dodge_cancel_pct: how much of a recovery must pass before a dodge cancel (100 = never). Set by the Duel.</summary>
        public int DodgeCancelPct { get; set; } = 100;

        /// <summary>True if exhaustion doesn't slow this fighter's walk (Chan: the player walks as normal; the opponents slow to exhausted_walk_pct). Set by the game.</summary>
        public bool WalksFullSpeedExhausted { get; set; }

        /// <summary>
        /// True if, once a 外功 or 点穴 hit of a string connects (landed, blocked, parried or clashed), the next hits of the string
        /// turn to face the other fighter through their wind-up: the player (set by the game).
        /// </summary>
        public bool FacesOnConnect { get; set; }

        /// <summary>Walking backwards at this % of walk_speed (100 = as fast as forward). The opponents walk back slower (set by the game).</summary>
        public int WalkBackPct { get; set; } = 100;

        /// <summary>
        /// Walking in a fight (rules walk_stride and fight_walk_speed): how far round the walk cycle (a step of each foot) it is,
        /// 0 to 999, going round by the distance walked over the stride that way; -1 when it isn't walking so. The pose follows
        /// it, so the feet move just as the body does.
        /// </summary>
        public int WalkStepPermille { get; private set; } = -1;

        /// <summary>While walking: the stick's way forward (toward the other fighter) and to the right, which way it walks.</summary>
        public int WalkStepForward { get; private set; }

        /// <summary>While walking: the stick's way to the right (see <see cref="WalkStepForward"/>).</summary>
        public int WalkStepRight { get; private set; }

        /// <summary>No enemy here (roaming): the fighter stands and moves at ease, not in its stance (look only; set by the duel).</summary>
        public bool AtEase { get; set; }

        private const int CycleUnits = 1_000_000;
        private int _walkCycle = -1; // millionths of the walk cycle round, or -1 not walking

        /// <summary>
        /// One tick of walking in a fight, the stick held (<paramref name="forward"/>, <paramref name="right"/>): the body goes
        /// <paramref name="cm"/>, and the walk cycle round by that over <paramref name="strideCm"/>, the stride that way, so the
        /// legs keep pace with the body. A fresh walk starts the cycle from 0, its first foot lifting.
        /// </summary>
        internal void StepWalk(int forward, int right, double cm, double strideCm)
        {
            if (_walkCycle < 0) _walkCycle = 0;
            WalkStepForward = forward;
            WalkStepRight = right;
            _walkCycle = (int)((_walkCycle + (long)Math.Round(cm * CycleUnits / Math.Max(1.0, strideCm))) % CycleUnits);
            WalkStepPermille = _walkCycle / (CycleUnits / 1000);
        }

        /// <summary>Not walking in steps (let go, busy, or walking at ease): the next walk starts the cycle afresh.</summary>
        internal void StopStepping()
        {
            _walkCycle = -1;
            WalkStepPermille = -1;
        }

        /// <summary>True once a 外功 or 点穴 hit of the current string has connected with the other fighter (even blocked).</summary>
        public bool StringConnected { get; private set; }

        /// <summary>The Duel calls this when a hit of the current move connected (landed, blocked, parried or clashed; not dodged).</summary>
        public void MarkConnected()
        {
            if (State.IsInMove() && (Technique!.Category == Category.Waigong || Technique.Category == Category.Dianxue)) StringConnected = true;
        }

        /// <summary>
        /// Found the other fighter again (hit, grabbed or knocked down): turn back round to them at the usual speed, also if it was
        /// already turning round slowly after a 纵云梯.
        /// </summary>
        public void Relock()
        {
            if (!IsBlinded) Relock(false);
        }

        /// <summary>Frames left blinded (鹤形拳 Lv4 A's eye jab, Chan: no lock-on for 3 s). 0 when none.</summary>
        public int BlindedFrames { get; private set; }

        /// <summary>
        /// Blinded: no lock-on, whatever happens meanwhile (hit, grabbed or knocked down too). An opponent fights on the way it faces;
        /// the player aims with the stick.
        /// </summary>
        public bool IsBlinded => BlindedFrames > 0;

        /// <summary>Blind this fighter for <paramref name="frames"/> frames from this tick (refreshes, doesn't stack).</summary>
        public void Blind(int frames)
        {
            if (frames <= 0) return;
            BlindedFrames = Longer(BlindedFrames, frames);
            LoseLock();
            _lostToJump = false;
            LostThroughHits = true;
            LostFramesLeft = 0;
        }

        private void Relock(bool slow)
        {
            if (IsLockedOn)
            {
                if (!slow) IsTurningFromJump = false;
                return;
            }
            IsLockedOn = true;
            IsTurning = true;
            IsTurningFromJump = slow;
            LostFramesLeft = 0;
            _lostToJump = false;
            LostThroughHits = false;
        }

        /// <summary>Facing the other fighter again: normal tracking resumes.</summary>
        public void FinishTurning()
        {
            IsTurning = false;
            IsTurningFromJump = false;
        }

        /// <summary>
        /// The Duel calls this each tick while the lock-on is lost: when its time runs out it finds the other fighter again and turns
        /// round (slowly after a 纵云梯), whether it stood still or not.
        /// </summary>
        public void CountLost()
        {
            if (IsLockedOn || IsBlinded) return;
            if (LostFramesLeft > 0 && --LostFramesLeft > 0) return;
            Relock(_lostToJump);
        }

        /// <summary>Frames left of 无相劫指's movement lock: no quick step, no 轻功, slower walking. 0 when free.</summary>
        public int CrippledFrames { get; private set; }

        public bool IsCrippled => CrippledFrames > 0;

        /// <summary>Lock this fighter's movement for <paramref name="frames"/> frames from this tick (refreshes, doesn't stack).</summary>
        public void Cripple(int frames)
        {
            if (frames < 0) throw new ArgumentOutOfRangeException(nameof(frames), frames, "a lock cannot be negative");
            frames = PointDuration(frames);
            if (frames > CrippledFrames) CrippledFrames = frames;
        }

        /// <summary>
        /// How long a 点穴 effect of <paramref name="frames"/> (a seal, a 内功 seal, a movement lock, a petrify) lasts on this
        /// fighter: 解穴奇才 (窍门) shortens it to duration_pct, at least 1 frame.
        /// </summary>
        public int PointDuration(int frames)
        {
            var knack = Loadout.KnackOf(KnackIds.JiexueQicai);
            return knack == null || frames <= 0 ? frames : Math.Max(1, Pct(frames, knack.Value("duration_pct")));
        }

        /// <summary><paramref name="amount"/> times <paramref name="pct"/> / 100, rounded half up.</summary>
        private static int Pct(int amount, int pct) => (amount * pct + 50) / 100;

        // ---- the debuffs and buffs skill levels give (each refreshes to the longer time, never stacks)

        /// <summary>Frames left of 无相劫指 Lv3 B's petrify: no walking at all, no quick step, no 轻功; attacks still work. 0 when free.</summary>
        public int PetrifiedFrames { get; private set; }

        public bool IsPetrified => PetrifiedFrames > 0;

        /// <summary>True while a movement lock or a petrify stops quick steps and 轻功.</summary>
        public bool IsRooted => IsCrippled || IsPetrified;

        /// <summary>Petrify this fighter for <paramref name="frames"/> frames from this tick.</summary>
        public void Petrify(int frames) => PetrifiedFrames = Longer(PetrifiedFrames, PointDuration(frames));

        /// <summary>Frames left in which this fighter can't start 内功 techniques (打穴冲指 Lv3 B). 0 when free.</summary>
        public int NeigongSealedFrames { get; private set; }

        public bool IsNeigongSealed => NeigongSealedFrames > 0;

        /// <summary>Seal this fighter's 内功 for <paramref name="frames"/> frames from this tick.</summary>
        public void SealNeigong(int frames) => NeigongSealedFrames = Longer(NeigongSealedFrames, PointDuration(frames));

        /// <summary>Frames left in which this fighter can't start a 擒拿 grab or break out with one (小擒拿手 Lv3 A). 0 when free.</summary>
        public int NoGrabFrames { get; private set; }

        public bool IsGrabBanned => NoGrabFrames > 0;

        /// <summary>Stop this fighter's grabs for <paramref name="frames"/> frames from this tick.</summary>
        public void BanGrabs(int frames) => NoGrabFrames = Longer(NoGrabFrames, frames);

        /// <summary>Frames left of attack down: this fighter's hits deal <see cref="AttackDownPct"/> of their damage. 0 when none.</summary>
        public int AttackDownFrames { get; private set; }

        /// <summary>While <see cref="AttackDownFrames"/> is above 0: the % of their damage this fighter's hits deal (rules attack_down_pct).</summary>
        public int AttackDownPct { get; private set; } = 100;

        public bool IsAttackDown => AttackDownFrames > 0;

        /// <summary>Attack down for <paramref name="frames"/> frames from this tick, at <paramref name="pct"/>% damage.</summary>
        public void WeakenAttack(int frames, int pct)
        {
            if (frames <= 0) return;
            AttackDownFrames = Longer(AttackDownFrames, frames);
            AttackDownPct = pct;
        }

        /// <summary>Frames left of defense down: this fighter takes <see cref="DefenseDownPct"/> of a hit's damage. 0 when none.</summary>
        public int DefenseDownFrames { get; private set; }

        /// <summary>While <see cref="DefenseDownFrames"/> is above 0: the % of a hit's damage this fighter takes (rules defense_down_pct).</summary>
        public int DefenseDownPct { get; private set; } = 100;

        public bool IsDefenseDown => DefenseDownFrames > 0;

        /// <summary>Defense down for <paramref name="frames"/> frames from this tick, taking <paramref name="pct"/>% damage.</summary>
        public void WeakenDefense(int frames, int pct)
        {
            if (frames <= 0) return;
            DefenseDownFrames = Longer(DefenseDownFrames, frames);
            DefenseDownPct = pct;
        }

        /// <summary>True while any debuff is on this fighter (a 点穴 seal, a lock, petrify, no grabs, attack or defense down).</summary>
        public bool HasDebuff =>
            IsSealed || IsNeigongSealed || IsGrabBanned || IsCrippled || IsPetrified || IsAttackDown || IsDefenseDown || IsBlinded;

        /// <summary>Clear every debuff on this fighter (佛心法 Lv2 B). Buffs stay.</summary>
        public void ClearDebuffs()
        {
            SealedFrames = NeigongSealedFrames = NoGrabFrames = CrippledFrames = PetrifiedFrames = 0;
            AttackDownFrames = DefenseDownFrames = BlindedFrames = 0;
            AttackDownPct = DefenseDownPct = 100;
        }

        /// <summary>Frames left of hyper armor from 佛心法 Lv3 A: hits deal damage but don't interrupt, whatever it does. 0 when none.</summary>
        public int ArmorBuffFrames { get; private set; }

        /// <summary>Frames left of fast walking from 佛心法 Lv3 B (the Duel walks it at rules haste_walk_pct). 0 when none.</summary>
        public int HasteFrames { get; private set; }

        public bool IsHasted => HasteFrames > 0;

        /// <summary>True on the tick a finished heal cleared this fighter's debuffs (佛心法 Lv2 B).</summary>
        public bool CleansedThisTick { get; private set; }

        private static int Longer(int now, int frames)
        {
            if (frames < 0) throw new ArgumentOutOfRangeException(nameof(frames), frames, "a debuff or buff cannot be negative");
            return Math.Max(now, frames);
        }

        /// <summary>Frames left of a 易筋经 damage buff. 0 when none.</summary>
        public int BuffFramesLeft { get; private set; }

        /// <summary>Damage of this fighter's hits while <see cref="BuffFramesLeft"/> is above 0, as a percentage.</summary>
        public int BuffDamagePct { get; private set; } = 100;

        public bool IsBuffed => BuffFramesLeft > 0;

        /// <summary>True on the tick a 易筋经 buff took hold.</summary>
        public bool BuffedThisTick { get; private set; }

        /// <summary>
        /// <paramref name="damage"/> of the current move with this fighter's 易筋经 buff on it, if one is running (rounded half
        /// up). Skill levels are already in the move's own damage (<see cref="Loadout.Effective"/>).
        /// </summary>
        public int Boost(int damage)
        {
            if (IsBuffed) damage = (damage * BuffDamagePct + 50) / 100;
            // Attack down (a skill level's debuff on this fighter): its hits deal less.
            if (IsAttackDown) damage = (damage * AttackDownPct + 50) / 100;
            return damage;
        }

        /// <summary>How many hits of the current chain have landed.</summary>
        public int StringHitsLanded { get; private set; }

        // Hits of the current move's own string (not the moves chained before it) played and landed: 无相劫指 locks movement
        // only when every one of its own hits landed.
        private int _ownHits, _ownLanded;

        /// <summary>The Duel calls this when a hit of the current move landed its damage.</summary>
        public void CountHitLanded()
        {
            if (!State.IsInMove()) return;
            StringHitsLanded++;
            _ownLanded++;
        }

        /// <summary>True if every hit of the current move's own string so far has landed (hits of other moves chained before it don't count).</summary>
        public bool WholeStringLanded => State.IsInMove() && _ownLanded >= _ownHits;

        private readonly System.Collections.Generic.List<ChainLink> _chain = new System.Collections.Generic.List<ChainLink>();

        /// <summary>
        /// The current combo chain (Chan), oldest first: one link per numbered hit started since the chain began. A fresh move
        /// starts a new chain (a move with no number, such as a dash, empties it). Kept after the move ends, for the HUD.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<ChainLink> Chain => _chain;

        /// <summary>Goes up by one each time a link is added to <see cref="Chain"/> (the HUD watches it).</summary>
        public int ChainVersion { get; private set; }

        /// <summary>
        /// Hits taken in a row in the current combo: each hit that lands while this fighter still reels from the last (hitstun,
        /// stagger, held by a grab or on the floor) adds one; a hit that catches it otherwise starts again at 1. 0 once it is
        /// free again. A brain gets out of a combo that runs too long (<see cref="Brains.Brain.EscapeHits"/>).
        /// </summary>
        public int ComboHitsTaken { get; private set; }

        /// <summary>True while this fighter reels from something done to it: hitstun, stagger, recoil, held, dizzy, or on the floor.</summary>
        public bool IsReeling => State.IsStunned() || State == FighterState.KnockedDown;

        /// <summary>The Duel calls this as a hit lands its damage on this fighter, before its hitstun is set (see <see cref="ComboHitsTaken"/>).</summary>
        public void TakeComboHit() => ComboHitsTaken = IsReeling && ComboHitsTaken > 0 ? ComboHitsTaken + 1 : 1;

        /// <summary>龙爪手: strikes dealt during the current hold.</summary>
        public int GrabHitsDone { get; private set; }

        /// <summary>True on the tick a multi-strike grab struck (the Duel deals the damage).</summary>
        public bool GrabStrikeThisTick { get; private set; }

        /// <summary>Fewest frames between two strikes of a multi-strike grab (a Duel sets grab_strike_gap).</summary>
        public int GrabStrikeGap { get; set; }

        private int _grabStrikeCooldown;

        /// <summary>
        /// True while the fighter this one holds may still break free with a grab of their own: in an ordinary grab's first
        /// break_frames (all of its hold if 0, as 小擒拿手: up to the kick), and in a multi-strike grab's windows
        /// before its last strike (龙爪手: before strikes 1 and 2).
        /// </summary>
        public bool HoldCanBeBroken =>
            IsHolding && (Technique!.IsMultiGrab
                ? GrabHitsDone - (GrabStrikeThisTick ? 1 : 0) < Technique.GrabHits - 1
                : Technique.BreakFrames == 0 || HoldFrame < Technique.BreakFrames);

        /// <summary>While grabbed: the grab technique pressed this tick to break out with, or null.</summary>
        public Technique? GrabBreakWith { get; private set; }

        /// <summary>The slot of the current move is held down this tick (for a 硬气功 guard).</summary>
        private bool _held;

        /// <summary>
        /// 扫堂腿's charge (Chan): the button of a move with a charged version has stayed down since the press (or since the move
        /// started from the buffer). Let go once and it's false for the rest of the move.
        /// </summary>
        private bool _chargeHeld;

        /// <summary>
        /// While this fighter plays a charged hit (<see cref="Technique.ChargeFrames"/>): the hit it was charged from, which it
        /// drops back to if the button is let go during the charge. Null otherwise.
        /// </summary>
        public Technique? ChargedFrom { get; private set; }

        /// <summary>True during the charge of a charged hit (its first <see cref="Technique.ChargeFrames"/>): let go and it drops back.</summary>
        public bool IsCharging => ChargedFrom != null && State == FighterState.Startup && MoveFrame < Technique!.ChargeFrames;

        /// <summary>
        /// Chan (enemies charge with a tell): this fighter's charge shows from the first frame of the wind-up instead of from its
        /// end (see <see cref="ShowsCharge"/>). Set for opponents, never for the player.
        /// </summary>
        public bool ShowsChargeEarly { get; set; }

        /// <summary>
        /// Look only: in the wind-up of a hit that can be charged (扫堂腿 1) with its button held since the press, by a fighter that
        /// <see cref="ShowsChargeEarly"/>: it is going to charge, so it shows the charge's tension from now on (the tell).
        /// </summary>
        public bool ShowsCharge =>
            ShowsChargeEarly && State == FighterState.Startup && Technique!.HasCharge && _chargeHeld && MoveFrame >= 1;

        /// <summary>A grabbed fighter is let go: the hold ran out on a multi-strike grab, so they're free on this tick.</summary>
        public void Release()
        {
            if (State != FighterState.Grabbed) return;
            StunFramesLeft = 0;
            State = FighterState.Idle;
        }

        /// <summary>Knocked-down and getting-up numbers, or null when this fighter can't be knocked down.</summary>
        public DownRules? DownRules { get; }

        /// <summary>Frames spent on the floor since the knockdown. -1 when not knocked down.</summary>
        public int DownFrame { get; private set; } = -1;

        /// <summary>Frame within the current rise or roll, 0-based. -1 when not getting up.</summary>
        public int GetUpFrame { get; private set; } = -1;

        /// <summary>
        /// How many strikes this fighter has met with a 化劲 parry (少林柔掌), blocked or perfect: the pose tracker watches it to swap
        /// the guard's hands on each block and play the follow-through on a perfect parry (look only).
        /// </summary>
        public int Parries { get; private set; }

        /// <summary>How the latest of <see cref="Parries"/> went: <see cref="Combat.ParryOutcome.Parried"/> (a block) or a perfect parry.</summary>
        public Combat.ParryOutcome LastParry { get; private set; }

        /// <summary>The parry move that made the latest of <see cref="Parries"/>.</summary>
        public Technique? LastParryMove { get; private set; }

        /// <summary>
        /// Look only: how long the latest parry's pose holds, from the parry. A block: the guard (rules parry_guard_hold). A perfect
        /// parry: the follow-through, held while the attacker is staggered.
        /// </summary>
        public int LastParryHoldFrames { get; private set; }

        /// <summary>The stick was held this tick (walking, or holding a direction).</summary>
        public bool StickHeld => _stick.IsWalking;

        /// <summary>Count a parry made with <paramref name="move"/> (see <see cref="Parries"/>).</summary>
        public void MarkParry(Combat.ParryOutcome outcome, Technique move, int holdFrames)
        {
            Parries++;
            LastParry = outcome;
            LastParryMove = move;
            LastParryHoldFrames = holdFrames;
        }

        /// <summary>Which way the current roll goes, relative to the lock-on (out of 100). 0, 0 when not rolling.</summary>
        public int RollForward { get; private set; }

        /// <summary>The sideways part of the current roll's way (negative is left).</summary>
        public int RollRight { get; private set; }

        public bool IsKnockedDown => State == FighterState.KnockedDown;

        /// <summary>True when a knocked-down fighter may rise or roll now: down_min frames passed and not exhausted.</summary>
        public bool CanGetUp => State == FighterState.KnockedDown && DownFrame >= DownRules!.MinFrames && !IsExhausted;

        /// <summary>Total frames of the current rise or roll.</summary>
        public int GetUpTotalFrames =>
            State == FighterState.Rising ? (RisesNaturally ? DownRules!.RiseNaturalFrames : DownRules!.RiseFrames)
            : State == FighterState.Rolling ? DownRules!.RollFrames : 0;

        /// <summary>
        /// True if the current rise is the natural one (no button pressed: lying there until down_max), which takes
        /// rise_natural_frames; false for the quick rise on a button (rise_frames).
        /// </summary>
        public bool RisesNaturally { get; private set; }

        /// <summary>
        /// Knock this fighter down on this tick: whatever they were doing stops and they lie on the floor. <paramref name="swept"/>:
        /// a sweep took their legs (Chan): they fall the same, face up, but through the "swept" pose (look only, <see cref="Swept"/>).
        /// </summary>
        /// <paramref name="faceDown"/>: they fall forward onto their face instead (鹤形拳 Lv4 B, <see cref="FaceDown"/>).
        public void KnockDown(bool swept = false, bool faceDown = false)
        {
            if (DownRules == null) throw new InvalidOperationException("this fighter has no down rules, so it can't be knocked down");
            EndMove();
            EndQuickStep();
            StunFramesLeft = 0;
            StunBreakFrame = -1;
            State = FighterState.KnockedDown;
            DownFrame = 0;
            GetUpFrame = -1;
            Knockdowns++;
            Swept = swept;
            FaceDown = faceDown;
            DownHitsTaken = 0;
            DownHitAt = -1;
            ClearBuffer();
        }

        /// <summary>True if the latest knockdown was a sweep (扫堂腿's charged kick, Chan): the legs went from under them (look only).</summary>
        public bool Swept { get; private set; }

        /// <summary>True if the latest knockdown was a fall forward (鹤形拳 Lv4 B): it lies face down, and gets up from there (look only).</summary>
        public bool FaceDown { get; private set; }

        /// <summary>How many times this fighter has been knocked down (each knockdown counts once; a brain decides once per knockdown).</summary>
        public int Knockdowns { get; private set; }

        /// <summary>Hits taken lying down in the current knockdown (下路 strikes, Chan; at most the rules' down_hits_max).</summary>
        public int DownHitsTaken { get; private set; }

        /// <summary>The <see cref="DownFrame"/> the latest hit on the floor landed on, or -1 if none this knockdown (look only: the pose flinches).</summary>
        public int DownHitAt { get; private set; } = -1;

        /// <summary>
        /// Lying down, this fighter was hit (the duel has dealt the damage). They stay down, and their time down goes on as
        /// it was: it isn't extended (Chan).
        /// </summary>
        public void TakeDownHit()
        {
            if (State != FighterState.KnockedDown) throw new InvalidOperationException("only a fighter lying knocked down takes a hit on the floor");
            DownHitsTaken++;
            DownHitAt = DownFrame;
        }

        /// <summary>
        /// Where the latest hit that landed on this fighter standing struck (Chan's 上路 / 中路 / 下路): the hitstun pose reacts to
        /// it (look only).
        /// </summary>
        public HitHeight LastHitHeight { get; private set; }

        /// <summary>
        /// True if the latest hit that made this fighter reel was the one that broke their poise (Chan's stumble): the hitstun
        /// shows the "stumble" pose instead of the height's (look only).
        /// </summary>
        public bool LastHitStumbled { get; private set; }

        /// <summary>
        /// Record where a hit that just landed on this fighter struck (see <see cref="LastHitHeight"/>), and whether it broke
        /// their poise (<see cref="LastHitStumbled"/>).
        /// </summary>
        public void MarkHitHeight(HitHeight height, bool stumble = false)
        {
            LastHitHeight = height;
            LastHitStumbled = stumble;
            LastHitWeight = Weight.Medium;
            LastHitSide = HitSide.Middle;
            LastHitPushedBack = false;
        }

        /// <summary>
        /// Record how a hit that just landed struck, for its reaction (Chan, Dec 2026; look only): its <paramref name="weight"/>,
        /// which <paramref name="side"/> of the attacker's it came from, and whether it pushes this fighter back far
        /// (<paramref name="pushedBack"/>: rules pushback_min). Call after <see cref="MarkHitHeight"/>.
        /// </summary>
        public void MarkHitLook(Weight weight, HitSide side, bool pushedBack)
        {
            LastHitWeight = weight == Weight.Energy ? Weight.Medium : weight;
            LastHitSide = side;
            LastHitPushedBack = pushedBack;
        }

        /// <summary>The weight of the latest hit that made this fighter reel (look only: its reaction; energy counts as medium).</summary>
        public Weight LastHitWeight { get; private set; } = Weight.Medium;

        /// <summary>Which of the attacker's hands or feet the latest hit came from (look only: its reaction turns away from it).</summary>
        public HitSide LastHitSide { get; private set; }

        /// <summary>True if the latest hit pushed this fighter back pushback_min or more (look only: the push-back stumble).</summary>
        public bool LastHitPushedBack { get; private set; }

        /// <summary>
        /// The frame of the current stun on which this fighter was slammed into a wall (look only: the wall reaction plays from
        /// there), or -1 if it hasn't been this stun.
        /// </summary>
        public int WallFrame { get; private set; } = -1;

        /// <summary>Slammed into a wall now (the duel has dealt it): the wall reaction plays from this frame of the stun.</summary>
        public void MarkWall() => WallFrame = State.IsStunned() ? StunTotalFrames - StunFramesLeft : -1;

        /// <summary>
        /// Knocked out (look only): frames since the hit that took the last HP, counted on by the game after the duel is over
        /// (<see cref="Combat.Duel.TickOver"/>), so the body falls and lands as a knockdown's does; -1 while standing.
        /// </summary>
        public int KoFrame { get; private set; } = -1;

        /// <summary>
        /// Knocked out by a blow it blocked (look only; Chan, 2026-12-24): nothing threw it back, so it gives way where it stands
        /// and drops face down, over <see cref="Fighters.DownRules.CollapseFrames"/>.
        /// </summary>
        public bool Collapses { get; private set; }

        /// <summary>Knocked out (look only): the frames from the hit until the body is on the floor.</summary>
        public int KoFallFrames => DownRules == null ? 0 : Collapses ? DownRules.CollapseFrames : DownRules.FallFrames;

        /// <summary>The blow it just blocked took its last HP: it collapses (<see cref="Collapses"/>). Nothing if it still stands.</summary>
        public void MarkBlockedKnockout()
        {
            if (Hp == 0 && DownRules != null && DownRules.CollapseFrames > 0) Collapses = true;
        }

        /// <summary>One more frame since the knockout (the duel is over; nothing else moves).</summary>
        public void TickKnockedOut()
        {
            if (Hp == 0 && KoFrame >= 0) KoFrame++;
        }

        /// <summary>The smallest and biggest body size a fighter can have, percent (see <see cref="SizePct"/>).</summary>
        public const int MinSizePct = 50, MaxSizePct = 200;

        /// <summary>
        /// Body size, percent of the stick figure's (Chan, 2026-12-14: the medium enemy, 武僧, bigger; brains.csv size; 100 for
        /// you and the dummy). A bigger copy of the same body with the same timing: its strikes and grabs reach this much further
        /// (centre to centre), its moves' step-ins, lunges and recovery steps carry it this much further, its walking steps are
        /// this much longer and take this much longer (the same speed), and it takes this much more room (min_distance, the two
        /// fighters' sizes averaged). Its quick steps, dashes and jumps, and the knockback it deals and takes, are unchanged.
        /// The game draws its figure and 3D model this much bigger.
        /// </summary>
        public int SizePct { get; private set; } = 100;

        /// <summary>Gives this fighter a body <paramref name="pct"/>% of the stick figure's (see <see cref="SizePct"/>).</summary>
        public void SetSize(int pct)
        {
            if (pct < MinSizePct || pct > MaxSizePct)
                throw new ArgumentOutOfRangeException(nameof(pct), pct, $"a body size is {MinSizePct}-{MaxSizePct}%");
            SizePct = pct;
        }

        /// <summary>The slowest and fastest a fighter can walk, percent (see <see cref="WalkPct"/>).</summary>
        public const int MinWalkPct = 30, MaxWalkPct = 200;

        /// <summary>Walking speed in a fight, percent of the rules' (brains.csv walk; 100 for you).</summary>
        public int WalkPct { get; private set; } = 100;

        /// <summary>Gives this fighter a walking speed (see <see cref="WalkPct"/>).</summary>
        public void SetWalk(int pct)
        {
            if (pct < MinWalkPct || pct > MaxWalkPct)
                throw new ArgumentOutOfRangeException(nameof(pct), pct, $"a walking speed is {MinWalkPct}-{MaxWalkPct}%");
            WalkPct = pct;
        }

        /// <summary>
        /// <paramref name="value"/> at this fighter's size (rounded): a length its body covers (a reach, a step) in centimetres,
        /// or how many frames its stride takes.
        /// </summary>
        public int Sized(int value) => SizedBy(value, SizePct);

        /// <summary><paramref name="value"/> at a body <paramref name="sizePct"/>% of the stick figure's, rounded (see <see cref="Sized"/>).</summary>
        public static int SizedBy(int value, int sizePct) =>
            sizePct == 100 ? value : (int)((value * (long)sizePct + (value >= 0 ? 50 : -50)) / 100);

        /// <summary>The farthest <paramref name="t"/> connects when this fighter starts it: its reach, step-in and lunge, at its size.</summary>
        public int FullReachCm(Technique t) => Sized(t.FullReachCm);

        /// <summary>
        /// Chan's 架势 (poise, hidden): what this fighter starts each fight with (<see cref="SetPoise"/>; 0 for you and light
        /// enemies). While <see cref="Poise"/> is above 0, a hit that doesn't take the last of it deals its damage only (no
        /// hitstun, push or knockdown; they aren't interrupted), and a grab can't catch them unless they're staggered.
        /// </summary>
        public int MaxPoise { get; private set; }

        /// <summary>Poise left. Poise that isn't broken never comes back; broken (0), it fills up again (see <see cref="PoiseBroken"/>).</summary>
        public int Poise { get; private set; }

        /// <summary>
        /// True from the hit that took the last of this fighter's poise until it fills back up: once they've been free (not
        /// reeling, down or getting up) the rules' poise_refill_frames in a row, it's back to <see cref="MaxPoise"/>.
        /// </summary>
        public bool PoiseBroken { get; private set; }

        private int _poiseRefillFrames;
        private int _poiseFreeFrames;

        /// <summary>Give this fighter <paramref name="max"/> poise, full, broken poise filling back up after <paramref name="refillFrames"/> free frames.</summary>
        public void SetPoise(int max, int refillFrames)
        {
            if (max < 0) throw new ArgumentOutOfRangeException(nameof(max), max, "poise cannot be negative");
            if (refillFrames < 0) throw new ArgumentOutOfRangeException(nameof(refillFrames), refillFrames, "cannot be negative");
            MaxPoise = Poise = max;
            _poiseRefillFrames = refillFrames;
            PoiseBroken = false;
            _poiseFreeFrames = 0;
        }

        /// <summary>
        /// A hit takes <paramref name="amount"/> poise. True if it took the last of it (the poise is broken: a stumble); false if
        /// some is left, or there was none to take.
        /// </summary>
        public bool TakePoiseDamage(int amount)
        {
            if (Poise <= 0 || amount <= 0) return false;
            Poise = Math.Max(0, Poise - amount);
            if (Poise > 0) return false;
            PoiseBroken = true;
            _poiseFreeFrames = 0;
            return true;
        }

        /// <summary>Broken poise counts the free frames in a row and fills back up after poise_refill_frames of them.</summary>
        private void RefillPoise()
        {
            if (!PoiseBroken) return;
            if (IsReeling || State == FighterState.Rising || State == FighterState.Rolling)
            {
                _poiseFreeFrames = 0;
                return;
            }
            if (++_poiseFreeFrames < _poiseRefillFrames) return;
            Poise = MaxPoise;
            PoiseBroken = false;
        }

        /// <summary>HP a 炼气 heal restored on the latest tick (0 on every other tick).</summary>
        public int HealedThisTick { get; private set; }

        /// <summary>
        /// Seal this fighter's 外功 for <paramref name="frames"/> frames from this tick. A seal already running for longer
        /// is kept (seals don't stack, they refresh).
        /// </summary>
        public void Seal(int frames)
        {
            if (frames < 0) throw new ArgumentOutOfRangeException(nameof(frames), frames, "a seal cannot be negative");
            frames = PointDuration(frames);
            if (frames > SealedFrames) SealedFrames = frames;
        }

        /// <summary>
        /// True if a debuff stops <paramref name="technique"/> right now: a 点穴 seal stops 外功, a 内功 seal 内功, no-grab 擒拿,
        /// and a movement lock or petrify 轻功.
        /// </summary>
        public bool IsSealedFrom(Technique technique) =>
            IsSealed && technique.Category == Category.Waigong || IsRooted && technique.Category == Category.Qinggong
            || IsNeigongSealed && technique.Category == Category.Neigong || IsGrabBanned && technique.IsGrab;

        /// <summary>
        /// True if <paramref name="technique"/> could start now as far as stamina, Qi and a 点穴 seal go
        /// (not whether the fighter is free).
        /// </summary>
        public bool CanUse(Technique technique) =>
            CanAfford(technique) && !IsSealedFrom(technique);

        /// <summary>The quick step's numbers, or null when this fighter can't quick-step.</summary>
        public QuickStepRules? QuickStepRules { get; }

        /// <summary>Which way the current quick step goes; <see cref="StepDirection.None"/> when not stepping.</summary>
        public StepDirection QuickStepDirection { get; private set; }

        /// <summary>Frame within the current quick step, 0-based. -1 when not stepping.</summary>
        public int QuickStepFrame { get; private set; } = -1;

        /// <summary>
        /// Running (Chan, Dec 2026): double-tap a direction and keep the second press held, and once the quick step's slide is over
        /// the fighter runs (<see cref="IsRunning"/>), steered any way the stick is held, facing the way it goes, until the stick is
        /// let go (then <see cref="IsStoppingRun"/>: it brakes, settles and turns back to the opponent). The duel runs it
        /// (rules run_*); the fighter stays <see cref="FighterState.Idle"/> throughout, so any move, guard or step starts at once
        /// and ends it. Only fighters given it run (the player; the game sets this): the CPU never does.
        /// </summary>
        public bool CanRun { get; set; }

        /// <summary>True while running (see <see cref="CanRun"/>).</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Frame of the stop after a run, 0-based; -1 when not stopping.</summary>
        public int RunStopFrame { get; private set; } = -1;

        /// <summary>True while braking to a stop after a run (<see cref="RunStopFrame"/>).</summary>
        public bool IsStoppingRun => RunStopFrame >= 0;

        /// <summary>The way the run goes (or went, while stopping), across the floor. Zero when not running.</summary>
        public FloorPoint RunWay { get; private set; }

        private int _runSixtieths;

        /// <summary>Start running <paramref name="way"/> (from the end of a quick step's slide: the step's recovery is skipped).</summary>
        internal void StartRun(FloorPoint way)
        {
            if (State == FighterState.QuickStep)
            {
                EndQuickStep();
                State = FighterState.Idle;
            }
            IsRunning = true;
            RunStopFrame = -1;
            RunWay = way;
            _runSixtieths = 0;
        }

        /// <summary>Run on <paramref name="way"/> this tick, paying <paramref name="staminaPerSecond"/> (run_stamina) as it goes.</summary>
        internal void KeepRunning(FloorPoint way, int staminaPerSecond)
        {
            RunWay = way;
            _runSixtieths += staminaPerSecond;
            int points = _runSixtieths / Sim.TicksPerSecond;
            _runSixtieths %= Sim.TicksPerSecond;
            LoseStamina(points);
        }

        /// <summary>Let go: brake to a stop (frame 0 of the stop).</summary>
        internal void StopRunning()
        {
            IsRunning = false;
            RunStopFrame = 0;
        }

        /// <summary>One more frame of the stop; it ends after <paramref name="totalFrames"/>.</summary>
        internal void AdvanceRunStop(int totalFrames)
        {
            if (++RunStopFrame >= totalFrames) EndRun();
        }

        /// <summary>No longer running or stopping (a move, a hit, a step, the stop done).</summary>
        public void EndRun()
        {
            IsRunning = false;
            RunStopFrame = -1;
            RunWay = FloorPoint.Zero;
            _runSixtieths = 0;
        }

        /// <summary>A quick step asked for while busy and not used yet, or <see cref="StepDirection.None"/>.</summary>
        public StepDirection BufferedStep { get; private set; }

        private int _bufferedStepTicksLeft;

        /// <summary>The stick held on the current tick (set by <see cref="Tick"/>), for aiming a dash.</summary>
        private MoveInput _stick;

        /// <summary>Which way the current dash goes, relative to the lock-on (out of 100, like <see cref="MoveInput"/>). 0, 0 when not dashing.</summary>
        public int DashForward { get; private set; }

        /// <summary>The sideways part of the current dash's way (negative is left).</summary>
        public int DashRight { get; private set; }

        /// <summary>
        /// Chan's side attack (罗汉拳 Lv3 B): which way the current move circles round the other fighter (<see cref="Technique.CircleCm"/>),
        /// 1 to the right, -1 to the left (the stick when it started; left with none, the way it's posed). 0 for a move that
        /// doesn't circle.
        /// </summary>
        public int CircleWay { get; private set; }

        /// <summary>
        /// True while this fighter's move plays its key poses mirrored, left for right (look only). Chan's side attack (罗汉拳 Lv3 B)
        /// is posed circling to the left (the right leg cuts across, a right back-hand chop, a clockwise spin); circling to the
        /// right plays it mirrored, and so do the upgrade-only hits it chains into (its cross-legged punch). The string's own hits
        /// after them (罗汉拳 3 and 4) play as posed.
        /// </summary>
        public bool PosesMirrored { get; private set; }

        /// <summary>True on the wind-up frames of a move that circles round the other fighter (<see cref="Technique.CircleCm"/>).</summary>
        public bool IsCircling => State == FighterState.Startup && Technique!.CircleCm > 0;

        /// <summary>
        /// The hit a fresh press of <paramref name="move"/> (the move on a button) starts, by the stick (Chan's 罗汉拳 Lv3): held to the
        /// left or right, its <see cref="Technique.Sideways"/> hit; held toward the opponent, its <see cref="Technique.Forward"/> hit;
        /// held away from it, its <see cref="Technique.Back"/> hit (鹤形拳 Lv1 A); else (or when that hit can't be used now) the move itself.
        /// </summary>
        public Technique Directional(Technique move)
        {
            if (move == null) throw new ArgumentNullException(nameof(move));
            if (!_stick.IsWalking || Loadout.Book == null) return move;
            var mine = Loadout.Effective(move);
            int forward = _stick.Forward, right = Math.Abs(_stick.Right);
            string id = mine.Sideways.Length > 0 && right > 0 && right >= Math.Abs(forward) ? mine.Sideways
                : mine.Forward.Length > 0 && forward > 0 && forward > right ? mine.Forward
                : mine.Back.Length > 0 && forward < 0 && -forward > right ? mine.Back : "";
            var variant = id.Length > 0 ? Loadout.Book.Find(id) : null;
            return variant != null && CanUse(variant) ? variant : move;
        }

        /// <summary>
        /// 纵云梯: how many frames the jump button was held from take-off before it was let go (the <see cref="Combat.Duel"/> cuts
        /// the rise short from there), or -1 while it is still held (or not jumping). Pressing it again in the air changes nothing.
        /// </summary>
        public int JumpRiseFrames { get; private set; } = -1;

        /// <summary>
        /// 纵云梯 let go early: its lower arc is back on the floor, so it skips on to the jump's landing frame (its last frame in the
        /// air, which the landing pose is keyed to) and lands. Called by the <see cref="Combat.Duel"/>.
        /// </summary>
        public void SkipToJumpLanding()
        {
            if (!IsAirborne) return;
            MoveFrame = Technique!.DashFrames - 1;
            State = PhaseAt(Technique, MoveFrame);
        }

        /// <summary>True while strikes pass through this fighter: the invincible frames at the start of a move such as a 轻功 dash.</summary>
        public bool IsInvincible =>
            State.IsInMove() && Technique!.IsInvincible(MoveFrame) || State == FighterState.Rising || State == FighterState.Rolling
            || State == FighterState.QuickStep && QuickStepFrame < QuickStepRules!.InvincibleFrames;

        /// <summary>
        /// True while in the air: in a 纵云梯 leap or its double jump (startup and active frames), or dropping in a dive kick (its
        /// startup frames). Passes over the other fighter.
        /// </summary>
        public bool IsAirborne =>
            State.IsInMove() && (Technique!.IsJump ? MoveFrame < Technique.DashFrames : Technique.Air && MoveFrame < Technique.StartupFrames);

        /// <summary>
        /// While in a jump's air move (its double jump or its dive kick): the jump it came out of, as this fighter's levels made it
        /// (its landing buff still counts). Null otherwise.
        /// </summary>
        public Technique? AirParent { get; private set; }

        /// <summary>True on the tick a double jump or a dive kick started in the air (the Duel notes how high it started).</summary>
        public bool AirMoveStartedThisTick { get; private set; }

        /// <summary>True while in a dive kick's drop or after (an air move that isn't a jump).</summary>
        public bool IsDiveKicking => State.IsInMove() && Technique!.Air && !Technique.IsJump;

        /// <summary>Ticks since the current move started, counting the ticks a 硬气功 guard is held on its last active frame. -1 when not in a move.</summary>
        public int MoveTicks { get; private set; } = -1;

        /// <summary>True while a 硬气功 guard is held up (on its last active frame, the button held, not out of breath).</summary>
        public bool IsHoldingGuard =>
            State.IsInMove() && Technique!.IsGuard && MoveFrame == Technique.StartupFrames + Technique.ActiveFrames - 1 && _held && !IsExhausted;

        /// <summary>
        /// True while held in a ready stance (<see cref="Data.Technique.Ready"/>, 鹤形拳 1): on its first recovery frame, where it
        /// stays until its button is pressed again (the next hit), a quick step or a 轻功 move cuts it (evade_cancel), or a hit
        /// interrupts it. The Duel keeps it facing the other fighter.
        /// </summary>
        public bool IsHoldingReady =>
            State == FighterState.Recovery && Technique!.Ready && MoveFrame == Technique.StartupFrames + Technique.ActiveFrames;

        /// <summary>
        /// A jumping strike (look only; techniques.csv hop, 鹤形拳's kick): how high this fighter's leap lifts the body off the
        /// floor this tick, in cm. It leaves the floor on the move's hop_from frame, peaks halfway and is down on its first
        /// recovery frame, in an arc. 0 otherwise. Hits ignore it. The figure stands its feet on the leap's height, not the floor.
        /// </summary>
        public int HopLiftCm
        {
            get
            {
                var t = Technique;
                if (!State.IsInMove() || t == null || t.HopCm == 0) return 0;
                int total = t.StartupFrames + t.ActiveFrames - t.HopFromFrame, p = MoveFrame - t.HopFromFrame;
                if (total <= 0 || p <= 0 || p >= total) return 0;
                return (int)(4L * t.HopCm * p * (total - p) / ((long)total * total));
            }
        }

        /// <summary>True while a held 硬气功 guard may walk (硬气功 Lv2 B): the Duel walks it, and it keeps facing the other fighter.</summary>
        public bool CanGuardWalk => IsHoldingGuard && Technique!.Level.GuardWalk;

        /// <summary>True in a 瞬身术's recovery when 瞬身术 Lv2 A lets its button dash once more (not after the second).</summary>
        public bool CanDashAgain =>
            State == FighterState.Recovery && Technique!.IsDash && !Technique.IsJump && Technique.Level.DashTwice && StringHit == 1;

        /// <summary>True while in a 轻功 dash (its slide or its recovery).</summary>
        public bool IsDashing => State.IsInMove() && Technique!.IsDash;

        /// <summary>
        /// True while a 轻功 dash that isn't a jump is in the air: its active frames (瞬身术's leap; its run-up, the startup, is on
        /// the floor, Chan 2026-12-10). Look only: the slide and its hits are the same as on the floor.
        /// </summary>
        public bool IsInDashFlight => IsDashing && !Technique!.IsJump && MoveFrame >= Technique.StartupFrames && MoveFrame < Technique.DashFrames;

        /// <summary>
        /// True on the tick a 瞬身术 dash (a 轻功 dash, not a 纵云梯 jump) starts, invincible and not out of hitstun: started inside
        /// a strike's wedge late in its wind-up, it's an early just dodge (see <see cref="Combat.Duel"/>).
        /// </summary>
        public bool DashStartedThisTick =>
            IsDashing && !Technique!.IsJump && MoveFrame == 0 && IsInvincible && !EscapedHitstun;

        /// <summary>True while the current move was started out of hitstun (a combo escape). Such a dash never earns a just dodge.</summary>
        public bool EscapedHitstun { get; private set; }

        /// <summary>The stamina numbers, or null when this fighter doesn't use stamina (an enemy with a stun gauge).</summary>
        public StaminaRules? StaminaRules { get; private set; }

        public bool UsesStamina => StaminaRules != null;

        /// <summary>Max stamina; 0 when stamina is off.</summary>
        public int MaxStamina => StaminaRules?.Max ?? 0;

        /// <summary>Current stamina, from <see cref="MaxStamina"/> down to 0.</summary>
        public int Stamina { get; private set; }

        /// <summary>
        /// True from the tick stamina reaches 0 until it is back up to exhausted_until. An exhausted
        /// fighter can't start moves that cost stamina, walks slower and takes extra damage.
        /// </summary>
        public bool IsExhausted { get; private set; }

        /// <summary>
        /// Chan's stun gauge (Dec 2026), or null for a fighter without one (you). An enemy given one (<see cref="UseStunGauge"/>)
        /// has no stamina: its moves are free and it never tires. Hits wear the gauge down (<see cref="TakeStunDamage"/>); at 0 it
        /// is dizzy for <see cref="Fighters.StunRules.DizzyFrames"/> (<see cref="DizzyFramesLeft"/>), then the gauge is full again.
        /// </summary>
        public StunRules? StunRules { get; private set; }

        /// <summary>True for an enemy with a stun gauge (and no stamina).</summary>
        public bool HasStunGauge => StunRules != null;

        /// <summary>The full stun gauge; 0 without one.</summary>
        public int MaxStunGauge => StunRules?.Max ?? 0;

        /// <summary>Stun gauge left, from <see cref="MaxStunGauge"/> down to 0 (0 through a dizzy).</summary>
        public int StunGauge { get; private set; }

        /// <summary>
        /// Frames of the stun break's dizzy left (0 = not dizzy from a stun break). Through it the fighter can't act, escape, rise
        /// by a button or roll; hits react as usual and the time runs on through them (on the floor too), and whenever nothing else
        /// holds them they stand in <see cref="FighterState.Dizzy"/>, the head shaking. It ends with the gauge full again.
        /// </summary>
        public int DizzyFramesLeft { get; private set; }

        /// <summary>True through the stun break's dizzy (<see cref="DizzyFramesLeft"/>).</summary>
        public bool IsStunDizzy => DizzyFramesLeft > 0;

        /// <summary>Stun gauge lost on this tick, for the screen.</summary>
        public int StunLostThisTick { get; private set; }

        /// <summary>True on the tick the stun gauge reached 0 (the dizzy started), for the screen and the feel.</summary>
        public bool StunBrokeThisTick { get; private set; }

        /// <summary>
        /// Look only: frames since the blow that broke the stun gauge (0 on its tick), through its reel and the dizzy after it; -1 when
        /// not dizzy, or once something else has struck, held or felled the fighter since.
        /// </summary>
        public int StunBreakFrame { get; private set; } = -1;

        /// <summary>True on the tick a stun break's dizzy ran out (the gauge is full again).</summary>
        public bool DizzyEndedThisTick { get; private set; }

        /// <summary>Stun regen owed but not yet paid, in sixtieths of a point.</summary>
        private int _stunSixtieths;

        /// <summary>
        /// Make this fighter an enemy with a stun gauge (Chan, Dec 2026): stamina off (moves free, never exhausted), the gauge full.
        /// </summary>
        public void UseStunGauge(StunRules rules)
        {
            StunRules = rules ?? throw new ArgumentNullException(nameof(rules));
            StaminaRules = null;
            Stamina = 0;
            IsExhausted = false;
            StunGauge = rules.Max;
            DizzyFramesLeft = 0;
            StunBreakFrame = -1;
            _stunSixtieths = 0;
        }

        /// <summary>
        /// A hit (or a drain) takes <paramref name="amount"/> from the stun gauge (never below 0). Nothing while dizzy, KO'd or
        /// without a gauge. Reaching 0 breaks it: dizzy for stun_dizzy_frames, the poise gone with it (so every hit makes them
        /// reel and a grab catches). Reeling, held or on the floor, the dizzy shows once that's over; otherwise it starts now,
        /// stopping whatever they were doing. Returns the stun taken.
        /// </summary>
        public int TakeStunDamage(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "stun damage cannot be negative");
            if (!HasStunGauge || amount == 0 || IsStunDizzy || Hp == 0) return 0;
            int taken = Math.Min(amount, StunGauge);
            StunGauge -= taken;
            StunLostThisTick += taken;
            if (StunGauge > 0) return taken;
            DizzyFramesLeft = StunRules!.DizzyFrames;
            StunBrokeThisTick = true;
            StunBreakFrame = State.IsGroundState() || State == FighterState.Grabbed ? -1 : 0;
            _stunSixtieths = 0;
            if (MaxPoise > 0)
            {
                Poise = 0;
                PoiseBroken = true;
                _poiseFreeFrames = 0;
            }
            if (!State.IsStunned() && !State.IsGroundState()) Stun(FighterState.Dizzy, DizzyFramesLeft);
            return taken;
        }

        /// <summary>
        /// The stun break's dizzy, a tick on (after <see cref="Advance"/>): it counts down; when it runs out the gauge is full again
        /// and a fighter standing dizzy is free. Until then, a fighter whatever held them let go of (a hit's hitstun over, risen
        /// from the floor, released) is back in <see cref="FighterState.Dizzy"/> for the time left.
        /// </summary>
        private void TickDizzy()
        {
            if (DizzyFramesLeft <= 0) return;
            if (StunBreakFrame >= 0) StunBreakFrame++;
            if (--DizzyFramesLeft == 0)
            {
                StunBreakFrame = -1;
                StunGauge = MaxStunGauge;
                DizzyEndedThisTick = true;
                if (State == FighterState.Dizzy)
                {
                    StunFramesLeft = 0;
                    State = FighterState.Idle;
                }
                return;
            }
            if (State == FighterState.Idle) Stun(FighterState.Dizzy, DizzyFramesLeft);
        }

        /// <summary>
        /// The stun gauge comes back stun_regen a second (Chan), only while standing idle or walking: a move, a quick step, a run,
        /// reeling, held, on the floor or getting up all freeze it until they're over. Not through a dizzy (it refills at the end).
        /// </summary>
        private void RegenStun()
        {
            if (!HasStunGauge || IsStunDizzy || StunGauge >= MaxStunGauge || State != FighterState.Idle || IsRunning || IsStoppingRun)
            {
                _stunSixtieths = 0;
                return;
            }
            _stunSixtieths += StunRules!.RegenPerSecond;
            int points = _stunSixtieths / Sim.TicksPerSecond;
            _stunSixtieths %= Sim.TicksPerSecond;
            StunGauge = Math.Min(MaxStunGauge, StunGauge + points);
        }

        /// <summary>Ticks in a row with no move and no stamina lost (counts up to the regen delay).</summary>
        private int _restTicks;

        /// <summary>Regen owed but not yet paid, in sixtieths of a point.</summary>
        private int _regenSixtieths;

        /// <summary>Max Qi; 0 when Qi is off.</summary>
        public int MaxQi { get; }

        /// <summary>Current Qi, from 0 up to <see cref="MaxQi"/>.</summary>
        public int Qi { get; private set; }

        public int MaxHp { get; }

        /// <summary>Current HP, from <see cref="MaxHp"/> down to 0.</summary>
        public int Hp { get; private set; }

        /// <summary>True once HP reaches 0.</summary>
        public bool IsDown => Hp == 0;

        /// <summary>
        /// Where the fighter stands on the floor, in floor units (1/60 cm). Set by whoever moves the
        /// fighter: the <see cref="Combat.Duel"/>.
        /// </summary>
        public FloorPoint Position { get; set; }

        /// <summary>Where the fighter stands along X, in whole centimetres (rounded). Setting it keeps Z.</summary>
        public int XCm
        {
            get => Position.XCm;
            set => Position = new FloorPoint(value * FloorPoint.UnitsPerCm, Position.Z);
        }

        /// <summary>Where the fighter stands along Z, in whole centimetres (rounded). Setting it keeps X.</summary>
        public int ZCm
        {
            get => Position.ZCm;
            set => Position = new FloorPoint(Position.X, value * FloorPoint.UnitsPerCm);
        }

        /// <summary>
        /// Which way the fighter faces: a direction on the floor (any length, never zero). The
        /// <see cref="Combat.Duel"/> keeps it on the other fighter (auto lock-on), except during a move,
        /// which keeps the aim it took on the tick it started: a strike goes where it was aimed.
        /// </summary>
        public FloorPoint Facing
        {
            get => _facing;
            set => _facing = value.IsZero ? _facing : value;
        }

        private FloorPoint _facing = new FloorPoint(1, 0);

        /// <summary>True once the current move's hit has connected. A move hits at most once.</summary>
        public bool HitLanded { get; private set; }

        public FighterState State { get; private set; } = FighterState.Idle;

        /// <summary>The technique being performed, or null when idle or stunned.</summary>
        public Technique? Technique { get; private set; }

        /// <summary>The slot the current technique was started from.</summary>
        public Slot? Slot { get; private set; }

        /// <summary>Frame within the current technique, 0-based. -1 when not in a move.</summary>
        public int MoveFrame { get; private set; } = -1;

        /// <summary>
        /// The move ends (back to idle) when <see cref="MoveFrame"/> reaches this: the technique's total frames,
        /// or fewer once a hit with hit_recovery lands (<see cref="CutRecoveryOnHit"/>). -1 when not in a move.
        /// </summary>
        public int MoveEndFrame { get; private set; } = -1;

        /// <summary>Frames of stun left. 0 when not stunned.</summary>
        public int StunFramesLeft { get; private set; }

        public bool CanAct => State == FighterState.Idle;

        /// <summary>How many ticks an unused press is kept for.</summary>
        public int InputBufferFrames { get; }

        /// <summary>The newest press not used yet, or <see cref="SlotInput.None"/>.</summary>
        public SlotInput Buffered { get; private set; } = SlotInput.None;

        /// <summary>Ticks the buffered press has left. 0 when nothing is buffered.</summary>
        public int BufferedTicksLeft { get; private set; }

        /// <summary>True while the current move is its Qi-empowered version (spent its empower_qi when it started).</summary>
        public bool Empowered { get; private set; }

        /// <summary>
        /// True while hits can't interrupt this fighter: an empowered move with hyper armor, or a move a skill level gave hyper
        /// armor (<see cref="LevelEffects.Armor"/>), in its startup or active frames; or, whatever it does, while 佛心法 Lv3 A's
        /// armor lasts (<see cref="ArmorBuffFrames"/>). Hits still deal damage. Parries and clashes still work on it.
        /// </summary>
        public bool HasArmor =>
            ArmorBuffFrames > 0 && !IsDown
            || (State == FighterState.Startup || State == FighterState.Active)
            && (Empowered && Technique!.EmpowerArmor || Technique!.Level.Armor);

        /// <summary>
        /// 通背拳 Lv3 A (Chan, 2026-12-28): in a move whose level shrugs off light hits, from its first frame to its last, a light
        /// <paramref name="strike"/> deals its damage and nothing else. A medium, heavy or energy one works as always.
        /// </summary>
        public bool ShrugsOff(Technique? strike) =>
            strike != null && strike.Weight == Weight.Light && State.IsInMove() && Technique!.Level.LightArmor;

        /// <summary>通背拳 Lv3 B (Chan, 2026-12-28): in a move whose level can't be grabbed, from its first frame to its last.</summary>
        public bool IgnoresGrabs => State.IsInMove() && Technique!.Level.IgnoreGrabs;

        /// <summary>Which hit of the current string this is: 1 for a fresh start, 2 after one chain, and so on. 0 when not in a move.</summary>
        public int StringHit { get; private set; }

        /// <summary>
        /// True on recovery frames where pressing <see cref="Slot"/> starts the next hit of the string, or (Chan) another attack's
        /// slot chains into that move (<see cref="ChainInto"/>). Never after a 擒拿 grab: a grab ends the chain.
        /// </summary>
        public bool InChainWindow =>
            (State == FighterState.Recovery || PerfectOpen)
            && (Technique!.HasNext || Technique.Chains && !Technique.IsGrab)
            && (PerfectOpen || MoveFrame - Technique.StartupFrames - Technique.ActiveFrames < Technique.ChainWindowFrames);

        /// <summary>
        /// Chan (2026-12-26): a perfect parry or a perfect clash lets this fighter act at once: the parry's own recovery is cut to a
        /// frame, and the clashing move can be cut into anything from the clash on (<see cref="PerfectOpen"/>). The player only; set by the game.
        /// </summary>
        public bool CancelsPerfect { get; set; }

        /// <summary>
        /// True from a perfect clash won with <see cref="CancelsPerfect"/> until its move is over: any press cuts the rest short, the
        /// string's next hit, another attack (from its first hit where it doesn't chain), a guard, a step or a 轻功. With no press it plays out as always.
        /// </summary>
        public bool PerfectOpen => _perfectOpen && State.IsInMove();

        private bool _perfectOpen;

        /// <summary>This fighter's strike just won a perfect clash (<see cref="PerfectOpen"/>).</summary>
        public void MarkPerfectClash() => _perfectOpen = CancelsPerfect && State.IsInMove();

        /// <summary>
        /// The hit pressing <paramref name="slot"/> would chain into on this tick, or null: in the chain window, the string's own
        /// slot goes on to its next hit; another attack's slot (Chan) goes into that move's next hit in line with a higher chain
        /// number than the hit now ending. Only a hit this fighter can use now (stamina, Qi, seals).
        /// </summary>
        public Technique? ChainInto(Slot slot)
        {
            if (!InChainWindow || Loadout.Book == null) return null;
            var t = Technique!;
            Technique? into;
            if (slot == Slot)
                into = t.AutoChain ? null : t.HasNext ? Loadout.Book.NextOf(t)
                    // (a variant that ends there, 罗汉拳's charged 4th: on to a 5th its string has by now, like from any other move)
                    : t.Chains && !t.IsGrab ? Loadout.ChainEntry(slot, t.ChainNumber) : null;
            else
                into = MixInto(slot) ?? (t.Chains && !t.IsGrab ? Loadout.ChainEntry(slot, t.ChainNumber) : null);
            // 虎形拳 Lv3 (Chan, 2026-12-17): a later hit may have stick variants too (its 2nd hit: toward them a double punch, to
            // the side the claw sweeps), picked by the stick as it is chained into, like a fresh press's (Directional).
            if (into != null && CanUse(into)) into = Directional(into);
            return into != null && CanUse(into) ? into : null;
        }

        /// <summary>
        /// Chan (2026-12-23, 虎鹤双形): the finisher the move under way and the one on <paramref name="slot"/> share, or null. Only
        /// straight from one to the other: what counts is the move the current hit belongs to (its button's), so 虎形拳 1, 扫堂腿 2,
        /// 鹤形拳 has none, and 罗汉拳 1, 虎形拳 2, 鹤形拳 has. It takes the place of the other move's next hit in line, from any hit.
        /// </summary>
        private Technique? MixInto(Slot slot)
        {
            var t = Technique!;
            if (!MixesMoves || !t.Chains || t.IsGrab || Slot == null || Loadout.Book == null) return null;
            var from = Loadout[Slot.Value];
            var to = Loadout[slot];
            if (from == null || to == null) return null;
            var mix = Loadout.Book.MixOf(from.Id, to.Id);
            // A higher number, as for every link: so never out of the finisher itself.
            return mix != null && mix.ChainNumber > t.ChainNumber ? mix : null;
        }

        /// <summary>
        /// 无招如意 (窍门, Chan): the move pressing <paramref name="slot"/> would qi-chain into on this tick, or null. In the chain
        /// window of a numbered hit (never a grab's, nor a hit whose string goes on by itself) where <see cref="ChainInto"/> has
        /// nothing, an attack (a move with a chain number) starts again from its first hit, for the knack's qi_cost Qi on top
        /// of what the move costs: after a finisher (5), a lower or equal number, or the same string over again.
        /// </summary>
        public Technique? QiChainInto(Slot slot)
        {
            var knack = Loadout.KnackOf(KnackIds.WuzhaoRuyi);
            if (knack == null || !InChainWindow || ChainInto(slot) != null) return null;
            var t = Technique!;
            if (!t.Chains || t.IsGrab || t.AutoChain) return null;
            var move = Loadout[slot];
            if (move == null || !move.Chains) return null;
            int cost = knack.Value("qi_cost");
            if (Qi < cost + Loadout.Effective(move).QiCost) return null;
            return CanUse(move) ? move : null;
        }

        /// <summary>Pay 无招如意's Qi and start <paramref name="move"/> from its first hit as the next link of the chain, marked 气.</summary>
        private void StartQiChain(Slot slot, Technique move)
        {
            int hit = StringHit + 1;
            int landed = StringHitsLanded;
            bool connected = StringConnected;
            Qi -= Loadout.KnackOf(KnackIds.WuzhaoRuyi)!.Value("qi_cost");
            Start(slot, move, chained: true, qiChain: true);
            StringHit = hit;
            StringHitsLanded = landed;
            StringConnected = connected;
        }

        /// <summary>Start <paramref name="into"/> as the next link of the current chain (from <paramref name="slot"/>).</summary>
        private void StartChained(Slot slot, Technique into)
        {
            bool own = slot == Slot;
            int hit = StringHit + 1;
            int landed = StringHitsLanded;
            bool connected = StringConnected;
            int ownHits = own ? _ownHits + 1 : 1, ownLanded = own ? _ownLanded : 0;
            Start(slot, into, chained: true);
            StringHit = hit;
            StringHitsLanded = landed;
            StringConnected = connected;
            _ownHits = ownHits;
            _ownLanded = ownLanded;
        }

        /// <summary>
        /// The state the fighter will be in on the next tick before any input is used: what
        /// <see cref="Tick"/> would leave them in if nothing were pressed and nothing buffered.
        /// Lets an AI decide this tick's press from what the fighter will be doing.
        /// </summary>
        public FighterState NextState()
        {
            if (IsHolding) return State;
            if (State == FighterState.KnockedDown) return State;
            if (State == FighterState.Rising || State == FighterState.Rolling)
                return GetUpFrame + 1 >= GetUpTotalFrames ? FighterState.Idle : State;
            if (State == FighterState.QuickStep)
                return QuickStepFrame + 1 >= QuickStepRules!.TotalFrames ? FighterState.Idle : FighterState.QuickStep;
            if (IsHoldingReady) return State;
            if (State.IsInMove())
                return MoveFrame + 1 >= MoveEndFrame ? FighterState.Idle : PhaseAt(Technique!, MoveFrame + 1);
            if (State.IsStunned())
                return StunFramesLeft <= 1 ? FighterState.Idle : State;
            return State;
        }

        /// <summary>
        /// Advance one frame, then act on this tick's slot presses (or a buffered one) if free to, then
        /// start a quick step if asked (or one is buffered) and still free, then regain stamina.
        /// <paramref name="walking"/> says the fighter is being told to walk this tick, which only matters
        /// for the regen rate. <paramref name="stick"/> is the stick held this tick, which aims a 轻功 dash started on it.
        /// </summary>
        public void Tick(SlotInput input, bool walking = false, StepDirection quickStep = StepDirection.None, MoveInput stick = default)
        {
            _stick = stick;
            HealedThisTick = 0;
            BuffedThisTick = false;
            ThrewThisTick = false;
            GrabStrikeThisTick = false;
            GrabBreakWith = null;
            CleansedThisTick = false;
            AirMoveStartedThisTick = false;
            SecondWindThisTick = 0;
            LastStandThisTick = 0;
            StunLostThisTick = 0;
            StunBrokeThisTick = false;
            DizzyEndedThisTick = false;
            if (SealedFrames > 0) SealedFrames--;
            if (CrippledFrames > 0) CrippledFrames--;
            if (PetrifiedFrames > 0) PetrifiedFrames--;
            if (NeigongSealedFrames > 0) NeigongSealedFrames--;
            if (NoGrabFrames > 0) NoGrabFrames--;
            if (BlindedFrames > 0) BlindedFrames--;
            if (AttackDownFrames > 0 && --AttackDownFrames == 0) AttackDownPct = 100;
            if (DefenseDownFrames > 0 && --DefenseDownFrames == 0) DefenseDownPct = 100;
            if (ArmorBuffFrames > 0) ArmorBuffFrames--;
            if (HasteFrames > 0) HasteFrames--;
            if (BuffFramesLeft > 0 && --BuffFramesLeft == 0) BuffDamagePct = 100;
            _held = Slot != null && input.IsHeld(Slot.Value);
            if (!_held) _chargeHeld = false;
            Advance();
            StanceRecovery();
            TickDizzy();
            if (!IsReeling) ComboHitsTaken = 0;
            RefillPoise();
            TryAutoChain();

            if (State == FighterState.KnockedDown)
            {
                TryGetUp(input);
                Regen(walking);
                RegenStun();
                return;
            }

            input = KeepChainPresses(input);

            if (TryAct(input) || TryAct(Buffered))
                ClearBuffer();
            else
                KeepBuffered(input);

            if (TryQuickStep(quickStep) || TryQuickStep(BufferedStep))
            {
                BufferedStep = StepDirection.None;
                _bufferedStepTicksLeft = 0;
            }
            else if (quickStep != StepDirection.None && InputBufferFrames > 0)
            {
                BufferedStep = quickStep;
                _bufferedStepTicksLeft = InputBufferFrames;
            }
            else if (_bufferedStepTicksLeft > 0 && --_bufferedStepTicksLeft == 0)
            {
                BufferedStep = StepDirection.None;
            }

            Regen(walking);
            RegenStun();
        }

        private int _stanceTicks; // ticks held in the current ready stance

        /// <summary>
        /// 鹤形拳 Lv3 (Chan, 2026-12-24): held in a ready stance with an enemy about, Qi comes back a tenth of an icon at a time, or
        /// HP a point at a time.
        /// </summary>
        private void StanceRecovery()
        {
            if (!IsHoldingReady || AtEase || _playingOut)
            {
                _stanceTicks = 0;
                return;
            }
            _stanceTicks++;
            var level = Technique!.Level;
            if (level.StanceQiFrames > 0)
                GainQi(_stanceTicks * QiIcons.Tenths / level.StanceQiFrames - (_stanceTicks - 1) * QiIcons.Tenths / level.StanceQiFrames);
            if (level.StanceHealFrames > 0 && _stanceTicks % level.StanceHealFrames == 0) RestoreHp(1);
        }

        /// <summary>
        /// Attack presses kept for a hit that plays out before it chains (<see cref="Technique.ChainAt"/>, 扫堂腿 1, Chan), from its
        /// first hit frame until it may chain. Empty otherwise.
        /// </summary>
        private SlotInput _keptChain = SlotInput.None;

        /// <summary>True while an attack pressed now is kept for the chain (<see cref="Technique.ChainAt"/>): from the hit's first
        /// hit frame until ChainAt recovery frames have played.</summary>
        public bool KeepsChainPress =>
            State.IsInMove() && !PerfectOpen && Technique!.ChainAt > 0
            && (State == FighterState.Active || State == FighterState.Recovery && RecoveryFrame < Technique.ChainAt);

        /// <summary>The frame of the recovery the current move is on (0 = its first), or -1 before it.</summary>
        private int RecoveryFrame => State == FighterState.Recovery ? MoveFrame - Technique!.StartupFrames - Technique.ActiveFrames : -1;

        /// <summary>
        /// Chan (扫堂腿 1 plays out before kick 2): while <see cref="KeepsChainPress"/>, the attack presses of this tick (and any
        /// waiting in the buffer) are taken out and kept; once the hit may chain, they come back as this tick's presses.
        /// Returns the presses to act on now.
        /// </summary>
        private SlotInput KeepChainPresses(SlotInput input)
        {
            if (KeepsChainPress)
            {
                byte attacks = 0;
                foreach (var slot in Slots.All)
                {
                    var move = Loadout[slot];
                    if (slot == Slot || move != null && move.Chains) attacks |= (byte)(1 << (int)slot);
                }
                byte kept = (byte)((input.Bits | Buffered.Bits) & attacks);
                if (kept == 0) return input;
                _keptChain = new SlotInput((byte)(_keptChain.Bits | kept), 0);
                if ((Buffered.Bits & attacks) != 0)
                {
                    byte rest = (byte)(Buffered.Bits & ~attacks);
                    if (rest == 0) ClearBuffer();
                    else Buffered = new SlotInput(rest, Buffered.HeldBits);
                }
                return new SlotInput((byte)(input.Bits & ~attacks), input.HeldBits);
            }
            if (!_keptChain.Any) return input;
            var back = _keptChain;
            _keptChain = SlotInput.None;
            return InChainWindow ? new SlotInput((byte)(input.Bits | back.Bits), input.HeldBits) : input;
        }

        /// <summary>
        /// One frame of the winner after the fight is over (Chan, 2026-12-14): its current move plays on, through its hit and
        /// recovery, back into its stance (a reel, a step or a landing likewise), acting on nothing new: no press, buffered or
        /// kept for a chain, no quick step, no auto-chained next hit. The duel moves it as the move says, and nothing it does
        /// hits.
        /// </summary>
        internal void TickPlayOut()
        {
            ClearBuffer();
            _keptChain = SlotInput.None;
            BufferedStep = StepDirection.None;
            _bufferedStepTicksLeft = 0;
            _playingOut = true;
            try
            {
                Tick(SlotInput.None);
            }
            finally
            {
                _playingOut = false;
            }
        }

        private bool _playingOut; // TickPlayOut: no next hit starts by itself

        /// <summary>无相劫指: on the first chain frame of an auto-chained hit, the next hit starts by itself.</summary>
        private void TryAutoChain()
        {
            if (_playingOut) return;
            if (State != FighterState.Recovery || !Technique!.AutoChain || !Technique.HasNext) return;
            if (MoveFrame != Technique.StartupFrames + Technique.ActiveFrames || Loadout.Book == null) return;
            var next = Loadout.Book.NextOf(Technique);
            if (next == null || !CanUse(next)) return;
            StartChained(Slot!.Value, next);
        }

        /// <summary>On the floor: roll if a direction is held, rise on any button, or rise by itself after down_max.</summary>
        private void TryGetUp(SlotInput input)
        {
            if (!CanGetUp) return;
            // Dizzy from a stun break (Chan): no button rise and no roll; it lies there until down_max and rises by itself,
            // still dizzy if time is left.
            if (IsStunDizzy)
            {
                if (DownFrame < DownRules!.MaxFrames) return;
                State = FighterState.Rising;
                RisesNaturally = true;
                DownFrame = -1;
                GetUpFrame = 0;
                ClearBuffer();
                return;
            }
            if (_stick.IsWalking)
            {
                State = FighterState.Rolling;
                RollForward = _stick.Forward;
                RollRight = _stick.Right;
            }
            else if (input.Any || DownFrame >= DownRules!.MaxFrames)
            {
                State = FighterState.Rising;
                // No button: the slow, natural rise (Chan); a button rises quick (a kip-up).
                RisesNaturally = !input.Any;
            }
            else return;
            DownFrame = -1;
            GetUpFrame = 0;
            ClearBuffer();
        }

        /// <summary>
        /// True in the recovery of a move a quick step or a 轻功 move can cut short (<see cref="Data.Technique.EvadeCancel"/>,
        /// Chan: 无相劫指 hit 1 holds its finish, and you can still get away), or anywhere in a 炼气 move whose channel a skill
        /// level lets you cut (<see cref="LevelEffects.ChannelCancel"/>, 佛心法 Lv2 A: cut before the heal lands, it heals nothing).
        /// </summary>
        public bool InEvadeCancel =>
            PerfectOpen || State == FighterState.Recovery && (Technique!.EvadeCancel || InDodgeCancel)
            || State.IsInMove() && Technique!.Level.ChannelCancel;

        /// <summary>
        /// Dodge cancel (Chan): true in the part of a move's recovery a quick step or a 轻功 move can cut short, for a fighter
        /// that <see cref="DodgeCancels"/>: once its hit is done and <see cref="DodgeCancelPct"/> (or the move's own
        /// <see cref="Data.Technique.DodgeCancelFromPct"/>) of the recovery (as long as it
        /// runs this time, a landed hit_recovery counted) has passed. Never for a move without <see cref="Data.Technique.DodgeCancel"/>.
        /// </summary>
        public bool InDodgeCancel
        {
            get
            {
                if (State != FighterState.Recovery || !DodgeCancels || !Technique!.DodgeCancel || DodgeCancelPct >= 100) return false;
                int hitEnd = Technique.StartupFrames + Technique.ActiveFrames;
                int recovery = MoveEndFrame - hitEnd;
                int from = Technique.DodgeCancelFromPct > 0 ? Technique.DodgeCancelFromPct : DodgeCancelPct;
                return recovery > 0 && (MoveFrame - hitEnd) * 100 >= recovery * from;
            }
        }

        /// <summary>
        /// True if a quick step could start now: free (or in the recovery of a move it can cut short, <see cref="InEvadeCancel"/>),
        /// able to quick-step, and not out of breath for it.
        /// </summary>
        public bool CanQuickStep =>
            (CanAct || InEvadeCancel) && QuickStepRules != null && (!IsExhausted || QuickStepRules.Stamina == 0) && !IsRooted;

        /// <summary>
        /// True if a quick step could start now out of hitstun, as a combo escape (<see cref="StepsInHitstun"/>): it pays its stamina
        /// as usual, so not while exhausted, and not while 无相劫指 has the fighter locked.
        /// </summary>
        public bool CanQuickStepOutOfHitstun =>
            State == FighterState.Hitstun && StepsInHitstun && QuickStepRules != null && (!IsExhausted || QuickStepRules.Stamina == 0) && !IsRooted
            && !IsStunDizzy;

        /// <summary>What a quick step costs this fighter: the rules' quick-step stamina, or less with 身轻如燕 (窍门).</summary>
        public int QuickStepStamina => QuickStepRules == null ? 0 : Lighter(QuickStepRules.Stamina);

        /// <summary>
        /// The stamina <paramref name="technique"/> (as this fighter's skill levels made it) costs to start now, after its 窍门:
        /// 身轻如燕 (轻功 at stamina_pct), 内劲惊天 (内功 free while Qi, before the move pays its own, is at qi_pct of max or more),
        /// 绝境坚金 (防身 at stamina_pct while HP is at hp_pct of max or less). A cheaper move that cost stamina costs at least 1.
        /// Being exhausted still stops a move that costs stamina on the sheet.
        /// </summary>
        public int StaminaCostOf(Technique technique)
        {
            int cost = (technique ?? throw new ArgumentNullException(nameof(technique))).StaminaCost;
            if (cost == 0) return 0;
            switch (technique.Category)
            {
                case Category.Qinggong:
                    return Lighter(cost);
                case Category.Neigong:
                    var neijin = Loadout.KnackOf(KnackIds.NeijinJingtian);
                    return neijin != null && MaxQi > 0 && Qi * 100 >= MaxQi * neijin.Value("qi_pct") ? 0 : cost;
                case Category.Fangshen:
                    return GuardStamina(cost);
                default:
                    return cost;
            }
        }

        /// <summary>身轻如燕 (窍门): the quick step's and 轻功's stamina at stamina_pct, at least 1.</summary>
        private int Lighter(int cost)
        {
            var knack = Loadout.KnackOf(KnackIds.ShenqingRuyan);
            return knack == null || cost == 0 ? cost : Math.Max(1, Pct(cost, knack.Value("stamina_pct")));
        }

        /// <summary>
        /// 绝境坚金 (窍门): stamina a 防身 move costs (to start it, or each block a guard takes) at stamina_pct while HP is at hp_pct
        /// of max or less, at least 1.
        /// </summary>
        public int GuardStamina(int cost)
        {
            var knack = Loadout.KnackOf(KnackIds.JuejingJianjin);
            if (knack == null || cost == 0 || Hp * 100 > MaxHp * knack.Value("hp_pct")) return cost;
            return Math.Max(1, Pct(cost, knack.Value("stamina_pct")));
        }

        /// <summary>睿眼看破 (窍门): this fighter's just dodge, perfect parry and perfect clash windows are this % as long (100 without it).</summary>
        public int WindowPct => Loadout.KnackOf(KnackIds.RuiyanKanpo)?.Value("window_pct") ?? 100;

        private bool TryQuickStep(StepDirection direction)
        {
            if (direction == StepDirection.None) return false;
            bool escape = CanQuickStepOutOfHitstun;
            if (!escape && !CanQuickStep) return false;
            if (escape) StunFramesLeft = 0;
            if (State.IsInMove()) EndMove(); // cutting an evade_cancel recovery short
            LoseStamina(QuickStepStamina);
            State = FighterState.QuickStep;
            QuickStepDirection = direction;
            QuickStepFrame = 0;
            EscapedHitstun = escape;
            return true;
        }

        private void KeepBuffered(SlotInput input)
        {
            if (input.Any && InputBufferFrames > 0)
            {
                Buffered = input;
                BufferedTicksLeft = InputBufferFrames;
            }
            else if (BufferedTicksLeft > 0 && --BufferedTicksLeft == 0)
            {
                Buffered = SlotInput.None;
            }
        }

        /// <summary>Use <paramref name="input"/> if it can start something this tick.</summary>
        private bool TryAct(SlotInput input)
        {
            if (!input.Any) return false;
            // Dizzy from a stun break (Chan): no escape, no grab break-out, nothing until it's over.
            if (IsStunDizzy) return false;

            // 龙爪手: each tap of the grab's slot while holding strikes and restarts the hold.
            if (IsHolding && Technique!.IsMultiGrab && Slot != null)
            {
                if (!input.IsPressed(Slot.Value) || _grabStrikeCooldown > 0 || GrabHitsDone >= Technique.GrabHits) return false;
                GrabHitsDone++;
                GrabStrikeThisTick = true;
                _grabStrikeCooldown = GrabStrikeGap;
                if (GrabHitsDone >= Technique.GrabHits) EndHold(HoldEnd.LastStrike);
                else HoldFramesLeft = Technique.HoldFrames;
                return true;
            }

            // Held by a grab: a grab of your own breaks out, if the Duel says it is still in time.
            if (State == FighterState.Grabbed)
            {
                foreach (var slot in Slots.All)
                {
                    if (!input.IsPressed(slot)) continue;
                    var grab = Loadout[slot];
                    if (grab == null || !grab.IsGrab || !CanUse(grab)) continue;
                    GrabBreakWith = grab;
                    return true;
                }
                return false;
            }

            if (InChainWindow)
            {
                // The string's own button: its next hit (or wait, if it can't be paid for or chains by itself).
                if (input.IsPressed(Slot!.Value))
                {
                    if (Technique!.HasNext && Loadout.Book == null)
                        throw new InvalidOperationException($"{Technique.Id} chains into '{Technique.Next}', but the loadout has no technique book to find it in");
                    var next = ChainInto(Slot.Value);
                    if (next != null)
                    {
                        StartChained(Slot.Value, next);
                        return true;
                    }
                }
                // Chan: another attack's button goes into that move's next hit in line with a higher chain number. Nothing to
                // chain into: the press falls through (a 轻功 can still cut an evade_cancel recovery) or waits in the buffer.
                foreach (var slot in Slots.All)
                {
                    if (!input.IsPressed(slot) || slot == Slot) continue;
                    var into = ChainInto(slot);
                    if (into == null) continue;
                    StartChained(slot, into);
                    return true;
                }
                // 无招如意 (窍门): no chain by the numbers, so a pressed attack chains anyway from its first hit, for Qi.
                foreach (var slot in Slots.All)
                {
                    if (!input.IsPressed(slot)) continue;
                    var move = QiChainInto(slot);
                    if (move == null) continue;
                    StartQiChain(slot, move);
                    return true;
                }
                // The string's own button with nothing to chain into waits (its next hit can't be paid for, or it chains by itself).
                if (input.IsPressed(Slot.Value) && !PerfectOpen) return false;
            }

            // A perfect clash won (Chan, 2026-12-26): whatever didn't chain starts afresh, cutting the move short.
            if (PerfectOpen && TryFresh(input)) return true;

            // 纵云梯 Lv3: a fresh tap of the jump's button in the air starts its double jump (A) or its dive kick (B), once a jump.
            if (IsAirborne && !Technique!.Air && Slot != null && input.IsPressed(Slot.Value))
            {
                var jump = Technique;
                string id = jump.Level.DoubleJump ? jump.DoubleJump : jump.Level.DiveKick ? jump.DiveKick : "";
                var air = id.Length > 0 ? Loadout.Book?.Find(id) : null;
                if (air == null || !CanUse(air)) return false;
                Start(Slot.Value, air);
                AirParent = jump;
                AirMoveStartedThisTick = true;
                return true;
            }

            // 瞬身术 Lv2 A: its button again in its recovery dashes once more, the way the stick is held now.
            if (CanDashAgain && input.IsPressed(Slot!.Value))
            {
                var dash = Loadout[Slot.Value];
                if (dash == null || !CanUse(dash)) return false;
                Start(Slot.Value, dash);
                StringHit = 2;
                return true;
            }

            if (State == FighterState.Hitstun)
            {
                // Only an escape move (the default 轻功 dash) can break out of hitstun; and for the fighters allowed them,
                // a 纵云梯 jump (the player) or a 防身 parry or guard (the player and the boss).
                foreach (var slot in Slots.All)
                {
                    if (!input.IsPressed(slot)) continue;
                    var escape = Loadout[slot];
                    if (escape == null || !CanUse(escape) || !CanStartInHitstun(escape)) continue;
                    StunFramesLeft = 0;
                    Start(slot, escape);
                    EscapedHitstun = true;
                    return true;
                }
                return false;
            }

            if (InEvadeCancel)
            {
                // Only a 轻功 move (a dash or a jump) cuts this recovery short; any other press waits in the buffer.
                foreach (var slot in Slots.All)
                {
                    if (!input.IsPressed(slot)) continue;
                    var evade = Loadout[slot];
                    if (evade == null || evade.Category != Category.Qinggong || !CanUse(evade)) continue;
                    Start(slot, evade);
                    return true;
                }
                return false;
            }

            return CanAct && TryFresh(input);
        }

        /// <summary>Starts the first pressed button's move that can be used now, from its first hit.</summary>
        private bool TryFresh(SlotInput input)
        {
            foreach (var slot in Slots.All)
            {
                if (!input.IsPressed(slot)) continue;
                var technique = Loadout[slot];
                if (technique == null || !CanUse(technique)) continue;
                // 罗汉拳 Lv3 (Chan): the stick held toward them or to the side starts that hit instead.
                Start(slot, Directional(technique));
                return true;
            }
            return false;
        }

        /// <summary>
        /// True if <paramref name="technique"/> may be started out of hitstun: an escape move (the default 轻功 dash), a 纵云梯 jump
        /// with <see cref="JumpsInHitstun"/>, or a 防身 parry or guard with <see cref="DefendsInHitstun"/>.
        /// </summary>
        public bool CanStartInHitstun(Technique technique) =>
            technique.CanEscape || JumpsInHitstun && technique.IsJump || DefendsInHitstun && technique.Category == Category.Fangshen;

        /// <summary>
        /// True if <paramref name="technique"/> can be started as far as stamina and Qi go (a guard never while exhausted; a move a
        /// skill level made usable exhausted, 易筋经 Lv3 B, always).
        /// </summary>
        public bool CanAfford(Technique technique)
        {
            technique = Loadout.Effective(technique);
            // A free move works out of breath, but not a guard nor a ready stance: you'd stand in it with no stamina to get out.
            return (!IsExhausted || technique.StaminaCost == 0 && !technique.IsGuard && !technique.Ready || technique.Level.UsableExhausted)
                && Qi >= technique.QiCost;
        }

        /// <summary>Hundredths of a Qi point left over from hits that earn a share of one. Starts at half a point, so the first rounds half up.</summary>
        private int _qiHundredths = 50;

        /// <summary>
        /// The whole Qi points in <paramref name="hundredths"/> of a point; what is left over counts toward the next hit, so a
        /// string of 1.5-point hits (通背拳) gives 2, 1, 2, 1.
        /// </summary>
        internal int WholeQi(int hundredths)
        {
            int all = _qiHundredths + hundredths;
            _qiHundredths = all % 100;
            return all / 100;
        }

        /// <summary>
        /// Gain <paramref name="amount"/> Qi, never above <see cref="MaxQi"/>. Returns how much was
        /// actually gained (less than asked when the bar fills; 0 when Qi is off).
        /// </summary>
        public int GainQi(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Qi gains cannot be negative");
            int gained = Math.Min(amount, MaxQi - Qi);
            Qi += gained;
            return gained;
        }

        /// <summary>Lose <paramref name="amount"/> Qi, never below 0 (a skill level's drain). Returns how much was lost.</summary>
        public int LoseQi(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "use GainQi to add Qi");
            int lost = Math.Min(amount, Qi);
            Qi -= lost;
            return lost;
        }

        /// <summary>
        /// Heal <paramref name="amount"/> HP, never above max (a skill level's drain or heal). Nothing for a fighter already
        /// knocked out. Returns how much was healed.
        /// </summary>
        public int RestoreHp(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "use TakeHit to take HP");
            if (Hp == 0) return 0;
            int healed = Math.Min(amount, MaxHp - Hp);
            Hp += healed;
            return healed;
        }

        /// <summary>
        /// A 易筋经-style attack buff for <paramref name="frames"/> frames at <paramref name="damagePct"/> (纵云梯's landing buff).
        /// A buff already running keeps whichever is longer and whichever is stronger.
        /// </summary>
        public void StartBuff(int frames, int damagePct)
        {
            if (frames <= 0) return;
            BuffDamagePct = IsBuffed ? Math.Max(BuffDamagePct, damagePct) : damagePct;
            BuffFramesLeft = Math.Max(BuffFramesLeft, frames);
            BuffedThisTick = true;
        }

        private bool CanUse(string nextId)
        {
            var next = Loadout.Book?.Find(nextId);
            return next == null || CanUse(next);
        }

        /// <summary>
        /// Lose <paramref name="amount"/> stamina (never below 0). Reaching 0 exhausts the fighter.
        /// Losing any stamina restarts the regen delay. Does nothing when stamina is off.
        /// </summary>
        public void LoseStamina(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "use GainStamina to add stamina");
            if (!UsesStamina || amount == 0) return;
            Stamina = amount >= Stamina ? 0 : Stamina - amount;
            _restTicks = 0;
            _regenSixtieths = 0;
            if (Stamina > 0 || IsExhausted) return;
            IsExhausted = true;
            SecondWind();
        }

        /// <summary>Stamina 山穷仙境 (窍门) gave this tick (0 if none), for the screen.</summary>
        public int SecondWindThisTick { get; private set; }

        /// <summary>
        /// 山穷仙境 (窍门, Chan's fix: it was too strong on a little Qi): running out of stamina with min_qi full Qi icons or more
        /// drains them into stamina_pct as much stamina (rounded down), and the fighter isn't exhausted. Only full icons are spent
        /// (Chan, 2026-12-21): the one still charging stays. With fewer, nothing happens.
        /// </summary>
        private void SecondWind()
        {
            var knack = Loadout.KnackOf(KnackIds.ShanqiongXianjing);
            int full = QiIcons.FullPart(Qi);
            if (knack == null || full <= 0 || full < knack.Value("min_qi")) return;
            int stamina = Math.Min(MaxStamina, full * knack.Value("stamina_pct") / 100);
            if (stamina <= 0) return;
            Qi -= full;
            Stamina = stamina;
            IsExhausted = false;
            SecondWindThisTick += stamina;
        }

        /// <summary>
        /// Gain <paramref name="amount"/> stamina (never above max). An exhausted fighter recovers
        /// once stamina is back up to exhausted_until. Does nothing when stamina is off.
        /// </summary>
        public void GainStamina(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "use LoseStamina to take stamina");
            if (!UsesStamina || amount == 0) return;
            Stamina = Math.Min(MaxStamina, Stamina + amount);
            if (IsExhausted && Stamina >= StaminaRules!.ExhaustedUntil) IsExhausted = false;
        }

        /// <summary>
        /// The damage this fighter takes from a hit of <paramref name="damage"/>: less during a move a skill level toughened
        /// (<see cref="LevelEffects.DamageTakenPct"/>), more while exhausted (each rounded half up).
        /// </summary>
        public int DamageTaken(int damage)
        {
            if (State.IsInMove() && Technique!.Level.DamageTakenPct != 100) damage = (damage * Technique.Level.DamageTakenPct + 50) / 100;
            // 气若泰山 (窍门): less through a 炼气's wind-up and channel (its startup and active frames).
            var calm = Loadout.KnackOf(KnackIds.QiruoTaishan);
            if (calm != null && State.IsInMove() && State != FighterState.Recovery && Technique!.Category == Category.Lianqi)
                damage = Pct(damage, calm.Value("damage_taken_pct"));
            // Defense down (a skill level's debuff on this fighter): it takes more.
            if (IsDefenseDown) damage = (damage * DefenseDownPct + 50) / 100;
            // Dizzy from a stun break (Chan): the same bonus as an exhausted fighter's.
            if (IsStunDizzy) return (damage * StunRules!.DizzyDamagePct + 50) / 100;
            return IsExhausted ? (damage * StaminaRules!.ExhaustedDamagePct + 50) / 100 : damage;
        }

        private void Regen(bool walking)
        {
            if (!UsesStamina) return;
            // Dizzy (Chan): the stamina doesn't refill while the head shakes; it carries on where it was once free.
            if (State == FighterState.Dizzy) return;
            // Running (and braking out of it) is effort, like a move: no refill, and the delay starts again after.
            if (State.IsInMove() || State == FighterState.QuickStep || IsRunning || IsStoppingRun)
            {
                _restTicks = 0;
                _regenSixtieths = 0;
                return;
            }
            if (_restTicks < StaminaRules!.RegenDelayFrames)
            {
                _restTicks++;
                return;
            }
            bool still = State == FighterState.Idle && !walking;
            _regenSixtieths += still ? StaminaRules.RegenStillPerSecond : StaminaRules.RegenPerSecond;
            int points = _regenSixtieths / Sim.TicksPerSecond;
            _regenSixtieths %= Sim.TicksPerSecond;
            GainStamina(points);
        }

        private void ClearBuffer()
        {
            Buffered = SlotInput.None;
            BufferedTicksLeft = 0;
        }

        /// <summary>
        /// Stop whatever the fighter is doing and hold them in a stun state for
        /// <paramref name="frames"/> frames, counted from this tick.
        /// </summary>
        public void Stun(FighterState state, int frames)
        {
            if (!state.IsStunned()) throw new ArgumentException($"{state} is not a stun state", nameof(state));
            if (frames < 1) throw new ArgumentOutOfRangeException(nameof(frames), frames, "a stun lasts at least 1 frame");
            WasParried = false;
            if (state != FighterState.Dizzy) StunBreakFrame = -1;
            StoppedStrikeSide = Technique?.Side ?? HitSide.Middle;
            EndMove();
            EndQuickStep();
            DownFrame = -1;
            GetUpFrame = -1;
            State = state;
            StunFramesLeft = frames;
            StunTotalFrames = frames;
            _steppingBack = false;
            WallFrame = -1;
        }

        /// <summary>
        /// Look only: the current stagger is a perfect parry's (<see cref="MarkParried"/>): its arms are flung open off the parry
        /// ("parried@p"); any other stagger reels like a perfect clash's ("clashed@p").
        /// </summary>
        public bool WasParried { get; private set; }

        /// <summary>Look only: which side the move the current stun stopped was struck with (the arm that is thrown the furthest).</summary>
        public HitSide StoppedStrikeSide { get; private set; }

        /// <summary>The stagger just set is a perfect parry's (<see cref="WasParried"/>).</summary>
        public void MarkParried() => WasParried = State == FighterState.Stagger;

        /// <summary>How many frames the current stun was set for (<see cref="StunFramesLeft"/> counts them down).</summary>
        public int StunTotalFrames { get; private set; }

        /// <summary>
        /// Take a hit on this tick: lose <paramref name="damage"/> HP (never below 0), then,
        /// if <paramref name="hitstunFrames"/> is above 0, be held in hitstun for that many
        /// frames counted from this tick. A new hit during hitstun restarts the count.
        /// </summary>
        public void TakeHit(int damage, int hitstunFrames)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage), damage, "damage cannot be negative");
            if (hitstunFrames < 0) throw new ArgumentOutOfRangeException(nameof(hitstunFrames), hitstunFrames, "hitstun cannot be negative");
            Hp = damage >= Hp ? 0 : Hp - damage;
            if (Hp == 0) LastStand();
            if (Hp == 0 && KoFrame < 0) KoFrame = 0;
            if (hitstunFrames > 0) Stun(FighterState.Hitstun, hitstunFrames);
        }

        private bool _stoodLast;

        /// <summary>HP 濒死逢生 (窍门) gave back this tick (0 if none), for the screen.</summary>
        public int LastStandThisTick { get; private set; }

        /// <summary>
        /// 濒死逢生 (窍门): once a fight (a chamber), knocked to 0 HP, the full Qi icons drain and heal heal_pct of them (in
        /// tenths of an icon, as the old Qi points), rounded down; the icon still charging stays (Chan, 2026-12-21). With no full
        /// icon, it does nothing (and isn't used up).
        /// </summary>
        private void LastStand()
        {
            var knack = Loadout.KnackOf(KnackIds.BinsiFengsheng);
            if (knack == null || _stoodLast) return;
            int full = QiIcons.FullPart(Qi);
            int heal = Math.Min(MaxHp, full * knack.Value("heal_pct") / 100);
            if (heal <= 0) return;
            _stoodLast = true;
            Qi -= full;
            Hp = heal;
            LastStandThisTick = heal;
        }

        /// <summary>Record that the current move's hit connected, so its later active frames don't hit again.</summary>
        public void MarkHitLanded()
        {
            if (!State.IsInMove()) throw new InvalidOperationException("only a fighter in a move can land a hit");
            HitLanded = true;
        }

        /// <summary>
        /// The current move's hit just landed (damage, not blocked, parried or dodged): if <paramref name="move"/> is
        /// still the move under way and has hit_recovery, it ends that many frames from now instead of running its
        /// full recovery. Never makes a move longer.
        /// </summary>
        public void CutRecoveryOnHit(Technique move)
        {
            if (!State.IsInMove() || Technique != move || move.HitRecoveryFrames <= 0) return;
            MoveEndFrame = Math.Min(MoveEndFrame, MoveFrame + move.HitRecoveryFrames);
        }

        private void Start(Slot slot, Technique technique, bool chained = false, bool qiChain = false)
        {
            // Combo chain (Chan): a fresh move starts a new chain; each numbered hit is a link.
            if (!chained) _chain.Clear();
            bool mirroredBefore = chained && PosesMirrored;
            if (technique.Chains)
            {
                _chain.Add(new ChainLink(technique.ChainNumber, qiChain, technique.Id));
                ChainVersion++;
            }
            _ownHits = 1;
            _ownLanded = 0;
            EscapedHitstun = false;
            AirParent = null;
            MoveTicks = 0;
            // The hit as this fighter's skill levels made it (cheaper, harder, longer reach ...).
            var before = chained ? Technique : null;
            technique = Loadout.Effective(technique);
            // 通背拳 1a (Chan, 2026-12-28): the hit after the block winds up quicker than in the usual string.
            if (before != null && before.NextStartupPct != 100 && before.Next == technique.Id)
                technique = TechniqueUpgrades.Apply(technique, new[] { new UpgradeEffect("startup_pct", before.NextStartupPct) });
            // The stamina is worked out first (内劲惊天 looks at the Qi before the move pays its own) and paid last (山穷仙境 then
            // turns only the Qi left over into stamina).
            int stamina = StaminaCostOf(technique);
            Qi -= technique.QiCost;
            Empowered = technique.AlwaysEmpowered || technique.CanEmpower && Qi >= technique.EmpowerQi;
            if (Empowered) Qi -= technique.EmpowerQi;
            LoseStamina(stamina);
            Technique = technique;
            Slot = slot;
            MoveFrame = 0;
            MoveEndFrame = technique.TotalFrames;
            HitLanded = false;
            _perfectOpen = false;
            StringHit = 1;
            StringHitsLanded = 0;
            StringConnected = false;
            GrabHitsDone = 0;
            _grabStrikeCooldown = 0;
            State = PhaseAt(technique, 0);
            JumpRiseFrames = -1;
            ChargedFrom = null;
            _keptChain = SlotInput.None;
            // 扫堂腿 (Chan): a press counts as held, so the charge is armed until the button is let go.
            _chargeHeld = technique.HasCharge;
            CircleWay = technique.CircleCm == 0 ? 0 : _stick.Right > 0 ? 1 : -1;
            PosesMirrored = CircleWay > 0 || (CircleWay == 0 && mirroredBefore && technique.IsUpgradeHit);
            if (technique.IsDash)
            {
                // No direction held: a dash goes straight at the other fighter, a 纵云梯 straight up (steered once the stick is held).
                bool held = _stick.IsWalking;
                DashForward = held ? _stick.Forward : technique.IsJump ? 0 : MoveInput.Full;
                DashRight = held ? _stick.Right : 0;
            }
        }

        private void Advance()
        {
            if (State == FighterState.KnockedDown)
            {
                DownFrame++;
            }
            else if (State == FighterState.Rising || State == FighterState.Rolling)
            {
                GetUpFrame++;
                if (GetUpFrame >= GetUpTotalFrames)
                {
                    GetUpFrame = -1;
                    RollForward = 0;
                    RollRight = 0;
                    State = FighterState.Idle;
                }
            }
            else if (State == FighterState.QuickStep)
            {
                QuickStepFrame++;
                if (QuickStepFrame >= QuickStepRules!.TotalFrames)
                {
                    EndQuickStep();
                    State = FighterState.Idle;
                }
            }
            else if (IsHolding)
            {
                // A grab holding its catch: the move waits on this frame until the throw (or, for a multi-strike grab,
                // until the held fighter breaks free).
                if (_grabStrikeCooldown > 0) _grabStrikeCooldown--;
                HoldFramesLeft--;
                if (HoldFramesLeft == 0)
                {
                    ThrewThisTick = true;
                    EndHold(Technique!.IsMultiGrab ? HoldEnd.LetGo : HoldEnd.Thrown);
                }
            }
            else if (State.IsInMove() && Technique!.IsGuard && MoveFrame == Technique.StartupFrames + Technique.ActiveFrames - 1
                && _held && !IsExhausted)
            {
                // 硬气功: held, the guard stays up on its last active frame.
                MoveTicks++;
            }
            else if (IsHoldingReady)
            {
                // A ready stance (鹤形拳 1): it waits on its first recovery frame for the button again, a step or a hit.
                MoveTicks++;
            }
            else if (State.IsInMove())
            {
                MoveFrame++;
                MoveTicks++;
                if (MoveFrame >= MoveEndFrame)
                {
                    EndMove();
                    State = FighterState.Idle;
                }
                else if (!TryCharge())
                {
                    var t = Technique!;
                    State = PhaseAt(t, MoveFrame);
                    if (t.IsJump && MoveFrame < t.DashFrames)
                    {
                        // 纵云梯 (Chan): the rise is cut short from the frame the button is let go, and the jump flies the way
                        // the stick is first held (straight up until then).
                        if (!t.Air && !_held && JumpRiseFrames < 0) JumpRiseFrames = MoveFrame;
                        if (DashForward == 0 && DashRight == 0 && _stick.IsWalking)
                        {
                            DashForward = _stick.Forward;
                            DashRight = _stick.Right;
                        }
                    }
                    // A 炼气 heal lands as its channel (the active frames) ends.
                    if (t.IsHeal && MoveFrame == t.StartupFrames + t.ActiveFrames && !IsDown)
                    {
                        int healed = Math.Min(t.Heal, MaxHp - Hp);
                        Hp += healed;
                        HealedThisTick = healed;
                        // 佛心法's skill levels: a finished heal clears debuffs, gives hyper armor, or fast walking.
                        if (t.Level.HealCleanse && HasDebuff)
                        {
                            ClearDebuffs();
                            CleansedThisTick = true;
                        }
                        ArmorBuffFrames = Longer(ArmorBuffFrames, t.Level.HealArmorFrames);
                        HasteFrames = Longer(HasteFrames, t.Level.HealHasteFrames);
                    }
                    // A 易筋经 buff takes hold as its channel ends.
                    if (t.IsBuff && MoveFrame == t.StartupFrames + t.ActiveFrames && !IsDown)
                    {
                        // 通背拳's quick power-up (Chan, 2026-12-28) never cuts a longer or stronger buff short.
                        if (t.Category == Category.Waigong) StartBuff(t.BuffFrames, t.BuffDamagePct);
                        else
                        {
                            BuffFramesLeft = t.BuffFrames;
                            BuffDamagePct = t.BuffDamagePct;
                            BuffedThisTick = true;
                        }
                        // 易筋经 Lv3 A: stamina back.
                        if (t.Level.BuffStaminaPct > 0) GainStamina((MaxStamina * t.Level.BuffStaminaPct + 50) / 100);
                    }
                }
            }
            else if (State.IsStunned())
            {
                StunFramesLeft--;
                if (StunFramesLeft <= 0)
                {
                    StunFramesLeft = 0;
                    State = FighterState.Idle;
                }
            }
        }

        /// <summary>
        /// 扫堂腿's charge (Chan), on a frame the move has just advanced to. Returns true if the move changed here (its state is set).
        /// <list type="bullet">
        /// <item>Held since the press to a chargeable hit's <see cref="Technique.ChargeAt"/> wind-up frame: it turns into its charged
        /// hit, from that hit's first frame (the tension; the hit it came from is kept in <see cref="ChargedFrom"/>).</item>
        /// <item>Let go during the charge (its first <see cref="Technique.ChargeFrames"/>): back to the hit it came from, on its
        /// ChargeAt frame, so the rest of its wind-up plays (the flow into the kick) and a short hold never beats a tap.</item>
        /// <item>Still held when the charge is over: committed; the charged hit's stamina is paid now.</item>
        /// </list>
        /// A charged hit it can't pay for isn't charged: the plain hit comes out on time.
        /// </summary>
        private bool TryCharge()
        {
            var t = Technique!;
            if (ChargedFrom == null)
            {
                if (!t.HasCharge || MoveFrame != t.ChargeAt || !_chargeHeld || Loadout.Book == null) return false;
                var sheet = Loadout.Book.Find(t.Charge);
                if (sheet == null) return false;
                var charged = Loadout.Effective(sheet);
                if (!CanUse(charged)) return false;
                ChargedFrom = t;
                SwapHit(charged, 0);
                return true;
            }
            if (MoveFrame > t.ChargeFrames) return false;
            if (!_chargeHeld)
            {
                var from = ChargedFrom;
                ChargedFrom = null;
                SwapHit(from, from.ChargeAt);
                return true;
            }
            if (MoveFrame == t.ChargeFrames) LoseStamina(StaminaCostOf(t));
            return false;
        }

        /// <summary>The move becomes <paramref name="hit"/> on its frame <paramref name="frame"/> (a charge, or dropping back from one): the same link of the chain.</summary>
        private void SwapHit(Technique hit, int frame)
        {
            Technique = hit;
            MoveFrame = frame;
            MoveEndFrame = hit.TotalFrames;
            State = PhaseAt(hit, frame);
            if (_chain.Count > 0 && hit.Chains)
            {
                var last = _chain[_chain.Count - 1];
                _chain[_chain.Count - 1] = new ChainLink(hit.ChainNumber, last.QiChain, hit.Id);
            }
        }

        private void EndQuickStep()
        {
            QuickStepDirection = StepDirection.None;
            QuickStepFrame = -1;
            EscapedHitstun = false;
        }

        private void EndMove()
        {
            Technique = null;
            Slot = null;
            MoveFrame = -1;
            MoveEndFrame = -1;
            HitLanded = false;
            _perfectOpen = false;
            StringHit = 0;
            Empowered = false;
            EscapedHitstun = false;
            DashForward = 0;
            DashRight = 0;
            JumpRiseFrames = -1;
            HoldFramesLeft = 0;
            StringHitsLanded = 0;
            StringConnected = false;
            GrabHitsDone = 0;
            _grabStrikeCooldown = 0;
            AfterHold = HoldEnd.None;
            AirParent = null;
            MoveTicks = -1;
            ChargedFrom = null;
            _chargeHeld = false;
            _keptChain = SlotInput.None;
        }

        /// <summary>Which phase frame <paramref name="frame"/> of a technique is in.</summary>
        public static FighterState PhaseAt(Technique technique, int frame)
        {
            if (frame < technique.StartupFrames) return FighterState.Startup;
            if (frame < technique.StartupFrames + technique.ActiveFrames) return FighterState.Active;
            return FighterState.Recovery;
        }

        public override string ToString() =>
            State == FighterState.KnockedDown ? $"KnockedDown f{DownFrame}"
            : State == FighterState.Rising || State == FighterState.Rolling ? $"{State} f{GetUpFrame}"
            : IsHolding ? $"Holding {Technique!.Id} ({HoldFramesLeft} left)"
            : State == FighterState.QuickStep ? $"QuickStep {QuickStepDirection} f{QuickStepFrame}"
            : State.IsInMove() ? $"{State} {Technique!.Id} f{MoveFrame}"
            : State.IsStunned() ? $"{State} ({StunFramesLeft} left)"
            : State.ToString();
    }
}
