using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The default 轻功 dash on ✕ (Stage 3): longer than the quick step, invincible on startup, costs more stamina.
/// It goes the way the stick is held when pressed, or straight at the opponent with no direction held.
/// Played on the real technique and rules sheets.
/// </summary>
public class DashTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static Technique Dash => Book.Find("qinggong_dash")!;

    private static readonly SlotInput None = SlotInput.None;
    private static readonly SlotInput Cross = SlotInput.Press(Slot.Cross);
    private static readonly SlotInput Square = SlotInput.Press(Slot.Square);
    private static readonly SlotInput Triangle = SlotInput.Press(Slot.Triangle);

    /// <summary>The playtest loadout: 罗汉拳 on □, 铁砂掌 on △, 轻功 dash on ✕, 少林柔掌 on L1.</summary>
    private static Loadout Starter()
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, Book.Find("luohan_quan_1")!);
        l.Assign(Slot.Triangle, Book.Find("tiesha_zhang")!);
        l.Assign(Slot.Cross, Dash);
        l.Assign(Slot.L1, Book.Find("timed_parry")!);
        return l;
    }

    private static Duel DuelAt(int apart) => new(Rules, Starter(), Starter(), 0, apart);

    /// <summary>One presses ✕ on tick 0 with <paramref name="stick"/> held, then the dash plays out.</summary>
    private static Duel DashFrom(int apart, MoveInput stick)
    {
        var d = DuelAt(apart);
        d.Step(Cross, None, stick, MoveInput.None);
        for (int t = 1; t < Dash.TotalFrames; t++) d.Step(None, None);
        return d;
    }

    /// <summary>
    /// How far a whole dash takes you on an open floor: its slide (<see cref="Technique.DashCm"/>, by its last frame in the
    /// air) and the drift after it (dash_drift_frames, Chan 2026-12-11: inertia).
    /// </summary>
    private static int Travel => StepsCm(DuelAt(1000), Dash.TotalFrames, Cross, MoveInput.WalkBack).Sum();

    // ---------- The sheet ----------

    [Fact]
    public void The_sheet_dash_goes_farther_than_a_quick_step_costs_more_and_is_invincible_from_the_press()
    {
        Assert.Equal(Category.Qinggong, Dash.Category);
        Assert.True(Dash.DashCm > Math.Max(Rules.QuickStepDistance, Rules.QuickStepSideDistance));
        Assert.True(Dash.StaminaCost > Rules.QuickStepStamina);
        Assert.True(Dash.IsInvincible(0));
        Assert.True(Dash.InvincibleFrames >= 6);
        Assert.Equal(0, Dash.ReachCm); // it never strikes
    }

    // ---------- Direction ----------

    [Fact]
    public void With_no_direction_it_dashes_straight_at_the_opponent()
    {
        var d = DashFrom(450, MoveInput.None);
        Assert.Equal(450 - Travel, d.DistanceCm);
        Assert.Equal(Travel, d.One.XCm);
        Assert.Equal(0, d.One.ZCm);
    }

    [Fact]
    public void With_no_direction_it_closes_in_to_touching_range_and_stops()
    {
        var d = DashFrom(Dash.DashCm + 50, MoveInput.None);
        Assert.Equal(Rules.MinDistance, d.DistanceCm);
        Assert.Equal(Dash.DashCm + 50, d.Two.XCm); // the opponent isn't pushed
    }

    [Fact]
    public void From_the_duel_start_one_dash_in_puts_you_in_luohan_quan_reach()
    {
        var d = DashFrom(Rules.StartDistance, MoveInput.None);
        Assert.InRange(d.DistanceCm, Rules.MinDistance, Book.Find("luohan_quan_1")!.ReachCm);
    }

    [Fact]
    public void Held_back_it_dashes_away()
    {
        var d = DashFrom(200, MoveInput.WalkBack);
        Assert.Equal(-Travel, d.One.XCm);
        Assert.Equal(200 + Travel, d.DistanceCm);
    }

    [Fact]
    public void Held_to_the_side_it_curves_round_the_opponent()
    {
        var d = DashFrom(200, MoveInput.WalkRight);
        Assert.True(d.One.ZCm > 100, $"went {d.One.ZCm} cm to the side");
        Assert.InRange(d.DistanceCm, 200, 300);
    }

    [Fact]
    public void The_slide_is_its_startup_and_active_frames_then_it_drifts_on_a_little_and_recovers_in_place()
    {
        // Chan, 2026-12-11: as it spins on the floor it still slides on the way it dashed (inertia), not as far.
        int drift = Rules.DashDriftFrames;
        Assert.InRange(drift, 1, Dash.RecoveryFrames);
        var d = DuelAt(600);
        d.Step(Cross, None, MoveInput.WalkBack, MoveInput.None);
        for (int t = 1; t < Dash.DashFrames; t++) d.Step(None, None);
        int slid = d.One.XCm;
        Assert.Equal(-Dash.DashCm, slid);
        for (int t = Dash.DashFrames; t < Dash.DashFrames + drift; t++)
        {
            int before = d.One.XCm;
            d.Step(None, None);
            Assert.True(d.One.XCm <= before, $"recovery frame {t - Dash.DashFrames + 1}: slid back toward the opponent");
            Assert.True(d.One.IsDashing);
        }
        int drifted = slid - d.One.XCm;
        Assert.InRange(drifted, Dash.DashCm / 10, Dash.DashCm / 3); // a little: well short of the dash itself
        // Chan, 2026-12-24: it only comes to rest as the body does, back in its stance facing them.
        Assert.Equal(Dash.RecoveryFrames, drift);
        slid = d.One.XCm;
        for (int t = Dash.DashFrames + drift; t < Dash.TotalFrames; t++)
        {
            d.Step(None, None);
            Assert.Equal(slid, d.One.XCm);
            Assert.True(d.One.IsDashing);
        }
        d.Step(None, None);
        Assert.True(d.One.CanAct);
    }

    /// <summary>How far <paramref name="d"/>'s fighter One moves along X on each of the next <paramref name="ticks"/> ticks.</summary>
    private static List<int> StepsCm(Duel d, int ticks, SlotInput first, MoveInput stick, bool holdJump = false)
    {
        var steps = new List<int>();
        int at = d.One.XCm;
        for (int t = 0; t < ticks; t++)
        {
            if (t == 0) d.Step(first, None, stick, MoveInput.None);
            // A 纵云梯 is steered: the button and the stick held all the way for the whole jump.
            else if (holdJump) d.Step(SlotInput.Hold(Slot.Cross), None, stick, MoveInput.None);
            else d.Step(None, None);
            steps.Add(Math.Abs(d.One.XCm - at));
            at = d.One.XCm;
        }
        return steps;
    }

    [Fact]
    public void It_slows_down_over_its_last_frames_in_the_air_and_on_through_its_drift_instead_of_stopping_dead()
    {
        // Chan: the landing stopped dead. Full speed, then dash_ease_frames each slower than the last, the same distance in
        // the same frames. (A dash with a dash_from stays on the spot until then, then slides; 瞬身术 slides from the press.)
        // Chan, 2026-12-11: then it carries on (inertia), slowing on, through dash_drift_frames of its recovery: one slow-down
        // from the air to a stop on the floor, with no jolt at touchdown, ever more gently (2026-12-24).
        int from = Dash.DashFromFrame, slide = Dash.DashSlideFrames, land = Dash.DashFrames;
        int ease = Rules.DashEaseFrames, drift = Rules.DashDriftFrames, full = from + slide - ease;
        Assert.InRange(ease, 3, slide / 2);
        // In floor units (1/60 cm): it slows by less than a centimetre a frame, too fine for whole centimetres.
        var steps = new List<int>();
        var d = DuelAt(600);
        int at = d.One.Position.X;
        for (int t = 0; t < Dash.TotalFrames; t++)
        {
            if (t == 0) d.Step(Cross, None, MoveInput.WalkBack, MoveInput.None);
            else d.Step(None, None);
            steps.Add(Math.Abs(d.One.Position.X - at));
            at = d.One.Position.X;
        }
        string all = string.Join(" ", steps);
        Assert.Equal(Dash.DashCm * FloorPoint.UnitsPerCm, steps.Take(land).Sum());
        Assert.All(steps.Take(from), s => Assert.Equal(0, s));                       // the run-up, on the spot
        var moving = steps.Skip(from).Take(full - from).ToList();
        Assert.True(moving.Max() - moving.Min() <= 1, all); // one speed
        for (int t = full; t < land + drift; t++)
            Assert.True(steps[t] < steps[t - 1] || steps[t] <= 10 && steps[t] <= steps[t - 1] + 1, $"frame {t + 1}: {all}"); // (the last few are under 2 mm)
        int slowing = steps[full - 1] - steps[full];
        Assert.True(steps[land - 1] - steps[land] <= slowing + 1, $"jolts at touchdown: {all}"); // slows no harder there
        Assert.True(steps[land + drift - 1] * 4 <= steps[from], $"stops at {steps[land + drift - 1]} a frame: {all}");
        Assert.All(steps.Skip(land + drift), s => Assert.Equal(0, s));               // at rest for the rest of the recovery
    }

    [Fact]
    public void The_jump_keeps_one_speed_all_through_its_arc()
    {
        var jump = Book.Find("zongyun_ti")!;
        var l = new Loadout(Book);
        l.Assign(Slot.Cross, jump);
        var steps = StepsCm(new Duel(Rules, l, Starter(), 0, 600), jump.DashFrames, Cross, MoveInput.WalkForward, holdJump: true);
        Assert.Equal(jump.DashCm, steps.Sum());
        Assert.True(steps.Max() - steps.Min() <= 1, string.Join(" ", steps));
    }

    [Fact]
    public void Its_way_is_fixed_when_pressed_not_by_the_stick_afterwards()
    {
        var d = DuelAt(400);
        d.Step(Cross, None, MoveInput.WalkBack, MoveInput.None);
        for (int t = 1; t < Dash.TotalFrames; t++) d.Step(None, None, MoveInput.WalkForward, MoveInput.None);
        Assert.Equal(-Travel, d.One.XCm);
    }

    // ---------- Cost ----------

    [Fact]
    public void It_costs_its_stamina_and_cant_be_used_while_exhausted()
    {
        var d = DuelAt(400);
        d.Step(Cross, None);
        Assert.Equal(Rules.StaminaMax - Dash.StaminaCost, d.One.Stamina);

        var tired = DuelAt(400);
        tired.One.LoseStamina(Rules.StaminaMax);
        tired.Step(Cross, None);
        Assert.False(tired.One.IsDashing);
        Assert.Equal(0, tired.One.XCm);
    }

    // ---------- A perfect dodge loses them (Chan, 2026-12-17) ----------

    private static double Turned(FloorPoint a, FloorPoint b) =>
        Math.Abs(Math.Atan2((double)a.X * b.Z - (double)a.Z * b.X, (double)a.X * b.X + (double)a.Z * b.Z) * 180 / Math.PI);

    [Fact]
    public void A_just_dodge_loses_them_till_its_lose_lock_after_you_touch_down_your_hits_and_all()
    {
        // "Perfect dodge should also lose track from opponent briefly": they don't turn round on you as you land. Dash past
        // their side as their punch comes (an early just dodge on the press), then punch them from there.
        Assert.Equal(60, Dash.LoseLockFrames);
        var d = DuelAt(110);
        d.Two.CanLoseLock = true;
        var facing = d.Two.Facing;
        const int press = 2;
        int found = press + Dash.StartupFrames + Dash.ActiveFrames + Dash.LoseLockFrames; // touchdown + lose_lock
        var hits = new List<HitEvent>();
        bool stoodLost = false;
        for (int t = 0; t < found; t++)
        {
            bool free = t > press && d.One.State == FighterState.Idle;
            hits.AddRange(d.Step(t == press ? Cross : free ? Square : None, t == 0 ? Square : None,
                t >= press && t < press + 4 ? MoveInput.WalkRight : MoveInput.None, MoveInput.None));
            if (t < press) continue;
            Assert.False(d.Two.IsLockedOn, $"found you on tick {t}");
            Assert.InRange(Turned(facing, d.Two.Facing), 0, 1);
            stoodLost |= d.Two.State == FighterState.Idle; // free (their punch over), and still not turning to you
        }
        Assert.Contains(hits, h => h.JustDodged && h.Defender == Side.One);
        Assert.True(stoodLost);
        Assert.Contains(hits, h => h.Attacker == Side.One && h.Landed); // hit in the back, still lost
        Assert.True(Turned(d.Two.Facing, d.One.Position - d.Two.Position) > 90, "you weren't behind them");
        d.Step(None, None);
        Assert.True(d.Two.IsLockedOn);
    }

    [Fact]
    public void A_dash_that_dodges_nothing_doesnt_lose_them()
    {
        var d = DuelAt(300);
        d.Two.CanLoseLock = true;
        for (int t = 0; t < Dash.TotalFrames; t++)
        {
            d.Step(t == 0 ? Cross : None, None, t < 4 ? MoveInput.WalkRight : MoveInput.None, MoveInput.None);
            Assert.True(d.Two.IsLockedOn, $"lost you on tick {t}");
        }
    }

    // ---------- Invincible frames ----------

    [Fact]
    public void A_strike_landing_in_the_invincible_frames_passes_through()
    {
        // Touching range, so the dash in can't move: only the invincible frames can save you.
        var d = DuelAt(Rules.MinDistance);
        var jab = Book.Find("luohan_quan_1")!;
        int press = jab.StartupFrames - Dash.InvincibleFrames / 2; // the jab's active frames fall in the invincible ones
        for (int t = 0; t < 40; t++)
        {
            d.Step(t == press ? Cross : None, t == 0 ? Square : None);
            if (t == jab.StartupFrames) Assert.True(d.One.IsInvincible);
        }
        var dodge = Assert.Single(d.Hits); // the strike is spent: one just dodge, no hit later in its active frames
        Assert.True(dodge.JustDodged);
        Assert.False(dodge.Landed);
        Assert.Equal(Side.One, dodge.Defender);
        Assert.Equal(Rules.HpMax, d.One.Hp);
    }

    [Fact]
    public void A_just_dodge_gives_just_dodge_qi()
    {
        var d = DuelAt(Rules.MinDistance);
        var jab = Book.Find("luohan_quan_1")!;
        int press = jab.StartupFrames - Dash.InvincibleFrames / 2;
        for (int t = 0; t < 40; t++) d.Step(t == press ? Cross : None, t == 0 ? Square : None);
        Assert.Equal(5, Rules.JustDodgeQi);
        Assert.Equal(Rules.QiStart + Rules.JustDodgeQi, d.One.Qi);
        Assert.Equal(Rules.JustDodgeQi, d.Hits[0].DefenderQiGained);
    }

    // ---------- Combo escape ----------

    /// <summary>Two hits One at touching range with 罗汉拳 hit 1 on tick 0 (it lands on its startup frame).</summary>
    private static Duel HitByJab(out int hitTick)
    {
        var d = DuelAt(Rules.MinDistance);
        hitTick = Book.Find("luohan_quan_1")!.StartupFrames;
        for (int t = 0; t <= hitTick; t++) d.Step(None, t == 0 ? Square : None);
        Assert.Equal(FighterState.Hitstun, d.One.State);
        return d;
    }

    [Fact]
    public void The_dash_breaks_out_of_hitstun()
    {
        var d = HitByJab(out _);
        d.Step(Cross, None, MoveInput.WalkBack, MoveInput.None);
        Assert.True(d.One.IsDashing);
        Assert.True(d.One.EscapedHitstun);
        Assert.Equal(0, d.One.StunFramesLeft);
        Assert.Equal(Rules.StaminaMax - Dash.StaminaCost, d.One.Stamina);
    }

    [Fact]
    public void Nothing_else_breaks_out_of_hitstun()
    {
        var d = HitByJab(out _);
        d.Step(Square, None);
        Assert.Equal(FighterState.Hitstun, d.One.State);
        d.Step(SlotInput.Press(Slot.L1), None);
        Assert.Equal(FighterState.Hitstun, d.One.State);
    }

    [Fact]
    public void You_cant_escape_while_exhausted()
    {
        var d = HitByJab(out _);
        d.One.LoseStamina(Rules.StaminaMax);
        d.Step(Cross, None);
        Assert.Equal(FighterState.Hitstun, d.One.State);
    }

    [Fact]
    public void A_dash_from_a_normal_state_is_not_an_escape()
    {
        var d = DuelAt(400);
        d.Step(Cross, None);
        Assert.False(d.One.EscapedHitstun);
    }

    [Fact]
    public void An_escape_dash_passes_through_strikes_but_never_earns_a_just_dodge()
    {
        // One backed against the arena edge, so the escape dash can't carry it away: only its invincible frames matter.
        int edge = -Rules.ArenaWidth / 2;
        var d = new Duel(Rules, Starter(), Starter(), edge, edge + Rules.MinDistance);
        var jab1 = Book.Find("luohan_quan_1")!;
        var jab2 = Book.Find("luohan_quan_2")!;
        // Two chains hit 2 on the first chain frame: hit 1 lands on tick 13, hit 2 on 13 + 3 + 0 + 19 = 35.
        int hit2 = jab1.StartupFrames + jab1.ActiveFrames + jab2.StartupFrames;
        int press = hit2 - Dash.InvincibleFrames / 2; // still in hit 1's hitstun (13 + 27 = 40)
        for (int t = 0; t < hit2 + 2; t++)
        {
            var two = t == 0 || d.Two.InChainWindow && d.Two.StringHit == 1 ? Square : None;
            d.Step(t == press ? Cross : None, two, MoveInput.WalkBack, MoveInput.None);
            if (t == press) Assert.True(d.One.EscapedHitstun);
        }
        var only = Assert.Single(d.Hits); // hit 1 landed; hit 2 passed through with no just dodge
        Assert.True(only.Landed);
        Assert.Equal("luohan_quan_1", only.Technique.Id);
        Assert.Equal(Rules.QiStart, d.One.Qi);
        Assert.Equal(Rules.HpMax - jab1.Damage, d.One.Hp);
    }

    [Fact]
    public void Dashing_too_early_gets_caught_once_the_invincible_frames_end()
    {
        // 铁砂掌's first half of the wind-up is no early just dodge (dodge_window_pct 50), so only the invincible frames count.
        var d = DuelAt(Rules.MinDistance);
        d.Two.GainQi(20);
        var palm = Book.Find("tiesha_zhang")!;
        int press = palm.StartupFrames - palm.DodgeWindowFrames - Dash.InvincibleFrames; // first half, over well before the hit
        Assert.True(press >= 0);
        for (int t = 0; t < 50; t++) d.Step(t == press ? Cross : None, t == 0 ? Triangle : None);
        var hit = Assert.Single(d.Hits);
        Assert.True(hit.Landed);
        Assert.Equal(palm.StartupFrames, hit.Tick);
        Assert.Equal("qinggong_dash", hit.DefenderTechnique?.Id);
    }

    // ---------- Early just dodge (Chan) ----------

    [Fact]
    public void The_sheet_counts_the_whole_wind_up_but_only_the_iron_palms_last_half_and_never_a_grab()
    {
        var sheet = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        // 扫堂腿's charged sweep counts its last half too, like 铁砂掌 (its 34-frame wind-up is mostly the charge).
        foreach (var t in sheet.Where(t => t.ReachCm > 0 && !t.IsGrab && t.Id != "tiesha_zhang" && t.Id != "saotang_tui_c"))
            Assert.Equal(100, t.DodgeWindowPct);
        Assert.Equal(50, Book.Find("saotang_tui_c")!.DodgeWindowPct);
        var palm = Book.Find("tiesha_zhang")!;
        Assert.Equal(50, palm.DodgeWindowPct);
        Assert.Equal(palm.StartupFrames / 2, palm.DodgeWindowFrames);
        Assert.False(palm.InDodgeWindow(palm.StartupFrames / 2 - 1));
        Assert.True(palm.InDodgeWindow(palm.StartupFrames / 2));
        Assert.True(palm.InDodgeWindow(palm.StartupFrames + palm.ActiveFrames - 1)); // the hit frames count too
        Assert.False(palm.InDodgeWindow(palm.StartupFrames + palm.ActiveFrames));    // not the recovery
        var grab = Book.Find("qinna_shou")!;
        Assert.All(Enumerable.Range(0, grab.TotalFrames), f => Assert.False(grab.InDodgeWindow(f)));
        Assert.False(Book.Find("timed_parry")!.InDodgeWindow(0)); // no reach: nothing to dodge
    }

    [Fact]
    public void A_dash_started_inside_the_wedge_during_the_wind_up_is_a_just_dodge_at_once_and_spends_the_strike()
    {
        // Touching range, no direction: the dash can't carry you anywhere, and its invincible frames are over before the hit.
        var d = DuelAt(Rules.MinDistance);
        var jab = Book.Find("luohan_quan_1")!;
        const int press = 2;
        Assert.True(press + Dash.InvincibleFrames < jab.StartupFrames);
        for (int t = 0; t < 40; t++) d.Step(t == press ? Cross : None, t == 0 ? Square : None);
        var dodge = Assert.Single(d.Hits); // the just dodge on the press; the punch never lands afterwards
        Assert.Equal(press, dodge.Tick);
        Assert.True(dodge.JustDodged);
        Assert.True(dodge.EarlyDodge);
        Assert.False(dodge.Landed);
        Assert.Equal(Side.One, dodge.Defender);
        Assert.Equal("luohan_quan_1", dodge.Technique.Id);
        Assert.Equal(Rules.JustDodgeQi, dodge.DefenderQiGained);
        Assert.Equal(Rules.QiStart + Rules.JustDodgeQi, d.One.Qi);
        Assert.Equal(Rules.HpMax, d.One.Hp);
    }

    [Fact]
    public void A_dash_started_outside_the_wedge_is_no_early_just_dodge()
    {
        // Out of 罗汉拳 1's reach: the dash in carries you into it after the invincible frames, and the punch lands.
        var jab = Book.Find("luohan_quan_1")!;
        var d = DuelAt(jab.ReachCm + 60);
        const int press = 2;
        for (int t = 0; t < 40; t++) d.Step(t == press ? Cross : None, t == 0 ? Square : None);
        Assert.DoesNotContain(d.Hits, h => h.JustDodged);
        Assert.Contains(d.Hits, h => h.Landed && h.Defender == Side.One);
    }

    [Fact]
    public void A_dash_started_beside_the_wedge_is_no_early_just_dodge()
    {
        // In reach but outside the hit angle: the punch was aimed along X, so standing well off to the side is clear of it.
        var jab = Book.Find("luohan_quan_1")!;
        var d = DuelAt(300);
        d.Step(None, Square); // Two's punch aims along -X, at One
        d.One.Position = new FloorPoint(d.Two.Position.X, d.Two.Position.Z + 100 * FloorPoint.UnitsPerCm); // beside Two
        Assert.False(Duel.InWedge(d.Two, d.One.Position));
        d.Step(Cross, None, MoveInput.WalkBack, MoveInput.None);
        Assert.DoesNotContain(d.Hits, h => h.JustDodged);
        Assert.False(d.Two.HitLanded);
    }

    [Theory]
    [InlineData(17, false)] // the first half of 铁砂掌's 36-frame wind-up: too early
    [InlineData(18, true)]  // its last half
    [InlineData(35, true)]  // its last wind-up frame
    [InlineData(36, true)]  // its first hit frame
    public void The_iron_palm_only_gives_an_early_just_dodge_in_the_last_half_of_its_wind_up(int press, bool early)
    {
        var palm = Book.Find("tiesha_zhang")!;
        Assert.Equal(36, palm.StartupFrames);
        var d = DuelAt(Rules.MinDistance);
        d.Two.GainQi(palm.QiCost);
        for (int t = 0; t <= press; t++) d.Step(t == press ? Cross : None, t == 0 ? Triangle : None);
        Assert.Equal(early, d.Hits.Any(h => h.JustDodged && h.Tick == press));
    }

    [Fact]
    public void A_dash_in_a_grabs_reach_in_is_no_just_dodge_but_still_slips_it()
    {
        var l = Starter();
        l.Assign(Slot.R2, Book.Find("qinna_shou")!);
        var d = new Duel(Rules, Starter(), l, 0, Rules.MinDistance);
        var grab = Book.Find("qinna_shou")!;
        for (int t = 0; t < grab.StartupFrames + grab.ActiveFrames + 2; t++)
            d.Step(t == 5 ? Cross : None, t == 0 ? SlotInput.Press(Slot.R2) : None);
        Assert.Empty(d.Hits); // no just dodge, early or late, and no catch: the invincible frames slipped the grab
        Assert.NotEqual(FighterState.Grabbed, d.One.State);
        Assert.Equal(Rules.QiStart, d.One.Qi);
    }

    [Fact]
    public void The_dash_is_deterministic()
    {
        var a = DashFrom(300, new MoveInput(70, -70));
        var b = DashFrom(300, new MoveInput(70, -70));
        Assert.Equal(a.One.Position, b.One.Position);
    }

    // ---------- The brain uses it ----------

    private static BrainStyle Style(int step, int aggression = 0) =>
        new("test", "test", 0, 10, aggression, 0, 0, 0, 0, step, 0, 0, 0, 0);

    private static void Run(Duel duel, Brain brain, int ticks, Func<int, SlotInput>? you = null, Action? each = null)
    {
        for (int i = 0; i < ticks && !duel.IsOver; i++)
        {
            var b = brain.Think(duel, Side.Two);
            duel.Step(you?.Invoke(i) ?? None, b.Slots, MoveInput.None, b.Move);
            each?.Invoke();
        }
    }

    [Fact]
    public void The_brain_dashes_in_to_close_a_long_gap()
    {
        var d = DuelAt(600);
        var brain = new Brain(Style(step: 100, aggression: 100), 1); // it only goes in once it decides to attack (Chan)
        bool dashed = false;
        Run(d, brain, 30, each: () => dashed |= d.Two.IsDashing);
        Assert.True(dashed);
        Assert.Equal(BrainIntent.Closing, brain.Intent);
    }

    [Fact]
    public void The_brain_dashes_out_of_your_combo()
    {
        // You land 罗汉拳 hit 1 on the brain; it starts thinking once it's in hitstun.
        var d = DuelAt(Rules.MinDistance);
        var jab = Book.Find("luohan_quan_1")!;
        for (int t = 0; t <= jab.StartupFrames; t++) d.Step(t == 0 ? Square : None, None);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        var brain = new Brain(new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 100, 0, 0, 0, 0), 1);
        bool escaped = false;
        for (int i = 0; i < 5; i++)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(None, b.Slots, MoveInput.None, b.Move);
            escaped |= d.Two.EscapedHitstun;
        }
        Assert.True(escaped);
        Assert.Equal(BrainIntent.Escaping, brain.Intent);
    }

    [Fact]
    public void The_brain_dashes_aside_through_your_punch()
    {
        var d = DuelAt(110);
        var brain = new Brain(Style(step: 100), 1);
        bool dashed = false;
        Run(d, brain, 40, i => i == 0 ? Square : None, () => dashed |= d.Two.IsDashing);
        Assert.True(dashed);
        Assert.DoesNotContain(d.Hits, h => h.Landed);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
    }

    // ---------- 瞬身术's float (look only) ----------

    [Fact]
    public void The_flash_step_floats_up_off_the_push_stays_up_through_its_flight_and_is_down_by_its_last_active_frame()
    {
        // Chan 2026-12-10 (the 旋子): the run-up (the wind-up) is on the floor; the leap (the active frames) is the flight.
        Assert.InRange(Rules.DashFloatHeight, 1, 60); // a float, not a jump
        var d = DuelAt(300);
        d.Step(Cross, None, MoveInput.WalkBack, MoveInput.None);
        var lift = new List<int>();
        while (d.One.IsDashing)
        {
            Assert.Equal(d.One.IsInDashFlight, d.One.MoveFrame >= Dash.StartupFrames && d.One.MoveFrame < Dash.DashFrames);
            Assert.Equal(0, d.HeightCm(d.One)); // the rules' height (a 纵云梯's) never moves: hits work as on the floor
            lift.Add(d.DashLiftCm(d.One));
            d.Step(None, None);
        }
        Assert.Equal(Dash.TotalFrames, lift.Count);
        int start = Dash.StartupFrames, flight = Dash.ActiveFrames;
        Assert.All(lift.Take(start), h => Assert.Equal(0, h));                      // the run-up, on the floor
        Assert.True(lift[start] >= Rules.DashFloatHeight / 4, $"off the push: {lift[start]}");
        Assert.InRange(lift.Max(), Rules.DashFloatHeight - 1, Rules.DashFloatHeight);
        // Up through the middle of the flight (all but its first seventh and last three fourteenths: 2 and 3 frames of a
        // 14-frame flight), then down on its last active frame and through the recovery.
        int rising = flight / 7, falling = flight * 3 / 14;
        Assert.All(lift.Skip(start + rising).Take(flight - rising - falling), h => Assert.True(h >= Rules.DashFloatHeight * 3 / 4, $"sagged to {h}"));
        Assert.All(lift.Skip(Dash.DashFrames - 1), h => Assert.Equal(0, h));
        Assert.Equal(0, d.DashLiftCm(d.One));
    }

    [Fact]
    public void Only_the_flash_step_floats_not_the_jump()
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Cross, Book.Find("zongyun_ti")!);
        var d = new Duel(Rules, l, Starter(), 0, 300);
        d.Step(Cross, None);
        Assert.True(d.One.IsAirborne);
        Assert.False(d.One.IsInDashFlight);
        Assert.Equal(0, d.DashLiftCm(d.One));
    }

    [Fact]
    public void Zongyun_ti_holds_one_flying_pose_from_leaving_the_floor_until_it_touches_down()
    {
        // Wuxia film style (Chan): in the pose the moment the feet are off the floor, still in it all the way up and down,
        // and out of it the moment they touch.
        var sheet = Shaolin36.Core.Poses.PoseCsv.Parse(System.IO.File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var l = new Loadout(Book);
        l.Assign(Slot.Cross, Book.Find("zongyun_ti")!);
        var d = new Duel(Rules, l, Starter(), 0, 300);
        Shaolin36.Core.Poses.Pose? flying = null;
        int inAir = 0;
        bool landed = false;
        d.Step(Cross, None);
        while (d.One.State.IsInMove())
        {
            var held = d.One.IsAirborne ? SlotInput.Hold(Slot.Cross) : None;
            var pose = sheet.PoseAt(d.One);
            if (d.HeightCm(d.One) > 0)
            {
                Assert.False(landed, "takes off again");
                flying ??= pose;
                Assert.True(pose.SameAngles(flying), $"frame {d.One.MoveFrame + 1}: moves in the air");
                inAir++;
            }
            else if (flying != null && !landed)
            {
                landed = true;
                Assert.False(pose.SameAngles(flying), "still flying on the floor");
            }
            d.Step(held, None);
        }
        Assert.True(landed);
        Assert.Equal(Book.Find("zongyun_ti")!.DashFrames - 1, inAir); // off the floor from its first frame
        Assert.False(flying!.SameAngles(sheet.Stance));
    }
}
