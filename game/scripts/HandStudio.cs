using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;
using PoseJoint = Shaolin36.Core.Poses.Joint;

namespace Shaolin36.Game;

/// <summary>
/// Hand studio (手型工作室): the hero's 3D model frozen in any key of any move, with each hand's shape and wrist adjustable by
/// mouse, keys or gamepad. Modes: fist, palm, sword fingers (剑指), claw, and free (every finger joint); the arm and elbow too,
/// by where the hand is (ArmReach works the angles out) or by their angles; each leg and knee (Chan, 2026-12-10), by where the
/// foot is and which way the knee and toes turn (LegReach, Chan 2026-12-15) or by their angles; and the hips', chest's and
/// head's turn, bend and tilt (the body, one for the key; Chan, 2026-12-15). A key has five parts, each shown, saved, undone,
/// copied and pasted on its own (Chan, 2026-12-17): 右手 the right hand, 左手 the left hand, 右腿 the right leg, 左腿 the left
/// leg and 身体 the body (Tab: the other side, T: hand or leg, B: the body). A part with changes not saved shows "●" in orange
/// on its button, before its key and move in the lists, and in the not-saved line under the part buttons; Save all
/// (Ctrl+Shift+S) writes every one of them in one go. A key the game shows in the air (a 轻功's leap or jump) is frozen in the
/// air as the game holds it at that moment, not stood on the floor. The panel shows the numbers as they would go into
/// poses.csv and hands.csv; Save writes them there (a shape that isn't one of the sheet's own
/// forms becomes a form of its own, named after the key and hand, with the studio's settings in a comment above it so it
/// reopens in the same mode).
/// Run with "-- --hand-studio [pose]" (scripts\hand-studio.bat). "--do "cmd; cmd..."" runs commands first (pose, hand, mode,
/// set, view [hand|face|body], orbit, zoom, numbers [on|off], panels [on|off], grip [on|off], replay [move], speed, frame, play, pause, opponent, endreplay,
/// wait [seconds], shot, save, saveall, unsaved, swings, undo, copy, paste, armcheck, legcheck, quit; "hand r|l", "leg r|l" and "body"
/// pick the part), for checks without a mouse. The replay is in HandStudioReplay.cs.
/// </summary>
public partial class HandStudio : Node3D
{
    private enum Mode { Fist, Palm, Sword, Claw, Free }

    private static readonly string[] ModeKeys = { "fist", "palm", "sword", "claw", "free" };
    private static readonly string[] ModeTitles = { "拳 Fist", "掌 Palm", "剑指 Sword", "爪 Claw", "自由 Free" };
    private static readonly string[] BaseForms = { "relaxed", "fist", "palm", "open", "sword", "dragon", "tiger" };
    private static readonly Finger[] Four = { Finger.Index, Finger.Middle, Finger.Ring, Finger.Pinky };
    private static readonly Finger[] Thumbs = { Finger.Thumb1, Finger.Thumb2, Finger.Thumb3 };
    private static readonly string[] FingerTitles = { "拇指 thumb", "食指 index", "中指 middle", "无名指 ring", "小指 little" };
    private static readonly string[] SideTitles = { "右手 right hand", "左手 left hand" };

    // A fist with the thumb lying along the index finger's side (the fist mode's thumb at 0).
    private static readonly ThumbAim[] ThumbBeside = { new(850, 470, -190), new(900, 420, 100), new(880, 400, 250) };
    // A claw's thumb curled hard into the palm (the claw mode's thumb at 100).
    private static readonly ThumbAim[] ThumbCurled = { new(650, 400, -550), new(450, 850, -200), new(100, 950, 300) };
    // Fingers spread as wide as they go (the palm mode's spread at 100).
    private static readonly int[] WideSpread = { -16, 0, 13, 26 };

    private const int PanelWidth = 500;
    private const float HandDistance = 0.7f, BodyDistance = 3.4f;

    /// <summary>One adjustable setting: a row on the panel.</summary>
    private sealed class Param
    {
        public Param(string key, string title, int min, int max, System.Func<HandEdit, int> get, System.Action<HandEdit, int> set,
            System.Func<int, string>? show = null, bool shape = true, bool rebuild = false)
        {
            Key = key;
            Title = title;
            Min = min;
            Max = max;
            Get = get;
            Set = set;
            Show = show ?? (v => v.ToString());
            Shape = shape;
            Rebuild = rebuild;
        }

        public string Key { get; }
        public string Title { get; }
        public int Min { get; }
        public int Max { get; }
        public System.Func<HandEdit, int> Get { get; }
        public System.Action<HandEdit, int> Set { get; }
        public System.Func<int, string> Show { get; }

        /// <summary>Changes the hand's shape (else the wrist, or only which finger the rows show).</summary>
        public bool Shape { get; }

        /// <summary>Changes which rows there are (the free mode's finger and thumb bone).</summary>
        public bool Rebuild { get; }

        /// <summary>Changes the arm and elbow (the key's arm rows).</summary>
        public bool Arm { get; init; }

        /// <summary>Changes the leg and knee (the key's leg rows).</summary>
        public bool Leg { get; init; }

        /// <summary>Changes the hips, chest or head (the key's body rows, shared by both sides).</summary>
        public bool Torso { get; init; }

        /// <summary>How far one press of a key or the D-pad moves it.</summary>
        public int Step { get; init; } = 1;

        /// <summary>The heading the row sits under.</summary>
        public string Group { get; set; } = "";
    }

    /// <summary>One hand of one key being edited: its mode and settings, the shape they make and the wrist.</summary>
    private sealed class HandEdit
    {
        public string Pose = "";
        public int Side;
        public Mode Mode;
        public readonly Dictionary<Mode, int[]> Values = new();
        public int[] Wrist = new int[3];
        public int[] DataWrist = new int[3];
        public string DataForm = HandMix.RelaxedForm;
        public HandForm Form = new("studio");
        public HandForm Free = new("studio");
        public int[] Arm = new int[3], DataArm = new int[3];
        public int Elbow, DataElbow;
        // The leg on this hand's side (Chan, 2026-12-10: legs too, to shape 瞬身术's keys): its pitch, yaw and roll, and the knee's bend.
        public int[] Leg = new int[3], DataLeg = new int[3];
        public int Knee, DataKnee;
        // The knee's roll: how many cm the foot stays off the floor while the other stands (Pose.StepLift; Chan, 2026-12-15:
        // 罗汉拳 s2's back foot up on its toes). 0 stands on it.
        public int FootUp, DataFootUp;
        public bool LegDiffers => !Leg.SequenceEqual(DataLeg) || Knee != DataKnee || FootUp != DataFootUp;
        public bool ShapeEdited, WristEdited, ArmEdited, LegEdited;
        /// <summary>The hand part (its shape, wrist, arm and elbow) has changes not saved; the leg is a part of its own.</summary>
        public bool HandEdited => ShapeEdited || WristEdited || ArmEdited;
        // The key's hips, chest and head (Chan, 2026-12-15): one for the key, shared by its two hands' edits, and edited, saved
        // and undone as the body part of its own (its edit isn't this hand's).
        public TorsoEdit Torso = new();
        public int FreeFinger = 1, ThumbBone;
        public bool Edited => ShapeEdited || WristEdited || ArmEdited || LegEdited;

        /// <summary>+1 for the right arm, -1 for the left (ArmReach's side).</summary>
        public int Sign => Side == 0 ? 1 : -1;
    }

    /// <summary>A key's hips, chest and head (pitch, yaw, roll each, in that order), as edited and as the sheet has them.</summary>
    private sealed class TorsoEdit
    {
        public static readonly PoseJoint[] Parts = { PoseJoint.Hips, PoseJoint.Chest, PoseJoint.Head };
        public int[] Values = new int[9], Data = new int[9];
        public bool Edited => !Values.SequenceEqual(Data);
        public void Reset() => Values = (int[])Data.Clone();
    }

    private readonly Dictionary<string, TorsoEdit> _torsos = new();

    /// <summary>
    /// The parts of a key, each shown, saved, undone, copied and pasted on its own: a hand (its shape, wrist, arm and elbow), a
    /// leg (the leg and knee; Chan, 2026-12-17: hands and legs apart, each side apart) or the body (the hips, chest and head, one
    /// for the key; Chan, 2026-12-15: "a category of its own", copied and pasted across keys).
    /// </summary>
    private enum Part { Hand, Leg, Body }

    private Part _part = Part.Hand;
    private bool _bodyPart => _part == Part.Body;
    private bool _legPart => _part == Part.Leg;
    private readonly Button[] _partButtons = new Button[5];
    private static readonly string[] PartTitles = { "右手 Right hand", "左手 Left hand", "右腿 Right leg", "左腿 Left leg", "身体 Body (hips, chest, head)" };
    private static readonly string[] PartShort = { "右手", "左手", "右腿", "左腿", "身体" };
    private static readonly string BodyTitle = PartTitles[4];

    /// <summary>The part's place among the part buttons (0-4: right hand, left hand, right leg, left leg, body).</summary>
    private static int PartIndex(Part part, int side) => part == Part.Body ? 4 : (part == Part.Leg ? 2 : 0) + side;

    /// <summary>One part of one key: what a part button, the not-saved list and Save all point at.</summary>
    private readonly record struct PartRef(string Pose, Part Part, int Side)
    {
        public int Index => PartIndex(Part, Side);
    }

    /// <summary>Every part of every key with changes not saved, in the sheet's order of keys, then right hand to body.</summary>
    private List<PartRef> UnsavedParts()
    {
        var list = new List<PartRef>();
        foreach (var key in _keys)
        {
            var hands = new HandEdit?[2];
            for (int side = 0; side < 2; side++) hands[side] = _edits.TryGetValue(Key(key, side), out var e) ? e : null;
            for (int side = 0; side < 2; side++)
                if (hands[side] is { HandEdited: true }) list.Add(new PartRef(key, Part.Hand, side));
            for (int side = 0; side < 2; side++)
                if (hands[side] is { LegEdited: true }) list.Add(new PartRef(key, Part.Leg, side));
            if (_torsos.TryGetValue(key, out var torso) && torso.Edited) list.Add(new PartRef(key, Part.Body, 0));
        }
        return list;
    }

    /// <summary>True if that part of that key has changes not saved.</summary>
    private bool IsUnsaved(string pose, Part part, int side) => part switch
    {
        Part.Body => _torsos.TryGetValue(pose, out var t) && t.Edited,
        Part.Leg => _edits.TryGetValue(Key(pose, side), out var e) && e.LegEdited,
        _ => _edits.TryGetValue(Key(pose, side), out var h) && h.HandEdited,
    };

    /// <summary>How many parts (hands, legs, bodies) have changes not saved.</summary>
    private int Unsaved => UnsavedParts().Count;

    /// <summary><paramref name="pose"/> with the body edit of key <paramref name="name"/> put in, if it has one.</summary>
    private Pose WithTorso(Pose pose, string name)
    {
        if (!_torsos.TryGetValue(name, out var torso) || !torso.Edited) return pose;
        for (int i = 0; i < TorsoEdit.Parts.Length; i++)
            pose = pose.With(TorsoEdit.Parts[i], torso.Values[i * 3], torso.Values[i * 3 + 1], torso.Values[i * 3 + 2]);
        return pose;
    }

    /// <summary>Shows <paramref name="part"/> of the key being edited: a hand or a leg on <paramref name="side"/> (0 right, 1 left), or the body.</summary>
    private void ShowPart(Part part, int side)
    {
        // a leg or the body: the camera stands back to show it all (F comes in close); a hand: in close on the hand
        if (part != Part.Hand && _part == Part.Hand) _handView = false;
        if (part == Part.Hand && _part != Part.Hand) _handView = true;
        _part = part;
        Open(_edit.Pose, side);
    }

    /// <summary>The key's body edit (made from the sheet the first time), shared by both its hands.</summary>
    private TorsoEdit TorsoOf(string pose)
    {
        if (_torsos.TryGetValue(pose, out var torso)) return torso;
        var p = _poses.Find(pose)!;
        torso = new TorsoEdit();
        for (int i = 0; i < TorsoEdit.Parts.Length; i++)
        {
            torso.Data[i * 3] = p.Pitch(TorsoEdit.Parts[i]);
            torso.Data[i * 3 + 1] = p.Yaw(TorsoEdit.Parts[i]);
            torso.Data[i * 3 + 2] = p.Roll(TorsoEdit.Parts[i]);
        }
        torso.Reset();
        return _torsos[pose] = torso;
    }

    private readonly Dictionary<string, HandForm> _base = new();
    private readonly List<(string id, string title, List<string> keys)> _moves = new();
    private readonly List<string> _keys = new();
    private readonly Dictionary<string, HandEdit> _edits = new();
    private readonly string _posesPath, _handsPath;
    private readonly Dictionary<string, string> _titles = new();
    private readonly string? _script;
    private readonly List<Technique> _techniques;
    private PoseSheet _poses;
    private HandSheet _hands;
    private readonly FaceSheet? _face;
    private string _posesText, _handsText;
    private HandEdit _edit = new();

    private readonly Mannequin _body = new();
    private FighterModel? _model;
    private readonly Camera3D _camera = new() { Fov = 35, Near = 0.02f, Current = true };
    private float _yaw = 150, _pitch = 12, _handDistance = HandDistance, _bodyDistance = BodyDistance;
    private bool _handView = true, _closeWarned;
    // The face view (H, or "view face"): the camera on the head at the hand view's distance, to check the drawn face.
    private bool _faceView;
    private int _snapFrames = 2, _frameIn = 2;
    private Vector3 _focus;
    private MouseButton _drag = MouseButton.None;
    private readonly float[] _wristCarry = new float[3];
    private float _padRepeat;

    private List<Param> _params = new();
    private int _selected, _shownMove = -1;
    private VBoxContainer _rows = null!;
    private readonly List<(Label title, HSlider slider, Label value)> _rowWidgets = new();
    private OptionButton _moveList = null!, _keyList = null!;
    private readonly Button[] _modeButtons = new Button[5];
    private Label _unsavedLine = null!;
    private Button _saveAllButton = null!;
    private Label _heading = null!, _numbers = null!, _status = null!;
    private PanelContainer _numbersBox = null!;
    private PanelContainer _sidePanel = null!;
    private ScrollContainer _scroll = null!;
    private readonly List<Control> _rowBoxes = new();
    private Vector3 _dragHand;
    private float _dragSwing;
    private Vector3 _dragFoot;
    private float _dragTurn;
    private bool _holdFocus;

