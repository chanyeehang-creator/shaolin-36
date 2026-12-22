using System.Collections.Generic;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The brand's type in Godot (README.md Type; tokens.json type): one font per type style, at its weight and letter spacing
/// (Brand.cs). The files are the game's own (game/art/fonts, from Google Fonts, SIL OFL: Chan, 2026-12-22): Noto Serif SC for
/// Voice, Ma Shan Zheng for Brush, Noto Sans SC for System. The system fonts Brand.cs lists stand behind them for a character
/// a file lacks (the smoke check lists those).
/// </summary>
public static class BrandTheme
{
    private static readonly Dictionary<string, Font> Fonts = new();
    private static readonly Dictionary<Brand.Family, FontFile> Files = new();

    /// <summary>The game's own font file for <paramref name="family"/>.</summary>
    public static FontFile File(Brand.Family family)
    {
        if (Files.TryGetValue(family, out var file)) return file;
        return Files[family] = GD.Load<FontFile>(family switch
        {
            Brand.Family.Brush => "res://art/fonts/MaShanZheng-Regular.ttf",
            Brand.Family.System => "res://art/fonts/NotoSansSC-400-600.ttf",
            _ => "res://art/fonts/NotoSerifSC-400-900.ttf",
        });
    }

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
        var variation = new FontVariation { BaseFont = File(style.Family), Fallbacks = new Godot.Collections.Array<Font> { system } };
        if (style.Family != Brand.Family.Brush)   // Ma Shan Zheng has one weight
            variation.VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("weight")] = weight };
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
