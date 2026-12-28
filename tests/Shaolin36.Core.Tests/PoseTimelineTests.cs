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
        var d = new Duel(rules, mine, new Loadout(book), 0, Math.Max(rules.MinDistance + 10, move.FullReachCm - 20), move.QiCost);
        var me = d.One;

        var shown = new List<(int, FighterState, int, Pose)>();
        Pose? last = null, entry = null;
        Technique? lastMove = null;
        for (int tick = 0; tick < 400; tick++)
        {
            d.Step(tick == 0 || me.InChainWindow && me.StringHit < hits ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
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
    public void Huxing_quan_2_chained_from_another_move_winds_up_on_its_feet_with_no_roll()
    {
        // Chan, 2026-12-10: 扫堂腿 1 into 虎形拳 2 showed half a roll, then the attack. The roll is hit 1's recovery now, so hit 2's
        // own wind-up never turns the body over, whatever move it comes from.
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var book = new TechniqueBook(techniques);
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, book.Find("saotang_tui_1")!);
        mine.Assign(Slot.Triangle, book.Find("huxing_quan_1")!);
        var d = new Duel(rules, mine, new Loadout(book), 0, 140);
        var me = d.One;
        Pose? last = null, entry = null;
        Technique? lastMove = null;
        int windUp = 0;
        for (int tick = 0; tick < 200; tick++)
        {
            var press = tick == 0 ? SlotInput.Press(Slot.Square)
                : me.InChainWindow && me.Technique!.Id == "saotang_tui_1" ? SlotInput.Press(Slot.Triangle) : SlotInput.None;
            d.Step(press, SlotInput.None);
            if (tick > 0 && !me.State.IsInMove()) break;
            if (!ReferenceEquals(me.Technique, lastMove)) entry = last ?? sheet.Stance;
            lastMove = me.Technique;
            last = sheet.PoseAt(me, entry);
            if (me.Technique!.Id == "huxing_quan_2" && me.State == FighterState.Startup)
            {
                windUp++;
                Assert.False(last.IsTurnedOver, $"hit 2's wind-up frame {me.MoveFrame}: turned over (a roll)");
            }
        }
        Assert.Equal(book.Find("huxing_quan_2")!.StartupFrames, windUp);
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
    public void Wuxiang_zhi_arcs_up_from_a_deep_crouch_holds_it_then_rises_onto_the_left_leg_for_hit_2()
    {
        // Chan's drawings: hit 1 sinks into a deep crouch on the left leg as the right hand arcs from low up to the front and
        // the left pulls back; after a pause, hit 2 rises onto the straight left leg, right knee raised, the left hand striking.
        var s = PlayString("wuxiang_zhi_1", 2);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        int strike1 = FirstIndex(s, 1, FighterState.Active), windUp2 = FirstIndex(s, 2, FighterState.Startup);
        int strike2 = FirstIndex(s, 2, FighterState.Active);
        for (int i = 0; i < strike2; i++)
            Assert.False(s[i].pose.SameAngles(i == 0 ? sheet.Stance : s[i - 1].pose), $"tick {i} (hit {s[i].hit} {s[i].state}): frozen");

        // Hit 1: the right hand is low in front on the last wind-up frame and rises through the hit frames (the arc).
        Assert.True(s[strike1 - 1].pose.Pitch(Joint.ArmR) <= 20, "the right hand starts its arc low");
        Assert.True(s[strike1 + 1].pose.Pitch(Joint.ArmR) > s[strike1].pose.Pitch(Joint.ArmR), "and carries on up");
        Assert.True(s[strike1].pose.Pitch(Joint.ArmL) < -30, "the left hand pulls back");
        Assert.True(s[strike1].pose.Pitch(Joint.KneeL) >= 90, "a deep crouch on the left leg");

        // Hit 2: 20 wind-up frames (SecondMoveTests pins it landing 22 after hit 1). Through the first third it stays down in
        // the crouch (the pause), then it rises, the right knee coming up, and peaks on the last wind-up frame.
        Assert.Equal(20, strike2 - windUp2);
        int pause = (20 * 35 + 99) / 100 - 1;
        for (int i = windUp2; i <= windUp2 + pause; i++)
            Assert.True(s[i].pose.Pitch(Joint.KneeL) >= 90, $"hit 2 wind-up frame {s[i].frame + 1}: rose too soon");
        Assert.True(s[strike2 - 1].pose.SameAngles(sheet.Find("wuxiang_zhi_2.windup@100")!), "hit 2 peaks on its last wind-up frame");
        var hit2 = s[strike2].pose;
        Assert.True(hit2.Pitch(Joint.LegR) >= 90 && hit2.Pitch(Joint.KneeR) >= 90, "the right knee raised");
        Assert.True(hit2.Pitch(Joint.KneeL) <= 10, "standing tall on the left leg");
        Assert.True(hit2.Pitch(Joint.ArmL) >= 90 && hit2.Pitch(Joint.ElbowL) <= 15, "the left hand struck forward");
        Assert.True(hit2.Pitch(Joint.ElbowR) >= 80, "the right hand drawn back to the chest");
    }

    [Fact]
    public void Wuxiang_zhi_hit_1_on_its_own_holds_its_crouch_then_eases_up_into_the_stance()
    {
        // Chan: not followed by hit 2, it stays in hit 1's finish a moment, then returns to the stance naturally (no pop up).
        var s = PlayString("wuxiang_zhi_1", 1);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        int first = FirstIndex(s, 1, FighterState.Recovery);
        var recovery = s.Skip(first).Select(x => x.pose).ToList();
        Assert.Equal(24, recovery.Count);
        for (int i = 0; i < recovery.Count / 2; i++)
            Assert.True(recovery[i].Pitch(Joint.KneeL) >= 90, $"recovery frame {i + 1}: still down in the crouch");
        Assert.True(recovery[recovery.Count - 1].SameAngles(sheet.Stance), "back in the stance on its last frame");
        // The rise eases off the hold: its first frames move less than its fastest, and no frame jumps.
        var steps = Enumerable.Range(recovery.Count / 2, recovery.Count / 2 - 1)
            .Select(i => Math.Abs(recovery[i + 1].Pitch(Joint.KneeL) - recovery[i].Pitch(Joint.KneeL))).ToList();
        Assert.True(steps[0] < steps.Max() && steps[steps.Count - 1] < steps.Max(), $"eases off the crouch and into the stance: {string.Join(" ", steps)}");
        Assert.True(steps.Max() <= 12, $"no jump up: {string.Join(" ", steps)}");
    }

    [Fact]
    public void Daxue_chongzhi_draws_back_holds_the_ready_pose_a_moment_then_thrusts_with_one_huge_step()
    {
        // Chan (打穴冲指, was 封穴): frames 1-3 are the wind-up into a ready pose, held a brief moment, then the strike at once:
        // the right finger thrust out and one big step, right foot forward, that the lunge carries like a dash.
        var s = PlayString("fengxue", 1);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var ready = sheet.Find("fengxue.windup@75")!;
        int strike = FirstIndex(s, 1, FighterState.Active);
        Assert.Equal(30, strike);
        int reached = s.FindIndex(x => x.pose.SameAngles(ready));
        for (int i = 1; i < reached; i++) Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"wind-up frame {i + 1}: frozen before the ready pose");
        // held still for the last 8 wind-up frames (0.13 s): reached on @75's frame (or a frame early, as the ease rounds), eased into
        Assert.InRange(strike - reached, 8, 9);
        for (int i = reached; i < strike; i++) Assert.True(s[i].pose.SameAngles(ready), $"wind-up frame {i + 1}: not holding");
        Assert.True(ready.Pitch(Joint.ElbowR) >= 120, "the right hand cocked back");
        Assert.True(ready.Pitch(Joint.ElbowL) >= 90, "the left forearm bent in front");

        var hit = s[strike].pose;
        Assert.True(hit.Pitch(Joint.ArmR) >= 90 && hit.Pitch(Joint.ElbowR) <= 10, "the right finger thrust straight out");
        Assert.True(hit.Pitch(Joint.LegR) >= 45 && hit.Pitch(Joint.LegL) <= -30, "one huge step, right foot forward");
    }

    [Fact]
    public void Luohan_quan_2_sweeps_the_straight_open_hand_round_from_the_side_as_the_waist_uncoils()
    {
        // Chan, 8 Dec 2026: not a punch but a swinging open-hand strike. At the end of the wind-up the arm reaches straight
        // out to the right with the chest coiled away (windup@90), and the waist uncoils over the last frames, carrying the
        // straight arm round onto the target (@100 halfway, then the strike), palm up all the way.
        var s = PlayString("luohan_quan_1", 4);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        int strike = FirstIndex(s, 2, FighterState.Active);
        static int Turn(Pose p) => p.Yaw(Joint.Hips) + p.Yaw(Joint.Chest);
        var wide = s[strike - 2].pose;
        var hit = s[strike].pose;
        Assert.True(Turn(hit) - Turn(wide) >= 40, $"the waist should uncoil into the strike ({Turn(wide)} to {Turn(hit)})");
        for (int i = strike - 3; i <= strike; i++)
            Assert.True(s[i].pose.Yaw(Joint.Chest) > s[i - 1].pose.Yaw(Joint.Chest), $"tick {i}: the chest should turn into the sweep");
        for (int i = strike - 2; i <= strike; i++)
        {
            var p = s[i].pose;
            Assert.True(p.Pitch(Joint.ElbowR) <= 30, $"tick {i}: the arm should stay nearly straight through the sweep ({p.Pitch(Joint.ElbowR)})");
            // Written the plain way (79,-132,-133 is the same arm as 101,48,47), so the frames between turn the short way.
            Assert.True(System.Math.Abs(p.Yaw(Joint.ArmR)) <= 90 && System.Math.Abs(p.Roll(Joint.ArmR)) <= 90,
                $"tick {i}: the arm is written the long way round ({p.Pitch(Joint.ArmR)},{p.Yaw(Joint.ArmR)},{p.Roll(Joint.ArmR)})");
            Assert.NotEqual("fist", p.Hand(Joint.HandR).Main);
        }
        var target = sheet.Find("luohan_quan_2.strike")!;
        Assert.Equal(target.Pitch(Joint.ArmR), hit.Pitch(Joint.ArmR));
        Assert.Equal(target.Yaw(Joint.ArmR), hit.Yaw(Joint.ArmR));
        Assert.Equal(target.Roll(Joint.ArmR), hit.Roll(Joint.ArmR));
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
    public void A_dash_toward_the_opponent_is_the_same_leap_turned_round_with_no_dive()
    {
        // Chan, 2026-12-10 (the 旋子): forward is the same leap, turned round to go that way; no more head-first dive.
        var forward = FlightPose(MoveInput.Full, 0);
        Assert.Equal((-90, 40 - 180), (forward.Pitch(Joint.Body), forward.Yaw(Joint.Body)));
        Assert.Equal(150, forward.Pitch(Joint.ArmR));
        var forwardLeft = FlightPose(70, -70);
        Assert.Equal((-90, 40 - 135), (forwardLeft.Pitch(Joint.Body), forwardLeft.Yaw(Joint.Body)));
        // The wind-up turns toward the way a share at a time: all the way round by its last frame, leaning as posed.
        var dash = FlashStep();
        var windUp = Sheet(DashKeys).MovePose(dash, dash.StartupFrames - 1, null, new DashWay(MoveInput.Full, 0));
        Assert.Equal((-30, 180), (windUp.Pitch(Joint.Body), System.Math.Abs(windUp.Yaw(Joint.Body))));
    }

    [Fact]
    public void Whichever_way_it_leaps_it_turns_once_in_the_air_and_spins_on_its_own_way_round_to_finish_facing_the_opponent()
    {
        // Chan, 2026-12-10: one turn in the air and about one more on the floor, the same leap whichever way it goes (any
        // rightward way mirrored, spinning the other way round), ending in the low finish (picture 28) facing the opponent.
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var dash = FlashStep();
        int s = dash.StartupFrames, a = dash.ActiveFrames;
        static int Step(int from, int to) => ((to - from) % 360 + 540) % 360 - 180;
        var back = new DashWay(-MoveInput.Full, 0);
        // The finish: the recovery's last key, which flows on into the stance.
        var recovery = sheet.KeysOf(dash, MovePhase.Recovery);
        int finish = sheet.FrameOfKey(dash, recovery[recovery.Count - 1].Pose.Name);
        var posedFinish = sheet.MovePose(dash, finish);
        int posedFloor = 0;
        foreach (var (forward, right) in new[] { (-100, 0), (-70, -70), (0, -100), (70, -70), (100, 0), (70, 70), (0, 100), (-70, 70) })
        {
            var way = new DashWay(forward, right);
            int sign = way.Mirrors ? -1 : 1, air = 0, floor = 0;
            for (int f = s; f < finish; f++)
            {
                int step = Step(sheet.MovePose(dash, f, null, way).Yaw(Joint.Body), sheet.MovePose(dash, f + 1, null, way).Yaw(Joint.Body));
                Assert.True(step * sign >= 0, $"{way}, frame {f + 2}: turns back ({step})");
                if (f < s + a - 1) air += step;
                else floor += step;
            }
            Assert.InRange(air * sign, 360, 420);                              // one turn in the air (take-off to touch-down)
            Assert.InRange(floor * sign, 270, 630);                            // about one more on the floor
            if (way.Equals(back)) posedFloor = floor;
            var end = sheet.MovePose(dash, finish, null, way);
            Assert.True(end.SameAngles(way.Mirrors ? posedFinish.Mirrored() : posedFinish), $"{way}: finishes turned");
            Assert.True(sheet.MovePose(dash, dash.TotalFrames - 1, null, way).SameAngles(sheet.Stance), $"{way}: not back in the stance");
        }
        Assert.InRange(posedFloor, 360, 540);                                  // straight back: as posed, a turn and a bit
        Assert.Equal(0, posedFinish.Yaw(Joint.Body) % 360);
    }

    [Fact]
    public void Each_key_of_a_move_is_found_on_the_frame_the_move_reaches_it()
    {
        // Hand studio (Chan, 2026-12-10): a 轻功 key is shown as the game holds the figure at that moment (in the air), so the
        // studio asks which frame of its move the key is reached on.
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var dash = FlashStep();
        int s = dash.StartupFrames, a = dash.ActiveFrames;
        Assert.Equal(s - 1, sheet.FrameOfKey(dash, "qinggong.windup@100"));
        Assert.Equal(s, sheet.FrameOfKey(dash, "qinggong.strike"));               // the first frame of the leap
        Assert.Equal(s + a - 1, sheet.FrameOfKey(dash, "qinggong.strike@100"));    // its last
        Assert.Equal(-1, sheet.FrameOfKey(dash, "zongyun_ti.strike"));             // another move's
        Assert.Equal(-1, sheet.FrameOfKey(dash, "stance"));
        // On that frame the move shows the key itself.
        int keys = 0;
        foreach (var phase in new[] { MovePhase.WindUp, MovePhase.Strike, MovePhase.Recovery })
            foreach (var k in sheet.KeysOf(dash, phase))
            {
                keys++;
                Assert.True(sheet.MovePose(dash, sheet.FrameOfKey(dash, k.Pose.Name)).SameAngles(k.Pose), k.Pose.Name);
            }
        Assert.True(keys >= 10);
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
        Assert.Equal(new DashWay(MoveInput.Full, 0), Pressed(MoveInput.None)); // no stick: a forward leap
        Assert.Equal(default, DashWay.Of(new Fighter()));
    }

    [Fact]
    public void Shunshen_shu_leaps_at_once_lies_flat_for_its_turn_lands_on_its_left_leg_and_flows_from_its_low_finish_into_the_stance()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var dash = FlashStep();
        int s = dash.StartupFrames, a = dash.ActiveFrames, r = dash.RecoveryFrames;
        // Chan, 2026-12-10: a 30-frame run-up felt too slow. It leaps at once (a wind-up as quick as the old dash's), the flight
        // is 20% shorter than that try's 18 frames (one simple turn). Chan, 2026-12-11: the finish no longer holds (the
        // recovery 30 -> 28), then the leap and the landing 40% slower, at 60% of the speed (14 -> 23, 28 -> 47), the wind-up
        // as quick as before, then the landing 30% faster again (47 -> 36), then the turn out of the landing twice as quick
        // (36 -> 32).
        Assert.True(s <= 2, $"a {s}-frame wind-up");
        Assert.Equal(23, a);
        Assert.Equal(32, r);
        static int Step(int from, int to) => ((to - from) % 360 + 540) % 360 - 180;
        var poses = new List<Pose>();
        for (int f = 0; f < dash.TotalFrames; f++) poses.Add(sheet.MovePose(dash, f));
        // Laid out flat for the middle of the flight, and down onto the left leg on its last frame: upright, the right leg
        // kicked up behind (picture 17).
        for (int f = sheet.FrameOfKey(dash, "qinggong.strike@25"); f <= sheet.FrameOfKey(dash, "qinggong.strike@75"); f++)
            Assert.InRange(poses[f].Pitch(Joint.Body), 60, 120); // laid out flat
        var landing = poses[s + a - 1];
        Assert.Equal((0, 0), (landing.Pitch(Joint.Body) % 360, landing.Roll(Joint.Body)));
        Assert.True(landing.Pitch(Joint.LegR) <= -60 && System.Math.Abs(landing.Pitch(Joint.LegL)) <= 20, "lands on the left leg");
        // It never stops from the press to the stance, turning no more than a quarter turn a frame: the finish isn't held
        // (Chan, 2026-12-11), it flows straight on into the stance, over a few frames so it doesn't snap up.
        var before = sheet.Stance;
        for (int f = 0; f < poses.Count; f++)
        {
            Assert.InRange(System.Math.Abs(Step(before.Yaw(Joint.Body), poses[f].Yaw(Joint.Body))), 0, 90);
            Assert.False(poses[f].SameAngles(before) && !poses[f].SameAngles(sheet.Stance), $"frame {f + 1}: frozen"); // settled
            before = poses[f];
        }
        var recovery = sheet.KeysOf(dash, MovePhase.Recovery);
        int finish = sheet.FrameOfKey(dash, recovery[recovery.Count - 1].Pose.Name);
        Assert.InRange(dash.TotalFrames - 1 - finish, 8, 14);
        // From the landing it spins straight on round, never stalling, until it sinks into the finish (Chan, 2026-12-11: two
        // keys just after touchdown held the turn nearly still for 8 frames, then whipped it round).
        int spunTo = sheet.FrameOfKey(dash, recovery[recovery.Count - 2].Pose.Name);
        for (int f = s + a; f <= spunTo; f++)
            Assert.True(System.Math.Abs(Step(poses[f - 1].Yaw(Joint.Body), poses[f].Yaw(Joint.Body))) >= 5, $"frame {f + 1}: the spin stalls");
        // The finish (picture 28): on its feet facing the opponent, low, the head up.
        var end = poses[finish];
        Assert.False(end.IsTurnedOver);
        Assert.Equal(0, end.Yaw(Joint.Body) % 360);
        Assert.True(end.Pitch(Joint.KneeL) >= 60 && end.Pitch(Joint.KneeR) >= 60, "the finish should be low");
        Assert.True(end.Pitch(Joint.Head) <= 0, "the head should be up");
        Assert.True(poses[^1].SameAngles(sheet.Stance));
    }

    /// <summary>One tick of a grab as the two mannequins show it.</summary>
    private sealed class GrabTick
    {
        public FighterState MeState, FoeState;
        public int HoldFrame, Strikes, FoeDownFrame, Apart;
        public HoldEnd After;
        public Pose Me = null!, Foe = null!;
    }

    /// <summary>
    /// A 擒拿 grab played with the real sheets from just outside touching distance, both fighters posed as the mannequins
    /// pose them; a 龙爪手 taps for its next strike <paramref name="tapAfter"/> frames into each window. Runs until both are
    /// done (the opponent's fall included).
    /// </summary>
    private static (List<GrabTick> ticks, PoseSheet sheet, Rules rules) PlayGrab(string id, int tapAfter = 18)
    {
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var poses = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(poses.Ok, string.Join("\n", poses.Errors));
        var sheet = poses.Sheet!;
        var book = new TechniqueBook(techniques);
        var mine = new Loadout(book);
        var move = book.Find(id)!;
        mine.Assign(Slot.Square, move);
        var d = new Duel(rules, mine, new Loadout(book), 0, rules.MinDistance + 10);
        Fighter me = d.One, foe = d.Two;
        PoseTracker shownMe = new PoseTracker(), shownFoe = new PoseTracker();
        var ticks = new List<GrabTick>();
        for (int tick = 0; tick < 400; tick++)
        {
            bool tap = tick == 0 || me.IsHolding && move.IsMultiGrab && me.HoldFrame == tapAfter - 1;
            d.Step(tap ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
            ticks.Add(new GrabTick
            {
                MeState = me.State, FoeState = foe.State, HoldFrame = me.HoldFrame, Strikes = me.GrabHitsDone,
                FoeDownFrame = foe.DownFrame, Apart = d.DistanceCm, After = me.AfterHold, Me = shownMe.Next(me, sheet), Foe = shownFoe.Next(foe, sheet),
            });
            if (tick > 0 && !me.State.IsInMove() && foe.State != FighterState.KnockedDown) break;
        }
        return (ticks, sheet, rules);
    }

    [Fact]
    public void Xiao_qinna_shou_kicks_on_the_throw_and_the_opponent_falls_from_where_the_lock_left_it()
    {
        var (ticks, sheet, rules) = PlayGrab("qinna_shou");
        int thrown = ticks.FindIndex(t => t.After == HoldEnd.Thrown);
        Assert.True(thrown > 0, "the hold ran out into the throw");
        var before = ticks[thrown - 1];
        // Chan: the kick comes straight out of the drag, no chamber; dragged out to hold_distance + hold_drag, his arm straight.
        var grab = new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques).Find("qinna_shou")!;
        Assert.InRange(before.Apart, grab.HoldDistanceCm + grab.HoldDragCm - 1, grab.HoldDistanceCm + grab.HoldDragCm + 1);
        // The last frame of the hold: chambered for the kick; the opponent up on its knee, face to the foot.
        Assert.True(before.Me.SameAngles(sheet.Find("qinna_shou.hold@100")!));
        Assert.True(before.Foe.SameAngles(sheet.Find("qinna_shou.held@100")!));
        // The throw tick: the kick is out (罗汉拳 3's, the foot up) and the opponent is knocked down.
        Assert.True(ticks[thrown].Me.SameAngles(sheet.Find("qinna_shou.throw")!));
        Assert.Equal(1000, FootLift.Of(ticks[thrown].Me, out bool right));
        Assert.True(right);
        Assert.Equal(FighterState.KnockedDown, ticks[thrown].FoeState);
        // It falls through the fall@p keys (Chan, Dec 2026), lands with the thud (land@0 on the first frame after the fall),
        // then lies face up.
        int key = (rules.DownFallFrames * 50 + 99) / 100 - 1;
        Assert.True(ticks.Single(t => t.FoeState == FighterState.KnockedDown && t.FoeDownFrame == key).Foe.SameAngles(sheet.Find("fall@50")!));
        Assert.True(ticks.Single(t => t.FoeState == FighterState.KnockedDown && t.FoeDownFrame == rules.DownFallFrames).Foe
            .SameAngles(sheet.Find("land@0")!));
        Assert.True(ticks.First(t => t.FoeState == FighterState.KnockedDown && t.FoeDownFrame >= rules.DownFallFrames + rules.DownLandFrames).Foe
            .SameAngles(sheet.Find("down")!));
        // The grabber lands its kick back into the stance by the end of the recovery.
        Assert.True(ticks.Last(t => t.MeState == FighterState.Recovery).Me.SameAngles(sheet.Stance));
    }

    [Fact]
    public void Longzhua_shou_snaps_into_each_strike_on_the_tap()
    {
        var (ticks, sheet, _) = PlayGrab("longzhua_shou");
        for (int n = 1; n <= 2; n++)
        {
            var struck = ticks.First(t => t.MeState.IsInMove() && t.Strikes == n);
            Assert.Equal(0, struck.HoldFrame);
            Assert.True(struck.Me.SameAngles(sheet.Find($"longzhua_shou.hit{n}")!), $"strike {n}");
            Assert.True(struck.Foe.SameAngles(sheet.Find($"longzhua_shou.held{n}")!), $"held {n}");
        }
        // The last strike ends the hold: straight into the recovery with the forearm swung down, the opponent pushed back.
        var last = ticks.First(t => t.After == HoldEnd.LastStrike);
        Assert.True(last.Me.SameAngles(sheet.Find("longzhua_shou.hit3")!));
        Assert.Equal(FighterState.Hitstun, last.FoeState);
        Assert.True(ticks.Last(t => t.MeState == FighterState.Recovery).Me.SameAngles(sheet.Stance));
    }

    private sealed class DefenceTick
    {
        public FighterState MeState, FoeState;
        public string? Move;
        public int Parries;
        public ParryOutcome LastParry;
        public Pose Me = null!;
    }

    /// <summary>
    /// 少林柔掌 (on L1, 罗汉拳 on □) against an opponent's 罗汉拳 thrown on tick 8 (chaining up to <paramref name="hits"/> hits),
    /// the parry pressed so each strike meets it <paramref name="aim"/> frames into its window; <paramref name="extra"/> can press
    /// something else instead and <paramref name="walk"/> hold the stick. Runs 150 ticks.
    /// </summary>
    private static (List<DefenceTick> ticks, PoseSheet sheet, Rules rules, Technique parry) PlayDefence(int aim, int hits,
        Func<int, Fighter, SlotInput?>? extra = null, Func<int, Fighter, MoveInput>? walk = null)
    {
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var book = new TechniqueBook(techniques);
        var parry = book.Find("timed_parry")!;
        var strike = book.Find("luohan_quan_1")!;
        var mine = new Loadout(book);
        mine.Assign(Slot.L1, parry);
        mine.Assign(Slot.Square, strike);
        var theirs = new Loadout(book);
        theirs.Assign(Slot.Square, strike);
        var d = new Duel(rules, mine, theirs, 0, strike.FullReachCm - 20);
        Fighter me = d.One, foe = d.Two;
        var shown = new PoseTracker();
        var ticks = new List<DefenceTick>();
        int presses = 0;
        for (int tick = 0; tick < 150; tick++)
        {
            bool foePress = tick == 8 || hits > 1 && foe.InChainWindow && foe.StringHit < hits;
            var mineIn = SlotInput.None;
            if (foe.State == FighterState.Startup && foe.Technique!.StartupFrames - foe.MoveFrame == parry.StartupFrames + aim && presses < hits)
            {
                mineIn = SlotInput.Press(Slot.L1);
                presses++;
            }
            mineIn = extra?.Invoke(tick, me) ?? mineIn;
            d.Step(mineIn, foePress ? SlotInput.Press(Slot.Square) : SlotInput.None, walk?.Invoke(tick, me) ?? MoveInput.None, MoveInput.None);
            ticks.Add(new DefenceTick { MeState = me.State, Move = me.Technique?.Id, FoeState = foe.State, Parries = me.Parries, LastParry = me.LastParry, Me = shown.Next(me, sheet) });
        }
        return (ticks, sheet, rules, parry);
    }

    private static int PlainBlockAim(Technique parry) => parry.EarlyBlockFrames + parry.PerfectParryFrames + 2;

    [Fact]
    public void Shaolin_rouzhang_swaps_its_hands_on_each_block_and_keeps_them_when_pressed_again()
    {
        // Chan: blocked, the hands swap (the legs still); pressed again meanwhile it keeps them swapped; the next block swaps them back.
        var (ticks, sheet, rules, parry) = PlayDefence(PlainBlockAim(parry: TechniquesFind("timed_parry")), 2);
        var guard = sheet.Find("timed_parry.guard")!;
        var swapped = sheet.Find("timed_parry.guard_swapped")!;
        int b1 = ticks.FindIndex(t => t.Parries == 1), b2 = ticks.FindIndex(t => t.Parries == 2);
        Assert.True(b1 > 0 && b2 > b1, "both strikes blocked");
        Assert.Equal(ParryOutcome.Parried, ticks[b1].LastParry);
        Assert.Equal(ParryOutcome.Parried, ticks[b2].LastParry);
        for (int i = b1; i < b2; i++) Assert.True(ticks[i].Me.SameAngles(swapped), $"swapped from block 1 to block 2 (tick {i}, {ticks[i].MeState})");
        Assert.Contains(ticks.Skip(b1).Take(b2 - b1), t => t.MeState == FighterState.Active); // pressed again in between
        // Block 2 swaps them back and the guard holds parry_guard_hold frames from it, then eases into the stance.
        int hold = rules.ParryGuardHold;
        for (int i = b2; i < b2 + hold; i++) Assert.True(ticks[i].Me.SameAngles(guard), $"the guard holds (+{i - b2})");
        Assert.False(ticks[b2 + hold].Me.SameAngles(guard) || ticks[b2 + hold].Me.SameAngles(sheet.Stance), "easing back");
        Assert.True(ticks[b2 + hold + parry.RecoveryFrames - 1].Me.SameAngles(sheet.Stance));
    }

    private static Technique TechniquesFind(string id) =>
        new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques).Find(id)!;

    [Fact]
    public void Shaolin_rouzhang_perfect_parry_snaps_into_its_follow_through_and_holds_it_while_they_reel()
    {
        var parry = TechniquesFind("timed_parry");
        var (ticks, sheet, rules, _) = PlayDefence(parry.EarlyBlockFrames + 1, 1);
        int p = ticks.FindIndex(t => t.Parries == 1);
        Assert.True(p > 0);
        Assert.Equal(ParryOutcome.PerfectParry, ticks[p].LastParry);
        Assert.True(ticks[p].Me.SameAngles(sheet.Find("timed_parry.parry")!), "parry 1 snaps in on the parry");
        var end = sheet.Find("timed_parry.parry@30")!;
        int stagger = rules.ParryPerfectStagger, endAt = (stagger * 30 + 99) / 100 - 1;
        for (int i = p + endAt; i < p + stagger; i++)
        {
            Assert.Equal(FighterState.Stagger, ticks[i].FoeState);
            Assert.True(ticks[i].Me.SameAngles(end), $"held while they reel (+{i - p})");
        }
        Assert.True(ticks[p + stagger + parry.RecoveryFrames - 1].Me.SameAngles(sheet.Stance), "then back into the stance");
    }

    [Fact]
    public void Any_move_or_walk_cuts_the_parry_look_short()
    {
        // Chan: tap an attack early to end the parry animation and strike (罗汉拳 snaps out as usual).
        var parry = TechniquesFind("timed_parry");
        int at = -1;
        var (ticks, sheet, _, _) = PlayDefence(parry.EarlyBlockFrames + 1, 1, extra: (tick, me) =>
        {
            if (me.Parries == 1 && at < 0) at = tick;
            return at >= 0 && tick == at + 6 ? SlotInput.Press(Slot.Square) : null;
        });
        int hit = ticks.FindIndex(t => t.MeState == FighterState.Active && t.Move == "luohan_quan_1");
        Assert.True(hit > 0 && ticks[hit].Parries == 1, "罗汉拳 came out after the parry");
        Assert.Equal(FighterState.Stagger, ticks[hit - 1].FoeState); // struck out of the follow-through while they still reeled
        Assert.True(ticks[hit].Me.SameAngles(sheet.Find("luohan_quan_1.strike")!));

        // Walking off during a block's guard hold eases straight back into the stance.
        int walkFrom = -1;
        var (walked, sheet2, rules, _) = PlayDefence(PlainBlockAim(parry), 1, walk: (tick, me) =>
        {
            if (me.Parries == 1 && walkFrom < 0) walkFrom = tick + 8;
            return walkFrom >= 0 && tick >= walkFrom ? MoveInput.WalkBack : MoveInput.None;
        });
        int b = walked.FindIndex(t => t.Parries == 1);
        Assert.True(walked[b + 7].Me.SameAngles(sheet2.Find("timed_parry.guard_swapped")!));
        Assert.False(walked[b + 9].Me.SameAngles(sheet2.Find("timed_parry.guard_swapped")!), "walking ends the hold");
        Assert.True(b + 9 < b + rules.ParryGuardHold);
        // The upper body is back in the stance (the legs step as it walks off).
        Assert.True(walked[b + 9 + parry.RecoveryFrames].Me.WithLegsOf(sheet2.Stance).SameAngles(sheet2.Stance));
    }

    [Fact]
    public void Yingqi_gong_snaps_into_its_brace_and_holds_it_while_the_button_is_held()
    {
        // Chan: the player instantly enters the pose, stays in it while blocking, and goes back to the stance on release.
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var book = new TechniqueBook(techniques);
        var guard = book.Find("yingqi_gong")!;
        var mine = new Loadout(book);
        mine.Assign(Slot.L1, guard);
        var d = new Duel(rules, mine, new Loadout(book), 0, 200);
        var shown = new PoseTracker();
        var brace = sheet.Find("yingqi_gong.strike")!;
        Assert.True(sheet.Find("yingqi_gong.windup")!.SameAngles(brace), "no wind-up of its own: straight into the brace");
        const int Held = 40;
        var poses = new List<Pose>();
        for (int tick = 0; tick < Held + guard.RecoveryFrames + 4; tick++)
        {
            var input = tick == 0 ? SlotInput.Press(Slot.L1) : tick < Held ? SlotInput.Hold(Slot.L1) : SlotInput.None;
            d.Step(input, SlotInput.None);
            poses.Add(shown.Next(d.One, sheet));
        }
        for (int i = 0; i < Held; i++) Assert.True(poses[i].SameAngles(brace), $"braced on frame {i}");
        Assert.False(poses[Held + 1].SameAngles(brace), "let go, it eases back");
        Assert.True(poses[Held + guard.RecoveryFrames].SameAngles(sheet.Stance));
    }

    private static PoseSheet RealSheet() => PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;

    private static readonly Joint[] AllJoints = (Joint[])Enum.GetValues(typeof(Joint));

    private static bool SameJoint(Pose a, Pose b, Joint j) => a.Pitch(j) == b.Pitch(j) && a.Yaw(j) == b.Yaw(j) && a.Roll(j) == b.Roll(j);

    /// <summary>The most any joint angle differs between two poses, in degrees.</summary>
    private static int Change(Pose a, Pose b) =>
        AllJoints.Max(j => Math.Max(Math.Abs(a.Pitch(j) - b.Pitch(j)), Math.Max(Math.Abs(a.Yaw(j) - b.Yaw(j)), Math.Abs(a.Roll(j) - b.Roll(j)))));

    [Fact]
    public void Foxin_fa_flows_into_the_prayer_hands_together_halfway_then_only_the_head_bows_until_the_heal()
    {
        var heal = TechniquesFind("xianliao_shu");
        var sheet = RealSheet();
        int total = heal.TotalFrames, healAt = heal.StartupFrames + heal.ActiveFrames;
        var poses = Enumerable.Range(0, total).Select(f => sheet.MovePose(heal, f)).ToList();

        // Chan: calm, like water: no snap anywhere, from the stance into the prayer and back to the stance. (10 degrees a frame at
        // most: the 起式 stance's raised left hand rises 110 degrees over the 20 recovery frames, eased.)
        var before = sheet.Stance;
        for (int f = 0; f < total; f++)
        {
            Assert.True(Change(before, poses[f]) <= 10, $"frame {f} jumps {Change(before, poses[f])} degrees");
            before = poses[f];
        }
        Assert.True(poses[total - 1].SameAngles(sheet.Stance));

        // The hands are fully together (合十) halfway through, well before the heal.
        var joined = sheet.Find("xianliao_shu.strike@40")!;
        int together = poses.FindIndex(p => p.SameAngles(joined));
        Assert.InRange(together, total / 2 - 5, total / 2);
        Assert.True(Change(poses[together - 1], joined) > 0, "still closing until then");

        // From there the body stays still and only the head bows, a little more each frame, until the heal lands.
        for (int f = together + 1; f <= healAt; f++)
        {
            foreach (var j in AllJoints)
                if (j != Joint.Head) Assert.True(SameJoint(poses[f], joined, j), $"{j} moved on frame {f}");
            Assert.True(poses[f].Pitch(Joint.Head) >= poses[f - 1].Pitch(Joint.Head), $"the head lifted on frame {f}");
        }
        Assert.True(poses[healAt - 1].Pitch(Joint.Head) - joined.Pitch(Joint.Head) >= 8, "bowed further by the heal");
    }

    [Fact]
    public void Yijinjing_plays_tu2_then_tu3_held_a_moment_then_snaps_into_tu1_as_the_buff_goes_up()
    {
        var buff = TechniquesFind("yijinjing");
        var sheet = RealSheet();
        int s = buff.StartupFrames, a = buff.ActiveFrames;
        var tu2 = sheet.Find("yijinjing.windup@100")!;
        var tu3 = sheet.Find("yijinjing.strike@70")!;
        var tu1 = sheet.Find("yijinjing.recovery@5")!;

        // 图2 (arms out to the sides) on the last wind-up frame and held one frame more: the strike key is the wind-up's last key
        // (Chan's studio save), so the arms pause one frame before they rise. Chan tested it and allowed it (2026-12-19): an
        // exception to "no frozen frames", one frame only. Then it flows on into 图3 (the ring overhead) without stopping.
        Assert.True(sheet.MovePose(buff, s - 1).SameAngles(tu2));
        Assert.True(sheet.MovePose(buff, s).SameAngles(tu2), "图2 is held exactly one frame into the channel");
        int reached = Enumerable.Range(s, a).First(f => sheet.MovePose(buff, f).SameAngles(tu3));
        for (int f = s + 1; f <= reached; f++)
            Assert.False(sheet.MovePose(buff, f).SameAngles(sheet.MovePose(buff, f - 1)), $"stopped on frame {f}");

        // 图3 held a moment, to the end of the channel.
        Assert.InRange(s + a - reached, 6, 15);
        for (int f = reached; f < s + a; f++) Assert.True(sheet.MovePose(buff, f).SameAngles(tu3), $"held on frame {f}");

        // Then 图1 snaps in on the first recovery frame, the frame the buff lands, and holds a moment before the stance.
        Assert.True(sheet.MovePose(buff, s + a).SameAngles(tu1));
        Assert.True(Change(tu3, tu1) > 45, "a snap, not a blend");
        Assert.True(sheet.MovePose(buff, s + a + 5).SameAngles(tu1));
        Assert.True(sheet.MovePose(buff, buff.TotalFrames - 1).SameAngles(sheet.Stance));
    }

    [Fact]
    public void Longzhua_shou_winds_up_low_and_steps_in_with_the_right_foot_on_strike_1()
    {
        // Chan: the wind-up flows from low (no frozen frame); left foot forward through the catch and the hold, then the right
        // foot steps forward with strike 1 and stays forward to the end.
        var (ticks, _, _) = PlayGrab("longzhua_shou");
        var windUp = ticks.Where(t => t.MeState == FighterState.Startup).Select(t => t.Me).ToList();
        for (int i = 1; i < windUp.Count; i++) Assert.False(windUp[i].SameAngles(windUp[i - 1]), $"wind-up frame {i} holds still");
        int first = ticks.FindIndex(t => t.MeState.IsInMove() && t.Strikes == 1);
        int last = ticks.FindIndex(t => t.After == HoldEnd.LastStrike);
        Assert.True(first > 0 && last > first);
        foreach (var t in ticks.Take(first).Where(t => t.MeState != FighterState.Startup))
            Assert.True(t.Me.Pitch(Joint.LegL) > t.Me.Pitch(Joint.LegR), "left foot forward before strike 1");
        foreach (var t in ticks.Skip(first).Take(last - first + 1))
            Assert.True(t.Me.Pitch(Joint.LegR) > t.Me.Pitch(Joint.LegL), "right foot forward from strike 1");
    }

    // ---------- 扫堂腿 (Chan's third 外功, Dec 2026) ----------

    /// <summary>The hips' turn from one pose to the next, the short way round (degrees, + = the right shoulder forward).</summary>
    private static int Turn(Pose from, Pose to) => ((to.Yaw(Joint.Hips) - from.Yaw(Joint.Hips)) % 360 + 540) % 360 - 180;

    /// <summary>
    /// 扫堂腿 held: pressed on tick 0 and held through the wind-up until the charge commits (let go at <paramref name="releaseAt"/>
    /// if sooner), as you do it or, with <paramref name="tell"/>, as an opponent does (flagged as charging from the first frame).
    /// One pose per tick, as the mannequin shows it (the <see cref="PoseTracker"/>).
    /// </summary>
    private static List<(Technique move, FighterState state, int frame, Pose pose)> PlayCharge(bool tell, int releaseAt = int.MaxValue)
    {
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var book = new TechniqueBook(techniques);
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, book.Find("saotang_tui_1")!);
        var d = new Duel(rules, mine, new Loadout(book), 0, 100);
        var me = d.One;
        me.ShowsChargeEarly = tell;
        var shown = new List<(Technique, FighterState, int, Pose)>();
        var tracker = new PoseTracker();
        for (int tick = 0; tick < 200; tick++)
        {
            var input = tick == 0 ? SlotInput.Press(Slot.Square)
                : tick < releaseAt && me.State == FighterState.Startup ? SlotInput.Hold(Slot.Square) : SlotInput.None;
            d.Step(input, SlotInput.None);
            if (tick > 0 && !me.State.IsInMove()) break;
            shown.Add((me.Technique!, me.State, me.MoveFrame, tracker.Next(me, sheet)));
        }
        return shown;
    }

    [Fact]
    public void Saotang_tui_1_coils_back_then_spins_the_sweep_one_full_turn_never_turning_back_after_the_strike()
    {
        var s = PlayString("saotang_tui_1", 1);
        int strike = FirstIndex(s, 1, FighterState.Active);
        for (int i = 1; i < strike; i++) Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"wind-up frame {i} holds still");
        // The crouch coils the other way first (the left shoulder forward), on the frame a held button would charge instead...
        var kick = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques.Single(t => t.Id == "saotang_tui_1");
        int crouch = s.FindIndex(x => x.frame == kick.ChargeAt);
        Assert.True(s[crouch].pose.Yaw(Joint.Hips) < -30);
        // ...then (Chan, 2nd round) it flows into the kick, turning on every frame: the strike no longer jumps round.
        for (int i = crouch + 1; i < strike; i++) Assert.True(Turn(s[i - 1].pose, s[i].pose) > 0, $"flow frame {i} turns back");
        Assert.True(Turn(s[strike - 1].pose, s[strike].pose) <= 40, $"the strike still jumps {Turn(s[strike - 1].pose, s[strike].pose)} degrees");
        // Counted from the stance the move starts from and ends in.
        var stance = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!.Stance;
        int turned = Turn(stance, s[0].pose) + Turn(s[s.Count - 1].pose, stance), back = 0;
        for (int i = 1; i < s.Count; i++)
        {
            int step = Turn(s[i - 1].pose, s[i].pose);
            turned += step;
            if (i > crouch && step < 0) back++;
        }
        Assert.Equal(0, back);
        // From the stance round to the stance: the coil back, then one full turn and the coil's worth more.
        Assert.Equal(360, turned);
    }

    [Fact]
    public void Saotang_tui_2_carries_straight_on_from_kick_1s_spin_and_turns_back_the_other_way_one_full_turn_into_the_stance()
    {
        var s = PlayString("saotang_tui_1", 2);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        int hit1 = FirstIndex(s, 1, FighterState.Active), start2 = FirstIndex(s, 2, FighterState.Startup);
        int hit2 = FirstIndex(s, 2, FighterState.Active), recovery2 = FirstIndex(s, 2, FighterState.Recovery);
        // Chan (3rd round): kick 2 starts on the frame after kick 1's spin ends facing them, straight from that pose (no moment
        // back toward the stance), and lands 27 frames after kick 1 (25 in the 3rd round, 30% sooner than 36; then kick 1's own
        // sweep got 2 frames longer).
        Assert.True(s[start2 - 1].pose.SameAngles(sheet.Find("saotang_tui_1.recovery@30")!), "kick 2 should start from kick 1's finished spin");
        Assert.Equal(27, hit2 - hit1);
        // Kick 1 spins the right shoulder forward until then; kick 2 turns back the other way (the left shoulder leading) from
        // its first frame, on every frame through its hit, and never turns back: one full turn in all, into the stance.
        for (int i = hit1 + 1; i < start2; i++) Assert.True(Turn(s[i - 1].pose, s[i].pose) > 0, $"kick 1 frame {i - hit1}");
        int turned = 0;
        for (int i = start2; i < s.Count; i++)
        {
            int step = Turn(s[i - 1].pose, s[i].pose);
            if (i <= hit2 + 3) Assert.True(step < 0, $"kick 2 frame {i - start2} turns {step}");
            else Assert.True(step <= 0, $"kick 2 frame {i - start2} turns back {step}");
            turned += step;
        }
        Assert.Equal(-360, turned + Turn(s[s.Count - 1].pose, sheet.Stance));
        // Between the two kicks the body never stops.
        for (int i = hit1 + 1; i <= hit2; i++) Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"tick {i}: stopped");
        // The right leg only goes back, from the first frame until the hit (the foot slides back and trails the turn, so it sweeps
        // round from behind), and its knee stays bent until the leg is well behind, so the body never stands up on it.
        for (int i = start2; i <= hit2; i++)
        {
            Assert.True(s[i].pose.Pitch(Joint.LegR) <= s[i - 1].pose.Pitch(Joint.LegR), $"kick 2 frame {i - start2}: the right leg swings forward");
            if (s[i].pose.Pitch(Joint.LegR) > -40) Assert.True(s[i].pose.Pitch(Joint.KneeR) >= 45, $"kick 2 frame {i - start2}: the right knee straightens under the body");
        }
        Assert.True(s[hit2].pose.Pitch(Joint.LegR) <= -60, "the leg trails out behind");
        Assert.True(s[hit2].pose.Pitch(Joint.Hips) >= 45, "bent down to its hands");
        // Chan (4th round): once the kick is done it just stands up smoothly into the stance, nothing else on the way (no seat, no
        // crossed legs, no hands doing anything of their own): from the sweep's last frame every joint heads straight for the stance.
        // Chan (2026-12-08, 3rd look): but first the sweep's momentum carries the turn on to its end, square to them, while it
        // stays low in the drop (recovery@14, then @36 on recovery frame 18), it stops a moment (@36 to @46, frames 18-23), and
        // only then does it stand up, slow off the mark, into the stance on the recovery's last frame.
        static int Off(Pose a, Pose b) => Enum.GetValues<Joint>().Sum(j => Math.Abs(a.Pitch(j) - b.Pitch(j)) + Math.Abs(a.Roll(j) - b.Roll(j))
            + Math.Abs(((a.Yaw(j) - b.Yaw(j)) % 360 + 540) % 360 - 180));
        Assert.Equal(new[] { "saotang_tui_2.recovery@14", "saotang_tui_2.recovery@36", "saotang_tui_2.recovery@46" },
            sheet.Names.Where(n => n.StartsWith("saotang_tui_2.recovery")).OrderBy(n => n).ToArray());
        var finish = s[recovery2 - 1].pose;
        Assert.True(finish.SameAngles(sheet.Find("saotang_tui_2.strike@100")!));
        int turnDone = recovery2 + 17, held = recovery2 + 22;     // recovery frames 18 and 23
        Assert.True(s[turnDone].pose.SameAngles(sheet.Find("saotang_tui_2.recovery@36")!), "the turn ends on recovery frame 18");
        Assert.True(s[held].pose.SameAngles(sheet.Find("saotang_tui_2.recovery@46")!), "the stop ends on recovery frame 23");
        // square to them: the turn is done, the stance's own way round
        Assert.Equal(sheet.Stance.Yaw(Joint.Hips), s[turnDone].pose.Yaw(Joint.Hips));
        for (int i = recovery2; i <= held; i++)
        {
            Assert.True(s[i].pose.Pitch(Joint.KneeL) >= 130, $"recovery frame {i - recovery2}: it should still be low in the drop");
            Assert.True(s[i].pose.Yaw(Joint.Hips) <= s[i - 1].pose.Yaw(Joint.Hips), $"recovery frame {i - recovery2}: the turn should carry on clockwise");
        }
        // no break in the turn: from the hit's last frames into the recovery it keeps going, at no less than its hit-frame pace
        int hitPace = Math.Abs(Turn(s[recovery2 - 3].pose, s[recovery2 - 1].pose)) / 2;
        for (int i = recovery2; i <= recovery2 + 6; i++)
            Assert.True(-Turn(s[i - 1].pose, s[i].pose) >= hitPace, $"recovery frame {i - recovery2}: the turn slows too soon");
        for (int i = turnDone + 1; i <= held; i++) Assert.True(s[i].pose.SameAngles(s[turnDone].pose), $"recovery frame {i - recovery2}: it should stop still");
        Assert.True(Off(s[held + 13].pose, s[held].pose) > 100, "after the stop it stands up");
        // The body and legs head straight for the stance; the arms and hands are Chan's own on the recovery keys (Chan
        // 2026-12-08 tunes them in the hand studio), so they aren't held to that.
        var body = new[] { Joint.Hips, Joint.Chest, Joint.Head, Joint.LegR, Joint.KneeR, Joint.LegL, Joint.KneeL, Joint.Body };
        int BodyOff(Pose a, Pose b) => body.Sum(j => Math.Abs(a.Pitch(j) - b.Pitch(j)) + Math.Abs(a.Roll(j) - b.Roll(j))
            + Math.Abs(((a.Yaw(j) - b.Yaw(j)) % 360 + 540) % 360 - 180));
        for (int i = recovery2; i < s.Count; i++)
        {
            Assert.True(BodyOff(s[i].pose, sheet.Stance) <= BodyOff(s[i - 1].pose, sheet.Stance), $"recovery frame {i - recovery2}");
            foreach (var j in body)
            {
                // Each angle stays between where the kick left it and the stance's (it never overshoots or turns aside).
                int from = finish.Pitch(j), to = sheet.Stance.Pitch(j), now = s[i].pose.Pitch(j);
                Assert.True(now >= Math.Min(from, to) && now <= Math.Max(from, to), $"recovery frame {i - recovery2}: {j} pitch {now} outside {from}..{to}");
            }
        }
    }

    [Fact]
    public void Saotang_charge_locks_in_slowly_never_frozen_then_drops_fast_and_holds_the_sweeps_finish()
    {
        // An opponent's charge (its tell from the first frame) never freezes either.
        var cpu = PlayCharge(tell: true);
        int cpuStrike = cpu.FindIndex(x => x.state == FighterState.Active);
        for (int i = 1; i < cpuStrike; i++) Assert.False(cpu[i].pose.SameAngles(cpu[i - 1].pose), $"the opponent's wind-up tick {i} holds still");
        var s = PlayCharge(tell: false);
        int charged = s.FindIndex(x => x.move.Id == "saotang_tui_c");
        int strike = s.FindIndex(x => x.move.Id == "saotang_tui_c" && x.state == FighterState.Active);
        Assert.True(charged > 0 && strike > charged);
        for (int i = 1; i < strike; i++) Assert.False(s[i].pose.SameAngles(s[i - 1].pose), $"wind-up tick {i} holds still");
        // Chan (2nd round): slow through the charge (the crouch sinking into the deeper coil), then the flow onto the hands never
        // slows to the charge's pace, and the drop to the floor (its last 3 wind-up frames) is much faster still. Turning counts:
        // the flow's last stretch mostly turns further round.
        static int Change(Pose a, Pose b) => Enum.GetValues<Joint>().Sum(j => Math.Abs(a.Pitch(j) - b.Pitch(j)) + Math.Abs(a.Roll(j) - b.Roll(j)) + Math.Abs(a.Yaw(j) - b.Yaw(j)));
        var sweep = s[charged].move;
        int chargeEnd = charged + sweep.ChargeFrames;
        int slowest = Enumerable.Range(charged + 1, sweep.ChargeFrames - 1).Max(i => Change(s[i - 1].pose, s[i].pose));
        int flow = Enumerable.Range(chargeEnd + 1, strike - chargeEnd - 1).Min(i => Change(s[i - 1].pose, s[i].pose));
        int drop = Enumerable.Range(strike - 3, 3).Min(i => Change(s[i - 1].pose, s[i].pose));
        Assert.True(flow > slowest, $"the flow after the charge ({flow} a frame at its slowest) should be faster than the charge (at most {slowest})");
        Assert.True(drop > 3 * slowest, $"the drop ({drop} a frame) should be much faster than the charge (at most {slowest})");
        // The sweep's finish is held through the first half of the recovery.
        int recovery = s.FindIndex(x => x.move.Id == "saotang_tui_c" && x.state == FighterState.Recovery);
        var finish = s[recovery - 1].pose;
        for (int i = recovery; i < recovery + 14; i++) Assert.True(s[i].pose.SameAngles(finish), $"recovery frame {i - recovery} moved");
    }

    [Fact]
    public void An_opponent_charges_just_like_you_and_letting_go_flows_into_kick_1_from_wherever_the_charge_got_to()
    {
        var tap = PlayString("saotang_tui_1", 1);
        var mine = PlayCharge(tell: false);
        var cpu = PlayCharge(tell: true);
        // Chan (2nd round): no early tell for now. The opponent's charge is yours, frame for frame, and both wind up as the tap
        // does until the crouch, where the charge starts (tick 8).
        Assert.Equal(mine.Count, cpu.Count);
        for (int i = 0; i < mine.Count; i++) Assert.True(mine[i].pose.SameAngles(cpu[i].pose), $"frame {i}: the opponent's charge looks different");
        Assert.Equal(8, mine.FindIndex(x => x.move.Id == "saotang_tui_c"));
        for (int i = 0; i < 8; i++) Assert.True(tap[i].pose.SameAngles(mine[i].pose), $"wind-up frame {i}: the charge differs from the tap before the crouch");
        // Let go 10 frames into the charge (tick 18): kick 1's flow plays on from the charge's pose, with no snap back to the
        // crouch, and its kick lands 4 frames later in the tap's strike pose.
        var released = PlayCharge(tell: false, releaseAt: 18);
        int kick = released.FindIndex(x => x.state == FighterState.Active);
        Assert.Equal("saotang_tui_1", released[kick].move.Id);
        Assert.Equal(22, kick);
        Assert.True(released[kick].pose.SameAngles(tap[FirstIndex(tap, 1, FighterState.Active)].pose));
        static int Change(Pose a, Pose b) => Enum.GetValues<Joint>().Sum(j => Math.Abs(a.Pitch(j) - b.Pitch(j)) + Math.Abs(a.Roll(j) - b.Roll(j)) + Math.Abs(a.Yaw(j) - b.Yaw(j)));
        Assert.False(released[18].pose.SameAngles(tap[8].pose), "snapped back to the crouch");
        // No frame of it jumps more than the tap's own flow from the crouch into the kick does.
        int tapFlow = Enumerable.Range(9, 4).Max(i => Change(tap[i - 1].pose, tap[i].pose));
        for (int i = 18; i <= kick; i++)
            Assert.True(Change(released[i - 1].pose, released[i].pose) <= tapFlow, $"tick {i} jumps {Change(released[i - 1].pose, released[i].pose)} (the tap's flow: at most {tapFlow})");
    }
}
