using System;
using System.Collections.Generic;

namespace Shaolin36.Core.Poses
{
    /// <summary>One angle of a joint that goes a long way between two keys: 0 pitch, 1 yaw, 2 roll.</summary>
    public readonly struct AngleChange
    {
        public AngleChange(int axis, int from, int to)
        {
            Axis = axis;
            From = from;
            To = to;
        }

        public int Axis { get; }
        public int From { get; }
        public int To { get; }
        public int Degrees => Math.Abs(To - From);
    }

    /// <summary>A joint that swings the long way round between two keys (<see cref="SwingCheck"/>).</summary>
    public sealed class Swing
    {
        internal Swing(string from, string to, Joint joint, int turns, int needed, IReadOnlyList<AngleChange> causes, int[]? newFrom, int[]? newTo)
        {
            From = from;
            To = to;
            Joint = joint;
            Turns = turns;
            Needed = needed;
            Causes = causes;
            NewFrom = newFrom;
            NewTo = newTo;
        }

        /// <summary>The key it swings from, and the next one.</summary>
        public string From { get; }
        public string To { get; }
        public Joint Joint { get; }

        /// <summary>Degrees the joint turns through on its way, and the degrees the shortest way there would take.</summary>
        public int Turns { get; }
        public int Needed { get; }

        /// <summary>The angles that make it swing, the biggest change first.</summary>
        public IReadOnlyList<AngleChange> Causes { get; }

        /// <summary>
        /// The same limb position in other numbers (pitch, yaw, roll) for the first key, the second key, or both, that take the
        /// swing away without changing how the key looks. Null = that key stays as it is; both null = no such numbers.
        /// </summary>
        public int[]? NewFrom { get; }
        public int[]? NewTo { get; }
    }

    /// <summary>
    /// Finds limbs that swing or turn far more than they need to between one key and the next (Chan, 2026-12-24: 鹤形拳 4a's arm
    /// went all the way round between two keys that each looked right). The in-betweens blend each angle on its own
    /// (<see cref="Pose.Blend"/>), and the same limb position can be written two ways: (p, y, r) and (180 - p, y + 180, r + 180).
    /// Two keys written in different ways look alike and still swing. For the hand studio's warnings only: no rule of the fight
    /// uses it, so it may use floating point.
    /// </summary>
    public static class SwingCheck
    {
        /// <summary>A swing is one that turns at least this many degrees more than needed...</summary>
        public const int MinExtraDegrees = 60;

        /// <summary>...and at least this many percent of what's needed.</summary>
        public const int MinPercent = 150;

        /// <summary>An angle is named as a cause if it changes at least this much, and half as much as the one that changes most.</summary>
        private const int MinCauseDegrees = 45;

        /// <summary>The joints checked. Elbows and knees only bend, so they can't go a long way round.</summary>
        public static readonly Joint[] Checked =
        {
            Joint.ArmR, Joint.ArmL, Joint.LegR, Joint.LegL, Joint.HandR, Joint.HandL, Joint.Hips, Joint.Chest, Joint.Head,
        };

        /// <summary>
        /// The swings along <paramref name="keys"/>, in the order they play. <paramref name="frames"/>[i] is the frames from key i
        /// to key i + 1: only what is shown counts, so a strike that snaps in one frame has no in-between to swing through.
        /// </summary>
        public static List<Swing> Find(IReadOnlyList<Pose> keys, IReadOnlyList<int> frames)
        {
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            if (frames == null || frames.Count < keys.Count - 1) throw new ArgumentException("one frame count for each pair of keys", nameof(frames));
            var found = new List<Swing>();
            foreach (var joint in Checked)
            {
                int[][]? better = null;
                for (int i = 0; i + 1 < keys.Count; i++)
                {
                    int[] a = Angles(keys[i], joint), b = Angles(keys[i + 1], joint);
                    if (!IsSwing(joint, a, b, frames[i], out int turns, out int needed)) continue;
                    better ??= Respelled(keys, frames, joint);
                    int[]? newFrom = Same(better[i], a) ? null : better[i], newTo = Same(better[i + 1], b) ? null : better[i + 1];
                    if (newFrom == null && newTo == null || IsSwing(joint, better[i], better[i + 1], frames[i], out _, out _)) newFrom = newTo = null;
                    found.Add(new Swing(keys[i].Name, keys[i + 1].Name, joint, turns, needed, Causes(joint, a, b), newFrom, newTo));
                }
            }
            found.Sort((x, y) => Order(keys, x) - Order(keys, y));
            return found;
        }

        private static int Order(IReadOnlyList<Pose> keys, Swing s)
        {
            int at = 0;
            while (keys[at].Name != s.From) at++;
            return at * 100 + Array.IndexOf(Checked, s.Joint);
        }

        private static bool IsSwing(Joint joint, int[] a, int[] b, int frames, out int turns, out int needed)
        {
            double path = Path(joint, a, b, frames), direct = Between(Turn(joint, a[0], a[1], a[2]), Turn(joint, b[0], b[1], b[2]));
            turns = (int)Math.Round(path);
            needed = (int)Math.Round(direct);
            return turns - needed >= MinExtraDegrees && turns * 100 >= needed * MinPercent;
        }

