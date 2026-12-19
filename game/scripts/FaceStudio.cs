using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;

namespace Shaolin36.Game;

/// <summary>
/// Face studio (脸型工作室): basic edits to the hero's face shape, by mouse, keys or gamepad, on the 3D model standing in the
/// stance. Each control (face.csv) moves one area of the head: the skull's width, the crown, the back of the head, the
/// forehead, the cheekbones, the cheeks, the jaw and the chin. The eyes, brows, nose, mouth and ears (painted from Chan's
/// drawing) are left alone. Save writes the values into face.csv, and the game shapes the head by them whenever it loads the
/// model. B shows the head as the model was made, to compare.
/// Run with "-- --face-studio" (scripts\face-studio.bat). "--do "cmd; cmd..."" runs commands first (set, reset, undo,
/// before [on|off], orbit, zoom, view [face|body], numbers [on|off], shot, save, print, quit), for checks without a mouse.
/// </summary>
public partial class FaceStudio : Node3D
{
    private const int PanelWidth = 470;
    private const float FaceDistance = 0.6f, BodyDistance = 3.0f;

    private readonly PoseSheet _poses;
    private readonly HandSheet _hands;
    private readonly FaceSheet _face;
    private readonly string _facePath;
    private readonly string? _script;
    private string _faceText;
    private readonly FaceShape _shape;
    private readonly FaceShape _flat;
    private readonly int[] _saved;

    private readonly Mannequin _body = new();
    private FighterModel? _model;
    private readonly Camera3D _camera = new() { Fov = 35, Near = 0.02f, Current = true };
    private float _yaw = 162, _pitch = 4, _faceDistance = FaceDistance, _bodyDistance = BodyDistance;
    private bool _faceView = true, _before, _closeWarned;
    private MouseButton _drag = MouseButton.None;
    private float _padRepeat;
    private int _selected;

    private readonly List<(Label title, HSlider slider, Label value)> _rowWidgets = new();
    private readonly List<Control> _rowBoxes = new();
    private Label _heading = null!, _numbers = null!, _status = null!;
    private PanelContainer _numbersBox = null!;
    private ScrollContainer _scroll = null!;

    /// <param name="poses">The pose sheet (the model stands in its stance).</param>
    /// <param name="hands">The hand forms, so the stance's hands are as in the game.</param>
    /// <param name="face">The face controls as loaded (the text is re-read from <paramref name="facePath"/> to save into).</param>
    /// <param name="script">Commands to run first ("set chin_length 4; shot a.png; quit"), or null.</param>
    public FaceStudio(PoseSheet poses, HandSheet hands, FaceSheet face, string facePath, string? script)
    {
        _poses = poses;
        _hands = hands;
        _face = face;
        _facePath = ProjectSettings.GlobalizePath(facePath);
        _faceText = System.IO.File.ReadAllText(_facePath);
        _script = script;
        _shape = new FaceShape(face.Controls);
        _flat = new FaceShape(face.Controls);
        for (int i = 0; i < _flat.Controls.Count; i++) _flat.Set(i, 0);
        _saved = face.Controls.Select(c => c.Value).ToArray();
    }

    public FaceStudio()
    {
        _poses = new PoseSheet(System.Array.Empty<Pose>());
        _hands = new HandSheet(System.Array.Empty<HandForm>());
        _face = new FaceSheet(System.Array.Empty<FaceControl>());
        _facePath = _faceText = "";
        _shape = _flat = new FaceShape(System.Array.Empty<FaceControl>());
        _saved = System.Array.Empty<int>();
    }

    private int Unsaved => Enumerable.Range(0, _saved.Length).Count(i => _shape.Value(i) != _saved[i]);

