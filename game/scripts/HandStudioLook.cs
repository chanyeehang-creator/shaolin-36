using System;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The hand studio's two looks (Chan, 2026-12-20: "switch between previous look and latest look so I can compare"), on one
/// button and the G key. The game look is what a fight draws: flat paper, ink and robe grey, the screen-pass lines, the plain
/// practice floor and the brush shadow. The old look is the shaded one from before the visual update, which shows a hand's
/// roundness better. Same model, pose and camera in both; nothing that is saved depends on it. Beside them, until Chan picks
/// one, the hero's three looks on trial (2026-12-21, FighterModel.HeroLook): A lines only, B with shade shapes, C the painted robe.
/// </summary>
public partial class HandStudio
{
    private bool _gameLook = true;
    private WorldEnvironment _world = null!;
    private Godot.Environment _oldWorld = null!;
    private readonly Godot.Environment _gameWorld = InkPage.World();
    // Everything only one look has: its light and floor, and the game look's shadows and lines.
    private readonly Node3D _oldSet = new() { Name = "OldLook" }, _gameSet = new() { Name = "GameLook" };
    private readonly FootShadow _bodyShadow = new(1), _foeShadow = new(2);
    private readonly FigureLines _bodyLines = new(FighterModel.HeroFigure), _foeLines = new(FighterModel.OpponentFigure);
    private Button _oldLookButton = null!, _gameLookButton = null!;
    private readonly System.Collections.Generic.List<(Button button, FighterModel.HeroLook look)> _trialButtons = new();

    private void BuildGameSet()
    {
        _gameSet.AddChild(InkPage.Sun());
        float width = (_rules?.ArenaWidth ?? 1200) / 100f;
        var page = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_floor.gdshader") };
        InkPage.Set(page);
        page.SetShaderParameter("half_width", width / 2);
        _gameSet.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(width + 2, width + 2) }, MaterialOverride = page });
        foreach (var n in new Node3D[] { _bodyShadow, _foeShadow, _bodyLines, _foeLines }) _gameSet.AddChild(n);
        _foeBody.Figure = FighterModel.OpponentFigure;
    }

    /// <summary>The look's two buttons, beside the panel's title (over the 3D view they covered his head).</summary>
    private Control LookButtons()
    {
        var looks = new ButtonGroup();
        Button Look(string text, string tip, bool game, FighterModel.HeroLook drawn = FighterModel.HeroLook.Phase4)
        {
            var b = Tip(Small(text, () =>
            {
                if (game) FighterModel.HeroDrawn = drawn;
                ShowLook(game);
            }), tip);
            b.ToggleMode = true;
            b.ButtonGroup = looks;
            return b;
        }
        _oldLookButton = Look("旧 Old", "The shaded look from before the visual update (G switches)", false);
        _gameLookButton = Look("新 Game", "As the game draws him now: flat paper and ink (G switches)", true);
        foreach (var (text, tip, drawn) in new[]
        {
            ("A", "Trial A: lines only, each robe piece one flat tone", FighterModel.HeroLook.Lines),
            ("B", "Trial B: A, with a few small flat shade shapes on the cloth", FighterModel.HeroLook.Shades),
            ("C", "Trial C: B, with the robe's old painted strokes in four flat tones", FighterModel.HeroLook.Painted),
        })
            _trialButtons.Add((Look(text, tip, true, drawn), drawn));
        var row = Row(_oldLookButton, _gameLookButton, _trialButtons[0].button, _trialButtons[1].button, _trialButtons[2].button);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return row;
    }

    /// <summary>Shows everything as the game draws it now, or in the old shaded look. The pose and the camera stay as they are.</summary>
    private void ShowLook(bool game)
    {
        _gameLook = game;
        _world.Environment = game ? _gameWorld : _oldWorld;
        _oldSet.Visible = !game;
        _gameSet.Visible = game;
        if (_model != null) _model.Shaded = !game;
        if (game) _foeBody.PaintPlain();
        else PaintFoeOld();
        _oldLookButton.SetPressedNoSignal(!game);
        _gameLookButton.SetPressedNoSignal(game && FighterModel.HeroDrawn == FighterModel.HeroLook.Phase4);
        foreach (var (button, look) in _trialButtons) button.SetPressedNoSignal(game && FighterModel.HeroDrawn == look);
    }

    /// <summary>The game look's shadows and lines for this frame, once the bodies are posed and the camera is placed.</summary>
    private void DrawGameLook()
    {
        if (!_gameLook) return;
        Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        _body.BodyPoints(points);
        _bodyShadow.Under(points, 1);
        _bodyLines.Frame(_camera, points, 1, true);
        _foeBody.BodyPoints(points);
        _foeShadow.Visible = _foeBody.Visible;
        _foeShadow.Under(points, 1);
        _foeLines.Frame(_camera, points, 1, _foeBody.Visible);
    }
}
