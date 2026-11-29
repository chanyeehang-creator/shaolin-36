using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Moves with more than one key pose (".windup@30", ".strike@100", ".recovery@50"), wind-ups that flow instead of
/// holding, and the whole-body turn that makes rolls and flips (the <see cref="Joint.Body"/> joint).
/// </summary>
public class PoseTimelineTests
{
    private const string Header = "pose,joint,pitch,yaw,roll\n";

    /// <summary>Every base pose (the stance with arm_r at 0), plus <paramref name="keys"/>.</summary>
    private static PoseSheet Sheet(string keys)
    {
        var text = Header;
        int n = 1;
        foreach (var name in PoseSheet.BasePoses) text += $"{name},chest,{n++},0,0\n";
        var r = PoseCsv.Parse(text + keys);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static int ArmAt(PoseSheet sheet, Technique t, int frame) => sheet.MovePose(t, frame).Pitch(Joint.ArmR);

    // ---------- Timing the keys ----------

    [Fact]
    public void A_wind_up_at_100_never_holds_and_reaches_its_pose_on_the_last_startup_frame()
    {
        var sheet = Sheet("t.windup@100,arm_r,-60,0,0\nt.strike,arm_r,90,0,0\n");
        var t = Make.Move("t", startup: 14, active: 3, recovery: 12);
        Assert.True(sheet.TimelineOf(t).Flows);
        int last = 0;
        for (int frame = 0; frame < t.StartupFrames; frame++)
        {
            int arm = ArmAt(sheet, t, frame);
            Assert.True(arm < last, $"frame {frame}: arm at {arm}, was {last} (stopped)");
            last = arm;
        }
        Assert.Equal(-60, last);                         // peak on the last startup frame...
        Assert.Equal(90, ArmAt(sheet, t, t.StartupFrames)); // ...and the strike the very next
    }

    [Fact]
    public void A_plain_wind_up_still_moves_in_and_holds_cocked()
    {
        var sheet = Sheet("t.windup,arm_r,-60,0,0\nt.strike,arm_r,90,0,0\n");
        var t = Make.Move("t", startup: 14, active: 3, recovery: 12);
        Assert.False(sheet.TimelineOf(t).Flows);
        int reached = MoveTimeline.WindUpReachedAfter(t);
        for (int frame = reached - 1; frame < t.StartupFrames; frame++) Assert.Equal(-60, ArmAt(sheet, t, frame));
        Assert.True(ArmAt(sheet, t, 0) > -10); // eases off the stance
    }

    [Fact]
    public void Wind_up_keys_are_reached_at_their_share_of_the_startup()
    {
        var sheet = Sheet("t.windup@30,arm_r,-30,0,0\nt.windup@100,arm_r,-90,0,0\nt.strike,arm_r,90,0,0\n");
        var t = Make.Move("t", startup: 10, active: 3, recovery: 12);
        var timeline = sheet.TimelineOf(t);
        Assert.Equal(-1, timeline.FrameOf(0)); // the entry
        Assert.Equal(2, timeline.FrameOf(1));  // 30% of 10 frames: the 3rd
        Assert.Equal(9, timeline.FrameOf(2));  // 100%: the last
        Assert.Equal(-30, ArmAt(sheet, t, 2));
        Assert.Equal(-90, ArmAt(sheet, t, 9));
        // Through the middle key it keeps its speed: no slowing to a stop at -30.
        Assert.True(ArmAt(sheet, t, 3) - ArmAt(sheet, t, 2) <= -8);
    }

    [Fact]
    public void Strike_keys_carry_the_hit_on_through_the_active_frames()
    {
        var sheet = Sheet("t.windup,arm_r,-60,0,0\nt.strike,arm_r,90,0,0\nt.strike@100,arm_r,150,0,0\n");
        var t = Make.Move("t", startup: 10, active: 6, recovery: 12);
        Assert.Equal(90, ArmAt(sheet, t, 10));  // snaps in on the first active frame
        Assert.Equal(150, ArmAt(sheet, t, 15)); // the last
        for (int frame = 11; frame <= 15; frame++)
            Assert.True(ArmAt(sheet, t, frame) > ArmAt(sheet, t, frame - 1), $"active frame {frame}: stopped");
    }

    [Fact]
    public void Recovery_keys_are_passed_on_the_way_back_to_the_stance()
    {
        var sheet = Sheet("t.windup,arm_r,-60,0,0\nt.strike,arm_r,90,0,0\nt.recovery@50,arm_r,40,0,0\n");
        var t = Make.Move("t", startup: 10, active: 3, recovery: 12);
        Assert.Equal(40, ArmAt(sheet, t, 13 + 5)); // 50% of 12 recovery frames: the 6th
        Assert.True(sheet.MovePose(t, t.TotalFrames - 1).SameAngles(sheet.Stance));
    }

    [Fact]
    public void A_key_that_repeats_the_one_before_holds_still_then_eases_out_of_it()
    {
        // The strike pose repeated at 50% of the recovery: the finish is held, then the body eases back to the stance.
        var sheet = Sheet("t.windup@100,arm_r,-60,0,0\nt.strike,arm_r,90,0,0\nt.recovery@50,arm_r,90,0,0\n");
        var t = Make.Move("t", startup: 10, active: 2, recovery: 20);
        int held = 12 + 9; // the 10th of 20 recovery frames
        for (int frame = 10; frame <= held; frame++) Assert.Equal(90, ArmAt(sheet, t, frame));
        int Step(int frame) => ArmAt(sheet, t, frame - 1) - ArmAt(sheet, t, frame);
        for (int frame = held + 1; frame < t.TotalFrames; frame++) Assert.True(Step(frame) > 0, $"frame {frame}: stopped");
        Assert.True(Step(held + 1) < Step(held + 5), "should ease out of the hold, not jerk out of it");
        Assert.True(sheet.MovePose(t, t.TotalFrames - 1).SameAngles(sheet.Stance));
    }

    [Fact]
    public void A_move_uses_its_own_keys_for_a_part_and_the_category_for_the_rest()
    {
        var sheet = Sheet("waigong.windup,arm_r,-40,0,0\nwaigong.strike,arm_r,90,0,0\nt.strike,arm_r,120,0,0\n");
        var t = Make.Move("t");
        Assert.Equal(-40, sheet.WindUpOf(t).Pitch(Joint.ArmR));
        Assert.Equal(120, sheet.StrikeOf(t).Pitch(Joint.ArmR));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void The_body_slows_only_where_it_stops(bool fromRest, bool toRest)
    {
        Assert.Equal(0, MoveTimeline.Shape(0, fromRest, toRest));
        Assert.Equal(1000, MoveTimeline.Shape(1000, fromRest, toRest));
        for (int x = 1; x <= 1000; x++) Assert.True(MoveTimeline.Shape(x, fromRest, toRest) >= MoveTimeline.Shape(x - 1, fromRest, toRest));
        int start = MoveTimeline.Shape(100, fromRest, toRest), end = MoveTimeline.Shape(900, fromRest, toRest);
        // Slow at an end that stops; at an end that doesn't, at least the steady speed (no slowing down there).
        if (fromRest) Assert.True(start < 100, "should ease off a stop"); else Assert.True(start >= 100, "slowed at a moving start");
        if (toRest) Assert.True(end > 900, "should ease into a stop"); else Assert.True(end <= 900, "slowed at a moving end");
        if (!fromRest && !toRest) Assert.Equal(500, MoveTimeline.Shape(500, false, false)); // steady between moving keys
    }

    // ---------- The whole-body turn ----------

    [Fact]
    public void The_body_turns_up_to_a_full_turn_either_way()
    {
        var r = PoseCsv.Parse(Header + "stance,body,360,-360,90\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(360, r.Sheet!.Stance.Pitch(Joint.Body));

        r = PoseCsv.Parse(Header + "stance,body,361,0,0\n");
        Assert.Contains(r.Errors, e => e.Contains("from -360 to 360"));
        r = PoseCsv.Parse(Header + "stance,arm_r,200,0,0\n");
        Assert.Contains(r.Errors, e => e.Contains("from -180 to 180")); // the limbs still stop at half a turn
    }

    [Fact]
    public void The_hips_turn_a_full_turn_either_way_the_short_way_round_so_a_flat_body_can_corkscrew()
    {
        var r = PoseCsv.Parse(Header + "stance,hips,0,-360,0\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(-360, r.Sheet!.Stance.Yaw(Joint.Hips));
        // Only the yaw: bending at the waist still stops at half a turn.
        Assert.Contains(PoseCsv.Parse(Header + "stance,hips,200,0,0\n").Errors, e => e.Contains("from -180 to 180"));
        Assert.Contains(PoseCsv.Parse(Header + "stance,hips,0,361,0\n").Errors, e => e.Contains("from -360 to 360"));

        Pose HipsAt(int yaw) => PoseCsv.Parse(Header + $"stance,hips,0,{yaw},0\n").Sheet!.Stance;
        // A second turn: 240 on to 360, then on to -240 (= 120 more), each the same way round.
        Assert.Equal(300, (Pose.Blend(HipsAt(240), HipsAt(360), 500).Yaw(Joint.Hips) + 360) % 360);
        Assert.Equal(60, (Pose.Blend(HipsAt(360), HipsAt(-240), 500).Yaw(Joint.Hips) + 360) % 360);
        Assert.Equal(0, Pose.Blend(HipsAt(360), HipsAt(0), 500).Yaw(Joint.Hips) % 360);
        // Turns well under half a turn apart (every stance there is) blend just as before.
        Assert.Equal(-20, Pose.Blend(HipsAt(-75), HipsAt(35), 500).Yaw(Joint.Hips));
    }

    private static Pose BodyAt(int pitch) =>
        PoseCsv.Parse(Header + $"stance,body,{pitch},0,0\n").Sheet!.Stance;

    [Fact]
    public void The_body_turns_the_short_way_round()
    {
        // From 360 (a roll just done) to 0 is no turn at all: it doesn't spin back.
        for (int p = 0; p <= 1000; p += 100) Assert.Equal(0, Pose.Blend(BodyAt(360), BodyAt(0), p).Pitch(Joint.Body) % 360);
        // From 330 to 0 goes on forward the last 30 degrees.
        Assert.Equal(345, (Pose.Blend(BodyAt(330), BodyAt(0), 500).Pitch(Joint.Body) + 360) % 360);
        // Up to half a turn between keys, it goes the way the keys say.
        Assert.Equal(260, Pose.Blend(BodyAt(200), BodyAt(320), 500).Pitch(Joint.Body));
    }

    [Fact]
    public void A_pose_is_turned_over_unless_the_body_is_at_whole_turns()
    {
        Assert.False(BodyAt(0).IsTurnedOver);
        Assert.False(BodyAt(360).IsTurnedOver);
        Assert.True(BodyAt(70).IsTurnedOver);
        Assert.True(PoseCsv.Parse(Header + "stance,body,0,0,90\n").Sheet!.Stance.IsTurnedOver); // a cartwheel
        Assert.False(PoseCsv.Parse(Header + "stance,hips,0,90,0\n").Sheet!.Stance.IsTurnedOver); // the hips alone don't count
    }

    // ---------- The check ----------

    [Theory]
    [InlineData("t.wiggle,arm_r,1,0,0", "must end in .windup, .strike or .recovery@<percent>")]
    [InlineData("t.windup@101,arm_r,1,0,0", "a wind-up key is @0 to @100")]
    [InlineData("t.windup@half,arm_r,1,0,0", "must be a whole percent")]
    [InlineData("t.strike@0,arm_r,1,0,0", "a strike key is @1 to @100")]
    [InlineData("t.recovery,arm_r,1,0,0", "a recovery key needs its percent")]
    [InlineData("t.recovery@100,arm_r,1,0,0", "a recovery key is @1 to @99")]
    [InlineData("t.windup@50,arm_r,1,0,0\nt.windup,arm_r,2,0,0", "are both 50% through")]
    [InlineData("u.strike@100,arm_r,1,0,0", "has strike keys but no 'u.strike'")]
    [InlineData("nobody.windup@30,arm_r,1,0,0", "no technique or category called 'nobody'")]
    public void The_check_finds_bad_key_names(string rows, string expected)
    {
        var sheet = Sheet("waigong.windup,arm_r,-40,0,0\nwaigong.strike,arm_r,90,0,0\n" + rows + "\n");
        var errors = sheet.Check(new[] { Make.Move("t"), Make.Move("u") });
        Assert.Contains(errors, e => e.Contains(expected));
    }

    [Fact]
    public void Good_key_names_pass_the_check()
    {
        var sheet = Sheet("waigong.windup,arm_r,-40,0,0\nwaigong.strike,arm_r,90,0,0\n" +
                          "t.windup@0,arm_r,1,0,0\nt.windup@100,arm_r,2,0,0\nt.strike,arm_r,3,0,0\nt.strike@100,arm_r,4,0,0\n" +
                          "t.recovery@1,arm_r,5,0,0\nt.recovery@99,arm_r,6,0,0\n");
        var errors = sheet.Check(new[] { Make.Move("t") });
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    // ---------- Moves on the game's sheets ----------

    /// <summary>
    /// The string <paramref name="first"/> starts as a fight plays it (each next hit chained on its first chain frame), one
    /// pose per tick, each move starting from the pose the last one left off in, as the mannequin does.
    /// </summary>
    private static List<(int hit, FighterState state, int frame, Pose pose)> PlayString(string first, int hits)
    {
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var poses = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(poses.Ok, string.Join("\n", poses.Errors));
        var sheet = poses.Sheet!;
        var book = new TechniqueBook(techniques);
        var mine = new Loadout(book);
        var move = book.Find(first)!;
        mine.Assign(Slot.Square, move);
        var d = new Duel(rules, mine, new Loadout(book), 0, Math.Max(rules.MinDistance + 10, move.FullReachCm - 20));
        var me = d.One;

        var shown = new List<(int, FighterState, int, Pose)>();
        Pose? last = null, entry = null;
        Technique? lastMove = null;
        for (int tick = 0; tick < 400; tick++)
        {
            d.Step(tick == 0 || me.InChainWindow ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
            if (tick > 0 && !me.State.IsInMove()) break;
            if (!ReferenceEquals(me.Technique, lastMove)) entry = last ?? sheet.Stance;
            lastMove = me.Technique;
            last = sheet.PoseAt(me, entry);
            shown.Add((me.StringHit, me.State, me.MoveFrame, last));
        }
        Assert.Equal(hits, shown[shown.Count - 1].Item1); // every hit played
        return shown;
    }

    private static List<(int hit, FighterState state, int frame, Pose pose)> TigerString() => PlayString("huxing_quan_1", 3);

    private static int FirstIndex(List<(int hit, FighterState state, int frame, Pose pose)> s, int hit, FighterState state) =>
        s.FindIndex(x => x.hit == hit && x.state == state);

    [Fact]
    public void Huxing_quan_holds_the_tiger_pose_then_never_stops_until_hit_2_lands()
    {
        var s = TigerString();
        // Hit 1: the tiger pose is reached and held, still, until the pounce.
        int pounce = FirstIndex(s, 1, FighterState.Active);
        Assert.True(s[pounce - 1].pose.SameAngles(s[pounce - 4].pose), "the tiger pose should hold before the pounce");
        // From the pounce, through the roll, to hit 2's strike, the body moves on every frame and keeps rolling forward
        // (the whole body turns one way only, a full turn by the time it's up).
        int clawLands = FirstIndex(s, 2, FighterState.Active);
        int turned = 0;
        for (int i = pounce + 1; i <= clawLands; i++)
        {
            Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"tick {i} (hit {s[i].hit} {s[i].state} {s[i].frame}): stopped");
            int step = ((s[i].pose.Pitch(Joint.Body) - s[i - 1].pose.Pitch(Joint.Body)) % 360 + 540) % 360 - 180;
            Assert.True(step >= 0, $"tick {i}: the roll turned back {step}");
            turned += step;
        }
        Assert.Equal(360, turned);
        Assert.False(s[clawLands].pose.IsTurnedOver);
    }

    [Fact]
    public void Huxing_quan_3_winds_up_without_a_stop_and_strikes_at_the_peak()
    {
        var s = TigerString();
        int windUp = FirstIndex(s, 3, FighterState.Startup), strike = FirstIndex(s, 3, FighterState.Active);
        for (int i = windUp; i <= strike; i++)
            Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"hit 3 tick {i - windUp}: stopped");
        // The leg rises all the way to its peak on the last wind-up frame, then the stamp snaps out.
        for (int i = windUp + 1; i < strike; i++)
            Assert.True(s[i].pose.Pitch(Joint.LegR) >= s[i - 1].pose.Pitch(Joint.LegR), $"hit 3 tick {i - windUp}: the leg dropped");
        Assert.Equal(95, s[strike - 1].pose.Pitch(Joint.LegR));
    }

    [Fact]
    public void Tiesha_zhang_winds_up_without_a_stop_pauses_briefly_at_the_top_strikes_then_holds_it_before_easing_back()
    {
        var s = PlayString("tiesha_zhang", 1);
        int strike = FirstIndex(s, 1, FighterState.Active), recovery = FirstIndex(s, 1, FighterState.Recovery);
        // The wind-up moves on every frame until it reaches the raised palm, then pauses there briefly before the strike.
        var top = s[strike - 1].pose;
        int reached = strike - 1;
        while (reached > 0 && s[reached - 1].pose.SameAngles(top)) reached--;
        Assert.InRange(strike - reached, 5, 10);
        for (int i = 1; i <= reached; i++)
            Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"wind-up frame {s[i].frame + 1}: stopped before the top");
        // The strike moves on every hit frame...
        for (int i = strike; i < recovery; i++)
            Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"hit frame {i - strike + 1}: stopped");
        // ...then is held still for the first part of the recovery...
        var finish = s[recovery - 1].pose;
        int held = recovery;
        while (held < s.Count && s[held].pose.SameAngles(finish)) held++;
        int recoveryFrames = s.Count - recovery;
        Assert.InRange(held - recovery, recoveryFrames / 3, recoveryFrames / 2);
        // ...and the body moves on every frame back to the stance.
        for (int i = held; i < s.Count; i++)
            Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"recovery frame {s[i].frame}: stopped");
        Assert.Equal(FighterState.Recovery, s[s.Count - 1].state);
    }

    [Fact]
    public void Tiesha_zhang_raises_the_palm_overhead_in_a_horse_stance_then_strikes_forward_drawing_the_left_hand_back()
    {
        var s = PlayString("tiesha_zhang", 1);
        int strike = FirstIndex(s, 1, FighterState.Active), recovery = FirstIndex(s, 1, FighterState.Recovery);
        // The last wind-up frame: side on (the right side towards the opponent) in a wide horse stance, both knees bent
        // and out, the right arm raised up past level and bent, the hand over the head.
        var raised = s[strike - 1].pose;
        Assert.True(raised.Yaw(Joint.Hips) >= 45, "the right side should turn towards the opponent");
        foreach (var (leg, knee) in new[] { (Joint.LegR, Joint.KneeR), (Joint.LegL, Joint.KneeL) })
            Assert.True(raised.Roll(leg) >= 20 && raised.Pitch(knee) >= 60, $"{leg}: should be out wide with the knee well bent");
        Assert.True(raised.Roll(Joint.ArmR) >= 120 && raised.Pitch(Joint.ElbowR) >= 60, "the right hand should be raised over the head");
        // The hit: the palm comes down, arm all but straight, to chest height by the last active frame, the left hand drawn
        // back to the waist, the horse stance kept.
        var hit = s[strike].pose;
        var finish = s[recovery - 1].pose;
        for (int i = strike; i < recovery; i++)
            Assert.True(s[i].pose.Pitch(Joint.ElbowR) <= 20, $"active frame {i - strike + 1}: the elbow bends {s[i].pose.Pitch(Joint.ElbowR)}");
        Assert.True(finish.Pitch(Joint.ArmR) < hit.Pitch(Joint.ArmR), "the palm should come on down through the active frames");
        Assert.True(finish.Pitch(Joint.ArmL) < 0 && finish.Pitch(Joint.ElbowL) >= 45, "the left hand should be drawn back to the waist");
        Assert.Equal(raised.Pitch(Joint.KneeR), finish.Pitch(Joint.KneeR));
        Assert.Equal(raised.Pitch(Joint.KneeL), finish.Pitch(Joint.KneeL));
    }

    [Fact]
    public void Luohan_quan_never_freezes_in_a_wind_up_and_strikes_2_and_4_from_the_bow_stance_they_sink_into()
    {
        var s = PlayString("luohan_quan_1", 4);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var legs = new[] { Joint.LegL, Joint.KneeL, Joint.LegR, Joint.KneeR };
        for (int hit = 1; hit <= 4; hit++)
        {
            // Each wind-up moves on every frame (it passes its tell halfway and keeps building) and peaks on its last frame.
            int windUp = FirstIndex(s, hit, FighterState.Startup), strike = FirstIndex(s, hit, FighterState.Active);
            for (int i = windUp; i < strike; i++)
                Assert.False(s[i].pose.SameAngles(i == 0 ? sheet.Stance : s[i - 1].pose), $"hit {hit} wind-up frame {s[i].frame + 1}: frozen");
            Assert.True(s[strike - 1].pose.SameAngles(sheet.Find($"luohan_quan_{hit}.windup@100")!), $"hit {hit} doesn't peak on its last wind-up frame");
            // Hits 2 and 4 sink into their bow stance during the wind-up, so the strike snaps out with the arms, the feet planted.
            if (hit == 2 || hit == 4)
                foreach (var j in legs)
                    Assert.Equal(s[strike - 1].pose.Pitch(j), s[strike].pose.Pitch(j));
        }
    }

    [Fact]
    public void Luohan_quan_2_hooks_the_fist_out_round_the_right_onto_the_same_spot()
    {
        // Chan's 'hit 2 edit': not a straight punch. At the end of the wind-up the fist swings out to the right of the shoulder
        // and comes round in an arc, the chest turning into it, onto the spot the punch always hit.
        var s = PlayString("luohan_quan_1", 4);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        int strike = FirstIndex(s, 2, FighterState.Active);
        var swung = s[strike - 1].pose;
        Assert.True(swung.Roll(Joint.ArmR) >= 90, $"the arm should be out wide to the side ({swung.Roll(Joint.ArmR)})");
        for (int i = strike - 3; i <= strike; i++)
            Assert.True(s[i].pose.Yaw(Joint.Chest) > s[i - 1].pose.Yaw(Joint.Chest), $"tick {i}: the chest should turn into the hook");
        var hit = s[strike].pose;
        var target = sheet.Find("luohan_quan_2.strike")!;
        Assert.Equal(target.Pitch(Joint.ArmR), hit.Pitch(Joint.ArmR));
        Assert.Equal(target.Roll(Joint.ArmR), hit.Roll(Joint.ArmR));
        Assert.Equal(0, hit.Pitch(Joint.ElbowR));
    }

    [Fact]
    public void Shihou_gong_breathes_in_leaning_back_then_pushes_both_palms_out_instantly_and_holds_them_through_the_roar()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var roar = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques.Single(t => t.Id == "shihou_gong");
        int s = roar.StartupFrames, a = roar.ActiveFrames;
        // The wind-up moves on every frame: a deep breath, leaning back (the hips and chest) with the hands gathered low,
        // the elbows drawn back...
        var before = sheet.Stance;
        for (int f = 0; f < s; f++)
        {
            var p = sheet.MovePose(roar, f);
            Assert.False(p.SameAngles(before), $"wind-up frame {f + 1}: frozen");
            before = p;
        }
        var breath = sheet.MovePose(roar, s * 7 / 10 - 1);
        Assert.True(breath.Pitch(Joint.Hips) + breath.Pitch(Joint.Chest) <= -20, "it should lean back, breathing in");
        Assert.True(breath.Pitch(Joint.ArmR) <= 0 && breath.Pitch(Joint.ArmL) <= 0, "the elbows should be drawn back beside the 丹田");
        // ...then the roar is instant (Chan): on its first frame it leans in with both palms already pushed right out (the
        // elbows nearly straight, from folded against the chest on the last wind-up frame), and holds that still all
        // through the frames the ring is live.
        var charged = sheet.MovePose(roar, s - 1);
        var go = sheet.MovePose(roar, s);
        Assert.True(go.Pitch(Joint.Hips) > 0, "it should lean in to roar");
        Assert.True(charged.Pitch(Joint.ElbowR) >= 90 && charged.Pitch(Joint.ElbowL) >= 90, "the hands should be drawn in to the chest");
        Assert.True(go.Pitch(Joint.ElbowR) <= 40 && go.Pitch(Joint.ElbowL) <= 40, "the palms should be pushed right out at once");
        for (int f = s + 1; f < s + a; f++)
            Assert.True(sheet.MovePose(roar, f).SameAngles(go), $"active frame {f - s + 1}: moved");
        Assert.True(sheet.MovePose(roar, roar.TotalFrames - 1).SameAngles(sheet.Stance));
    }

