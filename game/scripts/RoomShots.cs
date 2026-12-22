using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;

namespace Shaolin36.Game;

/// <summary>
/// Pictures of the test chamber (ChamberRoom) from the fight camera, for checking its layout ("-- --room-shots [folder]"):
/// the hero model and a stick-figure opponent in their stance at a fight's start, circling, backed against each wall and in a
/// corner, roaming to the doors, a boss-size chamber and an overview; then the frame time on this machine with and without the
/// chamber. The camera follows the arena's own rule (ArenaFeel.FollowCamera: 4.4 m behind you, 2.2 m to your right, 3.5 m up,
/// looking at the opponent; roaming, straight behind you). Two close-ups (a side rack, the far doors) show the ink paint's
/// detail; the frame times compare the ink paint, the grey blocks (F7) and the plain floor.
/// </summary>
public partial class RoomShots : Node3D
{
    private readonly PoseSheet _poses;
    private readonly HandSheet _hands;
    private readonly FaceSheet? _face;
    private readonly int _widthCm, _bossWidthCm;
    private readonly string _folder;
    private readonly Mannequin _me = new(), _them = new();
    private readonly Camera3D _camera = new() { Fov = 55 };
    private ChamberRoom _room = null!;
    private readonly FootShadow _myShadow = new(1), _theirShadow = new(2);
    private readonly FigureLines _myLines = new(FighterModel.HeroFigure);

    private readonly List<double> _frames = new();
    private bool _timing;

    public RoomShots(PoseSheet poses, HandSheet hands, FaceSheet? face, int widthCm, int bossWidthCm, string folder)
    {
        _poses = poses;
        _hands = hands;
        _face = face;
        _widthCm = widthCm;
        _bossWidthCm = bossWidthCm;
        _folder = folder;
    }

