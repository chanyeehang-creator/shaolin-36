using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The page the fight is drawn on (docs/visual-update-plan.md, phase 1): warm paper all round, and the brand's paper, ink and
/// line weights handed to the shaders that draw on it (art/shaders/ink_page.gdshaderinc). Every value is Brand.cs's.
/// </summary>
public static class InkPage
{
    /// <summary>
    /// The world's background: paper, with no fog, glow or other lens effect. The flat light reaches only what still has plain
    /// lit materials: the stick figures and the chamber's grey blocks (F7). Paper and ink take none.
    /// </summary>
    public static Godot.Environment World() => new()
    {
        BackgroundMode = Godot.Environment.BGMode.Color,
        BackgroundColor = Brand.Paper.Paper,
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
        AmbientLightColor = Brand.Paper.Paper,
        AmbientLightEnergy = Brand.StickFigureAmbient,
    };

    /// <summary>The light on the stick figures and the grey blocks. It casts no shadow: a fighter's shadow is <see cref="FootShadow"/>.</summary>
    public static DirectionalLight3D Sun() => new() { RotationDegrees = ChamberRoom.SunDegrees, ShadowEnabled = false };

    /// <summary>Gives a shader that includes ink_page.gdshaderinc the page's colours and line weights.</summary>
    public static void Set(ShaderMaterial m)
    {
        m.SetShaderParameter("paper", Brand.Paper.Paper);
        m.SetShaderParameter("ink", Brand.Ink.Paper);
        m.SetShaderParameter("hair_px", Brand.StrokeHair.Px);
        m.SetShaderParameter("line_px", Brand.StrokeLine.Px);
        m.SetShaderParameter("design_height", (float)Brand.DesignHeight);
    }

    /// <summary>
    /// The order the see-through ink is laid on the page (render priorities, each over the last): the room's lines, what
    /// the fight is seen through (ChamberRoomSeeThrough), the foot shadows, the fighters' own lines, a dodger's afterimage (two in a row: its inside, its contour).
    /// </summary>
    public const int RoomLinesOrder = -128, VeilOrder = -127, ShadowOrder = -126, FigureLinesOrder = -125, AfterimageOrder = -124;

    /// <summary>One flat colour, unlit.</summary>
    public static StandardMaterial3D Flat(Color colour) => new() { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
}
