using System;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Fighters
{
    /// <summary>
    /// Knocked down and getting up (from the rules sheet). A knocked-down fighter lies on the floor for at least
    /// <see cref="MinFrames"/>, then any slot button rises (<see cref="RiseFrames"/>) and a direction held rolls away
    /// (<see cref="RollDistanceCm"/> over <see cref="RollFrames"/>). Both are invincible. After <see cref="MaxFrames"/>
    /// they rise by themselves. While exhausted they can't do either until stamina is back to exhausted_until.
    /// </summary>
    public sealed class DownRules
    {
        public DownRules(int minFrames, int maxFrames, int riseFrames, int rollFrames, int rollDistanceCm, int fallFrames = 0,
            int riseNaturalFrames = 0, int landFrames = 0, int rollSlideFrames = 0, int collapseFrames = 0)
        {
            if (collapseFrames < 0) throw new ArgumentOutOfRangeException(nameof(collapseFrames), collapseFrames, "cannot be negative (0 = falls as any knockout)");
            if (rollSlideFrames < 0) throw new ArgumentOutOfRangeException(nameof(rollSlideFrames), rollSlideFrames, "cannot be negative (0 = the whole roll)");
            if (riseNaturalFrames < 0) throw new ArgumentOutOfRangeException(nameof(riseNaturalFrames), riseNaturalFrames, "cannot be negative (0 = as the quick rise)");
            if (landFrames < 0) throw new ArgumentOutOfRangeException(nameof(landFrames), landFrames, "cannot be negative");
            if (fallFrames < 0 || fallFrames > minFrames) throw new ArgumentOutOfRangeException(nameof(fallFrames), fallFrames, "from 0 to the minimum frames down");
            if (minFrames < 0) throw new ArgumentOutOfRangeException(nameof(minFrames), minFrames, "cannot be negative");
            if (maxFrames < minFrames) throw new ArgumentOutOfRangeException(nameof(maxFrames), maxFrames, "cannot be less than the minimum");
            if (riseFrames < 1) throw new ArgumentOutOfRangeException(nameof(riseFrames), riseFrames, "a rise takes at least 1 frame");
            if (rollFrames < 1) throw new ArgumentOutOfRangeException(nameof(rollFrames), rollFrames, "a roll takes at least 1 frame");
            if (rollDistanceCm < 0) throw new ArgumentOutOfRangeException(nameof(rollDistanceCm), rollDistanceCm, "cannot be negative");
            MinFrames = minFrames;
            MaxFrames = maxFrames;
            RiseFrames = riseFrames;
            RollFrames = rollFrames;
            RollDistanceCm = rollDistanceCm;
            RollSlideFrames = rollSlideFrames > 0 ? Math.Min(rollSlideFrames, rollFrames) : rollFrames;
            FallFrames = fallFrames;
            RiseNaturalFrames = riseNaturalFrames > 0 ? riseNaturalFrames : riseFrames;
            LandFrames = landFrames;
            CollapseFrames = collapseFrames;
        }

        /// <summary>The rules sheet's down_min, down_max, rise_frames, roll_frames, roll_distance and down_fall_frames.</summary>
        public static DownRules FromRules(Rules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            return new DownRules(rules.DownMin, rules.DownMax, rules.RiseFrames, rules.RollFrames, rules.RollDistance, rules.DownFallFrames,
                rules.RiseNaturalFrames, rules.DownLandFrames, rules.RollSlideFrames, rules.KoCollapseFrames);
        }

        /// <summary>Frames on the floor before getting up is possible.</summary>
        public int MinFrames { get; }

        /// <summary>Frames on the floor after which the fighter rises by themselves (if not exhausted).</summary>
        public int MaxFrames { get; }

        /// <summary>The quick rise, on a button (Chan: a kip-up 鲤鱼打挺).</summary>
        public int RiseFrames { get; }

        /// <summary>The natural rise, no button pressed, after <see cref="MaxFrames"/> (Chan: onto a hand and a knee, then up).</summary>
        public int RiseNaturalFrames { get; }

        /// <summary>Look only: the frames after the fall in which the body lands (the thud and a small bounce), still lying there.</summary>
        public int LandFrames { get; }

        /// <summary>Look only: knocked out by a blow it blocked, the frames it takes to give way and drop face down (0 = it falls as any knockout).</summary>
        public int CollapseFrames { get; }

        public int RollFrames { get; }
        public int RollDistanceCm { get; }

        /// <summary>
        /// Of the roll's frames, the first this many carry it <see cref="RollDistanceCm"/>, eased in and out (Chan: no skating on
        /// its feet as it rises); the rest it rises where it is.
        /// </summary>
        public int RollSlideFrames { get; }

        /// <summary>Centimetres a roll has gone by the end of its <paramref name="frames"/>th frame: eased in and out over <see cref="RollSlideFrames"/>.</summary>
        public int RollCmAfter(int frames)
        {
            if (frames <= 0) return 0;
            if (frames >= RollSlideFrames) return RollDistanceCm;
            long k = frames, n = RollSlideFrames;
            long num = RollDistanceCm * (3 * k * k * n - 2 * k * k * k), den = n * n * n;
            return (int)((num + den / 2) / den);
        }

        /// <summary>The first frames down, in which the body falls back through the air (0 = it lies down at once).</summary>
        public int FallFrames { get; }

        /// <summary>True while a knocked-down fighter is still falling (the first <see cref="FallFrames"/> frames down).</summary>
        public bool IsFalling(Fighter f) => f.State == FighterState.KnockedDown && f.DownFrame < FallFrames;
    }
}