    // ---------- 瞬身术: the dash flies the way it goes ----------

    private static Technique FlashStep() =>
        TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques.Single(t => t.Id == "qinggong_dash");

    // Keys posed for a dash straight back: it leans back, lies flat with a corkscrew and the right arm up, and lands wide.
    private const string DashKeys =
        "qinggong.windup@100,body,-30,0,0\nqinggong.windup@100,arm_r,150,0,20\n" +
        "qinggong.strike,body,-90,40,0\nqinggong.strike,hips,0,60,0\nqinggong.strike,arm_r,150,0,20\nqinggong.strike,leg_l,20,0,0\n" +
        "qinggong.recovery@50,arm_r,10,0,60\nqinggong.recovery@50,leg_l,30,0,10\nqinggong.recovery@50,leg_r,30,0,10\n";

    private static Pose FlightPose(int forward, int right) =>
        Sheet(DashKeys).MovePose(FlashStep(), FlashStep().StartupFrames, null, new DashWay(forward, right));

    [Fact]
    public void A_dash_straight_back_shows_its_keys_as_posed()
    {
        var sheet = Sheet(DashKeys);
        var dash = FlashStep();
        for (int frame = 0; frame < dash.StartupFrames + dash.ActiveFrames + dash.RecoveryFrames; frame++)
            Assert.True(sheet.MovePose(dash, frame, null, new DashWay(-MoveInput.Full, 0)).SameAngles(sheet.MovePose(dash, frame)));
        var p = FlightPose(-MoveInput.Full, 0);
        Assert.Equal((-90, 40), (p.Pitch(Joint.Body), p.Yaw(Joint.Body)));
    }

