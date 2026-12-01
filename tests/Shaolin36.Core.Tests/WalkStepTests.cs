using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Walking in a fight steps (Chan): the body moves walk_step_distance over a step and its follow (walk_step_frames each),
/// slow, fast, slow, then stands still walk_step_pause frames, so the legs can move just as the body does. Roaming (no
/// enemy about) walks steadily at walk_speed.
/// </summary>
public class WalkStepTests
{
    private const int Distance = 44, Frames = 15, Pause = 9;

    private static Rules StepRules(int distance = Distance) =>
        RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("arena_width", "2000"),
            ("start_distance", "400"), ("min_distance", "60"),
            ("walk_step_distance", distance.ToString()), ("walk_step_frames", Frames.ToString()), ("walk_step_pause", Pause.ToString()))).Rules!;

    private static Duel NewDuel(Rules rules)
    {
        var book = new TechniqueBook(new[] { Make.Move() });
        return new Duel(rules, new Loadout(book), new Loadout(book), 0, 400);
    }

    /// <summary>Walks One with <paramref name="stick"/> for <paramref name="ticks"/> ticks: how far it moved each tick (cm).</summary>
    private static List<double> Walk(Duel d, MoveInput stick, int ticks)
    {
        var moves = new List<double>();
        for (int i = 0; i < ticks; i++)
        {
            var at = d.One.Position;
            d.Step(SlotInput.None, SlotInput.None, stick, MoveInput.None);
            moves.Add((d.One.Position - at).Length / FloorPoint.UnitsPerCm);
        }
        return moves;
    }

    [Fact]
    public void A_step_and_follow_carries_the_body_its_distance_slow_fast_slow_then_it_stands_still_for_the_pause()
    {
        var d = NewDuel(StepRules());
        var moves = Walk(d, MoveInput.WalkForward, 3 * (2 * Frames + Pause));
        for (int cycle = 0; cycle < 3; cycle++)
        {
            var step = moves.Skip(cycle * (2 * Frames + Pause)).Take(2 * Frames).ToList();
            var pause = moves.Skip(cycle * (2 * Frames + Pause) + 2 * Frames).Take(Pause).ToList();
            Assert.All(step, m => Assert.True(m > 0, "the body moves through the step and its follow"));
            Assert.InRange(step.Sum(), Distance - 1, Distance + 1);
            Assert.True(step[Frames] > 2 * step[0] && step[Frames] > 2 * step[^1], "slow, fast, slow");
            Assert.All(pause, m => Assert.Equal(0, m));
        }
        Assert.InRange(d.One.XCm, 3 * Distance - 2, 3 * Distance + 2);
    }

    [Fact]
    public void The_fighter_tells_how_far_through_its_step_it_is_and_which_way()
    {
        var d = NewDuel(StepRules());
        Assert.Equal(-1, d.One.WalkStepPermille);
        Walk(d, MoveInput.WalkLeft, 1);
        Assert.InRange(d.One.WalkStepPermille, 1, 50);
        Assert.Equal(0, d.One.WalkStepForward);
        Assert.Equal(-MoveInput.Full, d.One.WalkStepRight);
        Walk(d, MoveInput.WalkLeft, Frames - 1);
        Assert.Equal(500, d.One.WalkStepPermille);
        Walk(d, MoveInput.WalkLeft, Frames);
        Assert.Equal(1000, d.One.WalkStepPermille); // standing still between steps
    }

    [Fact]
    public void Half_a_stick_steps_at_half_the_pace_just_as_far()
    {
        var d = NewDuel(StepRules());
        var moves = Walk(d, new MoveInput(MoveInput.Full / 2, 0), 4 * Frames);
        Assert.All(moves, m => Assert.True(m > 0));
        Assert.InRange(moves.Sum(), Distance - 1, Distance + 1);
    }

    [Fact]
    public void Letting_go_stops_the_body_at_once_and_the_next_walk_starts_a_fresh_step()
    {
        var d = NewDuel(StepRules());
        Walk(d, MoveInput.WalkForward, Frames);
        var at = d.One.Position;
        Walk(d, MoveInput.None, 5);
        Assert.Equal(at, d.One.Position);
        Assert.Equal(-1, d.One.WalkStepPermille);
        var moves = Walk(d, MoveInput.WalkForward, 2 * Frames);
        Assert.InRange(moves.Sum(), Distance - 1, Distance + 1);
    }

    [Fact]
    public void Turning_round_starts_a_fresh_step()
    {
        var d = NewDuel(StepRules());
        Walk(d, MoveInput.WalkForward, Frames);
        Walk(d, MoveInput.WalkBack, 1);
        Assert.InRange(d.One.WalkStepPermille, 1, 50);
    }

    [Fact]
    public void Without_a_step_distance_or_roaming_it_walks_steadily_at_walk_speed()
    {
        var steady = NewDuel(StepRules(0));
        Assert.All(Walk(steady, MoveInput.WalkForward, 30), m => Assert.Equal(Make.RuleValue("walk_speed") / (double)Sim.TicksPerSecond, m, 3));
        Assert.Equal(-1, steady.One.WalkStepPermille);

        var roam = NewDuel(StepRules());
        roam.Roaming = true;
        Assert.True(roam.One.AtEase);
        Assert.All(Walk(roam, MoveInput.WalkForward, 30), m => Assert.Equal(Make.RuleValue("walk_speed") / (double)Sim.TicksPerSecond, m, 3));
        Assert.Equal(-1, roam.One.WalkStepPermille);
        roam.Roaming = false;
        Assert.False(roam.One.AtEase);
    }
}
