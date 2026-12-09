using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Poses;

namespace Shaolin36.Game;

/// <summary>
/// The hand studio's replay (Chan, 2026-12-08): a whole move played on the model as the game plays it (MoveReplay records it
/// tick by tick from the pose sheet with the studio's unsaved edits), in the body view with the camera following, at full
/// speed or slowed (1×, ½×, ¼×, 0.1×), paused and stepped frame by frame, looped, with the opponent as a stick figure if
/// wanted. Slowing down slows the whole scene (Engine.TimeScale), so the sash and skirt swing in slow motion too. Any edit, or
/// opening another key, ends the replay and shows the key again.
/// </summary>
public partial class HandStudio
{
    private static readonly float[] ReplaySpeeds = { 1f, 0.5f, 0.25f, 0.1f };
    private static readonly string[] ReplaySpeedTitles = { "1×", "½×", "¼×", "0.1×" };
    private const float ReplayEndHold = 0.8f;   // seconds held on the last frame before a loop starts again

    private readonly Rules? _rules;
    private List<ReplayFrame>? _replay;
    private Technique? _replayMove;
    private float _replayAt;            // in ticks (60 a second of game time)
    private float _replayHeld;
    private float _replayShownAt = -10;   // the replay frame last shown: a jump from it resets the cloth's springs
    private bool _replayPlaying, _replayLoop = true, _showFoe, _noHeadLock;
    private int _speed;
    private readonly Mannequin _foeBody = new();
    private readonly List<Technique> _replayMoves = new();

    private PanelContainer _replayBox = null!;
    private OptionButton _replayList = null!;
    private Button _playButton = null!, _loopButton = null!, _foeButton = null!;
    private readonly Button[] _speedButtons = new Button[4];
    private HSlider _replayBar = null!;
    private Label _replayFrameLabel = null!;

    private bool Replaying => _replay != null;

    /// <summary>Real seconds from a frame's delta (the replay's slow motion scales the scene's time).</summary>
    private static float RealDelta(double delta) => (float)delta / (float)System.Math.Max(Engine.TimeScale, 0.01);

    // ---------------------------------------------------------------- setup