    [Fact]
    public void A_dash_to_the_left_turns_its_back_to_the_left_and_a_dash_to_the_right_mirrors_it()
    {
        // Left (Chan): it faces right, so its back leads, leaning back the way it flies; the keys otherwise as posed.
        var left = FlightPose(0, -MoveInput.Full);
        Assert.Equal((-90, 40 - 90), (left.Pitch(Joint.Body), left.Yaw(Joint.Body)));
        Assert.Equal((60, 150, 0), (left.Yaw(Joint.Hips), left.Pitch(Joint.ArmR), left.Pitch(Joint.ArmL)));
        // Right: faces left, and mirrored: the left arm is up, the spin and the corkscrew go the other way round.
        var right = FlightPose(0, MoveInput.Full);
        Assert.Equal((-90, -40 + 90), (right.Pitch(Joint.Body), right.Yaw(Joint.Body)));
        Assert.Equal((-60, 0, 150, 20), (right.Yaw(Joint.Hips), right.Pitch(Joint.ArmR), right.Pitch(Joint.ArmL), right.Pitch(Joint.LegR)));
        // A diagonal back and to the right turns just part way, its back to where it goes (and mirrored, the spin reversed).
        Assert.Equal(-40 + 45, FlightPose(-70, 70).Yaw(Joint.Body));
    }

