using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>Hand forms (hands.csv) and the pose sheet's hand rows: the shape and wrist of each hand, for the 3D model.</summary>
public class HandTests
{
    private const string PoseHeader = "pose,joint,pitch,yaw,roll,hand\n";
    private const string HandHeader = "form,finger,spread,curl1,curl2,curl3,along,palm,across\n";

    private static Pose PoseOf(string rows, string name = "x")
    {
        var r = PoseCsv.Parse(PoseHeader + rows);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!.Find(name)!;
    }

    private static HandSheet Hands(string rows)
    {
        var r = HandCsv.Parse(HandHeader + rows);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    [Fact]
    public void The_game_hand_sheet_passes_its_checks_and_every_pose_hand_names_one_of_its_forms()
    {
        var hands = HandCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("hands.csv")));
        Assert.True(hands.Ok, string.Join("\n", hands.Errors));
        Assert.Empty(hands.Sheet!.Check());
        foreach (var form in new[] { "relaxed", "fist", "palm", "sword" }) Assert.NotNull(hands.Sheet.Find(form));
        var poses = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(poses.Ok, string.Join("\n", poses.Errors));
        var errors = poses.Sheet!.CheckHands(hands.Sheet);
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    [Fact]
    public void A_hand_row_gives_the_hand_its_form_and_the_wrist_its_angles()
    {
        var p = PoseOf("x,arm_r,90,0,0\nx,hand_r,-30,90,10,fist\nx,hand_l,0,0,0,sword\n");
        Assert.Equal("fist", p.Hand(Joint.HandR).Main);
        Assert.Equal(1000, p.Hand(Joint.HandR).ShareOf("fist"));
        Assert.Equal(-30, p.Pitch(Joint.HandR));
        Assert.Equal(90, p.Yaw(Joint.HandR));
        Assert.Equal(10, p.Roll(Joint.HandR));
        Assert.Equal("sword", p.Hand(Joint.HandL).Main);
    }

    [Fact]
    public void A_hand_the_pose_leaves_out_or_gives_no_form_is_relaxed()
    {
        var p = PoseOf("x,arm_r,90,0,0\nx,hand_l,-20,0,0,\n");
        Assert.Same(HandMix.Relaxed, p.Hand(Joint.HandR));
        Assert.Equal(HandMix.RelaxedForm, p.Hand(Joint.HandL).Main);
        Assert.Equal(-20, p.Pitch(Joint.HandL));
    }

