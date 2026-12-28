using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 通背拳 (Chan 2026-12-26), its default moves: four slow medium punches, 中路 中路 上路 上路, that deal the most damage and cost the
/// most stamina of the 外功, with a little more stun than 罗汉拳 and the least Qi a hit. Played on the real sheets.
/// </summary>
public class TongbeiQuanTests
{
    private static readonly Rules Rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly string[] Others = { "luohan_quan_1", "huxing_quan_1", "saotang_tui_1", "hexing_quan_1" };

    private static List<Technique> StringOf(string first)
    {
        var hits = new List<Technique>();
        for (var t = Book.Find(first); t != null; t = t.HasNext ? Book.Find(t.Next) : null)
            if (t.Damage > 0) hits.Add(t);
        return hits;
    }

    private static int Stun(Technique t) => Rules.StunOf(t);

    [Fact]
    public void The_sheet_follows_Chans_brief()
    {
        var hits = StringOf("tongbei_quan_1");
        Assert.Equal(new[] { 1, 2, 3, 4 }, hits.Select(t => t.ChainNumber));
        Assert.All(hits, t => Assert.Equal(Weight.Medium, t.Weight));
        Assert.Equal(new[] { HitHeight.Mid, HitHeight.Mid, HitHeight.High, HitHeight.High }, hits.Select(t => t.Heights.Single()));
        // The most damage and stamina of the default strings; every wind-up slower than 罗汉拳's slowest.
        foreach (var other in Others.Select(StringOf))
        {
            Assert.True(hits.Sum(t => t.Damage) > other.Sum(t => t.Damage));
            Assert.True(hits.Sum(t => t.StaminaCost) > other.Sum(t => t.StaminaCost));
            // The least Qi a hit (鹤形拳's heavy opening kick aside: Chan, 2026-12-28), but more over the string than 扫堂腿's two.
            Assert.All(other.Where(t => t.Id != "hexing_quan_2"), t => Assert.True(t.QiGainPct > hits[0].QiGainPct));
        }
        var luohan = StringOf("luohan_quan_1");
        Assert.All(hits, t => Assert.True(t.StartupFrames > luohan.Max(l => l.StartupFrames)));
        Assert.InRange(hits.Sum(Stun), luohan.Sum(Stun) + 1, luohan.Sum(Stun) * 5 / 4);
        Assert.True(hits.Sum(t => t.QiGainPct) > StringOf("saotang_tui_1").Sum(t => t.QiGainPct));
        // It steps in its wind-ups only (Chan's movement rule), and hit 3 not at all.
        Assert.All(hits, t => Assert.Equal((0, 0), (t.LungeCm, t.RecoveryAdvanceCm)));
        Assert.Equal(0, hits[2].AdvanceCm);
    }

    /// <summary>The hits land one after the other on an opponent who only tries to get away: a true combo, from touching to its full range.</summary>
    [Theory]
    [InlineData(80)]
    [InlineData(110)]
    [InlineData(145)]
    [InlineData(160)]
    public void Pressed_on_time_all_four_hits_land_in_one_combo(int apart)
    {
        var kit = new Loadout(Book);
        kit.Assign(Slot.Square, Book.Find("tongbei_quan_1")!);
        var d = new Duel(Rules, kit, new Loadout(Book), 0, apart);
        d.FavourOne(false);
        var landed = new List<string>();
        int qi = d.One.Qi;
        for (int i = 0; i < 260; i++)
        {
            // Once hit, the opponent must stay in hitstun until the next hit.
            bool free = landed.Count is > 0 and < 4 && d.Two.State != FighterState.Hitstun;
            Assert.False(free, $"free after hit {landed.Count}");
            var hits = d.Step(landed.Count < 4 && i % 2 == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
            landed.AddRange(hits.Where(h => h.Landed).Select(h => h.Technique.Id));
        }
        Assert.Equal(new[] { "tongbei_quan_1", "tongbei_quan_2", "tongbei_quan_3", "tongbei_quan_4" }, landed);
        // The least Qi a hit, but four of them: more than 扫堂腿's two usual hits, less than 罗汉拳's four.
        Assert.Equal(4 * Rules.QiPerHit * 75 / 100, d.One.Qi - qi);
        Assert.InRange(d.One.Qi - qi, 2 * Rules.QiPerHit + 1, 4 * Rules.QiPerHit - 1);
    }
}
