using System;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// One key pose of the mannequin: three angles in whole degrees for each <see cref="Joint"/>.
    /// <list type="bullet">
    /// <item>pitch: swing forward (arms, legs) or bend forward (hips, chest, head). For elbows and knees it is how far they bend.</item>
    /// <item>yaw: turn. For the hips, chest and head, plus turns the right shoulder forward (the body faces more to its left).</item>
    /// <item>roll: for arms and legs, swing out to the side, away from the body; for the hips, chest and head, tilt to the right.</item>
    /// </list>
    /// Left and right limbs use the same signs (a left arm with roll 30 swings out to the left), so poses mirror by swapping _l and _r.
    /// Each hand also has a shape (<see cref="Hand"/>): hand forms from hands.csv, mixed while the pose blends between keys.
    /// </summary>
    public sealed class Pose
    {
        private readonly int[] _angles;
        // The right hand's shape, then the left's.
        private readonly HandMix[] _hands;

        public Pose(string name) : this(name, new int[Joints.Count * 3], new[] { HandMix.Relaxed, HandMix.Relaxed }) { }

        private Pose(string name, int[] angles, HandMix[] hands)
        {
            Name = name;
            _angles = angles;
            _hands = hands;
        }

        private static int HandIndex(Joint hand) => hand == Joint.HandR ? 0 : hand == Joint.HandL ? 1
            : throw new ArgumentException($"{hand} is not a hand", nameof(hand));

        /// <summary>The shape of a hand (<see cref="Joint.HandR"/> or <see cref="Joint.HandL"/>): relaxed unless the pose gives a form.</summary>
        public HandMix Hand(Joint hand) => _hands[HandIndex(hand)];

        internal void SetHand(Joint hand, HandMix mix) => _hands[HandIndex(hand)] = mix;

        /// <summary>True for the hands, which only the 3D model shows.</summary>
        public static bool IsHand(Joint j) => j == Joint.HandR || j == Joint.HandL;

        public string Name { get; }

        public int Pitch(Joint j) => _angles[(int)j * 3];
        public int Yaw(Joint j) => _angles[(int)j * 3 + 1];
        public int Roll(Joint j) => _angles[(int)j * 3 + 2];

        internal void Set(Joint j, int pitch, int yaw, int roll)
        {
            _angles[(int)j * 3] = pitch;
            _angles[(int)j * 3 + 1] = yaw;
            _angles[(int)j * 3 + 2] = roll;
        }

        /// <summary>Most a pose angle can be, either way, in degrees.</summary>
        public const int MaxAngle = 180;

        /// <summary>Most a <see cref="Joint.Body"/> angle can be, either way: a full turn, so a roll or flip can go all the way round.</summary>
        public const int MaxBodyAngle = 360;

        /// <summary>
        /// Most an angle of <paramref name="j"/> can be, either way (<paramref name="yaw"/>: its yaw). The body's angles and the
        /// hips' yaw go to a full turn: laid out flat (body pitch), the hips' yaw corkscrews the figure round its own
        /// head-to-feet line, as many turns as the keys carry it (瞬身术).
        /// </summary>
        public static int MaxAngleOf(Joint j, bool yaw = false) => j == Joint.Body || (yaw && j == Joint.Hips) ? MaxBodyAngle : MaxAngle;

        // Where the hips' yaw sits in the angles: it turns the short way round, like the body's.
        private const int HipsYaw = (int)Joint.Hips * 3 + 1;

        /// <summary>
        /// True if the whole figure is turned over (<see cref="Joint.Body"/> not at a whole number of turns): a roll or a flip.
        /// Then the body rests on its lowest part, not on its feet.
        /// </summary>
        public bool IsTurnedOver =>
            Pitch(Joint.Body) % 360 != 0 || Yaw(Joint.Body) % 360 != 0 || Roll(Joint.Body) % 360 != 0;

        /// <summary>
        /// The pose <paramref name="permille"/>/1000 of the way from <paramref name="from"/> to <paramref name="to"/>
        /// (0 = from, 1000 = to), each angle rounded to a whole degree. Pure integer maths, the same on every machine.
        /// The whole-body angles (<see cref="Joint.Body"/>) and the hips' yaw turn the shorter way round, whole turns counting as
        /// nothing: from 360 (a roll just finished) to 0 doesn't spin back, and from 330 to 0 goes on forward 30. So a roll or a
        /// spin needs a key pose at least every 180 degrees (0, 120, 240, 360).
        /// </summary>
        public static Pose Blend(Pose from, Pose to, int permille)
        {
            if (permille <= 0) return from;
            if (permille >= 1000) return to;
            var angles = new int[Joints.Count * 3];
            var hands = new[]
            {
                HandMix.Blend(from._hands[0], to._hands[0], permille),
                HandMix.Blend(from._hands[1], to._hands[1], permille),
            };
            int body = (int)Joint.Body * 3;
            for (int i = 0; i < angles.Length; i++)
            {
                int a = from._angles[i], b = to._angles[i];
                if (i >= body || i == HipsYaw)
                {
                    while (b - a > 180) a += 360;
                    while (a - b > 180) a -= 360;
                }
                int d = (b - a) * permille;
                angles[i] = a + (d >= 0 ? (d + 500) / 1000 : -((-d + 500) / 1000));
            }
            return new Pose(to.Name, angles, hands);
        }

        /// <summary>
        /// Ease in and out (smoothstep) on a 0-1000 scale: slow off the mark, fast in the middle, settling at the end.
        /// </summary>
        public static int Ease(int permille)
        {
            if (permille <= 0) return 0;
            if (permille >= 1000) return 1000;
            long x = permille;
            return (int)(x * x * (3000 - 2 * x) / 1_000_000);
        }

        /// <summary>
        /// This pose mirrored, left for right: the arms, legs and hands swap sides (they use the same signs on both sides) and the
        /// turns and tilts of the hips, chest, head and whole body go the other way.
        /// </summary>
        public Pose Mirrored()
        {
            var m = new Pose(Name, new int[Joints.Count * 3], new[] { _hands[1], _hands[0] });
            for (int i = 0; i < Joints.Count; i++)
            {
                var j = (Joint)i;
                var from = MirrorOf(j);
                bool middle = j == Joint.Hips || j == Joint.Chest || j == Joint.Head || j == Joint.Body;
                m.Set(j, Pitch(from), middle ? -Yaw(from) : Yaw(from), middle ? -Roll(from) : Roll(from));
            }
            return m;
        }

        private static Joint MirrorOf(Joint j)
        {
            switch (j)
            {
                case Joint.ArmR: return Joint.ArmL;
                case Joint.ArmL: return Joint.ArmR;
                case Joint.ElbowR: return Joint.ElbowL;
                case Joint.ElbowL: return Joint.ElbowR;
                case Joint.LegR: return Joint.LegL;
                case Joint.LegL: return Joint.LegR;
                case Joint.KneeR: return Joint.KneeL;
                case Joint.KneeL: return Joint.KneeR;
                case Joint.HandR: return Joint.HandL;
                case Joint.HandL: return Joint.HandR;
                default: return j;
            }
        }

        /// <summary>Most a knee's roll can lift its foot, in cm (<see cref="StepLift"/>).</summary>
        public const int MaxStepLift = 80; // Chan's run (Dec 2026): the Fast Run clip lifts a foot up to about 70 cm

        /// <summary>
        /// How far (cm) the foot below <paramref name="knee"/> stays off the floor while the other foot stands: a walking or stepping
        /// foot. It is the knee's roll (a knee only bends, so its roll is free for this); 0, the usual, is on the floor.
        /// </summary>
        public int StepLift(Joint knee) => Math.Max(0, Math.Min(MaxStepLift, Roll(knee)));

        /// <summary>The joints of the legs: what a walk or quick step key poses.</summary>
        public static readonly Joint[] LegJoints = { Joint.LegR, Joint.KneeR, Joint.LegL, Joint.KneeL };

        /// <summary>This pose with the legs (<see cref="LegJoints"/>) of <paramref name="legs"/> and its name, the rest as they are.</summary>
        public Pose WithLegsOf(Pose legs)
        {
            var p = new Pose(legs.Name, (int[])_angles.Clone(), (HandMix[])_hands.Clone());
            foreach (var j in LegJoints) p.Set(j, legs.Pitch(j), legs.Yaw(j), legs.Roll(j));
            return p;
        }

        /// <summary>This pose under another name.</summary>
        public Pose Named(string name) => new Pose(name, (int[])_angles.Clone(), (HandMix[])_hands.Clone());

        /// <summary>This pose with the whole body (<see cref="Joint.Body"/>) set to these angles, the rest as they are.</summary>
        public Pose WithBody(int pitch, int yaw, int roll) => With(Joint.Body, pitch, yaw, roll);

        /// <summary>This pose with joint <paramref name="j"/> set to these angles, the rest as they are.</summary>
        public Pose With(Joint j, int pitch, int yaw, int roll)
        {
            var p = new Pose(Name, (int[])_angles.Clone(), (HandMix[])_hands.Clone());
            p.Set(j, pitch, yaw, roll);
            return p;
        }

        /// <summary>This pose with hand <paramref name="hand"/> in <paramref name="mix"/> and its wrist at these angles, the rest as they are.</summary>
        public Pose WithHand(Joint hand, HandMix mix, int pitch, int yaw, int roll)
        {
            var p = With(hand, pitch, yaw, roll);
            p.SetHand(hand, mix);
            return p;
        }

        /// <summary>
        /// True if the body's angles match <paramref name="other"/>'s, the hands aside: a key that repeats the one before it
        /// holds the body still even if the hands change shape meanwhile.
        /// </summary>
        public bool SameAngles(Pose other)
        {
            for (int i = 0; i < _angles.Length; i++)
                if (!IsHand((Joint)(i / 3)) && _angles[i] != other._angles[i]) return false;
            return true;
        }

        /// <summary>True if the hands' shapes and wrists match <paramref name="other"/>'s.</summary>
        public bool SameHands(Pose other)
        {
            if (!_hands[0].SameAs(other._hands[0]) || !_hands[1].SameAs(other._hands[1])) return false;
            foreach (var h in new[] { Joint.HandR, Joint.HandL })
                if (Pitch(h) != other.Pitch(h) || Yaw(h) != other.Yaw(h) || Roll(h) != other.Roll(h)) return false;
            return true;
        }

        public override string ToString() => Name;

        internal static bool InRange(Joint j, int angle, bool yaw = false) => Math.Abs(angle) <= MaxAngleOf(j, yaw);
    }
}
