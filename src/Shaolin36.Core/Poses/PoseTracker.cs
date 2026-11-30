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
    /// </summary>
    public sealed class PoseTracker
    {
        private Technique? _move;
        private int _frame = -1;
        private FighterState _state = FighterState.Idle;
        private Pose? _entry;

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

        /// <summary>The pose <see cref="Next"/> gave last, or null before the first.</summary>
        public Pose? Last { get; private set; }

        /// <summary>The pose to show for <paramref name="f"/> on this tick (call once per tick, after the duel steps).</summary>
        public Pose Next(Fighter f, PoseSheet sheet)
        {
            bool inMove = f.State.IsInMove();
            bool fresh = inMove
                ? !ReferenceEquals(f.Technique, _move) || f.MoveFrame < _frame
                : f.State != _state;
            if (fresh) _entry = Last ?? sheet.Stance;
            var guard = GuardPose(f, sheet, fresh);
            _move = inMove ? f.Technique : null;
            _frame = inMove ? f.MoveFrame : -1;
            _state = f.State;
            Last = guard ?? sheet.PoseAt(f, _entry);
            return Last;
        }

        /// <summary>The 化劲 parry's guard or follow-through, if it's showing; null for the usual pose.</summary>
        private Pose? GuardPose(Fighter f, PoseSheet sheet, bool fresh)
        {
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
