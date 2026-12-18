using System;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Fighters
{
    /// <summary>
    /// Chan's stun gauge (Dec 2026): the numbers an enemy plays by instead of stamina. An enemy never tires (its moves cost no
    /// stamina); hits wear its stun gauge down, and at 0 it is dizzy for <see cref="DizzyFrames"/>, then the gauge is full again.
    /// The gauge comes back <see cref="RegenPerSecond"/> a second, only while the enemy stands idle or walks.
    /// </summary>
    public sealed class StunRules
    {
        public StunRules(int max, int regenPerSecond, int dizzyFrames, int dizzyDamagePct)
        {
            if (max < 1) throw new ArgumentOutOfRangeException(nameof(max), max, "a stun gauge holds at least 1");
            if (regenPerSecond < 0) throw new ArgumentOutOfRangeException(nameof(regenPerSecond), regenPerSecond, "regen cannot be negative");
            if (dizzyFrames < 1) throw new ArgumentOutOfRangeException(nameof(dizzyFrames), dizzyFrames, "the dizzy lasts at least 1 frame");
            if (dizzyDamagePct < 100) throw new ArgumentOutOfRangeException(nameof(dizzyDamagePct), dizzyDamagePct, "must be 100 or more");
            Max = max;
            RegenPerSecond = regenPerSecond;
            DizzyFrames = dizzyFrames;
            DizzyDamagePct = dizzyDamagePct;
        }

        /// <summary>
        /// The rules sheet's stun_regen and stun_dizzy_frames, with exhausted_damage_pct for the damage a dizzy enemy takes (Chan: the
        /// same bonus as an exhausted fighter's), and a gauge of <paramref name="max"/> (null: stun_max).
        /// </summary>
        public static StunRules FromRules(Rules rules, int? max = null)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            return new StunRules(max ?? rules.StunMax, rules.StunRegen, rules.StunDizzyFrames, rules.ExhaustedDamagePct);
        }

        /// <summary>The full gauge: what the enemy starts each fight with, and gets back when a dizzy ends.</summary>
        public int Max { get; }

        /// <summary>Points per second back while standing idle or walking.</summary>
        public int RegenPerSecond { get; }

        /// <summary>How long the dizzy lasts once the gauge reaches 0.</summary>
        public int DizzyFrames { get; }

        /// <summary>Damage a dizzy enemy takes, as a percentage of normal.</summary>
        public int DizzyDamagePct { get; }
    }
}