    public override async void _Ready()
    {
        DisplayServer.WindowSetSize(new Vector2I(1280, 720));
        AddChild(new WorldEnvironment { Environment = InkPage.World() });
        AddChild(InkPage.Sun());
        AddChild(_myShadow);
        AddChild(_theirShadow);
        AddChild(_myLines);
        AddChild(_camera);
        AddChild(_me);
        AddChild(_them);
        _me.Paint(Brand.Malachite.Paper, Brand.Ink.Paper, 0);
        _them.Paint(Brand.Ochre.Paper, Brand.Ink.Paper, 0);
        var model = FighterModel.Load(FighterModel.HeroPath, _hands, _face, out var problem);
        if (model != null)
        {
            _me.AddChild(model);
            _me.Model = model;
            _me.FigureVisible = false;
        }
        else GD.PushError($"room shots: {problem}");
        Build(_widthCm, 2);
        DirAccess.MakeDirRecursiveAbsolute(_folder);

        float h = _widthCm / 200f;
        // name, you, them, roam (the doors unlocked), free camera (eye, look) or none
        var shots = new List<(string name, Vector2 me, Vector2 them, bool roam)>
        {
            ("1_fight_start", new(-1.5f, 0), new(1.5f, 0), false),
            ("2_circled_side", new(0, -1.5f), new(0, 1.5f), false),
            ("3_circled_other_side", new(0, 1.5f), new(0, -1.5f), false),
            ("4_your_back_to_the_way_in", new(-h + 0.3f, 0.5f), new(-h + 3f, 0), false),
            ("5_your_back_to_the_side", new(0.5f, -h + 0.3f), new(0, -h + 3f), false),
            ("6_corner", new(-h + 0.4f, -h + 0.4f), new(-h + 2.5f, -h + 2.5f), false),
            ("7_them_at_the_doors", new(h - 3.2f, 0.4f), new(h - 0.4f, 0), false),
            ("8_roam_to_the_doors", new(0, 0), new(99, 0), true),
            // Touching the room (Chan, 2026-12-21: what a fighter touches must stay): at the way out's door, your shoulder to
            // the side, and them pressed into the far wall.
            ("15_you_touch_the_way_out", new(h, ChamberRoom.DoorZ(0, 2)), new(99, 0), true),
            ("16_your_shoulder_to_the_side", new(h - 2.5f, h), new(99, 0), true),
            ("17_them_pressed_into_the_wall", new(h - 3f, -1.6f), new(h, -2.2f), false),
        };
        foreach (var s in shots) await Shot(s.name, s.me, s.them, s.roam);
        await Overview("9_overview");
        // Close-ups of the paint: a side rack across the aisle, and the far wall's doors.
        Stand(new(-1.5f, 0), new(1.5f, 0), false);
        await Look("13_rack_close", new Vector3(0.9f, 1.7f, h - 1.4f), new Vector3(-0.2f, 1.4f, h + 1.6f));
        await Look("14_doors_close", new Vector3(h - 4.2f, 1.9f, -1.2f), new Vector3(h, 2.3f, 0.2f));
        // The far wall has exactly the chamber's ways out (Chan): one (before the mini boss and the boss) and three.
        Build(_widthCm, 1);
        await Shot("8b_one_door", new(0, 0), new(99, 0), true);
        Build(_widthCm, 3);
        await Shot("8c_three_doors", new(0, 0), new(99, 0), true);
        // The boss's bigger floor (no way out: the win ends the run).
        Build(_bossWidthCm, 0);
        float bh = _bossWidthCm / 200f;
        await Shot("10_boss_chamber_start", new(-1.5f, 0), new(1.5f, 0), false);
        await Shot("11_boss_chamber_corner", new(-bh + 0.4f, -bh + 0.4f), new(-bh + 2.5f, -bh + 2.5f), false);
        await Overview("12_boss_overview");

        // Frame time, with and without the chamber, the camera circling a fight as it would.
        Build(_widthCm, 2);
        var (meshes, triangles, shadowed) = Count(_room);
        GD.Print($"room shots: the chamber is {meshes} meshes, {triangles} triangles ({shadowed} of them casting shadows)");
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var inked = await Measure(true);
        _room.Inked = false;
        var blocks = await Measure(true);
        _room.Inked = true;
        var without = await Measure(false);
        GD.Print($"room shots: frame time with the inked chamber: average {inked.avg:0.0} ms, worst 5% {inked.worst:0.0} ms; grey blocks: average {blocks.avg:0.0} ms, worst 5% {blocks.worst:0.0} ms; plain floor: average {without.avg:0.0} ms, worst 5% {without.worst:0.0} ms");
        GD.Print($"room shots: pictures in {_folder}");
        GetTree().Quit();
    }

    private void Build(int widthCm, int exits)
    {
        if (_room != null)
        {
            RemoveChild(_room);
            _room.QueueFree();
        }
        _room = new ChamberRoom(widthCm, exits);
        AddChild(_room);
    }

    /// <summary>Both fighters in their stance at <paramref name="me"/> and <paramref name="them"/> (metres on the floor), facing each other.</summary>
    private void Stand(Vector2 me, Vector2 them, bool roam)
    {
        var a = new Vector3(me.X, 0, me.Y);
        var b = new Vector3(them.X, 0, them.Y);
        var face = roam ? Vector3.Right : (b - a).Normalized();
        _me.Transform = new Transform3D(Basis.LookingAt(face, Vector3.Up), a);
        _me.Apply(_poses.Stance);
        _them.Visible = !roam;
        if (!roam)
        {
            _them.Transform = new Transform3D(Basis.LookingAt(-face, Vector3.Up), b);
            _them.Apply(_poses.Stance);
        }
        _theirShadow.Visible = !roam;
        Cast(_myShadow, _me);
        if (!roam) Cast(_theirShadow, _them);
    }

    private static void Cast(FootShadow shadow, Mannequin body)
    {
        System.Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        body.BodyPoints(points);
        shadow.Under(points, 1);
    }

