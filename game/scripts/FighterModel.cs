using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;
using PoseJoint = Shaolin36.Core.Poses.Joint;

namespace Shaolin36.Game;

/// <summary>
/// A rigged 3D fighter in the ink look, standing where its <see cref="Mannequin"/> stands (add it as the mannequin's child:
/// the origin is between the feet and it faces -Z, like the mannequin). It loads a Mixamo-rigged model made by the art
/// pipeline (.claude/skills/shaolin-3d-pipeline), swaps its materials for the ink shader (each painted tone flat paper or ink,
/// and the hero's robe its one grey, by Brand.cs; FigureLines draws its lines).
/// Posing: the mannequin it stands on calls <see cref="Follow"/> after every pose, and each bone takes the turn of the
/// mannequin's joint it matches (the arms and legs are first turned straight down, as the mannequin's hang at rest, so the
/// same angles mean the same thing on both). The chest's turn is spread over the three spine bones and the head's over the
/// neck and head, so the back and neck bend smoothly. Bones with no joint (fingers, toes, the sash strips) keep their rest
/// turn on the bone they hang from. Look only, like the mannequin.
/// Hands: each pose's hand rows (poses.csv hand_r / hand_l) shape the fingers from the hand forms (hands.csv), worked out once per
/// form from the rest skeleton in the hand's own frame, the same way as scripts/hand_forms.py does in Blender: the thumb bones
/// aimed, the fingers lined up, then curled tip first. Between keys the forms mix by their shares. The hand rows' angles
/// bend the wrist and turn the forearm (the forearm bone takes half the turn, so the skin twists along it).
/// Face (face.csv, made in the face studio): the head's skin is moved by the face controls when the model loads (look only),
/// its normals turned with it so the light's step and the outline follow; <see cref="ShapeFace"/> shapes it again live.
/// Feet (Chan, 2026-12-08: feet sank into the floor): the model's legs are longer than the mannequin's and its feet follow the
/// shin, so in deep stances its toes dug in. A foot near the floor lies flat on its sole (the shin's heading kept); a foot up
/// in the air (a kick, a jump) still follows the shin. Then, standing on its feet, the model moves up or down so its lowest
/// sole point (its own foot and toe vertices) touches the floor; in the air, lying or turned over it is only ever lifted out of
/// the floor. Look only: the mannequin and the rules are unchanged.
/// Secondary motion: the sash strips' bone chains (Strip0_1...) swing on Godot's spring bones, lagging behind the body and
/// settling after each move; capsules on the thighs and shins keep them out of the legs. A model with wide sleeves (the
/// boss: SleeveL0_1..., SleeveR0_1...) has each sleeve's chains turned to hang down from the arm every pose, then swung on
/// the springs too, with the body as one more capsule. A long robe (the boss: Robe0_1...) hangs from the hips on chains
/// that clear the legs and floor and, at the sides, follow the legs (<see cref="HangRobe"/>); it has no springs. A model
/// with cloth on chains is drawn on both sides of each face (ink_cloth.gdshader), its cloth's outline sunk behind it.
/// Enemies (Chan, 2026-12-11: easy, medium, and one for the mini boss and boss) use the same class: <see cref="EnemyPath"/>.
/// </summary>
public partial class FighterModel : Node3D
{
    /// <summary>The hero, 智诛, as the game has him (a copy of the newest art-source/work/..._body.glb).</summary>
    public const string DefaultHeroPath = "res://art/characters/zhizhu/zhizhu.glb";

    /// <summary>
    /// The hero's model: the game's own, or a file given with "-- --hero &lt;file.glb&gt;" (a model being tried, such as a new
    /// head from art-source/work, loaded straight from the file without importing it, so it stays out of the game).
    /// </summary>
    public static string HeroPath { get; set; } = DefaultHeroPath;

    /// <summary>The enemies' models by tier: easy (弟子), medium (武僧), boss (方丈, and any mini boss or boss).</summary>
    public static readonly string[] EnemyTiers = { "easy", "medium", "boss" };

    /// <summary>An enemy tier's model (<see cref="EnemyTiers"/>), from art-source/work/..._enemy_&lt;tier&gt;_5_assembled.glb.</summary>
    public static string EnemyPath(string tier) => $"res://art/characters/enemy_{tier}/enemy_{tier}.glb";

    private const string InkShaderPath = "res://art/shaders/ink.gdshader";
    // Both sides of each face, for a model with cloth on chains (a robe, wide sleeves): its inside shows when lifted.
    private const string InkClothShaderPath = "res://art/shaders/ink_cloth.gdshader";
    // ...and its cloth's outline shell sunk this far behind it along the line of sight (as far as the cloth's UV2 asks, see
    // enemy_assemble.py's sink_cloth): its outer wall and lining lie 1-2 cm apart, and bent hard, one's shell showed through the other.
    private const float ClothSink = 0.03f;
    private const string OutlineShaderPath = "res://art/shaders/ink_outline.gdshader";

    /// <summary>The fewest bones a model can have: Mixamo's standard skeleton with fingers has 65.</summary>
    public const int MinBones = 65;

    private readonly List<ShaderMaterial> _inks = new();
    private ShaderMaterial? _outline;
    private Color _tellColor;
    private float _tellAmount;

    /// <summary>
    /// The developer tools' look (the hand and face studios, pose-shots; Chan, Q25: leave them as they are): the painting's own
    /// greys with a hard light step, so a pose's shape can be judged. The game itself is always flat paper and ink. Set before
    /// a model is loaded; the hand studio loads the game's and switches between the two (<see cref="Shaded"/>).
    /// </summary>
    public static bool StudioLook { get; set; }

    private bool _shaded = StudioLook;

    /// <summary>
    /// This model in the developer tools' shaded look (true) or the game's flat paper and ink (false). Switching back and forth
    /// needs a model loaded without <see cref="StudioLook"/>: only that one has the robe and sash marked for the ink.
    /// </summary>
    public bool Shaded
    {
        get => _shaded;
        set
        {
            _shaded = value;
            foreach (var mat in _inks)
            {
                mat.SetShaderParameter("studio", value);
                // In the game FigureLines draws the lines; the shaded look keeps the outline shell it had.
                mat.NextPass = value ? _outline : null;
            }
            PutOnLook();
            if (value && IsInsideTree()) FollowSun();
        }
    }

    // The hero's trousers on his body's mesh (its rest pose, metres up): from the knees to the sash. Painted grey there is robe;
    // painted grey anywhere else on him (the leg wraps, a shaded arm) is paper or ink like the rest.
    private const float TrousersFrom = 0.47f, TrousersTo = 1.12f;
    // The sash on them, and how low its knot's ends hang at the front (the paper tones down to here are the knot's).
    private const float SashFrom = 0.97f, SashKnotFrom = 0.86f;

    // Which mannequin joint each bone copies.
    private enum Source { Rest, Hips, Spine, Spine1, Spine2, Neck, Head, ArmR, ForeArmR, ArmL, ForeArmL, LegR, ShinR, LegL, ShinL, Count }

    // Mixamo's bone names (after "mixamorig_"), the joint each copies, and for an arm or leg bone the bone its own line
    // runs to (its direction is turned straight down to match the mannequin's rest; a hand or foot takes its parent's turn).
    private static readonly (string bone, Source source, string? lineTo)[] Map =
    {
        ("Hips", Source.Hips, null), ("Spine", Source.Spine, null), ("Spine1", Source.Spine1, null), ("Spine2", Source.Spine2, null),
        ("Neck", Source.Neck, null), ("Head", Source.Head, null),
        ("RightArm", Source.ArmR, "RightForeArm"), ("RightForeArm", Source.ForeArmR, "RightHand"), ("RightHand", Source.ForeArmR, "RightForeArm"),
        ("LeftArm", Source.ArmL, "LeftForeArm"), ("LeftForeArm", Source.ForeArmL, "LeftHand"), ("LeftHand", Source.ForeArmL, "LeftForeArm"),
        ("RightUpLeg", Source.LegR, "RightLeg"), ("RightLeg", Source.ShinR, "RightFoot"), ("RightFoot", Source.ShinR, "RightLeg"),
        ("LeftUpLeg", Source.LegL, "LeftLeg"), ("LeftLeg", Source.ShinL, "LeftFoot"), ("LeftFoot", Source.ShinL, "LeftLeg"),
    };

    // The finger bones a hand form shapes, in the order of each side's arrays: the thumb's three, then each finger's three.
    private static readonly string[] FingerBones =
    {
        "Thumb1", "Thumb2", "Thumb3", "Index1", "Index2", "Index3", "Middle1", "Middle2", "Middle3",
        "Ring1", "Ring2", "Ring3", "Pinky1", "Pinky2", "Pinky3",
    };
    private static readonly (Finger finger, string bone)[] Fingers =
        { (Finger.Index, "Index"), (Finger.Middle, "Middle"), (Finger.Ring, "Ring"), (Finger.Pinky, "Pinky") };

    // Per side (0 right, 1 left): each finger bone's index, and each form's turn of each finger bone on the bone it hangs from.
    private readonly int[][] _fingerBones = new int[2][];
    private readonly Dictionary<string, Quaternion[]>[] _forms = { new(), new() };
    private int[] _fingerSlot = System.Array.Empty<int>();
    private readonly Quaternion[][] _shaped = { new Quaternion[FingerBones.Length], new Quaternion[FingerBones.Length] };
    private int _handR = -1, _handL = -1, _foreArmR = -1, _foreArmL = -1;
    private readonly int[] _handBone = { -1, -1 };

    // The forearm bone's share of the forearm's turn (the hand takes all of it).
    private const float ForeArmTwistShare = 0.5f;

    // How much of the chest's turn the two lower spine bones take (the top one takes all of it), and of the head's the neck.
    private const float SpineShare = 0.3f, Spine1Share = 0.65f, NeckShare = 0.3f;

