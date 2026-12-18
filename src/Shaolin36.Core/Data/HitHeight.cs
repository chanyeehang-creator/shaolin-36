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
}
