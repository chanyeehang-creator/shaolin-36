using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The new actions skill levels unlock (the roguelike update, Phase 5): 瞬身术's second dash, 纵云梯's double jump and dive
/// kick, 硬气功's guard walk and timed parry, 佛心法's channel cancel and 易筋经's energy wave. Each is played in a real duel
/// next to the same duel without the level.
/// </summary>
public class NewActionTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly IReadOnlyList<Technique> All =
        TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
    private static readonly TechniqueBook Book = new(All);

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

    private static Loadout Jab() => With(Slot.Square, "luohan_quan_1");

    private static List<HitEvent> RunTo(Duel d, int tick, Func<int, SlotInput>? one = null, Func<int, SlotInput>? two = null)
    {
        var all = new List<HitEvent>();
        while (d.Tick <= tick && !d.IsOver) { int t = d.Tick; all.AddRange(d.Step(one?.Invoke(t) ?? None, two?.Invoke(t) ?? None)); }
        return all;
    }

    private static Func<int, SlotInput> At(int tick, Slot slot) => t => t == tick ? SlotInput.Press(slot) : None;
    private static Func<int, SlotInput> AtTicks(Slot slot, params int[] ticks) => t => ticks.Contains(t) ? SlotInput.Press(slot) : None;

    /// <summary>Pressed on <paramref name="from"/>, held after it.</summary>
    private static Func<int, SlotInput> HeldFrom(int from, Slot slot) =>
        t => t == from ? SlotInput.Press(slot) : t > from ? SlotInput.Hold(slot) : None;

    // ---------------------------------------------------------------- 瞬身术 Lv2 A: dash twice

    [Fact]
    public void Flash_step_lv2_A_dashes_again_from_its_recovery()
    {
        var dash = T("qinggong_dash");
        int recovery = dash.StartupFrames + dash.ActiveFrames;
        Duel Dashed(int upTo, params string[] effects)
        {
            var d = new Duel(Rules, With(Slot.Cross, "qinggong_dash", effects), new Loadout(Book), -450, 450);
            RunTo(d, upTo, one: AtTicks(Slot.Cross, 0, recovery + 2));
            return d;
        }

        var plain = Dashed(recovery + 2);
        Assert.Equal(FighterState.Recovery, plain.One.State);
        int sofar = 900 - Dashed(recovery + 1).DistanceCm; // before the second press: the first one's slide and a little drift

        var d = Dashed(recovery + 2, "dash_twice=1");
        Assert.Equal("qinggong_dash", d.One.Technique!.Id);
        Assert.Equal(0, d.One.MoveFrame);
        Assert.Equal(2, d.One.StringHit);
        Assert.Equal(Rules.StaminaMax - 2 * dash.StaminaCost, d.One.Stamina);
        // ...and it goes the whole way again: a whole dash on from where the first had got to (cutting its drift short).
        RunTo(plain, recovery + 2 + dash.TotalFrames + 5);
        RunTo(d, recovery + 2 + dash.TotalFrames + 5);
        int one = 900 - plain.DistanceCm, two = 900 - d.DistanceCm;
        Assert.InRange(two, sofar + one - 2, sofar + one + 2);
    }

    [Fact]
    public void Flash_step_lv2_A_dashes_only_twice()
    {
        var dash = T("qinggong_dash");
        int recovery = dash.StartupFrames + dash.ActiveFrames;
        var d = new Duel(Rules, With(Slot.Cross, "qinggong_dash", "dash_twice=1"), new Loadout(Book), -450, 450);
        // Pressed again in the second dash's recovery: it waits for the recovery to end, like any press.
        RunTo(d, 2 * recovery + 3, one: AtTicks(Slot.Cross, 0, recovery + 2, 2 * recovery + 3));
        Assert.Equal(FighterState.Recovery, d.One.State);
        Assert.Equal(2, d.One.StringHit);
    }

    // ---------------------------------------------------------------- 纵云梯 Lv3: double jump and dive kick

    /// <summary>
    /// One jumps straight up on tick 0 (the button held to tick 13), with <paramref name="effects"/>, and taps the button again
    /// on tick 15, near the top. Two stands <paramref name="apart"/> cm away, holding <paramref name="two"/>'s guard if asked.
    /// </summary>
    private static Duel Jump(int apart, int qi, Func<int, SlotInput>? two, Loadout? twoLoadout, out List<HitEvent> hits, int until,
        params string[] effects)
    {
        var d = new Duel(Rules, With(Slot.Cross, "zongyun_ti", effects), twoLoadout ?? new Loadout(Book), 0, apart, oneQi: qi);
        hits = RunTo(d, until, one: t => t == 0 || t == 15 ? SlotInput.Press(Slot.Cross) : t < 14 ? SlotInput.Hold(Slot.Cross) : None,
            two: two);
        return d;
    }

    [Fact]
    public void Cloud_ladder_lv3_A_double_jumps_from_where_you_tap()
    {
        var plain = Jump(400, 0, null, null, out _, 15);
        Assert.Equal("zongyun_ti", plain.One.Technique!.Id);
        RunTo(plain, 31);
        Assert.False(plain.One.IsAirborne);

        var d = Jump(400, 0, null, null, out _, 14, "double_jump=1");
        int tapped = d.HeightCm(d.One);
        Assert.True(tapped > Rules.StrikeTop);
        d.Step(SlotInput.Press(Slot.Cross), None);
        Assert.Equal("zongyun_ti_double", d.One.Technique!.Id);
        Assert.Equal("zongyun_ti", d.One.AirParent!.Id);
        // It rises double_jump_pct of jump_height above where it was tapped, then comes down and lands.
        int top = 0, landed = -1;
        while (d.Tick < 80)
        {
            d.Step(None, None);
            top = Math.Max(top, d.HeightCm(d.One));
            if (landed < 0 && !d.One.IsAirborne) landed = d.Tick;
        }
        int rise = Rules.JumpHeight * Rules.DoubleJumpPct / 100;
        Assert.InRange(top, tapped + rise - 3, tapped + rise);
        Assert.True(landed > 40, $"landed on tick {landed}");
        Assert.True(landed < 16 + T("zongyun_ti_double").DashFrames + 1, $"landed on tick {landed}");
    }

    [Fact]
    public void Its_roll_turns_over_in_the_air_not_on_the_floor()
    {
        // It was drawn rolling on the floor under where it was (Chan, 2026-12-24: "glitches the player back to floor").
        var d = Jump(400, 0, null, null, out _, 15, "double_jump=1");
        while (d.One.IsAirborne)
        {
            Assert.Equal((false, false), MoveReplay.Footing(d.One));
            d.Step(None, None);
        }
        Assert.True(MoveReplay.Footing(d.One).restOnFloor);
    }

    [Fact]
    public void Cloud_ladder_double_jump_only_once_and_keeps_the_jumps_landing_buff()
    {
        var d = Jump(400, 0, null, null, out _, 20, "double_jump=1", "land_buff_frames=120", "land_buff_pct=150");
        Assert.Equal("zongyun_ti_double", d.One.Technique!.Id);
        // A third tap does nothing.
        d.Step(SlotInput.Press(Slot.Cross), None);
        Assert.Equal("zongyun_ti_double", d.One.Technique!.Id);
        Assert.True(d.One.MoveFrame > 0);
        RunTo(d, 60);
        Assert.True(d.One.IsBuffed);
        Assert.Equal(150, d.One.BuffDamagePct);
    }

    [Fact]
    public void A_double_jump_height_rises_its_share_then_falls_to_the_floor()
    {
        Assert.Equal(100, Duel.DoubleJumpHeightCm(240, 50, 30, 100, 0));
        int peak = Enumerable.Range(1, 30).Max(p => Duel.DoubleJumpHeightCm(240, 50, 30, 100, p));
        Assert.InRange(peak, 217, 220);
        Assert.Equal(0, Duel.DoubleJumpHeightCm(240, 50, 30, 100, 60));
        // From the floor it still makes a small hop.
        Assert.InRange(Enumerable.Range(1, 30).Max(p => Duel.DoubleJumpHeightCm(240, 50, 30, 0, p)), 117, 120);
    }

    [Fact]
    public void Cloud_ladder_lv3_B_dive_kick_drops_and_staggers_whoever_is_close()
    {
        var dive = T("zongyun_ti_dive");
        Assert.Equal(10, dive.QiCost); // 1 Qi icon (0.5 rounded up when Qi went to icons, 2026-12-21)
        var d = Jump(100, 10, null, null, out var hits, 15 + dive.StartupFrames, "dive_kick=1");
        Assert.Equal("zongyun_ti_dive", d.One.Technique!.Id);
        Assert.Equal(0, d.One.Qi);
        Assert.False(d.One.IsAirborne);
        var wave = Assert.Single(hits);
        Assert.True(wave.Wave);
        Assert.True(wave.Landed);
        Assert.Equal(15 + dive.StartupFrames, wave.Tick);
        Assert.Equal(0, wave.Damage);
        Assert.Equal(Rules.WaveStagger, wave.HitstunFrames);
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal(d.Two.MaxHp, d.Two.Hp);
    }

    [Fact]
    public void Cloud_ladder_dive_kick_drops_straight_down()
    {
        var dive = T("zongyun_ti_dive");
        var d = Jump(400, 10, null, null, out _, 15, "dive_kick=1");
        int start = d.HeightCm(d.One);
        Assert.True(start > 0);
        int last = start;
        for (int i = 1; i < dive.StartupFrames; i++)
        {
            d.Step(None, None);
            int now = d.HeightCm(d.One);
            Assert.True(now < last, $"frame {i}: {now} cm after {last}");
            last = now;
        }
        Assert.Equal(400, d.DistanceCm);
    }

    [Fact]
    public void Cloud_ladder_dive_kick_needs_its_Qi_and_reach_and_a_guard_blocks_it()
    {
        int lands = 15 + T("zongyun_ti_dive").StartupFrames;
        // No Qi: the tap does nothing, the jump carries on.
        var broke = Jump(100, 9, null, null, out _, 15, "dive_kick=1");
        Assert.Equal("zongyun_ti", broke.One.Technique!.Id);

        // Out of wave_reach: no wave.
        Jump(Rules.WaveReach + 20, 10, null, null, out var far, lands, "dive_kick=1");
        Assert.Empty(far);

        // A 硬气功 guard facing it blocks it.
        var d = Jump(100, 10, HeldFrom(0, Slot.L2), With(Slot.L2, "yingqi_gong"), out var hits, lands, "dive_kick=1");
        var wave = Assert.Single(hits);
        Assert.True(wave.Wave);
        Assert.True(wave.Guarded);
        Assert.Equal(0, wave.HitstunFrames);
        Assert.NotEqual(FighterState.Stagger, d.Two.State);
    }

    // ---------------------------------------------------------------- 硬气功 Lv2 B: walk while guarding

    /// <summary>How far One gets in 12 ticks walking <paramref name="way"/> while it holds 硬气功 with <paramref name="effects"/>.</summary>
    private static Duel GuardWalk(int apart, MoveInput way, out int walked, params string[] effects)
    {
        var d = new Duel(Rules, With(Slot.L2, "yingqi_gong", effects), new Loadout(Book), 0, apart);
        RunTo(d, 4, one: HeldFrom(0, Slot.L2));
        Assert.True(d.One.IsHoldingGuard);
        var from = d.One.Position;
        for (int i = 0; i < 12; i++) d.Step(SlotInput.Hold(Slot.L2), None, way, MoveInput.None);
        Assert.True(d.One.IsHoldingGuard);
        walked = (int)Math.Round((d.One.Position - from).Length / FloorPoint.UnitsPerCm);
        return d;
    }

    [Fact]
    public void Iron_shirt_lv2_B_walks_slowly_behind_the_guard()
    {
        var free = new Duel(Rules, new Loadout(Book), new Loadout(Book), 0, 400);
        for (int i = 0; i < 12; i++) free.Step(None, None, MoveInput.WalkForward, MoveInput.None);
        int walk = 400 - free.DistanceCm;

        GuardWalk(400, MoveInput.WalkForward, out int plain);
        Assert.Equal(0, plain);
        var d = GuardWalk(400, MoveInput.WalkForward, out int slow, "guard_walk=1");
        Assert.InRange(slow, walk * Rules.GuardWalkPct / 100 - 1, walk * Rules.GuardWalkPct / 100 + 1);
        Assert.Equal("yingqi_gong", d.One.Technique!.Id);
    }

    [Fact]
    public void Iron_shirt_lv2_B_keeps_facing_you_as_it_walks_round()
    {
        var d = GuardWalk(110, MoveInput.WalkRight, out int walked, "guard_walk=1");
        Assert.True(walked > 10);
        var to = d.Two.Position - d.One.Position;
        double cos = FloorPoint.Dot(d.One.Facing, to) / (d.One.Facing.Length * to.Length);
        Assert.True(cos > 0.999, $"cos {cos}");

        // ...so a strike from in front is still guarded.
        var two = Jab();
        var g = new Duel(Rules, With(Slot.L2, "yingqi_gong", "guard_walk=1"), two, 0, 110);
        RunTo(g, 4, one: HeldFrom(0, Slot.L2));
        var hits = new List<HitEvent>();
        for (int i = 0; i < 16; i++)
            hits.AddRange(g.Step(SlotInput.Hold(Slot.L2), i == 0 ? SlotInput.Press(Slot.Square) : None, MoveInput.WalkRight, MoveInput.None));
        Assert.True(Assert.Single(hits).Guarded);
    }

    // ---------------------------------------------------------------- 硬气功 Lv3 B: guarding at parry timing parries

    /// <summary>Two's jab lands on tick 13; One raises 硬气功 (with <paramref name="effects"/>) on <paramref name="guardAt"/>.</summary>
    private static HitEvent Meet(int guardAt, Loadout? two, out Duel d, params string[] effects)
    {
        d = new Duel(Rules, With(Slot.L2, "yingqi_gong", effects), two ?? Jab(), 0, 100);
        return Assert.Single(RunTo(d, 13, one: HeldFrom(guardAt, Slot.L2), two: At(0, Slot.Square)));
    }

    [Fact]
    public void Iron_shirt_lv3_B_a_guard_raised_just_in_time_is_a_perfect_parry()
    {
        // Raised guard_parry_frames before the hit or later: a perfect parry, the striker staggered, the guard still up.
        var parry = Meet(13 - (Rules.GuardParryFrames - 1), null, out var d, "guard_parry=1");
        Assert.Equal(ParryOutcome.PerfectParry, parry.Parry);
        Assert.Equal(0, parry.Damage);
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal("yingqi_gong", d.One.Technique!.Id);
        Assert.True(d.One.IsHoldingGuard);

        // A frame sooner: a plain block.
        var early = Meet(13 - Rules.GuardParryFrames, null, out d, "guard_parry=1");
        Assert.Equal(ParryOutcome.NotParried, early.Parry);
        Assert.True(early.Guarded);
        Assert.NotEqual(FighterState.Stagger, d.Two.State);

        // Without the level, just in time is a plain block too.
        var plain = Meet(13 - (Rules.GuardParryFrames - 1), null, out _);
        Assert.True(plain.Guarded);
        Assert.Equal(ParryOutcome.NotParried, plain.Parry);
    }

    [Fact]
    public void Iron_shirt_lv3_B_parries_an_unblockable_strike_but_only_blocks_energy()
    {
        int late = 13 - (Rules.GuardParryFrames - 1);
        var unblockable = With(Slot.Square, "luohan_quan_1", "unblockable=1");
        // An unblockable jab goes through the guard...
        Assert.True(Meet(0, unblockable, out _, "guard_parry=1").Landed);
        // ...but a guard raised just in time parries it, like 少林柔掌's perfect frames.
        Assert.Equal(ParryOutcome.PerfectParry, Meet(late, With(Slot.Square, "luohan_quan_1", "unblockable=1"), out _, "guard_parry=1").Parry);

        // 狮吼功 (pure energy) just in time is only blocked: energy can't be parried.
        var roar = T("shihou_gong");
        var d = new Duel(Rules, With(Slot.L2, "yingqi_gong", "guard_parry=1"), With(Slot.Square, "shihou_gong"), 0, 100, twoQi: roar.QiCost);
        var hits = RunTo(d, roar.StartupFrames, one: HeldFrom(roar.StartupFrames - 2, Slot.L2), two: At(0, Slot.Square));
        var hit = Assert.Single(hits);
        Assert.True(hit.Guarded);
        Assert.Equal(ParryOutcome.NotParried, hit.Parry);
    }

    // ---------------------------------------------------------------- 佛心法 Lv2 A: a quick step or 轻功 cuts the channel

    private static Duel Channel(params string[] effects)
    {
        var heal = T("xianliao_shu");
        var l = With(Slot.R1, "xianliao_shu", effects);
        l.Assign(Slot.Cross, T("qinggong_dash"));
        var d = new Duel(Rules, l, Jab(), 0, 400, oneQi: 20);
        RunTo(d, heal.StartupFrames + 10, one: At(0, Slot.R1));
        Assert.Equal(FighterState.Active, d.One.State);
        return d;
    }

    [Fact]
    public void Healing_lv2_A_a_dash_or_quick_step_cuts_the_channel_short()
    {
        var plain = Channel();
        plain.Step(SlotInput.Press(Slot.Cross), None);
        Assert.Equal("xianliao_shu", plain.One.Technique!.Id);
        plain = Channel();
        plain.Step(None, None, MoveInput.Step(StepDirection.Back), MoveInput.None);
        Assert.Equal(FighterState.Active, plain.One.State);

        var d = Channel("channel_cancel=1");
        d.Step(SlotInput.Press(Slot.Cross), None);
        Assert.Equal("qinggong_dash", d.One.Technique!.Id);
        d = Channel("channel_cancel=1");
        d.Step(None, None, MoveInput.Step(StepDirection.Back), MoveInput.None);
        Assert.Equal(FighterState.QuickStep, d.One.State);
        // Cut short, it never heals.
        int hp = d.One.Hp;
        RunTo(d, 120);
        Assert.Equal(hp, d.One.Hp);
    }

    // ---------------------------------------------------------------- 易筋经 Lv2 B: the finished buff sends a wave

    private static Duel Buff(int apart, Loadout? two, Func<int, SlotInput>? twoInput, out List<HitEvent> hits, params string[] effects)
    {
        var buff = T("yijinjing");
        var d = new Duel(Rules, With(Slot.R1, "yijinjing", effects), two ?? new Loadout(Book), 0, apart, oneQi: 10);
        hits = RunTo(d, buff.StartupFrames + buff.ActiveFrames, one: At(0, Slot.R1), two: twoInput);
        Assert.True(d.One.BuffedThisTick);
        return d;
    }

    [Fact]
    public void Sinew_classic_lv2_B_the_finished_buff_staggers_them_if_close()
    {
        Buff(100, null, null, out var none);
        Assert.Empty(none);

        var d = Buff(100, null, null, out var hits, "buff_wave=1");
        var wave = Assert.Single(hits);
        Assert.True(wave.Wave);
        Assert.Equal(Side.One, wave.Attacker);
        Assert.Equal(0, wave.Damage);
        Assert.Equal(Rules.WaveStagger, wave.HitstunFrames);
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal(d.Two.MaxHp, d.Two.Hp);

        Buff(Rules.WaveReach + 20, null, null, out var far, "buff_wave=1");
        Assert.Empty(far);
    }

    [Fact]
    public void Sinew_classic_wave_is_blocked_by_a_guard_and_held_by_armor()
    {
        var d = Buff(100, With(Slot.L2, "yingqi_gong"), HeldFrom(0, Slot.L2), out var hits, "buff_wave=1");
        Assert.True(Assert.Single(hits).Guarded);
        Assert.NotEqual(FighterState.Stagger, d.Two.State);

        // 铁砂掌 empowered has hyper armor through its wind-up: the wave doesn't move it.
        var palm = T("tiesha_zhang");
        var buff = T("yijinjing");
        var a = new Duel(Rules, With(Slot.R1, "yijinjing", "buff_wave=1"), With(Slot.Triangle, "tiesha_zhang"), 0, 100, oneQi: 10,
            twoQi: palm.EmpowerQi);
        var armored = RunTo(a, buff.StartupFrames + buff.ActiveFrames, one: At(0, Slot.R1),
            two: At(buff.StartupFrames + buff.ActiveFrames - 5, Slot.Triangle));
        var wave = Assert.Single(armored);
        Assert.True(wave.DefenderArmored);
        Assert.Equal(0, wave.HitstunFrames);
        Assert.Equal("tiesha_zhang", a.Two.Technique!.Id);
    }

    // ---------------------------------------------------------------- the sheets

    [Fact]
    public void New_action_effects_only_go_on_moves_that_have_them()
    {
        void Bad(string id, string effect) =>
            Assert.Throws<ArgumentException>(() => TechniqueUpgrades.Apply(T(id), new[] { UpgradeCsv.ParseEffect(effect, out _)! }));
        Bad("luohan_quan_1", "dash_twice=1");  // not a dash
        Bad("zongyun_ti", "dash_twice=1");     // a jump, not a dash
        Bad("qinggong_dash", "double_jump=1"); // names no double jump
        Bad("qinggong_dash", "dive_kick=1");   // names no dive kick
        Bad("timed_parry", "guard_walk=1");    // not a guard
        Bad("timed_parry", "guard_parry=1");   // not a guard
        Bad("luohan_quan_1", "channel_cancel=1"); // not 炼气
        Bad("xianliao_shu", "buff_wave=1");    // not a 易筋经 buff
    }

    [Fact]
    public void Air_moves_never_sit_on_a_button()
    {
        var learnable = Book.Learnable.Select(t => t.Id).ToList();
        Assert.Contains("zongyun_ti", learnable);
        Assert.DoesNotContain("zongyun_ti_double", learnable);
        Assert.DoesNotContain("zongyun_ti_dive", learnable);
        Assert.DoesNotContain("luohan_quan_2", learnable);
        Assert.True(Book.IsFollowUp("zongyun_ti_dive"));
        Assert.False(Book.IsFollowUp("zongyun_ti"));
        Assert.Equal(new[] { "zongyun_ti_double", "zongyun_ti_dive" }, T("zongyun_ti").FollowUps.Where(f => f.StartsWith("zongyun")).ToArray());

        // No levels of their own: they are the jump's.
        var errors = UpgradeCsv.Parse("move,level,option,text,effects\nzongyun_ti_dive,1,A,a,\nzongyun_ti_dive,1,B,b,\n").Sheet!.Check(Book);
        Assert.Contains(errors, e => e.Contains("air move"));
    }

    // ---------------------------------------------------------------- techniques.csv's air rows

    private const string AirHeader =
        "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,dash,jump,double_jump,dive_kick,air";

    private static string JumpRow(string doubleJump, string diveKick) =>
        $"j,J,qinggong,light,false,4,26,12,0,0,15,0,0,false,0,0,,0,0,300,true,{doubleJump},{diveKick},";
    private const string DoubleRow = "dj,DJ,qinggong,light,false,2,28,12,0,0,0,0,0,false,0,0,,0,0,150,true,,,true";
    private const string DiveRow = "dk,DK,qinggong,light,false,8,1,24,0,0,0,5,0,false,0,0,,0,0,,,,,true";

    private static TechniqueCsv.Result Air(params string[] rows) => TechniqueCsv.Parse(AirHeader + "\n" + string.Join("\n", rows));

    [Fact]
    public void A_jump_names_its_air_moves()
    {
        var r = Air(JumpRow("dj", "dk"), DoubleRow, DiveRow);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var jump = r.Techniques[0];
        Assert.Equal("dj", jump.DoubleJump);
        Assert.Equal("dk", jump.DiveKick);
        Assert.True(r.Techniques[1].Air && r.Techniques[1].IsJump);
        Assert.True(r.Techniques[2].Air && !r.Techniques[2].IsJump);
    }

    [Theory]
    [InlineData("dj", "dk", "a,A,qinggong,light,false,2,15,15,0,0,15,0,0,false,0,0,,0,0,260,,,dk,", "only a jump")]
    [InlineData("dj", "", "", "no jump names it")]
    [InlineData("dj", "zz", "", "no technique has that id")]
    [InlineData("dk", "dj", "", "must be a jump")]
    public void Air_rows_are_checked(string doubleJump, string diveKick, string extra, string error)
    {
        var rows = new List<string> { JumpRow(doubleJump, diveKick), DoubleRow, DiveRow };
        if (extra.Length > 0) rows.Add(extra);
        var r = Air(rows.ToArray());
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(error));
    }

    [Fact]
    public void An_air_move_needs_air_true()
    {
        var r = Air(JumpRow("dj", "dk"), DoubleRow, DiveRow.Replace(",true", ","));
        Assert.Contains(r.Errors, e => e.Contains("needs 'air' true"));
    }
}
