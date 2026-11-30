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
        public DownRules(int minFrames, int maxFrames, int riseFrames, int rollFrames, int rollDistanceCm, int fallFrames = 0)
        {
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
            FallFrames = fallFrames;
        }

        /// <summary>The rules sheet's down_min, down_max, rise_frames, roll_frames, roll_distance and down_fall_frames.</summary>
        public static DownRules FromRules(Rules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            return new DownRules(rules.DownMin, rules.DownMax, rules.RiseFrames, rules.RollFrames, rules.RollDistance, rules.DownFallFrames);
        }

        /// <summary>Frames on the floor before getting up is possible.</summary>
        public int MinFrames { get; }

        /// <summary>Frames on the floor after which the fighter rises by themselves (if not exhausted).</summary>
        public int MaxFrames { get; }

        public int RiseFrames { get; }
        public int RollFrames { get; }
        public int RollDistanceCm { get; }

        /// <summary>The first frames down, in which the body falls back through the air (0 = it lies down at once).</summary>
        public int FallFrames { get; }

        /// <summary>True while a knocked-down fighter is still falling (the first <see cref="FallFrames"/> frames down).</summary>
        public bool IsFalling(Fighter f) => f.State == FighterState.KnockedDown && f.DownFrame < FallFrames;
    }
}
