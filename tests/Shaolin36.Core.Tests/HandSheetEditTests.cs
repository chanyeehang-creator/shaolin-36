using System;
using System.IO;
using System.Linq;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The hand studio's Save: a hand's form and wrist written back into hands.csv and poses.csv, everything else untouched.</summary>
public class HandSheetEditTests
{
    private const string HandHeader = "form,finger,spread,curl1,curl2,curl3,along,palm,across\n";
    private const string PoseHeader = "pose,joint,pitch,yaw,roll,hand\n";

    private static HandSheet Hands(string text)
    {
        var r = HandCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static PoseSheet Poses(string text)
    {
        var r = PoseCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static HandForm Form(string name, int curl, int along)
    {
        var f = new HandForm(name);
        foreach (var finger in new[] { Finger.Index, Finger.Middle, Finger.Ring, Finger.Pinky })
            f.Set(finger, new FingerShape(-2, curl, curl + 5, curl / 2));
        f.Set(Finger.Thumb1, new ThumbAim(along, 350, -400));
        f.Set(Finger.Thumb2, new ThumbAim(800, 125, 0));
        f.Set(Finger.Thumb3, new ThumbAim(-50, 1000, 333));
        return f;
    }

    [Fact]
    public void Every_game_form_written_as_rows_reads_back_the_same()
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("hands.csv"));
        foreach (var form in Hands(text).Forms)
        {
            var back = Hands(HandHeader + string.Join("\n", HandSheetEdits.Rows(form))).Find(form.Name)!;
            Assert.True(back.SameShapeAs(form), form.Name);
        }
    }

    [Fact]
    public void Rows_give_thumb_directions_as_decimals_and_leave_unused_cells_empty()
    {
        var rows = HandSheetEdits.Rows(Form("k", 40, 850));
        Assert.Equal("k,index,-2,40,45,20,,,", rows[0]);
        Assert.Equal("k,thumb1,,,,,0.85,0.35,-0.4", rows[4]);
        Assert.Equal("k,thumb3,,,,,-0.05,1,0.333", rows[6]);
        Assert.Equal(7, rows.Count);
    }

    [Fact]
    public void Putting_a_form_the_sheet_has_replaces_its_rows_in_place_with_the_note_above()
    {
        var text = "# top\n" + HandHeader + string.Join("\n", HandSheetEdits.Rows(Form("a", 10, 900))) + "\n# b's comment\n"
            + string.Join("\n", HandSheetEdits.Rows(Form("b", 20, 900))) + "\n";
        var once = HandSheetEdits.PutForm(text, Form("a", 60, 700), "fist grip=80");
        var twice = HandSheetEdits.PutForm(once, Form("a", 70, 600), "fist grip=90");

        var sheet = Hands(twice);
        Assert.True(sheet.Find("a")!.SameShapeAs(Form("x", 70, 600)));
        Assert.True(sheet.Find("b")!.SameShapeAs(Form("x", 20, 900)));
        Assert.Equal("fist grip=90", HandSheetEdits.NoteOf(twice, "a"));
        Assert.Null(HandSheetEdits.NoteOf(twice, "b"));
        var lines = twice.Split('\n');
        Assert.Single(lines, l => l.StartsWith(HandSheetEdits.StudioNote));
        Assert.Equal("# top", lines[0]);
        Assert.Equal(HandSheetEdits.StudioNote + "fist grip=90", lines[2]);
        Assert.StartsWith("a,index", lines[3]);
        Assert.Contains("# b's comment", lines);
        Assert.EndsWith("\n", twice);
    }

    [Fact]
    public void Putting_a_new_form_adds_it_at_the_end()
    {
        var text = HandHeader + string.Join("\n", HandSheetEdits.Rows(Form("a", 10, 900))) + "\n";
        var put = HandSheetEdits.PutForm(text, Form("stance_r", 50, 800), "palm spread=40");
        var sheet = Hands(put);
        Assert.Equal(2, sheet.Count);
        Assert.True(sheet.Find("stance_r")!.SameShapeAs(Form("x", 50, 800)));
        Assert.Equal("palm spread=40", HandSheetEdits.NoteOf(put, "stance_r"));
        Assert.StartsWith(text, put);
    }

    [Fact]
    public void Putting_a_hand_row_replaces_the_keys_row_or_adds_one_after_its_last()
    {
        var text = "# poses\n" + PoseHeader
            + "stance,arm_r,10,0,0,\nstance,hand_r,0,-5,0,fist\nstance,elbow_r,90,0,0,\nstrike,arm_r,90,0,0,\n";
        var replaced = HandSheetEdits.PutHand(text, "stance", Joint.HandR, -20, 45, 5, "stance_r");
        var added = HandSheetEdits.PutHand(replaced, "stance", Joint.HandL, 10, -90, 0, "palm");

        var lines = added.Split('\n');
        Assert.Equal("stance,hand_r,-20,45,5,stance_r", lines[3]);
        Assert.Equal("stance,hand_l,10,-90,0,palm", lines[5]);
        Assert.Equal("strike,arm_r,90,0,0,", lines[6]);
        var stance = Poses(added).Find("stance")!;
        Assert.Equal("stance_r", stance.Hand(Joint.HandR).Main);
        Assert.Equal(45, stance.Yaw(Joint.HandR));
        Assert.Equal("palm", stance.Hand(Joint.HandL).Main);
        Assert.Equal(-90, stance.Yaw(Joint.HandL));
        Assert.Equal(90, stance.Pitch(Joint.ElbowR));
    }

