using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The visual update's pictures ("-- --fight-shots &lt;folder&gt; [scenes...] [--res WxH]", scripts\fight-shots.bat;
/// docs/visual-update-plan.md). Each scene is the real arena (a fresh one, seed 1) played by a script, held still at a set
/// moment and filmed offscreen at 1920 × 1080 (or --res), HUD and all. Run with --fixed-fps 60 so screen-time effects (the
/// camera shake, sparks) land the same every time.
///
/// For scripts/frame_check.py each scene also writes, into &lt;folder&gt;/_check: the frame without the HUD (.nohud), the world
/// alone (.world: no HUD and no placeholders), a mask (.mask: the player red, the opponent yellow, the floor green, the rest of
/// the world blue, the background and the HUD black), the frame with the signals hidden (.nosignal,
/// <see cref="Brand.SignalGroup"/>), the frame with the placeholders hidden too (.noplaceholder,
/// <see cref="Brand.PlaceholderGroup"/>), and a JSON note. A developer tool: its own mask colours are not brand colours.
/// </summary>
public partial class FightShots : Node
{
    private readonly Func<Arena> _makeArena;
    private readonly string _folder;
    private readonly HashSet<string> _only;
    private readonly Vector2I _size;
    private SubViewport _view = null!;

    private static readonly Color PlayerMask = new(1, 0, 0), OpponentMask = new(1, 1, 0), FloorMask = new(0, 1, 0),
        WorldMask = new(0, 0, 1), NothingMask = new(0, 0, 0);

    private sealed class Scene
    {
        public string Name = "";
        public string Note = "";
        /// <summary>A frame of the fight or roaming (the black-share rule applies), not a menu.</summary>
        public bool Gameplay = true;
        public Action<Arena> Setup = _ => { };
        /// <summary>Both fighters' input each tick (null: nobody presses anything).</summary>
        public Func<Duel, ShotInput>? Script;
        /// <summary>Film on the first frame this is true (the frame count is the frames since the scene started).</summary>
        public Func<Arena, int, bool> FilmWhen = (_, frames) => frames >= 60;
        /// <summary>Done just before filming (opening the pause menu).</summary>
        public Action<Arena>? BeforeFilm;
        public int MaxFrames = 900;
        /// <summary>Filmed only when asked for by name.</summary>
        public bool Extra;
        /// <summary>The wind-up rings in the guide's own weights (<see cref="WindUpRing.AsWritten"/>).</summary>
        public bool RingsAsWritten;
        /// <summary>The fighters' contour is measured in this one (frame_check.py).</summary>
        public bool MeasureLines;
    }

    public FightShots(Func<Arena> makeArena, string folder, IEnumerable<string> only, Vector2I size)
    {
        _makeArena = makeArena;
        _folder = folder;
        _only = new HashSet<string>(only);
        _size = size;
    }

