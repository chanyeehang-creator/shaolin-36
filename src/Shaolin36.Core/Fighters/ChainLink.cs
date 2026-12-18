namespace Shaolin36.Core.Fighters
{
    /// <summary>
    /// One link of a fighter's combo chain (Chan): the chain number of a hit it started, and whether 无招如意 paid Qi to chain
    /// it where the numbers wouldn't. The HUD shows the chain as these numbers.
    /// </summary>
    public readonly struct ChainLink
    {
        public ChainLink(int number, bool qiChain, string techniqueId)
        {
            Number = number;
            QiChain = qiChain;
            TechniqueId = techniqueId;
        }

        /// <summary>The hit's chain number, 1 (a starter) to 5 (a finisher).</summary>
        public int Number { get; }

        /// <summary>True if 无招如意 spent Qi to chain this hit.</summary>
        public bool QiChain { get; }

        /// <summary>The hit's technique id.</summary>
        public string TechniqueId { get; }

        public override string ToString() => QiChain ? $"气{Number}" : Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
