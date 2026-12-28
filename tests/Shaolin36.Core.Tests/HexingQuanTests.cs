using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 鹤形拳 (Chan 2026-12-17), its default moves: hit 1 is no hit but a ready stance (wings spread, one knee up) held until the
/// button again, a quick step or 轻功 out, or a hit; the press then unleashes a hopping heavy 上路 kick (chain 1, reached only from
/// the stance), followed by two quick light 上路 hits (chains 2 and 3), which 罗汉拳 1 chains into without the stance. Played on
/// the real sheets.
/// </summary>
public class HexingQuanTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private static Technique T(string id) => Book.Find(id)!;
    private static Technique Stance => T("hexing_quan_1");
    private static Technique Kick => T("hexing_quan_2");
    private static readonly SlotInput None = SlotInput.None;
    private const Slot Crane = Slot.Triangle, Fist = Slot.Square, Dash = Slot.Cross;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    /// <summary>鹤形拳 on △, 罗汉拳 on □, 瞬身术 on ✕.</summary>
    private static Loadout Kit()
    {
        var l = new Loadout(Book);
        l.Assign(Crane, Stance);
        l.Assign(Fist, T("luohan_quan_1"));
        l.Assign(Dash, T("qinggong_dash"));
        return l;
    }

    private static Duel Fight(int apart = 110, Loadout? enemy = null)
    {
        var d = new Duel(Rules, Kit(), enemy ?? new Loadout(Book), 0, apart);
        d.FavourOne(false);
        return d;
    }

    /// <summary>The stance is set: the tick it reaches its first recovery frame (startup + active frames after the press).</summary>
    private static int SetAt => Stance.StartupFrames + Stance.ActiveFrames;

    /// <summary>Presses 鹤形拳 and steps until the stance is set.</summary>
    private static Duel InStance(int apart = 110, Loadout? enemy = null)
    {
        var d = Fight(apart, enemy);
        d.Step(P(Crane), None);
        for (int i = 0; i < SetAt; i++) d.Step(None, None);
        Assert.True(d.One.IsHoldingReady);
        return d;
    }

    [Fact]
    public void The_sheet_has_Chans_numbers()
    {
        // The stance: no hit, no cost, no chain number, an 18-frame prepare; a quick step or 轻功 cuts it.
        Assert.True(Stance.Ready);
        Assert.Equal((0, 0, 0, 0), (Stance.ReachCm, Stance.Damage, Stance.StaminaCost, Stance.ChainNumber));
        Assert.Equal(18, Stance.StartupFrames);
        Assert.True(Stance.EvadeCancel);
        Assert.Equal("hexing_quan_2", Stance.Next);
        // The kick: heavy, high, chain 1, hops in 80 cm, 20 more on the kick (罗汉拳 f1's slide in all), off the floor;
        // a jump, so it carries on over its landing too, slowing to a stop (Chan, 2026-12-26).
        Assert.Equal(Weight.Heavy, Kick.Weight);
        Assert.Equal(1, Kick.ChainNumber);
        Assert.Equal(T("luohan_quan_f1").AdvanceCm, Kick.AdvanceCm + Kick.LungeCm);
        Assert.True(Kick.RecoveryAdvanceCm > 0 && Kick.RecoveryAdvanceFramesOnSheet > 0);
        // The ready stances stand where they are.
        Assert.All(new[] { "hexing_quan_1", "hexing_quan_1a", "hexing_quan_1b" }, id => Assert.Equal(0, T(id).AdvanceCm));
        Assert.True(Kick.HopCm > 0);
        // 3 and 4: light and quick (扫堂腿's 12- and 10-frame wind-ups), chains 2 and 3; every hit 上路.
        var three = T("hexing_quan_3");
        var four = T("hexing_quan_4");
        Assert.Equal((2, 3), (three.ChainNumber, four.ChainNumber));
        Assert.Equal((T("saotang_tui_1").StartupFrames, T("saotang_tui_2").StartupFrames), (three.StartupFrames, four.StartupFrames));
        Assert.All(new[] { Kick, three, four }, t => Assert.Equal(new[] { HitHeight.High }, t.Heights));
        // Damage like 罗汉拳's string; stamina above it, all of it from the kick on.
        int Sum(string first, Func<Technique, int> of)
        {
            int total = 0;
            for (var t = T(first); t != null; t = t.HasNext ? T(t.Next) : null) total += of(t);
            return total;
        }
        Assert.Equal(Sum("luohan_quan_1", t => t.Damage), Sum("hexing_quan_1", t => t.Damage));
        Assert.True(Sum("hexing_quan_1", t => t.StaminaCost) > Sum("luohan_quan_1", t => t.StaminaCost));
        Assert.True(Kick.StaminaCost > three.StaminaCost && Kick.StaminaCost > four.StaminaCost);
    }

    [Fact]
    public void The_stance_holds_until_you_press_again_and_costs_nothing()
    {
        var d = InStance();
        int stamina = d.One.Stamina;
        Assert.Equal(d.One.MaxStamina, stamina);
        int frame = d.One.MoveFrame;
        for (int i = 0; i < 600; i++)
        {
            d.Step(None, None);
            Assert.True(d.One.IsHoldingReady, $"tick {i}: left the stance by itself");
            Assert.Equal(frame, d.One.MoveFrame);
            Assert.Equal(FighterState.Recovery, d.One.NextState());
        }
        Assert.Equal(stamina, d.One.Stamina);

        d.Step(P(Crane), None);
        Assert.Equal("hexing_quan_2", d.One.Technique!.Id);
        Assert.Equal(0, d.One.MoveFrame);
        Assert.Equal(2, d.One.StringHit);
        Assert.Equal(stamina - Kick.StaminaCost, d.One.Stamina);
    }

    [Fact]
    public void The_kick_never_comes_before_the_stance_is_set()
    {
        // Mashing: a press every tick from the first still gives the kick only once the stance is set.
        var d = Fight();
        for (int i = 0; i <= SetAt; i++)
        {
            d.Step(P(Crane), None);
            if (i < SetAt) Assert.Equal("hexing_quan_1", d.One.Technique!.Id);
        }
        Assert.Equal("hexing_quan_2", d.One.Technique!.Id);
        // One early press, long before it's set, is gone by then: the stance waits.
        d = Fight();
        d.Step(P(Crane), None);
        d.Step(None, None);
        d.Step(P(Crane), None);
        for (int i = 0; i < SetAt + 30; i++) d.Step(None, None);
        Assert.True(d.One.IsHoldingReady);
    }

    [Fact]
    public void Other_attack_buttons_do_nothing_in_the_stance()
    {
        var d = InStance();
        for (int i = 0; i < 30; i++) d.Step(P(Fist), None);
        Assert.True(d.One.IsHoldingReady);
        Assert.Equal("hexing_quan_1", d.One.Technique!.Id);
    }

    [Fact]
    public void A_quick_step_or_a_qinggong_dash_takes_you_out_of_the_stance()
    {
        var d = InStance();
        d.Step(None, None, MoveInput.Step(StepDirection.Back), MoveInput.None);
        Assert.Equal(FighterState.QuickStep, d.One.State);

        d = InStance();
        d.Step(P(Dash), None, MoveInput.WalkLeft, MoveInput.None);
        Assert.True(d.One.IsDashing);
        Assert.Equal("qinggong_dash", d.One.Technique!.Id);
    }

    [Fact]
    public void A_hit_interrupts_the_stance()
    {
        var foe = new Loadout(Book);
        foe.Assign(Fist, T("luohan_quan_1"));
        var d = InStance(apart: 110, enemy: foe);
        d.Step(None, P(Fist));
        for (int i = 0; i < 40 && d.One.IsHoldingReady; i++) d.Step(None, None);
        Assert.Equal(FighterState.Hitstun, d.One.State);
        Assert.Single(d.Hits, h => h.Attacker == Side.Two && h.Damage > 0);
    }

    [Fact]
    public void The_stance_keeps_facing_them_as_they_walk_round()
    {
        var d = InStance(apart: 150);
        for (int i = 0; i < 60; i++) d.Step(None, None, MoveInput.None, MoveInput.WalkLeft);
        Assert.True(d.Two.ZCm != 0, "they never walked round");
        var to = d.Two.Position - d.One.Position;
        double off = Math.Atan2(to.Z, to.X) - Math.Atan2(d.One.Facing.Z, d.One.Facing.X);
        // (Turned to where they stood as the tick began: a tick behind their walk.)
        Assert.InRange(Math.Abs(Math.IEEERemainder(off, 2 * Math.PI)), 0, 0.05);
    }

    [Fact]
    public void Out_of_breath_the_stance_wont_start()
    {
        var d = Fight();
        d.One.LoseStamina(d.One.Stamina);
        Assert.True(d.One.IsExhausted);
        d.Step(P(Crane), None);
        Assert.False(d.One.State.IsInMove());
    }

    [Fact]
    public void The_kick_hops_in_off_the_floor_and_lands_then_the_quick_hits_follow()
    {
        // From 2.2 m or closer every hit stays in reach (DataCheck's string reach; 罗汉拳 f1's string holds from 2.1 m).
        var d = InStance(apart: 220);
        double x0 = d.One.XCm;
        d.Step(P(Crane), None);
        var lifts = new List<int>();
        var hits = new List<HitEvent>();
        int liftAtKick = -1;
        for (int i = 0; i < 80 && d.One.State.IsInMove(); i++)
        {
            lifts.Add(d.HopLiftCm(d.One));
            var t = d.One.Technique!;
            bool chain = d.One.InChainWindow && t.Id != "hexing_quan_4";
            var now = d.Step(chain ? P(Crane) : None, None);
            if (now.Any(h => h.Technique.Id == "hexing_quan_2")) liftAtKick = d.One.HopLiftCm;
            hits.AddRange(now);
        }
        // Off the floor from hop_from, up to about its height, down again by the kick's recovery.
        Assert.Equal(0, lifts[0]);
        Assert.InRange(lifts.Max(), Kick.HopCm - 2, Kick.HopCm);
        Assert.Equal(0, lifts[Kick.StartupFrames + Kick.ActiveFrames]);
        // The kick lands in the air (Chan, 2026-12-17), near the top of the hop: off the floor through all its active frames.
        Assert.True(liftAtKick >= Kick.HopCm * 3 / 4, $"the kick landed {liftAtKick} cm up (hop {Kick.HopCm})");
        for (int f = Kick.StartupFrames; f < Kick.StartupFrames + Kick.ActiveFrames; f++) Assert.True(lifts[f] > 0, $"down on frame {f}");
        // The kick, 3 and 4 all land: a true combo.
        Assert.Equal(new[] { "hexing_quan_2", "hexing_quan_3", "hexing_quan_4" }, hits.Select(h => h.Technique.Id));
        Assert.All(hits, h => Assert.True(h.Damage > 0));
        Assert.True(d.One.XCm - x0 >= Kick.AdvanceCm);
    }

    [Fact]
    public void Luohan_1_chains_into_hexing_3_then_4_never_the_stance_or_the_kick()
    {
        var d = Fight();
        d.Step(P(Fist), None);
        var seen = new List<string>();
        for (int i = 0; i < 120 && d.One.State.IsInMove(); i++)
        {
            if (seen.Count == 0 || seen[^1] != d.One.Technique!.Id) seen.Add(d.One.Technique!.Id);
            d.Step(d.One.InChainWindow ? P(Crane) : None, None);
        }
        Assert.Equal(new[] { "luohan_quan_1", "hexing_quan_3", "hexing_quan_4" }, seen);
    }

    [Fact]
    public void Nothing_chains_into_the_kick_and_the_stance_chains_into_nothing_else()
    {
        foreach (var t in Book.All.Where(t => t.Chains))
            Assert.NotEqual("hexing_quan_2", Stance.ChainEntryAfter(t.ChainNumber, Book.Find)?.Id);
        Assert.False(Stance.Chains);
        // From the stance, 罗汉拳's button has nothing to chain into.
        var d = InStance();
        Assert.Null(d.One.ChainInto(Fist));
        Assert.Equal("hexing_quan_2", d.One.ChainInto(Crane)!.Id);
    }

    [Fact]
    public void The_crane_shows_its_stance_key_for_as_long_as_it_is_held_and_its_prepare_never_freezes()
    {
        // (Look only.) The prepare moves on every frame into the crane, which then holds exactly, however long you wait.
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var crane = sheet.Find("hexing_quan_1.strike")!;
        Assert.True(sheet.Find("hexing_quan_1.recovery@5")!.SameAngles(crane), "the held key is the stance");
        var d = Fight();
        var shown = new PoseTracker();
        var poses = new List<Pose>();
        for (int tick = 0; tick < SetAt + 300; tick++)
        {
            d.Step(tick == 0 ? P(Crane) : None, None);
            poses.Add(shown.Next(d.One, sheet));
        }
        for (int i = 1; i < Stance.StartupFrames - 1; i++) Assert.False(poses[i].SameAngles(poses[i - 1]), $"the prepare froze on frame {i}");
        for (int i = SetAt; i < poses.Count; i++) Assert.True(poses[i].SameAngles(crane), $"tick {i}: not in the crane");
    }

    [Fact]
    public void A_brain_in_the_stance_unleashes_the_kick()
    {
        var it = new Loadout(Book);
        it.Assign(Crane, Stance);
        var d = new Duel(Rules, new Loadout(Book), it, 0, 200);
        var brain = new Brain(new BrainStyle("test", "test", 12, 120, 0, 0, 0, 0, 0, 0, 0, 0, 0), 1);
        d.Step(None, P(Crane));
        bool kicked = false;
        for (int i = 0; i < 60 && !kicked; i++)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(None, b.Slots, MoveInput.None, b.Move);
            kicked = d.Two.Technique?.Id == "hexing_quan_2";
        }
        Assert.True(kicked);
    }

    [Fact]
    public void A_replay_of_the_kick_stands_its_feet_on_the_hop()
    {
        // The studio's replay (and its frozen keys) stand the model's planted feet on the hop's height instead of the floor.
        var rules = RulesCsv.Parse(System.IO.File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var techniques = TechniqueCsv.Parse(System.IO.File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var poses = PoseCsv.Parse(System.IO.File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var kick = techniques.First(t => t.Id == "hexing_quan_2");
        var frames = MoveReplay.Record(rules, techniques, kick, poses, 0);
        Assert.Contains(frames, f => f.HopCm > 20);
        Assert.All(frames, f => Assert.True(f.PlantFeet));
        Assert.All(frames, f => Assert.Equal(f.HopCm, f.UpCm));
        var hit = frames.First(f => f.Active);
        Assert.True(hit.HopCm >= kick.HopCm * 3 / 4, $"the kick's first active frame is {hit.HopCm} cm up");
    }
}
