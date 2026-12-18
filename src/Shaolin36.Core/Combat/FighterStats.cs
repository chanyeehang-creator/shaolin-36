using System;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Combat
{
    /// <summary>
    /// What a fighter brings into a duel: max HP and the HP it has left, max stamina (or, an enemy, a stun gauge instead), max Qi
    /// and the Qi it has.
    /// </summary>
    public sealed class FighterStats
    {
        public FighterStats(int maxHp, int hp, int maxStamina, int maxQi, int qi) : this(maxHp, hp, maxStamina, maxQi, qi, 0)
        {
        }

        private FighterStats(int maxHp, int hp, int maxStamina, int maxQi, int qi, int maxStun)
        {
            if (maxHp < 1) throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "a fighter has at least 1 HP");
            if (hp < 1 || hp > maxHp) throw new ArgumentOutOfRangeException(nameof(hp), hp, $"HP must be between 1 and max HP ({maxHp})");
            if (maxStun < 0) throw new ArgumentOutOfRangeException(nameof(maxStun), maxStun, "a stun gauge can't be negative");
            if (maxStun == 0 && maxStamina < 1) throw new ArgumentOutOfRangeException(nameof(maxStamina), maxStamina, "max stamina is at least 1");
            if (maxQi < 0) throw new ArgumentOutOfRangeException(nameof(maxQi), maxQi, "max Qi cannot be negative");
            if (qi < 0 || qi > maxQi) throw new ArgumentOutOfRangeException(nameof(qi), qi, $"Qi must be between 0 and max Qi ({maxQi})");
            MaxHp = maxHp;
            Hp = hp;
            MaxStamina = maxStamina;
            MaxQi = maxQi;
            Qi = qi;
            MaxStun = maxStun;
        }

        /// <summary>
        /// An enemy's (Chan, Dec 2026): a stun gauge of <paramref name="maxStun"/> instead of stamina. Its moves cost nothing and it
        /// never tires; hits wear the gauge down, and at 0 it is dizzy.
        /// </summary>
        public static FighterStats Enemy(int maxHp, int hp, int maxStun, int maxQi, int qi)
        {
            if (maxStun < 1) throw new ArgumentOutOfRangeException(nameof(maxStun), maxStun, "a stun gauge holds at least 1");
            return new FighterStats(maxHp, hp, 0, maxQi, qi, maxStun);
        }

        /// <summary>The rules sheet's hp_max, stamina_max and qi_max, at full HP, with <paramref name="qi"/> (null: qi_start).</summary>
        public static FighterStats FromRules(Rules rules, int? qi = null)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            return new FighterStats(rules.HpMax, rules.HpMax, rules.StaminaMax, rules.QiMax, qi ?? rules.QiStart);
        }

        public int MaxHp { get; }
        public int Hp { get; }
        public int MaxStamina { get; }
        public int MaxQi { get; }
        public int Qi { get; }

        /// <summary>The enemy's stun gauge (<see cref="Enemy"/>); 0 for a fighter that uses stamina.</summary>
        public int MaxStun { get; }

        /// <summary>True for an enemy with a stun gauge instead of stamina.</summary>
        public bool HasStunGauge => MaxStun > 0;
    }
}
