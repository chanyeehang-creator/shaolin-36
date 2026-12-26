using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core;
using Shaolin36.Core.Looks;

namespace Shaolin36.Game;

/// <summary>
/// Dramatic zoom studio (镜头工作室; Chan, 2026-12-26): the real arena plays a big moment (a perfect dodge, parry or clash, a stun
/// break, a defeat) over and over from one of its camera angles (shots.csv), or from a random one as the game would, and stops in the
/// angle to change it by mouse, keys or sliders. Save writes shots.csv, which the game picks from.
/// Run with "-- --camera-studio" (scripts\camera-studio.bat). "--do "cmd; cmd..."" runs commands first (moment, angle, foe, place, room,
/// set, play, random, stop, wait, shot, view, add, delete, undo, save, check, quit), for checks without a mouse.
/// </summary>
public partial class CameraStudio : Node
{
    private const int PanelWidth = 420, DesignWidth = 1920, DesignHeight = 1080;
    private const int StopAge = 6;          // the frame of the angle the studio stops on: the blow has met, the ink is out
    private const int AfterFrames = 45;     // the fight's own camera, before the moment plays again
    private const float SkipSpeed = 4;

    /// <summary>A moment and how it is staged: your move, the enemy's, how many ticks after yours theirs is pressed, how far apart.</summary>
    private sealed record Moment(CameraMoment Which, string Title, string Mine, string Theirs, int FoeAfter, int Apart);

    private static readonly Moment[] Moments =
    {
        new(CameraMoment.PerfectDodge, "完美闪避 Perfect dodge", "qinggong_dash", "luohan_quan_1", -8, 105),
        new(CameraMoment.PerfectParry, "完美格挡 Perfect parry", "timed_parry", "luohan_quan_1", -8, 105),
        new(CameraMoment.PerfectClash, "完美拼招 Perfect clash", "luohan_quan_1", "tiesha_zhang", -15, 105),
        new(CameraMoment.StunBreak, "破晕 Stun break", "luohan_quan_1", "", 0, 105),
        new(CameraMoment.Defeat, "击败敌人 Enemy beaten", "tiesha_zhang", "", 0, 105),
        new(CameraMoment.YourDefeat, "你被击败 You beaten", "", "luohan_quan_1", 0, 105),
    };

    private static readonly (string Id, string Title)[] Foes =
        { ("novice", "莽僧 Brawler"), ("thin", "鼠头僧 Rat"), ("monk", "巨僧 Brute"), ("skillful", "修行僧 Skilled monk"), ("master", "方丈 Boss") };

    private static readonly string[] Places = { "中间 Middle of the room", "敌人靠墙 Enemy against a wall", "你靠墙 You against a wall", "角落 In a corner", "随机 Random spot" };
    private static readonly (ChamberRoom.RoomKind Kind, string Title)[] Rooms =
    {
        (ChamberRoom.RoomKind.ScriptureHall, "藏经阁 Scripture hall"), (ChamberRoom.RoomKind.MoonGate, "月洞门 Moon gate"),
        (ChamberRoom.RoomKind.BuddhaHall, "佛殿 Buddha hall"), (ChamberRoom.RoomKind.Summit, "山顶 Summit"),
    };
    private static readonly int[] Offsets = { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6 };
    private static readonly string[] Letters = { "A", "B", "C", "D", "E", "F", "G", "H" };
    private static readonly (string Title, float Speed)[] Speeds = { ("1x", 1), ("1/2", 0.5f), ("1/4", 0.25f), ("0.1x", 0.1f) };

    private enum Playing { This, RandomAngle, RandomMoment }

    private readonly Func<Arena> _makeArena;
    private readonly CameraShotSheet _sheet;
    private readonly string _path;
    private readonly string? _script;
    private string _saved;
    private readonly Random _dice = new();

    private Arena _arena = null!;
    private SubViewport _view = null!;
    private int _moment, _foe = 2, _place, _room, _speed;
    private CameraShot _shot;
    private Playing _playing = Playing.This;
    private readonly Dictionary<(int Moment, int Foe, int Way), int> _timing = new();   // which offset brought the moment about
    private int _tries, _offset, _way, _sinceMoment = -1;
    private bool _held, _stopping, _stepping, _music, _closeWarned;

