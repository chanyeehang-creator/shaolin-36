namespace Shaolin36.Core.Data
{
    /// <summary>
    /// Where a hit lands (Chan's 三路): 上路 the head, 中路 the body, 下路 the legs. A standing fighter reacts to each its own way
    /// (head back, body back, losing balance), and a 下路 hit also strikes a fighter lying on the floor.
    /// </summary>
    public enum HitHeight
    {
        /// <summary>中路: the body. Also what a move with no height on the sheet counts as.</summary>
        Mid,

        /// <summary>上路: the head.</summary>
        High,

        /// <summary>下路: the legs; it also hits a fighter lying down.</summary>
        Low,
    }

    /// <summary>
    /// Chan's height triangle (2026-12-25): 下路 goes under 上路, 中路 stops 下路, 上路 powers through 中路. Physical strikes only: no
    /// grabs, no pure energy, nothing without a height on the sheet.
    /// </summary>
    public static class HeightTriangle
    {
        public static bool Beats(HitHeight mine, HitHeight theirs) =>
            mine == HitHeight.Low && theirs == HitHeight.High
            || mine == HitHeight.Mid && theirs == HitHeight.Low
            || mine == HitHeight.High && theirs == HitHeight.Mid;

        public static bool Counts(Technique? t) => t != null && t.HasHeight && t.ReachCm > 0 && !t.IsGrab && !t.IsEnergy;

        /// <summary>True if both moves count and <paramref name="mine"/>'s height beats <paramref name="theirs"/>'.</summary>
        public static bool Beats(Technique? mine, Technique? theirs) =>
            Counts(mine) && Counts(theirs) && Beats(mine!.Height, theirs!.Height);
    }
}
