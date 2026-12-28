using System;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Brains
{
    /// <summary>One tick of what a brain presses: its slot buttons and its stick.</summary>
    public readonly struct BrainInput
    {
        public BrainInput(SlotInput slots, MoveInput move)
        {
            Slots = slots;
            Move = move;
        }

        public static BrainInput None => default;

        public SlotInput Slots { get; }
        public MoveInput Move { get; }

        public override string ToString() => $"press {Slots}, {Move}";
    }

    /// <summary>What a brain is up to, for the playtest screen.</summary>
    public enum BrainIntent
    {
        /// <summary>Switched off, or nothing to do.</summary>
        Still,
        /// <summary>Going in to attack: walking (or quick-stepping, or dashing) in until the move it picked reaches.</summary>
        Closing,
        /// <summary>Not attacking: standing its ground, watching the other fighter.</summary>
        Waiting,
        /// <summary>Not attacking: circling round the other fighter, watching.</summary>
        Circling,
        /// <summary>Attacking (or carrying on a string).</summary>
        Attacking,
        /// <summary>Attacking because it saw the other fighter open.</summary>
        Punishing,
        /// <summary>Saw a strike coming and is timing its parry for it.</summary>
        Parrying,
        /// <summary>Saw a slow strike coming and is timing its own strike into it: a clash (拼招).</summary>
        Clashing,
        /// <summary>Threw its parry on a guess that you were about to strike.</summary>
        Guessing,
        /// <summary>Saw a strike coming and quick-stepped to the side.</summary>
        Dodging,
        /// <summary>Low on stamina: backing off to breathe.</summary>
        Resting,
        /// <summary>Caught in a combo: dashed out of the hitstun.</summary>
        Escaping,
        /// <summary>Caught in a combo while doing nothing: quick-stepped out of the hitstun (a mini boss or the boss).</summary>
        SteppingOut,
        /// <summary>Out of reach and hurt: channelling a 炼气 heal.</summary>
        Healing,
        /// <summary>Close in: going for a 擒拿 grab.</summary>
        Grabbing,
        /// <summary>Knocked down: getting up (a quick rise or a roll away).</summary>
        GettingUp,
        /// <summary>Holding its 硬气功 guard up against a strike.</summary>
        Guarding,
        /// <summary>Grabbed: breaking out with a grab of its own.</summary>
        BreakingOut,
        /// <summary>Holding you in 龙爪手 and tapping for its strikes.</summary>
        Clawing,
        /// <summary>Out of reach: channelling 易筋经 for its damage buff.</summary>
        Buffing,
        /// <summary>Lost you after your 纵云梯 jump: standing still to find you again.</summary>
        Searching,
        /// <summary>Found you again after losing you: turning round to face you.</summary>
        Turning,
        /// <summary>Its attack over: backing off out of its reach before it watches again.</summary>
        BackingOff,
        /// <summary>You just stepped in to its reach: holding its attacks a moment so you can strike first (Chan).</summary>
        Pausing,
        /// <summary>In the air in its own 纵云梯: holding the button and the stick so it flies the whole jump.</summary>
        Jumping,
    }

    /// <summary>
    /// The opponent brain: it plays a fighter through the same slot buttons and stick a player has, so it
    /// follows every rule the player does (stamina, Qi, frame data, no reading inputs). How it plays is set by a
    /// <see cref="BrainStyle"/> row of the brain sheet.
    ///
    /// It only sees the other fighter's moves <see cref="BrainStyle.Reaction"/> frames late, like a person
    /// reacting. Each tick it:
    /// <list type="number">
    /// <item>carries on its own string when a chain window opens (<see cref="BrainStyle.Chain"/>), and at the end of its string
    /// may chain on into another attack with a higher chain number that reaches (<see cref="BrainStyle.CrossChain"/>);</item>
    /// <item>answers a strike it sees coming: first, if the strike can be clashed, with <see cref="BrainStyle.Clash"/> chance it times one of its own
    /// clashable strikes to land in the strike's clash window (拼招; the perfect frames with <see cref="BrainStyle.Perfect"/> chance, otherwise the
    /// plain frames with a move at least as heavy), when one is quick enough and reaches. Otherwise (never with a parry against a 擒拿 grab, which a parry can't stop) a 化劲 parry timed for the strike's hit frame (<see cref="BrainStyle.Parry"/>,
    /// aiming at the perfect part with <see cref="BrainStyle.Perfect"/>), or else a step aside (<see cref="BrainStyle.Step"/>): with a 轻功 dash
    /// on a slot it dashes to the side timed so the strike's hit frame falls in its invincible frames, otherwise it quick-steps;</item>
    /// <item>caught in a combo, once it has been in hitstun for its reaction time, dashes back out of it with its 轻功 dash
    /// (<see cref="BrainStyle.Step"/> chance, once per combo); and (Chan) once a combo has hit it <see cref="EscapeHits"/> times in a
    /// row (<see cref="EscapeHitsFree"/> if it caught it doing nothing), it quick-steps out for sure;</item>
    /// <item>hurt by at least a heal's worth, with a 炼气 heal it can pay for, and at least <see cref="HealMarginCm"/> beyond the other
    /// fighter's longest reach while they aren't in a move, heals (<see cref="BrainStyle.Heal"/> chance, rolled every think_every frames);</item>
    /// <item>backs off to breathe when (and, hurt with a heal it can pay for, far enough to heal: <see cref="HealMarginCm"/> past your longest reach) its stamina is under <see cref="BrainStyle.RestBelow"/>;</item>
    /// <item>punishes when it sees the other fighter recovering, staggered, recoiling or winding up / channelling a 炼气 heal in reach (<see cref="BrainStyle.Punish"/>);</item>
    /// <item>otherwise, every <see cref="BrainStyle.ThinkEvery"/> frames, decides (Chan): to go in with a 擒拿 grab (<see cref="BrainStyle.Grab"/>)
    /// or an attack (<see cref="BrainStyle.Aggression"/>), picking the move then; to parry on a guess (<see cref="BrainStyle.Guess"/>); or to
    /// watch, circling (<see cref="BrainStyle.Circle"/>) or standing its ground. Going in, it walks (with <see cref="BrainStyle.Step"/> chance
    /// per choice it dashes in from far off, or quick-steps in) and presses the move the moment you are in its <see cref="PressReach"/>.
    /// Watching, it never walks in; step in to the reach of one of its attacks and it attacks at once. After each attack of its own it
    /// first backs off to its <see cref="WatchDistance"/>, so it is never left face to face doing nothing.</item>
    /// <item>Walk or quick-step in to the reach of one of its attacks yourself and, first, it pauses its <see cref="BrainStyle.StepInPause"/>
    /// frames (Chan): no attack and no walking, so your quick step in and 罗汉拳 lands first. It still defends and punishes. Not a mini
    /// boss or the boss (<see cref="PausesOnStepIn"/>).</item>
    /// </list>
    /// It does nothing for the first opponent_ready ticks of a duel (rules.csv), so a new duel never opens with a hit.
    /// Every chance is rolled on a seeded <see cref="Dice"/>, so the same seed and the same fight give the same
    /// choices. Call <see cref="Think"/> once per sim tick, before the duel steps (not during hit-stop).
    /// </summary>
    public sealed class Brain
    {
        /// <summary>Centimetres short of an attack's full reach (reach plus step-in) where the brain stops walking in.</summary>
        public const int EngageMarginCm = 10;

        /// <summary>A strike counts as coming at the brain if it is this close to reaching (reach plus step-in plus this).</summary>
        public const int ThreatMarginCm = 20;

        /// <summary>While resting, it backs away until it is this far off.</summary>
        public const int RestDistanceCm = 250;

        /// <summary>It only starts a 炼气 heal this far beyond the other fighter's longest reach (reach plus step-in).</summary>
        public const int HealMarginCm = 60;

        private struct Seen
        {
            public FighterState State;
            public Technique? Technique;
            public int StartTick; // the tick the move (or the stun) started on
            public FloorPoint Position;
        }

        private int _unlockedTicks;
        private readonly Seen[] _history = new Seen[BrainStyle.MaxReaction + 1 + StepInTicks];
        private int _recorded;
        private readonly Dice _dice;

        private int _decidedAttack = int.MinValue; // start tick of the last strike it chose an answer for
        private int _plannedParryTick = -1;        // tick to press the parry on, or -1
        private int _getUpFrame = -1;              // knocked down: the down frame it gets up on (rolled once per knockdown), or -1
        private int _plannedAgainst = int.MinValue;
        private int _plannedDashTick = -1;         // tick to press the dash on, or -1
        private int _plannedDashRight;             // -100 left or 100 right
        private int _plannedClashTick = -1;        // tick to press the clash strike on, or -1
        private Slot _plannedClashSlot;
        private int _hitstunTicks;                 // ticks in a row it has been in hitstun
        private bool _escapeDecided;               // rolled for a combo escape in this run of hitstun
        private bool _freeLastTick = true;         // on the tick before: idle and not in its opening (doing nothing)
        private bool _hitWhileFree;                // this run of hitstun caught it doing nothing: it may get out of the way
        private int _decidedOpening = int.MinValue;
        private int _downDecidedFor;                // the foe's Knockdowns when it last decided whether to strike them on the floor
        private bool _downPlan;                     // _planned is a 下路 strike at the foe lying down (Chan)
        private int _decidedLink = -1;
        private bool _charging;                    // 扫堂腿: it decided to charge the move it just started, so it holds the button
        private int _choiceTicksLeft;
        private int _healTicksLeft;
        private int _circle; // -1 left, 1 right, 0 none
        private int _lastFoeStateTick;
        private FighterState _lastFoeState = FighterState.Idle;
        private bool _guarding;                    // holding its 硬气功 guard
        private int _guardUntil = -1;              // keeps the guard up at least until this tick
        private int _grabWindowKey = int.MinValue; // which grab window (held or holding) it last planned for
        private int _grabPressTick = -1;           // tick to press the grab button in that window, or -1
        private Slot? _planned;                    // the attack (or grab) it decided to go in with, or null while it watches
        private bool _resetting;                   // its own attack is over: backing off to its watch distance before it watches
        private int _backOffFor = int.MinValue;   // the attack (its first tick) the back-off below was decided for
        private bool _fleeRolled;                  // backing off, it has decided whether to run (BrainStyle.Flee)
        private bool _backingOff;                  // after that attack it backs off (BrainStyle.BackOff)
        private FloorPoint? _foeLastPosition;      // where the other fighter stood on the tick before
        private bool _pauseArmed = true;           // the next time you come in on it in its reach, it pauses
        private int _notComingInTicks;             // ticks in a row, in its reach, you haven't come any closer
        private int _pauseUntil = -1;              // you stepped in to its reach: it holds its attacks until this tick
        private MoveInput _jumpStick;              // the stick it pressed its last dash or 纵云梯 with, held through a jump

        public Brain(BrainStyle style, int seed)
        {
            Style = style ?? throw new ArgumentNullException(nameof(style));
            Seed = seed;
            _dice = new Dice(seed);
            EscapeHits = style.EscapeHits;
            EscapeHitsFree = style.EscapeHitsFree;
        }

        /// <summary>
        /// Chan: after this many hits in a row of one combo that caught it attacking (punished or interrupted), it quick-steps out
        /// of the hitstun (a dash if it can't step; not while exhausted or locked). From its style's escape_hits; the boss's comes
        /// from run.csv boss_escape_hits. 0 = never.
        /// </summary>
        public int EscapeHits { get; set; }

        /// <summary>The same for a combo that caught it doing nothing: sooner (Chan). From escape_hits_free, or boss_escape_hits_free.</summary>
        public int EscapeHitsFree { get; set; }

        /// <summary>Set <see cref="EscapeHits"/> and <see cref="EscapeHitsFree"/> where given (a run's boss); null keeps the style's. Returns this brain.</summary>
        public Brain WithEscapeHits(int? escapeHits, int? escapeHitsFree)
        {
            if (escapeHits != null) EscapeHits = escapeHits.Value;
            if (escapeHitsFree != null) EscapeHitsFree = escapeHitsFree.Value;
            return this;
        }

        public BrainStyle Style { get; }
        public int Seed { get; }

        /// <summary>
        /// The opening after its own attacks (Chan, for the mini boss): for this many frames after each attack of its own ends
        /// (a strike or a grab; counted from its last frame), it won't parry, clash, guard, dodge, step aside or dash out of a
        /// combo, and a strike you start in that time it never reacts to at all. It can still attack. 0 = no opening.
        /// Attack first instead and it defends as usual.
        /// </summary>
        public int OpeningFrames { get; set; }

        /// <summary>
        /// Chan: caught in a combo while doing nothing (not attacking, not in a string of its own, not in its opening after
        /// one), the chance (0-100) it gets out of the way once it notices, its reaction time later: a dash if it has an escape
        /// move, otherwise a quick step back or to the side. 0 = it never quick-steps out, and dashes out at its step chance as
        /// before. Set for a mini boss (miniboss_step_escape) and the boss (boss_step_escape), never other opponents.
        /// </summary>
        public int StepEscapePct { get; set; }

        /// <summary>True while it is open after an attack of its own (see <see cref="OpeningFrames"/>).</summary>
        public bool IsOpen(int tick) => tick < _openUntil;

        /// <summary>
        /// Chan: when you walk or quick-step in to the reach of one of its attacks, it pauses its <see cref="BrainStyle.StepInPause"/>
        /// before it attacks. True for every opponent but a mini boss and the boss (the run turns it off for them).
        /// </summary>
        public bool PausesOnStepIn { get; set; } = true;

        /// <summary>True while it holds its attacks because you just stepped in to its reach (see <see cref="PausesOnStepIn"/>).</summary>
        public bool IsPausing(int tick) => tick < _pauseUntil;

        private int _openUntil = -1;

        /// <summary>The tick its observe pause after its own attack ends (<see cref="BrainStyle.Observe"/>).</summary>
        private int _observeUntil = -1;

        /// <summary>True while it watches you after an attack of its own before it attacks again (<see cref="BrainStyle.Observe"/>).</summary>
        public bool IsObserving(int tick) => tick < _observeUntil;

        /// <summary>False makes it stand still and press nothing, for practising on it.</summary>
        public bool Active { get; set; } = true;

        /// <summary>What it is doing right now.</summary>
        public BrainIntent Intent { get; private set; } = BrainIntent.Still;

        /// <summary>This tick's buttons and stick for the fighter on <paramref name="side"/> of <paramref name="duel"/>.</summary>
        public BrainInput Think(Duel duel, Side side)
        {
            if (duel == null) throw new ArgumentNullException(nameof(duel));
            var me = duel[side];
            var foe = duel[side == Side.One ? Side.Two : Side.One];
            Record(foe, duel.Tick);

            if (!Active || duel.IsOver || duel.Tick < duel.Rules.OpponentReady)
            {
                _plannedParryTick = -1;
                _plannedClashTick = -1;
                _planned = null;
                _downPlan = false;
                Intent = BrainIntent.Still;
                return BrainInput.None;
            }

            var next = me.NextState();
            int distance = duel.DistanceCm;
            WatchStepIn(duel, me, foe, distance);

            // Its own attack under way: afterwards it backs off to watch (Chan: never left face to face doing nothing), if its
            // style says so (back_off, decided once an attack; Chan, Dec 2026: an easy opponent stands its ground).
            if (me.State.IsInMove() && me.Technique!.ReachCm > 0)
            {
                int start = MoveStart(me, duel.Tick);
                if (start != _backOffFor)
                {
                    _backOffFor = start;
                    _backingOff = _dice.Chance(Style.BackOff);
                }
                if (_backingOff) _resetting = true;
            }

            // Its own attack under way: the opening runs OpeningFrames past its last frame.
            if (OpeningFrames > 0 && me.State.IsInMove() && me.Technique!.ReachCm > 0) _openUntil = duel.Tick + OpeningFrames;
            bool selfOpen = IsOpen(duel.Tick);
            // Chan's rhythm: the observe pause runs Observe past its attack's last frame. Its string carries on as usual (1. below,
            // before any of this is asked), but nothing new is pressed in the attack's last frames either (a press there would
            // buffer straight into the next attack, with no pause at all).
            bool attacking = me.State.IsInMove() && me.Technique!.ReachCm > 0;
            if (Style.Observe > 0 && attacking) _observeUntil = duel.Tick + Style.Observe;
            bool observing = Style.Observe > 0 && (attacking || IsObserving(duel.Tick));
            if (selfOpen)
            {
                // No defending: drop anything planned, and never answer a strike started now, even after the opening.
                _plannedParryTick = -1;
                _plannedClashTick = -1;
                _plannedDashTick = -1;
                var started = SeenNow();
                if (started.Technique != null && started.State.IsInMove()) _decidedAttack = started.StartTick;
                if (foe.State.IsInMove()) _decidedAttack = Math.Max(_decidedAttack, MoveStart(foe, duel.Tick));
            }

            // What it was doing on the tick before this one: a combo that catches it doing nothing is one it may get out of;
            // one that catches it attacking, in a string or in its opening after an attack it never does (Chan).
            bool wasFree = _freeLastTick;
            _freeLastTick = me.CanAct && !selfOpen;

            // 0. Caught in a combo: once it has noticed (its reaction time), maybe dash or quick-step back out of it.
            if (me.State == FighterState.Hitstun)
            {
                _hitstunTicks++;
                if (_hitstunTicks == 1) _hitWhileFree = wasFree;
                // The boss (DefendsInHitstun) can parry or guard the next hit of the combo, if it sees it coming.
                if (me.DefendsInHitstun && !selfOpen)
                {
                    var defend = DefendInHitstun(duel, me, foe, distance);
                    if (defend != null) return defend.Value;
                }
                // Chan: a combo that runs too long, it gets out of for sure, sooner if it caught it doing nothing (even in its opening).
                int escapeAfter = _hitWhileFree ? EscapeHitsFree : EscapeHits;
                if (escapeAfter > 0 && me.ComboHitsTaken >= escapeAfter && next == FighterState.Hitstun)
                {
                    // Straight back, out of reach: your string's next hits turn to follow a step to the side.
                    if (me.CanQuickStepOutOfHitstun)
                    {
                        Intent = BrainIntent.SteppingOut;
                        return new BrainInput(SlotInput.None, MoveInput.Step(StepDirection.Back));
                    }
                    var dashOut = EscapeSlot(me);
                    if (dashOut != null && me.CanUse(me.Loadout[dashOut.Value]!)) return Dash(dashOut.Value, MoveInput.WalkBack, BrainIntent.Escaping);
                }
                if (_hitWhileFree && !selfOpen && !_escapeDecided && _hitstunTicks >= Math.Max(1, Style.Reaction) && next == FighterState.Hitstun)
                {
                    _escapeDecided = true;
                    var escape = EscapeSlot(me);
                    bool dash = escape != null && me.CanUse(me.Loadout[escape.Value]!);
                    bool step = StepEscapePct > 0 && me.CanQuickStepOutOfHitstun;
                    // A mini boss or the boss: its own chance, by dash if it has one, otherwise a quick step. Anyone else: a dash
                    // at its step chance.
                    if ((dash || step) && _dice.Chance(StepEscapePct > 0 ? StepEscapePct : Style.Step))
                    {
                        if (dash) return Dash(escape!.Value, MoveInput.WalkBack, BrainIntent.Escaping);
                        Intent = BrainIntent.SteppingOut;
                        var way = _dice.Chance(50) ? StepDirection.Back : _dice.Chance(50) ? StepDirection.Left : StepDirection.Right;
                        return new BrainInput(SlotInput.None, MoveInput.Step(way));
                    }
                }
                return BrainInput.None;
            }
            _hitstunTicks = 0;
            _escapeDecided = false;

            // 0b. Knocked down: it lies there get_up_min to get_up_max frames (rolled once per knockdown, Chan: not straight back up even
            // with stamina to spare), then rolls back away (step chance) or rises.
            if (me.State == FighterState.KnockedDown)
            {
                Intent = BrainIntent.GettingUp;
                if (_getUpFrame < 0)
                    _getUpFrame = Style.GetUpMin + (Style.GetUpMax > Style.GetUpMin ? _dice.Below(Style.GetUpMax - Style.GetUpMin + 1) : 0);
                if (!me.CanGetUp || me.DownFrame < _getUpFrame) return BrainInput.None;
                return _dice.Chance(Style.Step) ? Walk(MoveInput.WalkBack) : new BrainInput(SlotInput.Press(Slot.Square), MoveInput.None);
            }
            _getUpFrame = -1;

            // 0c. Grabbed: maybe break out with a grab of its own, its reaction time after the window opens.
            if (me.State == FighterState.Grabbed)
            {
                int key = foe.MoveFrame * 16 + foe.GrabHitsDone;
                if (key != _grabWindowKey)
                {
                    _grabWindowKey = key;
                    var breaker = GrabBreakSlot(me);
                    _grabPressTick = breaker != null && foe.HoldCanBeBroken && _dice.Chance(Style.BreakOut)
                        ? duel.Tick + Math.Max(1, Style.Reaction) + _dice.Below(6) : -1;
                }
                if (_grabPressTick >= 0 && duel.Tick >= _grabPressTick)
                {
                    _grabPressTick = -1;
                    var breaker = GrabBreakSlot(me);
                    if (breaker != null) return Press(breaker.Value, BrainIntent.BreakingOut);
                }
                return BrainInput.None;
            }

            // 0d. Holding someone in 龙爪手: tap for each strike, a little after each window opens.
            if (me.IsHolding && me.Technique!.IsMultiGrab && me.Slot != null)
            {
                Intent = BrainIntent.Clawing;
                int key = -1 - me.GrabHitsDone;
                if (key != _grabWindowKey)
                {
                    _grabWindowKey = key;
                    _grabPressTick = duel.Tick + Math.Max(duel.Rules.GrabStrikeGap, Style.Reaction / 2) + _dice.Below(4);
                }
                if (duel.Tick >= _grabPressTick) return Press(me.Slot.Value, BrainIntent.Clawing);
                return BrainInput.None;
            }

            _grabWindowKey = int.MinValue;

            // 0e. Its 硬气功 guard is up: hold it while it sees a strike coming or going, then let go.
            if (me.State.IsInMove() && me.Technique!.IsGuard && me.Slot != null)
            {
                var watched = SeenNow();
                bool threat = watched.Technique != null && watched.State.IsInMove() && watched.Technique.ReachCm > 0
                    && watched.State != FighterState.Recovery;
                if (_guarding && (threat || duel.Tick < _guardUntil) && !me.IsExhausted)
                {
                    Intent = BrainIntent.Guarding;
                    return new BrainInput(SlotInput.Hold(me.Slot.Value), MoveInput.None);
                }
                _guarding = false;
                return BrainInput.None;
            }
            _guarding = false;

            // 0f. Lost you after a jump over it: for its reaction time it carries on as if you were still in front, then it notices
            // (SetUpLockOn: the duel finds you for it then) and turns round, pressing nothing. After a jump it turns slowly and backs
            // away from you as it turns, to keep its distance (Chan: not standing still doing nothing). Lost longer than its reaction
            // (a side quick step), it stands still till it finds you. Blinded (鹤形拳 Lv4 A, 3 s) it fights on, blindly: walking and
            // striking the way it faces.
            if (!me.IsLockedOn && !me.IsBlinded)
            {
                _unlockedTicks++;
                if (_unlockedTicks > Style.Reaction)
                {
                    Intent = BrainIntent.Searching;
                    return BrainInput.None;
                }
            }
            else
            {
                _unlockedTicks = 0;
                if (me.IsTurning && !me.IsBlinded)
                {
                    Intent = BrainIntent.Turning;
                    return me.IsTurningFromJump ? Walk(MoveInput.WalkBack) : BrainInput.None;
                }
            }

            // 1. In its own string: carry on when the chain window opens.
            if (next.IsInMove())
            {
                // In the air in its own 纵云梯: the button and the stick stay held, so it flies the whole jump.
                if (me.IsAirborne && me.Slot != null)
                {
                    Intent = BrainIntent.Jumping;
                    return new BrainInput(SlotInput.Hold(me.Slot.Value), _jumpStick);
                }
                var t = me.Technique!;
                // 扫堂腿 (Chan): on the first frame of a move that can be charged it decides (its charge chance; never on you lying
                // down) and, charging, holds the button until the charge is committed. Its charge shows at once: the tell.
                if (me.Slot != null && me.State == FighterState.Startup)
                {
                    if (t.HasCharge && me.MoveFrame == 0) _charging = !foe.IsKnockedDown && _dice.Chance(Style.Charge);
                    bool held = t.HasCharge || me.IsCharging || me.ChargedFrom != null && me.MoveFrame <= t.ChargeFrames;
                    if (_charging && held)
                    {
                        Intent = BrainIntent.Attacking;
                        return new BrainInput(SlotInput.Hold(me.Slot.Value), MoveInput.None);
                    }
                }
                _charging = _charging && me.ChargedFrom == null && t.HasCharge;
                // A ready stance (鹤形拳 1): once it's set, the next hit comes at once (a foe has no use for waiting in it).
                if (me.IsHoldingReady && me.Slot != null && me.Loadout.Book != null)
                {
                    var unleash = me.Loadout.Book.NextOf(t);
                    if (unleash != null && me.CanUse(unleash)) return Press(me.Slot.Value, BrainIntent.Attacking);
                }
                if (next == FighterState.Recovery && t.HasNext && !t.AutoChain && me.Slot != null && me.Loadout.Book != null)
                {
                    int recoveryFrame = me.MoveFrame + 1 - t.StartupFrames - t.ActiveFrames;
                    int link = duel.Tick;
                    if (recoveryFrame == 0 && _decidedLink != link)
                    {
                        _decidedLink = link;
                        var following = me.Loadout.Book.NextOf(t);
                        // Its next hit would pass over a fighter its last hit struck lying down: the string ends there.
                        if (following != null && me.CanUse(following) && !(foe.IsKnockedDown && !following.HitsDown) && _dice.Chance(Style.Chain))
                            return Press(me.Slot.Value, BrainIntent.Attacking);
                    }
                }
                // Chan's combo chains: at the end of its own string, maybe on into another attack with a higher chain number.
                if (next == FighterState.Recovery && !t.HasNext && t.Chains && !t.IsGrab && Style.CrossChain > 0 && me.Loadout.Book != null)
                {
                    int recoveryFrame = me.MoveFrame + 1 - t.StartupFrames - t.ActiveFrames;
                    if (recoveryFrame == 0 && t.ChainWindowFrames > 0 && _decidedLink != duel.Tick)
                    {
                        _decidedLink = duel.Tick;
                        var onto = CrossChainSlot(me, foe, t, distance + (me.HitLanded ? t.KnockbackCm : 0));
                        if (onto != null && _dice.Chance(Style.CrossChain)) return Press(onto.Value, BrainIntent.Attacking);
                    }
                }
                return BrainInput.None;
            }

            // 2. A parry or dash already timed for a strike: wait for its frame, then press.
            if (_plannedDashTick >= 0)
            {
                bool sameStrike = foe.Technique != null && foe.State.IsInMove() && MoveStart(foe, duel.Tick) == _plannedAgainst;
                var dashSlot = DashSlot(me);
                if (!sameStrike || dashSlot == null) _plannedDashTick = -1;
                else if (duel.Tick >= _plannedDashTick)
                {
                    _plannedDashTick = -1;
                    if (next == FighterState.Idle) return Dash(dashSlot.Value, new MoveInput(0, _plannedDashRight), BrainIntent.Dodging);
                }
                else
                {
                    Intent = BrainIntent.Dodging;
                    return BrainInput.None;
                }
            }

            if (_plannedClashTick >= 0)
            {
                bool sameStrike = foe.Technique != null && foe.State.IsInMove() && MoveStart(foe, duel.Tick) == _plannedAgainst;
                if (!sameStrike) _plannedClashTick = -1;
                else if (duel.Tick >= _plannedClashTick)
                {
                    _plannedClashTick = -1;
                    var strike = me.Loadout[_plannedClashSlot];
                    if (strike != null && next == FighterState.Idle && me.CanUse(strike)) return Press(_plannedClashSlot, BrainIntent.Clashing);
                }
                else
                {
                    Intent = BrainIntent.Clashing;
                    return BrainInput.None;
                }
            }

            if (_plannedParryTick >= 0)
            {
                bool sameStrike = foe.Technique != null && foe.State.IsInMove() && MoveStart(foe, duel.Tick) == _plannedAgainst;
                if (!sameStrike) _plannedParryTick = -1;
                else if (duel.Tick >= _plannedParryTick)
                {
                    _plannedParryTick = -1;
                    var parrySlot = ParrySlot(me);
                    if (parrySlot != null && next == FighterState.Idle) return Press(parrySlot.Value, BrainIntent.Parrying);
                }
                else
                {
                    Intent = BrainIntent.Parrying;
                    return BrainInput.None;
                }
            }

            if (next != FighterState.Idle) return BrainInput.None;

            var seen = SeenNow();

            // 3. A strike it can see coming: parry it or step out of the way.
            if (!selfOpen && seen.Technique != null && seen.State == FighterState.Startup && seen.Technique.ReachCm > 0
                && seen.StartTick != _decidedAttack)
            {
                var t = seen.Technique;
                int hitTick = seen.StartTick + t.StartupFrames;
                bool comingAtMe = distance <= foe.FullReachCm(t) + ThreatMarginCm;
                if (comingAtMe && hitTick > duel.Tick)
                {
                    _decidedAttack = seen.StartTick;

                    // 拼招: time one of its own strikes into the strike's clash window (pure energy can't be clashed).
                    if (t.Clashable && !t.IsEnergy && t.ClashWindowFrames > 0 && Style.Clash > 0 && _dice.Chance(Style.Clash)
                        && PlanClash(me, t, seen.StartTick, duel.Tick, distance, out var clashSlot, out var clashTick))
                    {
                        if (clashTick <= duel.Tick) return Press(clashSlot, BrainIntent.Clashing);
                        _plannedClashTick = clashTick;
                        _plannedClashSlot = clashSlot;
                        _plannedAgainst = seen.StartTick;
                        Intent = BrainIntent.Clashing;
                        return BrainInput.None;
                    }

                    var parrySlot = ParrySlot(me);
                    // A parry can't stop a 擒拿 grab: get out of the way instead.
                    if (!t.IsGrab && parrySlot != null && me.CanUse(me.Loadout[parrySlot.Value]!) && _dice.Chance(Style.Parry))
                    {
                        var parry = me.Loadout[parrySlot.Value]!;
                        int aim = AimFrame(parry);
                        int pressTick = hitTick - parry.StartupFrames - aim;
                        if (pressTick <= duel.Tick) return Press(parrySlot.Value, BrainIntent.Parrying);
                        _plannedParryTick = pressTick;
                        _plannedAgainst = seen.StartTick;
                        Intent = BrainIntent.Parrying;
                        return BrainInput.None;
                    }
                    // 硬气功: raise the guard and hold it through the strike (it can't stop a grab either).
                    var guardSlot = GuardSlot(me);
                    if (!t.IsGrab && parrySlot == null && guardSlot != null && me.CanUse(me.Loadout[guardSlot.Value]!) && _dice.Chance(Style.Parry))
                    {
                        _guarding = true;
                        _guardUntil = hitTick + t.ActiveFrames + 2;
                        return Press(guardSlot.Value, BrainIntent.Guarding);
                    }
                    var dodgeSlot = DashSlot(me);
                    if (dodgeSlot != null && me.CanUse(me.Loadout[dodgeSlot.Value]!) && _dice.Chance(Style.Step))
                    {
                        // Dash to the side so the hit frame falls in the middle of the invincible frames.
                        var dash = me.Loadout[dodgeSlot.Value]!;
                        int right = _dice.Chance(50) ? -MoveInput.Full : MoveInput.Full;
                        int pressTick = hitTick - dash.InvincibleFrames / 2;
                        if (pressTick <= duel.Tick) return Dash(dodgeSlot.Value, new MoveInput(0, right), BrainIntent.Dodging);
                        _plannedDashTick = pressTick;
                        _plannedDashRight = right;
                        _plannedAgainst = seen.StartTick;
                        Intent = BrainIntent.Dodging;
                        return BrainInput.None;
                    }
                    if (dodgeSlot == null && me.CanQuickStep && _dice.Chance(Style.Step))
                    {
                        Intent = BrainIntent.Dodging;
                        return new BrainInput(SlotInput.None, MoveInput.Step(_dice.Chance(50) ? StepDirection.Left : StepDirection.Right));
                    }
                }
            }

            // 3b. Hurt, with Qi for a 炼气 heal, and well out of the other fighter's reach: maybe heal.
            if (--_healTicksLeft <= 0)
            {
                _healTicksLeft = Style.ThinkEvery;
                var healSlot = HealSlot(me);
                if (healSlot != null)
                {
                    var heal = me.Loadout[healSlot.Value]!;
                    bool hurt = me.MaxHp - me.Hp >= heal.Heal;
                    bool safe = distance >= LongestReach(foe) + HealMarginCm && !foe.State.IsInMove();
                    if (hurt && safe && me.CanUse(heal) && _dice.Chance(Style.Heal)) return Press(healSlot.Value, BrainIntent.Healing);
                }
                // 易筋经: out of reach, not buffed yet, with the Qi for it: channel the damage buff.
                var buffSlot = BuffSlot(me);
                if (buffSlot != null)
                {
                    var buff = me.Loadout[buffSlot.Value]!;
                    bool safe = distance >= LongestReach(foe) + HealMarginCm && !foe.State.IsInMove();
                    if (!me.IsBuffed && safe && me.CanUse(buff) && _dice.Chance(Style.Heal)) return Press(buffSlot.Value, BrainIntent.Buffing);
                }
            }

            // 4. Out of breath: back off and let stamina come back. It still parries (above) if it can pay.
            if (me.IsExhausted || me.UsesStamina && me.Stamina < Style.RestBelow)
            {
                Intent = BrainIntent.Resting;
                _circle = 0;
                _planned = null;
                _downPlan = false;
                // Hurt with a heal it can pay for (and a will to heal): back off far enough to heal safely.
                int restAt = RestDistanceCm;
                var healer = HealSlot(me);
                if (healer != null && Style.Heal > 0 && me.MaxHp - me.Hp >= me.Loadout[healer.Value]!.Heal
                    && me.CanAfford(me.Loadout[healer.Value]!))
                    restAt = Math.Max(restAt, LongestReach(foe) + HealMarginCm);
                return distance < restAt ? Walk(MoveInput.WalkBack) : BrainInput.None;
            }

            // 5. The other fighter is open (recovering, staggered or recoiling): punish.
            // A 炼气 heal in its wind-up or channel is open too: hit it before the heal lands.
            // Nothing it has can hit a fighter on the floor or getting up (invincible): wait for them to stand.
            bool foeDown = foe.State.IsGroundState();
            bool healing = seen.Technique != null && seen.Technique.IsHeal && seen.State != FighterState.Recovery;
            bool open = healing || seen.State == FighterState.Recovery || seen.State.IsStunned() && seen.State != FighterState.Hitstun;
            if (open && !foeDown && !observing && seen.StartTick != _decidedOpening)
            {
                var punisher = PickAttack(me, foe, distance);
                if (punisher != null)
                {
                    _decidedOpening = seen.StartTick;
                    if (_dice.Chance(Style.Punish)) return Press(punisher.Value, BrainIntent.Punishing);
                }
            }

            // 6. Neutral (Chan): it watches until it decides to attack, then goes in and attacks the moment it reaches, so
            // it is never face to face with you doing nothing. A fighter who is down: once per knockdown it may go in with a 下路
            // strike (Chan); otherwise it waits for them to stand.
            if (foeDown)
            {
                var onFloor = observing ? null : StrikeDown(duel, me, foe, distance);
                if (onFloor != null) return onFloor.Value;
                Intent = BrainIntent.Waiting;
                _circle = 0;
                return BrainInput.None;
            }
            // You just stepped in to its reach (Chan): a moment's pause, no attack and no walking, so you can strike first.
            // What it decided keeps: once the pause is over it may press it at once.
            if (IsPausing(duel.Tick))
            {
                Intent = BrainIntent.Pausing;
                _circle = 0;
                return BrainInput.None;
            }
            if (_planned != null && !observing) return GoIn(duel, me, foe, distance);

            // Watching, it sees you step in to the reach of one of its attacks (its PressReach): it attacks at once (Chan). Not
            // in its opening: that one is yours to punish.
            if (!selfOpen && !observing && SeesYouStepIn(me))
            {
                var answer = PickAttack(me, foe, distance, duel.Rules.BrainPressBeyond);
                if (answer != null)
                {
                    _planned = answer;
                    _resetting = false;
                    return GoIn(duel, me, foe, distance, fresh: true);
                }
            }

            if (--_choiceTicksLeft <= 0)
            {
                _choiceTicksLeft = Style.ThinkEvery;
                _circle = 0;
                // Decide to go in: with a grab (if you can be grabbed) or with an attack, the move picked now.
                // Observing after its own attack (Chan's rhythm): no going in yet, only watching (or a guess parry).
                var grab = observing ? null : GrabSlot(me, foe, 0);
                if (grab != null && _dice.Chance(Style.Grab))
                {
                    _planned = grab;
                    return GoIn(duel, me, foe, distance, fresh: true);
                }
                var attack = observing ? null : PickAttack(me, foe, 0);
                if (attack != null && _dice.Chance(Style.Aggression))
                {
                    _planned = attack;
                    return GoIn(duel, me, foe, distance, fresh: true);
                }
                var guessSlot = ParrySlot(me) ?? GuardSlot(me);
                int foeReach = EngageDistance(foe);
                if (!IsOpen(duel.Tick) && guessSlot != null && foeReach > 0 && distance <= foeReach + EngageMarginCm && foe.State == FighterState.Idle
                    && me.CanUse(me.Loadout[guessSlot.Value]!) && _dice.Chance(Style.Guess))
                {
                    if (me.Loadout[guessSlot.Value]!.IsGuard)
                    {
                        // A guess with the guard: hold it up a moment.
                        _guarding = true;
                        _guardUntil = duel.Tick + 20;
                    }
                    return Press(guessSlot.Value, BrainIntent.Guessing);
                }
                if (_dice.Chance(Style.Circle)) _circle = _dice.Chance(50) ? -1 : 1;
            }

            // Watching. Right after its own attack it first backs off out of its reach (unless it decided to go again), so it
            // isn't left face to face doing nothing; walk up to it while it watches and it stands its ground or circles.
            // A mini boss's opening after its attack is for you to punish: it stands there until the opening is over.
            if (_resetting && !selfOpen)
            {
                int watch = WatchDistance(me, duel.Rules.BrainPressBeyond);
                if (watch > 0 && distance < watch)
                {
                    Intent = BrainIntent.BackingOff;
                    // 鼠头僧 (Chan): runs for it with a quick step back, decided once each time it backs off.
                    if (Style.Flee > 0 && !_fleeRolled && me.CanQuickStep)
                    {
                        _fleeRolled = true;
                        if (_dice.Chance(Style.Flee)) return new BrainInput(SlotInput.None, MoveInput.Step(StepDirection.Back));
                    }
                    return Walk(MoveInput.WalkBack);
                }
                _resetting = false;
                _fleeRolled = false;
            }
            if (_circle != 0)
            {
                Intent = BrainIntent.Circling;
                return Walk(_circle < 0 ? MoveInput.WalkLeft : MoveInput.WalkRight);
            }
            Intent = BrainIntent.Waiting;
            return BrainInput.None;
        }

        /// <summary>
        /// Going in with the move it decided on: pressed the moment you are in its <see cref="PressReach"/>, otherwise it walks in
        /// (every think_every frames, with its step chance, it dashes in from far off or quick-steps in). Dropped if it can no
        /// longer use it (stamina, or a seal on a fighter already sealed, or a grab on someone who can't be grabbed now).
        /// <paramref name="fresh"/>: just decided, so the dash or quick-step roll comes at once.
        /// </summary>
        /// <summary>
        /// Chan: you're lying down. Once per knockdown it rolls its <see cref="BrainStyle.DownHit"/> chance and, if it has a 下路
        /// attack, goes in and presses it as soon as you're in its full reach (until you're up, or have taken down_hits_max hits
        /// on the floor). Null when it waits instead.
        /// </summary>
        private BrainInput? StrikeDown(Duel duel, Fighter me, Fighter foe, int distance)
        {
            if (foe.State != FighterState.KnockedDown || foe.DownHitsTaken >= duel.Rules.DownHitsMax)
            {
                if (_downPlan) _planned = null;
                _downPlan = false;
                return null;
            }
            if (_downPlan && _planned != null) return GoIn(duel, me, foe, distance);
            if (_downDecidedFor == foe.Knockdowns) return null;
            _downDecidedFor = foe.Knockdowns;
            var slot = DownHitSlot(me);
            if (slot == null || Style.DownHit <= 0 || !_dice.Chance(Style.DownHit)) return null;
            _planned = slot;
            _downPlan = true;
            return GoIn(duel, me, foe, distance, fresh: true);
        }

        /// <summary>The first slot holding an attack that hits a fighter lying down (下路) and it can use now; or null.</summary>
        private static Slot? DownHitSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (IsAttack(t) && !t!.IsGrab && t.HitsDown && me.CanUse(t)) return s;
            }
            return null;
        }

        private BrainInput GoIn(Duel duel, Fighter me, Fighter foe, int distance, bool fresh = false)
        {
            var slot = _planned!.Value;
            var t = me.Loadout[slot];
            // A strike meant for a fighter lying down is dropped once they're up.
            if (t == null || !me.CanUse(t) || t.SealFrames > 0 && foe.IsSealed || t.IsGrab && !CanGrabNow(foe)
                || t.HasNext && me.Loadout.Book?.Find(t.Next)?.CrippleFrames > 0 && foe.IsCrippled
                || _downPlan && foe.State != FighterState.KnockedDown)
            {
                _planned = null;
                _downPlan = false;
                Intent = BrainIntent.Waiting;
                return BrainInput.None;
            }
            // At a fighter lying down only the first hit counts: the string's later hits would pass over them.
            int reach = _downPlan ? me.FullReachCm(t) : PressReach(t, me.Loadout.Book, duel.Rules.BrainPressBeyond, me.SizePct);
            if (distance <= reach)
            {
                // Still flying back from the knockdown, nothing hits them yet: it waits in reach for them to land.
                if (_downPlan && foe.DownRules != null && foe.DownRules.IsFalling(foe))
                {
                    Intent = BrainIntent.Closing;
                    return BrainInput.None;
                }
                return Press(slot, t.IsGrab ? BrainIntent.Grabbing : BrainIntent.Attacking);
            }

            _circle = 0;
            if (fresh) _choiceTicksLeft = 0;
            if (--_choiceTicksLeft <= 0)
            {
                _choiceTicksLeft = Style.ThinkEvery;
                var dashIn = DashSlot(me);
                // A 纵云梯 leap would fly over: it only walks or quick-steps in with that.
                if (dashIn != null && !me.Loadout[dashIn.Value]!.IsJump && me.CanUse(me.Loadout[dashIn.Value]!)
                    && distance - me.Loadout[dashIn.Value]!.DashCm / 2 >= reach && _dice.Chance(Style.Step))
                    return Dash(dashIn.Value, MoveInput.None, BrainIntent.Closing); // no direction: straight in
                var steps = me.QuickStepRules;
                if (steps != null && me.CanQuickStep && distance - steps.DistanceCm >= reach - EngageMarginCm && _dice.Chance(Style.Step))
                {
                    Intent = BrainIntent.Closing;
                    return new BrainInput(SlotInput.None, MoveInput.Step(StepDirection.Forward));
                }
            }
            Intent = BrainIntent.Closing;
            return Walk(MoveInput.WalkForward);
        }

        /// <summary>
        /// How far off an opponent going in with <paramref name="t"/> presses it: the move's full reach (reach plus step-in plus
        /// lunge), or up to <paramref name="beyond"/> cm more (rules.csv brain_press_beyond) when a later hit of its string, carried
        /// forward by the hits before it, still reaches from there (Chan: slightly out of reach, the combo stepping in catches you).
        /// A grab, or a move with no string, presses from its full reach only. Reaches and steps at a body
        /// <paramref name="sizePct"/>% of the stick figure's (<see cref="Fighter.SizePct"/>); brain_press_beyond as it is.
        /// </summary>
        public static int PressReach(Technique t, TechniqueBook? book, int beyond, int sizePct = 100)
        {
            int reach = Fighter.SizedBy(t.FullReachCm, sizePct);
            if (t.IsGrab || beyond <= 0 || book == null || !t.HasNext) return reach;
            // An enemy's own slow string (Chan, 2026-12-25) starts only where its first hit lands: no swinging at the air.
            if (t.EnemyOnly || book.NextOf(t)!.EnemyOnly) return reach;
            int travel = 0, best = reach;
            var hit = t;
            for (int i = 0; hit != null && i < 16; i++)
            {
                best = Math.Max(best, travel + Fighter.SizedBy(hit.FullReachCm, sizePct));
                travel += Fighter.SizedBy(hit.AdvanceCm + hit.LungeCm, sizePct);
                hit = hit.HasNext ? book.NextOf(hit) : null;
            }
            return Math.Min(reach + beyond, best);
        }

        /// <summary>
        /// After each attack of its own it backs off at least this far before it watches: just out of the shortest <see cref="PressReach"/>
        /// among its attacks (plus <see cref="EngageMarginCm"/>). 0 with no attacks.
        /// </summary>
        public static int WatchDistance(Fighter me, int beyond)
        {
            int best = int.MaxValue;
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (IsAttack(t) && !t!.IsGrab) best = Math.Min(best, PressReach(t, me.Loadout.Book, beyond, me.SizePct));
            }
            return best == int.MaxValue ? 0 : best + EngageMarginCm;
        }

        private BrainInput Press(Slot slot, BrainIntent intent)
        {
            Intent = intent;
            _circle = 0;
            _planned = null;
            _downPlan = false;
            return new BrainInput(SlotInput.Press(slot), MoveInput.None);
        }

        /// <summary>Press the dash slot with the stick held <paramref name="way"/> (none: straight at the other fighter).</summary>
        private BrainInput Dash(Slot slot, MoveInput way, BrainIntent intent)
        {
            Intent = intent;
            _circle = 0;
            _jumpStick = way;
            return new BrainInput(SlotInput.Press(slot), way);
        }

        /// <summary>
        /// Starts its step-in pause on the first tick the other fighter comes in on it (a walk, a quick step, a dash or a lunge of
        /// their own toward it, at least a centimetre closer; not it walking in to them) while in the reach of one of its attacks
        /// (<see cref="ThreatReach"/>). Once a pause is given there is no other until they have been out of its reach, or haven't
        /// come any closer for a pause's length: so a quick step in after standing at the edge of its reach gets one, and a steady
        /// walk in gets one, not one every frame.
        /// </summary>
        private void WatchStepIn(Duel duel, Fighter me, Fighter foe, int distance)
        {
            var last = _foeLastPosition;
            _foeLastPosition = foe.Position;
            if (!PausesOnStepIn || Style.StepInPause <= 0 || !last.HasValue) return;
            if (distance > ThreatReach(me, duel.Rules.BrainPressBeyond))
            {
                _pauseArmed = true;
                _notComingInTicks = 0;
                return;
            }
            var toMe = me.Position - foe.Position;
            double length = toMe.Length;
            // Walking in (rules walk_stride, fight_walk_speed): still coming in while it walks toward me, so a steady walk in
            // gets one pause, not one every step.
            bool steppingIn = foe.WalkStepPermille >= 0 && foe.WalkStepForward > 0;
            bool comingIn = steppingIn || (length > 0 && FloorPoint.Dot(foe.Position - last.Value, toMe) / length >= FloorPoint.UnitsPerCm);
            if (!comingIn)
            {
                if (++_notComingInTicks >= Style.StepInPause) _pauseArmed = true;
                return;
            }
            _notComingInTicks = 0;
            if (!_pauseArmed) return;
            _pauseArmed = false;
            _pauseUntil = duel.Tick + Style.StepInPause;
        }

        /// <summary>The farthest it presses any of its attacks or grabs from (their <see cref="PressReach"/>). 0 with none.</summary>
        public static int ThreatReach(Fighter me, int beyond)
        {
            int best = 0;
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (IsAttack(t)) best = Math.Max(best, PressReach(t!, me.Loadout.Book, beyond, me.SizePct));
            }
            return best;
        }

        /// <summary>
        /// True if it goes for a fresh grab on <paramref name="foe"/> now: one a grab can catch, and not in hitstun (a grab only
        /// catches someone reeling as part of a chain; on its own it waits).
        /// </summary>
        private static bool CanGrabNow(Fighter foe) => Duel.CanBeGrabbed(foe) && foe.State != FighterState.Hitstun;

        /// <summary>
        /// Chan's combo chains: at the end of its string <paramref name="ending"/>, the slot of another attack whose next hit in line
        /// has a higher chain number, that it can use and that reaches <paramref name="distance"/> (the lowest number first; on a
        /// tie, the first slot). Null if none.
        /// </summary>
        private static Slot? CrossChainSlot(Fighter me, Fighter foe, Technique ending, int distance)
        {
            Slot? best = null;
            int bestNumber = int.MaxValue;
            foreach (var s in Slots.All)
            {
                if (s == me.Slot) continue;
                var entry = me.Loadout.ChainEntry(s, ending.ChainNumber);
                if (entry == null || !me.CanUse(entry) || me.FullReachCm(entry) < distance) continue;
                if (entry.SealFrames > 0 && foe.IsSealed || foe.IsKnockedDown && !entry.HitsDown) continue;
                if (entry.ChainNumber < bestNumber)
                {
                    best = s;
                    bestNumber = entry.ChainNumber;
                }
            }
            return best;
        }

        /// <summary>The first slot holding a move that can break out of hitstun, or null.</summary>
        private static Slot? EscapeSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.CanEscape) return s;
            }
            return null;
        }

        /// <summary>The first slot holding a 擒拿 grab that reaches from <paramref name="distance"/> (0: from anywhere), can be paid for and can catch <paramref name="foe"/> now; or null.</summary>
        private static Slot? GrabSlot(Fighter me, Fighter foe, int distance)
        {
            if (!CanGrabNow(foe)) return null;
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.IsGrab && me.FullReachCm(t) >= distance && me.CanUse(t)) return s;
            }
            return null;
        }

        /// <summary>The first slot holding a 擒拿 grab it can pay for, to break out of a grab with; or null.</summary>
        private static Slot? GrabBreakSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.IsGrab && me.CanUse(t)) return s;
            }
            return null;
        }

        /// <summary>The first slot holding a 硬气功 guard, or null.</summary>
        private static Slot? GuardSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.IsGuard) return s;
            }
            return null;
        }

        /// <summary>The first slot holding a 炼气 damage buff (易筋经), or null.</summary>
        private static Slot? BuffSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.IsBuff) return s;
            }
            return null;
        }

        /// <summary>The first slot holding a 炼气 heal, or null.</summary>
        private static Slot? HealSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.IsHeal) return s;
            }
            return null;
        }

        /// <summary>The farthest any of <paramref name="f"/>'s attacks reaches (reach plus step-in), or 0 with none.</summary>
        public static int LongestReach(Fighter f)
        {
            int best = 0;
            foreach (var s in Slots.All)
            {
                var t = f.Loadout[s];
                if (IsAttack(t)) best = Math.Max(best, f.FullReachCm(t!));
            }
            return best;
        }

        /// <summary>The first slot holding a 轻功 dash, or null.</summary>
        private static Slot? DashSlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.IsDash) return s;
            }
            return null;
        }

        private static BrainInput Walk(MoveInput move) => new BrainInput(SlotInput.None, move);

        /// <summary>
        /// Lets <paramref name="me"/> (this brain's fighter) lose you to a 纵云梯 over its head the way this brain plays it: it carries
        /// on for its reaction time, then notices and turns round over its <see cref="BrainStyle.Relock"/> frames per half turn,
        /// backing away from you as it turns.
        /// </summary>
        public void SetUpLockOn(Fighter me)
        {
            if (me == null) throw new ArgumentNullException(nameof(me));
            me.CanLoseLock = true;
            me.RelockFrames = Style.Reaction;
            me.JumpTurnFrames = Style.Relock;
        }

        /// <summary>Gives <paramref name="me"/> (this brain's fighter) its style's poise (Chan's 架势), full, at the start of a fight.</summary>
        public void SetUpPoise(Fighter me, Rules rules)
        {
            if (me == null) throw new ArgumentNullException(nameof(me));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            me.SetPoise(rules.PoiseOf(Style.Poise), rules.PoiseRefillFrames);
        }

        /// <summary>Gives <paramref name="me"/> (this brain's fighter) its style's body size and walking speed (see <see cref="BrainStyle.Size"/>, <see cref="BrainStyle.Walk"/>), at the start of a fight.</summary>
        public void SetUpSize(Fighter me)
        {
            if (me == null) throw new ArgumentNullException(nameof(me));
            me.SetSize(Style.Size);
            me.SetWalk(Style.Walk);
        }

        /// <summary>
        /// In hitstun, for a fighter that <see cref="Fighter.DefendsInHitstun"/> (the boss): the next strike of the combo, once it sees
        /// it coming (its reaction time), is met with its 化劲 parry (parry chance, timed like step 3) or its 硬气功 guard. Null to
        /// carry on as before (maybe dash out).
        /// </summary>
        private BrainInput? DefendInHitstun(Duel duel, Fighter me, Fighter foe, int distance)
        {
            if (_plannedParryTick >= 0)
            {
                bool sameStrike = foe.Technique != null && foe.State.IsInMove() && MoveStart(foe, duel.Tick) == _plannedAgainst;
                if (!sameStrike) _plannedParryTick = -1;
                else if (duel.Tick >= _plannedParryTick)
                {
                    _plannedParryTick = -1;
                    var timed = ParrySlot(me);
                    if (timed != null && me.CanUse(me.Loadout[timed.Value]!)) return Press(timed.Value, BrainIntent.Parrying);
                    return null;
                }
                else
                {
                    Intent = BrainIntent.Parrying;
                    return BrainInput.None;
                }
            }

            var seen = SeenNow();
            if (seen.Technique == null || seen.State != FighterState.Startup || seen.Technique.ReachCm <= 0 || seen.Technique.IsGrab
                || seen.StartTick == _decidedAttack) return null;
            var t = seen.Technique;
            int hitTick = seen.StartTick + t.StartupFrames;
            if (distance > foe.FullReachCm(t) + ThreatMarginCm || hitTick <= duel.Tick) return null;
            _decidedAttack = seen.StartTick;

            var parrySlot = ParrySlot(me);
            if (parrySlot != null && me.CanUse(me.Loadout[parrySlot.Value]!) && _dice.Chance(Style.Parry))
            {
                var parry = me.Loadout[parrySlot.Value]!;
                int pressTick = hitTick - parry.StartupFrames - AimFrame(parry);
                if (pressTick <= duel.Tick) return Press(parrySlot.Value, BrainIntent.Parrying);
                _plannedParryTick = pressTick;
                _plannedAgainst = seen.StartTick;
                Intent = BrainIntent.Parrying;
                return BrainInput.None;
            }
            var guardSlot = GuardSlot(me);
            if (parrySlot == null && guardSlot != null && me.CanUse(me.Loadout[guardSlot.Value]!) && _dice.Chance(Style.Parry))
            {
                _guarding = true;
                _guardUntil = hitTick + t.ActiveFrames + 2;
                return Press(guardSlot.Value, BrainIntent.Guarding);
            }
            return null;
        }

        /// <summary>The tick the fighter's current move started on, as seen before the tick numbered <paramref name="tick"/> runs.</summary>
        private static int MoveStart(Fighter f, int tick) => tick - 1 - f.MoveFrame;

        private void Record(Fighter foe, int tick)
        {
            if (foe.State != _lastFoeState)
            {
                _lastFoeState = foe.State;
                _lastFoeStateTick = tick - 1;
            }
            var seen = new Seen
            {
                State = foe.State,
                Technique = foe.State.IsInMove() ? foe.Technique : null,
                StartTick = foe.State.IsInMove() ? MoveStart(foe, tick) : _lastFoeStateTick,
                Position = foe.Position,
            };
            // A chained hit has a new start tick even if the state stays the same.
            _history[_recorded % _history.Length] = seen;
            _recorded++;
        }

        /// <summary>The other fighter as the brain sees them now: <see cref="BrainStyle.Reaction"/> ticks ago.</summary>
        private Seen SeenNow()
        {
            int back = Math.Min(Style.Reaction, _recorded - 1);
            return _history[(_recorded - 1 - back) % _history.Length];
        }

        /// <summary>It compares where it saw you this many ticks apart to see you step in (<see cref="SeesYouStepIn"/>).</summary>
        private const int StepInTicks = 3;

        /// <summary>
        /// Coming at least this many cm closer over <see cref="StepInTicks"/> ticks is stepping in: the fight walk covers 9.7 at
        /// fight_walk_speed 194, 4.9 at half a stick (it walks steadily since 2026-12-14; the old step-and-follow came in bursts),
        /// and 1 still catches a slow creep.
        /// </summary>
        private const int StepInCm = 1;

        /// <summary>
        /// As it sees you now (<see cref="BrainStyle.Reaction"/> ticks late): you are coming at it, walking or quick-stepping in,
        /// not in a move of your own.
        /// </summary>
        private bool SeesYouStepIn(Fighter me)
        {
            int back = Math.Min(Style.Reaction, _recorded - 1);
            if (_recorded - 1 - back - StepInTicks < 0) return false;
            var now = _history[(_recorded - 1 - back) % _history.Length];
            var before = _history[(_recorded - 1 - back - StepInTicks) % _history.Length];
            if (now.State != FighterState.Idle && now.State != FighterState.QuickStep) return false;
            var toMe = me.Position - before.Position;
            double length = toMe.Length;
            if (length <= 0) return false;
            double closer = FloorPoint.Dot(now.Position - before.Position, toMe) / length;
            return closer >= StepInCm * FloorPoint.UnitsPerCm;
        }

        /// <summary>Which frame of the parry's window to meet the strike on: in the perfect part, or in the plain block part.</summary>
        private int AimFrame(Technique parry)
        {
            int early = Math.Max(0, Math.Min(parry.EarlyBlockFrames, parry.ActiveFrames));
            int perfect = Math.Max(0, Math.Min(parry.PerfectParryFrames, parry.ActiveFrames - early));
            int plain = parry.ActiveFrames - early - perfect;
            if (perfect > 0 && (plain + early == 0 || _dice.Chance(Style.Perfect))) return early + _dice.Below(perfect);
            // A plain block: mostly a little late (after the perfect frames), sometimes a little early.
            if (early > 0 && (plain == 0 || _dice.Chance(25))) return _dice.Below(early);
            return early + perfect + _dice.Below(Math.Min(plain, 6));
        }

        /// <summary>
        /// Plans a clash (拼招) against <paramref name="strike"/>, which started on <paramref name="strikeStart"/>: one of its own
        /// clashable strikes that reaches and whose hit lands, pressed on <paramref name="tick"/> or later, on a frame of the strike's
        /// clash window. With <see cref="BrainStyle.Perfect"/> chance it aims for the perfect frames (any weight wins those), and if
        /// it is too late for them, or it didn't aim for them, the plain frames with a move at least as heavy as the strike (heavier
        /// first: it breaks through). Not aiming for perfect but with nothing heavy enough, it goes for the perfect frames after all
        /// (the only clash a lighter move wins). The heaviest move that is in time is picked. False if nothing fits.
        /// </summary>
        private bool PlanClash(Fighter me, Technique strike, int strikeStart, int tick, int distance, out Slot slot, out int pressTick)
        {
            slot = default;
            pressTick = -1;
            int windowStart = strike.ClashWindowStart;
            int perfectEnd = windowStart + Math.Min(strike.PerfectClashFrames, strike.ClashWindowFrames);
            int now = tick - strikeStart; // the strike's frame on this tick
            bool aimPerfect = perfectEnd > windowStart && _dice.Chance(Style.Perfect);
            if (aimPerfect && TryClashBand(me, strike, now, distance, windowStart, perfectEnd, false, out slot, out int frame))
            {
                pressTick = tick + frame - now - me.Loadout[slot]!.StartupFrames;
                return true;
            }
            if (TryClashBand(me, strike, now, distance, perfectEnd, strike.StartupFrames, true, out slot, out frame)
                || !aimPerfect && TryClashBand(me, strike, now, distance, windowStart, perfectEnd, false, out slot, out frame))
            {
                pressTick = tick + frame - now - me.Loadout[slot]!.StartupFrames;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The heaviest clashable strike it can pay for that reaches from <paramref name="distance"/> and, pressed now or later, lands on a
        /// frame of the strike from <paramref name="from"/> (inclusive) to <paramref name="to"/> (exclusive); and the frame it aims for.
        /// <paramref name="needWeight"/>: only moves at least as heavy as the strike (so it never loses the clash).
        /// </summary>
        private bool TryClashBand(Fighter me, Technique strike, int now, int distance, int from, int to, bool needWeight,
            out Slot slot, out int frame)
        {
            slot = default;
            frame = -1;
            int best = int.MinValue;
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (!IsAttack(t) || t!.IsGrab || !t.Clashable || t.IsEnergy || !me.CanUse(t) || me.FullReachCm(t) < distance) continue;
                int weight = Clash.EffectiveWeight(t, strike);
                if (needWeight && weight < Clash.EffectiveWeight(strike, t)) continue;
                int earliest = Math.Max(from, now + t.StartupFrames); // pressed this tick, it lands on the strike's frame now + startup
                if (earliest >= to || weight <= best) continue;
                best = weight;
                slot = s;
                frame = earliest + _dice.Below(Math.Min(to - earliest, 3));
            }
            return best != int.MinValue;
        }

        /// <summary>The first slot holding a 化劲 parry, or null.</summary>
        private static Slot? ParrySlot(Fighter me)
        {
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (t != null && t.Category == Category.Fangshen && t.PerfectParryFrames > 0) return s;
            }
            return null;
        }

        private static bool IsAttack(Technique? t) => t != null && t.ReachCm > 0;

        /// <summary>
        /// How close it walks in before it will attack: the shortest full reach (reach plus step-in) among its
        /// attacks, less <see cref="EngageMarginCm"/>, so every attack it has will reach. 0 if it has no attacks.
        /// A lunge (the step on the hit, 罗汉拳's or 打穴冲指's) doesn't count: it walks in until the hit reaches as it comes out.
        /// </summary>
        public static int EngageDistance(Fighter me)
        {
            int best = int.MaxValue;
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (IsAttack(t)) best = Math.Min(best, me.Sized(t!.ReachCm + t.AdvanceCm));
            }
            return best == int.MaxValue ? 0 : Math.Max(1, best - EngageMarginCm);
        }

        /// <summary>
        /// An attack that reaches from <paramref name="distance"/> (0: from anywhere) and it can pay for: a Qi-empowered one first,
        /// otherwise a heavy one with <see cref="BrainStyle.Heavy"/> chance, otherwise a lighter one. It doesn't throw a 点穴 seal
        /// at a fighter who is already sealed (the seal shows by their HP bar, so a person wouldn't either). With
        /// <paramref name="beyond"/> 0 or more, "reaches" is its <see cref="PressReach"/> with that brain_press_beyond.
        /// </summary>
        private Slot? PickAttack(Fighter me, Fighter foe, int distance, int beyond = -1)
        {
            Slot? empowered = null;
            int heavyCount = 0, lightCount = 0;
            var heavy = new Slot[Slots.Count];
            var light = new Slot[Slots.Count];
            foreach (var s in Slots.All)
            {
                var t = me.Loadout[s];
                if (!IsAttack(t) || t!.IsGrab || !me.CanUse(t)) continue;
                if ((beyond >= 0 ? PressReach(t, me.Loadout.Book, beyond, me.SizePct) : me.FullReachCm(t)) < distance) continue;
                if (t.SealFrames > 0 && foe.IsSealed) continue;
                if (t.HasNext && me.Loadout.Book?.Find(t.Next)?.CrippleFrames > 0 && foe.IsCrippled) continue;
                if (empowered == null && (t.AlwaysEmpowered || t.CanEmpower && me.Qi - t.QiCost >= t.EmpowerQi)) empowered = s;
                if (t.Weight >= Weight.Heavy) heavy[heavyCount++] = s;
                else light[lightCount++] = s;
            }
            if (empowered != null) return empowered;
            if (heavyCount == 0 && lightCount == 0) return null;
            bool goHeavy = lightCount == 0 || heavyCount > 0 && _dice.Chance(Style.Heavy);
            return goHeavy ? heavy[_dice.Below(heavyCount)] : light[_dice.Below(lightCount)];
        }
    }
}