    private readonly List<(List<CameraShot> Shots, int Moment, int At)> _undo = new();
    private (int Control, ulong Msec) _lastEdit = (-1, 0);

    public CameraStudio(Func<Arena> makeArena, CameraShotSheet sheet, string path, string? script)
    {
        _makeArena = makeArena;
        _sheet = sheet;
        _path = ProjectSettings.GlobalizePath(path);
        _script = script;
        _saved = CameraShotCsv.Write("", sheet);
        foreach (var m in Moments)
            if (_sheet.For(m.Which).Count == 0) _sheet.All.Add(new CameraShot(m.Which, "新 New"));
        _shot = _sheet.For(Moments[0].Which)[0];
    }

    public CameraStudio() : this(() => new Arena(), new CameraShotSheet(Array.Empty<CameraShot>()), "", null) { }

    private bool Unsaved => CameraShotCsv.Write("", _sheet) != _saved;
    private List<CameraShot> Angles => _sheet.For(Moments[_moment].Which);

    public override void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
        DisplayServer.WindowSetTitle("Shaolin 36 · 镜头工作室 Dramatic Zoom Studio");
        GetTree().AutoAcceptQuit = false;
        BuildPanel();
        _view.AddChild(_arena = _makeArena());
        _arena.SetProcessInput(false);
        _arena.ReduceFlashing = false;
        _arena.DramaticCamera = _arena.BossCamera = true;
        _arena.ShotGlyphs = GlyphSet.Keyboard;
        _arena.Ticked = AfterTick;
        Stage();
        SyncPanel();
        if (_script != null) RunScript(_script);
    }

    // ---------------------------------------------------------------- the moment, staged

    /// <summary>The fight set up a second before the moment. Its script presses both sides' moves so that the moment comes about.</summary>
    private void Stage()
    {
        if (_tries == 0)
        {
            if (_playing == Playing.RandomMoment) _moment = _dice.Next(Moments.Length);
            if (_playing != Playing.This && !Angles.Contains(_shot)) _shot = Angles[0];
            _way = _dice.Next(4);
        }
        var m = Moments[_moment];
        if (m.Which != CameraMoment.PerfectDodge) _way = 0;
        _offset = _timing.TryGetValue((_moment, _foe, _way), out int known) ? known : Offsets[_tries];
        _sinceMoment = -1;
        SetHeld(false);

        const Slot slot = Slot.Triangle;
        var arena = _arena;
        arena.ShotFoeTier = Foes[_foe].Id == "skillful" ? "skillful" : null;
        arena.ShotPractice(Foes[_foe].Id, m.Mine == "" ? null : (slot, m.Mine), m.Theirs == "" ? null : (slot, m.Theirs));
        if (arena.ShotRoom != Rooms[_room].Kind) arena.ShotBuildRoom(Rooms[_room].Kind);
        var (you, foe) = Spots(m.Apart, arena.ShotDuel.ArenaWidthCm / 2);
        arena.ShotStand(you, foe);
        var (one, two) = (arena.ShotDuel.One, arena.ShotDuel.Two);
        if (m.Which == CameraMoment.StunBreak) two.TakeStunDamage(two.MaxStunGauge - 1);
        if (m.Which == CameraMoment.Defeat) two.TakeHit(two.Hp - 1, 0);
        if (m.Which == CameraMoment.YourDefeat) one.TakeHit(one.Hp - 1, 0);

        int gap = m.FoeAfter + _offset;
        int youAt = 40 + Math.Max(0, -gap), foeAt = 40 + Math.Max(0, gap);
        var way = m.Which != CameraMoment.PerfectDodge ? MoveInput.None
            : _way switch { 0 => MoveInput.WalkBack, 1 => MoveInput.WalkLeft, 2 => MoveInput.WalkRight, _ => MoveInput.None };
        arena.Script = d =>
        {
            bool press = m.Mine != "" && d.Tick == youAt;
            return new ShotInput(press ? SlotInput.Press(slot) : SlotInput.None, press ? way : MoveInput.None,
                m.Theirs != "" && d.Tick == foeAt ? SlotInput.Press(slot) : SlotInput.None, MoveInput.None);
        };
        arena.ShotForced = _playing == Playing.This || _stopping ? _shot : null;
        SyncSpeed();
    }

    private ((int, int) You, (int, int) Foe) Spots(int apart, int edge)
    {
        (int, int) At(double x, double z) => ((int)Math.Round(x), (int)Math.Round(z));
        switch (_place)
        {
            case 1: return (At(edge - 15 - apart, 0), At(edge - 15, 0));
            case 2: return (At(15 - edge, 0), At(15 - edge + apart, 0));
            case 3: return (At(edge - 20 - apart * 0.7, edge - 20 - apart * 0.7), At(edge - 20, edge - 20));
            case 4:
                double round = _dice.NextDouble() * Math.PI * 2, room = edge - 20 - apart / 2.0;
                double x = (_dice.NextDouble() * 2 - 1) * room, z = (_dice.NextDouble() * 2 - 1) * room;
                double dx = Math.Cos(round) * apart / 2, dz = Math.Sin(round) * apart / 2;
                return (At(x - dx, z - dz), At(x + dx, z + dz));
            default: return (At(-apart / 2, 0), At(apart - apart / 2, 0));
        }
    }

    /// <summary>After each physics frame of the arena: has the moment come, is it time to stop in its angle, or to play it again?</summary>
    private void AfterTick()
    {
        if (_stepping)
        {
            _stepping = false;
            SetHeld(true, full: false);
        }
        if (_held) return;
        if (_sinceMoment < 0)
        {
            if (_arena.ShotClock.Cues.Any(c => Came(c)))
            {
                _sinceMoment = 0;
                _timing[(_moment, _foe, _way)] = _offset;
                _tries = 0;
                if (_arena.ShotNow.Shot is { } picked && picked != _shot)
                {
                    _shot = picked;
                    SyncPanel();
                }
                SyncSpeed();
            }
            else if (_arena.ShotDuel.Tick > 130)
            {
                if (_timing.Remove((_moment, _foe, _way))) _tries = 0;   // (a timing that held no more)
                else _tries++;
                if (_tries >= Offsets.Length)
                {
                    Status($"{Moments[_moment].Title} doesn't come about against {Foes[_foe].Title}: try another enemy.", true);
                    _tries = 0;
                    _stopping = false;
                }
                Stage();
            }
            return;
        }
        _sinceMoment++;
        if (_stopping && _sinceMoment >= StopAge)
        {
            _stopping = false;
            SetHeld(true);
            SyncSpeed();
        }
        else if (_arena.ShotNow.Shot == null && _sinceMoment > AfterFrames + _shot.TotalFrames) Stage();
    }

    private bool Came(FeelCue cue) => Moments[_moment].Which switch
    {
        CameraMoment.PerfectDodge => cue.Event == FeelEvent.JustDodge && cue.Hit.Defender == Core.Combat.Side.One,
        CameraMoment.PerfectParry => cue.Event == FeelEvent.PerfectParry && cue.Hit.Defender == Core.Combat.Side.One,
        CameraMoment.PerfectClash => cue.Event == FeelEvent.PerfectClash,
        CameraMoment.StunBreak => cue.Event == FeelEvent.StunBreak,
        _ => cue.Event == FeelEvent.Ko,
    };

    // ---------------------------------------------------------------- play and stop

    /// <summary>Stops the fight where it is (or lets it go on). <paramref name="full"/>: with the angle at its full, to change it.</summary>
    private void SetHeld(bool held, bool full = true)
    {
        _held = held;
        _arena.HoldStill = held;
        _arena.ShotHeld = held && full && _arena.ShotNow.Shot != null;
        if (_playButton != null) _playButton.Text = held ? "▶ 播放 Play" : "❚❚ 暂停 Pause";
    }

    /// <summary>Skips to the moment at a quick pace, and plays it at the speed picked.</summary>
    private void SyncSpeed() => Engine.TimeScale = _stopping && _sinceMoment < 0 || _tries > 0 ? SkipSpeed : Speeds[_speed].Speed;

    private void Play(Playing how)
    {
        _playing = how;
        _stopping = false;
        _tries = 0;
        Stage();
        SyncPanel();
    }

    /// <summary>Stops in the angle, ready to be changed: here if the picture is in it now, else the moment is played up to it.</summary>
    private void StopInShot()
    {
        if (_arena.ShotNow.Shot == _shot && (_held || _sinceMoment >= StopAge && _arena.ShotNow.Age <= _shot[CameraShot.Hold]))
        {
            SetHeld(true);
            return;
        }
        if (_stopping) return;
        _stopping = true;
        _playing = Playing.This;
        _tries = 0;
        Stage();
        SyncPanel();
    }

    private void PlayPause()
    {
        if (_held) SetHeld(false);
        else SetHeld(true, full: false);
    }

    private void StepOne()
    {
        if (!_held) SetHeld(true, full: false);
        _stepping = true;
        _arena.ShotHeld = false;
        _arena.HoldStill = false;
        _held = false;
    }

    // ---------------------------------------------------------------- the angles

    private void PickMoment(int moment)
    {
        _moment = moment;
        _shot = Angles[0];
        Play(Playing.This);
    }

    private void PickAngle(CameraShot shot)
    {
        bool held = _held;
        _shot = shot;
        if (held && _arena.ShotNow.Shot != null)
        {
            _arena.ShotSwap(shot);
            _arena.ShotForced = shot;
            _playing = Playing.This;
            SetHeld(true);
            SyncPanel();
        }
        else Play(Playing.This);
    }

    private void Remember()
    {
        _undo.Add((_sheet.Copy().All, _moment, Math.Max(0, Angles.IndexOf(_shot))));
        if (_undo.Count > 200) _undo.RemoveAt(0);
        _closeWarned = false;
    }

    private void Set(int control, int value)
    {
        var c = CameraShot.Controls[control];
        value = Mathf.Clamp(value, c.Min, c.Max);
        if (_shot[control] == value) return;
        // One undo for a drag of one control.
        ulong now = Time.GetTicksMsec();
        if (_lastEdit.Control != control || now - _lastEdit.Msec > 700) Remember();
        _lastEdit = (control, now);
        _shot[control] = value;
        // Its timing is seen by playing it; anything else by stopping in it.
        bool timing = control is CameraShot.CutIn or CameraShot.Hold or CameraShot.Slow or CameraShot.EaseOut or CameraShot.Wobble or CameraShot.Rest or CameraShot.Push;
        if (!timing) StopInShot();
        SyncPanel();
    }

    private void Nudge(int control, int by) => Set(control, _shot[control] + by);

    /// <summary>Turn wraps round: past behind the enemy it comes up the other side.</summary>
    private void Orbit(int by)
    {
        int turn = _shot[CameraShot.Turn] + by;
        Set(CameraShot.Turn, turn > 180 ? turn - 360 : turn < -180 ? turn + 360 : turn);
    }

    private void AddAngle()
    {
        if (Angles.Count >= Letters.Length) { Status($"{Letters.Length} angles a moment are the most.", true); return; }
        Remember();
        string name = _shot.Name;
        for (int n = 2; Angles.Any(a => a.Name == name); n++) name = $"{_shot.Name} {n}";
        var copy = _shot.Copy(name);
        _sheet.All.Insert(_sheet.All.IndexOf(Angles[^1]) + 1, copy);
        PickAngle(copy);
        Status($"A copy of the angle: \"{name}\". Change it as you like.");
    }

    private void DeleteAngle()
    {
        if (Angles.Count == 1) { Status("A moment keeps at least one angle.", true); return; }
        Remember();
        int at = Angles.IndexOf(_shot);
        string was = _shot.Name;
        _sheet.All.Remove(_shot);
        PickAngle(Angles[Math.Min(at, Angles.Count - 1)]);
        Status($"\"{was}\" deleted (Ctrl+Z brings it back).");
    }

    private void Rename(string name)
    {
        name = name.Trim();
        if (name == _shot.Name) return;
        if (name.Length == 0 || Angles.Any(a => a != _shot && a.Name == name))
        {
            Status("Each angle of a moment needs a name of its own.", true);
            SyncPanel();
            return;
        }
        Remember();
        _shot.Name = name;
        SyncPanel();
    }

    private void TurnOn(bool on)
    {
        if (_shot.On == on) return;
        if (!on && Angles.Count(a => a.On) == 1) Status("That was the moment's last angle in use: the game keeps its usual camera for it now.");
        Remember();
        _shot.On = on;
        SyncPanel();
    }

    private void Undo()
    {
        if (_undo.Count == 0) { Status("Nothing to undo."); return; }
        var (shots, moment, at) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _lastEdit = (-1, 0);
        _sheet.All.Clear();
        _sheet.All.AddRange(shots);
        bool same = moment == _moment;
        _moment = moment;
        _shot = Angles[at];
        if (same) PickAngle(_shot);
        else Play(Playing.This);
        SyncPanel();
    }

    private void Save(string? path = null)
    {
        try
        {
            var text = CameraShotCsv.Write(System.IO.File.ReadAllText(_path), _sheet);
            var check = CameraShotCsv.Parse(text);
            if (!check.Ok) { Status("Not saved: " + check.Errors[0], true); return; }
            System.IO.File.WriteAllText(path ?? _path, text);
            _saved = CameraShotCsv.Write("", _sheet);
            Status($"Saved: {path ?? _path}");
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            Status($"Not saved (is shots.csv open in Excel?): {e.Message}", true);
        }
        SyncPanel();
    }

    // ---------------------------------------------------------------- mouse and keys

    private MouseButton _drag = MouseButton.None;
    private Vector2 _dragLeft;   // what of a drag is not a whole step yet

    private void OnView(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                int by = wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
                if (wheel.ShiftPressed) Nudge(CameraShot.Lens, by * 2);
                else Nudge(CameraShot.Distance, by * 10);
                break;
            case InputEventMouseButton mb:
                _drag = mb.Pressed ? mb.ButtonIndex : MouseButton.None;
                _dragLeft = Vector2.Zero;
                break;
            case InputEventMouseMotion mm when _drag is MouseButton.Left or MouseButton.Right:
                bool left = _drag == MouseButton.Left;
                _dragLeft += mm.Relative * (left ? new Vector2(0.3f, 0.6f) : new Vector2(0.4f, 0.4f));
                int x = (int)_dragLeft.X, y = (int)_dragLeft.Y;
                _dragLeft -= new Vector2(x, y);
                int side = _arena.ShotNow.Mirrored ? -1 : 1;
                if (x != 0) { if (left) Orbit(-x * side); else Nudge(CameraShot.Side, -x * side); }
                if (y != 0) Nudge(left ? CameraShot.Height : CameraShot.FocusHeight, y);
                break;
        }
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        bool once = !key.Echo;
        int many = key.ShiftPressed ? 5 : 1;
        switch (key.Keycode)
        {
            case Key.Space when once: PlayPause(); break;
            case Key.Period: StepOne(); break;
            case Key.F when once: StopInShot(); break;
            case Key.P when once: Play(Playing.This); break;
            case Key.R when once: Play(key.ShiftPressed ? Playing.RandomMoment : Playing.RandomAngle); break;
            case Key.H when once: _arena.ShotHud.Visible = !_arena.ShotHud.Visible; break;
            case Key.Up: Select(-1); break;
            case Key.Down: Select(1); break;
            case Key.Left: Nudge(_control, -CameraShot.Controls[_control].Step * many); break;
            case Key.Right: Nudge(_control, CameraShot.Controls[_control].Step * many); break;
            case Key.S when key.CtrlPressed && once: Save(); break;
            case Key.Z when key.CtrlPressed: Undo(); break;
            case Key.F12 when once: Screenshot(null, whole: true); break;
            case >= Key.Key1 and <= Key.Key8 when once:
                int at = (int)key.Keycode - (int)Key.Key1;
                if (at < Angles.Count) PickAngle(Angles[at]);
                break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        _arena.ShotNoMusic = !_music;
        var (shot, age, mirrored) = _arena.ShotNow;
        string where = shot == null ? _sinceMoment < 0 ? "before the moment" : "back to the fight's camera"
            : $"\"{shot.Name}\" · frame {age:0} of {shot.TotalFrames}" + (mirrored ? " · turned to the other side: a wall is in the way" : "");
        _now.Text = (_held ? _arena.ShotHeld ? "■ 停在镜头 stopped in the angle · " : "❚❚ paused · " : "") + where;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest) return;
        if (Unsaved && !_closeWarned)
        {
            _closeWarned = true;
            Status("There are changes not saved. Close again to quit without saving them.", true);
            return;
        }
        GetTree().Quit();
    }

    // ---------------------------------------------------------------- commands (--do), for checks without a mouse

    private async System.Threading.Tasks.Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async System.Threading.Tasks.Task<bool> Until(Func<bool> done, int most = 1500)
    {
        for (int i = 0; i < most && !done(); i++) await Frames(1);
        return done();
    }

    private async void Screenshot(string? path, bool whole)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (path == null)
        {
            var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "pose-shots", "camera-studio"));
            System.IO.Directory.CreateDirectory(folder);
            int n = 1;
            do path = System.IO.Path.Combine(folder, $"angle_{n++}.png");
            while (System.IO.File.Exists(path));
        }
        (whole ? GetViewport() : _view).GetTexture().GetImage().SavePng(path);
        Status($"Screenshot: {path}");
    }

    /// <summary>("check" [moment]) Every moment against every enemy: does it come about, and does an angle start with it?</summary>
    private async System.Threading.Tasks.Task<bool> Check(string only)
    {
        bool all = true;
        for (_moment = 0; _moment < Moments.Length; _moment++)
            for (_foe = only == "" || CameraShotSheet.NameOf(Moments[_moment].Which) == only ? 0 : Foes.Length; _foe < Foes.Length; _foe++)
            {
                _shot = Angles[0];
                _timing.Clear();
                Play(Playing.RandomAngle);
                bool came = await Until(() => _sinceMoment >= 0, 2500);
                bool angle = _arena.ShotNow.Shot != null;
                bool back = came && await Until(() => _arena.ShotNow.Shot == null || _sinceMoment < 0);
                bool ok = came && angle && back;
                all &= ok;
                GD.Print($"camera studio: {Moments[_moment].Title} against {Foes[_foe].Title}: {(ok ? $"OK ({_shot.Name}, timing {_offset:+0;-0;0})" : $"WRONG (came {came}, angle {angle}, back {back})")}");
            }
        _moment = 0;
        _foe = 2;
        return all;
    }

    private async void RunScript(string script)
    {
        await Frames(4);
        foreach (var raw in script.Split(';'))
        {
            var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            string Arg(int i) => i < parts.Length ? parts[i] : "";
            int Int(int i) => int.TryParse(Arg(i), out var v) ? v : 0;
            switch (parts[0])
            {
                case "moment": PickMoment(Array.FindIndex(Moments, m => CameraShotSheet.NameOf(m.Which) == Arg(1))); break;
                case "angle": PickAngle(Angles[Int(1) - 1]); break;
                case "foe": _foe = Array.FindIndex(Foes, f => f.Id == Arg(1)); Play(_playing); break;
                case "place": _place = Int(1); Play(_playing); break;
                case "room": _room = Int(1); Play(_playing); break;
                case "speed": _speed = Int(1); SyncSpeed(); break;
                case "set": Set(CameraShot.IndexOf(Arg(1)), Int(2)); break;
                case "play": Play(Playing.This); break;
                case "random": Play(Arg(1) == "moment" ? Playing.RandomMoment : Playing.RandomAngle); break;
                case "go": SetHeld(false); break;
                case "stop":
                    StopInShot();
                    if (!await Until(() => _held)) Status("never stopped in the angle", true);
                    break;
                case "came": if (!await Until(() => _sinceMoment >= Int(1))) Status("the moment never came", true); break;
                case "wait": await Frames(Int(1)); break;
                case "add": AddAngle(); break;
                case "delete": DeleteAngle(); break;
                case "undo": Undo(); break;
                case "save": Save(Arg(1) == "" ? null : Arg(1)); break;
                case "view": case "shot":
                    await Frames(3);
                    Screenshot(Arg(1), whole: parts[0] == "shot");
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    break;
                case "print": GD.Print(CameraShotCsv.Write("", _sheet)); break;
                case "check":
                    bool ok = await Check(Arg(1));
                    GD.Print("camera studio: check " + (ok ? "OK" : "FAILED"));
                    GetTree().Quit(ok ? 0 : 1);
                    return;
                case "quit": GetTree().Quit(); return;
                default: Status($"unknown command '{parts[0]}'", true); break;
            }
        }
    }
}
