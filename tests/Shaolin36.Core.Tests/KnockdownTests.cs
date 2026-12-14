using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Knocked down (the 擒拿手 throw): lying on the floor, only 下路 strikes can hit you (Chan), at most down_hits_max times a
/// knockdown, damage only: you stay down and your time down isn't extended. After down_min
/// frames any button rises and a direction rolls away, both invincible; after down_max you rise by yourself; exhausted, you
/// stay down until stamina is back to exhausted_until. Played on the real sheets.
/// </summary>
public class KnockdownTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly List<Technique> Sheet = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
    private static readonly TechniqueBook Book = new(Sheet);

    private static Technique T(string id) => Book.Find(id)!;
    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    private static Loadout Full(Technique? extra = null)
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, T("luohan_quan_1"));
        l.Assign(Slot.Triangle, T("tiesha_zhang"));
        l.Assign(Slot.Circle, T("fengxue"));
        l.Assign(Slot.Cross, T("qinggong_dash"));
        l.Assign(Slot.L1, T("timed_parry"));
        l.Assign(Slot.R1, T("xianliao_shu"));
        l.Assign(Slot.R2, T("qinna_shou"));
        if (extra != null) l.Assign(Slot.L2, extra);
        return l;
    }

    /// <summary>Two lies knocked down 100 cm from One, knocked down just before tick 0 (so tick N is its frame N + 1 on the floor).</summary>
    private static Duel Downed(Technique? oneExtra = null, int? twoQi = null)
    {
        var d = new Duel(Rules, Full(oneExtra), Full(), 0, 100, null, twoQi);
        d.Two.KnockDown();
        return d;
    }

    /// <summary>Step until Two is no longer knocked down; returns the tick it got up on.</summary>
    private static int GetUpTick(Duel d, Func<int, SlotInput>? two = null, MoveInput twoMove = default)
    {
        while (d.Two.State == FighterState.KnockedDown) d.Step(None, two?.Invoke(d.Tick) ?? None, MoveInput.None, twoMove);
        return d.Tick - 1;
    }

    private static Technique Strike(string id, bool knockdown = false, bool hitsDown = false) =>
        new(id, id, Category.Waigong, Weight.Medium, false, 5, 3, 10, 0, 0, 5, 0, 7, false, 20, 120,
            knockdown: knockdown, hitsDown: hitsDown, knockbackCm: 0);

    // ---------- Only 下路 hits you on the floor ----------

    [Fact]
    public void Only_the_sheets_low_strikes_hit_a_downed_fighter()
    {
        Assert.All(Sheet, t => Assert.Equal(t.Height == HitHeight.Low && !t.IsGrab || t.HitsDownOnSheet && !t.IsGrab, t.HitsDown));
        Assert.True(T("huxing_quan_1").HitsDown); // 虎形拳 1's pounce is 下路 (Chan)
        Assert.False(T("luohan_quan_1").HitsDown);
        Assert.False(T("longzhua_shou").HitsDown); // a grab never catches a fighter on the floor, whatever its strikes' heights
    }

    /// <summary>Two has landed from the knockdown's fall (rules down_fall_frames): step One idle until then.</summary>
    private static void Landed(Duel d)
    {
        while (d.Two.DownRules!.IsFalling(d.Two)) d.Step(None, None);
    }

    [Fact]
    public void Strikes_pass_over_a_downed_fighter()
    {
        foreach (var slot in new[] { Slot.Square, Slot.Triangle, Slot.Circle })
        {
            var d = Downed();
            for (int i = 0; i < 18; i++)
            {
                Assert.Empty(d.Step(i == 0 ? P(slot) : None, None));
                Assert.Equal(FighterState.KnockedDown, d.Two.State);
            }
            Assert.Equal(Rules.HpMax, d.Two.Hp);
        }
    }

    [Fact]
    public void A_grab_cant_catch_a_downed_fighter()
    {
        var d = Downed();
        for (int i = 0; i < 16; i++) Assert.Empty(d.Step(i == 0 ? P(Slot.R2) : None, None));
        Assert.False(d.One.IsHolding);
    }

    [Fact]
    public void A_hits_down_move_deals_damage_and_leaves_them_down()
    {
        var d = Downed(Strike("stomp", hitsDown: true));
        Landed(d);
        var hits = new List<HitEvent>();
        for (int i = 0; i < 10; i++) hits.AddRange(d.Step(i == 0 ? P(Slot.L2) : None, None));
        var hit = Assert.Single(hits);
        Assert.True(hit.Landed);
        Assert.Equal(7, hit.Damage);
        Assert.Equal(0, hit.HitstunFrames);
        Assert.True(hit.DownHit);
        Assert.Equal(0, hit.KnockbackCm); // lying down, nobody slides them along the floor
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
    }

    private static Technique LowStrike(string id = "sweep", int knockback = 60) =>
        new(id, id, Category.Waigong, Weight.Medium, false, 5, 3, 10, 0, 0, 5, 0, 7, false, 20, 120,
            knockbackCm: knockback, heights: new[] { HitHeight.Low });

    [Fact]
    public void A_low_strike_hits_a_downed_fighter_with_no_push_and_the_floor_flinch_is_recorded()
    {
        var d = Downed(LowStrike());
        Landed(d);
        int at = d.Two.DownFrame;
        var hits = new List<HitEvent>();
        for (int i = 0; i < 10; i++) hits.AddRange(d.Step(i == 0 ? P(Slot.L2) : None, None));
        var hit = Assert.Single(hits);
        Assert.True(hit.Landed && hit.DownHit);
        Assert.Equal(7, hit.Damage);
        Assert.Equal(0, hit.KnockbackCm);
        Assert.Equal(1, d.Two.DownHitsTaken);
        Assert.InRange(d.Two.DownHitAt, at, d.Two.DownFrame);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
    }

    [Fact]
    public void A_low_strike_passes_over_a_fighter_still_falling()
    {
        var d = Downed(LowStrike());
        Assert.True(Rules.DownFallFrames > 10, "the sheet's fall is long enough to test");
        for (int i = 0; i < 9; i++) Assert.Empty(d.Step(i == 0 ? P(Slot.L2) : None, None)); // lands on frame 6-8: still falling
        Assert.Equal(Rules.HpMax, d.Two.Hp);
    }

    [Fact]
    public void A_downed_fighter_takes_at_most_down_hits_max_and_the_time_down_is_not_extended()
    {
        var d = Downed(LowStrike(), twoQi: 0);
        Landed(d);
        int landed = 0;
        // Strike again as soon as the last one has recovered, for as long as they lie there (no buttons: they rise at down_max).
        while (d.Two.State == FighterState.KnockedDown)
        {
            var press = d.One.State == FighterState.Idle ? P(Slot.L2) : None;
            landed += d.Step(press, None).Count(h => h.Landed);
        }
        Assert.Equal(Rules.DownHitsMax, landed);

        // They rose on their own on the same tick as a fighter nobody hit.
        var calm = Downed(LowStrike(), twoQi: 0);
        while (calm.Two.State == FighterState.KnockedDown) calm.Step(None, None);
        Assert.Equal(calm.Tick, d.Tick);
    }

    // ---------- Getting up ----------

    [Fact]
    public void Any_button_rises_once_down_min_has_passed()
    {
        var d = Downed();
        int up = GetUpTick(d, _ => P(Slot.L1)); // mashing from the start
        Assert.Equal(Rules.DownMin - 1, up);
        Assert.Equal(FighterState.Rising, d.Two.State);
        Assert.Null(d.Two.Technique); // the button only rose: no parry came out
        while (d.Two.State == FighterState.Rising) d.Step(None, None);
        Assert.Equal(up + Rules.RiseFrames, d.Tick - 1);
        Assert.True(d.Two.CanAct);
    }

    [Fact]
    public void Left_alone_you_rise_by_yourself_after_down_max()
    {
        var d = Downed();
        Assert.Equal(Rules.DownMax - 1, GetUpTick(d));
        Assert.Equal(FighterState.Rising, d.Two.State);
    }

    [Fact]
    public void Left_alone_the_rise_is_the_slower_natural_one_and_a_button_rises_quick()
    {
        // Chan (Dec 2026): no button, the natural rise (onto a hand and a knee, then up); a button, the kip-up.
        Assert.True(Rules.RiseNaturalFrames > Rules.RiseFrames);
        var d = Downed();
        int up = GetUpTick(d);
        Assert.True(d.Two.RisesNaturally);
        Assert.Equal(Rules.RiseNaturalFrames, d.Two.GetUpTotalFrames);
        while (d.Two.State == FighterState.Rising) d.Step(None, None);
        Assert.Equal(up + Rules.RiseNaturalFrames, d.Tick - 1);
        var quick = Downed();
        GetUpTick(quick, _ => P(Slot.L1));
        Assert.False(quick.Two.RisesNaturally);
        Assert.Equal(Rules.RiseFrames, quick.Two.GetUpTotalFrames);
    }

    [Fact]
    public void A_roll_travels_while_it_tumbles_slow_fast_slow_and_rises_where_it_stopped()
    {
        // Chan (2026-12-14): it skated along on its feet as it stood up. Now roll_distance goes over roll_slide_frames, eased.
        Assert.InRange(Rules.RollSlideFrames, 1, Rules.RollFrames - 1);
        var d = Downed();
        GetUpTick(d, twoMove: MoveInput.WalkBack);
        var steps = new List<int>();
        int last = d.DistanceCm;
        while (d.Two.State == FighterState.Rolling)
        {
            d.Step(None, None);
            steps.Add(d.DistanceCm - last);
            last = d.DistanceCm;
        }
        int slide = Rules.RollSlideFrames;
        Assert.True(steps.Count >= slide);
        Assert.True(steps[0] < steps[slide / 2], $"starts slow: {string.Join(",", steps)}");
        Assert.True(steps[slide - 2] < steps[slide / 2], $"slows down as the feet plant: {string.Join(",", steps)}");
        Assert.All(steps.Skip(slide), s => Assert.Equal(0, s));
    }

    [Fact]
    public void A_rolls_share_of_its_distance_eases_in_and_out_over_its_slide_frames()
    {
        var down = new DownRules(10, 100, 20, 24, 150, rollSlideFrames: 12);
        Assert.Equal(12, down.RollSlideFrames);
        Assert.Equal(0, down.RollCmAfter(0));
        Assert.Equal(75, down.RollCmAfter(6));      // halfway through, halfway there
        Assert.Equal(150, down.RollCmAfter(12));
        Assert.Equal(150, down.RollCmAfter(20));
        Assert.True(down.RollCmAfter(1) < 150 / 12, "the first frame goes less than an even share");
        Assert.Equal(24, new DownRules(10, 100, 20, 24, 150).RollSlideFrames);           // 0 = the whole roll
        Assert.Equal(24, new DownRules(10, 100, 20, 24, 150, rollSlideFrames: 40).RollSlideFrames);
    }

    [Fact]
    public void A_direction_rolls_away()
    {
        var d = Downed();
        int before = d.DistanceCm;
        GetUpTick(d, twoMove: MoveInput.WalkBack);
        Assert.Equal(FighterState.Rolling, d.Two.State);
        while (d.Two.State == FighterState.Rolling) d.Step(None, None);
        Assert.True(d.Two.CanAct);
        Assert.InRange(d.DistanceCm, before + Rules.RollDistance - 2, before + Rules.RollDistance + 2);
    }

    [Fact]
    public void Rising_and_rolling_are_invincible_but_no_just_dodge()
    {
        foreach (var roll in new[] { false, true })
        {
            var d = Downed();
            // Rise (or roll sideways, staying in reach) on tick down_min; a 罗汉拳 hit 1 pressed 8 ticks before lands mid-rise.
            int up = Rules.DownMin - 1;
            var hits = new List<HitEvent>();
            while (d.Tick <= up + 10)
            {
                int t = d.Tick;
                hits.AddRange(d.Step(t == up - 8 ? P(Slot.Square) : None, t == up && !roll ? P(Slot.Square) : None,
                    MoveInput.None, t == up && roll ? MoveInput.WalkRight : MoveInput.None));
            }
            Assert.Empty(hits);
            Assert.Equal(Rules.HpMax, d.Two.Hp);
        }
    }

    [Fact]
    public void Exhausted_you_stay_down_until_stamina_is_back()
    {
        var d = Downed();
        d.Two.LoseStamina(d.Two.Stamina);
        Assert.True(d.Two.IsExhausted);
        int up = GetUpTick(d, _ => P(Slot.Square));
        Assert.True(up > Rules.DownMax, "stays down past down_max while exhausted");
        Assert.False(d.Two.IsExhausted);
        Assert.True(d.Two.Stamina >= Rules.ExhaustedUntil);
    }

    // ---------- Knockdown on any move ----------

    [Fact]
    public void A_knockdown_strike_puts_them_on_the_floor_but_not_through_armor()
    {
        var d = new Duel(Rules, Full(Strike("sweep", knockdown: true)), Full(), 0, 100);
        var hits = new List<HitEvent>();
        for (int i = 0; i < 6; i++) hits.AddRange(d.Step(i == 0 ? P(Slot.L2) : None, None));
        Assert.True(Assert.Single(hits).KnockedDown);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);

        var armored = new Duel(Rules, Full(Strike("sweep", knockdown: true)), Full(), 0, 100, null, 30);
        hits.Clear();
        for (int i = 0; i < 6; i++) hits.AddRange(armored.Step(i == 0 ? P(Slot.L2) : None, i == 0 ? P(Slot.Triangle) : None));
        Assert.False(Assert.Single(hits).KnockedDown);
        Assert.NotEqual(FighterState.KnockedDown, armored.Two.State);
    }

    // ---------- The opponent brain ----------

    private static BrainStyle Style(int step) =>
        new("t", "t", reaction: 0, thinkEvery: 1, aggression: 100, punish: 100, chain: 0, parry: 0, perfect: 0, step: step,
            circle: 0, restBelow: 0, heavy: 0, guess: 0, heal: 0, grab: 100);

    [Theory]
    [InlineData(0, FighterState.Rising)]
    [InlineData(100, FighterState.Rolling)]
    public void The_brain_gets_up_as_soon_as_it_can(int step, FighterState expected)
    {
        var d = Downed();
        var brain = new Brain(Style(step), 1);
        while (d.Two.State == FighterState.KnockedDown)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(None, b.Slots, MoveInput.None, b.Move);
        }
        Assert.Equal(expected, d.Two.State);
        Assert.InRange(d.Tick - 1, Rules.DownMin - 1, Rules.DownMin);
    }

    [Fact]
    public void The_brain_doesnt_waste_attacks_on_a_downed_fighter()
    {
        var d = new Duel(Rules, Full(), Full(), 0, 100);
        d.One.KnockDown();
        var brain = new Brain(Style(0), 1);
        for (int i = 0; i < Rules.DownMin; i++)
        {
            d.Step(None, brain.Think(d, Side.Two).Slots);
            Assert.Null(d.Two.Technique);
        }
    }

    // ---------- Sheet checks ----------

    [Fact]
    public void Down_max_below_down_min_is_reported()
    {
        var r = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("down_min", "50"), ("down_max", "10")));
        Assert.Contains(r.Errors, e => e.Contains("down_max"));
    }

    private const string Header = "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,hold,knockdown,hits_down\n";

    [Theory]
    [InlineData("x,x,waigong,light,false,10,4,30,0,0,15,0,14,false,10,0,,0,0,0,true,false", "'knockdown' is set")]
    [InlineData("x,x,waigong,light,false,10,4,30,0,0,15,0,14,false,10,0,,0,0,0,false,true", "'hits_down' is set")]
    [InlineData("x,x,qinna,light,false,10,4,30,0,0,15,0,14,false,0,100,,0,0,30,true,true", "downed fighter")]
    [InlineData("x,x,qinna,light,false,10,4,30,0,0,15,0,14,false,0,100,,0,0,30,false,false", "'knockdown' true")]
    public void Bad_knockdown_cells_are_reported(string row, string expected)
    {
        var r = TechniqueCsv.Parse(Header + row + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(expected));
    }
}
