using Shaolin36.Core.Poses;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Running (Chan, Dec 2026): double-tap a direction and keep the second press held; once the quick step's slide is over the
/// fighter runs (its recovery skipped), facing the way it goes, steered any way the stick is held, paying run_stamina a second.
/// Let go and it brakes (run_stop_slide frames sliding, slowing evenly), settles and turns back to face the opponent by the
/// stop's last frame (run_stop_frames). Any move or step starts straight out of it. Only fighters given it (the player) run.
/// </summary>
public class RunningTests
{
    private static readonly SlotInput None = SlotInput.None;
    private static readonly SlotInput Square = SlotInput.Press(Slot.Square);

    private static readonly Technique Jab = Make.Move("jab", startup: 10, active: 3, recovery: 12, window: 0, perfect: 0,
        stamina: 0, damage: 5, hitstun: 20, reach: 120, hitAngle: 60);

    /// <summary>The sheet's quick step and run: 70 cm over 8 frames then 6 recovery; 660 cm/s, 10 stamina a second.</summary>
    private static Rules RulesWith(params (string key, string value)[] extra)
    {
        var all = new List<(string, string)>
        {
            ("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("hp_max", "1000"), ("stamina_max", "100"),
            ("stamina_regen_delay", "0"), ("min_distance", "80"), ("start_distance", "300"), ("arena_width", "5000"),
            ("knockback_frames", "8"), ("quick_step_distance", "70"), ("quick_step_frames", "8"),
            ("quick_step_recovery", "6"), ("quick_step_stamina", "6"), ("quick_step_tap_window", "14"),
            ("quick_step_side_distance", "90"),
            ("run_speed", "660"), ("run_stamina", "10"), ("run_stop_frames", "30"), ("run_stop_slide", "18"), ("run_turn", "12"),
        };
        all.AddRange(extra);
        var r = RulesCsv.Parse(Make.RulesText(all.ToArray()));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Rules!;
    }

    private static Loadout Holding(Technique t)
    {
        var l = new Loadout(new TechniqueBook(new[] { t }));
        l.Assign(Slot.Square, t);
        return l;
    }

    private static Duel NewDuel(Rules? rules = null, bool runs = true)
    {
        var d = new Duel(rules ?? RulesWith(), Holding(Jab), Holding(Jab), 0, 300);
        d.One.CanRun = runs;
        return d;
    }

    private static MoveInput Hold(StepDirection d) => d switch
    {
        StepDirection.Forward => MoveInput.WalkForward,
        StepDirection.Back => MoveInput.WalkBack,
        StepDirection.Left => MoveInput.WalkLeft,
        _ => MoveInput.WalkRight,
    };

    /// <summary>The second tap of a double tap, held: a quick step this tick with the direction held on.</summary>
    private static MoveInput StepHeld(StepDirection d) => Hold(d).WithQuickStep(d);

    /// <summary>Double-taps <paramref name="d"/> and keeps holding it for <paramref name="ticks"/> ticks in all.</summary>
    private static void StepAndHold(Duel duel, StepDirection d, int ticks)
    {
        duel.Step(None, None, StepHeld(d), MoveInput.None);
        for (int i = 1; i < ticks; i++) duel.Step(None, None, Hold(d), MoveInput.None);
    }

    private static double Cm(FloorPoint a, FloorPoint b) => (a - b).Length / FloorPoint.UnitsPerCm;

    [Fact]
    public void A_quick_step_held_on_runs_once_its_slide_is_over_skipping_its_recovery()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 8);
        Assert.Equal(FighterState.QuickStep, duel.One.State);
        Assert.False(duel.One.IsRunning);
        duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
        Assert.True(duel.One.IsRunning);
        Assert.Equal(FighterState.Idle, duel.One.State);
    }

    [Fact]
    public void Let_go_before_the_slide_is_over_and_it_is_only_a_quick_step()
    {
        var duel = NewDuel();
        duel.Step(None, None, StepHeld(StepDirection.Back), MoveInput.None);
        for (int i = 0; i < 20; i++) duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.False(duel.One.IsRunning);
        Assert.False(duel.One.IsStoppingRun);
    }

    [Fact]
    public void Only_a_fighter_given_running_runs()
    {
        var duel = NewDuel(runs: false);
        StepAndHold(duel, StepDirection.Back, 30);
        Assert.False(duel.One.IsRunning);
    }

    [Fact]
    public void Running_goes_at_run_speed_facing_the_way_it_runs()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 9);
        Assert.True(duel.One.IsRunning);
        var before = duel.One.Position;
        for (int i = 0; i < 60; i++) duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
        Assert.InRange(Cm(duel.One.Position, before), 655, 665); // one second at 660 cm/s
        // Running away from the opponent faces away from them.
        var toOpponent = duel.Two.Position - duel.One.Position;
        Assert.True(FloorPoint.Dot(duel.One.Facing, toOpponent) < 0);
    }

    [Fact]
    public void The_run_turns_toward_the_stick_at_most_run_turn_degrees_a_frame()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 9);
        var way0 = duel.One.RunWay;
        duel.Step(None, None, MoveInput.WalkForward, MoveInput.None); // the other way round
        var way1 = duel.One.RunWay;
        double turned = System.Math.Abs(System.Math.Atan2(way0.X * (double)way1.Z - way0.Z * (double)way1.X, FloorPoint.Dot(way0, way1))) * 180 / System.Math.PI;
        Assert.InRange(turned, 11.5, 12.5);
        Assert.True(duel.One.IsRunning);
    }

    [Fact]
    public void Running_costs_run_stamina_a_second_and_stops_when_it_runs_out()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 9);
        int before = duel.One.Stamina;
        for (int i = 0; i < 60; i++) duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
        Assert.Equal(before - 10, duel.One.Stamina);
        // Run on until it is gone: it brakes and is exhausted.
        for (int i = 0; i < 60 * 10 && duel.One.IsRunning; i++) duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
        Assert.False(duel.One.IsRunning);
        Assert.True(duel.One.IsStoppingRun);
        Assert.True(duel.One.IsExhausted);
    }

    [Fact]
    public void Let_go_and_it_brakes_over_run_stop_slide_frames_then_turns_back_to_face_the_opponent()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 20);
        duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.True(duel.One.IsStoppingRun);
        var braking = duel.One.Position;
        for (int i = 1; i < 18; i++) duel.Step(None, None, MoveInput.None, MoveInput.None);
        // 660 x 18 / 2 = 99 cm in all; the tick it let go already slid its share.
        double slid = Cm(duel.One.Position, braking);
        Assert.InRange(slid, 80, 100);
        var stopped = duel.One.Position;
        for (int i = 18; i < 30; i++) duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.Equal(stopped, duel.One.Position);
        Assert.Equal(29, duel.One.RunStopFrame); // its last frame
        duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.False(duel.One.IsStoppingRun);
        // Facing the opponent again by the end of the stop.
        var to = duel.Two.Position - duel.One.Position;
        double cos = FloorPoint.Dot(duel.One.Facing, to) / (duel.One.Facing.Length * to.Length);
        Assert.True(cos > 0.999, $"facing off by {System.Math.Acos(cos) * 180 / System.Math.PI:F1} degrees");
    }

    [Fact]
    public void An_attack_starts_straight_out_of_the_run_and_ends_it()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Forward, 12);
        Assert.True(duel.One.IsRunning);
        duel.Step(Square, None, Hold(StepDirection.Forward), MoveInput.None);
        Assert.Equal(FighterState.Startup, duel.One.State);
        Assert.False(duel.One.IsRunning);
        Assert.False(duel.One.IsStoppingRun);
    }

    [Fact]
    public void Holding_the_stick_again_once_the_slide_is_over_walks_off_out_of_the_stop()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 20);
        for (int i = 0; i < 18; i++) duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.True(duel.One.IsStoppingRun);
        duel.Step(None, None, MoveInput.WalkLeft, MoveInput.None);
        Assert.False(duel.One.IsStoppingRun);
    }

    [Fact]
    public void Running_and_braking_refill_no_stamina()
    {
        var duel = NewDuel();
        StepAndHold(duel, StepDirection.Back, 9);
        duel.Step(None, None, MoveInput.None, MoveInput.None);
        int at = duel.One.Stamina;
        for (int i = 1; i < 29; i++) duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.Equal(at, duel.One.Stamina);
    }

    [Theory]
    [InlineData(StepDirection.Forward)]
    [InlineData(StepDirection.Back)]
    [InlineData(StepDirection.Left)]
    [InlineData(StepDirection.Right)]
    public void A_quick_steps_feet_land_on_the_frames_its_keys_put_them_down_the_leading_one_first(StepDirection way)
    {
        // Chan (2026-12-14): its footsteps' sound plays on these. The keys (slide frames 1, 3, 5, 7 of 8, then 6 to the stance)
        // lift the leading foot over frames 0-2 and the other over 4-6.
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var rules = RulesWith();
        int total = rules.QuickStepFrames + rules.QuickStepRecovery;
        Assert.Equal(new[] { 3, 7 }, sheet.QuickStepLandings(way, total));
        Assert.Empty(sheet.QuickStepLandings(StepDirection.None, total));
    }

    [Fact]
    public void Running_counts_its_steps_for_the_footsteps_and_the_stop_counts_none()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var rules = RulesWith();
        var duel = NewDuel(rules);
        var shown = new PoseTracker { RunStrideCm = 352, RunStopFrames = rules.RunStopFrames };
        duel.Step(None, None, StepHeld(StepDirection.Back), MoveInput.None);
        shown.Next(duel.One, sheet);
        Assert.Equal(-1, shown.RunSteps);
        Assert.Equal(-1, shown.JogSteps);
        long last = -1;
        for (int i = 0; i < 40; i++)
        {
            duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
            shown.Next(duel.One, sheet);
            if (shown.RunSteps >= 0) { Assert.True(shown.RunSteps >= last); last = shown.RunSteps; }
        }
        Assert.True(duel.One.IsRunning);
        // 660 cm a second, 176 cm a step: about 62 thousandths of a step a frame.
        long before = shown.RunSteps;
        duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
        shown.Next(duel.One, sheet);
        Assert.InRange(shown.RunSteps - before, 55, 70);
        duel.Step(None, None, MoveInput.None, MoveInput.None);
        shown.Next(duel.One, sheet);
        Assert.True(duel.One.IsStoppingRun);
        Assert.Equal(-1, shown.RunSteps);
    }

    [Fact]
    public void The_jog_the_run_and_its_stop_look_straight_ahead_while_the_body_leans_into_it()
    {
        // Chan (2026-12-14): the clips' runners looked down at the floor; ours look ahead, level like the stance
        // (scripts/mixamo_keys.py LEVEL_HEAD), the hips and chest still leaning forward.
        var text = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
        var sheet = PoseCsv.Parse(text).Sheet!;
        var names = new HashSet<string>();
        foreach (var line in text.Split('\n'))
        {
            var name = line.Split(',')[0];
            if (name.StartsWith("jog@") || name.StartsWith("run@") || name.StartsWith("stop@")) names.Add(name);
        }
        Assert.True(names.Count >= 25, $"only {names.Count} jog, run and stop keys");
        foreach (var name in names)
        {
            var p = sheet.Find(name)!;
            int lean = p.Pitch(Joint.Hips) + p.Pitch(Joint.Chest);
            int face = lean + p.Pitch(Joint.Head);
            Assert.True(Math.Abs(face) <= 4, $"{name} looks {face} degrees down (hips + chest + head pitch)");
            Assert.True(lean >= 8, $"{name} leans only {lean} degrees");
        }
    }

    [Fact]
    public void Running_shows_the_run_cycle_moved_on_by_the_distance_and_letting_go_plays_the_stop_into_the_stance()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var sheet = r.Sheet!;
        var rules = RulesWith();
        var duel = NewDuel(rules);
        var shown = new PoseTracker { RunStrideCm = 352, RunStopFrames = rules.RunStopFrames };
        duel.Step(None, None, StepHeld(StepDirection.Back), MoveInput.None);
        shown.Next(duel.One, sheet);
        for (int i = 0; i < 40; i++)
        {
            duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
            shown.Next(duel.One, sheet);
        }
        Assert.True(duel.One.IsRunning);
        Assert.Equal(PoseTracker.RunEaseFrames, shown.RunIn);
        // 660 cm a second over 352 cm a cycle: the cycle moves on about 31 thousandths a frame.
        int before = shown.RunPermille;
        duel.Step(None, None, Hold(StepDirection.Back), MoveInput.None);
        var pose = shown.Next(duel.One, sheet);
        Assert.InRange((shown.RunPermille - before + 1000) % 1000, 28, 34);
        Assert.True(pose.SameAngles(sheet.RunPose(shown.RunPermille)));
        // Let go: the stop's keys from the run pose, into the stance by its last frame.
        duel.Step(None, None, MoveInput.None, MoveInput.None);
        Assert.True(duel.One.IsStoppingRun);
        var first = shown.Next(duel.One, sheet);
        Assert.False(first.SameAngles(sheet.Stance));
        while (duel.One.IsStoppingRun)
        {
            duel.Step(None, None, MoveInput.None, MoveInput.None);
            pose = shown.Next(duel.One, sheet);
        }
        Assert.True(pose.SameAngles(sheet.Stance));
    }
}
