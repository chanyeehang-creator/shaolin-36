using System;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// One fighter's lines (docs/visual-update-plan.md, phase 2): the brand's stroke-figure contour round the 3D model (or the stick figure) and the
/// thinner lines inside it, drawn by ink_figures.gdshader over the part of the screen the fighter covers. Their widths are in
/// screen pixels, so a fighter at the back of the room keeps the same line (01-world.md). Add one for each model, next to the
/// camera, and call <see cref="Frame"/> every frame once the camera is placed.
/// </summary>
public partial class FigureLines : MeshInstance3D
{
    // How far the body, its robe and its sleeves reach past the joints Mannequin.BodyPoints gives (metres, at 100% size).
    private const float Reach = 0.6f;

    // A part in front of another gets its line from this far off it (metres).
    private const float OverlapM = 0.05f;

    /// <summary>A pixel's number rides in its roughness, out of this many (the shaders' 127).</summary>
    public const float Numbers = 127f;

    private static Shader? _shader;
    private readonly ShaderMaterial _pen;
    private readonly bool _hero;
    private bool _pieces;

    /// <param name="figure">The number the model's pixels carry (<see cref="FighterModel.Figure"/>).</param>
    public FigureLines(int figure)
    {
        Name = "FigureLines";
        _shader ??= GD.Load<Shader>("res://art/shaders/ink_figures.gdshader");
        _pen = new ShaderMaterial { Shader = _shader, RenderPriority = InkPage.FigureLinesOrder };
        _pen.SetShaderParameter("ink", Brand.Ink.Paper);
        _pen.SetShaderParameter("paper", Brand.Paper.Paper);
        _pen.SetShaderParameter("figure", figure);
        _pen.SetShaderParameter("figure_px", Brand.StrokeFigure.Px);
        _pen.SetShaderParameter("line_px", Brand.StrokeLine.Px);
        _pen.SetShaderParameter("design_height", (float)Brand.DesignHeight);
        _pen.SetShaderParameter("swell", Brand.ContourSwell);
        _pen.SetShaderParameter("head_width", Brand.HeadLine);
        _pen.SetShaderParameter("crease_cos", Mathf.Cos(Mathf.DegToRad(Brand.FoldCreaseDegrees)));
        _pen.SetShaderParameter("finger_lines_m", Brand.FingerLinesM);
        _pen.SetShaderParameter("overlap_m", OverlapM);
        _hero = figure == FighterModel.HeroFigure;
        if (!_hero)
        {
            // (the opponent's pieces, as ink_foe.gdshaderinc numbers them: fingers, black cloth)
            _pen.SetShaderParameter("pieces_from", figure + 11);
            _pen.SetShaderParameter("pieces_to", figure + 14);
            _pen.SetShaderParameter("fingers", figure + 11);
        }
        Pieces = _hero;
        Mesh = new QuadMesh { Size = new Vector2(2, 2) };
        MaterialOverride = _pen;
        CastShadow = ShadowCastingSetting.Off;
        ExtraCullMargin = 16384;
    }

    public FigureLines() : this(FighterModel.HeroFigure) { }

    /// <summary>A model drawn from ink sheets (FighterModelHero.cs): his fingers and loose pieces get lines of their own, and so
    /// do closer overlaps; an enemy's creases don't (their folds are in the sheets). On from the start for the hero's number; off
    /// while a stick figure is shown.</summary>
    public bool Pieces
    {
        get => _pieces;
        set
        {
            if (_pieces == value) return;
            _pieces = value;
            _pen.SetShaderParameter("pieces", value);
            _pen.SetShaderParameter("overlap_m", value ? Brand.HeroOverlapM : OverlapM);
            _pen.SetShaderParameter("creases", _hero || !value);
        }
    }

    /// <summary>
    /// Works on the part of <paramref name="camera"/>'s picture round <paramref name="body"/>'s points (in the world), for a
    /// body <paramref name="size"/> times the usual; nothing while <paramref name="shown"/> is false (nobody there).
    /// </summary>
    public void Frame(Camera3D camera, ReadOnlySpan<Vector3> body, float size, bool shown)
    {
        Visible = shown;
        if (!shown) return;
        var screen = camera.GetViewport().GetVisibleRect().Size;
        // Pixels for a metre held one metre from the camera.
        float perMetre = screen.Y / (2 * Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2));
        Vector2 from = screen, to = Vector2.Zero;
        foreach (var p in body)
        {
            float depth = -(camera.GlobalTransform.AffineInverse() * p).Z;
            if (depth < Reach * size)
            {
                // Beside or behind the camera: the whole picture.
                from = Vector2.Zero;
                to = screen;
                break;
            }
            var at = camera.UnprojectPosition(p);
            var round = Vector2.One * (Reach * size * perMetre / depth);
            from = from.Min(at - round);
            to = to.Max(at + round);
        }
        from = from.Clamp(Vector2.Zero, screen) / screen;
        to = to.Clamp(Vector2.Zero, screen) / screen;
        Visible = to.X > from.X && to.Y > from.Y;
        _pen.SetShaderParameter("area", new Vector4(from.X, from.Y, to.X, to.Y));
    }
}
