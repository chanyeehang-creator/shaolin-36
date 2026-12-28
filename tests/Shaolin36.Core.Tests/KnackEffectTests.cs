using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The other 11 窍门 knacks (the roguelike update, Phase 6c), each with the numbers on knacks.csv (Chan's design, with the
/// defaults Chan agreed): 山穷仙境 身轻如燕 破功厉拳 擒王气崩 阳气神功 濒死逢生 内劲惊天 解穴奇才 绝境坚金 气若泰山 睿眼看破.
/// </summary>
public class KnackEffectTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly KnackSheet Knacks = KnackCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("knacks.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;
    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    /// <summary>罗汉拳 □, 铁砂掌 △, 打穴冲指 ○, 瞬身术 ✕, 少林柔掌 L1, 佛心法 R1, 小擒拿手 R2, 狮吼功 L2; with <paramref name="knacks"/>.</summary>
    private static Loadout Kit(params string[] knacks)
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, T("luohan_quan_1"));
        l.Assign(Slot.Triangle, T("tiesha_zhang"));
        l.Assign(Slot.Circle, T("fengxue"));
        l.Assign(Slot.Cross, T("qinggong_dash"));
        l.Assign(Slot.L1, T("timed_parry"));
        l.Assign(Slot.R1, T("xianliao_shu"));
        l.Assign(Slot.R2, T("qinna_shou"));
        l.Assign(Slot.L2, T("shihou_gong"));
        foreach (var id in knacks) l.AddKnack(Knacks.Find(id)!);
        return l;
    }

    /// <summary>You (with <paramref name="knacks"/>) and a plain opponent, <paramref name="apart"/> cm apart.</summary>
    private static Duel At(int apart, params string[] knacks) => new(Rules, Kit(knacks), Kit(), 0, apart);

    private static Fighter You(params string[] knacks) => At(450, knacks).One;

    /// <summary>Step until <paramref name="done"/> (or 400 ticks), pressing <paramref name="first"/> on the first.</summary>
    private static void Play(Duel d, SlotInput first, Func<Duel, bool> done)
    {
        d.Step(first, None);
        for (int g = 0; g < 400 && !done(d); g++) d.Step(None, None);
    }

    // ---------------------------------------------------------------- 山穷仙境

    [Fact]
    public void Shanqiong_xianjing_turns_the_full_Qi_icons_into_stamina_from_3_icons()
    {
        // 4.1 icons (41 tenths): the 4 full icons go, 5 stamina each; the icon still charging stays (Chan, 2026-12-21).
        var f = You(KnackIds.ShanqiongXianjing);
        f.GainQi(41);
        f.LoseStamina(f.Stamina);
        Assert.False(f.IsExhausted);
        Assert.Equal(20, f.Stamina);
        Assert.Equal(1, f.Qi);
        Assert.Equal(20, f.SecondWindThisTick);

        // Exactly 3 icons is enough.
        var thirty = You(KnackIds.ShanqiongXianjing);
        thirty.GainQi(30);
        thirty.LoseStamina(thirty.Stamina);
        Assert.False(thirty.IsExhausted);
        Assert.Equal(15, thirty.Stamina);

        // Under 3 full icons (Chan: a few Qi from a hit mustn't refill you forever): exhausted as usual, and the Qi stays.
        var short29 = You(KnackIds.ShanqiongXianjing);
        short29.GainQi(29);
        short29.LoseStamina(short29.Stamina);
        Assert.True(short29.IsExhausted);
        Assert.Equal(29, short29.Qi);
        Assert.Equal(0, short29.SecondWindThisTick);
        var plain = You();
        plain.GainQi(40);
        plain.LoseStamina(plain.Stamina);
        Assert.True(plain.IsExhausted);
        Assert.Equal(40, plain.Qi);
    }

    [Fact]
    public void Shanqiong_xianjing_looks_at_the_Qi_a_move_left()
    {
        // 狮吼功 costs 15 stamina and 2 Qi icons, and pays its Qi first. With 10 stamina: 5.5 icons leave 3.5, whose 3 full
        // icons give 15 stamina; the half icon stays.
        var d = At(450, KnackIds.ShanqiongXianjing);
        d.One.GainQi(55);
        d.One.LoseStamina(d.One.Stamina - 10);
        d.Step(P(Slot.L2), None);
        Assert.Equal("shihou_gong", d.One.Technique!.Id);
        Assert.Equal(5, d.One.Qi);
        Assert.Equal(15, d.One.Stamina);
        Assert.False(d.One.IsExhausted);
        // 4.5 icons leave 2.5: only 2 full, under 3, so exhausted.
        var low = At(450, KnackIds.ShanqiongXianjing);
        low.One.GainQi(45);
        low.One.LoseStamina(low.One.Stamina - 10);
        low.Step(P(Slot.L2), None);
        Assert.Equal(25, low.One.Qi);
        Assert.True(low.One.IsExhausted);
    }

    // ---------------------------------------------------------------- 身轻如燕

    [Fact]
    public void Shenqing_ruyan_halves_the_quick_step_and_qinggong()
    {
        var light = You(KnackIds.ShenqingRuyan);
        Assert.Equal(3, light.QuickStepStamina); // 6 → 3
        Assert.Equal(8, light.StaminaCostOf(T("qinggong_dash"))); // 15 → 7.5, rounded up
        Assert.Equal(6, light.StaminaCostOf(T("luohan_quan_1")));
        Assert.Equal(6, You().QuickStepStamina);

        var d = At(450, KnackIds.ShenqingRuyan);
        d.Step(P(Slot.Cross), None);
        Assert.True(d.One.IsDashing || d.One.Technique?.IsDash == true);
        Assert.Equal(d.One.MaxStamina - 8, d.One.Stamina);
    }

    // ---------------------------------------------------------------- 破功厉拳

    [Fact]
    public void Pogong_liquan_drains_2_percent_of_max_stamina_a_waigong_hit()
    {
        int Left(params string[] knacks)
        {
            var d = At(100, knacks);
            Play(d, P(Slot.Square), x => x.Two.Hp < x.Two.MaxHp);
            Assert.True(d.Two.Hp < d.Two.MaxHp, "罗汉拳 hit 1 lands");
            return d.Two.Stamina;
        }
        Assert.Equal(Left() - 2, Left(KnackIds.PogongLiquan));
    }

    [Fact]
    public void Pogong_liquan_leaves_a_neigong_hit_alone()
    {
        int Left(params string[] knacks)
        {
            var d = At(100, knacks);
            d.One.GainQi(20);
            Play(d, P(Slot.Triangle), x => x.Two.Hp < x.Two.MaxHp);
            Assert.True(d.Two.Hp < d.Two.MaxHp, "铁砂掌 lands");
            return d.Two.Stamina;
        }
        Assert.Equal(Left(), Left(KnackIds.PogongLiquan));
    }

    // ---------------------------------------------------------------- 擒王气崩

    [Fact]
    public void Qinwang_qibeng_drains_30_percent_of_their_Qi_with_the_throw()
    {
        int Left(params string[] knacks)
        {
            var d = At(80, knacks);
            d.Two.GainQi(50);
            Play(d, P(Slot.R2), x => x.Two.Hp < x.Two.MaxHp);
            Assert.True(d.Two.Hp < d.Two.MaxHp, "the throw lands");
            return d.Two.Qi;
        }
        Assert.Equal(Left() - 15, Left(KnackIds.QinwangQibeng));
    }

    // ---------------------------------------------------------------- 阳气神功

    private static readonly RunSheet Sheet = RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;

    [Fact]
    public void Yangqi_shengong_heals_10_percent_of_max_HP_on_a_win()
    {
        var run = new Run(Sheet, Rules, Book, Book.Learnable.ToList(), 3, null, Knacks);
        run.ChooseStarter(0);
        run.Place(Slot.Square);
        run.Player.AddKnack(Knacks.Find(KnackIds.YangqiShengong)!);
        run.EnterDoor(0); // chamber 1 teaches a move: no heal of its own
        var duel = run.StartFight();
        duel.One.TakeHit(50, 0);
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
        Assert.Equal(60, run.Hp);
        Assert.Equal(10, run.LastHeal);
    }

    // ---------------------------------------------------------------- 濒死逢生

    [Fact]
    public void Binsi_fengsheng_turns_the_full_Qi_icons_into_HP_once_a_fight()
    {
        // 3.1 icons: the 3 full icons heal 5 HP each; the icon still charging stays (Chan, 2026-12-21).
        var f = You(KnackIds.BinsiFengsheng);
        f.GainQi(31);
        f.TakeHit(f.Hp, 0);
        Assert.False(f.IsDown);
        Assert.Equal(15, f.Hp);
        Assert.Equal(1, f.Qi);
        Assert.Equal(15, f.LastStandThisTick);
        // Once a fight.
        f.GainQi(40);
        f.TakeHit(f.Hp, 0);
        Assert.True(f.IsDown);
    }

    [Fact]
    public void Binsi_fengsheng_needs_a_full_Qi_icon()
    {
        var f = You(KnackIds.BinsiFengsheng);
        f.GainQi(9);
        f.TakeHit(f.Hp, 0);
        Assert.True(f.IsDown);
        Assert.True(You().Hp > 0);
    }

    // ---------------------------------------------------------------- 内劲惊天

    [Fact]
    public void Neijin_jingtian_makes_neigong_free_at_half_Qi_or_more()
    {
        var d = At(450, KnackIds.NeijinJingtian);
        d.One.GainQi(49);
        Assert.Equal(20, d.One.StaminaCostOf(T("tiesha_zhang")));
        d.One.GainQi(1);
        Assert.Equal(0, d.One.StaminaCostOf(T("tiesha_zhang")));
        Assert.Equal(6, d.One.StaminaCostOf(T("luohan_quan_1")));
        // Checked before the move pays its Qi: 铁砂掌 at 50 Qi spends 20 and is still free.
        d.Step(P(Slot.Triangle), None);
        Assert.True(d.One.Empowered);
        Assert.Equal(30, d.One.Qi);
        Assert.Equal(d.One.MaxStamina, d.One.Stamina);
        Assert.Equal(20, You().StaminaCostOf(T("tiesha_zhang")));
    }

    // ---------------------------------------------------------------- 解穴奇才

    [Fact]
    public void Jiexue_qicai_halves_dianxue_effects_on_you()
    {
        var f = You(KnackIds.JiexueQicai);
        f.Seal(300);
        f.Cripple(121);
        f.SealNeigong(60);
        Assert.Equal(150, f.SealedFrames);
        Assert.Equal(61, f.CrippledFrames);
        Assert.Equal(30, f.NeigongSealedFrames);
        var stone = You(KnackIds.JiexueQicai);
        stone.Petrify(90);
        Assert.Equal(45, stone.PetrifiedFrames);
        var plain = You();
        plain.Seal(300);
        Assert.Equal(300, plain.SealedFrames);
    }

    [Fact]
    public void Jiexue_qicai_shows_in_the_hit_event()
    {
        // Their 打穴冲指 seals you for half its time, and the event says so.
        var d = new Duel(Rules, Kit(KnackIds.JiexueQicai), Kit(), 0, 100);
        HitEvent? seal = null;
        d.Step(None, P(Slot.Circle));
        for (int g = 0; g < 200 && seal == null; g++)
            seal = d.Step(None, None).FirstOrDefault(h => h.Attacker == Side.Two && h.Landed);
        Assert.NotNull(seal);
        Assert.Equal(T("fengxue").SealFrames / 2, seal!.SealFrames);
        Assert.InRange(d.One.SealedFrames, 1, T("fengxue").SealFrames / 2);
    }

    // ---------------------------------------------------------------- 绝境坚金

    [Fact]
    public void Juejing_jianjin_cuts_fangshen_stamina_at_30_percent_HP_or_less()
    {
        var f = You(KnackIds.JuejingJianjin);
        Assert.Equal(10, f.StaminaCostOf(T("timed_parry")));
        int low = f.MaxHp * 30 / 100;
        f.TakeHit(f.MaxHp - low - 1, 0); // just above 30%
        Assert.Equal(10, f.StaminaCostOf(T("timed_parry")));
        f.TakeHit(1, 0); // 30% (rounded down)
        Assert.Equal(7, f.StaminaCostOf(T("timed_parry")));
        Assert.Equal(7, f.GuardStamina(10));
        Assert.Equal(6, f.StaminaCostOf(T("luohan_quan_1")));
        Assert.Equal(1, f.GuardStamina(1));
    }

    // ---------------------------------------------------------------- 气若泰山

    [Fact]
    public void Qiruo_taishan_cuts_damage_through_a_lianqi_wind_up_and_channel()
    {
        var d = At(450, KnackIds.QiruoTaishan);
        d.One.GainQi(20);
        d.Step(P(Slot.R1), None);
        Assert.Equal("xianliao_shu", d.One.Technique!.Id);
        Assert.Equal(7, d.One.DamageTaken(10));
        for (int g = 0; g < 400 && d.One.State != FighterState.Recovery && d.One.State.IsInMove(); g++)
        {
            if (d.One.State == FighterState.Active) Assert.Equal(7, d.One.DamageTaken(10));
            d.Step(None, None);
        }
        if (d.One.State == FighterState.Recovery) Assert.Equal(10, d.One.DamageTaken(10));
        // Not in other moves.
        var punch = At(450, KnackIds.QiruoTaishan);
        punch.Step(P(Slot.Square), None);
        Assert.Equal(10, punch.One.DamageTaken(10));
    }

    // ---------------------------------------------------------------- 睿眼看破

    [Fact]
    public void Ruiyan_kanpo_stretches_the_timing_windows()
    {
        Assert.Equal(150, You(KnackIds.RuiyanKanpo).WindowPct);
        Assert.Equal(100, You().WindowPct);

        var parry = T("timed_parry");
        int lastPerfect = parry.PerfectParryStart + parry.PerfectParryFrames - 1;
        int stretched = parry.PerfectParryStart + Technique.Stretch(parry.PerfectParryFrames, 150) - 1;
        Assert.True(stretched > lastPerfect);
        Assert.False(parry.IsInPerfectParry(stretched));
        Assert.Equal(parry.IsParrying(stretched), parry.IsInPerfectParry(stretched, 150));
        Assert.Equal(ParryOutcome.Parried, Parry.Resolve(parry, lastPerfect + 1, T("luohan_quan_1")));
        Assert.Equal(ParryOutcome.PerfectParry, Parry.Resolve(parry, lastPerfect + 1, T("luohan_quan_1"), 150));

        var palm = T("tiesha_zhang");
        int pastPerfect = palm.ClashWindowStart + palm.PerfectClashFrames;
        Assert.True(palm.IsInClashWindow(pastPerfect));
        Assert.False(palm.IsInPerfectClash(pastPerfect));
        Assert.True(palm.IsInPerfectClash(pastPerfect, 150));
        Assert.Equal(ClashOutcome.PerfectClash, Clash.Resolve(T("luohan_quan_1"), palm, pastPerfect, 150));

        // 铁砂掌's early dodge window is the last half of its wind-up (18 of 36 frames): stretched, 27. Most strikes' already
        // cover the whole wind-up, so it can't grow.
        int early = palm.StartupFrames - palm.DodgeWindowFrames - 1;
        Assert.False(palm.InDodgeWindow(early));
        Assert.True(palm.InDodgeWindow(early, 150));
        Assert.False(palm.InDodgeWindow(palm.StartupFrames - Technique.Stretch(palm.DodgeWindowFrames, 150) - 1, 150));
        var jab = T("luohan_quan_1");
        Assert.True(jab.InDodgeWindow(0) && jab.InDodgeWindow(0, 150));
    }
}