    [Fact]
    public void A_dash_toward_the_opponent_dives_face_down_facing_where_it_goes()
    {
        var forward = FlightPose(MoveInput.Full, 0);
        Assert.Equal((90, 40), (forward.Pitch(Joint.Body), forward.Yaw(Joint.Body)));
        Assert.Equal(150, forward.Pitch(Joint.ArmR));
        var forwardLeft = FlightPose(70, -70);
        Assert.Equal((90, 40 + 45), (forwardLeft.Pitch(Joint.Body), forwardLeft.Yaw(Joint.Body)));
        // The wind-up leans forward into the dive too.
        var dash = FlashStep();
        Assert.Equal(30, Sheet(DashKeys).MovePose(dash, dash.StartupFrames - 1, null, new DashWay(MoveInput.Full, 0)).Pitch(Joint.Body));
    }

    [Fact]
    public void Whichever_way_it_dashes_it_lands_facing_the_opponent_as_posed()
    {
        var sheet = Sheet(DashKeys);
        var dash = FlashStep();
        int landed = dash.StartupFrames + dash.ActiveFrames + (dash.RecoveryFrames * 50 + 99) / 100 - 1; // recovery@50
        foreach (var (forward, right) in new[] { (0, -100), (0, 100), (100, 0), (70, -70), (-70, 70) })
        {
            var way = new DashWay(forward, right);
            Assert.True(sheet.MovePose(dash, landed, null, way).SameAngles(sheet.MovePose(dash, landed)), $"{way}: lands turned");
            Assert.True(sheet.MovePose(dash, dash.StartupFrames + dash.ActiveFrames + dash.RecoveryFrames - 1, null, way).SameAngles(sheet.Stance));
        }
    }

