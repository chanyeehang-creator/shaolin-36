using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Shaolin36.Core;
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
        if (_only.Contains("mix"))
        {
            GetTree().Quit(await Mixed(true) & await Mixed(false) ? 0 : 1);
            return;
        }
        if (_only.Contains("reel"))
        {
            GetTree().Quit(await Reeling() ? 0 : 1);
            return;
        }
        if (_only.Contains("after_hit"))
        {
            GetTree().Quit(await AfterHit("dizzy") & await AfterHit("tough") & await AfterHit("stand") & await AfterHit("walk") ? 0 : 1);
            return;
        }
        if (_only.Contains("stagger"))
        {
            // (one enemy at a time if named, so a few can be filmed side by side)
            var foes = new[] { "easy", "thin", "medium", "skillful", "boss" };
            bool all = true;
            foreach (var foe in foes.Where(f => !foes.Any(_only.Contains) || _only.Contains(f)))
                all &= await Staggered(foe, true) & await Staggered(foe, false);
            GetTree().Quit(all ? 0 : 1);
            return;
        }
        if (_only.Any(o => o.StartsWith("move:")))
        {
            foreach (var o in _only.Where(o => o.StartsWith("move:"))) await FilmMove(o.Substring(5));
            GetTree().Quit();
            return;
        }
        if (_only.Contains("last_block"))
        {
            GetTree().Quit(await LastBlock("timed_parry") & await LastBlock("yingqi_gong") ? 0 : 1);
            return;
        }
        if (_only.Contains("air"))
        {
            GetTree().Quit(await InTheAir() ? 0 : 1);
            return;
        }
        if (_only.Contains("events"))
        {
            GetTree().Quit(await Staged(_only.Contains("side"), _only.Contains("ink")) ? 0 : 1);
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
        arena.DramaticCamera = false;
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
        await Record(arena, name, was);
        return true;
    }

    /// <summary>Every frame from now until the mark is gone, and what it covers.</summary>
    private async Task Record(Arena arena, string name, string was, int tail = TailFrames)
    {
        var shots = new List<Image> { Grab() };
        double covered = await Covers(arena);
        int frozen = arena.ShotClock.FrozenFor;
        for (int i = 0; i < frozen + tail; i++)
        {
            await Frames(1);
            shots.Add(Grab());
        }
        var folder = System.IO.Path.Combine(_folder, name);
        System.IO.Directory.CreateDirectory(folder);
        await Task.Run(() => Parallel.For(0, shots.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => shots[i].SavePng(System.IO.Path.Combine(folder, $"{i:000}.png"))));
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "film.json"), $"{{\"event\": \"{was}\", \"frozen\": {frozen}, \"tail\": {tail}, \"covered\": {covered.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}");
        GD.Print($"ink-shots: {name}: {was}, {frozen} frozen frames, {covered:0.00}% of the screen");
        arena.QueueFree();
        await Frames(2);
    }

    /// <summary>
    /// ("events" [side] [ink] [names]) The clashes, the grab and the rest, staged: both stand still, press at a set tick, and if the
    /// event asked for doesn't come of it, the next timing is tried. (Yours: slot, move; the foe's; how long after yours the foe presses.)
    /// </summary>
    private static readonly (string Name, FeelEvent? Want, string Foe, string Mine, string Theirs, int FoeAfter, int Apart, int Qi)[] Events =
    {
        ("throw", FeelEvent.Throw, "novice", "qinna_shou", "", 0, 85, 0),
        ("land", null, "novice", "qinna_shou", "", 0, 85, 0),
        ("empowered", FeelEvent.EmpoweredHit, "novice", "tiesha_zhang", "", 0, 110, 100),
        ("clash_recoil", FeelEvent.ClashRecoil, "novice", "luohan_quan_1", "luohan_quan_1", 3, 105, 0),
        ("clash_break", FeelEvent.ClashBreak, "novice", "tiesha_zhang", "luohan_quan_1", 25, 105, 0),
        ("clash_lost", FeelEvent.ClashLost, "monk", "luohan_quan_1", "tiesha_zhang", -18, 105, 0),
        ("grab", FeelEvent.Grab, "novice", "qinna_shou", "", 0, 85, 0),
        ("grab_break", FeelEvent.GrabBreak, "novice", "qinna_shou", "qinna_shou", 0, 85, 0),
        ("grab_firm", FeelEvent.GrabBreak, "monk", "qinna_shou", "", 0, 85, 0),
        ("stun", FeelEvent.StunBreak, "novice", "luohan_quan_1", "", 0, 105, 0),
        ("ko", FeelEvent.Ko, "novice", "tiesha_zhang", "", 0, 105, 0),
        ("ko_you", FeelEvent.Ko, "monk", "", "luohan_quan_1", 0, 105, 0),
        ("perfect", FeelEvent.PerfectClash, "monk", "luohan_quan_1", "tiesha_zhang", -15, 105, 0),
        ("dodge", FeelEvent.JustDodge, "novice", "qinggong_dash", "luohan_quan_1", -8, 105, 0),
        ("dodge_back", FeelEvent.JustDodge, "novice", "qinggong_dash", "luohan_quan_1", -8, 105, 0),
        ("dodge_side", FeelEvent.JustDodge, "novice", "qinggong_dash", "luohan_quan_1", -8, 105, 0),
        ("wall", FeelEvent.Wall, "novice", "huxing_quan_1", "", 0, 105, 0),
        ("wall_you", FeelEvent.Wall, "monk", "", "huxing_quan_1", 0, 105, 0),
        ("near_back", FeelEvent.HeavyHit, "novice", "tiesha_zhang", "", 0, 100, 0),
        ("near_side", FeelEvent.HeavyHit, "novice", "tiesha_zhang", "", 0, 100, 0),
        ("near_corner", FeelEvent.HeavyHit, "novice", "tiesha_zhang", "", 0, 100, 0),
        ("stun_corner", FeelEvent.StunBreak, "novice", "luohan_quan_1", "", 0, 100, 0),
        ("energy", FeelEvent.EnergyCancel, "monk", "shihou_gong", "shihou_gong", 0, 190, 100),
    };

    /// <summary>("mix") 虎鹤双形 in the practice fight, both skills with no levels: two hits of one, then the other's button; a picture as each of its hits lands.</summary>
    private async Task<bool> Mixed(bool tigerFirst)
    {
        var arena = _makeArena();
        const Slot tiger = Slot.Square, crane = Slot.Triangle;
        var presses = tigerFirst ? new[] { tiger, tiger, crane } : new[] { crane, crane, tiger };   // (the crane's stance, its kick)
        int next = 0;
        string pressedIn = "", started = "";
        arena.Script = d =>
        {
            var one = d.One;
            string now = one.Technique?.Id ?? "";
            if (now != "" && !started.EndsWith(now + " ")) started += now + " ";
            bool press = next < presses.Length && d.Tick >= 40 && (next == 0 || (one.InChainWindow || one.IsHoldingReady) && now != pressedIn);
            if (!press) return new ShotInput(SlotInput.None, MoveInput.None, SlotInput.None, MoveInput.None);
            pressedIn = now;
            return new ShotInput(SlotInput.Press(presses[next++]), MoveInput.None, SlotInput.None, MoveInput.None);
        };
        _view.AddChild(arena);
        arena.ShotPractice("dummy", (tiger, "huxing_quan_1"));
        arena.ShotPractice("dummy", (crane, "hexing_quan_1"));
        arena.ShotStand((-55, 0), (55, 0));
        int landed = 0, taken = 0;
        arena.Ticked = () =>
        {
            foreach (var cue in arena.ShotClock.Cues)
                if (cue.Hit.Landed && cue.Hit.Technique.Id.StartsWith("huhe_")) landed++;
        };
        string folder = System.IO.Path.Combine(_folder, tigerFirst ? "mix_tiger" : "mix_crane");
        System.IO.Directory.CreateDirectory(folder);
        for (int i = 0; i < 400 && taken < 3; i++)
        {
            await Frames(1);
            if (landed > taken) Grab().SavePng(System.IO.Path.Combine(folder, $"{++taken}.png"));
        }
        GD.Print($"ink-shots: mix: {started}: {landed} of the finisher's 3 hits landed");
        arena.QueueFree();
        await Frames(2);
        return landed == 3;
    }

    /// <summary>("reel") The hit reactions as a fight shows them: strikes at every height and weight on the practice dummy, a picture a few frames after each lands.</summary>
    private async Task<bool> Reeling()
    {
        bool all = true;
        string folder = System.IO.Path.Combine(_folder, "reel");
        System.IO.Directory.CreateDirectory(folder);
        foreach (string id in new[] { "luohan_quan_1", "tiesha_zhang", "fengxue", "huxing_quan_1", "saotang_tui_1", "hexing_quan_1" })
        {
            var arena = _makeArena();
            arena.Script = d => new ShotInput(d.Tick >= 30 && d.Tick % 14 == 0 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, MoveInput.None, SlotInput.None, MoveInput.None);
            _view.AddChild(arena);
            arena.ShotFoeTier = "medium";
            arena.ShotPractice("dummy", (Slot.Triangle, id));
            arena.ShotStand((-52, 0), (52, 0));
            int landed = 0, taken = 0, wait = 0;
            for (int i = 0; i < 260; i++)
            {
                await Frames(1);
                var hits = arena.ShotDuel.Hits;
                if (hits.Count > landed) { landed = hits.Count; wait = 5; }
                else if (wait > 0 && --wait == 0 && taken < 4)
                {
                    var two = arena.ShotDuel.Two;
                    Grab().SavePng(System.IO.Path.Combine(folder, $"{id}_{++taken}.{two.LastHitHeight}.{two.LastHitWeight}.{two.LastHitSide}.png"));
                }
            }
            all &= taken > 0;
            GD.Print($"ink-shots: reel: {id}: {landed} hit(s), {taken} picture(s)");
            arena.QueueFree();
            await Frames(2);
        }
        return all;
    }

    /// <summary>
    /// ("after_hit") What follows a hit: the arms easing back into the stance standing still or walking off at once, and a broken
    /// stun gauge's dizzy with a second blow landing in it, on an enemy with poise left too ("tough"): a picture every 4th frame from the first hit.
    /// </summary>
    private async Task<bool> AfterHit(string what)
    {
        var arena = _makeArena();
        arena.Script = d => new ShotInput(d.Tick == 30 || (what is "dizzy" or "tough") && d.Tick == 150 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, MoveInput.None,
            SlotInput.None, what == "walk" && d.Hits.Count > 0 ? MoveInput.WalkBack : MoveInput.None);
        _view.AddChild(arena);
        arena.ShotFoeTier = "medium";
        arena.ShotSideOn = true;
        arena.ShotPractice("dummy", (Slot.Triangle, "luohan_quan_4"));
        arena.ShotStand((-50, 0), (50, 0));
        if (what == "tough") arena.ShotDuel.Two.SetPoise(50, 30);
        if (what is "dizzy" or "tough") arena.ShotDuel.Two.TakeStunDamage(arena.ShotDuel.Two.MaxStunGauge - 1);
        for (int i = 0; i < 120 && arena.ShotDuel.Hits.Count == 0; i++) await Frames(1);
        bool hit = arena.ShotDuel.Hits.Count > 0;
        string folder = System.IO.Path.Combine(_folder, "after_hit_" + what);
        System.IO.Directory.CreateDirectory(folder);
        for (int i = 0; hit && i < (what is "dizzy" or "tough" ? 280 : 100); i++)
        {
            if (i % 4 == 0) Grab().SavePng(System.IO.Path.Combine(folder, $"{i:000}.{arena.ShotDuel.Two.State}.png"));
            await Frames(1);
        }
        GD.Print($"ink-shots: after_hit: {what}: {arena.ShotDuel.Hits.Count} hit(s)");
        arena.QueueFree();
        await Frames(2);
        return hit;
    }

    /// <summary>("move:&lt;id&gt;") One move of yours (an enemy's own: npc_) from the side, a picture every 3rd frame: where it moves and where it stands (Chan, 2026-12-26).</summary>
    private async Task FilmMove(string id)
    {
        var arena = _makeArena();
        bool theirs = id.StartsWith("npc_");
        var press = SlotInput.Press(Slot.Triangle);
        arena.Script = d => new ShotInput(!theirs && d.Tick == 20 ? press : SlotInput.None, MoveInput.None, theirs && d.Tick == 20 ? press : SlotInput.None, MoveInput.None);
        _view.AddChild(arena);
        arena.ShotSideOn = true;
        arena.ShotPractice("dummy", theirs ? null : (Slot.Triangle, id), theirs ? (Slot.Triangle, id) : null);
        arena.ShotStand((-80, 0), (80, 0));
        var me = arena.ShotDuel[theirs ? Side.Two : Side.One];
        for (int i = 0; i < 60 && !me.State.IsInMove(); i++) await Frames(1);
        string folder = System.IO.Path.Combine(_folder, "move_" + id);
        System.IO.Directory.CreateDirectory(folder);
        int shown = 0;
        for (int i = 0; i < 160 && me.State.IsInMove(); i++)
        {
            if (me.MoveFrame >= shown)
            {
                Grab().SavePng(System.IO.Path.Combine(folder, $"{me.MoveFrame:000}.{me.State}.{me.Position.X / FloorPoint.UnitsPerCm}.png"));
                shown = me.MoveFrame + 3;
            }
            await Frames(1);
        }
        GD.Print($"ink-shots: move: {id}: {arena.ShotDuel.Hits.Count} hit(s)");
        arena.QueueFree();
        await Frames(2);
    }

    /// <summary>
    /// ("stagger" [foe]) A foe's own stance and look, perfectly parried or perfectly clashed (Chan, 2026-12-26), from the side: a picture every
    /// 4th frame from the moment until it stands in its stance again.
    /// </summary>
    private async Task<bool> Staggered(string foe, bool parried)
    {
        string mine = parried ? "timed_parry" : "luohan_quan_1", theirs = parried ? "luohan_quan_1" : "tiesha_zhang", what = (parried ? "parried_" : "clashed_") + foe;
        for (int press = parried ? 0 : 10; press < 30; press++)
        {
            var arena = _makeArena();
            int at = 34 + press;
            arena.Script = d => new ShotInput(d.Tick == at ? SlotInput.Press(Slot.Triangle) : SlotInput.None, MoveInput.None,
                d.Tick == 30 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, MoveInput.None);
            _view.AddChild(arena);
            arena.ShotFoeTier = foe;
            arena.ShotSideOn = true;
            arena.ShotPractice("dummy", (Slot.Triangle, mine), (Slot.Triangle, theirs));
            arena.ShotStand((-50, 0), (50, 0));
            for (int i = 0; i < 130 && arena.ShotDuel.Two.State != FighterState.Stagger && arena.ShotDuel.Hits.Count == 0; i++) await Frames(1);
            bool came = arena.ShotDuel.Two.State == FighterState.Stagger && arena.ShotDuel.Two.WasParried == parried;
            if (came)
            {
                string folder = System.IO.Path.Combine(_folder, what);
                System.IO.Directory.CreateDirectory(folder);
                for (int i = 0; i < 76; i++)
                {
                    if (i % 4 == 0) Grab().SavePng(System.IO.Path.Combine(folder, $"{i:000}.{arena.ShotDuel.Two.State}.png"));
                    await Frames(1);
                }
                GD.Print($"ink-shots: stagger: {what}: pressed {press} on");
            }
            arena.QueueFree();
            await Frames(2);
            if (came) return true;
        }
        GD.Print($"ink-shots: stagger: {what}: never came");
        return false;
    }

    /// <summary>("last_block") An opponent on its last HP blocks 铁砂掌 with <paramref name="defence"/>, and the damage that comes through knocks it out: a picture every 8th frame.</summary>
    private async Task<bool> LastBlock(string defence)
    {
        for (int press = 36; press > 0; press -= 3)
        {
            var arena = _makeArena();
            int at = 30 + press;
            arena.Script = d => new ShotInput(d.Tick == 30 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, MoveInput.None,
                d.Tick == at ? SlotInput.Press(Slot.R1) : d.Tick > at ? SlotInput.Hold(Slot.R1) : SlotInput.None, MoveInput.None);
            _view.AddChild(arena);
            arena.ShotFoeTier = "skillful";
            arena.ShotSideOn = _only.Contains("side");
            arena.ShotPractice("dummy", (Slot.Triangle, "tiesha_zhang"), (Slot.R1, defence));
            arena.ShotStand((-55, 0), (55, 0));
            arena.ShotDuel.Two.TakeHit(arena.ShotDuel.Two.Hp - 1, 0);
            for (int i = 0; i < 100 && !arena.ShotDuel.IsOver; i++) await Frames(1);
            bool blocked = arena.ShotDuel.Two.Collapses;
            if (blocked)
            {
                string folder = System.IO.Path.Combine(_folder, "last_block_" + defence);
                System.IO.Directory.CreateDirectory(folder);
                for (int i = 0; i < 176; i++)
                {
                    if (i % 8 == 0) Grab().SavePng(System.IO.Path.Combine(folder, $"{i:000}.png"));
                    await Frames(1);
                }
                GD.Print($"ink-shots: last_block: {defence}: {arena.ShotDuel.Two.KoFrame} frames after the knockout");
            }
            arena.QueueFree();
            await Frames(2);
            if (blocked) return true;
        }
        GD.PushError($"ink-shots: last_block: {defence} never blocked the last blow");
        return false;
    }

    /// <summary>
    /// ("air") 瞬身术 backwards and to the side; 纵云梯's double jump and dive kick in the practice fight, the second press early and late, the jump held and tapped: a picture
    /// every other frame, and whether the body is drawn as high as the rules have it. The dive kick is played with no Qi: practice gives it.
    /// </summary>
    private async Task<bool> InTheAir()
    {
        bool all = true;
        foreach (var (name, way) in new[] { ("dash_back", MoveInput.WalkBack), ("dash_left", MoveInput.WalkLeft) })
        {
            var arena = _makeArena();
            arena.Script = d => new ShotInput(d.Tick == 30 ? SlotInput.Press(Slot.Cross) : SlotInput.None, d.Tick == 30 ? way : MoveInput.None, SlotInput.None, MoveInput.None);
            _view.AddChild(arena);
            arena.ShotPractice("dummy", (Slot.Cross, "qinggong_dash"));
            arena.ShotStand((-60, 0), (60, 0));
            arena.ShotGlyphs ??= GlyphSet.Keyboard;
            var folder = System.IO.Path.Combine(_folder, name);
            System.IO.Directory.CreateDirectory(folder);
            var went = new List<string>();
            var at = arena.ShotDuel.One.Position;
            while (arena.ShotDuel.Tick < 95)
            {
                await Frames(1);
                var one = arena.ShotDuel.One;
                if (arena.ShotDuel.Tick > 30)
                {
                    went.Add($"{Math.Sqrt((one.Position - at).LengthSquared) / FloorPoint.UnitsPerCm:0.0}{(one.State == FighterState.Recovery ? "r" : "")}");
                    if (arena.ShotDuel.Tick % 2 == 1) Grab().SavePng(System.IO.Path.Combine(folder, $"{(arena.ShotDuel.Tick - 31) / 2:000}.png"));
                }
                at = one.Position;
            }
            GD.Print($"ink-shots: {name}: cm a frame (r = landing): {string.Join(" ", went)}");
            arena.QueueFree();
            await Frames(2);
        }
        if (_only.Contains("dash")) return true;
        foreach (var (name, levels, id) in new[] { ("double", "AAA", "zongyun_ti_double"), ("dive", "AAB", "zongyun_ti_dive") })
            foreach (var (how, hold, again) in new[] { ("held", 15, 16), ("held_late", 15, 24), ("tapped", 1, 8) })
            {
                var arena = _makeArena();
                const int from = 30;
                arena.Script = d => new ShotInput(d.Tick == from || d.Tick == from + again ? SlotInput.Press(Slot.Cross)
                    : d.Tick > from && d.Tick < from + hold ? SlotInput.Hold(Slot.Cross) : SlotInput.None, d.Tick >= from ? MoveInput.WalkForward : MoveInput.None, SlotInput.None, MoveInput.None);
                _view.AddChild(arena);
                arena.ShotLevels("zongyun_ti", levels);
                arena.ShotPractice("dummy", (Slot.Cross, "zongyun_ti"));
                arena.ShotStand((-400, 0), (0, 0));
                arena.ShotGlyphs ??= GlyphSet.Keyboard;
                var folder = System.IO.Path.Combine(_folder, $"{name}_{how}");
                System.IO.Directory.CreateDirectory(folder);
                bool started = false, waved = false;
                float worst = 0;
                var heights = new List<string>();
                for (int i = 0; i < 130 && arena.ShotDuel.Tick < from + 75; i++)
                {
                    await Frames(1);
                    var d = arena.ShotDuel;
                    if (d.Tick <= from) continue;
                    started |= d.One.Technique?.Id == id;
                    waved |= d.Hits.Any(h => h.Wave);
                    int rules = d.HeightCm(d.One);
                    float drawn = arena.ShotLowestCm;
                    if (d.One.IsAirborne) worst = Math.Max(worst, rules - drawn);
                    heights.Add($"{rules}/{drawn:0}");
                    if (d.Tick % 2 == 0) Grab().SavePng(System.IO.Path.Combine(folder, $"{(d.Tick - from) / 2:000}.png"));
                }
                bool ok = started && worst < 25;
                all &= ok;
                GD.Print($"ink-shots: {name}_{how}: {(started ? "came out" : "NEVER CAME OUT")}{(waved ? ", its wave went out" : "")}; {arena.ShotDuel.DistanceCm} cm from them at the end; drawn at most {worst:0} cm under the rules' height: {(ok ? "OK" : "WRONG")}");
                if (!ok) GD.Print($"  rules/drawn cm: {string.Join(" ", heights)}");
                arena.QueueFree();
                await Frames(2);
            }
        return all;
    }

    private async Task<bool> Staged(bool side, bool ink)
    {
        bool all = true;
        var named = Events.Where(e => _only.Contains(e.Name)).ToArray();
        foreach (var e in named.Length > 0 ? named : Events)
        {
            bool done = false;
            foreach (int off in new[] { 0, 1, -1, 2, -2, 3, -3 })
            {
                var arena = _makeArena();
                const Slot mine = Slot.Triangle;
                int foeAt = 40 + Math.Max(0, e.FoeAfter + off), youAt = 40 + Math.Max(0, -(e.FoeAfter + off));
                bool breaking = e.Name == "grab_break";   // (the foe grabs you, and you grab your way out)
                arena.Script = d =>
                {
                    bool you = e.Mine != "" && (breaking ? d.One.State == FighterState.Grabbed && d.Tick % 3 == 0 : d.Tick == youAt);
                    bool foe = e.Theirs != "" && (breaking ? d.Tick == 40 : d.Tick == foeAt);
                    var way = e.Name switch { "dodge_back" => MoveInput.WalkBack, "dodge_side" => MoveInput.WalkLeft, _ => MoveInput.None };
                    return new ShotInput(you ? SlotInput.Press(mine) : SlotInput.None, you ? way : MoveInput.None, foe ? SlotInput.Press(mine) : SlotInput.None, MoveInput.None);
                };
                _view.AddChild(arena);
                arena.ReduceFlashing = false;
                arena.DramaticCamera = false;
                arena.ShotSideOn = side;
                arena.ShotPractice(e.Foe, e.Mine == "" ? null : (mine, e.Mine), e.Theirs == "" ? null : (mine, e.Theirs));
                // (another room than the practice one, by its name: moongate, buddhahall, summit)
                if (Enum.GetValues<ChamberRoom.RoomKind>().Where(k => _only.Contains(k.ToString().ToLowerInvariant())).ToArray() is { Length: > 0 } kinds)
                    arena.ShotBuildRoom(kinds[0], kinds[0] != ChamberRoom.RoomKind.MoonGate);
                int edge = arena.ShotDuel.ArenaWidthCm / 2;
                // ( the camera looks past you at the foe)
                var (you0, foe0) = e.Name switch
                {
                    "wall" or "near_back" => ((edge - 15 - e.Apart, 0), (edge - 15, 0)),
                    "wall_you" => ((15 - edge, 0), (e.Apart + 15 - edge, 0)),
                    "near_side" => ((-e.Apart / 2, edge - 10), (e.Apart / 2, edge - 10)),
                    "near_corner" or "stun_corner" => ((edge - 20 - e.Apart, edge - 10), (edge - 20, edge - 10)),
                    _ => ((-e.Apart / 2, 0), (e.Apart / 2, 0)),
                };
                arena.ShotStand(you0, foe0);
                if (e.Want == FeelEvent.StunBreak) arena.ShotDuel.Two.TakeStunDamage(arena.ShotDuel.Two.MaxStunGauge - 1);
                if (e.Name == "ko") arena.ShotDuel.Two.TakeHit(arena.ShotDuel.Two.Hp - 1, 0);
                if (e.Name == "ko_you") arena.ShotDuel.One.TakeHit(arena.ShotDuel.One.Hp - 1, 0);
                arena.ShotGlyphs ??= GlyphSet.Keyboard;
                arena.ShotInkHeld = ink;
                if (e.Qi > 0)
                {
                    arena.ShotDuel.One.GainQi(e.Qi);
                    arena.ShotDuel.Two.GainQi(e.Qi);
                }
                string seen = "";
                arena.Ticked = () =>
                {
                    foreach (var cue in arena.ShotClock.Cues)
                    {
                        if (!seen.EndsWith(cue.Event + " ")) seen += cue.Event + " ";
                        done |= cue.Event == e.Want;
                    }
                    var two = arena.ShotDuel.Two;
                    if (e.Want == null && two.State == FighterState.KnockedDown && two.DownRules != null && two.DownFrame == two.DownRules.FallFrames) done = true;
                };
                for (int i = 0; i < 260 && !done; i++) await Frames(1);
                if (done)
                {
                    await Record(arena, $"{e.Name}{(side ? "_side" : "")}{(ink ? "_ink" : "")}", e.Want?.ToString() ?? "Land", e.Want switch { FeelEvent.Ko => 111, FeelEvent.JustDodge => 66, FeelEvent.StunBreak or FeelEvent.Wall => 55, _ => TailFrames });
                    break;
                }
                GD.Print($"ink-shots: {e.Name}: got '{seen}' with the foe {e.FoeAfter + off} ticks after");
                arena.QueueFree();
                await Frames(1);
            }
            all &= done;
        }
        return all;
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
            for (int i = 0; i < shots.Count; i++) shots[i].SavePng(System.IO.Path.Combine(folder, $"{i:000}.png"));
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
