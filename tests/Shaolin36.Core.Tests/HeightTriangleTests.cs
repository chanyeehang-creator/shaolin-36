using System.IO;
using System.Linq;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>Chan, 2026-12-25: 下路 slips 上路, 中路 blocks 下路, 上路 powers through 中路, from the wind-up to the last hit frame.</summary>
public class HeightTriangleTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private const string Low = "huxing_quan_1", Mid = "luohan_quan_1", High = "hexing_quan_2", Block = "hexing_quan_2a";
    private const string FoeLow = "npc_low_kick", FoeMid = "npc_punch", FoeHigh = "npc_hook";

    private static Technique T(string id) => Book.Find(id)!;

    /// <summary>You and an enemy 80 cm apart, each pressing its strike on its own tick.</summary>
    private static Duel Meet(string mine, string theirs, int myPress, int foePress, int poise = 0, int ticks = 120)
    {
        Loadout One(string id) { var l = new Loadout(Book); l.Assign(Slot.Square, T(id)); return l; }
        var d = new Duel(Rules, One(mine), One(theirs), 0, 80, FighterStats.FromRules(Rules, 0), FighterStats.Enemy(300, 300, 500, 100, 0));
        d.Two.SetPoise(poise, Rules.PoiseRefillFrames);
        for (int i = 0; i < ticks; i++)
            d.Step(i == myPress ? SlotInput.Press(Slot.Square) : SlotInput.None, i == foePress ? SlotInput.Press(Slot.Square) : SlotInput.None);
        return d;
    }

    /// <summary>Their hit comes on frame <paramref name="myFrame"/> of your move.</summary>
    private static Duel Struck(string mine, string theirs, int myFrame) => Meet(mine, theirs, T(theirs).StartupFrames - myFrame, 0);

    /// <summary>Your hit comes on frame <paramref name="theirFrame"/> of their move.</summary>
    private static Duel Striking(string mine, string theirs, int theirFrame, int poise = 0) =>
        theirFrame >= T(mine).StartupFrames ? Meet(mine, theirs, theirFrame - T(mine).StartupFrames, 0, poise)
            : Meet(mine, theirs, 0, T(mine).StartupFrames - theirFrame, poise);

    private static HitEvent? From(Duel d, Side side) => d.Hits.FirstOrDefault(h => h.Attacker == side);

    [Fact]
    public void Each_height_beats_one_and_loses_to_one()
    {
        var all = new[] { HitHeight.High, HitHeight.Mid, HitHeight.Low };
        foreach (var a in all)
        {
            Assert.Single(all, b => HeightTriangle.Beats(a, b));
            Assert.Single(all, b => HeightTriangle.Beats(b, a));
            Assert.False(HeightTriangle.Beats(a, a));
        }
        Assert.False(HeightTriangle.Counts(T("qinna_shou")));  // a grab
        Assert.False(HeightTriangle.Counts(T("shihou_gong"))); // pure energy
    }

    [Fact]
    public void Your_low_strike_slips_a_high_one_all_through_its_wind_up_and_earns_no_Qi()
    {
        for (int frame = 0; frame < T(Low).StartupFrames; frame++)
        {
            var d = Struck(Low, FoeHigh, frame);
            Assert.Equal(d.One.MaxHp, d.One.Hp);
            Assert.Null(From(d, Side.Two));
            Assert.True(From(d, Side.One)!.Landed, $"frame {frame}");
            Assert.DoesNotContain(d.Hits, h => h.JustDodged);
        }
    }

    [Fact]
    public void Your_mid_strike_blocks_a_low_one_all_through_its_wind_up_and_hits_back()
    {
        for (int frame = 0; frame < T(Mid).StartupFrames; frame++) // their lucky perfect clash frames too
        {
            var d = Struck(Mid, FoeLow, frame);
            Assert.Equal(d.One.MaxHp, d.One.Hp);
            Assert.True(From(d, Side.Two)!.Guarded, $"frame {frame}");
            Assert.True(From(d, Side.One)!.Landed, $"frame {frame}");
        }
    }

    [Fact]
    public void Your_high_strike_takes_a_mid_ones_damage_and_carries_on()
    {
        for (int frame = 0; frame < T(High).StartupFrames; frame++)
        {
            var d = Struck(High, FoeMid, frame);
            var hit = From(d, Side.Two)!;
            Assert.True(hit.DefenderArmored && hit.Damage > 0, $"frame {frame}");
            Assert.NotNull(From(d, Side.One)); // yours still came out
        }
    }

    [Fact]
    public void A_high_strike_staggers_whoever_it_catches_in_a_mid_one_through_poise_and_only_then()
    {
        var caught = From(Striking(High, FoeMid, 10, poise: 4), Side.One)!;
        Assert.False(caught.PoiseHeld);
        Assert.Equal(Rules.HeightStagger, caught.HitstunFrames);
        Assert.True(From(Meet(High, FoeMid, 0, 60, poise: 9, ticks: 40), Side.One)!.PoiseHeld); // standing still
        Assert.True(From(Striking(High, FoeMid, 40, poise: 9), Side.One)!.PoiseHeld); // the mid one's recovery
    }

    [Theory]
    [InlineData(Low, FoeHigh)]
    [InlineData(Mid, FoeLow)]
    public void Recovery_is_open(string mine, string theirs)
    {
        var t = T(mine);
        // Their poise holds through yours, so their hit comes in your recovery: it lands as it always did.
        var d = Meet(mine, theirs, T(theirs).StartupFrames - (t.StartupFrames + t.ActiveFrames + 9), 0, poise: 9);
        var hit = From(d, Side.Two)!;
        Assert.True(hit.Landed && hit.Damage > 0 && !hit.DefenderArmored && !hit.Guarded);
    }

    [Fact]
    public void Your_perfect_clash_goes_through_the_triangle_and_any_other_strike_does_not()
    {
        // Their high strike has the better of your mid one, and their low one of your high one.
        foreach (var (mine, theirs) in new[] { (Mid, FoeHigh), (High, FoeLow), (Low, FoeMid) })
        {
            var foe = T(theirs);
            int perfect = Enumerable.Range(0, foe.StartupFrames).First(f => foe.IsInPerfectClash(f, 100));
            Assert.Equal(ClashOutcome.PerfectClash, From(Striking(mine, theirs, perfect), Side.One)!.Clash);
        }
        Assert.True(From(Striking(Mid, FoeHigh, 15), Side.One)!.DefenderArmored);
        Assert.True(From(Striking(Low, FoeMid, 15), Side.One)!.Guarded);
        Assert.Null(From(Meet(High, FoeLow, 0, 1, ticks: 25), Side.One)); // slipped
    }

    [Fact]
    public void A_blocking_kick_and_a_low_kick_pass_each_other_and_both_carry_on()
    {
        // Chan's own example: 鹤形拳 2A blocks the low kick, and the low kick slips it. Nobody is hurt, nobody is stopped.
        var d = Meet(Block, FoeLow, T(FoeLow).StartupFrames - T(Block).StartupFrames - 2, 0, ticks: T(FoeLow).StartupFrames + 3);
        Assert.Equal((d.One.MaxHp, 300), (d.One.Hp, d.Two.Hp));
        Assert.True(Assert.Single(d.Hits).Guarded);
        Assert.True(d.One.State.IsInMove() && d.Two.State.IsInMove());
    }

    [Fact]
    public void The_same_height_is_as_it_was()
    {
        var d = Struck(Mid, FoeMid, 3);
        Assert.True(From(d, Side.Two)!.Landed);
        Assert.False(From(d, Side.Two)!.DefenderArmored);
    }
}
