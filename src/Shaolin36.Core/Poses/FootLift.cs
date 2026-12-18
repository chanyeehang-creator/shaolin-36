using System;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// Which foot a pose lifts off the floor, for kicks, knee raises and one-leg stances. Standing poses keep both
    /// feet on the floor (the mannequin levels them); a leg swung far enough from straight down leaves the floor instead:
    /// it starts to lift at <see cref="StartDegrees"/> and is fully up from <see cref="FullDegrees"/>, so a blend into a
    /// kick lifts the foot smoothly. Only one foot can be up: when both legs are raised (a very deep horse stance) the
    /// pose stands on both. Look only, like every pose.
    /// </summary>
    public static class FootLift
    {
        /// <summary>A leg swung this far (forward, back or out to the side) starts to leave the floor.</summary>
        public const int StartDegrees = 75;

        /// <summary>A leg swung this far is fully off the floor: the thigh is about level with the hip. A deep horse stance stays below it.</summary>
        public const int FullDegrees = 85;

        /// <summary>How far a leg swings away from straight down: the larger of its pitch and its roll, read the short way round.</summary>
        public static int Raise(Pose p, Joint leg) => Raise(p.Pitch(leg), p.Roll(leg));

        /// <summary>
        /// How far a leg at <paramref name="pitch"/> and <paramref name="roll"/> swings from straight down: the larger of the two.
        /// Every leg can be written two ways (pitch, yaw, roll and 180 - pitch, yaw + 180, roll + 180 are the same leg), so it is
        /// read the way that swings it less: a leg written the long way round (130, 168, 146: the leg 50, -12, -34) lifts its
        /// foot exactly as the same leg written the short way (Chan, 2026-12-15: the hand studio wrote 罗汉拳 s2's crossing leg
        /// the long way, and the game took it for a kick).
        /// </summary>
        public static int Raise(int pitch, int roll)
        {
            int asWritten = Math.Max(Math.Abs(Wrap(pitch)), Math.Abs(Wrap(roll)));
            int otherWay = Math.Max(Math.Abs(Wrap(180 - pitch)), Math.Abs(Wrap(roll + 180)));
            return Math.Min(asWritten, otherWay);
        }

        private static int Wrap(int degrees)
        {
            degrees %= 360;
            return degrees > 180 ? degrees - 360 : degrees <= -180 ? degrees + 360 : degrees;
        }

        /// <summary>0 (standing) to 1000 (off the floor) for one leg's raise, ignoring the other leg.</summary>
        public static int OfRaise(int degrees)
        {
            if (degrees <= StartDegrees) return 0;
            if (degrees >= FullDegrees) return 1000;
            return (degrees - StartDegrees) * 1000 / (FullDegrees - StartDegrees);
        }

        /// <summary>
        /// How far the pose lifts a foot, 0 (both feet stand) to 1000 (one foot fully off the floor), and which one:
        /// the leg raised more. Raising the other leg as well takes it back down (both raised the same: both stand).
        /// </summary>
        public static int Of(Pose p, out bool right)
        {
            int r = OfRaise(Raise(p, Joint.LegR)), l = OfRaise(Raise(p, Joint.LegL));
            right = r > l;
            return Math.Abs(r - l);
        }
    }
}
