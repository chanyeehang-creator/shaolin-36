using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The ink marks filmed ("-- --ink-shots &lt;folder&gt; [films...]", with --fixed-fps 60): the real arena at 1920 x 1080 played up to a strike, then
/// every frame from its frozen one until the mark is gone, and what it covers of the screen. scripts/ink_strips.py makes the strips and
/// GIFs. A film's name: strike_place, and _ink (the page held inverted) or _side (seen from the side); a part of a name films all it is in.
/// "--ink-shots &lt;folder&gt; repeat" lands one move on the training dummy over and over instead: every hit must show as much ink as the first.
/// A developer tool.
/// </summary>
public partial class InkShots : Node
{
    // (Parry: you answer the foe's strike with 少林柔掌 this many frames before it lands; 0 = you take it.)
    private static readonly (string Name, Slot Slot, string Foe, bool FoeStrikes, int Parry)[] Strikes =
    {
        ("light", Slot.Square, "novice", false, 0), ("medium", Slot.Circle, "novice", false, 0), ("heavy", Slot.Triangle, "novice", false, 0),
        ("monk", Slot.Triangle, "monk", false, 0), ("struck", Slot.Square, "monk", true, 0), ("dummy", Slot.Square, "dummy", false, 0),
        ("poise", Slot.Square, "monk", false, 0), ("block", Slot.Square, "monk", true, 3), ("parry", Slot.Square, "monk", true, 6),
    };

    private const int TailFrames = 21;

    private readonly Func<Arena> _makeArena;
    private readonly string _folder;
    private readonly string[] _only;
    private SubViewport _view = null!;

    public InkShots(Func<Arena> makeArena, string folder, string[] only) => (_makeArena, _folder, _only) = (makeArena, folder, only);

    public override async void _Ready()
    {
        System.IO.Directory.CreateDirectory(_folder);
        AddChild(_view = new SubViewport { Size = new Vector2I(Brand.DesignWidth, Brand.DesignHeight), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always });
        var films = new List<(string name, int strike, bool behind, bool ink, bool side)>();
        for (int s = 0; s < Strikes.Length; s++)
            foreach (bool behind in new[] { true, false })
                foreach (var tail in new[] { "", "_ink", "_side" })
                    films.Add(($"{Strikes[s].Name}_{(behind ? "behind" : "front")}{tail}", s, behind, tail == "_ink", tail == "_side"));
        if (_only.Contains("repeat"))
        {
            GetTree().Quit(await Repeat() ? 0 : 1);
            return;
        }
        if (_only.Contains("miss"))
        {
            GetTree().Quit(await Miss(_only.Contains("side")) ? 0 : 1);
            return;
        }
        if (_only.Contains("moves"))
        {
            GetTree().Quit(await Moves(_only.Contains("side")) ? 0 : 1);
            return;
        }
        bool ok = true;
        foreach (var film in films.Where(f => _only.Length == 0 || _only.Contains(f.name))) ok &= await Film(film.name, Strikes[film.strike], film.behind, film.ink, film.side);
        GetTree().Quit(ok ? 0 : 1);
    }