        /// <summary>Degrees turned over the in-betweens shown, frame by frame, blended as <see cref="Pose.Blend"/> does.</summary>
        private static double Path(Joint joint, int[] a, int[] b, int frames)
        {
            double y = a[1];
            if (joint == Joint.Hips)
            {
                while (b[1] - y > 180) y += 360;
                while (y - b[1] > 180) y -= 360;
            }
            double sum = 0;
            var last = Turn(joint, a[0], y, a[2]);
            for (int f = 1; f <= frames; f++)
            {
                double t = (double)f / frames;
                var now = Turn(joint, a[0] + (b[0] - a[0]) * t, y + (b[1] - y) * t, a[2] + (b[2] - a[2]) * t);
                sum += Between(last, now);
                last = now;
            }
            return sum;
        }

        /// <summary>
        /// The joint's angles over the keys, each written as it is or the other way, so that the limb turns least over the whole
        /// move. A key is only rewritten where that takes a swing away.
        /// </summary>
        private static int[][] Respelled(IReadOnlyList<Pose> keys, IReadOnlyList<int> frames, Joint joint)
        {
            int n = keys.Count;
            var ways = new int[n][][];
            for (int i = 0; i < n; i++)
            {
                var a = Angles(keys[i], joint);
                // The hips turn the short way already, and a wrist's yaw also twists the forearm: other numbers would look different.
                bool two = joint != Joint.Hips && joint != Joint.HandR && joint != Joint.HandL;
                ways[i] = two ? new[] { a, OtherWay(a) } : new[] { a };
            }
            var cost = new double[n, 2];
            var via = new int[n, 2];
            const double rewrite = 1; // (as good either way: leave the key as it is)
            for (int i = 0; i < n; i++)
                for (int w = 0; w < ways[i].Length; w++)
                {
                    double best = i == 0 ? 0 : double.MaxValue;
                    for (int v = 0; i > 0 && v < ways[i - 1].Length; v++)
                    {
                        IsSwing(joint, ways[i - 1][v], ways[i][w], frames[i - 1], out int turns, out int needed);
                        double c = cost[i - 1, v] + (turns - needed);
                        if (c >= best) continue;
                        best = c;
                        via[i, w] = v;
                    }
                    cost[i, w] = best + (w == 0 ? 0 : rewrite);
                }
            var picked = new int[n][];
            int at = ways[n - 1].Length > 1 && cost[n - 1, 1] < cost[n - 1, 0] ? 1 : 0;
            for (int i = n - 1; i >= 0; i--)
            {
                picked[i] = ways[i][at];
                at = via[i, at];
            }
            return picked;
        }

        /// <summary>The same turn written the other way: (180 - p, y + 180, r + 180), each within -180 to 180.</summary>
        public static int[] OtherWay(int[] angles) => new[] { Wrap(180 - angles[0]), Wrap(angles[1] + 180), Wrap(angles[2] + 180) };

        private static int Wrap(int degrees)
        {
            degrees %= 360;
            return degrees > 180 ? degrees - 360 : degrees <= -180 ? degrees + 360 : degrees;
        }

        private static List<AngleChange> Causes(Joint joint, int[] a, int[] b)
        {
            var list = new List<AngleChange>();
            for (int i = 0; i < 3; i++)
            {
                int from = a[i];
                if (joint == Joint.Hips && i == 1)
                {
                    while (b[i] - from > 180) from += 360;
                    while (from - b[i] > 180) from -= 360;
                }
                list.Add(new AngleChange(i, from, b[i]));
            }
            list.Sort((x, y) => y.Degrees != x.Degrees ? y.Degrees - x.Degrees : x.Axis - y.Axis);
            int most = list[0].Degrees;
            list.RemoveAll(c => c.Degrees < MinCauseDegrees || c.Degrees * 2 < most);
            return list;
        }

        private static int[] Angles(Pose p, Joint j) => new[] { p.Pitch(j), p.Yaw(j), p.Roll(j) };

        private static bool Same(int[] a, int[] b) => a[0] == b[0] && a[1] == b[1] && a[2] == b[2];

        /// <summary>
        /// The joint's turn as a quaternion, as the figure is built: yaw, then pitch, then roll; a wrist (FighterModel.Wrist)
        /// turns about the forearm (yaw), then bends (pitch, about the other axis), then tilts.
        /// </summary>
        private static double[] Turn(Joint joint, double pitch, double yaw, double roll)
        {
            const double half = Math.PI / 360;
            var y = new[] { 0, Math.Sin(yaw * half), 0, Math.Cos(yaw * half) };
            var x = new[] { Math.Sin(pitch * half), 0, 0, Math.Cos(pitch * half) };
            var z = new[] { 0, 0, Math.Sin(roll * half), Math.Cos(roll * half) };
            if (!Pose.IsHand(joint)) return Times(Times(y, x), z);
            var bend = new[] { 0, 0, -x[0], x[3] };
            var tilt = new[] { -z[2], 0, 0, z[3] };
            return Times(Times(y, bend), tilt);
        }

        private static double[] Times(double[] a, double[] b) => new[]
        {
            a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
            a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
            a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
            a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
        };

        /// <summary>Degrees between two turns, the short way.</summary>
        private static double Between(double[] a, double[] b)
        {
            double dot = Math.Abs(a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]);
            return 2 * Math.Acos(Math.Min(1, dot)) * 180 / Math.PI;
        }
    }
}
