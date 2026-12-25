using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's stun gauge (Dec 2026). Enemies no longer share your three bars: they have HP, a stun gauge and Qi. They have no stamina
/// (their moves are free and they never tire) and keep their hidden poise. Every landed hit takes stun by its weight (light 20,
/// medium 40, heavy 70, 狮吼功 70; 罗汉拳 2 and 3 only 10); a block or a parry takes none. At 0 the enemy is dizzy for 5 s: it
/// can't act or escape, hits react as usual (the time runs on through them and on the floor), it takes the exhausted damage
/// bonus, its poise is gone, and then its gauge is full again. The gauge comes back only while it stands idle or walks. 狮吼功
/// no longer dizzies an enemy. After each attack an enemy watches you a while before it attacks again (brains.csv observe).
/// Played on the real sheets.
/// </summary>
public class StunGaugeTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private static Technique T(string id) => Book.Find(id)!;
    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    private static Loadout With(params (Slot slot, string id)[] moves)
    {
        var l = new Loadout(Book);
        foreach (var (slot, id) in moves) l.Assign(slot, T(id));
        return l;
    }

    /// <summary>You: 罗汉拳 on □, 小擒拿手 on R2, 狮吼功 on △, 少林柔掌 on L1.</summary>
    private static Loadout You() =>
        With((Slot.Square, "luohan_quan_1"), (Slot.R2, "qinna_shou"), (Slot.Triangle, "shihou_gong"), (Slot.L1, "timed_parry"));

    /// <summary>
    /// You against an enemy <paramref name="apart"/> cm off with a stun gauge of <paramref name="stun"/>, 300 HP, poise
    /// <paramref name="poise"/> and <paramref name="enemy"/>'s moves (none by default). You start with <paramref name="qi"/> Qi.
    /// </summary>
    private static Duel Fight(int apart = 110, int stun = 100, int poise = 0, Loadout? enemy = null, int qi = 0)
    {
        var d = new Duel(Rules, You(), enemy ?? new Loadout(Book), 0, apart, FighterStats.FromRules(Rules, qi),
            FighterStats.Enemy(300, 300, stun, 100, 0));
        d.Two.SetPoise(poise, Rules.PoiseRefillFrames);
        return d;
    }

    /// <summary>You press <paramref name="slot"/> now and the duel steps until your move's event comes (Two pressing <paramref name="two"/>).</summary>
    private static HitEvent YouHit(Duel d, Slot slot, Func<Duel, SlotInput>? two = null)
    {
        int from = d.Hits.Count;
        for (int i = 0; i < 200 && !d.IsOver; i++)
        {
            d.Step(i == 0 ? P(slot) : None, two?.Invoke(d) ?? None);
            var mine = d.Hits.Skip(from).FirstOrDefault(h => h.Attacker == Side.One);
            if (mine != null) return mine;
        }
        throw new Xunit.Sdk.XunitException("your move never landed");
    }

    private static void Steps(Duel d, int ticks, Func<Duel, SlotInput>? two = null, MoveInput twoMove = default)
    {
        for (int i = 0; i < ticks && !d.IsOver; i++) d.Step(None, two?.Invoke(d) ?? None, MoveInput.None, twoMove);
    }

    // ---------- The sheets ----------

    [Fact]
    public void The_sheets_stun_numbers_with_luohan_quan_4s_40_as_the_middle()
    {
        // Chan (Dec 2026): the practice gauge is the lowest difficulty's (three whole 罗汉拳 strings), and the dizzy lasts 3 s.
        Assert.Equal((240, 10, 180), (Rules.StunMax, Rules.StunRegen, Rules.StunDizzyFrames));
        Assert.Equal((20, 40, 70, 70), (Rules.StunLight, Rules.StunMedium, Rules.StunHeavy, Rules.StunEnergy));
        // Chan raised these (Dec 2026): perfect parry and perfect clash 30 -> 40, a same-weight clash 5 -> 10, a clash lost 8 -> 15.
        Assert.Equal((40, 40), (Rules.StunPerfectParry, Rules.StunPerfectClash));
        Assert.Equal((10, 15), (Rules.StunClashRecoil, Rules.StunClashLost));
        // Chan: 罗汉拳 2 and 3 take less than a light hit; its finisher's 40 is the reference for every move.
        Assert.Equal(new[] { 20, 10, 10, 40 }, new[] { 1, 2, 3, 4 }.Select(n => Rules.StunOf(T($"luohan_quan_{n}"))));
        Assert.Equal(-1, T("luohan_quan_1").StunOnSheet);
        Assert.Equal(10, T("luohan_quan_2").StunOnSheet);
        Assert.Equal(70, Rules.StunOf(T("tiesha_zhang")));   // heavy
        Assert.Equal(70, Rules.StunOf(T("shihou_gong")));    // energy
        Assert.Equal(40, Rules.StunOf(T("huxing_quan_1")));  // medium
        Assert.Equal(0, Rules.StunOf(T("qinna_shou")));      // a grab: none (Chan, 2026-12-25)
        Assert.Equal(40, Rules.StunOf(T("qinna_shou"), 100)); // with 擒王震魄 (窍门), as a medium hit
    }

    [Fact]
    public void Three_whole_luohan_quan_strings_break_the_base_gauge_on_the_twelfth_hit_and_not_before()
    {
        var hits = Enumerable.Repeat(new[] { 1, 2, 3, 4 }, 3).SelectMany(s => s).Select(n => Rules.StunOf(T($"luohan_quan_{n}"))).ToList();
        Assert.Equal(12, hits.Count);
        Assert.True(hits.Take(11).Sum() < Rules.StunMax, "broken before the 12th hit");
        Assert.Equal(Rules.StunMax, hits.Sum());

        // Played (stun_regen 0: "without any other factors"): you press 罗汉拳 all through, walking back up after each string's
        // push, and the enemy stands. The gauge empties on the 12th hit that lands, at the end of the third string.
        var noRegen = RulesCsv.Parse(string.Join("\n", File.ReadAllLines(GameDataTests.SheetPath("rules.csv"))
            .Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l.StartsWith("stun_regen,") ? "stun_regen,0,test" : l))).Rules!;
        var d = new Duel(noRegen, You(), new Loadout(Book), 0, 110, FighterStats.FromRules(noRegen),
            FighterStats.Enemy(1000, 1000, noRegen.StunMax, 100, 0));
        var landed = new List<string>();
        for (int i = 0; i < 4000 && !d.Two.IsStunDizzy; i++)
        {
            bool free = !d.One.State.IsInMove();
            bool inString = !free && d.One.Technique!.HasNext;
            bool ready = free && d.DistanceCm <= 100 && d.Two.State != FighterState.Hitstun;
            d.Step(inString || ready ? P(Slot.Square) : None, None, free && !ready ? MoveInput.WalkForward : MoveInput.None, MoveInput.None);
            if (d.Two.StunLostThisTick > 0) landed.Add(d.One.Technique!.Id);
        }
        Assert.True(d.Two.IsStunDizzy);
        Assert.Equal(Enumerable.Repeat(new[] { 1, 2, 3, 4 }, 3).SelectMany(s => s).Select(n => $"luohan_quan_{n}"), landed);
    }

    [Fact]
    public void A_stun_cell_on_a_move_that_never_hits_is_reported()
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("techniques.csv"));
        var row = text.Split('\n').First(l => l.StartsWith("timed_parry,"));
        var cells = row.TrimEnd('\r').Split(',');
        cells[Array.IndexOf(text.Split('\n').First(l => l.StartsWith("id,name")).TrimEnd('\r').Split(','), "stun")] = "15";
        var bad = text.Replace(row, string.Join(",", cells));
        var r = TechniqueCsv.Parse(bad);
        Assert.Contains(r.Errors, e => e.Contains("timed_parry") && e.Contains("'stun'"));
    }

    // ---------- No stamina ----------

    [Fact]
    public void An_enemy_has_no_stamina_its_moves_are_free_and_it_never_tires()
    {
        var palm = With((Slot.Square, "tiesha_zhang"));
        var d = Fight(apart: 600, enemy: palm); // out of reach: every palm misses
        Assert.True(d.Two.HasStunGauge);
        Assert.False(d.Two.UsesStamina);
        Assert.Equal(100, d.Two.StunGauge);
        // Ten 铁砂掌 in a row (20 stamina each, more than any stamina bar holds without a rest): all of them start.
        int palms = 0;
        for (int i = 0; i < 2000 && palms < 10; i++)
        {
            bool free = d.Two.CanAct;
            d.Step(None, free ? P(Slot.Square) : None);
            if (free && d.Two.State.IsInMove()) palms++;
        }
        Assert.Equal(10, palms);
        Assert.False(d.Two.IsExhausted);
        Assert.Equal(0, d.Two.Stamina);

        // The same with stamina runs out of breath long before that.
        var tired = new Duel(Rules, You(), palm, 0, 600);
        int tiredPalms = 0;
        for (int i = 0; i < 2000; i++)
        {
            bool free = tired.Two.CanAct;
            tired.Step(None, free ? P(Slot.Square) : None);
            if (free && tired.Two.State.IsInMove()) tiredPalms++;
            if (tired.Two.IsExhausted) break;
        }
        Assert.True(tired.Two.IsExhausted);
        Assert.True(tiredPalms < 10);
    }

    // ---------- Stun damage ----------

    [Fact]
    public void A_landed_hit_takes_its_stun_even_when_poise_holds()
    {
        var d = Fight(poise: Rules.PoiseHeavy);
        var hit = YouHit(d, Slot.Square);
        Assert.True(hit.Landed);
        Assert.True(hit.PoiseHeld); // no flinch
        Assert.Equal(100 - 20, d.Two.StunGauge);
        Assert.Equal(20, d.Two.StunLostThisTick);
        Assert.False(hit.StunBroke);
    }

    [Fact]
    public void Shihou_gong_takes_heavy_stun_from_an_enemy_and_no_longer_dizzies_it()
    {
        var d = Fight(apart: 120, qi: T("shihou_gong").QiCost);
        var roar = YouHit(d, Slot.Triangle);
        Assert.True(roar.Landed);
        Assert.False(roar.Dizzied);
        Assert.NotEqual(FighterState.Dizzy, d.Two.State);
        Assert.Equal(100 - 70, d.Two.StunGauge);
    }

    /// <summary>
    /// Two throws 罗汉拳 1 on tick 0 from 110 cm; you press 少林柔掌 on <paramref name="pressAt"/>. The duel to the end of the
    /// strike, and how your parry went.
    /// </summary>
    private static (Duel d, ParryOutcome how) YouParryAt(int pressAt)
    {
        var d = Fight(enemy: With((Slot.Square, "luohan_quan_1")));
        for (int i = 0; i < 60 && !d.Hits.Any(h => h.Attacker == Side.Two); i++)
            d.Step(i == pressAt ? P(Slot.L1) : None, i == 0 ? P(Slot.Square) : None);
        var strike = d.Hits.FirstOrDefault(h => h.Attacker == Side.Two);
        return (d, strike?.Parry ?? ParryOutcome.NotParried);
    }

    [Fact]
    public void Your_perfect_parry_takes_40_stun_and_your_plain_block_none()
    {
        bool perfect = false, plain = false;
        for (int at = 0; at < 20; at++)
        {
            var (d, how) = YouParryAt(at);
            if (how == ParryOutcome.PerfectParry)
            {
                perfect = true;
                Assert.Equal(100 - Rules.StunPerfectParry, d.Two.StunGauge);
                Assert.Equal(0, d.Two.Stamina); // no stamina to drain
            }
            if (how == ParryOutcome.Parried)
            {
                plain = true;
                Assert.Equal(100, d.Two.StunGauge);
            }
        }
        Assert.True(perfect && plain, "found both a perfect parry and a plain block");
        // Staggered, it gets it back only once it stands again.
        var (later, _) = YouParryAt(Enumerable.Range(0, 20).First(at => YouParryAt(at).how == ParryOutcome.PerfectParry));
        while (later.Two.State != FighterState.Idle) { Assert.Equal(60, later.Two.StunGauge); later.Step(None, None); }
    }

    [Fact]
    public void An_enemy_blocking_or_parrying_your_hit_takes_no_stun()
    {
        bool perfect = false, plain = false;
        for (int at = 0; at < 20; at++)
        {
            var d = Fight(enemy: With((Slot.L1, "timed_parry")));
            for (int i = 0; i < 60; i++) d.Step(i == 0 ? P(Slot.Square) : None, i == at ? P(Slot.L1) : None);
            var mine = d.Hits.FirstOrDefault(h => h.Attacker == Side.One);
            if (mine == null) continue;
            if (mine.Parry == ParryOutcome.PerfectParry) perfect = true;
            if (mine.Parry == ParryOutcome.Parried) plain = true;
            if (mine.Parry != ParryOutcome.NotParried) Assert.Equal(100, d.Two.StunGauge);
        }
        Assert.True(perfect && plain, "found both");
    }

    [Fact]
    public void A_guard_takes_no_stun()
    {
        var d = Fight(enemy: With((Slot.L1, "yingqi_gong")));
        var guard = SlotInput.Press(Slot.L1).Holding(Slot.L1);
        var holding = SlotInput.Hold(Slot.L1);
        // Raise the guard and keep holding it; your 罗汉拳 comes 10 ticks later.
        d.Step(None, guard);
        Steps(d, 9, _ => holding);
        var hit = YouHit(d, Slot.Square, _ => holding);
        Assert.True(hit.Guarded);
        Assert.Equal(100, d.Two.StunGauge);
    }

    [Fact]
    public void Each_clash_takes_its_own_stun_from_an_enemy_and_its_stamina_from_you()
    {
        var recoil = Clash.Effect(ClashOutcome.BothRecoil, Rules);
        Assert.Equal((Rules.ClashRecoilStamina, Rules.StunClashRecoil), (recoil.Target.StaminaLoss, recoil.Target.StunLoss));
        Assert.Equal((Rules.ClashRecoilStamina, Rules.StunClashRecoil), (recoil.Striker.StaminaLoss, recoil.Striker.StunLoss));
        var won = Clash.Effect(ClashOutcome.StrikerWins, Rules);
        Assert.Equal((Rules.ClashLoseStamina, Rules.StunClashLost), (won.Target.StaminaLoss, won.Target.StunLoss));
        var lost = Clash.Effect(ClashOutcome.TargetWins, Rules);
        Assert.Equal((Rules.ClashLoseStamina, Rules.StunClashLost), (lost.Striker.StaminaLoss, lost.Striker.StunLoss));
        var perfect = Clash.Effect(ClashOutcome.PerfectClash, Rules);
        Assert.Equal((0, Rules.StunPerfectClash), (perfect.Target.StaminaLoss, perfect.Target.StunLoss));
        Assert.Equal(0, perfect.Striker.StunLoss);

        // Played: your 罗汉拳 meets its 罗汉拳 (same weight): it loses 10 stun, you 5 stamina.
        bool bounced = false;
        for (int at = 0; at < 14 && !bounced; at++)
        {
            var d = Fight(enemy: With((Slot.Square, "luohan_quan_1")));
            int stamina = d.One.Stamina;
            for (int i = 0; i < 40 && !d.Hits.Any(); i++) d.Step(i == 0 ? P(Slot.Square) : None, i == at ? P(Slot.Square) : None);
            var clash = d.Hits.FirstOrDefault();
            if (clash?.Clash != ClashOutcome.BothRecoil) continue;
            bounced = true;
            Assert.Equal(100 - Rules.StunClashRecoil, d.Two.StunGauge);
            Assert.True(d.One.Stamina <= stamina - Rules.ClashRecoilStamina + 1, "you lost the clash's stamina");
        }
        Assert.True(bounced, "found a same-weight clash");
    }

    // ---------- Dizzy ----------

    [Fact]
    public void Emptied_the_enemy_is_dizzy_for_five_seconds_then_its_gauge_is_full_again()
    {
        var d = Fight(stun: 20, enemy: With((Slot.Square, "luohan_quan_1")));
        var hit = YouHit(d, Slot.Square);
        Assert.True(hit.StunBroke);
        Assert.Equal(FeelEvent.StunBreak, FeelEvent_Of(hit));
        Assert.True(d.Two.StunBrokeThisTick);
        Assert.Equal(0, d.Two.StunGauge);
        Assert.Equal(Rules.StunDizzyFrames, d.Two.DizzyFramesLeft);
        Assert.Equal(FighterState.Hitstun, d.Two.State); // the hit's own reaction first

        // It presses 罗汉拳 every tick: nothing starts. Once its hitstun is over it stands dizzy, the head shaking.
        int ticks = 0;
        while (d.Two.IsStunDizzy)
        {
            d.Step(None, P(Slot.Square));
            ticks++;
            if (!d.Two.IsStunDizzy) break;
            Assert.False(d.Two.State.IsInMove(), $"it acted on dizzy tick {ticks}");
            if (d.Two.State != FighterState.Hitstun) Assert.Equal(FighterState.Dizzy, d.Two.State);
            Assert.True(ticks < Rules.StunDizzyFrames);
        }
        Assert.Equal(Rules.StunDizzyFrames, ticks);
        Assert.True(d.Two.DizzyEndedThisTick);
        Assert.Equal(20, d.Two.StunGauge); // full again
        // Free again: the press it kept making starts its move on the very tick the dizzy ends.
        Assert.True(d.Two.State.IsInMove());
    }

    private static FeelEvent FeelEvent_Of(HitEvent hit) => FeelCue.Classify(hit);

    [Fact]
    public void Hits_on_a_dizzy_enemy_react_as_usual_with_the_exhausted_bonus_and_it_comes_back_to_the_dizzy()
    {
        // Heavy poise: the hit that empties the gauge makes it flinch all the same (Chan, 2026-12-24), with no push, and the
        // dizzy takes the poise with it.
        var d = Fight(stun: 20, poise: Rules.PoiseHeavy);
        var first = YouHit(d, Slot.Square);
        Assert.True(first.Flinched && first.StunBroke);
        Assert.False(first.PoiseHeld);
        Assert.Equal(0, first.KnockbackCm);
        Assert.Equal(FighterState.Hitstun, d.Two.State); // its reaction first, then dizzy
        Assert.Equal(0, d.Two.Poise);
        Steps(d, 40);
        int left = d.Two.DizzyFramesLeft;

        var second = YouHit(d, Slot.Square);
        Assert.False(second.PoiseHeld); // it reels now
        Assert.True(second.Flinched);
        Assert.Equal((T("luohan_quan_1").Damage * Rules.ExhaustedDamagePct + 50) / 100, second.Damage); // 6 -> 7
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        Assert.True(d.Two.DizzyFramesLeft < left); // the time ran on, never started again
        Assert.False(second.StunBroke);
        // Its hitstun over, it's back in the dizzy.
        while (d.Two.State == FighterState.Hitstun) d.Step(None, None);
        Assert.Equal(FighterState.Dizzy, d.Two.State);
        Assert.True(d.Two.IsStunDizzy);
    }

    [Theory]
    [InlineData("luohan_quan_1")]
    [InlineData("luohan_quan_4")] // a push-back blow
    [InlineData("huxing_quan_1")]
    public void A_tough_enemy_flinches_only_from_the_hit_that_breaks_its_gauge_and_from_every_hit_while_dizzy(string strike)
    {
        int stun = Rules.StunOf(T(strike));
        var d = new Duel(Rules, With((Slot.Square, strike)), new Loadout(Book), 0, 110, FighterStats.FromRules(Rules), FighterStats.Enemy(900, 900, 2 * stun, 100, 0));
        d.Two.SetPoise(50, Rules.PoiseRefillFrames);
        var firm = YouHit(d, Slot.Square); // its normal state: unmoved
        Assert.True(firm.PoiseHeld);
        Assert.False(d.Two.State.IsStunned());
        while (!d.One.CanAct) d.Step(None, None);
        d.Two.TakeStunDamage(d.Two.StunGauge - stun / 2); // (it comes back a little through the wind-up)
        var breaks = YouHit(d, Slot.Square);
        Assert.True(breaks.StunBroke && breaks.Flinched);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        Assert.Equal(T(strike).HitstunFrames, breaks.HitstunFrames);
        Assert.Equal(T(strike).Weight, d.Two.LastHitWeight); // this hit's own reaction
        Assert.False(d.Two.LastHitPushedBack);
        while (!d.One.CanAct) d.Step(None, None);
        Assert.True(YouHit(d, Slot.Square).Flinched); // dizzy: as any enemy
        // Over the dizzy, its poise back: unmoved again.
        while (d.Two.IsStunDizzy || d.Two.Poise == 0) d.Step(None, None);
        while (d.DistanceCm > 100) d.Step(None, None, MoveInput.WalkForward, MoveInput.None);
        Assert.True(YouHit(d, Slot.Square).PoiseHeld);
    }

    [Fact]
    public void A_dizzy_enemy_can_be_grabbed_and_cant_escape()
    {
        var d = Fight(apart: 95, stun: 20, poise: Rules.PoiseHeavy, enemy: With((Slot.R2, "qinna_shou"), (Slot.Square, "qinggong_dash")));
        d.Two.StepsInHitstun = true;
        YouHit(d, Slot.Square);
        Assert.True(d.Two.IsStunDizzy);
        Assert.False(d.Two.CanQuickStepOutOfHitstun);
        while (!d.One.CanAct) d.Step(None, P(Slot.Square)); // its escape dash: nothing
        Assert.True(d.Two.IsStunDizzy);
        var grab = YouHit(d, Slot.R2, _ => P(Slot.R2)); // it can't break out with a grab of its own either
        Assert.Equal(GrabPhase.Caught, grab.Grab);
        Assert.Equal(FighterState.Grabbed, d.Two.State);
        while (d.Two.State == FighterState.Grabbed) d.Step(None, P(Slot.R2));
        Assert.Contains(d.Hits, h => h.Attacker == Side.One && h.Grab == GrabPhase.Thrown);
    }

    [Fact]
    public void A_grab_takes_no_stun_without_the_knack()
    {
        foreach (var grab in new[] { "qinna_shou", "longzhua_shou" })
        {
            var d = new Duel(Rules, With((Slot.R2, grab)), new Loadout(Book), 0, 95, FighterStats.FromRules(Rules, 0), FighterStats.Enemy(300, 300, 100, 100, 0));
            for (int i = 0; i < 160; i++) d.Step(i == 0 || i % 12 == 0 && d.One.IsHolding ? P(Slot.R2) : None, None);
            Assert.True(d.Two.Hp < 300, grab);
            Assert.Equal(100, d.Two.StunGauge);
        }
    }

    [Fact]
    public void Thrown_down_by_the_hit_that_empties_it_the_dizzy_runs_on_the_floor_and_it_rises_by_itself_still_dizzy()
    {
        // With 擒王震魄 (窍门) the 小擒拿手 throw takes 40: a gauge of 40 breaks on it, and the throw knocks it down.
        var d = Fight(apart: 95, stun: 40);
        d.One.Loadout.AddKnack(KnackCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("knacks.csv"))).Sheet!.Find(KnackIds.QinlongZhenpo)!);
        var caught = YouHit(d, Slot.R2);
        Assert.Equal(GrabPhase.Caught, caught.Grab);
        while (d.Two.State == FighterState.Grabbed) d.Step(None, P(Slot.Square));
        var thrown = Assert.Single(d.Hits, h => h.Grab == GrabPhase.Thrown);
        Assert.True(thrown.StunBroke && thrown.KnockedDown);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        int dizzyAtThrow = d.Two.DizzyFramesLeft;

        // It presses a button every tick: no quick rise; it lies there until down_max, then the natural rise.
        int down = 0;
        while (d.Two.State == FighterState.KnockedDown)
        {
            d.Step(None, P(Slot.Square));
            down++;
        }
        Assert.True(down >= Rules.DownMax, $"rose after {down} ticks");
        Assert.Equal(FighterState.Rising, d.Two.State);
        Assert.True(d.Two.RisesNaturally);
        while (d.Two.State == FighterState.Rising) d.Step(None, P(Slot.Square));
        Assert.True(d.Two.IsStunDizzy, "time left after the rise");
        Assert.Equal(FighterState.Dizzy, d.Two.State);
        Assert.True(d.Two.DizzyFramesLeft < dizzyAtThrow);
    }

    // ---------- Coming back ----------

    [Fact]
    public void The_gauge_comes_back_only_while_idle_or_walking()
    {
        var d = Fight(apart: 110, enemy: With((Slot.Square, "luohan_quan_1")));
        YouHit(d, Slot.Square);
        Assert.Equal(80, d.Two.StunGauge);
        // Reeling: frozen.
        while (d.Two.State == FighterState.Hitstun)
        {
            d.Step(None, None);
            if (d.Two.State == FighterState.Hitstun) Assert.Equal(80, d.Two.StunGauge);
        }
        // Standing: stun_regen (10) a second.
        Steps(d, 60);
        Assert.Equal(90, d.Two.StunGauge);
        // Walking (back, away from you): the same.
        Steps(d, 30, twoMove: MoveInput.WalkBack);
        Assert.Equal(95, d.Two.StunGauge);
        // Its own attack: frozen until it's over.
        d.Step(None, P(Slot.Square));
        Assert.True(d.Two.State.IsInMove());
        while (d.Two.State.IsInMove())
        {
            Assert.Equal(95, d.Two.StunGauge);
            d.Step(None, None);
        }
        Steps(d, 30);
        Assert.Equal(100, d.Two.StunGauge); // and never past full
        Steps(d, 60);
        Assert.Equal(100, d.Two.StunGauge);
    }

    // ---------- Walls ----------

    private static Rules WallRules() =>
        RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("input_buffer", "6"), ("hp_max", "1000"), ("qi_max", "100"),
            ("qi_start", "0"), ("knockback_frames", "8"), ("arena_width", "400"), ("start_distance", "100"), ("min_distance", "80"),
            ("wall_min_cut", "20"), ("stun_medium", "10"), ("stun_dizzy_frames", "300"), ("exhausted_damage_pct", "120"))).Rules!;

    /// <summary>Lands on frame 5 (reach 200) and pushes 60 cm: from 170 the wall at 200 cuts it short (WallTests).</summary>
    private static Technique Shove() =>
        new("shove", "shove", Category.Waigong, Weight.Medium, false, 5, 3, 12, 0, 0, 0, 0, 6, true, 30, 200, "", 0, 0, knockbackCm: 60);

    private static Duel Walled(int stun)
    {
        var shove = Shove();
        var l = new Loadout(new TechniqueBook(new[] { shove }));
        l.Assign(Slot.Square, shove);
        var d = new Duel(WallRules(), l, new Loadout(new TechniqueBook(new[] { shove })), 70, 170,
            FighterStats.FromRules(WallRules()), FighterStats.Enemy(1000, 1000, stun, 100, 0));
        for (int i = 0; i < 14 && !d.IsOver; i++) d.Step(i == 0 ? P(Slot.Square) : None, None);
        return d;
    }

    [Fact]
    public void A_wall_takes_30_percent_of_an_enemys_gauge_and_never_makes_it_kneel()
    {
        var d = Walled(100);
        var wall = Assert.Single(d.Hits, h => h.Wall);
        Assert.Equal(0, wall.StaminaLost);
        Assert.False(wall.Knelt);
        Assert.Equal(100 - 10 - 30, d.Two.StunGauge); // the shove's 10, the wall's 30

        var broke = Walled(14); // 14 - 10 = 4 left: the wall's 30% of 14 (4) empties it
        var hit = Assert.Single(broke.Hits, h => h.Wall);
        Assert.True(hit.StunBroke);
        Assert.False(hit.Knelt);
        Assert.Equal(FeelEvent.StunBreak, FeelCue.Classify(hit));
        Assert.True(broke.Two.IsStunDizzy);
        Assert.NotEqual(FighterState.Kneel, broke.Two.State);
    }

    // ---------- The brain's rhythm ----------

    /// <summary>
    /// An enemy that attacks whenever it may (罗汉拳 1, no chain), against you standing still 110 cm off, with
    /// <paramref name="observe"/>: each of its attacks as (first tick, last tick) in the move, back-to-back ones apart.
    /// </summary>
    private static List<(int start, int end)> Attacks(int observe)
    {
        var style = new BrainStyle("t", "t", 0, 1, 100, 0, 0, 0, 0, 0, 0, 0, 0, observe: observe);
        var d = new Duel(Rules, new Loadout(Book), With((Slot.Square, "luohan_quan_1")), 0, 110, FighterStats.FromRules(Rules),
            FighterStats.Enemy(300, 300, 100, 100, 0));
        var brain = new Brain(style, 3);
        var attacks = new List<(int start, int end)>();
        var was = FighterState.Idle;
        for (int i = 0; i < 900 && !d.IsOver && attacks.Count < 5; i++)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(None, b.Slots, MoveInput.None, b.Move);
            var now = d.Two.State;
            bool attacking = now.IsInMove() && d.Two.Technique!.ReachCm > 0;
            bool started = attacking && now == FighterState.Startup && was != FighterState.Startup;
            if (was.IsInMove() && (!attacking || started)) attacks[attacks.Count - 1] = (attacks[attacks.Count - 1].start, i - 1);
            if (started) attacks.Add((i, -1));
            was = attacking ? now : FighterState.Idle;
        }
        return attacks.Where(a => a.end >= 0).ToList();
    }

    [Fact]
    public void After_each_attack_an_enemy_watches_its_observe_frames_before_attacking_again()
    {
        var watching = Attacks(60);
        Assert.True(watching.Count >= 3, $"only {watching.Count} attacks");
        for (int i = 1; i < watching.Count; i++)
            Assert.True(watching[i].start - watching[i - 1].end >= 60, $"attack {i + 1} came {watching[i].start - watching[i - 1].end} ticks after");

        // Without the pause it goes again at once.
        var pressing = Attacks(0);
        Assert.True(pressing.Count >= 2);
        Assert.True(pressing[1].start - pressing[0].end < 10, $"came {pressing[1].start - pressing[0].end} ticks after");
    }

    [Fact]
    public void The_brains_watch_longest_when_easy_and_shortest_when_hard_and_only_the_novice_stands_its_ground()
    {
        var sheet = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        Assert.Equal((90, 60, 30), (sheet.Find("novice")!.Observe, sheet.Find("monk")!.Observe, sheet.Find("master")!.Observe));
        Assert.Equal((0, 100, 100), (sheet.Find("novice")!.BackOff, sheet.Find("monk")!.BackOff, sheet.Find("master")!.BackOff));
    }

    /// <summary>
    /// An enemy with <paramref name="backOff"/> throws one 罗汉拳 1 at you standing 110 cm off, then watches (observe 120): did it
    /// back off, and how far apart you are once it has been idle a second.
    /// </summary>
    private static (bool backedOff, int apart) AfterOneAttack(int backOff)
    {
        var style = new BrainStyle("t", "t", 0, 1, 100, 0, 0, 0, 0, 0, 0, 0, 0, observe: 120, backOff: backOff);
        var d = new Duel(Rules, new Loadout(Book), With((Slot.Square, "luohan_quan_1")), 0, 110, FighterStats.FromRules(Rules),
            FighterStats.Enemy(300, 300, 100, 100, 0));
        var brain = new Brain(style, 3);
        bool attacked = false, backedOff = false;
        int idle = 0;
        for (int i = 0; i < 400 && idle < 60; i++)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(None, b.Slots, MoveInput.None, b.Move);
            attacked |= d.Two.State.IsInMove();
            backedOff |= brain.Intent == BrainIntent.BackingOff;
            if (attacked && !d.Two.State.IsInMove()) idle++;
        }
        Assert.True(attacked);
        return (backedOff, d.DistanceCm);
    }

    [Fact]
    public void An_enemy_with_back_off_0_stands_its_ground_after_its_attack()
    {
        var stays = AfterOneAttack(0);
        var steps = AfterOneAttack(100);
        Assert.False(stays.backedOff);
        Assert.True(steps.backedOff);
        Assert.True(steps.apart > stays.apart + 20, $"backed off to {steps.apart} cm, stood at {stays.apart} cm");
    }
}
