using Godot;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using PoseJoint = Shaolin36.Core.Poses.Joint;

namespace Shaolin36.Game;

/// <summary>
/// The stick-figure fighter: a jointed mannequin built from capsules, posed every tick from the pose sheet
/// (game/data/poses.csv) through <see cref="PoseSheet.PoseAt"/>. Its origin is between the feet and it faces -Z.
/// Look only: the hitboxes are the core's and don't move with the arms. The joints are named like a humanoid rig's
/// bones, so a rigged 3D model can later take the same poses.
/// </summary>
public partial class Mannequin : Node3D
{
    // Body sizes in metres (about 1.78 m tall).
    private const float HipHeight = 0.96f;
    public const float ThighLength = 0.44f, ShinLength = 0.44f, FootDrop = 0.05f;
    public const float UpperArmLength = 0.29f, ForearmLength = 0.27f;
    private const float ShoulderWidth = 0.20f, ShoulderHeight = 0.44f, HipWidth = 0.10f;

    private readonly Node3D _hips = NewJoint("hips"), _waist = NewJoint("waist"), _chest = NewJoint("chest"), _head = NewJoint("head");
    private readonly Node3D _armR = NewJoint("arm_r"), _elbowR = NewJoint("elbow_r"), _armL = NewJoint("arm_l"), _elbowL = NewJoint("elbow_l");
    private readonly Node3D _legR = NewJoint("leg_r"), _kneeR = NewJoint("knee_r"), _legL = NewJoint("leg_l"), _kneeL = NewJoint("knee_l");
    private readonly StandardMaterial3D _skin = new() { Roughness = 0.7f };
    private readonly StandardMaterial3D _dark = new() { AlbedoColor = new Color(0.12f, 0.12f, 0.14f) };

    private readonly PoseTracker _tracker = new();

