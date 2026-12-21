using System.Collections.Generic;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The brand's type in Godot (README.md Type; tokens.json type): one font per type style, from its family's fonts in order of
/// preference, at its weight and letter spacing (Brand.cs). The font files aren't in the game yet (plan section 9), so each
/// family falls back to the system fonts Brand.cs lists after the brand's own.
/// </summary>
public static class BrandTheme
{
    private static readonly Dictionary<string, Font> Fonts = new();

    /// <summary>The font for <paramref name="style"/>: its family, weight and letter spacing (at 1080p).</summary>
    public static Font Font(Brand.TypeStyle style) => Font(style, style.Weight);

    /// <summary>The font for <paramref name="style"/> at another weight (a bold word in a line of text-body).</summary>
    public static Font Font(Brand.TypeStyle style, int weight)
    {
        string key = $"{style.Name}@{weight}";
        if (Fonts.TryGetValue(key, out var font)) return font;
        var system = new SystemFont
        {
            FontNames = style.Family switch
            {
                Brand.Family.Brush => Brand.BrushFonts,
                Brand.Family.System => Brand.SystemFonts,
                _ => Brand.VoiceFonts,
            },
            FontWeight = weight,
            AllowSystemFallback = true,
        };
        var variation = new FontVariation { BaseFont = system };
        variation.SetSpacing(TextServer.SpacingType.Glyph, Mathf.RoundToInt(style.LetterSpacingEm * style.SizePx));
        Fonts[key] = variation;
        return variation;
    }

    /// <summary>
    /// <paramref name="style"/>'s size in pixels on a screen <paramref name="scale"/> times the 1080p design, never under the
    /// floors (README.md Type): text-body's size for running text, sys-caption's for any text. On a small screen the layout
    /// shrinks but the type holds.
    /// </summary>
    public static int Size(Brand.TypeStyle style, float scale)
    {
        float floor = style.Name == Brand.TextBody.Name ? Brand.TextBody.SizePx : Brand.SysCaption.SizePx;
        return Mathf.RoundToInt(Mathf.Max(floor, style.SizePx * scale));
    }
}
