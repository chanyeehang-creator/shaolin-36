using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The second move in each category (Chan's brief): 虎形拳, 狮吼功, 纵云梯, 无相劫指, 硬气功, 龙爪手 and 易筋经, and the grab
/// break-out. Played on the real sheets.
/// </summary>
public class SecondMoveTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private static Technique T(string id) => Book.Find(id)!;

    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    /// <summary>The playtest's first set: 罗汉拳 □, 铁砂掌 △, 打穴冲指 ○, dash ✕, 少林柔掌 L1, 佛心法 R1, 小擒拿手 R2.</summary>
    private static Loadout First()
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, T("luohan_quan_1"));
        l.Assign(Slot.Triangle, T("tiesha_zhang"));
        l.Assign(Slot.Circle, T("fengxue"));
        l.Assign(Slot.Cross, T("qinggong_dash"));
        l.Assign(Slot.L1, T("timed_parry"));
        l.Assign(Slot.R1, T("xianliao_shu"));
        l.Assign(Slot.R2, T("qinna_shou"));
        return l;
    }

    /// <summary>The second set on the same buttons: 虎形拳 □, 狮吼功 △, 无相劫指 ○, 纵云梯 ✕, 硬气功 L1, 易筋经 R1, 龙爪手 R2.</summary>
    private static Loadout Second()
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, T("huxing_quan_1"));
        l.Assign(Slot.Triangle, T("shihou_gong"));
        l.Assign(Slot.Circle, T("wuxiang_zhi_1"));
        l.Assign(Slot.Cross, T("zongyun_ti"));
        l.Assign(Slot.L1, T("yingqi_gong"));
        l.Assign(Slot.R1, T("yijinjing"));
        l.Assign(Slot.R2, T("longzhua_shou"));
        return l;
    }

    private static Duel DuelOf(Loadout one, Loadout two, int apart, int? oneQi = null, int? twoQi = null) =>
        new(Rules, one, two, 0, apart, oneQi, twoQi);

    /// <summary>Step until tick <paramref name="tick"/> has run, with inputs chosen per tick; returns every event.</summary>
    private static List<HitEvent> RunTo(Duel d, int tick, Func<int, SlotInput>? one = null, Func<int, SlotInput>? two = null)
    {
        var all = new List<HitEvent>();
        while (d.Tick <= tick && !d.IsOver) { int t = d.Tick; all.AddRange(d.Step(one?.Invoke(t) ?? None, two?.Invoke(t) ?? None)); }
        return all;
    }

    private static Func<int, SlotInput> At(int tick, Slot slot) => t => t == tick ? P(slot) : None;
    private static Func<int, SlotInput> AtTicks(Slot slot, params int[] ticks) => t => ticks.Contains(t) ? P(slot) : None;
    private static Func<int, SlotInput> Holding(Slot slot, int from = 0, int until = int.MaxValue) =>
        t => t == from ? P(slot) : t > from && t < until ? SlotInput.Hold(slot) : None;

    // ---------- The sheet ----------

    [Fact]
    public void The_seven_second_moves_are_on_the_sheet_as_Chan_described()
    {
        var luohan = new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }.Select(T).ToList();
        var huxing = new[] { "huxing_quan_1", "huxing_quan_2", "huxing_quan_3" }.Select(T).ToList();
        Assert.All(huxing, h => Assert.Equal(Category.Waigong, h.Category));
        // Chan, Dec 2026: the pounce is medium, the roll and the stamp light.
        Assert.Equal(new[] { Weight.Medium, Weight.Light, Weight.Light }, huxing.Select(h => h.Weight));
        Assert.True(huxing.Sum(h => h.Damage) < luohan.Sum(l => l.Damage), "虎形拳 deals less in all than 罗汉拳");
        foreach (var h in new[] { huxing[0], huxing[2] })
            Assert.True(h.AdvanceCm + h.LungeCm > luohan.Max(l => l.AdvanceCm + l.LungeCm), $"{h.Id} leaps farther than any 罗汉拳 step");
        Assert.True(huxing[0].StartupFrames > luohan[0].StartupFrames, "hit 1 winds up a little longer");
        Assert.True(huxing[2].StartupFrames < huxing[0].StartupFrames, "hit 3 winds up quicker");
        // Chan, 2026-12-10: the roll is hit 1's recovery, and hit 2 is a quick connector: the shortest wind-up of the three.
        Assert.True(huxing[1].StartupFrames < huxing[2].StartupFrames, "hit 2 winds up quickest");

        var roar = T("shihou_gong");
        Assert.Equal(Category.Neigong, roar.Category);
        Assert.True(roar.IsEnergy);
        Assert.Equal(20, roar.QiCost); // 2 Qi icons (Chan's roguelike update: was 0.5; 1.5 rounded up, 2026-12-21)
        Assert.Equal(20, roar.Damage);
        // Chan's poise update: a 中路 hit that pushes (no knockdown), and strikes a fighter lying down too. No dizzy (Chan, Dec 2026).
        Assert.False(roar.Knockdown);
        Assert.False(roar.Dizzy);
        Assert.True(roar.HitsDown);
        Assert.Equal(HitHeight.Mid, roar.Height);
        Assert.Equal(80, roar.KnockbackCm);
        Assert.Equal(0, roar.AdvanceCm + roar.LungeCm);
        Assert.Equal(Technique.FullCircle, roar.HitAngle);
        Assert.True(roar.ReachCm >= 200, "a large ring");

        var jump = T("zongyun_ti");
        Assert.True(jump.IsJump);
        Assert.Equal(T("qinggong_dash").StaminaCost, jump.StaminaCost);
        Assert.True(jump.DashCm > T("qinggong_dash").DashCm, "big horizontal reach");
        Assert.True(jump.InvincibleFrames > 0 && jump.InvincibleFrames < T("qinggong_dash").InvincibleFrames, "a small i-frame on take-off");
        Assert.False(jump.CanEscape);

        var finger = T("wuxiang_zhi_1");
        var finger2 = T("wuxiang_zhi_2");
        Assert.Equal(Category.Dianxue, finger.Category);
        Assert.False(finger.AutoChain, "Chan: tap twice for both hits");
        Assert.True(finger.ChainWindowFrames > 0);
        Assert.True(finger.StartupFrames <= 3, "almost no wind-up");
        Assert.True(finger.Damage + finger2.Damage > T("fengxue").Damage);
        Assert.True(finger.Weight == Weight.Light && finger2.Weight == Weight.Light);
        Assert.True(finger.FullReachCm < T("luohan_quan_1").FullReachCm, "very close range");
        Assert.True(finger2.CrippleFrames > 0);
        // Chan: hit 1 holds its finish, hit 2 can follow any time in it, and a quick step or 轻功 still gets you away from a miss;
        // hit 2 goes back to the stance more slowly than a 外功 string's end.
        Assert.True(finger.EvadeCancel);
        Assert.Equal(finger.RecoveryFrames, finger.ChainWindowFrames);
        Assert.True(finger.RecoveryFrames >= 20, "hit 1 holds its finish");
        Assert.False(finger2.EvadeCancel);
        Assert.True(finger2.RecoveryFrames > T("luohan_quan_1").RecoveryFrames);

        var guard = T("yingqi_gong");
        Assert.Equal(Category.Fangshen, guard.Category);
        Assert.Equal(Category.Fangshen, T("timed_parry").Category);
        Assert.True(guard.IsGuard);
        Assert.True(guard.IsGuarding(0), "guards from the very first frame");
        Assert.Equal(0, guard.StaminaCost);
        Assert.Equal(0, guard.PerfectParryFrames);

        var claw = T("longzhua_shou");
        Assert.True(claw.IsMultiGrab);
        Assert.Equal(3, claw.GrabHits);
        Assert.True(claw.Damage * claw.GrabHits > T("qinna_shou").Damage);
        Assert.Equal("小擒拿手 (grab)", T("qinna_shou").Name);

        var qi = T("yijinjing");
        var heal = T("xianliao_shu");
        Assert.Equal(Category.Lianqi, qi.Category);
        Assert.Equal(10, qi.QiCost);
        Assert.Equal(600, qi.BuffFrames); // Chan: 10 s
        Assert.Equal(150, qi.BuffDamagePct);
        // Chan: powers up 40% quicker than the heal's channel (wind-up and channel), the same finish.
        Assert.Equal((heal.StartupFrames + heal.ActiveFrames) * 60 / 100, qi.StartupFrames + qi.ActiveFrames);
        Assert.Equal(heal.StartupFrames * 60 / 100, qi.StartupFrames);
        Assert.Equal(heal.RecoveryFrames, qi.RecoveryFrames);
    }

    // ---------- 虎形拳 ----------

    [Fact]
    public void Huxing_quan_lands_all_three_leaping_hits_from_farther_out_than_luohan_quan_reaches()
    {
        var d = DuelOf(Second(), Second(), 150);
        var hits = RunTo(d, 120, one: t => t % 2 == 0 && t < 50 ? P(Slot.Square) : None);
        var landed = hits.Where(h => h.Attacker == Side.One && h.Landed).ToList();
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_2", "huxing_quan_3" }, landed.Select(h => h.Technique.Id));
        Assert.Equal(26, landed.Sum(h => h.Damage));
    }

    [Fact]
    public void Huxing_quan_rolls_slowly_into_hit_2_then_stamps_quickly()
    {
        // Chan: hit 1's pounce goes into a forward roll that takes its time (using the stun hit 1 leaves, so hit 2 still
        // combos), then hit 3 comes quick. 罗汉拳 is hit, hithit, hit.
        int[] Beat(string first, int apart)
        {
            var d = DuelOf(Second(), Second(), apart);
            d.One.Loadout.Assign(Slot.Square, T(first));
            var hits = RunTo(d, 150, one: t => t % 2 == 0 && t < 90 ? P(Slot.Square) : None);
            var ticks = hits.Where(h => h.Attacker == Side.One && h.Landed).Select(h => h.Tick).ToArray();
            Assert.True(ticks.Length >= 3, $"{first}: hits at {string.Join(",", ticks)}");
            return new[] { ticks[1] - ticks[0], ticks[2] - ticks[1] };
        }
        var tiger = Beat("huxing_quan_1", 150);
        var luohan = Beat("luohan_quan_1", 110);
        Assert.True(tiger[0] > tiger[1] + 3, $"tiger gaps {tiger[0]},{tiger[1]}: a slow roll, then a quick stamp");
        Assert.True(tiger[0] < T("huxing_quan_1").HitstunFrames, "hit 2 lands before hit 1's stun runs out");
        Assert.NotEqual(luohan[0], luohan[1]);
        // The old 虎形拳 landed 13 frames apart; 30% slower is 17.
        Assert.Equal(17, tiger[1]);
        Assert.True(luohan[0] > luohan[1], $"luohan gaps {luohan[0]},{luohan[1]}: a pause, then a quick pair");
    }

    [Fact]
    public void Huxing_quan_first_leap_reaches_almost_as_far_as_fengxue_lunges()
    {
        var hu = T("huxing_quan_1");
        var seal = T("fengxue");
        Assert.InRange(hu.LungeCm, seal.LungeCm * 3 / 4, seal.LungeCm - 1);
        var d = DuelOf(Second(), Second(), 220);
        var hits = RunTo(d, hu.StartupFrames + hu.ActiveFrames, one: At(0, Slot.Square));
        Assert.Contains(hits, h => h.Attacker == Side.One && h.Landed);
    }

    [Fact]
    public void A_leap_into_a_fighter_at_the_arena_edge_stops_at_min_distance()
    {
        int half = Rules.ArenaWidth / 2;
        var d = new Duel(Rules, Second(), Second(), half - 90, half);
        d.Two.Loadout.Assign(Slot.Square, T("timed_parry"));
        for (int t = 0; t < 40; t++)
        {
            d.Step(t == 0 ? P(Slot.Square) : None, None, MoveInput.None, MoveInput.WalkBack);
            Assert.True(d.DistanceCm >= Rules.MinDistance - 1, $"tick {d.Tick}: {d.DistanceCm} cm");
        }
    }

    // ---------- 狮吼功 ----------

    [Fact]
    public void Shihou_gong_needs_2_Qi_icons_hits_for_20_and_pushes_them_reeling()
    {
        var broke = DuelOf(Second(), Second(), 200, oneQi: 19);
        RunTo(broke, 2, one: At(0, Slot.Triangle));
        Assert.Equal(FighterState.Idle, broke.One.State);

        var d = DuelOf(Second(), Second(), 200, oneQi: 20);
        var hits = RunTo(d, 30, one: At(0, Slot.Triangle));
        Assert.Equal(0, d.One.Qi); // spent both icons and earned none back: a Qi attack earns no Qi (Chan, 2026-12-28)
        var roar = Assert.Single(hits, h => h.Attacker == Side.One);
        Assert.Equal(T("shihou_gong").StartupFrames, roar.Tick);
        Assert.Equal(20, roar.Damage);
        Assert.False(roar.KnockedDown);
        Assert.False(roar.Dizzied); // Chan (Dec 2026): the roar dizzies no one any more
        Assert.Equal(T("shihou_gong").HitstunFrames, roar.HitstunFrames);
        Assert.Equal(T("shihou_gong").KnockbackCm, roar.KnockbackCm);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    [Fact]
    public void Shihou_gongs_ring_stays_live_long_enough_to_catch_someone_who_steps_in_just_after_it_goes_off()
    {
        // Chan: a roar a little early is still safe. The opponent is just outside the ring when it goes off and walks in;
        // the ring (12 frames, was 6) still catches them after its first 6 frames (35 cm out: over 6 frames' walk at walk_speed).
        var roar = T("shihou_gong");
        Assert.Equal(12, roar.ActiveFrames);
        Assert.True(Rules.WalkSpeed * 6 / 60 < 35, "6 frames' walk must fall short of the 35 cm");
        var d = DuelOf(Second(), Second(), roar.ReachCm + 35, oneQi: 20);
        var hits = new List<HitEvent>();
        while (d.Tick < roar.TotalFrames && !d.IsOver)
        {
            int t = d.Tick;
            hits.AddRange(d.Step(t == 0 ? P(Slot.Triangle) : None, None, MoveInput.None,
                t >= roar.StartupFrames ? MoveInput.WalkForward : MoveInput.None));
        }
        var hit = Assert.Single(hits, h => h.Attacker == Side.One);
        Assert.InRange(hit.Tick, roar.StartupFrames + 6, roar.StartupFrames + roar.ActiveFrames - 1);
        Assert.True(hit.Landed);
        // Chan, 2026-12-28: a Qi attack earns no Qi.
        Assert.Equal((0, 0), (hit.AttackerQiGained, d.One.Qi));
    }

    [Fact]
    public void A_physical_strike_cant_clash_pure_energy_it_just_hits_the_wind_up()
    {
        // 罗汉拳 hit 1 (13 frames) pressed on tick 5 lands on tick 18, inside 狮吼功's clash window (frames 16-23).
        var d = DuelOf(First(), Second(), 100, twoQi: 20);
        var hits = RunTo(d, 20, one: At(5, Slot.Square), two: At(0, Slot.Triangle));
        var hit = Assert.Single(hits);
        Assert.Equal(ClashOutcome.NoClash, hit.Clash);
        Assert.True(hit.Landed);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        Assert.Equal(Rules.HpMax, d.One.Hp);
        Assert.Equal(ClashOutcome.NoClash, Clash.Resolve(T("shihou_gong"), T("tiesha_zhang"), 30));
    }

    [Fact]
    public void Two_energy_moves_that_meet_cancel_out_whatever_their_cost()
    {
        var d = DuelOf(Second(), Second(), 150, oneQi: 20, twoQi: 50);
        var hits = RunTo(d, 30, one: At(0, Slot.Triangle), two: At(0, Slot.Triangle));
        var cancel = Assert.Single(hits);
        Assert.Equal(ClashOutcome.EnergyCancel, cancel.Clash);
        Assert.False(cancel.Landed);
        Assert.Equal(Rules.HpMax, d.One.Hp);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
        Assert.Equal(FighterState.Recoil, d.One.State);
        Assert.Equal(FighterState.Recoil, d.Two.State);
        Assert.Equal(FeelEvent.EnergyCancel, FeelCue.Classify(cancel));
    }

    [Fact]
    public void Pure_energy_can_be_blocked_by_huamian_zhang_but_never_perfect_parried()
    {
        // 少林柔掌's perfect frames are 5-8; pressed 6 frames before the roar goes off it would be perfect against a strike.
        var parry = T("timed_parry");
        int press = T("shihou_gong").StartupFrames - parry.PerfectParryStart - 1;
        var d = DuelOf(Second(), First(), 150, oneQi: 20);
        var hits = RunTo(d, 30, one: At(0, Slot.Triangle), two: At(press, Slot.L1));
        var hit = Assert.Single(hits);
        Assert.Equal(ParryOutcome.Parried, hit.Parry);
        // Every block is the same (Chan): half of a heavy or energy strike gets through 少林柔掌 too.
        Assert.Equal((T("shihou_gong").Damage * Rules.BlockHeavyDamagePct + 50) / 100, hit.Damage);
        Assert.False(hit.KnockedDown);
        Assert.NotEqual(FighterState.Stagger, d.One.State);
        Assert.Equal(ParryOutcome.PerfectParry, Parry.Resolve(parry, parry.PerfectParryStart));
    }

    // ---------- 硬气功 ----------

    [Fact]
    public void Yingqi_gong_held_blocks_light_and_medium_for_stamina_only()
    {
        var d = DuelOf(First(), Second(), 100);
        var hits = RunTo(d, 14, one: At(0, Slot.Square), two: Holding(Slot.L1));
        var hit = Assert.Single(hits);
        Assert.True(hit.Guarded);
        Assert.False(hit.Landed);
        Assert.Equal(0, hit.Damage);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
        Assert.Equal(Rules.StaminaMax - Rules.BlockStaminaLight, d.Two.Stamina); // 罗汉拳 1 is light (Chan)
        Assert.Equal("yingqi_gong", d.Two.Technique!.Id);
        Assert.Equal(FighterState.Active, d.Two.State);
    }

    [Fact]
    public void Yingqi_gong_takes_half_of_a_heavy_hit_and_no_debuff_or_knockdown()
    {
        var palm = DuelOf(First(), Second(), 100, oneQi: 20);
        var hit = Assert.Single(RunTo(palm, 40, one: At(0, Slot.Triangle), two: Holding(Slot.L1)));
        Assert.True(hit.Guarded);
        Assert.Equal((T("tiesha_zhang").Damage * Rules.BlockHeavyDamagePct + 50) / 100, hit.Damage);

        var seal = DuelOf(First(), Second(), 100);
        Assert.Contains(RunTo(seal, 40, one: At(0, Slot.Circle), two: Holding(Slot.L1)), h => h.Guarded);
        Assert.False(seal.Two.IsSealed);

        var roar = DuelOf(Second(), Second(), 150, oneQi: 20);
        var r = Assert.Single(RunTo(roar, 30, one: At(0, Slot.Triangle), two: Holding(Slot.L1)));
        Assert.True(r.Guarded);
        Assert.Equal(10, r.Damage);
        Assert.Equal(FighterState.Active, roar.Two.State);
    }

    [Fact]
    public void Yingqi_gong_comes_down_when_let_go_and_cant_stop_a_grab()
    {
        var d = DuelOf(First(), Second(), 300);
        RunTo(d, 20, two: Holding(Slot.L1, until: 21));
        Assert.Equal(FighterState.Active, d.Two.State);
        RunTo(d, 21);
        Assert.Equal(FighterState.Recovery, d.Two.State);
        RunTo(d, 21 + T("yingqi_gong").RecoveryFrames);
        Assert.Equal(FighterState.Idle, d.Two.State);

        var grab = DuelOf(First(), Second(), 90);
        var hits = RunTo(grab, 12, one: At(0, Slot.R2), two: Holding(Slot.L1));
        Assert.Contains(hits, h => h.Grab == GrabPhase.Caught);
        Assert.Equal(FighterState.Grabbed, grab.Two.State);
    }

    [Fact]
    public void Yingqi_gong_only_guards_the_way_it_faced_so_a_strike_from_behind_lands()
    {
        var d = DuelOf(First(), Second(), 100);
        RunTo(d, 3, two: Holding(Slot.L1));
        // One gets round to its back (as 纵云梯 would).
        d.One.Position = d.Two.Position + FloorPoint.FromCm(100, 0);
        var hits = RunTo(d, 30, one: At(4, Slot.Square), two: Holding(Slot.L1, from: -1));
        var hit = Assert.Single(hits);
        Assert.False(hit.Guarded);
        Assert.True(hit.Landed);
    }

    [Fact]
    public void Yingqi_gong_cant_be_raised_while_exhausted()
    {
        var d = DuelOf(First(), Second(), 300);
        d.Two.LoseStamina(Rules.StaminaMax);
        RunTo(d, 2, two: Holding(Slot.L1));
        Assert.Equal(FighterState.Idle, d.Two.State);
    }

    // ---------- 纵云梯 ----------

    [Fact]
    public void Zongyun_ti_jumps_over_the_opponent_and_lands_behind_them()
    {
        var d = DuelOf(Second(), First(), 150);
        // Held forward with the button held: the whole jump, over them.
        d.Step(P(Slot.Cross), None, MoveInput.WalkForward, MoveInput.None);
        Assert.Equal(Rules.StaminaMax - T("zongyun_ti").StaminaCost, d.One.Stamina);
        while (d.One.IsAirborne) d.Step(SlotInput.Hold(Slot.Cross), None, MoveInput.WalkForward, MoveInput.None);
        RunTo(d, T("zongyun_ti").TotalFrames + 2);
        Assert.True(d.One.XCm > d.Two.XCm, $"One at {d.One.XCm} should be past Two at {d.Two.XCm}");
        Assert.True(d.DistanceCm >= Rules.MinDistance);
        Assert.Equal(FighterState.Idle, d.One.State);
    }

    [Fact]
    public void Zongyun_ti_slips_a_strike_on_take_off_but_gives_no_just_dodge()
    {
        // Two's 罗汉拳 lands on tick 13; One takes off on tick 10, so tick 13 is in its 6 invincible frames.
        var d = DuelOf(Second(), First(), 130);
        var hits = RunTo(d, 20, one: At(10, Slot.Cross), two: At(0, Slot.Square));
        Assert.Empty(hits);
        Assert.Equal(Rules.HpMax, d.One.Hp);
        Assert.Equal(0, d.One.Qi);
    }

    // ---------- 无相劫指 ----------

    [Fact]
    public void Wuxiang_zhi_is_two_taps_two_strikes_that_lock_movement_when_both_land()
    {
        var finger = T("wuxiang_zhi_1");
        var d = DuelOf(Second(), First(), 90);
        var hits = RunTo(d, 60, one: AtTicks(Slot.Circle, 0, finger.StartupFrames + finger.ActiveFrames));
        var landed = hits.Where(h => h.Attacker == Side.One && h.Landed).ToList();
        Assert.Equal(new[] { "wuxiang_zhi_1", "wuxiang_zhi_2" }, landed.Select(h => h.Technique.Id));
        Assert.Equal(10, landed.Sum(h => h.Damage));
        Assert.Equal(T("wuxiang_zhi_2").CrippleFrames, landed[1].CrippleFrames);
        Assert.True(d.Two.IsCrippled);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.False(d.Two.CanQuickStep);
        Assert.False(d.Two.CanUse(T("qinggong_dash")));
        Assert.True(d.Two.CanUse(T("luohan_quan_1")));

        // Walking at half speed: 10 ticks back covers half of what it would.
        int before = d.DistanceCm;
        for (int i = 0; i < 10; i++) d.Step(None, None, MoveInput.None, MoveInput.WalkBack);
        Assert.InRange(d.DistanceCm - before, Rules.WalkSpeed * Rules.CrippleWalkPct / 100 / 6 - 1, Rules.WalkSpeed * Rules.CrippleWalkPct / 100 / 6 + 1);
    }

    [Fact]
    public void Wuxiang_zhi_hit_2_comes_after_a_pause_like_luohan_quan_hit_2_and_still_combos()
    {
        // Chan: hit 1 stays instant, hit 2 waits like 罗汉拳's hit 1 to hit 2, and caught in it you can't act in between.
        var finger = T("wuxiang_zhi_1");
        Assert.Equal(3, finger.StartupFrames);
        int firstChain = finger.StartupFrames + finger.ActiveFrames;
        int GapOf(Loadout set, int apart, Slot slot, int chainTick, out Duel d)
        {
            d = DuelOf(set, First(), apart);
            var landed = RunTo(d, 70, one: AtTicks(slot, 0, chainTick)).Where(h => h.Attacker == Side.One && h.Landed).ToList();
            Assert.Equal(2, landed.Count);
            return landed[1].Tick - landed[0].Tick;
        }
        var fist = T("luohan_quan_1");
        int luohanGap = GapOf(First(), 100, Slot.Square, fist.StartupFrames + fist.ActiveFrames, out _);
        Assert.Equal(22, luohanGap);
        Assert.Equal(luohanGap, GapOf(Second(), 90, Slot.Circle, firstChain, out _));

        // A true combo for the first 5 of the 6 chain frames, like 罗汉拳 (hitstun 27 like its hit 1): the defender, mashing
        // its own button, never gets a move out before hit 2 lands.
        Assert.Equal(fist.HitstunFrames, finger.HitstunFrames);
        for (int late = 0; late < 5; late++)
        {
            var d = DuelOf(Second(), First(), 90);
            bool hurt = false, freed = false;
            while (d.Tick <= 70 && !d.IsOver)
            {
                int t = d.Tick;
                var events = d.Step(t == 0 || t == firstChain + late ? P(Slot.Circle) : None, hurt ? P(Slot.Square) : None);
                if (events.Any(h => h.Attacker == Side.One && h.Technique.Id == "wuxiang_zhi_2")) break;
                if (events.Any(h => h.Attacker == Side.One && h.Landed)) hurt = true;
                if (hurt && d.Two.State != FighterState.Hitstun) freed = true;
            }
            Assert.True(hurt, $"chained {late} late: hit 1 landed");
            Assert.False(freed, $"chained {late} late: the defender got free before hit 2");
            Assert.True(d.Two.IsCrippled, $"chained {late} late: both landed");
        }
    }

    [Fact]
    public void Caught_by_wuxiang_zhi_hit_1_you_can_still_quick_step_out_or_parry_hit_2_in_the_pause()
    {
        // You (One) are hit by the opponent's hit 1; its pause is your last chance (Chan).
        int Hit1Tick(Duel d, Func<int, MoveInput> step, Func<int, SlotInput> you, out List<HitEvent> all)
        {
            all = new List<HitEvent>();
            int hit1 = -1;
            while (d.Tick <= 70 && !d.IsOver)
            {
                int t = d.Tick;
                var events = d.Step(hit1 >= 0 ? you(t - hit1) : None, t == 0 || t == 5 ? P(Slot.Circle) : None,
                    hit1 >= 0 ? step(t - hit1) : MoveInput.None, MoveInput.None);
                all.AddRange(events);
                if (hit1 < 0 && events.Any(h => h.Attacker == Side.Two && h.Landed)) hit1 = t;
            }
            return hit1;
        }

        // A quick step back during the pause: hit 2 misses and nothing locks.
        var stepped = DuelOf(First(), Second(), 90);
        stepped.FavourOne(false);
        Assert.True(Hit1Tick(stepped, after => after == 8 ? MoveInput.Step(StepDirection.Back) : MoveInput.None, _ => None, out var a) >= 0);
        Assert.Equal(1, a.Count(h => h.Attacker == Side.Two && h.Landed));
        Assert.False(stepped.One.IsCrippled);

        // 少林柔掌 raised out of the hitstun, about 7 frames before hit 2 lands (22 after hit 1): parried, nothing locks.
        var parried = DuelOf(First(), Second(), 90);
        parried.FavourOne(false);
        Hit1Tick(parried, _ => MoveInput.None, after => after == 22 - 7 ? P(Slot.L1) : None, out var b);
        var second = Assert.Single(b, h => h.Attacker == Side.Two && h.Technique.Id == "wuxiang_zhi_2");
        Assert.NotEqual(ParryOutcome.NotParried, second.Parry);
        Assert.False(parried.One.IsCrippled);
    }

    /// <summary>Taps ○ (无相劫指 hit 1) on tick 0 with nobody in reach, steps until <paramref name="intoRecovery"/> frames into its recovery.</summary>
    private static Duel IntoHit1Recovery(Loadout set, int intoRecovery)
    {
        var d = DuelOf(set, First(), 300);
        d.Step(P(Slot.Circle), None);
        while (d.One.State != FighterState.Recovery) d.Step(None, None);
        for (int i = 0; i < intoRecovery; i++) d.Step(None, None);
        Assert.Equal("wuxiang_zhi_1", d.One.Technique!.Id);
        Assert.Equal(FighterState.Recovery, d.One.State);
        return d;
    }

    [Fact]
    public void Wuxiang_zhi_hit_1_holds_its_finish_and_hit_2_still_follows_late_in_it()
    {
        // Chan: a miss stays in hit 1's finish a moment, and a second tap in it is still hit 2 (it used to be a fresh hit 1).
        var hit1 = T("wuxiang_zhi_1");
        var d = IntoHit1Recovery(Second(), hit1.RecoveryFrames - 2);
        d.Step(P(Slot.Circle), None);
        Assert.Equal("wuxiang_zhi_2", d.One.Technique!.Id);
        Assert.Equal(2, d.One.StringHit);

        // Not tapped again, it holds the finish the whole recovery, then stands free.
        var held = IntoHit1Recovery(Second(), 0);
        for (int i = 1; i < hit1.RecoveryFrames; i++) held.Step(None, None);
        Assert.Equal(FighterState.Recovery, held.One.State);
        held.Step(None, None);
        Assert.True(held.One.CanAct);
    }

    [Fact]
    public void Hit_1s_held_finish_can_be_cut_short_by_a_quick_step_or_qinggong_and_another_attack_only_chains_by_number()
    {
        // A quick step away.
        var stepped = IntoHit1Recovery(Second(), 6);
        stepped.Step(None, None, MoveInput.Step(StepDirection.Back), MoveInput.None);
        Assert.Equal(FighterState.QuickStep, stepped.One.State);
        Assert.Null(stepped.One.Technique);

        // 纵云梯 (✕ in the second set) and the 瞬身术 dash.
        var jumped = IntoHit1Recovery(Second(), 6);
        jumped.Step(P(Slot.Cross), None);
        Assert.Equal("zongyun_ti", jumped.One.Technique!.Id);
        var withDash = Second();
        withDash.Assign(Slot.Cross, T("qinggong_dash"));
        var dashed = IntoHit1Recovery(withDash, 6);
        dashed.Step(P(Slot.Cross), None);
        Assert.True(dashed.One.IsDashing);

        // Another attack (虎形拳 on □) never starts afresh out of it. Its chain window is the whole recovery, so it chains by
        // number instead (Chan): 无相劫指 hit 1 is a 2, so 虎形拳 comes in at its hit 3.
        var d = IntoHit1Recovery(Second(), 6);
        bool fresh = false;
        for (int i = 0; i < 10; i++)
        {
            d.Step(i == 0 ? P(Slot.Square) : None, None);
            fresh |= d.One.Technique?.Id == "huxing_quan_1";
        }
        Assert.False(fresh);
        Assert.Equal("huxing_quan_3", d.One.Technique!.Id);

        // A move without evade_cancel can't be stepped out of: 罗汉拳 hit 1's recovery.
        var fist = DuelOf(First(), First(), 300);
        fist.Step(P(Slot.Square), None);
        while (fist.One.State != FighterState.Recovery) fist.Step(None, None);
        fist.Step(None, None, MoveInput.Step(StepDirection.Back), MoveInput.None);
        Assert.Equal(FighterState.Recovery, fist.One.State);
    }

    [Fact]
    public void Its_longer_recoveries_still_free_you_before_the_one_you_hit()
    {
        // Hit 1 on its own (not chained), then the whole string: the attacker can act no later than the defender.
        foreach (bool chain in new[] { false, true })
        {
            var d = DuelOf(Second(), First(), 90);
            int oneFree = -1, twoFree = -1, landed = 0, firstChain = T("wuxiang_zhi_1").StartupFrames + T("wuxiang_zhi_1").ActiveFrames;
            while (d.Tick <= 120 && (oneFree < 0 || twoFree < 0))
            {
                int t = d.Tick;
                landed += d.Step(t == 0 || chain && t == firstChain ? P(Slot.Circle) : None, None).Count(h => h.Attacker == Side.One && h.Landed);
                if (landed == (chain ? 2 : 1))
                {
                    if (oneFree < 0 && d.One.CanAct) oneFree = t;
                    if (twoFree < 0 && d.Two.CanAct) twoFree = t;
                }
            }
            Assert.Equal(chain ? 2 : 1, landed);
            Assert.True(oneFree >= 0 && oneFree <= twoFree, $"chain {chain}: you free on {oneFree}, them on {twoFree}");
        }
    }

    [Fact]
    public void Wuxiang_zhi_blocked_locks_nothing()
    {
        var d = DuelOf(Second(), Second(), 90);
        var hits = RunTo(d, 40, one: AtTicks(Slot.Circle, 0, 5), two: Holding(Slot.L1));
        Assert.Equal(2, hits.Count(h => h.Guarded));
        Assert.False(d.Two.IsCrippled);
    }

    [Fact]
    public void Wuxiang_zhi_tapped_once_strikes_once_and_locks_nothing()
    {
        var d = DuelOf(Second(), First(), 90);
        var hits = RunTo(d, 40, one: At(0, Slot.Circle));
        var hit = Assert.Single(hits);
        Assert.Equal("wuxiang_zhi_1", hit.Technique.Id);
        Assert.False(d.Two.IsCrippled);
    }

    [Fact]
    public void Huamian_zhang_blocks_like_yingqi_gong_half_a_heavy_hit_and_no_debuff()
    {
        // 铁砂掌 lands on frame 36; 少林柔掌's plain block frames are 2-4 and 9-18 of its press: press 10 frames before.
        var palm = DuelOf(First(), First(), 100, oneQi: 20);
        var p = Assert.Single(RunTo(palm, 40, one: At(0, Slot.Triangle), two: At(26, Slot.L1)));
        Assert.Equal(ParryOutcome.Parried, p.Parry);
        Assert.Equal((T("tiesha_zhang").Damage * Rules.BlockHeavyDamagePct + 50) / 100, p.Damage);
        Assert.Equal(Rules.HpMax - p.Damage, palm.Two.Hp);

        // A light 罗汉拳 hit blocked: nothing.
        var fist = DuelOf(First(), First(), 100);
        var f = Assert.Single(RunTo(fist, 14, one: At(0, Slot.Square), two: At(3, Slot.L1)));
        Assert.Equal(ParryOutcome.Parried, f.Parry);
        Assert.Equal(0, f.Damage);

        // A blocked 打穴冲指: no seal.
        var seal = DuelOf(First(), First(), 100);
        var s = Assert.Single(RunTo(seal, 40, one: At(0, Slot.Circle), two: At(20, Slot.L1)));
        Assert.NotEqual(ParryOutcome.NotParried, s.Parry);
        Assert.False(seal.Two.IsSealed);
    }

    [Fact]
    public void A_locked_fighter_cant_dash_out_of_a_combo()
    {
        var d = DuelOf(First(), First(), 90);
        d.Two.Cripple(300);
        RunTo(d, 20, one: At(0, Slot.Square), two: t => t == 14 ? P(Slot.Cross) : None);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    // ---------- 龙爪手 and the break-out ----------

    [Fact]
    public void Longzhua_shou_strikes_on_each_tap_and_the_third_pushes_them_back()
    {
        var d = DuelOf(Second(), First(), 90);
        var hits = RunTo(d, 60, one: AtTicks(Slot.R2, 0, 20, 35, 50));
        Assert.Contains(hits, h => h.Grab == GrabPhase.Caught && h.Tick == T("longzhua_shou").StartupFrames);
        var strikes = hits.Where(h => h.Grab == GrabPhase.Strike).ToList();
        Assert.Equal(3, strikes.Count);
        Assert.All(strikes, s => Assert.Equal(T("longzhua_shou").Damage, s.Damage));
        Assert.All(strikes, s => Assert.False(s.KnockedDown)); // Chan's roguelike update: the 3rd no longer knocks down
        Assert.Equal(40, strikes[2].KnockbackCm);
        Assert.Equal(34, strikes[2].HitstunFrames);
        Assert.Equal(Rules.HpMax - 3 * T("longzhua_shou").Damage, d.Two.Hp);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    [Fact]
    public void Longzhua_shou_taps_closer_than_the_gap_wait_their_turn()
    {
        var d = DuelOf(Second(), First(), 90);
        var hits = RunTo(d, 40, one: AtTicks(Slot.R2, 0, 20, 28));
        var strikes = hits.Where(h => h.Grab == GrabPhase.Strike).Select(h => h.Tick).ToList();
        Assert.Equal(2, strikes.Count);
        Assert.Equal(20, strikes[0]);
        Assert.Equal(20 + Rules.GrabStrikeGap, strikes[1]);
    }

    [Fact]
    public void Longzhua_shou_with_no_tap_lets_them_slip_free()
    {
        var d = DuelOf(Second(), First(), 90);
        var claw = T("longzhua_shou");
        var hits = RunTo(d, claw.StartupFrames + claw.HoldFrames + 1, one: At(0, Slot.R2));
        var free = Assert.Single(hits, h => h.Grab == GrabPhase.Released);
        Assert.Equal(claw.StartupFrames + claw.HoldFrames, free.Tick);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.True(d.One.State.IsInMove(), "the grabber plays out the rest of its move: open to a punish");
        Assert.Equal(FeelEvent.GrabBreak, FeelCue.Classify(free));
    }

    [Fact]
    public void A_grab_of_your_own_breaks_out_of_xiao_qinna_shou_before_the_throw()
    {
        var d = DuelOf(First(), First(), 90);
        var hits = RunTo(d, 45, one: At(0, Slot.R2), two: At(20, Slot.R2));
        var broke = Assert.Single(hits, h => h.Grab == GrabPhase.Broken);
        Assert.Equal(Side.Two, broke.Attacker);
        Assert.Equal(20, broke.Tick);
        Assert.DoesNotContain(hits, h => h.Grab == GrabPhase.Thrown);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
        Assert.Equal(Rules.StaminaMax - T("qinna_shou").StaminaCost, d.Two.Stamina);
        // Both step back from the hold distance, Street Fighter style: grab_break_push each, so the gap opens by twice that.
        int held = T("qinna_shou").HoldDistanceCm;
        Assert.InRange(d.DistanceCm, held + 2 * Rules.GrabBreakPush - 25, held + 2 * Rules.GrabBreakPush + 25);
    }

    [Fact]
    public void Longzhua_shou_can_be_broken_in_its_first_two_windows_but_not_the_third()
    {
        var early = DuelOf(Second(), First(), 90);
        var e = RunTo(early, 40, one: AtTicks(Slot.R2, 0, 20), two: At(30, Slot.R2));
        Assert.Contains(e, h => h.Grab == GrabPhase.Broken);
        Assert.Equal(Rules.HpMax - T("longzhua_shou").Damage, early.Two.Hp);

        var late = DuelOf(Second(), First(), 90);
        var l = RunTo(late, 60, one: AtTicks(Slot.R2, 0, 20, 35, 50), two: At(40, Slot.R2));
        Assert.DoesNotContain(l, h => h.Grab == GrabPhase.Broken);
        Assert.Equal(3, l.Count(h => h.Grab == GrabPhase.Strike));
    }

    [Fact]
    public void Xiao_qinna_shou_can_be_broken_any_time_before_its_kick()
    {
        // Chan: the whole hold can be broken, the lock and the drag too; only the kick is too late.
        var grab = T("qinna_shou");
        int caught = grab.StartupFrames;
        var inTime = DuelOf(First(), First(), 90);
        var a = RunTo(inTime, caught + grab.HoldFrames + 1, one: At(0, Slot.R2), two: At(caught + grab.HoldFrames - 1, Slot.R2));
        Assert.Contains(a, h => h.Grab == GrabPhase.Broken);
        Assert.DoesNotContain(a, h => h.Grab == GrabPhase.Thrown);

        var late = DuelOf(First(), First(), 90);
        var b = RunTo(late, caught + grab.HoldFrames + 1, one: At(0, Slot.R2), two: At(caught + grab.HoldFrames, Slot.R2));
        Assert.DoesNotContain(b, h => h.Grab == GrabPhase.Broken);
        Assert.Contains(b, h => h.Grab == GrabPhase.Thrown);
    }

    [Fact]
    public void Xiao_qinna_shou_drags_them_out_once_the_lock_is_set()
    {
        // Chan: in the squat and drag their arm is pulled out straight, so they end further apart before the kick.
        var grab = T("qinna_shou");
        Assert.True(grab.HoldDragCm > 0);
        int caught = grab.StartupFrames;
        var d = DuelOf(First(), First(), 90);
        RunTo(d, caught + grab.DragFrom - 1, one: At(0, Slot.R2));
        Assert.Equal(FighterState.Grabbed, d.Two.State);
        Assert.InRange(d.DistanceCm, grab.HoldDistanceCm - 1, grab.HoldDistanceCm + 1);
        int heldAt = d.Two.Position.X;
        RunTo(d, caught + grab.HoldFrames - 1);
        Assert.True(d.One.IsHolding, "still the hold: the kick comes next");
        Assert.InRange(d.DistanceCm, grab.HoldDistanceCm + grab.HoldDragCm - 1, grab.HoldDistanceCm + grab.HoldDragCm + 1);
        Assert.Equal(heldAt, d.Two.Position.X);
    }

    [Theory]
    [InlineData("qinna_shou", 115)] // caught at the edge of its reach: drawn in
    [InlineData("qinna_shou", 90)]  // caught touching: eased out
    [InlineData("longzhua_shou", 115)]
    [InlineData("longzhua_shou", 90)]
    public void A_grab_draws_the_held_fighter_to_its_hold_distance(string id, int apart)
    {
        // So the two figures' hands meet the same way wherever it caught.
        var grab = T(id);
        var mine = new Loadout(Book);
        mine.Assign(Slot.R2, grab);
        var d = DuelOf(mine, First(), apart);
        var hits = RunTo(d, grab.StartupFrames + Rules.KnockbackFrames + 1, one: At(0, Slot.R2));
        Assert.Contains(hits, h => h.Grab == GrabPhase.Caught);
        Assert.Equal(FighterState.Grabbed, d.Two.State);
        Assert.Same(d.One, d.Two.GrabbedBy);
        Assert.InRange(d.DistanceCm, grab.HoldDistanceCm - 1, grab.HoldDistanceCm + 1);
    }

    [Fact]
    public void Breaking_out_steps_both_back_and_frees_them_soon_after()
    {
        // Chan: no reeling, both take a step back and are straight back in their stance.
        var d = DuelOf(First(), First(), 90);
        var hits = RunTo(d, 20, one: At(0, Slot.R2), two: At(20, Slot.R2));
        Assert.Contains(hits, h => h.Grab == GrabPhase.Broken);
        Assert.True(d.One.SteppingBack && d.Two.SteppingBack);
        Assert.True(Rules.GrabBreakRecoil <= 15, "a quick step back, not a reel");
        RunTo(d, 20 + Rules.GrabBreakRecoil);
        Assert.True(d.One.CanAct && d.Two.CanAct);
        Assert.False(d.One.SteppingBack || d.Two.SteppingBack);
    }

    [Fact]
    public void The_kick_sends_them_flying_back_onto_the_floor()
    {
        // Chan: kicked, they fly the way of the kick and land on their back. The slide takes the fall's frames.
        var grab = T("qinna_shou");
        var d = DuelOf(First(), First(), 90);
        int kick = grab.StartupFrames + grab.HoldFrames;
        var hits = RunTo(d, kick, one: At(0, Slot.R2));
        Assert.Contains(hits, h => h.Grab == GrabPhase.Thrown && h.KnockedDown);
        Assert.True(d.Two.DownRules!.IsFalling(d.Two));
        int start = d.DistanceCm, ticks = 0, top = 0;
        while (d.Two.DownRules.IsFalling(d.Two))
        {
            top = Math.Max(top, d.FallLiftCm(d.Two));
            d.Step(None, None);
            Assert.True(++ticks <= 60);
        }
        Assert.Equal(Rules.DownFallFrames, ticks);
        Assert.InRange(top, Rules.DownFallHeight - 2, Rules.DownFallHeight);
        Assert.Equal(0, d.FallLiftCm(d.Two));
        Assert.InRange(d.DistanceCm - start, grab.KnockbackCm - 2, grab.KnockbackCm);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
    }

    [Fact]
    public void Longzhua_shou_goes_into_its_recovery_on_the_last_strike_or_when_it_lets_go()
    {
        var claw = T("longzhua_shou");
        var d = DuelOf(Second(), First(), 90);
        RunTo(d, 20, one: AtTicks(Slot.R2, 0, 20));
        Assert.Same(d.One, d.Two.GrabbedBy);
        Assert.Equal(1, d.One.GrabHitsDone);
        Assert.Equal(0, d.One.HoldFrame); // each strike starts a new window
        RunTo(d, 50, one: AtTicks(Slot.R2, 35, 50));
        Assert.Equal(HoldEnd.LastStrike, d.One.AfterHold);
        Assert.Equal(FighterState.Recovery, d.One.State);
        Assert.Equal(claw.StartupFrames + claw.ActiveFrames, d.One.MoveFrame); // straight in, on the strike's tick
        Assert.Null(d.Two.GrabbedBy);

        var slip = DuelOf(Second(), First(), 90);
        RunTo(slip, claw.StartupFrames + claw.HoldFrames, one: At(0, Slot.R2));
        Assert.Equal(HoldEnd.LetGo, slip.One.AfterHold);
        Assert.Equal(FighterState.Recovery, slip.One.State);
    }

    // ---------- 易筋经 ----------

    [Fact]
    public void Yijinjing_buffs_all_damage_by_half_for_10_seconds_after_the_channel()
    {
        var qi = T("yijinjing");
        var d = DuelOf(Second(), First(), 300, oneQi: 10);
        int done = qi.StartupFrames + qi.ActiveFrames;
        RunTo(d, done - 1, one: At(0, Slot.R1));
        Assert.False(d.One.IsBuffed);
        RunTo(d, done);
        Assert.True(d.One.IsBuffed);
        Assert.Equal(0, d.One.Qi);
        Assert.Equal(qi.BuffFrames, d.One.BuffFramesLeft);

        // Walk in and land a 罗汉拳 with the first set's loadout swapped onto □.
        d.One.Loadout.Assign(Slot.Square, T("luohan_quan_1"));
        d.One.Position = d.Two.Position - FloorPoint.FromCm(100, 0);
        var hits = RunTo(d, done + 40, one: At(done + 20, Slot.Square));
        var hit = Assert.Single(hits);
        Assert.Equal((T("luohan_quan_1").Damage * 150 + 50) / 100, hit.Damage);

        RunTo(d, done + qi.BuffFrames + 1);
        Assert.False(d.One.IsBuffed);
    }

    [Fact]
    public void Yijinjing_hit_before_it_finishes_gives_no_buff()
    {
        var d = DuelOf(Second(), First(), 100, oneQi: 10);
        RunTo(d, 120, one: At(0, Slot.R1), two: At(40, Slot.Square));
        Assert.False(d.One.IsBuffed);
        Assert.Equal(0, d.One.Qi);
    }

    // ---------- Opponents ----------

    private static BrainSheet Brains => BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;

    [Fact]
    public void The_novice_never_grabs_so_never_breaks_out_and_the_master_breaks_out_most()
    {
        var b = Brains;
        Assert.Equal(0, b.Find("novice")!.Grab);
        Assert.Equal(0, b.Find("novice")!.BreakOut);
        Assert.True(b.Find("monk")!.BreakOut > 0);
        Assert.True(b.Find("master")!.BreakOut > b.Find("monk")!.BreakOut);
    }

    private static int BreakOuts(BrainStyle style, string grab, int seeds)
    {
        int broke = 0;
        for (int seed = 1; seed <= seeds; seed++)
        {
            var player = new Loadout(Book);
            player.Assign(Slot.R2, T(grab));
            var d = DuelOf(player, First(), 90);
            var brain = new Brain(style, seed);
            var all = new List<HitEvent>();
            while (d.Tick < 80 && !d.IsOver)
            {
                var b = brain.Think(d, Side.Two);
                // The grab goes out on tick 0; after that, never a tap, so a 龙爪手 hold just waits.
                all.AddRange(d.Step(d.Tick == 0 ? P(Slot.R2) : None, d.Tick == 0 ? None : b.Slots, MoveInput.None, d.Tick == 0 ? MoveInput.None : b.Move));
            }
            if (all.Any(h => h.Grab == GrabPhase.Broken)) broke++;
        }
        return broke;
    }

    [Fact]
    public void The_master_breaks_out_of_most_grabs_the_novice_of_none()
    {
        int master = BreakOuts(Brains.Find("master")!, "qinna_shou", 40);
        int monk = BreakOuts(Brains.Find("monk")!, "qinna_shou", 40);
        int novice = BreakOuts(Brains.Find("novice")!, "qinna_shou", 40);
        Assert.Equal(0, novice);
        Assert.InRange(master, 24, 40);
        Assert.True(monk < master, $"monk {monk}, master {master}");
        Assert.True(BreakOuts(Brains.Find("master")!, "longzhua_shou", 20) > 10);
    }

    [Fact]
    public void A_slow_brain_that_means_to_break_out_of_xiao_qinna_shou_still_makes_it_before_the_kick()
    {
        // Chan: the whole hold can be broken now; whether the opponent tries is still its difficulty's 'break' chance. A
        // reaction slower than the lock (21 frames) used to be too late.
        var grab = T("qinna_shou");
        var slow = new BrainStyle("slow", "slow", 30, 6, 0, 0, 0, 0, 0, 0, 0, 0, 0, breakOut: 100);
        Assert.True(slow.Reaction + 5 > grab.DragFrom && slow.Reaction + 5 < grab.HoldFrames);
        Assert.Equal(12, BreakOuts(slow, "qinna_shou", 12));
    }

    private static BrainStyle Style(int grab = 0, int parry = 0, int aggression = 0, int reaction = 12) =>
        new("t", "t", reaction, 6, aggression, 0, 100, parry, 0, 0, 0, 0, 0, 0, 0, grab, 0, 0);

    [Fact]
    public void A_brain_with_longzhua_shou_taps_out_all_three_strikes()
    {
        var mine = new Loadout(Book);
        mine.Assign(Slot.R2, T("longzhua_shou"));
        var d = DuelOf(new Loadout(Book), mine, 90);
        var brain = new Brain(Style(grab: 100), 3);
        var all = new List<HitEvent>();
        while (d.Tick < 300 && !d.IsOver)
        {
            var b = brain.Think(d, Side.Two);
            all.AddRange(d.Step(None, b.Slots, MoveInput.None, b.Move));
            if (all.Count(h => h.Grab == GrabPhase.Strike) == 3) break;
        }
        Assert.Equal(3, all.Count(h => h.Grab == GrabPhase.Strike));
        Assert.Equal(FighterState.Hitstun, d.One.State); // the 3rd pushes back (Chan's roguelike update: was a knockdown)
    }

    [Fact]
    public void A_brain_with_yingqi_gong_holds_it_up_through_a_strike_it_sees_coming()
    {
        var mine = new Loadout(Book);
        mine.Assign(Slot.L1, T("yingqi_gong"));
        var d = DuelOf(First(), mine, 100, oneQi: 20);
        var brain = new Brain(Style(parry: 100), 5);
        var all = new List<HitEvent>();
        while (d.Tick < 60 && !d.IsOver)
        {
            var b = brain.Think(d, Side.Two);
            all.AddRange(d.Step(d.Tick == 0 ? P(Slot.Triangle) : None, b.Slots, MoveInput.None, b.Move));
        }
        var hit = Assert.Single(all);
        Assert.True(hit.Guarded);
        // Once the palm has passed it lets go.
        Assert.False(d.Two.State == FighterState.Active && d.Two.Technique!.IsGuard);
    }

    [Fact]
    public void Loadout_replace_swaps_a_move_for_its_alternative_on_the_same_button()
    {
        var l = First();
        Assert.True(l.Replace(T("luohan_quan_1"), T("huxing_quan_1")));
        Assert.Equal("huxing_quan_1", l[Slot.Square]!.Id);
        Assert.False(l.Replace(T("luohan_quan_1"), T("huxing_quan_1")));
    }

    [Theory]
    [InlineData("novice")]
    [InlineData("monk")]
    [InlineData("master")]
    public void Brains_fight_out_whole_duels_with_the_second_set_and_with_both_sets(string id)
    {
        var style = Brains.Find(id)!;
        for (int seed = 1; seed <= 6; seed++)
        {
            var one = seed % 2 == 0 ? Second() : First();
            var d = DuelOf(one, Second(), 300);
            var a = new Brain(style, seed);
            var b = new Brain(Brains.Find("master")!, seed + 100);
            while (d.Tick < 60 * 90 && !d.IsOver)
            {
                var x = a.Think(d, Side.One);
                var y = b.Think(d, Side.Two);
                d.Step(x.Slots, y.Slots, x.Move, y.Move);
                Assert.True(d.DistanceCm >= Rules.MinDistance - 2 || d.One.IsAirborne || d.Two.IsAirborne,
                    $"tick {d.Tick}: {d.DistanceCm} cm apart with nobody in the air");
            }
            Assert.True(d.Hits.Count(h => h.Landed) > 5, $"seed {seed}: only {d.Hits.Count(h => h.Landed)} hits landed");
        }
    }
}
