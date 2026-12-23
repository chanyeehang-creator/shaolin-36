using System;
using System.Collections.Generic;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// One tick of a recorded move (<see cref="MoveReplay"/>): the pose the figure shows, how it stands, where it is and what the
    /// move is doing. Places are in centimetres from where the fighter started: forward (toward the opponent at the start),
    /// side (plus to the fighter's right) and up. Facing is a floor direction in the same frame (forward, side).
    /// </summary>
    public sealed class ReplayFrame
    {
        public ReplayFrame(Pose pose, bool plantFeet, bool restOnFloor, int forwardCm, int sideCm, int upCm, int facingForward,
            int facingSide, string label, bool active, Pose foePose, bool foePlantFeet, bool foeRestOnFloor, int foeForwardCm,
            int foeSideCm, int foeUpCm, int foeFacingForward, int foeFacingSide, int headLock = 0,
            int foeGripHand = 0, int foeGrippedArm = 0, int foeGrip = 0, int foeGripToHand = 0, int foeGripTo = 0,
            int hopCm = 0, int foeHopCm = 0)
        {
            HopCm = hopCm;
            FoeHopCm = foeHopCm;
            FoeGripToHand = foeGripToHand;
            FoeGripTo = foeGripTo;
            HeadLock = headLock;
            FoeGripHand = foeGripHand;
            FoeGrippedArm = foeGrippedArm;
            FoeGrip = foeGrip;
            Pose = pose;
            PlantFeet = plantFeet;
            RestOnFloor = restOnFloor;
            ForwardCm = forwardCm;
            SideCm = sideCm;
            UpCm = upCm;
            FacingForward = facingForward;
            FacingSide = facingSide;
            Label = label;
            Active = active;
            FoePose = foePose;
            FoePlantFeet = foePlantFeet;
            FoeRestOnFloor = foeRestOnFloor;
            FoeForwardCm = foeForwardCm;
            FoeSideCm = foeSideCm;
            FoeUpCm = foeUpCm;
            FoeFacingForward = foeFacingForward;
            FoeFacingSide = foeFacingSide;
        }

        public Pose Pose { get; }

        /// <summary>The lower foot stands on the floor (a figure's footing, as the game stands it).</summary>
        public bool PlantFeet { get; }

        /// <summary>Turned over, the lowest part rests on the floor (off in 瞬身术's flight).</summary>
        public bool RestOnFloor { get; }

        public int ForwardCm { get; }
        public int SideCm { get; }

        /// <summary>Lifted off the floor: a jump, 瞬身术's float, a knockdown's fall.</summary>
        public int UpCm { get; }

        /// <summary>
        /// The part of <see cref="UpCm"/> that is a jumping strike's hop (鹤形拳's kick): the feet stay planted, on the hop's
        /// height instead of the floor, so the figure leaves the floor with it.
        /// </summary>
        public int HopCm { get; }

        /// <summary>The other fighter's <see cref="HopCm"/>.</summary>
        public int FoeHopCm { get; }

        public int FacingForward { get; }
        public int FacingSide { get; }

        /// <summary>What the move is doing, as the pose-shot strips label it ("hit 1 wind-up 3/19" and where it has moved).</summary>
        public string Label { get; }

        /// <summary>A hit frame (the strike can land).</summary>
        public bool Active { get; }

        /// <summary>How far the head has locked on to the opponent this tick, 0-1000 (<see cref="PoseTracker.HeadLock"/>).</summary>
        public int HeadLock { get; }

        public Pose FoePose { get; }

        /// <summary>
        /// Held by a grab with a grip (<see cref="GripHold"/>): the hand of the replayed fighter that holds the opponent's
        /// forearm, the opponent's arm it holds (+1 right, -1 left, 0 none) and how firm the grip is, in permille.
        /// </summary>
        public int FoeGripHand { get; }

        /// <summary>See <see cref="FoeGripHand"/>.</summary>
        public int FoeGrippedArm { get; }

        /// <summary>See <see cref="FoeGripHand"/>.</summary>
        public int FoeGrip { get; }

        /// <summary>A handover under way (<see cref="GripNow"/>): the hand the grip passes to and how far it has gone, in permille.</summary>
        public int FoeGripToHand { get; }

        /// <summary>See <see cref="FoeGripToHand"/>.</summary>
        public int FoeGripTo { get; }
        public bool FoePlantFeet { get; }
        public bool FoeRestOnFloor { get; }
        public int FoeForwardCm { get; }
        public int FoeSideCm { get; }
        public int FoeUpCm { get; }
        public int FoeFacingForward { get; }
        public int FoeFacingSide { get; }
    }

    /// <summary>
    /// Records a move as the game plays it, tick by tick, for the hand studio's replay: the fighter presses it against a standing
    /// opponent (placed so a strike's first hit lands, or a grab catches) and chains each next hit of the string on its first
    /// chain frame, as the pose-shot strips do. A 纵云梯 is held to its top; a 擒拿 with strikes taps them through its hold. Each
    /// tick's pose comes from the pose sheet given, so unsaved edits show. Look only: nothing here changes the rules.
    /// </summary>
    public static class MoveReplay
    {
        /// <summary>A multi-strike grab taps its next strike this many frames into its hold (as the strips do).</summary>
        public const int GrabTapAfter = 18;

        /// <summary>The longest a recording runs, in ticks (a move that never ends stops here).</summary>
        public const int MaxTicks = 600;

        /// <summary>
        /// The move a string starts with: <paramref name="id"/>'s first hit (the technique no other's <c>next</c> leads to). Null if
        /// <paramref name="id"/> isn't a technique.
        /// </summary>
        public static Technique? StringStart(IEnumerable<Technique> techniques, string id)
        {
            var byId = new Dictionary<string, Technique>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in techniques) byId[t.Id] = t;
            if (!byId.TryGetValue(id, out var at)) return null;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { at.Id };
            bool found = true;
            while (found)
            {
                found = false;
                foreach (var t in byId.Values)
                {
                    if (!string.Equals(t.Next, at.Id, StringComparison.OrdinalIgnoreCase) || !seen.Add(t.Id)) continue;
                    at = t;
                    found = true;
                    break;
                }
            }
            return at;
        }

        /// <summary>
        /// The string <paramref name="first"/> starts, recorded tick by tick until the fighter is done (and the opponent has
        /// stopped falling or stepping), then <paramref name="tailTicks"/> more of standing, so the settle back into the stance
        /// shows. <paramref name="stick"/> is held on the first tick (a dash's way).
        /// </summary>
        public static List<ReplayFrame> Record(Rules rules, IEnumerable<Technique> techniques, Technique first, PoseSheet sheet,
            int tailTicks = 20, MoveInput stick = default)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (first == null) throw new ArgumentNullException(nameof(first));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var book = new TechniqueBook(techniques);
            var mine = new Loadout(book);
            mine.Assign(Slot.Square, first);
            int apart = first.IsGrab ? rules.MinDistance + 10 : Math.Max(rules.MinDistance + 10, first.FullReachCm - 20);
            var duel = new Duel(rules, mine, new Loadout(book), 0, apart, rules.QiMax);
            var me = duel.One;
            var foe = duel.Two;
            var start = me.Position;
            var trackMe = new PoseTracker();
            var trackFoe = new PoseTracker();
            var frames = new List<ReplayFrame>();
            int tail = -1;
            for (int tick = 0; tick < MaxTicks; tick++)
            {
                // the string's own next hit only (a chain into another slot's move isn't this move)
                bool press = tick == 0 || me.InChainWindow && me.Technique!.HasNext
                    || me.IsHolding && first.IsMultiGrab && me.HoldFrame == GrabTapAfter - 1;
                bool hold = first.IsJump && tick > 0 && me.IsAirborne;
                var slots = press ? SlotInput.Press(Slot.Square) : hold ? SlotInput.Hold(Slot.Square) : SlotInput.None;
                duel.Step(slots, SlotInput.None, tick == 0 || hold ? stick : MoveInput.None, MoveInput.None);
                bool foeFalling = foe.DownRules != null && foe.DownRules.IsFalling(foe);
                bool done = tick > 0 && !me.State.IsInMove() && !foeFalling && !foe.State.IsInMove() && !foe.SteppingBack;
                if (done && tail < 0) tail = 0;
                if (tail >= 0 && tail++ >= tailTicks) break;
                frames.Add(Frame(duel, me, foe, start, trackMe.Next(me, sheet), trackFoe.Next(foe, sheet), trackMe.HeadLock, tail >= 0));
            }
            return frames;
        }

        private static ReplayFrame Frame(Duel duel, Fighter me, Fighter foe, FloorPoint start, Pose mine, Pose theirs, int headLock, bool after)
        {
            var (plant, rest) = Footing(me);
            var (foePlant, foeRest) = Footing(foe);
            var at = me.Position - start;
            var foeAt = foe.Position - start;
            var grip = GripHold.Of(foe, me);
            // The ticks after the move are the replay's own (so the settle shows): the game goes on from the move's last frame.
            string label = after ? "done: the move is over (replay only)\n" + Label(me, duel).Split('\n')[1] : Label(me, duel);
            return new ReplayFrame(mine, plant, rest, at.XCm, at.ZCm, Lift(duel, me), me.Facing.X, me.Facing.Z, label,
                me.State == FighterState.Active && !me.IsHolding,
                theirs, foePlant, foeRest, foeAt.XCm, foeAt.ZCm, Lift(duel, foe), foe.Facing.X, foe.Facing.Z, headLock,
                grip.Hand, grip.Arm, grip.Permille, grip.ToHand, grip.ToPermille, me.HopLiftCm, foe.HopLiftCm);
        }

        /// <summary>How the game stands a figure (Mannequin.Show): feet planted on the ground, a 瞬身术 turning over in the air.</summary>
        public static (bool plantFeet, bool restOnFloor) Footing(Fighter f)
        {
            bool flying = f.IsInDashFlight;
            return (!f.IsAirborne && !flying && !f.IsDown && !f.State.IsGroundState(), !flying && !f.IsAirborne);
        }

        private static int Lift(Duel duel, Fighter f) => duel.HeightCm(f) + duel.DashLiftCm(f) + duel.HopLiftCm(f) + duel.FallLiftCm(f);

        /// <summary>
        /// What a fighter's move is doing this tick and where it has moved, as the pose-shot strips label it: "hit 1 wind-up 3/19"
        /// (or a grab's hold, strike, throw...), then "+15 cm" (and "side", "up"; or, for a grab, how far apart the two are).
        /// </summary>
        public static string Label(Fighter me, Duel duel, bool apart = false)
        {
            var t = me.Technique;
            string moved = $"{me.XCm:+0;-0;+0} cm" + (me.ZCm != 0 ? $" side {me.ZCm:+0;-0}" : "");
            int up = duel.HeightCm(me) + duel.DashLiftCm(me) + duel.HopLiftCm(me);
            if (up > 0) moved += $" up {up}";
            if (t != null && t.IsGrab || apart) moved = $"{duel.DistanceCm} cm apart";
            if (t == null) return me.SteppingBack ? $"step back\n{moved}" : $"done\n{moved}";
            string part;
            int at, of;
            int start = t.StartupFrames + t.ActiveFrames;
            if (me.IsHolding)
            {
                part = me.GrabHitsDone == 0 ? "hold" : $"strike {me.GrabHitsDone}";
                at = me.HoldFrame;
                of = t.HoldFrames;
            }
            else if (me.AfterHold != HoldEnd.None && me.State == FighterState.Recovery)
            {
                part = me.AfterHold == HoldEnd.Thrown ? "THROW" : me.AfterHold == HoldEnd.LastStrike ? $"strike {t.GrabHits}" : "let go";
                at = me.MoveFrame - start;
                of = t.RecoveryFrames;
            }
            else
            {
                part = me.State == FighterState.Startup ? "wind-up" : me.State == FighterState.Active ? "HIT" : "recovery";
                of = me.State == FighterState.Startup ? t.StartupFrames : me.State == FighterState.Active ? t.ActiveFrames : t.RecoveryFrames;
                at = me.State == FighterState.Startup ? me.MoveFrame : me.State == FighterState.Active ? me.MoveFrame - t.StartupFrames : me.MoveFrame - start;
                if (!t.IsGrab) part = $"hit {me.StringHit} {part}";
                if (me.ChargedFrom != null) part = $"charged {part}";
            }
            return $"{part} {at + 1}/{of}\n{moved}";
        }
    }
}
