using System;
using System.Collections.Generic;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// Which way a 轻功 dash (瞬身术) leaps, and how that turns its key poses. Look only: the dash slides the same either way.
    /// <para>
    /// Chan, 2026-12-10: 瞬身术 is a 旋子, a leap with one flat turn in the air and one more on the floor, the same leap whichever
    /// way it goes. Its keys are posed for a leap straight back, away from the opponent, spinning anticlockwise seen from above
    /// (the body's yaw climbing). Any other way, the same leap turns round (the whole figure's yaw) so it travels that way: the
    /// wind-up (the run-up) turns toward it a share at a time, by how far through the wind-up each key is, and the flight keys
    /// are turned all the way. A way with any rightward part is mirrored (the leap the other way round, spinning clockwise).
    /// The recovery keys are the spin on the floor: it goes on the leap's way from where it landed until it faces the opponent
    /// again, turning as near as it can to as far as posed (within half a turn of it), its keys spread over it as they
    /// spread over the turn as posed.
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

        /// <summary>True when the keys are mirrored (any rightward part): the leap spins the other way.</summary>
        public bool Mirrors => Right > 0;

        /// <summary>
        /// How far the leap turns from the way it was posed (straight back), in degrees (plus turns the figure to its left, like
        /// a hips yaw): -180 to 179. Straight forward is -180 (the same as forward and a touch to the left).
        /// </summary>
        public int Turn
        {
            get
            {
                if (Forward == 0 && Right == 0) return 0;
                int t = (int)Math.Round(Math.Atan2(Right, -Forward) * 180 / Math.PI);
                return t >= 180 ? t - 360 : t;
            }
        }

        /// <summary>True when the keys show as posed: a leap straight back.</summary>
        public bool AsPosed => !Mirrors && Turn == 0;

        /// <summary>A flight key (all the way round): mirrored, then turned.</summary>
        public Pose Apply(Pose key) => TurnedBy(key, Turn);

        /// <summary>A wind-up key <paramref name="percent"/> of the way through the run-up: turned that share of the way.</summary>
        public Pose ApplyWindUp(Pose key, int percent) => TurnedBy(key, Turn * Math.Max(0, Math.Min(100, percent)) / 100);

        private Pose TurnedBy(Pose key, int turn)
        {
            var p = Mirrors ? key.Mirrored() : key;
            return turn == 0 ? p : p.WithBody(p.Pitch(Joint.Body), Wrap(p.Yaw(Joint.Body) + turn), p.Roll(Joint.Body));
        }

        /// <summary>
        /// The recovery keys (the spin on the floor) for this way: <paramref name="landedAsPosed"/> is the yaw the flight ends on
        /// as posed (the last flight key's, after mirroring). As posed, the keys turn from there to facing the opponent; here
        /// they turn from where this leap lands, on the same way round, to facing the opponent.
        /// </summary>
        public List<Pose> ApplyRecovery(IReadOnlyList<Pose> keys, int landedAsPosed)
        {
            var mirrored = new List<Pose>(keys.Count);
            foreach (var k in keys) mirrored.Add(Mirrors ? k.Mirrored() : k);
            if (AsPosed || mirrored.Count == 0) return mirrored;
            // How far each key has turned from the landing, as posed (the short way between keys, as the blend turns).
            var turned = new int[mirrored.Count];
            int at = landedAsPosed, sum = 0;
            for (int i = 0; i < mirrored.Count; i++)
            {
                int y = mirrored[i].Yaw(Joint.Body);
                sum += Short(y - at);
                at = y;
                turned[i] = sum;
            }
            int total = sum;
            int landed = Wrap(landedAsPosed + Turn);
            // On the same way round as posed (or the leap's way, if the keys as posed don't turn), to facing the opponent: the
            // turn nearest the one as posed (within half a turn of it, so every way spins about as long), or at least a quarter
            // turn if the keys as posed don't turn.
            int way = total != 0 ? Math.Sign(total) : Mirrors ? -1 : 1;
            int need = way > 0 ? Mod(-landed, 360) : -Mod(landed, 360);
            if (total == 0)
            {
                if (Math.Abs(need) < 90) need += 360 * way;
            }
            else
            {
                while (Math.Abs(need + 360 * way - total) < Math.Abs(need - total)) need += 360 * way;
            }
            var result = new List<Pose>(mirrored.Count);
            for (int i = 0; i < mirrored.Count; i++)
            {
                var p = mirrored[i];
                // a key's share of the turn as posed; without a turn as posed, the last key faces the opponent
                long share = total != 0 ? 1000L * turned[i] / total : i == mirrored.Count - 1 ? 1000 : 0;
                int yaw = Wrap(landed + (int)(need * share / 1000));
                result.Add(p.WithBody(p.Pitch(Joint.Body), yaw, p.Roll(Joint.Body)));
            }
            return result;
        }

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        // -180 (exclusive) to 180
        private static int Short(int d)
        {
            d = Mod(d, 360);
            return d > 180 ? d - 360 : d;
        }

        // into the body yaw's range the short way blend reads (-180 to 180)
        private static int Wrap(int a) => Short(a);

        public bool Equals(DashWay other) => Forward == other.Forward && Right == other.Right;

        public override bool Equals(object? obj) => obj is DashWay other && Equals(other);

        public override int GetHashCode() => Forward * 397 ^ Right;

        public override string ToString() => $"dash way {Forward} forward, {Right} right";
    }
}
