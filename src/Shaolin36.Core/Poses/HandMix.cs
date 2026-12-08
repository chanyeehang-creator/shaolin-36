using System;
using System.Collections.Generic;

namespace Shaolin36.Core.Poses
{
    /// <summary>One hand form's share of a hand's shape, in permille.</summary>
    public readonly struct HandShare
    {
        public HandShare(string form, int permille)
        {
            Form = form;
            Permille = permille;
        }

        /// <summary>The hand form's name in hands.csv.</summary>
        public string Form { get; }

        public int Permille { get; }

        public override string ToString() => $"{Form} {Permille}";
    }

    /// <summary>
    /// A hand's shape: hand forms (hands.csv) mixed by weight, adding up to 1000. A key pose names one form; between two keys
    /// the hand is part one, part the other, so a fist opens into a palm as smoothly as the arm moves. Pure integer maths, the
    /// same on every machine.
    /// </summary>
    public sealed class HandMix
    {
        /// <summary>The form a hand takes when a pose doesn't give it one.</summary>
        public const string RelaxedForm = "relaxed";

        /// <summary>A hand at ease (<see cref="RelaxedForm"/>).</summary>
        public static readonly HandMix Relaxed = new HandMix(new[] { new HandShare(RelaxedForm, 1000) });

        private readonly HandShare[] _shares;

        private HandMix(HandShare[] shares) => _shares = shares;

        /// <summary>The forms in the mix, none of them at 0.</summary>
        public IReadOnlyList<HandShare> Shares => _shares;

        /// <summary>A hand wholly in <paramref name="form"/>.</summary>
        public static HandMix Of(string form) =>
            string.Equals(form, RelaxedForm, StringComparison.OrdinalIgnoreCase) ? Relaxed : new HandMix(new[] { new HandShare(form, 1000) });

        /// <summary>The form with the biggest share (the first of equals).</summary>
        public string Main
        {
            get
            {
                var best = _shares[0];
                foreach (var s in _shares)
                    if (s.Permille > best.Permille) best = s;
                return best.Form;
            }
        }

        /// <summary>How much of <paramref name="form"/> is in the mix, in permille.</summary>
        public int ShareOf(string form)
        {
            foreach (var s in _shares)
                if (string.Equals(s.Form, form, StringComparison.OrdinalIgnoreCase)) return s.Permille;
            return 0;
        }

        /// <summary>
        /// The hand <paramref name="permille"/>/1000 of the way from <paramref name="from"/> to <paramref name="to"/>: each form's
        /// share moves straight between the two, rounded, and the biggest share takes any rounding left over so they add up to 1000.
        /// </summary>
        public static HandMix Blend(HandMix from, HandMix to, int permille)
        {
            if (permille <= 0 || ReferenceEquals(from, to)) return from;
            if (permille >= 1000) return to;
            if (from.SameAs(to)) return to;
            var forms = new List<string>();
            var sums = new List<long>();
            void Add(HandMix mix, int weight)
            {
                foreach (var s in mix._shares)
                {
                    int i = forms.FindIndex(f => string.Equals(f, s.Form, StringComparison.OrdinalIgnoreCase));
                    if (i < 0)
                    {
                        forms.Add(s.Form);
                        sums.Add(0);
                        i = forms.Count - 1;
                    }
                    sums[i] += (long)s.Permille * weight;
                }
            }
            Add(from, 1000 - permille);
            Add(to, permille);
            var shares = new List<HandShare>();
            int total = 0;
            for (int i = 0; i < forms.Count; i++)
            {
                int p = (int)((sums[i] + 500) / 1000);
                if (p <= 0) continue;
                shares.Add(new HandShare(forms[i], p));
                total += p;
            }
            if (total != 1000 && shares.Count > 0)
            {
                int big = 0;
                for (int i = 1; i < shares.Count; i++)
                    if (shares[i].Permille > shares[big].Permille) big = i;
                shares[big] = new HandShare(shares[big].Form, shares[big].Permille + 1000 - total);
            }
            return new HandMix(shares.ToArray());
        }

        /// <summary>True if both mixes hold the same forms in the same shares.</summary>
        public bool SameAs(HandMix other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (_shares.Length != other._shares.Length) return false;
            foreach (var s in _shares)
                if (other.ShareOf(s.Form) != s.Permille) return false;
            return true;
        }

        public override string ToString() => string.Join(" + ", Array.ConvertAll(_shares, s => s.ToString()));
    }
}
