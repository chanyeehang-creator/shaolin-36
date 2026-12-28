using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 扫堂腿, Chan's third 外功 (Dec 2026), and the swept reaction (poise update, step 5). A tap is two low kicks (the second on a
/// second press); held through the wind-up it charges into one slow sweep that knocks down face up whatever the poise, and
/// letting go during the charge drops back to the first kick. Played on the real sheets.
/// </summary>
public class SaotangTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;
    private static Technique Kick1 => T("saotang_tui_1");
    private static Technique Kick2 => T("saotang_tui_2");
    private static Technique Charged => T("saotang_tui_c");
    private static readonly SlotInput None = SlotInput.None;
    private static readonly Slot Sq = Slot.Square;

    private static Loadout With(params (Slot slot, string id)[] moves)
    {
        var l = new Loadout(Book);
        foreach (var (slot, id) in moves) l.Assign(slot, T(id));
        return l;
    }

    private static Loadout Sweeper() => With((Sq, "saotang_tui_1"));

    /// <summary>One (扫堂腿 on □) and Two <paramref name="apart"/> cm apart; One plays as you (dodge cancel, Two shows its charge early).</summary>
    private static Duel Duel(int apart = 100, Loadout? one = null, Loadout? two = null)
    {
        var d = new Duel(Rules, one ?? Sweeper(), two ?? new Loadout(Book), 0, apart);
        d.FavourOne(false);
        return d;
    }

    /// <summary>Press □ on tick 0 and hold it until (not including) <paramref name="releaseAt"/>.</summary>
    private static Func<int, SlotInput> HoldUntil(int releaseAt) => t => t == 0 ? SlotInput.Press(Sq) : t < releaseAt ? SlotInput.Hold(Sq) : None;

    /// <summary>Steps <paramref name="ticks"/> ticks with One pressing as told (and Two as told); every event.</summary>
    private static List<HitEvent> Run(Duel d, int ticks, Func<int, SlotInput> one, Func<int, SlotInput>? two = null, Func<int, MoveInput>? oneMove = null)
    {
        var hits = new List<HitEvent>();
        for (int i = 0; i < ticks && !d.IsOver; i++)
        {
            int t = d.Tick;
            hits.AddRange(d.Step(one(t), two?.Invoke(t) ?? None, oneMove?.Invoke(t) ?? MoveInput.None, MoveInput.None));
        }
        return hits;
    }

    // ---------- The sheet ----------

    [Fact]
    public void Chans_hit_data_is_on_the_sheet()
    {
        Assert.Equal(Category.Waigong, Kick1.Category);
        Assert.Equal((Weight.Light, HitHeight.Low, 1), (Kick1.Weight, Kick1.Height, Kick1.ChainNumber));
        Assert.Equal((Weight.Light, HitHeight.Low, 2), (Kick2.Weight, Kick2.Height, Kick2.ChainNumber));
        Assert.Equal((Weight.Medium, HitHeight.Low, 5), (Charged.Weight, Charged.Height, Charged.ChainNumber));
        Assert.Equal("saotang_tui_2", Kick1.Next);
        Assert.Equal("saotang_tui_c", Kick1.Charge);
        Assert.False(Kick1.AutoChain); // Chan: press again for kick 2
        Assert.True(Charged.Sweep);
        Assert.False(Kick1.Sweep || Kick2.Sweep);
        // Every hit is 下路, so the kicks strike a fighter lying down.
        Assert.True(Kick1.HitsDown && Kick2.HitsDown && Charged.HitsDown);
        // Damage: the kicks a little under 虎形拳's, the charged sweep half of 铁砂掌, which costs Qi.
        Assert.True(Kick1.Damage < T("huxing_quan_2").Damage && Kick2.Damage < T("huxing_quan_2").Damage);
        Assert.Equal(T("tiesha_zhang").Damage, Charged.Damage * 2);
        // The charge comes first in its wind-up, then the flow onto the hands and the swing.
        Assert.InRange(Charged.ChargeFrames, 1, Charged.StartupFrames - 1);
    }

    [Fact]
    public void Chans_second_round_numbers_are_on_the_sheet()
    {
        // The tap's wind-up is half as long (15 to 8 frames: the charge starts there), then 4 frames flow into the kick: it
        // lands on frame 12, still sooner than the old 15.
        Assert.Equal(8, Kick1.ChargeAt);
        Assert.Equal(12, Kick1.StartupFrames);
        // Every kick reaches 30% further than 120 / 120 / 125, and the two tap kicks step in further (10 to 20 cm).
        // Chan, 2026-12-26: the charged sweep doesn't move at all; its old 15 cm step went into its reach (163 to 178).
        Assert.Equal((156, 156, 178), (Kick1.ReachCm, Kick2.ReachCm, Charged.ReachCm));
        Assert.Equal((20, 20), (Kick1.AdvanceCm, Kick2.AdvanceCm));
        Assert.Equal((0, 0, 0, 0), (Kick1.LungeCm, Kick2.LungeCm, Charged.LungeCm, Charged.AdvanceCm));
        // The charge is 30% shorter (30 to 21), and the whole charged sweep about 15% faster (49 to 42 frames from the press).
        Assert.Equal(21, Charged.ChargeFrames);
        Assert.Equal(42, Kick1.ChargeAt + Charged.StartupFrames);
        // Chan's 4th round: each kick itself (its hit frames, the leg sweeping across the front) lasts 40% longer, 4 to 6 frames,
        // taken out of its recovery, so each move still takes as long in all (52, 66 and 68 frames).
        Assert.Equal((6, 6, 6), (Kick1.ActiveFrames, Kick2.ActiveFrames, Charged.ActiveFrames));
        Assert.Equal((52, 66, 68), (Kick1.TotalFrames, Kick2.TotalFrames, Charged.TotalFrames));
    }

    [Fact]
    public void Kick_2_waits_for_kick_1s_full_spin_stays_a_true_combo_and_its_recovery_is_a_bit_under_the_finger_thrusts_miss()
    {
        // Kick 1 plays out its spin before kick 2 (chain_at), and kick 2 can be pressed any time through kick 1's recovery.
        Assert.InRange(Kick1.ChainAt, 1, Kick1.RecoveryFrames - 1);
        Assert.Equal(Kick1.RecoveryFrames, Kick1.ChainWindowFrames);
        int kicks = Kick1.ActiveFrames + Kick1.ChainAt + Kick2.StartupFrames;
        // Chan's 3rd round: 30% sooner than the 2nd round's 36 (13 before that), then 2 more as kick 1's own sweep got longer
        // (4th round); the spin back to face them and kick 2's wind-up (11 + 10) stayed the same.
        Assert.Equal(27, kicks);
        Assert.InRange(Kick2.RecoveryFrames, T("fengxue").RecoveryFrames - 12, T("fengxue").RecoveryFrames - 1);
        // Pressed by the end of the spin, kick 2 lands inside kick 1's hitstun (a true combo, Chan), and a few frames after it too.
        Assert.True(Kick1.HitstunFrames > kicks);
        Assert.True(Kick1.LinkFramesInto(Kick2) > Kick1.ChainAt);
        // Alone, kick 1 stands up slowly enough that its long hitstun leaves nobody ahead.
        Assert.Equal(Kick1.HitstunFrames, Kick1.ActiveFrames + Kick1.RecoveryFrames);
        // The tap's recovery is the usual dodge cancel (once seated); the charged sweep's finish can be cut at once.
        Assert.False(Kick2.EvadeCancel);
        Assert.True(Kick2.DodgeCancel);
        Assert.True(Charged.EvadeCancel);
    }

    [Fact]
    public void Only_kick_1_is_ever_on_a_button_the_start_offers_all_five_waigong_and_its_levels_reach_the_charged_hit()
    {
        var learnable = Book.Learnable.Select(t => t.Id).ToList();
        Assert.Contains("saotang_tui_1", learnable);
        Assert.DoesNotContain("saotang_tui_2", learnable);
        Assert.DoesNotContain("saotang_tui_c", learnable);
        Assert.True(Book.IsFollowUp("saotang_tui_c"));
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_c", "saotang_tui_2", "saotang_tui_4a", "saotang_tui_4b" }, Book.HitsOf(Kick1).Select(t => t.Id));
        var run = RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;
        Assert.Equal(new[] { "luohan_quan_1", "huxing_quan_1", "saotang_tui_1", "hexing_quan_1", "tongbei_quan_1" }, run.Starters);
        Assert.Contains("saotang_tui_1", run.EnemyWaigong);
    }

    [Fact]
    public void The_sheet_refuses_a_bad_charge_or_sweep()
    {
        const string head = "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,height,sweep,charge,charge_frames\n";
        string Row(string id, string height = "下路", string sweep = "", string charge = "", string chargeFrames = "", int startup = 10) =>
            $"{id},{id},waigong,light,false,{startup},3,10,0,0,5,0,5,false,10,100,,0,0,{height},{sweep},{charge},{chargeFrames}\n";
        Assert.True(TechniqueCsv.Parse(head + Row("a", charge: "c") + Row("c", chargeFrames: "20", startup: 24)).Ok);
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", height: "中路", sweep: "true")).Errors, e => e.Contains("only a 下路"));
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", charge: "x")).Errors, e => e.Contains("no technique has that id"));
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", charge: "c") + Row("c")).Errors, e => e.Contains("needs 'charge_frames'"));
        Assert.Contains(TechniqueCsv.Parse(head + Row("c", chargeFrames: "5")).Errors, e => e.Contains("no hit names it"));
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", charge: "c") + Row("c", chargeFrames: "24", startup: 24)).Errors,
            e => e.Contains("'charge_frames' (24) must be shorter than 'startup'"));
    }

    [Fact]
    public void The_sheet_refuses_a_bad_charge_at_or_chain_at()
    {
        const string head = "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,chain,charge,charge_frames,charge_at,chain_at\n";
        string Row(string id, string next = "", int window = 0, string chain = "", string charge = "", string chargeFrames = "", string chargeAt = "", string chainAt = "", int startup = 10) =>
            $"{id},{id},waigong,light,false,{startup},3,10,0,0,5,0,5,false,10,100,{next},{window},0,{chain},{charge},{chargeFrames},{chargeAt},{chainAt}\n";
        var good = TechniqueCsv.Parse(head + Row("a", next: "b", window: 10, charge: "c", chargeAt: "4", chainAt: "6") + Row("b") + Row("c", chargeFrames: "20", startup: 24));
        Assert.True(good.Ok, string.Join("\n", good.Errors));
        var a = good.Techniques.Single(t => t.Id == "a");
        Assert.Equal((4, 6), (a.ChargeAt, a.ChainAt));
        // Empty: the charge at the end of the wind-up, the chain at once.
        var plain = TechniqueCsv.Parse(head + Row("a", charge: "c") + Row("c", chargeFrames: "20", startup: 24)).Techniques.Single(t => t.Id == "a");
        Assert.Equal((10, 0), (plain.ChargeAt, plain.ChainAt));
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", chargeAt: "4")).Errors, e => e.Contains("'charge' is empty"));
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", charge: "c", chargeAt: "11") + Row("c", chargeFrames: "20", startup: 24)).Errors,
            e => e.Contains("'charge_at' (11) must be a frame of the wind-up"));
        Assert.Contains(TechniqueCsv.Parse(head + Row("a", next: "b", window: 6, chainAt: "6") + Row("b")).Errors,
            e => e.Contains("'chain_at' (6) must be inside the 'chain_window'"));
    }

    // ---------- Tap: two kicks ----------

    /// <summary>
    /// Chan (2nd round): kick 2 comes out whenever it's pressed during kick 1, from its hit to the end of its recovery (no
    /// rushed double tap), and never before kick 1's spin is done: pressed by then, it starts on recovery frame chain_at;
    /// later, at once. <paramref name="at"/>: 0 = kick 1's first hit frame, 5 its last, 6 + r its recovery frame r.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(6 + 10)]
    [InlineData(6 + 11)]
    [InlineData(6 + 23)]
    [InlineData(6 + 24)]
    [InlineData(6 + 33)]
    public void A_second_press_any_time_in_kick_1_adds_the_back_sweep_once_kick_1_has_spun_round(int at)
    {
        var d = Duel();
        int hit1 = Kick1.StartupFrames, press = hit1 + at;
        var hits = Run(d, 120, t => t == 0 || t == press ? SlotInput.Press(Sq) : None);
        Assert.Equal(2, hits.Count);
        Assert.Equal(("saotang_tui_1", hit1), (hits[0].Technique.Id, hits[0].Tick));
        int starts = Math.Max(press, hit1 + Kick1.ActiveFrames + Kick1.ChainAt);
        Assert.Equal(("saotang_tui_2", starts + Kick2.StartupFrames), (hits[1].Technique.Id, hits[1].Tick));
        Assert.All(hits, h => Assert.True(h.Landed));
        // Pressed by recovery frame 23, kick 2 lands while kick 1's hitstun still holds them: a true combo.
        bool combo = hits[1].Tick - hit1 < Kick1.HitstunFrames;
        Assert.Equal(at <= 6 + 23, combo);
        Assert.Equal(Kick1.Damage + Kick2.Damage, Rules.HpMax - d.Two.Hp);
        Assert.Equal(Kick1.StaminaCost + Kick2.StaminaCost, Rules.StaminaMax - d.One.Stamina);
    }

    [Fact]
    public void Pressed_more_than_once_in_kick_1_it_still_kicks_twice_and_a_press_in_the_wind_up_is_no_second_kick()
    {
        var d = Duel();
        int hit1 = Kick1.StartupFrames;
        var mashed = Run(d, 120, t => t == 0 || t == hit1 + 1 || t == hit1 + 8 || t == hit1 + 15 ? SlotInput.Press(Sq) : None);
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_2" }, mashed.Select(h => h.Technique.Id));
        // A double tap inside the wind-up has run out of the input buffer long before kick 1 can chain.
        var early = Duel();
        var hits = Run(early, 80, t => t == 0 || t == 2 ? SlotInput.Press(Sq) : None);
        Assert.Equal("saotang_tui_1", Assert.Single(hits).Technique.Id);
    }

    [Fact]
    public void Kick_1_alone_on_hit_leaves_neither_fighter_ahead()
    {
        var d = Duel();
        Run(d, 1, t => SlotInput.Press(Sq));
        int oneFree = -1, twoFree = -1;
        for (int i = 0; i < 120 && (oneFree < 0 || twoFree < 0); i++)
        {
            Run(d, 1, _ => None);
            if (oneFree < 0 && d.One.State == FighterState.Idle) oneFree = d.Tick;
            if (twoFree < 0 && d.Tick > Kick1.StartupFrames + 1 && d.Two.State == FighterState.Idle) twoFree = d.Tick;
        }
        Assert.Equal(twoFree, oneFree);
    }

    [Fact]
    public void Without_a_second_press_kick_1_ends_alone()
    {
        var d = Duel();
        var hits = Run(d, 80, t => t == 0 ? SlotInput.Press(Sq) : None);
        Assert.Equal("saotang_tui_1", Assert.Single(hits).Technique.Id);
        Assert.Equal(FighterState.Idle, d.One.State);
    }

    [Fact]
    public void Letting_go_before_the_crouch_is_a_tap_even_held_most_of_the_way()
    {
        var d = Duel();
        var hits = Run(d, 40, HoldUntil(Kick1.ChargeAt)); // let go on the tick the charge would start
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_1", Kick1.StartupFrames), (hit.Technique.Id, hit.Tick));
        Assert.Null(d.One.ChargedFrom);
    }

    // ---------- Hold: the charge ----------

    [Fact]
    public void Held_to_the_crouch_it_charges_and_sweeps_once_42_frames_after_the_press()
    {
        var d = Duel();
        int lands = Kick1.ChargeAt + Charged.StartupFrames;
        var hits = Run(d, lands + 1, HoldUntil(1000), two: null);
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_c", lands), (hit.Technique.Id, hit.Tick));
        Assert.Equal(42, lands);
        Assert.True(hit.Landed && hit.KnockedDown && hit.Swept);
        Assert.Equal(Charged.Damage, hit.Damage);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        Assert.True(d.Two.Swept);
        // The charge's stamina is paid on top of kick 1's.
        Assert.Equal(Kick1.StaminaCost + Charged.StaminaCost, Rules.StaminaMax - d.One.Stamina);
    }

    [Fact]
    public void The_charge_is_its_own_link_of_the_chain_and_its_stamina_is_paid_only_once_it_commits()
    {
        var d = Duel();
        Run(d, Kick1.ChargeAt + 1, HoldUntil(1000));
        Assert.True(d.One.IsCharging);
        Assert.Same(Kick1, d.One.ChargedFrom);
        Assert.Equal("saotang_tui_c", Assert.Single(d.One.Chain).TechniqueId);
        Assert.Equal(Kick1.StaminaCost, Rules.StaminaMax - d.One.Stamina);
        Run(d, Charged.ChargeFrames, t => SlotInput.Hold(Sq));
        Assert.False(d.One.IsCharging);
        Assert.Equal(Kick1.StaminaCost + Charged.StaminaCost, Rules.StaminaMax - d.One.Stamina);
    }

    /// <summary>
    /// Chan (2nd round): let go during the charge and the tap's flow into kick 1 plays from there (the frames from the crouch to
    /// its strike), so kick 1 lands that long after the release, never sooner than a plain tap.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(21)]
    public void Letting_go_during_the_charge_drops_back_into_kick_1s_flow(int chargedFor)
    {
        var d = Duel();
        int release = Kick1.ChargeAt + chargedFor;
        var hits = Run(d, release + 20, HoldUntil(release));
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_1", release + Kick1.StartupFrames - Kick1.ChargeAt), (hit.Technique.Id, hit.Tick));
        Assert.True(hit.Tick > Kick1.StartupFrames);
        Assert.False(hit.Swept);
        Assert.Equal("saotang_tui_1", Assert.Single(d.One.Chain).TechniqueId);
        // No charge stamina: it never committed.
        Assert.Equal(Kick1.StaminaCost, Rules.StaminaMax - d.One.Stamina);
    }

    [Fact]
    public void Let_go_once_the_charge_is_committed_the_sweep_still_comes()
    {
        var d = Duel();
        var hits = Run(d, 60, HoldUntil(Kick1.ChargeAt + Charged.ChargeFrames + 1));
        Assert.Equal("saotang_tui_c", Assert.Single(hits).Technique.Id);
    }

    [Fact]
    public void A_fighter_kick_1_exhausted_cant_charge_and_kicks_on_time()
    {
        // Any move starts unless exhausted: kick 1 takes the last of the stamina, so the charge can't start.
        var d = Duel();
        d.One.LoseStamina(Rules.StaminaMax - Kick1.StaminaCost);
        var hits = Run(d, 40, HoldUntil(1000));
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_1", Kick1.StartupFrames), (hit.Technique.Id, hit.Tick));
    }

    [Fact]
    public void Hit_during_the_charge_it_is_knocked_out_of_it()
    {
        // Two's 罗汉拳 1 lands 13 frames after it presses, in the middle of One's charge.
        var d = Duel(100, two: With((Sq, "luohan_quan_1")));
        int press = Kick1.ChargeAt;
        Assert.True(press + 13 < Kick1.ChargeAt + Charged.ChargeFrames);
        var hits = Run(d, press + 14, HoldUntil(1000), t => t == press ? SlotInput.Press(Sq) : None);
        Assert.Contains(hits, h => h.Attacker == Side.Two && h.Landed);
        Assert.Equal(FighterState.Hitstun, d.One.State);
        Assert.Null(d.One.ChargedFrom);
        Assert.False(d.One.IsCharging);
    }

    // ---------- The sweep ----------

    /// <summary>One charges from 100 cm on tick 0; the sweep's event (the duel steps on to the tick it lands).</summary>
    private static HitEvent Sweep(Duel d, Func<int, SlotInput>? two = null)
    {
        var hits = Run(d, Kick1.ChargeAt + Charged.StartupFrames + 1, HoldUntil(1000), two);
        return Assert.Single(hits, h => h.Attacker == Side.One);
    }

    [Fact]
    public void The_sweep_takes_the_legs_of_a_heavy_fighter_too_and_still_wears_its_poise()
    {
        var d = Duel();
        d.Two.SetPoise(Rules.PoiseHeavy, Rules.PoiseRefillFrames);
        var hit = Sweep(d);
        Assert.True(hit.Landed && hit.Swept && hit.KnockedDown);
        Assert.False(hit.PoiseHeld || hit.Stumbled);
        Assert.Equal(Rules.PoiseHeavy - Rules.PoiseDamage(Weight.Medium), d.Two.Poise);
        Assert.Equal(Charged.KnockbackCm, hit.KnockbackCm); // its push goes through poise with it
    }

    [Fact]
    public void A_plain_low_hit_on_the_same_heavy_fighter_only_wears_its_poise()
    {
        var d = Duel();
        d.Two.SetPoise(Rules.PoiseHeavy, Rules.PoiseRefillFrames);
        var hit = Assert.Single(Run(d, 30, t => t == 0 ? SlotInput.Press(Sq) : None));
        Assert.True(hit.PoiseHeld);
        Assert.False(hit.KnockedDown || hit.Swept);
    }

    [Fact]
    public void A_block_or_hyper_armor_stops_the_sweep()
    {
        // 硬气功 held up the whole time: blocked, no sweep.
        var guarded = Duel(100, two: With((Slot.L1, "yingqi_gong")));
        var hit = Sweep(guarded, t => t == 0 ? SlotInput.Press(Slot.L1) : SlotInput.Hold(Slot.L1));
        Assert.True(hit.Guarded);
        Assert.False(hit.Swept);
        Assert.NotEqual(FighterState.KnockedDown, guarded.Two.State);

        // 铁砂掌 with 30 Qi has hyper armor in its wind-up: damage only (without the height triangle: its 中路 would block the sweep).
        var noTriangle = RulesCsv.Parse(string.Join("\n", File.ReadAllLines(GameDataTests.SheetPath("rules.csv"))
            .Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l.StartsWith("height_triangle,") ? "height_triangle,0,test" : l))).Rules!;
        var armored = new Duel(noTriangle, Sweeper(), With((Slot.Triangle, "tiesha_zhang")), 0, 100, null, 100);
        armored.FavourOne(false);
        int palmAt = Kick1.ChargeAt + Charged.StartupFrames - 10; // the palm's wind-up is still going when the sweep lands
        var armorHit = Sweep(armored, t => t == palmAt ? SlotInput.Press(Slot.Triangle) : None);
        Assert.True(armorHit.Landed && armorHit.DefenderArmored);
        Assert.False(armorHit.Swept || armorHit.KnockedDown);
    }

    [Fact]
    public void A_swept_fighter_falls_through_the_swept_pose_lower_than_a_knock_back_down()
    {
        var d = Duel();
        Sweep(d);
        var poses = PoseCsv.Parse("pose,joint,pitch,yaw,roll\nstance,chest,0,0,0\nhitstun,chest,0,0,0\nstagger,chest,0,0,0\ngrabbed,chest,0,0,0\n"
            + "down,body,-90,0,0\nstep,chest,0,0,0\nfall,chest,-30,0,0\nswept,chest,-60,0,0\n");
        Assert.True(poses.Ok, string.Join("\n", poses.Errors));
        var sheet = poses.Sheet!;
        var tracker = new PoseTracker();
        Pose? shown = null;
        for (int i = 0; i < Rules.DownFallFrames / 2; i++)
        {
            shown = tracker.Next(d.Two, sheet);
            d.Step(None, None);
        }
        // Past the swept key at 30%, still in the fall: leaning toward "swept" (chest -60), not "fall" (-30).
        Assert.True(shown!.Pitch(Joint.Chest) < -30, $"chest {shown.Pitch(Joint.Chest)}");
        // Taken off its feet less high than a knock-back-down's arc.
        Assert.True(Rules.SweptFallHeight < Rules.DownFallHeight);
    }

    [Fact]
    public void After_the_sweep_a_quick_step_cuts_the_held_finish_at_once_and_a_tap_kicks_them_twice_on_the_floor()
    {
        var d = Duel();
        int lands = Kick1.ChargeAt + Charged.StartupFrames;
        var hits = Run(d, lands + 1, HoldUntil(1000));
        Assert.True(Assert.Single(hits).Swept);
        // Its finish: a quick step forward cuts it on its first recovery frame.
        while (d.One.State != FighterState.Recovery) Run(d, 1, _ => None);
        Assert.Equal(Charged.StartupFrames + Charged.ActiveFrames, d.One.MoveFrame);
        Run(d, 1, _ => None, oneMove: _ => MoveInput.Step(StepDirection.Forward));
        Assert.Equal(FighterState.QuickStep, d.One.State);
        // Free again: tap □, then press again for kick 2. Two lies there with no input (no brain) for down_max.
        while (d.One.State != FighterState.Idle) Run(d, 1, _ => None);
        int start = d.Tick, chainAt = start + Kick1.StartupFrames + Kick1.ActiveFrames - 1;
        var floor = new List<HitEvent>();
        for (int i = 0; i < 80 && floor.Count < 2; i++) floor.AddRange(Run(d, 1, t => t == start || t == chainAt ? SlotInput.Press(Sq) : None));
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_2" }, floor.Where(h => h.Landed).Select(h => h.Technique.Id));
        Assert.All(floor, h => Assert.True(h.DownHit));
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        // The floor kicks land 34 and 61 frames after the sweep (its fall is 18; Chan's 2nd round: kick 2 waits for kick 1's
        // spin, it was 35 and 48, then 68; the 3rd round's quicker spin and kick 2 brought it to 57, and the 4th round's longer
        // sweeps add 2 each: the sweep's own and kick 1's). Kick 1 lands inside everyone's shortest lie but the master's (30 to
        // 60); kick 2 lands when a novice or monk lies 61 or more of its 60 to 90, and never on the master.
        Assert.Equal((34, 61), (floor[0].Tick - lands, floor[1].Tick - lands));
    }

    [Fact]
    public void The_tap_recovery_can_be_quick_stepped_halfway_but_not_before()
    {
        var d = Duel(300); // out of reach: both kicks miss
        int chainAt = Kick1.StartupFrames + Kick1.ActiveFrames - 1;
        Run(d, chainAt + 1, t => t == 0 || t == chainAt ? SlotInput.Press(Sq) : None);
        while (d.One.Technique != Kick2) Run(d, 1, _ => None);
        int hitEnd = Kick2.StartupFrames + Kick2.ActiveFrames;
        while (d.One.MoveFrame < hitEnd + Kick2.RecoveryFrames / 2 - 1) Run(d, 1, _ => None);
        Assert.False(d.One.InDodgeCancel);
        Run(d, 1, _ => None);
        Assert.True(d.One.InDodgeCancel);
    }

    // ---------- Skill levels (力之房) ----------

    private static Loadout Levelled(params char[] picks)
    {
        var l = Sweeper();
        for (int level = 1; level <= picks.Length; level++)
            l.AddPick(Kick1, Upgrades.At("saotang_tui_1", level).Single(o => o.Option == picks[level - 1]));
        return l;
    }

    [Fact]
    public void Levels_change_the_right_hits()
    {
        var a1 = Levelled('A');
        Assert.Equal(195, a1.Effective(Kick1).ReachCm);
        Assert.Equal(195, a1.Effective(Kick2).ReachCm);
        Assert.Equal(Charged.ReachCm, a1.Effective(Charged).ReachCm);

        var b1 = Levelled('B');
        Assert.Equal(200, b1.Effective(Kick1).Level.DownDamagePct);
        Assert.Equal(100, b1.Effective(Charged).Level.DownDamagePct);

        var a2 = Levelled('A', 'A');
        Assert.True(a2.Effective(Charged).Level.Armor);
        Assert.False(a2.Effective(Kick1).Level.Armor);

        var b2 = Levelled('A', 'B');
        Assert.Equal(17, b2.Effective(Charged).StartupFrames);
        Assert.Equal(11, b2.Effective(Charged).ChargeFrames);

        // Lv3 (Chan's list, 2026-12-24): double stun, or unhittable wind-ups, on the two normal kicks only.
        var a3 = Levelled('A', 'A', 'A');
        var b3 = Levelled('A', 'A', 'B');
        foreach (var kick in new[] { Kick1, Kick2 })
        {
            Assert.Equal(2 * Rules.StunOf(kick), Rules.StunOf(a3.Effective(kick)));
            Assert.Equal(kick.KnockbackCm, a3.Effective(kick).KnockbackCm);
            Assert.Equal(kick.StartupFrames, b3.Effective(kick).InvincibleFrames);
        }
        Assert.Equal(Rules.StunOf(Charged), Rules.StunOf(a3.Effective(Charged)));
        Assert.Equal(0, b3.Effective(Charged).InvincibleFrames);
    }

    // ---------- Lv4: the 3rd kicks (Chan, 2026-12-24) ----------

    /// <summary>The whole tapped string at Lv4 on an enemy with that much poise, pressing all the way; every hit that landed.</summary>
    private static (Duel duel, List<HitEvent> hits) ThreeKicks(char pick, int poise = 0, int apart = 110, char lv1 = 'A')
    {
        var d = Duel(apart, Levelled(lv1, 'A', 'A', pick));
        if (poise > 0) d.Two.SetPoise(poise, 600);
        var hits = new List<HitEvent>();
        for (int t = 0; t < 130 && hits.Count < 3; t++) hits.AddRange(d.Step(t % 2 == 0 ? SlotInput.Press(Sq) : None, None));
        return (d, hits);
    }

    [Fact]
    public void The_3rd_kicks_are_as_Chan_asked()
    {
        Technique a = T("saotang_tui_4a"), b = T("saotang_tui_4b");
        Assert.Equal((HitHeight.High, Weight.Medium, 5), (a.Height, a.Weight, a.ChainNumber));
        Assert.Equal((HitHeight.Mid, Weight.Heavy, 5), (b.Height, b.Weight, b.ChainNumber));
        Assert.True(a.StartupFrames < b.StartupFrames); // fast, medium speed
        Assert.True(Kick2.Damage < a.Damage && a.Damage < b.Damage);
        Assert.True(a.Knockdown && !b.Knockdown && a.HopCm > 0);
        Assert.True(b.KnockbackCm >= 200 && b.QiGainPct < a.QiGainPct);
        // Without the level kick 2 is the last.
        Assert.Null(Levelled('A', 'A', 'A').Book!.NextOf(Kick2));
    }

    [Theory]
    [InlineData('A', 'A', 80)]
    [InlineData('A', 'A', 156)]
    [InlineData('A', 'B', 80)]
    [InlineData('A', 'B', 156)]
    [InlineData('B', 'A', 80)]
    [InlineData('B', 'A', 156)]
    [InlineData('B', 'B', 80)]
    [InlineData('B', 'B', 156)]
    public void The_3rd_kick_follows_the_sweeps_as_a_true_combo(char pick, char lv1, int apart)
    {
        var (d, hits) = ThreeKicks(pick, apart: apart, lv1: lv1);
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_2", "saotang_tui_4" + char.ToLower(pick) }, hits.Select(h => h.Technique.Id));
        Assert.Equal(3, d.Two.ComboHitsTaken);
    }

    [Fact]
    public void The_jumping_kick_knocks_down_only_when_their_poise_was_gone_before_it()
    {
        Assert.True(ThreeKicks('A').hits[2].KnockedDown);
        // The two light kicks take 1 each and it takes 2: at 3 it finds 1 left and breaks it, a stumble, no fall.
        var broke = ThreeKicks('A', poise: 3).hits[2];
        Assert.True(broke.Stumbled && !broke.KnockedDown);
        Assert.True(ThreeKicks('A', poise: 2).hits[2].KnockedDown);
        Assert.False(ThreeKicks('A', poise: 20).hits[2].KnockedDown);
    }

    [Fact]
    public void The_side_kick_pushes_them_far_and_they_stay_up()
    {
        var hit = ThreeKicks('B').hits[2];
        Assert.False(hit.KnockedDown);
        Assert.Equal(200, hit.KnockbackCm);
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    public void Lv3_B_strikes_pass_through_the_kicks_wind_ups(char lv3)
    {
        var d = Duel(100, Levelled('A', 'A', lv3));
        for (int t = 0; t < 70; t++)
        {
            d.Step(t % 2 == 0 && t > 0 || t == 0 ? SlotInput.Press(Sq) : None, None);
            if (d.One.State == FighterState.Startup) Assert.Equal(lv3 == 'B', d.One.IsInvincible);
        }
    }

    /// <summary>Chan (2026-12-24): each 3rd kick flows out of kick 2's last pose, and back into the stance, with no jumps.</summary>
    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    public void The_3rd_kicks_flow_out_of_kick_2_and_into_the_stance(char pick)
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var d = Duel(110, Levelled('A', 'A', 'A', pick));
        var shown = new PoseTracker();
        Pose? last = null;
        string id = "saotang_tui_4" + char.ToLower(pick);
        int seen = 0;
        bool turnedOn = true;
        for (int t = 0; t < 170; t++)
        {
            d.Step(t % 2 == 0 && t < 60 ? SlotInput.Press(Sq) : None, None);
            var pose = shown.Next(d.One, sheet);
            if (d.One.Technique?.Id == id)
            {
                seen++;
                int turn = ((pose.Yaw(Joint.Hips) - last!.Yaw(Joint.Hips)) % 360 + 540) % 360 - 180;
                // (Chan's own keys: the jumping kick holds its turn back, then whips round as it leaves the floor, 43 a frame.)
                Assert.True(Math.Abs(turn) <= (pick == 'A' ? 45 : 26), $"tick {t} {d.One.State}: the hips turn {turn} in one frame");
                turnedOn &= turn <= 0; // clockwise all the way, as kick 2's sweep turns
                Assert.False(d.One.State == FighterState.Startup && pose.SameAngles(last), $"tick {t}: frozen");
                if (d.One.MoveFrame != T(id).StartupFrames) // (the strike snaps)
                    foreach (var j in new[] { Joint.Hips, Joint.Chest, Joint.LegR, Joint.LegL, Joint.ArmR, Joint.ArmL })
                        Assert.True(Math.Abs(pose.Pitch(j) - last.Pitch(j)) <= 30 && Math.Abs(pose.Roll(j) - last.Roll(j)) <= 30,
                            $"tick {t} {d.One.State}: {j} jumps");
            }
            last = pose;
        }
        Assert.Equal(T(id).TotalFrames, seen);
        if (pick == 'A') Assert.True(turnedOn, "the jump turns on the sweep's way");
        Assert.True(last!.SameAngles(sheet.Stance));
    }

    /// <summary>No limb swings the long way round between two keys, from kick 2's last pose to the stance (the studio's warning).</summary>
    [Theory]
    [InlineData("saotang_tui_4a")]
    [InlineData("saotang_tui_4b")]
    public void The_3rd_kicks_swing_every_limb_the_short_way(string id)
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var t = T(id);
        var keys = new List<Pose> { sheet.Find("saotang_tui_2.strike@100")! };
        var at = new List<int> { -1 };
        foreach (var (part, phase) in new[] { ("windup", MovePhase.WindUp), ("strike", MovePhase.Strike), ("recovery", MovePhase.Recovery) })
        {
            var named = sheet.Names.Where(n => n == $"{id}.{part}" || n.StartsWith($"{id}.{part}@"))
                .Select(n => (name: n, at: n.Contains('@') ? int.Parse(n.Split('@')[1]) : 0)).OrderBy(n => n.at).ToList();
            for (int i = 0; i < named.Count; i++)
            {
                keys.Add(sheet.Find(named[i].name)!);
                at.Add(MoveTimeline.KeyFrame(t, phase, i, named[i].at));
            }
        }
        keys.Add(sheet.Stance);
        at.Add(t.TotalFrames - 1);
        Assert.True(keys.Count > 8);
        var frames = at.Zip(at.Skip(1), (a, b) => b - a).ToList();
        Assert.Empty(SwingCheck.Find(keys, frames).Select(s => $"{s.From} to {s.To}: {s.Joint} turns {s.Turns}, needs {s.Needed}"));
    }

    /// <summary>
    /// Chan (2026-12-24): the jumping kick's leg dropped and shot up again on its way into the kick (its last wind-up key was
    /// written the other way round, under the swing warning's limit). Up from the raised knee it only ever rises.
    /// </summary>
    [Fact]
    public void The_jumping_kicks_leg_rises_without_a_dip()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var t = T("saotang_tui_4a");
        var way = sheet.TimelineOf(t);
        double Knee(int frame)
        {
            var p = way.At(frame, sheet.Find("saotang_tui_2.strike@100")!);
            return -Math.Cos(p.Pitch(Joint.LegR) * Math.PI / 180) * Math.Cos(p.Roll(Joint.LegR) * Math.PI / 180);
        }
        for (int f = MoveTimeline.KeyFrame(t, MovePhase.WindUp, 0, 81) + 1; f < t.StartupFrames; f++)
            Assert.True(Knee(f) > Knee(f - 1), $"frame {f + 1}: the thigh drops, {Knee(f - 1):0.00} to {Knee(f):0.00}");
    }

    /// <summary>Chan (2026-12-24): the side kick's head was right on its keys and sank into the shoulder in play: the head lock turned it.</summary>
    [Fact]
    public void The_side_kick_shows_its_head_as_posed()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var d = Duel(110, Levelled('A', 'A', 'A', 'B'));
        var shown = new PoseTracker();
        int hits = 0;
        for (int t = 0; t < 130; t++)
        {
            d.Step(t % 2 == 0 && t < 60 ? SlotInput.Press(Sq) : None, None);
            shown.Next(d.One, sheet);
            if (d.One.Technique?.Id != "saotang_tui_4b" || d.One.State == FighterState.Startup) continue;
            hits++;
            Assert.Equal(0, shown.HeadLock);
        }
        Assert.True(hits > 0);
    }

    [Fact]
    public void The_command_list_shows_the_3rd_kick()
    {
        foreach (char pick in "AB")
            Assert.Contains(CommandList.Of(Levelled('A', 'A', 'A', pick), Sq), c => c.Text(_ => "□") == "□, □, □");
    }

    [Fact]
    public void Lv2_B_halves_the_charge_and_the_sweep_lands_sooner()
    {
        var d = Duel(100, Levelled('A', 'B'));
        var hit = Assert.Single(Run(d, 60, HoldUntil(1000)));
        Assert.Equal(("saotang_tui_c", Kick1.ChargeAt + 17), (hit.Technique.Id, hit.Tick));
    }

    [Fact]
    public void Lv1_B_doubles_the_kicks_on_a_fighter_lying_down_only()
    {
        var d = Duel(100, Levelled('B'));
        d.Two.KnockDown();
        Run(d, Rules.DownFallFrames, _ => None);
        int press = d.Tick;
        var hit = Assert.Single(Run(d, 30, t => t == press ? SlotInput.Press(Sq) : None));
        Assert.True(hit.DownHit);
        Assert.Equal(Kick1.Damage * 2, hit.Damage);

        var standing = Duel(100, Levelled('B'));
        Assert.Equal(Kick1.Damage, Assert.Single(Run(standing, 30, t => t == 0 ? SlotInput.Press(Sq) : None)).Damage);
    }

    // ---------- Opponents charge too (Chan, 2nd round: looking just like yours for now) ----------

    private static BrainStyle Style(int charge) =>
        new("test", "test", 12, 20, 100, 0, 0, 0, 0, 0, 0, 0, 0, charge: charge);

    /// <summary>
    /// A brain (Two, 扫堂腿 on □) next to you; it presses its sweep at once. Its first strike, and whether it flagged the charge
    /// early (<see cref="Fighter.ShowsCharge"/>: still set, but with no tell keys on the pose sheet it looks like your charge).
    /// </summary>
    private static (HitEvent hit, bool told, int toldFrom) BrainSweeps(int charge)
    {
        var d = Duel(100, new Loadout(Book), Sweeper());
        var brain = new Brain(Style(charge), 1);
        bool told = false;
        int toldFrom = -1;
        for (int t = 0; t < 200; t++)
        {
            var b = brain.Think(d, Side.Two);
            var hits = d.Step(None, b.Slots, MoveInput.None, b.Move);
            if (d.Two.ShowsCharge && !told)
            {
                told = true;
                toldFrom = d.Two.MoveFrame;
            }
            var hit = hits.FirstOrDefault(h => h.Attacker == Side.Two);
            if (hit != null) return (hit, told, toldFrom);
        }
        throw new Xunit.Sdk.XunitException("the brain never kicked");
    }

    [Fact]
    public void A_brain_that_charges_holds_the_button_and_shows_its_charge_from_the_first_frame()
    {
        var (hit, told, from) = BrainSweeps(100);
        Assert.Equal("saotang_tui_c", hit.Technique.Id);
        Assert.True(hit.Swept);
        Assert.True(told);
        Assert.Equal(1, from);
    }

    [Fact]
    public void A_brain_that_doesnt_charge_kicks_with_no_tell()
    {
        var (hit, told, _) = BrainSweeps(0);
        Assert.Equal("saotang_tui_1", hit.Technique.Id);
        Assert.False(told);
    }

    [Fact]
    public void Your_own_charge_never_shows_early()
    {
        var d = Duel();
        Run(d, Kick1.StartupFrames - 1, HoldUntil(1000));
        Assert.False(d.One.ShowsCharge);
    }

    [Fact]
    public void The_brain_sheet_charges_more_as_it_gets_harder()
    {
        var brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        int novice = brains.Find("novice")!.Charge, monk = brains.Find("monk")!.Charge, master = brains.Find("master")!.Charge;
        Assert.True(novice > 0);
        Assert.True(novice < monk && monk < master);
    }

    [Fact]
    public void The_pose_sheet_has_the_swept_fall_and_for_now_no_early_tell()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var sheet = r.Sheet!;
        Assert.Empty(sheet.Check(Book.All));
        Assert.NotNull(sheet.Find("swept"));
        // Chan (2nd round): an opponent charges exactly like you; tell keys would bring its early tell back.
        Assert.DoesNotContain(Enumerable.Range(0, 101), p => sheet.Find($"saotang_tui_1.tell.windup@{p}") != null);
    }
}