    /// <param name="poses">The pose sheet as loaded (its text is re-read from <paramref name="posesPath"/> to save into).</param>
    /// <param name="hands">The hand forms as loaded.</param>
    /// <param name="techniques">The moves, for their names in the picker.</param>
    /// <param name="startPose">The key to open, e.g. "stance" or "luohan_quan_1.strike".</param>
    /// <param name="script">Commands to run first ("pose stance; mode fist; set grip 90; shot a.png; quit"), or null.</param>
    public HandStudio(PoseSheet poses, HandSheet hands, IEnumerable<Technique> techniques, string posesPath, string handsPath,
        string startPose, string? script, FaceSheet? face = null, Rules? rules = null)
    {
        _face = face;
        _rules = rules;
        _poses = poses;
        _hands = hands;
        _posesPath = ProjectSettings.GlobalizePath(posesPath);
        _handsPath = ProjectSettings.GlobalizePath(handsPath);
        _posesText = System.IO.File.ReadAllText(_posesPath);
        _handsText = System.IO.File.ReadAllText(_handsPath);
        _script = script;
        _techniques = techniques.ToList();
        foreach (var t in _techniques) _titles[t.Id] = t.Name;
        _titles["states"] = "站架与受击 stance and states";
        _titles["jog"] = "慢跑 jog";
        // Chan's reaction polish (Dec 2026): the state timelines and the hit reactions, each in its own group.
        _titles["run"] = "快跑 run (Fast Run clip)";
        _titles["stop"] = "急停 run stop (Run To Stop clip)";
        _titles["rise"] = "自然起身 natural rise (Getting Up (2) clip)";
        _titles["kipup"] = "鲤鱼打挺 kip-up (quick rise on a button)";
        _titles["roll"] = "翻滚 rolls: back and forward";
        _titles["front"] = "俯卧 face down: fall forward, lie, get up (鹤形拳 4b)";
        _titles["land"] = "落地 landing thud after a fall";
        _titles["react"] = "受击 hit reactions: react.<上中下路 high/mid/low>.<light/medium/heavy>.<side/middle>";
        _titles["pushback"] = "击退踉跄 push-back stumble";
        _titles["wall"] = "撞墙 wall slam";
        // A category's keys ("dianxue.windup") are its default poses: a move of that category with no keys of its own for a
        // part (wind-up, strike, recovery...) shows them. The list says which moves use them, if any.
        foreach (var (c, zh) in CategoryNames)
        {
            var users = _techniques.Where(t => PoseSheet.CategoryName(t.Category) == c && UsesDefault(t, null)).Select(t => t.Name).ToList();
            _titles[c] = $"{zh} {c}: category default · " + (users.Count == 0 ? "no move uses it now" : "used by " + string.Join(", ", users));
        }
        foreach (var name in BaseForms)
            if (hands.Find(name) is { } f) _base[name] = f;
        ListKeys();
        // ...said again now the keys are known (before, every category read "no move uses it now"): which moves show them.
        foreach (var (c, zh) in CategoryNames)
        {
            var users = _techniques.Where(t => PoseSheet.CategoryName(t.Category) == c && UsesDefault(t, null)).Select(t => t.Name).ToList();
            _titles[c] = $"{zh} {c}: category default · " + (users.Count == 0 ? "no move uses it now" : "used by " + string.Join(", ", users));
            int at = _moves.FindIndex(m => m.id == c);
            if (at >= 0) _moves[at] = (c, _titles[c], _moves[at].keys);
        }
        _edit.Pose = _keys.Contains(startPose) ? startPose : "stance";
    }

    public HandStudio()
    {
        _poses = new PoseSheet(System.Array.Empty<Pose>());
        _hands = new HandSheet(System.Array.Empty<HandForm>());
        _posesPath = _handsPath = _posesText = _handsText = "";
        _techniques = new List<Technique>();
    }

    public override void _Ready()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
        DisplayServer.WindowSetTitle("Shaolin 36 · 手型工作室 Hand Studio");
        GetTree().AutoAcceptQuit = false;

