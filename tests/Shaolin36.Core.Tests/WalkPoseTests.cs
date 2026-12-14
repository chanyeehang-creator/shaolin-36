using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Walking, quick steps and the jog (look only): the walk, quick step and jog keys in poses.csv (walk and quick step keys legs
/// only, on the 起式 stance), and how the pose tracker plays them: the legs right with the duel's steps, the foot on the side it
/// walks to first, the stance through the pause, the upper body still, and back into the stance when it stops; with no enemy
/// about, standing at ease and jogging.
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

    private static Duel NewDuel(Rules rules)
    {
        var book = new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
        return new Duel(rules, new Loadout(book), new Loadout(book), 0, 400);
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
        // The feet stay planted only if the keys were solved for the distance the body moves: change walk_step_distance in
        // rules.csv, then rerun .claude/skills/pose-from-reference/scripts/locomotion_keys.py --write. The jog and the run come
        // from Mixamo clips (Chan, 2026-12-14) whose strides are jog_stride and run_stride: rerun scripts/mixamo_keys.py block
        // game/data/poses.csv --write after changing either (or pick other clips).
        var rules = RealRules();
        var text = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
        Assert.True(text.Contains($"walk_step_distance ({rules.WalkStepDistance} cm;"),
            $"the walk keys weren't made for walk_step_distance {rules.WalkStepDistance}: rerun locomotion_keys.py --write");
        Assert.True(text.Contains($"(jog_stride, {rules.JogStride} cm)"),
            $"the jog keys weren't made for jog_stride {rules.JogStride}: rerun mixamo_keys.py block --write");
        Assert.True(text.Contains($"(run_stride, {rules.RunStride} cm)"),
            $"the run keys weren't made for run_stride {rules.RunStride}: rerun mixamo_keys.py block --write");
    }

    [Theory]
    [InlineData("forward", false)]
    [InlineData("left", false)]
    [InlineData("back", true)]
    [InlineData("right", true)]
    public void Walking_steps_with_the_foot_on_that_side_then_follows_with_the_other_right_with_the_body_then_stands_in_the_stance(string way, bool rightLeads)
    {
        var rules = RealRules();
        Assert.True(rules.WalkStepDistance > 0, "the game walks in steps");
        var sheet = RealSheet();
        var stance = sheet.Stance;
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        var stick = Stick(way);
        duel.Step(SlotInput.None, SlotInput.None);
        Assert.True(tracker.Next(me, sheet).SameAngles(stance), "standing still: the stance");

        // One step and follow, then the pause. Chan: the foot on the side it walks to steps out, then the other closes in,
        // and the body moves only while they do.
        int moving = 2 * rules.WalkStepFrames, cycle = moving + rules.WalkStepPause;
        var lifts = new int[2, 2]; // [half of the step and follow, lead foot 0 / other 1]: the most it lifted
        double walked = 0; // along its path: walking to the side circles the opponent
        var last = stance;
        int still = 0;
        for (int tick = 0; tick < cycle; tick++)
        {
            var at = me.Position;
            duel.Step(SlotInput.None, SlotInput.None, stick, MoveInput.None);
            double moved = Math.Sqrt((me.Position - at).LengthSquared) / FloorPoint.UnitsPerCm;
            walked += moved;
            var p = tracker.Next(me, sheet);
            Assert.True(Same(p, stance, Upper), $"tick {tick}: walking moved the upper body");
            if (tick < moving)
            {
                Assert.True(moved > 0, $"tick {tick}: the body should move while a foot does");
                if (me.WalkStepPermille < 1000) Assert.Equal(me.WalkStepPermille, tracker.WalkPermille);
                else Assert.True(p.SameAngles(stance), "the follow ends in the stance");
                Assert.Equal(rightLeads, tracker.RightLeads);
                // (Whole degrees: a slow stretch can round to the same angles for a frame, but never longer.)
                still = Same(p, last, Pose.LegJoints) ? still + 1 : 0;
                Assert.True(still < 2, $"tick {tick}: the legs froze");
                int half = me.WalkStepPermille < 500 ? 0 : 1;
                lifts[half, 0] = Math.Max(lifts[half, 0], p.StepLift(rightLeads ? Joint.KneeR : Joint.KneeL));
                lifts[half, 1] = Math.Max(lifts[half, 1], p.StepLift(rightLeads ? Joint.KneeL : Joint.KneeR));
            }
            else
            {
                Assert.True(moved == 0, $"tick {tick}: the body moved {moved:0.0} cm in the pause");
                Assert.True(p.SameAngles(stance), $"tick {tick}: the pause should stand in the stance");
            }
            last = p;
        }
        Assert.True(lifts[0, 0] > 0, "the foot on the side it walks to steps first");
        Assert.Equal(0, lifts[0, 1]);
        Assert.True(lifts[1, 1] > 0, "then the other follows it");
        Assert.Equal(0, lifts[1, 0]);
        Assert.InRange(walked, rules.WalkStepDistance - 1.5, rules.WalkStepDistance + 1.5);

        // And again: the next step starts from the stance on the next tick.
        duel.Step(SlotInput.None, SlotInput.None, stick, MoveInput.None);
        tracker.Next(me, sheet);
        Assert.InRange(me.WalkStepPermille, 1, 100);
    }

    [Fact]
    public void Letting_go_mid_step_stops_the_body_and_the_legs_settle_into_the_stance()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var stance = sheet.Stance;
        var duel = NewDuel(rules);
        var me = duel.One;
        var tracker = new PoseTracker();
        for (int tick = 0; tick < rules.WalkStepFrames / 2; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None, MoveInput.WalkForward, MoveInput.None);
            tracker.Next(me, sheet);
        }
        Assert.False(tracker.Next(me, sheet).SameAngles(stance), "mid-step");
        int settled = -1;
        for (int tick = 0; tick < 30; tick++)
        {
            var at = me.Position;
            duel.Step(SlotInput.None, SlotInput.None);
            Assert.Equal(at, me.Position);
            Assert.Equal(-1, me.WalkStepPermille);
            var p = tracker.Next(me, sheet);
            Assert.True(Same(p, stance, Upper));
            if (p.SameAngles(stance)) { if (settled < 0) settled = tick; }
            else Assert.True(settled < 0, $"tick {tick}: left the stance again after settling");
        }
        Assert.InRange(settled, PoseTracker.WalkEaseFrames - 2, PoseTracker.WalkEaseFrames + 1);
    }

    [Fact]
    public void A_steady_walk_keeps_the_legs_in_the_stance()
    {
        var rules = RulesWith(("walk_step_distance", "0"));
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
