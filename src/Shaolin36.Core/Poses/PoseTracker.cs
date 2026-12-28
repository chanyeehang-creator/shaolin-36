using System;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// Follows one fighter frame by frame and gives the pose to show (the game's mannequin, the pose pictures and the tests all
    /// use it, so they show the same thing). It remembers the pose shown when the fighter's current move or state began (the
    /// entry): a string's next hit winds up from the last hit, a grabbed fighter is drawn from wherever it was caught, and a
    /// knocked-down one falls from the pose it was hit in.
    ///
    /// A 化劲 parry (少林柔掌, Chan) also has a look that outlasts its move, all pose only:
    /// <list type="bullet">
    /// <item>A block snaps into the guard with the hands swapped ("&lt;id&gt;.guard_swapped"), the legs still, and holds it for the
    /// rules' parry_guard_hold from the block, unless the fighter walks or acts. Pressed again meanwhile, the parry keeps the guard
    /// as it is through its window (no new wind-up); the next block swaps the hands back (".guard"), and so on.</item>
    /// <item>A perfect parry, from any frame of the window, snaps into the follow-through (".parry", ".parry@p", timed over the
    /// attacker's stagger) and holds its end while the attacker is staggered. Any move, step or walk ends it early.</item>
    /// <item>Then it eases back into the stance over the parry's recovery frames.</item>
    /// </list>
    ///
    /// Walking in a fight (pose only; Chan 2026-12-14: the legs of Mixamo's Standing Walk clips): the duel moves the body
    /// steadily and turns its walk cycle by the distance (<see cref="Fighter.WalkStepPermille"/>), and the legs play the sheet's
    /// walk keys (<see cref="PoseSheet.WalkPose(int, int, bool)"/>) right with it, from where that way's walk starts
    /// (<see cref="PoseSheet.WalkStartPermille"/>: a planted foot near the stance's), easing in from the stance over
    /// <see cref="WalkEaseFrames"/> frames. Let go, the body stops and the legs step back into the stance one foot after the
    /// other (<see cref="WalkSettleFrames"/>), lifted, so the feet don't slide.
    ///
    /// At ease (no enemy about, <see cref="Fighter.AtEase"/>): standing, the fighter eases into the sheet's "rest" pose over
    /// <see cref="RestEaseFrames"/> frames; moving, it jogs (<see cref="PoseSheet.JogPose"/>, the whole body, moved on by the
    /// distance covered, <see cref="JogStrideCm"/> per cycle). With an enemy back, it eases into its stance as long.
    ///
    /// After a hit (Chan, 2026-12-24; look only): the reaction goes on easing into the stance for <see cref="HitReturnFrames"/>
    /// after the fighter is free, so the arms don't snap back. Walking, stepping or running meanwhile, the legs move at once
    /// and the rest of the body finishes; a move or another hit starts from wherever it is. A stagger, a recoil, a dizzy or a
    /// hold ending eases back the same way.
    ///
    /// The guard hand's lock on the enemy's head (Chan, look only): <see cref="GuardLock"/> builds step by step while the
    /// fighter walks in its stance and drops back the moment anything takes it out of the stance; the game turns the guard arm
    /// by it.
    ///
    /// The head's lock on the opponent (Chan, look only): <see cref="HeadLock"/> eases in through a move marked head_lock
    /// (techniques.csv; a chain into another such move keeps it) and out over its last recovery frames; the game turns the head
    /// toward the opponent by it.
    /// </summary>
    public sealed class PoseTracker
    {
        private Technique? _move;
        private int _frame = -1;
        private FighterState _state = FighterState.Idle;
        private Pose? _entry;
        private int _joinedAt;         // the move's first frame shown, when it was joined part-way (else 0)

        private enum Guard { None, Block, Perfect }

        private Guard _guard;
        private int _parries;          // the fighter's Parries when last seen
        private bool _swapped;         // the guard's hands are swapped (each block swaps them)
        private int _guardFrame;       // frames since the latest block or perfect parry
        private int _holdFrames;       // how long that pose holds, from the parry
        private Technique? _parryMove; // the parry that made it
        private Pose? _parryFrom;      // a perfect parry: the pose it snapped out of
        private bool _retap;           // the parry pressed again while the guard held: it keeps the guard
        private Pose? _easeFrom;       // easing back into the stance from this, after a hold
        private int _easeFrame;

        private Pose? _breakFrom;      // the pose the blow that broke the stun gauge caught it in
        private int _breakFrame = -1;  // the fighter's StunBreakFrame last frame

        private MoveTimeline? _return; // still easing back from a hit: the reaction (or the way back from a pose it was held in)
        private Pose? _returnFrom;     // the pose that started from
        private int _returnFrame;      // the frame of it shown last
        private int _returned;         // frames since the fighter was free

        private FloorPoint _lastAt;    // where the fighter was last frame
        private bool _seen;
        private int _walkPermille;     // how far round the walk cycle the legs show (0-999)
        private int _walkStart;        // this walk: where round its cycle it started (the sheet's walkstart), added to the fighter's
        private int _lastStep = -1;    // the fighter's WalkStepPermille last frame
        private bool _rightLeads;      // this walk: its cycle started on the right foot
        private int _walkIn;           // 0 (standing) to WalkEaseFrames (walking)
        private Pose? _walkFrom;       // easing into a walk from these legs (it walked again while settling), else the stance's
        private Pose? _walkShown;      // the legs the walk showed last frame
        private int _settle = -1;      // frames into stepping back into the stance after letting go, -1 not settling
        private Pose? _settleFrom;     // the legs it let go in
        private bool _settleRightFirst;
        private int _settleLiftR, _settleLiftL; // cm each foot's step back lifts at most
        private int _walkWay;          // the way it walks, degrees clockwise from forward
        private int _easeIn;           // 0 (in its stance) to RestEaseFrames (at ease)
        private int _jogIn;            // 0 (standing at ease) to JogEaseFrames (jogging)
        private long _jogUnits;        // floor units jogged since the jog started
        private int _lockPermille;     // the guard hand's lock: thousandths of a step walked toward it (up to GuardLockSteps x 1000)
        private int _lockStep = -1;    // the fighter's WalkStepPermille when the lock last looked
        private int _headLock;         // the head's lock on the opponent, 0-1000
        private bool _wasDown;         // knocked out last frame
        private int _runIn;            // 0 (not running) to RunEaseFrames (running)
        private long _runUnits;        // floor units run since the run started
        private Pose? _stopFrom;       // the pose the run's stop started from

        /// <summary>
        /// Jogging at ease: the body travels this many cm per jog cycle (rules.csv jog_stride, look only; the game sets it).
        /// 0 = no jog: moving at ease shows the rest pose.
        /// </summary>
        public int JogStrideCm { get; set; }

        /// <summary>Running (Chan, Dec 2026): the body travels this many cm per run cycle (rules.csv run_stride, look only; the game sets it).</summary>
        public int RunStrideCm { get; set; } = 352;

        /// <summary>Braking out of a run: frames the "stop@p" keys play over (rules.csv run_stop_frames, look only; the game sets it).</summary>
        public int RunStopFrames { get; set; } = 30;

        /// <summary>
        /// Frames the body goes on easing back into the stance once free after a hit (rules.csv hit_return_frames, look only; the
        /// game sets it). 0 = in the stance the moment it is free.
        /// </summary>
        public int HitReturnFrames { get; set; }

        /// <summary>True while the body still eases back from a hit though the fighter is free (<see cref="HitReturnFrames"/>).</summary>
        public bool Returning => _return != null && _returned > 0;

        /// <summary>Frames it takes to break into the run cycle from the quick step.</summary>
        public const int RunEaseFrames = 5;

        /// <summary>How far into the run: 0 not running, <see cref="RunEaseFrames"/> running.</summary>
        public int RunIn => _runIn;

        /// <summary>
        /// Footsteps (Chan, 2026-12-14): running this frame, the steps run since the run started, in thousandths (a foot lands on
        /// each whole step: the left on even ones, the right on odd); -1 when not running (braking too: the stop is silent).
        /// </summary>
        public long RunSteps { get; private set; } = -1;

        /// <summary>
        /// Footsteps: jogging at ease (the jog shown, easing out too), the steps jogged since the jog started, in thousandths (as
        /// <see cref="RunSteps"/>); -1 when not.
        /// </summary>
        public long JogSteps { get; private set; } = -1;

        /// <summary>Thousandths of a step (half a cycle of <paramref name="strideCm"/>) in <paramref name="units"/> floor units.</summary>
        private static long StepsOf(long units, int strideCm) =>
            strideCm <= 0 ? -1 : units * 2000 / ((long)strideCm * FloorPoint.UnitsPerCm);

        /// <summary>The run cycle's share (0-999) shown.</summary>
        public int RunPermille => RunStrideCm <= 0 ? 0 : (int)(_runUnits * 1000 / ((long)RunStrideCm * FloorPoint.UnitsPerCm) % 1000);

        /// <summary>
        /// The guard hand's lock on the enemy's head (rules.csv guard_lock_steps, look only; the game sets it): how many steps
        /// (a step and its follow) of walking in the stance it takes to lock on fully. 0 = off.
        /// </summary>
        public int GuardLockSteps { get; set; }

        /// <summary>
        /// How far the guard hand has locked on to the enemy's head (Chan): 0, the stance's own hand as poses.csv has it, to 1000,
        /// locked on. It builds only while the fighter walks in its stance in a fight, by how far its feet have stepped (so a
        /// paused game or a slow walk doesn't change how many steps it takes), and holds while it stands still or quick steps.
        /// Anything else (a move, 轻功 included, a hit, a fall, being grabbed, a parry's guard, standing at ease with no enemy
        /// about) drops it back to 0, and it has to walk to lock on again. The game turns the guard arm by it (look only).
        /// </summary>
        public int GuardLock => GuardLockSteps <= 0 ? 0 : Math.Min(1000, _lockPermille / GuardLockSteps);

        /// <summary>
        /// How far the head has locked on to the opponent (Chan, look only): 0, the pose's own head, to 1000, turned toward
        /// them as far as the game allows (rules.csv head_lock_turn). It eases in over <see cref="HeadLockEaseIn"/> frames through a
        /// move marked head_lock (techniques.csv), stays on when one such move chains into another, and eases out over the move's
        /// last <see cref="HeadLockEaseOut"/> recovery frames (as the body settles into the stance) or as soon as anything else
        /// happens (a hit, a fall). The game turns the head by it.
        /// </summary>
        public int HeadLock => _headLock;

        /// <summary>Frames the head's lock takes to turn on fully.</summary>
        public const int HeadLockEaseIn = 8;

        /// <summary>Frames the head's lock takes to let go, at the end of the move or when it's cut short.</summary>
        public const int HeadLockEaseOut = 12;

        /// <summary>A new fight: the guard hand starts from the stance's own again, and so does the head.</summary>
        public void NewFight()
        {
            _lockPermille = 0;
            _lockStep = -1;
            _headLock = 0;
            _settle = -1;
            _walkFrom = null;
            _return = null;
        }

        /// <summary>Frames a fresh walk's legs take to ease out of the stance into the cycle.</summary>
        public const int WalkEaseFrames = 6;

        /// <summary>
        /// Frames the legs take to step back into the stance after letting go mid-walk (the body stops at once): one foot, then
        /// the other, half each, each lifted as it goes so neither slides over the floor (Chan, 2026-12-14: long strides).
        /// </summary>
        public const int WalkSettleFrames = 12;

        /// <summary>The most a foot lifts stepping back into the stance (cm).</summary>
        public const int MaxSettleLift = 12;

        /// <summary>Frames it takes to ease from its stance into standing at ease (no enemy about), and back.</summary>
        public const int RestEaseFrames = 15;

        /// <summary>Frames it takes to break into a jog from standing at ease, and to stop.</summary>
        public const int JogEaseFrames = 8;

        /// <summary>Degrees the walk's way turns at most per frame, so a change of way flows instead of snapping.</summary>
        public const int WalkTurnPerFrame = 30;

        // A move of more than this in a frame isn't a jog (a new round's start places).
        private const int MaxJogStepCm = 30;

        /// <summary>How far into the walk the legs are: 0 standing, <see cref="WalkEaseFrames"/> stepping (settling in between).</summary>
        public int WalkIn => _walkIn;

        /// <summary>How far round the walk cycle the legs show (0-999): the fighter's, from where this walk started (walkstart).</summary>
        public int WalkPermille => _walkPermille;

        /// <summary>True if the current (or last) walk's cycle started on the right foot.</summary>
        public bool RightLeads => _rightLeads;

        /// <summary>How far into standing at ease the fighter is: 0 in its stance, <see cref="RestEaseFrames"/> at ease.</summary>
        public int EaseIn => _easeIn;

        /// <summary>How far into a jog: 0 standing, <see cref="JogEaseFrames"/> jogging.</summary>
        public int JogIn => _jogIn;

        /// <summary>The jog cycle's share (0-999) shown.</summary>
        public int JogPermille => JogStrideCm <= 0 ? 0 : (int)(_jogUnits * 1000 / ((long)JogStrideCm * FloorPoint.UnitsPerCm) % 1000);

        /// <summary>The way the legs walk, degrees clockwise from forward (90 = to the fighter's right).</summary>
        public int WalkWay => _walkWay;

        /// <summary>The pose <see cref="Next"/> gave last, or null before the first.</summary>
        public Pose? Last { get; private set; }

        /// <summary>The pose to show for <paramref name="f"/> on this tick (call once per tick, after the duel steps).</summary>
        public Pose Next(Fighter f, PoseSheet sheet)
        {
            bool inMove = f.State.IsInMove() && !f.IsDown;
            bool fresh = inMove
                ? !ReferenceEquals(f.Technique, _move) || f.MoveFrame < _frame
                : f.State != _state;
            // Knocked out: the fall starts from the pose it was hit in, whatever state it was in.
            if (f.IsDown != _wasDown) fresh = true;
            _wasDown = f.IsDown;
            if (fresh)
            {
                _entry = Last ?? sheet.Stance;
                // A move that turned into another part-way (扫堂腿's charge let go, dropping back into the kick's wind-up):
                // the new one carries on from the pose shown, as if it had been reached on the frame before.
                _joinedAt = inMove && _move != null && !ReferenceEquals(f.Technique, _move) && f.MoveFrame > 0 ? f.MoveFrame : 0;
            }
            if (f.StunBreakFrame >= 0 && (_breakFrame < 0 || f.StunBreakFrame < _breakFrame)) _breakFrom = Last ?? sheet.Stance;
            _breakFrame = f.StunBreakFrame;
            var guard = GuardPose(f, sheet, fresh);
            var back = Return(f, sheet, guard != null);
            _move = inMove ? f.Technique : null;
            _frame = inMove ? f.MoveFrame : -1;
            _state = f.State;
            var shown = Walk(f, sheet, guard ?? Body(f, sheet, back));
            Last = Run(f, sheet, AtEase(f, sheet, shown));
            LockOn(f, guard != null);
            LookAt(f);
            return Last;
        }

        /// <summary>The fighter's pose, the way back from a hit (<paramref name="back"/>) going on under it.</summary>
        private Pose Body(Fighter f, PoseSheet sheet, Pose? back)
        {
            // The blow that broke its stun gauge has its own reel, on into the head shake (Chan, 2026-12-26).
            if (f.StunBreakFrame >= 0 && f.State.IsStunned() && f.State != FighterState.Grabbed && !f.IsDown && sheet.HasStunBreak)
            {
                _return = null;
                return sheet.StunBreak(_breakFrom!, f.StunBreakFrame, f.LastHitSide == HitSide.Left);
            }
            if (back == null) return sheet.PoseAt(f, _entry, _joinedAt, HitReturnFrames);
            // Dizzy next: the reaction sinks on into the slump while the head shake comes in over it.
            if (f.State == FighterState.Dizzy) return sheet.PoseAt(f, back);
            // Quick stepping: the legs step at once, the rest finishes.
            return f.State == FighterState.QuickStep ? back.WithLegsOf(sheet.PoseAt(f, _entry)) : back;
        }

        /// <summary>
        /// Keeps the way back from a hit (<see cref="HitReturnFrames"/>) and gives its pose while the fighter is free, stepping or
        /// dizzy; null when there is none to show. Call before the state is noted.
        /// </summary>
        private Pose? Return(Fighter f, PoseSheet sheet, bool guarding)
        {
            if (HitReturnFrames <= 0 || guarding || f.IsDown)
            {
                _return = null;
                return null;
            }
            if (f.State == FighterState.Hitstun || f.State == FighterState.Stagger)
            {
                Pose from;
                _return = f.State == FighterState.Hitstun
                    ? sheet.ReactionLine(f, _entry, HitReturnFrames, out from, out _returnFrame)
                    : sheet.StaggerLine(f, _entry, HitReturnFrames, out from, out _returnFrame);
                _returnFrom = from;
                _returned = 0;
                return null;
            }
            bool free = f.State == FighterState.Idle || f.State == FighterState.QuickStep;
            if (!free && f.State != FighterState.Dizzy)
            {
                _return = null;
                return null;
            }
            // Let go of by anything that held one pose to its end (a stumble, a stagger, a recoil, a hold, a dizzy).
            if (free && _state.IsStunned() && (_state != FighterState.Hitstun && _state != FighterState.Stagger || _return == null) && Last != null)
            {
                _return = MoveTimeline.Segment(HitReturnFrames, Array.Empty<MoveKey>(), sheet.Stance);
                _returnFrom = Last;
                _returnFrame = -1;
                _returned = 0;
            }
            if (_return == null) return null;
            _returnFrame++;
            _returned++;
            if (_returnFrame < _return.EndFrame || f.State == FighterState.Dizzy) return _return.At(_returnFrame, _returnFrom!);
            _return = null;
            return null;
        }

        /// <summary>Keeps <see cref="HeadLock"/>: on through a head_lock move, off over its last recovery frames and after.</summary>
        private void LookAt(Fighter f)
        {
            var t = f.Technique;
            bool on = f.State.IsInMove() && t != null && t.HeadLock;
            if (on && f.State == FighterState.Recovery)
                on = t!.RecoveryFrames - (f.MoveFrame - t.StartupFrames - t.ActiveFrames) > HeadLockEaseOut;
            _headLock = on
                ? Math.Min(1000, _headLock + (1000 + HeadLockEaseIn - 1) / HeadLockEaseIn)
                : Math.Max(0, _headLock - (1000 + HeadLockEaseOut - 1) / HeadLockEaseOut);
        }

        /// <summary>
        /// Keeps <see cref="GuardLock"/>: built by the steps walked in the stance, kept standing still or quick stepping, dropped
        /// by anything else.
        /// </summary>
        private void LockOn(Fighter f, bool guarding)
        {
            int now = f.WalkStepPermille, was = _lockStep;
            _lockStep = now;
            if (f.State == FighterState.QuickStep) return;
            if (f.State != FighterState.Idle || f.IsAirborne || f.IsDown || f.AtEase || f.IsBlinded || guarding)
            {
                _lockPermille = 0;
                return;
            }
            // WalkStepPermille: 0-999 round the walk cycle (a step of each foot), -1 not walking. Only walking counts, each tick
            // by how far round it went (from 0 on a fresh walk, past 999 back to 0), two steps a cycle.
            if (now < 0) return;
            int went = was < 0 ? now : now >= was ? now - was : now + 1000 - was;
            _lockPermille = Math.Min(GuardLockSteps * 1000, _lockPermille + 2 * went);
        }

        /// <summary>
        /// <paramref name="pose"/> with the walk keys blended into the legs while the fighter steps (or settles after a step
        /// it let go of).
        /// </summary>
        private Pose Walk(Fighter f, PoseSheet sheet, Pose pose)
        {
            int step = f.WalkStepPermille;
            // Free, or walking behind a held 硬气功 guard (硬气功 Lv2 B: the guard stays up, the legs walk).
            if (!sheet.HasWalk || f.State != FighterState.Idle && !f.CanGuardWalk || f.IsAirborne)
            {
                _walkIn = 0;
                _lastStep = -1;
                _settle = -1;
                _walkFrom = null;
                return pose;
            }
            if (step >= 0)
            {
                // Walking again while it steps back into the stance: it eases into the walk from where its legs are.
                if (_lastStep < 0 && _settle >= 0)
                {
                    _walkFrom = _walkShown;
                    _settle = -1;
                    _walkIn = 0;
                }
                double fwd = f.WalkStepForward, right = f.WalkStepRight;
                int way = ((int)Math.Round(Math.Atan2(right, fwd) * 180 / Math.PI) + 360) % 360;
                // A fresh walk starts on the foot the sheet's walk that way starts on (its start nearest the stance); turning
                // as it walks keeps that foot's rhythm, each way blended in step with it.
                // It starts where that way's planted foot is nearest the stance's (walkstart), so easing in hardly slides it.
                if (_lastStep < 0)
                {
                    _rightLeads = sheet.WalkLeadsRight(way);
                    _walkStart = sheet.WalkStartPermille(way);
                    _walkWay = way;
                }
                else _walkWay = TurnToward(_walkWay, way, WalkTurnPerFrame);
                // Into the walk over WalkEaseFrames (its cycle starts away from the stance), a frame each tick it walks.
                if (step != _lastStep && _walkIn < WalkEaseFrames) _walkIn++;
                _lastStep = step;
                _walkPermille = (step + _walkStart) % 1000;
                // Only the legs walk: the upper body keeps whatever it shows (the stance, or a parry still held).
                var legs = sheet.WalkPose(_walkWay, _walkPermille, _rightLeads);
                var from = _walkFrom != null ? pose.WithLegsOf(_walkFrom) : pose;
                if (_walkIn >= WalkEaseFrames) _walkFrom = null;
                _walkShown = pose.WithLegsOf(Pose.Blend(from, legs, Pose.Ease(_walkIn * 1000 / WalkEaseFrames)));
                return _walkShown;
            }
            // Let go: the body stops at once, and the legs step back into the stance.
            if (_lastStep >= 0 && _walkIn > 0 && _walkShown != null) StartSettle(_walkShown, pose);
            _lastStep = -1;
            _walkIn = 0;
            _walkFrom = null;
            if (_settle < 0) return pose;
            _walkShown = Settle(pose);
            return _walkShown;
        }

        /// <summary>
        /// Starts stepping back from <paramref name="from"/> (the legs it let go in) into <paramref name="stance"/>'s: first the
        /// foot already off the floor (or, both down, the one further from its place), then the other.
        /// </summary>
        private void StartSettle(Pose from, Pose stance)
        {
            int liftR = from.StepLift(Joint.KneeR), liftL = from.StepLift(Joint.KneeL);
            int farR = LegsApart(from, stance, Joint.LegR, Joint.KneeR), farL = LegsApart(from, stance, Joint.LegL, Joint.KneeL);
            _settleRightFirst = liftR != liftL ? liftR > liftL : farR >= farL;
            // A leg some 36 degrees off its place (a long stride's foot) lifts the most; a foot nearly there just slides in.
            _settleLiftR = farR < 6 ? 0 : Math.Min(MaxSettleLift, farR / 3);
            _settleLiftL = farL < 6 ? 0 : Math.Min(MaxSettleLift, farL / 3);
            _settleFrom = from;
            _settle = 0;
        }

        /// <summary>How far <paramref name="a"/>'s leg is turned from <paramref name="b"/>'s (degrees, roughly).</summary>
        private static int LegsApart(Pose a, Pose b, Joint leg, Joint knee) =>
            Math.Abs(a.Pitch(leg) - b.Pitch(leg)) + Math.Abs(a.Roll(leg) - b.Roll(leg)) + Math.Abs(a.Yaw(leg) - b.Yaw(leg)) / 2
            + Math.Abs(a.Pitch(knee) - b.Pitch(knee)) / 2;

        /// <summary>A frame of stepping back into the stance (<see cref="WalkSettleFrames"/>): <paramref name="pose"/>'s legs reached.</summary>
        private Pose Settle(Pose pose)
        {
            _settle++;
            int half = WalkSettleFrames / 2;
            var from = _settleFrom!;
            var (firstLeg, firstKnee, firstLift) = _settleRightFirst ? (Joint.LegR, Joint.KneeR, _settleLiftR) : (Joint.LegL, Joint.KneeL, _settleLiftL);
            var (nextLeg, nextKnee, nextLift) = _settleRightFirst ? (Joint.LegL, Joint.KneeL, _settleLiftL) : (Joint.LegR, Joint.KneeR, _settleLiftR);
            var shown = StepLeg(pose, from, firstLeg, firstKnee, _settle * 1000 / half, firstLift);
            shown = StepLeg(shown, from, nextLeg, nextKnee, (_settle - half) * 1000 / half, nextLift);
            if (_settle >= WalkSettleFrames) _settle = -1;
            return shown;
        }

        /// <summary>
        /// <paramref name="pose"/> with one leg <paramref name="permille"/> of its step from <paramref name="from"/>'s back to
        /// <paramref name="pose"/>'s own (eased), its foot lifted in an arc up to <paramref name="lift"/> cm on the way.
        /// </summary>
        private static Pose StepLeg(Pose pose, Pose from, Joint leg, Joint knee, int permille, int lift)
        {
            int u = Math.Max(0, Math.Min(1000, permille));
            var mid = Pose.Blend(from, pose, Pose.Ease(u));
            int arc = (int)((long)lift * 4 * u * (1000 - u) / 1_000_000);
            return pose.With(leg, mid.Pitch(leg), mid.Yaw(leg), mid.Roll(leg))
                .With(knee, mid.Pitch(knee), mid.Yaw(knee), Math.Max(mid.Roll(knee), arc));
        }

        /// <summary>True while the legs step back into the stance after letting go of a walk (<see cref="WalkSettleFrames"/>).</summary>
        public bool Settling => _settle >= 0;

        /// <summary>
        /// With no enemy about, <paramref name="pose"/> eased into standing at ease (the sheet's "rest") or, moving, a jog;
        /// with one, eased back out of it into the stance.
        /// </summary>
        private Pose AtEase(Fighter f, PoseSheet sheet, Pose pose)
        {
            var moved = _seen ? f.Position - _lastAt : FloorPoint.Zero;
            _lastAt = f.Position;
            _seen = true;
            var rest = sheet.Rest;
            bool idle = f.State == FighterState.Idle && !f.IsAirborne;
            JogSteps = -1;
            if (!idle || (rest == null && !sheet.HasJog))
            {
                // A move plays from the pose it started in: it needs no easing out.
                _easeIn = 0;
                _jogIn = 0;
                return pose;
            }
            if (f.AtEase) { if (_easeIn < RestEaseFrames) _easeIn++; }
            else if (_easeIn > 0) _easeIn--;
            long most = (long)MaxJogStepCm * FloorPoint.UnitsPerCm;
            bool jogging = f.AtEase && JogStrideCm > 0 && sheet.HasJog && !moved.IsZero && moved.LengthSquared <= most * most
                && !f.IsRunning && !f.IsStoppingRun;
            if (jogging)
            {
                if (_jogIn == 0) _jogUnits = 0;
                _jogUnits += (long)Math.Round(moved.Length);
                if (_jogIn < JogEaseFrames) _jogIn++;
            }
            else if (_jogIn > 0) _jogIn--;
            // Held through a frame it didn't move (half speed moves every other frame): its clock just doesn't move on.
            if (_jogIn > 0) JogSteps = StepsOf(_jogUnits, JogStrideCm);
            if (_easeIn == 0) return pose;
            var easy = rest ?? sheet.Stance;
            if (_jogIn > 0) easy = Pose.Blend(easy, sheet.JogPose(JogPermille), Pose.Ease(_jogIn * 1000 / JogEaseFrames));
            return Pose.Blend(pose, easy, Pose.Ease(_easeIn * 1000 / RestEaseFrames));
        }

        /// <summary>
        /// Chan's run (Dec 2026): running, <paramref name="pose"/> eased into the run cycle (<see cref="PoseSheet.RunPose"/>, the
        /// whole body, moved on by the distance covered, <see cref="RunStrideCm"/> per cycle); braking, the "stop@p" keys over
        /// <see cref="RunStopFrames"/> from the pose it let go in, into the stance (at ease, the "rest" pose).
        /// </summary>
        private Pose Run(Fighter f, PoseSheet sheet, Pose pose)
        {
            bool idle = f.State == FighterState.Idle && !f.IsAirborne && !f.IsDown;
            RunSteps = -1;
            if (idle && f.IsRunning)
            {
                _stopFrom = null;
                if (_runIn == 0) _runUnits = 0;
                // Moved this frame: AtEase has already noted where it is now, so the step is the run's own speed.
                long most = (long)MaxJogStepCm * FloorPoint.UnitsPerCm;
                var step = f.Position - _runAt;
                if (_runIn > 0 && !step.IsZero && step.LengthSquared <= most * most) _runUnits += (long)Math.Round(step.Length);
                _runAt = f.Position;
                if (_runIn < RunEaseFrames) _runIn++;
                RunSteps = StepsOf(_runUnits, RunStrideCm);
                var run = sheet.RunPose(RunPermille);
                var into = _runIn >= RunEaseFrames ? run : Pose.Blend(pose, run, Pose.Ease(_runIn * 1000 / RunEaseFrames));
                // Running out of a hit: the legs run at once, the rest joins them as it comes back.
                return Returning
                    ? Pose.Blend(pose, into, Pose.Ease(Math.Min(1000, _returned * 1000 / HitReturnFrames))).WithLegsOf(into)
                    : into;
            }
            _runAt = f.Position;
            if (idle && f.IsStoppingRun)
            {
                if (_stopFrom == null) _stopFrom = Last ?? pose;
                _runIn = 0;
                var end = f.AtEase ? sheet.Rest ?? sheet.Stance : sheet.Stance;
                var keys = sheet.TimelineKeys("stop");
                int total = Math.Max(1, RunStopFrames);
                return keys.Count == 0
                    ? Pose.Blend(_stopFrom, end, Pose.Ease((f.RunStopFrame + 1) * 1000 / total))
                    : MoveTimeline.Segment(total, keys, end).At(f.RunStopFrame, _stopFrom);
            }
            _stopFrom = null;
            _runIn = 0;
            return pose;
        }

        private FloorPoint _runAt;

        /// <summary><paramref name="from"/> turned toward <paramref name="to"/> (degrees) the short way, at most <paramref name="most"/>.</summary>
        private static int TurnToward(int from, int to, int most)
        {
            int d = ((to - from) % 360 + 540) % 360 - 180;
            if (d > most) d = most;
            else if (d < -most) d = -most;
            return ((from + d) % 360 + 360) % 360;
        }

        /// <summary>The 化劲 parry's guard or follow-through, if it's showing; null for the usual pose.</summary>
        private Pose? GuardPose(Fighter f, PoseSheet sheet, bool fresh)
        {
            // The blow it blocked took its last HP: it doesn't hold the guard, it falls.
            if (f.IsDown)
            {
                _parries = f.Parries;
                _easeFrom = null;
                End();
                return null;
            }
            if (f.Parries != _parries)
            {
                _parries = f.Parries;
                _parryMove = f.LastParryMove;
                _holdFrames = f.LastParryHoldFrames;
                _guardFrame = 0;
                _easeFrom = null;
                _retap = false;
                if (f.LastParry == ParryOutcome.PerfectParry)
                {
                    _guard = Guard.Perfect;
                    _swapped = false;
                    _parryFrom = Last ?? sheet.Stance;
                }
                else
                {
                    // The first block swaps the form's hands; each block after it, while the guard holds, swaps them back again.
                    _swapped = _guard != Guard.Block || !_swapped;
                    _guard = Guard.Block;
                }
            }
            else if (_guard != Guard.None) _guardFrame++;

            if (_guard == Guard.None || _parryMove == null) return Easing(f, sheet);
            var parry = _parryMove;
            switch (f.State)
            {
                case FighterState.Recoil:
                    if (f.SteppingBack) break;
                    return Held(sheet, parry);
                case FighterState.Idle:
                    // A parry pressed again ran its window out with nothing to block: its recovery has eased back already.
                    if (_retap) break;
                    if (!f.StickHeld && _guardFrame < _holdFrames) return Held(sheet, parry);
                    var from = Last;
                    End();
                    _easeFrom = from;
                    _easeFrame = -1;
                    return Easing(f, sheet);
                case FighterState.Startup:
                case FighterState.Active:
                case FighterState.Recovery:
                {
                    var t = f.Technique!;
                    if (_guard != Guard.Block || t.PerfectParryFrames <= 0 || !(fresh || _retap)) break;
                    // Pressed again while the guard holds: it keeps the guard, hands as they are, through the window.
                    _retap = true;
                    var guard = sheet.GuardOf(parry, _swapped);
                    if (f.State != FighterState.Recovery) return guard;
                    int r = Math.Max(1, t.RecoveryFrames);
                    int k = f.MoveFrame - t.StartupFrames - t.ActiveFrames;
                    return Pose.Blend(guard, sheet.Stance, Pose.Ease((k + 1) * 1000 / r));
                }
            }
            End();
            return null;
        }

        /// <summary>The block's guard, or the perfect parry's follow-through this far in.</summary>
        private Pose Held(PoseSheet sheet, Technique parry)
        {
            if (_guard == Guard.Block) return sheet.GuardOf(parry, _swapped);
            var keys = sheet.ParryKeysOf(parry);
            if (keys.Count == 0) return sheet.GuardOf(parry, false);
            return MoveTimeline.Segment(Math.Max(1, _holdFrames), keys).At(_guardFrame, _parryFrom ?? sheet.Stance);
        }

        private void End()
        {
            _guard = Guard.None;
            _swapped = false;
            _retap = false;
        }

        /// <summary>Easing back into the stance after a hold, over the parry's recovery frames; null once there (or doing anything else).</summary>
        private Pose? Easing(Fighter f, PoseSheet sheet)
        {
            if (_easeFrom == null) return null;
            if (f.State != FighterState.Idle)
            {
                _easeFrom = null;
                return null;
            }
            int n = Math.Max(1, _parryMove?.RecoveryFrames ?? 1);
            if (++_easeFrame >= n)
            {
                _easeFrom = null;
                return null;
            }
            return Pose.Blend(_easeFrom, sheet.Stance, Pose.Ease((_easeFrame + 1) * 1000 / n));
        }
    }
}
