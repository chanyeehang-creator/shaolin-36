using System;
using System.Collections.Generic;
using System.Linq;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Runs
{
    /// <summary>
    /// An ordinary enemy's own attacks (Chan, 2026-12-25): strings rolled from its kind's hits (run.csv brain_hits), generic enemy-only
    /// ones and a few single hits taken from the player's moves. Every hit keeps one fixed rhythm; only which hit follows which is
    /// rolled, once per fight. A hit comes in one string at most, a string has one heavy hit at most if it can, and its heaviest,
    /// slowest hit comes last (light, light, heavy). Anything borrowed from the player gets at least enemy_tell frames of wind-up, less
    /// damage and less reach, and loses its charge.
    /// </summary>
    public static class EnemyStrings
    {
        /// <summary>The strings, each a list of hit ids in order.</summary>
        public static List<List<string>> Roll(IReadOnlyList<Technique> hits, int strings, int shortest, int longest, int highs, Dice dice)
        {
            var shuffled = hits.ToList();
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = dice.Below(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }
            // Few 上路 hits (Chan, 2026-12-25): they power through your 中路 ones.
            int high = 0;
            shuffled.RemoveAll(t => t.Height == HitHeight.High && ++high > highs);
            strings = Math.Max(1, Math.Min(strings, shuffled.Count / Math.Max(1, shortest)));
            // The heavy hits are dealt first, one to a string.
            var deck = new Queue<Technique>(shuffled.OrderByDescending(t => t.Weight == Weight.Heavy));
            var dealt = new List<List<Technique>>();
            var lengths = new List<int>();
            for (int i = 0; i < strings; i++)
            {
                dealt.Add(new List<Technique>());
                lengths.Add(shortest + dice.Below(longest - shortest + 1));
            }
            for (int round = 0; round < longest; round++)
                for (int i = 0; i < strings && deck.Count > 0; i++)
                    if (dealt[i].Count < lengths[i]) dealt[i].Add(deck.Dequeue());
            return dealt.Select(s => s.OrderBy(t => t.Weight).ThenBy(t => t.StartupFrames).Select(t => t.Id).ToList()).ToList();
        }

        /// <summary>
        /// The enemy's own book: its strings linked, what it borrows from the player slowed and weakened, and all its damage at
        /// <paramref name="damagePct"/>. Your strike in the last <paramref name="clashWindow"/> frames of its wind-up clashes, in the first
        /// <paramref name="perfectClash"/> of those perfectly.
        /// </summary>
        public static TechniqueBook Book(TechniqueBook book, IEnumerable<IReadOnlyList<string>> strings, int tell, int borrowedDamagePct,
            int borrowedReachPct, int damagePct, int clashWindow, int perfectClash)
        {
            var next = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var s in strings)
                for (int i = 0; i < s.Count; i++) next[s[i]] = i + 1 < s.Count ? s[i + 1] : "";
            return new TechniqueBook(book.All.Select(t =>
            {
                var effects = new List<UpgradeEffect>();
                bool strikes = t.ReachCm > 0;
                if (strikes && !t.EnemyOnly)
                {
                    if (t.StartupFrames < tell) effects.Add(new UpgradeEffect("startup_pct", (tell * 100 + t.StartupFrames - 1) / t.StartupFrames));
                    effects.Add(new UpgradeEffect("damage_pct", borrowedDamagePct));
                    // A grab needs its reach to catch at all.
                    if (!t.IsGrab) effects.Add(new UpgradeEffect("reach_pct", borrowedReachPct));
                }
                if (strikes && damagePct != 100) effects.Add(new UpgradeEffect("damage_pct", damagePct));
                if (next.TryGetValue(t.Id, out var follows))
                {
                    foreach (var link in new[] { "charge", "forward", "sideways", "back" }) effects.Add(UpgradeEffect.Linking(link, ""));
                    if (t.HasCharge) effects.Add(new UpgradeEffect("charge_at", 0));
                    effects.Add(UpgradeEffect.Linking("next", follows));
                }
                // Slow attacks give slow windows (Chan, 2026-12-25: even slow ones were hard to clash perfectly).
                if (strikes && t.Clashable && !t.IsGrab && !t.IsEnergy) return TechniqueUpgrades.Apply(t, effects, clashWindow, perfectClash);
                return effects.Count == 0 ? t : TechniqueUpgrades.Apply(t, effects);
            }));
        }
    }
}
