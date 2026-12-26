using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Poses;
using PoseJoint = Shaolin36.Core.Poses.Joint;

namespace Shaolin36.Game;

/// <summary>
/// Where a model's hands touch something (look only). The poses are angles, made on the hero: an enemy's arms are longer or
/// shorter than his, so in the same pose its hands ended somewhere else, and hands that met on him had a gap on the boss (Chan,
/// 2026-12-26, 佛心法). Two touches are put right here, by a two-bone reach that keeps the elbow on the side the pose has it:
/// <list type="bullet">
/// <item>the two hands near each other in one of the hero's moves: an enemy's go where his would be (<see cref="MatchHero"/>);</item>
/// <item>a hand in the form "brow" (hands.csv): on the model's own forehead, following the head, for the hero too.</item>
/// </list>
/// Everything is worked out turned as the fighter is, measured from the middle of the shoulders.
/// </summary>
public partial class FighterModel
{
    /// <summary>The hand form (hands.csv) that rests on the forehead: the dizzy's.</summary>
    public const string BrowForm = "brow";

    /// <summary>
    /// Playing a move of the hero's (not an enemy's own, posed on its own model): hands that meet on him meet the same on this
    /// model. Eased in and out over <see cref="MatchFrames"/> frames. Nothing on the hero himself.
    /// </summary>
    public bool MatchHero { get; set; }

    // Hands (their middles) within HandsNear of each other on the hero are put just as they are on him; from HandsFar apart the pose's angles are left alone.
    private const float HandsNear = 0.16f, HandsFar = 0.32f;
    private const float MatchFrames = 8;
    // The hand on the forehead: how far its middle is off the skin, and toward its own side from the middle of the brow.
    private const float BrowOff = 0.022f, BrowAside = 0.035f;

    // One model's arms at rest: [0] right, [1] left.
    private sealed class ArmBuild
    {
        public readonly Vector3[] Shoulder = new Vector3[2];   // from the middle of the two
        public readonly float[] Upper = new float[2], Lower = new float[2];
        public readonly Vector3[] Hand = new Vector3[2];       // from the wrist to the hand's middle, the arm hanging straight down
        public readonly Basis[] HandFrame = new Basis[2];      // the hand's along, palm and across, likewise
    }

    private static ArmBuild? _heroArms;
    private ArmBuild? _arms;
    private bool _isHero;
    private float _match;
    private Vector3 _neckAt, _headAt, _brow;   // the neck from the shoulders' middle, the head from the neck, the forehead from the head
    private readonly Basis[] _handTurn = { Basis.Identity, Basis.Identity };

    /// <summary>How far apart the hands' middles are now, metres (for checks).</summary>
    public float HandsApart => HandCentre(0).DistanceTo(HandCentre(1));

    /// <summary>Measures the arms, the neck and the forehead at rest (after the rig, the soles and the hand forms are read).</summary>
    private void MeasureArms(string path)
    {
        _isHero = path == DefaultHeroPath;
        if (_fingerBones[0] == null || _fingerBones[1] == null) return;
        var q = _toSkeleton.Inverse();
        Vector3 At(int b) => q * Skeleton.GetBoneGlobalRest(b).Origin;
        var arms = new ArmBuild();
        Vector3 middle = (At(Bone("RightArm")) + At(Bone("LeftArm"))) / 2;
        for (int side = 0; side < 2; side++)
        {
            var s = side == 0 ? "Right" : "Left";
            Vector3 shoulder = At(Bone($"{s}Arm")), elbow = At(Bone($"{s}ForeArm")), wrist = At(Bone($"{s}Hand"));
            var down = new Basis(new Quaternion((wrist - elbow).Normalized(), Vector3.Down));
            arms.Shoulder[side] = shoulder - middle;
            arms.Upper[side] = shoulder.DistanceTo(elbow);
            arms.Lower[side] = elbow.DistanceTo(wrist);
            var knuckle = At(_fingerBones[side][6]);
            arms.Hand[side] = down * (knuckle - wrist) / 2;
            var along = (knuckle - wrist).Normalized();
            var across = At(_fingerBones[side][12]) - At(_fingerBones[side][3]);
            across = (across - along * across.Dot(along)).Normalized();
            var palm = along.Cross(across);
            if (palm.Y > 0) palm = -palm;   // the palms face the floor in the T-pose
            arms.HandFrame[side] = down * new Basis(along, palm, along.Cross(palm));
        }
        _arms = arms;
        if (_isHero) _heroArms = arms;
        int neck = Bone("Neck"), head = Bone("Head");
        _neckAt = At(neck) - middle;
        _headAt = At(head) - At(neck);
        _brow = Forehead(head, q);
    }

    /// <summary>The front of the head two thirds of the way up it, from the head bone.</summary>
    private Vector3 Forehead(int head, Basis q)
    {
        var points = new List<Vector3>();
        var rest = q * Skeleton.GetBoneGlobalRest(head).Basis;
        foreach (var (bone, local) in _headPoints)
            if (bone == head) points.Add(rest * local);
        if (points.Count == 0) return new Vector3(0, 0.12f, -0.10f);
        float low = float.MaxValue, high = float.MinValue;
        foreach (var p in points)
        {
            low = Mathf.Min(low, p.Y);
            high = Mathf.Max(high, p.Y);
        }
        float at = Mathf.Lerp(low, high, BrowUp), front = 0;
        foreach (var p in points)
            if (Mathf.Abs(p.Y - at) < 0.015f && Mathf.Abs(p.X) < 0.04f) front = Mathf.Min(front, p.Z);
        return new Vector3(0, at, front);
    }

