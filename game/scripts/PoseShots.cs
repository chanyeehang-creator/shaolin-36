using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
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
/// Run with "-- --pose-shots &lt;folder&gt; [pose or technique names...]"; with no names it renders every pose.
/// </summary>
public partial class PoseShots : Node3D
{
    private const int Size = 400;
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

    public PoseShots(PoseSheet sheet, Rules rules, IEnumerable<Technique> techniques, string folder, IEnumerable<string> names)
    {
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
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color(0.82f, 0.82f, 0.80f),
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new Color(1, 1, 1),
                AmbientLightEnergy = 0.45f,
            },
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), ShadowEnabled = true });
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.62f, 0.60f) },
        });
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.04f, 0.01f, 1.2f) },
            Position = new Vector3(0, 0.005f, -0.9f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.1f, 0.1f) },
        });
        AddChild(_body);
        _body.Paint(new Color(0.30f, 0.62f, 0.50f), Colors.Black, 0);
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
            // "walk+forward", "step+left/front", "jog+forward": walking, a quick step or jogging at ease that way (see MoveStrip).
            if (pose == null && plus > 0 && (id == "walk" || id == "step" || id == "jog") && view >= 0)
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
        _body.Apply(pose, plantFeet: name != "down");
        var sheet = Image.CreateEmpty(Size * Views.Length, Size, false, Image.Format.Rgb8);
        for (int v = 0; v < Views.Length; v++)
            sheet.BlitRect(await Shot(Views[v], Size), new Rect2I(0, 0, Size, Size), new Vector2I(v * Size, 0));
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
        var foe = duel.Two;
        me.ShowsChargeEarly = charge == Charge.Tell;
        bool withFoe = grab || charge != Charge.None;

        var frames = new List<(Pose pose, string label, bool active, (bool plant, bool rest) footing, float up, Foe? foe)>();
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
            int up = duel.HeightCm(me) + duel.DashLiftCm(me);
            frames.Add((shown.LastPose!, label, me.State == FighterState.Active && !me.IsHolding, shown.LastFooting, up / 100f,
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
            var (pose, label, active, footing, up, them) = frames[i];
            _body.Apply(pose, footing.plant, footing.rest);
            // In the air the fighter rises, and the camera and the label with it (not in a grab strip: both are in shot).
            _body.Position = new Vector3(0, up, 0);
            _foe.Visible = them != null;
            if (them != null)
            {
                _foe.Apply(them.Pose, them.Footing.plant, them.Footing.rest);
                _foe.Transform = new Transform3D(new Basis(Vector3.Up, them.Yaw), them.At);
            }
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
    /// <see cref="Views"/>[<paramref name="view"/>]. A walk ("walk") holds the stick for two steps and their pauses (rules.csv
    /// walk_step_*), then lets go; a quick step ("step": forward, back, left or right only) taps it once; a jog ("jog") roams
    /// (no enemy about: standing at ease first, unfilmed), holds the stick for one and a half jog cycles (jog_stride), then lets
    /// go. The camera follows the body over a floor marked every 10 cm (the line through the start darker), so a planted foot
    /// shows standing still on its mark.
    /// </summary>
    private async System.Threading.Tasks.Task<Image?> MoveStrip(string kind, MoveInput stick, int view)
    {
        bool walk = kind != "step", jog = kind == "jog";
        var step = stick.Forward > 0 && stick.Right == 0 ? StepDirection.Forward : stick.Forward < 0 && stick.Right == 0 ? StepDirection.Back
            : stick.Right < 0 && stick.Forward == 0 ? StepDirection.Left : stick.Right > 0 && stick.Forward == 0 ? StepDirection.Right : StepDirection.None;
        if (!walk && step == StepDirection.None)
        {
            GD.PushError("pose shots: a quick step goes forward, back, left or right");
            return null;
        }
        var book = new TechniqueBook(_techniques);
        var duel = new Duel(_rules, new Loadout(book), new Loadout(book), 0, 400);
        var me = duel.One;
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
        int cycle = 2 * _rules.WalkStepFrames + _rules.WalkStepPause;
        int walkTicks = jog ? _rules.JogStride * 3 * Shaolin36.Core.Sim.TicksPerSecond / (2 * _rules.WalkSpeed) : walk ? 2 * cycle : 0;
        int settle = jog ? PoseTracker.JogEaseFrames + 3 : PoseTracker.WalkEaseFrames + 3;
        var frames = new List<(Pose pose, string label, (bool plant, bool rest) footing, Vector3 at)>();
        int still = 0;
        for (int tick = 0; tick < 200 && still < settle; tick++)
        {
            var move = walk ? tick < walkTicks ? stick : MoveInput.None : tick == 0 ? MoveInput.Step(step) : MoveInput.None;
            duel.Step(SlotInput.None, SlotInput.None, move, MoveInput.None);
            shown.Show(me, _sheet);
            bool moving = walk ? tick < walkTicks : me.State == FighterState.QuickStep;
            if (!moving) still++;
            // Frames into this step, its follow and the pause (1 to cycle).
            int r = tick % cycle + 1, n = _rules.WalkStepFrames;
            string doing = jog ? $"jog {tick + 1}" : r <= n ? $"step {r}" : r <= 2 * n ? $"follow {r - n}" : $"pause {r - 2 * n}";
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
            _foe.Apply(them.Pose, them.Footing.plant, them.Footing.rest);
            _foe.Transform = new Transform3D(new Basis(Vector3.Up, them.Yaw), them.At);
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
    private sealed record Foe(Pose Pose, (bool plant, bool rest) Footing, Vector3 At, float Yaw);

    private static Foe Placed(Fighter me, Fighter foe, Mannequin shown, Duel duel)
    {
        static Vector3 Floor(FloorPoint p) => new(p.X / (100f * FloorPoint.UnitsPerCm), 0, p.Z / (100f * FloorPoint.UnitsPerCm));
        static float Yaw(FloorPoint facing) => Mathf.Atan2(-facing.X, -facing.Z);
        float mine = Yaw(me.Facing);
        var at = new Basis(Vector3.Up, -mine) * (Floor(foe.Position) - Floor(me.Position));
        at.Y = (duel.HeightCm(foe) + duel.DashLiftCm(foe) + duel.FallLiftCm(foe)) / 100f;
        return new Foe(shown.LastPose!, shown.LastFooting, at, Yaw(foe.Facing) - mine);
    }

    /// <summary>What a strip frame's label says: the hit, the part of the move, how far through it, and how far it has moved.</summary>
    private static string Label(Fighter me, Duel duel, bool apart = false)
    {
        var t = me.Technique;
        string moved = $"{me.XCm:+0;-0;+0} cm" + (me.ZCm != 0 ? $" side {me.ZCm:+0;-0}" : "");
        int up = duel.HeightCm(me) + duel.DashLiftCm(me);
        if (up > 0) moved += $" up {up}";
        if (t != null && t.IsGrab || apart) moved = $"{duel.DistanceCm} cm apart";
        if (t == null) return me.SteppingBack ? $"step back\n{moved}" : $"done\n{moved}";
        string part;
        int at, of;
        int start = t.StartupFrames + t.ActiveFrames;
        if (me.IsHolding)
        {
            part = me.GrabHitsDone == 0 ? "hold" : $"strike {me.GrabHitsDone}";
            at = me.HoldFrame;
            of = t.HoldFrames;
        }
        else if (me.AfterHold != HoldEnd.None && me.State == FighterState.Recovery)
        {
            part = me.AfterHold == HoldEnd.Thrown ? "THROW" : me.AfterHold == HoldEnd.LastStrike ? $"strike {t.GrabHits}" : "let go";
            at = me.MoveFrame - start;
            of = t.RecoveryFrames;
        }
        else
        {
            part = me.State == FighterState.Startup ? "wind-up" : me.State == FighterState.Active ? "HIT" : "recovery";
            of = me.State == FighterState.Startup ? t.StartupFrames : me.State == FighterState.Active ? t.ActiveFrames : t.RecoveryFrames;
            at = me.State == FighterState.Startup ? me.MoveFrame : me.State == FighterState.Active ? me.MoveFrame - t.StartupFrames : me.MoveFrame - start;
            if (!t.IsGrab) part = $"hit {me.StringHit} {part}";
            if (me.ChargedFrom != null) part = $"charged {part}";
        }
        return $"{part} {at + 1}/{of}\n{moved}";
    }

    /// <summary>A square picture from <paramref name="from"/>, <paramref name="size"/> pixels across, raised <paramref name="up"/> metres.</summary>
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
