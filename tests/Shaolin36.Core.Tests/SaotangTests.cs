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
        Assert.Equal((Weight.Medium, HitHeight.Low, 1), (Charged.Weight, Charged.Height, Charged.ChainNumber));
        Assert.Equal("saotang_tui_2", Kick1.Next);
        Assert.Equal("saotang_tui_c", Kick1.Charge);
        Assert.False(Kick1.AutoChain); // Chan: press again for kick 2
        Assert.True(Charged.Sweep);
        Assert.False(Kick1.Sweep || Kick2.Sweep);
        // Every hit is 下路, so the kicks strike a fighter lying down.
        Assert.True(Kick1.HitsDown && Kick2.HitsDown && Charged.HitsDown);
        // Damage: the kicks a little under 虎形拳's, the charged sweep as strong as 铁砂掌 without Qi.
        Assert.True(Kick1.Damage < T("huxing_quan_2").Damage && Kick2.Damage < T("huxing_quan_2").Damage);
        Assert.Equal(T("tiesha_zhang").Damage, Charged.Damage);
        // The charge comes first in its wind-up, then a fast swing.
        Assert.InRange(Charged.ChargeFrames, 1, Charged.StartupFrames - 1);
        Assert.True(Charged.StartupFrames - Charged.ChargeFrames <= 6);
    }

    [Fact]
    public void Kick_2_lands_between_luohan_2_3_and_huxing_2_3_and_its_recovery_is_a_bit_under_the_finger_thrusts_miss()
    {
        static int Gap(Technique a, Technique b) => a.ActiveFrames + b.StartupFrames;
        int kicks = Gap(Kick1, Kick2);
        Assert.InRange(kicks, Gap(T("luohan_quan_2"), T("luohan_quan_3")) + 1, Gap(T("huxing_quan_2"), T("huxing_quan_3")) - 1);
        Assert.InRange(Kick2.RecoveryFrames, T("fengxue").RecoveryFrames - 12, T("fengxue").RecoveryFrames - 1);
        // Chained on the first chain frame, kick 2 lands inside kick 1's hitstun (a true combo).
        Assert.True(Kick1.HitstunFrames > kicks);
        // The tap's recovery is the usual dodge cancel (once seated); the charged sweep's finish can be cut at once.
        Assert.False(Kick2.EvadeCancel);
        Assert.True(Kick2.DodgeCancel);
        Assert.True(Charged.EvadeCancel);
    }

    [Fact]
    public void Only_kick_1_is_ever_on_a_button_the_start_offers_all_three_waigong_and_its_levels_reach_the_charged_hit()
    {
        var learnable = Book.Learnable.Select(t => t.Id).ToList();
        Assert.Contains("saotang_tui_1", learnable);
        Assert.DoesNotContain("saotang_tui_2", learnable);
        Assert.DoesNotContain("saotang_tui_c", learnable);
        Assert.True(Book.IsFollowUp("saotang_tui_c"));
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_c", "saotang_tui_2" }, Book.HitsOf(Kick1).Select(t => t.Id));
        var run = RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;
        Assert.Equal(new[] { "luohan_quan_1", "huxing_quan_1", "saotang_tui_1" }, run.Starters);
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

    // ---------- Tap: two kicks ----------

    [Fact]
    public void A_tap_kicks_once_on_the_last_wind_up_frame_and_a_second_press_adds_the_back_sweep_13_frames_later()
    {
        var d = Duel();
        int chainAt = Kick1.StartupFrames + Kick1.ActiveFrames - 1; // pressed as kick 1's hit ends: chained on its first chain frame
        var hits = Run(d, 60, t => t == 0 || t == chainAt ? SlotInput.Press(Sq) : None);
        Assert.Equal(2, hits.Count);
        Assert.Equal(("saotang_tui_1", Kick1.StartupFrames), (hits[0].Technique.Id, hits[0].Tick));
        Assert.Equal(("saotang_tui_2", Kick1.StartupFrames + 13), (hits[1].Technique.Id, hits[1].Tick));
        Assert.All(hits, h => Assert.True(h.Landed));
        Assert.Equal(Kick1.Damage + Kick2.Damage, Rules.HpMax - d.Two.Hp);
        Assert.Equal(Kick1.StaminaCost + Kick2.StaminaCost, Rules.StaminaMax - d.One.Stamina);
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
    public void Letting_go_before_the_wind_up_ends_is_a_tap_even_held_most_of_it()
    {
        var d = Duel();
        var hits = Run(d, 40, HoldUntil(Kick1.StartupFrames)); // let go on the last wind-up tick
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_1", Kick1.StartupFrames), (hit.Technique.Id, hit.Tick));
        Assert.Null(d.One.ChargedFrom);
    }

    // ---------- Hold: the charge ----------

    [Fact]
    public void Held_through_the_wind_up_it_charges_and_sweeps_once_49_frames_after_the_press()
    {
        var d = Duel();
        int lands = Kick1.StartupFrames + Charged.StartupFrames;
        var hits = Run(d, lands + 1, HoldUntil(1000), two: null);
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_c", lands), (hit.Technique.Id, hit.Tick));
        Assert.Equal(49, lands);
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
        Run(d, Kick1.StartupFrames + 1, HoldUntil(1000));
        Assert.True(d.One.IsCharging);
        Assert.Same(Kick1, d.One.ChargedFrom);
        Assert.Equal("saotang_tui_c", Assert.Single(d.One.Chain).TechniqueId);
        Assert.Equal(Kick1.StaminaCost, Rules.StaminaMax - d.One.Stamina);
        Run(d, Charged.ChargeFrames, t => SlotInput.Hold(Sq));
        Assert.False(d.One.IsCharging);
        Assert.Equal(Kick1.StaminaCost + Charged.StaminaCost, Rules.StaminaMax - d.One.Stamina);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(30)]
    public void Letting_go_during_the_charge_drops_back_to_kick_1_which_comes_out_at_once(int chargedFor)
    {
        var d = Duel();
        int release = Kick1.StartupFrames + chargedFor;
        var hits = Run(d, release + 20, HoldUntil(release));
        var hit = Assert.Single(hits);
        Assert.Equal(("saotang_tui_1", release), (hit.Technique.Id, hit.Tick));
        Assert.False(hit.Swept);
        Assert.Equal("saotang_tui_1", Assert.Single(d.One.Chain).TechniqueId);
        // No charge stamina: it never committed.
        Assert.Equal(Kick1.StaminaCost, Rules.StaminaMax - d.One.Stamina);
    }

    [Fact]
    public void Let_go_once_the_charge_is_committed_the_sweep_still_comes()
    {
        var d = Duel();
        var hits = Run(d, 60, HoldUntil(Kick1.StartupFrames + Charged.ChargeFrames + 1));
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
        int press = Kick1.StartupFrames + 5;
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
        var hits = Run(d, Kick1.StartupFrames + Charged.StartupFrames + 1, HoldUntil(1000), two);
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

        // 铁砂掌 with 30 Qi has hyper armor in its wind-up: damage only.
        var armored = new Duel(Rules, Sweeper(), With((Slot.Triangle, "tiesha_zhang")), 0, 100, null, 100);
        armored.FavourOne(false);
        int palmAt = Kick1.StartupFrames + Charged.StartupFrames - 10; // the palm's wind-up is still going when the sweep lands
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
        int lands = Kick1.StartupFrames + Charged.StartupFrames;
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
        var floor = Run(d, 40, t => t == start || t == chainAt ? SlotInput.Press(Sq) : None);
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_2" }, floor.Where(h => h.Landed).Select(h => h.Technique.Id));
        Assert.All(floor, h => Assert.True(h.DownHit));
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        // The floor kicks land 35 and 48 frames after the sweep (its fall is 18): inside the novice's and the monk's shortest
        // lie (60) both land; the master's (30 to 60) can rise before them.
        Assert.Equal((35, 48), (floor[0].Tick - lands, floor[1].Tick - lands));
    }

    [Fact]
    public void The_tap_recovery_can_be_quick_stepped_once_seated_halfway_but_not_before()
    {
        var d = Duel(300); // out of reach: both kicks miss
        int chainAt = Kick1.StartupFrames + Kick1.ActiveFrames - 1;
        Run(d, chainAt + 3, t => t == 0 || t == chainAt ? SlotInput.Press(Sq) : None);
        Assert.Equal(Kick2, d.One.Technique);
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
        Assert.Equal(150, a1.Effective(Kick1).ReachCm);
        Assert.Equal(150, a1.Effective(Kick2).ReachCm);
        Assert.Equal(Charged.ReachCm, a1.Effective(Charged).ReachCm);

        var b1 = Levelled('B');
        Assert.Equal(200, b1.Effective(Kick1).Level.DownDamagePct);
        Assert.Equal(100, b1.Effective(Charged).Level.DownDamagePct);

        var a2 = Levelled('A', 'A');
        Assert.True(a2.Effective(Charged).Level.Armor);
        Assert.False(a2.Effective(Kick1).Level.Armor);

        var b2 = Levelled('A', 'B');
        Assert.Equal(17, b2.Effective(Charged).StartupFrames);
        Assert.Equal(15, b2.Effective(Charged).ChargeFrames);

        Assert.Equal(200, Levelled('A', 'A', 'A').Effective(Kick2).KnockbackCm);
        Assert.Equal(40, Levelled('A', 'A', 'B').Effective(Charged).Level.DrainStamina);
    }

    [Fact]
    public void Lv2_B_halves_the_charge_and_the_sweep_lands_sooner()
    {
        var d = Duel(100, Levelled('A', 'B'));
        var hit = Assert.Single(Run(d, 60, HoldUntil(1000)));
        Assert.Equal(("saotang_tui_c", Kick1.StartupFrames + 17), (hit.Technique.Id, hit.Tick));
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

    // ---------- Opponents charge, with a tell ----------

    private static BrainStyle Style(int charge) =>
        new("test", "test", 12, 20, 100, 0, 0, 0, 0, 0, 0, 0, 0, charge: charge);

    /// <summary>A brain (Two, 扫堂腿 on □) next to you; it presses its sweep at once. Its first strike, and whether it showed the charge.</summary>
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
    public void The_pose_sheet_has_the_tell_and_the_swept_fall()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var sheet = r.Sheet!;
        Assert.Empty(sheet.Check(Book.All));
        Assert.NotNull(sheet.Find("swept"));
        Assert.Contains(Enumerable.Range(0, 101), p => sheet.Find($"saotang_tui_1.tell.windup@{p}") != null);
    }
}