    private static IEnumerable<Scene> Scenes()
    {
        // The practice arena against the monk (武僧, the medium enemy model): both standing at the fight's start.
        yield return new Scene
        {
            Name = "fight_stance", Note = "practice arena against the monk, both in the stance, the camera settled",
            Setup = a => a.ShotPractice("monk"),
        };
        // The monk winding up 铁砂掌 (a heavy), halfway through its wind-up.
        yield return new Scene
        {
            Name = "fight_windup", Note = "the monk halfway through 铁砂掌's wind-up (a heavy strike)",
            Setup = a => a.ShotPractice("monk"),
            Script = d => d.Tick == 30 ? new ShotInput(SlotInput.None, MoveInput.None, SlotInput.Press(Slot.Triangle), MoveInput.None) : ShotInput.None,
            FilmWhen = (a, _) => a.ShotDuel.Two.State == FighterState.Startup && WindUpCues.Progress(a.ShotDuel.Two) >= 500,
        };
        // Every wind-up ring, on the monk half way through: light, medium, heavy, energy, a grab (its centre lit) and a Qi strike.
        // By name only: the same on the first frame (_start), closed (_closed), and half way in the guide's weights (_written).
        foreach (var (cue, slot, put, qi, what) in new (string, Slot, string?, int?, string)[]
        {
            ("light", Slot.Square, null, null, "罗汉拳 1"), ("medium", Slot.Circle, null, null, "打穴冲指"), ("heavy", Slot.Triangle, null, null, "铁砂掌"),
            ("energy", Slot.Triangle, "shihou_gong", 100, "狮吼功"), ("grab", Slot.R2, null, null, "小擒拿手"), ("empowered", Slot.Triangle, null, 100, "铁砂掌 with Qi"),
        })
            foreach (var (when, from, to, written) in new[] { ("", 500, 1000, false), ("_start", 1, 1000, false), ("_closed", 1000, 1000, false), ("_written", 500, 1000, true) })
                yield return new Scene
                {
                    Name = $"ring_{cue}{when}", Extra = when != "", RingsAsWritten = written,
                    Note = $"the monk winding up {what}: the {cue} ring" + (written ? ", in the guide's weights (1, 2, 12 px)" : ""),
                    Setup = a =>
                    {
                        a.ShotFoeQi = qi;
                        a.ShotPractice("monk", null, put == null ? null : (slot, put));
                    },
                    Script = d => d.Tick == 30 ? new ShotInput(SlotInput.None, MoveInput.None, SlotInput.Press(slot), MoveInput.None) : ShotInput.None,
                    FilmWhen = (a, _) =>
                    {
                        int by = WindUpCues.Progress(a.ShotDuel.Two);
                        return by >= from && by <= to && (cue != "grab" || a.ShotDuel.Tick / Brand.GrabFlashTicks % 2 == 0 || when != "");
                    },
                };
        // The novice's 铁砂掌 wind-up stopped by your 罗汉拳 1: the ring breaking up.
        {
            var walkIn = WalkInAndPress(Slot.Square, after: 12);
            yield return new Scene
            {
                Name = "ring_broken", Note = "the novice's 铁砂掌 wind-up stopped by your 罗汉拳 1: the ring half broken up",
                Setup = a => a.ShotPractice("novice"),
                Script = d =>
                {
                    var one = walkIn(d);
                    bool near = d.One.CanAct && d.DistanceCm <= d.One.Loadout[Slot.Square]!.ReachCm - 15 && d.Two.CanAct;
                    return new ShotInput(one.One, one.OneWalk, near ? SlotInput.Press(Slot.Triangle) : SlotInput.None, MoveInput.None);
                },
                FilmWhen = (a, _) => a.ShotFoeRing.Broken >= 0.5f,
            };
        }
        // You walk in and land 罗汉拳 1: the first frame of its hit-stop freeze.
        yield return new Scene
        {
            Name = "fight_hit", Note = "you walk in and land 罗汉拳 1 on the monk: the first frozen frame of the hit-stop",
            Setup = a => a.ShotPractice("monk"),
            Script = WalkInAndPress(Slot.Square),
            FilmWhen = (a, _) => a.ShotClock.IsFrozen && a.ShotDuel.Hits.Any(h => h.Attacker == Side.One && h.Landed),
        };
        // The other two enemy models, as fight_stance.
        yield return new Scene
        {
            Name = "fight_easy", Note = "practice arena against the novice (弟子, the easy enemy model), both in the stance",
            Setup = a => a.ShotPractice("novice"),
        };
        yield return new Scene
        {
            Name = "fight_boss", Note = "practice arena against the master (方丈, the mini boss's and boss's model), both in the stance",
            Setup = a => a.ShotPractice("master"),
        };
        // A full 纵云梯 (the button held), near its top: the shadow small under you.
        yield return new Scene
        {
            Name = "fight_jump", Note = "you at the top of a full 纵云梯: the shadow shrinks as you rise",
            Setup = a => a.ShotPractice("monk", (Slot.Cross, "zongyun_ti")),
            Script = d => d.Tick < 30 ? ShotInput.None
                : new ShotInput(new SlotInput(d.Tick == 30 ? Bit(Slot.Cross) : (byte)0, Bit(Slot.Cross)), MoveInput.None, SlotInput.None, MoveInput.None),
            FilmWhen = Falling(),
        };
        // A charged 扫堂腿 (the button held) takes the monk's legs: the shadow stretches under the lying body.
        yield return new Scene
        {
            Name = "fight_down", Note = "the monk lying knocked down by your charged 扫堂腿: the shadow lies under the whole body",
            Setup = a => a.ShotPractice("monk", (Slot.Square, "saotang_tui_1")),
            Script = WalkInAndPress(Slot.Square, hold: true),
            FilmWhen = (a, _) => a.ShotDuel.Two.State == FighterState.KnockedDown && a.ShotDuel.Two.DownFrame >= 30,
        };
        // The plain floor (F6).
        yield return new Scene
        {
            Name = "plain_floor", Note = "the plain practice floor (F6)",
            Setup = a =>
            {
                a.ShotPractice("monk");
                a.ShotPlainFloor();
            },
        };
        // The line at three distances, on the plain floor with no shadows, so frame_check.py can measure it: near, the fight's start, far.
        foreach (var (name, cm, walk) in new[] { ("line_near", 120, MoveInput.WalkForward), ("line_middle", 300, MoveInput.None), ("line_far", 600, MoveInput.WalkBack) })
            yield return new Scene
            {
                Name = name, Note = $"the fighters' contour with the monk {cm / 100.0:0.0} m from you, measured by frame_check.py", MeasureLines = true,
                Setup = a =>
                {
                    a.ShotPractice("monk");
                    a.ShotPlainFloor();
                    a.ShotNoShadows();
                },
                Script = d => (walk.Forward > 0 ? d.DistanceCm > cm : walk.Forward < 0 && d.DistanceCm < cm)
                    ? new ShotInput(SlotInput.None, walk, SlotInput.None, MoveInput.None) : ShotInput.None,
                // (there, and stood still long enough for the camera to settle)
                FilmWhen = StoodStill(90),
            };
        // The pause menu over the practice fight.
        yield return new Scene
        {
            Name = "pause", Note = "the pause menu over the practice fight", Gameplay = false,
            Setup = a => a.ShotPractice("monk"),
            BeforeFilm = a => a.ShotPause(true),
        };
        // The demo run's first screen: choosing a scroll.
        yield return new Scene
        {
            Name = "run_choose", Note = "the demo run's first screen: choose a scroll", Gameplay = false,
            Setup = a => a.ShotRun(), FilmWhen = (_, frames) => frames >= 10,
        };
        // Chamber 0 after the first scroll is read and put on □: roaming, with its doors.
        yield return new Scene
        {
            Name = "run_roam", Note = "the run's chamber 0 after the first scroll went on □: roaming, the doors ahead",
            Setup = a =>
            {
                a.ShotRun();
                a.ShotRunPress(null);
                a.ShotRunPress(Slot.Square);
            },
        };
    }

