using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The mannequin's poses: the sheet, timing the key poses to the frame data, and the wind-up cues.</summary>
public class PoseTests
{
    private static List<Technique> SheetTechniques() =>
        TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;

    private static PoseSheet RealPoses()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private const string Header = "pose,joint,pitch,yaw,roll\n";

    /// <summary>A small sheet: every base pose (each with its own chest pitch), plus 外功 wind-up and strike.</summary>
    private static PoseSheet Small(string extra = "")
    {
        var text = Header;
        int n = 1;
        foreach (var name in PoseSheet.BasePoses) text += $"{name},chest,{n++},0,0\n";
        text += "waigong.windup,arm_r,-40,0,10\nwaigong.strike,arm_r,90,0,-8\n" + extra;
        var r = PoseCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    [Fact]
    public void The_game_pose_sheet_passes_the_check_and_covers_every_technique()
    {
        var sheet = RealPoses();
        var errors = sheet.Check(SheetTechniques());
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    [Fact]
    public void Each_hit_of_the_luohan_string_has_its_own_strike_pose()
    {
        var sheet = RealPoses();
        var byId = SheetTechniques().ToDictionary(t => t.Id);
        var strikes = new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }.Select(id => sheet.StrikeOf(byId[id])).ToList();
        for (int i = 0; i < strikes.Count; i++)
            for (int j = i + 1; j < strikes.Count; j++)
                Assert.False(strikes[i].SameAngles(strikes[j]), $"hits {i + 1} and {j + 1} look the same");
    }

    [Fact]
    public void A_move_pose_named_after_the_technique_beats_the_category_default()
    {
        var sheet = Small("special.strike,arm_r,150,0,0\n");
        var special = Make.Move("special");
        var plain = Make.Move("plain");
        Assert.Equal(150, sheet.StrikeOf(special).Pitch(Joint.ArmR));
        Assert.Equal(90, sheet.StrikeOf(plain).Pitch(Joint.ArmR));
        Assert.Equal(-40, sheet.WindUpOf(special).Pitch(Joint.ArmR)); // no special wind-up: the category's
    }

    [Theory]
    [InlineData("stance,elbow,10,0,0", "unknown joint 'elbow'")]
    [InlineData("stance,arm_r,181,0,0", "'pitch' must be a whole number of degrees from -180 to 180")]
    [InlineData("stance,arm_r,ten,0,0", "'pitch' must be a whole number")]
    [InlineData(",arm_r,10,0,0", "'pose' is empty")]
    [InlineData("stance,arm_r,10,0,0\nstance,arm_r,20,0,0", "sets 'arm_r' twice")]
    public void Bad_rows_are_reported_with_their_line(string rows, string expected)
    {
        var r = PoseCsv.Parse(Header + rows + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.StartsWith("line ") && e.Contains(expected));
    }

    [Fact]
    public void A_missing_column_is_reported()
    {
        var r = PoseCsv.Parse("pose,joint,pitch,yaw\nstance,hips,1,2\n");
        Assert.Contains(r.Errors, e => e.Contains("missing column 'roll'"));
    }

    [Fact]
    public void Empty_angles_and_left_out_joints_are_0()
    {
        var r = PoseCsv.Parse(Header + "stance,arm_r,30,,\n");
        Assert.True(r.Ok);
        var p = r.Sheet!.Stance;
        Assert.Equal(30, p.Pitch(Joint.ArmR));
        Assert.Equal(0, p.Yaw(Joint.ArmR));
        Assert.Equal(0, p.Pitch(Joint.KneeL));
    }

    [Fact]
    public void The_check_finds_missing_poses_and_typos()
    {
        var r = PoseCsv.Parse(Header + "stance,hips,0,0,0\nwaigong.windup,arm_r,1,0,0\nwaigong.strike,arm_r,1,0,0\nluohan_quan_9.strike,arm_r,1,0,0\nwaigong.swing,arm_r,1,0,0\nwave,arm_r,1,0,0\n");
        Assert.True(r.Ok);
        var errors = r.Sheet!.Check(new[] { Make.Move("punch"), Make.Move("palm", category: Category.Neigong) });
        Assert.Contains(errors, e => e.Contains("missing pose 'hitstun'"));
        Assert.Contains(errors, e => e.Contains("'palm' has no wind-up pose"));
        Assert.Contains(errors, e => e.Contains("'palm' has no strike pose"));
        Assert.Contains(errors, e => e.Contains("no technique or category called 'luohan_quan_9'"));
        Assert.Contains(errors, e => e.Contains("'waigong.swing' must end in .windup, .strike or .recovery"));
        Assert.Contains(errors, e => e.Contains("pose 'wave' is not used"));
        Assert.DoesNotContain(errors, e => e.Contains("'punch'"));
    }

    private static Technique ParryLike(string id) => Make.Move(id, Weight.Light, startup: 2, active: 17, recovery: 10, window: 0, perfect: 0,
        clashable: false, category: Category.Fangshen, hitstun: 0, reach: 0, perfectParry: 4);

    [Fact]
    public void The_check_finds_parry_keys_that_cant_play()
    {
        string rows = string.Join("\n", new[]
        {
            "stance,hips,0,0,0", "hitstun,hips,0,0,0", "stagger,hips,0,0,0", "grabbed,hips,0,0,0", "down,hips,0,0,0", "step,hips,0,0,0",
            "fall,hips,0,0,0", "fangshen.windup,arm_r,1,0,0", "fangshen.strike,arm_r,1,0,0", "waigong.windup,arm_r,1,0,0", "waigong.strike,arm_r,1,0,0",
            "soft.guard,arm_r,1,0,0", "soft.guard_swapped,arm_l,1,0,0", "soft.parry,arm_r,2,0,0", "soft.parry@30,arm_r,3,0,0",
            "fangshen.guard,arm_r,4,0,0", "soft.guard@50,arm_r,1,0,0", "soft.parry@0,arm_r,1,0,0", "punch.guard,arm_r,1,0,0",
            "soft.parry@030,arm_r,5,0,0",
        }) + "\n";
        var r = PoseCsv.Parse(Header + rows);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var soft = ParryLike("soft");
        var errors = r.Sheet!.Check(new[] { soft, Make.Move("punch") });
        Assert.Contains(errors, e => e.Contains("'soft.guard@50'") && e.Contains("no '@'"));
        Assert.Contains(errors, e => e.Contains("'soft.parry@0'") && e.Contains("@1 to @100"));
        Assert.Contains(errors, e => e.Contains("'punch.guard'") && e.Contains("belong to a 化劲 parry"));
        Assert.Contains(errors, e => e.Contains("both 30% through the parry"));
        Assert.True(errors.Count == 4, string.Join("\n", errors));

        // The guards and the follow-through are found by name, and a move without its own falls back to 防身's.
        Assert.Equal(1, r.Sheet.GuardOf(soft, false).Pitch(Joint.ArmR));
        Assert.Equal(1, r.Sheet.GuardOf(soft, true).Pitch(Joint.ArmL));
        Assert.Equal(4, r.Sheet.GuardOf(ParryLike("other"), true).Pitch(Joint.ArmR)); // no swapped guard of its own or 防身's: the plain one
        Assert.Equal(new[] { 0, 30, 30 }, r.Sheet.ParryKeysOf(soft).Select(k => k.Percent));
    }

    private static Technique GrabMove(string id, int hold, int grabHits = 0) =>
        new(id, id, Category.Qinna, Weight.Light, false, 10, 4, 30, 0, 0, 15, 0, 7, false, 0, 100,
            holdFrames: hold, knockdown: true, grabHits: grabHits);

    [Fact]
    public void The_check_finds_grab_keys_that_cant_play()
    {
        string rows = string.Join("\n", new[]
        {
            "stance,hips,0,0,0", "hitstun,hips,0,0,0", "stagger,hips,0,0,0", "grabbed,hips,0,0,0", "down,hips,0,0,0", "step,hips,0,0,0",
            "fall,hips,0,0,0", "qinna.windup,arm_r,1,0,0", "qinna.strike,arm_r,1,0,0", "waigong.windup,arm_r,1,0,0", "waigong.strike,arm_r,1,0,0",
            "claw.hold@50,arm_r,1,0,0", "claw.hit1,arm_r,1,0,0", "claw.hit3@40,arm_r,1,0,0", "claw.held1@50,arm_r,1,0,0",
            "lock.hold@50,arm_r,1,0,0", "lock.throw,arm_r,1,0,0", "lock.throw@60,arm_r,1,0,0", "lock.held@20,arm_r,1,0,0",
            "claw.hit4,arm_r,1,0,0", "claw.held3@10,arm_r,1,0,0", "claw.throw,arm_r,1,0,0", "lock.throw@100,arm_r,1,0,0",
            "lock.hit,arm_r,1,0,0", "punch.held@50,arm_r,1,0,0", "lock.hold2@50,arm_r,1,0,0",
        }) + "\n";
        var r = PoseCsv.Parse(Header + rows);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var errors = r.Sheet!.Check(new[] { GrabMove("claw", 45, 3), GrabMove("lock", 60), Make.Move("punch") });
        Assert.Contains(errors, e => e.Contains("'claw.hit4'") && e.Contains("no strike 4"));
        Assert.Contains(errors, e => e.Contains("'claw.held3@10'") && e.Contains("isn't held any more"));
        Assert.Contains(errors, e => e.Contains("'claw.throw'") && e.Contains("strikes instead of throwing"));
        Assert.Contains(errors, e => e.Contains("'lock.throw@100'") && e.Contains("@1 to @99"));
        Assert.Contains(errors, e => e.Contains("'lock.hit'") && e.Contains("needs the strike it follows"));
        Assert.Contains(errors, e => e.Contains("'punch.held@50'") && e.Contains("belong to a 擒拿 grab"));
        Assert.Contains(errors, e => e.Contains("'lock.hold2@50'") && e.Contains("only '.hitN' and '.heldN'"));
        Assert.Equal(7, errors.Count);
    }

    [Fact]
    public void Blend_goes_from_one_pose_to_the_other_in_whole_degrees()
    {
        var sheet = Small();
        var a = sheet.Find("waigong.windup")!; // arm_r pitch -40, roll 10
        var b = sheet.Find("waigong.strike")!; // arm_r pitch 90, roll -8
        Assert.Same(a, Pose.Blend(a, b, 0));
        Assert.Same(b, Pose.Blend(a, b, 1000));
        var mid = Pose.Blend(a, b, 500);
        Assert.Equal(25, mid.Pitch(Joint.ArmR));
        Assert.Equal(1, mid.Roll(Joint.ArmR));
        // Rounds the same way up and down.
        Assert.Equal(-Pose.Blend(b, a, 250).Roll(Joint.ArmR), Pose.Blend(Negate(b), Negate(a), 250).Roll(Joint.ArmR));
    }

    private static Pose Negate(Pose p)
    {
        var r = PoseCsv.Parse(Header + $"x,arm_r,{-p.Pitch(Joint.ArmR)},{-p.Yaw(Joint.ArmR)},{-p.Roll(Joint.ArmR)}\n");
        return r.Sheet!.Find("x")!;
    }

    [Fact]
    public void Ease_starts_slow_ends_slow_and_never_goes_backward()
    {
        Assert.Equal(0, Pose.Ease(0));
        Assert.Equal(500, Pose.Ease(500));
        Assert.Equal(1000, Pose.Ease(1000));
        Assert.True(Pose.Ease(100) < 100);
        Assert.True(Pose.Ease(900) > 900);
        for (int x = 1; x <= 1000; x++) Assert.True(Pose.Ease(x) >= Pose.Ease(x - 1));
    }

    [Theory]
    [InlineData(13, 3, 21)] // 罗汉拳 1
    [InlineData(36, 4, 36)] // 铁砂掌
    [InlineData(1, 1, 8)]   // 硬气功: guards from frame 0
    [InlineData(2, 17, 10)] // 少林柔掌
    [InlineData(3, 2, 6)]   // 无相劫指
    public void The_strike_pose_shows_exactly_on_the_active_frames(int startup, int active, int recovery)
    {
        var sheet = Small();
        var t = Make.Move(startup: startup, active: active, recovery: recovery);
        var windUp = sheet.WindUpOf(t);
        var strike = sheet.StrikeOf(t);
        int reached = MoveTimeline.WindUpReachedAfter(t);
        Assert.Equal(System.Math.Max(1, (startup + 1) / 2), reached);
        for (int frame = 0; frame < t.TotalFrames; frame++)
        {
            var pose = sheet.MovePose(t, frame);
            if (t.IsActive(frame)) Assert.True(pose.SameAngles(strike), $"frame {frame}: not striking");
            if (frame < startup) Assert.False(pose.SameAngles(strike), $"frame {frame}: striking in the wind-up");
            // Halfway through the startup the wind-up is reached and held, cocked, up to the strike.
            if (frame < startup && frame + 1 >= reached) Assert.True(pose.SameAngles(windUp), $"frame {frame}: not in the wind-up");
        }
        Assert.True(sheet.MovePose(t, t.TotalFrames - 1).SameAngles(sheet.Stance)); // back in the stance on the last frame
    }

    [Fact]
    public void A_fighter_winds_up_strikes_on_its_first_active_frame_and_settles_back_into_the_stance()
    {
        var sheet = Small();
        var punch = Make.Move("punch", startup: 10, active: 3, recovery: 12);
        var f = new Fighter();
        f.Loadout.Assign(Slot.Square, punch);
        Assert.True(sheet.PoseAt(f).SameAngles(sheet.Stance));

        f.Tick(SlotInput.Press(Slot.Square));
        bool sawStrike = false;
        for (int n = 0; n < 40 && !f.CanAct; n++)
        {
            var pose = sheet.PoseAt(f);
            if (f.State == FighterState.Startup && f.MoveFrame + 1 >= MoveTimeline.WindUpReachedAfter(punch))
                Assert.True(pose.SameAngles(sheet.WindUpOf(punch)), $"frame {f.MoveFrame}: not in the wind-up");
            if (f.State == FighterState.Active)
            {
                Assert.True(pose.SameAngles(sheet.StrikeOf(punch)), $"frame {f.MoveFrame}: not striking");
                sawStrike = true;
            }
            f.Tick(SlotInput.None);
        }
        Assert.True(sawStrike);
        Assert.True(sheet.PoseAt(f).SameAngles(sheet.Stance));
    }

    [Fact]
    public void A_string_hit_winds_up_from_the_pose_it_starts_in()
    {
        var sheet = Small();
        var punch = Make.Move("punch", startup: 10, active: 3, recovery: 12);
        var strike = sheet.StrikeOf(punch);
        // Frame 0 of the startup is barely off the entry pose: from the last hit's strike, not the stance.
        var fromStrike = sheet.MovePose(punch, 0, strike);
        var fromStance = sheet.MovePose(punch, 0);
        Assert.True(System.Math.Abs(fromStrike.Pitch(Joint.ArmR) - strike.Pitch(Joint.ArmR)) < 20);
        Assert.False(fromStrike.SameAngles(fromStance));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(FootLift.StartDegrees, 0)]
    [InlineData(80, 500)]
    [InlineData(FootLift.FullDegrees, 1000)]
    [InlineData(110, 1000)]
    public void A_leg_leaves_the_floor_between_75_and_85_degrees(int degrees, int expected)
    {
        Assert.Equal(expected, FootLift.OfRaise(degrees));
    }

    private static Pose Legs(int right, int left, int rightRoll = 0)
    {
        var r = PoseCsv.Parse(Header + $"legs,leg_r,{right},0,{rightRoll}\nlegs,leg_l,{left},0,0\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!.Find("legs")!;
    }

    [Fact]
    public void The_raised_leg_lifts_whether_it_swings_forward_back_or_out()
    {
        Assert.Equal(1000, FootLift.Of(Legs(0, 110), out bool right));
        Assert.False(right);
        Assert.Equal(1000, FootLift.Of(Legs(-90, 0), out right));
        Assert.True(right);
        Assert.Equal(1000, FootLift.Of(Legs(0, 0, rightRoll: 85), out right));
        Assert.True(right);
    }

    [Theory]
    [InlineData(50, -12, -34, 130, 168, 146)]   // 罗汉拳 s2's crossing leg (Chan, 2026-12-15), standing
    [InlineData(49, -55, -73, 131, 125, 107)]   // ...and its sit, standing
    [InlineData(-90, 20, 10, -90, -160, -170)]  // a leg swung straight back: lifted either way
    public void A_leg_written_the_long_way_round_lifts_its_foot_as_the_same_leg_written_the_short_way(
        int pitch, int yaw, int roll, int longPitch, int longYaw, int longRoll)
    {
        var r = PoseCsv.Parse(Header + $"short,leg_r,{pitch},{yaw},{roll}\nlong,leg_r,{longPitch},{longYaw},{longRoll}\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var shortWay = r.Sheet!.Find("short")!;
        var longWay = r.Sheet!.Find("long")!;
        Assert.Equal(FootLift.Raise(shortWay, Joint.LegR), FootLift.Raise(longWay, Joint.LegR));
        Assert.Equal(FootLift.Of(shortWay, out _), FootLift.Of(longWay, out _));
        Assert.Equal(System.Math.Max(System.Math.Abs(pitch), System.Math.Abs(roll)), FootLift.Raise(longWay, Joint.LegR));
    }

    private static int Wrap(int degrees)
    {
        degrees %= 360;
        return degrees > 180 ? degrees - 360 : degrees <= -180 ? degrees + 360 : degrees;
    }

    /// <summary>
    /// Chan, 2026-12-15: "legs suddenly kick out" between 罗汉拳 s2's keys. A key blends into the next angle by angle, so a leg
    /// written the long way round (130, 168, 146) next to one written the short way (17, 4, 24) swings through every angle in
    /// between and kicks out, though both keys look right. No leg in a move may blend a longer way than writing either key the
    /// other way would (the wind-up into the strike snaps, so it doesn't count).
    /// </summary>
    [Fact]
    public void No_leg_swings_the_long_way_round_between_two_keys_of_a_move()
    {
        var sheet = RealPoses();
        int[] Other(int[] x) => new[] { Wrap(180 - x[0]), Wrap(x[1] + 180), Wrap(x[2] + 180) };
        int Apart(int[] x, int[] y) => System.Math.Abs(x[0] - y[0]) + System.Math.Abs(x[1] - y[1]) + System.Math.Abs(x[2] - y[2]);
        var found = new List<string>();
        foreach (var t in SheetTechniques())
        {
            var keys = new List<(string name, Pose pose, bool snaps)> { ("the stance", sheet.Stance, false) };
            foreach (var phase in new[] { MovePhase.WindUp, MovePhase.Strike, MovePhase.Recovery })
            {
                var own = sheet.KeysOf(t, phase);
                for (int i = 0; i < own.Count; i++)
                    keys.Add(($"{t.Id} {phase} @{own[i].Percent}", own[i].Pose, phase == MovePhase.Strike && i == 0 && own[i].Percent == 0));
            }
            keys.Add(("the stance", sheet.Stance, false));
            for (int i = 1; i < keys.Count; i++)
            {
                if (keys[i].snaps) continue;
                foreach (var leg in new[] { Joint.LegR, Joint.LegL })
                {
                    var a = new[] { keys[i - 1].pose.Pitch(leg), keys[i - 1].pose.Yaw(leg), keys[i - 1].pose.Roll(leg) };
                    var b = new[] { keys[i].pose.Pitch(leg), keys[i].pose.Yaw(leg), keys[i].pose.Roll(leg) };
                    int asWritten = Apart(a, b);
                    int best = System.Math.Min(Apart(Other(a), b), System.Math.Min(Apart(a, Other(b)), Apart(Other(a), Other(b))));
                    if (best < asWritten)
                        found.Add($"{Joints.Name(leg)} from {keys[i - 1].name} ({string.Join(",", a)}) to {keys[i].name} ({string.Join(",", b)}): "
                            + $"{asWritten} degrees as written, {best} with one of them written the other way round");
                }
            }
        }
        Assert.True(found.Count == 0, string.Join("\n", found.Distinct()));
    }

    [Fact]
    public void A_kick_written_past_straight_out_still_lifts_its_foot()
    {
        Assert.Equal(1000, FootLift.Of(Legs(120, 0), out bool right));
        Assert.True(right);
        Assert.Equal(120, FootLift.Raise(Legs(120, 0), Joint.LegR));
    }

    [Fact]
    public void Both_legs_raised_the_same_stand_on_both_feet()
    {
        Assert.Equal(0, FootLift.Of(Legs(90, 90), out _));
        Assert.Equal(500, FootLift.Of(Legs(90, 80), out _));
    }

    [Fact]
    public void Every_stance_in_the_game_stands_on_both_feet_and_the_luohan_kick_lifts_the_right_foot()
    {
        var sheet = RealPoses();
        // Only knee raises (罗汉拳 1, 无相劫指 2), kicks and 虎形拳's pounce (its back leg flies up behind) lift a foot. 纵云梯 is in the air from its
        // first frame to its last active one, so only its landing (its recovery keys) stands.
        var lifted = new[]
        {
            "luohan_quan_1.windup", "luohan_quan_1.windup@100",
            // Chan's 罗汉拳 rework: the charged palm's wind-up keeps hit 1's raised knee, and Chan's charged 4th hit raises the left knee
            // at the top of its wind-up. (The triple palm's running steps hold their feet up by the knee's roll: they stand here.)
            "luohan_quan_1c.windup@62", "luohan_quan_1c.windup@100", "luohan_quan_4c.windup@100",
            // Chan's forward kick (Lv2 A): the left knee high at the top of its wind-up, then the right leg kicks.
            "luohan_quan_f1.windup@100", "luohan_quan_f1.strike", "luohan_quan_f1.strike@100", // (Chan's studio key: the kick held)
            "luohan_quan_3.windup", "luohan_quan_3.windup@100", "luohan_quan_3.strike",
            "huxing_quan_1.strike", "huxing_quan_3.windup@100",
            // 虎形拳's levels (Chan 2026-12-17): the charged pounces are hit 1's own keys (the back leg flies up), and the double
            // punch starts on the left leg with the right knee raised.
            "huxing_quan_1c.strike", "huxing_quan_1h.strike", "huxing_quan_f2a.windup@50",
            // 鹤形拳's Lv1 stances (Chan 2026-12-24): 2a's kick, and 1b's crane on the left leg.
            "hexing_quan_2a.windup@100", "hexing_quan_2a.strike", "hexing_quan_2a.strike@100", "hexing_quan_2a.recovery@12",
            "hexing_quan_1b.windup@75", "hexing_quan_1b.windup@100", "hexing_quan_1b.strike", "hexing_quan_1b.recovery@5",
            // Chan's right claw sweep (2026-12-23): the right foot lifts as he winds up.
            "huxing_quan_s3.windup@50", "huxing_quan_s3.windup@100",
            "wuxiang_zhi_2.windup@100", "wuxiang_zhi_2.strike", "wuxiang_zhi_2.recovery@30", // 无相劫指 2's knee raise
            "qinna_shou.throw", "qinna_shou.throw@22", "qinna_shou.throw@50", // 小擒拿手's kick
            // ...and its held fighter down on one knee: the front thigh level (so the back knee can rest on the floor), the front foot standing.
            "qinna_shou.held@95", "qinna_shou.held@100",
            // Chan's kneel after a wall collision: the same, on the right knee.
            "kneel@0", "kneel@50",
            // The natural rise (Getting Up (2)), crouched on a hand and a foot, the other leg drawn up: rising rests on the floor.
            "rise@60", "front.rise@64", // (and from face down, 鹤形拳 4b)
            // 扫堂腿's drop stance: the pivot thigh above level, the sweeping leg's foot on the floor (both stand on the sheet's numbers).
            // Kick 1's last wind-up key is a frame before its strike (Chan's 2nd round: the flow into the kick), already in the drop.
            "saotang_tui_1.windup@100", "saotang_tui_1.strike", "saotang_tui_1.strike@100", "saotang_tui_1.recovery@10",
            "saotang_tui_2.windup@60", "saotang_tui_2.windup@80", "saotang_tui_2.windup@100", "saotang_tui_2.strike",
            "saotang_tui_2.strike@100", // (Chan 2026-12-08: kick 2's turn carries on to its end in the drop, then stops a moment)
            "saotang_tui_2.recovery@14", "saotang_tui_2.recovery@36", "saotang_tui_2.recovery@46",
            "saotang_tui_c.windup@100", "saotang_tui_c.strike", "saotang_tui_c.strike@100", "saotang_tui_c.recovery@50",
            // Its 3rd kicks (Chan 2026-12-24): the jumping kick till its leg folds, the side kick from the raised knee.
            "saotang_tui_4a.windup@81", "saotang_tui_4a.windup@100", "saotang_tui_4a.strike", "saotang_tui_4a.strike@100", "saotang_tui_4a.recovery@12",
            "saotang_tui_4b.windup@74", "saotang_tui_4b.windup@85", "saotang_tui_4b.windup@100", "saotang_tui_4b.strike", "saotang_tui_4b.strike@100",
            "saotang_tui_4b.recovery@20",
            // 鹤形拳 (Chan 2026-12-17): the crane's ready stance on one leg (the knee rising from windup@40), and the hopping kick
            // until it lands (recovery@25 holds the landing foot up by its knee's roll: it stands here).
            "hexing_quan_1.windup@40", "hexing_quan_1.windup@100", "hexing_quan_1.strike", "hexing_quan_1.recovery@5",
            "hexing_quan_2.windup@30", "hexing_quan_2.windup@65", "hexing_quan_2.windup@100", "hexing_quan_2.strike",
            "hexing_quan_2.strike@100",
            "tongbei_quan_1.windup@32", // 通背拳 (Chan 2026-12-26): the left knee high at its start.
            // Its Lv4 B kick (2026-12-28): off the floor, one leg up, till it comes down.
            "tongbei_quan_4b.windup@52", "tongbei_quan_4b.windup@68", "tongbei_quan_4b.windup@84", "tongbei_quan_4b.windup@100", "tongbei_quan_4b.strike", "tongbei_quan_4b.strike@100",
            // The enemies' own kick and knee (Chan 2026-12-25).
            "npc_kick.windup@60", "npc_kick.windup@100", "npc_kick.strike", "npc_kick.strike@100", "npc_kick.recovery@35",
            "npc_knee.strike", "npc_knee.strike@100", "npc_knee.recovery@35",
        };
        foreach (var name in sheet.Names)
        {
            // A roll or flip rests on whatever part of the body is lowest, not on its feet.
            if (System.Array.IndexOf(lifted, name) >= 0 || sheet.Find(name)!.IsTurnedOver) continue;
            if (name.StartsWith("zongyun_ti.") && !name.StartsWith("zongyun_ti.recovery")) continue;
            // Its air moves too: the double jump until it lands, the dive kick until it hits the floor (its strike stands).
            if (name.StartsWith("zongyun_ti_double.") && !name.StartsWith("zongyun_ti_double.recovery")) continue;
            if (name.StartsWith("zongyun_ti_dive.windup")) continue;
            Assert.True(FootLift.Of(sheet.Find(name)!, out _) == 0, $"{name} lifts a foot");
        }
        Assert.Equal(1000, FootLift.Of(sheet.Find("luohan_quan_3.strike")!, out bool right));
        Assert.True(right);
    }

    [Fact]
    public void Winding_up_a_kick_lifts_the_foot_gradually()
    {
        var sheet = RealPoses();
        var kick = SheetTechniques().Single(t => t.Id == "luohan_quan_3");
        int last = 0;
        for (int frame = 0; frame < kick.StartupFrames; frame++)
        {
            int lift = FootLift.Of(sheet.MovePose(kick, frame), out _);
            Assert.True(lift >= last, $"frame {frame}: the foot comes back down");
            last = lift;
        }
        Assert.Equal(1000, last);
        Assert.Equal(1000, FootLift.Of(sheet.MovePose(kick, kick.StartupFrames), out _));
    }

    [Fact]
    public void Hitstun_and_stagger_have_their_own_poses()
    {
        var sheet = Small();
        var f = new Fighter();
        f.Stun(FighterState.Hitstun, 10);
        Assert.Same(sheet.Find("hitstun"), sheet.PoseAt(f));
        f = new Fighter();
        f.Stun(FighterState.Stagger, 10);
        Assert.Same(sheet.Find("stagger"), sheet.PoseAt(f));
    }

    [Fact]
    public void Wind_up_cues_follow_the_weight_and_grabs_flash()
    {
        var byId = SheetTechniques().ToDictionary(t => t.Id);
        // Chan's weights (Dec 2026): 罗汉拳 1 light, 打穴冲指 medium.
        Assert.Equal(WindUpCue.Light, WindUpCues.Of(byId["luohan_quan_1"]));
        Assert.Equal(WindUpCue.Light, WindUpCues.Of(byId["luohan_quan_2"]));
        Assert.Equal(WindUpCue.Heavy, WindUpCues.Of(byId["tiesha_zhang"]));
        Assert.Equal(WindUpCue.Energy, WindUpCues.Of(byId["shihou_gong"]));
        Assert.Equal(WindUpCue.Medium, WindUpCues.Of(byId["fengxue"]));
        Assert.Equal(WindUpCue.Grab, WindUpCues.Of(byId["qinna_shou"]));
        Assert.Equal(WindUpCue.Grab, WindUpCues.Of(byId["longzhua_shou"]));
        // Not attacks: no cue.
        foreach (var id in new[] { "timed_parry", "yingqi_gong", "qinggong_dash", "zongyun_ti", "xianliao_shu", "yijinjing" })
            Assert.Equal(WindUpCue.None, WindUpCues.Of(byId[id]));
        Assert.True(WindUpCues.Flashes(WindUpCue.Grab));
        foreach (var cue in new[] { WindUpCue.None, WindUpCue.Light, WindUpCue.Medium, WindUpCue.Heavy, WindUpCue.Energy })
            Assert.False(WindUpCues.Flashes(cue));
    }

    [Fact]
    public void A_fighter_shows_its_cue_only_in_the_wind_up_and_it_builds_to_the_strike()
    {
        var punch = Make.Move("punch", Weight.Heavy, startup: 10, active: 3, recovery: 12);
        var f = new Fighter();
        f.Loadout.Assign(Slot.Square, punch);
        Assert.Equal(WindUpCue.None, WindUpCues.Of(f));
        f.Tick(SlotInput.Press(Slot.Square));
        int last = -1;
        while (f.State == FighterState.Startup)
        {
            Assert.Equal(WindUpCue.Heavy, WindUpCues.Of(f));
            int p = WindUpCues.Progress(f);
            Assert.True(p > last);
            last = p;
            f.Tick(SlotInput.None);
        }
        Assert.Equal(1000, last); // full on the last wind-up frame
        Assert.Equal(FighterState.Active, f.State);
        Assert.Equal(WindUpCue.None, WindUpCues.Of(f));
        Assert.Equal(0, WindUpCues.Progress(f));
    }
}