    /// <summary>The replay's bar over the top left of the 3D view, and the opponent's stick figure.</summary>
    private void BuildReplayBar()
    {
        AddChild(_foeBody);
        _foeBody.Paint(new Color(0.85f, 0.50f, 0.25f), Colors.Black, 0);
        if (_rules != null)
        {
            _body.HeadLockTurn = _rules.HeadLockTurn;
            _body.HeadLockBehind = _rules.HeadLockBehind;
        }
        _foeBody.Visible = false;
        // The moves a replay can start: each string's first hit (a later hit replays its whole string).
        _replayMoves.AddRange(_techniques.Where(t => !_techniques.Any(o => o.HasNext && o.Next == t.Id)));

        var layer = new CanvasLayer();
        AddChild(layer);
        _replayBox = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        _replayBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.10f, 0.11f, 0.86f),
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
        });
        _replayBox.Position = new Vector2(8, 8);
        layer.AddChild(_replayBox);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        _replayBox.AddChild(box);

        _replayList = new OptionButton { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(250, 0), FitToLongestItem = false };
        foreach (var t in _replayMoves) _replayList.AddItem(t.Name);
        _replayList.ItemSelected += i => StartReplay(_replayMoves[(int)i]);
        _playButton = Small("▶ 回放 Replay", TogglePlay);
        _playButton.TooltipText = "Play the move (Space): the whole string, as the game plays it, with your unsaved edits";
        var stop = Small("■ 停 Stop", () => EndReplay(true));
        stop.TooltipText = "Back to the key (Esc)";
        var title = new Label { Text = "回放", VerticalAlignment = VerticalAlignment.Center };
        box.AddChild(Row(title, _replayList, _playButton, stop));

        var speeds = new ButtonGroup();
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = "速度", VerticalAlignment = VerticalAlignment.Center });
        for (int i = 0; i < ReplaySpeeds.Length; i++)
        {
            int at = i;
            _speedButtons[i] = new Button { Text = ReplaySpeedTitles[i], ToggleMode = true, ButtonGroup = speeds, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(52, 0) };
            _speedButtons[i].TooltipText = i == 0 ? "Normal speed ([ and ] change it)" : $"Slow motion: {ReplaySpeedTitles[i]} speed ([ and ] change it)";
            _speedButtons[i].Pressed += () => SetSpeed(at);
            row.AddChild(_speedButtons[i]);
        }
        _speedButtons[0].SetPressedNoSignal(true);
        _loopButton = new Button { Text = "循环 Loop", ToggleMode = true, ButtonPressed = true, FocusMode = Control.FocusModeEnum.None, TooltipText = "Play it again and again (L)" };
        _loopButton.Toggled += on => _replayLoop = on;
        _foeButton = new Button { Text = "对手 Opponent", ToggleMode = true, FocusMode = Control.FocusModeEnum.None, TooltipText = "Show the opponent as a stick figure (O)" };
        _foeButton.Toggled += on =>
        {
            _showFoe = on;
            if (on && Replaying) SideView();
            if (Replaying) ShowReplayFrame();
        };
        row.AddChild(_loopButton);
        row.AddChild(_foeButton);
        box.AddChild(row);

        _replayBar = new HSlider { MinValue = 0, MaxValue = 1, Step = 1, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(300, 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _replayBar.TooltipText = "Drag to any frame (, and . step one frame)";
        _replayBar.ValueChanged += v =>
        {
            if (!Replaying) return;
            _replayPlaying = false;
            _replayAt = (float)v;
            ShowReplayFrame();
        };
        _replayFrameLabel = Text("", 120);
        _replayFrameLabel.HorizontalAlignment = HorizontalAlignment.Right;
        box.AddChild(Row(_replayBar, _replayFrameLabel));
        SyncReplayBar();
    }

    // ---------------------------------------------------------------- playing

    /// <summary>The move the key on show belongs to, as a replay starts it (its string's first hit), or the list's choice.</summary>
    private Technique? MoveOfKey()
    {
        var first = MoveReplay.StringStart(_techniques, MoveOf(_edit.Pose));
        if (first != null) return first;
        int i = _replayList.Selected;
        return i >= 0 && i < _replayMoves.Count ? _replayMoves[i] : null;
    }

    private void TogglePlay()
    {
        if (!Replaying)
        {
            StartReplay(MoveOfKey());
            return;
        }
        if (!_replayPlaying && _replayAt >= _replay!.Count - 1) _replayAt = 0;
        _replayPlaying = !_replayPlaying;
        _replayHeld = 0;
        SyncReplayBar();
    }

    /// <summary>Records <paramref name="move"/> with the sheets as edited now and plays it from the start in the body view.</summary>
    private void StartReplay(Technique? move)
    {
        if (_model == null || move == null || _rules == null)
        {
            Status(move == null ? "This key isn't part of a move: pick one in the replay list." : "Replay needs the rules.", true);
            return;
        }
        var sheet = EditedSheet();
        var frames = MoveReplay.Record(_rules, _techniques, move, sheet);
        if (frames.Count == 0)
        {
            Status($"{move.Name}: nothing to replay.", true);
            return;
        }
        _replay = frames;
        _replayMove = move;
        _replayAt = 0;
        _replayShownAt = -10;
        _replayHeld = 0;
        _replayPlaying = true;
        _handView = false;
        _faceView = false;
        _snapFrames = 2;
        _frameIn = 0;
        if (!_foeButton.ButtonPressed && move.IsGrab) _foeButton.ButtonPressed = true;
        if (_showFoe) SideView();
        int at = _replayMoves.IndexOf(move);
        if (at >= 0 && _replayList.Selected != at) _replayList.Select(at);
        Engine.TimeScale = ReplaySpeeds[_speed];
        int edited = _edits.Values.Count(e => e.Edited);
        Status($"Replay: {move.Name}, {frames.Count} frames ({frames.Count / 60f:0.0} s at full speed)"
            + (edited > 0 ? $", with your {edited} unsaved hand edit(s)." : "."));
        SyncReplayBar();
        ShowReplayFrame();
    }

    /// <summary>Ends the replay: time back to normal, the figure back where it stands, and (with <paramref name="show"/>) the key again.</summary>
    private void EndReplay(bool show)
    {
        if (!Replaying) return;
        _replay = null;
        _replayPlaying = false;
        Engine.TimeScale = 1;
        _body.Transform = Transform3D.Identity;
        _foeBody.Visible = false;
        _snapFrames = 2;
        SyncReplayBar();
        if (show) Refresh();
        _model?.ResetSprings();
    }

    private void SetSpeed(int index)
    {
        _speed = Mathf.Clamp(index, 0, ReplaySpeeds.Length - 1);
        for (int i = 0; i < _speedButtons.Length; i++) _speedButtons[i].SetPressedNoSignal(i == _speed);
        if (Replaying) Engine.TimeScale = ReplaySpeeds[_speed];
        SyncReplayBar();
    }

    private void StepFrame(int by)
    {
        if (!Replaying)
        {
            StartReplay(MoveOfKey());
            if (!Replaying) return;
        }
        _replayPlaying = false;
        _replayAt = Mathf.Clamp(Mathf.Round(_replayAt) + by, 0, _replay!.Count - 1);
        ShowReplayFrame();
        SyncReplayBar();
    }

    /// <summary>Moves the replay on by this frame's (scaled) time and shows where it is.</summary>
    private void UpdateReplay(double delta)
    {
        if (!Replaying || !_replayPlaying) return;
        int last = _replay!.Count - 1;
        if (_replayAt >= last)
        {
            _replayHeld += RealDelta(delta);
            if (_replayHeld < ReplayEndHold) return;
            if (!_replayLoop)
            {
                _replayPlaying = false;
                SyncReplayBar();
                return;
            }
            _replayAt = 0;
            _replayHeld = 0;
        }
        else
        {
            // delta is already slowed by Engine.TimeScale: 60 ticks a second of game time
            _replayAt = Mathf.Min(last, _replayAt + (float)delta * 60f);
        }
        ShowReplayFrame();
    }

    /// <summary>Shows the replay at <see cref="_replayAt"/>, blending between ticks so slow motion stays smooth.</summary>
    private void ShowReplayFrame()
    {
        if (!Replaying) return;
        var frames = _replay!;
        int i = Mathf.Clamp((int)_replayAt, 0, frames.Count - 1);
        int j = System.Math.Min(i + 1, frames.Count - 1);
        float t = Mathf.Clamp(_replayAt - i, 0, 1);
        var a = frames[i];
        var b = frames[j];
        var pose = Pose.Blend(a.Pose, b.Pose, (int)(t * 1000));
        // The opponent is always placed (hidden unless shown): the hero's head lock looks at its head.
        _foeBody.Visible = _showFoe;
        _foeBody.Transform = Place(a.FoeForwardCm, a.FoeSideCm, a.FoeUpCm, a.FoeFacingForward, a.FoeFacingSide, b.FoeForwardCm, b.FoeSideCm, b.FoeUpCm, t);
        _foeBody.Apply(Pose.Blend(a.FoePose, b.FoePose, (int)(t * 1000)), a.FoePlantFeet, a.FoeRestOnFloor);
        _body.Transform = Place(a.ForwardCm, a.SideCm, a.UpCm, a.FacingForward, a.FacingSide, b.ForwardCm, b.SideCm, b.UpCm, t);
        _body.Apply(pose, a.PlantFeet, a.RestOnFloor, _foeBody.HeadCentre, _noHeadLock ? 0 : (int)Mathf.Lerp(a.HeadLock, b.HeadLock, t));
        // A jump (the start, a loop back, the slider, a step back): the cloth starts afresh instead of whipping across it.
        if (System.Math.Abs(_replayAt - _replayShownAt) > 1.5f) _model?.ResetSprings();
        _replayShownAt = _replayAt;
        _replayBar.SetValueNoSignal(_replayAt);
        int moveEnd = frames.FindIndex(f => f.Label.StartsWith("done"));
        moveEnd = moveEnd < 0 ? frames.Count : moveEnd;
        _replayFrameLabel.Text = i < moveEnd ? $"{i + 1}/{moveEnd}" : $"after ({i + 1}/{frames.Count})";
        _heading.Text = $"回放 Replay · {_replayMove!.Name} · {ReplaySpeedTitles[_speed]} · frame {i + 1} (the move is {moveEnd} frames; the rest is the replay's own)"
            + (_replayPlaying ? "" : " · paused") + (a.HeadLock > 0 ? $" · head on opponent {_body.HeadTurnDegrees:0}°" : "");
        _heading.AddThemeColorOverride("font_color", a.Active ? new Color(1f, 0.35f, 0.3f) : new Color(0.75f, 0.85f, 1f));
        _numbers.Text = a.Label;
    }

    /// <summary>
    /// What the body view looks at: the figure's middle, or with the opponent shown in a replay, the middle between the two,
    /// so both stay in shot.
    /// </summary>
    private Vector3 BodyFocus()
    {
        var mine = _body.GlobalPosition + new Vector3(0, 0.95f, 0);
        if (!Replaying || !_showFoe) return mine;
        return (mine + _foeBody.GlobalPosition + new Vector3(0, 0.95f, 0)) / 2;
    }

    /// <summary>With the opponent shown, the camera goes to the fighters' side (the hero's right), far enough back for both.</summary>
    private void SideView()
    {
        _frameIn = 0;          // a pending "frame the hand" mustn't turn the camera back
        _yaw = 90;
        _pitch = 8;
        _bodyDistance = Mathf.Max(_bodyDistance, 4.2f);
        _snapFrames = 2;
    }

    /// <summary>
    /// Where a recorded fighter stands, as a transform in the studio (the fighter starts at the origin facing -Z; forward is
    /// -Z, its right +X), between two ticks' places.
    /// </summary>
    private static Transform3D Place(int forward, int side, int up, int faceForward, int faceSide, int forward2, int side2, int up2, float t)
    {
        float f = Mathf.Lerp(forward, forward2, t), s = Mathf.Lerp(side, side2, t), u = Mathf.Lerp(up, up2, t);
        // A floor direction (forward, side) becomes (side, 0, -forward); the figure's -Z turned by yaw θ is (-sin θ, 0, -cos θ).
        float yaw = Mathf.Atan2(-faceSide, faceForward);
        return new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(s / 100f, u / 100f, -f / 100f));
    }

    private void SyncReplayBar()
    {
        if (_playButton == null) return;
        _playButton.Text = Replaying && _replayPlaying ? "⏸ 暂停 Pause" : "▶ 回放 Replay";
        _replayBar.Editable = Replaying;
        _replayBar.MaxValue = Replaying ? System.Math.Max(1, _replay!.Count - 1) : 1;
        if (!Replaying) _replayFrameLabel.Text = "";
        if (Replaying) ShowReplayFrame();
    }

    // ---------------------------------------------------------------- feet and the floor (script: floorcheck)

    /// <summary>
    /// Prints how far the model's lowest sole goes under the floor, with the feet fix off and on (FighterModel.KeepFeetOnFloor):
    /// every key as the studio shows it, then every frame of every move as the replay plays it. Look only; changes nothing.
    /// </summary>
    private void FloorCheck()
    {
        if (_model == null || _rules == null) return;
        bool was = FighterModel.KeepFeetOnFloor;
        float Measure(System.Action show, bool fix)
        {
            FighterModel.KeepFeetOnFloor = fix;
            show();
            return _model.SoleHeight;
        }
        var keys = new List<(string name, float before, float after)>();
        foreach (var key in _keys)
        {
            var pose = _poses.Find(key)!;
            bool plant = key != "down";
            keys.Add((key, Measure(() => _body.Apply(pose, plant), false), Measure(() => _body.Apply(pose, plant), true)));
        }
        GD.Print($"floorcheck keys: {keys.Count}; under the floor by more than 1 cm: before {keys.Count(k => k.before < -0.01f)}, after {keys.Count(k => k.after < -0.01f)}; "
            + $"standing keys floating over 1 cm after: {keys.Count(k => k.name != "down" && k.after > 0.01f)}");
        foreach (var k in keys.OrderBy(k => k.before).Take(15))
            GD.Print($"floorcheck key {k.name}: lowest sole {k.before * 100:0.0} cm before, {k.after * 100:0.0} cm after");
        var sheet = EditedSheet();
        foreach (var move in _replayMoves)
        {
            var frames = MoveReplay.Record(_rules, _techniques, move, sheet, 0);
            float worstBefore = 0, worstAfter = 0;
            string at = "";
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                void Show()
                {
                    _body.Transform = Place(f.ForwardCm, f.SideCm, f.UpCm, f.FacingForward, f.FacingSide, f.ForwardCm, f.SideCm, f.UpCm, 0);
                    _body.Apply(f.Pose, f.PlantFeet, f.RestOnFloor);
                }
                float before = Measure(Show, false), after = Measure(Show, true);
                if (before < worstBefore) { worstBefore = before; at = $"frame {i + 1} ({f.Label.Split('\n')[0]})"; }
                worstAfter = Mathf.Min(worstAfter, after);
            }
            GD.Print($"floorcheck move {move.Id}: deepest {worstBefore * 100:0.0} cm before at {at}, {worstAfter * 100:0.0} cm after");
        }
        FighterModel.KeepFeetOnFloor = was;
        _body.Transform = Transform3D.Identity;
        Refresh();
    }

    /// <summary>
    /// Prints every key and every replay frame whose stick figure changes with the raised-foot rule (Mannequin.HangRaisedFoot):
    /// how far its hips and feet move, so the rule touches only what it should. Look only; changes nothing.
    /// </summary>
    private void LevelCheck()
    {
        bool was = Mannequin.HangRaisedFoot;
        (float hips, float right, float left) Measure(System.Action show, bool on)
        {
            Mannequin.HangRaisedFoot = on;
            show();
            return _body.Heights;
        }
        float Diff((float hips, float right, float left) a, (float hips, float right, float left) b) =>
            Mathf.Max(Mathf.Abs(a.hips - b.hips), Mathf.Max(Mathf.Abs(a.right - b.right), Mathf.Abs(a.left - b.left)));
        int keysChanged = 0;
        foreach (var key in _keys)
        {
            var pose = _poses.Find(key)!;
            bool plant = key != "down";
            var off = Measure(() => _body.Apply(pose, plant), false);
            var on = Measure(() => _body.Apply(pose, plant), true);
            if (Diff(off, on) <= 0.01f) continue;
            keysChanged++;
            GD.Print($"levelcheck key {key}: hips {off.hips * 100:0} -> {on.hips * 100:0} cm, feet r {off.right * 100:0} -> {on.right * 100:0}, l {off.left * 100:0} -> {on.left * 100:0}");
        }
        GD.Print($"levelcheck keys changed: {keysChanged} of {_keys.Count}");
        var sheet = EditedSheet();
        foreach (var move in _replayMoves)
        {
            var frames = MoveReplay.Record(_rules!, _techniques, move, sheet, 0);
            var changed = new List<string>();
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                var off = Measure(() => _body.Apply(f.Pose, f.PlantFeet, f.RestOnFloor), false);
                var on = Measure(() => _body.Apply(f.Pose, f.PlantFeet, f.RestOnFloor), true);
                if (Diff(off, on) > 0.01f) changed.Add($"{i + 1}: hips {off.hips * 100:0}->{on.hips * 100:0} r {off.right * 100:0}->{on.right * 100:0} l {off.left * 100:0}->{on.left * 100:0}");
            }
            if (changed.Count > 0) GD.Print($"levelcheck move {move.Id}: {changed.Count} frames: " + string.Join("; ", changed));
        }
        Mannequin.HangRaisedFoot = was;
        Refresh();
    }

    // ---------------------------------------------------------------- the sheet with the studio's edits

    /// <summary>The pose sheet with every unsaved hand, wrist, arm and elbow edit of the studio put in (the sheet itself if none).</summary>
    private PoseSheet EditedSheet()
    {
        var edited = new Dictionary<string, Pose>();
        foreach (var e in _edits.Values.Where(e => e.Edited))
        {
            var pose = edited.TryGetValue(e.Pose, out var p) ? p : _poses.Find(e.Pose);
            if (pose != null) edited[e.Pose] = WithEdit(pose, e);
        }
        return edited.Count == 0 ? _poses : new PoseSheet(_poses.Names.Select(n => edited.TryGetValue(n, out var p) ? p : _poses.Find(n)!));
    }
}