    private static byte Bit(Slot slot) => (byte)(1 << (int)slot);

    /// <summary>The distance between the fighters hasn't changed for <paramref name="frames"/> frames.</summary>
    private static Func<Arena, int, bool> StoodStill(int frames)
    {
        int last = -1, still = 0;
        return (a, _) =>
        {
            int now = a.ShotDuel.DistanceCm;
            still = now == last ? still + 1 : 0;
            last = now;
            return still >= frames;
        };
    }

    /// <summary>The first frame you are lower than the frame before, up in the air: the top of a jump.</summary>
    private static Func<Arena, int, bool> Falling()
    {
        int last = 0;
        return (a, _) =>
        {
            int now = a.ShotDuel.HeightCm(a.ShotDuel.One);
            bool top = last > 100 && now < last;
            last = now;
            return top;
        };
    }

    /// <summary>You walk toward the opponent until within the move's reach on <paramref name="slot"/>, then press it once (or press and <paramref name="hold"/> it), <paramref name="after"/> ticks later.</summary>
    private static Func<Duel, ShotInput> WalkInAndPress(Slot slot, bool hold = false, int after = 0)
    {
        bool pressed = false;
        return d =>
        {
            if (pressed) return hold ? new ShotInput(new SlotInput(0, Bit(slot)), MoveInput.None, SlotInput.None, MoveInput.None) : ShotInput.None;
            var move = d.One.Loadout[slot];
            if (move != null && d.DistanceCm > move.ReachCm - 15)
                return new ShotInput(SlotInput.None, MoveInput.WalkForward, SlotInput.None, MoveInput.None);
            if (!d.One.CanAct || after-- > 0) return ShotInput.None;
            pressed = true;
            return new ShotInput(hold ? new SlotInput(Bit(slot), Bit(slot)) : SlotInput.Press(slot), MoveInput.None, SlotInput.None, MoveInput.None);
        };
    }

