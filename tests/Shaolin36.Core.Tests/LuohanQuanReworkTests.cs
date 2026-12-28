using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's 罗汉拳 rework (Dec 2026, docs/action list.docx's 罗汉拳 table): four levels, A or B each. Lv1 A holds the 1st hit to charge
/// a heavy low-stance palm, Lv1 B holds the 4th to charge an elbow that pushes very far (quick enough to land before hit 3's reel
/// ends); Lv2 A doubles the damage of hits 2 and 3, Lv2 B their stun; Lv3 A turns a press with the stick toward them into a low
/// kick (it hits them on the floor too) and Lv3 B a press with the stick to the side into a circle round to their side
/// (invincible, they keep facing where you were) and two quick hits there; Lv4 A adds a 5th hit, a heavy punch that knocks down a
/// fighter whose poise is broken or who is staggered, and Lv4 B a triple palm from one press with high stun on each palm.
/// The new hits are rows of their own (techniques.csv upgrade_of luohan_quan_1) that only these levels link in. Played on the
/// real sheets.
/// </summary>
public class LuohanQuanReworkTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly string UpgradesText = File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"));
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(UpgradesText).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;
    private static Technique Fist => T("luohan_quan_1");
    private static readonly SlotInput None = SlotInput.None;
    private const Slot Sq = Slot.Square;
    private static readonly SlotInput Press = SlotInput.Press(Sq);
    private static readonly SlotInput Hold = SlotInput.Hold(Sq);

    private static readonly string[] NewHits =
    {
        "luohan_quan_1c", "luohan_quan_4c", "luohan_quan_f1", "luohan_quan_s1", "luohan_quan_s2",
        "luohan_quan_5a", "luohan_quan_5b1", "luohan_quan_5b2", "luohan_quan_5b3",
    };

    /// <summary>罗汉拳 on □ with the sheet's option at each level, in order: "AB" = Lv1 A, then Lv2 B.</summary>
    private static Loadout Leveled(string picks)
    {
        var l = new Loadout(Book);
        l.Assign(Sq, Fist);
        for (int i = 0; i < picks.Length; i++) l.AddPick(Fist, Upgrades.At(Fist.Id, i + 1)[picks[i] == 'A' ? 0 : 1]);
        return l;
    }

    /// <summary><paramref name="id"/> alone on □ (a level's hit put on a button, to try it on its own).</summary>
    private static Loadout Alone(string id)
    {
        var l = new Loadout(Book);
        l.Assign(Sq, T(id));
        return l;
    }

    /// <summary>You (One) against an enemy <paramref name="apart"/> cm off: 1000 HP, a stun gauge of 1000, poise <paramref name="poise"/>.</summary>
    private static Duel Fight(Loadout you, int apart = 110, int poise = 0, Loadout? enemy = null)
    {
        var d = new Duel(Rules, you, enemy ?? new Loadout(Book), 0, apart, FighterStats.FromRules(Rules), FighterStats.Enemy(1000, 1000, 1000, 100, 0));
        d.Two.SetPoise(poise, Rules.PoiseRefillFrames);
        d.Two.CanLoseLock = true;
        d.FavourOne(false);
        return d;
    }

    /// <summary>Steps <paramref name="ticks"/> ticks, One pressing and holding the stick as told; every event.</summary>
    private static List<HitEvent> Run(Duel d, int ticks, Func<int, SlotInput> one, Func<int, MoveInput>? stick = null, Func<Duel, bool>? until = null)
    {
        var hits = new List<HitEvent>();
        for (int i = 0; i < ticks && !d.IsOver; i++)
        {
            int t = d.Tick;
            hits.AddRange(d.Step(one(t), None, stick?.Invoke(t) ?? MoveInput.None, MoveInput.None));
            if (until != null && until(d)) break;
        }
        return hits;
    }

    /// <summary>Your hits only, in order.</summary>
    private static List<string> Mine(IEnumerable<HitEvent> hits) => hits.Where(h => h.Attacker == Side.One).Select(h => h.Technique.Id).ToList();

    private static Func<int, SlotInput> Mash => t => t % 2 == 0 ? Press : None;
    private static Func<int, SlotInput> HoldUntil(int releaseAt) => t => t == 0 ? Press : t < releaseAt ? Hold : None;

    // ---------- The sheets ----------

    [Fact]
    public void The_new_hits_are_luohan_quans_own_never_on_a_button_and_its_levels_change_them()
    {
        var learnable = Book.Learnable.Select(t => t.Id).ToList();
        var string1 = Book.HitsOf(Fist).Select(t => t.Id).ToList();
        foreach (var id in NewHits)
        {
            Assert.Equal("luohan_quan_1", T(id).UpgradeOf);
            Assert.DoesNotContain(id, learnable);
            Assert.True(Book.IsFollowUp(id), id);
            Assert.Contains(id, string1);
        }
        Assert.Equal(new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }, string1.Take(4));
        Assert.Equal(13, string1.Count);
        Assert.Contains("luohan_quan_1", learnable);
    }

    [Fact]
    public void Chans_numbers_for_the_new_hits()
    {
        // Lv1 A: heavy, middle, high stun (a heavy hit's 70), the 1st hit's place; it charges like 扫堂腿's sweep (21 frames).
        var c1 = T("luohan_quan_1c");
        Assert.Equal((Weight.Heavy, HitHeight.Mid, 1, 70), (c1.Weight, c1.Height, c1.ChainNumber, Rules.StunOf(c1)));
        Assert.Equal(T("saotang_tui_c").ChargeFrames, c1.ChargeFrames);
        Assert.Equal(T("saotang_tui_c").StartupFrames, c1.StartupFrames);
        Assert.Equal("luohan_quan_2", c1.Next);
        // Lv1 B: medium, middle, pushes very far, the 4th hit's place.
        var c4 = T("luohan_quan_4c");
        Assert.Equal((Weight.Medium, HitHeight.Mid, 4), (c4.Weight, c4.Height, c4.ChainNumber));
        Assert.True(c4.KnockbackCm >= 2 * T("luohan_quan_4").KnockbackCm);
        // Lv3 A: a low (下路) medium hit with medium stun, so it hits a fighter on the floor; then 罗汉拳 2.
        var f1 = T("luohan_quan_f1");
        Assert.Equal((Weight.Medium, HitHeight.Low, 1, 40), (f1.Weight, f1.Height, f1.ChainNumber, Rules.StunOf(f1)));
        Assert.True(f1.HitsDown);
        Assert.Equal("luohan_quan_2", f1.Next);
        // Lv3 B: two quick light hits, low then middle, low stun; the first circles round them, invincible all its wind-up.
        var s1 = T("luohan_quan_s1");
        var s2 = T("luohan_quan_s2");
        Assert.Equal((Weight.Light, HitHeight.Low, 1, 10), (s1.Weight, s1.Height, s1.ChainNumber, Rules.StunOf(s1)));
        Assert.Equal((Weight.Light, HitHeight.Mid, 2, 10), (s2.Weight, s2.Height, s2.ChainNumber, Rules.StunOf(s2)));
        Assert.True(s1.CircleCm > 0 && s1.LoseLockFrames > 0);
        // Chan, 2026-12-17: it closes in 55 cm as it circles (it kept its distance and chopped from too far off).
        Assert.Equal((170, 55, 60), (s1.CircleCm, s1.CircleInCm, s1.LoseLockFrames));
        Assert.True(s1.InvincibleFrames >= s1.StartupFrames);
        Assert.Equal(("luohan_quan_s2", "luohan_quan_3"), (s1.Next, s2.Next));
        // Chan, 2026-12-15: "both need to be played longer ... make each hit 50% longer" (were 11/3/16 and 8/3/18).
        Assert.Equal((17, 5, 24), (s1.StartupFrames, s1.ActiveFrames, s1.RecoveryFrames));
        Assert.Equal((12, 5, 27), (s2.StartupFrames, s2.ActiveFrames, s2.RecoveryFrames));
        // Lv4 A: heavy, high, low stun, knocks down. Lv4 B: three light middle palms, high stun each, one press.
        var a5 = T("luohan_quan_5a");
        Assert.Equal((Weight.Heavy, HitHeight.High, 5, 20), (a5.Weight, a5.Height, a5.ChainNumber, Rules.StunOf(a5)));
        Assert.True(a5.Knockdown);
        foreach (var id in new[] { "luohan_quan_5b1", "luohan_quan_5b2", "luohan_quan_5b3" })
        {
            var p = T(id);
            Assert.Equal((Weight.Light, HitHeight.Mid, 5), (p.Weight, p.Height, p.ChainNumber));
            Assert.True(Rules.StunOf(p) > Rules.StunMedium, id); // high stun
            Assert.True(p.Damage < Fist.Damage, id);              // less damage
            Assert.True(p.KnockbackCm > 0, id);                   // pushback
        }
        Assert.True(T("luohan_quan_5b1").AutoChain && T("luohan_quan_5b2").AutoChain);
        // Chan, 2026-12-15 (third pass), two gap closers: the forward kick slides in over its wind-up, and the triple palm runs
        // 30% further a palm (33 cm, was 25), more than each palm's push, so it chases them.
        Assert.Equal((100, 0), (f1.AdvanceCm, f1.LungeCm));
        Assert.All(new[] { "luohan_quan_5b1", "luohan_quan_5b2", "luohan_quan_5b3" }, id => Assert.Equal((33, 0), (T(id).AdvanceCm, T(id).LungeCm)));
        Assert.True(T("luohan_quan_5b1").AdvanceCm > T("luohan_quan_5b1").KnockbackCm && T("luohan_quan_5b2").AdvanceCm > T("luohan_quan_5b2").KnockbackCm);
    }

    [Fact]
    public void Luohan_quan_levels_up_four_times_with_the_new_moves_on_lv1_lv3_and_lv4()
    {
        Assert.Empty(Upgrades.Check(Book));
        Assert.Equal(4, Upgrades.MaxLevel(Fist.Id));
        string Effects(int level, int option) => string.Join(" ", Upgrades.At(Fist.Id, level)[option].Effects);
        Assert.Contains("charge@luohan_quan_1=luohan_quan_1c", Effects(1, 0));
        Assert.Contains("charge@luohan_quan_4=luohan_quan_4c", Effects(1, 1));
        Assert.Contains("damage_pct@luohan_quan_2=200", Effects(2, 0));
        Assert.Contains("stun_pct@luohan_quan_2=200", Effects(2, 1));
        Assert.Equal("forward@luohan_quan_1=luohan_quan_f1", Effects(3, 0));
        Assert.Equal("sideways@luohan_quan_1=luohan_quan_s1", Effects(3, 1));
        Assert.Contains("next@luohan_quan_4=luohan_quan_5a", Effects(4, 0));
        Assert.Equal("next@luohan_quan_4=luohan_quan_5b1", Effects(4, 1));
    }

    [Fact]
    public void A_link_to_a_hit_that_isnt_the_moves_own_or_doesnt_fit_is_reported()
    {
        List<string> Errors(string from, string to) =>
            UpgradeCsv.Parse(UpgradesText.Replace(from, to)).Sheet!.Check(Book);
        // 罗汉拳 2 is a hit of the string, not one only a level adds.
        Assert.Contains(Errors("next@luohan_quan_4=luohan_quan_5b1", "next@luohan_quan_4=luohan_quan_2"), e => e.Contains("upgrade_of"));
        // The 5th punch can't start instead of the 1st hit: a different chain number.
        Assert.Contains(Errors("forward@luohan_quan_1=luohan_quan_f1", "forward@luohan_quan_1=luohan_quan_5a"), e => e.Contains("chain number"));
        // A link's value is a hit, not a number; and a hit nobody links in is reported.
        Assert.False(UpgradeCsv.Parse(UpgradesText.Replace("sideways@luohan_quan_1=luohan_quan_s1", "sideways@luohan_quan_1=3")).Ok);
        Assert.Contains(Errors("sideways@luohan_quan_1=luohan_quan_s1", "stun_pct@luohan_quan_1=150"), e => e.Contains("luohan_quan_s1") && e.Contains("no level links it"));
    }

    [Fact]
    public void A_level_hit_is_never_learnt_and_its_row_is_checked()
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("techniques.csv"));
        var row = text.Split('\n').First(l => l.StartsWith("luohan_quan_f1,")).TrimEnd('\r');
        var bad = TechniqueCsv.Parse(text.Replace(row, row.Replace(",luohan_quan_1,,", ",tiesha_zhang,,")));
        Assert.Contains(bad.Errors, e => e.Contains("luohan_quan_f1") && e.Contains("upgrade_of"));
    }

    [Fact]
    public void Practice_can_take_the_levels_back_off_and_try_another_build()
    {
        var l = Leveled("BBBB");
        Assert.Equal(4, l.LevelOf(Fist));
        l.ClearPicks(Fist);
        Assert.Equal(0, l.LevelOf(Fist));
        foreach (var hit in Book.HitsOf(Fist)) Assert.Same(hit, l.Effective(hit));
        l.AddPick(Fist, Upgrades.At(Fist.Id, 1)[0]);
        Assert.Equal("luohan_quan_1c", l.Effective(Fist).Charge);
    }

    // ---------- Lv1 A: the charged 1st hit ----------

    [Fact]
    public void Lv1A_a_tap_is_the_plain_first_hit_and_a_hold_charges_the_low_stance_palm()
    {
        var tap = Fight(Leveled("A"));
        var hit = Run(tap, 60, HoldUntil(3)).First(h => h.Attacker == Side.One);
        Assert.Equal(("luohan_quan_1", Fist.StartupFrames), (hit.Technique.Id, hit.Tick));

        // Held: 扫堂腿's timing (the charge starts on the 8th wind-up frame, then the charged wind-up), and a heavy hit's stun.
        var held = Fight(Leveled("A"));
        hit = Run(held, 80, HoldUntil(80)).First(h => h.Attacker == Side.One);
        Assert.Equal(("luohan_quan_1c", 8 + T("luohan_quan_1c").StartupFrames), (hit.Technique.Id, hit.Tick));
        Assert.True(hit.Landed);
        Assert.Equal(1000 - 70, held.Two.StunGauge);

        // Let go during the charge: back to the plain hit, never sooner than a tap.
        var early = Fight(Leveled("A"));
        hit = Run(early, 80, HoldUntil(20)).First(h => h.Attacker == Side.One);
        Assert.Equal("luohan_quan_1", hit.Technique.Id);
        Assert.True(hit.Tick > Fist.StartupFrames);

        // Without the level a hold is just the plain hit.
        var plain = Fight(Leveled(""));
        hit = Run(plain, 60, HoldUntil(60)).First(h => h.Attacker == Side.One);
        Assert.Equal(("luohan_quan_1", Fist.StartupFrames), (hit.Technique.Id, hit.Tick));
    }

    [Fact]
    public void Lv1A_the_charged_palm_goes_on_into_hit_2()
    {
        var d = Fight(Leveled("A"));
        int landedAt = -1;
        var hits = Run(d, 160, t => landedAt < 0 ? (t == 0 ? Press : Hold) : t % 2 == 0 ? Press : None,
            until: x => { if (landedAt < 0 && x.Hits.Any(h => h.Technique.Id == "luohan_quan_1c")) landedAt = x.Tick; return false; });
        Assert.Equal(new[] { "luohan_quan_1c", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }, Mine(hits));
    }

    // ---------- Lv1 B: the charged 4th hit ----------

    /// <summary>Mash □ until hit 3 lands, then press and hold it (press, press, press, hold).</summary>
    private static List<HitEvent> PressPressPressHold(Duel d, int ticks, List<FighterState>? enemyAfterHit3 = null)
    {
        bool third = false;
        var hits = new List<HitEvent>();
        for (int i = 0; i < ticks && !d.IsOver; i++)
        {
            int t = d.Tick;
            var input = !third ? (t % 2 == 0 ? Press : None) : hits.Count(h => h.Technique.Id == "luohan_quan_3") == 1 && enemyAfterHit3!.Count == 0 ? Press : Hold;
            hits.AddRange(d.Step(input, None));
            if (hits.Any(h => h.Technique.Id == "luohan_quan_4c" || h.Technique.Id == "luohan_quan_4")) break;
            if (third && !hits.Any(h => h.Technique.Id == "luohan_quan_4c" || h.Technique.Id == "luohan_quan_4")) enemyAfterHit3!.Add(d.Two.State);
            third |= hits.Any(h => h.Technique.Id == "luohan_quan_3");
        }
        return hits;
    }

    [Fact]
    public void Lv1B_press_press_press_hold_charges_the_elbow_which_lands_before_hit_3s_reel_ends_and_pushes_very_far()
    {
        var d = Fight(Leveled("B"));
        var reel = new List<FighterState>();
        var hits = PressPressPressHold(d, 150, reel);
        Assert.Equal(new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4c" }, Mine(hits));
        var elbow = hits.Single(h => h.Technique.Id == "luohan_quan_4c");
        Assert.True(elbow.Landed);
        // Chan: fast enough that the enemy hit by the 3rd hit can't get out in between: it reels the whole time.
        Assert.NotEmpty(reel);
        Assert.All(reel, s => Assert.Equal(FighterState.Hitstun, s));
        // Pushed very far: the elbow's push is well over the plain 4th hit's.
        Assert.Equal(T("luohan_quan_4c").KnockbackCm, elbow.Technique.KnockbackCm);
        // A plain hit's Qi (Chan, 2026-12-28; was double).
        Assert.Equal(100, d.One.Loadout.Effective(T("luohan_quan_4c")).Level.QiGainPct);

        // A tap on the 4th press is the plain palm.
        var tap = Fight(Leveled("B"));
        Assert.Equal(new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" },
            Mine(Run(tap, 150, Mash, until: x => x.Hits.Any(h => h.Technique.Id == "luohan_quan_4"))));
    }

    // ---------- Lv2 ----------

    [Fact]
    public void Lv2_doubles_the_damage_or_the_stun_of_hits_2_and_3()
    {
        var damage = Leveled("AA");
        var stun = Leveled("AB");
        foreach (var id in new[] { "luohan_quan_2", "luohan_quan_3", "luohan_quan_s2" })
        {
            Assert.Equal(T(id).Damage * 2, damage.Effective(T(id)).Damage);
            Assert.Equal(Rules.StunOf(T(id)) * 2, Rules.StunOf(stun.Effective(T(id))));
            Assert.Equal(Rules.StunOf(T(id)), Rules.StunOf(damage.Effective(T(id))));
        }
        Assert.Equal(Rules.StunOf(T("luohan_quan_4")), Rules.StunOf(stun.Effective(T("luohan_quan_4"))));
        // Played: hit 2 takes 20 stun with Lv2 B.
        var d = Fight(stun);
        var gauge = new List<int>();
        Run(d, 60, Mash, until: x => { if (x.Two.StunLostThisTick > 0) gauge.Add(x.Two.StunLostThisTick); return gauge.Count == 2; });
        Assert.Equal(new[] { 20, 20 }, gauge);
    }

    // ---------- Lv3 A: toward them ----------

    [Fact]
    public void Lv3A_the_stick_toward_them_starts_the_low_kick_which_goes_on_into_hits_2_3_and_4()
    {
        var d = Fight(Leveled("AAA"));
        var hits = Run(d, 160, Mash, stick: t => t == 0 ? MoveInput.WalkForward : MoveInput.None,
            until: x => x.Hits.Any(h => h.Technique.Id == "luohan_quan_4"));
        Assert.Equal(new[] { "luohan_quan_f1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }, Mine(hits));
        Assert.All(hits.Where(h => h.Attacker == Side.One), h => Assert.True(h.Landed, h.Technique.Id));

        // No stick, the stick back or to the side, or no level: the plain 1st hit.
        foreach (var (picks, stick) in new[] { ("AAA", MoveInput.None), ("AAA", MoveInput.WalkBack), ("AAA", MoveInput.WalkLeft), ("AA", MoveInput.WalkForward) })
        {
            var plain = Fight(Leveled(picks));
            plain.Step(Press, None, stick, MoveInput.None);
            Assert.Equal("luohan_quan_1", plain.One.Technique!.Id);
        }
    }

    [Fact]
    public void Lv3A_the_low_kick_hits_a_fighter_lying_on_the_floor()
    {
        var d = Fight(Leveled("AAA"));
        d.Two.KnockDown();
        int hp = d.Two.Hp;
        var hit = Run(d, 40, t => t == 0 ? Press : None, stick: t => t == 0 ? MoveInput.WalkForward : MoveInput.None).First(h => h.Attacker == Side.One);
        Assert.Equal("luohan_quan_f1", hit.Technique.Id);
        Assert.True(d.Two.Hp < hp);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
    }

    [Fact]
    public void Lv3A_the_low_kick_slides_in_over_its_wind_up_and_the_string_goes_on_from_out_of_hit_1s_reach()
    {
        // Chan, 2026-12-15: "slide forward further as the windup so the kick ... can be used as a fast way to close in".
        // 210 cm off: out of reach of the plain 1st hit and of the kick standing still (reach + lunge), in reach with the slide.
        const int apart = 210;
        var f1 = T("luohan_quan_f1");
        Assert.True(apart > Fist.FullReachCm && apart > f1.ReachCm + f1.LungeCm && apart <= f1.FullReachCm);
        var d = Fight(Leveled("AAA"), apart);
        int from = d.One.XCm, slid = -1;
        var hits = Run(d, 160, Mash, stick: t => t == 0 ? MoveInput.WalkForward : MoveInput.None, until: x =>
        {
            if (slid < 0 && x.One.State == FighterState.Active) slid = x.One.XCm - from;
            return x.Hits.Any(h => h.Technique.Id == "luohan_quan_4");
        });
        // The slide is the wind-up's: all of it by the kick's first frame, and it stands still from there (Chan, 2026-12-26).
        Assert.Equal(f1.AdvanceCm, slid);
        Assert.Equal(new[] { "luohan_quan_f1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }, Mine(hits));
        Assert.All(hits.Where(h => h.Attacker == Side.One), h => Assert.True(h.Landed, h.Technique.Id));

        // The plain 1st hit from there falls short.
        var plain = Fight(Leveled("AAA"), apart);
        Assert.DoesNotContain(Run(plain, 40, t => t == 0 ? Press : None), h => h.Attacker == Side.One);
    }

    // ---------- Lv3 B: to the side ----------

    private static double Angle(FloorPoint a, FloorPoint b) =>
        Math.Atan2((double)a.X * b.Z - (double)a.Z * b.X, (double)a.X * b.X + (double)a.Z * b.Z) * 180 / Math.PI;

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Lv3B_the_stick_to_the_side_circles_round_to_their_side_unhittable_while_they_keep_facing_where_you_were(int way)
    {
        var d = Fight(Leveled("AAB"));
        var from = d.One.Position - d.Two.Position;
        var toThem = d.Two.Position - d.One.Position;
        var theirFacing = d.Two.Facing;
        var stick = way > 0 ? MoveInput.WalkRight : MoveInput.WalkLeft;
        var s1 = T("luohan_quan_s1");
        var hits = new List<HitEvent>();
        for (int t = 0; t < s1.StartupFrames; t++)
        {
            hits.AddRange(d.Step(t == 0 ? Press : None, None, t == 0 ? stick : MoveInput.None, MoveInput.None));
            Assert.Equal("luohan_quan_s1", d.One.Technique!.Id);
            Assert.True(d.One.IsInvincible, $"hittable on wind-up frame {t}");
        }
        var now = d.One.Position - d.Two.Position;
        // A quarter turn round them (their side), closed in to touching (Chan 2026-12-17: circle_in), still facing them.
        Assert.InRange(Math.Abs(Angle(from, now)), 70, 110);
        Assert.InRange(FloorPoint.DistanceCm(d.One.Position, d.Two.Position), Rules.MinDistance, Rules.MinDistance + 2);
        Assert.InRange(Math.Abs(Angle(d.One.Facing, d.Two.Position - d.One.Position)), 0, 10); // it turns before it moves each tick
        // They lost you: still facing where you were.
        Assert.False(d.Two.IsLockedOn);
        Assert.InRange(Math.Abs(Angle(theirFacing, d.Two.Facing)), 0, 1);
        // Your right is the right turn of the way you faced them at the start: round that way.
        var startRight = toThem.RightTurn;
        Assert.True(way * ((double)(now - from).X * startRight.X + (double)(now - from).Z * startRight.Z) > 0, "circled the wrong way");
        // The chop lands, then the low punch, then 罗汉拳 3 and 4.
        hits.AddRange(Run(d, 160, Mash, until: x => x.Hits.Any(h => h.Technique.Id == "luohan_quan_4")));
        Assert.Equal(new[] { "luohan_quan_s1", "luohan_quan_s2", "luohan_quan_3", "luohan_quan_4" }, Mine(hits));
        Assert.All(hits.Where(h => h.Attacker == Side.One), h => Assert.True(h.Landed, h.Technique.Id));
    }

    [Theory]
    [InlineData(110)]
    [InlineData(135)]
    public void Lv3B_closes_in_as_it_circles_and_chops_from_touching_at_their_side_the_same_turn_round_them(int apart)
    {
        // Chan, 2026-12-17: "too far away from opponent ... keep the same rotation just reduce the distance gap". From 1.35 m
        // (where it used to keep its distance and miss) or closer, it ends its circle at min_distance and the chop lands.
        var s1 = T("luohan_quan_s1");
        var d = Fight(Leveled("AAB"), apart);
        var from = d.One.Position - d.Two.Position;
        var hits = Run(d, s1.StartupFrames, t => t == 0 ? Press : None, t => t == 0 ? MoveInput.WalkLeft : MoveInput.None);
        Assert.InRange(d.DistanceCm, Rules.MinDistance, Rules.MinDistance + 2);
        // As far round them as the circle's length at the distance it started from: closing in doesn't turn it further.
        double turn = s1.CircleCm / (double)apart * 180 / Math.PI;
        Assert.InRange(Math.Abs(Angle(from, d.One.Position - d.Two.Position)), turn - 3, turn + 1);
        hits.AddRange(Run(d, s1.ActiveFrames, _ => None));
        Assert.Contains(hits, h => h.Technique.Id == "luohan_quan_s1" && h.Landed);
    }

    [Fact]
    public void Lv3B_closing_in_makes_the_chop_reach_from_185_cm_but_its_no_dash_across_the_floor()
    {
        var s1 = T("luohan_quan_s1");
        List<HitEvent> Chop(int apart)
        {
            var d = Fight(Leveled("AAB"), apart);
            var hits = Run(d, s1.StartupFrames + s1.ActiveFrames, t => t == 0 ? Press : None, t => t == 0 ? MoveInput.WalkLeft : MoveInput.None);
            // From far off it closes only its 55 cm (a share a frame), not all the way in.
            int expected = Math.Max(apart - s1.CircleInCm, Rules.MinDistance);
            // (4: the chop's little push)
            Assert.InRange(d.DistanceCm, expected - 2, expected + 2 + s1.KnockbackCm);
            return hits;
        }
        Assert.Contains(Chop(185), h => h.Technique.Id == "luohan_quan_s1" && h.Landed);
        Assert.DoesNotContain(Chop(200), h => h.Attacker == Side.One && h.Landed);
    }

    [Fact]
    public void Lv3B_they_stay_lost_through_the_chop_and_the_punch_until_lose_lock_runs_out_then_turn_back()
    {
        // Chan, 2026-12-17: "give this move the same 'escape opponent tracking property' ... lose track for a brief second ...
        // similar to the 纵云梯 jump". Its own hits (and the string's after it) don't find you before the time runs out.
        var s1 = T("luohan_quan_s1");
        var d = Fight(Leveled("AAB"));
        var facing = d.Two.Facing;
        var hits = new List<HitEvent>();
        for (int t = 0; t < s1.LoseLockFrames - 1; t++)
        {
            bool press = t == 0 || d.One.InChainWindow;
            hits.AddRange(d.Step(press ? Press : None, None, t == 0 ? MoveInput.WalkLeft : MoveInput.None, MoveInput.None));
            Assert.False(d.Two.IsLockedOn, $"found you on tick {t}");
            Assert.InRange(Math.Abs(Angle(facing, d.Two.Facing)), 0, 1);
        }
        Assert.Contains(hits, h => h.Technique.Id == "luohan_quan_s1" && h.Landed);
        Assert.Contains(hits, h => h.Technique.Id == "luohan_quan_s2" && h.Landed);
        d.Step(None, None);
        Assert.True(d.Two.IsLockedOn);
        Assert.True(d.Two.IsTurning);
    }

    [Fact]
    public void Lv3B_right_and_left_circle_opposite_ways()
    {
        double Turned(MoveInput stick)
        {
            var d = Fight(Leveled("AAB"));
            var from = d.One.Position - d.Two.Position;
            Run(d, T("luohan_quan_s1").StartupFrames, t => t == 0 ? Press : None, stick: t => t == 0 ? stick : MoveInput.None);
            return Angle(from, d.One.Position - d.Two.Position);
        }
        double right = Turned(MoveInput.WalkRight), left = Turned(MoveInput.WalkLeft);
        Assert.Equal(-Math.Sign(right), Math.Sign(left));
        Assert.InRange(Math.Abs(right + left), 0, 1); // mirror images
    }

    // ---------- Lv3 B: the look (Chan's second pass, 2026-12-15) ----------

    private static readonly PoseSheet Poses = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;

    private static int Wrap(int degrees)
    {
        degrees %= 360;
        return degrees > 180 ? degrees - 360 : degrees <= -180 ? degrees + 360 : degrees;
    }

    /// <summary>
    /// The side path played with the stick held that way on the first press, pressing on in each chain window until 罗汉拳 3
    /// starts: each tick's hit, state, frame and pose as the game shows it, whether it plays mirrored, and the hips' yaw
    /// unwrapped (each tick's turn added on, so a spin counts past 180).
    /// </summary>
    private static List<(string id, FighterState state, int frame, Pose pose, bool mirrored, int hipsYaw)> SidePath(MoveInput stick, Duel? fight = null)
    {
        var d = fight ?? Fight(Leveled("AAB"));
        var shown = new List<(string, FighterState, int, Pose, bool, int)>();
        Pose? last = null, entry = null;
        Technique? lastMove = null;
        int yaw = 0, lastYaw = 0;
        for (int t = 0; t < 200; t++)
        {
            bool press = t == 0 || d.One.InChainWindow;
            d.Step(press ? Press : None, None, t == 0 ? stick : MoveInput.None, MoveInput.None);
            if (!d.One.State.IsInMove()) break;
            if (!ReferenceEquals(d.One.Technique, lastMove)) entry = last ?? Poses.Stance;
            lastMove = d.One.Technique;
            last = Poses.PoseAt(d.One, entry);
            yaw += Wrap(last.Yaw(Joint.Hips) - lastYaw);
            lastYaw = last.Yaw(Joint.Hips);
            shown.Add((d.One.Technique!.Id, d.One.State, d.One.MoveFrame, last, d.One.PosesMirrored, yaw));
            if (d.One.Technique.Id == "luohan_quan_3") break;
        }
        return shown;
    }

    private static int FirstAt(List<(string id, FighterState state, int frame, Pose pose, bool mirrored, int hipsYaw)> path, string id, FighterState state) =>
        path.FindIndex(x => x.id == id && x.state == state);

    [Fact]
    public void Lv3B_circling_left_turns_its_back_for_a_right_back_hand_chop_then_spins_on_clockwise_into_the_punch()
    {
        var path = SidePath(MoveInput.WalkLeft);
        Assert.All(path, x => Assert.False(x.mirrored, $"{x.id} frame {x.frame} played mirrored circling left (the way it's posed)"));
        int coiled = FirstAt(path, "luohan_quan_s1", FighterState.Active) - 1, chop = coiled + 1;
        int punch = FirstAt(path, "luohan_quan_s2", FighterState.Active);
        Assert.True(coiled > 0 && punch > chop);
        // The right leg cuts across and the body coils round anticlockwise (yaw +) through the wind-up, past its back ...
        for (int i = 1; i <= coiled; i++) Assert.True(path[i].hipsYaw >= path[i - 1].hipsYaw, $"wind-up frame {i}: the coil turned back");
        Assert.InRange(path[coiled].hipsYaw, 170, 220);
        // ... the chop lands with the back square to the opponent, the head turned to the side, the right arm out nearly
        // straight (Chan, 2026-12-15 third pass, a top-down screenshot turned by hand: the whole strike 70 degrees further
        // round, so the coil carries on into the chop) ...
        var hit = path[chop].pose;
        Assert.InRange(Math.Abs(Wrap(hit.Yaw(Joint.Hips))), 110, 180); // (Chan tunes the exact turn in the hand studio)
        // (Chan's studio pass of 2026-12-17 turned the chest and head back round toward them: hips 205, chest -85, head -85.)
        Assert.InRange(Math.Abs(Wrap(hit.Yaw(Joint.Hips) + hit.Yaw(Joint.Chest))), 100, 180);
        Assert.InRange(Math.Abs(Wrap(hit.Yaw(Joint.Hips) + hit.Yaw(Joint.Chest) + hit.Yaw(Joint.Head))), 20, 120);
        Assert.True(hit.Pitch(Joint.ElbowR) <= 30, "the chopping arm is bent");
        // ... then everything after turns on clockwise (yaw -): through the chop, the recovery and s2's wind-up round to the punch,
        // facing the opponent's side.
        for (int i = chop + 1; i <= punch; i++) Assert.True(path[i].hipsYaw <= path[i - 1].hipsYaw, $"{path[i].id} frame {path[i].frame}: turned back anticlockwise");
        Assert.True(path[coiled].hipsYaw - path[punch].hipsYaw >= 180, "less than another half spin into the punch");
        Assert.InRange(Math.Abs(Wrap(path[punch].pose.Yaw(Joint.Hips) + path[punch].pose.Yaw(Joint.Chest) + path[punch].pose.Yaw(Joint.Head))), 0, 30);
    }

    [Fact]
    public void Lv3B_circling_right_plays_the_side_path_mirrored_and_罗汉拳_3_as_posed()
    {
        var left = SidePath(MoveInput.WalkLeft);
        var right = SidePath(MoveInput.WalkRight);
        Assert.All(right.Where(x => x.id != "luohan_quan_3"), x => Assert.True(x.mirrored, $"{x.id} frame {x.frame} not mirrored"));
        Assert.False(right.Last().mirrored); // 罗汉拳 3: the string's own hit, as posed
        Assert.Equal("luohan_quan_3", right.Last().id);
        // The keys the moves snap to (the chop, the punch) are the left way's mirrored, joint for joint.
        foreach (var (id, state) in new[] { ("luohan_quan_s1", FighterState.Active), ("luohan_quan_s2", FighterState.Active) })
        {
            var l = left[FirstAt(left, id, state)].pose.Mirrored();
            var r = right[FirstAt(right, id, state)].pose;
            for (int j = 0; j < Joints.Count; j++)
            {
                var joint = (Joint)j;
                Assert.True(l.Pitch(joint) == r.Pitch(joint) && l.Yaw(joint) == r.Yaw(joint) && l.Roll(joint) == r.Roll(joint), $"{id} {joint}");
            }
        }
        // So it spins the other way: anticlockwise round into the punch.
        int chop = FirstAt(right, "luohan_quan_s1", FighterState.Active), punch = FirstAt(right, "luohan_quan_s2", FighterState.Active);
        Assert.True(right[punch].hipsYaw - right[chop - 1].hipsYaw >= 180);
    }

    [Theory]
    [InlineData(-1, HitSide.Right)]
    [InlineData(1, HitSide.Left)]
    public void Lv3B_the_chop_lands_from_the_hand_it_is_shown_with(int way, HitSide struck)
    {
        var d = Fight(Leveled("AAB"));
        Run(d, 60, t => t == 0 ? Press : None, stick: t => t == 0 ? (way > 0 ? MoveInput.WalkRight : MoveInput.WalkLeft) : MoveInput.None,
            until: x => x.Two.State == FighterState.Hitstun);
        Assert.Equal(struck, d.Two.LastHitSide); // s1 is the right hand's chop (techniques.csv side r): the left hand's circling right
    }

    // ---------- Lv4 A: the 5th punch ----------

    [Fact]
    public void Lv4A_the_5th_punch_follows_hit_4_and_knocks_down_a_fighter_with_no_poise()
    {
        var d = Fight(Leveled("AAAA"));
        var hits = Run(d, 200, Mash, until: x => x.Hits.Any(h => h.Technique.Id == "luohan_quan_5a"));
        Assert.Equal(new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4", "luohan_quan_5a" }, Mine(hits));
        Assert.True(hits.Last().Landed);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        // Chan, 2026-12-28: the usual Qi; the double went to 扫堂腿's jumping lotus kick.
        Assert.Equal((100, 100, 200), (T("luohan_quan_5a").QiGainPct, d.One.Loadout.Effective(T("luohan_quan_5a")).Level.QiGainPct, T("saotang_tui_4a").QiGainPct));
    }

    [Fact]
    public void Lv4A_the_5th_punch_knocks_down_a_staggered_fighter_but_not_one_whose_poise_holds()
    {
        FighterState After(bool staggered)
        {
            var d = Fight(Alone("luohan_quan_5a"), poise: 50);
            if (staggered) d.Two.Stun(FighterState.Stagger, 120);
            Run(d, 40, t => t == 0 ? Press : None, until: x => x.Hits.Any());
            return d.Two.State;
        }
        Assert.Equal(FighterState.KnockedDown, After(staggered: true));
        Assert.NotEqual(FighterState.KnockedDown, After(staggered: false));
    }

    // ---------- Lv4 B: the triple palm ----------

    [Fact]
    public void Lv4B_one_press_after_hit_4_throws_three_palms_each_with_high_stun()
    {
        var d = Fight(Leveled("AAAB"));
        bool fourth = false;
        var stun = new List<(string, int)>();
        var hits = new List<HitEvent>();
        for (int i = 0; i < 260 && !d.IsOver; i++)
        {
            int t = d.Tick;
            // Mash to hit 4, then press once more (the 5th) and nothing after.
            bool press = !fourth ? t % 2 == 0 : hits.Count(h => h.Technique.Id.StartsWith("luohan_quan_5")) == 0 && d.One.InChainWindow;
            var now = d.Step(press ? Press : None, None);
            hits.AddRange(now);
            if (d.Two.StunLostThisTick > 0) stun.Add((d.One.Technique!.Id, d.Two.StunLostThisTick));
            fourth |= d.One.Technique?.Id == "luohan_quan_4" && hits.Any(h => h.Technique.Id == "luohan_quan_4");
        }
        Assert.Equal(new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4", "luohan_quan_5b1", "luohan_quan_5b2", "luohan_quan_5b3" }, Mine(hits));
        Assert.All(hits, h => Assert.True(h.Landed, h.Technique.Id));
        Assert.Equal(new[] { 50, 50, 50 }, stun.Where(s => s.Item1.StartsWith("luohan_quan_5b")).Select(s => s.Item2));
    }

    [Fact]
    public void Lv4B_the_triple_palm_runs_on_after_them_99_cm_closing_in_palm_by_palm()
    {
        // Chan, 2026-12-15 (third pass): each step 30% further, a chaser and pusher. Each palm's lunge (33 cm) outruns its push
        // (25 cm), so the gap at each palm's last hit frame never grows (with 25 cm lunges it went 121, 121, 128).
        var d = Fight(Leveled("AAAB"));
        bool fourth = false;
        var hits = new List<HitEvent>();
        int start = int.MinValue;
        var gaps = new List<int>();
        for (int i = 0; i < 260 && !d.IsOver; i++)
        {
            int t = d.Tick;
            bool press = !fourth ? t % 2 == 0 : hits.Count(h => h.Technique.Id.StartsWith("luohan_quan_5")) == 0 && d.One.InChainWindow;
            hits.AddRange(d.Step(press ? Press : None, None));
            fourth |= d.One.Technique?.Id == "luohan_quan_4" && hits.Any(h => h.Technique.Id == "luohan_quan_4");
            var m = d.One.Technique;
            if (m == null || !m.Id.StartsWith("luohan_quan_5b")) continue;
            if (start == int.MinValue) start = d.One.XCm;
            if (d.One.State == FighterState.Active && d.One.MoveFrame == m.StartupFrames + m.ActiveFrames - 1) gaps.Add(d.DistanceCm);
            if (m.Id == "luohan_quan_5b3" && gaps.Count == 3) break;
        }
        Assert.Equal(3, gaps.Count);
        Assert.Equal(99, d.One.XCm - start);
        Assert.True(gaps[1] <= gaps[0] && gaps[2] <= gaps[1], string.Join(", ", gaps));
    }

    [Fact]
    public void Lv4_the_5th_hits_land_from_the_hand_they_are_shown_with()
    {
        // Chan, 2026-12-15: the knockdown punch is the right fist (a knockdown falls the same way from either side, so only the
        // sheet says so); the triple palm goes right, left, right.
        Assert.Equal(HitSide.Right, T("luohan_quan_5a").Side);
        var d = Fight(Leveled("AAAB"));
        bool fourth = false;
        var hits = new List<HitEvent>();
        var landed = new List<HitSide>();
        for (int i = 0; i < 260 && !d.IsOver; i++)
        {
            int t = d.Tick;
            bool press = !fourth ? t % 2 == 0 : hits.Count(h => h.Technique.Id.StartsWith("luohan_quan_5")) == 0 && d.One.InChainWindow;
            var now = d.Step(press ? Press : None, None);
            hits.AddRange(now);
            foreach (var h in now)
                if (h.Landed && h.Technique.Id.StartsWith("luohan_quan_5")) landed.Add(d.Two.LastHitSide);
            fourth |= d.One.Technique?.Id == "luohan_quan_4" && hits.Any(h => h.Technique.Id == "luohan_quan_4");
        }
        Assert.Equal(new[] { HitSide.Right, HitSide.Left, HitSide.Right }, landed);
    }
}
