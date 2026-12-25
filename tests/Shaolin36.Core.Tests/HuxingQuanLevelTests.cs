using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's 虎形拳 levels (2026-12-17, docs/action list.docx's 虎形拳 table, "Lv up 2-5" = levels 1-4): Lv1 holds the 1st hit in
/// its tiger pose to charge it (A: the same pounce leaping twice as far; B: a heavy pounce with much more stun and less Qi);
/// Lv2 makes the 1st hit (not charged) unhittable through its wind-up (A) or go through blocks (B); Lv3 turns the 2nd hit,
/// pressed with the stick toward them, into a fast double punch from one press (A), or with the stick to either side into a
/// left claw sweep that a second press follows with a right one (B); Lv4 adds a 4th hit: four spinning claws from one press
/// that can't be cut short (A) or a crouching heavy blow with high stun that staggers (B). Played on the real sheets.
/// </summary>
public class HuxingQuanLevelTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;
    private static Technique Tiger => T("huxing_quan_1");
    private static readonly SlotInput None = SlotInput.None;
    private const Slot Sq = Slot.Square;
    private static readonly SlotInput Press = SlotInput.Press(Sq);
    private static readonly SlotInput Hold = SlotInput.Hold(Sq);

    private static readonly string[] NewHits =
    {
        "huxing_quan_1c", "huxing_quan_1h", "huxing_quan_f2a", "huxing_quan_f2b", "huxing_quan_s2", "huxing_quan_s3",
        "huxing_quan_4a1", "huxing_quan_4a2", "huxing_quan_4a3", "huxing_quan_4a4", "huxing_quan_4b",
    };

    /// <summary>虎形拳 on □ (the 轻功 dash on ✕) with the sheet's option at each level, in order: "AB" = Lv1 A, then Lv2 B.</summary>
    private static Loadout Leveled(string picks)
    {
        var l = new Loadout(Book);
        l.Assign(Sq, Tiger);
        l.Assign(Slot.Cross, T("qinggong_dash"));
        for (int i = 0; i < picks.Length; i++) l.AddPick(Tiger, Upgrades.At(Tiger.Id, i + 1)[picks[i] == 'A' ? 0 : 1]);
        return l;
    }

    /// <summary>You (One) against an enemy <paramref name="apart"/> cm off: 1000 HP, a stun gauge of 1000, no poise.</summary>
    private static Duel Fight(Loadout you, int apart = 110)
    {
        var d = new Duel(Rules, you, new Loadout(Book), 0, apart, FighterStats.FromRules(Rules), FighterStats.Enemy(1000, 1000, 1000, 100, 0));
        d.FavourOne(false);
        return d;
    }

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

    private static List<string> Mine(IEnumerable<HitEvent> hits) => hits.Where(h => h.Attacker == Side.One).Select(h => h.Technique.Id).ToList();
    private static Func<int, SlotInput> Mash => t => t % 2 == 0 ? Press : None;
    private static Func<int, SlotInput> HoldUntil(int releaseAt) => t => t == 0 ? Press : t < releaseAt ? Hold : None;

    // ---------- The sheets ----------

    [Fact]
    public void The_new_hits_are_huxing_quans_own_never_on_a_button_and_four_levels_link_them_in()
    {
        Assert.Empty(Upgrades.Check(Book));
        Assert.Equal(4, Upgrades.MaxLevel(Tiger.Id));
        var learnable = Book.Learnable.Select(t => t.Id).ToList();
        var hits = Book.HitsOf(Tiger).Select(t => t.Id).ToList();
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_2", "huxing_quan_3" }, hits.Take(3));
        foreach (var id in NewHits)
        {
            Assert.Equal("huxing_quan_1", T(id).UpgradeOf);
            Assert.DoesNotContain(id, learnable);
            Assert.Contains(id, hits);
        }
        string Effects(int level, int option) => string.Join(" ", Upgrades.At(Tiger.Id, level)[option].Effects);
        Assert.Contains("charge@huxing_quan_1=huxing_quan_1c", Effects(1, 0));
        Assert.Contains("charge@huxing_quan_1=huxing_quan_1h", Effects(1, 1));
        Assert.Equal("invincible_startup@huxing_quan_1=1", Effects(2, 0));
        Assert.Equal("unblockable@huxing_quan_1=1", Effects(2, 1));
        Assert.Contains("forward@huxing_quan_2=huxing_quan_f2a", Effects(3, 0));
        Assert.Contains("sideways@huxing_quan_2=huxing_quan_s2", Effects(3, 1));
        Assert.Contains("next@huxing_quan_3=huxing_quan_4a1", Effects(4, 0));
        Assert.Contains("next@huxing_quan_s3=huxing_quan_4a1", Effects(4, 0));
        Assert.Contains("next@huxing_quan_3=huxing_quan_4b", Effects(4, 1));
        Assert.Contains("next@huxing_quan_s3=huxing_quan_4b", Effects(4, 1));
    }

    [Fact]
    public void Chans_numbers_for_the_new_hits()
    {
        var (h1, h2, h3) = (Tiger, T("huxing_quan_2"), T("huxing_quan_3"));
        // Lv1: both charged pounces play hit 1's pounce and roll after the charge, and keep its chain into hit 2.
        foreach (var id in new[] { "huxing_quan_1c", "huxing_quan_1h" })
        {
            var c = T(id);
            Assert.Equal((h1.ActiveFrames, h1.RecoveryFrames, h1.RecoveryAdvanceCm, h1.HitstunFrames, "huxing_quan_2", 1, HitHeight.Low),
                (c.ActiveFrames, c.RecoveryFrames, c.RecoveryAdvanceCm, c.HitstunFrames, c.Next, c.ChainNumber, c.Height));
            Assert.Equal(T("luohan_quan_1c").ChargeFrames, c.ChargeFrames);
            // The wind-up after the charge is the tap's tiger hold (from charge_at 9 to the pounce).
            Assert.Equal(h1.StartupFrames - 9, c.StartupFrames - c.ChargeFrames);
        }
        // A: "greatly increase lunge distance"; B: heavy, a little more damage, much more stun.
        Assert.Equal(2 * h1.LungeCm, T("huxing_quan_1c").LungeCm);
        var heavy = T("huxing_quan_1h");
        Assert.Equal(Weight.Heavy, heavy.Weight);
        Assert.InRange(heavy.Damage, h1.Damage + 1, h1.Damage + 3);
        Assert.True(Rules.StunOf(heavy) >= 2 * Rules.StunOf(h1));
        // Lv3 A: two light 中路 punches, a little more damage and stun than hit 2 together, more stamina; one press.
        var (fa, fb) = (T("huxing_quan_f2a"), T("huxing_quan_f2b"));
        Assert.All(new[] { fa, fb }, f => Assert.Equal((Weight.Light, HitHeight.Mid, 2), (f.Weight, f.Height, f.ChainNumber)));
        Assert.InRange(fa.Damage + fb.Damage, h2.Damage + 1, h2.Damage + 3);
        Assert.InRange(Rules.StunOf(fa) + Rules.StunOf(fb), Rules.StunOf(h2) + 1, Rules.StunOf(h2) + 8);
        Assert.True(fa.StaminaCost + fb.StaminaCost > h2.StaminaCost);
        Assert.True(fa.AutoChain);
        Assert.Equal(("huxing_quan_f2b", "huxing_quan_3"), (fa.Next, fb.Next));
        // Lv3 B: two light 上路 sweeps, quicker than hits 2 and 3, short reach; less damage and stamina, more stun (Chan, 2026-12-23).
        var (s2, s3) = (T("huxing_quan_s2"), T("huxing_quan_s3"));
        Assert.Equal((Weight.Light, HitHeight.High, 2), (s2.Weight, s2.Height, s2.ChainNumber));
        Assert.Equal((Weight.Light, HitHeight.High, 3), (s3.Weight, s3.Height, s3.ChainNumber));
        Assert.True(s2.StartupFrames < h2.StartupFrames && s3.StartupFrames < h3.StartupFrames);
        Assert.True(s2.Damage < h2.Damage && s3.Damage < h3.Damage);
        Assert.True(s2.StaminaCost < h2.StaminaCost && s3.StaminaCost < h3.StaminaCost);
        Assert.True(Rules.StunOf(s2) > Rules.StunOf(h2) && Rules.StunOf(s3) > Rules.StunOf(h3));
        Assert.True(s2.ReachCm < h2.ReachCm && s3.ReachCm < h3.ReachCm);
        Assert.Equal("huxing_quan_s3", s2.Next);
        // Lv4 A: four light 中路 claws, low stun, moving forward; the 4-hit 虎形拳 out-damages 罗汉拳's four.
        var spin = new[] { "huxing_quan_4a1", "huxing_quan_4a2", "huxing_quan_4a3", "huxing_quan_4a4" }.Select(T).ToList();
        Assert.All(spin, s => Assert.Equal((Weight.Light, HitHeight.Mid, 4), (s.Weight, s.Height, s.ChainNumber)));
        Assert.All(spin, s => Assert.True(s.AdvanceCm > 0 && s.LungeCm > 0 == (s.Id != "huxing_quan_4a4") && Rules.StunOf(s) < Rules.StunLight, s.Id));
        Assert.All(spin.Take(3), s => Assert.True(s.AutoChain && !s.EvadeCancel, s.Id));
        int luohan4 = new[] { 1, 2, 3, 4 }.Sum(i => T($"luohan_quan_{i}").Damage);
        int tiger3 = h1.Damage + h2.Damage + h3.Damage;
        Assert.True(tiger3 + spin.Sum(s => s.Damage) > luohan4);
        // Lv4 B: a heavy 下路 blow, short reach, high stun; less than the spiral in all but still a little more than 罗汉拳.
        var b = T("huxing_quan_4b");
        Assert.Equal((Weight.Heavy, HitHeight.Low, 4), (b.Weight, b.Height, b.ChainNumber));
        Assert.Equal(Rules.StunHeavy, Rules.StunOf(b));
        Assert.True(tiger3 + b.Damage > luohan4 && b.Damage < spin.Sum(s => s.Damage));
        Assert.True(b.ReachCm < h3.ReachCm);
    }

    // ---------- Lv1: the charged pounce ----------

    [Fact]
    public void Lv1A_a_tap_pounces_on_time_and_a_hold_stays_in_the_tiger_pose_then_pounces_twice_as_far()
    {
        var tap = Fight(Leveled("A"));
        var hit = Run(tap, 60, HoldUntil(3)).First(h => h.Attacker == Side.One);
        Assert.Equal(("huxing_quan_1", Tiger.StartupFrames), (hit.Technique.Id, hit.Tick));

        // Held: it turns into the charged pounce on the tiger pose's frame (9) and pounces after its charge and hold.
        var held = Fight(Leveled("A"));
        Run(held, 12, HoldUntil(200));
        Assert.Equal("huxing_quan_1c", held.One.Technique!.Id);
        Assert.True(held.One.IsCharging);
        hit = Run(held, 80, HoldUntil(200)).First(h => h.Attacker == Side.One);
        Assert.Equal(("huxing_quan_1c", 9 + T("huxing_quan_1c").StartupFrames), (hit.Technique.Id, hit.Tick));

        // From 3 m away the tap's pounce falls short, the charged one lands.
        Assert.DoesNotContain(Run(Fight(Leveled("A"), apart: 300), 40, HoldUntil(3)), h => h.Attacker == Side.One);
        var far = Run(Fight(Leveled("A"), apart: 300), 80, HoldUntil(200)).Where(h => h.Attacker == Side.One).ToList();
        Assert.True(Assert.Single(far).Landed);

        // Let go during the charge: back to the plain pounce, never sooner than a tap.
        hit = Run(Fight(Leveled("A")), 80, HoldUntil(20)).First(h => h.Attacker == Side.One);
        Assert.Equal("huxing_quan_1", hit.Technique.Id);
        Assert.True(hit.Tick > Tiger.StartupFrames);
    }

    [Fact]
    public void Lv1B_the_charged_pounce_is_heavy_with_double_stun_and_half_the_Qi()
    {
        var d = Fight(Leveled("B"));
        var hit = Run(d, 80, HoldUntil(200), until: x => x.Hits.Any(h => h.Attacker == Side.One)).First(h => h.Attacker == Side.One);
        Assert.Equal("huxing_quan_1h", hit.Technique.Id);
        Assert.True(hit.Landed);
        Assert.Equal(1000 - 80, d.Two.StunGauge);
        Assert.Equal(50, d.One.Loadout.Effective(T("huxing_quan_1h")).Level.QiGainPct);
    }

    [Theory]
    [InlineData("A", "huxing_quan_1c")]
    [InlineData("B", "huxing_quan_1h")]
    public void Lv1_the_charged_pounce_rolls_on_into_hits_2_and_3(string picks, string charged)
    {
        var d = Fight(Leveled(picks));
        bool landed = false;
        var hits = Run(d, 200, t => !landed ? (t == 0 ? Press : Hold) : t % 2 == 0 ? Press : None,
            until: x => { landed |= x.Hits.Any(h => h.Technique.Id == charged); return x.Hits.Any(h => h.Technique.Id == "huxing_quan_3"); });
        Assert.Equal(new[] { charged, "huxing_quan_2", "huxing_quan_3" }, Mine(hits));
        Assert.All(hits.Where(h => h.Attacker == Side.One), h => Assert.True(h.Landed, h.Technique.Id));
    }

    // ---------- Lv2 ----------

    [Fact]
    public void Lv2_changes_the_plain_1st_hit_only_never_the_charged_one()
    {
        var a = Leveled("AA");
        Assert.True(a.Effective(Tiger).InvincibleFrames >= Tiger.StartupFrames);
        Assert.Equal(0, a.Effective(T("huxing_quan_1c")).InvincibleFrames);
        var b = Leveled("AB");
        Assert.True(b.Effective(Tiger).Level.Unblockable);
        Assert.False(b.Effective(T("huxing_quan_1c")).Level.Unblockable);
    }

    // ---------- Lv3 A: the double punch ----------

    [Fact]
    public void Lv3A_hit_2_with_the_stick_toward_them_is_a_double_punch_from_one_press_then_hit_3()
    {
        var d = Fight(Leveled("AAA"));
        var hits = Run(d, 200, Mash, stick: _ => MoveInput.WalkForward, until: x => x.Hits.Any(h => h.Technique.Id == "huxing_quan_3"));
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_f2a", "huxing_quan_f2b", "huxing_quan_3" }, Mine(hits));
        Assert.All(hits.Where(h => h.Attacker == Side.One), h => Assert.True(h.Landed, h.Technique.Id));

        // One press: both punches.
        var once = Fight(Leveled("AAA"));
        bool pressed = false;
        var punches = Run(once, 120, t =>
            {
                if (t == 0) return Press;
                if (pressed || once.One.Technique?.Id != "huxing_quan_1" || !once.One.InChainWindow) return None;
                pressed = true;
                return Press;
            }, stick: _ => MoveInput.WalkForward);
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_f2a", "huxing_quan_f2b" }, Mine(punches));

        // No stick, the stick to the side, or without the level: the plain hit 2.
        foreach (var (picks, stick) in new[] { ("AAA", MoveInput.None), ("AAA", MoveInput.WalkLeft), ("AA", MoveInput.WalkForward) })
        {
            var plain = Fight(Leveled(picks));
            var two = Run(plain, 120, Mash, stick: _ => stick, until: x => x.Hits.Any(h => h.Technique.Id.StartsWith("huxing_quan_2")));
            Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_2" }, Mine(two));
        }
    }

    // ---------- Lv3 B: the claw sweeps ----------

    [Theory]
    [InlineData(-100)]
    [InlineData(100)]
    public void Lv3B_hit_2_with_the_stick_to_either_side_sweeps_left_then_a_press_sweeps_right_and_goes_on_to_the_4th(int right)
    {
        var d = Fight(Leveled("AABA"));
        var stick = right < 0 ? MoveInput.WalkLeft : MoveInput.WalkRight;
        var hits = Run(d, 260, Mash,
            // The stick to the side until the left sweep starts; then let go: the right sweep follows whatever the stick.
            stick: _ => d.One.Technique?.Id is "huxing_quan_1" or null ? stick : MoveInput.None,
            until: x => x.Hits.Any(h => h.Technique.Id == "huxing_quan_4a4"));
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_s2", "huxing_quan_s3", "huxing_quan_4a1", "huxing_quan_4a2", "huxing_quan_4a3", "huxing_quan_4a4" },
            Mine(hits));
        Assert.All(hits.Where(h => h.Attacker == Side.One), h => Assert.True(h.Landed, h.Technique.Id));
        // The second sweep comes about twice as fast after the first as hit 3 after hit 2 (17 frames; Chan, 2026-12-23).
        Assert.Equal(9, hits.Single(h => h.Technique.Id == "huxing_quan_s3").Tick - hits.Single(h => h.Technique.Id == "huxing_quan_s2").Tick);
        // Both ways the same (not mirrored), and more Qi on each sweep.
        Assert.False(d.One.PosesMirrored);
        Assert.Equal(200, d.One.Loadout.Effective(T("huxing_quan_s3")).Level.QiGainPct);
    }

    // ---------- Lv4 ----------

    [Fact]
    public void Lv4A_one_press_after_hit_3_spins_four_claws_that_no_dash_cuts_short()
    {
        var d = Fight(Leveled("AAAA"));
        bool third = false;
        var hits = new List<HitEvent>();
        var dashedIn = new List<string>();
        for (int i = 0; i < 300 && !d.IsOver; i++)
        {
            int t = d.Tick;
            // Mash □ to hit 3, then one press more (the spiral), then mash the dash (✕) through it.
            bool spiral = d.One.Technique?.Id.StartsWith("huxing_quan_4a") == true;
            var input = !third ? (t % 2 == 0 ? Press : None)
                : !spiral && !hits.Any(h => h.Technique.Id.StartsWith("huxing_quan_4a")) ? (d.One.InChainWindow ? Press : None)
                : t % 2 == 0 ? SlotInput.Press(Slot.Cross) : None;
            hits.AddRange(d.Step(input, None));
            third |= hits.Any(h => h.Technique.Id == "huxing_quan_3");
            if (d.One.Technique?.Id == "qinggong_dash") { dashedIn.Add(hits.Last().Technique.Id); break; }
        }
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_2", "huxing_quan_3", "huxing_quan_4a1", "huxing_quan_4a2", "huxing_quan_4a3", "huxing_quan_4a4" },
            Mine(hits));
        Assert.All(hits, h => Assert.True(h.Landed, h.Technique.Id));
        // The dash comes only after the 4th claw, never in the spiral.
        Assert.Equal("huxing_quan_4a4", Assert.Single(dashedIn));
        Assert.Equal(50, d.One.Loadout.Effective(T("huxing_quan_4a2")).Level.QiGainPct);
    }

    [Fact]
    public void Lv4B_the_crouching_blow_after_hit_3_staggers_them_for_a_second()
    {
        var d = Fight(Leveled("AAAB"));
        var hits = Run(d, 200, Mash, until: x => x.Hits.Any(h => h.Technique.Id == "huxing_quan_4b"));
        Assert.Equal(new[] { "huxing_quan_1", "huxing_quan_2", "huxing_quan_3", "huxing_quan_4b" }, Mine(hits));
        Assert.True(hits.Last().Landed);
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal(60, hits.Last().HitstunFrames);
    }

    [Fact]
    public void Lv4B_the_crouching_blow_reaches_them_wherever_the_string_began()
    {
        // Chan, 2026-12-23: it missed too often. From touching to as far off as the pounce lands, after hits 2 and 3 or the sweeps.
        foreach (var stick in new[] { MoveInput.None, MoveInput.WalkLeft })
            for (int apart = 80; apart <= 240; apart += 10)
            {
                var d = Fight(Leveled("AABB"), apart);
                var hits = Run(d, 260, Mash, stick: _ => d.One.Technique?.Id == "huxing_quan_1" ? stick : MoveInput.None,
                    until: x => x.Hits.Any(h => h.Technique.Id == "huxing_quan_4b"));
                Assert.True(hits.LastOrDefault()?.Technique.Id == "huxing_quan_4b" && hits.Last().Landed, $"from {apart} cm, stick {stick.Right}");
            }
    }
}
