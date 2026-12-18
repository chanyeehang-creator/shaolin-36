using System.Linq;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// A leg of the mannequin as two bones, in its hips' frame with the hip joint at the origin (the frame poses.csv's leg and knee
/// angles turn in: turned with the hips' yaw, not bent or tilted with them): where the knee and the foot (the sole under the
/// ankle) end up for given angles, which way the knee and toes point, and the angles that put the foot at a place with the
/// knee turned a given way (Chan, 2026-12-15: to copy a stance's legs as they look, not angle by angle). Side +1 is the right
/// leg, -1 the left. The frame: forward is -Z, up +Y, the fighter's right +X. The feet have no ankles, so the toes always point
/// the way the knee does.
/// </summary>
public static class LegReach
{
    private const float Thigh = Mannequin.ThighLength, Lower = Mannequin.ShinLength + Mannequin.FootDrop;

    /// <summary>The leg's turn for poses.csv's leg angles (Mannequin.Limb; the same as an arm's).</summary>
    public static Basis LegBasis(int side, int pitch, int yaw, int roll) => ArmReach.ArmBasis(side, pitch, yaw, roll);

    /// <summary>The knee's place.</summary>
    public static Vector3 Knee(int side, int[] leg) => LegBasis(side, leg[0], leg[1], leg[2]) * new Vector3(0, -Thigh, 0);

    /// <summary>The foot's place (the sole under the ankle) with the knee bent <paramref name="knee"/> degrees (backward).</summary>
    public static Vector3 Foot(int side, int[] leg, int knee)
    {
        var l = LegBasis(side, leg[0], leg[1], leg[2]);
        return l * new Vector3(0, -Thigh, 0) + l * new Basis(Vector3.Right, Mathf.DegToRad(-knee)) * new Vector3(0, -Lower, 0);
    }

    /// <summary>
    /// Which way the knee (and so the toes) points round the hip-to-foot line, in degrees: 0 forward (up, for a leg kicking
    /// straight forward), plus turned out to its own side, minus turned in. A straight leg counts its kneecap.
    /// </summary>
    public static int Turn(int side, int[] leg, int knee)
    {
        var foot = Foot(side, leg, knee);
        if (foot.Length() < 1e-4f) return 0;
        var axis = foot.Normalized();
        // the kneecap is the thigh's front (-Z): for a bent knee it is where the knee sticks out from the hip-to-foot line
        var cap = -LegBasis(side, leg[0], leg[1], leg[2]).Z;
        cap -= axis * cap.Dot(axis);
        if (cap.Length() < 1e-4f) return 0;
        var (fore, outward) = Frame(side, axis);
        return Mathf.RoundToInt(Mathf.RadToDeg(Mathf.Atan2(cap.Dot(outward), cap.Dot(fore))));
    }

    private static (Vector3 fore, Vector3 outward) Frame(int side, Vector3 axis)
    {
        var fore = Vector3.Forward - axis * axis.Dot(Vector3.Forward);
        if (fore.Length() < 0.1f) fore = Vector3.Up - axis * axis.Dot(Vector3.Up);
        fore = fore.Normalized();
        return (fore, side * axis.Cross(fore));
    }

    /// <summary>
    /// The leg angles and knee bend that put the foot at <paramref name="foot"/> (moved within reach if it's too far or too
    /// close) with the knee and toes turned <paramref name="turn"/> degrees (see <see cref="Turn"/>). Of the ways to write the
    /// same leg, it gives the short way round (<see cref="ShortWay"/>; the nearest <paramref name="nowLeg"/> of those), so the
    /// move's in-betweens don't swing the long way (Chan, 2026-12-15: a leg kept the long way from key to key kicked out).
    /// </summary>
    public static (int[] leg, int knee) Solve(int side, Vector3 foot, float turn, int[] nowLeg)
    {
        float reach = Mathf.Clamp(foot.Length(), Mathf.Abs(Thigh - Lower) + 0.01f, Thigh + Lower - 0.002f);
        var axis = foot.Length() < 1e-4f ? Vector3.Down : foot.Normalized();
        foot = axis * reach;
        float hip = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + reach * reach - Lower * Lower) / (2 * Thigh * reach), -1, 1));
        var (fore, outward) = Frame(side, axis);
        float t = Mathf.DegToRad(turn);
        var capWay = fore * Mathf.Cos(t) + outward * Mathf.Sin(t);
        var kneeAt = axis * Thigh * Mathf.Cos(hip) + capWay * Thigh * Mathf.Sin(hip);
        var u = kneeAt / Thigh;
        var f = (foot - kneeAt).Normalized();
        float bend = Mathf.Acos(Mathf.Clamp(u.Dot(f), -1, 1));
        var y = -u;
        Vector3 z;
        if (Mathf.Sin(bend) > 0.02f)
        {
            // the shin bends back: f = u cos(bend) + z sin(bend)
            z = ((f - Mathf.Cos(bend) * u) / Mathf.Sin(bend)).Normalized();
        }
        else
        {
            // A straight leg: its kneecap turned the way asked.
            z = -(capWay - y * capWay.Dot(y));
            z = z.Length() < 1e-3f ? Vector3.Back : z.Normalized();
        }
        var basis = new Basis(y.Cross(z), y, z).Orthonormalized();
        return (ShortWay(ArmReach.Nearest(side, basis, nowLeg)), Mathf.RoundToInt(Mathf.RadToDeg(bend)));
    }

    /// <summary>
    /// The same leg written the way that swings it less from straight down (FootLift.Raise): pitch, yaw, roll or 180 - pitch,
    /// yaw + 180, roll + 180. A kick past level (120, 0, 0) stays as it is; 130, 168, 146 becomes 50, -12, -34.
    /// </summary>
    public static int[] ShortWay(int[] leg)
    {
        var other = new[] { ArmReach.Wrap(180 - leg[0]), ArmReach.Wrap(leg[1] + 180), ArmReach.Wrap(leg[2] + 180) };
        int asWritten = System.Math.Max(System.Math.Abs(ArmReach.Wrap(leg[0])), System.Math.Abs(ArmReach.Wrap(leg[2])));
        int otherWay = System.Math.Max(System.Math.Abs(other[0]), System.Math.Abs(other[2]));
        return otherWay < asWritten ? other : leg.Select(ArmReach.Wrap).ToArray();
    }

    /// <summary>
    /// True if the game counts this leg's foot as lifted off the floor (a kick or a knee raise): swung forward, back or out
    /// more than 75 degrees (FootLift, read the short way round). Then the other foot stands and this one stays up where it is.
    /// </summary>
    public static bool Lifted(int[] leg) => Shaolin36.Core.Poses.FootLift.Raise(leg[0], leg[2]) > Shaolin36.Core.Poses.FootLift.StartDegrees;
}