    public override async void _Ready()
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_folder, "_check"));
        _view = new SubViewport
        {
            Size = _size, OwnWorld3D = true, TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(_view);
        // The window shows what's being filmed, fitted to it.
        var show = new TextureRect
        {
            Texture = _view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        show.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(show);

        var scenes = Scenes().Where(s => _only.Count == 0 ? !s.Extra : _only.Contains(s.Name)).ToList();
        foreach (var name in _only.Where(n => scenes.All(s => s.Name != n))) GD.PushWarning($"fight-shots: no scene '{name}'");
        int filmed = 0;
        foreach (var scene in scenes)
        {
            if (await Play(scene)) filmed++;
        }
        GD.Print($"fight-shots: {filmed} of {scenes.Count} scene(s) filmed at {_size.X}x{_size.Y} into {_folder}");
        GetTree().Quit(filmed == scenes.Count ? 0 : 1);
    }

    /// <summary>Plays one scene in a fresh arena and films it. False if its moment never came.</summary>
    private async Task<bool> Play(Scene scene)
    {
        Engine.TimeScale = 1;
        WindUpRing.AsWritten = scene.RingsAsWritten;
        var arena = _makeArena();
        var script = scene.Script;
        arena.Script = script ?? (_ => ShotInput.None);
        _view.AddChild(arena);
        scene.Setup(arena);

        int frames = 0;
        bool ready = false;
        arena.Ticked = () =>
        {
            frames++;
            if (!ready && scene.FilmWhen(arena, frames)) ready = true;
            if (ready) arena.HoldStill = true;
        };
        while (!ready && frames < scene.MaxFrames) await Frames(1);
        if (!ready)
        {
            GD.PushError($"fight-shots: {scene.Name}: its moment never came in {scene.MaxFrames} frames");
            arena.QueueFree();
            await Frames(1);
            return false;
        }
        // Everything holds still while the frame is filmed: the fight (HoldStill) and screen time (shake, sparks).
        Engine.TimeScale = 0;
        scene.BeforeFilm?.Invoke(arena);
        await Frames(3);
        string main = System.IO.Path.Combine(_folder, scene.Name + ".png");
        string check = System.IO.Path.Combine(_folder, "_check", scene.Name);
        Save(main);

        // The world alone: without the HUD, then without the placeholders too (a hit flash tints the floor).
        var hud = arena.ShotHud;
        bool hudShown = hud.Visible;
        hud.Visible = false;
        await Frames(2);
        Save(check + ".nohud.png");
        var flashes = HideGroup(Brand.PlaceholderGroup);
        await Frames(2);
        Save(check + ".world.png");
        flashes();
        hud.Visible = hudShown;

        var restore = Mask(arena);
        await Frames(2);
        Save(check + ".mask.png");
        restore();

        var signals = HideGroup(Brand.SignalGroup);
        await Frames(2);
        Save(check + ".nosignal.png");
        var placeholders = HideGroup(Brand.PlaceholderGroup);
        await Frames(2);
        Save(check + ".noplaceholder.png");
        signals();
        placeholders();

        var note = new Godot.Collections.Dictionary
        {
            ["scene"] = scene.Name, ["note"] = scene.Note, ["gameplay"] = scene.Gameplay, ["theme"] = "paper", ["emblem"] = arena.ShotEmblem, ["measure_lines"] = scene.MeasureLines,
            ["tick"] = arena.ShotDuel.Tick, ["width"] = _size.X, ["height"] = _size.Y,
        };
        System.IO.File.WriteAllText(check + ".json", Json.Stringify(note, "  "));
        GD.Print($"fight-shots: {scene.Name} (tick {arena.ShotDuel.Tick})");

        Engine.TimeScale = 1;
        arena.QueueFree();
        await Frames(2);
        return true;
    }

    private void Save(string path)
    {
        var err = _view.GetTexture().GetImage().SavePng(path);
        if (err != Error.Ok) GD.PushError($"fight-shots: couldn't write {path}: {err}");
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    /// <summary>
    /// Paints the world flat by what it is (the player, the opponent, the floor, the rest), with no lines, labels, particles or
    /// HUD on black. Returns how to put it all back.
    /// </summary>
    private static Action Mask(Arena arena)
    {
        var undo = new List<Action>();
        var hud = arena.ShotHud;
        bool hudShown = hud.Visible;
        hud.Visible = false;
        undo.Add(() => hud.Visible = hudShown);
        var env = arena.ShotEnvironment;
        var bg = env.BackgroundColor;
        env.BackgroundColor = NothingMask;
        undo.Add(() => env.BackgroundColor = bg);
        var flat = new Dictionary<Color, StandardMaterial3D>();
        foreach (var node in arena.FindChildren("*", nameof(GeometryInstance3D), true, false))
        {
            var g = (GeometryInstance3D)node;
            var material = g.MaterialOverride;
            bool shown = g.Visible;
            undo.Add(() =>
            {
                g.MaterialOverride = material;
                g.Visible = shown;
            });
            if (g is Label3D || g is CpuParticles3D || g is GpuParticles3D || g is FootShadow || g is WindUpRing || g is FigureLines || g.Name == "InkLines")
            {
                g.Visible = false;
                continue;
            }
            var colour = Within(g, arena.ShotPlayer) ? PlayerMask : Within(g, arena.ShotOpponent) ? OpponentMask
                : g.Name == "Floor" || g.GetParent()?.Name == "Floor" ? FloorMask : WorldMask;
            if (!flat.TryGetValue(colour, out var m))
                flat[colour] = m = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = colour,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,   // a skirt seen from inside is the fighter's too
                };
            g.MaterialOverride = m;
        }
        return () =>
        {
            for (int i = undo.Count - 1; i >= 0; i--) undo[i]();
        };
    }

    private static bool Within(Node node, Node root)
    {
        for (var n = node; n != null; n = n.GetParent())
            if (n == root) return true;
        return false;
    }

    /// <summary>Hides every node of <paramref name="group"/> under the filmed view. Returns how to show them again.</summary>
    private Action HideGroup(string group)
    {
        var undo = new List<Action>();
        foreach (var node in GetTree().GetNodesInGroup(group))
        {
            if (!Within(node, _view)) continue;
            if (node is Node3D n3 && n3.Visible)
            {
                n3.Visible = false;
                undo.Add(() => n3.Visible = true);
            }
            else if (node is CanvasItem c && c.Visible)
            {
                c.Visible = false;
                undo.Add(() => c.Visible = true);
            }
        }
        return () => undo.ForEach(u => u());
    }
}