    private Source[] _source = System.Array.Empty<Source>();
    private int[] _parent = System.Array.Empty<int>();
    private int[] _order = System.Array.Empty<int>();
    // Each bone's rest turn in the mannequin's space, with arms and legs turned straight down (for bones that copy a joint),
    // and relative to its parent bone (for the rest).
    private Basis[] _rest = System.Array.Empty<Basis>(), _restLocal = System.Array.Empty<Basis>();
    private Basis[] _global = System.Array.Empty<Basis>();
    private readonly Basis[] _joint = new Basis[(int)Source.Count];
    private Basis _toSkeleton = Basis.Identity;
    private int _hips;
    private Vector3 _hipsRest;
    private float _legScale = 1;

    // The strips' springs: how fast they come back to hanging from the hips, how much they slow down, how much they sag,
    // and how thick each strip is against the legs' capsules (thigh and shin radius).
    private const float StripStiffness = 1.2f, StripDrag = 0.45f, StripGravity = 0.4f, StripRadius = 0.025f;

    // The torn skirt's panels (chains Strip3 on; the sash tails are Strip0-2): longer and heavier cloth, so stiffer, slower to
    // swing and hanging harder (Chan, 2026-12-08: in 打穴冲指's lunge they flew out behind like a flag).
    private const int SashChains = 3;
    private const float SkirtStiffness = 2.2f, SkirtDrag = 0.65f, SkirtGravity = 0.9f;
    private const float ThighRadius = 0.09f, ShinRadius = 0.065f;

    // Wide sleeves (the boss: enemy_assemble.py's chains SleeveL0_1..., SleeveR0_1..., hanging from the arm bones): each chain
    // is first turned at its root to hang down (HangSleeves), then swung on a spring like the strips. Long, heavy cloth: stiff
    // and slow like the skirt. With the arm bone pointing straight up a chain keeps SleeveUpKeep of its own turn, so a raised
    // arm's sleeve falls off it outward instead of straight down along it (scripts/rig_check.py hangs them the same way).
    private const float SleeveStiffness = 2.0f, SleeveDrag = 0.6f, SleeveGravity = 0.5f, SleeveRadius = 0.04f, SleeveUpKeep = 0.5f;
    // With sleeves, the body is an obstacle too (a capsule from the hips to the neck), so a drape doesn't swing through it.
    private const float TorsoRadius = 0.12f;
    private static readonly string[] SleeveChains = { "SleeveL", "SleeveR" };

    // Each sleeve chain's root bone: its own line (to its child, in its frame) and its arm bone's line (in the arm bone's frame).
    private readonly List<(int bone, Vector3 line, Vector3 armLine)> _sleeves = new();
    private bool[] _isSleeveRoot = System.Array.Empty<bool>();

    /// <summary>The model's wide-sleeve chains (0 for a model without them).</summary>
    public int SleeveCount => _sleeves.Count;

    // A long robe (the boss: enemy_assemble.py's chains Robe0_1..., round the waist from the hips, all of its cloth on them but
    // the bare shins below its hem). There are no thighs inside it, so every pose (HangRobe) each chain is hung straight down at
    // its own flare, each bone, the root's first, swung out (away from the hips' middle) just far enough to clear the legs and
    // stay above the floor, and the chains at the sides follow the legs (see RobeFollowFull): a raised knee lifts the cloth
    // and it drapes from the leg, a deep horse stance tents it over the thighs. No springs: on chains this long they overshot
    // every quick turn and flared out like a board (Godot's springs follow the hips' place, not their turn); the robe's
    // look comes from the pose alone, the same at any frame rate.
    // How thick the legs are to the robe (thigh, shin, foot: they stand in for the legs it hasn't got), how far clear of them
    // it stays (a chain hanging nearer a leg at rest takes its rest distance less RobeGap instead), and how far above the floor.
    private const float RobeThigh = 0.10f, RobeShin = 0.075f, RobeFoot = 0.05f, RobeGap = 0.01f, RobeFloor = 0.01f;
    // A bone swings out at most this far from hanging (radians: a little above level; a thigh rising in front of a chain would
    // otherwise flip it up over itself into a fin, and the thighs under the robe aren't there to be seen through), tried in
    // RobeSteps steps and then narrowed down; only the part of a bone past RobeFrom of its length counts (the root's head is on
    // the waist, where a thigh may pass close).
    private const float RobeMaxSwing = 1.75f, RobeFrom = 0.25f;
    private const int RobeSteps = 32;
    // Turned upside down (the hips' up pointing down) a chain keeps this much of its turn with the hips instead of hanging.
    private const float RobeUpKeep = 0.5f;
    private static readonly (string from, string to, float radius)[] RobeLegs =
    {
        ("RightUpLeg", "RightLeg", RobeThigh), ("RightLeg", "RightFoot", RobeShin), ("RightFoot", "RightToeBase", RobeFoot),
        ("LeftUpLeg", "LeftLeg", RobeThigh), ("LeftLeg", "LeftFoot", RobeShin), ("LeftFoot", "LeftToeBase", RobeFoot),
    };

    // The robe's sides follow the legs (there are no thighs inside it, and its lining is fused to the shins at the sides): a
    // chain whose way out from the hips is within RobeFollowFull of a leg's follows that leg fully, fading out by RobeFollowNone
    // (radians). Following, each joint aims for where the leg carries its rest point: with the thigh above the knee, the shin
    // below (blended over RobeKnee either side of it).
    private const float RobeFollowFull = 0.55f, RobeFollowNone = 1.3f, RobeKnee = 0.06f;

    private sealed class RobeChain
    {
        public int[] Bones = System.Array.Empty<int>();
        public Vector3[] Lines = System.Array.Empty<Vector3>();     // each bone's line to the next joint, in its own frame
        public float[] Lengths = System.Array.Empty<float>();
        public Vector3 Outward;                                     // away from the hips' middle, in the hips' frame
        public float Flare;                                         // its rest angle out from straight down (radians)
        public float[] Radius = System.Array.Empty<float>();        // each RobeLegs capsule's radius for this chain
        public int Leg;                                             // the leg it follows: its thigh's index in RobeLegs
        public float Follow;                                        // how much it follows that leg (0 hangs, 1 follows)
        public Vector3[] Joints = System.Array.Empty<Vector3>();    // its joints at rest (skeleton space), the last one past its end
        public float[] ShinShare = System.Array.Empty<float>();     // each joint's share carried by the shin (the rest by the thigh)
    }
    private readonly List<RobeChain> _robe = new();
    private readonly (int from, int to)[] _robeLeg = new (int, int)[RobeLegs.Length];
    private readonly Vector3[] _robeA = new Vector3[RobeLegs.Length], _robeB = new Vector3[RobeLegs.Length];
    // Each leg capsule's bone from its rest to its pose now (skeleton space): what carries a following chain's rest points.
    private readonly Transform3D[] _robeLegRestInverse = new Transform3D[RobeLegs.Length], _robeLegMove = new Transform3D[RobeLegs.Length];
    private Vector3 _hipsUp;    // the hips' up, in their own frame

    /// <summary>The model's long-robe chains (0 for a model without them).</summary>
    public int RobeCount => _robe.Count;

    /// <summary>The springs that swing the strips and sleeves (null if the model has none).</summary>
    public SpringBoneSimulator3D? Springs { get; private set; }

    /// <summary>The body's mesh (the art pipeline names it &lt;name&gt;_game: zhizhu_game, enemy_boss_game...), not a strip.</summary>
    private static bool IsMainMesh(MeshInstance3D m) =>
        m.Name.ToString().Contains("_game") || m.Mesh?.ResourceName.Contains("_game") == true;

    // The face: the mesh holding the head piece (the points whose outline width, UV2.x, is under 1), every surface's arrays,
    // material and format as the model was made, the head's points and normals then, and the height of its lowest ring (where
    // it meets the body's neck, which stays put). Kept so each new shape starts from the model as made.
    private MeshInstance3D? _faceMesh;
    private Godot.Collections.Array[] _faceArrays = System.Array.Empty<Godot.Collections.Array>();
    private Material?[] _faceMaterials = System.Array.Empty<Material?>();
    private Mesh.PrimitiveType[] _facePrimitives = System.Array.Empty<Mesh.PrimitiveType>();
    private Mesh.ArrayFormat[] _faceFlags = System.Array.Empty<Mesh.ArrayFormat>();
    private int _faceSurface = -1;
    private System.Numerics.Vector3[] _facePositions = System.Array.Empty<System.Numerics.Vector3>();
    private System.Numerics.Vector3[] _faceNormals = System.Array.Empty<System.Numerics.Vector3>();
    private bool[] _faceHead = System.Array.Empty<bool>();
    private float _faceSeam;

    // The feet: each foot bone, the sole's up in its rest frame, and the sole points (foot and toe vertices of the skinned
    // meshes, each in its main bone's frame at rest).
    private readonly int[] _foot = { -1, -1 };
    private readonly Vector3[] _footUp = new Vector3[2];
    private (int bone, Vector3 local)[] _sole = System.Array.Empty<(int, Vector3)>();
    // Points spread over the whole body's skin (every few vertices of the main mesh, each in its main bone's frame at rest):
    // turned over or off its feet (a roll, a dive, lying down) the model keeps all of them out of the floor, not just the soles.
    private (int bone, Vector3 local)[] _bodyPoints = System.Array.Empty<(int, Vector3)>();
    private const int BodyPointEvery = 5;

    /// <summary>A foot this close to the floor (its ankle, metres) lies flat; from here up to <see cref="FlatUntil"/> it follows the shin more and more.</summary>
    private const float FlatBelow = 0.16f, FlatUntil = 0.30f;

