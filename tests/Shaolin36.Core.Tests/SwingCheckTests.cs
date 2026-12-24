using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The hand studio's swing warnings (Chan 2026-12-24): a limb that goes the long way round between two keys.</summary>
public class SwingCheckTests
{
    private static Pose Key(string name, Joint joint, int pitch, int yaw, int roll) => new Pose(name).With(joint, pitch, yaw, roll);

    private static List<Swing> Between(Joint joint, int frames, params int[][] keys) =>
        SwingCheck.Find(keys.Select((k, i) => Key($"k{i}", joint, k[0], k[1], k[2])).ToList(), Enumerable.Repeat(frames, keys.Length - 1).ToList());

    private static int[] A(int pitch, int yaw, int roll) => new[] { pitch, yaw, roll };

    [Fact]
    public void Chans_4a_arm_is_caught_with_its_causes_and_the_numbers_that_cure_it()
    {
        // 鹤形拳 4a's right arm, recovery@64 to @78, as Chan had it.
        var s = Assert.Single(Between(Joint.ArmR, 4, A(161, -171, -150), A(19, -6, 10)));
        Assert.Equal(("k0", "k1", Joint.ArmR), (s.From, s.To, s.Joint));
        Assert.True(s.Turns > 150 && s.Needed < 30, $"turns {s.Turns}, needs {s.Needed}");
        Assert.Equal(new[] { 1, 2, 0 }, s.Causes.Select(c => c.Axis));
        Assert.Equal(165, s.Causes[0].Degrees);
        Assert.Equal(A(19, 9, 30), s.NewFrom);
        Assert.Null(s.NewTo);
        Assert.Empty(Between(Joint.ArmR, 4, s.NewFrom!, A(19, -6, 10)));
    }

    [Fact]
    public void Curing_one_key_points_on_to_the_key_before_it()
    {
        // recovery@25, @48, @64 (cured), @78: @48 is still written the other way.
        int[] at25 = A(120, 16, 19), at48 = A(132, -167, -121), at64 = A(19, 9, 30), at78 = A(19, -6, 10);
        var s = Assert.Single(Between(Joint.ArmR, 4, at25, at48, at64, at78));
        Assert.Equal(("k1", "k2"), (s.From, s.To));
        Assert.Equal(A(48, 13, 59), s.NewFrom);
        Assert.Null(s.NewTo);
        Assert.Empty(Between(Joint.ArmR, 4, at25, s.NewFrom!, at64, at78));
    }

    [Theory]
    [InlineData(161, -171, -150)]
    [InlineData(-40, 20, 75)]
    [InlineData(0, 180, -180)]
    public void The_other_way_to_write_a_limb_is_the_same_limb(int pitch, int yaw, int roll)
    {
        var other = SwingCheck.OtherWay(A(pitch, yaw, roll));
        Assert.All(other, a => Assert.InRange(a, -180, 180));
        var (x, y) = (Down(pitch, yaw, roll), Down(other[0], other[1], other[2]));
        for (int i = 0; i < 3; i++) Assert.Equal(x[i], y[i], 6);
        // ...and written back it is where it started, whole turns aside.
        var back = SwingCheck.OtherWay(other);
        Assert.Equal(0, (back[0] - pitch) % 360);
        Assert.Equal(0, (back[1] - yaw) % 360);
        Assert.Equal(0, (back[2] - roll) % 360);
    }

    /// <summary>Where a hanging limb points: turned by roll, then pitch, then yaw.</summary>
    private static double[] Down(int pitch, int yaw, int roll)
    {
        double p = pitch * Math.PI / 180, w = yaw * Math.PI / 180, r = roll * Math.PI / 180;
        double x = Math.Sin(r), y = -Math.Cos(r), z = y * Math.Sin(p);
        y *= Math.Cos(p);
        return new[] { x * Math.Cos(w) + z * Math.Sin(w), y, -x * Math.Sin(w) + z * Math.Cos(w) };
    }

    [Fact]
    public void An_honest_big_move_is_no_swing()
    {
        Assert.Empty(Between(Joint.ArmR, 10, A(-40, 0, 5), A(130, 0, 5)));
        Assert.Empty(Between(Joint.LegL, 10, A(-20, -10, 0), A(100, 20, 10)));
    }

    [Fact]
    public void A_strike_that_snaps_in_one_frame_shows_no_swing()
    {
        Assert.Empty(Between(Joint.ArmR, 1, A(161, -171, -150), A(19, -6, 10)));
    }

    [Fact]
    public void A_wrist_turned_the_long_way_is_caught_without_other_numbers()
    {
        var s = Assert.Single(Between(Joint.HandL, 10, A(0, 170, 0), A(0, -170, 0)));
        Assert.Equal((340, 20), (s.Turns, s.Needed));
        Assert.True(s.NewFrom == null && s.NewTo == null);
        // The hips turn the short way by themselves.
        Assert.Empty(Between(Joint.Hips, 10, A(0, 170, 0), A(0, -170, 0)));
    }
}
