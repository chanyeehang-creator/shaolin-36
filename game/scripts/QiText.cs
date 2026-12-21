using Shaolin36.Core.Data;

namespace Shaolin36.Game;

/// <summary>
/// Qi on screen is counted in icons, written with the bead (Chan, 2026-12-21): "3 ●", "+0.2 ●". The core counts tenths of an
/// icon (<see cref="QiIcons"/>), so every Qi number the player reads goes through here.
/// </summary>
public static class QiText
{
    /// <summary>The Qi bead in text. The HUD's event line draws it in azurite like the gauge's beads.</summary>
    public const string Bead = "●";

    /// <summary>An amount of Qi: "3 ●", "0.5 ●".</summary>
    public static string Of(int tenths) => $"{QiIcons.Format(tenths)} {Bead}";

    /// <summary>Qi gained: "+0.2 ●".</summary>
    public static string Gained(int tenths) => $"+{Of(tenths)}";

    /// <summary>Qi spent: "-3 ●".</summary>
    public static string Spent(int tenths) => $"-{Of(tenths)}";

    /// <summary>Qi against its most: "3.5/10 ●".</summary>
    public static string OutOf(int tenths, int max) => $"{QiIcons.Format(tenths)}/{QiIcons.Format(max)} {Bead}";
}
