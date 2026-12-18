using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Walking in a fight (Chan, 2026-12-14: the legs of Mixamo's fighting walks): the body walks steadily at fight_walk_speed and
/// the walk cycle (a step of each foot) goes round by the distance over the stride that way (walk_stride forward,
/// walk_back_stride, walk_right_stride, walk_left_stride; a diagonal's from its neighbours), so the legs keep pace with the body and a planted
/// foot stays put. Roaming (no enemy about), or with walk_stride 0, it walks steadily at walk_speed, the legs still.
/// </summary>
public class WalkStepTests
{
    private const int Ahead = 60, Back = 75, Right = 100, Left = 90, Speed = 72;

    private static Rules WalkRules(int stride = Ahead) =>
        RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("arena_width", "4000"),
            ("start_distance", "400"), ("min_distance", "60"),
            ("walk_stride", stride.ToString()), ("walk_back_stride", Back.ToString()), ("walk_right_stride", Right.ToString()),
            ("walk_left_stride", Left.ToString()),
            ("fight_walk_speed", Speed.ToString()))).Rules!;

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

    /// <summary>How far round the walk cycle <paramref name="cm"/> of walking takes the legs, a cycle being <paramref name="stride"/> cm.</summary>
    private static int Round(double cm, double stride) => (int)(cm * 1000 / stride) % 1000;

    [Fact]
    public void A_fight_walk_goes_steadily_and_its_cycle_goes_round_a_stride_at_a_time()
    {
        var d = NewDuel(WalkRules());
        var moves = Walk(d, MoveInput.WalkForward, 2 * Sim.TicksPerSecond);
        Assert.All(moves, m => Assert.Equal(Speed / (double)Sim.TicksPerSecond, m, 1));
        Assert.InRange(d.One.XCm, 2 * Speed - 2, 2 * Speed + 2);
        int expected = Round(2 * Speed, Ahead);
        Assert.InRange(d.One.WalkStepPermille, expected - 5, expected + 5);
    }

    [Theory]
    [InlineData(-1, 0, Back)]
    [InlineData(0, 1, Right)]
    [InlineData(0, -1, Left)]
    public void Walking_back_or_sideways_goes_round_by_that_ways_stride_at_the_same_speed(int forward, int right, int stride)
    {
        var d = NewDuel(WalkRules());
        var moves = Walk(d, new MoveInput(forward * MoveInput.Full, right * MoveInput.Full), Sim.TicksPerSecond / 2);
        // Opponents walk back slower (cpu_walk_back_pct): One is you, at the full speed every way.
        Assert.All(moves, m => Assert.Equal(Speed / (double)Sim.TicksPerSecond, m, 1));
        int expected = Round(moves.Sum(), stride);
        Assert.InRange(d.One.WalkStepPermille, expected - 5, expected + 5);
    }

    [Fact]
    public void A_diagonal_goes_round_by_the_stride_its_blended_keys_travel()
    {
        // The diagonal's keys blend forward's and the side's, weighted so their feet travel along it: sqrt 2 x a x s / (a + s).
        var d = NewDuel(WalkRules());
        var moves = Walk(d, new MoveInput(MoveInput.Full, MoveInput.Full), Sim.TicksPerSecond / 2);
        double stride = Math.Sqrt(2) * Ahead * Right / (Ahead + Right);
        int expected = Round(moves.Sum(), stride);
        Assert.InRange(d.One.WalkStepPermille, expected - 5, expected + 5);
        Assert.Equal(stride, Duel.WalkStrideOf(1, 1, Ahead, Back, Right, Left), 6);
        Assert.Equal(Math.Sqrt(2) * Back * Left / (Back + Left), Duel.WalkStrideOf(-1, -1, Ahead, Back, Right, Left), 6);
        // Straight on, and between two ways (their travel mixed), it's smooth: no jump crossing a way.
        Assert.Equal(Ahead, Duel.WalkStrideOf(1, 0, Ahead, Back, Right, Left), 6);
        Assert.Equal(Right, Duel.WalkStrideOf(0, 1, Ahead, Back, Right, Left), 6);
        Assert.Equal(Left, Duel.WalkStrideOf(0, -1, Ahead, Back, Right, Left), 6);
        double last = Duel.WalkStrideOf(1000, 0, Ahead, Back, Right, Left);
        for (int r = 1; r <= 1000; r += 37)
        {
            double now = Duel.WalkStrideOf(1000, r, Ahead, Back, Right, Left);
            Assert.True(Math.Abs(now - last) < 3, $"the stride jumps from {last:0.0} to {now:0.0} cm at right {r}");
            last = now;
        }
    }

    [Fact]
    public void The_fighter_tells_how_far_round_its_walk_cycle_it_is_and_which_way()
    {
        var d = NewDuel(WalkRules());
        Assert.Equal(-1, d.One.WalkStepPermille);
        Walk(d, MoveInput.WalkLeft, 1);
        Assert.InRange(d.One.WalkStepPermille, 1, 50);
        Assert.Equal(0, d.One.WalkStepForward);
        Assert.Equal(-MoveInput.Full, d.One.WalkStepRight);
    }

    [Fact]
    public void Half_a_stick_walks_at_half_the_speed_the_legs_at_half_the_pace()
    {
        var d = NewDuel(WalkRules());
        var moves = Walk(d, new MoveInput(MoveInput.Full / 2, 0), Sim.TicksPerSecond);
        Assert.All(moves, m => Assert.Equal(Speed / 2.0 / Sim.TicksPerSecond, m, 1));
        int expected = Round(Speed / 2.0, Ahead);
        Assert.InRange(d.One.WalkStepPermille, expected - 5, expected + 5);
    }

    [Fact]
    public void Letting_go_stops_the_body_at_once_and_the_next_walk_starts_its_cycle_afresh()
    {
        var d = NewDuel(WalkRules());
        Walk(d, MoveInput.WalkForward, 20);
        Assert.True(d.One.WalkStepPermille > 300);
        var at = d.One.Position;
        Walk(d, MoveInput.None, 5);
        Assert.Equal(at, d.One.Position);
        Assert.Equal(-1, d.One.WalkStepPermille);
        Walk(d, MoveInput.WalkForward, 1);
        Assert.InRange(d.One.WalkStepPermille, 1, 30);
    }

    [Fact]
    public void Turning_round_keeps_the_cycle_going()
    {
        var d = NewDuel(WalkRules());
        Walk(d, MoveInput.WalkForward, 20);
        int was = d.One.WalkStepPermille;
        Walk(d, MoveInput.WalkBack, 1);
        Assert.InRange(d.One.WalkStepPermille, was + 1, was + 30);
    }

    [Fact]
    public void Without_a_stride_or_roaming_it_walks_steadily_at_walk_speed()
    {
        var steady = NewDuel(WalkRules(0));
        Assert.All(Walk(steady, MoveInput.WalkForward, 30), m => Assert.Equal(Make.RuleValue("walk_speed") / (double)Sim.TicksPerSecond, m, 3));
        Assert.Equal(-1, steady.One.WalkStepPermille);

        var roam = NewDuel(WalkRules());
        roam.Roaming = true;
        Assert.True(roam.One.AtEase);
        Assert.All(Walk(roam, MoveInput.WalkForward, 30), m => Assert.Equal(Make.RuleValue("walk_speed") / (double)Sim.TicksPerSecond, m, 3));
        Assert.Equal(-1, roam.One.WalkStepPermille);
        roam.Roaming = false;
        Assert.False(roam.One.AtEase);
    }
}
