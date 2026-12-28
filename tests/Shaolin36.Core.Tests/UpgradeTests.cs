using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Skill levels (Chan's Lv1-3, pick A or B, docs/action list.docx): the upgrades.csv sheet, what each effect does to a hit, and
/// a loadout playing its upgraded hits in a real duel.
/// </summary>
public class UpgradeTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeCsv.Result Sheet = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv")));

    private static Technique T(string id) => Book.Find(id)!;

    private static readonly SlotInput None = SlotInput.None;

    private static SkillOption Option(string move, int level, params string[] effects) =>
        new(move, level, 'A', "test", effects.Select(e => UpgradeCsv.ParseEffect(e, out _)!).ToList());

    private static Loadout With(params (Slot slot, string id)[] moves)
    {
        var l = new Loadout(Book);
        foreach (var (slot, id) in moves) l.Assign(slot, T(id));
        return l;
    }

    private static List<HitEvent> RunTo(Duel d, int tick, Func<int, SlotInput>? one = null, Func<int, SlotInput>? two = null)
    {
        var all = new List<HitEvent>();
        while (d.Tick <= tick && !d.IsOver) { int t = d.Tick; all.AddRange(d.Step(one?.Invoke(t) ?? None, two?.Invoke(t) ?? None)); }
        return all;
    }

    private static Func<int, SlotInput> At(int tick, Slot slot) => t => t == tick ? SlotInput.Press(slot) : None;
    private static Func<int, SlotInput> Holding(Slot slot) => t => t == 0 ? SlotInput.Press(slot) : SlotInput.Hold(slot);

    // ---------------------------------------------------------------- the sheet

    [Fact]
    public void The_sheet_has_A_and_B_levels_for_all_17_moves_three_each_and_four_for_the_waigong_and_passes_the_check()
    {
        Assert.True(Sheet.Ok, string.Join("\n", Sheet.Errors));
        var s = Sheet.Sheet!;
        Assert.Empty(s.Check(Book));
        var moves = s.Options.Select(o => o.MoveId).Distinct().ToList();
        Assert.Equal(17, moves.Count); // 鹤形拳 since 2026-12-24, 通背拳 2026-12-28
        // Chan's 罗汉拳 rework (Dec 2026): it levels up four times, and so do 虎形拳 (2026-12-17), 鹤形拳 and 扫堂腿 (2026-12-24); the rest three.
        Assert.All(moves, m => Assert.Equal(m == "luohan_quan_1" || m == "huxing_quan_1" || m == "hexing_quan_1" || m == "saotang_tui_1" || m == "tongbei_quan_1" ? 4 : 3, s.MaxLevel(m)));
        Assert.Equal(17 * 3 * 2 + 5 * 2, s.Options.Count);
        Assert.All(s.Options, o => Assert.False(string.IsNullOrWhiteSpace(o.Text)));
    }

    [Fact]
    public void A_level_is_ready_only_when_both_its_options_are_built()
    {
        var s = Sheet.Sheet!;
        Assert.True(s.IsReady("qinggong_dash", 1));
        Assert.True(s.IsReady("shihou_gong", 1)); // attack down / defense down (Phase 4)
        Assert.True(s.IsReady("luohan_quan_1", 3));
        Assert.False(s.IsReady("qinggong_dash", 4)); // no such level
        Assert.True(s.IsReady("wuxiang_zhi_1", 3));

        // An option with no effects isn't built, and holds its level back.
        var half = UpgradeCsv.Parse("move,level,option,text,effects\nfengxue,1,A,x,lunge_pct=130\nfengxue,1,B,x,\n").Sheet!;
        Assert.False(half.IsReady("fengxue", 1));
    }

    [Fact]
    public void Bad_rows_are_caught_with_their_line()
    {
        const string header = "move,level,option,text,effects\n";
        void Bad(string row, string expected)
        {
            var r = UpgradeCsv.Parse(header + row);
            Assert.False(r.Ok);
            Assert.Contains(r.Errors, e => e.StartsWith("line 2") && e.Contains(expected));
        }
        Bad("fengxue,1,A,x,speediness=120", "'speediness' is not an effect");
        Bad("fengxue,1,A,x,damage_pct=0", "percentage of 0");
        Bad("fengxue,1,A,x,knockdown=2", "1 to switch it on");
        Bad("fengxue,1,A,x,damage_pct=lots", "whole number");
        Bad("fengxue,1,A,x,damage_pct", "key=value");
        Bad("fengxue,1,C,x,", "A or B");
        Bad("fengxue,0,A,x,", "1 or more");
        Bad(",1,A,x,", "no move id");
        var twice = UpgradeCsv.Parse(header + "fengxue,1,A,x,\nfengxue,1,A,y,");
        Assert.Contains(twice.Errors, e => e.StartsWith("line 3") && e.Contains("again"));
        Assert.False(UpgradeCsv.Parse("move,level,choice,text,effects\n").Ok);
        Assert.False(UpgradeCsv.Parse("").Ok);
    }

    [Fact]
    public void The_check_catches_rows_that_dont_fit_the_techniques()
    {
        List<string> Check(string rows) =>
            UpgradeCsv.Parse("move,level,option,text,effects\n" + rows).Sheet!.Check(Book);
        Assert.Contains(Check("nope,1,A,x,\nnope,1,B,x,"), e => e.Contains("nope: no such technique"));
        Assert.Contains(Check("luohan_quan_2,1,A,x,\nluohan_quan_2,1,B,x,"), e => e.Contains("later hit"));
        Assert.Contains(Check("fengxue,1,A,x,"), e => e.Contains("fengxue Lv1: needs exactly one option A and one option B"));
        Assert.Contains(Check("fengxue,2,A,x,\nfengxue,2,B,x,"), e => e.Contains("fengxue Lv1"));
        Assert.Contains(Check("luohan_quan_1,1,A,x,damage_pct@huxing_quan_1=150\nluohan_quan_1,1,B,x,"), e => e.Contains("isn't a hit"));
        // A level that would push a number past techniques.csv's limits.
        Assert.Contains(Check("fengxue,1,A,x,seal_pct=1000\nfengxue,1,B,x,"), e => e.Contains("'seal'"));
        Assert.Contains(Check("timed_parry,1,A,x,active_pct=10\ntimed_parry,1,B,x,"), e => e.Contains("'perfect_parry'"));
        Assert.Empty(Check("fengxue,1,A,x,seal_pct=200\nfengxue,1,B,x,"));
    }

    // ---------------------------------------------------------------- effects on a hit

    [Fact]
    public void Each_effect_changes_its_number_on_a_copy_and_leaves_the_sheet_alone()
    {
        UpgradeEffect E(string token) => UpgradeCsv.ParseEffect(token, out _)!;
        var finger = T("wuxiang_zhi_1");
        var up = TechniqueUpgrades.Apply(finger, new[] { E("damage_pct=140"), E("stamina_pct=67"), E("knockback_pct=300") });
        Assert.Equal((5, 12, 3), (finger.Damage, finger.StaminaCost, finger.KnockbackCm));
        Assert.Equal((7, 8, 9), (up.Damage, up.StaminaCost, up.KnockbackCm)); // rounded half up
        Assert.Equal((finger.Id, finger.Next, finger.Category), (up.Id, up.Next, up.Category));
        Assert.NotSame(finger, up);

        // A move that cost stamina never becomes free.
        Assert.Equal(1, TechniqueUpgrades.Apply(T("luohan_quan_1"), new[] { E("stamina_pct=1") }).StaminaCost);
        Assert.Equal(10, TechniqueUpgrades.Apply(T("shihou_gong"), new[] { E("qi_cost=1") }).QiCost); // 1 icon, in tenths
        // I-frames all through the wind-up.
        var tiger = TechniqueUpgrades.Apply(T("huxing_quan_1"), new[] { E("invincible_startup=1") });
        Assert.Equal(T("huxing_quan_1").StartupFrames, tiger.InvincibleFrames);
        Assert.True(TechniqueUpgrades.Apply(T("longzhua_shou"), new[] { E("knockdown=1") }).Knockdown);
        Assert.True(TechniqueUpgrades.Apply(T("fengxue"), new[] { E("evade_cancel=1") }).EvadeCancel);
        var buff = TechniqueUpgrades.Apply(T("yijinjing"), new[] { E("buff_damage_add=10"), E("buff_frames_add=60") });
        Assert.Equal((160, 660), (buff.BuffDamagePct, buff.BuffFrames));
        var guard = TechniqueUpgrades.Apply(T("yingqi_gong"), new[] { E("block_through_pct=50"), E("block_stamina_pct=50") });
        Assert.Equal((50, 50), (guard.Level.BlockThroughPct, guard.Level.BlockStaminaPct));
        Assert.Same(LevelEffects.None, T("yingqi_gong").Level);
        Assert.Equal(338, TechniqueUpgrades.Apply(T("qinggong_dash"), new[] { E("dash_pct=130") }).DashCm);
        Assert.Equal(48, TechniqueUpgrades.Apply(T("xianliao_shu"), new[] { E("active_pct=80") }).ActiveFrames);
        Assert.Equal(24, TechniqueUpgrades.Apply(T("xianliao_shu"), new[] { E("heal_pct=120") }).Heal);
        Assert.Throws<ArgumentException>(() => TechniqueUpgrades.Apply(finger, new[] { new UpgradeEffect("speediness", 120) }));
    }

    // ---------------------------------------------------------------- a loadout's levels

    [Fact]
    public void Levels_go_in_order_on_their_own_move_and_stack_on_the_hits_they_name()
    {
        var l = With((Slot.Circle, "wuxiang_zhi_1"));
        var s = Sheet.Sheet!;
        var finger = T("wuxiang_zhi_1");
        Assert.Throws<ArgumentException>(() => l.AddPick(finger, s.At("wuxiang_zhi_1", 2)[0])); // Lv2 before Lv1
        Assert.Throws<ArgumentException>(() => l.AddPick(finger, s.At("fengxue", 1)[0])); // another move's level

        l.AddPick(finger, s.At("wuxiang_zhi_1", 1)[0]); // both hits +40% damage
        l.AddPick(finger, s.At("wuxiang_zhi_1", 2)[1]); // 2nd hit pushes 3x as far
        Assert.Equal(2, l.LevelOf(finger));
        Assert.Equal(new[] { "Lv1 A", "Lv2 B" }, l.PicksOf(finger).Select(p => p.Label));
        var one = l.Effective(finger);
        var two = l.Effective(T("wuxiang_zhi_2"));
        Assert.Equal((7, 3), (one.Damage, one.KnockbackCm));
        Assert.Equal((7, 60), (two.Damage, two.KnockbackCm));
        Assert.Same(one, l.Effective(finger)); // the same copy every time

        // Another fighter's 无相劫指 is untouched, and so is a move with no levels.
        var other = With((Slot.Circle, "wuxiang_zhi_1"));
        Assert.Same(finger, other.Effective(finger));
        Assert.Same(T("fengxue"), l.Effective(T("fengxue")));
    }

    [Fact]
    public void A_level_on_one_hit_of_a_string_leaves_the_others_alone()
    {
        var l = With((Slot.Square, "huxing_quan_1"));
        l.AddPick(T("huxing_quan_1"), Sheet.Sheet!.At("huxing_quan_1", 1)[0]); // levels go in order: Lv1 A (the charge) first
        l.AddPick(T("huxing_quan_1"), Sheet.Sheet!.At("huxing_quan_1", 2)[1]); // the first hit goes through blocks (Chan, 2026-12-17)
        Assert.True(l.Effective(T("huxing_quan_1")).Level.Unblockable);
        Assert.Same(T("huxing_quan_2"), l.Effective(T("huxing_quan_2")));
        Assert.Same(T("huxing_quan_3"), l.Effective(T("huxing_quan_3")));
    }

    // ---------------------------------------------------------------- in a duel

    [Fact]
    public void A_damage_level_hits_harder_in_a_fight()
    {
        var l = With((Slot.Square, "luohan_quan_1"));
        l.AddPick(T("luohan_quan_1"), Option("luohan_quan_1", 1, "damage_pct=200"));
        var d = new Duel(Rules, l, new Loadout(Book), 0, 100);
        var hit = Assert.Single(RunTo(d, 39, one: At(0, Slot.Square)));
        Assert.True(hit.Landed);
        Assert.Equal(12, hit.Damage); // 6 x 2
    }

    [Fact]
    public void A_stamina_level_makes_the_move_cheaper()
    {
        var l = With((Slot.L1, "timed_parry"));
        l.AddPick(T("timed_parry"), Sheet.Sheet!.At("timed_parry", 1)[0]); // 50% less stamina
        var d = new Duel(Rules, l, new Loadout(Book), 0, 500);
        d.Step(SlotInput.Press(Slot.L1), None);
        Assert.Equal(Rules.StaminaMax - 5, d.One.Stamina); // 10 -> 5
    }

    [Fact]
    public void A_qi_level_lets_the_roar_go_off_with_less_qi()
    {
        var plain = new Duel(Rules, With((Slot.Triangle, "shihou_gong")), new Loadout(Book), 0, 500, oneQi: 12);
        Assert.False(plain.One.CanAfford(T("shihou_gong")));

        var l = With((Slot.Triangle, "shihou_gong"));
        l.AddPick(T("shihou_gong"), Option("shihou_gong", 1, "qi_cost=1"));
        var d = new Duel(Rules, l, new Loadout(Book), 0, 500, oneQi: 12);
        Assert.True(d.One.CanAfford(T("shihou_gong")));
        d.Step(SlotInput.Press(Slot.Triangle), None);
        Assert.Equal("shihou_gong", d.One.Technique!.Id);
        Assert.Equal(2, d.One.Qi);
    }

    [Fact]
    public void Guard_levels_let_less_of_a_heavy_hit_through_and_cost_less_stamina_per_block()
    {
        var palm = T("tiesha_zhang");
        int plain = (palm.Damage * Rules.BlockHeavyDamagePct + 50) / 100;

        var through = With((Slot.L1, "yingqi_gong"));
        through.AddPick(T("yingqi_gong"), Sheet.Sheet!.At("yingqi_gong", 1)[1]); // 50% less through
        var d = new Duel(Rules, With((Slot.Triangle, "tiesha_zhang")), through, 0, 100, oneQi: 20);
        var hit = Assert.Single(RunTo(d, 40, one: At(0, Slot.Triangle), two: Holding(Slot.L1)));
        Assert.True(hit.Guarded);
        Assert.Equal((plain * 50 + 50) / 100, hit.Damage);

        var cheap = With((Slot.L1, "yingqi_gong"));
        cheap.AddPick(T("yingqi_gong"), Sheet.Sheet!.At("yingqi_gong", 1)[0]); // 50% less stamina per block
        var c = new Duel(Rules, With((Slot.Square, "luohan_quan_1")), cheap, 0, 100);
        var block = Assert.Single(RunTo(c, 14, one: At(0, Slot.Square), two: Holding(Slot.L1)));
        Assert.True(block.Guarded);
        Assert.Equal(Rules.StaminaMax - (Rules.BlockStaminaLight * 50 + 50) / 100, c.Two.Stamina); // 罗汉拳 1 is light (Chan)
    }

    [Fact]
    public void Wind_up_iframes_slip_a_strike_but_only_a_dash_earns_a_just_dodge()
    {
        // 罗汉拳's jab comes out on frame 13; 虎形拳 pressed on tick 2 is still winding up then.
        List<HitEvent> Fight(Loadout tiger, out Duel d)
        {
            d = new Duel(Rules, With((Slot.Square, "luohan_quan_1")), tiger, 0, 100, oneQi: 0, twoQi: 0);
            return RunTo(d, 16, one: At(0, Slot.Square), two: At(2, Slot.Square));
        }

        var plain = Fight(With((Slot.Square, "huxing_quan_1")), out var p);
        Assert.Contains(plain, h => h.Landed && h.Defender == Side.Two);

        var leveled = With((Slot.Square, "huxing_quan_1"));
        leveled.AddPick(T("huxing_quan_1"), Sheet.Sheet!.At("huxing_quan_1", 1)[0]); // levels go in order (a tap never charges)
        leveled.AddPick(T("huxing_quan_1"), Sheet.Sheet!.At("huxing_quan_1", 2)[0]); // 虎形拳 Lv2 A (Chan, 2026-12-17; was Lv1 A)
        var hits = Fight(leveled, out var d);
        Assert.DoesNotContain(hits, h => h.Defender == Side.Two);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
        Assert.Equal(0, d.Two.Qi); // no just dodge Qi
        Assert.Equal("huxing_quan_1", d.Two.Technique!.Id);
    }
}
