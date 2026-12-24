using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The hit, block, parry, dodge and grab effects skill levels add (Chan's Lv1-3 options, upgrades.csv), each played in a real
/// duel next to the same duel without the level.
/// </summary>
public class LevelEffectTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Sheet = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;

    private static readonly SlotInput None = SlotInput.None;

    /// <summary>A loadout with <paramref name="id"/> on <paramref name="slot"/>, levelled with <paramref name="effects"/> if any.</summary>
    private static Loadout With(Slot slot, string id, params string[] effects)
    {
        var l = new Loadout(Book);
        l.Assign(slot, T(id));
        if (effects.Length > 0)
            l.AddPick(T(id), new SkillOption(id, 1, 'A', "test", effects.Select(e => UpgradeCsv.ParseEffect(e, out _)!).ToList()));
        return l;
    }

    /// <summary>A loadout with <paramref name="id"/> on <paramref name="slot"/> and the sheet's option <paramref name="option"/> of each level up to <paramref name="level"/>.</summary>
    private static Loadout Sheeted(Slot slot, string id, int level, char option)
    {
        var l = new Loadout(Book);
        l.Assign(slot, T(id));
        for (int lv = 1; lv <= level; lv++) l.AddPick(T(id), Sheet.At(id, lv)[option == 'A' ? 0 : 1]);
        return l;
    }

    private static Loadout Jab() => With(Slot.Square, "luohan_quan_1");

    private static List<HitEvent> RunTo(Duel d, int tick, Func<int, SlotInput>? one = null, Func<int, SlotInput>? two = null)
    {
        var all = new List<HitEvent>();
        while (d.Tick <= tick && !d.IsOver) { int t = d.Tick; all.AddRange(d.Step(one?.Invoke(t) ?? None, two?.Invoke(t) ?? None)); }
        return all;
    }

    private static Func<int, SlotInput> At(int tick, Slot slot) => t => t == tick ? SlotInput.Press(slot) : None;
    private static Func<int, SlotInput> AtTicks(Slot slot, params int[] ticks) => t => ticks.Contains(t) ? SlotInput.Press(slot) : None;
    private static Func<int, SlotInput> Holding(Slot slot) => t => t == 0 ? SlotInput.Press(slot) : SlotInput.Hold(slot);

    // ---------------------------------------------------------------- the move itself

    [Fact]
    public void Hyper_armor_takes_the_damage_but_keeps_the_move_going()
    {
        // Two's jab lands on tick 13, three frames into One's 罗汉拳 (before its clash window).
        Duel Fight(Loadout one, out List<HitEvent> hits)
        {
            var d = new Duel(Rules, one, Jab(), 0, 100);
            hits = RunTo(d, 13, one: At(10, Slot.Square), two: At(0, Slot.Square));
            return d;
        }

        var plain = Fight(Jab(), out _);
        Assert.Equal(FighterState.Hitstun, plain.One.State);

        // (罗汉拳's old Lv1 A; since Chan's rework hyper armor is on other moves' levels, so the jab gets it here.)
        var armored = Fight(With(Slot.Square, "luohan_quan_1", "armor@luohan_quan_1=1"), out var hits);
        var hit = Assert.Single(hits);
        Assert.True(hit.DefenderArmored);
        Assert.Equal(T("luohan_quan_1").Damage, hit.Damage);
        Assert.Equal(FighterState.Startup, armored.One.State);
        Assert.Equal("luohan_quan_1", armored.One.Technique!.Id);
        // Only the first hit has it.
        Assert.False(armored.One.Loadout.Effective(T("luohan_quan_2")).Level.Armor);
    }

    [Fact]
    public void An_unblockable_hit_goes_through_a_guard_and_a_plain_block_but_not_a_perfect_parry()
    {
        // (罗汉拳's old Lv1 B; since Chan's rework 点穴 and 狮吼功 levels have it, so the jab gets it here.)
        var unblockable = With(Slot.Square, "luohan_quan_1", "unblockable@luohan_quan_1=1");

        var guard = new Duel(Rules, unblockable, With(Slot.L1, "yingqi_gong"), 0, 100);
        var g = Assert.Single(RunTo(guard, 14, one: At(0, Slot.Square), two: Holding(Slot.L1)));
        Assert.False(g.Guarded);
        Assert.True(g.Landed);
        Assert.Equal(FighterState.Hitstun, guard.Two.State);

        // 少林柔掌 pressed on tick 2 is on parry frame 11 when the jab lands (a plain block); on tick 6, frame 7 (perfect).
        var block = new Duel(Rules, With(Slot.Square, "luohan_quan_1", "unblockable@luohan_quan_1=1"), With(Slot.L1, "timed_parry"), 0, 100);
        var b = Assert.Single(RunTo(block, 13, one: At(0, Slot.Square), two: At(2, Slot.L1)));
        Assert.Equal(ParryOutcome.NotParried, b.Parry);
        Assert.True(b.Landed);

        var plainBlock = new Duel(Rules, Jab(), With(Slot.L1, "timed_parry"), 0, 100);
        Assert.Equal(ParryOutcome.Parried, Assert.Single(RunTo(plainBlock, 13, one: At(0, Slot.Square), two: At(2, Slot.L1))).Parry);

        var perfect = new Duel(Rules, With(Slot.Square, "luohan_quan_1", "unblockable@luohan_quan_1=1"), With(Slot.L1, "timed_parry"), 0, 100);
        var p = Assert.Single(RunTo(perfect, 13, one: At(0, Slot.Square), two: At(6, Slot.L1)));
        Assert.Equal(ParryOutcome.PerfectParry, p.Parry);
        Assert.Equal(Rules.HpMax, perfect.Two.Hp);
    }

    [Fact]
    public void Doing_a_toughened_move_halves_the_damage_taken()
    {
        // Two's 铁砂掌 winds up for 36 frames; One's jab lands on tick 13 (outside the palm's clash window).
        int Taken(Loadout two)
        {
            var d = new Duel(Rules, Jab(), two, 0, 100);
            return Assert.Single(RunTo(d, 13, one: At(0, Slot.Square), two: At(0, Slot.Triangle))).Damage;
        }
        Assert.Equal(6, Taken(With(Slot.Triangle, "tiesha_zhang")));
        Assert.Equal(3, Taken(With(Slot.Triangle, "tiesha_zhang", "damage_taken_pct=50")));
    }

    [Fact]
    public void An_empowered_palm_reaches_further_and_heals()
    {
        // 200 cm apart: the palm (130 cm, 20 cm lunge) misses unless its empowered reach is doubled.
        var plain = new Duel(Rules, With(Slot.Triangle, "tiesha_zhang"), new Loadout(Book), 0, 200, oneQi: 30);
        Assert.Empty(RunTo(plain, 45, one: At(0, Slot.Triangle)));

        var far = new Duel(Rules, With(Slot.Triangle, "tiesha_zhang", "empowered_reach_pct=200", "empowered_heal=10"), new Loadout(Book), 0, 200, oneQi: 30);
        far.One.TakeHit(20, 0);
        var hit = Assert.Single(RunTo(far, 45, one: At(0, Slot.Triangle)));
        Assert.True(hit.Empowered);
        Assert.True(hit.Landed);
        Assert.Equal(Rules.HpMax - 20 + 10, far.One.Hp);

        // Not empowered (no Qi): plain reach, no heal.
        var noQi = new Duel(Rules, With(Slot.Triangle, "tiesha_zhang", "empowered_reach_pct=200", "empowered_heal=10"), new Loadout(Book), 0, 200, oneQi: 0);
        Assert.Empty(RunTo(noQi, 45, one: At(0, Slot.Triangle)));
    }

    // ---------------------------------------------------------------- when it lands

    [Fact]
    public void A_landed_hit_can_give_more_qi_and_drain_stamina_qi_and_hp()
    {
        Duel Hit(Loadout one, out HitEvent hit)
        {
            var d = new Duel(Rules, one, new Loadout(Book), 0, 100, oneQi: 0, twoQi: 40);
            d.One.TakeHit(20, 0);
            hit = Assert.Single(RunTo(d, 13, one: At(0, Slot.Square)));
            return d;
        }

        var plain = Hit(Jab(), out var p);
        Assert.Equal(Rules.QiPerHit, p.AttackerQiGained);

        var more = Hit(Sheeted(Slot.Square, "luohan_quan_1", 0, 'A'), out _); // no levels: same as plain
        Assert.Equal(plain.Two.Stamina, more.Two.Stamina);

        var leveled = Hit(With(Slot.Square, "luohan_quan_1", "qi_gain_pct=200", "drain_stamina=25", "drain_qi=1.5", "drain_hp=5"), out var h);
        Assert.Equal(2 * Rules.QiPerHit, h.AttackerQiGained);
        Assert.Equal(plain.Two.Stamina - 25, leveled.Two.Stamina);
        Assert.Equal(plain.Two.Qi - 15, leveled.Two.Qi);
        Assert.Equal(p.Damage + 5, h.Damage); // the drained HP comes on top
        Assert.Equal(plain.One.Hp + 5, leveled.One.Hp); // and goes to the striker
    }

    [Fact]
    public void A_blocked_hit_drains_nothing()
    {
        var d = new Duel(Rules, With(Slot.Square, "luohan_quan_1", "drain_stamina=25", "drain_qi=1.5"), With(Slot.L1, "yingqi_gong"), 0, 100, twoQi: 40);
        var hit = Assert.Single(RunTo(d, 14, one: At(0, Slot.Square), two: Holding(Slot.L1)));
        Assert.True(hit.Guarded);
        Assert.Equal(Rules.StaminaMax - Rules.BlockStaminaLight, d.Two.Stamina); // 罗汉拳 1 is light (Chan)
        Assert.Equal(40, d.Two.Qi);
    }

    [Fact]
    public void A_staggering_hit_staggers_instead_of_hitstun()
    {
        var plain = new Duel(Rules, Jab(), new Loadout(Book), 0, 100);
        RunTo(plain, 13, one: At(0, Slot.Square));
        Assert.Equal(FighterState.Hitstun, plain.Two.State);

        var d = new Duel(Rules, With(Slot.Square, "luohan_quan_1", "stagger_frames=60"), new Loadout(Book), 0, 100);
        var hit = Assert.Single(RunTo(d, 13, one: At(0, Slot.Square)));
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal(60, d.Two.StunFramesLeft);
        Assert.Equal(60, hit.HitstunFrames);
    }

    [Fact]
    public void Drain_stamina_on_one_hit_stays_on_that_hit()
    {
        // (虎形拳's old Lv2 A, then 扫堂腿's old Lv3 B drained on one hit only; Chan's later levels replaced both. The key still works.)
        var l = With(Slot.Square, "saotang_tui_1", "drain_stamina@saotang_tui_c=50");
        Assert.Equal(0, l.Effective(T("saotang_tui_1")).Level.DrainStamina);
        Assert.Equal(0, l.Effective(T("saotang_tui_2")).Level.DrainStamina);
        Assert.Equal(50, l.Effective(T("saotang_tui_c")).Level.DrainStamina);
    }

    // ---------------------------------------------------------------- blocking and parrying

    [Fact]
    public void A_levelled_guard_gives_qi_and_chips_the_striker()
    {
        var d = new Duel(Rules, Jab(), With(Slot.L1, "yingqi_gong", "block_qi=0.3", "block_damage=2"), 0, 100, twoQi: 0);
        var hit = Assert.Single(RunTo(d, 14, one: At(0, Slot.Square), two: Holding(Slot.L1)));
        Assert.True(hit.Guarded);
        Assert.Equal(3, d.Two.Qi);
        Assert.Equal(Rules.HpMax - 2, d.One.Hp);
    }

    [Fact]
    public void A_levelled_parry_drains_heals_hits_back_and_staggers_longer()
    {
        Duel Parry(Loadout two)
        {
            var d = new Duel(Rules, Jab(), two, 0, 100);
            d.Two.TakeHit(20, 0);
            var hit = Assert.Single(RunTo(d, 13, one: At(0, Slot.Square), two: At(6, Slot.L1)));
            Assert.Equal(ParryOutcome.PerfectParry, hit.Parry);
            return d;
        }

        var plain = Parry(With(Slot.L1, "timed_parry"));
        var d = Parry(With(Slot.L1, "timed_parry", "block_drain_stamina=15", "block_heal=5", "block_damage=10", "parry_stagger_add=60"));
        Assert.Equal(plain.One.Stamina - 15, d.One.Stamina);
        Assert.Equal(plain.Two.Hp + 5, d.Two.Hp);
        Assert.Equal(plain.One.Hp - 10, d.One.Hp);
        Assert.Equal(FighterState.Stagger, d.One.State);
        Assert.Equal(plain.One.StunFramesLeft + 60, d.One.StunFramesLeft);
    }

    [Fact]
    public void A_plain_block_with_the_parry_also_gets_the_block_effects_but_no_longer_stagger()
    {
        var d = new Duel(Rules, Jab(), With(Slot.L1, "timed_parry", "block_damage=10", "parry_stagger_add=60"), 0, 100);
        var hit = Assert.Single(RunTo(d, 13, one: At(0, Slot.Square), two: At(2, Slot.L1)));
        Assert.Equal(ParryOutcome.Parried, hit.Parry);
        Assert.Equal(Rules.HpMax - 10, d.One.Hp);
        Assert.NotEqual(FighterState.Stagger, d.One.State);
    }

    // ---------------------------------------------------------------- dodging

    /// <summary>One dashes (or jumps) through Two's jab: pressed so the jab comes out mid i-frames, at touching range.</summary>
    private static Duel Dodge(Loadout one, int pressTick, out List<HitEvent> hits)
    {
        var d = new Duel(Rules, one, Jab(), 0, Rules.MinDistance, oneQi: 0);
        d.One.TakeHit(20, 0);
        hits = RunTo(d, 13, one: At(pressTick, Slot.Cross), two: At(0, Slot.Square));
        return d;
    }

    [Fact]
    public void A_levelled_dash_gives_more_qi_staggers_the_striker_and_heals_on_a_just_dodge()
    {
        int press = 13 - T("qinggong_dash").InvincibleFrames / 2;
        var plain = Dodge(With(Slot.Cross, "qinggong_dash"), press, out var p);
        Assert.True(Assert.Single(p).JustDodged);
        Assert.Equal(Rules.JustDodgeQi, plain.One.Qi);
        Assert.NotEqual(FighterState.Stagger, plain.Two.State);

        var d = Dodge(With(Slot.Cross, "qinggong_dash", "just_dodge_qi=1", "just_dodge_stagger=60", "just_dodge_heal=5"), press, out var h);
        Assert.True(Assert.Single(h).JustDodged);
        Assert.Equal(10, d.One.Qi);
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal(plain.One.Hp + 5, d.One.Hp);
    }

    [Fact]
    public void A_levelled_jump_through_a_strike_is_a_just_dodge()
    {
        // Pressed on tick 11: still in its 4-frame wind-up (invincible) when the jab comes out on tick 13.
        var plain = Dodge(With(Slot.Cross, "zongyun_ti"), 11, out var p);
        Assert.Empty(p); // slipped, but no just dodge
        Assert.Equal(0, plain.One.Qi);

        var d = Dodge(Sheeted(Slot.Cross, "zongyun_ti", 2, 'B'), 11, out var h);
        Assert.True(Assert.Single(h).JustDodged);
        Assert.Equal(Rules.JustDodgeQi, d.One.Qi);
    }

    [Fact]
    public void A_levelled_jump_lands_with_a_short_attack_buff()
    {
        var plain = new Duel(Rules, With(Slot.Cross, "zongyun_ti"), new Loadout(Book), 0, 500);
        RunTo(plain, 50, one: At(0, Slot.Cross));
        Assert.False(plain.One.IsBuffed);

        var d = new Duel(Rules, Sheeted(Slot.Cross, "zongyun_ti", 2, 'A'), new Loadout(Book), 0, 500);
        RunTo(d, 3, one: At(0, Slot.Cross));
        Assert.False(d.One.IsBuffed);
        RunTo(d, 50);
        Assert.True(d.One.IsBuffed);
        Assert.Equal(150, d.One.BuffDamagePct);
    }

    // ---------------------------------------------------------------- grabs

    [Fact]
    public void A_levelled_grab_drains_stamina_as_it_catches()
    {
        int Caught(Loadout one)
        {
            var d = new Duel(Rules, one, new Loadout(Book), 0, 90);
            var hits = RunTo(d, T("qinna_shou").StartupFrames, one: At(0, Slot.R2));
            Assert.Contains(hits, h => h.Grab == GrabPhase.Caught);
            return d.Two.Stamina;
        }
        Assert.Equal(Caught(With(Slot.R2, "qinna_shou")) - 25, Caught(Sheeted(Slot.R2, "qinna_shou", 2, 'A'))); // Chan: 20 -> 25 (Dec 2026)
    }

    [Fact]
    public void A_levelled_throw_gives_more_qi_and_a_refund()
    {
        Duel Throw(Loadout one, out HitEvent thrown)
        {
            var d = new Duel(Rules, one, new Loadout(Book), 0, 90, oneQi: 0);
            var hits = RunTo(d, 60, one: At(0, Slot.R2));
            thrown = Assert.Single(hits, h => h.Grab == GrabPhase.Thrown);
            return d;
        }
        var plain = Throw(With(Slot.R2, "qinna_shou"), out var p);
        var d = Throw(With(Slot.R2, "qinna_shou", "hit_qi=0.5", "grab_refund=1"), out var t);
        Assert.Equal(p.AttackerQiGained + 5, t.AttackerQiGained);
        Assert.Equal(plain.One.Stamina + T("qinna_shou").StaminaCost, d.One.Stamina);
    }

    [Fact]
    public void Dragon_claw_lv2_B_refunds_its_stamina_only_after_the_last_strike()
    {
        Duel Claw(Loadout one, int until)
        {
            var d = new Duel(Rules, one, new Loadout(Book), 0, 90);
            RunTo(d, until, one: AtTicks(Slot.R2, 0, 20, 35, 50));
            return d;
        }
        var refund = Sheeted(Slot.R2, "longzhua_shou", 2, 'B');
        Assert.Equal(Claw(With(Slot.R2, "longzhua_shou"), 40).One.Stamina, Claw(Sheeted(Slot.R2, "longzhua_shou", 2, 'B'), 40).One.Stamina);
        Assert.Equal(Claw(With(Slot.R2, "longzhua_shou"), 60).One.Stamina + T("longzhua_shou").StaminaCost, Claw(refund, 60).One.Stamina);
    }

    // ---------------------------------------------------------------- debuffs (Phase 4)

    /// <summary>
    /// One roars (狮吼功 with the sheet's Lv1 <paramref name="option"/>) into Two, 100 cm away; the roar lands on its first hit frame
    /// and knocks Two down. Both have a jab on Square.
    /// </summary>
    private static Duel Roar(char option, out HitEvent hit)
    {
        var one = Sheeted(Slot.Triangle, "shihou_gong", 1, option);
        one.Assign(Slot.Square, T("luohan_quan_1"));
        var d = new Duel(Rules, one, Jab(), 0, 100, oneQi: 20);
        hit = Assert.Single(RunTo(d, T("shihou_gong").StartupFrames, one: At(0, Slot.Triangle)));
        Assert.True(hit.Landed);
        return d;
    }

    /// <summary>
    /// Once both are free again (the roar knocks down: Two gets up by itself), set them 100 cm apart and let
    /// <paramref name="striker"/> jab: the damage it deals.
    /// </summary>
    private static int JabAfter(Duel d, Side striker)
    {
        while (!(d.One.CanAct && d.Two.CanAct)) d.Step(None, None);
        d.One.XCm = 0;
        d.One.ZCm = 0;
        d.Two.XCm = 100;
        d.Two.ZCm = 0;
        int at = d.Tick;
        var press = At(at, Slot.Square);
        var hits = RunTo(d, at + 13, one: striker == Side.One ? press : null, two: striker == Side.Two ? press : null);
        var hit = Assert.Single(hits, h => h.Attacker == striker);
        Assert.True(hit.Landed);
        return hit.Damage;
    }

    [Fact]
    public void Lion_roar_lv1_A_weakens_their_attack_for_5_seconds()
    {
        int jab = T("luohan_quan_1").Damage;
        var d = Roar('A', out var hit);
        Assert.Equal(300, hit.Afflictions!.AttackDownFrames);
        Assert.Equal(0, hit.Afflictions.DefenseDownFrames);
        Assert.True(d.Two.IsAttackDown);
        Assert.False(d.Two.IsDefenseDown);
        Assert.Equal((jab * Rules.AttackDownPct + 50) / 100, JabAfter(d, Side.Two));

        // It wears off after its 5 s.
        RunTo(d, T("shihou_gong").StartupFrames + 300);
        Assert.False(d.Two.IsAttackDown);
        Assert.Equal(100, d.Two.AttackDownPct);
        Assert.Equal(jab, d.Two.Boost(jab));
    }

    [Fact]
    public void Lion_roar_lv1_B_lowers_their_defense_for_5_seconds()
    {
        int jab = T("luohan_quan_1").Damage;
        var d = Roar('B', out var hit);
        Assert.Equal(300, hit.Afflictions!.DefenseDownFrames);
        Assert.True(d.Two.IsDefenseDown);
        Assert.False(d.Two.IsAttackDown);
        Assert.Equal((jab * Rules.DefenseDownPct + 50) / 100, JabAfter(d, Side.One));

        // A plain roar puts nothing on.
        var plain = new Duel(Rules, With(Slot.Triangle, "shihou_gong"), Jab(), 0, 100, oneQi: 20);
        var p = Assert.Single(RunTo(plain, T("shihou_gong").StartupFrames, one: At(0, Slot.Triangle)));
        Assert.Null(p.Afflictions);
        Assert.False(plain.Two.HasDebuff);
    }

    [Fact]
    public void A_blocked_roar_puts_no_debuff_on()
    {
        var d = new Duel(Rules, Sheeted(Slot.Triangle, "shihou_gong", 1, 'A'), With(Slot.L1, "yingqi_gong"), 0, 100, oneQi: 20);
        var hit = Assert.Single(RunTo(d, T("shihou_gong").StartupFrames, one: At(0, Slot.Triangle), two: Holding(Slot.L1)));
        Assert.True(hit.Guarded);
        Assert.False(d.Two.HasDebuff);
    }

    [Fact]
    public void Small_qinna_lv3_A_throw_stops_their_grabs_for_3_seconds()
    {
        var two = With(Slot.R2, "qinna_shou");
        two.Assign(Slot.Square, T("luohan_quan_1"));
        var d = new Duel(Rules, Sheeted(Slot.R2, "qinna_shou", 3, 'A'), two, 0, 90);
        var hits = RunTo(d, 60, one: At(0, Slot.R2));
        var thrown = Assert.Single(hits, h => h.Grab == GrabPhase.Thrown);
        Assert.Equal(180, thrown.Afflictions!.NoGrabFrames);
        Assert.True(d.Two.IsGrabBanned);
        Assert.False(d.Two.CanUse(T("qinna_shou")));
        Assert.True(d.Two.CanUse(T("luohan_quan_1")));
    }

    [Fact]
    public void Dragon_claw_lv3_A_weakens_their_attack_on_the_last_strike_only()
    {
        Duel Claw(int until)
        {
            var d = new Duel(Rules, With(Slot.R2, "longzhua_shou", "attack_down=180"), new Loadout(Book), 0, 90);
            RunTo(d, until, one: AtTicks(Slot.R2, 0, 20, 35, 50));
            return d;
        }
        Assert.False(Claw(40).Two.IsAttackDown);
        var d = Claw(60);
        Assert.True(d.Two.IsAttackDown);
        Assert.InRange(d.Two.AttackDownFrames, 170, 180);
    }

    [Fact]
    public void Acupoint_thrust_lv3_B_also_seals_neigong()
    {
        var two = new Loadout(Book);
        two.Assign(Slot.Square, T("luohan_quan_1"));
        two.Assign(Slot.Triangle, T("tiesha_zhang"));
        two.Assign(Slot.Cross, T("qinggong_dash"));
        var d = new Duel(Rules, With(Slot.Circle, "fengxue", "seal_neigong=300"), two, 0, 100);
        var hits = RunTo(d, 50, one: At(0, Slot.Circle));
        var hit = Assert.Single(hits, h => h.Landed);
        Assert.Equal(300, hit.Afflictions!.NeigongSealFrames);
        Assert.True(d.Two.IsSealed);
        Assert.True(d.Two.IsNeigongSealed);
        Assert.False(d.Two.CanUse(T("luohan_quan_1")));
        Assert.False(d.Two.CanUse(T("tiesha_zhang")));
        Assert.True(d.Two.CanUse(T("qinggong_dash")));
    }

    [Fact]
    public void Formless_finger_lv3_B_petrifies_instead_of_the_movement_lock()
    {
        var finger = T("wuxiang_zhi_1");
        var two = Jab();
        two.Assign(Slot.Cross, T("qinggong_dash"));
        var d = new Duel(Rules, With(Slot.Circle, "wuxiang_zhi_1", "petrify@wuxiang_zhi_2=1"), two, 0, 90);
        var hits = RunTo(d, 60, one: AtTicks(Slot.Circle, 0, finger.StartupFrames + finger.ActiveFrames));
        var landed = hits.Where(h => h.Attacker == Side.One && h.Landed).ToList();
        Assert.Equal(2, landed.Count);
        Assert.Equal(0, landed[1].CrippleFrames);
        Assert.Equal(T("wuxiang_zhi_2").CrippleFrames, landed[1].Afflictions!.PetrifyFrames);
        Assert.True(d.Two.IsPetrified);
        Assert.False(d.Two.IsCrippled);
        Assert.False(d.Two.CanQuickStep);
        Assert.False(d.Two.CanUse(T("qinggong_dash")));
        Assert.True(d.Two.CanUse(T("luohan_quan_1")));

        // It can't walk at all (the movement lock only halves the walk).
        int before = d.DistanceCm;
        for (int i = 0; i < 10; i++) d.Step(None, None, MoveInput.None, MoveInput.WalkBack);
        Assert.Equal(before, d.DistanceCm);
        // But it still attacks.
        RunTo(d, d.Tick, two: At(d.Tick, Slot.Square));
        Assert.Equal("luohan_quan_1", d.Two.Technique?.Id);
    }

    // ---------------------------------------------------------------- 炼气 finishing effects (Phase 4)

    /// <summary>One channels 佛心法 (20 Qi) with <paramref name="effects"/>; returns the duel on the tick the heal lands.</summary>
    private static Duel Heal(params string[] effects)
    {
        var heal = T("xianliao_shu");
        var d = new Duel(Rules, With(Slot.R1, "xianliao_shu", effects), Jab(), 0, 400, oneQi: 20);
        d.One.TakeHit(30, 0);
        RunTo(d, heal.StartupFrames + heal.ActiveFrames, one: At(0, Slot.R1));
        Assert.True(d.One.HealedThisTick > 0);
        return d;
    }

    [Fact]
    public void Healing_lv2_B_clears_your_debuffs_when_the_heal_lands()
    {
        Duel Debuffed(params string[] effects)
        {
            var heal = T("xianliao_shu");
            var d = new Duel(Rules, With(Slot.R1, "xianliao_shu", effects), Jab(), 0, 400, oneQi: 20);
            d.One.TakeHit(30, 0);
            d.One.Seal(600);
            d.One.WeakenAttack(600, 70);
            d.One.WeakenDefense(600, 130);
            d.One.BanGrabs(600);
            RunTo(d, heal.StartupFrames + heal.ActiveFrames, one: At(0, Slot.R1));
            return d;
        }
        var plain = Debuffed();
        Assert.True(plain.One.HasDebuff);
        Assert.False(plain.One.CleansedThisTick);

        var d = Debuffed("heal_cleanse=1");
        Assert.True(d.One.CleansedThisTick);
        Assert.False(d.One.HasDebuff);
        Assert.Equal(100, d.One.AttackDownPct);
        Assert.Equal(100, d.One.DefenseDownPct);
    }

    [Fact]
    public void Healing_lv3_A_gives_hyper_armor_for_5_seconds()
    {
        Assert.False(Heal().One.HasArmor);
        var d = Heal("heal_armor=300");
        RunTo(d, d.Tick + T("xianliao_shu").RecoveryFrames);
        Assert.Equal(FighterState.Idle, d.One.State);
        Assert.True(d.One.HasArmor);

        // Standing there, a jab deals its damage but doesn't put it in hitstun.
        d.Two.XCm = 100;
        int at = d.Tick;
        var hit = Assert.Single(RunTo(d, at + 13, two: At(at, Slot.Square)));
        Assert.True(hit.DefenderArmored);
        Assert.Equal(FighterState.Idle, d.One.State);
    }

    [Fact]
    public void Healing_lv3_B_doubles_your_walking_speed_for_5_seconds()
    {
        int Walked(Duel d)
        {
            RunTo(d, d.Tick + T("xianliao_shu").RecoveryFrames);
            int before = d.DistanceCm;
            for (int i = 0; i < 12; i++) d.Step(None, None, MoveInput.WalkForward, MoveInput.None);
            return before - d.DistanceCm;
        }
        int plain = Walked(Heal());
        int fast = Walked(Heal("heal_haste=300"));
        Assert.InRange(fast, plain * Rules.HasteWalkPct / 100 - 1, plain * Rules.HasteWalkPct / 100 + 1);
    }

    [Fact]
    public void Sinew_classic_lv3_A_gives_back_half_your_stamina_when_the_buff_lands()
    {
        var buff = T("yijinjing");
        int Stamina(params string[] effects)
        {
            var d = new Duel(Rules, With(Slot.R1, "yijinjing", effects), new Loadout(Book), 0, 400, oneQi: 10);
            d.One.LoseStamina(80);
            RunTo(d, buff.StartupFrames + buff.ActiveFrames, one: At(0, Slot.R1));
            Assert.True(d.One.BuffedThisTick);
            return d.One.Stamina;
        }
        Assert.Equal(Stamina() + Rules.StaminaMax / 2, Stamina("buff_stamina_pct=50"));
    }

    [Fact]
    public void Sinew_classic_lv3_B_can_be_used_while_exhausted()
    {
        var plain = new Duel(Rules, With(Slot.R1, "yijinjing"), new Loadout(Book), 0, 400, oneQi: 10);
        plain.One.LoseStamina(Rules.StaminaMax);
        Assert.True(plain.One.IsExhausted);
        Assert.False(plain.One.CanUse(T("yijinjing")));

        var d = new Duel(Rules, With(Slot.R1, "yijinjing", "exhausted_use=1"), new Loadout(Book), 0, 400, oneQi: 10);
        d.One.LoseStamina(Rules.StaminaMax);
        Assert.True(d.One.CanUse(T("yijinjing")));
        RunTo(d, 0, one: At(0, Slot.R1));
        Assert.Equal("yijinjing", d.One.Technique?.Id);
    }

    // ---------------------------------------------------------------- the sheet's limits

    [Fact]
    public void Effects_only_go_on_moves_that_can_use_them()
    {
        void Bad(string id, string effect) =>
            Assert.Throws<ArgumentException>(() => TechniqueUpgrades.Apply(T(id), new[] { UpgradeCsv.ParseEffect(effect, out _)! }));
        Bad("timed_parry", "drain_stamina=10");      // never hits
        Bad("luohan_quan_1", "block_heal=5");        // doesn't block
        Bad("timed_parry", "block_stamina_pct=50");  // not a guard
        Bad("yingqi_gong", "parry_stagger_add=60");  // no perfect parry
        Bad("luohan_quan_1", "just_dodge=1");        // no i-frames
        Bad("luohan_quan_1", "grab_refund=1");       // not a grab
        Bad("qinna_shou", "unblockable=1");          // a grab already goes through blocks
        Bad("luohan_quan_1", "empowered_heal=10");   // no empowered version
        Bad("qinggong_dash", "land_buff_frames=60"); // not a jump
        Bad("timed_parry", "attack_down=60");        // never hits
        Bad("luohan_quan_1", "petrify=1");           // no movement lock to turn into a petrify
        Bad("luohan_quan_1", "heal_armor=60");       // doesn't heal
        Bad("xianliao_shu", "buff_stamina_pct=50");  // not a 易筋经 buff
        Bad("shihou_gong", "defense_down=2000");     // too long
    }
}
