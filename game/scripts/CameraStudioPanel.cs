using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Looks;

namespace Shaolin36.Game;

/// <summary>The dramatic zoom studio's window: the fight's picture whole at the left, the replay bar under it, the angle's sliders at the right.</summary>
public partial class CameraStudio
{
    private static readonly Color Plain = new(0.92f, 0.92f, 0.9f), Grey = new(0.7f, 0.7f, 0.7f), Chosen = new(1f, 0.85f, 0.3f), Blue = new(0.6f, 0.75f, 0.9f);

    private int _control;
    private readonly List<(Label Title, HSlider Slider, Label Value)> _rows = new();
    private readonly List<Button> _momentButtons = new(), _angleButtons = new(), _speedButtons = new(), _playingButtons = new();
    private LineEdit _name = null!;
    private CheckBox _on = null!;
    private Label _heading = null!, _status = null!, _now = null!;
    private Button? _playButton;
    private ScrollContainer _scroll = null!;

    private void Status(string text, bool bad = false)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", bad ? new Color(1f, 0.45f, 0.4f) : new Color(0.75f, 0.85f, 1f));
        GD.Print($"camera studio: {text}");
    }

    private void Select(int by)
    {
        _control = (_control + by + _rows.Count) % _rows.Count;
        _scroll.EnsureControlVisible(_rows[_control].Slider);
        SyncPanel();
    }

    private void SyncPanel()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var (title, slider, value) = _rows[i];
            var c = CameraShot.Controls[i];
            slider.SetValueNoSignal(_shot[i]);
            value.Text = c.Group.StartsWith("Its timing") ? $"{_shot[i]}  ({_shot[i] / 60f:0.0} s)" : $"{_shot[i]} {c.Unit}";
            title.Text = (i == _control ? "▶ " : "   ") + c.Title;
            foreach (var label in new[] { title, value }) label.AddThemeColorOverride("font_color", i == _control ? Chosen : Plain);
        }
        for (int i = 0; i < _momentButtons.Count; i++) _momentButtons[i].SetPressedNoSignal(i == _moment);
        var angles = Angles;
        for (int i = 0; i < _angleButtons.Count; i++)
        {
            var b = _angleButtons[i];
            b.Visible = i < angles.Count;
            if (!b.Visible) continue;
            b.SetPressedNoSignal(angles[i] == _shot);
            b.Text = Letters[i] + (angles[i].On ? "" : " ✕");
            b.TooltipText = angles[i].Name + (angles[i].On ? "" : " (not used in the game)") + $"  ({i + 1})";
        }
        for (int i = 0; i < _speedButtons.Count; i++) _speedButtons[i].SetPressedNoSignal(i == _speed);
        for (int i = 0; i < _playingButtons.Count; i++) _playingButtons[i].SetPressedNoSignal(i == (int)_playing);
        if (!_name.HasFocus()) _name.Text = _shot.Name;
        _on.SetPressedNoSignal(_shot.On);
        bool unsaved = Unsaved;
        _heading.Text = unsaved ? "● 未保存 not saved" : "✓ 已保存 as in shots.csv";
        _heading.AddThemeColorOverride("font_color", unsaved ? new Color(1f, 0.75f, 0.35f) : new Color(0.7f, 0.95f, 0.7f));
    }

    private void BuildPanel()
    {
        var font = new SystemFont
        {
            FontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "sans-serif" },
            AllowSystemFallback = true,
        };
        ThemeDB.FallbackFont = font;
        var layer = new CanvasLayer();
        AddChild(layer);
        var root = new Panel { Theme = new Theme { DefaultFont = font, DefaultFontSize = 14 } };
        root.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.14f, 0.14f, 0.15f) });
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        var left = new VBoxContainer();
        left.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        left.OffsetRight = -PanelWidth;
        left.AddThemeConstantOverride("separation", 4);
        root.AddChild(left);

        // The whole picture, as the game shows it: nothing of the studio lies over it.
        var shape = new AspectRatioContainer { Ratio = DesignWidth / (float)DesignHeight, SizeFlagsVertical = Control.SizeFlags.ExpandFill, AlignmentVertical = AspectRatioContainer.AlignmentMode.Begin };
        left.AddChild(shape);
        var frame = new SubViewportContainer { Stretch = true, FocusMode = Control.FocusModeEnum.None };
        shape.AddChild(frame);
        frame.AddChild(_view = new SubViewport
        {
            OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false, GuiDisableInput = true,
            Size2DOverride = new Vector2I(DesignWidth, DesignHeight), Size2DOverrideStretch = true, Msaa3D = GetViewport().Msaa3D,
        });
        frame.GuiInput += OnView;

        var bar = new MarginContainer();
        foreach (var side in new[] { "margin_left", "margin_right", "margin_bottom" }) bar.AddThemeConstantOverride(side, 8);
        left.AddChild(bar);
        var under = new VBoxContainer();
        under.AddThemeConstantOverride("separation", 4);
        bar.AddChild(under);
        under.AddChild(_now = Small(new Label { ClipText = true }, 14, Plain));
        var play = Row(_playButton = Press("❚❚ 暂停 Pause", PlayPause, "Pause and go on (Space)"),
            Press("一帧 One frame", StepOne, "One frame on ( . )"),
            Press("■ 停在镜头 Stop here", StopInShot, "Play up to the angle and stop in it, to change it (F). Changing anything does this too"));
        foreach (var (title, _) in Speeds)
        {
            int at = _speedButtons.Count;
            _speedButtons.Add(Press(title, () => { _speed = at; SyncSpeed(); SyncPanel(); }, "How fast it plays", toggle: true));
            play.AddChild(_speedButtons[at]);
        }
        under.AddChild(play);
        var how = Row();
        foreach (var (title, tip) in new[]
        {
            ("↻ 这个镜头 This angle", "The angle picked at the right, again and again (P)"),
            ("随机镜头 Random angle", "This moment, each time from one of its angles at random, as in the game (R)"),
            ("随机时刻 Random moment", "Any moment, any of its angles (Shift+R)"),
        })
        {
            var which = (Playing)_playingButtons.Count;
            _playingButtons.Add(Press(title, () => Play(which), tip, toggle: true));
            how.AddChild(_playingButtons[^1]);
        }
        under.AddChild(how);
        var set = Row(
            Pick("敌人", Foes.Select(f => f.Title), _foe, i => { _foe = i; Play(_playing); }),
            Pick("位置", Places, _place, i => { _place = i; Play(_playing); }),
            Pick("房间", Rooms.Select(r => r.Title), _room, i => { _room = i; Play(_playing); }));
        set.AddChild(Switch("血条 HUD", true, on => _arena.ShotHud.Visible = on));
        set.AddChild(Switch("音乐 Music", false, on => _music = on));
        under.AddChild(set);
        under.AddChild(Small(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = "On the picture: drag = go round, up and down · right drag = slide · wheel = nearer or farther · Shift+wheel = lens\n"
                + "Keys: Space pause · F stop in the angle · 1-8 angle · ↑↓ slider, ←→ change it (Shift ×5) · R random · Ctrl+Z undo · Ctrl+S save",
        }, 12, Grey));

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.10f, 0.11f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 6, ContentMarginBottom = 6,
        });
        panel.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        panel.OffsetLeft = -PanelWidth;
        root.AddChild(panel);
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 4);
        panel.AddChild(outer);
        outer.AddChild(Small(new Label { Text = "镜头工作室 Dramatic Zoom Studio" }, 19, Plain));

        outer.AddChild(Small(new Label { Text = "1  时刻 The moment" }, 13, Blue));
        var grid = new GridContainer { Columns = 2 };
        foreach (var m in Moments)
        {
            int at = _momentButtons.Count;
            _momentButtons.Add(Press(m.Title, () => PickMoment(at), "", toggle: true));
            grid.AddChild(_momentButtons[at]);
        }
        outer.AddChild(grid);

        outer.AddChild(Small(new Label { Text = "2  镜头 Its angles (the game picks one of them at random)" }, 13, Blue));
        var angles = Row();
        for (int i = 0; i < Letters.Length; i++)
        {
            int at = i;
            _angleButtons.Add(Press(Letters[i], () => PickAngle(Angles[at]), "", toggle: true));
            angles.AddChild(_angleButtons[i]);
        }
        outer.AddChild(angles);
        _name = new LineEdit { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TooltipText = "The angle's name (Enter)" };
        _name.TextSubmitted += text => { _name.ReleaseFocus(); Rename(text); };
        _name.FocusExited += () => Rename(_name.Text);
        _on = Switch("用 In use", true, TurnOn);
        _on.TooltipText = "The game may pick this angle";
        outer.AddChild(Row(_name, _on, Press("加 Add", AddAngle, "Add an angle: a copy of this one", grow: false), Press("删 Delete", DeleteAngle, "Delete this angle", grow: false)));

        outer.AddChild(Small(new Label { Text = "3  调整 Tune it" }, 13, Blue));
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        outer.AddChild(_scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 1);
        _scroll.AddChild(list);
        for (int i = 0; i < CameraShot.Controls.Count; i++)
        {
            int at = i;
            var c = CameraShot.Controls[i];
            if (i == 0 || c.Group != CameraShot.Controls[i - 1].Group) list.AddChild(Small(new Label { Text = c.Group }, 13, Grey));
            var title = new Label { CustomMinimumSize = new Vector2(160, 0), TooltipText = c.Help, MouseFilter = Control.MouseFilterEnum.Stop };
            var slider = new HSlider
            {
                MinValue = c.Min, MaxValue = c.Max, Step = 1, FocusMode = Control.FocusModeEnum.None, TooltipText = c.Help, Scrollable = false,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            slider.ValueChanged += v =>
            {
                _control = at;
                Set(at, (int)v);
            };
            var value = new Label { CustomMinimumSize = new Vector2(80, 0), HorizontalAlignment = HorizontalAlignment.Right };
            list.AddChild(Row(title, slider, value));
            _rows.Add((title, slider, value));
        }

        outer.AddChild(new HSeparator());
        outer.AddChild(_heading = new Label());
        outer.AddChild(Row(Press("保存 Save", () => Save(), "Write every angle into shots.csv (Ctrl+S)"), Press("撤销 Undo", Undo, "Take back the last change (Ctrl+Z)"),
            Press("截图 Picture", () => Screenshot(null, whole: true), "Screenshot (F12)")));
        outer.AddChild(_status = Small(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(PanelWidth - 40, 36) }, 12, Plain));
    }

    private static Label Small(Label label, int size, Color colour)
    {
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        return label;
    }

    private static HBoxContainer Row(params Control[] items)
    {
        var row = new HBoxContainer();
        foreach (var item in items) row.AddChild(item);
        return row;
    }

    private static Button Press(string text, Action pressed, string tip, bool toggle = false, bool grow = true)
    {
        var b = new Button { Text = text, TooltipText = tip, ToggleMode = toggle, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = grow ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill };
        b.Pressed += pressed;
        if (toggle) b.AddThemeColorOverride("font_pressed_color", Chosen);
        return b;
    }

    private static CheckBox Switch(string text, bool on, Action<bool> toggled)
    {
        var box = new CheckBox { Text = text, ButtonPressed = on, FocusMode = Control.FocusModeEnum.None };
        box.Toggled += v => toggled(v);
        return box;
    }

    private static Control Pick(string title, IEnumerable<string> items, int at, Action<int> picked)
    {
        var list = new OptionButton { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true, FitToLongestItem = false };
        foreach (var item in items) list.AddItem(item);
        list.Selected = at;
        list.ItemSelected += i => picked((int)i);
        var row = Row(new Label { Text = title }, list);
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return row;
    }
}
