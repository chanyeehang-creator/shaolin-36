namespace Shaolin36.Core.Combat
{
    /// <summary>
    /// The debuffs a landed hit put on the defender through the striker's skill levels (upgrades.csv), in frames from the hit
    /// (0 = not this one). The 点穴 seal and movement lock are on the <see cref="HitEvent"/> itself.
    /// </summary>
    public sealed class Afflictions
    {
        public Afflictions(int attackDownFrames, int defenseDownFrames, int noGrabFrames, int neigongSealFrames, int petrifyFrames, int blindFrames = 0)
        {
            AttackDownFrames = attackDownFrames;
            DefenseDownFrames = defenseDownFrames;
            NoGrabFrames = noGrabFrames;
            NeigongSealFrames = neigongSealFrames;
            PetrifyFrames = petrifyFrames;
            BlindFrames = blindFrames;
        }

        /// <summary>Attack down: their hits deal rules attack_down_pct (狮吼功 Lv1 A, 龙爪手 Lv3 A).</summary>
        public int AttackDownFrames { get; }

        /// <summary>Defense down: they take rules defense_down_pct (狮吼功 Lv1 B).</summary>
        public int DefenseDownFrames { get; }

        /// <summary>No 擒拿 grabs (小擒拿手 Lv3 A).</summary>
        public int NoGrabFrames { get; }

        /// <summary>No 内功 (打穴冲指 Lv3 B).</summary>
        public int NeigongSealFrames { get; }

        /// <summary>Petrified: no walking, quick step or 轻功 (无相劫指 Lv3 B, instead of its movement lock).</summary>
        public int PetrifyFrames { get; }

        /// <summary>Blinded: no lock-on (鹤形拳 Lv4 A).</summary>
        public int BlindFrames { get; }
    }
}
