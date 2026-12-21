using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Qi in icons (Chan, 2026-12-21): the sheets write Qi in icons to one decimal place, the core counts tenths of an icon, every
/// fighter's Qi stops at 10 icons, and once your max is there the Medicine and Elixirs doors stop offering Qi.
/// </summary>
public class QiIconTests
{
    private static readonly Rules Rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;
    private static readonly string RunText = File.ReadAllText(GameDataTests.SheetPath("run.csv"));

    // ---------------------------------------------------------------- reading icons

    [Theory]
    [InlineData("0", 0)]
    [InlineData("3", 30)]
    [InlineData("0.2", 2)]
    [InlineData("1.5", 15)]
    [InlineData("10", 100)]
    public void Icons_read_as_tenths(string raw, int tenths)
    {
        Assert.True(QiIcons.TryParse(raw, out int t));
        Assert.Equal(tenths, t);
        Assert.Equal(raw, QiIcons.Format(t));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.25")]
    [InlineData("-1")]
    [InlineData("1.")]
    [InlineData(".5")]
    [InlineData("1,5")]
    [InlineData("two")]
    public void More_than_one_decimal_place_or_a_sign_is_refused(string raw)
    {
        Assert.False(QiIcons.TryParse(raw, out _));
    }

    [Fact]
    public void Only_full_icons_are_the_full_part()
    {
        Assert.Equal((0, 0, 30, 30, 100), (QiIcons.FullPart(0), QiIcons.FullPart(9), QiIcons.FullPart(30), QiIcons.FullPart(39),
            QiIcons.FullPart(100)));
    }

    [Fact]
    public void Each_sheet_reads_its_Qi_in_icons_and_names_the_unit_when_it_cant()
    {
        var rules = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"),
            ("qi_max", "10"), ("qi_per_hit", "0.2"), ("just_dodge_qi", "0.5")));
        Assert.True(rules.Ok, string.Join("\n", rules.Errors));
        Assert.Equal((100, 2, 5), (rules.Rules!.QiMax, rules.Rules.QiPerHit, rules.Rules.JustDodgeQi));
        var bad = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"),
            ("qi_per_hit", "0.25")));
        Assert.Contains(bad.Errors, e => e.Contains("(qi_per_hit)") && e.Contains("Qi icons"));

        var run = RunCsv.Parse(RunText.Replace("\nplayer_qi,5,", "\nplayer_qi,4.5,"));
        Assert.True(run.Ok, string.Join("\n", run.Errors));
        Assert.Equal(45, run.Sheet!.PlayerQi);

        Assert.Equal(15, UpgradeCsv.ParseEffect("drain_qi=1.5", out _)!.Value);
        Assert.Null(UpgradeCsv.ParseEffect("drain_qi=1.55", out var problem));
        Assert.Contains("Qi icons", problem);

        var knack = KnackCsv.Parse("id,name,values,favours,text\nwuzhao_ruyi,无招如意,qi_cost=1,,t\n");
        Assert.True(knack.Ok, string.Join("\n", knack.Errors));
        Assert.Equal(10, knack.Sheet!.Find("wuzhao_ruyi")!.Value("qi_cost"));
    }

    [Fact]
    public void Chans_Qi_in_icons_is_on_the_sheets()
    {
        // A hit 0.2, a perfect parry or clash 1, a just dodge 0.5; everyone stops at 10.
        Assert.Equal((100, 2, 10, 10, 5), (Rules.QiMax, Rules.QiPerHit, Rules.ParryPerfectQi, Rules.ClashPerfectQi, Rules.JustDodgeQi));
        // 佛心法 2, 狮吼功 2 (1.5 rounded up), the dive kick 1 (0.5 rounded up), 易筋经 1, 铁砂掌 with Qi 3.
        Assert.Equal((20, 20, 10, 10, 30), (Book.Find("xianliao_shu")!.QiCost, Book.Find("shihou_gong")!.QiCost,
            Book.Find("zongyun_ti_dive")!.QiCost, Book.Find("yijinjing")!.QiCost, Book.Find("tiesha_zhang")!.EmpowerQi));
        // Every cost is whole icons: only full icons are spent.
        Assert.All(Book.All, t => Assert.Equal(0, t.QiCost % QiIcons.Tenths));
        Assert.All(Book.All, t => Assert.Equal(0, t.EmpowerQi % QiIcons.Tenths));
        var sheet = RunCsv.Parse(RunText).Sheet!;
        Assert.Equal((50, 10, 100), (sheet.PlayerQi, sheet.QiUp, sheet.EnemyQi));
    }

    // ---------------------------------------------------------------- the cap

    private static RunSheet SheetWith(string playerQi, string enemyQi = "10")
    {
        var r = RunCsv.Parse(RunText.Replace("\nplayer_qi,5,", $"\nplayer_qi,{playerQi},").Replace("\nenemy_qi,10,", $"\nenemy_qi,{enemyQi},"));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    /// <summary>A run on <paramref name="sheet"/> roaming in front of a door of <paramref name="kind"/>, and that door.</summary>
    private static (Run run, int door) Facing(RunSheet sheet, DoorKind kind)
    {
        for (int seed = 1; seed < 400; seed++)
        {
            var run = new Run(sheet, Rules, Book, Book.Learnable.ToList(), seed, Upgrades);
            run.ChooseStarter(0);
            Assert.True(run.Place(Slot.Square));
            while (run.Phase == RunPhase.Roam && run.Chamber + 1 < sheet.Fights)
            {
                int i = run.Doors.ToList().FindIndex(d => d.Kind == kind);
                if (i >= 0) return (run, i);
                Win(run, 0);
                while (run.Phase == RunPhase.Reward || run.Phase == RunPhase.PlaceMove)
                {
                    // Never take Qi on the way, so max Qi stays where the sheet started it.
                    if (run.Phase == RunPhase.Reward) run.Choose(Math.Max(0, run.Offers.ToList().FindIndex(o => o.Qi == 0)));
                    else run.Place(Slots.All.First(s => run.Player.IsEmpty(s)));
                }
            }
        }
        throw new InvalidOperationException($"no {kind} door came up");
    }

    private static void Win(Run run, int door)
    {
        run.EnterDoor(door);
        var duel = run.StartFight();
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
    }

    [Fact]
    public void At_10_icons_the_Medicine_and_Elixirs_doors_stop_offering_Qi()
    {
        var (medicine, m) = Facing(SheetWith("10"), DoorKind.Medicine);
        Assert.Equal(100, medicine.MaxQi);
        Win(medicine, m);
        Assert.Equal(new[] { (20, 0, 0), (0, 20, 0) }, medicine.Offers.Select(o => (o.Hp, o.Stamina, o.Qi)));

        var (elixirs, e) = Facing(SheetWith("10"), DoorKind.Elixirs);
        Win(elixirs, e);
        Assert.Equal(new[] { (20, 20, 0) }, elixirs.Offers.Select(o => (o.Hp, o.Stamina, o.Qi)));
    }

    [Fact]
    public void A_raise_that_would_pass_10_icons_gives_what_is_left()
    {
        var (run, m) = Facing(SheetWith("9.5"), DoorKind.Medicine);
        Win(run, m);
        Assert.Equal((0, 0, 5), (run.Offers[2].Hp, run.Offers[2].Stamina, run.Offers[2].Qi));
        run.Choose(2);
        Assert.Equal(100, run.MaxQi);
    }

    [Fact]
    public void No_one_starts_past_10_icons_whatever_the_sheet_says()
    {
        var sheet = SheetWith("12", enemyQi: "15");
        var run = new Run(sheet, Rules, Book, Book.Learnable.ToList(), 1, Upgrades);
        Assert.Equal(100, run.MaxQi);
        run.ChooseStarter(0);
        Assert.True(run.Place(Slot.Square));
        run.EnterDoor(0);
        Assert.Equal(100, run.Enemy!.Stats.MaxQi);
    }
}