    /// <summary>Puts the camera where the fight (or roaming) camera would be, and hides what's in its way.</summary>
    private void Aim(Vector3 me, Vector3 them, bool roam)
    {
        var forward = roam ? Vector3.Right : new Vector3(them.X - me.X, 0, them.Z - me.Z).Normalized();
        var right = new Vector3(-forward.Z, 0, forward.X);
        var eye = roam ? me - forward * 4.4f + Vector3.Up * 3.5f : me - forward * 4.4f + right * 2.2f + Vector3.Up * 3.5f;
        var look = roam ? me + forward * 3f + Vector3.Up * 0.9f : them + Vector3.Up * 0.9f;
        _camera.Position = eye;
        _camera.LookAt(look, Vector3.Up);
        var chest = new Vector3(0, 1.2f, 0);
        if (roam) _room.Cutaway(eye, 1, me + chest);
        else _room.Cutaway(eye, 1, me + chest, them + chest);
    }

    private async System.Threading.Tasks.Task Shot(string name, Vector2 me, Vector2 them, bool roam)
    {
        Stand(me, them, roam);
        if (roam) _room.UnlockExits();
        else _room.LockAll();
        Aim(new Vector3(me.X, 0, me.Y), new Vector3(them.X, 0, them.Y), roam);
        await Save(name);
    }

    private async System.Threading.Tasks.Task Overview(string name)
    {
        Stand(new(-1.5f, 0), new(1.5f, 0), false);
        float h = _room.Half;
        _room.Cutaway(new Vector3(0, -100, 0), 1);   // nothing hidden
        _camera.Position = new Vector3(-h - 0.7f, 4.9f, -h - 1.5f);
        _camera.LookAt(new Vector3(h * 0.4f, 0.5f, h * 0.3f), Vector3.Up);
        await Save(name);
    }

    /// <summary>Meshes and triangles under <paramref name="node"/>, and the triangles that cast shadows.</summary>
    private static (int meshes, int triangles, int shadowed) Count(Node node)
    {
        int meshes = 0, triangles = 0, shadowed = 0;
        foreach (var child in node.GetChildren())
        {
            if (child is MeshInstance3D mi && mi.Mesh != null && mi.Mesh.GetSurfaceCount() > 0)
            {
                int t = 0;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                    t += ((int[])mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Index]).Length / 3;
                meshes++;
                triangles += t;
                if (mi.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off) shadowed += t;
            }
            var (m, tr, sh) = Count(child);
            meshes += m;
            triangles += tr;
            shadowed += sh;
        }
        return (meshes, triangles, shadowed);
    }

    /// <summary>A free camera at <paramref name="eye"/> looking at <paramref name="at"/>, nothing hidden.</summary>
    private async System.Threading.Tasks.Task Look(string name, Vector3 eye, Vector3 at)
    {
        _room.Cutaway(new Vector3(0, -100, 0), 1);
        _camera.Position = eye;
        _camera.LookAt(at, Vector3.Up);
        await Save(name);
    }

    private async System.Threading.Tasks.Task Save(string name)
    {
        for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        image.SavePng(System.IO.Path.Combine(_folder, name + ".png"));
    }

    /// <summary>Average and worst-5% frame times (ms) over 300 frames, the camera circling a fight.</summary>
    private async System.Threading.Tasks.Task<(double avg, double worst)> Measure(bool room)
    {
        _room.Visible = room;
        Stand(new(-1.5f, 0), new(1.5f, 0), false);
        for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _frames.Clear();
        _timing = true;
        for (int i = 0; i < 300; i++)
        {
            float a = i / 300f * Mathf.Tau;
            var me = new Vector3(-1.5f * Mathf.Cos(a), 0, -1.5f * Mathf.Sin(a));
            Aim(me, -me, false);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _timing = false;
        _room.Visible = true;
        var sorted = _frames.Skip(5).OrderBy(x => x).ToList();
        if (sorted.Count == 0) return (0, 0);
        return (sorted.Average(), sorted.Skip((int)(sorted.Count * 0.95)).Average());
    }

    public override void _Process(double delta)
    {
        if (_me.Model != null && _camera.IsInsideTree())
        {
            System.Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
            _me.BodyPoints(points);
            _myLines.Frame(_camera, points, 1, true);
        }
        if (_timing) _frames.Add(delta * 1000);
    }
}
