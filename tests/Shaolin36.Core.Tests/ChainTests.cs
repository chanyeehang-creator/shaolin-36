using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's combo chains (the roguelike update, Phase 6a): every attack hit has a chain number, 1 (a starter) to 5 (a finisher). In a
/// hit's chain window any attack whose next hit in line has a higher number chains straight into that hit; a lower or equal number
/// doesn't; a grab ends the chain and a chained grab catches the fighter still in hitstun. The player's dodge cancel: a quick step or
/// 轻功 cuts the second half of a recovery short (never 铁砂掌 or 狮吼功, 轻功 or 炼气). An opponent gets out of a combo that runs too long.
/// </summary>
public class ChainTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly string SheetText = File.ReadAllText(GameDataTests.SheetPath("techniques.csv"));
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(SheetText).Techniques);

    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    /// <summary>The kit most tests use: 罗汉拳 □, 虎形拳 △, 铁砂掌 ○, 狮吼功 R1, 无相劫指 L1, 打穴冲指 L2, 小擒拿手 R2, 瞬身术 ✕.</summary>
    private static Loadout Kit(bool grabIsDragon = false)
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, Book.Find("luohan_quan_1")!);
        l.Assign(Slot.Triangle, Book.Find("huxing_quan_1")!);
        l.Assign(Slot.Circle, Book.Find("tiesha_zhang")!);
        l.Assign(Slot.R1, Book.Find("shihou_gong")!);
        l.Assign(Slot.L1, Book.Find("wuxiang_zhi_1")!);
        l.Assign(Slot.L2, Book.Find("fengxue")!);
        l.Assign(Slot.R2, Book.Find(grabIsDragon ? "longzhua_shou" : "qinna_shou")!);
        l.Assign(Slot.Cross, Book.Find("qinggong_dash")!);
        return l;
    }

    /// <summary>Far apart, so nothing lands: chaining doesn't need the hits to land. You have the player's edge (dodge cancels).</summary>
    private static Duel Far(Loadout? two = null)
    {
        var d = new Duel(Rules, Kit(), two ?? new Loadout(Book), -450, 450);
        d.FavourOne(false);
        d.One.GainQi(100);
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

    [Theory]
    [InlineData("luohan_quan_1c")]
    [InlineData("luohan_quan_f1")]
    [InlineData("hexing_quan_2a")]
    public void Wuxiang_zhi_falls_short_after_a_push_but_from_close_its_second_hit_lands(string first)
    {
        // Chan, 2026-12-26: standing still, 无相劫指 is "harder to chain combo from other move, but its second hit can still work".
        var works = new List<int>();
        for (int apart = Rules.MinDistance; apart <= Book.Find(first)!.FullReachCm; apart++)
        {
            var kit = Kit();
            kit.Assign(Slot.Square, Book.Find(first)!);
            var d = new Duel(Rules, kit, new Loadout(Book), 0, apart);
            d.One.GainQi(100);
            d.Step(P(Slot.Square), None);
            Assert.Equal("wuxiang_zhi_1", ChainWith(d, Slot.L1));
            Assert.Equal("wuxiang_zhi_2", ChainWith(d, Slot.L1));
            for (int g = 0; g < 40; g++) d.Step(None, None);
            var landed = d.Hits.Where(h => h.Landed).Select(h => h.Technique.Id).ToList();
            Assert.DoesNotContain("wuxiang_zhi_1", landed);
            if (landed.Contains("wuxiang_zhi_2")) works.Add(apart);
        }
        // Every start from touching out to some distance, and that is no nearer than an arm's length.
        Assert.Equal(Enumerable.Range(Rules.MinDistance, works.Count), works);
        Assert.True(works[^1] >= 105, $"{first}: only from {works[^1]} cm");
    }

    private static int[] Numbers(Fighter f) => f.Chain.Select(l => l.Number).ToArray();

    // ---------------------------------------------------------------- chain numbers

    [Fact]
    public void Another_attack_chains_into_its_next_hit_in_line()
    {
        // 罗汉拳 1, 虎形拳 2, 罗汉拳 3, (虎形拳 has nothing above 3), 罗汉拳 4, 铁砂掌 5.
        var d = Far();
        d.Step(P(Slot.Square), None);
        Assert.Equal("huxing_quan_2", ChainWith(d, Slot.Triangle));
        Assert.Equal("luohan_quan_3", ChainWith(d, Slot.Square));
        Assert.Equal("luohan_quan_3", ChainWith(d, Slot.Triangle));
        Assert.Equal(FighterState.Recovery, d.One.State);
        Assert.Equal("luohan_quan_4", ChainWith(d, Slot.Square));
        Assert.Equal("tiesha_zhang", ChainWith(d, Slot.Circle));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Numbers(d.One));
        Assert.Equal(5, d.One.StringHit);
    }

    /// <summary>The kit with the sheet's option at each level of 罗汉拳 (□) and 虎形拳 (△), in order: "AAAB" = Lv4 B.</summary>
    private static Duel FarLeveled(string luohan, string tiger)
    {
        var upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;
        var kit = Kit();
        foreach (var (id, picks) in new[] { ("luohan_quan_1", luohan), ("huxing_quan_1", tiger) })
            for (int i = 0; i < picks.Length; i++) kit.AddPick(Book.Find(id)!, upgrades.At(id, i + 1)[picks[i] == 'A' ? 0 : 1]);
        var d = new Duel(Rules, kit, new Loadout(Book), -450, 450);
        d.FavourOne(false);
        d.One.GainQi(100);
        return d;
    }

    [Theory]
    [InlineData("A", "huxing_quan_4a1", "luohan_quan_5a")]
    [InlineData("B", "huxing_quan_4b", "luohan_quan_5b1")]
    public void A_levels_extra_last_hit_is_chained_into_from_any_move(string last, string tigers4th, string luohans5th)
    {
        // Chan, 2026-12-23: 虎形拳 1 2 3 4 then 罗汉拳 5.
        var d = FarLeveled("AAA" + last, "AAA" + last);
        d.Step(P(Slot.Triangle), None);
        Assert.Equal("huxing_quan_2", ChainWith(d, Slot.Triangle));
        Assert.Equal("huxing_quan_3", ChainWith(d, Slot.Triangle));
        Assert.Equal(tigers4th, ChainWith(d, Slot.Triangle));
        // (the spiral's four claws play out first)
        for (int g = 0; g < 200 && d.One.Technique!.AutoChain; g++) d.Step(None, None);
        Assert.Equal(luohans5th, ChainWith(d, Slot.Square));

        // 罗汉拳 1 2 3, 虎形拳 4, 罗汉拳 5.
        d = FarLeveled("AAA" + last, "AAA" + last);
        d.Step(P(Slot.Square), None);
        Assert.Equal("luohan_quan_2", ChainWith(d, Slot.Square));
        Assert.Equal("luohan_quan_3", ChainWith(d, Slot.Square));
        Assert.Equal(tigers4th, ChainWith(d, Slot.Triangle));
        for (int g = 0; g < 200 && d.One.Technique!.AutoChain; g++) d.Step(None, None);
        Assert.Equal(luohans5th, ChainWith(d, Slot.Square));

        // 罗汉拳's own charged 4th (Lv1 B) goes on to the 5th too.
        d = FarLeveled("BAA" + last, "");
        d.Step(P(Slot.Square), None);
        ChainWith(d, Slot.Square);
        ChainWith(d, Slot.Square);
        ChainWith(d, Slot.Square);
        for (int g = 0; g < 200 && d.One.Technique!.Id != "luohan_quan_4c"; g++) d.Step(SlotInput.Hold(Slot.Square), None);
        Assert.Equal("luohan_quan_4c", d.One.Technique!.Id);
        for (int g = 0; g < 200 && d.One.State != FighterState.Recovery; g++) d.Step(SlotInput.Hold(Slot.Square), None);
        Assert.Equal(luohans5th, ChainWith(d, Slot.Square));

        // Without the level there is no such hit to go into.
        d = FarLeveled("AAA", "AAA");
        d.Step(P(Slot.Square), None);
        ChainWith(d, Slot.Square);
        ChainWith(d, Slot.Square);
        Assert.Equal("luohan_quan_3", ChainWith(d, Slot.Triangle));
    }

    [Fact]
    public void A_chain_can_skip_numbers()
    {
        var finisher = Far();
        finisher.Step(P(Slot.Square), None);
        Assert.Equal("shihou_gong", ChainWith(finisher, Slot.R1));
        Assert.Equal(new[] { 1, 5 }, Numbers(finisher.One));

        // 打穴冲指 1, 无相劫指 2 and 3, 小擒拿手 4.
        var acupoint = Far();
        acupoint.Step(P(Slot.L2), None);
        Assert.Equal("wuxiang_zhi_1", ChainWith(acupoint, Slot.L1));
        Assert.Equal("wuxiang_zhi_2", ChainWith(acupoint, Slot.L1));
        Assert.Equal("qinna_shou", ChainWith(acupoint, Slot.R2));
        Assert.Equal(new[] { 1, 2, 3, 4 }, Numbers(acupoint.One));
    }

    [Fact]
    public void A_move_is_entered_at_its_next_hit_in_line()
    {
        // 罗汉拳 1, 2, then 无相劫指 comes in at its second hit (a 3); 虎形拳 1 then 罗汉拳 comes in at its hit 2.
        var d = Far();
        d.Step(P(Slot.Square), None);
        Assert.Equal("luohan_quan_2", ChainWith(d, Slot.Square));
        Assert.Equal("wuxiang_zhi_2", ChainWith(d, Slot.L1));
        var tiger = Far();
        tiger.Step(P(Slot.Triangle), None);
        Assert.Equal("luohan_quan_2", ChainWith(tiger, Slot.Square));
        // And pressing 罗汉拳 again goes on along its own string.
        Assert.Equal("luohan_quan_3", ChainWith(tiger, Slot.Square));
    }

    [Theory]
    [InlineData(Slot.Square, 4, Slot.L1)]     // 罗汉拳 1-4, then 无相劫指 (2, 3): lower
    [InlineData(Slot.Square, 4, Slot.R2)]     // 罗汉拳 1-4, then 小擒拿手 (4): equal
    [InlineData(Slot.Triangle, 1, Slot.L2)]   // 虎形拳 1, then 打穴冲指 (1): equal
    [InlineData(Slot.Circle, 1, Slot.Square)] // 铁砂掌 (5), then anything
    public void A_lower_or_equal_number_doesnt_chain(Slot first, int hits, Slot then)
    {
        var d = Far();
        d.Step(P(first), None);
        for (int i = 1; i < hits; i++) ChainWith(d, first);
        var ending = d.One.Technique!.Id;
        Assert.Equal(ending, ChainWith(d, then));
        // It plays out its recovery and the press, waited too long, starts nothing.
        for (int g = 0; g < 200 && d.One.State.IsInMove(); g++) d.Step(None, None);
        Assert.True(d.One.CanAct);
    }

    [Fact]
    public void A_grab_ends_the_chain()
    {
        var d = new Duel(Rules, Kit(grabIsDragon: true), new Loadout(Book), -450, 450);
        d.FavourOne(false);
        d.One.GainQi(100);
        d.Step(P(Slot.Square), None);
        Assert.Equal("longzhua_shou", ChainWith(d, Slot.R2));
        // 狮吼功 (a 5) pressed all through the first frames of the grab's recovery: no chain window, so it never chains.
        bool window = false;
        int recoveryFrames = 0;
        for (int g = 0; g < 200 && d.One.Technique?.Id == "longzhua_shou"; g++)
        {
            if (d.One.State == FighterState.Recovery) recoveryFrames++;
            d.Step(d.One.State == FighterState.Recovery && recoveryFrames <= 8 ? P(Slot.R1) : None, None);
            window |= d.One.InChainWindow;
            if (d.One.Technique?.Id == "shihou_gong") Assert.True(d.One.MoveFrame == 0 && d.One.Chain.Count == 1, "only afresh, never chained");
        }
        Assert.False(window);
        Assert.True(recoveryFrames > 8);
    }

    [Fact]
    public void A_chained_grab_catches_the_fighter_still_in_hitstun()
    {
        // 罗汉拳 1, 2, 3 land, then 小擒拿手 4 catches them while they still reel (Chan).
        var d = new Duel(Rules, Kit(), new Loadout(Book), 0, 110);
        d.FavourOne(false);
        var all = new List<HitEvent>();
        all.AddRange(d.Step(P(Slot.Square), None));
        foreach (var slot in new[] { Slot.Square, Slot.Square, Slot.R2 })
        {
            for (int g = 0; g < 300 && d.One.State != FighterState.Recovery; g++) all.AddRange(d.Step(None, None));
            bool reeling = d.Two.State == FighterState.Hitstun;
            all.AddRange(d.Step(P(slot), None));
            Assert.True(reeling || slot != Slot.R2);
        }
        for (int g = 0; g < 40 && !d.One.IsHolding; g++) all.AddRange(d.Step(None, None));
        Assert.Equal(3, all.Count(h => h.Landed));
        Assert.Contains(all, h => h.Grab == GrabPhase.Caught && h.Attacker == Side.One);
        Assert.True(d.One.IsHolding);
    }

    [Fact]
    public void A_fresh_move_starts_a_new_chain()
    {
        var d = Far();
        d.Step(P(Slot.Square), None);
        ChainWith(d, Slot.Triangle);
        for (int g = 0; g < 200 && !d.One.CanAct; g++) d.Step(None, None);
        Assert.Equal(new[] { 1, 2 }, Numbers(d.One));
        d.Step(P(Slot.L1), None);
        Assert.Equal(new[] { 2 }, Numbers(d.One));
        // A move with no number (a dash) empties it.
        for (int g = 0; g < 200 && !d.One.CanAct; g++) d.Step(None, None);
        d.Step(P(Slot.Cross), None);
        Assert.Empty(d.One.Chain);
    }

    // ---------------------------------------------------------------- dodge cancel

    /// <summary>
    /// <paramref name="slot"/> pressed from far off by One (or by Two with <paramref name="two"/>), then on recovery frame
    /// <paramref name="recoveryFrame"/> a quick step back (or the dash on ✕ with <paramref name="dash"/>): true if it cut the move short.
    /// </summary>
    private static bool CancelsAt(Slot slot, int recoveryFrame, bool dash = false, bool two = false)
    {
        var d = new Duel(Rules, Kit(), Kit(), -450, 450);
        d.FavourOne(false);
        var me = two ? d.Two : d.One;
        me.GainQi(100);
        if (two) d.Step(None, P(slot)); else d.Step(P(slot), None);
        var t = me.Technique!;
        int hitEnd = t.StartupFrames + t.ActiveFrames;
        for (int g = 0; g < 300 && me.MoveFrame < hitEnd + recoveryFrame - 1 && me.State.IsInMove(); g++) d.Step(None, None);
        if (!me.State.IsInMove()) return false;
        var press = dash ? P(Slot.Cross) : None;
        var step = dash ? MoveInput.None : MoveInput.Step(StepDirection.Back);
        if (two) d.Step(None, press, MoveInput.None, step);
        else d.Step(press, None, step, MoveInput.None);
        return me.State == FighterState.QuickStep || dash && me.IsDashing && me.MoveFrame == 0;
    }

    [Fact]
    public void A_quick_step_or_qinggong_cuts_the_second_half_of_an_attacks_recovery()
    {
        // 罗汉拳 hit 1: 21 recovery frames, so from frame 11 (50%, rules dodge_cancel_pct).
        Assert.Equal(21, Book.Find("luohan_quan_1")!.RecoveryFrames);
        Assert.Equal(50, Rules.DodgeCancelPct);
        Assert.False(CancelsAt(Slot.Square, 10));
        Assert.True(CancelsAt(Slot.Square, 11));
        Assert.True(CancelsAt(Slot.Square, 11, dash: true));
        Assert.False(CancelsAt(Slot.Square, 10, dash: true));
        // 打穴冲指 missed: 60 recovery frames, so from 30. Halves its whiff (Chan).
        Assert.False(CancelsAt(Slot.L2, 29));
        Assert.True(CancelsAt(Slot.L2, 30));
        // 小擒拿手 missed: 32, so from 16.
        Assert.False(CancelsAt(Slot.R2, 15));
        Assert.True(CancelsAt(Slot.R2, 16));
    }

    [Theory]
    [InlineData(Slot.Circle)] // 铁砂掌
    [InlineData(Slot.R1)]     // 狮吼功
    public void Iron_palm_and_lion_roar_never_dodge_cancel(Slot slot)
    {
        var t = Kit()[slot]!;
        for (int f = 1; f < t.RecoveryFrames; f++)
        {
            Assert.False(CancelsAt(slot, f));
            Assert.False(CancelsAt(slot, f, dash: true));
        }
    }

    [Fact]
    public void Qinggong_and_lianqi_never_dodge_cancel()
    {
        foreach (var id in new[] { "qinggong_dash", "zongyun_ti", "xianliao_shu", "yijinjing" })
            Assert.False(Book.Find(id)!.DodgeCancel, id);
        foreach (var t in Book.All.Where(t => t.Category is Category.Waigong or Category.Dianxue or Category.Qinna or Category.Fangshen))
            // (虎鹤双形, Chan 2026-12-23: only late in its last hit's recovery, its weakness.)
            Assert.True(t.DodgeCancel == (t.Id is not ("huhe_shuangxing_1" or "huhe_shuangxing_2")), t.Id);
        // A dash's recovery: no quick step out of it.
        Assert.False(CancelsAt(Slot.Cross, Book.Find("qinggong_dash")!.RecoveryFrames - 1));
    }

    [Fact]
    public void Opponents_never_dodge_cancel()
    {
        Assert.True(CancelsAt(Slot.Square, 15));
        Assert.False(CancelsAt(Slot.Square, 15, two: true));
        Assert.False(CancelsAt(Slot.Square, 15, dash: true, two: true));
    }

    [Fact]
    public void Wuxiang_hit_1_still_cuts_its_whole_recovery_short()
    {
        // evade_cancel (Chan, 无相劫指 hit 1) opens the whole recovery, not only the second half.
        Assert.True(CancelsAt(Slot.L1, 1));
        Assert.True(CancelsAt(Slot.L1, 1, dash: true));
    }

    // ---------------------------------------------------------------- combo hits taken

    [Fact]
    public void Combo_hits_taken_count_the_hits_in_a_row_and_end_when_free()
    {
        var d = new Duel(Rules, Kit(), new Loadout(Book), 0, 110);
        d.FavourOne(false);
        var counts = new List<int>();
        int seen = 0;
        for (int i = 0; i < 200 && seen < 4; i++)
        {
            var hits = d.Step(i < 120 ? P(Slot.Square) : None, None);
            if (hits.Any(h => h.Landed)) { seen++; counts.Add(d.Two.ComboHitsTaken); }
        }
        Assert.Equal(new[] { 1, 2, 3, 4 }, counts);
        for (int g = 0; g < 200 && d.Two.IsReeling; g++) d.Step(None, None);
        d.Step(None, None);
        Assert.Equal(0, d.Two.ComboHitsTaken);
    }

    // ---------------------------------------------------------------- the opponent gets out of a long combo

    /// <summary>
    /// You play one 罗汉拳 string (hits 1-4, mashed) on the brain (Two) from 110 cm: while it stands there, or (<paramref name="interrupt"/>)
    /// as its 打穴冲指 winds up. The most hits in a row your combo landed before it got out (4 if it never did). <paramref name="exhaust"/>:
    /// its stamina runs out as your first hit lands.
    /// </summary>
    private static int HitsBeforeEscape(int escapeHits, int escapeHitsFree, bool interrupt, bool exhaust = false)
    {
        var its = Kit();
        if (interrupt) its.Assign(Slot.Circle, Book.Find("fengxue")!); // a slow wind-up your hits can stop (铁砂掌 has hyper armor)
        var d = new Duel(Rules, Kit(), its, 0, 110);
        d.FavourOne(false);
        var style = new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, escapeHits: escapeHits, escapeHitsFree: escapeHitsFree);
        var brain = new Brain(style, 3);
        int most = 0;
        bool started = false;
        for (int i = 0; i < 300 && !d.IsOver; i++)
        {
            var b = brain.Think(d, Side.Two);
            var two = interrupt && i == 0 ? P(Slot.Circle) : b.Slots;
            bool mash = (interrupt ? i >= 1 : i >= 0) && (d.One.Technique == null ? !started : d.One.Technique.Id != "luohan_quan_4");
            started |= mash;
            bool landed = d.Step(mash ? P(Slot.Square) : None, two, MoveInput.None, b.Move).Any(h => h.Landed && h.Attacker == Side.One);
            if (landed && most == 0 && exhaust) d.Two.LoseStamina(d.Two.Stamina);
            most = Math.Max(most, d.Two.ComboHitsTaken);
        }
        return most;
    }

    [Fact]
    public void Caught_doing_nothing_it_steps_out_after_escape_hits_free()
    {
        Assert.Equal(4, HitsBeforeEscape(0, 0, interrupt: false));
        Assert.Equal(2, HitsBeforeEscape(0, 2, interrupt: false));
        Assert.Equal(3, HitsBeforeEscape(2, 3, interrupt: false));
    }

    [Fact]
    public void Caught_attacking_it_steps_out_after_escape_hits()
    {
        Assert.Equal(4, HitsBeforeEscape(0, 1, interrupt: true));
        Assert.Equal(2, HitsBeforeEscape(2, 1, interrupt: true));
    }

    [Fact]
    public void Out_of_breath_it_cant_step_out()
    {
        Assert.Equal(1, HitsBeforeEscape(0, 1, interrupt: false));
        Assert.Equal(4, HitsBeforeEscape(0, 1, interrupt: false, exhaust: true));
    }

    // ---------------------------------------------------------------- the opponent's own chains

    /// <summary>The brain (Two) starts 罗汉拳 on you from 110 cm with full Qi and chains every link: what it went on into after hit 4.</summary>
    private static string BrainFollowUp(int crossChain)
    {
        var d = new Duel(Rules, new Loadout(Book), Kit(), 0, 110);
        d.Two.GainQi(100);
        var brain = new Brain(new BrainStyle("test", "test", 0, 10, 0, 0, 100, 0, 0, 0, 0, 0, 0, crossChain: crossChain), 3);
        bool afterFour = false;
        for (int i = 0; i < 200; i++)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(None, i == 0 ? P(Slot.Square) : b.Slots, MoveInput.None, b.Move);
            if (d.Two.Technique?.Id == "luohan_quan_4") afterFour = true;
            else if (afterFour) return d.Two.Technique?.Id ?? "";
        }
        return "";
    }

    [Fact]
    public void At_the_end_of_its_string_a_brain_may_chain_on_into_a_finisher()
    {
        // 罗汉拳 1-4 then 狮吼功 5 (reaches 220 cm); the slower 铁砂掌 5 is out of reach after hit 4's knockback.
        Assert.Equal("shihou_gong", BrainFollowUp(100));
        Assert.Equal("", BrainFollowUp(0));
    }

    // ---------------------------------------------------------------- the sheets

    [Fact]
    public void Every_attack_has_a_chain_number_and_window_and_numbers_climb_along_strings()
    {
        var expected = new Dictionary<string, int>
        {
            ["luohan_quan_1"] = 1, ["luohan_quan_2"] = 2, ["luohan_quan_3"] = 3, ["luohan_quan_4"] = 4,
            // Chan's 罗汉拳 rework: the hits its levels add keep the number of the hit they stand in for; the 5th hits are 5.
            ["luohan_quan_1c"] = 1, ["luohan_quan_4c"] = 4, ["luohan_quan_f1"] = 1, ["luohan_quan_s1"] = 1, ["luohan_quan_s2"] = 2,
            ["luohan_quan_5a"] = 5, ["luohan_quan_5b1"] = 5, ["luohan_quan_5b2"] = 5, ["luohan_quan_5b3"] = 5,
            ["huxing_quan_1"] = 1, ["huxing_quan_2"] = 2, ["huxing_quan_3"] = 3,
            // 虎形拳's levels (Chan, 2026-12-17): the same, the double punch both 2, the claw sweeps 2 and 3, the 4th hits 4.
            ["huxing_quan_1c"] = 1, ["huxing_quan_1h"] = 1, ["huxing_quan_f2a"] = 2, ["huxing_quan_f2b"] = 2, ["huxing_quan_s2"] = 2,
            ["huxing_quan_s3"] = 3, ["huxing_quan_4a1"] = 4, ["huxing_quan_4a2"] = 4, ["huxing_quan_4a3"] = 4, ["huxing_quan_4a4"] = 4,
            ["huxing_quan_4b"] = 4,
            // 鹤形拳 (Chan): the ready stance has none; the count starts at the kick it unleashes.
            ["hexing_quan_2"] = 1, ["hexing_quan_3"] = 2, ["hexing_quan_4"] = 3, ["hexing_quan_2a"] = 1, ["hexing_quan_2b"] = 1, ["hexing_quan_4a"] = 4, ["hexing_quan_4b"] = 4,
            ["tongbei_quan_1"] = 1, ["tongbei_quan_2"] = 2, ["tongbei_quan_3"] = 3, ["tongbei_quan_4"] = 4,
            ["tongbei_quan_1a"] = 1, ["tongbei_quan_1b"] = 1, ["tongbei_quan_4a"] = 5, ["tongbei_quan_4b"] = 5, // 通背拳 (Chan, 2026-12-26)
            // 虎鹤双形 (Chan, 2026-12-23): the finisher the two share, all three hits of its one press 5.
            ["huhe_shuangxing_1"] = 5, ["huhe_shuangxing_2"] = 5, ["huhe_shuangxing_3"] = 5,
            ["saotang_tui_1"] = 1, ["saotang_tui_2"] = 2, ["saotang_tui_c"] = 5,
            // Its Lv4 3rd kicks (Chan, 2026-12-24): finishers.
            ["saotang_tui_4a"] = 5, ["saotang_tui_4b"] = 5,
            ["tiesha_zhang"] = 5, ["shihou_gong"] = 5, ["fengxue"] = 1, ["wuxiang_zhi_1"] = 2, ["wuxiang_zhi_2"] = 3,
            ["qinna_shou"] = 4, ["longzhua_shou"] = 2,
        };
        foreach (var t in Book.All)
        {
            Assert.Equal(expected.TryGetValue(t.Id, out var n) ? n : 0, t.ChainNumber);
            if (t.Chains && !t.IsGrab) Assert.True(t.ChainWindowFrames > 0, t.Id);
        }
    }

    /// <summary>The real technique sheet with <paramref name="column"/> of row <paramref name="id"/> set to <paramref name="value"/>.</summary>
    private static TechniqueCsv.Result SheetWith(string id, string column, string value)
    {
        var lines = SheetText.Split('\n').ToList();
        int h = lines.FindIndex(l => l.StartsWith("id,name,"));
        int c = lines[h].TrimEnd('\r').Split(',').ToList().IndexOf(column);
        int r = lines.FindIndex(l => l.StartsWith(id + ","));
        var cells = lines[r].TrimEnd('\r').Split(',').ToList();
        while (cells.Count <= c) cells.Add("");
        cells[c] = value;
        lines[r] = string.Join(",", cells);
        return TechniqueCsv.Parse(string.Join("\n", lines));
    }

    [Theory]
    [InlineData("luohan_quan_2", "chain", "1", "must be higher than 1")]
    [InlineData("luohan_quan_3", "chain", "", "number every hit of a string, or none")]
    [InlineData("qinggong_dash", "chain", "1", "only an attack")]
    [InlineData("tiesha_zhang", "chain", "6", "must be from 1")]
    [InlineData("yijinjing", "dodge_cancel", "true", "can't be dodge-cancelled")]
    public void The_sheet_rejects_bad_chain_numbers(string id, string column, string value, string expected)
    {
        var r = SheetWith(id, column, value);
        Assert.Contains(r.Errors, e => e.Contains(expected));
    }

    [Fact]
    public void The_brain_and_run_sheets_set_the_escape_counts()
    {
        var brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        Assert.Equal((0, 12, 9), (brains.Find("novice")!.CrossChain, brains.Find("novice")!.EscapeHits, brains.Find("novice")!.EscapeHitsFree));
        // (No chains across its strings since they are its own: Chan, 2026-12-25.)
        Assert.Equal((0, 10, 7), (brains.Find("monk")!.CrossChain, brains.Find("monk")!.EscapeHits, brains.Find("monk")!.EscapeHitsFree));
        Assert.Equal((60, 8, 6), (brains.Find("master")!.CrossChain, brains.Find("master")!.EscapeHits, brains.Find("master")!.EscapeHitsFree));
        var run = Runs.RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;
        Assert.Equal((6, 4), (run.BossEscapeHits, run.BossEscapeHitsFree));
        var brain = new Brain(brains.Find("master")!, 1).WithEscapeHits(run.BossEscapeHits, run.BossEscapeHitsFree);
        Assert.Equal((6, 4), (brain.EscapeHits, brain.EscapeHitsFree));
    }
}
