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
/// GIFs. A film's name: strike_place, and _ink (the page held inverted); a part of a name films all it is in.
/// "--ink-shots &lt;folder&gt; repeat" lands one move on the training dummy over and over instead: every hit must show as much ink as the first.
/// A developer tool.
/// </summary>
public partial class InkShots : Node
{
    private static readonly (string Name, Slot Slot, string Foe, bool FoeStrikes)[] Strikes =
    {
        ("light", Slot.Square, "novice", false), ("medium", Slot.Circle, "novice", false), ("heavy", Slot.Triangle, "novice", false),
        ("monk", Slot.Triangle, "monk", false), ("struck", Slot.Square, "monk", true), ("dummy", Slot.Square, "dummy", false),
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
        var films = new List<(string name, int strike, bool behind, bool ink)>();
        for (int s = 0; s < Strikes.Length; s++)
            foreach (bool behind in new[] { true, false })
                foreach (var tail in new[] { "", "_ink" })
                    films.Add(($"{Strikes[s].Name}_{(behind ? "behind" : "front")}{tail}", s, behind, tail == "_ink"));
        if (_only.Contains("repeat"))
        {
            GetTree().Quit(await Repeat() ? 0 : 1);
            return;
        }
        bool ok = true;
        foreach (var film in films.Where(f => _only.Length == 0 || _only.Contains(f.name))) ok &= await Film(film.name, Strikes[film.strike], film.behind, film.ink);
        GetTree().Quit(ok ? 0 : 1);
    }

    private async Task<bool> Film(string name, (string Name, Slot Slot, string Foe, bool FoeStrikes) strike, bool behind, bool ink)
    {
        var arena = _makeArena();
        var press = FightShots.WalkInAndPress(strike.Slot);
        bool pressed = false;
        arena.Script = !strike.FoeStrikes ? press : d =>
        {
            if (d.DistanceCm > 105) return new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None);
            if (pressed || !d.Two.CanAct) return ShotInput.None;
            pressed = true;
            return new ShotInput(SlotInput.None, MoveInput.None, SlotInput.Press(strike.Slot), MoveInput.None);
        };
        _view.AddChild(arena);
        arena.ReduceFlashing = false;
        arena.ShotPractice(strike.Foe);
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
