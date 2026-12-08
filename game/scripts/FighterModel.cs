using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;
using PoseJoint = Shaolin36.Core.Poses.Joint;

namespace Shaolin36.Game;

/// <summary>
/// A rigged 3D fighter in the ink look, standing where its <see cref="Mannequin"/> stands (add it as the mannequin's child:
/// the origin is between the feet and it faces -Z, like the mannequin). It loads a Mixamo-rigged model made by the art
/// pipeline (.claude/skills/shaolin-3d-pipeline), swaps its materials for the ink shader (the texture's three tones, one hard
/// light step, a black outline whose width per vertex is in UV2.x).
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
/// settling after each move; capsules on the thighs and shins keep them out of the legs.
/// </summary>
public partial class FighterModel : Node3D
{
    /// <summary>The hero, 智诛 (art-source/work/20261207_char_zhizhu_10_assembled.glb).</summary>
    public const string HeroPath = "res://art/characters/zhizhu/zhizhu.glb";

    private const string InkShaderPath = "res://art/shaders/ink.gdshader";
    private const string OutlineShaderPath = "res://art/shaders/ink_outline.gdshader";

    /// <summary>The fewest bones a model can have: Mixamo's standard skeleton with fingers has 65.</summary>
    public const int MinBones = 65;

    private readonly List<ShaderMaterial> _inks = new();
    private ShaderMaterial? _outline;
    private Color _tellColor = Colors.White;
    private float _tellAmount;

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

    /// <summary>The springs that swing the strips (null if the model has none).</summary>
    public SpringBoneSimulator3D? Springs { get; private set; }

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

    /// <summary>A foot this close to the floor (its ankle, metres) lies flat; from here up to <see cref="FlatUntil"/> it follows the shin more and more.</summary>
    private const float FlatBelow = 0.16f, FlatUntil = 0.30f;

    /// <summary>Keeps the feet out of the floor (levelled and lifted, see the class notes). On by default; off to compare.</summary>
    public static bool KeepFeetOnFloor { get; set; } = true;

    /// <summary>The lowest sole point below the floor before the last <see cref="Follow"/> put it right, in metres (0: none).</summary>
    public float SankBy { get; private set; }

    /// <summary>The lowest sole point's height after the last <see cref="Follow"/>, in metres (0: on the floor).</summary>
    public float SoleHeight { get; private set; }