    /// <summary>Keeps the feet out of the floor (levelled and lifted, see the class notes). On by default; off to compare.</summary>
    public static bool KeepFeetOnFloor { get; set; } = true;

    /// <summary>Also keeps the whole body out of the floor when turned over or off its feet. On by default; off to compare.</summary>
    public static bool KeepBodyOutOfFloor { get; set; } = true;

    /// <summary>The lowest sole point below the floor before the last <see cref="Follow"/> put it right, in metres (0: none).</summary>
    public float SankBy { get; private set; }

    /// <summary>The lowest sole point's height after the last <see cref="Follow"/>, in metres (0: on the floor).</summary>
    public float SoleHeight { get; private set; }

    /// <summary>The lowest point of the body's skin after the last <see cref="Follow"/>, in metres (0: on the floor).</summary>
    public float BodyHeight { get; private set; }

    /// <summary>The model's skeleton (bones named as Mixamo names them, "mixamorig_Hips"...).</summary>
    public Skeleton3D Skeleton { get; private set; } = null!;

    /// <summary>How its painting is made flat (Brand.cs).</summary>
    public Brand.FigureInk Look { get; private set; }

    /// <summary>Its meshes (智诛: the body, and the sash strips that hang from their own bones).</summary>
    public List<MeshInstance3D> Meshes { get; } = new();

    public FighterModel() { }

    /// <summary>
    /// The model at <paramref name="path"/>, ready to add, or null (with the reason in <paramref name="problem"/>). With
    /// <paramref name="hands"/> (hands.csv) its fingers take the poses' hand forms; without, they stay at the rig's rest.
    /// </summary>
    public static FighterModel? Load(string path, HandSheet? hands, out string problem) => Load(path, hands, null, out problem);

    /// <summary>As <see cref="Load(string, HandSheet, out string)"/>, with the head shaped by <paramref name="face"/> (face.csv), if given.</summary>
    public static FighterModel? Load(string path, HandSheet? hands, FaceSheet? face, out string problem)
    {
        problem = "";
        var root = path.StartsWith("res://") ? Imported(path, out problem) : FromFile(path, out problem);
        if (root == null) return null;
        var model = new FighterModel { Name = "Model" };
        // The art pipeline exports the model facing +Z (glTF's front); the fighter faces -Z.
        root.RotationDegrees = new Vector3(0, 180, 0);
        model.AddChild(root);
        foreach (var n in root.FindChildren("*", nameof(Skeleton3D), true, false))
            if (n is Skeleton3D s) model.Skeleton = s;
        foreach (var n in root.FindChildren("*", nameof(MeshInstance3D), true, false))
            if (n is MeshInstance3D m) model.Meshes.Add(m);
        if (model.Skeleton == null || model.Skeleton.GetBoneCount() < MinBones || model.Meshes.Count == 0)
        {
            problem = $"{path}: {model.Skeleton?.GetBoneCount() ?? 0} bones, {model.Meshes.Count} meshes (needs a rig of {MinBones}+ bones)";
            model.Free();
            return null;
        }
        model.Look = Brand.InkOf(System.IO.Path.GetFileNameWithoutExtension(path));
        model.Ink(model.Look);
        if (!model.Rig(out problem))
        {
            problem = $"{path}: {problem}";
            model.Free();
            return null;
        }
        model.AddSprings();
        model.FindSoles();
        if (hands != null && !model.ShapeHands(hands, out problem))
        {
            problem = $"{path}: {problem}";
            model.Free();
            return null;
        }
        // face.csv's areas were measured on the game's own head: a model being tried is shown as it was made.
        if (face != null && face.Edited > 0 && path == DefaultHeroPath && !model.ShapeFace(new FaceShape(face.Controls), out problem))
        {
            problem = $"{path}: {problem}";
            model.Free();
            return null;
        }
        return model;
    }

    /// <summary>A model the project has imported (res://).</summary>
    private static Node3D? Imported(string path, out string problem)
    {
        problem = "";
        if (!ResourceLoader.Exists(path))
        {
            problem = $"{path} is missing";
            return null;
        }
        if (ResourceLoader.Load(path) is not PackedScene scene)
        {
            problem = $"{path} is not a model";
            return null;
        }
        return scene.Instantiate<Node3D>();
    }

    /// <summary>A glTF file read at run time (--hero), with no import into the project.</summary>
    private static Node3D? FromFile(string path, out string problem)
    {
        problem = "";
        if (!FileAccess.FileExists(path))
        {
            problem = $"{path} is missing";
            return null;
        }
        var doc = new GltfDocument();
        var state = new GltfState();
        var error = doc.AppendFromFile(path, state);
        if (error != Error.Ok || doc.GenerateScene(state) is not Node3D root)
        {
            problem = $"{path} didn't load ({error})";
            return null;
        }
        return root;
    }

    private int Bone(string name)
    {
        foreach (var prefix in new[] { "mixamorig_", "mixamorig:", "" })
        {
            int i = Skeleton.FindBone(prefix + name);
            if (i >= 0) return i;
        }
        return -1;
    }

    /// <summary>Reads the skeleton's rest pose and works out how each bone follows the mannequin.</summary>
    private bool Rig(out string problem)
    {
        problem = "";
        int n = Skeleton.GetBoneCount();
        _source = new Source[n];
        _parent = new int[n];
        _rest = new Basis[n];
        _restLocal = new Basis[n];
        _global = new Basis[n];
        // From the skeleton's space to the mannequin's (this node's): the model's own turn (it faces -Z here).
        var toHere = Transform3D.Identity;
        for (Node? x = Skeleton; x != null && x != this; x = x.GetParent())
            if (x is Node3D x3) toHere = x3.Transform * toHere;
        var q = toHere.Basis.Orthonormalized();
        _toSkeleton = q.Inverse();

        var order = new List<int>();
        void Walk(int b)
        {
            order.Add(b);
            foreach (int c in Skeleton.GetBoneChildren(b)) Walk(c);
        }
        foreach (int r in Skeleton.GetParentlessBones()) Walk(r);
        _order = order.ToArray();
        for (int b = 0; b < n; b++)
        {
            _parent[b] = Skeleton.GetBoneParent(b);
            _restLocal[b] = Skeleton.GetBoneRest(b).Basis.Orthonormalized();
        }

        Vector3 At(int b) => q * Skeleton.GetBoneGlobalRest(b).Origin;
        foreach (var (name, source, lineTo) in Map)
        {
            int b = Bone(name);
            if (b < 0)
            {
                problem = $"no {name} bone (needs Mixamo's skeleton)";
                return false;
            }
            var turn = Basis.Identity;
            if (lineTo != null)
            {
                int to = Bone(lineTo);
                if (to < 0)
                {
                    problem = $"no {lineTo} bone";
                    return false;
                }
                // A hand or foot points the way its forearm or shin does; the forearm's line runs from its parent bone.
                bool end = name.EndsWith("Hand") || name.EndsWith("Foot");
                var line = end ? At(b) - At(to) : At(to) - At(b);
                turn = new Basis(new Quaternion(line.Normalized(), Vector3.Down));
            }
            _source[b] = source;
            _rest[b] = (turn * q * Skeleton.GetBoneGlobalRest(b).Basis).Orthonormalized();
        }
        FindSleeves();
        _hips = Bone("Hips");
        _hipsRest = Skeleton.GetBoneRest(_hips).Origin;
        FindRobe();
        // The model's legs are longer or shorter than the mannequin's: a crouch lowers its hips by as much more or less.
        float legRoot = (At(Bone("RightUpLeg")).Y + At(Bone("LeftUpLeg")).Y) / 2;
        _legScale = legRoot / Mannequin.LegRootHeight;
        return true;
    }

