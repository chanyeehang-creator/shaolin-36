using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan: walk or quick-step in to an opponent's reach and it gives you a very small pause first, so a quick step in and
/// 罗汉拳 lands before it attacks; after that it is free to attack or move away. Not the mini boss or the boss.
/// </summary>
public class StepInPauseTests
{
    /// <summary>The real rules sheet with no start-of-duel wait, so the brain acts from tick 0.</summary>
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly BrainSheet Brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;

    private static Loadout Fists(bool parry = false)
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, Book.Find("luohan_quan_1")!);
        if (parry) l.Assign(Slot.L1, Book.Find("timed_parry")!);
        return l;
    }

    /// <summary>
    /// The worst case: the sheet's row (its reaction and pause), but deciding every frame to attack (aggression 100) and never
    /// defending, so it presses the moment it may.
    /// </summary>
    private static BrainStyle Eager(string id, int? pause = null)
    {
        var row = Brains.Find(id)!;
        return new BrainStyle(row.Id, row.Name, row.Reaction, thinkEvery: 1, aggression: 100, punish: 100, chain: 100, parry: 0, perfect: 0,
            step: 0, circle: 0, restBelow: 0, heavy: 0, stepInPause: pause ?? row.StepInPause);
    }

    /// <summary>Just outside the reach of its 罗汉拳 string (its press reach) plus 20 cm.</summary>
    private static int JustOutside()
    {
        var d = new Duel(Rules, Fists(), Fists(), 0, 300);
        return Brain.ThreatReach(d.Two, Rules.BrainPressBeyond) + 20;
    }

    /// <summary>
    /// You quick-step in on tick 0 from just outside its reach and press 罗汉拳 every tick until it comes out (the earliest it
    /// can). Who lands the first hit?
    /// </summary>
    private static Side FirstToLand(BrainStyle style, bool pauses)
    {
        var d = new Duel(Rules, Fists(), Fists(), 0, JustOutside());
        var brain = new Brain(style, 1) { PausesOnStepIn = pauses };
        for (int i = 0; i < 120 && !d.IsOver; i++)
        {
            var b = brain.Think(d, Side.Two);
            var slots = i > 0 && d.One.Technique == null ? SlotInput.Press(Slot.Square) : SlotInput.None;
            foreach (var h in d.Step(slots, b.Slots, i == 0 ? MoveInput.Step(StepDirection.Forward) : MoveInput.None, b.Move))
                if (h.Landed) return h.Attacker;
        }
        throw new InvalidOperationException("nobody landed a hit");
    }

    [Fact]
    public void Every_chamber_brain_pauses_a_third_of_a_second()
    {
        Assert.All(new[] { "novice", "monk", "master" }, id => Assert.Equal(20, Brains.Find(id)!.StepInPause));
    }

    [Theory]
    [InlineData("novice")]
    [InlineData("monk")]
    [InlineData("master")]
    public void A_quick_step_in_and_luohan_quan_lands_before_it_attacks(string id)
    {
        Assert.Equal(Side.One, FirstToLand(Eager(id), pauses: true));
        // Without the pause it would have hit you first: it presses the moment you are in reach.
        Assert.Equal(Side.Two, FirstToLand(Eager(id), pauses: false));
    }

    [Fact]
    public void After_the_pause_it_is_free_to_attack_and_it_stands_still_until_then()
    {
        var style = Eager("monk");
        var d = new Duel(Rules, Fists(), Fists(), 0, JustOutside());
        var brain = new Brain(style, 1);
        int pausedAt = -1, attackedAt = -1, x = 0;
        for (int i = 0; i < 90 && attackedAt < 0; i++)
        {
            var b = brain.Think(d, Side.Two);
            if (brain.Intent == BrainIntent.Pausing && pausedAt < 0) { pausedAt = i; x = d.Two.XCm; }
            if (brain.Intent == BrainIntent.Pausing) Assert.Equal(x, d.Two.XCm);
            // You step in and then just stand there.
            d.Step(SlotInput.None, b.Slots, i == 0 ? MoveInput.Step(StepDirection.Forward) : MoveInput.None, b.Move);
            if (d.Two.State.IsInMove()) attackedAt = i;
        }
        Assert.True(pausedAt > 0, "it paused");
        Assert.Equal(pausedAt + style.StepInPause, attackedAt);
    }

    [Fact]
    public void It_walking_in_to_you_is_no_pause_it_attacks_as_it_reaches()
    {
        var d = new Duel(Rules, Fists(), Fists(), 0, 300);
        var brain = new Brain(Eager("monk"), 1);
        bool paused = false;
        int attackedFrom = -1;
        for (int i = 0; i < 120 && attackedFrom < 0; i++)
        {
            var b = brain.Think(d, Side.Two);
            paused |= brain.Intent == BrainIntent.Pausing;
            d.Step(SlotInput.None, b.Slots, MoveInput.None, b.Move);
            if (d.Two.State.IsInMove()) attackedFrom = d.DistanceCm;
        }
        Assert.False(paused);
        Assert.InRange(attackedFrom, 1, Brain.ThreatReach(d.Two, Rules.BrainPressBeyond));
    }

    [Fact]
    public void It_still_parries_in_the_pause()
    {
        // It only holds its attacks: your strike in the pause can still be parried (here it always is).
        var style = new BrainStyle("test", "test", 0, 10, 0, 0, 0, parry: 100, perfect: 0, step: 0, circle: 0, restBelow: 0, heavy: 0,
            stepInPause: 20);
        var d = new Duel(Rules, Fists(), Fists(parry: true), 0, JustOutside());
        var brain = new Brain(style, 1);
        bool paused = false;
        for (int i = 0; i < 60 && d.Hits.Count == 0; i++)
        {
            var b = brain.Think(d, Side.Two);
            paused |= brain.Intent == BrainIntent.Pausing;
            var slots = i > 0 && d.One.Technique == null && d.Hits.Count == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None;
            d.Step(slots, b.Slots, i == 0 ? MoveInput.Step(StepDirection.Forward) : MoveInput.None, b.Move);
        }
        Assert.True(paused);
        Assert.NotEmpty(d.Hits);
        Assert.NotEqual(ParryOutcome.NotParried, d.Hits[0].Parry);
    }

    [Fact]
    public void Stop_in_its_reach_a_moment_and_your_next_step_in_gets_a_pause_of_its_own()
    {
        // 打穴冲指 lunges in from 255 cm: walking in to that reach pauses it; stop there, then quick-step on in to 罗汉拳's reach
        // and it pauses again (not attacking the moment you move), so the quick step and 罗汉拳 still land first.
        var mine = Fists();
        mine.Assign(Slot.Circle, Book.Find("fengxue")!);
        var d = new Duel(Rules, Fists(), mine, 0, 300);
        var brain = new Brain(new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, stepInPause: 20), 1);
        int far = Brain.PressReach(Book.Find("fengxue")!, Book, Rules.BrainPressBeyond);
        int near = Brain.PressReach(Book.Find("luohan_quan_1")!, Book, Rules.BrainPressBeyond);
        Assert.True(far > near + 60);
        var pauses = new List<int>();
        bool was = false;
        int stopAt = near + 50, stoodAt = -1;
        Side? first = null;
        for (int i = 0; i < 200 && first == null; i++)
        {
            var b = brain.Think(d, Side.Two);
            bool now = brain.Intent == BrainIntent.Pausing;
            if (now && !was) pauses.Add(d.DistanceCm);
            was = now;
            if (stoodAt < 0 && d.DistanceCm <= stopAt) stoodAt = i;
            var move = stoodAt < 0 ? MoveInput.WalkForward : i == stoodAt + 40 ? MoveInput.Step(StepDirection.Forward) : MoveInput.None;
            var slots = i > stoodAt + 40 && stoodAt >= 0 && d.One.Technique == null ? SlotInput.Press(Slot.Square) : SlotInput.None;
            foreach (var h in d.Step(slots, b.Slots, move, b.Move))
                if (h.Landed) first = h.Attacker;
        }
        Assert.Equal(2, pauses.Count);
        Assert.InRange(pauses[0], far - 5, far);
        Assert.InRange(pauses[1], stopAt - 12, stopAt);
        Assert.Equal(Side.One, first);
    }

    [Fact]
    public void A_steady_walk_in_gets_one_pause_not_one_every_frame()
    {
        var d = new Duel(Rules, Fists(), Fists(), 0, 300);
        var brain = new Brain(new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, stepInPause: 20), 1);
        int pauses = 0, attacked = -1;
        bool was = false;
        for (int i = 0; i < 150 && attacked < 0; i++)
        {
            var b = brain.Think(d, Side.Two);
            bool now = brain.Intent == BrainIntent.Pausing;
            if (now && !was) pauses++;
            was = now;
            // Half stick: still coming in when the pause ends (a full-speed steady walk would already be touching it).
            d.Step(SlotInput.None, b.Slots, new MoveInput(MoveInput.Full / 2, 0), b.Move);
            if (d.Two.State.IsInMove()) attacked = i;
        }
        Assert.Equal(1, pauses);
        Assert.True(attacked > 0, "and once it is over, it attacks you coming in");
    }

    [Theory]
    [InlineData(MoveInput.Full)]
    [InlineData(MoveInput.Full / 2)]
    public void Walking_in_in_steps_gets_one_pause_not_one_every_step(int stick)
    {
        // The game's stepping walk (walk_step_*): the body barely moves at each step's start and end and stands still between
        // steps, longer than a pause at half a stick; it is still coming in.
        var rules = RulesCsv.Parse(string.Join("\n", File.ReadAllLines(GameDataTests.SheetPath("rules.csv"))
            .Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
        Assert.True(rules.WalkStepDistance > 0);
        var d = new Duel(rules, Fists(), Fists(), 0, 300);
        var brain = new Brain(new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, stepInPause: 20), 1);
        int pauses = 0, attacked = -1;
        bool was = false;
        for (int i = 0; i < 900 && attacked < 0; i++)
        {
            var b = brain.Think(d, Side.Two);
            bool now = brain.Intent == BrainIntent.Pausing;
            if (now && !was) pauses++;
            was = now;
            d.Step(SlotInput.None, b.Slots, new MoveInput(stick, 0), b.Move);
            if (d.Two.State.IsInMove()) attacked = i;
        }
        Assert.Equal(1, pauses);
        Assert.True(attacked > 0, "and once it is over, it attacks you coming in");
    }

    [Fact]
    public void Circling_round_it_in_its_reach_is_no_pause()
    {
        var d = new Duel(Rules, Fists(), Fists(), 0, 120);
        var brain = new Brain(new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, stepInPause: 20), 1);
        for (int i = 0; i < 60; i++)
        {
            var b = brain.Think(d, Side.Two);
            Assert.NotEqual(BrainIntent.Pausing, brain.Intent);
            d.Step(SlotInput.None, b.Slots, MoveInput.WalkLeft, b.Move);
        }
    }

    [Fact]
    public void The_mini_boss_and_the_boss_never_pause()
    {
        var stats = new FighterStats(100, 100, 100, 100, 0);
        Assert.True(new EnemyPlan(3, false, false, Fists(), stats, "novice", 1).PausesOnStepIn);
        Assert.False(new EnemyPlan(6, false, true, Fists(), stats, "master", 1).PausesOnStepIn);
        Assert.False(new EnemyPlan(10, true, false, Fists(), stats, "master", 1).PausesOnStepIn);
    }
}

