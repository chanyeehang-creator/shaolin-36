using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;

namespace Shaolin36.Game;

/// <summary>
/// Pose pictures: renders poses from the pose sheet to PNG files so they can be checked without playing
/// (scripts\pose-shots.bat). Each picture shows one pose three ways, side by side: as you see an opponent in a fight
/// (from in front, a little above and to one side), from the fighter's right (facing right) and from its left
/// (facing left). A red line on the floor points where the fighter faces (at its opponent).
/// Name a technique instead of a pose (huxing_quan_1) for a strip: the whole string played as a fight plays it (each next
/// hit chained on its first chain frame), one picture per frame from the fighter's right, labelled with the hit, the part
/// of the move and how far the body has moved. "huxing_quan_1:1" stops after 1 hit (to see its recovery), ":2" after 2.
/// A strip is filmed from the fighter's right; add "/front" (as you see an opponent) or "/left" for another view:
/// "tiesha_zhang/front", "huxing_quan_1:1/left" (saved as tiesha_zhang.front.strip.png, huxing_quan_1-1.left.strip.png).
/// A dash goes the way named after a plus ("qinggong_dash+left": forward, back, left, right, forwardleft, forwardright,
/// backleft, backright), straight at the opponent without one. In the air (纵云梯's jump, 瞬身术's float) the camera rises
/// with the fighter and the label gives the height.
/// A 擒拿 grab's strip shows the opponent too (orange), from further back: the catch, the hold, the throw and the opponent's
/// fall. 龙爪手 taps each strike TapAfter frames into its window. Add "!break" ("qinna_shou!break") and the opponent breaks
/// out with a grab of its own 10 frames into the hold.
/// A 防身 move films its defence against an opponent (orange) throwing 罗汉拳 at it: "yingqi_gong!block" holds the guard through
/// hit 1 and lets go; "timed_parry!block" blocks hit 1 in the window's plain part (the hands swap), presses again and blocks hit 2
/// (they swap back); "timed_parry!perfect" parries hit 1 perfectly. The labels say BLOCK or PARRY and the frames since.
/// A move that charges when held (扫堂腿): "saotang_tui_1!charge" holds the button through the wind-up until the charge commits,
/// and films the opponent too (orange), until it has fallen; "saotang_tui_1!tell" does the same as an opponent does it, its
/// charge shown from the first wind-up frame (the tell keys).
/// "roll+back" (forward, left, right...; "/front" for that view) films a knockdown's roll away that way: the last frames lying, the
/// roll, then the stance.
/// Run with "-- --pose-shots &lt;folder&gt; [pose or technique names...]"; with no names it renders every pose. Add "--model" to film
/// the hero's 3D model (<see cref="FighterModel"/>) in place of the fighter's stick figure.
/// Add "--size 115" to film the fighter that much bigger, as brains.csv size makes an opponent (the monk): drawn bigger, and in a
/// strip its reach, steps and strides at that size too.
/// </summary>
public partial class PoseShots : Node3D
{
    private const int Size = 400;

    /// <summary>The filmed fighter's body size, percent ("--size"; brains.csv size, <see cref="Fighter.SizePct"/>).</summary>
    public static int FilmSizePct { get; set; } = 100;
    // The 3D model's pictures are bigger, so its hands and fingers can be judged: each view is this square, filmed from a window
    // this tall (with no shrinking).
    private const int ModelSize = 900;
    private const int StripSize = 220;
    private const int StripColumns = 10;

    /// <summary>A grab strip: 龙爪手 taps for its next strike this many frames into each window.</summary>
    private const int TapAfter = 18;

    /// <summary>A grab strip films both fighters from further back, aimed between them.</summary>
    private const float GrabCameraBack = 1.3f;
    private static readonly Vector3 GrabAim = new(0, 0.9f, -0.6f);
    private static readonly Vector3 Aim = new(0, 1.0f, 0);

    // Where each view's camera stands. The mannequin faces -Z.
    private static readonly Vector3[] Views =
    {
        new(-1.6f, 2.6f, -5.2f), // as you see an opponent: in front, above, a little to one side
        new(5.6f, 1.0f, 0f),     // from its right: it faces to the right of the picture
        new(-5.6f, 1.0f, 0f),    // from its left: it faces to the left of the picture
    };

    // A strip's view, named after a slash: "tiesha_zhang/front".
    private static readonly string[] ViewNames = { "front", "right", "left" };

