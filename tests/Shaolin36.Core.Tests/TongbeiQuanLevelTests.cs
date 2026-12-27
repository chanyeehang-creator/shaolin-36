using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>通背拳's skill levels (Chan, 2026-12-28): the moving block, the power-up, the four stat levels and the two finishers, on the real sheets.</summary>
public class TongbeiQuanLevelTests
{
    private static readonly Rules Rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;
    private static readonly SlotInput None = SlotInput.None;
    private static readonly SlotInput Fist = SlotInput.Press(Slot.Square), Other = SlotInput.Press(Slot.Triangle);

    private static Technique T(string id) => Book.Find(id)!;

    private static Loadout Leveled(string picks, string other = "luohan_quan_1")
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, T("tongbei_quan_1"));
        l.Assign(Slot.Triangle, T(other));
        for (int i = 0; i < picks.Length; i++) l.AddPick(T("tongbei_quan_1"), Upgrades.At("tongbei_quan_1", i + 1)[picks[i] == 'A' ? 0 : 1]);
        return l;
    }

    private static Duel Fight(string picks, int apart, string foe = "luohan_quan_1", string other = "luohan_quan_1", int foePoise = 0)
    {
        var theirs = new Loadout(Book);
        theirs.Assign(Slot.Square, T(foe));
        var d = new Duel(Rules, Leveled(picks, other), theirs, 0, apart, FighterStats.FromRules(Rules), FighterStats.Enemy(1000, 1000, 1000, 100, foePoise));
        d.FavourOne(false);
        return d;
    }

    /// <summary>You press 1a at tick 0 and the opponent its move at <paramref name="theirs"/>; every event till both are done.</summary>
    private static (Duel duel, List<HitEvent> hits) Block(int theirs, int apart = 100, string foe = "luohan_quan_1", int mine = 0, string picks = "A")
    {
        var d = Fight(picks, apart, foe);
        var hits = new List<HitEvent>();
        for (int i = 0; i < 110; i++)
            hits.AddRange(d.Step(i == mine ? Fist : None, i == theirs ? Fist : None, i == mine ? MoveInput.WalkForward : MoveInput.None, MoveInput.None));
        return (d, hits);
    }

    [Fact]
    public void The_advancing_block_goes_as_far_as_the_cranes_double_strike_and_hurts_nobody()
    {
        Technique a = T("tongbei_quan_1a"), first = T("tongbei_quan_1");
        Assert.Equal(T("hexing_quan_2b").AdvanceCm, a.AdvanceCm + a.LungeCm);
        Assert.True(a.StartupFrames + a.ActiveFrames + a.RecoveryFrames < first.StartupFrames + first.ActiveFrames + first.RecoveryFrames);
        Assert.Equal((Weight.Light, HitHeight.Mid, 1), (a.Weight, a.Heights[0], a.ChainNumber));
        var d = Fight("A", 100);
        int qi = d.One.Qi;
        for (int i = 0; i < 60; i++)
        {
            Assert.Empty(d.Step(i == 0 ? Fist : None, None, i == 0 ? MoveInput.WalkForward : MoveInput.None, MoveInput.None));
            Assert.Equal(FighterState.Idle, d.Two.State); // not even a flinch, with no poise at all
        }
        Assert.Equal((1000, 1000, qi), (d.Two.Hp, d.Two.StunGauge, d.One.Qi));
    }

    [Fact]
    public void Hit_2_follows_the_block_at_once_and_never_cuts_it_short()
    {
        // Chan (2026-12-28): a faster way on into hit 2. A press during the block is kept for its end.
        var a = T("tongbei_quan_1a");
        var d = Fight("A", 250);
        int at = 0;
        for (; at < 60 && d.One.Technique?.Id != "tongbei_quan_2"; at++)
            d.Step(at == 0 || at == a.StartupFrames + 4 ? Fist : None, None, at == 0 ? MoveInput.WalkForward : MoveInput.None, MoveInput.None);
        Assert.InRange(at, a.StartupFrames + a.ActiveFrames + 1, a.StartupFrames + a.ActiveFrames + 3);
    }

    [Theory]
    [InlineData("A", 16)]
    [InlineData("AA", 16)]
    [InlineData("AB", 12)]
    public void Hit_2_winds_up_quicker_after_the_block_and_only_then(string picks, int quick)
    {
        // Chan (2026-12-28): "shorten hit 2's wind-up after the block". The usual string keeps its weight.
        Technique HitTwo(bool block, out Technique three)
        {
            var d = Fight(picks, 250);
            Technique? two = null;
            for (int i = 0; i < 160; i++)
            {
                d.Step(i % 2 == 0 ? Fist : None, None, block && i == 0 ? MoveInput.WalkForward : MoveInput.None, MoveInput.None);
                if (d.One.Technique?.Id == "tongbei_quan_2") two = d.One.Technique;
                if (d.One.Technique?.Id == "tongbei_quan_3") { three = d.One.Technique; return two!; }
            }
            throw new InvalidOperationException("never came to hit 3");
        }
        var kit = Leveled(picks);
        Technique usual = kit.Effective(T("tongbei_quan_2")), after = HitTwo(true, out var three), plain = HitTwo(false, out _);
        Assert.Equal(quick, after.StartupFrames);
        Assert.Equal(usual.StartupFrames, plain.StartupFrames);
        Assert.Equal((usual.ActiveFrames, usual.RecoveryFrames, usual.Damage, usual.StaminaCost, usual.AdvanceCm),
            (after.ActiveFrames, after.RecoveryFrames, after.Damage, after.StaminaCost, after.AdvanceCm));
        Assert.Equal(kit.Effective(T("tongbei_quan_3")).StartupFrames, three.StartupFrames);
    }

    [Theory]
    [InlineData("npc_chop")]
    [InlineData("npc_kick")]
    [InlineData("npc_hammer")]
    public void It_blocks_from_the_press_to_the_end_of_the_block_but_not_in_its_recovery(string foe)
    {
        // Chan (2026-12-28): "the move immediately gain block when press and windup". Their hit lands on each frame of it in turn.
        var a = T("tongbei_quan_1a");
        int guardEnds = a.StartupFrames + a.ActiveFrames, startup = T(foe).StartupFrames, struck = 0;
        var blocked = new HashSet<int>();
        for (int hitsOn = 0; hitsOn < guardEnds + a.RecoveryFrames - 1; hitsOn++)
        {
            int start = hitsOn - startup;
            var (d, hits) = Block(Math.Max(0, start), 90, foe, Math.Max(0, -start));
            var met = hits.FirstOrDefault(h => h.Attacker == Side.Two && h.Clash == ClashOutcome.NoClash);
            if (met == null)
            {
                Assert.Contains(hits, h => h.Clash == ClashOutcome.PerfectClash); // the only other way it can go
                Assert.Equal(d.One.MaxHp, d.One.Hp);
                continue;
            }
            bool guarding = met.DefenderMoveFrame < guardEnds;
            Assert.True(met.Guarded == guarding, $"their hit on your frame {met.DefenderMoveFrame}");
            if (guarding) blocked.Add(met.DefenderMoveFrame); else struck++;
        }
        Assert.Superset(Enumerable.Range(1, a.StartupFrames - 1).ToHashSet(), blocked); // every frame of the wind-up
        Assert.True(struck >= 4, $"{struck} struck");
    }

    [Fact]
    public void Its_touch_in_the_first_frames_of_their_clash_window_is_a_perfect_clash_and_any_other_does_nothing()
    {
        var foe = T("npc_hammer"); // heavy: a plain light strike would lose to it
        int perfect = 0;
        for (int mine = 0; mine < 50; mine++)
        {
            var (d, hits) = Block(0, 100, "npc_hammer", mine);
            var touch = hits.FirstOrDefault(h => h.Attacker == Side.One);
            bool onTime = foe.IsInPerfectClash(mine + T("tongbei_quan_1a").StartupFrames);
            Assert.Equal(onTime, touch != null);
            if (touch == null) continue;
            Assert.Equal((ClashOutcome.PerfectClash, 0), (touch.Clash, touch.Damage));
            Assert.DoesNotContain(hits, h => h.Attacker == Side.Two);
            perfect++;
        }
        Assert.Equal(foe.PerfectClashFrames, perfect);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_power_up_strengthens_whatever_follows_for_a_little_longer_than_the_four_luohan_hits(bool luohan)
    {
        var d = Fight("B", 100);
        d.Step(Fist, None, MoveInput.WalkBack, MoveInput.None);
        Assert.Equal("tongbei_quan_1b", d.One.Technique!.Id);
        var first = T("tongbei_quan_1");
        Assert.Equal((first.StartupFrames, first.ActiveFrames, first.RecoveryFrames), (d.One.Technique.StartupFrames, d.One.Technique.ActiveFrames, d.One.Technique.RecoveryFrames));
        int left = 0;
        HitEvent? hit = null;
        for (int i = 0; i < 100 && hit == null; i++)
        {
            hit = d.Step(i % 2 == 0 ? None : luohan ? Other : Fist, None).FirstOrDefault(h => h.Landed);
            left = Math.Max(left, d.One.BuffFramesLeft);
        }
        Assert.Equal(luohan ? "luohan_quan_2" : "tongbei_quan_2", hit!.Technique.Id);
        Assert.Equal((hit.Technique.Damage * 140 + 50) / 100, hit.Damage);
        // 罗汉拳's four, chained at once, from the press till the last one's recovery is over.
        int string4 = 0;
        for (var t = T("luohan_quan_1"); t != null; t = t.HasNext ? T(t.Next) : null)
            string4 += t.StartupFrames + t.ActiveFrames + (t.HasNext ? 0 : t.RecoveryFrames);
        Assert.InRange(left, string4 + 1, string4 * 3 / 2);
    }

    [Fact]
    public void The_power_up_never_cuts_a_longer_buff_short()
    {
        var d = Fight("B", 300);
        d.One.StartBuff(500, 150);
        d.Step(Fist, None, MoveInput.WalkBack, MoveInput.None);
        for (int i = 0; i < 40; i++) d.Step(None, None);
        Assert.True(d.One.BuffFramesLeft > 440);
        Assert.Equal(150, d.One.BuffDamagePct);
    }

    [Theory]
    [InlineData("AA")]
    [InlineData("AB")]
    public void Level_2_makes_every_hit_cheaper_or_faster(string picks)
    {
        var kit = Leveled(picks);
        foreach (var t in Book.HitsOf(T("tongbei_quan_1")))
        {
            var mine = kit.Effective(t);
            if (picks == "AA") Assert.Equal((t.StaminaCost * 70 + 50) / 100, mine.StaminaCost);
            else
            {
                Assert.Equal(t.StaminaCost, mine.StaminaCost);
                double was = t.StartupFrames + t.ActiveFrames + t.RecoveryFrames, now = mine.StartupFrames + mine.ActiveFrames + mine.RecoveryFrames;
                Assert.InRange(was / now, 1.25, 1.35);
                Assert.Equal((t.Damage, t.AdvanceCm, t.HitstunFrames), (mine.Damage, mine.AdvanceCm, mine.HitstunFrames));
            }
        }
    }

    [Theory]
    [InlineData("AAA", "npc_chop", false)]
    [InlineData("AAA", "npc_kick", true)]
    [InlineData("AAA", "npc_hammer", true)]
    [InlineData("AAA", "shihou_gong", true)]
    [InlineData("AAB", "npc_chop", true)]
    public void Level_3A_only_light_hits_cannot_stop_it(string picks, string foe, bool stopped)
    {
        // Struck on every frame of hit 1, from the wind-up to the end of the recovery.
        int all = T("tongbei_quan_1").StartupFrames + T("tongbei_quan_1").ActiveFrames + T("tongbei_quan_1").RecoveryFrames, struck = 0;
        for (int at = 1; at < all - 1; at++)
        {
            var d = Fight(picks, 95, foe);
            for (int i = 0; i < 10; i++) d.Two.GainQi(100);
            int start = at - T(foe).StartupFrames;
            for (int i = 0; i < 130; i++)
            {
                var hits = d.Step(i == Math.Max(0, -start) ? Fist : None, i == Math.Max(0, start) ? Fist : None);
                var hit = hits.FirstOrDefault(h => h.Attacker == Side.Two);
                if (hits.Any(h => h.Attacker == Side.One)) break; // yours came first
                if (hit == null) continue;
                if (hit.Clash != ClashOutcome.NoClash) break; // the two blows met: a clash, not a hit on it
                Assert.True(d.One.Hp < d.One.MaxHp, "it still hurts");
                Assert.Equal(!stopped, d.One.State.IsInMove());
                struck++;
                break;
            }
        }
        Assert.True(struck >= 10, $"{struck} times struck");
    }

    [Theory]
    [InlineData("AAA", true)]
    [InlineData("AAB", false)]
    public void Level_3B_grabs_cannot_catch_it(string picks, bool caught)
    {
        // They step in and grab as your hit 1 misses (they start out of its reach, then close by the recovery).
        var d = Fight(picks, 100, "qinna_shou");
        d.Step(Fist, None);
        var events = new List<HitEvent>();
        for (int i = 0; i < 30; i++) events.AddRange(d.Step(None, i == 1 ? Fist : None));
        Assert.Equal(caught, events.Any(e => e.Grab == GrabPhase.Caught));
        if (!caught)
        {
            Assert.Contains(events, e => e.Grab == GrabPhase.TooHeavy);
            Assert.Contains(events, e => e.Attacker == Side.One && e.Landed);
        }
    }

    /// <summary>Every press on time, also the slowest press of hit 4's chain window, from touching to the string's full range.</summary>
    [Theory]
    [InlineData('A', 80, false)]
    [InlineData('A', 160, false)]
    [InlineData('A', 160, true)]
    [InlineData('B', 80, false)]
    [InlineData('B', 160, false)]
    [InlineData('B', 160, true)]
    public void The_finishers_follow_hit_4_in_one_combo(char pick, int apart, bool late)
    {
        var d = Fight("AAA" + pick, apart);
        var landed = new List<HitEvent>();
        int want = pick == 'A' ? 6 : 5;
        for (int i = 0; i < 330 && landed.Count < want; i++)
        {
            if (landed.Count > 0) Assert.Equal(FighterState.Hitstun, d.Two.State);
            var t = d.One.Technique;
            bool in4 = late && t?.Id == "tongbei_quan_4";
            // Late: nothing till hit 4's window is about to close (the press counts on the next frame, its last), then one press.
            bool press = in4 ? d.One.State == FighterState.Recovery && d.One.MoveFrame == t!.StartupFrames + t.ActiveFrames + t.ChainWindowFrames - 2 : i % 2 == 0;
            // (hit 4 itself is pressed in hit 3's window; from then on the late press waits for the end of hit 4's)
            landed.AddRange(d.Step(press ? Fist : None, None).Where(h => h.Landed));
        }
        Assert.Equal(want, landed.Count);
        var last = landed[^1];
        if (pick == 'A')
        {
            Assert.Equal(new[] { "tongbei_quan_4a1", "tongbei_quan_4a2" }, landed.Skip(4).Select(h => h.Technique.Id));
            Assert.True(last.KnockbackCm > 100 && last.KnockbackCm < T("saotang_tui_4b").KnockbackCm);
        }
        else Assert.True(last.FellForward);
    }

    [Fact]
    public void The_finishers_rank_as_Chan_asked()
    {
        Technique a1 = T("tongbei_quan_4a1"), a2 = T("tongbei_quan_4a2"), b = T("tongbei_quan_4b"), side = T("saotang_tui_4b");
        var tiger = new[] { "huhe_shuangxing_1", "huhe_shuangxing_2", "huhe_shuangxing_3" }.Select(T).ToList();
        Assert.All(new[] { a1, a2 }, t => Assert.Equal((Weight.Medium, HitHeight.Mid, 5, 100), (t.Weight, t.Heights[0], t.ChainNumber, t.QiGainPct)));
        Assert.Equal((HitSide.Right, HitSide.Left), (a1.Side, a2.Side));
        Assert.InRange(a1.Damage + a2.Damage, side.Damage + 1, tiger.Sum(t => t.Damage) - 1);
        Assert.True(a1.StaminaCost + a2.StaminaCost > side.StaminaCost);
        Assert.Equal((Weight.Heavy, HitHeight.High, 5), (b.Weight, b.Heights[0], b.ChainNumber));
        Assert.True(b.Damage > a1.Damage + a2.Damage && b.StaminaCost > a1.StaminaCost + a2.StaminaCost && b.QiGainPct < 100);
        Assert.True(b.StartupFrames > a1.StartupFrames);
    }

    [Fact]
    public void The_jumping_kick_holds_its_landing_before_a_dodge_can_cut_it()
    {
        var b = T("tongbei_quan_4b");
        var d = Fight("AAAB", 100, other: "qinggong_dash");
        d.One.DodgeCancels = true;
        for (int i = 0; i < 330 && !(d.One.Technique?.Id == b.Id && d.One.State == FighterState.Recovery); i++) d.Step(i % 2 == 0 ? Fist : None, None);
        int done = 0;
        while (d.One.Technique?.Id == b.Id && !d.One.InDodgeCancel && done < 100) { d.Step(None, None); done++; }
        Assert.InRange(done, b.RecoveryFrames * 65 / 100, b.RecoveryFrames * 75 / 100);
    }
}