    public override void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
        DisplayServer.WindowSetTitle("Shaolin 36 · 脸型工作室 Face Studio");
        GetTree().AutoAcceptQuit = false;

        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color(0.82f, 0.82f, 0.80f),
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new Color(1, 1, 1),
                AmbientLightEnergy = 0.45f,
            },
        });
        // The light from in front of him (he faces -Z) and a little above and to his right, so the face is lit and the ink's
        // shadow step still shows its shape.
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 160, 0), ShadowEnabled = true });
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.62f, 0.60f) },
        });
        AddChild(_body);
        _body.Paint(new Color(0.30f, 0.62f, 0.50f), Colors.Black, 0);
        FighterModel.StudioLook = true;
        _model = FighterModel.Load(FighterModel.HeroPath, _hands, out var problem);
        AddChild(_camera);
        BuildPanel();
        if (_model == null)
        {
            Status($"The hero's model didn't load: {problem}", true);
            return;
        }
        _body.AddChild(_model);
        _body.Model = _model;
        _body.FigureVisible = false;
        if (_poses.Find("stance") is { } stance) _body.Apply(stance);
        Reshape();
        if (_script != null) RunScript(_script);
    }

    // ---------------------------------------------------------------- the shape

    /// <summary>Shapes the head by the values now (or as the model was made, while B shows "before").</summary>
    private void Reshape()
    {
        if (_model == null) return;
        if (!_model.ShapeFace(_before ? _flat : _shape, out var problem)) Status(problem, true);
        SyncPanel();
    }

    private void Change(int index, int value)
    {
        if (index < 0 || index >= _shape.Controls.Count) return;
        int was = _shape.Value(index);
        if (_shape.Set(index, value) == was) return;
        _closeWarned = false;
        if (_before)
        {
            _before = false;
            Status("Showing your edits again (B shows the head as made).");
        }
        Reshape();
    }

    private void Nudge(int steps) => Change(_selected, _shape.Value(_selected) + steps);

    private void Select(int by)
    {
        if (_shape.Controls.Count == 0) return;
        _selected = (_selected + by + _shape.Controls.Count) % _shape.Controls.Count;
        SyncPanel();
        if (_selected < _rowBoxes.Count) _scroll.EnsureControlVisible(_rowBoxes[_selected]);
    }

    private void Save()
    {
        try
        {
            // Re-read the sheet first, in case it was edited by hand or by another tool since the studio opened.
            _faceText = System.IO.File.ReadAllText(_facePath);
            var text = FaceSheetEdits.PutValues(_faceText, _shape.ToSheet());
            var check = FaceCsv.Parse(text);
            if (!check.Ok)
            {
                Status("Not saved: " + string.Join("; ", check.Errors), true);
                return;
            }
            System.IO.File.WriteAllText(_facePath, text);
            _faceText = text;
            for (int i = 0; i < _saved.Length; i++) _saved[i] = _shape.Value(i);
            Status($"Saved face.csv: {check.Sheet!.Edited} control(s) set away from the model as made.");
        }
        catch (System.Exception e)
        {
            Status($"Not saved: {e.Message}", true);
        }
        SyncPanel();
    }

    private void Undo()
    {
        for (int i = 0; i < _saved.Length; i++) _shape.Set(i, _saved[i]);
        _before = false;
        Status("Back to the face as face.csv has it.");
        Reshape();
    }

    private void Reset()
    {
        for (int i = 0; i < _shape.Controls.Count; i++) _shape.Set(i, 0);
        _before = false;
        Status("Every control at 0: the head as the model was made (Save to keep it).");
        Reshape();
    }

    private void ToggleBefore(bool? on = null)
    {
        _before = on ?? !_before;
        Status(_before ? "Before: the head as the model was made (B again for your edits)." : "After: your edits.");
        Reshape();
    }

    // ---------------------------------------------------------------- the panel

    private static string Mm(int v) => v == 0 ? "0 mm" : $"{v:+0;-0} mm";

    private void SyncPanel()
    {
        for (int i = 0; i < _rowWidgets.Count; i++)
        {
            var (title, slider, value) = _rowWidgets[i];
            int v = _shape.Value(i);
            slider.SetValueNoSignal(v);
            value.Text = Mm(v);
            bool changed = v != _saved[i];
            var colour = i == _selected ? new Color(1f, 0.85f, 0.3f) : changed ? new Color(1f, 0.72f, 0.45f) : new Color(0.92f, 0.92f, 0.9f);
            title.AddThemeColorOverride("font_color", colour);
            value.AddThemeColorOverride("font_color", colour);
            title.Text = (i == _selected ? "▶ " : "   ") + _shape.Controls[i].Title;
        }
        int unsaved = Unsaved;
        _heading.Text = (_before ? "B: 原样 the head as the model was made\n" : "")
            + (unsaved > 0 ? $"● not saved: {unsaved} control(s) changed" : "✓ as in face.csv");
        _heading.AddThemeColorOverride("font_color", unsaved > 0 ? new Color(1f, 0.75f, 0.35f) : new Color(0.7f, 0.95f, 0.7f));
        var lines = new List<string> { "face.csv" };
        for (int i = 0; i < _shape.Controls.Count; i++)
            if (_shape.Value(i) != 0) lines.Add($"{_shape.Controls[i].Name},{_shape.Value(i)}");
        if (lines.Count == 1) lines.Add("(every control at 0: the model as made)");
        _numbers.Text = string.Join("\n", lines);
    }

    private void Status(string text, bool bad = false)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", bad ? new Color(1f, 0.45f, 0.4f) : new Color(0.75f, 0.85f, 1f));
        GD.Print($"face studio: {text}");
    }

    private void BuildPanel()
    {
        var font = new SystemFont
        {
            FontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "sans-serif" },
            AllowSystemFallback = true,
        };
        var mono = new SystemFont { FontNames = new[] { "Consolas", "Cascadia Mono", "Courier New", "monospace" }, AllowSystemFallback = true };
        ThemeDB.FallbackFont = font;
        var layer = new CanvasLayer();
        AddChild(layer);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = new Theme { DefaultFont = font, DefaultFontSize = 16 } };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.10f, 0.11f, 0.92f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10,
        });
        panel.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        panel.OffsetLeft = -PanelWidth;
        root.AddChild(panel);
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 6);
        panel.AddChild(outer);

        var title = new Label { Text = "脸型工作室 Face Studio" };
        title.AddThemeFontSizeOverride("font_size", 24);
        outer.AddChild(title);
        var note = new Label
        {
            Text = "Basic shape edits to the face. The eyes, brows, nose, mouth and ears stay as drawn.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(PanelWidth - 40, 0),
        };
        note.AddThemeFontSizeOverride("font_size", 13);
        note.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.7f));
        outer.AddChild(note);
        outer.AddChild(new HSeparator());

        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        outer.AddChild(_scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        _scroll.AddChild(list);
        for (int i = 0; i < _shape.Controls.Count; i++)
        {
            int at = i;
            var c = _shape.Controls[i];
            if (i == 0 || c.Group != _shape.Controls[i - 1].Group)
            {
                var heading = new Label { Text = c.Group };
                heading.AddThemeFontSizeOverride("font_size", 13);
                heading.AddThemeColorOverride("font_color", new Color(0.6f, 0.75f, 0.9f));
                list.AddChild(heading);
            }
            var name = Text("", 210);
            var slider = new HSlider
            {
                MinValue = c.Min, MaxValue = c.Max, Step = 1, FocusMode = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                TooltipText = $"{c.Name}: {c.Min} to {c.Max} mm",
            };
            slider.ValueChanged += v =>
            {
                _selected = at;
                Change(at, (int)v);
                SyncPanel();
            };
            var value = Text("", 70);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            var row = Row(name, slider, value);
            list.AddChild(row);
            _rowWidgets.Add((name, slider, value));
            _rowBoxes.Add(row);
        }
        list.AddChild(new HSeparator());
        var help = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(PanelWidth - 40, 0),
            Text = "Mouse: drag = look around · wheel = zoom · wheel over a slider = change it\n"
                + "Keys: ↑↓ pick a control · ←→ change it (Shift ×5) · B before/after · F face/body view · N numbers · Home camera · "
                + "Ctrl+S save · Ctrl+Z undo · F12 screenshot\n"
                + "Gamepad: D-pad ↑↓ pick, ←→ change · right stick look · LT/RT zoom · Y before/after · X view",
        };
        help.AddThemeFontSizeOverride("font_size", 13);
        help.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.7f));
        list.AddChild(help);

        var foot = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foot.AddThemeConstantOverride("separation", 6);
        outer.AddChild(foot);
        foot.AddChild(new HSeparator());
        foot.AddChild(Row(Tip(Small("保存 Save", Save), "Save the values into face.csv (Ctrl+S)"),
            Tip(Small("还原 Undo", Undo), "Back to the face as face.csv has it (Ctrl+Z)"),
            Tip(Small("归零 Reset", Reset), "Every control to 0: the head as the model was made")));
        foot.AddChild(Row(Tip(Small("对比 Before/after", () => ToggleBefore()), "Show the head as the model was made, and back (B)"),
            Tip(Small("截图 Shot", () => Screenshot()), "Screenshot (F12)")));
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(PanelWidth - 40, 0) };
        foot.AddChild(_status);

        // The numbers sit over the 3D view, bottom left, so a screenshot has the face and its numbers together.
        _numbersBox = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _numbersBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.08f, 0.09f, 0.82f),
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
        });
        _numbersBox.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _numbersBox.GrowVertical = Control.GrowDirection.Begin;
        _numbersBox.OffsetLeft = 8;
        _numbersBox.OffsetBottom = -8;
        root.AddChild(_numbersBox);
        var numbers = new VBoxContainer();
        numbers.AddThemeConstantOverride("separation", 2);
        _numbersBox.AddChild(numbers);
        _heading = new Label();
        _heading.AddThemeFontSizeOverride("font_size", 14);
        numbers.AddChild(_heading);
        _numbers = new Label();
        _numbers.AddThemeFontOverride("font", mono);
        _numbers.AddThemeFontSizeOverride("font_size", 13);
        numbers.AddChild(_numbers);
        SyncPanel();
    }

    private static HBoxContainer Row(params Control[] items)
    {
        var row = new HBoxContainer();
        foreach (var item in items) row.AddChild(item);
        return row;
    }

    private static Label Text(string text, float width) => new() { Text = text, CustomMinimumSize = new Vector2(width, 0), VerticalAlignment = VerticalAlignment.Center };

    private static Button Tip(Button b, string tip)
    {
        b.TooltipText = tip;
        return b;
    }

    private static Button Small(string text, System.Action pressed)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        b.Pressed += pressed;
        return b;
    }

    // ---------------------------------------------------------------- input

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_model == null) return;
        switch (@event)
        {
            case InputEventMouseButton mb when mb.Pressed && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown:
                Zoom(mb.ButtonIndex == MouseButton.WheelUp ? 0.9f : 1.1f);
                break;
            case InputEventMouseButton mb:
                _drag = mb.Pressed ? mb.ButtonIndex : MouseButton.None;
                break;
            case InputEventMouseMotion mm when _drag is MouseButton.Left or MouseButton.Right or MouseButton.Middle:
                _yaw -= mm.Relative.X * 0.35f;
                _pitch = Mathf.Clamp(_pitch + mm.Relative.Y * 0.3f, -80, 80);
                break;
            case InputEventKey { Pressed: true } key:
                Key(key);
                break;
            case InputEventJoypadButton { Pressed: true } pad:
                Pad(pad.ButtonIndex);
                break;
        }
    }

    private void Key(InputEventKey key)
    {
        int step = key.ShiftPressed ? 5 : 1;
        switch (key.Keycode)
        {
            case Godot.Key.Up: Select(-1); break;
            case Godot.Key.Down: Select(1); break;
            case Godot.Key.Left: Nudge(-step); break;
            case Godot.Key.Right: Nudge(step); break;
            case Godot.Key.B when !key.Echo: ToggleBefore(); break;
            case Godot.Key.F when !key.Echo: _faceView = !_faceView; break;
            case Godot.Key.N when !key.Echo: _numbersBox.Visible = !_numbersBox.Visible; break;
            case Godot.Key.Home: _faceDistance = FaceDistance; _bodyDistance = BodyDistance; _yaw = 162; _pitch = 4; break;
            case Godot.Key.S when key.CtrlPressed && !key.Echo: Save(); break;
            case Godot.Key.Z when key.CtrlPressed && !key.Echo: Undo(); break;
            case Godot.Key.F12 when !key.Echo: Screenshot(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private void Pad(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.DpadUp: Select(-1); break;
            case JoyButton.DpadDown: Select(1); break;
            case JoyButton.DpadLeft: Nudge(-1); _padRepeat = -0.35f; break;
            case JoyButton.DpadRight: Nudge(1); _padRepeat = -0.35f; break;
            case JoyButton.Y: ToggleBefore(); break;
            case JoyButton.X: _faceView = !_faceView; break;
        }
    }

    private void Zoom(float by)
    {
        if (_faceView) _faceDistance = Mathf.Clamp(_faceDistance * by, 0.2f, 2f);
        else _bodyDistance = Mathf.Clamp(_bodyDistance * by, 0.8f, 8f);
    }

    public override void _Process(double delta)
    {
        if (_model == null) return;
        float dt = (float)delta;
        static float Dead(float v) => Mathf.Abs(v) < 0.2f ? 0 : v;
        float rx = Dead(Input.GetJoyAxis(0, JoyAxis.RightX)), ry = Dead(Input.GetJoyAxis(0, JoyAxis.RightY));
        _yaw -= rx * 120 * dt;
        _pitch = Mathf.Clamp(_pitch + ry * 90 * dt, -80, 80);
        float zoom = Dead(Input.GetJoyAxis(0, JoyAxis.TriggerLeft)) - Dead(Input.GetJoyAxis(0, JoyAxis.TriggerRight));
        if (zoom != 0) Zoom(1 + zoom * dt * 1.5f);
        bool left = Input.IsJoyButtonPressed(0, JoyButton.DpadLeft), right = Input.IsJoyButtonPressed(0, JoyButton.DpadRight);
        if (left || right)
        {
            _padRepeat += dt;
            if (_padRepeat > 0.06f)
            {
                _padRepeat = 0;
                Nudge(right ? 1 : -1);
            }
        }

        var focus = _faceView ? _body.HeadCentre : _body.GlobalPosition + new Vector3(0, 0.95f, 0);
        float distance = _faceView ? _faceDistance : _bodyDistance;
        float yaw = Mathf.DegToRad(_yaw), pitch = Mathf.DegToRad(_pitch);
        var dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
        // The panel covers the right of the window: aim a little right of the focus so it sits in the middle of what's left.
        var size = GetViewport().GetVisibleRect().Size;
        _camera.HOffset = PanelWidth / 2f / size.X * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2)) * 2 * distance * size.X / size.Y;
        _camera.LookAtFromPosition(focus + dir * distance, focus);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest) return;
        if (Unsaved > 0 && !_closeWarned)
        {
            _closeWarned = true;
            Status($"{Unsaved} control(s) not saved. Close again to quit without saving them.", true);
            return;
        }
        GetTree().Quit();
    }

    private async void Screenshot(string? path = null)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (path == null)
        {
            var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "pose-shots", "face-studio"));
            System.IO.Directory.CreateDirectory(folder);
            int n = 1;
            do path = System.IO.Path.Combine(folder, $"face_{n++}.png");
            while (System.IO.File.Exists(path));
        }
        image.SavePng(path);
        Status($"Screenshot: {path}");
    }

    // ---------------------------------------------------------------- commands (--do), for checks without a mouse

    private async void RunScript(string script)
    {
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (var raw in script.Split(';'))
        {
            var parts = raw.Trim().Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            string Arg(int i) => i < parts.Length ? parts[i] : "";
            switch (parts[0])
            {
                case "set":
                    int at = _shape.IndexOf(Arg(1));
                    if (at < 0) Status($"no control '{Arg(1)}' in face.csv", true);
                    else if (int.TryParse(Arg(2), out var v)) { _selected = at; Change(at, v); }
                    break;
                case "reset": Reset(); break;
                case "undo": Undo(); break;
                case "before": ToggleBefore(Arg(1) != "off"); break;
                case "orbit": _yaw = float.Parse(Arg(1)); _pitch = float.Parse(Arg(2)); break;
                case "zoom":
                    if (_faceView) _faceDistance = float.Parse(Arg(1));
                    else _bodyDistance = float.Parse(Arg(1));
                    break;
                case "view": _faceView = Arg(1) != "body"; break;
                case "numbers": _numbersBox.Visible = Arg(1) != "off"; break;
                case "save": Save(); break;
                case "shot":
                    for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    Screenshot(Arg(1));
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    break;
                case "print": GD.Print(_heading.Text + "\n" + _numbers.Text); break;
                case "quit": GetTree().Quit(); return;
                default: Status($"unknown command '{parts[0]}'", true); break;
            }
        }
    }
}
