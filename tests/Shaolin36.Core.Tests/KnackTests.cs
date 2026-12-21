using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 窍门 knacks (the roguelike update, Phase 6b): the knacks.csv sheet, the 顿悟之房 Awakening door that offers them, and 无招如意,
/// which pays Qi to chain an attack where the chain numbers don't allow it.
/// </summary>
public class KnackTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly KnackSheet Knacks = KnackCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("knacks.csv"))).Sheet!;

    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    private const string Header = "id,name,values,favours,text\n";

    // ---------------------------------------------------------------- the sheet

    [Fact]
    public void The_sheet_has_every_knack_the_game_knows()
    {
        var r = KnackCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("knacks.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Empty(r.Sheet!.Check());
        Assert.Equal(12, r.Sheet.All.Count);
        Assert.Equal(KnackIds.All.OrderBy(i => i), r.Sheet.All.Select(k => k.Id).OrderBy(i => i));
        var wuzhao = r.Sheet.Find(KnackIds.WuzhaoRuyi)!;
        Assert.Equal("无招如意", wuzhao.Name);
        Assert.Equal(10, wuzhao.Value("qi_cost"));
        Assert.True(wuzhao.IsBuilt);
        Assert.Equal(70, r.Sheet.Find(KnackIds.JuejingJianjin)!.Value("stamina_pct"));
        Assert.Equal(new[] { Category.Qinna }, r.Sheet.Find(KnackIds.QinwangQibeng)!.Favours);
    }

    [Theory]
    [InlineData("nope,X,qi_cost=10,,text", "not a 窍门 the game knows")]
    [InlineData("wuzhao_ruyi,无招如意,,,text", "needs 'qi_cost=N'")]
    [InlineData("wuzhao_ruyi,无招如意,qi_cost=10 heal_pct=5,,text", "has no 'heal_pct'")]
    [InlineData("wuzhao_ruyi,无招如意,qi_cost=-1,,text", "Qi icons, 0 or more")]
    [InlineData("wuzhao_ruyi,无招如意,qi_cost=10,kungfu,text", "'kungfu' is not a category")]
    [InlineData("wuzhao_ruyi,无招如意,qi_cost=10,,", "needs the text")]
    [InlineData("jiexue_qicai,解穴奇才,duration_pct=0,,text", "a percentage of 0")]
    public void A_bad_row_is_reported(string row, string expected)
    {
        var r = KnackCsv.Parse(Header + row + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(expected));
    }

    [Fact]
    public void A_knack_twice_or_one_missing_is_reported()
    {
        var twice = KnackCsv.Parse(Header + "wuzhao_ruyi,A,qi_cost=1,,t\nwuzhao_ruyi,B,qi_cost=2,,t\n");
        Assert.Contains(twice.Errors, e => e.Contains("again (first on line 2)"));
        var one = KnackCsv.Parse(Header + "wuzhao_ruyi,A,qi_cost=1,,t\n");
        Assert.True(one.Ok);
        Assert.Contains(one.Sheet!.Check(), e => e.StartsWith("ruiyan_kanpo:"));
    }

    // ---------------------------------------------------------------- 无招如意

    /// <summary>罗汉拳 □, 虎形拳 △, 铁砂掌 ○, 狮吼功 R1, 打穴冲指 L2, 小擒拿手 R2; with 无招如意 if <paramref name="knack"/>.</summary>
    private static Loadout Kit(bool knack = true)
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, Book.Find("luohan_quan_1")!);
        l.Assign(Slot.Triangle, Book.Find("huxing_quan_1")!);
        l.Assign(Slot.Circle, Book.Find("tiesha_zhang")!);
        l.Assign(Slot.R1, Book.Find("shihou_gong")!);
        l.Assign(Slot.L2, Book.Find("fengxue")!);
        l.Assign(Slot.R2, Book.Find("qinna_shou")!);
        if (knack) l.AddKnack(Knacks.Find(KnackIds.WuzhaoRuyi)!);
        return l;
    }

    /// <summary>Far apart, so nothing lands (and no Qi comes in from hits). You start with <paramref name="qi"/> Qi.</summary>
    private static Duel Far(int qi = 100, bool knack = true)
    {
        var d = new Duel(Rules, Kit(knack), new Loadout(Book), -450, 450);
        d.FavourOne(false);
        d.One.GainQi(qi);
        return d;
    }

    /// <summary>Waits for One's move to reach its recovery (its chain window open), then presses <paramref name="slot"/>: what One does then.</summary>
    private static string ChainWith(Duel d, Slot slot)
    {
        for (int g = 0; g < 300 && d.One.State != FighterState.Recovery; g++) d.Step(None, None);
        d.Step(P(slot), None);
        // A hit that plays out first (chain_at: 虎形拳 1's roll, 扫堂腿 1's spin) keeps the press until it may chain.
        for (int g = 0; g < 120 && d.One.KeepsChainPress; g++) d.Step(None, None);
        return d.One.Technique?.Id ?? "";
    }

    private static int[] Numbers(Fighter f) => f.Chain.Select(l => l.Number).ToArray();

    [Fact]
    public void After_a_finisher_it_chains_from_the_first_hit_for_10_Qi()
    {
        var d = Far();
        d.Step(P(Slot.Square), None);
        for (int i = 1; i < 4; i++) ChainWith(d, Slot.Square);
        Assert.Equal("shihou_gong", ChainWith(d, Slot.R1)); // a 5, by the numbers
        int qi = d.One.Qi;
        Assert.Equal("luohan_quan_1", ChainWith(d, Slot.Square));
        Assert.Equal(qi - 10, d.One.Qi);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 1 }, Numbers(d.One));
        Assert.True(d.One.Chain[5].QiChain);
        Assert.Equal("气1", d.One.Chain[5].ToString());
        Assert.False(d.One.Chain[4].QiChain);
        // The chain goes on by the numbers from there, free.
        qi = d.One.Qi;
        Assert.Equal("luohan_quan_2", ChainWith(d, Slot.Square));
        Assert.Equal(qi, d.One.Qi);
        Assert.False(d.One.Chain[6].QiChain);
    }

    [Fact]
    public void A_lower_number_or_the_same_string_again_starts_a_new_string()
    {
        // 罗汉拳 1-3 then 打穴冲指 (a 1).
        var lower = Far();
        lower.Step(P(Slot.Square), None);
        ChainWith(lower, Slot.Square);
        ChainWith(lower, Slot.Square);
        int qi = lower.One.Qi;
        Assert.Equal("fengxue", ChainWith(lower, Slot.L2));
        Assert.Equal(qi - 10, lower.One.Qi);
        Assert.Equal(new[] { 1, 2, 3, 1 }, Numbers(lower.One));

        // 虎形拳 1-3, then 虎形拳 again: hit 1.
        var again = Far();
        again.Step(P(Slot.Triangle), None);
        ChainWith(again, Slot.Triangle);
        ChainWith(again, Slot.Triangle);
        Assert.Equal("huxing_quan_1", ChainWith(again, Slot.Triangle));
        Assert.Equal(new[] { 1, 2, 3, 1 }, Numbers(again.One));
        Assert.Equal(4, again.One.StringHit);
    }

    [Fact]
    public void A_chain_by_the_numbers_is_free_and_comes_first()
    {
        var d = Far();
        d.Step(P(Slot.Square), None);
        int qi = d.One.Qi;
        Assert.Equal("luohan_quan_2", ChainWith(d, Slot.Square));
        Assert.Equal("huxing_quan_3", ChainWith(d, Slot.Triangle));
        Assert.Equal(qi, d.One.Qi);
        Assert.DoesNotContain(d.One.Chain, l => l.QiChain);
    }

    [Fact]
    public void Without_the_knack_or_the_Qi_nothing_chains()
    {
        var none = Far(knack: false);
        none.Step(P(Slot.Circle), None);
        Assert.Equal("tiesha_zhang", ChainWith(none, Slot.Square));

        // 9 Qi: one short (铁砂掌 at under 30 Qi isn't empowered, so it spends none).
        var short9 = Far(qi: 9);
        short9.Step(P(Slot.Circle), None);
        Assert.Equal("tiesha_zhang", ChainWith(short9, Slot.Square));
        Assert.Equal(9, short9.One.Qi);
        for (int g = 0; g < 200 && short9.One.State.IsInMove(); g++) short9.Step(None, None);
        Assert.True(short9.One.CanAct);
    }

    [Fact]
    public void The_move_must_also_be_paid_for_on_top()
    {
        // 铁砂掌 (5) then 狮吼功 (5, 2 Qi icons): 1 + 2 = 3 icons (30 tenths). The Qi comes once the palm has started, so it
        // stays the plain palm (with 3 icons as it starts, it would spend them on its empowered version).
        var poor = Far(qi: 0);
        poor.Step(P(Slot.Circle), None);
        poor.One.GainQi(29);
        Assert.Equal("tiesha_zhang", ChainWith(poor, Slot.R1));
        Assert.Equal(29, poor.One.Qi);
        var enough = Far(qi: 0);
        enough.Step(P(Slot.Circle), None);
        enough.One.GainQi(30);
        Assert.Equal("shihou_gong", ChainWith(enough, Slot.R1));
        Assert.Equal(0, enough.One.Qi);
        Assert.True(enough.One.Chain[1].QiChain);
    }

    [Fact]
    public void Never_after_a_grab()
    {
        var d = Far();
        d.Step(P(Slot.Square), None);
        Assert.Equal("qinna_shou", ChainWith(d, Slot.R2)); // the grab, missed
        int qi = d.One.Qi;
        for (int g = 0; g < 300 && d.One.Technique?.Id == "qinna_shou"; g++)
            d.Step(d.One.State == FighterState.Recovery ? P(Slot.Square) : None, None);
        Assert.Equal(qi, d.One.Qi);
        Assert.DoesNotContain(d.One.Chain, l => l.QiChain);
    }

    [Fact]
    public void A_knack_is_had_once()
    {
        var l = Kit();
        Assert.True(l.HasKnack(KnackIds.WuzhaoRuyi));
        Assert.False(l.HasKnack(KnackIds.RuiyanKanpo));
        Assert.Throws<ArgumentException>(() => l.AddKnack(Knacks.Find(KnackIds.WuzhaoRuyi)!));
    }

    // ---------------------------------------------------------------- the Awakening door

    private static readonly Rules RealRules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
    private static readonly RunSheet Sheet = RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    private static Run Started(int seed, KnackSheet? knacks)
    {
        var run = new Run(Sheet, RealRules, Book, Book.Learnable.ToList(), seed, Upgrades, knacks);
        run.ChooseStarter(0);
        Assert.True(run.Place(Slot.Square));
        return run;
    }

    private static void Win(Run run, int door)
    {
        run.EnterDoor(door);
        var duel = run.StartFight();
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
    }

    private static void TakeRewards(Run run)
    {
        while (run.Phase == RunPhase.Reward || run.Phase == RunPhase.PlaceMove)
        {
            if (run.Phase == RunPhase.Reward) run.Choose(0);
            else run.Place(Slots.All.First(s => run.Player.IsEmpty(s)));
        }
    }

    /// <summary>Try seeds until an Awakening door comes up; the run roaming in front of it.</summary>
    private static (Run run, int door) FindAwakening()
    {
        for (int seed = 1; seed < 400; seed++)
        {
            var run = Started(seed, Knacks);
            while (run.Phase == RunPhase.Roam && run.Chamber + 1 < Sheet.Fights)
            {
                int i = run.Doors.ToList().FindIndex(d => d.Kind == DoorKind.Awakening);
                if (i >= 0) return (run, i);
                // Never through an Awakening door here, so none is taken before we find one.
                Win(run, 0);
                TakeRewards(run);
            }
        }
        throw new InvalidOperationException("no Awakening door came up");
    }

    [Fact]
    public void The_Awakening_door_is_uncommon_and_fights_the_uncommon_column()
    {
        Assert.Equal(Rarity.Uncommon, Door.RarityOf(DoorKind.Awakening));
        Assert.Equal(EnemyTier.Uncommon, Door.TierOf(DoorKind.Awakening));
        var (run, door) = FindAwakening();
        Assert.False(run.Doors[door].HealsFully);
        Assert.False(run.Doors[door].IsMiniboss);
        run.EnterDoor(door);
        Assert.Equal(EnemyTier.Uncommon, run.Enemy!.Tier);
    }

    [Fact]
    public void Winning_behind_it_offers_knacks_you_dont_have_and_taking_one_keeps_it_for_the_run()
    {
        var (run, door) = FindAwakening();
        Win(run, door);
        Assert.Equal(RunPhase.Reward, run.Phase);
        Assert.All(run.Offers, o => Assert.Equal(OfferKind.Knack, o.Kind));
        Assert.InRange(run.Offers.Count, 1, Sheet.AwakeningChoices);
        Assert.All(run.Offers, o => Assert.True(o.Knack!.IsBuilt));
        Assert.Equal(run.Offers.Count, run.Offers.Select(o => o.Knack!.Id).Distinct().Count());
        var taken = run.Offers[0].Knack!;
        run.Choose(0);
        Assert.Equal(RunPhase.Roam, run.Phase);
        Assert.True(run.Player.HasKnack(taken.Id));
        Assert.DoesNotContain(run.KnacksLeft, k => k.Id == taken.Id);

        // The next run starts with none.
        run.Restart();
        Assert.Empty(run.Player.Knacks);
    }

    [Fact]
    public void Every_knack_is_built_and_the_offers_favour_your_moves()
    {
        Assert.All(Knacks.All, k => Assert.True(k.IsBuilt, k.Id));
        // A 外功 player can always be offered knacks that work with it (8 do), so those are the ones offered.
        for (int seed = 1; seed <= 5; seed++)
        {
            var run = Started(seed, Knacks);
            var known = run.Learnt.Select(t => t.Category).ToList();
            Assert.True(run.IsOpen(DoorKind.Awakening, 1));
            var fits = Knacks.All.Where(k => k.WorksWith(known)).ToList();
            Assert.Contains(fits, k => k.Id == KnackIds.PogongLiquan);
            Assert.DoesNotContain(fits, k => k.Id == KnackIds.QinwangQibeng); // 擒拿: you know none
        }
        var (r, door) = FindAwakening();
        var knownThere = r.Learnt.Select(t => t.Category).ToList();
        Win(r, door);
        Assert.Equal(Sheet.AwakeningChoices, r.Offers.Count);
        Assert.All(r.Offers, o => Assert.True(o.Knack!.WorksWith(knownThere), o.Knack.Id));
    }

    [Fact]
    public void It_stops_coming_up_once_you_have_every_knack_it_can_give()
    {
        var (run, _) = FindAwakening();
        Assert.True(run.IsOpen(DoorKind.Awakening, run.Chamber + 1));
        foreach (var k in run.KnacksLeft.ToList()) run.Player.AddKnack(k);
        Assert.False(run.IsOpen(DoorKind.Awakening, run.Chamber + 1));
        // And with no knack sheet at all it never does.
        var bare = Started(1, null);
        Assert.False(bare.IsOpen(DoorKind.Awakening, 2));
    }

    [Fact]
    public void Awakening_and_Trial_share_the_uncommon_roll()
    {
        // Over many runs both uncommon doors come up, about as often as each other while both are open.
        int trial = 0, awakening = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            var run = Started(seed, Knacks);
            while (run.Phase == RunPhase.Roam && run.Chamber + 1 < Sheet.MinibossRoom - 1)
            {
                trial += run.Doors.Count(d => d.Kind == DoorKind.Trial);
                awakening += run.Doors.Count(d => d.Kind == DoorKind.Awakening);
                int pick = run.Doors.ToList().FindIndex(d => d.Kind != DoorKind.Awakening);
                Win(run, pick < 0 ? 0 : pick);
                TakeRewards(run);
            }
        }
        Assert.True(trial > 20 && awakening > 20, $"trial {trial}, awakening {awakening}");
        Assert.InRange(awakening / (double)(trial + awakening), 0.3, 0.7);
    }
}
