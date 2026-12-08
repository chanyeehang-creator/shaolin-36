using System;
using System.Collections.Generic;
using System.Numerics;

namespace Shaolin36.Core.Looks
{
    /// <summary>
    /// The face studio's controls at their current values, and what they do to the head: each control moves the points of
    /// its area by its value (millimetres) along its way, fully within <see cref="Full"/> of the area's radii and easing to
    /// nothing at its edge (a smooth step, so the skin stays smooth). A mirrored control's area works on both sides, its move's
    /// x mirrored; every point takes both sides' share, so the face stays symmetric and nothing tears at the midline. Normals
    /// turn with the skin (the inverse transpose of how the move stretches it), so the light's step and the outline follow
    /// the new shape. Look only: positions and normals in the model's own space, metres.
    /// </summary>
    public sealed class FaceShape
    {
        /// <summary>Within this share of an area's radii the control moves its full value.</summary>
        public const float Full = 0.35f;

        /// <summary>
        /// The move fades in over this height (metres) above the head piece's bottom ring, where it meets the body's neck,
        /// so the join never opens.
        /// </summary>
        public const float SeamHold = 0.004f;

        // How far apart (metres) the samples are that measure how the move stretches the skin, for the normals.
        private const float Probe = 0.002f;

        private static readonly int[] Sides = { 1, -1 };

        private readonly FaceControl[] _controls;
        private readonly int[] _values;

        public FaceShape(IEnumerable<FaceControl> controls)
        {
            _controls = new List<FaceControl>(controls).ToArray();
            _values = new int[_controls.Length];
            for (int i = 0; i < _controls.Length; i++) _values[i] = _controls[i].Value;
        }

        public IReadOnlyList<FaceControl> Controls => _controls;

        /// <summary>Control <paramref name="index"/>'s value now (millimetres).</summary>
        public int Value(int index) => _values[index];

        /// <summary>Sets control <paramref name="index"/>'s value, kept within its min and max; returns what it was set to.</summary>
        public int Set(int index, int value)
        {
            var c = _controls[index];
            _values[index] = Math.Max(c.Min, Math.Min(c.Max, value));
            return _values[index];
        }

        /// <summary>The control's index, or -1.</summary>
        public int IndexOf(string name)
        {
            for (int i = 0; i < _controls.Length; i++)
                if (string.Equals(_controls[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>True when every control is at 0: the head as the model was made.</summary>
        public bool IsFlat
        {
            get
            {
                foreach (var v in _values)
                    if (v != 0) return false;
                return true;
            }
        }

        /// <summary>The controls with their values now, as a sheet (for saving).</summary>
        public FaceSheet ToSheet()
        {
            var list = new List<FaceControl>();
            for (int i = 0; i < _controls.Length; i++) list.Add(_controls[i].WithValue(_values[i]));
            return new FaceSheet(list);
        }

        /// <summary>
        /// How much of control <paramref name="c"/>'s move point <paramref name="p"/> takes from the area on side
        /// <paramref name="side"/> (+1 his left, -1 his right; a control on the midline has one area, side +1): 1 within
        /// <see cref="Full"/> of the radii, 0 at their edge and past it.
        /// </summary>
        public static float Weight(FaceControl c, Vector3 p, int side = 1)
        {
            var centre = c.Mirrored ? new Vector3(side * Math.Abs(c.Centre.X), c.Centre.Y, c.Centre.Z) : c.Centre;
            var q = (p - centre) / c.Reach;
            float d = q.Length();
            float t = (1 - d) / (1 - Full);
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return t * t * (3 - 2 * t);
        }

        /// <summary>Where the controls move point <paramref name="p"/> by (metres), before the seam's fade.</summary>
        public Vector3 Offset(Vector3 p)
        {
            var sum = Vector3.Zero;
            for (int i = 0; i < _controls.Length; i++)
            {
                if (_values[i] == 0) continue;
                var c = _controls[i];
                float mm = _values[i] / 1000f;
                if (!c.Mirrored)
                {
                    sum += c.Move * (mm * Weight(c, p));
                    continue;
                }
                foreach (int side in Sides)
                {
                    float w = Weight(c, p, side);
                    if (w > 0) sum += new Vector3(side * c.Move.X, c.Move.Y, c.Move.Z) * (mm * w);
                }
            }
            return sum;
        }

        /// <summary>The share of the move a point at height <paramref name="y"/> takes: none at the seam ring, all 4 mm above it.</summary>
        public static float SeamFade(float y, float seamY)
        {
            float t = (y - seamY) / SeamHold;
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return t * t * (3 - 2 * t);
        }

        /// <summary>Point <paramref name="p"/> moved (the seam ring at height <paramref name="seamY"/> stays put).</summary>
        public Vector3 Move(Vector3 p, float seamY) => p + Offset(p) * SeamFade(p.Y, seamY);

        /// <summary>
        /// Normal <paramref name="n"/> at <paramref name="p"/> after the move: turned by the inverse transpose of how the move
        /// stretches the skin there (measured from the offsets a little either side), length 1.
        /// </summary>
        public Vector3 Normal(Vector3 p, Vector3 n)
        {
            Vector3 Column(Vector3 axis) => axis + (Offset(p + axis * Probe) - Offset(p - axis * Probe)) / (2 * Probe);
            var a = Column(Vector3.UnitX);
            var b = Column(Vector3.UnitY);
            var c = Column(Vector3.UnitZ);
            // The inverse transpose, up to its scale (the normal is made length 1 after): the cofactor matrix.
            var turned = Vector3.Cross(b, c) * n.X + Vector3.Cross(c, a) * n.Y + Vector3.Cross(a, b) * n.Z;
            float len = turned.Length();
            return len > 1e-9f ? turned / len : n;
        }

        /// <summary>
        /// Moves the head's points: for each point marked in <paramref name="head"/>, its moved place and normal go into
        /// <paramref name="outPositions"/> and <paramref name="outNormals"/>; every other point is copied as it is. The ring
        /// at <paramref name="seamY"/> (the head piece's lowest height) stays put.
        /// </summary>
        public void Apply(Vector3[] positions, Vector3[] normals, bool[] head, float seamY, Vector3[] outPositions, Vector3[] outNormals)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                outPositions[i] = p;
                if (i < normals.Length && i < outNormals.Length) outNormals[i] = normals[i];
                if (!head[i]) continue;
                float fade = SeamFade(p.Y, seamY);
                if (fade <= 0) continue;
                var offset = Offset(p);
                if (offset.LengthSquared() == 0) continue;
                outPositions[i] = p + offset * fade;
                if (i < normals.Length && i < outNormals.Length) outNormals[i] = Normal(p, normals[i]);
            }
        }
    }
}