/// <summary>Chan: the fight floor is 30% smaller for every fight but a mini boss's or the boss's.</summary>
public class ArenaSizeTests
{
    private static readonly Rules Rules = RulesCsv.Parse(GameDataTests.SteadyWalkRulesText()).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    [Fact]
    public void The_chamber_floor_is_30_percent_smaller_than_the_mini_boss_and_boss_floor()
    {
        Assert.Equal(1400, Rules.BossArenaWidth); // the old floor
        Assert.Equal(Rules.BossArenaWidth * 70 / 100, Rules.ArenaWidth);
        Assert.Equal(Rules.ArenaWidth, Duel.Start(Rules, new Loadout(Book), new Loadout(Book)).ArenaWidthCm);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fighters_stop_at_the_edge_of_their_floor(bool big)
    {
        var d = Duel.Start(Rules, new Loadout(Book), new Loadout(Book));
        if (big) d.ArenaWidthCm = Rules.BossArenaWidth;
        for (int i = 0; i < 60 * 6; i++) d.Step(SlotInput.None, SlotInput.None, MoveInput.WalkBack, MoveInput.None);
        Assert.Equal(-d.ArenaWidthCm / 2, d.One.XCm);
    }

    [Fact]
    public void A_floor_narrower_than_min_distance_is_refused()
    {
        var d = Duel.Start(Rules, new Loadout(Book), new Loadout(Book));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.ArenaWidthCm = Rules.MinDistance - 1);
    }
}