    public Mannequin()
    {
        AddChild(_hips);
        _hips.Position = new Vector3(0, HipHeight, 0);
        // The hips' lean and tilt bend the body at the waist; the legs only turn with the hips, so leg angles are from straight down.
        _hips.AddChild(_waist);
        Part(_waist, new Vector3(0, 0, 0), 0.13f, 0.30f, horizontal: true);

        _waist.AddChild(_chest);
        _chest.Position = new Vector3(0, 0.08f, 0);
        Part(_chest, new Vector3(0, 0.24f, 0), 0.15f, 0.50f);
        // A dark sash across the belly, so the turn of the upper body shows.
        _chest.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.31f, 0.06f, 0.31f) },
            Position = new Vector3(0, 0.07f, 0),
            MaterialOverride = _dark,
        });

        _chest.AddChild(_head);
        _head.Position = new Vector3(0, 0.50f, 0);
        _head.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.11f, Height = 0.24f }, Position = new Vector3(0, 0.13f, 0), MaterialOverride = _skin });
        // A "nose" on the front of the face, so you can see which way each fighter looks.
        _head.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.05f, 0.08f) },
            Position = new Vector3(0, 0.12f, -0.11f),
            MaterialOverride = _dark,
        });

        Arm(_armR, _elbowR, +1);
        Arm(_armL, _elbowL, -1);
        Leg(_legR, _kneeR, +1);
        Leg(_legL, _kneeL, -1);
    }

    private static Node3D NewJoint(string name) => new() { Name = name };

    private void Arm(Node3D shoulder, Node3D elbow, int side)
    {
        _chest.AddChild(shoulder);
        shoulder.Position = new Vector3(side * ShoulderWidth, ShoulderHeight, 0);
        Part(shoulder, new Vector3(0, -UpperArmLength / 2, 0), 0.055f, UpperArmLength + 0.08f);
        shoulder.AddChild(elbow);
        elbow.Position = new Vector3(0, -UpperArmLength, 0);
        Part(elbow, new Vector3(0, -ForearmLength / 2, 0), 0.045f, ForearmLength + 0.06f);
        elbow.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.06f, Height = 0.12f }, Position = new Vector3(0, -ForearmLength - 0.02f, 0), MaterialOverride = _skin });
    }

    private void Leg(Node3D hip, Node3D knee, int side)
    {
        _hips.AddChild(hip);
        hip.Position = new Vector3(side * HipWidth, -HipJointDrop, 0);
        Part(hip, new Vector3(0, -ThighLength / 2, 0), 0.075f, ThighLength + 0.1f);
        hip.AddChild(knee);
        knee.Position = new Vector3(0, -ThighLength, 0);
        Part(knee, new Vector3(0, -ShinLength / 2, 0), 0.06f, ShinLength + 0.06f);
        knee.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.10f, 0.06f, 0.24f) },
            Position = new Vector3(0, -ShinLength - FootDrop + 0.03f, -0.06f),
            MaterialOverride = _dark,
        });
    }

    private void Part(Node3D parent, Vector3 at, float radius, float length, bool horizontal = false)
    {
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = radius, Height = Mathf.Max(length, radius * 2) },
            Position = at,
            RotationDegrees = horizontal ? new Vector3(0, 0, 90) : Vector3.Zero,
            MaterialOverride = _skin,
        });
    }

    /// <summary>The body's colour, and a glow on top of it (0 = none) for the wind-up cue.</summary>
    public void Paint(Color albedo, Color glow, float glowEnergy)
    {
        _skin.ShadingMode = _dark.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel;
        _skin.AlbedoColor = albedo;
        _skin.EmissionEnabled = glowEnergy > 0;
        _skin.Emission = glow;
        _skin.EmissionEnergyMultiplier = glowEnergy;
    }

    /// <summary>
    /// Plain paper with ink trim, flat and unlit: no body is ever tinted (03-combat-ink.md). The arena's figures, unless the
    /// debug state colours are on (F10).
    /// </summary>
    public void PaintPlain()
    {
        Paint(Brand.Paper.Paper, Brand.Paper.Paper, 0);
        _dark.AlbedoColor = Brand.Ink.Paper;
        _skin.ShadingMode = _dark.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
    }

    /// <summary>The number the stick figure's pixels carry, so <see cref="FigureLines"/> draws its lines like a model's.</summary>
    public int Figure
    {
        set => _skin.Roughness = _dark.Roughness = value / FigureLines.Numbers;
    }

    /// <summary>The mannequin's joints, for a <see cref="FighterModel"/> to copy.</summary>
    public enum Segment { Hips, Waist, Chest, Head, ArmR, ElbowR, ArmL, ElbowL, LegR, KneeR, LegL, KneeL }

    /// <summary>How high the legs' joints stand at rest (the hips' height less the drop to the hip joints).</summary>
    public const float LegRootHeight = HipHeight - HipJointDrop;

    private const float HipJointDrop = 0.03f;

    /// <summary>A 3D model that copies every pose this mannequin takes (add it as the mannequin's child).</summary>
    public FighterModel? Model { get; set; }

    /// <summary>The chest's turn in the world, as posed now (the frame the arms' angles turn in).</summary>
    public Basis ChestBasis => _chest.GlobalBasis;

    /// <summary>The hips' turn in the world (the frame the legs hang in: the hips' yaw, not their bend or tilt).</summary>
    public Basis HipsBasis => _hips.GlobalBasis;

    private Node3D NodeOf(Segment p) => p switch
    {
        Segment.Hips => _hips, Segment.Waist => _waist, Segment.Chest => _chest, Segment.Head => _head,
        Segment.ArmR => _armR, Segment.ElbowR => _elbowR, Segment.ArmL => _armL, Segment.ElbowL => _elbowL,
        Segment.LegR => _legR, Segment.KneeR => _kneeR, Segment.LegL => _legL, _ => _kneeL,
    };

    /// <summary>A joint's turn relative to the mannequin's origin (all of them are none at rest: arms and legs straight down, facing -Z).</summary>
    public Basis Orientation(Segment p)
    {
        var b = Basis.Identity;
        for (var n = NodeOf(p); n != this && n != null; n = n.GetParent() as Node3D) b = n.Basis * b;
        return b;
    }

    /// <summary>A joint's turn relative to the joint it hangs from.</summary>
    public Basis LocalOrientation(Segment p) => NodeOf(p).Basis;

    /// <summary>How far the hips have moved from their standing place (a crouch lowers them; a roll lifts them).</summary>
    public Vector3 HipsOffset => _hips.Position - new Vector3(0, HipHeight, 0);

    /// <summary>Whether the stick figure itself shows (a <see cref="FighterModel"/> added as a child shows on its own).</summary>
    public bool FigureVisible
    {
        get => _hips.Visible;
        set => _hips.Visible = value;
    }

    /// <summary>The pose <see cref="Show"/> last put the mannequin in.</summary>
    public Pose? LastPose => _tracker.Last;

    /// <summary>Jogging at ease: how far the body goes per jog cycle (rules.csv jog_stride; 0 = no jog).</summary>
    public int JogStrideCm
    {
        get => _tracker.JogStrideCm;
        set => _tracker.JogStrideCm = value;
    }

    /// <summary>Running: cm per run cycle (rules.csv run_stride).</summary>
    public int RunStrideCm
    {
        get => _tracker.RunStrideCm;
        set => _tracker.RunStrideCm = value;
    }

    /// <summary>After a hit: frames the body goes on easing into the stance once free (rules.csv hit_return_frames).</summary>
    public int HitReturnFrames
    {
        get => _tracker.HitReturnFrames;
        set => _tracker.HitReturnFrames = value;
    }

    /// <summary>Braking out of a run: frames the stop keys play over (rules.csv run_stop_frames).</summary>
    public int RunStopFrames
    {
        get => _tracker.RunStopFrames;
        set => _tracker.RunStopFrames = value;
    }

    /// <summary>
    /// The guard hand's lock on the enemy's head (Chan, look only; rules.csv guard_lock_steps): how many walking steps it takes
    /// to lock on fully (0 = off). See <see cref="PoseTracker.GuardLock"/> and <see cref="Show"/>.
    /// </summary>
    public int GuardLockSteps
    {
        get => _tracker.GuardLockSteps;
        set => _tracker.GuardLockSteps = value;
    }

    /// <summary>The guard hand's lock (rules.csv guard_lock_turn): the most it turns the guard arm at the shoulder, in degrees.</summary>
    public int GuardLockTurn { get; set; }

    /// <summary>How far the guard hand has locked on: 0 (the stance's own) to 1000.</summary>
    public int GuardLock => _tracker.GuardLock;

    /// <summary>
    /// The head's lock on the opponent (rules.csv head_lock_turn; techniques.csv head_lock moves): the most the head turns from
    /// the pose's own toward the opponent's head, in degrees. 0 = off.
    /// </summary>
    public int HeadLockTurn { get; set; }

    /// <summary>The head's lock (rules.csv head_lock_behind): past this many degrees round from where the body faces, it doesn't look.</summary>
    public int HeadLockBehind { get; set; } = 150;

    /// <summary>How far the head has locked on to the opponent now: 0 (the pose's own head) to 1000.</summary>
    public int HeadLock => _tracker.HeadLock;

    /// <summary>Footsteps (sounds.csv jog_steps): jogging at ease, the steps jogged in thousandths (a foot lands on each whole one); -1 when not.</summary>
    public long JogSteps => _tracker.JogSteps;

    /// <summary>Footsteps (sounds.csv run_steps): running, the steps run in thousandths; -1 when not (the stop is silent).</summary>
    public long RunSteps => _tracker.RunSteps;

    /// <summary>How far the head is turned from the pose's own now, in degrees (look only).</summary>
    public float HeadTurnDegrees { get; private set; }

    /// <summary>How far the guard arm is turned toward the enemy's head now, in degrees (0: the pose's own arm).</summary>
    public float GuardTurnDegrees => Mathf.RadToDeg(_guardTurn.GetAngle());

    /// <summary>The middle of the head: where the other fighter's guard hand locks on.</summary>
    public Vector3 HeadCentre => _head.GlobalTransform * new Vector3(0, 0.13f, 0);

    /// <summary>How far off <paramref name="head"/> the guard (left) arm points, shoulder to hand, in degrees.</summary>
    public float GuardAimOff(Vector3 head)
    {
        var shoulder = _armL.GlobalPosition;
        return Mathf.RadToDeg((GuardHand - shoulder).AngleTo(head - shoulder));
    }

    /// <summary>How many points <see cref="BodyPoints"/> gives.</summary>
    public const int BodyPointCount = 8;

    /// <summary>Where the body is now, in the world (the soles, knees, hips, hands and head), for its shadow on the floor (<see cref="FootShadow"/>).</summary>
    public void BodyPoints(System.Span<Vector3> at)
    {
        var sole = new Vector3(0, -ShinLength - FootDrop, -0.06f);
        var hand = new Vector3(0, -ForearmLength, 0);
        at[0] = _kneeR.GlobalTransform * sole;
        at[1] = _kneeL.GlobalTransform * sole;
        at[2] = _kneeR.GlobalPosition;
        at[3] = _kneeL.GlobalPosition;
        at[4] = _hips.GlobalPosition;
        at[5] = _elbowR.GlobalTransform * hand;
        at[6] = _elbowL.GlobalTransform * hand;
        at[7] = HeadCentre;
    }

    /// <summary>A new fight: the guard hand starts from the stance's own again.</summary>
    public void NewFight()
    {
        _tracker.NewFight();
        _guardTurn = Quaternion.Identity;
        Model?.ResetSprings();
    }

    /// <summary>
    /// Gliding between ticks (the knockout's slowdown, Chan 2026-12-14; look only): the count of ticks shown so far, set by the
    /// arena each frame, or -1 not gliding. A new count starts a glide from what was showing toward the latest tick.
    /// </summary>
    public int StepStamp { get; set; } = -1;

    /// <summary>How far through the glide this frame is, 0 to 1 (1: the latest tick as it is).</summary>
    public float Tween { get; set; } = 1f;

    private int _poseStamp = -1, _placeStamp = -1;
    private Pose? _glideFrom, _shownPose;
    private Vector3 _placeFrom, _placeShown;

    /// <summary>Where to stand the body this frame: <paramref name="at"/>, or on the glide toward it (<see cref="StepStamp"/>).</summary>
    public Vector3 Glided(Vector3 at)
    {
        if (StepStamp < 0)
        {
            _placeStamp = -1;
            return _placeShown = at;
        }
        if (StepStamp != _placeStamp)
        {
            _placeFrom = _placeShown;
            _placeStamp = StepStamp;
        }
        return _placeShown = Tween >= 1f ? at : _placeFrom.Lerp(at, Tween);
    }

    /// <summary>
    /// Poses the mannequin for this tick: what <paramref name="f"/> is doing, from the pose sheet. Given
    /// <paramref name="lockOn"/>, the enemy's head, the guard (left) arm turns toward it as far as the guard hand has locked on
    /// (<see cref="PoseTracker.GuardLock"/>; look only, the pose itself unchanged).
    /// </summary>
    public void Show(Fighter f, PoseSheet sheet, Vector3? lockOn = null, Vector3? lookAt = null)
    {
        // A new move winds up from whatever was showing when it started (a string's next hit from the last hit); a fighter
        // grabbed, knocked down or stepping back starts from the pose it was in.
        var pose = _tracker.Next(f, sheet);
        // Gliding (the knockout's slowdown): from what was showing toward this tick's pose.
        if (StepStamp >= 0 && _shownPose != null)
        {
            if (StepStamp != _poseStamp)
            {
                _glideFrom = _shownPose;
                _poseStamp = StepStamp;
            }
            if (Tween < 1f && _glideFrom != null) pose = Pose.Blend(_glideFrom, pose, (int)(Tween * 1000));
        }
        else _poseStamp = -1;
        _shownPose = pose;
        // 瞬身术 flies, and 纵云梯's double jump rolls in the air: it turns over around its hips instead of resting on the floor.
        bool flying = f.IsInDashFlight;
        LastFooting = (!f.IsAirborne && !flying && !f.IsDown && !f.State.IsGroundState(), !flying && !f.IsAirborne);
        HopUp = f.HopLiftCm / 100f;
        ApplyFigure(pose, LastFooting.plantFeet, LastFooting.restOnFloor);
        AimGuard(lockOn);
        AimHead(lookAt, _tracker.HeadLock);
        ApplyGrip(pose);
        if (Model != null) Model.MatchHero = f.State.IsInMove() && !f.IsDown && !f.Technique!.EnemyOnly;
        if (Model != null && Model.Visible) Model.Follow(this, pose, LastFooting.plantFeet, LastFooting.restOnFloor);
    }

    // ---------------------------------------------------------------- held by the forearm (techniques.csv grip)

    /// <summary>
    /// Held by a grab with a grip (Chan, 2026-12-10, 小擒拿手): the place of the grabber's holding hand, the arm of this
    /// fighter it holds (+1 right, -1 left) and how far the grip has taken hold (0-1, eased in at the catch). Set by the arena
    /// (and the studios) before each <see cref="Show"/> or <see cref="Apply"/>; null = not held by the forearm. Look only.
    /// </summary>
    public (Vector3 at, int arm, float share)? Grip { get; set; }

    /// <summary>How far the grip drew this fighter toward the grabber this frame, metres (look only).</summary>
    public Vector3 GripPulled { get; private set; }

    /// <summary>How far the gripped arm's wrist is from where the grip puts it after the reach, metres (0: in the hand).</summary>
    public float GripGap { get; private set; }

    // The most the held fighter is drawn toward the grip when its arm can't reach (along the floor), metres.
    private const float GripPull = 0.30f;

    // The wrist ends this far past the holding hand, so the hand closes on the forearm just behind the wrist.
    private const float GripPast = 0.05f;

    /// <summary>
    /// Where this fighter's grip holds the other's forearm now: in <paramref name="hand"/>, or on its way to
    /// <paramref name="toHand"/> (<paramref name="to"/> 0-1 of the way: 小擒拿手 passes it from the right hand to the left).
    /// </summary>
    public Vector3 GripPoint(int hand, int toHand, float to) =>
        toHand == 0 || to <= 0 ? HandPoint(hand) : to >= 1 ? HandPoint(toHand) : HandPoint(hand).Lerp(HandPoint(toHand), to);

    /// <summary>Where this fighter's <paramref name="side"/> hand (+1 right, -1 left) holds: the 3D model's palm if it shows, else the stick figure's hand.</summary>
    public Vector3 HandPoint(int side)
    {
        if (Model != null && Model.Visible) return Model.HandCentre(side > 0 ? 0 : 1);
        return (side > 0 ? _elbowR : _elbowL).GlobalTransform * new Vector3(0, -ForearmLength, 0);
    }

    /// <summary>
    /// Puts the gripped arm's forearm in the grabber's hand (<see cref="Grip"/>): the arm reaches there (two-bone reach, the
    /// elbow swung as the pose has it), and when it can't, the whole figure is drawn toward the grip along the floor (at most
    /// <see cref="GripPull"/>). Eased by the grip's share. The pose sheet is unchanged.
    /// </summary>
    private void ApplyGrip(Pose pose)
    {
        GripPulled = Vector3.Zero;
        GripGap = 0;
        if (Grip is not (Vector3 at, int arm, float share) || arm == 0 || share <= 0) return;
        share = Mathf.Clamp(share, 0, 1);
        var armNode = arm > 0 ? _armR : _armL;
        var elbowNode = arm > 0 ? _elbowR : _elbowL;
        var shoulder = armNode.GlobalPosition;
        var to = at - shoulder;
        // A bigger body (the Arena draws it scaled, brains.csv size) has a longer arm.
        float size = GlobalBasis.Scale.Y;
        // Out of reach: drawn toward the grabber (Chan: pulled forward and down; the held poses bow and kneel).
        float over = to.Length() + GripPast * size - (UpperArmLength + ForearmLength) * size * 0.98f;
        var flat = new Vector3(to.X, 0, to.Z);
        if (over > 0 && flat.LengthSquared() > 1e-6f)
        {
            GripPulled = flat.Normalized() * Mathf.Min(over, GripPull) * share;
            GlobalPosition += GripPulled;
            shoulder = armNode.GlobalPosition;
            to = at - shoulder;
        }
        if (to.LengthSquared() < 1e-6f) return;
        var wrist = at + to.Normalized() * GripPast * size;
        var local = _chest.GlobalBasis.Orthonormalized().Inverse() * (wrist - shoulder) / size;
        var armJoint = arm > 0 ? PoseJoint.ArmR : PoseJoint.ArmL;
        var now = new[] { pose.Pitch(armJoint), pose.Yaw(armJoint), pose.Roll(armJoint) };
        int elbowNow = pose.Pitch(arm > 0 ? PoseJoint.ElbowR : PoseJoint.ElbowL);
        var (solved, elbow) = ArmReach.Solve(arm, local, ArmReach.Swivel(arm, now, elbowNow), now);
        var armWant = ArmReach.ArmBasis(arm, solved[0], solved[1], solved[2]);
        var elbowWant = new Basis(Vector3.Right, Mathf.DegToRad(elbow));
        armNode.Basis = new Basis(armNode.Basis.GetRotationQuaternion().Slerp(armWant.GetRotationQuaternion(), share));
        elbowNode.Basis = new Basis(elbowNode.Basis.GetRotationQuaternion().Slerp(elbowWant.GetRotationQuaternion(), share));
        GripGap = (elbowNode.GlobalTransform * new Vector3(0, -ForearmLength, 0) - wrist).Length();
    }

    /// <summary>
    /// Turns the head to look <paramref name="target"/>'s way (the opponent's head), <paramref name="share"/>/1000 of the way the
    /// lock allows (Chan, look only; the pose sheet's head unchanged): the shortest turn from where the pose points the face to
    /// level toward the target, at most <see cref="HeadLockTurn"/> degrees. Level (Chan, 2026-12-14): it looks the opponent's
    /// way at its own head height, never up or down at their head (so not down at someone lying on the floor). When the target is round behind the body (more than
    /// <see cref="HeadLockBehind"/> degrees from where the chest faces, seen from above) it doesn't look, easing off over the 30
    /// degrees before, so the head never whips round.
    /// </summary>
    private void AimHead(Vector3? target, int share)
    {
        HeadTurnDegrees = 0;
        if (target is not Vector3 at || share <= 0 || HeadLockTurn <= 0) return;
        var eye = HeadCentre;
        var faces = -_chest.GlobalBasis.Z;
        var to = at - eye;
        var flatFaces = new Vector3(faces.X, 0, faces.Z);
        var flatTo = new Vector3(to.X, 0, to.Z);
        if (flatFaces.LengthSquared() < 1e-6f || flatTo.LengthSquared() < 1e-6f || to.LengthSquared() < 1e-6f) return;
        float round = Mathf.RadToDeg(flatFaces.AngleTo(flatTo));
        float behind = Mathf.Clamp((HeadLockBehind - round) / 30f, 0, 1);
        float s = share / 1000f;
        s = s * s * (3 - 2 * s) * behind * behind * (3 - 2 * behind);
        if (s <= 0) return;
        // in the frame the head turns in (the chest's), from the face's way as posed to the target
        var toChest = _chest.GlobalBasis.Orthonormalized().Inverse();
        var from = toChest * -_head.GlobalBasis.Z;
        // Level: the opponent's way across the floor, at the head's own height.
        var want = toChest * flatTo;
        var axis = from.Cross(want);
        if (axis.LengthSquared() < 1e-10f) return;
        float angle = Mathf.Min(from.AngleTo(want), Mathf.DegToRad(HeadLockTurn)) * s;
        _head.Basis = new Basis(axis.Normalized(), angle) * _head.Basis;
        HeadTurnDegrees = Mathf.RadToDeg(angle);
    }

    // The guard arm follows the enemy's head gently: this share of the way each tick while locking on or locked (it moves on
    // with the steps, so this only smooths it and lets a moving head be followed without a jerk)...
    private const float GuardFollowRate = 0.08f;

    // ...and lets go quicker when something drops the lock (a move, a hit), so the move soon plays with its own arm.
    private const float GuardDropRate = 0.3f;

    // The guard arm's turn as shown, about the shoulder in the chest's frame.
    private Quaternion _guardTurn = Quaternion.Identity;

    private Vector3 GuardHand => _elbowL.GlobalTransform * new Vector3(0, -ForearmLength, 0);

    /// <summary>
    /// Turns the guard (left) arm at the shoulder, whole (elbow and wrist as the pose has them), toward
    /// <paramref name="head"/>: the turn from where the pose points it (shoulder to hand) to the head, at most guard_lock_turn,
    /// eased in by how far the guard hand has locked on.
    /// </summary>
    private void AimGuard(Vector3? head)
    {
        int share = _tracker.GuardLock;
        var want = Quaternion.Identity;
        if (head is Vector3 target && share > 0 && GuardLockTurn > 0)
        {
            var toChest = _chest.GlobalBasis.Orthonormalized().Inverse();
            var shoulder = _armL.GlobalPosition;
            var from = toChest * (GuardHand - shoulder);
            var to = toChest * (target - shoulder);
            var axis = from.Cross(to);
            if (from.LengthSquared() > 1e-6f && to.LengthSquared() > 1e-6f && axis.LengthSquared() > 1e-10f)
            {
                float t = share / 1000f;
                float angle = Mathf.Min(from.AngleTo(to), Mathf.DegToRad(GuardLockTurn)) * t * t * (3 - 2 * t);
                want = new Quaternion(axis.Normalized(), angle);
            }
        }
        _guardTurn = _guardTurn.Slerp(want, share > 0 ? GuardFollowRate : GuardDropRate).Normalized();
        if (_guardTurn.GetAngle() < 1e-4f) return;
        _armL.Basis = new Basis(_guardTurn) * _armL.Basis;
    }

    /// <summary>How <see cref="Show"/> last stood the mannequin (the <see cref="Apply"/> flags), to show that pose again.</summary>
    public (bool plantFeet, bool restOnFloor) LastFooting { get; private set; } = (true, true);

    /// <summary>
    /// A jumping strike's hop (techniques.csv hop, 鹤形拳's kick; look only), metres: the planted feet stand that high above the
    /// floor this frame, so the model leaves the floor with the figure (it keeps its lowest sole on the floor otherwise). Set by
    /// <see cref="Show"/> from the fighter, or by <see cref="Apply"/>'s hopUp. The caller lifts the figure itself by as much.
    /// </summary>
    public float HopUp { get; private set; }

    /// <summary>
    /// In a hop, how far the lower foot itself is held above the hop's height (its knee's roll), metres: tucking the standing leg
    /// in the air lifts its foot instead of sinking the body (Chan, 2026-12-24, 扫堂腿 4a). 0 on the floor.
    /// </summary>
    public float TuckUp { get; private set; }

    /// <summary>
    /// Sets every joint to <paramref name="p"/> (a pose gallery or tool can call this directly). With
    /// <paramref name="plantFeet"/>, the lower foot rests on the floor and the other knee straightens until that foot
    /// reaches it too, so stances stand on both feet (a knee's roll keeps its foot that many cm up instead: a walking step,
    /// <see cref="Pose.StepLift"/>); a leg raised to about hip level (<see cref="FootLift"/>: a kick, a
    /// knee raise) keeps its foot in the air instead. Leave it off in the air or lying down. Turned over (a roll, a flip), the
    /// lowest part of the body rests on the floor; without <paramref name="restOnFloor"/> (瞬身术's flight) it turns over around
    /// its hips at their standing height instead, never dipping below the floor.
    /// </summary>
    public void Apply(Pose p, bool plantFeet = true, bool restOnFloor = true, Vector3? lookAt = null, int lookShare = 0, float hopUp = 0)
    {
        HopUp = hopUp;
        ApplyFigure(p, plantFeet, restOnFloor);
        AimHead(lookAt, lookShare);
        ApplyGrip(p);
        if (Model != null && Model.Visible) Model.Follow(this, p, plantFeet, restOnFloor);
    }

    private void ApplyFigure(Pose p, bool plantFeet, bool restOnFloor)
    {
        TuckUp = 0;
        // The whole figure turns over around the hips (a roll, a flip), then the hips turn it left or right as usual.
        var body = Basis.FromEuler(new Vector3(
            Mathf.DegToRad(-p.Pitch(PoseJoint.Body)), Mathf.DegToRad(p.Yaw(PoseJoint.Body)), Mathf.DegToRad(-p.Roll(PoseJoint.Body))));
        _hips.Basis = body * new Basis(Vector3.Up, Mathf.DegToRad(p.Yaw(PoseJoint.Hips)));
        _waist.Rotation = new Vector3(Mathf.DegToRad(-p.Pitch(PoseJoint.Hips)), 0, Mathf.DegToRad(-p.Roll(PoseJoint.Hips)));
        Upright(_chest, p, PoseJoint.Chest);
        Upright(_head, p, PoseJoint.Head);
        Limb(_armR, p, PoseJoint.ArmR, +1);
        Limb(_armL, p, PoseJoint.ArmL, -1);
        Limb(_legR, p, PoseJoint.LegR, +1);
        Limb(_legL, p, PoseJoint.LegL, -1);
        Bend(_elbowR, p.Pitch(PoseJoint.ElbowR));
        Bend(_elbowL, p.Pitch(PoseJoint.ElbowL));
        int kneeR = p.Pitch(PoseJoint.KneeR), kneeL = p.Pitch(PoseJoint.KneeL);
        Knee(_kneeR, kneeR);
        Knee(_kneeL, kneeL);

        _hips.Position = new Vector3(0, HipHeight, 0);
        if (p.IsTurnedOver)
        {
            // Rolling or flipping: whatever part of the body is lowest (back, shoulders, head, hands) rests on the floor.
            float low = LowestPoint();
            _hips.Position = new Vector3(0, restOnFloor ? HipHeight - low : Mathf.Max(HipHeight, HipHeight - low), 0);
            return;
        }
        // A stepping foot (the knee's roll, in cm) counts as level with the floor that far above it.
        float upR = p.StepLift(PoseJoint.KneeR) / 100f, upL = p.StepLift(PoseJoint.KneeL) / 100f;
        float right = FootY(_legR, _kneeR) - upR, left = FootY(_legL, _kneeL) - upL;
        // A kick or a knee raise keeps its foot up (fully from FootLift.FullDegrees); every other pose stands on both.
        int lift = plantFeet ? FootLift.Of(p, out _) : 1000;
        if (lift < 1000 && Mathf.Abs(right - left) > 0.005f)
        {
            // Both feet on the floor: change the higher leg's knee (as little as it can) until its foot is level with
            // the other; if it can't reach, bend the lower leg's knee to meet it.
            bool rightHigher = right > left;
            var (hiHip, hiKnee, hiBend, hiUp) = rightHigher ? (_legR, _kneeR, kneeR, upR) : (_legL, _kneeL, kneeL, upL);
            var (loHip, loKnee, loBend, loUp) = rightHigher ? (_legL, _kneeL, kneeL, upL) : (_legR, _kneeR, kneeR, upR);
            float high = Fit(hiHip, hiKnee, hiBend, Mathf.Min(right, left) + hiUp, 0, out int hiFit) - hiUp;
            // A raised leg over a standing leg (coming down from a knee raise or a kick, or on its way up into one) whose foot
            // can't reach the floor yet keeps it in the air, instead of the standing leg crouching to meet it (Chan,
            // 2026-12-08: 无相劫指 2's knee raise dropped the whole body for a frame as it came down). Only over a standing
            // leg (near straight down: fully up to 20 degrees, none from 35) with the raised leg up 40-55 degrees or more; a
            // stance with both legs spread (a bow stance, a horse stance) still stands both feet on the floor.
            float floor = Mathf.Min(right, left);
            int hiRaise = FootLift.Raise(p, rightHigher ? PoseJoint.LegR : PoseJoint.LegL), loRaise = FootLift.Raise(p, rightHigher ? PoseJoint.LegL : PoseJoint.LegR);
            float hang = HangRaisedFoot && high - floor > 0.005f
                ? Mathf.Clamp((35 - loRaise) / 15f, 0, 1) * Mathf.Clamp((hiRaise - 40) / 15f, 0, 1) : 0;
            Fit(loHip, loKnee, loBend, Mathf.Lerp(high, floor, hang) + loUp, loBend, out int loFit);
            // A leg on its way up (a blend into a kick) lets its foot leave the floor gradually.
            if (lift > 0)
            {
                Knee(hiKnee, Mathf.Lerp(hiFit, hiBend, lift / 1000f));
                Knee(loKnee, Mathf.Lerp(loFit, loBend, lift / 1000f));
            }
        }
        // The lower foot on the floor: bent knees crouch the body instead of floating the feet.
        float lowest = Mathf.Min(FootY(_legR, _kneeR) - upR, FootY(_legL, _kneeL) - upL);
        if (HopUp > 0) TuckUp = Mathf.Max(0, Mathf.Min(FootY(_legR, _kneeR), FootY(_legL, _kneeL)) - lowest);
        _hips.Position = new Vector3(0, HipHeight - lowest, 0);
    }

    private const int MaxKneeBend = 150;

    /// <summary>A raised leg that can't reach the floor keeps its foot up instead of crouching the standing leg (see ApplyFigure). On by default; off to compare.</summary>
    public static bool HangRaisedFoot { get; set; } = true;

    /// <summary>The hips' height and each sole's height after the last pose, in metres (for checks).</summary>
    public (float hips, float right, float left) Heights => (_hips.Position.Y, FootY(_legR, _kneeR), FootY(_legL, _kneeL));

    /// <summary>
    /// Sets the knee to the bend (from <paramref name="least"/> to <see cref="MaxKneeBend"/> degrees) that brings the foot
    /// closest to height <paramref name="target"/>, the nearest to <paramref name="bend"/> among equally good ones.
    /// Returns the foot's height, and the bend in <paramref name="chosen"/>.
    /// </summary>
    private float Fit(Node3D hip, Node3D knee, int bend, float target, int least, out int chosen)
    {
        int best = bend;
        float bestGap = float.MaxValue;
        for (int k = least; k <= MaxKneeBend; k++)
        {
            Knee(knee, k);
            float gap = Mathf.Abs(FootY(hip, knee) - target);
            // Within half a centimetre counts as level: then the smallest change from the pose wins.
            float score = Mathf.Max(gap, 0.005f);
            if (score < bestGap - 0.0001f || (Mathf.Abs(score - bestGap) <= 0.0001f && System.Math.Abs(k - bend) < System.Math.Abs(best - bend)))
            {
                best = k;
                bestGap = score;
            }
        }
        Knee(knee, best);
        chosen = best;
        return FootY(hip, knee);
    }

    // Knees bend backward: a minus turn about X.
    private static void Knee(Node3D n, float degrees) => n.Rotation = new Vector3(Mathf.DegToRad(-degrees), 0, 0);

    /// <summary>Height of a foot's sole above the mannequin's origin with the hips at their standing height.</summary>
    private float FootY(Node3D hip, Node3D knee)
    {
        var sole = _hips.Transform * hip.Transform * knee.Transform * new Vector3(0, -ShinLength - FootDrop, 0);
        return sole.Y;
    }

    /// <summary>
    /// Height of the lowest point of the whole body above the mannequin's origin (with the hips at their standing height),
    /// counting each part's thickness: the head, chest, waist, shoulders, elbows, hands, hips, knees, heels and toes.
    /// </summary>
    private float LowestPoint()
    {
        var hips = _hips.Transform;
        var waist = hips * _waist.Transform;
        var chest = waist * _chest.Transform;
        float low = float.MaxValue;
        void At(Transform3D t, Vector3 point, float radius) => low = Mathf.Min(low, (t * point).Y - radius);

        At(chest * _head.Transform, new Vector3(0, 0.13f, 0), 0.11f);
        At(chest, new Vector3(0, 0.14f, 0), 0.15f);
        At(chest, new Vector3(0, 0.34f, 0), 0.15f);
        At(waist, Vector3.Zero, 0.13f);
        foreach (var (shoulder, elbow) in new[] { (_armR, _elbowR), (_armL, _elbowL) })
        {
            var s = chest * shoulder.Transform;
            var e = s * elbow.Transform;
            At(s, Vector3.Zero, 0.055f);
            At(e, Vector3.Zero, 0.055f);
            At(e, new Vector3(0, -ForearmLength - 0.02f, 0), 0.06f);
        }
        foreach (var (hip, knee) in new[] { (_legR, _kneeR), (_legL, _kneeL) })
        {
            var h = hips * hip.Transform;
            var k = h * knee.Transform;
            At(h, Vector3.Zero, 0.075f);
            At(k, Vector3.Zero, 0.075f);
            At(k, new Vector3(0, -ShinLength - FootDrop, 0.06f), 0);  // heel
            At(k, new Vector3(0, -ShinLength - FootDrop, -0.18f), 0); // toe
        }
        return low;
    }

    // Hips, chest and head point up: forward bend is a minus turn about X, a right tilt a minus turn about Z.
    private static void Upright(Node3D n, Pose p, PoseJoint j) =>
        n.Rotation = new Vector3(Mathf.DegToRad(-p.Pitch(j)), Mathf.DegToRad(p.Yaw(j)), Mathf.DegToRad(-p.Roll(j)));

    // Arms and legs hang down: forward is a plus turn about X; out to the side is +Z on the right, -Z on the left.
    private static void Limb(Node3D n, Pose p, PoseJoint j, int side) =>
        n.Rotation = new Vector3(Mathf.DegToRad(p.Pitch(j)), Mathf.DegToRad(side * p.Yaw(j)), Mathf.DegToRad(side * p.Roll(j)));

    private static void Bend(Node3D n, int degrees) => n.Rotation = new Vector3(Mathf.DegToRad(degrees), 0, 0);
}
