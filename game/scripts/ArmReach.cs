using Godot;

namespace Shaolin36.Game;

/// <summary>
/// An arm of the mannequin as two bones, in its chest's frame with the shoulder at the origin (the frame poses.csv's arm and
/// elbow angles turn in): where the elbow and hand (the wrist) end up for given angles, and the angles that put the hand at a
/// place with the elbow swung to a given side (two-bone reach). Side +1 is the right arm, -1 the left. The chest's frame:
/// forward is -Z, up +Y, the fighter's right +X.
/// </summary>
public static class ArmReach
{
    private const float Upper = Mannequin.UpperArmLength, Lower = Mannequin.ForearmLength;

    /// <summary>The arm's turn for poses.csv's arm angles (Mannequin.Limb).</summary>
    public static Basis ArmBasis(int side, int pitch, int yaw, int roll) =>
        Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), Mathf.DegToRad(side * yaw), Mathf.DegToRad(side * roll)));

    /// <summary>The elbow's place.</summary>
    public static Vector3 Elbow(int side, int[] arm) => ArmBasis(side, arm[0], arm[1], arm[2]) * new Vector3(0, -Upper, 0);

    /// <summary>The hand's (wrist's) place.</summary>
    public static Vector3 Hand(int side, int[] arm, int elbow)
    {
        var a = ArmBasis(side, arm[0], arm[1], arm[2]);
        return a * new Vector3(0, -Upper, 0) + a * new Basis(Vector3.Right, Mathf.DegToRad(elbow)) * new Vector3(0, -Lower, 0);
    }

    /// <summary>
    /// Where the elbow sits around the shoulder-to-hand line, in degrees: 0 as low as it goes, plus swings it out (away from
    /// the body for an arm reaching forward), 180 on top.
    /// </summary>
    public static int Swivel(int side, int[] arm, int elbow)
    {
        var hand = Hand(side, arm, elbow);
        if (hand.Length() < 1e-4f) return 0;
        var axis = hand.Normalized();
        var e = Elbow(side, arm);
        e -= axis * e.Dot(axis);
        if (e.Length() < 1e-4f) return 0;
        var (down, outward) = Frame(side, axis);
        return Mathf.RoundToInt(Mathf.RadToDeg(Mathf.Atan2(e.Dot(outward), e.Dot(down))));
    }

    private static (Vector3 down, Vector3 outward) Frame(int side, Vector3 axis)
    {
        var down = Vector3.Down - axis * axis.Dot(Vector3.Down);
        if (down.Length() < 0.1f) down = Vector3.Forward - axis * axis.Dot(Vector3.Forward);
        down = down.Normalized();
        return (down, -side * axis.Cross(down));
    }

    /// <summary>
    /// The arm and elbow angles that put the hand at <paramref name="hand"/> (moved within reach if it's too far or too close)
    /// with the elbow at <paramref name="swivel"/> degrees (see <see cref="Swivel"/>). Of the ways to write the same arm turn,
    /// it gives the one nearest <paramref name="nowArm"/>, so the move's in-betweens don't take a long way round.
    /// </summary>
    public static (int[] arm, int elbow) Solve(int side, Vector3 hand, float swivel, int[] nowArm)
    {
        float reach = Mathf.Clamp(hand.Length(), Mathf.Abs(Upper - Lower) + 0.01f, Upper + Lower - 0.002f);
        var axis = hand.Length() < 1e-4f ? Vector3.Down : hand.Normalized();
        hand = axis * reach;
        float cosShoulder = (Upper * Upper + reach * reach - Lower * Lower) / (2 * Upper * reach);
        float shoulder = Mathf.Acos(Mathf.Clamp(cosShoulder, -1, 1));
        var (down, outward) = Frame(side, axis);
        float sw = Mathf.DegToRad(swivel);
        var elbowAt = axis * Upper * Mathf.Cos(shoulder) + (down * Mathf.Cos(sw) + outward * Mathf.Sin(sw)) * Upper * Mathf.Sin(shoulder);
        var u = elbowAt / Upper;
        var f = (hand - elbowAt).Normalized();
        float bend = Mathf.Acos(Mathf.Clamp(u.Dot(f), -1, 1));

        var now = ArmBasis(side, nowArm[0], nowArm[1], nowArm[2]);
        var y = -u;
        Vector3 z;
        if (Mathf.Sin(bend) > 0.02f)
        {
            z = ((Mathf.Cos(bend) * u - f) / Mathf.Sin(bend)).Normalized();
        }
        else
        {
            // A straight arm: keep its twist as it is.
            z = now.Z - y * now.Z.Dot(y);
            z = z.Length() < 1e-3f ? (now.X.Cross(y)).Normalized() : z.Normalized();
        }
        var basis = new Basis(y.Cross(z), y, z).Orthonormalized();
        return (Nearest(side, basis, nowArm), Mathf.RoundToInt(Mathf.RadToDeg(bend)));
    }

    /// <summary>
    /// The arm angles for <paramref name="basis"/> nearest <paramref name="nowArm"/> (each turn has two ways to write it, give or
    /// take full turns). A leg's angles turn the same way (LegReach).
    /// </summary>
    public static int[] Nearest(int side, Basis basis, int[] nowArm)
    {
        var e = basis.GetEuler(EulerOrder.Yxz);
        var candidates = new[]
        {
            new Vector3(e.X, e.Y, e.Z),
            new Vector3(Mathf.Pi - e.X, e.Y + Mathf.Pi, e.Z + Mathf.Pi),
        };
        int[]? best = null;
        float bestCost = float.MaxValue;
        foreach (var c in candidates)
        {
            float pitch = Near(Mathf.RadToDeg(c.X), nowArm[0]);
            float yaw = Near(side * Mathf.RadToDeg(c.Y), nowArm[1]);
            float roll = Near(side * Mathf.RadToDeg(c.Z), nowArm[2]);
            // With the arm straight out level (pitch ±90), the twist and the swing out trade off one for one: the same arm is
            // any yaw + t, roll + t (or roll - t). Take the t nearest the numbers the key had.
            if (Mathf.Abs(Mathf.Cos(Mathf.DegToRad(pitch))) < 0.018f)
            {
                pitch = Mathf.Round(pitch);
                var level = ArmBasis(side, (int)pitch, 0, 0);
                float same = Apart(ArmBasis(side, (int)pitch, 10, 10), level);
                float opposite = Apart(ArmBasis(side, (int)pitch, 10, -10), level);
                float s = same < opposite ? 1 : -1;
                float t = -((yaw - nowArm[1]) + s * (roll - nowArm[2])) / 2;
                yaw += t;
                roll += s * t;
            }
            // The sheet takes -180 to 180 (Chan, 2026-12-10: a drag ran the roll on to 264 and the key wouldn't save). A whole
            // turn more or less is the same arm, so each angle is written in range, then the nearer spelling wins.
            var arm = new[] { Wrap(Mathf.RoundToInt(pitch)), Wrap(Mathf.RoundToInt(yaw)), Wrap(Mathf.RoundToInt(roll)) };
            float cost = Mathf.Abs(arm[0] - nowArm[0]) + Mathf.Abs(arm[1] - nowArm[1]) + Mathf.Abs(arm[2] - nowArm[2]);
            if (cost < bestCost)
            {
                bestCost = cost;
                best = arm;
            }
        }
        return best!;
    }

    /// <summary>An angle as the pose sheet takes it, -180 to 180 degrees: the same turn, a whole turn more or less.</summary>
    public static int Wrap(int degrees)
    {
        degrees %= 360;
        return degrees > 180 ? degrees - 360 : degrees < -180 ? degrees + 360 : degrees;
    }

    private static float Apart(Basis a, Basis b) => (a.X - b.X).Length() + (a.Y - b.Y).Length() + (a.Z - b.Z).Length();

    /// <summary><paramref name="degrees"/> give or take full turns, as near <paramref name="to"/> as can be.</summary>
    private static float Near(float degrees, float to) => degrees + 360 * Mathf.Round((to - degrees) / 360);
}