    [Fact]
    public void A_hand_row_for_a_missing_pose_or_a_joint_that_is_no_hand_is_refused()
    {
        var text = PoseHeader + "stance,arm_r,10,0,0,\n";
        Assert.Throws<ArgumentException>(() => HandSheetEdits.PutHand(text, "nope", Joint.HandR, 0, 0, 0, "fist"));
        Assert.Throws<ArgumentException>(() => HandSheetEdits.PutHand(text, "stance", Joint.ArmR, 0, 0, 0, "fist"));
        Assert.Throws<InvalidOperationException>(() => HandSheetEdits.PutHand("pose,joint,pitch,yaw,roll\nstance,arm_r,1,0,0\n", "stance", Joint.HandR, 0, 0, 0, "fist"));
    }

    [Fact]
    public void Saving_into_the_game_sheets_keeps_them_valid_and_changes_only_that_hand()
    {
        var hands = File.ReadAllText(GameDataTests.SheetPath("hands.csv"));
        var poses = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
        var form = Form("studio_test_r", 75, 850);
        var newHands = HandSheetEdits.PutForm(hands, form, "fist grip=80 thumb=100");
        var newPoses = HandSheetEdits.PutHand(poses, "stance", Joint.HandR, 5, 10, 0, form.Name);

        var handSheet = Hands(newHands);
        var poseSheet = Poses(newPoses);
        Assert.Empty(poseSheet.CheckHands(handSheet));
        var stance = poseSheet.Find("stance")!;
        Assert.Equal("studio_test_r", stance.Hand(Joint.HandR).Main);
        Assert.Equal(10, stance.Yaw(Joint.HandR));
        var before = Poses(poses);
        Assert.True(stance.SameAngles(before.Find("stance")!));
        Assert.Equal(before.Find("stance")!.Hand(Joint.HandL).Main, stance.Hand(Joint.HandL).Main);
        Assert.Equal(poses.Split('\n').Length, newPoses.Split('\n').Length);
        Assert.Equal(hands.Split('\n').Length + 8, newHands.Split('\n').Length);
    }

    [Fact]
    public void Putting_an_arm_row_replaces_it_in_place_with_no_hand_form()
    {
        var text = PoseHeader + "stance,arm_r,10,0,0,\nstance,elbow_r,90,0,0,\nstance,hand_r,0,0,0,fist\nstrike,arm_r,90,0,0,\n";
        var put = HandSheetEdits.PutJoint(text, "stance", Joint.ArmR, 25, 40, 12);
        put = HandSheetEdits.PutJoint(put, "stance", Joint.ElbowR, 110, 0, 0);
        put = HandSheetEdits.PutJoint(put, "strike", Joint.ElbowR, 5, 0, 0);

        var lines = put.Split('\n');
        Assert.Equal("stance,arm_r,25,40,12", lines[1]);
        Assert.Equal("stance,elbow_r,110,0,0", lines[2]);
        Assert.Equal("strike,elbow_r,5,0,0", lines[5]);
        var sheet = Poses(put);
        Assert.Equal((25, 40, 12), (sheet.Find("stance")!.Pitch(Joint.ArmR), sheet.Find("stance")!.Yaw(Joint.ArmR), sheet.Find("stance")!.Roll(Joint.ArmR)));
        Assert.Equal("fist", sheet.Find("stance")!.Hand(Joint.HandR).Main);
        Assert.Equal(5, sheet.Find("strike")!.Pitch(Joint.ElbowR));
        Assert.Throws<ArgumentException>(() => HandSheetEdits.PutJoint(text, "stance", Joint.HandR, 0, 0, 0));
        Assert.Equal("pose,joint,pitch,yaw,roll\nstance,arm_r,7,0,0\n",
            HandSheetEdits.PutJoint("pose,joint,pitch,yaw,roll\nstance,arm_r,1,0,0\n", "stance", Joint.ArmR, 7, 0, 0));
    }

    [Fact]
    public void A_copied_form_changes_alone_and_compares_by_shape()
    {
        var a = Form("a", 30, 800);
        var b = a.Copy("b");
        Assert.Equal("b", b.Name);
        Assert.True(b.SameShapeAs(a));
        b.Set(Finger.Ring, new FingerShape(0, 31, 35, 15));
        Assert.False(b.SameShapeAs(a));
        Assert.Equal(30, a.Shape(Finger.Ring)!.Value.Curl1);
        Assert.False(new HandForm("c").SameShapeAs(a));
    }

    [Fact]
    public void A_pose_with_a_hand_set_keeps_everything_else()
    {
        var p = Poses(PoseHeader + "x,arm_r,40,0,0,\nx,hand_r,0,0,0,fist\n").Find("x")!;
        var q = p.WithHand(Joint.HandR, HandMix.Of("sword"), -10, 90, 5);
        Assert.Equal("sword", q.Hand(Joint.HandR).Main);
        Assert.Equal((-10, 90, 5), (q.Pitch(Joint.HandR), q.Yaw(Joint.HandR), q.Roll(Joint.HandR)));
        Assert.Equal(40, q.Pitch(Joint.ArmR));
        Assert.Equal("fist", p.Hand(Joint.HandR).Main);
        Assert.Equal(0, p.Yaw(Joint.HandR));
    }
}
