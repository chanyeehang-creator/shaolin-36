using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;
using Xunit.Abstractions;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan (2026-12-26): after a perfect parry or clash "there's a lot of time I couldn't hit the opponent, because it recovered and dodged or blocked
/// before I can attack". On the real sheets: the player acts at once, and has time to see it and still land a quick attack before the enemy can act.
/// </summary>
public class PerfectFollowUpTests
{
    /// <summary>A person's reaction (frames) after the moment's freeze.</summary>
    private const int React = 18;

    private readonly ITestOutputHelper _out;
    public PerfectFollowUpTests(ITestOutputHelper output) => _out = output;

    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    public static IEnumerable<object[]> EnemyMoves() => Book.All.Where(t => t.EnemyOnly && t.ReachCm > 0).Select(t => new object[] { t.Id });

    private static Duel Fight(string theirs, string mine, int apart)
    {
        var me = new Loadout(Book);
        me.Assign(Slot.Square, Book.Find(mine)!);
        me.Assign(Slot.L1, Book.Find("timed_parry")!);
        var foe = new Loadout(Book);
        foe.Assign(Slot.Square, Book.Find(theirs)!);
        var d = new Duel(Rules, me, foe, 0, apart, FighterStats.FromRules(Rules, 0), FighterStats.Enemy(500, 500, 1000, 100, 0));
        d.FavourOne(false);
        return d;
    }

    [Theory]
    [MemberData(nameof(EnemyMoves))]
    public void A_quick_attack_lands_after_a_perfect_parry_even_pressed_late(string theirs)
    {
        // Find the press that parries it perfectly, from as far as the move reaches, less a step.
        var t = Book.Find(theirs)!;
        for (int press = 0; press < t.StartupFrames + t.ActiveFrames; press++)
        {
            var d = Fight(theirs, "luohan_quan_1", Math.Max(70, t.ReachCm - 20));
            for (int i = 0; i < 120 && d.Hits.Count == 0; i++) d.Step(i == press ? SlotInput.Press(Slot.L1) : SlotInput.None, i == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None);
            if (d.Hits.Count == 0 || d.Hits[0].Parry != ParryOutcome.PerfectParry) continue;
            int apart = d.DistanceCm;
            for (int i = 1; i <= 60 && d.Hits.Count < 2; i++) d.Step(i == React ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
            bool landed = d.Hits.Count > 1 && d.Hits[1].Landed && d.Hits[1].Attacker == Side.One;
            _out.WriteLine($"{theirs}: {apart} cm apart, {(landed ? $"hit {d.Hits[1].Tick - d.Hits[0].Tick} frames on, {d.Two.State}" : $"missed ({d.DistanceCm} cm)")}");
            Assert.True(landed, $"{theirs}: 罗汉拳 1 didn't reach from {apart} cm");
            Assert.True(d.Hits[1].Tick - d.Hits[0].Tick < Rules.ParryPerfectStagger);
            return;
        }
        Assert.Fail($"no press parries {theirs} perfectly");
    }

    [Fact]
    public void Every_attack_but_the_slowest_lands_after_a_perfect_clash_pressed_at_a_persons_reaction()
    {
        foreach (var t in Book.All.Where(t => t.IsUpgradeHit == false && !t.EnemyOnly && t.ChainNumber == 1 && t.ReachCm > 0))
        {
            int spare = Rules.ClashPerfectStagger - 1 - t.StartupFrames;
            _out.WriteLine($"{t.Id}: {spare} frames to react");
            if (t.StartupFrames <= 18) Assert.True(spare >= React, t.Id);
        }
    }
}