    private readonly PoseSheet _sheet = null!;
    private readonly Rules _rules = null!;
    private readonly List<Technique> _techniques = new();
    private readonly string _folder = "";
    private readonly List<string> _names = new();
    private readonly HandSheet? _hands;
    private readonly FaceSheet? _face;
    private readonly Mannequin _body = new();
    private readonly Mannequin _foe = new() { Visible = false };
    private readonly Camera3D _camera = new() { Fov = 28, Current = true };
    private readonly Label3D _label = new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        FontSize = 56,
        PixelSize = 0.004f,
        OutlineSize = 0,
        Modulate = Colors.Black,
        Position = new Vector3(0, 2.0f, 0),
    };

    public PoseShots() { }

    /// <param name="modelHands">Film the hero's 3D model with these hand forms (hands.csv) in place of the stick figure; null for the stick figure.</param>
    /// <param name="modelFace">The face controls (face.csv) the model's head is shaped by.</param>
    public PoseShots(PoseSheet sheet, Rules rules, IEnumerable<Technique> techniques, string folder, IEnumerable<string> names, HandSheet? modelHands = null,
        FaceSheet? modelFace = null)
    {
        _hands = modelHands;
        _face = modelFace;
        _sheet = sheet;
        _rules = rules;
        _techniques.AddRange(techniques);
        _folder = folder;
        _names.AddRange(names);
        if (_names.Count == 0) _names.AddRange(sheet.Names);
    }

    public override async void _Ready()
    {
        AddChild(new WorldEnvironment
        {
            Environment = _environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = PaperSky,
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new Color(1, 1, 1),
                AmbientLightEnergy = 0.45f,
            },
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), ShadowEnabled = true });
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60) },
            MaterialOverride = _ground = new StandardMaterial3D { AlbedoColor = PaperGround },
        });
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.04f, 0.01f, 1.2f) },
            Position = new Vector3(0, 0.005f, -0.9f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.1f, 0.1f) },
        });
        AddChild(_body);
        if (FilmSizePct != 100) _body.Scale = Vector3.One * (FilmSizePct / 100f);
        _body.Paint(new Color(0.30f, 0.62f, 0.50f), Colors.Black, 0);
        if (_hands != null)
        {
            FighterModel.StudioLook = true;
            var model = FighterModel.Load(FighterModel.HeroPath, _hands, _face, out var problem);
            if (model == null)
            {
                GD.PushError($"pose shots: {problem}");
                GetTree().Quit(1);
                return;
            }
            _body.AddChild(model);
            _body.Model = model;
            _body.FigureVisible = false;
            DisplayServer.WindowSetSize(new Vector2I(ModelSize, ModelSize));
        }
        AddChild(_foe);
        _foe.Paint(new Color(0.85f, 0.50f, 0.25f), Colors.Black, 0);
        AddChild(_camera);
        AddChild(_label);

        DirAccess.MakeDirRecursiveAbsolute(_folder);
        int saved = 0;
        foreach (var name in _names)
        {
            int slash = name.IndexOf('/');
            var pose = slash > 0 ? null : _sheet.Find(name);
            var bare = slash > 0 ? name[..slash] : name;
            int view = slash < 0 ? 1 : System.Array.IndexOf(ViewNames, name[(slash + 1)..]);
            var stick = MoveInput.None;
            bool breakOut = bare.Contains("!break");
            bare = bare.Replace("!break", "");
            var charge = bare.Contains("!tell") ? Charge.Tell : bare.Contains("!charge") ? Charge.Held : Charge.None;
            bare = bare.Replace("!tell", "").Replace("!charge", "");
            var defend = bare.Contains("!perfect") ? Defend.Perfect : bare.Contains("!block") ? Defend.Block : Defend.None;
            bare = bare.Replace("!perfect", "").Replace("!block", "");
            int plus = bare.IndexOf('+');
            if (plus > 0)
            {
                int end = bare.IndexOf(':', plus);
                if (end < 0) end = bare.Length;
                if (!TryWay(bare[(plus + 1)..end], out stick))
                {
                    GD.PushError($"pose shots: '{name}': a dash's way is forward, back, left, right, forwardleft, forwardright, backleft or backright");
                    continue;
                }
                bare = bare[..plus] + bare[end..];
            }
            int colon = bare.IndexOf(':');
            int hits = colon > 0 && int.TryParse(bare[(colon + 1)..], out int n) && n > 0 ? n : int.MaxValue;
            var id = colon > 0 ? bare[..colon] : bare;
            // "tells": the wind-up colours on the hero (see TellStrip).
            if (pose == null && bare == "tells")
            {
                var tells = await TellStrip();
                var tellsAt = System.IO.Path.Combine(_folder, "tells.strip.png");
                if (tells != null && tells.SavePng(tellsAt) == Error.Ok) saved++;
                else GD.PushError($"pose shots: couldn't make {tellsAt}");
                continue;
            }
            // "lock": the guard hand locking on to the opponent's head as the fighter walks (see LockStrip).
            if (pose == null && bare == "lock")
            {
                var locking = await LockStrip();
                var lockAt = System.IO.Path.Combine(_folder, "lock.strip.png");
                if (locking.SavePng(lockAt) == Error.Ok) saved++;
                else GD.PushError($"pose shots: couldn't save {lockAt}");
                continue;
            }
            // "walk+forward", "step+left/front", "jog+forward", "roll+back": walking, a quick step, jogging at ease or rolling up
            // from a knockdown that way (see MoveStrip).
            if (pose == null && plus > 0 && (id == "walk" || id == "step" || id == "jog" || id == "roll") && view >= 0)
            {
                var moving = await MoveStrip(id, stick, view);
                if (moving == null) continue;
                var at = System.IO.Path.Combine(_folder, name.Replace('/', '.').Replace('+', '_') + ".strip.png");
                if (moving.SavePng(at) == Error.Ok) saved++;
                else GD.PushError($"pose shots: couldn't save {at}");
                continue;
            }
            var technique = _techniques.FirstOrDefault(t => t.Id == id);
            Image? picture = pose != null ? await Picture(name, pose) : technique != null && view >= 0
                ? defend != Defend.None ? await DefenceStrip(technique, defend, view) : await Strip(technique, hits, view, stick, breakOut, charge)
                : null;
            if (picture == null)
            {
                GD.PushError($"pose shots: no pose or technique called '{name}'");
                continue;
            }
            var path = System.IO.Path.Combine(_folder, name.Replace(':', '-').Replace('/', '.').Replace('!', '.') + (pose != null ? "" : ".strip") + ".png");
            if (picture.SavePng(path) == Error.Ok) saved++;
            else GD.PushError($"pose shots: couldn't save {path}");
        }
        GD.Print($"pose shots: {saved} picture(s) in {_folder}");
        GetTree().Quit(saved > 0 ? 0 : 1);
    }

    /// <summary>One pose from the three views.</summary>
    private async System.Threading.Tasks.Task<Image> Picture(string name, Pose pose)
    {
        _label.Visible = false;
        _body.Apply(pose, plantFeet: name is not ("down" or "front.down"));
        // A still pose: the cloth hangs from it, rather than swinging over from the last picture's.
        _body.Model?.ResetSprings();
        int size = _hands != null ? ModelSize : Size;
        var sheet = Image.CreateEmpty(size * Views.Length, size, false, Image.Format.Rgb8);
        for (int v = 0; v < Views.Length; v++)
            sheet.BlitRect(await Shot(Views[v], size), new Rect2I(0, 0, size, size), new Vector2I(v * size, 0));
        return sheet;
    }

    /// <summary>A dash's way by name, as the stick would hold it.</summary>
    private static bool TryWay(string name, out MoveInput stick)
    {
        const int F = MoveInput.Full, D = 70;
        (bool ok, MoveInput s) = name.ToLowerInvariant() switch
        {
            "forward" => (true, new MoveInput(F, 0)),
            "back" => (true, new MoveInput(-F, 0)),
            "left" => (true, new MoveInput(0, -F)),
            "right" => (true, new MoveInput(0, F)),
            "forwardleft" => (true, new MoveInput(D, -D)),
            "forwardright" => (true, new MoveInput(D, D)),
            "backleft" => (true, new MoveInput(-D, -D)),
            "backright" => (true, new MoveInput(-D, D)),
            _ => (false, MoveInput.None),
        };
        stick = s;
        return ok;
    }

    /// <summary>
    /// The string <paramref name="first"/> starts, frame by frame: the fighter presses it (holding <paramref name="stick"/>,
    /// for a dash's way), then chains each next hit on its first chain frame (up to <paramref name="hits"/> hits), against a
    /// standing opponent placed so the first hit lands, filmed from <see cref="Views"/>[<paramref name="view"/>].
    /// </summary>
    private async System.Threading.Tasks.Task<Image> Strip(Technique first, int hits, int view, MoveInput stick, bool breakOut = false,
        Charge charge = Charge.None)
    {
        var book = new TechniqueBook(_techniques);
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, first);
        bool grab = first.IsGrab;
        // A grab catches from touching distance; a strike from a little inside its reach.
        int apart = grab ? _rules.MinDistance + 10 : System.Math.Max(_rules.MinDistance + 10, first.FullReachCm - 20);
        var theirs = new Loadout(book);
        if (breakOut) theirs.Assign(Slot.R2, first);
        // Full Qi, so a move that needs some (狮吼功) can be filmed too.
        var duel = new Duel(_rules, mine, theirs, 0, apart, _rules.QiMax);
        var me = duel.One;
        me.SetSize(FilmSizePct);
        var foe = duel.Two;
        me.ShowsChargeEarly = charge == Charge.Tell;
        bool withFoe = grab || charge != Charge.None;

        var frames = new List<(Pose pose, string label, bool active, (bool plant, bool rest) footing, float up, float hop, Foe? foe)>();
        var shown = new Mannequin();
        var foeShown = new Mannequin();
        AddChild(shown);
        AddChild(foeShown);
        shown.Visible = false;
        foeShown.Visible = false;
        for (int tick = 0; tick < 400; tick++)
        {
            bool press = tick == 0 || charge == Charge.None && me.InChainWindow && me.StringHit < hits
                || me.IsHolding && first.IsMultiGrab && me.HoldFrame == TapAfter - 1;
            bool foeBreaks = breakOut && me.IsHolding && me.GrabHitsDone == 0 && me.HoldFrame == 9;
            // A 纵云梯 is held to the top for its full height, with its stick (if any) held all the way for its whole distance.
            bool jump = first.IsJump && tick > 0 && me.IsAirborne;
            // A charge is held through the wind-up until it commits.
            bool held = jump || charge != Charge.None && me.State == FighterState.Startup;
            var slots = press ? SlotInput.Press(Slot.Square) : held ? SlotInput.Hold(Slot.Square) : SlotInput.None;
            duel.Step(slots, foeBreaks ? SlotInput.Press(Slot.R2) : SlotInput.None, tick == 0 || jump ? stick : MoveInput.None, MoveInput.None);
            bool foeFalling = withFoe && foe.DownRules != null && foe.DownRules.IsFalling(foe);
            if (tick > 0 && !me.State.IsInMove() && !foeFalling && !foe.State.IsInMove() && !foe.SteppingBack) break;
            shown.Show(me, _sheet);
            foeShown.Show(foe, _sheet);
            string label = Label(me, duel);
            int up = duel.HeightCm(me) + duel.DashLiftCm(me) + duel.HopLiftCm(me);
            frames.Add((shown.LastPose!, label, me.State == FighterState.Active && !me.IsHolding, shown.LastFooting, up / 100f, shown.HopUp,
                withFoe ? Placed(me, foe, foeShown, duel) : null));
        }
        shown.QueueFree();
        foeShown.QueueFree();

        int rows = (frames.Count + StripColumns - 1) / StripColumns;
        var strip = Image.CreateEmpty(StripSize * StripColumns, StripSize * rows, false, Image.Format.Rgb8);
        strip.Fill(Colors.White);
        _label.Visible = true;
        for (int i = 0; i < frames.Count; i++)
        {
            var (pose, label, active, footing, up, hop, them) = frames[i];
            _body.Apply(pose, footing.plant, footing.rest, hopUp: hop);
            // In the air the fighter rises, and the camera and the label with it (not in a grab strip: both are in shot).
            _body.Position = new Vector3(0, up, 0);
            _foe.Visible = them != null;
            if (them != null) ShowFoe(them);
            float rise = them != null ? 0 : up;
            _label.Position = them != null ? new Vector3(0, 2.2f, GrabAim.Z) : new Vector3(0, 2.0f + up, 0);
            _label.Text = label;
            _label.Modulate = active ? new Color(0.8f, 0.05f, 0.05f) : Colors.Black;
            var shot = them != null
                ? await Shot(GrabAim + (Views[view] - Aim) * GrabCameraBack, StripSize, 0, GrabAim)
                : await Shot(Views[view], StripSize, rise);
            strip.BlitRect(shot, new Rect2I(0, 0, StripSize, StripSize), new Vector2I(i % StripColumns * StripSize, i / StripColumns * StripSize));
        }
        _body.Position = Vector3.Zero;
        _foe.Visible = false;
        _label.Position = new Vector3(0, 2.0f, 0);
        return strip;
    }

    /// <summary>
    /// Walking, a quick step or jogging, frame by frame, the way <paramref name="stick"/> points, filmed from
    /// <see cref="Views"/>[<paramref name="view"/>]. A walk ("walk") holds the stick for two walk cycles the longest way
    /// (rules.csv walk_stride, walk_back_stride, walk_right_stride, walk_left_stride at fight_walk_speed), then lets go; a quick step ("step": forward, back, left or right only) taps it once; a jog ("jog") roams
    /// (no enemy about: standing at ease first, unfilmed), holds the stick for one and a half jog cycles (jog_stride), then lets
    /// go. The camera follows the body over a floor marked every 10 cm (the line through the start darker), so a planted foot
    /// shows standing still on its mark.
    /// </summary>
    private async System.Threading.Tasks.Task<Image?> MoveStrip(string kind, MoveInput stick, int view)
    {
        if (kind == "roll") return await RollStrip(stick, view);
        bool walk = kind != "step", jog = kind == "jog";
        var step = stick.Forward > 0 && stick.Right == 0 ? StepDirection.Forward : stick.Forward < 0 && stick.Right == 0 ? StepDirection.Back
            : stick.Right < 0 && stick.Forward == 0 ? StepDirection.Left : stick.Right > 0 && stick.Forward == 0 ? StepDirection.Right : StepDirection.None;
        if (!walk && step == StepDirection.None)
        {
            GD.PushError("pose shots: a quick step goes forward, back, left or right");
            return null;
        }
        var book = new TechniqueBook(_techniques);
        // Walking forward two long strides (the Standing Walk's 220 cm) needs room: start from the floor's edge, the foe at the other.
        bool ahead = walk && !jog && stick.Forward > 0;
        var duel = new Duel(_rules, new Loadout(book), new Loadout(book), ahead ? -450 : 0, ahead ? 450 : 400);
        var me = duel.One;
        me.SetSize(FilmSizePct);
        var shown = new Mannequin { JogStrideCm = _rules.JogStride, Visible = false };
        AddChild(shown);
        if (jog)
        {
            // Roaming: nobody to fight, facing the way it goes. Stand at ease first.
            duel.Roaming = true;
            me.Facing = new FloorPoint(1, 0);
            for (int i = 0; i < PoseTracker.RestEaseFrames; i++)
            {
                duel.Step(SlotInput.None, SlotInput.None);
                shown.Show(me, _sheet);
            }
        }
        // Two walk cycles the longest way (a step of each foot each; the body at fight_walk_speed), or a jog and a half.
        int stride = System.Math.Max(System.Math.Max(_rules.WalkStride, _rules.WalkBackStride), System.Math.Max(_rules.WalkRightStride, _rules.WalkLeftStride));
        int walkTicks = jog ? _rules.JogStride * 3 * Shaolin36.Core.Sim.TicksPerSecond / (2 * _rules.WalkSpeed)
            : walk ? 2 * stride * Shaolin36.Core.Sim.TicksPerSecond / System.Math.Max(1, _rules.FightWalkSpeed) : 0;
        int settle = jog ? PoseTracker.JogEaseFrames + 3 : PoseTracker.WalkSettleFrames + 3;
        var frames = new List<(Pose pose, string label, (bool plant, bool rest) footing, Vector3 at)>();
        int still = 0;
        for (int tick = 0; tick < 200 && still < settle; tick++)
        {
            var move = walk ? tick < walkTicks ? stick : MoveInput.None : tick == 0 ? MoveInput.Step(step) : MoveInput.None;
            duel.Step(SlotInput.None, SlotInput.None, move, MoveInput.None);
            shown.Show(me, _sheet);
            bool moving = walk ? tick < walkTicks : me.State == FighterState.QuickStep;
            if (!moving) still++;
            // How far round the walk cycle (a step of each foot), in %.
            string doing = jog ? $"jog {tick + 1}" : $"walk {System.Math.Max(0, me.WalkStepPermille) / 10}%";
            string label = walk ? (moving ? doing : $"stop {still}") : moving ? $"step {me.QuickStepFrame + 1}/{me.QuickStepRules!.TotalFrames}" : $"stance {still}";
            frames.Add((shown.LastPose!, $"{label}\n{me.XCm},{me.ZCm} cm", shown.LastFooting, new Vector3(me.ZCm / 100f, 0, -me.XCm / 100f)));
        }
        shown.QueueFree();

        // The floor's marks, round where it goes.
        var marks = new Node3D();
        AddChild(marks);
        var faint = new StandardMaterial3D { AlbedoColor = new Color(0.50f, 0.50f, 0.48f) };
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.25f, 0.25f) };
        for (int i = -25; i <= 25; i++)
        {
            float at = i / 10f;
            marks.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.006f, 0.002f, 5f) }, Position = new Vector3(at, 0.001f, 0), MaterialOverride = i == 0 ? dark : faint });
            marks.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(5f, 0.002f, 0.006f) }, Position = new Vector3(0, 0.001f, at), MaterialOverride = i == 0 ? dark : faint });
        }

        int rows = (frames.Count + StripColumns - 1) / StripColumns;
        var strip = Image.CreateEmpty(StripSize * StripColumns, StripSize * rows, false, Image.Format.Rgb8);
        strip.Fill(Colors.White);
        _label.Visible = true;
        for (int i = 0; i < frames.Count; i++)
        {
            var (pose, label, footing, at) = frames[i];
            _body.Apply(pose, footing.plant, footing.rest);
            _body.Position = at;
            _label.Position = at + new Vector3(0, 2.0f, 0);
            _label.Text = label;
            _label.Modulate = Colors.Black;
            var shot = await Shot(Views[view] + at, StripSize, 0, Aim + at);
            strip.BlitRect(shot, new Rect2I(0, 0, StripSize, StripSize), new Vector2I(i % StripColumns * StripSize, i / StripColumns * StripSize));
        }
        marks.QueueFree();
        _body.Position = Vector3.Zero;
        _label.Position = new Vector3(0, 2.0f, 0);
        return strip;
    }

    /// <summary>
    /// Rolling up from a knockdown (Chan: "roll+back", "roll+forward/front"...): knocked down with the stick held that way, it
    /// rolls as soon as it can get up. The last frames lying, every frame of the roll, then the stance, one picture each.
    /// </summary>
    private async System.Threading.Tasks.Task<Image?> RollStrip(MoveInput stick, int view)
    {
        var book = new TechniqueBook(_techniques);
        var duel = new Duel(_rules, new Loadout(book), new Loadout(book), 0, 400);
        var me = duel.One;
        me.SetSize(FilmSizePct);
        var shown = new Mannequin { Visible = false };
        AddChild(shown);
        me.KnockDown();
        var frames = new List<(Pose pose, string label, (bool plant, bool rest) footing, Vector3 at)>();
        int after = 0;
        for (int tick = 0; tick < 400 && after < 8; tick++)
        {
            bool lying = me.State == FighterState.KnockedDown;
            duel.Step(SlotInput.None, SlotInput.None, stick, MoveInput.None);
            shown.Show(me, _sheet);
            bool rolling = me.State == FighterState.Rolling;
            if (!lying && !rolling) after++;
            if (lying && !me.CanGetUp && me.DownFrame < me.DownRules!.MinFrames - 3) continue;
            string label = rolling ? $"roll {me.GetUpFrame + 1}/{me.GetUpTotalFrames}" : me.State == FighterState.KnockedDown ? $"down {me.DownFrame}" : $"stand {after}";
            frames.Add((shown.LastPose!, $"{label}\n{me.XCm},{me.ZCm} cm", shown.LastFooting, new Vector3(me.ZCm / 100f, 0, -me.XCm / 100f)));
        }
        shown.QueueFree();
        int rows = (frames.Count + StripColumns - 1) / StripColumns;
        var strip = Image.CreateEmpty(StripSize * StripColumns, StripSize * rows, false, Image.Format.Rgb8);
        strip.Fill(Colors.White);
        _label.Visible = true;
        for (int i = 0; i < frames.Count; i++)
        {
            var (pose, label, footing, at) = frames[i];
            _body.Apply(pose, footing.plant, footing.rest);
            _body.Position = at;
            _label.Position = at + new Vector3(0, 2.0f, 0);
            _label.Text = label;
            _label.Modulate = Colors.Black;
            var shot = await Shot(Views[view] + at, StripSize, 0, Aim + at);
            strip.BlitRect(shot, new Rect2I(0, 0, StripSize, StripSize), new Vector2I(i % StripColumns * StripSize, i / StripColumns * StripSize));
        }
        _body.Position = Vector3.Zero;
        _label.Position = new Vector3(0, 2.0f, 0);
        return strip;
    }

    private enum Defend { None, Block, Perfect }

    /// <summary>A strip of a move that charges: tapped (None), held as you hold it, or held as an opponent shows it (the tell).</summary>
    private enum Charge { None, Held, Tell }

    /// <summary>
    /// A 防身 move against an opponent's 罗汉拳 (hits 1 and 2), frame by frame, both fighters in shot: a 硬气功 guard held through
    /// hit 1; a 化劲 parry blocking hits 1 and 2 in its window's plain part, or parrying hit 1 in its perfect part.
    /// </summary>
    private async System.Threading.Tasks.Task<Image> DefenceStrip(Technique guard, Defend defend, int view)
    {
        var book = new TechniqueBook(_techniques);
        var strike = book.Find("luohan_quan_1")!;
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, guard);
        var theirs = new Loadout(book);
        theirs.Assign(Slot.Square, strike);
        var duel = new Duel(_rules, mine, theirs, 0, strike.FullReachCm - 20, _rules.QiMax);
        var me = duel.One;
        me.SetSize(FilmSizePct);
        var foe = duel.Two;
        // A parry meets each strike this many frames into its window: the plain part after the perfect frames, or the perfect part.
        int aim = defend == Defend.Perfect ? guard.EarlyBlockFrames + guard.PerfectParryFrames / 2 : guard.EarlyBlockFrames + guard.PerfectParryFrames + 2;
        int lead = guard.StartupFrames + aim;
        const int StrikeAt = 8;
        int presses = 0, parries = 0, since = -1, idle = 0;
        var frames = new List<(Pose pose, string label, bool active, (bool plant, bool rest) footing, Foe foe)>();
        var shown = new Mannequin();
        var foeShown = new Mannequin();
        AddChild(shown);
        AddChild(foeShown);
        shown.Visible = false;
        foeShown.Visible = false;
        for (int tick = 0; tick < 240; tick++)
        {
            // The opponent strikes at StrikeAt, and chains hit 2 when blocking (on its first chain frame).
            bool foePress = tick == StrikeAt || defend == Defend.Block && guard.PerfectParryFrames > 0 && foe.InChainWindow && foe.StringHit < 2;
            var mineIn = SlotInput.None;
            if (guard.IsGuard)
                mineIn = tick == StrikeAt - 4 ? SlotInput.Press(Slot.Square) // raised just before the strike, held through it
                    : tick > StrikeAt - 4 && tick < StrikeAt + strike.StartupFrames + 16 ? SlotInput.Hold(Slot.Square) : SlotInput.None;
            else if (foe.State == FighterState.Startup && foe.Technique!.StartupFrames - foe.MoveFrame == lead && presses < (defend == Defend.Block ? 2 : 1))
            {
                mineIn = SlotInput.Press(Slot.Square);
                presses++;
            }
            duel.Step(mineIn, foePress ? SlotInput.Press(Slot.Square) : SlotInput.None, MoveInput.None, MoveInput.None);
            if (me.Parries != parries)
            {
                parries = me.Parries;
                since = 0;
            }
            else if (since >= 0) since++;
            bool calm = me.State == FighterState.Idle && foe.State == FighterState.Idle;
            idle = calm ? idle + 1 : 0;
            if (tick > StrikeAt && idle > 44) break; // long enough to see the guard hold and ease back
            shown.Show(me, _sheet);
            foeShown.Show(foe, _sheet);
            string label = Label(me, duel, true);
            if (since >= 0) label = (me.LastParry == ParryOutcome.PerfectParry ? "PARRY" : $"BLOCK {parries}") + $" +{since}\n" + label.Split('\n')[^1];
            frames.Add((shown.LastPose!, label, me.State == FighterState.Active, shown.LastFooting, Placed(me, foe, foeShown, duel)));
        }
        shown.QueueFree();
        foeShown.QueueFree();

        int rows = (frames.Count + StripColumns - 1) / StripColumns;
        var strip = Image.CreateEmpty(StripSize * StripColumns, StripSize * rows, false, Image.Format.Rgb8);
        strip.Fill(Colors.White);
        _label.Visible = true;
        _foe.Visible = true;
        for (int i = 0; i < frames.Count; i++)
        {
            var (pose, label, active, footing, them) = frames[i];
            _body.Apply(pose, footing.plant, footing.rest);
            ShowFoe(them);
            _label.Position = new Vector3(0, 2.2f, GrabAim.Z);
            _label.Text = label;
            _label.Modulate = active ? new Color(0.8f, 0.05f, 0.05f) : Colors.Black;
            var shot = await Shot(GrabAim + (Views[view] - Aim) * GrabCameraBack, StripSize, 0, GrabAim);
            strip.BlitRect(shot, new Rect2I(0, 0, StripSize, StripSize), new Vector2I(i % StripColumns * StripSize, i / StripColumns * StripSize));
        }
        _foe.Visible = false;
        _label.Position = new Vector3(0, 2.0f, 0);
        return strip;
    }

    /// <summary>The opponent in a grab strip, placed where it stands relative to the fighter (who stays at the middle, facing -Z).</summary>
    private sealed record Foe(Pose Pose, (bool plant, bool rest) Footing, Vector3 At, float Yaw, GripNow Grip, float Hop = 0);

    /// <summary>The opponent in a grab strip, placed, with its forearm in the fighter's hand if a grip holds it (小擒拿手, look only).</summary>
    private void ShowFoe(Foe them)
    {
        _foe.Transform = new Transform3D(new Basis(Vector3.Up, them.Yaw), them.At);
        var g = them.Grip;
        _foe.Grip = g.Permille > 0 ? (_body.GripPoint(g.Hand, g.ToHand, g.ToPermille / 1000f), g.Arm, g.Permille / 1000f) : null;
        _foe.Apply(them.Pose, them.Footing.plant, them.Footing.rest, hopUp: them.Hop);
    }

    private static Foe Placed(Fighter me, Fighter foe, Mannequin shown, Duel duel)
    {
        static Vector3 Floor(FloorPoint p) => new(p.X / (100f * FloorPoint.UnitsPerCm), 0, p.Z / (100f * FloorPoint.UnitsPerCm));
        static float Yaw(FloorPoint facing) => Mathf.Atan2(-facing.X, -facing.Z);
        float mine = Yaw(me.Facing);
        var at = new Basis(Vector3.Up, -mine) * (Floor(foe.Position) - Floor(me.Position));
        at.Y = (duel.HeightCm(foe) + duel.DashLiftCm(foe) + duel.HopLiftCm(foe) + duel.FallLiftCm(foe)) / 100f;
        return new Foe(shown.LastPose!, shown.LastFooting, at, Yaw(foe.Facing) - mine, GripHold.Of(foe, me), shown.HopUp);
    }

    /// <summary>What a strip frame's label says: the hit, the part of the move, how far through it, and how far it has moved.</summary>
    private static string Label(Fighter me, Duel duel, bool apart = false) => MoveReplay.Label(me, duel, apart);

    /// <summary>A square picture from <paramref name="from"/>, <paramref name="size"/> pixels across, raised <paramref name="up"/> metres.</summary>
    // The guard hand lock's strip: each moment filmed from the fighter's left and from behind it (camera, then where it looks,
    // in the fighter's own frame: it faces -Z, the opponent ahead).
    private static readonly (Vector3 eye, Vector3 aim)[] LockViews =
    {
        (new Vector3(-5.2f, 1.6f, -0.3f), new Vector3(0, 1.3f, -0.2f)),
        (new Vector3(-1.5f, 3.0f, 5.0f), new Vector3(0, 1.2f, -1.0f)),
    };

    private const int LockShotSize = 360;

    // The pictures' light floor and sky, and the arena's (Arena.BuildFloor, its environment), which the tells are filmed on.
    private static readonly Color PaperGround = new(0.62f, 0.62f, 0.60f), PaperSky = new(0.82f, 0.82f, 0.80f);
    private static readonly Color ArenaGround = new(0.45f, 0.38f, 0.30f), ArenaSky = new(0.16f, 0.17f, 0.20f);
    private Environment? _environment;
    private StandardMaterial3D? _ground;

    /// <summary>
    /// The guard hand's lock on the enemy's head (Chan; rules.csv guard_lock_steps, guard_lock_turn): the fighter stands in its
    /// stance 4 m from a standing opponent (orange), walks toward it step by step while its guard (left) arm turns to point at
    /// the opponent's head, stands, quick steps left (the lock holds), throws 罗汉拳 (it lets go at once), stands in the stance
    /// again (the stance's own arm: it has to walk to lock on again) and walks one step. Filmed live (the turn isn't in the
    /// pose) at each moment, from the fighter's left (top row) and from behind (bottom row); prints how far the arm is turned
    /// and how far off the head it points.
    /// </summary>
    private async System.Threading.Tasks.Task<Image> LockStrip()
    {
        var book = new TechniqueBook(_techniques);
        var mine = new Loadout(book);
        var punch = book.Find("luohan_quan_1");
        if (punch != null) mine.Assign(Slot.Square, punch);
        var duel = new Duel(_rules, mine, new Loadout(book), 0, 400);
        var me = duel.One;
        me.SetSize(FilmSizePct);
        var them = duel.Two;
        _body.GuardLockSteps = _rules.GuardLockSteps;
        _body.GuardLockTurn = _rules.GuardLockTurn;
        _body.NewFight();
        _foe.Visible = true;
        _label.Visible = true;
        _label.Modulate = Colors.Black;
        var shots = new List<Image>();

        void Tick(SlotInput press, MoveInput move)
        {
            duel.Step(press, SlotInput.None, move, MoveInput.None);
            Stand(_foe, them);
            _foe.Show(them, _sheet);
            Stand(_body, me);
            _body.Show(me, _sheet, _foe.HeadCentre);
        }

        void Wait(int ticks)
        {
            for (int i = 0; i < ticks; i++) Tick(SlotInput.None, MoveInput.None);
        }

        void Settle()
        {
            for (int i = 0; i < 300 && me.State != FighterState.Idle; i++) Tick(SlotInput.None, MoveInput.None);
        }

        async System.Threading.Tasks.Task Film(string what)
        {
            var head = _foe.HeadCentre;
            GD.Print($"pose shots: lock: {what}: locked {_body.GuardLock / 10}%, arm turned {_body.GuardTurnDegrees:0.0}°, "
                + $"pointing {_body.GuardAimOff(head):0.0}° off the head ({(head - _body.GlobalPosition).Length():0.00} m away)");
            var at = _body.GlobalPosition;
            var basis = _body.GlobalBasis;
            _label.Position = at + new Vector3(0, 2.3f, 0);
            _label.Text = $"{what}\nlock {_body.GuardLock / 10}%  arm {_body.GuardTurnDegrees:0}°";
            foreach (var (eye, aim) in LockViews)
                shots.Add(await Shot(at + basis * eye, LockShotSize, 0, at + basis * aim));
        }

        async System.Threading.Tasks.Task Walk(MoveInput way, int steps, string name)
        {
            int done = 0, last = -1;
            for (int tick = 0; tick < 2000 && done < steps; tick++)
            {
                Tick(SlotInput.None, way);
                // A step of one foot: half the walk cycle (past 500, or round past 999 to 0).
                int now = me.WalkStepPermille;
                if (last >= 0 && now >= 0 && (now < last || last < 500 && now >= 500))
                {
                    done++;
                    await Film($"{name} {done}");
                }
                last = now;
            }
        }

        Wait(30);
        await Film("stance");
        await Walk(MoveInput.WalkForward, _rules.GuardLockSteps, "step");
        Wait(40);
        await Film("standing");
        Tick(SlotInput.None, MoveInput.Step(StepDirection.Left));
        Wait(5);
        await Film("quick step");
        Settle();
        Wait(20);
        await Film("after it");
        Tick(SlotInput.Press(Slot.Square), MoveInput.None);
        Wait(4);
        await Film("罗汉拳");
        Settle();
        Wait(40);
        await Film("stance again");
        await Walk(MoveInput.WalkLeft, 1, "walk");

        int moments = shots.Count / LockViews.Length;
        var strip = Image.CreateEmpty(LockShotSize * moments, LockShotSize * LockViews.Length, false, Image.Format.Rgb8);
        for (int i = 0; i < shots.Count; i++)
            strip.BlitRect(shots[i], new Rect2I(0, 0, LockShotSize, LockShotSize),
                new Vector2I(i / LockViews.Length * LockShotSize, i % LockViews.Length * LockShotSize));

        _foe.Visible = false;
        _body.GuardLockSteps = 0;
        _body.NewFight();
        _body.Transform = Transform3D.Identity;
        _label.Position = new Vector3(0, 2.0f, 0);
        return strip;
    }

    /// <summary>
    /// The wind-up tells (brief F; Arena.ModelTell): for each wind-up colour (light, medium, heavy, energy, grab), the first
    /// move that has it, wound up from the stance and filmed live as you see an opponent on its first, middle and last startup
    /// frame (the colour builds up to the strike), one row per colour. The hero's model with --model; else the stick figure,
    /// painted as the arena paints it.
    /// </summary>
    private async System.Threading.Tasks.Task<Image?> TellStrip()
    {
        var book = new TechniqueBook(_techniques);
        var shots = new List<Image>();
        int rows = 0;
        // On the arena's colours, as the player sees them (a white flash reads against its dark sky, not against paper).
        if (_environment != null) _environment.BackgroundColor = ArenaSky;
        if (_ground != null) _ground.AlbedoColor = ArenaGround;
        _label.Visible = true;
        _label.Modulate = Colors.Black;
        foreach (var cue in new[] { WindUpCue.Light, WindUpCue.Medium, WindUpCue.Heavy, WindUpCue.Energy, WindUpCue.Grab })
        {
            var t = _techniques.FirstOrDefault(x => WindUpCues.Of(x) == cue && x.StartupFrames >= 3);
            if (t == null) continue;
            var mine = new Loadout(book);
            mine.Assign(Slot.Square, t);
            // Qi only for the energy move, which needs it: a full bar would empower the others (铁砂掌 armoured: amber).
            var duel = new Duel(_rules, mine, new Loadout(book), 0, 400, cue == WindUpCue.Energy ? _rules.QiMax : null, null);
            var me = duel.One;
            me.SetSize(FilmSizePct);
        me.SetSize(FilmSizePct);
            _body.NewFight();
            int[] film = { 0, t.StartupFrames / 2, t.StartupFrames - 1 };
            int filmed = 0;
            for (int tick = 0; tick < t.StartupFrames + 2 && filmed < film.Length; tick++)
            {
                duel.Step(tick == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
                Stand(_body, me);
                _body.Show(me, _sheet);
                var (color, amount) = Arena.ModelTell(me, duel.Tick);
                _body.Model?.Tell(color, amount);
                _body.Paint(amount > 0 ? color : new Color(0.30f, 0.62f, 0.50f), amount > 0 ? color : Colors.Black, amount);
                if (me.State != FighterState.Startup || me.MoveFrame != film[filmed]) continue;
                filmed++;
                var at = _body.GlobalPosition;
                _label.Position = at + new Vector3(0, 2.3f, 0);
                _label.Text = $"{t.Name}\n{cue}  frame {me.MoveFrame + 1}/{t.StartupFrames}  {amount:0.00}";
                shots.Add(await Shot(at + _body.GlobalBasis * Views[0], LockShotSize, 0, at + Aim));
            }
            if (filmed < film.Length)
            {
                GD.PushError($"pose shots: tells: {t.Id} ({cue}) didn't wind up");
                shots.RemoveRange(shots.Count - filmed, filmed);
                continue;
            }
            GD.Print($"pose shots: tells: {cue}: {t.Id}, {t.StartupFrames} startup frames");
            rows++;
        }
        _body.Model?.Tell(Colors.White, 0);
        _body.Paint(new Color(0.30f, 0.62f, 0.50f), Colors.Black, 0);
        if (_environment != null) _environment.BackgroundColor = PaperSky;
        if (_ground != null) _ground.AlbedoColor = PaperGround;
        _body.NewFight();
        _body.Transform = Transform3D.Identity;
        _label.Position = new Vector3(0, 2.0f, 0);
        if (rows == 0) return null;
        var strip = Image.CreateEmpty(LockShotSize * 3, LockShotSize * rows, false, Image.Format.Rgb8);
        for (int i = 0; i < shots.Count; i++)
            strip.BlitRect(shots[i], new Rect2I(0, 0, LockShotSize, LockShotSize), new Vector2I(i % 3 * LockShotSize, i / 3 * LockShotSize));
        return strip;
    }

    /// <summary>Puts a mannequin where <paramref name="f"/> stands, facing its way (as the arena does: the core's X and Z in metres).</summary>
    private static void Stand(Mannequin body, Fighter f) =>
        body.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-f.Facing.X, -f.Facing.Z)),
            new Vector3(f.Position.X / (100f * FloorPoint.UnitsPerCm), 0, f.Position.Z / (100f * FloorPoint.UnitsPerCm)));

    private async System.Threading.Tasks.Task<Image> Shot(Vector3 from, int size, float up = 0, Vector3? aim = null)
    {
        var rise = new Vector3(0, up, 0);
        _camera.LookAtFromPosition(from + rise, (aim ?? Aim) + rise);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var shot = GetViewport().GetTexture().GetImage();
        int side = Mathf.Min(shot.GetWidth(), shot.GetHeight());
        var square = shot.GetRegion(new Rect2I((shot.GetWidth() - side) / 2, (shot.GetHeight() - side) / 2, side, side));
        square.Resize(size, size);
        square.Convert(Image.Format.Rgb8);
        return square;
    }
}