    /// <summary>The model's skeleton (bones named as Mixamo names them, "mixamorig_Hips"...).</summary>
    public Skeleton3D Skeleton { get; private set; } = null!;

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
        var model = new FighterModel { Name = "Model" };
        var root = scene.Instantiate<Node3D>();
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
        model.Ink();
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
        if (face != null && face.Edited > 0 && !model.ShapeFace(new FaceShape(face.Controls), out problem))
        {
            problem = $"{path}: {problem}";
            model.Free();
            return null;
        }
        return model;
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
        _hips = Bone("Hips");
        _hipsRest = Skeleton.GetBoneRest(_hips).Origin;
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
        foreach (var m in Meshes)
        {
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
                    if (!name.Contains("Foot") && !name.Contains("Toe")) continue;
                    sole.Add((boneOf[bind], skin.GetBindPose(bind) * verts[i]));
                }
            }
        }
        _sole = sole.ToArray();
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

    /// <summary>
    /// Levels the feet near the floor and keeps the soles out of it (see the class notes). <paramref name="planted"/>: the
    /// mannequin stands on its feet, so the lowest sole goes onto the floor, up or down; else it is only lifted out of it.
    /// </summary>
    private void FeetOnFloor(Pose pose, bool planted)
    {
        Position = Vector3.Zero;
        SankBy = 0;
        SoleHeight = SoleLowest();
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
        float lift = planted ? -low : Mathf.Max(0, -low);
        Position = new Vector3(0, lift, 0);
        SoleHeight = low + lift;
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
            bool skirt = i >= SashChains;
            springs.SetStiffness(i, skirt ? SkirtStiffness : StripStiffness);
            springs.SetDrag(i, skirt ? SkirtDrag : StripDrag);
            springs.SetGravity(i, skirt ? SkirtGravity : StripGravity);
            springs.SetRadius(i, StripRadius);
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
        foreach (var (from, to, radius) in new[]
        {
            ("RightUpLeg", "RightLeg", ThighRadius), ("RightLeg", "RightFoot", ShinRadius),
            ("LeftUpLeg", "LeftLeg", ThighRadius), ("LeftLeg", "LeftFoot", ShinRadius),
        })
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

    /// <summary>Poses the skeleton as the mannequin stands now, in pose <paramref name="pose"/> (it calls this after every pose).</summary>
    public void Follow(Mannequin m, Pose pose, bool planted = true)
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
        foreach (int b in _order)
        {
            int p = _parent[b];
            int slot = _fingerSlot.Length > 0 ? _fingerSlot[b] : -1;
            var turns = slot < 0 ? null : slot < FingerBones.Length ? rightTurns : leftTurns;
            Basis g;
            if (turns != null)
                g = _global[p] * new Basis(turns[slot % FingerBones.Length]);
            else if (_source[b] == Source.Rest)
                g = p < 0 ? _restLocal[b] : _global[p] * _restLocal[b];
            else
                g = _toSkeleton * _joint[(int)_source[b]] * WristOf(b, pose) * _rest[b];
            _global[b] = g;
            var local = p < 0 ? g : _global[p].Inverse() * g;
            Skeleton.SetBonePoseRotation(b, local.GetRotationQuaternion());
        }
        Skeleton.SetBonePosePosition(_hips, _hipsRest + _toSkeleton * (m.HipsOffset * _legScale));
        FeetOnFloor(pose, planted);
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
                    _faceFlags[k] = copy.SurfaceGetFormat(k) & Mesh.ArrayFormat.FlagUse8BoneWeights;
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
        return $"{Skeleton.GetBoneCount()} bones, {Meshes.Count} meshes, {triangles} triangles, {_sole.Length} sole points";
    }

    /// <summary>Gives every surface the ink shader (keeping its texture) with the outline as a second pass.</summary>
    private void Ink()
    {
        var ink = GD.Load<Shader>(InkShaderPath);
        var outline = _outline = new ShaderMaterial { Shader = GD.Load<Shader>(OutlineShaderPath) };
        var byTexture = new Dictionary<Texture2D, ShaderMaterial>();
        foreach (var m in Meshes)
        {
            for (int s = 0; s < m.Mesh.GetSurfaceCount(); s++)
            {
                var texture = (m.GetActiveMaterial(s) as BaseMaterial3D)?.AlbedoTexture;
                if (texture == null) continue;
                if (!byTexture.TryGetValue(texture, out var mat))
                {
                    mat = new ShaderMaterial { Shader = ink, NextPass = outline };
                    mat.SetShaderParameter("tone", texture);
                    byTexture[texture] = mat;
                    _inks.Add(mat);
                }
                m.SetSurfaceOverrideMaterial(s, mat);
            }
        }
    }

    /// <summary>
    /// Shows a wind-up tell (brief F; Arena.ModelTell picks it): <paramref name="amount"/> (0 to 1) of <paramref name="color"/>
    /// as a glow in from the rim, a tint over the paper and grey tones and a coloured, thicker outline. 0 = the plain ink.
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
        // The light step follows the scene's sun, if it has one.
        foreach (var n in GetTree().Root.FindChildren("*", nameof(DirectionalLight3D), true, false))
        {
            if (n is not DirectionalLight3D sun) continue;
            var direction = -sun.GlobalBasis.Z;
            foreach (var mat in _inks) mat.SetShaderParameter("light_direction", direction);
            break;
        }
    }
}