    private async Task<bool> Film(string name, (string Name, Slot Slot, string Foe, bool FoeStrikes, int Parry) strike, bool behind, bool ink, bool side)
    {
        var arena = _makeArena();
        var press = FightShots.WalkInAndPress(strike.Slot);
        bool pressed = false;
        arena.Script = !strike.FoeStrikes ? press : d =>
        {
            if (d.DistanceCm > 105) return new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None);
            if (strike.Parry > 0 && d.Two.State == FighterState.Startup && d.Two.Technique!.StartupFrames - d.Two.MoveFrame == strike.Parry)
                return new ShotInput(SlotInput.Press(Slot.L1), MoveInput.None, SlotInput.None, MoveInput.None);
            if (pressed || !d.Two.CanAct) return ShotInput.None;
            pressed = true;
            return new ShotInput(SlotInput.None, MoveInput.None, SlotInput.Press(strike.Slot), MoveInput.None);
        };
        _view.AddChild(arena);
        arena.ReduceFlashing = false;
        arena.ShotSideOn = side;
        arena.ShotPractice(strike.Foe, strike.Parry > 0 ? (Slot.L1, "timed_parry") : null);
        arena.ShotGlyphs ??= GlyphSet.Keyboard;
        arena.ShotInkHeld = ink;
        var marks = arena.ShotMarks!;
        marks.Behind = behind;
        bool hit = false;
        string was = "";
        arena.Ticked = () =>
        {
            if (hit || arena.ShotClock.Cues.Count == 0) return;
            hit = true;
            was = arena.ShotClock.Cues[0].Event.ToString();
        };
        for (int i = 0; i < 600 && !hit; i++) await Frames(1);
        if (!hit)
        {
            GD.PushError($"ink-shots: {name}: no strike landed");
            arena.QueueFree();
            await Frames(1);
            return false;
        }
        var shots = new List<Image> { Grab() };
        double covered = await Covers(arena);
        int frozen = arena.ShotClock.FrozenFor;
        for (int i = 0; i < frozen + TailFrames; i++)
        {
            await Frames(1);
            shots.Add(Grab());
        }
        var folder = System.IO.Path.Combine(_folder, name);
        System.IO.Directory.CreateDirectory(folder);
        await Task.Run(() => Parallel.For(0, shots.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => shots[i].SavePng(System.IO.Path.Combine(folder, $"{i:00}.png"))));
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "film.json"), $"{{\"event\": \"{was}\", \"frozen\": {frozen}, \"covered\": {covered.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}");
        GD.Print($"ink-shots: {name}: {was}, {frozen} frozen frames, {covered:0.00}% of the screen");
        arena.QueueFree();
        await Frames(2);
        return true;
    }

    /// <summary>How much of the screen the ink covers now, in percent: this frame against the same one without it.</summary>
    private async Task<double> Covers(Arena arena)
    {
        arena.HoldStill = true;
        Engine.TimeScale = 0;
        await Frames(2);
        var with = Grab();
        arena.ShotMarks!.Layers = 0;
        await Frames(2);
        double covered = Differs(with, Grab());
        arena.ShotMarks.Layers = 1;
        await Frames(1);
        Engine.TimeScale = 1;
        arena.HoldStill = false;
        return covered;
    }

    /// <summary>("moves" [side] [techniques]) Every medium and heavy strike you can start with, and its string: one picture of each on its first hit frame, with its trail.</summary>
    private async Task<bool> Moves(bool side)
    {
        foreach (var (slot, id) in new[] { (Slot.Square, "luohan_quan_1"), (Slot.Square, "huxing_quan_1"), (Slot.Square, "hexing_quan_1"), (Slot.Square, "saotang_tui_1"),
            (Slot.Circle, "fengxue"), (Slot.Triangle, "tiesha_zhang") })
        {
            if (_only.Any(o => o.Contains('_') || o == "fengxue") && !_only.Contains(id)) continue;   // (named: only those)
            var arena = _makeArena();
            // (鹤形拳 opens with a stance that reaches nobody)
            arena.Script = d => d.DistanceCm > Math.Max(d.One.Loadout[slot]!.ReachCm, 110) - 15 && d.One.CanAct
                ? new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None)
                : d.Tick % 6 == 0 ? new ShotInput(SlotInput.Press(slot), MoveInput.None, SlotInput.None, MoveInput.None) : ShotInput.None;
            _view.AddChild(arena);
            arena.ShotSideOn = side;
            arena.ShotPractice("dummy", (slot, id));
            var seen = new HashSet<string>();
            for (int i = 0; i < 420; i++)
            {
                await Frames(1);
                var you = arena.ShotDuel.One;
                if (you.State != FighterState.Active || you.Technique is not { } move || !seen.Add(move.Id)) continue;
                var file = System.IO.Path.Combine(_folder, $"move_{move.Id}{(side ? "_side" : "")}");
                Grab().SavePng(file + ".png");
                // And the trail by itself, without the splash.
                arena.HoldStill = true;
                arena.ShotMarks!.Layers = 0;
                await Frames(2);
                Grab().SavePng(file + "_trail.png");
                arena.ShotMarks.Layers = 1;
                arena.HoldStill = false;
                GD.Print($"ink-shots: {move.Id} ({move.Weight})");
            }
            arena.QueueFree();
            await Frames(2);
        }
        return true;
    }

    /// <summary>("miss" [side]) A medium and a heavy strike out of reach: a film of each from two frames before its hit frames.</summary>
    private async Task<bool> Miss(bool side)
    {
        foreach (var (slot, what) in new[] { (Slot.Circle, "medium"), (Slot.Triangle, "heavy") })
        {
            var arena = _makeArena();
            arena.Script = d => d.Tick == 60 ? new ShotInput(SlotInput.Press(slot), MoveInput.None, SlotInput.None, MoveInput.None) : ShotInput.None;
            _view.AddChild(arena);
            arena.ShotSideOn = side;
            arena.ShotPractice("dummy");
            arena.ShotStand((-150, 0), (150, 0));
            var shots = new List<Image>();
            for (int i = 0; i < 240 && shots.Count < 26; i++)
            {
                await Frames(1);
                var you = arena.ShotDuel.One;
                if (shots.Count > 0 || you.State == FighterState.Startup && you.Technique!.StartupFrames - you.MoveFrame <= 2) shots.Add(Grab());
            }
            var folder = System.IO.Path.Combine(_folder, $"miss_{what}{(side ? "_side" : "")}");
            System.IO.Directory.CreateDirectory(folder);
            for (int i = 0; i < shots.Count; i++) shots[i].SavePng(System.IO.Path.Combine(folder, $"{i:00}.png"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "film.json"), "{\"event\": \"Miss\", \"frozen\": 0, \"covered\": 0}");
            GD.Print($"ink-shots: miss_{what}: {shots.Count} frames");
            arena.QueueFree();
            await Frames(2);
        }
        return true;
    }

    /// <summary>One move on the dummy, a dozen times: a finished mark must never show again under a new one.</summary>
    private async Task<bool> Repeat()
    {
        const Slot slot = Slot.Circle;
        const int hits = 12;
        var arena = _makeArena();
        arena.Script = d => d.DistanceCm > d.One.Loadout[slot]!.ReachCm - 15 && d.One.CanAct
            ? new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None)
            : d.Tick % 6 == 0 ? new ShotInput(SlotInput.Press(slot), MoveInput.None, SlotInput.None, MoveInput.None) : ShotInput.None;
        _view.AddChild(arena);
        arena.ShotPractice("dummy");
        FeelEvent? cue = null;
        arena.Ticked = () => { if (arena.ShotClock.Cues.Count > 0) cue = arena.ShotClock.Cues[0].Event; };
        var covered = new List<double>();
        for (int i = 0; i < 2400 && covered.Count < hits; i++)
        {
            await Frames(1);
            var e = cue;
            cue = null;
            if (e == FeelEvent.Hit) covered.Add(await Covers(arena));
        }
        // (each hit draws one of six pictures, partly behind the bodies: they differ a little)
        bool ok = covered.Count == hits && covered.Max() < covered.Min() * 1.5;
        GD.Print($"ink-shots: repeat: {string.Join(", ", covered.Select(c => c.ToString("0.00")))}% of the screen: {(ok ? "OK" : "FAILED")}");
        return ok;
    }

    private Image Grab()
    {
        var image = _view.GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8);
        return image;
    }

    private static double Differs(Image a, Image b)
    {
        byte[] x = a.GetData(), y = b.GetData();
        int n = 0;
        for (int i = 0; i + 2 < x.Length; i += 3)
            if (Math.Abs(x[i] - y[i]) > 40 || Math.Abs(x[i + 2] - y[i + 2]) > 40) n++;
        return n * 300.0 / x.Length;
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
}