    [Fact]
    public void A_sheet_without_the_hand_column_still_loads()
    {
        var r = PoseCsv.Parse("pose,joint,pitch,yaw,roll\nx,hand_r,-40,0,0\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(-40, r.Sheet!.Find("x")!.Pitch(Joint.HandR));
    }

    [Theory]
    [InlineData("x,arm_r,90,0,0,fist", "only a hand's row")]
    [InlineData("x,hand_r,0,0,0,Fist!", "not a hand form name")]
    [InlineData("x,hand_r,0,0,0,fist\nx,hand_r,0,0,0,palm", "twice")]
    [InlineData("walk.forward@25,hand_r,0,0,0,fist", "legs only")]
    public void Bad_hand_rows_are_reported(string rows, string expected)
    {
        var r = PoseCsv.Parse(PoseHeader + rows + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(expected));
    }

    [Fact]
    public void Between_two_keys_the_hand_is_part_one_form_part_the_other_adding_up_to_1000()
    {
        var fist = PoseOf("x,hand_r,0,0,0,fist\n");
        var palm = PoseOf("y,hand_r,0,0,0,palm\n", "y");
        var quarter = Pose.Blend(fist, palm, 250);
        Assert.Equal(750, quarter.Hand(Joint.HandR).ShareOf("fist"));
        Assert.Equal(250, quarter.Hand(Joint.HandR).ShareOf("palm"));
        Assert.Equal("fist", quarter.Hand(Joint.HandR).Main);
        // A blend of a blend (a new move starting mid-way) keeps every form's share, still adding up to 1000.
        var sword = PoseOf("z,hand_r,0,0,0,sword\n", "z");
        var mixed = Pose.Blend(quarter, sword, 333);
        int total = 0;
        foreach (var s in mixed.Hand(Joint.HandR).Shares) total += s.Permille;
        Assert.Equal(1000, total);
        Assert.Equal(3, mixed.Hand(Joint.HandR).Shares.Count);
        Assert.Equal(333, mixed.Hand(Joint.HandR).ShareOf("sword"));
        // The left hand, relaxed in all three, stays wholly relaxed.
        Assert.Equal(1000, mixed.Hand(Joint.HandL).ShareOf(HandMix.RelaxedForm));
        // The ends of a blend are the keys themselves.
        Assert.Equal(1000, Pose.Blend(fist, palm, 1000).Hand(Joint.HandR).ShareOf("palm"));
        Assert.Equal(1000, Pose.Blend(fist, palm, 0).Hand(Joint.HandR).ShareOf("fist"));
    }

    [Fact]
    public void A_mirrored_pose_swaps_the_hands_with_their_wrists()
    {
        var p = PoseOf("x,hand_r,-30,90,10,fist\nx,hand_l,20,-45,0,sword\n").Mirrored();
        Assert.Equal("sword", p.Hand(Joint.HandR).Main);
        Assert.Equal(20, p.Pitch(Joint.HandR));
        Assert.Equal(-45, p.Yaw(Joint.HandR));
        Assert.Equal("fist", p.Hand(Joint.HandL).Main);
        Assert.Equal(-30, p.Pitch(Joint.HandL));
        Assert.Equal(90, p.Yaw(Joint.HandL));
        Assert.Equal(10, p.Roll(Joint.HandL));
    }

    [Fact]
    public void Only_the_body_counts_for_a_held_key_so_hands_can_change_during_a_hold()
    {
        var a = PoseOf("x,arm_r,90,0,0\nx,hand_r,0,0,0,fist\n");
        var b = PoseOf("y,arm_r,90,0,0\ny,hand_r,-60,0,0,palm\n", "y");
        Assert.True(a.SameAngles(b));
        Assert.False(a.SameHands(b));
        Assert.True(a.SameHands(PoseOf("z,arm_r,10,0,0\nz,hand_r,0,0,0,fist\n", "z")));
    }

    [Fact]
    public void A_pose_naming_a_form_the_hand_sheet_lacks_is_reported()
    {
        var hands = Hands("relaxed,index,0,10,10,10,,,\nfist,index,0,90,90,45,,,\n");
        var r = PoseCsv.Parse(PoseHeader + "x,hand_r,0,0,0,fist\nx,hand_l,0,0,0,tigre\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var errors = r.Sheet!.CheckHands(hands);
        Assert.Single(errors);
        Assert.Contains("'tigre'", errors[0]);
        Assert.Contains("hand_l", errors[0]);
    }

    [Fact]
    public void A_form_gives_its_fingers_curls_and_its_thumb_bones_directions()
    {
        var sheet = Hands("sword,index,3,0,0,0,,,\nsword,ring,-3,90,100,50,,,\nsword,thumb2,,,,,0.62,0.26,0.74\n");
        var sword = sheet.Find("sword")!;
        Assert.Equal(new FingerShape(-3, 90, 100, 50), sword.Shape(Finger.Ring));
        Assert.Equal(3, sword.Shape(Finger.Index)!.Value.Spread);
        Assert.Null(sword.Shape(Finger.Pinky));
        var aim = sword.Aim(Finger.Thumb2)!.Value;
        Assert.Equal((620, 260, 740), (aim.Along, aim.Palm, aim.Across));
        Assert.Null(sword.Aim(Finger.Thumb1));
        Assert.Contains(sheet.Check(), e => e.Contains("relaxed"));
    }

    [Theory]
    [InlineData("fist,thumb1,10,,,,0.8,0.3,0", "not 'spread'")]
    [InlineData("fist,index,,,,,0.8,0.3,0", "not 'along'")]
    [InlineData("fist,toe,0,0,0,0,,,", "unknown finger")]
    [InlineData("fist,thumb1,,,,,0,0,0", "can't all be 0")]
    [InlineData("fist,thumb1,,,,,1.5,0,0", "from -1 to 1")]
    [InlineData("fist,index,0,200,0,0,,,", "whole number of degrees")]
    [InlineData("fist,index,0,90,0,0,,,\nfist,index,0,80,0,0,,,", "twice")]
    [InlineData("Fist,index,0,90,0,0,,,", "not a hand form name")]
    public void Bad_hand_form_rows_are_reported(string rows, string expected)
    {
        var r = HandCsv.Parse(HandHeader + rows + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(expected));
    }
}