    private const float BrowUp = 0.70f;

    /// <summary>The hero's arms, measured from his model if it isn't loaded yet.</summary>
    private static ArmBuild? HeroArms(HandSheet hands)
    {
        if (_heroArms == null) Load(DefaultHeroPath, hands, out _)?.Free();
        return _heroArms;
    }

    private static float Near(float d) 
    {
        float t = Mathf.Clamp((HandsFar - d) / (HandsFar - HandsNear), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Puts right the hands that touch (see the class notes): the arms' turns in <see cref="_joint"/>, and each hand's own.</summary>
    private void PlaceHands(Pose pose)
    {
        var wrists = (r: Wrist(+1, pose.Pitch(PoseJoint.HandR), pose.Yaw(PoseJoint.HandR), pose.Roll(PoseJoint.HandR)),
            l: Wrist(-1, pose.Pitch(PoseJoint.HandL), pose.Yaw(PoseJoint.HandL), pose.Roll(PoseJoint.HandL)));
        _handTurn[0] = _joint[(int)Source.ForeArmR] * wrists.r;
        _handTurn[1] = _joint[(int)Source.ForeArmL] * wrists.l;
        if (_arms == null) return;
        _match = Mathf.MoveToward(_match, MatchHero ? 1 : 0, 1 / MatchFrames);
        if (!_isHero && _heroArms != null && _match > 0)
        {
            Vector3 right = HandAt(_heroArms, 0), left = HandAt(_heroArms, 1), middle = (right + left) / 2;
            float share = _match * Near(right.DistanceTo(left));
            if (share > 0)
                for (int side = 0; side < 2; side++)
                {
                    float size = _arms.Hand[side].Length() / _heroArms.Hand[side].Length();
                    Reach(side, middle + ((side == 0 ? right : left) - middle) * size, share);
                }
        }
        for (int side = 0; side < 2; side++)
        {
            float share = pose.Hand(side == 0 ? PoseJoint.HandR : PoseJoint.HandL).ShareOf(BrowForm) / 1000f;
            if (share <= 0) continue;
            float s = side == 0 ? 1 : -1;
            var head = _joint[(int)Source.Head];
            // The palm on the brow, the fingers across it and a little up.
            var along = new Vector3(-s * 0.86f, 0.5f, -0.08f).Normalized();
            var palm = new Vector3(0, -0.25f, 1).Normalized();
            palm = (palm - along * palm.Dot(along)).Normalized();
            var want = (head * new Basis(along, palm, along.Cross(palm)) * _arms.HandFrame[side].Inverse()).Orthonormalized();
            _handTurn[side] = new Basis(_handTurn[side].GetRotationQuaternion().Slerp(want.GetRotationQuaternion(), share));
            var brow = _joint[(int)Source.Spine2] * _neckAt + _joint[(int)Source.Neck] * _headAt + head * (_brow + new Vector3(s * BrowAside, 0, -BrowOff));
            Reach(side, brow, share);
        }
    }

    /// <summary>Where the middle of a hand is, with <paramref name="arms"/> turned as the pose has them.</summary>
    private Vector3 HandAt(ArmBuild arms, int side)
    {
        var upper = _joint[(int)(side == 0 ? Source.ArmR : Source.ArmL)];
        var lower = _joint[(int)(side == 0 ? Source.ForeArmR : Source.ForeArmL)];
        return _joint[(int)Source.Spine2] * arms.Shoulder[side] + upper * Vector3.Down * arms.Upper[side] + lower * Vector3.Down * arms.Lower[side]
            + _handTurn[side] * arms.Hand[side];
    }

    /// <summary>Turns the arm so the hand's middle is <paramref name="share"/> of the way to <paramref name="target"/>, the hand's own turn kept.</summary>
    private void Reach(int side, Vector3 target, float share)
    {
        var arms = _arms!;
        int a = (int)(side == 0 ? Source.ArmR : Source.ArmL), f = (int)(side == 0 ? Source.ForeArmR : Source.ForeArmL);
        float upper = arms.Upper[side], lower = arms.Lower[side];
        var shoulder = _joint[(int)Source.Spine2] * arms.Shoulder[side];
        var elbow = shoulder + _joint[a] * Vector3.Down * upper;
        var wrist = HandAt(arms, side).Lerp(target, share) - _handTurn[side] * arms.Hand[side] - shoulder;
        if (wrist.LengthSquared() < 1e-6f) return;
        var axis = wrist.Normalized();
        float reach = Mathf.Clamp(wrist.Length(), Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.002f);
        var pole = elbow - shoulder;
        pole -= axis * pole.Dot(axis);
        if (pole.LengthSquared() < 1e-6f) pole = Vector3.Down - axis * axis.Dot(Vector3.Down);
        if (pole.LengthSquared() < 1e-6f) return;
        float cos = Mathf.Clamp((upper * upper + reach * reach - lower * lower) / (2 * upper * reach), -1, 1);
        var toElbow = axis * cos + pole.Normalized() * Mathf.Sqrt(1 - cos * cos);
        var toWrist = (axis * reach - toElbow * upper).Normalized();
        _joint[a] = new Basis(new Quaternion((_joint[a] * Vector3.Down).Normalized(), toElbow.Normalized())) * _joint[a];
        _joint[f] = new Basis(new Quaternion((_joint[f] * Vector3.Down).Normalized(), toWrist)) * _joint[f];
    }
}
