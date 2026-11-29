using System;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// Which way a 轻功 dash (瞬身术) flies, and how that turns its key poses. Look only: the dash slides the same either way.
    /// <para>
    /// The dash's wind-up and flight keys are posed for a dash straight back, away from the opponent: the figure leans back and
    /// flies head first, its back leading. Any other way, the same keys turn so the back still leads (a dash to the left faces
    /// right, Chan), mirrored when the way has any rightward part, so a right dash twists the other way round from a left one.
    /// A way with any forward part (toward the opponent) dives instead: face down, head first, facing where it goes (the body's
    /// pitch the other way). The recovery keys aren't turned: it lands facing the opponent, as they're posed.
    /// </para>
    /// </summary>
    public readonly struct DashWay : IEquatable<DashWay>
    {
        public DashWay(int forward, int right)
        {
            Forward = forward;
            Right = right;
        }

        /// <summary>Toward the opponent, out of 100 (negative is back), as the dash was aimed.</summary>
        public int Forward { get; }

        /// <summary>To the right, out of 100 (negative is left).</summary>
        public int Right { get; }

        /// <summary>The way <paramref name="f"/>'s 轻功 dash goes, or straight back (the keys as posed) for anything else.</summary>
        public static DashWay Of(Fighter f) =>
            f.IsDashing && !f.Technique!.IsJump ? new DashWay(f.DashForward, f.DashRight) : default;

        /// <summary>True when it dives face down (any forward part); otherwise it lies back.</summary>
        public bool Dives => Forward > 0;

        /// <summary>True when the keys are mirrored (any rightward part).</summary>
        public bool Mirrors => Right > 0;

        /// <summary>
        /// How far the figure turns from facing the opponent, in degrees (plus faces more to its left, like a hips yaw): its back
        /// to the way it goes when lying back, its front to it when diving. Never more than a quarter turn.
        /// </summary>
        public int Turn =>
            Dives ? Degrees(-Right, Forward) : Forward == 0 && Right == 0 ? 0 : Degrees(Right, -Forward);

        private static int Degrees(int y, int x) => (int)Math.Round(Math.Atan2(y, x) * 180 / Math.PI);

        /// <summary>True when the keys show as posed: a dash straight back.</summary>
        public bool AsPosed => !Dives && !Mirrors && Turn == 0;

        /// <summary><paramref name="key"/> turned to fly this way: mirrored, diving, then turned.</summary>
        public Pose Apply(Pose key)
        {
            if (AsPosed) return key;
            var p = Mirrors ? key.Mirrored() : key;
            int pitch = p.Pitch(Joint.Body);
            return p.WithBody(Dives ? -pitch : pitch, p.Yaw(Joint.Body) + Turn, p.Roll(Joint.Body));
        }

        public bool Equals(DashWay other) => Forward == other.Forward && Right == other.Right;

        public override bool Equals(object? obj) => obj is DashWay other && Equals(other);

        public override int GetHashCode() => Forward * 397 ^ Right;

        public override string ToString() => $"dash way {Forward} forward, {Right} right";
    }
}
