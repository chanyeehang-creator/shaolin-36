using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// A held fighter's grip this tick (<see cref="GripHold.Of"/>): the grabber's hand that holds the forearm
    /// (<see cref="Hand"/>, +1 right, -1 left), the held fighter's arm it holds (<see cref="Arm"/>), how firm the grip is in
    /// permille (<see cref="Permille"/>, 0 = not held by the forearm), and a handover under way: the hand it is passing to
    /// (<see cref="ToHand"/>) and how far it has gone there in permille (<see cref="ToPermille"/>: 1000 = in that hand).
    /// </summary>
    public readonly struct GripNow
    {
        public GripNow(int hand, int arm, int permille, int toHand, int toPermille)
        {
            Hand = hand;
            Arm = arm;
            Permille = permille;
            ToHand = toHand;
            ToPermille = toPermille;
        }

        public int Hand { get; }
        public int Arm { get; }
        public int Permille { get; }
        public int ToHand { get; }
        public int ToPermille { get; }

        public static GripNow None => new GripNow(0, 0, 0, 0, 0);

        /// <summary>The hand holding the forearm now: the handover's hand once it is done, else the first.</summary>
        public int HoldingHand => ToHand != 0 && ToPermille >= 1000 ? ToHand : Hand;
    }

    /// <summary>
    /// Look only (Chan, 2026-12-10, å°æ“’æ‹¿æ‰‹): how a fighter held by a grab with a grip (<see cref="Technique.GripHand"/>) has its
    /// forearm in the grabber's hand this tick. The game reaches the held arm there; the rules never see it.
    /// </summary>
    public static class GripHold
    {
        /// <summary>Frames the grip takes to take hold, from the catch.</summary>
        public const int EaseInFrames = 4;

        /// <summary>Frames the grip takes to let go once the throw lands (the held fighter drawn in eases back, no jump).</summary>
        public const int EaseOutFrames = 6;

        /// <summary>
        /// The grip on <paramref name="held"/> now. It eases in over the catch's first frames, holds through the hold, and lets
        /// go over the throw's first frames (at once on a break-out). With a handover (<see cref="Technique.HandoverHand"/>) the forearm
        /// passes from the first hand to the other between the hold keys at the handover's two percents (reached on the same
        /// frames as the pose sheet's hold@ keys), eased, and stays there.
        /// </summary>
        public static GripNow Of(Fighter held, Fighter? other = null)
        {
            var by = held.GrabbedBy;
            var t = by?.Technique;
            if (by != null && t != null && t.HasGrip && by.IsHolding)
            {
                int frame = by.HoldFrame;
                int permille = frame + 1 >= EaseInFrames ? 1000 : Smooth((frame + 1) * 1000 / EaseInFrames);
                return new GripNow(t.GripHand, t.GrippedArm, permille, t.HandoverHand, Handover(t, frame));
            }
            // Thrown by <paramref name="other"/>: the grip lets go over the throw's first frames instead of at once.
            var w = other?.Technique;
            if (other != null && w != null && w.HasGrip && other.AfterHold == HoldEnd.Thrown && other.State.IsInMove())
            {
                int r = other.MoveFrame - w.StartupFrames - w.ActiveFrames;
                if (r >= 0 && r < EaseOutFrames)
                    return new GripNow(w.GripHand, w.GrippedArm, 1000 - Smooth((r + 1) * 1000 / EaseOutFrames), w.HandoverHand,
                        Handover(w, w.HoldFrames - 1));
            }
            return GripNow.None;
        }

        // How far the handover has gone on hold frame <paramref name="frame"/>, in permille (0 without one).
        private static int Handover(Technique t, int frame)
        {
            if (t.HandoverHand == 0) return 0;
            int from = KeyFrame(t.HoldFrames, t.HandoverFromPct), until = KeyFrame(t.HoldFrames, t.HandoverToPct);
            return frame < from ? 0 : frame >= until ? 1000 : Smooth((frame - from) * 1000 / (until - from));
        }

        /// <summary>The hold frame a key at <paramref name="percent"/> is reached on (as MoveTimeline times a hold's keys).</summary>
        public static int KeyFrame(int length, int percent) =>
            percent == 0 ? 0 : System.Math.Max(0, (length * percent + 99) / 100 - 1);

        // smoothstep, in whole permille
        private static int Smooth(int x) => x * x / 1000 * (3000 - 2 * x) / 1000;
    }
}
