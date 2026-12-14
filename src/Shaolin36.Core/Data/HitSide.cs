namespace Shaolin36.Core.Data
{
    /// <summary>
    /// Which of the attacker's hands or feet a hit comes from (Chan, Dec 2026; techniques.csv side; look only): the one struck
    /// reacts to it, turned away from a side blow, knocked straight back by one down the middle.
    /// </summary>
    public enum HitSide
    {
        /// <summary>Straight on (both hands, a head butt, a straight shoulder): the reaction isn't turned. What no side given counts as.</summary>
        Middle,

        /// <summary>The attacker's right hand or foot: it lands on the one struck's left, so they turn to their right.</summary>
        Right,

        /// <summary>The attacker's left hand or foot: the right-side reaction mirrored.</summary>
        Left,
    }
}