        // The old look's room; the game look's is BuildGameSet (HandStudioLook.cs).
        _oldWorld = new Environment
        {
            BackgroundMode = Environment.BGMode.Color,
            BackgroundColor = new Color(0.82f, 0.82f, 0.80f),
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = new Color(1, 1, 1),
            AmbientLightEnergy = 0.45f,
        };
        AddChild(_world = new WorldEnvironment());
        AddChild(_oldSet);
        AddChild(_gameSet);
        BuildGameSet();
        _oldSet.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), ShadowEnabled = true });
        _oldSet.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.62f, 0.60f) },
        });
        // Where the opponent stands: a red line on the floor ahead.
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.04f, 0.01f, 1.2f) },
            Position = new Vector3(0, 0.005f, -0.9f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.1f, 0.1f) },
        });
        AddChild(_body);
        _body.Paint(new Color(0.30f, 0.62f, 0.50f), Colors.Black, 0);
        _model = FighterModel.Load(FighterModel.HeroPath, _hands, _face, out var problem);
        AddChild(_camera);
        BuildPanel();
        BuildReplayBar();
        var missing = BaseForms.Where(n => !_base.ContainsKey(n)).ToList();
        if (_model == null || missing.Count > 0)
        {
            Status(_model == null ? $"The hero's model didn't load: {problem}" : $"hands.csv lacks the forms {string.Join(", ", missing)}", true);
            return;
        }
        _body.AddChild(_model);
        _body.Model = _model;
        _body.FigureVisible = false;
        ShowLook(_gameLook);
        Open(_edit.Pose, 0);
        if (_script != null) RunScript(_script);
    }

    // ---------------------------------------------------------------- keys and moves

    private void ListKeys()
    {
        var seen = new HashSet<string>();
        foreach (var line in _posesText.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.Length == 0 || line.StartsWith('#')) continue;
            int comma = line.IndexOf(',');
            var name = comma < 0 ? line : line[..comma];
            if (name == "pose" || PoseSheet.IsLegsOnlyKey(name) || _poses.Find(name) == null || !seen.Add(name)) continue;
            _keys.Add(name);
            var id = MoveOf(name);
            int at = _moves.FindIndex(m => m.id == id);
            if (at < 0)
            {
                _moves.Add((id, _titles.TryGetValue(id, out var t) ? t : id, new List<string>()));
                at = _moves.Count - 1;
            }
            _moves[at].keys.Add(name);
        }
    }

    private static readonly System.Text.RegularExpressions.Regex States =
        new(@"^(stance|step|rest|hitstun|stagger|grabbed|down|stumble|down_hit|dizzy|kneel|fall|swept)\b");

    private static string MoveOf(string pose) =>
        States.IsMatch(pose) ? "states" : System.Text.RegularExpressions.Regex.Split(pose, "[.@]")[0];

    /// <summary>The name a shape of this key's hand is saved under: the key's name made a form name, then _r or _l.</summary>
    private static string SaveName(string pose, int side)
    {
        var name = System.Text.RegularExpressions.Regex.Replace(pose.ToLowerInvariant(), "[^a-z0-9_]+", "_").Trim('_');
        return $"{name}_{(side == 0 ? "r" : "l")}";
    }

    private static PoseJoint JointOf(int side) => side == 0 ? PoseJoint.HandR : PoseJoint.HandL;

    private static PoseJoint ArmOf(int side) => side == 0 ? PoseJoint.ArmR : PoseJoint.ArmL;

    private static PoseJoint ElbowOf(int side) => side == 0 ? PoseJoint.ElbowR : PoseJoint.ElbowL;

    private static PoseJoint LegOf(int side) => side == 0 ? PoseJoint.LegR : PoseJoint.LegL;

    private static PoseJoint KneeOf(int side) => side == 0 ? PoseJoint.KneeR : PoseJoint.KneeL;

    // ---------------------------------------------------------------- one hand's edit

    /// <summary>Shows key <paramref name="pose"/>'s hand <paramref name="side"/> (0 right, 1 left), with any edits not yet saved.</summary>
    private static readonly (string id, string zh)[] CategoryNames =
    {
        ("waigong", "外功"), ("neigong", "内功"), ("dianxue", "点穴"), ("qinna", "擒拿"), ("qinggong", "轻功"), ("fangshen", "防身"), ("lianqi", "炼气"),
    };

    /// <summary>
    /// True if move <paramref name="t"/> shows its category's default keys for <paramref name="part"/> (windup, strike,
    /// recovery, hold...; null: any part): it has no keys of its own for that part, so the sheet falls back on the category's.
    /// </summary>
    private bool UsesDefault(Technique t, string? part)
    {
        var category = PoseSheet.CategoryName(t.Category);
        var parts = part != null ? new[] { part } : _keys.Where(k => k.StartsWith(category + ".")).Select(PartOf).Distinct().ToArray();
        return parts.Any(pt => !_keys.Any(k => k.StartsWith(t.Id + "." + pt)));
    }

    /// <summary>A key's part: "dianxue.strike@100" is "strike".</summary>
    private static string PartOf(string key)
    {
        int dot = key.IndexOf('.');
        var rest = dot < 0 ? key : key[(dot + 1)..];
        int at = rest.IndexOf('@');
        return at < 0 ? rest : rest[..at];
    }

    private void Open(string pose, int side)
    {
        if (!_edits.TryGetValue(Key(pose, side), out var e))
        {
            e = FromSheets(pose, side);
            _edits[Key(pose, side)] = e;
        }
        _edit = e;
        _selected = 0;
        RebuildRows();
        Refresh();
        _model?.ResetSprings();     // another key: the cloth hangs from the new pose instead of whipping across to it
        _snapFrames = 2;
        // (with a grab's other fighter showing in the body view, the camera stays side on with both in shot)
        _frameIn = _partnerShown && !_handView ? 0 : 2;
        // A category's default key that no move shows: say so, so changes aren't made where the game never looks.
        var owner = MoveOf(pose);
        if (CategoryNames.Any(c => c.id == owner))
        {
            var part = PartOf(pose);
            var users = _techniques.Where(t => PoseSheet.CategoryName(t.Category) == owner && UsesDefault(t, part)).Select(t => t.Name).ToList();
            var own = string.Join(", ", _techniques.Where(t => PoseSheet.CategoryName(t.Category) == owner && !UsesDefault(t, part)).Select(t => $"{t.Name} = {t.Id}.{part}"));
            if (users.Count == 0)
                Status($"{pose} is the {owner} category's default {part} pose. No move shows it now: each {owner} move has its own {part} keys"
                    + (own.Length > 0 ? $" ({own})" : "") + ". Changes here won't show in the game.", true);
            else
                Status($"{pose} is the {owner} category's default {part} pose, shown by {string.Join(", ", users)} (no {part} keys of their own).");
        }
    }

    /// <summary>Points the camera at the hand (the foot, with a leg shown) from outside the body, a little in front and above, so it isn't hidden.</summary>
    private void Frame()
    {
        if (_model == null) return;
        var hand = PartCentre();
        var hips = _model.HipsPosition();
        var outward = new Vector3(hand.X - hips.X, 0, hand.Z - hips.Z);
        outward = outward.Length() < 0.08f ? Vector3.Forward : outward.Normalized();
        var dir = (outward + Vector3.Forward * 0.6f + Vector3.Up * 0.45f).Normalized();
        _yaw = Mathf.RadToDeg(Mathf.Atan2(dir.X, dir.Z));
        _pitch = Mathf.RadToDeg(Mathf.Asin(dir.Y));
        _snapFrames = 2;
    }

    /// <summary>Where the part shown is, for the close view: the hand, or the foot with a leg shown.</summary>
    private Vector3 PartCentre() => _legPart ? _model!.FootCentre(_edit.Side) : _model!.HandCentre(_edit.Side);

    private static string Key(string pose, int side) => $"{pose}|{side}";

    /// <summary>A hand as the sheets have it, opened in the mode that made it (from its studio note) or that fits its form.</summary>
    private HandEdit FromSheets(string pose, int side)
    {
        var p = _poses.Find(pose)!;
        var joint = JointOf(side);
        var e = new HandEdit { Pose = pose, Side = side, DataForm = p.Hand(joint).Main };
        var form = _hands.Find(e.DataForm) ?? _base[HandMix.RelaxedForm];
        _model?.SetForm(form);
        e.Form = form.Copy(SaveName(pose, side));
        e.Free = form.Copy(SaveName(pose, side));
        e.DataWrist = new[] { p.Pitch(joint), p.Yaw(joint), p.Roll(joint) };
        e.Wrist = (int[])e.DataWrist.Clone();
        e.DataArm = new[] { p.Pitch(ArmOf(side)), p.Yaw(ArmOf(side)), p.Roll(ArmOf(side)) };
        e.Arm = (int[])e.DataArm.Clone();
        e.DataElbow = e.Elbow = p.Pitch(ElbowOf(side));
        e.DataLeg = new[] { p.Pitch(LegOf(side)), p.Yaw(LegOf(side)), p.Roll(LegOf(side)) };
        e.Leg = (int[])e.DataLeg.Clone();
        e.DataKnee = e.Knee = p.Pitch(KneeOf(side));
        e.DataFootUp = e.FootUp = p.Roll(KneeOf(side));
        e.Torso = TorsoOf(pose);
        e.Mode = Mode.Free;
        var note = HandSheetEdits.NoteOf(_handsText, e.DataForm);
        if (note != null) ReadNote(e, note);
        else ModeOfSheetForm(e, e.DataForm);
        return e;
    }

    /// <summary>The mode (and settings) that make one of hands.csv's own forms at their starting values; free for any other.</summary>
    private void ModeOfSheetForm(HandEdit e, string form)
    {
        e.Mode = Mode.Free;
        switch (form)
        {
            case "fist": e.Mode = Mode.Fist; e.Values.Remove(Mode.Fist); break;
            case "palm": e.Mode = Mode.Palm; e.Values[Mode.Palm] = new[] { 0, 0, 0 }; break;
            case "open": e.Mode = Mode.Palm; e.Values[Mode.Palm] = new[] { 50, 0, 100 }; break;
            case "relaxed": e.Mode = Mode.Palm; e.Values[Mode.Palm] = new[] { 45, 45, 75 }; break;
            case "sword": e.Mode = Mode.Sword; e.Values.Remove(Mode.Sword); break;
            case "dragon": e.Mode = Mode.Claw; e.Values[Mode.Claw] = ClawDefaults(0); break;
            case "tiger": e.Mode = Mode.Claw; e.Values[Mode.Claw] = ClawDefaults(1); break;
        }
    }

    private int[] Values(HandEdit e, Mode m)
    {
        if (!e.Values.TryGetValue(m, out var v))
        {
            v = m switch
            {
                Mode.Fist => new[] { 70, 100 },
                Mode.Palm => new[] { 0, 0, 0 },
                Mode.Sword => new[] { 0, 0, 70, 100 },
                Mode.Claw => ClawDefaults(e.DataForm == "tiger" ? 1 : 0),
                _ => System.Array.Empty<int>(),
            };
            e.Values[m] = v;
        }
        return v;
    }

    private int[] ClawDefaults(int style)
    {
        var b = _base[style == 1 ? "tiger" : "dragon"].Shape(Finger.Middle)!.Value;
        return new[] { style, b.Curl1, b.Curl2, 100, 50 };
    }

    private static readonly string[][] NoteKeys =
    {
        new[] { "grip", "thumb" },
        new[] { "spread", "bend", "thumb" },
        new[] { "point_bend", "apart", "grip", "thumb" },
        new[] { "style", "knuckles", "joints", "spread", "thumb" },
        System.Array.Empty<string>(),
    };

    /// <summary>The studio note for a hand: its mode and settings, e.g. "fist grip=85 thumb=100".</summary>
    private string NoteOf(HandEdit e)
    {
        var keys = NoteKeys[(int)e.Mode];
        var v = Values(e, e.Mode);
        return string.Join(" ", new[] { ModeKeys[(int)e.Mode] }.Concat(keys.Select((k, i) => k == "style"
            ? $"style={(v[i] == 1 ? "tiger" : "dragon")}" : $"{k}={v[i]}")));
    }

    private void ReadNote(HandEdit e, string note)
    {
        var parts = note.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        int m = System.Array.IndexOf(ModeKeys, parts.Length > 0 ? parts[0] : "");
        if (m < 0) return;
        e.Mode = (Mode)m;
        var v = Values(e, e.Mode);
        foreach (var part in parts.Skip(1))
        {
            var kv = part.Split('=');
            int i = kv.Length == 2 ? System.Array.IndexOf(NoteKeys[m], kv[0]) : -1;
            if (i < 0) continue;
            if (kv[0] == "style") v[i] = kv[1] == "tiger" ? 1 : 0;
            else if (int.TryParse(kv[1], out var n)) v[i] = n;
        }
    }

    // ---------------------------------------------------------------- shapes from the modes' settings

    private static float Grip(int grip) => grip <= 70 ? 0.55f + 0.45f * grip / 70f : 1f + 0.15f * (grip - 70) / 30f;

    private static int Lerp(int a, int b, float t) => Mathf.RoundToInt(a + (b - a) * t);

    private static ThumbAim LerpAim(ThumbAim a, ThumbAim b, float t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        var va = new Vector3(a.Along, a.Palm, a.Across).Normalized();
        var vb = new Vector3(b.Along, b.Palm, b.Across).Normalized();
        var v = va.Lerp(vb, t);
        v = v.LengthSquared() < 1e-6f ? vb : v.Normalized();
        return new ThumbAim(Mathf.RoundToInt(v.X * 1000), Mathf.RoundToInt(v.Y * 1000), Mathf.RoundToInt(v.Z * 1000));
    }

    /// <summary>The shape a hand's mode and settings make.</summary>
    private HandForm Build(HandEdit e)
    {
        var name = SaveName(e.Pose, e.Side);
        if (e.Mode == Mode.Free) return e.Free.Copy(name);
        var v = Values(e, e.Mode);
        var f = new HandForm(name);
        switch (e.Mode)
        {
            case Mode.Fist:
            {
                var b = _base["fist"];
                float k = Grip(v[0]);
                foreach (var finger in Four)
                {
                    var s = b.Shape(finger)!.Value;
                    f.Set(finger, new FingerShape(s.Spread, Mathf.RoundToInt(s.Curl1 * k), Mathf.RoundToInt(s.Curl2 * k), Mathf.RoundToInt(s.Curl3 * k)));
                }
                for (int i = 0; i < 3; i++) f.Set(Thumbs[i], LerpAim(ThumbBeside[i], b.Aim(Thumbs[i])!.Value, v[1] / 100f));
                break;
            }
            case Mode.Palm:
            {
                ShapeFingers(f, _base["palm"], _base["open"], v[0], v[1]);
                for (int i = 0; i < 3; i++) f.Set(Thumbs[i], LerpAim(_base["palm"].Aim(Thumbs[i])!.Value, _base["open"].Aim(Thumbs[i])!.Value, v[2] / 100f));
                break;
            }
            case Mode.Sword:
            {
                var b = _base["sword"];
                float k = Grip(v[2]);
                for (int n = 0; n < 4; n++)
                {
                    var s = b.Shape(Four[n])!.Value;
                    if (n < 2)
                    {
                        int apart = n == 0 ? -13 : 10;
                        f.Set(Four[n], new FingerShape(Lerp(s.Spread, s.Spread + apart, v[1] / 100f),
                            s.Curl1 + Mathf.RoundToInt(0.40f * v[0]), s.Curl2 + Mathf.RoundToInt(0.60f * v[0]), s.Curl3 + Mathf.RoundToInt(0.35f * v[0])));
                    }
                    else
                    {
                        f.Set(Four[n], new FingerShape(s.Spread, Mathf.RoundToInt(s.Curl1 * k), Mathf.RoundToInt(s.Curl2 * k), Mathf.RoundToInt(s.Curl3 * k)));
                    }
                }
                for (int i = 0; i < 3; i++) f.Set(Thumbs[i], LerpAim(_base["open"].Aim(Thumbs[i])!.Value, b.Aim(Thumbs[i])!.Value, v[3] / 100f));
                break;
            }
            case Mode.Claw:
            {
                var b = _base[v[0] == 1 ? "tiger" : "dragon"];
                var middle = b.Shape(Finger.Middle)!.Value;
                float tipShare = middle.Curl2 == 0 ? 0.85f : (float)middle.Curl3 / middle.Curl2;
                foreach (var finger in Four)
                {
                    var s = b.Shape(finger)!.Value;
                    f.Set(finger, new FingerShape(Mathf.RoundToInt(s.Spread * v[3] / 100f), v[1], v[2], Mathf.RoundToInt(v[2] * tipShare)));
                }
                for (int i = 0; i < 3; i++)
                {
                    var aim = b.Aim(Thumbs[i])!.Value;
                    f.Set(Thumbs[i], v[4] <= 50
                        ? LerpAim(_base["open"].Aim(Thumbs[i])!.Value, aim, v[4] / 50f)
                        : LerpAim(aim, ThumbCurled[i], (v[4] - 50) / 50f));
                }
                break;
            }
        }
        return f;
    }

    /// <summary>The palm mode's four fingers: spread from together (0) through the open hand's (50) to wide (100), and bent.</summary>
    private static void ShapeFingers(HandForm f, HandForm together, HandForm open, int spread, int bend)
    {
        for (int n = 0; n < 4; n++)
        {
            int a = together.Shape(Four[n])!.Value.Spread, b = open.Shape(Four[n])!.Value.Spread;
            int s = spread <= 50 ? Lerp(a, b, spread / 50f) : Lerp(b, WideSpread[n], (spread - 50) / 50f);
            var curls = bend >= 0
                ? (Mathf.RoundToInt(0.35f * bend), Mathf.RoundToInt(0.45f * bend), Mathf.RoundToInt(0.25f * bend))
                : (Mathf.RoundToInt(0.5f * bend), 0, 0);
            f.Set(Four[n], new FingerShape(s, curls.Item1, curls.Item2, curls.Item3));
        }
    }

    // ---------------------------------------------------------------- the settings each mode shows

    private List<Param> ParamsOf(HandEdit e)
    {
        if (_bodyPart) return BodyParams();
        if (_legPart) return LegParams(e);
        var list = new List<Param>();
        Param V(int i, string key, string title, int min, int max, System.Func<int, string>? show = null) =>
            new(key, title, min, max, h => Values(h, h.Mode)[i], (h, x) => Values(h, h.Mode)[i] = x, show);
        switch (e.Mode)
        {
            case Mode.Fist:
                list.Add(V(0, "grip", "握力 Grip: loose → firm", 0, 100));
                list.Add(V(1, "thumb", "拇指 Thumb: beside → across", 0, 100));
                break;
            case Mode.Palm:
                list.Add(V(0, "spread", "张开 Spread: together → wide", 0, 100));
                list.Add(V(1, "bend", "弯曲 Fingers: back → cupped", -30, 100));
                list.Add(V(2, "thumb", "拇指 Thumb: tucked → out", 0, 100));
                break;
            case Mode.Sword:
                list.Add(V(0, "point_bend", "两指弯 Two fingers: straight → bent", 0, 100));
                list.Add(V(1, "apart", "两指分 Two fingers: together → apart", 0, 100));
                list.Add(V(2, "grip", "握紧 Other fingers: loose → firm", 0, 100));
                list.Add(V(3, "thumb", "拇指 Thumb: out → pressing", 0, 100));
                break;
            case Mode.Claw:
                list.Add(new Param("style", "爪型 Style", 0, 1, h => Values(h, Mode.Claw)[0], (h, x) => h.Values[Mode.Claw] = ClawDefaults(x),
                    x => x == 1 ? "虎爪 tiger" : "龙爪 dragon"));
                list.Add(V(1, "knuckles", "根节 Knuckles (°)", -30, 70, x => $"{x}°"));
                list.Add(V(2, "joints", "指节 Finger joints (°)", 0, 120, x => $"{x}°"));
                list.Add(V(3, "spread", "张开 Spread (%)", 0, 200, x => $"{x}%"));
                list.Add(V(4, "thumb", "拇指 Thumb: out → curled", 0, 100));
                break;
            case Mode.Free:
                list.Add(new Param("finger", "手指 Finger", 0, 4, h => h.FreeFinger, (h, x) => h.FreeFinger = x, x => FingerTitles[x], shape: false, rebuild: true));
                if (e.FreeFinger == 0)
                {
                    list.Add(new Param("bone", "拇指节 Thumb bone", 1, 3, h => h.ThumbBone + 1, (h, x) => h.ThumbBone = x - 1,
                        x => x == 1 ? "1 (wrist end)" : x == 3 ? "3 (tip)" : "2", shape: false, rebuild: true));
                    list.Add(new Param("turn", "方向 Turn: out → across (°)", -120, 120, h => ThumbAngles(h).turn, (h, x) => SetThumb(h, x, ThumbAngles(h).lift), x => $"{x}°"));
                    list.Add(new Param("lift", "抬起 Lift: back → palm side (°)", -80, 90, h => ThumbAngles(h).lift, (h, x) => SetThumb(h, ThumbAngles(h).turn, x), x => $"{x}°"));
                }
                else
                {
                    var finger = Four[e.FreeFinger - 1];
                    list.Add(Free(finger, 0, "spread", "张开 Spread: thumb side → little side", -40, 40));
                    list.Add(Free(finger, 1, "curl1", "根节 Knuckle bend", -40, 110));
                    list.Add(Free(finger, 2, "curl2", "中节 Middle joint", -30, 120));
                    list.Add(Free(finger, 3, "curl3", "末节 Tip joint", -30, 100));
                }
                break;
        }
        foreach (var p in list) p.Group = "手型 Hand shape";
        const string Wrist = "手腕 Wrist", Where = "手的位置 Where the hand is (moves the arm)", Angles = "臂 Arm angles";
        list.Add(new Param("pitch", "腕屈伸 Wrist bend: back − / + palm", -90, 90, h => h.Wrist[0], (h, x) => h.Wrist[0] = x, Deg, shape: false) { Group = Wrist });
        list.Add(new Param("yaw", "前臂旋 Twist: 0 palm in, 90 down, −90 up", -180, 180, h => h.Wrist[1], (h, x) => h.Wrist[1] = x, Deg, shape: false) { Group = Wrist, Step = 5 });
        list.Add(new Param("roll", "腕侧偏 Tilt: + to little finger", -60, 60, h => h.Wrist[2], (h, x) => h.Wrist[2] = x, Deg, shape: false) { Group = Wrist });
        // Where the hand is, from the shoulder in the chest's frame; changing one moves the hand that way (arm and elbow follow).
        list.Add(new Param("forward", "前后 Forward of the shoulder", -40, 56, h => Cm(-HandAt(h).Z), (h, x) => Reach(h, 2, -x / 100f), CmText, shape: false)
            { Group = Where, Arm = true, Step = 2 });
        list.Add(new Param("up", "高低 Above the shoulder", -56, 56, h => Cm(HandAt(h).Y), (h, x) => Reach(h, 1, x / 100f), CmText, shape: false)
            { Group = Where, Arm = true, Step = 2 });
        list.Add(new Param("out", "内外 Out to the side (− across)", -40, 56, h => Cm(h.Sign * HandAt(h).X), (h, x) => Reach(h, 0, h.Sign * x / 100f), CmText, shape: false)
            { Group = Where, Arm = true, Step = 2 });
        list.Add(new Param("elbow_swing", "肘位 Elbow: 0 low, + out, 180 top", -180, 180, h => ArmReach.Swivel(h.Sign, h.Arm, h.Elbow),
            (h, x) => Place(h, HandAt(h), x), Deg, shape: false) { Group = Where, Arm = true, Step = 5 });
        list.Add(new Param("arm_pitch", "肩前后 Arm swing: back − / forward +", -180, 180, h => h.Arm[0], (h, x) => h.Arm[0] = x, Deg, shape: false)
            { Group = Angles, Arm = true });
        list.Add(new Param("arm_roll", "肩外展 Arm out to the side", -180, 180, h => h.Arm[2], (h, x) => h.Arm[2] = x, Deg, shape: false)
            { Group = Angles, Arm = true });
        list.Add(new Param("arm_yaw", "上臂旋 Arm twist", -180, 180, h => h.Arm[1], (h, x) => h.Arm[1] = x, Deg, shape: false)
            { Group = Angles, Arm = true });
        list.Add(new Param("elbow", "肘弯 Elbow bend", 0, 160, h => h.Elbow, (h, x) => h.Elbow = x, Deg, shape: false)
            { Group = Angles, Arm = true });
        return list;
    }

    /// <summary>A leg part's rows (Chan, 2026-12-17: a part of its own, apart from the hand on that side).</summary>
    private static List<Param> LegParams(HandEdit e)
    {
        var list = new List<Param>();
        // The leg on the same side (Chan, 2026-12-10). Standing keys still have their feet levelled as the game does it (the
        // higher foot's knee bends or straightens to reach the floor), so a knee there can show other than written.
        // Where the foot is and which way the knee and toes point (Chan, 2026-12-15: to copy a stance as it looks), from the hip
        // joint in the hips' frame (turned with the hips' yaw); the angles below follow.
        string foot = e.Side == 0 ? "右脚的位置 Where the right foot is (Tab: the left leg)" : "左脚的位置 Where the left foot is (Tab: the right leg)";
        list.Add(new Param("foot_forward", "前后 Forward of the hip", -93, 93, h => Cm(-FootAt(h).Z), (h, x) => ReachFoot(h, 2, -x / 100f), CmText, shape: false)
            { Group = foot, Leg = true, Step = 2 });
        list.Add(new Param("foot_down", "高低 Below the hip (− above)", -93, 93, h => Cm(-FootAt(h).Y), (h, x) => ReachFoot(h, 1, -x / 100f), CmText, shape: false)
            { Group = foot, Leg = true, Step = 2 });
        list.Add(new Param("foot_out", "内外 Out to the side (− across)", -93, 93, h => Cm(h.Sign * FootAt(h).X), (h, x) => ReachFoot(h, 0, h.Sign * x / 100f), CmText, shape: false)
            { Group = foot, Leg = true, Step = 2 });
        list.Add(new Param("knee_turn", "膝脚尖朝向 Knee and toes: 0 forward, + out, − in", -180, 180, h => LegReach.Turn(h.Sign, h.Leg, h.Knee),
            (h, x) => PlaceFoot(h, FootAt(h), x), Deg, shape: false) { Group = foot, Leg = true, Step = 5 });
        // (a standing foot is put on the floor by the game: this keeps it up, a heel raised onto the toes, a step)
        list.Add(new Param("foot_up", "脚离地 Off the floor, cm (0 = on it)", 0, Pose.MaxStepLift, h => h.FootUp, (h, x) => h.FootUp = x, CmText, shape: false)
            { Group = foot, Leg = true });
        string legs = e.Side == 0 ? "右腿角度 Right leg angles" : "左腿角度 Left leg angles";
        list.Add(new Param("leg_pitch", "腿前后 Leg swing: back − / forward +", -180, 180, h => h.Leg[0], (h, x) => h.Leg[0] = x, Deg, shape: false)
            { Group = legs, Leg = true });
        list.Add(new Param("leg_roll", "腿外展 Leg out to the side (− across)", -180, 180, h => h.Leg[2], (h, x) => h.Leg[2] = x, Deg, shape: false)
            { Group = legs, Leg = true });
        list.Add(new Param("leg_yaw", "腿旋 Leg twist (turns the foot)", -180, 180, h => h.Leg[1], (h, x) => h.Leg[1] = x, Deg, shape: false)
            { Group = legs, Leg = true });
        list.Add(new Param("knee", "膝弯 Knee bend", 0, 150, h => h.Knee, (h, x) => h.Knee = x, Deg, shape: false)
            { Group = legs, Leg = true });
        return list;
    }

    /// <summary>
    /// The body part's rows (Chan, 2026-12-15): the hips turn the legs round with them (yaw), the chest and head turn on top.
    /// One for the key.
    /// </summary>
    private static List<Param> BodyParams()
    {
        var list = new List<Param>();
        const string Body = "身体 Body: hips, chest, head (one for the key)";
        var parts = new[] { ("hips", "腰 Hips", 360), ("chest", "胸 Chest", 180), ("head", "头 Head", 180) };
        for (int i = 0; i < parts.Length; i++)
        {
            int at = i * 3;
            var (key, title, turn) = parts[i];
            list.Add(new Param($"{key}_turn", $"{title} 转 turn: + left, − right", -turn, turn, h => h.Torso.Values[at + 1], (h, x) => h.Torso.Values[at + 1] = x, Deg, shape: false)
                { Group = Body, Torso = true, Step = 5 });
            list.Add(new Param($"{key}_bend", $"{title} 俯仰 bend: + forward, − back", -180, 180, h => h.Torso.Values[at], (h, x) => h.Torso.Values[at] = x, Deg, shape: false)
                { Group = Body, Torso = true });
            list.Add(new Param($"{key}_tilt", $"{title} 侧倾 tilt: + to the right", -180, 180, h => h.Torso.Values[at + 2], (h, x) => h.Torso.Values[at + 2] = x, Deg, shape: false)
                { Group = Body, Torso = true });
        }
        return list;
    }

    private static string Deg(int x) => $"{x}°";

    private static string CmText(int x) => $"{x} cm";

    private static int Cm(float metres) => Mathf.RoundToInt(metres * 100);

    /// <summary>Where the hand (wrist) is, from the shoulder in the chest's frame.</summary>
    private static Vector3 HandAt(HandEdit h) => ArmReach.Hand(h.Sign, h.Arm, h.Elbow);

    /// <summary>Moves the hand along one of the chest's axes (0 across, 1 up, 2 back) to <paramref name="value"/> metres, the elbow kept where it swings.</summary>
    private static void Reach(HandEdit h, int axis, float value)
    {
        var hand = HandAt(h);
        hand[axis] = value;
        Place(h, hand, ArmReach.Swivel(h.Sign, h.Arm, h.Elbow));
    }

    /// <summary>Puts the hand at <paramref name="hand"/> with the elbow swung to <paramref name="swivel"/> degrees.</summary>
    private static void Place(HandEdit h, Vector3 hand, float swivel)
    {
        var (arm, elbow) = ArmReach.Solve(h.Sign, hand, swivel, h.Arm);
        h.Arm = arm;
        h.Elbow = Mathf.Clamp(elbow, 0, 160);
    }

    /// <summary>Where the foot (the sole under the ankle) is, from the hip joint in the hips' frame.</summary>
    private static Vector3 FootAt(HandEdit h) => LegReach.Foot(h.Sign, h.Leg, h.Knee);

    /// <summary>Moves the foot along one of the hips' axes (0 across, 1 up, 2 back) to <paramref name="value"/> metres, the knee kept turned as it is.</summary>
    private static void ReachFoot(HandEdit h, int axis, float value)
    {
        var foot = FootAt(h);
        foot[axis] = value;
        PlaceFoot(h, foot, LegReach.Turn(h.Sign, h.Leg, h.Knee));
    }

    /// <summary>Puts the foot at <paramref name="foot"/> with the knee and toes turned <paramref name="turn"/> degrees.</summary>
    private static void PlaceFoot(HandEdit h, Vector3 foot, float turn)
    {
        var (leg, knee) = LegReach.Solve(h.Sign, foot, turn, h.Leg);
        h.Leg = leg;
        h.Knee = Mathf.Clamp(knee, 0, 150);
    }

    /// <summary>After a leg change: say so if the game will now count the foot as lifted (a kick), so it doesn't stand.</summary>
    private void LegChanged()
    {
        _edit.LegEdited = _edit.LegDiffers;
        if (LegReach.Lifted(_edit.Leg))
            Status($"This leg swings more than {Shaolin36.Core.Poses.FootLift.StartDegrees}° (forward, back or out): the game counts its foot as "
                + "lifted (a kick or knee raise) and stands on the other. Bring the swing under that to keep both feet on the floor.");
    }

    private static Param Free(Finger finger, int part, string key, string title, int min, int max) => new(key, title, min, max,
        h =>
        {
            var s = h.Free.Shape(finger) ?? default;
            return part switch { 0 => s.Spread, 1 => s.Curl1, 2 => s.Curl2, _ => s.Curl3 };
        },
        (h, x) =>
        {
            var s = h.Free.Shape(finger) ?? default;
            h.Free.Set(finger, new FingerShape(part == 0 ? x : s.Spread, part == 1 ? x : s.Curl1, part == 2 ? x : s.Curl2, part == 3 ? x : s.Curl3));
        },
        x => $"{x}°");

    private static (int turn, int lift) ThumbAngles(HandEdit e)
    {
        var a = e.Free.Aim(Thumbs[e.ThumbBone]) ?? new ThumbAim(800, 300, -520);
        float flat = Mathf.Sqrt((float)a.Along * a.Along + (float)a.Across * a.Across);
        return (Mathf.RoundToInt(Mathf.RadToDeg(Mathf.Atan2(a.Across, a.Along))), Mathf.RoundToInt(Mathf.RadToDeg(Mathf.Atan2(a.Palm, flat))));
    }

    private static void SetThumb(HandEdit e, int turn, int lift)
    {
        float t = Mathf.DegToRad(turn), l = Mathf.DegToRad(lift);
        e.Free.Set(Thumbs[e.ThumbBone], new ThumbAim(Mathf.RoundToInt(Mathf.Cos(l) * Mathf.Cos(t) * 1000), Mathf.RoundToInt(Mathf.Sin(l) * 1000),
            Mathf.RoundToInt(Mathf.Cos(l) * Mathf.Sin(t) * 1000)));
    }

    // ---------------------------------------------------------------- changing things

    private void Change(Param p, int value)
    {
        value = Mathf.Clamp(value, p.Min, p.Max);
        if (value == p.Get(_edit)) return;
        p.Set(_edit, value);
        if (p.Rebuild)
        {
            RebuildRows();
        }
        else if (p.Arm)
        {
            ArmChanged();
        }
        else if (p.Leg)
        {
            LegChanged();
        }
        else if (p.Torso)
        {
            // (its edit is whether its values differ from the sheet's)
        }
        else if (p.Shape)
        {
            _edit.ShapeEdited = true;
            _edit.Form = Build(_edit);
        }
        else
        {
            _edit.WristEdited = !_edit.Wrist.SequenceEqual(_edit.DataWrist);
        }
        Refresh();
    }

    private void ArmChanged() =>
        _edit.ArmEdited = !_edit.Arm.SequenceEqual(_edit.DataArm) || _edit.Elbow != _edit.DataElbow;

    private void Nudge(int steps)
    {
        if (_params.Count == 0) return;
        var p = _params[_selected];
        Change(p, p.Get(_edit) + steps * p.Step);
    }

    /// <summary>Turns the wrist by fractions of a degree (mouse drags, sticks), keeping the remainders.</summary>
    private void TurnWrist(float pitch, float yaw, float roll)
    {
        if (_part != Part.Hand) return;   // (a leg or the body has no wrist rows)
        var delta = new[] { pitch, yaw, roll };
        string[] keys = { "pitch", "yaw", "roll" };
        for (int i = 0; i < 3; i++)
        {
            _wristCarry[i] += delta[i];
            int whole = (int)_wristCarry[i];
            if (whole == 0) continue;
            _wristCarry[i] -= whole;
            Change(_params.First(p => p.Key == keys[i]), _edit.Wrist[i] + whole);
        }
    }

    private readonly float[] _bodyCarry = new float[3];

    /// <summary>
    /// A drag on the figure with the body part shown turns the body part of the selected row (the hips, chest or head):
    /// across turns it, up and down bends it, Shift tilts it.
    /// </summary>
    private void TurnBody(float bend, float turn, float tilt)
    {
        string part = _params.Count == 0 ? "hips" : _params[Mathf.Clamp(_selected, 0, _params.Count - 1)].Key.Split('_')[0];
        var delta = new[] { (bend, "bend"), (turn, "turn"), (tilt, "tilt") };
        for (int i = 0; i < 3; i++)
        {
            _bodyCarry[i] += delta[i].Item1;
            int whole = (int)_bodyCarry[i];
            if (whole == 0) continue;
            _bodyCarry[i] -= whole;
            var p = _params.First(x => x.Key == $"{part}_{delta[i].Item2}");
            Change(p, p.Get(_edit) + whole);
        }
        SyncPanel();
    }

    private void SetMode(Mode m)
    {
        if (_part != Part.Hand)
        {
            Status("The hand modes are for a hand: pick a hand first (the 右手 or 左手 part button).");
            return;
        }
        if (m == _edit.Mode) return;
        if (m == Mode.Free) _edit.Free = _edit.Form.Copy(SaveName(_edit.Pose, _edit.Side));
        _edit.Mode = m;
        _edit.Form = Build(_edit);
        _edit.ShapeEdited = true;
        _selected = 0;
        RebuildRows();
        Refresh();
    }

    private void Undo()
    {
        if (_bodyPart)
        {
            TorsoOf(_edit.Pose).Reset();
            Open(_edit.Pose, _edit.Side);
            Status("Back to the hips, chest and head as the sheet has them.");
            return;
        }
        var old = _edit;
        if (_legPart)
        {
            // Only the leg and knee, from the sheet; the hand on that side keeps its changes.
            var p = _poses.Find(old.Pose)!;
            old.DataLeg = new[] { p.Pitch(LegOf(old.Side)), p.Yaw(LegOf(old.Side)), p.Roll(LegOf(old.Side)) };
            old.Leg = (int[])old.DataLeg.Clone();
            old.DataKnee = old.Knee = p.Pitch(KneeOf(old.Side));
            old.DataFootUp = old.FootUp = p.Roll(KneeOf(old.Side));
            old.LegEdited = false;
            Open(old.Pose, old.Side);
            Status($"Back to the {PartTitles[PartIndex(Part.Leg, old.Side)]} as the sheet has it (the hand on that side kept as it is).");
            return;
        }
        // The hand's shape, wrist, arm and elbow from the sheets again; the leg on that side keeps its changes.
        var fresh = FromSheets(old.Pose, old.Side);
        fresh.Leg = old.Leg;
        fresh.Knee = old.Knee;
        fresh.FootUp = old.FootUp;
        fresh.LegEdited = fresh.LegDiffers;
        _edits[Key(old.Pose, old.Side)] = fresh;
        Open(old.Pose, old.Side);
        Status("Back to the hand, arm and elbow as the sheets have them (the leg on that side kept as it is).");
    }

    private void StepKey(int by)
    {
        int at = (_keys.IndexOf(_edit.Pose) + by + _keys.Count) % _keys.Count;
        Open(_keys[at], _edit.Side);
    }

    /// <summary>What Save would write for the hand being edited: the form name for poses.csv, and a new form for hands.csv if it needs one.</summary>
    private (string form, HandForm? custom, string? note) Planned(HandEdit e)
    {
        if (!e.ShapeEdited) return (e.DataForm, null, null);
        // A shape the sheet already has as one of its own (not studio-made) forms is named, not copied.
        var same = _hands.Forms.FirstOrDefault(f => f.SameShapeAs(e.Form) && HandSheetEdits.NoteOf(_handsText, f.Name) == null);
        if (same != null) return (same.Name, null, null);
        var custom = e.Form.Copy(SaveName(e.Pose, e.Side));
        return (custom.Name, custom, NoteOf(e));
    }

    /// <summary>The part shown, as a <see cref="PartRef"/>.</summary>
    private PartRef Shown => new(_edit.Pose, _part, _bodyPart ? 0 : _edit.Side);

    /// <summary>Saves the part shown (Ctrl+S), only its rows: the key's other parts keep their changes until saved themselves.</summary>
    private void Save()
    {
        var part = Shown;
        if (!IsUnsaved(part.Pose, part.Part, part.Side))
        {
            int others = Unsaved;
            Status($"Nothing to save: this {PartTitles[part.Index]} is as the sheets have it."
                + (others > 0 ? $" {others} other part{(others == 1 ? " isn't" : "s aren't")} saved: 全部保存 Save all (Ctrl+Shift+S)." : ""));
            return;
        }
        SaveParts(new[] { part });
    }

    /// <summary>Save all (Ctrl+Shift+S; Chan, 2026-12-17): every part of every key not saved, written to the sheets in one go.</summary>
    private void SaveAll()
    {
        var parts = UnsavedParts();
        if (parts.Count == 0)
        {
            Status("Nothing to save: every hand, leg and body is as the sheets have it.");
            return;
        }
        SaveParts(parts);
    }

    /// <summary>
    /// Writes <paramref name="parts"/> to the sheets in one go: the sheets are read from disk again first (they may have changed
    /// since), each part's rows are put in (a hand: its hand row, and its arm and elbow rows if they changed, a shape that isn't
    /// one of hands.csv's own forms becoming a form of its own; a leg: its leg and knee rows; the body: the hips', chest's and
    /// head's), the result is checked as the game reads it, and nothing is written if anything would break. The parts saved are
    /// then as in the sheets; any other part keeps its changes.
    /// </summary>
    private void SaveParts(IReadOnlyList<PartRef> parts)
    {
        if (!Reload(out var unread))
        {
            Status($"Not saved: {unread}", true);
            return;
        }
        string hands = _handsText, poses = _posesText;
        var customs = new List<HandForm>();
        var forms = new Dictionary<PartRef, string>();
        var longLegs = new List<string>();
        try
        {
            foreach (var r in parts)
            {
                var old = _poses.Find(r.Pose)!;
                if (r.Part == Part.Body)
                {
                    var torso = TorsoOf(r.Pose);
                    for (int i = 0; i < TorsoEdit.Parts.Length; i++)
                        poses = HandSheetEdits.PutJoint(poses, r.Pose, TorsoEdit.Parts[i], torso.Values[i * 3], torso.Values[i * 3 + 1], torso.Values[i * 3 + 2]);
                    continue;
                }
                var e = _edits[Key(r.Pose, r.Side)];
                if (r.Part == Part.Leg)
                {
                    // A leg written the long way round is saved the short way (the same leg), so it blends with the keys around it.
                    var shortLeg = LegReach.ShortWay(e.Leg);
                    if (!shortLeg.SequenceEqual(e.Leg.Select(ArmReach.Wrap)))
                        longLegs.Add($"{r.Pose}'s {PartTitles[r.Index]} was written the long way round ({string.Join(",", e.Leg)}): saved the short way ({string.Join(",", shortLeg)}), the same leg.");
                    e.Leg = shortLeg;
                    poses = HandSheetEdits.PutJoint(poses, r.Pose, LegOf(r.Side), e.Leg[0], e.Leg[1], e.Leg[2]);
                    poses = HandSheetEdits.PutJoint(poses, r.Pose, KneeOf(r.Side), e.Knee, old.Yaw(KneeOf(r.Side)), e.FootUp);
                    continue;
                }
                var (form, custom, note) = Planned(e);
                if (custom != null)
                {
                    hands = HandSheetEdits.PutForm(hands, custom, note);
                    customs.Add(custom);
                }
                forms[r] = form;
                poses = HandSheetEdits.PutHand(poses, r.Pose, JointOf(r.Side), e.Wrist[0], e.Wrist[1], e.Wrist[2], form);
                if (e.ArmEdited)
                {
                    // (an angle past 180 is the same turn written the other way round: the sheet takes -180 to 180)
                    e.Arm = e.Arm.Select(ArmReach.Wrap).ToArray();
                    poses = HandSheetEdits.PutJoint(poses, r.Pose, ArmOf(r.Side), e.Arm[0], e.Arm[1], e.Arm[2]);
                    poses = HandSheetEdits.PutJoint(poses, r.Pose, ElbowOf(r.Side), e.Elbow, old.Yaw(ElbowOf(r.Side)), old.Roll(ElbowOf(r.Side)));
                }
            }
        }
        catch (System.Exception ex)
        {
            Status($"Not saved: {ex.Message}", true);
            return;
        }
        var handResult = HandCsv.Parse(hands);
        var poseResult = PoseCsv.Parse(poses);
        var errors = handResult.Errors.Concat(poseResult.Errors).ToList();
        if (handResult.Ok && poseResult.Ok)
        {
            errors.AddRange(handResult.Sheet!.Check());
            errors.AddRange(poseResult.Sheet!.CheckHands(handResult.Sheet!));
            errors.AddRange(poseResult.Sheet!.Check(_techniques));
        }
        if (errors.Count > 0)
        {
            Status($"Not saved, the sheets would break: {errors[0]}", true);
            return;
        }
        var utf8 = new System.Text.UTF8Encoding(false);
        if (customs.Count > 0) System.IO.File.WriteAllText(_handsPath, hands, utf8);
        System.IO.File.WriteAllText(_posesPath, poses, utf8);
        _handsText = hands;
        _posesText = poses;
        _hands = handResult.Sheet!;
        _poses = poseResult.Sheet!;
        foreach (var custom in customs) _model?.SetForm(custom);

        // What was saved is now as in the sheets.
        foreach (var r in parts)
        {
            if (r.Part == Part.Body)
            {
                var torso = TorsoOf(r.Pose);
                torso.Data = (int[])torso.Values.Clone();
                continue;
            }
            var e = _edits[Key(r.Pose, r.Side)];
            if (r.Part == Part.Leg)
            {
                e.DataLeg = (int[])e.Leg.Clone();
                e.DataKnee = e.Knee;
                e.DataFootUp = e.FootUp;
                e.LegEdited = false;
                continue;
            }
            e.DataForm = forms[r];
            e.DataWrist = (int[])e.Wrist.Clone();
            e.DataArm = (int[])e.Arm.Clone();
            e.DataElbow = e.Elbow;
            e.ShapeEdited = e.WristEdited = e.ArmEdited = false;
        }
        Refresh();
        string files = "poses.csv" + (customs.Count > 0 ? " and hands.csv" : "");
        string said;
        if (parts.Count == 1)
        {
            var r = parts[0];
            said = $"Saved {r.Pose}: the {PartTitles[r.Index]}" + (forms.TryGetValue(r, out var f) ? $" ({f})" : "") + $" to {files}.";
        }
        else
        {
            var byKey = parts.GroupBy(x => x.Pose).Select(g => $"{g.Key} ({string.Join(" ", g.Select(x => PartShort[x.Index]))})").ToList();
            said = $"Saved {parts.Count} parts on {byKey.Count} key{(byKey.Count == 1 ? "" : "s")} to {files}: {string.Join(", ", byKey)}.";
        }
        Status(said + (longLegs.Count > 0 ? " " + string.Join(" ", longLegs) : ""));
    }

    /// <summary>
    /// Reads the sheets from disk again before a save: they may have been changed since the studio opened (by Claude, a text
    /// editor or another studio), and a save must change only this hand's rows, not put back what it read at the start.
    /// </summary>
    private bool Reload(out string why)
    {
        why = "";
        string poses, hands;
        try
        {
            poses = System.IO.File.ReadAllText(_posesPath);
            hands = System.IO.File.ReadAllText(_handsPath);
        }
        catch (System.Exception ex)
        {
            why = ex.Message;
            return false;
        }
        var poseResult = PoseCsv.Parse(poses);
        var handResult = HandCsv.Parse(hands);
        if (!poseResult.Ok || !handResult.Ok)
        {
            why = "the sheets on disk don't read: " + poseResult.Errors.Concat(handResult.Errors).FirstOrDefault();
            return false;
        }
        _posesText = poses;
        _handsText = hands;
        _poses = poseResult.Sheet!;
        _hands = handResult.Sheet!;
        return true;
    }

    private void Copy()
    {
        if (_bodyPart)
        {
            DisplayServer.ClipboardSet(_heading.Text + "\n" + _numbers.Text);
            Status("Copied this key's body (the hips, chest and head): pick another key and paste it there (Ctrl+V), or in a message.");
            return;
        }
        DisplayServer.ClipboardSet(_heading.Text + "\n" + _numbers.Text);
        if (_legPart) Status("Copied this leg (the leg and knee): paste it on another leg (Ctrl+V; a right leg on a left comes out mirrored), or in a message.");
        else Status("Copied this hand (shape, wrist, arm and elbow): paste it on another hand (Ctrl+V), or in a message.");
    }

    /// <summary>A hand read back from Copy's numbers.</summary>
    private sealed class CopiedHand
    {
        public string From = "";
        public int[] Wrist = new int[3];
        public HandForm Form = null!;
        public string FormName = "";
        public string? Note;
        public int[]? Arm;
        public int? Elbow;
        public int[]? Leg;
        public int? Knee;
        public int FootUp;
    }

    private static readonly string[] FingerNames = { "thumb1", "thumb2", "thumb3", "index", "middle", "ring", "pinky" };

    /// <summary>
    /// Reads a hand from Copy's numbers (the clipboard): its hand row (wrist and form), the form's rows and studio note, and the
    /// arm and elbow rows if they're there.
    /// </summary>
    private bool ReadCopy(string text, out CopiedHand copy, out string why)
    {
        copy = new CopiedHand();
        why = "";
        var lines = text.Replace("\r", "").Split('\n').Select(l => l.Trim()).ToList();
        var hand = lines.Select(l => l.Split(',')).FirstOrDefault(c => c.Length >= 6 && (c[1] == "hand_r" || c[1] == "hand_l"));
        if (hand == null || !int.TryParse(hand[2], out copy.Wrist[0]) || !int.TryParse(hand[3], out copy.Wrist[1]) || !int.TryParse(hand[4], out copy.Wrist[2]))
        {
            why = "copy a hand first (Copy, Ctrl+C): the clipboard has no hand row";
            return false;
        }
        copy.FormName = hand[5].Trim();
        copy.From = $"{hand[0]} {(hand[1] == "hand_r" ? SideTitles[0] : SideTitles[1])}";
        var note = lines.FirstOrDefault(l => l.StartsWith(HandSheetEdits.StudioNote));
        copy.Note = note?.Substring(HandSheetEdits.StudioNote.Length).Trim();
        foreach (var c in lines.Select(l => l.Split(',')))
        {
            if (c.Length < 5 || c[0] != hand[0]) continue;
            if (c[1] == "arm_r" || c[1] == "arm_l")
            {
                var arm = new int[3];
                if (int.TryParse(c[2], out arm[0]) && int.TryParse(c[3], out arm[1]) && int.TryParse(c[4], out arm[2])) copy.Arm = arm;
            }
            else if ((c[1] == "elbow_r" || c[1] == "elbow_l") && int.TryParse(c[2], out var elbow)) copy.Elbow = elbow;
            else if (c[1] == "leg_r" || c[1] == "leg_l")
            {
                var leg = new int[3];
                if (int.TryParse(c[2], out leg[0]) && int.TryParse(c[3], out leg[1]) && int.TryParse(c[4], out leg[2])) copy.Leg = leg;
            }
            else if ((c[1] == "knee_r" || c[1] == "knee_l") && int.TryParse(c[2], out var knee))
            {
                copy.Knee = knee;
                copy.FootUp = c.Length > 4 && int.TryParse(c[4], out var up) ? up : 0;
            }
        }
        // The form, from its rows in the copy (read as hands.csv reads them), else the sheet's own by name.
        var formName = copy.FormName;
        var rows = lines.Where(l => l.Split(',') is var c && c.Length >= 2 && c[0] == formName && FingerNames.Contains(c[1])).ToList();
        if (rows.Count > 0)
        {
            var header = _handsText.Replace("\r", "").Split('\n').First(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("#"));
            var parsed = HandCsv.Parse(header + "\n" + string.Join("\n", rows) + "\n");
            var form = parsed.Ok ? parsed.Sheet!.Find(copy.FormName) : null;
            if (form == null)
            {
                why = $"the copied form '{copy.FormName}' doesn't read: {parsed.Errors.FirstOrDefault()}";
                return false;
            }
            copy.Form = form;
        }
        else
        {
            var form = _hands.Find(copy.FormName);
            if (form == null)
            {
                why = $"the copy names a form '{copy.FormName}' that hands.csv hasn't got, and not its rows";
                return false;
            }
            copy.Form = form;
        }
        return true;
    }

    /// <summary>
    /// Pastes a hand copied with Copy (from any key, either hand) onto the hand being edited: its shape, in the mode and
    /// settings that made it when the copy carries its studio note (else the mode of hands.csv's own form, else free), its
    /// wrist and, with <paramref name="withArm"/> (Paste, Ctrl+V: the whole hand, where it is included), its arm and elbow;
    /// without (Shape only, Ctrl+Shift+V) the hand stays where this key's arm puts it. A right hand pasted on a left comes out
    /// mirrored. Not saved until Save (Undo puts the sheets' hand back).
    /// </summary>
    private void Paste(bool withArm)
    {
        if (_bodyPart)
        {
            PasteBody();
            return;
        }
        if (_legPart)
        {
            PasteLeg();
            return;
        }
        if (!ReadCopy(DisplayServer.ClipboardGet(), out var copy, out var why))
        {
            // A body copied (no hand in it): paste it as the body, whichever part is shown.
            if (System.Array.Exists(DisplayServer.ClipboardGet().Replace("\r", "").Split('\n'),
                    l => l.Split(',') is var c && c.Length >= 5 && TorsoEdit.Parts.Any(j => Joints.Name(j) == c[1].Trim())))
            {
                PasteBody();
                return;
            }
            Status($"Nothing pasted: {why}.", true);
            return;
        }
        var e = _edit;
        var name = SaveName(e.Pose, e.Side);
        e.Free = copy.Form.Copy(name);
        if (copy.Note != null) ReadNote(e, copy.Note);
        else ModeOfSheetForm(e, copy.FormName);
        // Settings that no longer make the copied shape (its rows changed by hand since): take the rows as they are.
        if (e.Mode != Mode.Free && !Build(e).SameShapeAs(copy.Form)) e.Mode = Mode.Free;
        e.Form = Build(e);
        e.ShapeEdited = true;
        e.Wrist = (int[])copy.Wrist.Clone();
        e.WristEdited = !e.Wrist.SequenceEqual(e.DataWrist);
        bool arm = withArm && copy.Arm != null && copy.Elbow != null;
        if (arm)
        {
            _edit.Arm = (int[])copy.Arm!.Clone();
            _edit.Elbow = copy.Elbow!.Value;
            ArmChanged();
        }
        // (the leg is a part of its own since 2026-12-17: a hand's paste leaves it as it is)
        _selected = 0;
        RebuildRows();
        Refresh();
        Status($"Pasted {(arm ? "the whole hand (shape, wrist, arm and elbow)" : "the hand's shape and wrist (this key's arm kept)")} of {copy.From} "
            + $"({ModeTitles[(int)e.Mode]}): not saved yet (Save, Ctrl+S)." + (withArm && !arm ? " The copy had no arm rows, so this key's arm is kept." : ""));
    }

    /// <summary>
    /// Pastes a leg copied with Copy (the leg part of any key, either side: a right leg on a left comes out mirrored, as the
    /// sheet's angles are) onto the leg shown: its leg and knee rows (the knee's roll is the foot kept off the floor). A copied
    /// body pastes as the body. Not saved until Save (Undo puts the sheet's back).
    /// </summary>
    private void PasteLeg()
    {
        int[]? leg = null;
        int? knee = null;
        int footUp = 0;
        string from = "";
        var text = DisplayServer.ClipboardGet().Replace("\r", "");
        foreach (var raw in text.Split('\n'))
        {
            var c = raw.Trim().Split(',');
            if (c.Length < 5) continue;
            var joint = c[1].Trim();
            if ((joint == "leg_r" || joint == "leg_l") && int.TryParse(c[2], out var p) && int.TryParse(c[3], out var y) && int.TryParse(c[4], out var r))
            {
                leg = new[] { p, y, r };
                from = $"{c[0]}'s {PartTitles[joint == "leg_r" ? 2 : 3]}";
            }
            else if ((joint == "knee_r" || joint == "knee_l") && int.TryParse(c[2], out var k))
            {
                knee = k;
                footUp = int.TryParse(c[4], out var up) ? up : 0;
            }
        }
        if (leg == null || knee == null)
        {
            if (System.Array.Exists(text.Split('\n'), l => l.Split(',') is var c && c.Length >= 5 && TorsoEdit.Parts.Any(j => Joints.Name(j) == c[1].Trim())))
            {
                PasteBody();
                return;
            }
            Status("Nothing pasted: copy a leg first (a 腿 leg part, Copy, Ctrl+C): the clipboard has no leg and knee rows.", true);
            return;
        }
        _edit.Leg = leg;
        _edit.Knee = knee.Value;
        _edit.FootUp = footUp;
        LegChanged();
        RebuildRows();
        Refresh();
        Status($"Pasted {from} on {_edit.Pose}'s {PartTitles[PartIndex(Part.Leg, _edit.Side)]}: not saved yet (Save, Ctrl+S).");
    }

    /// <summary>
    /// Pastes a body copied with Copy (the body part of any key) onto this key's body: the hips', chest's and head's rows the
    /// copy has. Not saved until Save (Undo puts the sheet's back).
    /// </summary>
    private void PasteBody()
    {
        var torso = TorsoOf(_edit.Pose);
        string from = "";
        int found = 0;
        foreach (var raw in DisplayServer.ClipboardGet().Replace("\r", "").Split('\n'))
        {
            var c = raw.Trim().Split(',');
            if (c.Length < 5) continue;
            int part = System.Array.FindIndex(TorsoEdit.Parts, j => Joints.Name(j) == c[1].Trim());
            if (part < 0 || !int.TryParse(c[2], out var pitch) || !int.TryParse(c[3], out var yaw) || !int.TryParse(c[4], out var roll)) continue;
            torso.Values[part * 3] = pitch;
            torso.Values[part * 3 + 1] = yaw;
            torso.Values[part * 3 + 2] = roll;
            from = c[0];
            found++;
        }
        if (found == 0)
        {
            Status("Nothing pasted: copy a body first (the 身体 Body part, Copy, Ctrl+C): the clipboard has no hips, chest or head row.", true);
            return;
        }
        Refresh();
        Status($"Pasted the body of {from} ({found} of the hips, chest and head) on {_edit.Pose}: not saved yet (Save, Ctrl+S).");
    }

    private async void Screenshot(string? path = null)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (path == null)
        {
            var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "pose-shots", "hand-studio"));
            System.IO.Directory.CreateDirectory(folder);
            int n = 1;
            string part = _bodyPart ? "_body" : _legPart ? "_leg" : "";
            do path = System.IO.Path.Combine(folder, $"{SaveName(_edit.Pose, _edit.Side)}{part}_{n++}.png");
            while (System.IO.File.Exists(path));
        }
        image.SavePng(path);
        Status($"Screenshot: {path}");
    }

    // ---------------------------------------------------------------- showing it

    private void Refresh()
    {
        if (_model == null) return;
        // Any edit, or another key, ends a replay: the key shows again.
        EndReplay(false);
        var pose = _poses.Find(_edit.Pose)!;
        foreach (var side in new[] { 0, 1 })
        {
            if (!_edits.TryGetValue(Key(_edit.Pose, side), out var e) || !e.Edited) continue;
            pose = WithEdit(pose, e);
        }
        pose = WithTorso(pose, _edit.Pose);
        _body.Grip = null;
        // A key the game shows in the air (a 轻功's leap or jump) is frozen there as the game holds it, not stood on the floor.
        var air = AirOf(_edit.Pose);
        _body.Transform = air is { up: > 0 } a ? new Transform3D(Basis.Identity, new Vector3(0, a.up / 100f, 0)) : Transform3D.Identity;
        _body.Apply(pose, plantFeet: (air?.plant ?? true) && _edit.Pose is not ("down" or "front.down"), restOnFloor: air?.rest ?? true,
            hopUp: air is { plant: true } h ? h.up / 100f : 0);
        ShowPartner(pose);
        SyncPanel();
    }

    /// <summary>
    /// <paramref name="pose"/> with hand edit <paramref name="e"/> put in: its form (a new shape is given to the model under the
    /// name it would be saved as), its wrist, and its arm and elbow if they changed.
    /// </summary>
    private Pose WithEdit(Pose pose, HandEdit e)
    {
        string form = e.DataForm;
        if (e.ShapeEdited)
        {
            form = SaveName(e.Pose, e.Side);
            _model?.SetForm(e.Form.Copy(form));
        }
        pose = pose.WithHand(JointOf(e.Side), HandMix.Of(form), e.Wrist[0], e.Wrist[1], e.Wrist[2]);
        if (e.ArmEdited)
            pose = pose.With(ArmOf(e.Side), e.Arm[0], e.Arm[1], e.Arm[2])
                .With(ElbowOf(e.Side), e.Elbow, pose.Yaw(ElbowOf(e.Side)), pose.Roll(ElbowOf(e.Side)));
        if (e.LegEdited)
            pose = pose.With(LegOf(e.Side), e.Leg[0], e.Leg[1], e.Leg[2])
                .With(KneeOf(e.Side), e.Knee, pose.Yaw(KneeOf(e.Side)), e.FootUp);
        return pose;
    }

    private void SyncPanel()
    {
        var e = _edit;
        int move = _moves.FindIndex(m => m.keys.Contains(e.Pose));
        if (_moveList.Selected != move) _moveList.Select(move);
        if (_shownMove != move)
        {
            _shownMove = move;
            _keyList.Clear();
            foreach (var k in _moves[move].keys) _keyList.AddItem(k);
        }
        int key = _moves[move].keys.IndexOf(e.Pose);
        if (_keyList.Selected != key) _keyList.Select(key);
        for (int i = 0; i < 5; i++)
        {
            _modeButtons[i].SetPressedNoSignal(_part == Part.Hand && i == (int)e.Mode);
            _modeButtons[i].Disabled = _part != Part.Hand;
        }
        SyncUnsaved(move);
        SyncSwings(move);
        for (int i = 0; i < _rowWidgets.Count; i++)
        {
            var (title, slider, value) = _rowWidgets[i];
            int v = _params[i].Get(e);
            slider.SetValueNoSignal(v);
            value.Text = _params[i].Show(v);
            var colour = i == _selected ? new Color(1f, 0.85f, 0.3f) : new Color(0.92f, 0.92f, 0.9f);
            title.AddThemeColorOverride("font_color", colour);
            value.AddThemeColorOverride("font_color", CausesSwing(_params[i].Key) ? Bad_ : colour);
            title.Text = (i == _selected ? "▶ " : "   ") + _params[i].Title;
        }

        if (_bodyPart)
        {
            SyncBodyNumbers(move);
            return;
        }
        var (form, custom, note) = Planned(e);
        var settings = e.Mode == Mode.Free ? "every joint by hand" : NoteOf(e)[(ModeKeys[(int)e.Mode].Length + 1)..].Replace("=", " ");
        int unsaved = Unsaved;
        var air = Replaying ? null : AirOf(e.Pose);
        if (_legPart)
        {
            SyncLegNumbers(move, air);
            return;
        }
        bool edited = e.HandEdited;
        _heading.Text = $"{_moves[move].title} · {e.Pose} · {PartTitles[PartIndex(Part.Hand, e.Side)]}\n{ModeTitles[(int)e.Mode]}: {settings}\n"
            + (air is { } a ? $"in the air as the game holds it: {a.where}, {a.up} cm up\n" : "")
            + (edited ? "● not saved" : "✓ as in the sheets") + (unsaved > (edited ? 1 : 0) ? $"   (not saved in all: {unsaved} part{(unsaved == 1 ? "" : "s")})" : "");
        _heading.AddThemeColorOverride("font_color", edited ? Unsaved_ : Saved_);
        var lines = new List<string>
        {
            "poses.csv" + (e.ArmEdited ? " (the arm changed too)" : ""),
            $"{e.Pose},{Joints.Name(ArmOf(e.Side))},{e.Arm[0]},{e.Arm[1]},{e.Arm[2]}",
            $"{e.Pose},{Joints.Name(ElbowOf(e.Side))},{e.Elbow},{_poses.Find(e.Pose)!.Yaw(ElbowOf(e.Side))},{_poses.Find(e.Pose)!.Roll(ElbowOf(e.Side))}",
            $"{e.Pose},{Joints.Name(JointOf(e.Side))},{e.Wrist[0]},{e.Wrist[1]},{e.Wrist[2]},{form}",
        };
        var shown = custom ?? _hands.Find(form);
        if (shown != null)
        {
            lines.Add(custom != null ? "hands.csv (a new form for this hand)" : $"hands.csv (the form '{form}')");
            if (note != null) lines.Add(HandSheetEdits.StudioNote + note);
            lines.AddRange(HandSheetEdits.Rows(shown));
        }
        _numbers.Text = string.Join("\n", lines);
    }

    /// <summary>The heading and numbers box with a leg shown: its leg and knee rows as they'd be saved.</summary>
    private void SyncLegNumbers(int move, (bool plant, bool rest, int up, string where)? air)
    {
        var e = _edit;
        int unsaved = Unsaved;
        _heading.Text = $"{_moves[move].title} · {e.Pose} · {PartTitles[PartIndex(Part.Leg, e.Side)]}\nthe leg and knee (the knee's roll keeps the foot off the floor)\n"
            + (air is { } a ? $"in the air as the game holds it: {a.where}, {a.up} cm up\n" : "")
            + (e.LegEdited ? "● not saved" : "✓ as in the sheets") + (unsaved > (e.LegEdited ? 1 : 0) ? $"   (not saved in all: {unsaved} part{(unsaved == 1 ? "" : "s")})" : "");
        _heading.AddThemeColorOverride("font_color", e.LegEdited ? Unsaved_ : Saved_);
        _numbers.Text = string.Join("\n", new[]
        {
            "poses.csv (the leg)",
            $"{e.Pose},{Joints.Name(LegOf(e.Side))},{e.Leg[0]},{e.Leg[1]},{e.Leg[2]}",
            $"{e.Pose},{Joints.Name(KneeOf(e.Side))},{e.Knee},{_poses.Find(e.Pose)!.Yaw(KneeOf(e.Side))},{e.FootUp}",
        });
    }

    // The colours of "not saved" (orange) and "as in the sheets" (green), on the heading, the part buttons and the lists.
    private static readonly Color Unsaved_ = new(1f, 0.62f, 0.2f), Saved_ = new(0.7f, 0.95f, 0.7f), Bad_ = new(1f, 0.45f, 0.4f);

    /// <summary>
    /// Shows what isn't saved (Chan, 2026-12-17: "which parts I haven't saved yet"): "●" before each move and key with a part
    /// not saved, in the lists; "●" and orange on each part button of this key not saved; and a line listing every part of
    /// every key not saved (green when all is saved). Save all lights up while anything isn't saved.
    /// </summary>
    private void SyncUnsaved(int move)
    {
        var parts = UnsavedParts();
        var keys = parts.Select(x => x.Pose).ToHashSet();
        for (int i = 0; i < _moves.Count; i++)
        {
            var text = (_moves[i].keys.Any(keys.Contains) ? "● " : "") + _moves[i].title;
            if (_moveList.GetItemText(i) != text) _moveList.SetItemText(i, text);
        }
        var list = _moves[move].keys;
        for (int i = 0; i < list.Count && i < _keyList.ItemCount; i++)
        {
            var mine = parts.Where(x => x.Pose == list[i]).Select(x => PartShort[x.Index]).ToList();
            var text = mine.Count > 0 ? $"● {list[i]}  ({string.Join(" ", mine)})" : list[i];
            if (_keyList.GetItemText(i) != text) _keyList.SetItemText(i, text);
        }
        int shown = Shown.Index;
        for (int i = 0; i < 5; i++)
        {
            var (part, side) = i == 4 ? (Part.Body, 0) : (i < 2 ? Part.Hand : Part.Leg, i % 2);
            bool open = IsUnsaved(_edit.Pose, part, side);
            _partButtons[i].SetPressedNoSignal(i == shown);
            _partButtons[i].Text = (open ? "● " : "") + PartTitles[i];
            foreach (var colour in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" })
                if (open) _partButtons[i].AddThemeColorOverride(colour, Unsaved_);
                else _partButtons[i].RemoveThemeColorOverride(colour);
        }
        if (parts.Count == 0)
        {
            _unsavedLine.Text = "✓ 全部已保存 Everything is saved";
            _unsavedLine.AddThemeColorOverride("font_color", Saved_);
        }
        else
        {
            var byKey = parts.GroupBy(x => x.Pose).Select(g => $"{g.Key} ({string.Join(" ", g.Select(x => PartShort[x.Index]))})").ToList();
            const int most = 6;
            _unsavedLine.Text = $"● 未保存 Not saved: {parts.Count} part{(parts.Count == 1 ? "" : "s")} on {byKey.Count} key{(byKey.Count == 1 ? "" : "s")}: "
                + string.Join(", ", byKey.Take(most)) + (byKey.Count > most ? $", and {byKey.Count - most} more key{(byKey.Count - most == 1 ? "" : "s")}" : "");
            _unsavedLine.AddThemeColorOverride("font_color", Unsaved_);
        }
        _saveAllButton.Disabled = parts.Count == 0;
        _saveAllButton.Text = parts.Count == 0 ? "全部保存 Save all" : $"● 全部保存 Save all ({parts.Count})";
        foreach (var colour in new[] { "font_color", "font_hover_color" })
            if (parts.Count > 0) _saveAllButton.AddThemeColorOverride(colour, Unsaved_);
            else _saveAllButton.RemoveThemeColorOverride(colour);
    }

    /// <summary>The heading and numbers box with the body part shown: the key's hips, chest and head rows as they'd be saved.</summary>
    private void SyncBodyNumbers(int move)
    {
        var torso = TorsoOf(_edit.Pose);
        int unsaved = Unsaved;
        _heading.Text = $"{_moves[move].title} · {_edit.Pose} · {BodyTitle}\nthe hips, chest and head (one for the key)\n"
            + (torso.Edited ? "● not saved" : "✓ as in the sheets") + (unsaved > (torso.Edited ? 1 : 0) ? $"   (not saved in all: {unsaved} part{(unsaved == 1 ? "" : "s")})" : "");
        _heading.AddThemeColorOverride("font_color", torso.Edited ? Unsaved_ : Saved_);
        _numbers.Text = "poses.csv (the body)\n" + string.Join("\n", BodyRows(_edit.Pose, torso));
    }

    private static IEnumerable<string> BodyRows(string pose, TorsoEdit torso) =>
        Enumerable.Range(0, TorsoEdit.Parts.Length).Select(i =>
            $"{pose},{Joints.Name(TorsoEdit.Parts[i])},{torso.Values[i * 3]},{torso.Values[i * 3 + 1]},{torso.Values[i * 3 + 2]}");

    private void Status(string text, bool bad = false)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", bad ? Bad_ : new Color(0.75f, 0.85f, 1f));
        GD.Print($"hand studio: {text}");
    }

    // ---------------------------------------------------------------- the panel

    private void BuildPanel()
    {
        var font = new SystemFont
        {
            FontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "sans-serif" },
            AllowSystemFallback = true,
        };
        var mono = new SystemFont { FontNames = new[] { "Consolas", "Cascadia Mono", "Courier New", "monospace" }, AllowSystemFallback = true };
        ThemeDB.FallbackFont = font;
        var layer = new CanvasLayer();
        AddChild(layer);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = new Theme { DefaultFont = font, DefaultFontSize = 16 } };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        var panel = _sidePanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.10f, 0.11f, 0.92f),
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10,
        });
        panel.SetAnchorsPreset(Control.LayoutPreset.RightWide);
        panel.OffsetLeft = -PanelWidth;
        // Something too wide for the panel widens it to the left, over the 3D view, never off the window's right edge (Chan,
        // 2026-12-10: a long move title pushed the free mode and the sliders' right ends out of reach).
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        root.AddChild(panel);
        // The top (move, key, hand, mode) and the bottom (buttons, status) stay put; the settings between them scroll.
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 6);
        panel.AddChild(outer);
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);
        outer.AddChild(box);

        var title = new Label { Text = "手型工作室 Hand Studio" };
        title.AddThemeFontSizeOverride("font_size", 24);
        box.AddChild(Row(title, LookButtons()));

        // (long titles end in "…" here instead of widening the panel; the list itself shows them whole)
        _moveList = new OptionButton { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FitToLongestItem = false,
            ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        foreach (var m in _moves) _moveList.AddItem(m.title);
        _moveList.ItemSelected += i => Open(_moves[(int)i].keys[0], _edit.Side);
        box.AddChild(Row(Text("招式 Move", 90), _moveList));

        // (most of its row: the ◀ ▶ buttons beside it stay small)
        _keyList = new OptionButton { FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FitToLongestItem = false,
            SizeFlagsStretchRatio = 5,
            ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _keyList.ItemSelected += i => Open(_moves[_moveList.Selected].keys[(int)i], _edit.Side);
        box.AddChild(Row(Text("关键帧 Key", 90), Small("◀", () => StepKey(-1)), _keyList, Small("▶", () => StepKey(1))));

        // Five parts, each saved, undone, copied and pasted on its own; a part with changes not saved shows "●" in orange.
        var parts = new ButtonGroup();
        string[] tips =
        {
            "The right hand of this key: its shape, wrist, arm and elbow (Tab: the left hand, T: the right leg)",
            "The left hand of this key: its shape, wrist, arm and elbow (Tab: the right hand, T: the left leg)",
            "The right leg of this key: where the foot is, the knee and toes, or the leg's angles (Tab: the left leg, T: the right hand)",
            "The left leg of this key: where the foot is, the knee and toes, or the leg's angles (Tab: the right leg, T: the left hand)",
            "The hips, chest and head of this key, one for the key (B)",
        };
        for (int i = 0; i < 5; i++)
        {
            var (part, side) = i == 4 ? (Part.Body, -1) : (i < 2 ? Part.Hand : Part.Leg, i % 2);
            _partButtons[i] = Tip(new Button { Text = PartTitles[i], ToggleMode = true, ButtonGroup = parts, FocusMode = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true }, tips[i] + ". \"●\" in orange: changes not saved.");
            _partButtons[i].Pressed += () => ShowPart(part, side < 0 ? _edit.Side : side);
        }
        box.AddChild(Row(Text("部位 Part", 90), _partButtons[0], _partButtons[1]));
        box.AddChild(Row(Text("", 90), _partButtons[2], _partButtons[3]));
        box.AddChild(Row(Text("", 90), _partButtons[4]));
        // Every part of every key not saved, at a glance (and "●" on the moves, keys and parts in the lists above).
        _unsavedLine = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(PanelWidth - 40, 0) };
        _unsavedLine.AddThemeFontSizeOverride("font_size", 13);
        box.AddChild(_unsavedLine);
        // A limb that would swing the long way round to or from this key (Chan, 2026-12-24; HandStudioSwings.cs).
        _swingLine = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(PanelWidth - 40, 0), Visible = false };
        _swingLine.AddThemeFontSizeOverride("font_size", 13);
        _swingLine.AddThemeColorOverride("font_color", Bad_);
        box.AddChild(_swingLine);

        var modes = new ButtonGroup();
        var modeRow = new HBoxContainer();
        for (int i = 0; i < 5; i++)
        {
            int m = i;
            _modeButtons[i] = new Button { Text = ModeTitles[i], ToggleMode = true, ButtonGroup = modes, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _modeButtons[i].Pressed += () => SetMode((Mode)m);
            modeRow.AddChild(_modeButtons[i]);
        }
        box.AddChild(modeRow);
        box.AddChild(new HSeparator());

        var scroll = _scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        outer.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);
        _rows = new VBoxContainer();
        list.AddChild(_rows);
        var foot = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foot.AddThemeConstantOverride("separation", 6);
        outer.AddChild(foot);
        foot.AddChild(new HSeparator());

        // The numbers sit over the 3D view, bottom left, so a screenshot of the window has the hand and its numbers together.
        _numbersBox = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _numbersBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.08f, 0.09f, 0.82f),
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
        });
        _numbersBox.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _numbersBox.GrowVertical = Control.GrowDirection.Begin;
        _numbersBox.OffsetLeft = 8;
        _numbersBox.OffsetBottom = -8;
        root.AddChild(_numbersBox);
        var numbers = new VBoxContainer();
        numbers.AddThemeConstantOverride("separation", 2);
        _numbersBox.AddChild(numbers);
        _heading = new Label();
        _heading.AddThemeFontSizeOverride("font_size", 14);
        numbers.AddChild(_heading);
        _numbers = new Label();
        _numbers.AddThemeFontOverride("font", mono);
        _numbers.AddThemeFontSizeOverride("font_size", 13);
        numbers.AddChild(_numbers);

        foot.AddChild(Row(Tip(Small("复制 Copy", Copy), "Copy the part shown's numbers (Ctrl+C): paste them on another key's hand, leg or body, or in a message"),
            Tip(Small("粘贴 Paste", () => Paste(true)), "Paste the copied part here: a whole hand (shape, wrist, arm and elbow), a leg, or a body (Ctrl+V)"),
            Tip(Small("保存 Save", Save), "Save the part shown (this hand, leg or body) to the sheets (Ctrl+S)"),
            Tip(Small("数字 Numbers", () => _numbersBox.Visible = !_numbersBox.Visible), "Hide or show the numbers box over the bottom left (N)")));
        foot.AddChild(Row(Tip(Small("还原 Undo", Undo), "Back to the part shown as the sheets have it (Ctrl+Z): the key's other parts keep their changes"),
            Tip(Small("只粘手型 Shape only", () => Paste(false)), "Paste only the copied hand's shape and wrist, keeping this key's arm and elbow (Ctrl+Shift+V)"),
            Tip(Small("截图 Shot", () => Screenshot()), "Screenshot (F12)")));
        _saveAllButton = Tip(Small("全部保存 Save all", SaveAll), "Save every part of every key not saved, in one go (Ctrl+Shift+S)");
        foot.AddChild(Row(_saveAllButton));
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(PanelWidth - 40, 0) };
        foot.AddChild(_status);
        list.AddChild(new HSeparator());
        var help = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(PanelWidth - 40, 0),
            Text = "Parts: each key has five, saved (Save), undone (Undo), copied and pasted on their own: 右手 right hand, 左手 left hand, 右腿 right leg, 左腿 left leg, 身体 body. "
                + "\"●\" in orange = changes not saved: on the part's button, before its key and move in the lists, and in the line under the part buttons. 全部保存 Save all (Ctrl+Shift+S) saves every part of every key not saved in one go.\n"
                + "\"⚠\" in red = a limb would swing the long way round between this key and the next or the last one: the lines under the part buttons say which numbers cause it, and the numbers that look the same without the swing.\n"
                + "Mouse: drag on the figure = turn the wrist (Shift: tilt) · Ctrl+drag = move the hand · Alt+drag = swing the elbow · Ctrl+Shift+drag = move the foot · Alt+Shift+drag = turn the knee and toes (these bring up the hand or leg they move) · with a leg shown, drag = move the foot, Shift+drag = turn the knee and toes · right-drag = look around · wheel = zoom · wheel over a slider = change it\n"
                + "Legs (the 腿 parts, T from the hand): where the foot is and which way its knee and toes point, or the angles; the body view shows them (F: in close on the foot). "
                + "Body (the 身体 Body part, B): the hips', chest's and head's turn, bend and tilt (one for the whole key; the hips' turn swings both legs round with it); a drag on the figure turns the selected part (Shift: tilt); Copy and Paste carry a body from key to key. F shows the whole body. "
                + "A 轻功 key the game shows in the air stays up in the air here, as the game holds it at that moment.\n"
                + "Keys: ↑↓ pick a setting · ←→ change it (Shift ×5) · 1-5 mode · Tab other side · T hand/leg · B body · PgUp/PgDn key · F close/body view · H face view · G old look / game look · N numbers · Home camera · "
                + "Ctrl+C copy · Ctrl+V paste (a hand: the whole hand; Ctrl+Shift+V the shape and wrist only) · Ctrl+S save this part · Ctrl+Shift+S save all · Ctrl+Z undo this part\n"
                + "Gamepad: D-pad ↑↓ pick, ←→ change · left stick wrist · right stick look · LT/RT zoom · LB/RB mode · Y other side · X view · Back/Start key\n"
                + "Replay (bar top left): Space play/pause · R from the start · , . one frame · [ ] slower/faster · L loop · O opponent · Esc back to the key · "
                + "drag = look around, wheel = zoom · gamepad A play/pause, B stop",
        };
        help.AddThemeFontSizeOverride("font_size", 13);
        help.AddThemeColorOverride("font_color", new Color(0.7f, 0.7f, 0.7f));
        list.AddChild(help);
    }

    private void RebuildRows()
    {
        _params = ParamsOf(_edit);
        _selected = Mathf.Clamp(_selected, 0, _params.Count - 1);
        foreach (var child in _rows.GetChildren()) child.QueueFree();
        _rowWidgets.Clear();
        _rowBoxes.Clear();
        for (int i = 0; i < _params.Count; i++)
        {
            int at = i;
            var p = _params[i];
            if (i == 0 || p.Group != _params[i - 1].Group)
            {
                var heading = new Label { Text = p.Group };
                heading.AddThemeFontSizeOverride("font_size", 13);
                heading.AddThemeColorOverride("font_color", new Color(0.6f, 0.75f, 0.9f));
                _rows.AddChild(heading);
            }
            var name = Text("", 270);
            var slider = new HSlider
            {
                MinValue = p.Min, MaxValue = p.Max, Step = 1, FocusMode = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            slider.ValueChanged += v =>
            {
                _selected = at;
                Change(_params[at], (int)v);
                SyncPanel();
            };
            var value = Text("", 90);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            var row = Row(name, slider, value);
            _rows.AddChild(row);
            _rowWidgets.Add((name, slider, value));
            _rowBoxes.Add(row);
        }
        if (_numbers != null) SyncPanel();
    }

    private static HBoxContainer Row(params Control[] items)
    {
        var row = new HBoxContainer();
        foreach (var item in items) row.AddChild(item);
        return row;
    }

    private static Label Text(string text, float width) => new() { Text = text, CustomMinimumSize = new Vector2(width, 0), VerticalAlignment = VerticalAlignment.Center };

    private static Button Tip(Button b, string tip)
    {
        b.TooltipText = tip;
        return b;
    }

    private static Button Small(string text, System.Action pressed)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        b.Pressed += pressed;
        return b;
    }

    // ---------------------------------------------------------------- input

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_model == null) return;
        switch (@event)
        {
            case InputEventMouseButton mb when mb.Pressed && mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown:
                Zoom(mb.ButtonIndex == MouseButton.WheelUp ? 0.9f : 1.1f);
                break;
            case InputEventMouseButton mb:
                _drag = mb.Pressed ? mb.ButtonIndex : MouseButton.None;
                _holdFocus = false;
                if (mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    _dragHand = HandAt(_edit);
                    _dragSwing = ArmReach.Swivel(_edit.Sign, _edit.Arm, _edit.Elbow);
                    _dragFoot = FootAt(_edit);
                    _dragTurn = LegReach.Turn(_edit.Sign, _edit.Leg, _edit.Knee);
                }
                break;
            // A leg's drag (Ctrl+Shift, Alt+Shift; with a leg shown, a plain drag moves the foot and a Shift-drag turns the knee)
            // and an arm's (Ctrl, Alt) each bring up the part they change, the camera kept where it is.
            case InputEventMouseMotion mm when _drag == MouseButton.Left && !Replaying && !_bodyPart
                && (mm.ShiftPressed && (mm.CtrlPressed || mm.AltPressed) || _legPart && !mm.CtrlPressed && !mm.AltPressed):
                DragTo(Part.Leg);
                MoveLeg(mm.Relative, mm.AltPressed || _legPart && mm.ShiftPressed && !mm.CtrlPressed);
                break;
            case InputEventMouseMotion mm when _drag == MouseButton.Left && (mm.CtrlPressed || mm.AltPressed) && !Replaying && !_bodyPart:
                DragTo(Part.Hand);
                MoveArm(mm.Relative, mm.AltPressed);
                break;
            case InputEventMouseMotion mm when _drag is MouseButton.Right or MouseButton.Middle || _drag == MouseButton.Left && Replaying:
                _yaw -= mm.Relative.X * 0.35f;
                _pitch = Mathf.Clamp(_pitch + mm.Relative.Y * 0.3f, -80, 80);
                break;
            case InputEventMouseMotion mm when _drag == MouseButton.Left && _bodyPart:
                if (mm.ShiftPressed) TurnBody(0, 0, mm.Relative.X * 0.4f);
                else TurnBody(mm.Relative.Y * 0.4f, -mm.Relative.X * 0.5f, 0);
                break;
            case InputEventMouseMotion mm when _drag == MouseButton.Left:
                if (mm.ShiftPressed) TurnWrist(0, 0, mm.Relative.X * 0.4f);
                else TurnWrist(-mm.Relative.Y * 0.5f, mm.Relative.X * 0.5f, 0);
                break;
            case InputEventKey { Pressed: true } key:
                Key(key);
                break;
            case InputEventJoypadButton { Pressed: true } pad:
                Pad(pad.ButtonIndex);
                break;
        }
    }

    private void Key(InputEventKey key)
    {
        int step = key.ShiftPressed ? 5 : 1;
        switch (key.Keycode)
        {
            case Godot.Key.Up: Select(-1); break;
            case Godot.Key.Down: Select(1); break;
            case Godot.Key.Left: Nudge(-step); break;
            case Godot.Key.Right: Nudge(step); break;
            // Tab: the same part on the other side (from the body: the hand); T: the hand and leg on this side; B: the body
            case Godot.Key.Tab when !key.Echo: ShowPart(_bodyPart ? Part.Hand : _part, _bodyPart ? _edit.Side : 1 - _edit.Side); break;
            case Godot.Key.T when !key.Echo && !key.CtrlPressed: ShowPart(_part == Part.Hand ? Part.Leg : Part.Hand, _edit.Side); break;
            case Godot.Key.B when !key.Echo && !key.CtrlPressed: ShowPart(_bodyPart ? Part.Hand : Part.Body, _edit.Side); break;
            case Godot.Key.Pageup: StepKey(-1); break;
            case Godot.Key.Pagedown: StepKey(1); break;
            case Godot.Key.F when !key.Echo: _handView = !_handView; _faceView = false; break;
            case Godot.Key.H when !key.Echo: _faceView = !_faceView; _handView = true; _snapFrames = 2; break;
            case Godot.Key.G when !key.Echo && !key.CtrlPressed: ShowLook(!_gameLook); break;
            case Godot.Key.N when !key.Echo: _numbersBox.Visible = !_numbersBox.Visible; break;
            case Godot.Key.Home: _handDistance = HandDistance; _bodyDistance = BodyDistance; Frame(); break;
            case Godot.Key.C when key.CtrlPressed && !key.Echo: Copy(); break;
            case Godot.Key.V when key.CtrlPressed && !key.Echo: Paste(!key.ShiftPressed); break;
            case Godot.Key.S when key.CtrlPressed && key.ShiftPressed && !key.Echo: SaveAll(); break;
            case Godot.Key.S when key.CtrlPressed && !key.Echo: Save(); break;
            case Godot.Key.Z when key.CtrlPressed && !key.Echo: Undo(); break;
            case Godot.Key.F12 when !key.Echo: Screenshot(); break;
            case Godot.Key.Space when !key.Echo: TogglePlay(); break;
            case Godot.Key.R when !key.Echo && !key.CtrlPressed: StartReplay(Replaying ? _replayMove : MoveOfKey()); break;
            case Godot.Key.Escape when !key.Echo && Replaying: EndReplay(true); break;
            case Godot.Key.Comma: StepFrame(-1); break;
            case Godot.Key.Period: StepFrame(1); break;
            case Godot.Key.Bracketleft when !key.Echo: SetSpeed(_speed + 1); break;
            case Godot.Key.Bracketright when !key.Echo: SetSpeed(_speed - 1); break;
            case Godot.Key.L when !key.Echo: _loopButton.ButtonPressed = !_loopButton.ButtonPressed; break;
            case Godot.Key.O when !key.Echo: _foeButton.ButtonPressed = !_foeButton.ButtonPressed; break;
            case >= Godot.Key.Key1 and <= Godot.Key.Key5 when !key.Echo: SetMode((Mode)(key.Keycode - Godot.Key.Key1)); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private void Pad(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.DpadUp: Select(-1); break;
            case JoyButton.DpadDown: Select(1); break;
            case JoyButton.DpadLeft: Nudge(-1); _padRepeat = -0.35f; break;
            case JoyButton.DpadRight: Nudge(1); _padRepeat = -0.35f; break;
            case JoyButton.LeftShoulder: SetMode((Mode)(((int)_edit.Mode + 4) % 5)); break;
            case JoyButton.RightShoulder: SetMode((Mode)(((int)_edit.Mode + 1) % 5)); break;
            case JoyButton.Y: ShowPart(_bodyPart ? Part.Hand : _part, _bodyPart ? _edit.Side : 1 - _edit.Side); break;
            case JoyButton.X: _handView = !_handView; break;
            case JoyButton.A: TogglePlay(); break;
            case JoyButton.B: EndReplay(true); break;
            case JoyButton.Back: StepKey(-1); break;
            case JoyButton.Start: StepKey(1); break;
        }
    }

    /// <summary>A drag that changes <paramref name="part"/> (a hand or a leg, the same side) shows that part, the camera left as it is.</summary>
    private void DragTo(Part part)
    {
        if (_part == part) return;
        _part = part;
        _selected = 0;
        RebuildRows();
    }

    /// <summary>A Ctrl+Shift-drag moves the foot across the screen (the leg follows); an Alt+Shift-drag turns the knee and toes, the foot kept still.</summary>
    private void MoveLeg(Vector2 pixels, bool turn)
    {
        _holdFocus = true;
        if (turn)
        {
            _dragTurn += pixels.X * 0.5f;
        }
        else
        {
            var size = GetViewport().GetVisibleRect().Size;
            float perPixel = 2 * (_handView ? _handDistance : _bodyDistance) * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2)) / size.Y;
            var world = (_camera.GlobalBasis.X * pixels.X - _camera.GlobalBasis.Y * pixels.Y) * perPixel;
            _dragFoot += _body.HipsBasis.Inverse() * world;
        }
        PlaceFoot(_edit, _dragFoot, _dragTurn);
        LegChanged();
        Refresh();
    }

    /// <summary>A Ctrl-drag moves the hand across the screen (the arm follows); an Alt-drag swings the elbow round, the hand kept still.</summary>
    private void MoveArm(Vector2 pixels, bool swing)
    {
        _holdFocus = true;
        if (swing)
        {
            _dragSwing += pixels.X * 0.5f;
        }
        else
        {
            var size = GetViewport().GetVisibleRect().Size;
            float perPixel = 2 * (_handView ? _handDistance : _bodyDistance) * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2)) / size.Y;
            var world = (_camera.GlobalBasis.X * pixels.X - _camera.GlobalBasis.Y * pixels.Y) * perPixel;
            _dragHand += _body.ChestBasis.Inverse() * world;
        }
        Place(_edit, _dragHand, _dragSwing);
        ArmChanged();
        Refresh();
    }

    private void Select(int by)
    {
        if (_params.Count == 0) return;
        _selected = (_selected + by + _params.Count) % _params.Count;
        SyncPanel();
        if (_selected < _rowBoxes.Count) _scroll.EnsureControlVisible(_rowBoxes[_selected]);
    }

    private void Zoom(float by)
    {
        if (_handView) _handDistance = Mathf.Clamp(_handDistance * by, 0.15f, 3f);
        else _bodyDistance = Mathf.Clamp(_bodyDistance * by, 0.8f, 8f);
    }

    public override void _Process(double delta)
    {
        if (_model == null) return;
        // The replay's slow motion slows the scene's time: the controls and the camera keep to real time.
        float dt = RealDelta(delta);
        UpdateReplay(delta);
        static float Dead(float v) => Mathf.Abs(v) < 0.2f ? 0 : v;
        float lx = Dead(Input.GetJoyAxis(0, JoyAxis.LeftX)), ly = Dead(Input.GetJoyAxis(0, JoyAxis.LeftY));
        if ((lx != 0 || ly != 0) && !Replaying) TurnWrist(-ly * 90 * dt, lx * 90 * dt, 0);
        float rx = Dead(Input.GetJoyAxis(0, JoyAxis.RightX)), ry = Dead(Input.GetJoyAxis(0, JoyAxis.RightY));
        _yaw -= rx * 120 * dt;
        _pitch = Mathf.Clamp(_pitch + ry * 90 * dt, -80, 80);
        float zoom = Dead(Input.GetJoyAxis(0, JoyAxis.TriggerLeft)) - Dead(Input.GetJoyAxis(0, JoyAxis.TriggerRight));
        if (zoom != 0) Zoom(1 + zoom * dt * 1.5f);
        bool left = Input.IsJoyButtonPressed(0, JoyButton.DpadLeft), right = Input.IsJoyButtonPressed(0, JoyButton.DpadRight);
        if ((left || right) && !Replaying)
        {
            _padRepeat += dt;
            if (_padRepeat > 0.06f)
            {
                _padRepeat = 0;
                Nudge(right ? 1 : -1);
            }
        }

        if (_frameIn > 0 && --_frameIn == 0) Frame();
        var target = _faceView ? _body.HeadCentre : _handView ? PartCentre() : BodyFocus();
        // Glide to small moves (a wrist turn); jump on big ones (another key or hand) and just after opening one; hold still
        // while the hand is being dragged, so it moves under the mouse.
        bool jump = _snapFrames > 0 || _focus.DistanceTo(target) > 0.3f;
        if (!_holdFocus) _focus = jump ? target : _focus.Lerp(target, 1 - Mathf.Exp(-10 * dt));
        if (_snapFrames > 0) _snapFrames--;
        float yaw = Mathf.DegToRad(_yaw), pitch = Mathf.DegToRad(_pitch);
        var dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
        // The panel covers the right of the window: aim a little right of the focus so it sits in the middle of what's left.
        float shift = PanelWidth / 2f / GetViewport().GetVisibleRect().Size.X;
        _camera.HOffset = shift * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2)) * 2 * (_handView ? _handDistance : _bodyDistance)
            * GetViewport().GetVisibleRect().Size.X / GetViewport().GetVisibleRect().Size.Y;
        // ...and a little low, so the hand sits above the numbers' box.
        _camera.VOffset = -0.05f * (_handView ? _handDistance : _bodyDistance);
        _camera.LookAtFromPosition(_focus + dir * (_handView ? _handDistance : _bodyDistance), _focus);
        DrawGameLook();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest) return;
        int unsaved = Unsaved;
        if (unsaved > 0 && !_closeWarned)
        {
            _closeWarned = true;
            Status($"{unsaved} part{(unsaved == 1 ? "" : "s")} not saved (listed under the part buttons): 全部保存 Save all (Ctrl+Shift+S) saves them all. Close again to quit without saving them.", true);
            return;
        }
        Engine.TimeScale = 1;
        GetTree().Quit();
    }

    /// <summary>
    /// Checks the arm maths on every key's arms: each hand's place and elbow swing, solved back into angles, must give the same
    /// hand and elbow (within rounding to whole degrees) and the same angles where the arm is bent.
    /// </summary>
    private void ArmCheck()
    {
        float worstHand = 0, worstElbow = 0;
        int changed = 0, arms = 0;
        string worst = "";
        foreach (var key in _keys)
        {
            var p = _poses.Find(key)!;
            for (int side = 0; side < 2; side++)
            {
                int sign = side == 0 ? 1 : -1;
                var arm = new[] { p.Pitch(ArmOf(side)), p.Yaw(ArmOf(side)), p.Roll(ArmOf(side)) };
                int elbow = p.Pitch(ElbowOf(side));
                var hand = ArmReach.Hand(sign, arm, elbow);
                var (arm2, elbow2) = ArmReach.Solve(sign, hand, ArmReach.Swivel(sign, arm, elbow), arm);
                float handOff = (ArmReach.Hand(sign, arm2, elbow2) - hand).Length() * 100;
                float elbowOff = (ArmReach.Elbow(sign, arm2) - ArmReach.Elbow(sign, arm)).Length() * 100;
                arms++;
                if (elbow > 10 && (System.Math.Abs(arm2[0] - arm[0]) > 1 || System.Math.Abs(arm2[1] - arm[1]) > 1 || System.Math.Abs(arm2[2] - arm[2]) > 1 || System.Math.Abs(elbow2 - elbow) > 1))
                {
                    changed++;
                    if (changed <= 5) GD.Print($"armcheck: {key} {(side == 0 ? "r" : "l")} arm {string.Join(",", arm)} elbow {elbow} -> {string.Join(",", arm2)} elbow {elbow2}");
                }
                if (handOff > worstHand) { worstHand = handOff; worst = $"{key} {(side == 0 ? "r" : "l")}"; }
                worstElbow = System.Math.Max(worstElbow, elbowOff);
            }
        }
        GD.Print($"armcheck: {arms} arms, worst hand {worstHand:0.0} cm ({worst}), worst elbow {worstElbow:0.0} cm, {changed} bent arms written differently");
    }

    /// <summary>
    /// Checks the leg maths on every key's legs: each foot's place and knee turn, solved back into angles, must give the same
    /// foot and knee (within rounding to whole degrees).
    /// </summary>
    private void LegCheck()
    {
        float worstFoot = 0, worstKnee = 0;
        int legs = 0;
        string worst = "";
        foreach (var key in _keys)
        {
            var p = _poses.Find(key)!;
            for (int side = 0; side < 2; side++)
            {
                int sign = side == 0 ? 1 : -1;
                var leg = new[] { p.Pitch(LegOf(side)), p.Yaw(LegOf(side)), p.Roll(LegOf(side)) };
                int knee = p.Pitch(KneeOf(side));
                var foot = LegReach.Foot(sign, leg, knee);
                var (leg2, knee2) = LegReach.Solve(sign, foot, LegReach.Turn(sign, leg, knee), leg);
                float footOff = (LegReach.Foot(sign, leg2, knee2) - foot).Length() * 100;
                float kneeOff = (LegReach.Knee(sign, leg2) - LegReach.Knee(sign, leg)).Length() * 100;
                legs++;
                if (footOff > worstFoot) { worstFoot = footOff; worst = $"{key} {(side == 0 ? "r" : "l")}"; }
                worstKnee = System.Math.Max(worstKnee, kneeOff);
            }
        }
        GD.Print($"legcheck: {legs} legs, worst foot {worstFoot:0.0} cm ({worst}), worst knee {worstKnee:0.0} cm");
    }

    // ---------------------------------------------------------------- commands (--do), for checks without a mouse

    private async void RunScript(string script)
    {
        foreach (var raw in script.Split(';'))
        {
            var parts = raw.Trim().Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            string Arg(int i) => i < parts.Length ? parts[i] : "";
            switch (parts[0])
            {
                case "pose":
                    if (_keys.Contains(Arg(1))) Open(Arg(1), _edit.Side);
                    else Status($"no key '{Arg(1)}' in poses.csv", true);
                    break;
                // hand r|l|body; leg r|l; body
                case "hand": ShowPart(Arg(1).StartsWith('b') ? Part.Body : Part.Hand, Arg(1).StartsWith('l') ? 1 : Arg(1).StartsWith('b') ? _edit.Side : 0); break;
                case "leg": ShowPart(Part.Leg, Arg(1).StartsWith('l') ? 1 : 0); break;
                case "body": ShowPart(Part.Body, _edit.Side); break;
                case "mode": SetMode((Mode)System.Math.Max(0, System.Array.IndexOf(ModeKeys, Arg(1)))); break;
                case "set":
                    var p = _params.FirstOrDefault(x => x.Key == Arg(1));
                    if (p == null) Status($"no setting '{Arg(1)}' in this mode", true);
                    else if (int.TryParse(Arg(2), out var v)) Change(p, v);
                    break;
                case "view": _handView = Arg(1) != "body"; _faceView = Arg(1) == "face"; _snapFrames = 2; break;
                case "orbit": _frameIn = 0; _yaw = float.Parse(Arg(1)); _pitch = float.Parse(Arg(2)); break;
                case "zoom":
                    if (_handView) _handDistance = float.Parse(Arg(1));
                    else _bodyDistance = float.Parse(Arg(1));
                    break;
                case "save": Save(); break;
                case "saveall": SaveAll(); break;
                case "swings": GD.Print($"swings on {_edit.Pose}: " + (_swingLine.Visible ? _swingLine.Text : "none")); break;
                case "unsaved": GD.Print("unsaved: " + string.Join(", ", UnsavedParts().Select(x => $"{x.Pose} {PartShort[x.Index]}")) + " | line: " + _unsavedLine.Text
                    + " | key list: " + string.Join(" / ", Enumerable.Range(0, _keyList.ItemCount).Select(i => _keyList.GetItemText(i)).Where(t => t.StartsWith('●')))
                    + " | parts: " + string.Join(" / ", _partButtons.Select(b => b.Text))); break;
                case "copy": Copy(); break;
                case "paste": Paste(Arg(1) != "shape"); break;   // paste: the whole hand; paste shape: shape and wrist only
                case "undo": Undo(); break;
                case "shot":
                    _snapFrames = 6;
                    for (int i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    Screenshot(Arg(1));
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    break;
                case "look": ShowLook(Arg(1) != "old"); break;   // look game|old
                case "numbers": _numbersBox.Visible = Arg(1) != "off"; break;
                // panels off|on: the side panel and the replay bar (pictures of the model alone)
                case "panels": _sidePanel.Visible = _replayBox.Visible = Arg(1) != "off"; break;
                // replay [technique id]: play the key's move (or that one); speed 1|0.5|0.25|0.1; frame N (paused there, 1 = first);
                // play; pause; opponent on|off; endreplay
                case "replay":
                    StartReplay(Arg(1).Length > 0 ? MoveReplay.StringStart(_techniques, Arg(1)) : MoveOfKey());
                    break;
                case "speed":
                    if (float.TryParse(Arg(1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sp))
                        SetSpeed(System.Array.FindIndex(ReplaySpeeds, x => Mathf.IsEqualApprox(x, sp)));
                    break;
                case "frame":
                    if (Replaying && int.TryParse(Arg(1), out var fr)) { _replayPlaying = false; _replayAt = Mathf.Clamp(fr - 1, 0, _replay!.Count - 1); ShowReplayFrame(); SyncReplayBar(); }
                    break;
                case "play": if (Replaying && !_replayPlaying) TogglePlay(); break;
                case "pause": if (Replaying && _replayPlaying) TogglePlay(); break;
                case "opponent": _foeButton.ButtonPressed = Arg(1) != "off"; break;
                case "endreplay": EndReplay(true); break;
                case "headlock": _noHeadLock = Arg(1) == "off"; if (Replaying) ShowReplayFrame(); break;
                // grip on|off: the held opponent's forearm in the hero's hand (小擒拿手, look only)
                case "grip": _gripOn = Arg(1) != "off"; if (Replaying) ShowReplayFrame(); else Refresh(); break;
                case "gripcheck": GripCheck(Arg(1)); break;
                case "floorcheck": EndReplay(false); FloorCheck(); break;
                case "levelcheck": EndReplay(false); LevelCheck(); break;
                case "hangfoot": Mannequin.HangRaisedFoot = Arg(1) != "off"; if (Replaying) ShowReplayFrame(); else Refresh(); break;
                case "feetlog":
                    if (Replaying && _model != null && int.TryParse(Arg(1), out var fa) && int.TryParse(Arg(2), out var fb))
                        for (int fr2 = fa; fr2 <= fb && fr2 <= _replay!.Count; fr2++)
                        {
                            _replayAt = fr2 - 1;
                            ShowReplayFrame();
                            var (ar, al) = _model.AnkleHeights();
                            GD.Print($"feetlog {fr2} {_replay[fr2 - 1].Label.Split('\n')[0]} plant={_replay[fr2 - 1].PlantFeet} lift={_model.Position.Y * 100:0.0}cm sank={_model.SankBy * 100:0.0}cm ankles r={ar * 100:0.0} l={al * 100:0.0}cm");
                        }
                    break;
                case "feetfix": FighterModel.KeepFeetOnFloor = Arg(1) != "off"; if (Replaying) ShowReplayFrame(); else Refresh(); break;
                case "wait":
                    if (float.TryParse(Arg(1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var secs))
                        await ToSignal(GetTree().CreateTimer(secs, true, false, true), SceneTreeTimer.SignalName.Timeout);
                    break;
                case "print": GD.Print(_heading.Text + "\n" + _numbers.Text); break;
                case "armcheck": ArmCheck(); break;
                case "legcheck": LegCheck(); break;
                case "quit": GetTree().Quit(); return;
                default: Status($"unknown command '{parts[0]}'", true); break;
            }
        }
    }
}
