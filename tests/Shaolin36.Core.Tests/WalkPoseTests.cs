using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Walking, quick steps and the jog (look only): the walk, quick step and jog keys in poses.csv (walk and quick step keys legs
/// only, on the 起式 stance), and how the pose tracker plays them: the legs round the walk cycle right with the duel's walk,
/// one foot swinging in each half, the upper body still, easing in from the stance and back into it when it stops; with no
/// enemy about, standing at ease and jogging.
/// </summary>
public class WalkPoseTests
{
    private const string Header = "pose,joint,pitch,yaw,roll\n";

    private static readonly Joint[] AllJoints = (Joint[])Enum.GetValues(typeof(Joint));
    private static readonly Joint[] Upper = AllJoints.Where(j => Array.IndexOf(Pose.LegJoints, j) < 0).ToArray();

    private static PoseSheet RealSheet()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static Rules RealRules() => RulesWith();

    /// <summary>The game's rules with some values changed.</summary>
    private static Rules RulesWith(params (string key, string value)[] changes)
    {
        var lines = File.ReadAllLines(GameDataTests.SheetPath("rules.csv"));
        for (int i = 0; i < lines.Length; i++)
            foreach (var (key, value) in changes)
                if (lines[i].StartsWith(key + ",", StringComparison.Ordinal))
                {
                    var cells = lines[i].Split(',');
                    cells[1] = value;
                    lines[i] = string.Join(",", cells);
                }
        var r = RulesCsv.Parse(string.Join("\n", lines));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Rules!;
    }

    private static Duel NewDuel(Rules rules, int oneAt = 0, int twoAt = 400)
    {
        var book = new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
        return new Duel(rules, new Loadout(book), new Loadout(book), oneAt, twoAt);
    }

    private static bool Same(Pose a, Pose b, IEnumerable<Joint> joints) =>
        joints.All(j => a.Pitch(j) == b.Pitch(j) && a.Yaw(j) == b.Yaw(j) && a.Roll(j) == b.Roll(j));

    /// <summary>How far one leg (hip and knee) is from the stance's, summed over its angles.</summary>
    private static int LegChange(Pose p, Pose stance, bool right)
    {
        var (hip, knee) = right ? (Joint.LegR, Joint.KneeR) : (Joint.LegL, Joint.KneeL);
        return new[] { hip, knee }.Sum(j => Math.Abs(p.Pitch(j) - stance.Pitch(j)) + Math.Abs(p.Yaw(j) - stance.Yaw(j))
            + Math.Abs(p.Roll(j) - stance.Roll(j)));
    }

    // ---------- The sheet ----------

    [Fact]
    public void Walk_and_quick_step_keys_pose_the_legs_only()
    {
        var r = PoseCsv.Parse(Header + "walk.forward@0,leg_r,10,0,0\nwalk.forward@0,arm_r,10,0,0\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("pose the legs only"));
        r = PoseCsv.Parse(Header + "step.left@40,chest,5,0,0\n");
        Assert.Contains(r.Errors, e => e.Contains("pose the legs only"));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(80, true)]
    [InlineData(81, false)]
    public void A_knees_roll_is_its_foot_lift_from_0_to_80_cm(int roll, bool ok)
    {
        var r = PoseCsv.Parse(Header + $"stance,knee_r,20,0,{roll}\n");
        Assert.Equal(ok, r.Ok);
        if (!ok) Assert.Contains(r.Errors, e => e.Contains("0 to 80 cm"));
        else Assert.Equal(roll, r.Sheet!.Stance.StepLift(Joint.KneeR));
    }

    [Theory]
    [InlineData("jog@100", "@0 to @99")]
    [InlineData("jog@x", "@0 to @99")]
    [InlineData("walk.sideways@10", "a walk key goes forward")]
    [InlineData("walk.forward@100", "@0 to @99")]
    [InlineData("walk.forward", "@0 to @99")]
    [InlineData("step.up@50", "a quick step key goes forward, back, left, right")]
    [InlineData("step.left@0", "@1 to @99")]
    [InlineData("step.left@100", "the stance is always @100")]
    [InlineData("walkstart.up@50", "a walk start goes forward")]
    [InlineData("walkstart.forward@100", "@0 to @99")]
    [InlineData("walkstart.forward", "@0 to @99")]
    public void A_badly_named_walk_or_quick_step_key_is_an_error(string name, string expected)
    {
        var r = PoseCsv.Parse(Header + $"{name},leg_r,10,0,0\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var errors = r.Sheet!.Check(new List<Technique>());
        Assert.Contains(errors, e => e.Contains($"'{name}'") && e.Contains(expected));
    }

    [Fact]
    public void A_walk_cycle_needs_at_least_two_keys_every_way()
    {
        var text = Header;
        foreach (var way in PoseSheet.WalkWays) text += $"walk.{way}@0,leg_r,10,0,0\nwalk.{way}@50,leg_r,-10,0,0\n";
        var full = PoseCsv.Parse(text).Sheet!.Check(new List<Technique>());
        Assert.DoesNotContain(full, e => e.Contains("walk cycle"));

        var thin = PoseCsv.Parse(text.Replace("walk.left@50,leg_r,-10,0,0\n", "")).Sheet!.Check(new List<Technique>());
        Assert.Contains(thin, e => e.Contains("at least 2 keys each way") && e.Contains("walk.left@p"));
    }

    [Fact]
    public void A_jog_needs_at_least_two_keys_and_rest_is_a_pose_of_its_own()
    {
        var one = PoseCsv.Parse(Header + "jog@0,leg_r,10,0,0\n").Sheet!.Check(new List<Technique>());
        Assert.Contains(one, e => e.Contains("jog cycle needs at least 2 keys"));
        var sheet = PoseCsv.Parse(Header + "stance,arm_l,100,0,0\nrest,arm_l,5,0,0\njog@0,arm_r,30,0,0\njog@50,arm_r,-30,0,0\n").Sheet!;
        var errors = sheet.Check(new List<Technique>());
        Assert.DoesNotContain(errors, e => e.Contains("'rest'") || e.Contains("jog"));
        Assert.Equal(5, sheet.Rest!.Pitch(Joint.ArmL));
        Assert.True(sheet.HasJog);
        // The whole body: the jog doesn't sit on the stance (its arm is down, not the stance's 100).
        Assert.Equal(0, sheet.JogPose(250).Pitch(Joint.ArmR));
        Assert.Equal(0, sheet.JogPose(250).Pitch(Joint.ArmL));
        Assert.Equal(-30, sheet.JogPose(500).Pitch(Joint.ArmR));
        Assert.Equal(0, sheet.JogPose(750).Pitch(Joint.ArmR));
        Assert.Null(PoseCsv.Parse(Header + "stance,arm_l,100,0,0\n").Sheet!.Rest);
    }

    [Fact]
    public void Walk_keys_put_their_legs_on_the_stance_and_blend_between_neighbouring_ways()
    {
        var sheet = PoseCsv.Parse(Header + "stance,arm_l,100,0,0\nstance,leg_r,5,0,0\n"
            + string.Concat(PoseSheet.WalkWays.Select((w, i) => $"walk.{w}@0,leg_r,{i * 10},0,0\nwalk.{w}@50,leg_r,{i * 10 + 40},0,0\n"))).Sheet!;
        Assert.True(sheet.HasWalk);
        var p = sheet.WalkPose(0, 0);
        Assert.Equal(100, p.Pitch(Joint.ArmL)); // the stance's arm
        Assert.Equal(0, p.Pitch(Joint.LegR));
        Assert.Equal(20, sheet.WalkPose(0, 250).Pitch(Joint.LegR)); // halfway between @0 and @50
        Assert.Equal(20, sheet.WalkPose(0, 750).Pitch(Joint.LegR)); // halfway from @50 back round to @0
        Assert.Equal(20, sheet.WalkPose(90, 0).Pitch(Joint.LegR)); // "right" is the third way
        Assert.Equal(6, sheet.WalkPose(27, 0).Pitch(Joint.LegR)); // 27/45 of the way from forward (0) to forwardright (10)
    }

    [Fact]
    public void The_game_sheet_walks_every_way_and_quick_steps_four_ways_with_the_upper_body_in_the_stance()
    {
        var sheet = RealSheet();
        var stance = sheet.Stance;
        Assert.True(sheet.HasWalk);
        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            bool legsMove = false;
            for (int permille = 0; permille < 1000; permille += 50)
            {
                var p = sheet.WalkPose(degrees, permille);
                Assert.True(Same(p, stance, Upper), $"walking {degrees} degrees, {permille}/1000 round, moves the upper body");
                legsMove |= !Same(p, stance, Pose.LegJoints);
            }
            Assert.True(legsMove, $"walking {degrees} degrees doesn't move the legs");
        }
        foreach (var way in new[] { StepDirection.Forward, StepDirection.Back, StepDirection.Left, StepDirection.Right })
        {
            var keys = sheet.StepKeysOf(way);
            Assert.True(keys.Count >= 2, $"{way}: {keys.Count} quick step keys");
            Assert.All(keys, k => Assert.True(Same(k.Pose, stance, Upper), $"{way}@{k.Percent} moves the upper body"));
        }
    }

    // ---------- Playing them ----------

    [Fact]
    public void The_game_sheet_has_a_jog_that_lands_on_each_foot_in_turn_and_a_rest()
    {
        var sheet = RealSheet();
        Assert.True(sheet.HasJog);
        Assert.NotNull(sheet.Rest);
        // The left foot lands at 0 (the right is up, swinging), the right at 50.
        Assert.Equal(0, sheet.JogPose(0).StepLift(Joint.KneeL));
        Assert.True(sheet.JogPose(0).StepLift(Joint.KneeR) > 0);
        Assert.Equal(0, sheet.JogPose(500).StepLift(Joint.KneeR));
        Assert.True(sheet.JogPose(500).StepLift(Joint.KneeL) > 0);
        // The arms swing against the legs: the right forward as the left foot lands, the left forward half a cycle on.
        Assert.True(sheet.JogPose(0).Pitch(Joint.ArmR) > sheet.JogPose(0).Pitch(Joint.ArmL));
        Assert.True(sheet.JogPose(500).Pitch(Joint.ArmL) > sheet.JogPose(500).Pitch(Joint.ArmR));
    }

    [Fact]
    public void The_generated_walk_and_jog_keys_were_made_for_the_rules_step_and_stride()
    {
        // The feet stay planted only if the keys were made for the distance the body moves. The fight walk, the jog and the run
        // come from Mixamo clips (Chan, 2026-12-14) whose strides are walk_stride, walk_back_stride, walk_right_stride, walk_left_stride, jog_stride
        // and run_stride: rerun scripts/mixamo_keys.py block game/data/poses.csv --write after changing any (it checks the walk's
        // against its clips).
        var rules = RealRules();
        var text = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
        foreach (var (key, value) in new[] { ("walk_stride", rules.WalkStride), ("walk_back_stride", rules.WalkBackStride),
            ("walk_right_stride", rules.WalkRightStride), ("walk_left_stride", rules.WalkLeftStride) })
            Assert.True(text.Contains($"({key}, {value} cm)"), $"the walk keys weren't made for {key} {value}: rerun mixamo_keys.py block --write");
        Assert.True(text.Contains($"(jog_stride, {rules.JogStride} cm)"),
            $"the jog keys weren't made for jog_stride {rules.JogStride}: rerun mixamo_keys.py block --write");
        Assert.True(text.Contains($"(run_stride, {rules.RunStride} cm)"),
            $"the run keys weren't made for run_stride {rules.RunStride}: rerun mixamo_keys.py block --write");
    }

    [Theory]
    [InlineData("forward")]
    [InlineData("back")]
    [InlineData("left")]
    [InlineData("right")]
    public void Walking_plays_the_keys_round_with_the_body_one_foot_swinging_in_each_half_and_the_upper_body_still(string way)
    {
        var rules = RealRules();
        Assert.True(rules.WalkStride > 0, "the game walks with its legs");
        var sheet = RealSheet();
        var stance = sheet.Stance;
        // Two long strides (the Standing Walk's 220 cm forward) need room on the 980 cm floor: forward from one edge, back toward it.
        var duel = way == "forward" ? NewDuel(rules, -450, 450) : way == "back" ? NewDuel(rules, 100, 400) : NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        var stick = Stick(way);
        int degrees = way == "forward" ? 0 : way == "right" ? 90 : way == "back" ? 180 : 270;
        int stride = way == "forward" ? rules.WalkStride : way == "back" ? rules.WalkBackStride
            : way == "right" ? rules.WalkRightStride : rules.WalkLeftStride;
        duel.Step(SlotInput.None, SlotInput.None);
        Assert.True(tracker.Next(me, sheet).SameAngles(stance), "standing still: the stance");

        // Two cycles: the first eases in from the stance; through the second, the foot it started on swings in the first half
        // and the other in the second (Chan: the body moves only as the legs do).
        int ticks = 2 * stride * Sim.TicksPerSecond / rules.FightWalkSpeed;
        bool lead = sheet.WalkLeadsRight(degrees);
        var lifts = new int[2, 2]; // [half of the cycle, the first foot 0 / the other 1]: the most it lifted
        double walked = 0;
        var last = stance;
        int still = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            var at = me.Position;
            duel.Step(SlotInput.None, SlotInput.None, stick, MoveInput.None);
            double moved = Math.Sqrt((me.Position - at).LengthSquared) / FloorPoint.UnitsPerCm;
            walked += moved;
            var p = tracker.Next(me, sheet);
            Assert.True(moved > 0, $"tick {tick}: the body should move while it walks");
            Assert.True(Same(p, stance, Upper), $"tick {tick}: walking moved the upper body");
            // The legs show the fighter's cycle from where the walk starts that way (walkstart).
            Assert.Equal((me.WalkStepPermille + sheet.WalkStartPermille(degrees)) % 1000, tracker.WalkPermille);
            Assert.Equal(lead, tracker.RightLeads);
            // (Whole degrees: a slow stretch can round to the same angles for a frame or two, but never longer.)
            still = Same(p, last, Pose.LegJoints) ? still + 1 : 0;
            Assert.True(still < 3, $"tick {tick}: the legs froze");
            if (tick >= PoseTracker.WalkEaseFrames) Assert.False(Same(p, stance, Pose.LegJoints), $"tick {tick}: the legs stand in the stance");
            if (walked > stride + 2)
            {
                int half = tracker.WalkPermille < 500 ? 0 : 1;
                lifts[half, 0] = Math.Max(lifts[half, 0], p.StepLift(lead ? Joint.KneeR : Joint.KneeL));
                lifts[half, 1] = Math.Max(lifts[half, 1], p.StepLift(lead ? Joint.KneeL : Joint.KneeR));
            }
            last = p;
        }
        Assert.True(lifts[0, 0] > lifts[1, 0], $"the first foot swings in the first half ({lifts[0, 0]} cm up, {lifts[1, 0]} in the second)");
        Assert.True(lifts[1, 1] > lifts[0, 1], $"the other in the second ({lifts[1, 1]} cm up, {lifts[0, 1]} in the first)");
        Assert.InRange(walked, ticks * rules.FightWalkSpeed / (double)Sim.TicksPerSecond - 1.5, ticks * rules.FightWalkSpeed / (double)Sim.TicksPerSecond + 1.5);
    }

    [Fact]
    public void A_walk_way_keyed_on_the_other_foot_plays_half_a_cycle_on_and_each_way_says_which_foot_it_starts_on()
    {
        // Every way starts on the left (its knee lifts in the first half) but "right", which starts on the right.
        var text = Header;
        foreach (var way in PoseSheet.WalkWays)
        {
            string first = way == "right" ? "r" : "l", other = way == "right" ? "l" : "r";
            text += $"walk.{way}@0,leg_r,0,0,0\nwalk.{way}@25,knee_{first},10,0,6\nwalk.{way}@50,leg_r,40,0,0\nwalk.{way}@75,knee_{other},10,0,6\n";
        }
        var sheet = PoseCsv.Parse(text).Sheet!;
        Assert.True(sheet.WalkLeadsRight(90));
        Assert.True(sheet.WalkLeadsRight(80)); // nearest "right"
        Assert.False(sheet.WalkLeadsRight(0));
        Assert.False(sheet.WalkLeadsRight(120)); // nearest "backright"
        Assert.True(sheet.WalkPose(90, 100, rightLeads: true).SameAngles(sheet.WalkPose(90, 100)));
        Assert.True(sheet.WalkPose(90, 100, rightLeads: false).SameAngles(sheet.WalkPose(90, 600)), "half a cycle on");
        Assert.True(sheet.WalkPose(0, 100, rightLeads: false).SameAngles(sheet.WalkPose(0, 100)));
        Assert.True(sheet.WalkPose(0, 700, rightLeads: true).SameAngles(sheet.WalkPose(0, 200)), "half a cycle on, round");
    }

    [Fact]
    public void A_fresh_walk_starts_round_its_cycle_where_the_sheet_says_that_way_and_again_after_letting_go()
    {
        // Chan (2026-12-14): the body moves only as the legs do. Easing out of the stance into the walk carries the planted foot
        // from its stance spot to the walk's, so each way starts where they're nearest (walkstart.<way>@p).
        var text = Header;
        foreach (var way in PoseSheet.WalkWays)
            text += $"walk.{way}@0,leg_r,0,0,0\nwalk.{way}@25,knee_l,10,0,6\nwalk.{way}@50,leg_r,40,0,0\nwalk.{way}@75,knee_r,10,0,6\n";
        text += "walkstart.forward@30,leg_r,12,0,0\nwalkstart.right@70,leg_r,28,0,0\n";
        var parsed = PoseCsv.Parse(text);
        Assert.True(parsed.Ok, string.Join("\n", parsed.Errors));
        var sheet = parsed.Sheet!;
        Assert.DoesNotContain(sheet.Check(new List<Technique>()), e => e.Contains("walkstart"));
        Assert.Equal(300, sheet.WalkStartPermille(0));
        Assert.Equal(300, sheet.WalkStartPermille(20)); // nearest forward
        Assert.Equal(700, sheet.WalkStartPermille(90));
        Assert.Equal(0, sheet.WalkStartPermille(180)); // none: from the top

        var rules = RealRules();
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        for (int round = 0; round < 2; round++)
        {
            duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
            tracker.Next(me, sheet);
            Assert.InRange(tracker.WalkPermille, 300, 320);
            Assert.Equal((me.WalkStepPermille + 300) % 1000, tracker.WalkPermille);
            for (int tick = 0; tick < 30; tick++)
            {
                duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
                tracker.Next(me, sheet);
            }
            for (int tick = 0; tick < 20; tick++)
            {
                duel.Step(SlotInput.None, SlotInput.None);
                tracker.Next(me, sheet);
            }
        }
    }

    [Fact]
    public void Every_way_of_the_games_walk_starts_with_a_planted_foot_near_the_stances()
    {
        // The generator (mixamo_keys.py block) finds each way's start by the feet; here: each way has one, and the walk keys
        // there have a foot down (its knee's lift 1 cm at most: a heel rolling up is still on the floor, as the generator counts).
        var sheet = RealSheet();
        foreach (var way in PoseSheet.WalkWays)
        {
            int degrees = Array.IndexOf(PoseSheet.WalkWays, way) * 45;
            var text = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
            Assert.True(text.Contains($"\nwalkstart.{way}@"), $"no walkstart.{way}: rerun mixamo_keys.py block --write");
            var p = sheet.WalkPose(degrees, sheet.WalkStartPermille(degrees), sheet.WalkLeadsRight(degrees));
            Assert.True(p.StepLift(Joint.KneeR) <= 1 || p.StepLift(Joint.KneeL) <= 1, $"{way}: no foot down where it starts");
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(35)]
    [InlineData(50)]
    public void Letting_go_mid_step_stops_the_body_and_the_legs_step_back_into_the_stance_one_foot_then_the_other(int walked)
    {
        // Chan (2026-12-14): the body moves only as the legs do. Let go mid-stride, the body stops at once; the feet, a long
        // stride apart, don't slide back: one steps into its place (lifted), then the other.
        var rules = RealRules();
        var sheet = RealSheet();
        var stance = sheet.Stance;
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        Pose letGo = stance;
        for (int tick = 0; tick < walked; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
            letGo = tracker.Next(me, sheet);
        }
        Assert.False(letGo.SameAngles(stance), "mid-step");
        int settled = -1, half = PoseTracker.WalkSettleFrames / 2, lifted = 0;
        for (int tick = 0; tick < 30; tick++)
        {
            var at = me.Position;
            duel.Step(SlotInput.None, SlotInput.None);
            Assert.Equal(at, me.Position);
            Assert.Equal(-1, me.WalkStepPermille);
            var p = tracker.Next(me, sheet);
            Assert.True(Same(p, stance, Upper));
            // One leg at a time: through the first half one keeps the angles it let go in; through the second, the other is home.
            bool rightStill = Same(p, letGo, new[] { Joint.LegR, Joint.KneeR }), leftStill = Same(p, letGo, new[] { Joint.LegL, Joint.KneeL });
            bool rightHome = Same(p, stance, new[] { Joint.LegR, Joint.KneeR }), leftHome = Same(p, stance, new[] { Joint.LegL, Joint.KneeL });
            if (tick < half - 1) Assert.True(rightStill || leftStill, $"tick {tick}: both legs move at once");
            if (tick >= half && tick < PoseTracker.WalkSettleFrames - 1) Assert.True(rightHome || leftHome, $"tick {tick}: both legs move at once");
            lifted = Math.Max(lifted, Math.Max(p.StepLift(Joint.KneeR), p.StepLift(Joint.KneeL)));
            if (p.SameAngles(stance)) { if (settled < 0) settled = tick; }
            else Assert.True(settled < 0, $"tick {tick}: left the stance again after settling");
        }
        Assert.InRange(settled, PoseTracker.WalkSettleFrames - 2, PoseTracker.WalkSettleFrames);
        Assert.True(lifted > 0, "a foot lifts stepping back");
        Assert.False(tracker.Settling);
    }

    [Fact]
    public void Walking_again_while_stepping_back_eases_into_the_walk_from_where_the_legs_are()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        for (int tick = 0; tick < 30; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
            tracker.Next(me, sheet);
        }
        Pose last = sheet.Stance;
        for (int tick = 0; tick < 4; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None);
            last = tracker.Next(me, sheet);
        }
        Assert.True(tracker.Settling);
        duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
        var next = tracker.Next(me, sheet);
        Assert.False(tracker.Settling);
        // A frame on: near where it was (the first frame of the ease is 7% of the way to the walk), not snapped to the stance.
        foreach (var j in Pose.LegJoints)
            Assert.True(Math.Abs(next.Pitch(j) - last.Pitch(j)) <= 8, $"{j} jumped from {last.Pitch(j)} to {next.Pitch(j)}");
    }

    [Fact]
    public void A_steady_walk_keeps_the_legs_in_the_stance()
    {
        var rules = RulesWith(("walk_stride", "0"));
        var sheet = RealSheet();
        var duel = NewDuel(rules);
        var tracker = new PoseTracker();
        for (int tick = 0; tick < 20; tick++)
        {
            var at = duel.One.Position;
            duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
            Assert.Equal(rules.WalkSpeed, (int)Math.Round((duel.One.Position - at).Length / FloorPoint.UnitsPerCm * Sim.TicksPerSecond));
            Assert.True(tracker.Next(duel.One, sheet).SameAngles(sheet.Stance));
        }
    }

    [Fact]
    public void With_no_enemy_about_it_stands_at_ease_jogs_and_takes_its_stance_again_when_one_comes()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var stance = sheet.Stance;
        var rest = sheet.Rest!;
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker { JogStrideCm = rules.JogStride };
        duel.Roaming = true;
        Assert.True(me.AtEase);

        // Standing: eases out of the stance into standing at ease, every frame moving, then holds it.
        var last = tracker.Next(me, sheet);
        for (int tick = 1; tick < PoseTracker.RestEaseFrames + 5; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None);
            var p = tracker.Next(me, sheet);
            if (tick < PoseTracker.RestEaseFrames) Assert.False(p.SameAngles(last), $"tick {tick}: easing into rest froze");
            else Assert.True(p.SameAngles(rest), $"tick {tick}: should stand at ease");
            last = p;
        }

        // Moving: a jog, the whole body (the arms swing), moved on by the distance covered, at walk_speed.
        double covered = 0;
        int armsMoved = 0, still = 0;
        for (int tick = 0; tick < Sim.TicksPerSecond; tick++)
        {
            var at = me.Position;
            duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
            covered += (me.Position - at).Length / FloorPoint.UnitsPerCm;
            var p = tracker.Next(me, sheet);
            if (p.Pitch(Joint.ArmR) != last.Pitch(Joint.ArmR)) armsMoved++;
            still = p.SameAngles(last) ? still + 1 : 0;
            Assert.True(still < 2, $"tick {tick}: the jog froze");
            last = p;
        }
        Assert.InRange(covered, rules.WalkSpeed - 2, rules.WalkSpeed + 2);
        Assert.Equal(PoseTracker.JogEaseFrames, tracker.JogIn);
        Assert.True(armsMoved > Sim.TicksPerSecond / 2, $"the arms swung on only {armsMoved} frames");
        int expected = (int)(covered * 1000 / rules.JogStride % 1000);
        int off = Math.Abs(tracker.JogPermille - expected);
        Assert.True(Math.Min(off, 1000 - off) <= 15, $"jog {tracker.JogPermille}/1000 round after {covered:0} cm; expected {expected}");
        // Its footsteps' clock (Chan's jog_steps): the steps jogged in thousandths, a foot landing on each whole one.
        Assert.InRange(tracker.JogSteps, (long)(covered * 2000 / rules.JogStride) - 30, (long)(covered * 2000 / rules.JogStride) + 30);
        Assert.Equal(-1, tracker.RunSteps);

        // Stopping: back to standing at ease.
        for (int tick = 0; tick < PoseTracker.JogEaseFrames + 2; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None);
            last = tracker.Next(me, sheet);
        }
        Assert.True(last.SameAngles(rest), "stopped: standing at ease");

        // An enemy: into the stance over RestEaseFrames.
        duel.Roaming = false;
        for (int tick = 0; tick < PoseTracker.RestEaseFrames; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None);
            var p = tracker.Next(me, sheet);
            Assert.Equal(tick == PoseTracker.RestEaseFrames - 1, p.SameAngles(stance));
        }
    }

    private static MoveInput Stick(string way) => way switch
    {
        "forward" => MoveInput.WalkForward,
        "back" => MoveInput.WalkBack,
        "left" => MoveInput.WalkLeft,
        _ => new MoveInput(0, MoveInput.Full),
    };

    [Theory]
    [InlineData(StepDirection.Forward, false)]
    [InlineData(StepDirection.Back, true)]
    [InlineData(StepDirection.Left, false)]
    [InlineData(StepDirection.Right, true)]
    public void A_quick_step_steps_with_the_foot_on_its_side_first_and_ends_in_the_stance(StepDirection way, bool rightLeads)
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var stance = sheet.Stance;
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        var poses = new List<Pose>();
        for (int tick = 0; tick < 40; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None, tick == 0 ? MoveInput.Step(way) : MoveInput.None, MoveInput.None);
            var p = tracker.Next(me, sheet);
            if (me.State == FighterState.QuickStep) poses.Add(p);
            else if (poses.Count > 0)
            {
                Assert.True(p.SameAngles(stance), "back in the stance as the step ends");
                break;
            }
        }
        Assert.Equal(me.QuickStepRules!.TotalFrames, poses.Count);
        Assert.All(poses, p => Assert.True(Same(p, stance, Upper), "a quick step moves the upper body"));
        for (int i = 1; i < poses.Count; i++)
            Assert.False(poses[i].SameAngles(poses[i - 1]), $"frame {i} of the {way} step froze");
        // The foot on the side it steps to goes first: on its first key it is off the floor and the other still planted.
        var (lead, other) = rightLeads ? (Joint.KneeR, Joint.KneeL) : (Joint.KneeL, Joint.KneeR);
        Assert.True(poses[1].StepLift(lead) > 0, $"{way}: the {(rightLeads ? "right" : "left")} foot should lift first");
        Assert.Equal(0, poses[1].StepLift(other));
        Assert.True(LegChange(poses[1], stance, rightLeads) > 0 && LegChange(poses[1], stance, !rightLeads) > 0,
            "both legs move under the body as it slides");
        // And the body sinks: the widest frame bends both knees more than the stance does.
        int deepest = poses.Max(p => p.Pitch(Joint.KneeR) + p.Pitch(Joint.KneeL));
        Assert.True(deepest > stance.Pitch(Joint.KneeR) + stance.Pitch(Joint.KneeL) + 10, $"{way}: the step doesn't sink");
    }
}