    /// <summary>
    /// The feet's bones and sole points: every vertex of a skinned mesh whose main bone is a foot or toe bone, kept in that
    /// bone's frame at rest (the skin's bind pose), so its place can be worked out from the bone's pose each frame.
    /// </summary>
    private void FindSoles()
    {
        for (int side = 0; side < 2; side++)
        {
            int b = _foot[side] = Bone(side == 0 ? "RightFoot" : "LeftFoot");
            if (b >= 0) _footUp[side] = (Skeleton.GetBoneGlobalRest(b).Basis.Inverse() * Vector3.Up).Normalized();
        }
        var sole = new List<(int, Vector3)>();
        var body = new List<(int, Vector3)>();
        foreach (var m in Meshes)
        {
            bool main = IsMainMesh(m);
            if (m.Skin is not Skin skin || m.Mesh is not ArrayMesh mesh) continue;
            var boneOf = new int[skin.GetBindCount()];
            for (int k = 0; k < boneOf.Length; k++)
            {
                int bone = skin.GetBindBone(k);
                boneOf[k] = bone >= 0 ? bone : Skeleton.FindBone(skin.GetBindName(k));
            }
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var arrays = mesh.SurfaceGetArrays(s);
                if (arrays[(int)Mesh.ArrayType.Vertex].Obj is not Vector3[] verts || arrays[(int)Mesh.ArrayType.Bones].Obj is not int[] bones
                    || arrays[(int)Mesh.ArrayType.Weights].Obj is not float[] weights || verts.Length == 0) continue;
                int per = bones.Length / verts.Length;
                for (int i = 0; i < verts.Length; i++)
                {
                    int best = 0;
                    for (int k = 1; k < per; k++)
                        if (weights[i * per + k] > weights[i * per + best]) best = k;
                    if (weights[i * per + best] < 0.5f) continue;
                    int bind = bones[i * per + best];
                    if (bind < 0 || bind >= boneOf.Length || boneOf[bind] < 0) continue;
                    var name = Skeleton.GetBoneName(boneOf[bind]);
                    // Cloth on its own chains (a robe's hem, a sleeve) doesn't hold the body up off the floor.
                    bool cloth = name.StartsWith("Robe") || name.StartsWith("Sleeve");
                    if (main && !cloth && i % BodyPointEvery == 0) body.Add((boneOf[bind], skin.GetBindPose(bind) * verts[i]));
                    if (!name.Contains("Foot") && !name.Contains("Toe")) continue;
                    sole.Add((boneOf[bind], skin.GetBindPose(bind) * verts[i]));
                }
            }
        }
        _sole = sole.ToArray();
        _bodyPoints = body.ToArray();
    }

    /// <summary>Each foot's ankle height in the world now, metres (right, left), for checks.</summary>
    public (float right, float left) AnkleHeights()
    {
        var at = Skeleton.GlobalTransform;
        float H(int b) => b < 0 ? 0 : (at * Skeleton.GetBoneGlobalPose(b).Origin).Y;
        return (H(_foot[0]), H(_foot[1]));
    }

    /// <summary>The lowest sole point's height in the world now, in metres (the floor is at 0).</summary>
    public float SoleLowest()
    {
        if (_sole.Length == 0) return 0;
        var at = Skeleton.GlobalTransform;
        float low = float.MaxValue;
        foreach (var (bone, local) in _sole) low = Mathf.Min(low, (at * (Skeleton.GetBoneGlobalPose(bone) * local)).Y);
        return low;
    }

    /// <summary>The lowest of the body's skin points (<see cref="_bodyPoints"/>) in the world now, in metres.</summary>
    public float BodyLowest()
    {
        if (_bodyPoints.Length == 0) return SoleLowest();
        var at = Skeleton.GlobalTransform;
        var pose = new Dictionary<int, Transform3D>();
        float low = float.MaxValue;
        foreach (var (bone, local) in _bodyPoints)
        {
            if (!pose.TryGetValue(bone, out var g)) pose[bone] = g = at * Skeleton.GetBoneGlobalPose(bone);
            low = Mathf.Min(low, (g * local).Y);
        }
        return low;
    }

    /// <summary>
    /// Levels the feet near the floor and keeps the soles out of it (see the class notes). <paramref name="planted"/>: the
    /// mannequin stands on its feet, so the lowest sole goes onto the floor, up or down; else it is only lifted out of it.
    /// Turned over or off its feet (Chan, 虎形拳's dive and roll sank into the floor: the model's longer body reaches lower than
    /// the stick figure's), the whole body's skin is kept out of the floor too, so the head, back and hands roll on it.
    /// Turned over and resting on the floor (<paramref name="restOnFloor"/>: a roll, lying, a fall; not 瞬身术's flight), its
    /// lowest skin goes onto the floor, down as well as up (Chan, 2026-12-14: the tucked roll floated, the model's ball sitting
    /// higher than the stick figure's). <paramref name="floor"/>: where planted feet stand, metres above the floor (a jumping
    /// strike's hop, 鹤形拳's kick: Chan 2026-12-17, the model stayed on the floor through it, its lowest sole pulled back down).
    /// </summary>
    private void FeetOnFloor(Pose pose, bool planted, bool restOnFloor = false, float floor = 0)
    {
        Position = Vector3.Zero;
        SankBy = 0;
        SoleHeight = SoleLowest();
        BodyHeight = BodyLowest();
        if (!KeepFeetOnFloor || _sole.Length == 0) return;
        if (planted && !pose.IsTurnedOver)
        {
            var at = Skeleton.GlobalTransform;
            for (int side = 0; side < 2; side++)
            {
                int b = _foot[side];
                if (b < 0) continue;
                var g = Skeleton.GetBoneGlobalPose(b);
                float ankle = (at * g.Origin).Y;
                float t = Mathf.Clamp((FlatUntil - ankle) / (FlatUntil - FlatBelow), 0, 1);
                if (t <= 0) continue;
                t = t * t * (3 - 2 * t);
                // The sole's up as the shin leaves it, turned the short way to the world's up: flat, the heading kept.
                var up = (at.Basis * (g.Basis * _footUp[side])).Normalized();
                var flat = new Basis(new Quaternion(up, Vector3.Up).Normalized()).Slerp(Basis.Identity, 1 - t);
                var world = (at.Basis * g.Basis).Orthonormalized();
                var want = at.Basis.Inverse() * (flat * world);
                int p = Skeleton.GetBoneParent(b);
                var parent = p < 0 ? Basis.Identity : Skeleton.GetBoneGlobalPose(p).Basis;
                Skeleton.SetBonePoseRotation(b, (parent.Inverse() * want).Orthonormalized().GetRotationQuaternion());
            }
        }
        float low = SoleLowest();
        SankBy = Mathf.Max(0, -low);
        float lift = planted ? floor - low : Mathf.Max(0, -low);
        float bodyLow = BodyLowest();
        if (KeepBodyOutOfFloor && (pose.IsTurnedOver || !planted))
        {
            SankBy = Mathf.Max(SankBy, -bodyLow);
            lift = Mathf.Max(lift, -bodyLow);
            if (restOnFloor && pose.IsTurnedOver) lift = -bodyLow;
        }
        // The lift is in the world's metres; the mannequin it stands on may be drawn bigger (brains.csv size).
        float scale = GetParent() is Node3D stand ? Mathf.Max(stand.GlobalBasis.Scale.Y, 1e-3f) : 1;
        Position = new Vector3(0, lift / scale, 0);
        SoleHeight = low + lift;
        BodyHeight = bodyLow + lift;
    }

    /// <summary>The wrist's turn for bone <paramref name="b"/> if it is a hand or forearm bone (a forearm takes part of the twist).</summary>
    private Basis WristOf(int b, Pose pose)
    {
        if (b == _handR) return Wrist(+1, pose.Pitch(PoseJoint.HandR), pose.Yaw(PoseJoint.HandR), pose.Roll(PoseJoint.HandR));
        if (b == _handL) return Wrist(-1, pose.Pitch(PoseJoint.HandL), pose.Yaw(PoseJoint.HandL), pose.Roll(PoseJoint.HandL));
        if (b == _foreArmR) return Twist(+1, pose.Yaw(PoseJoint.HandR) * ForeArmTwistShare);
        if (b == _foreArmL) return Twist(-1, pose.Yaw(PoseJoint.HandL) * ForeArmTwistShare);
        return Basis.Identity;
    }

    /// <summary>The sleeve chains' roots (SleeveL0_1, SleeveL1_1..., SleeveR0_1...), each with its own line and its arm bone's.</summary>
    private void FindSleeves()
    {
        _sleeves.Clear();
        _isSleeveRoot = new bool[Skeleton.GetBoneCount()];
        foreach (var chain in SleeveChains)
            for (int c = 0; ; c++)
            {
                int b = Skeleton.FindBone($"{chain}{c}_1");
                if (b < 0) break;
                int p = Skeleton.GetBoneParent(b);
                var kids = Skeleton.GetBoneChildren(b);
                if (p < 0 || kids.Length == 0) continue;
                // The arm bone's line: to its own child on the arm (the forearm or the hand), not to a sleeve chain.
                var armLine = Vector3.Zero;
                foreach (int k in Skeleton.GetBoneChildren(p))
                    if (!Skeleton.GetBoneName(k).Contains("Sleeve")) armLine = Skeleton.GetBoneRest(k).Origin;
                if (armLine.LengthSquared() < 1e-10f) continue;
                _sleeves.Add((b, Skeleton.GetBoneRest(kids[0]).Origin.Normalized(), armLine.Normalized()));
                _isSleeveRoot[b] = true;
            }
    }

    /// <summary>
    /// A sleeve chain's root turned to hang: from its turn as its arm carries it (<paramref name="g"/>, skeleton space), the
    /// shortest way toward the world's down; all the way while its arm bone is level or points down, half way with it pointing
    /// straight up (<see cref="SleeveUpKeep"/>).
    /// </summary>
    private Basis Hang(int b, Basis g, int parent, Vector3 down)
    {
        foreach (var (bone, line, armLine) in _sleeves)
        {
            if (bone != b) continue;
            var now = (g * line).Normalized();
            var arm = (_global[parent] * armLine).Normalized();
            float up = Mathf.Max(0, -arm.Dot(down));
            if (now.Dot(down) > 0.99999f) return g;
            var turn = Quaternion.Identity.Slerp(new Quaternion(now, down), 1 - SleeveUpKeep * up);
            return (new Basis(turn) * g).Orthonormalized();
        }
        return g;
    }

    /// <summary>
    /// The robe's chains (Robe0_1, Robe1_1...): each bone's line and length, which way is out from the hips' middle, the chain's
    /// flare, and how close each leg capsule may come (its RobeLegs radius, or less if the chain hangs nearer that leg at rest).
    /// </summary>
    private void FindRobe()
    {
        _robe.Clear();
        if (Skeleton.FindBone("Robe0_1") < 0) return;
        for (int k = 0; k < RobeLegs.Length; k++)
        {
            _robeLeg[k] = (Bone(RobeLegs[k].from), Bone(RobeLegs[k].to));
            if (_robeLeg[k].from < 0 || _robeLeg[k].to < 0) return;
            _robeA[k] = Skeleton.GetBoneGlobalRest(_robeLeg[k].from).Origin;
            _robeB[k] = Skeleton.GetBoneGlobalRest(_robeLeg[k].to).Origin;
            _robeLegRestInverse[k] = Skeleton.GetBoneGlobalRest(_robeLeg[k].from).AffineInverse();
        }
        var restDown = (_toSkeleton * Vector3.Down).Normalized();
        float Height(Vector3 p) => -p.Dot(restDown);
        var hips = Skeleton.GetBoneGlobalRest(_hips);
        var hipsBasis = hips.Basis.Orthonormalized();
        _hipsUp = (hipsBasis.Inverse() * -restDown).Normalized();
        for (int c = 0; ; c++)
        {
            int b = Skeleton.FindBone($"Robe{c}_1");
            if (b < 0) break;
            var bones = new List<int>();
            for (int x = b; ; x = Skeleton.GetBoneChildren(x)[0])
            {
                bones.Add(x);
                if (Skeleton.GetBoneChildren(x).Length == 0) break;
            }
            if (bones.Count < 2) continue;
            // The joints at rest: each bone's head, and past the last one more bone's length on the same line.
            var joints = new Vector3[bones.Count + 1];
            for (int i = 0; i < bones.Count; i++) joints[i] = Skeleton.GetBoneGlobalRest(bones[i]).Origin;
            joints[^1] = joints[^2] + (joints[^2] - joints[^3]);
            var chain = new RobeChain
            {
                Bones = bones.ToArray(),
                Lines = new Vector3[bones.Count],
                Lengths = new float[bones.Count],
                Radius = new float[RobeLegs.Length],
            };
            for (int i = 0; i < bones.Count; i++)
            {
                var line = joints[i + 1] - joints[i];
                chain.Lengths[i] = line.Length();
                chain.Lines[i] = (Skeleton.GetBoneGlobalRest(bones[i]).Basis.Orthonormalized().Inverse() * line).Normalized();
            }
            var outward = joints[0] - hips.Origin;
            outward = (outward - restDown * outward.Dot(restDown)).Normalized();
            chain.Outward = hipsBasis.Inverse() * outward;
            var along = (joints[^1] - joints[0]).Normalized();
            chain.Flare = Mathf.Atan2(along.Dot(outward), along.Dot(restDown));
            for (int k = 0; k < RobeLegs.Length; k++)
            {
                float clear = float.MaxValue;
                for (int i = 0; i < bones.Count; i++)
                    clear = Mathf.Min(clear, SegmentDistance(joints[i].Lerp(joints[i + 1], RobeFrom), joints[i + 1], _robeA[k], _robeB[k]));
                chain.Radius[k] = Mathf.Clamp(clear - RobeGap, 0, RobeLegs[k].radius);
            }
            // The leg it follows: the one whose hip joint is nearest its way out from the hips, by angle.
            for (int leg = 0; leg < RobeLegs.Length; leg += 3)
            {
                var legOut = _robeA[leg] - hips.Origin;
                legOut = (legOut - restDown * legOut.Dot(restDown)).Normalized();
                float angle = outward.AngleTo(legOut);
                float t = Mathf.Clamp((angle - RobeFollowFull) / (RobeFollowNone - RobeFollowFull), 0, 1);
                float follow = 1 - t * t * (3 - 2 * t);
                if (follow <= chain.Follow) continue;
                chain.Follow = follow;
                chain.Leg = leg;
            }
            chain.Joints = joints;
            chain.ShinShare = new float[joints.Length];
            float knee = Height(_robeA[chain.Leg + 1]);
            for (int i = 0; i < joints.Length; i++)
            {
                float t = Mathf.Clamp((knee + RobeKnee - Height(joints[i])) / (2 * RobeKnee), 0, 1);
                chain.ShinShare[i] = t * t * (3 - 2 * t);
            }
            _robe.Add(chain);
        }
    }

    /// <summary>The point of segment ab nearest p.</summary>
    private static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float len = ab.LengthSquared();
        return len < 1e-12f ? a : a + ab * Mathf.Clamp((p - a).Dot(ab) / len, 0, 1);
    }

    /// <summary>The shortest distance between segments pq and ab.</summary>
    private static float SegmentDistance(Vector3 p, Vector3 q, Vector3 a, Vector3 b)
    {
        Vector3 d1 = q - p, d2 = b - a, r = p - a;
        float aa = d1.Dot(d1), ee = d2.Dot(d2), f = d2.Dot(r);
        float s, t;
        if (aa < 1e-12f && ee < 1e-12f) return r.Length();
        if (aa < 1e-12f)
        {
            s = 0;
            t = Mathf.Clamp(f / ee, 0, 1);
        }
        else
        {
            float c = d1.Dot(r);
            if (ee < 1e-12f)
            {
                t = 0;
                s = Mathf.Clamp(-c / aa, 0, 1);
            }
            else
            {
                float bb = d1.Dot(d2), den = aa * ee - bb * bb;
                s = den > 1e-12f ? Mathf.Clamp((bb * f - c * ee) / den, 0, 1) : 0;
                t = (bb * s + f) / ee;
                if (t < 0)
                {
                    t = 0;
                    s = Mathf.Clamp(-c / aa, 0, 1);
                }
                else if (t > 1)
                {
                    t = 1;
                    s = Mathf.Clamp((bb - c) / aa, 0, 1);
                }
            }
        }
        return (p + d1 * s - (a + d2 * t)).Length();
    }

    /// <summary>
    /// Hangs the robe for the pose now (after the body and feet are posed): each chain, root first, each bone hung straight
    /// down at the chain's flare, then swung out in the plane of down and out-from-the-hips just far enough that its lower part
    /// clears every leg capsule and its end stays above the floor (or, if no swing clears, as far as clears most); then, as far
    /// as the chain follows a leg, turned to aim its end where that leg carries it (settled onto the leg, not held above it).
    /// Turned over, the chain keeps <see cref="RobeUpKeep"/> of its turn with the hips.
    /// </summary>
    private void HangRobe(Vector3 down)
    {
        if (_robe.Count == 0) return;
        for (int k = 0; k < RobeLegs.Length; k++)
        {
            var pose = Skeleton.GetBoneGlobalPose(_robeLeg[k].from);
            _robeA[k] = pose.Origin;
            _robeB[k] = Skeleton.GetBoneGlobalPose(_robeLeg[k].to).Origin;
            _robeLegMove[k] = pose.Orthonormalized() * _robeLegRestInverse[k];
        }
        var at = Skeleton.GlobalTransform;
        var hips = Skeleton.GetBoneGlobalPose(_hips);
        var hipsBasis = hips.Basis.Orthonormalized();
        float keep = 1 - RobeUpKeep * Mathf.Max(0, (hipsBasis * _hipsUp).Dot(down));
        foreach (var chain in _robe)
        {
            int root = chain.Bones[0];
            var outward = hipsBasis * chain.Outward;
            outward -= down * outward.Dot(down);
            // Lying on its side with this chain straight above or below the hips: it stays as the hips carry it.
            if (outward.LengthSquared() < 0.04f) continue;
            outward = outward.Normalized();
            var head = hips * Skeleton.GetBoneRest(root).Origin;
            var g = hipsBasis;
            for (int i = 0; i < chain.Bones.Length; i++)
            {
                int b = chain.Bones[i];
                var mine = (g * _restLocal[b]).Orthonormalized();
                var now = (mine * chain.Lines[i]).Normalized();
                var want = Swing(chain, i, head, down, outward, at);
                if (chain.Follow > 0)
                {
                    // where the leg carries this bone's end: by the thigh above the knee, the shin below
                    var end = chain.Joints[i + 1];
                    float shin = chain.ShinShare[i + 1];
                    var carried = (_robeLegMove[chain.Leg] * end).Lerp(_robeLegMove[chain.Leg + 1] * end, shin);
                    // Loose cloth doesn't stay its rest distance above a raised leg (the cloth in front of a thigh, with the knee
                    // up): it settles onto the leg, no higher above its line than the leg is thick.
                    int k = shin < 0.5f ? chain.Leg : chain.Leg + 1;
                    var on = ClosestOnSegment(carried, _robeA[k], _robeB[k]);
                    float above = (carried - on).Dot(-down);
                    if (above > RobeLegs[k].radius) carried += down * (above - RobeLegs[k].radius);
                    var follow = carried - head;
                    if (follow.LengthSquared() > 1e-8f)
                    {
                        follow = follow.Normalized();
                        var bend = want.Dot(follow) > 0.99999f ? Quaternion.Identity
                            : want.Dot(follow) < -0.9999f ? new Quaternion(outward, Mathf.Pi) : new Quaternion(want, follow);
                        want = (Quaternion.Identity.Slerp(bend, chain.Follow) * want).Normalized();
                    }
                }
                var turn = now.Dot(want) > 0.99999f ? Quaternion.Identity
                    : now.Dot(want) < -0.9999f ? new Quaternion(outward, Mathf.Pi) : new Quaternion(now, want);
                if (keep < 1) turn = Quaternion.Identity.Slerp(turn, keep);
                var turned = (new Basis(turn) * mine).Orthonormalized();
                Skeleton.SetBonePoseRotation(b, (g.Inverse() * turned).Orthonormalized().GetRotationQuaternion());
                head += (turned * chain.Lines[i]).Normalized() * chain.Lengths[i];
                g = turned;
            }
        }
    }

    /// <summary>Bone <paramref name="i"/> of the chain, its head at <paramref name="head"/>: the way it hangs (see <see cref="HangRobe"/>).</summary>
    private Vector3 Swing(RobeChain chain, int i, Vector3 head, Vector3 down, Vector3 outward, Transform3D at)
    {
        float length = chain.Lengths[i];
        Vector3 Way(float a) => down * Mathf.Cos(a) + outward * Mathf.Sin(a);
        float Clear(float a)
        {
            var tail = head + Way(a) * length;
            float clear = (at * tail).Y - RobeFloor;
            var from = head.Lerp(tail, RobeFrom);
            for (int k = 0; k < RobeLegs.Length; k++)
                if (chain.Radius[k] > 0) clear = Mathf.Min(clear, SegmentDistance(from, tail, _robeA[k], _robeB[k]) - chain.Radius[k]);
            return clear;
        }
        float start = chain.Flare;
        if (Clear(start) >= 0) return Way(start);
        float best = start, bestClear = float.MinValue, last = start;
        for (int s = 1; s <= RobeSteps; s++)
        {
            float a = start + (RobeMaxSwing - start) * s / RobeSteps;
            float clear = Clear(a);
            if (clear >= 0)
            {
                // the first clear swing, narrowed down between the last blocked step and this one
                float lo = last, hi = a;
                for (int r = 0; r < 5; r++)
                {
                    float mid = (lo + hi) / 2;
                    if (Clear(mid) >= 0) hi = mid;
                    else lo = mid;
                }
                return Way(hi);
            }
            if (clear > bestClear)
            {
                bestClear = clear;
                best = a;
            }
            last = a;
        }
        return Way(best);
    }

    /// <summary>Puts every strip chain (bones named Strip&lt;n&gt;_1, _2...) on a spring, with the legs as obstacles.</summary>
    private void AddSprings()
    {
        var roots = new List<int>();
        for (int c = 0; ; c++)
        {
            int b = Skeleton.FindBone($"Strip{c}_1");
            if (b < 0) break;
            roots.Add(b);
        }
        int strips = roots.Count;
        foreach (var sleeve in _sleeves) roots.Add(sleeve.bone);
        if (roots.Count == 0) return;
        var springs = new SpringBoneSimulator3D { Name = "StripSprings", SettingCount = roots.Count };
        int hips = Bone("Hips");
        for (int i = 0; i < roots.Count; i++)
        {
            // Down the chain to its last bone; the spring reaches on past it by one more bone's length (the strip's tail).
            int end = roots[i], before = roots[i];
            while (Skeleton.GetBoneChildren(end).Length > 0)
            {
                before = end;
                end = Skeleton.GetBoneChildren(end)[0];
            }
            float tail = Skeleton.GetBoneGlobalRest(end).Origin.DistanceTo(Skeleton.GetBoneGlobalRest(before).Origin);
            springs.SetRootBone(i, roots[i]);
            springs.SetEndBone(i, end);
            springs.SetExtendEndBone(i, true);
            springs.SetEndBoneDirection(i, SkeletonModifier3D.BoneDirection.FromParent);
            springs.SetEndBoneLength(i, tail);
            bool sleeve = i >= strips, skirt = !sleeve && i >= SashChains;
            springs.SetStiffness(i, sleeve ? SleeveStiffness : skirt ? SkirtStiffness : StripStiffness);
            springs.SetDrag(i, sleeve ? SleeveDrag : skirt ? SkirtDrag : StripDrag);
            springs.SetGravity(i, sleeve ? SleeveGravity : skirt ? SkirtGravity : StripGravity);
            springs.SetRadius(i, sleeve ? SleeveRadius : StripRadius);
            springs.SetEnableAllChildCollisions(i, true);
            // Swing with the body's own movement (turns, kicks, the hips' sway), not with its travel across the floor: a lunge or
            // a dash slides the whole fighter metres in a few frames, and measured from the world the cloth flew out behind.
            if (hips >= 0)
            {
                springs.SetCenterFrom(i, SpringBoneSimulator3D.CenterFrom.Bone);
                springs.SetCenterBone(i, hips);
            }
        }
        // The legs: a capsule along each thigh and shin, so the strips hang in front of the legs instead of through them.
        var obstacles = new List<(string, string, float)>
        {
            ("RightUpLeg", "RightLeg", ThighRadius), ("RightLeg", "RightFoot", ShinRadius),
            ("LeftUpLeg", "LeftLeg", ThighRadius), ("LeftLeg", "LeftFoot", ShinRadius),
        };
        if (_sleeves.Count > 0) obstacles.Add(("Hips", "Neck", TorsoRadius));
        foreach (var (from, to, radius) in obstacles)
        {
            int a = Bone(from), b = Bone(to);
            var rest = Skeleton.GetBoneGlobalRest(a);
            var line = rest.Basis.Inverse() * (Skeleton.GetBoneGlobalRest(b).Origin - rest.Origin);
            springs.AddChild(new SpringBoneCollisionCapsule3D
            {
                Name = $"{from}Capsule",
                Bone = a,
                PositionOffset = line / 2,
                RotationOffset = new Quaternion(Vector3.Up, line.Normalized()),
                Radius = radius,
                Height = line.Length() + 2 * radius,
            });
        }
        Skeleton.AddChild(springs);
        Springs = springs;
    }

    /// <summary>Works out every hand form's finger turns for both hands, from the rest skeleton.</summary>
    private bool ShapeHands(HandSheet hands, out string problem)
    {
        problem = "";
        _fingerSlot = new int[Skeleton.GetBoneCount()];
        System.Array.Fill(_fingerSlot, -1);
        for (int side = 0; side < 2; side++)
        {
            var s = side == 0 ? "Right" : "Left";
            var bones = new int[FingerBones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = Bone($"{s}Hand{FingerBones[i]}");
                if (bones[i] < 0)
                {
                    problem = $"no {s}Hand{FingerBones[i]} bone (hand forms need Mixamo's finger bones)";
                    return false;
                }
                _fingerSlot[bones[i]] = side * FingerBones.Length + i;
            }
            _fingerBones[side] = bones;
            _handBone[side] = Bone($"{s}Hand");
            foreach (var form in hands.Forms)
                _forms[side][form.Name] = ShapeOf(form, _handBone[side], bones);
        }
        _handR = Bone("RightHand");
        _handL = Bone("LeftHand");
        _foreArmR = Bone("RightForeArm");
        _foreArmL = Bone("LeftForeArm");
        return true;
    }

    /// <summary>
    /// One form's turn of each finger bone on its parent: the rest hand (skeleton space) is shaped in the hand's frame, the
    /// thumb bones aimed (nearest the wrist first), each finger lined up at its spread, then curled from the tip.
    /// </summary>
    private Quaternion[] ShapeOf(HandForm form, int hand, int[] bones)
    {
        // The hand and everything below it, at rest.
        var at = new Dictionary<int, Transform3D>();
        void Gather(int b)
        {
            at[b] = Skeleton.GetBoneGlobalRest(b);
            foreach (int c in Skeleton.GetBoneChildren(b)) Gather(c);
        }
        Gather(hand);
        Vector3 O(int b) => at[b].Origin;
        int Child(int b) => Skeleton.GetBoneChildren(b)[0];

        // The hand's frame: along (wrist to middle knuckle), across (index knuckle to little knuckle), palm (out of the palm,
        // which faces down in the T-pose).
        int index1 = bones[3], middle1 = bones[6], pinky1 = bones[12];
        var along = (O(middle1) - O(hand)).Normalized();
        var across = O(pinky1) - O(index1);
        across = (across - along * across.Dot(along)).Normalized();
        var palm = along.Cross(across);
        if (palm.Y > 0) palm = -palm;
        var flexAxis = along.Cross(palm);
        var spreadAxis = along.Cross(across);

        // Turns bone b and everything below it about b's joint.
        void Turn(int b, Vector3 axis, float degrees)
        {
            if (Mathf.Abs(degrees) < 1e-4f || axis.LengthSquared() < 1e-12f) return;
            var r = new Basis(axis.Normalized(), Mathf.DegToRad(degrees));
            var pivot = O(b);
            void Each(int d)
            {
                var t = at[d];
                at[d] = new Transform3D(r * t.Basis, pivot + r * (t.Origin - pivot));
                foreach (int c in Skeleton.GetBoneChildren(d)) Each(c);
            }
            Each(b);
        }

        for (int j = 0; j < 3; j++)
        {
            var aim = form.Aim(Finger.Thumb1 + j);
            if (aim == null) continue;
            var target = (along * aim.Value.Along + palm * aim.Value.Palm + across * aim.Value.Across).Normalized();
            int b = bones[j];
            var now = (O(Child(b)) - O(b)).Normalized();
            var q = new Quaternion(now, target);
            if (q.GetAngle() > 1e-4f) Turn(b, q.GetAxis(), Mathf.RadToDeg(q.GetAngle()));
        }
        for (int f = 0; f < Fingers.Length; f++)
        {
            var shape = form.Shape(Fingers[f].finger);
            if (shape == null) continue;
            int first = bones[3 + 3 * f];
            var d = O(Child(first)) - O(first);
            float rest = Mathf.RadToDeg(Mathf.Atan2(d.Dot(across), d.Dot(along)));
            Turn(first, spreadAxis, shape.Value.Spread - rest);
            Turn(bones[5 + 3 * f], flexAxis, shape.Value.Curl3);
            Turn(bones[4 + 3 * f], flexAxis, shape.Value.Curl2);
            Turn(first, flexAxis, shape.Value.Curl1);
        }

        var turns = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            int b = bones[i];
            var parent = at[Skeleton.GetBoneParent(b)].Basis;
            turns[i] = (parent.Inverse() * at[b].Basis).Orthonormalized().GetRotationQuaternion();
        }
        return turns;
    }

    /// <summary>Adds a hand form, or changes one, for both hands (the hand studio's live edits). Needs the model loaded with hand forms.</summary>
    public void SetForm(HandForm form)
    {
        for (int side = 0; side < 2; side++)
            if (_fingerBones[side] != null)
                _forms[side][form.Name] = ShapeOf(form, _handBone[side], _fingerBones[side]);
    }

    /// <summary>The hips bone's place in the world, as posed now.</summary>
    public Vector3 HipsPosition() => Skeleton.GlobalTransform * Skeleton.GetBoneGlobalPose(_hips).Origin;

    /// <summary>The middle of a hand (0 right, 1 left) in the world, as posed now: halfway from the wrist to the middle knuckle.</summary>
    public Vector3 HandCentre(int side)
    {
        if (_fingerBones[side] == null) return GlobalPosition + Vector3.Up;
        var wrist = Skeleton.GlobalTransform * Skeleton.GetBoneGlobalPose(_handBone[side]).Origin;
        var knuckle = Skeleton.GlobalTransform * Skeleton.GetBoneGlobalPose(_fingerBones[side][6]).Origin;
        return (wrist + knuckle) / 2;
    }

    /// <summary>The middle of a foot (0 right, 1 left) in the world, as posed now: halfway from the ankle to the toes' root.</summary>
    public Vector3 FootCentre(int side)
    {
        if (_foot[side] < 0) return GlobalPosition + Vector3.Up * 0.1f;
        var ankle = Skeleton.GlobalTransform * Skeleton.GetBoneGlobalPose(_foot[side]).Origin;
        int toe = Bone(side == 0 ? "RightToeBase" : "LeftToeBase");
        if (toe < 0) return ankle;
        return (ankle + Skeleton.GlobalTransform * Skeleton.GetBoneGlobalPose(toe).Origin) / 2;
    }

    /// <summary>A hand's finger turns for a mix of forms: each form's turn weighted by its share (null: no hand forms loaded).</summary>
    private Quaternion[]? Shaped(int side, HandMix mix)
    {
        var forms = _forms[side];
        if (forms.Count == 0) return null;
        bool any = false;
        var shaped = _shaped[side];
        for (int i = 0; i < shaped.Length; i++) shaped[i] = new Quaternion(0, 0, 0, 0);
        foreach (var share in mix.Shares)
        {
            if (!forms.TryGetValue(share.Form, out var turns) && !forms.TryGetValue(HandMix.RelaxedForm, out turns)) continue;
            float w = share.Permille / 1000f;
            for (int i = 0; i < shaped.Length; i++)
            {
                var q = turns[i];
                // Add each turn on the same side of the sphere as the sum so far, so they don't cancel.
                if (any && shaped[i].Dot(q) < 0) q = -q;
                shaped[i] += q * w;
            }
            any = true;
        }
        if (!any) return null;
        for (int i = 0; i < shaped.Length; i++) shaped[i] = shaped[i].Normalized();
        return shaped;
    }

    /// <summary>
    /// The wrist's turn in the mannequin's frame for a hanging arm (palm facing in, thumb forward): bend toward the palm
    /// (pitch), tip toward the little finger (roll), then turn about the forearm (yaw: plus turns the palm toward the back,
    /// so palm down with the arm forward). <paramref name="side"/> is +1 right, -1 left.
    /// </summary>
    private static Basis Wrist(int side, int pitch, int yaw, int roll) =>
        Twist(side, yaw) * new Basis(Vector3.Back, Mathf.DegToRad(-side * pitch)) * new Basis(Vector3.Right, Mathf.DegToRad(-roll));

    /// <summary>A turn about the hanging forearm (plus turns the palm toward the back).</summary>
    private static Basis Twist(int side, float yaw) => new(Vector3.Up, Mathf.DegToRad(side * yaw));

    private static Basis Share(Basis turn, float share) =>
        new(Quaternion.Identity.Slerp(turn.GetRotationQuaternion(), share));

    /// <summary>
    /// Poses the skeleton as the mannequin stands now, in pose <paramref name="pose"/> (it calls this after every pose).
    /// <paramref name="restOnFloor"/>: turned over, the mannequin rests its lowest part on the floor (a roll, lying, a fall),
    /// and so does the model, its own lowest part.
    /// </summary>
    public void Follow(Mannequin m, Pose pose, bool planted = true, bool restOnFloor = false)
    {
        var waist = m.Orientation(Mannequin.Segment.Waist);
        var chest = m.Orientation(Mannequin.Segment.Chest);
        _joint[(int)Source.Hips] = m.Orientation(Mannequin.Segment.Hips);
        _joint[(int)Source.Spine] = waist * Share(m.LocalOrientation(Mannequin.Segment.Chest), SpineShare);
        _joint[(int)Source.Spine1] = waist * Share(m.LocalOrientation(Mannequin.Segment.Chest), Spine1Share);
        _joint[(int)Source.Spine2] = chest;
        _joint[(int)Source.Neck] = chest * Share(m.LocalOrientation(Mannequin.Segment.Head), NeckShare);
        _joint[(int)Source.Head] = m.Orientation(Mannequin.Segment.Head);
        _joint[(int)Source.ArmR] = m.Orientation(Mannequin.Segment.ArmR);
        _joint[(int)Source.ForeArmR] = m.Orientation(Mannequin.Segment.ElbowR);
        _joint[(int)Source.ArmL] = m.Orientation(Mannequin.Segment.ArmL);
        _joint[(int)Source.ForeArmL] = m.Orientation(Mannequin.Segment.ElbowL);
        _joint[(int)Source.LegR] = m.Orientation(Mannequin.Segment.LegR);
        _joint[(int)Source.ShinR] = m.Orientation(Mannequin.Segment.KneeR);
        _joint[(int)Source.LegL] = m.Orientation(Mannequin.Segment.LegL);
        _joint[(int)Source.ShinL] = m.Orientation(Mannequin.Segment.KneeL);

        var rightTurns = Shaped(0, pose.Hand(PoseJoint.HandR));
        var leftTurns = Shaped(1, pose.Hand(PoseJoint.HandL));
        // The world's down in the skeleton's space, for the sleeves and the robe to hang toward.
        var down = _sleeves.Count > 0 || _robe.Count > 0
            ? (Skeleton.GlobalBasis.Orthonormalized().Inverse() * Vector3.Down).Normalized() : Vector3.Down;
        foreach (int b in _order)
        {
            int p = _parent[b];
            int slot = _fingerSlot.Length > 0 ? _fingerSlot[b] : -1;
            var turns = slot < 0 ? null : slot < FingerBones.Length ? rightTurns : leftTurns;
            Basis g;
            if (turns != null)
                g = _global[p] * new Basis(turns[slot % FingerBones.Length]);
            else if (_source[b] == Source.Rest)
            {
                g = p < 0 ? _restLocal[b] : _global[p] * _restLocal[b];
                if (_isSleeveRoot[b]) g = Hang(b, g, p, down);
            }
            else
                g = _toSkeleton * _joint[(int)_source[b]] * WristOf(b, pose) * _rest[b];
            _global[b] = g;
            var local = p < 0 ? g : _global[p].Inverse() * g;
            Skeleton.SetBonePoseRotation(b, local.GetRotationQuaternion());
        }
        Skeleton.SetBonePosePosition(_hips, _hipsRest + _toSkeleton * (m.HipsOffset * _legScale));
        FeetOnFloor(pose, planted, restOnFloor, planted ? m.HopUp : 0);
        HangRobe(down);
    }

    /// <summary>
    /// Shapes the head by the face controls at their values now (from the model as made each time, so it can be called again
    /// and again, as the face studio does). Only the head piece moves; its lowest ring, where it meets the body's neck, stays
    /// put. False (with the reason) if the model has no head piece to shape.
    /// </summary>
    public bool ShapeFace(FaceShape shape, out string problem)
    {
        problem = "";
        if (_faceMesh == null && !FindHead(out problem)) return false;
        var mesh = (ArrayMesh)_faceMesh!.Mesh;
        var positions = new System.Numerics.Vector3[_facePositions.Length];
        var normals = new System.Numerics.Vector3[_faceNormals.Length];
        shape.Apply(_facePositions, _faceNormals, _faceHead, _faceSeam, positions, normals);
        var overrides = new Material?[mesh.GetSurfaceCount()];
        for (int s = 0; s < overrides.Length; s++) overrides[s] = _faceMesh.GetSurfaceOverrideMaterial(s);
        mesh.ClearSurfaces();
        for (int s = 0; s < _faceArrays.Length; s++)
        {
            var arrays = _faceArrays[s];
            if (s == _faceSurface)
            {
                arrays = arrays.Duplicate();
                arrays[(int)Mesh.ArrayType.Vertex] = ToGodot(positions);
                if (normals.Length > 0) arrays[(int)Mesh.ArrayType.Normal] = ToGodot(normals);
            }
            mesh.AddSurfaceFromArrays(_facePrimitives[s], arrays, null, null, _faceFlags[s]);
            if (_faceMaterials[s] != null) mesh.SurfaceSetMaterial(s, _faceMaterials[s]);
        }
        // The import's shadow mesh is the head as made: shadows use the mesh itself now.
        mesh.ShadowMesh = null;
        for (int s = 0; s < overrides.Length; s++) _faceMesh.SetSurfaceOverrideMaterial(s, overrides[s]);
        return true;
    }

    /// <summary>
    /// Finds the head piece (the points whose outline width, UV2.x, is between 0 and 1: the art pipeline gives the head a thinner
    /// line; a width under 0 is an outline shell tucked inside the skin, as along the chest scar)
    /// and keeps every surface of its mesh as made. The mesh is copied first, so the shared imported resource stays as it is.
    /// </summary>
    private bool FindHead(out string problem)
    {
        problem = "";
        foreach (var m in Meshes)
        {
            if (m.Mesh is not ArrayMesh source || source.GetBlendShapeCount() > 0) continue;
            for (int s = 0; s < source.GetSurfaceCount(); s++)
            {
                var arrays = source.SurfaceGetArrays(s);
                if (arrays[(int)Mesh.ArrayType.TexUV2].Obj is not Vector2[] uv2 || uv2.Length == 0) continue;
                var head = new bool[uv2.Length];
                int count = 0;
                for (int i = 0; i < uv2.Length; i++)
                    if (uv2[i].X < 0.99f && uv2[i].X > 0) { head[i] = true; count++; }
                if (count == 0) continue;
                var copy = (ArrayMesh)source.Duplicate();
                m.Mesh = copy;
                _faceMesh = m;
                _faceSurface = s;
                int n = copy.GetSurfaceCount();
                _faceArrays = new Godot.Collections.Array[n];
                _faceMaterials = new Material?[n];
                _facePrimitives = new Mesh.PrimitiveType[n];
                _faceFlags = new Mesh.ArrayFormat[n];
                for (int k = 0; k < n; k++)
                {
                    _faceArrays[k] = copy.SurfaceGetArrays(k);
                    _faceMaterials[k] = copy.SurfaceGetMaterial(k);
                    _facePrimitives[k] = copy.SurfaceGetPrimitiveType(k);
                    _faceFlags[k] = copy.SurfaceGetFormat(k) & (Mesh.ArrayFormat.FlagUse8BoneWeights | CustomFormats);
                }
                var vertices = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
                _facePositions = FromGodot(vertices);
                _faceNormals = arrays[(int)Mesh.ArrayType.Normal].Obj is Vector3[] normals ? FromGodot(normals) : System.Array.Empty<System.Numerics.Vector3>();
                _faceHead = head;
                _faceSeam = float.MaxValue;
                for (int i = 0; i < vertices.Length; i++)
                    if (head[i]) _faceSeam = Mathf.Min(_faceSeam, vertices[i].Y);
                return true;
            }
        }
        problem = "no head piece to shape (no mesh with outline widths under 1 in UV2)";
        return false;
    }

    /// <summary>The head piece's points as the model was made (model space; for checks).</summary>
    public int HeadPoints => System.Array.FindAll(_faceHead, h => h).Length;

    private static System.Numerics.Vector3[] FromGodot(Vector3[] v)
    {
        var o = new System.Numerics.Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) o[i] = new System.Numerics.Vector3(v[i].X, v[i].Y, v[i].Z);
        return o;
    }

    private static Vector3[] ToGodot(System.Numerics.Vector3[] v)
    {
        var o = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) o[i] = new Vector3(v[i].X, v[i].Y, v[i].Z);
        return o;
    }

    /// <summary>
    /// Starts the cloth's swing afresh from the pose now: after the figure jumps somewhere (a new fight, a replay looping or
    /// scrubbed), so the springs don't whip across the jump.
    /// </summary>
    public void ResetSprings() => Springs?.Reset();

    /// <summary>A line about the model for the boot check.</summary>
    public string Describe()
    {
        int triangles = 0;
        foreach (var m in Meshes)
            if (m.Mesh is ArrayMesh a)
                for (int s = 0; s < a.GetSurfaceCount(); s++)
                    triangles += a.SurfaceGetArrayIndexLen(s) / 3;
        return $"{Skeleton.GetBoneCount()} bones, {Meshes.Count} meshes, {triangles} triangles, {_sole.Length} sole points"
            + (_sleeves.Count > 0 ? $", {_sleeves.Count} sleeve chains" : "")
            + (_robe.Count > 0 ? $", {_robe.Count} robe chains" : "");
    }

    /// <summary>
    /// Gives every surface the ink shader (keeping its painting), made flat as <paramref name="look"/> says. A model with cloth hanging on chains (a long robe, wide sleeves) gets the two-sided ink, so
    /// where its cloth lifts or folds the inside is drawn as cloth rather than the outline's black shell.
    /// </summary>
    private void Ink(Brand.FigureInk look)
    {
        bool cloth = Skeleton.FindBone("Robe0_1") >= 0 || Skeleton.FindBone("SleeveL0_1") >= 0 || Skeleton.FindBone("SleeveR0_1") >= 0;
        var ink = GD.Load<Shader>(cloth ? InkClothShaderPath : InkShaderPath);
        var outline = _outline = new ShaderMaterial { Shader = GD.Load<Shader>(OutlineShaderPath) };
        outline.SetShaderParameter("ink", Brand.Ink.Paper);
        if (cloth) outline.SetShaderParameter("sink_m", ClothSink);
        var made = new Dictionary<(Texture2D, RobePart), ShaderMaterial>();
        foreach (var m in Meshes)
        {
            // The robe is the hero's torn skirt and sash tails (their own meshes), and the trousers on his body.
            var part = look.Robe == null ? RobePart.None : IsMainMesh(m) ? RobePart.Trousers
                : look.InkSash && m.Name.ToString().Contains("strips") ? RobePart.SashTails : RobePart.All;
            if (part == RobePart.Trousers && !StudioLook && m.Mesh is ArrayMesh body) m.Mesh = MarkTrousers(body);
            if (part != RobePart.None && !StudioLook) MarkRest(m);
            for (int s = 0; s < m.Mesh.GetSurfaceCount(); s++)
            {
                var painted = m.GetActiveMaterial(s) as BaseMaterial3D;
                var texture = painted?.AlbedoTexture;
                if (texture == null) continue;
                if (!made.TryGetValue((texture, part), out var mat))
                {
                    mat = new ShaderMaterial { Shader = ink };
                    mat.SetShaderParameter("figure", _figure);
                    mat.SetShaderParameter("tone", texture);
                    mat.SetShaderParameter("paper", Brand.Paper.Paper);
                    mat.SetShaderParameter("ink", Brand.Ink.Paper);
                    mat.SetShaderParameter("ink_below", look.InkBelow);
                    if (look.Robe is { } robe)
                    {
                        mat.SetShaderParameter("robe_part", (int)part);
                        mat.SetShaderParameter("robe", robe);
                        mat.SetShaderParameter("robe_ink_below", look.RobeInkBelow);
                        mat.SetShaderParameter("robe_paper_from", look.RobePaperFrom);
                        mat.SetShaderParameter("ink_sash", look.InkSash);
                    }
                    if (look.Emblem is { } emblem && look.EmblemMask != null)
                    {
                        mat.SetShaderParameter("emblem", GD.Load<Texture2D>(look.EmblemMask));
                        mat.SetShaderParameter("emblem_colour", emblem.Paper);
                    }
                    // an emission texture marks what the studio look's light step leaves alone (the eyes)
                    if (painted!.EmissionEnabled && painted.EmissionTexture != null)
                        mat.SetShaderParameter("unlit", painted.EmissionTexture);
                    made[(texture, part)] = mat;
                    _inks.Add(mat);
                }
                m.SetSurfaceOverrideMaterial(s, mat);
                _dress.Add((m, s, mat, null));
            }
        }
        if (look.Robe != null && !StudioLook) DrawFromSheets(look);
        Shaded = _shaded;
    }

    /// <summary>The numbers the fighters' pixels carry for <see cref="FigureLines"/>, over the room's parts (1 to 100).</summary>
    public const int HeroFigure = 110, OpponentFigure = 111;

    private int _figure = HeroFigure;

    /// <summary>Which fighter this model is on screen (<see cref="HeroFigure"/> or <see cref="OpponentFigure"/>).</summary>
    public int Figure
    {
        get => _figure;
        set
        {
            _figure = value;
            foreach (var mat in _inks) mat.SetShaderParameter("figure", value);
            foreach (var (_, _, _, drawn) in _dress) drawn?.SetShaderParameter("figure", value);
        }
    }

    /// <summary>What of a surface is the hero's robe (ink.gdshaderinc's robe_part).</summary>
    private enum RobePart { None = 0, Trousers = 1, All = 2, SashTails = 3 }

    /// <summary>
    /// A copy of the hero's body marked in its vertex colours for the ink shader: red his trousers (the robe grey), green the
    /// sash wound round his waist, blue the height its knot hangs to.
    /// </summary>
    private static ArrayMesh MarkTrousers(ArrayMesh source)
    {
        if (source.GetBlendShapeCount() > 0) return source;
        var mesh = new ArrayMesh { ResourceName = source.ResourceName };
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            var arrays = source.SurfaceGetArrays(s);
            var at = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
            var marks = new Color[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                marks[i].R = at[i].Y > TrousersFrom && at[i].Y < TrousersTo ? 1 : 0;
                marks[i].G = at[i].Y > SashFrom && at[i].Y < TrousersTo ? 1 : 0;
                marks[i].B = at[i].Y > SashKnotFrom && at[i].Y < TrousersTo ? 1 : 0;
            }
            arrays[(int)Mesh.ArrayType.Color] = marks;
            mesh.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s), arrays, null, null, source.SurfaceGetFormat(s) & Mesh.ArrayFormat.FlagUse8BoneWeights);
            mesh.SurfaceSetMaterial(s, source.SurfaceGetMaterial(s));
        }
        return mesh;
    }

    /// <summary>
    /// Shows a wind-up tell (brief F; Arena.ModelTell picks it): <paramref name="amount"/> (0 to 1) of <paramref name="color"/>
    /// as a glow in from the rim, a tint over the paper and grey tones and a coloured, thicker outline. 0 = the plain ink. Only
    /// pose-shots' "tells" films it: in the game no fighter's body is ever tinted (03-combat-ink.md).
    /// </summary>
    public void Tell(Color color, float amount)
    {
        amount = Mathf.Clamp(amount, 0f, 1f);
        if (color.IsEqualApprox(_tellColor) && Mathf.IsEqualApprox(amount, _tellAmount)) return;
        _tellColor = color;
        _tellAmount = amount;
        foreach (var mat in _inks)
        {
            mat.SetShaderParameter("tell_color", color);
            mat.SetShaderParameter("tell_amount", amount);
        }
        _outline?.SetShaderParameter("tell_color", color);
        _outline?.SetShaderParameter("tell_amount", amount);
    }

    public override void _Ready()
    {
        if (_shaded) FollowSun();
    }

    /// <summary>The shaded look's light step follows the scene's sun, if it has one on. The game's own look takes no light.</summary>
    private void FollowSun()
    {
        foreach (var n in GetTree().Root.FindChildren("*", nameof(DirectionalLight3D), true, false))
        {
            if (n is not DirectionalLight3D sun || !sun.IsVisibleInTree()) continue;
            var direction = -sun.GlobalBasis.Z;
            foreach (var mat in _inks) mat.SetShaderParameter("light_direction", direction);
            break;
        }
    }
}