    [Fact]
    public void A_fighter_dashes_the_way_its_stick_is_held_and_straight_at_the_opponent_without_one()
    {
        var dash = FlashStep();
        DashWay Pressed(MoveInput stick)
        {
            var f = new Fighter();
            f.Loadout.Assign(Slot.Cross, dash);
            f.Tick(SlotInput.Press(Slot.Cross), stick: stick);
            Assert.True(f.IsDashing);
            return DashWay.Of(f);
        }
        Assert.Equal(new DashWay(0, -MoveInput.Full), Pressed(MoveInput.WalkLeft));
        Assert.Equal(new DashWay(MoveInput.Full, 0), Pressed(MoveInput.None)); // no stick: a forward dive
        Assert.Equal(default, DashWay.Of(new Fighter()));
    }

    [Fact]
    public void Shunshen_shu_spins_and_corkscrews_once_tucked_small_flipping_back_as_it_turns_and_lands_feet_first_facing_you()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var dash = FlashStep();
        int s = dash.StartupFrames, a = dash.ActiveFrames;
        // The short-way step of an angle from one frame to the next, and an angle as -180 to 179.
        static int Step(int from, int to) => ((to - from) % 360 + 540) % 360 - 180;
        static int Norm(int angle) => Step(0, angle);
        int spin = 0, twist = 0, flip = 0, tucked = 0, flipByTurnEnd = 0;
        var before = sheet.Stance;
        for (int frame = 0; frame <= s + a; frame++)
        {
            var p = sheet.MovePose(dash, frame);
            Assert.False(p.SameAngles(before), $"frame {frame + 1}: still in the air");
            int ds = Step(before.Yaw(Joint.Body), p.Yaw(Joint.Body)), dt = Step(before.Yaw(Joint.Hips), p.Yaw(Joint.Hips));
            int df = Step(before.Pitch(Joint.Body), p.Pitch(Joint.Body));
            before = p;
            flip += df;
            Assert.True(df <= 0, $"frame {frame + 1}: flips forward ({df})"); // back over, one way round only
            if (frame == s + a) break; // the landing: the recovery turns it back to face the opponent
            Assert.True(ds >= 0 && dt >= 0, $"frame {frame + 1}: turns back ({ds}, {dt})");
            spin += ds;
            twist += dt;
            if (frame >= s) Assert.True(p.IsTurnedOver, $"frame {frame + 1}: not laid out");
            // While it turns, the hands hug the chest (Chan): both elbows well bent.
            if (frame > s && spin > 0 && spin < 360)
                Assert.True(p.Pitch(Joint.ElbowL) >= 60 && p.Pitch(Joint.ElbowR) >= 60, $"frame {frame + 1}: arms out mid-turn");
            // ...and the knees pull up to the belly, so the roll is small (Chan).
            if (spin < 360 && p.Pitch(Joint.LegL) >= 110 && p.Pitch(Joint.LegR) >= 110 && p.Pitch(Joint.KneeL) >= 120 && p.Pitch(Joint.KneeR) >= 120)
                tucked++;
            if (spin == 360 && flipByTurnEnd == 0)
                flipByTurnEnd = flip;
        }
        Assert.Equal(360, spin);                                                // one propeller turn...
        Assert.Equal(360 + Step(sheet.Stance.Yaw(Joint.Hips), 0), twist);        // ...one corkscrew, out of the stance's turn...
        Assert.Equal(-360, flip);                                               // ...and a whole backflip, landing on its feet
        Assert.True(tucked >= 4, $"tucked for {tucked} frames of the turn");
        // It flips back as it turns: by the end of the turn it is already past head down, half the flip done (Chan).
        Assert.InRange(flipByTurnEnd, -235, -180);
        // Its last frames in the air come round nearly upright, quickly after head down. On the very last the wings are
        // spread again and the body leans toward the opponent, its feet reaching down behind it, the way it flies, so they
        // touch first.
        for (int frame = s + a - 3; frame < s + a; frame++)
            Assert.InRange(Norm(sheet.MovePose(dash, frame).Pitch(Joint.Body)), 1, 75);
        var last = sheet.MovePose(dash, s + a - 1);
        Assert.InRange(Norm(last.Pitch(Joint.Body)), 1, 45);
        Assert.True(last.Pitch(Joint.ElbowL) <= 30 && last.Pitch(Joint.ElbowR) <= 30 && last.Roll(Joint.ArmL) >= 60 && last.Roll(Joint.ArmR) >= 60);
        // Lands facing the opponent, as posed, whichever way it went, its knees a little bent so it stays low through the
        // first 40% of the recovery, then stands up by 70% and settles into the stance (Chan). The knees never bend deeper
        // than on landing: no sinking into a horse stance.
        var landed = sheet.MovePose(dash, s + a);
        Assert.Equal(0, landed.Yaw(Joint.Body));
        Assert.False(landed.IsTurnedOver);
        int deepest = System.Math.Max(landed.Pitch(Joint.KneeL), landed.Pitch(Joint.KneeR));
        int standing = System.Math.Max(sheet.Stance.Pitch(Joint.KneeL), sheet.Stance.Pitch(Joint.KneeR));
        Assert.True(deepest <= 60, $"lands in a deep crouch ({deepest})");
        int r = dash.RecoveryFrames;
        for (int i = 0; i < r; i++)
        {
            var p = sheet.MovePose(dash, s + a + i);
            int knees = System.Math.Max(p.Pitch(Joint.KneeL), p.Pitch(Joint.KneeR));
            Assert.True(knees <= deepest, $"recovery {i + 1}: sinks on landing ({knees})");
            if (i < r * 4 / 10)
                Assert.True(p.Pitch(Joint.KneeL) >= 40 && p.Pitch(Joint.KneeR) >= 40, $"recovery {i + 1}: stands up too soon");
            if (i >= r * 7 / 10)
                Assert.True(knees <= standing, $"recovery {i + 1}: not standing yet ({knees})");
        }
        Assert.True(sheet.MovePose(dash, dash.TotalFrames - 1, null, new DashWay(0, MoveInput.Full)).SameAngles(sheet.Stance));
    }
}
