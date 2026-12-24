using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 鹤形拳's skill levels 1-4 (Chan 2026-12-24, docs/action list.docx Lv up 2-5): two more ready stances picked by the stick (away: a
/// kick that blocks as it strikes; toward: a quick charging double strike), stronger or quicker follow-ups, and Qi or HP back while
/// a stance is held. Played on the real sheets.
/// </summary>
public class HexingQuanLevelTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;
    private static readonly SlotInput None = SlotInput.None;
    private const Slot Crane = Slot.Triangle, Fist = Slot.Square;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    private static Loadout Leveled(string picks)
    {
        var l = new Loadout(Book);
        l.Assign(Crane, T("hexing_quan_1"));
        l.Assign(Slot.Cross, T("qinggong_dash"));
        for (int i = 0; i < picks.Length; i++) l.AddPick(T("hexing_quan_1"), Upgrades.At("hexing_quan_1", i + 1)[picks[i] == 'A' ? 0 : 1]);
        return l;
    }

    private static Loadout Foe(string id)
    {
        var l = new Loadout(Book);
        l.Assign(Fist, T(id));
        return l;
    }

    private static Duel Fight(string picks, int apart = 110, Loadout? enemy = null)
    {
        var d = new Duel(Rules, Leveled(picks), enemy ?? new Loadout(Book), 0, apart, FighterStats.FromRules(Rules), FighterStats.Enemy(1000, 1000, 1000, 100, 0));
        d.FavourOne(false);
        return d;
    }

    private static Duel InStance(string picks, MoveInput stick, int apart = 110, Loadout? enemy = null)
    {
        var d = Fight(picks, apart, enemy);
        d.Step(P(Crane), None, stick, MoveInput.None);
        for (int i = 0; i < 60 && !d.One.IsHoldingReady; i++) d.Step(None, None);
        Assert.True(d.One.IsHoldingReady);
        return d;
    }

    [Theory]
    [InlineData("A", "back", "hexing_quan_1a", "hexing_quan_2a")]
    [InlineData("A", "none", "hexing_quan_1", "hexing_quan_2")]
    [InlineData("A", "forward", "hexing_quan_1", "hexing_quan_2")]
    [InlineData("B", "forward", "hexing_quan_1b", "hexing_quan_2b")]
    [InlineData("B", "back", "hexing_quan_1", "hexing_quan_2")]
    [InlineData("", "back", "hexing_quan_1", "hexing_quan_2")]
    public void The_stick_picks_the_stance_a_level_added_then_the_string_goes_on(string picks, string way, string stance, string strike)
    {
        var stick = way == "back" ? MoveInput.WalkBack : way == "forward" ? MoveInput.WalkForward : MoveInput.None;
        var d = InStance(picks, stick);
        Assert.Equal(stance, d.One.Technique!.Id);
        for (int i = 0; i < 120; i++) d.Step(None, None);
        Assert.True(d.One.IsHoldingReady, "it waits for the press");
        var hits = new List<HitEvent>();
        for (int i = 0; i < 140 && (i == 0 || d.One.State.IsInMove()); i++) hits.AddRange(d.Step(i % 2 == 0 ? P(Crane) : None, None));
        Assert.Equal(new[] { strike, "hexing_quan_3", "hexing_quan_4" }, hits.Where(h => h.Damage > 0).Select(h => h.Technique.Id).Take(3));
    }

    [Fact]
    public void The_three_openings_rank_as_Chan_asked()
    {
        Technique k = T("hexing_quan_2"), a = T("hexing_quan_2a"), b = T("hexing_quan_2b");
        int Time(string stance, Technique hit) => T(stance).StartupFrames + hit.StartupFrames;
        Assert.True(Time("hexing_quan_1b", b) < Time("hexing_quan_1", k) && Time("hexing_quan_1", k) < Time("hexing_quan_1a", a));
        Assert.True(b.Damage < a.Damage && a.Damage < k.Damage);
        Assert.True(a.StaminaCost < k.StaminaCost);
        Assert.True(a.StunOnSheet < b.StunOnSheet && b.StunOnSheet < k.StunOnSheet);
        Assert.True(b.QiGainPct > a.QiGainPct && a.QiGainPct == k.QiGainPct);
        Assert.Equal((Weight.Medium, Weight.Light), (a.Weight, b.Weight));
        Assert.Equal((HitHeight.High, HitHeight.Mid), (a.Heights[0], b.Heights[0]));
        // How far off the whole string (its stance's step counted) still lands: 2a, the default, 2b, then 虎形拳.
        int From(string id) => T(id).StringReachFrom(Book.Find) + T(id).AdvanceCm;
        Assert.True(From("hexing_quan_1a") < From("hexing_quan_1") && From("hexing_quan_1") < From("hexing_quan_1b"));
        Assert.True(From("hexing_quan_1b") < T("huxing_quan_1").StringReachFrom(Book.Find));
        Assert.True(b.EvadeCancel);
    }

    [Fact]
    public void The_blocking_kick_takes_a_strike_on_its_way_and_still_lands()
    {
        var d = InStance("A", MoveInput.WalkBack, enemy: Foe("luohan_quan_1"));
        int hp = d.One.Hp, stamina = d.One.Stamina;
        var hits = new List<HitEvent>(d.Step(P(Crane), P(Fist)));
        for (int i = 0; i < 30; i++) hits.AddRange(d.Step(None, None));
        Assert.Contains(hits, h => h.Attacker == Side.Two && h.Guarded);
        Assert.Contains(hits, h => h.Attacker == Side.One && h.Technique.Id == "hexing_quan_2a" && h.Damage > 0);
        Assert.Equal(hp, d.One.Hp);
        // The kick's own stamina, and the block's on top.
        Assert.True(stamina - d.One.Stamina >= T("hexing_quan_2a").StaminaCost, "the block costs stamina too");
    }

    [Fact]
    public void The_guard_is_up_from_the_press_to_the_last_hit_frame_only_and_only_in_front()
    {
        var k = T("hexing_quan_2a");
        int open = k.StartupFrames + k.ActiveFrames;
        for (int f = 0; f < k.TotalFrames; f++) Assert.Equal(f < open, k.IsGuarding(f));
        var facing = new FloorPoint(1000, 0);
        Assert.True(k.GuardCovers(facing, new FloorPoint(1000, 900)));
        Assert.False(k.GuardCovers(facing, new FloorPoint(-1000, 100)));
        foreach (var id in new[] { "hexing_quan_1a", "hexing_quan_2", "hexing_quan_2b" }) Assert.False(T(id).IsGuarding(0), id);
    }

    [Fact]
    public void A_strike_in_the_blocking_kicks_recovery_lands()
    {
        var d = InStance("A", MoveInput.WalkBack, apart: 200, enemy: Foe("huxing_quan_1"));
        var k = T("hexing_quan_2a");
        var hits = new List<HitEvent>();
        // The pounce started so that it comes out just after the kick's last hit frame.
        int press = k.StartupFrames + k.ActiveFrames - T("huxing_quan_1").StartupFrames + 1;
        for (int i = 0; i < 60; i++) hits.AddRange(d.Step(i == 0 ? P(Crane) : None, i == press ? P(Fist) : None));
        Assert.Contains(hits, h => h.Attacker == Side.Two && !h.Guarded && h.Damage > 0);
    }

    [Fact]
    public void The_blocking_kick_changes_its_feet_before_it_chains()
    {
        var d = InStance("A", MoveInput.WalkBack);
        d.Step(P(Crane), None);
        var k = T("hexing_quan_2a");
        int recovery = 0;
        for (int i = 0; i < 80 && d.One.Technique?.Id == k.Id; i++)
        {
            if (d.One.State == FighterState.Recovery) recovery++;
            d.Step(i % 2 == 0 ? P(Crane) : None, None);
        }
        Assert.Equal("hexing_quan_3", d.One.Technique!.Id);
        Assert.Equal(k.ChainAt, recovery);
    }

    [Fact]
    public void A_quick_step_leaves_the_double_strike_at_once()
    {
        var d = InStance("B", MoveInput.WalkForward);
        d.Step(P(Crane), None);
        for (int i = 0; i < 30 && d.One.State != FighterState.Recovery; i++) d.Step(None, None);
        d.Step(None, None, MoveInput.Step(StepDirection.Back), MoveInput.None);
        Assert.Equal(FighterState.QuickStep, d.One.State);
    }

    [Fact]
    public void Level_2_makes_the_two_follow_ups_harder_or_quicker_and_cheaper()
    {
        foreach (var id in new[] { "hexing_quan_3", "hexing_quan_4" })
        {
            Technique plain = T(id), hard = Leveled("AA").Effective(plain), quick = Leveled("AB").Effective(plain);
            Assert.True(hard.Damage > plain.Damage && hard.StartupFrames == plain.StartupFrames);
            Assert.True(quick.StartupFrames < plain.StartupFrames && quick.StaminaCost < plain.StaminaCost && quick.Damage == plain.Damage);
        }
        Assert.Equal(T("hexing_quan_2").Damage, Leveled("AA").Effective(T("hexing_quan_2")).Damage);
    }

    [Theory]
    [InlineData("AA", "back")]
    [InlineData("AA", "none")]
    [InlineData("BA", "forward")]
    public void Level_3_gives_Qi_or_HP_back_in_any_stance_only_with_an_enemy_about(string picks, string way)
    {
        var stick = way == "back" ? MoveInput.WalkBack : way == "forward" ? MoveInput.WalkForward : MoveInput.None;
        // A: one icon every 2 s.
        var d = InStance(picks + "A", stick);
        int qi = d.One.Qi;
        for (int i = 0; i < 120; i++) d.Step(None, None);
        Assert.Equal(qi + QiIcons.Tenths, d.One.Qi);
        // B: 2 HP a second, never past full.
        d = InStance(picks + "B", stick);
        d.One.TakeHit(3, 0);
        int hp = d.One.Hp;
        for (int i = 0; i < 60; i++) d.Step(None, None);
        Assert.Equal(hp + 2, d.One.Hp);
        for (int i = 0; i < 120; i++) d.Step(None, None);
        Assert.Equal(d.One.MaxHp, d.One.Hp);
        // Nobody about: nothing.
        d = InStance(picks + "A", stick);
        d.One.AtEase = true;
        qi = d.One.Qi;
        for (int i = 0; i < 120; i++) d.Step(None, None);
        Assert.Equal(qi, d.One.Qi);
    }

    [Fact]
    public void The_command_list_shows_the_stick_and_that_the_kick_blocks()
    {
        string Glyph(Slot s) => "△";
        var a = CommandList.Of(Leveled("A"), Crane);
        Assert.Contains(a, c => c.Text(Glyph) == "↓ + △, △" && c.Effects.Contains(CommandEffect.Guards));
        Assert.Contains(CommandList.Of(Leveled("B"), Crane), c => c.Text(Glyph) == "↑ + △, △");
    }

    // ---------------------------------------------------------------- Lv4: the 4th hits

    /// <summary>The default string to its 4th hit, on an enemy with <paramref name="poise"/>; stops the tick it lands.</summary>
    private static (Duel duel, HitEvent hit) FourthHit(string picks, int poise = 0, Loadout? enemy = null)
    {
        var d = InStance(picks, MoveInput.None, enemy: enemy);
        d.Two.CanLoseLock = true;
        if (poise > 0) d.Two.SetPoise(poise, 600);
        for (int i = 0; i < 200; i++)
            foreach (var h in d.Step(i % 2 == 0 ? P(Crane) : None, None))
                if (h.Technique.Id.StartsWith("hexing_quan_4") && h.Technique.Id != "hexing_quan_4" && h.Landed) return (d, h);
        throw new Xunit.Sdk.XunitException("the 4th hit never landed");
    }

    [Fact]
    public void The_two_4th_hits_are_as_Chan_asked()
    {
        Technique a = T("hexing_quan_4a"), b = T("hexing_quan_4b"), last = T("hexing_quan_4");
        Assert.Equal((HitHeight.High, HitHeight.Low), (a.Heights[0], b.Heights[0]));
        Assert.True(a.StartupFrames < b.StartupFrames);
        foreach (var t in new[] { a, b })
        {
            Assert.Equal(4, t.ChainNumber);
            Assert.True(t.Damage < last.Damage && t.StaminaCost < last.StaminaCost && t.StunOnSheet <= 10 && t.ReachCm > last.ReachCm);
        }
        Assert.True(a.QiGainPct < 100 && b.QiGainPct > 100);
        // Without the level the string ends at 3.
        Assert.False(Leveled("AAA").Book!.NextOf(last) is { } n && n.ReachCm > 0);
    }

    [Theory]
    [InlineData("AAAA", "hexing_quan_4a")]
    [InlineData("BBBB", "hexing_quan_4b")]
    public void The_4th_hit_follows_the_third_as_a_true_combo(string picks, string id)
    {
        var (d, hit) = FourthHit(picks);
        Assert.Equal(id, hit.Technique.Id);
        Assert.Equal(4, d.Two.ComboHitsTaken);
    }

    [Fact]
    public void The_eye_jab_takes_their_lock_for_3_seconds_even_through_hits()
    {
        var (d, hit) = FourthHit("AAAA");
        Assert.Equal(180, hit.Afflictions!.BlindFrames);
        Assert.True(d.Two.IsBlinded && !d.Two.IsLockedOn);
        // Hit again: still lost.
        d.Two.Relock();
        Assert.False(d.Two.IsLockedOn);
        // Step round to its side: it keeps looking where you were.
        var was = d.Two.Facing;
        int left = d.Two.BlindedFrames;
        for (int i = 0; i < left - 1; i++) d.Step(None, None, MoveInput.WalkRight, MoveInput.None);
        Assert.True(d.Two.IsBlinded);
        Assert.Equal(was, d.Two.Facing);
        Assert.NotEqual(0, d.One.Position.Z);
        // Then it finds you and turns round.
        for (int i = 0; i < 40; i++) d.Step(None, None);
        Assert.True(d.Two.IsLockedOn && !d.Two.IsBlinded);
        var to = d.One.Position - d.Two.Position;
        Assert.True(FloorPoint.Dot(d.Two.Facing, to) > 0.99 * d.Two.Facing.Length * to.Length);
    }

    [Fact]
    public void A_blinded_enemy_fights_on_the_way_it_faces()
    {
        var brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        var d = Fight("AAAA", apart: 110, enemy: Foe("luohan_quan_1"));
        d.Two.CanLoseLock = true;
        var brain = new Brain(brains.Find("novice")!, 7) { Active = true };
        bool attacked = false;
        for (int i = 0; i < 1200 && !attacked; i++)
        {
            d.Two.Blind(180);
            var facing = d.Two.Facing;
            var think = brain.Think(d, Side.Two);
            d.Step(None, think.Slots, MoveInput.None, think.Move);
            attacked = d.Two.State.IsInMove();
            Assert.Equal(facing, d.Two.Facing);
        }
        Assert.True(attacked, "it should still strike, blindly");
    }

    [Fact]
    public void Blinded_yourself_you_aim_with_the_stick()
    {
        var d = Fight("", apart: 300);
        d.One.Blind(180);
        var ahead = d.One.Facing;
        d.Step(None, None);
        Assert.Equal(ahead, d.One.Facing);
        d.Step(None, None, MoveInput.WalkRight, MoveInput.None);
        var side = d.One.Facing;
        Assert.True(Math.Abs(FloorPoint.Dot(side, d.Two.Position - d.One.Position)) < 0.05 * side.Length * (d.Two.Position - d.One.Position).Length);
        // The stick still means the same way on the screen the next tick: it doesn't spin round.
        for (int i = 0; i < 10; i++) d.Step(None, None, MoveInput.WalkRight, MoveInput.None);
        Assert.True(FloorPoint.Dot(side, d.One.Facing) > 0.9 * side.Length * d.One.Facing.Length);
        for (int i = 0; i < 220; i++) d.Step(None, None);
        Assert.True(d.One.IsLockedOn);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    public void The_groin_jab_drops_them_face_down_whatever_their_poise(int poise)
    {
        var (d, hit) = FourthHit("BBBB", poise);
        Assert.True(hit.KnockedDown && hit.FellForward && !hit.Swept);
        Assert.True(d.Two.IsKnockedDown && d.Two.FaceDown);
        // On its face, its head toward you, and 扫堂腿 reaches it there.
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        for (int i = 0; i < 40; i++) d.Step(None, None);
        Assert.True(d.Two.IsKnockedDown);
        Assert.Equal("front.down", sheet.PoseAt(d.Two).Name);
        Assert.Equal(90, sheet.PoseAt(d.Two).Pitch(Joint.Body));
    }

    [Fact]
    public void A_low_sweep_can_follow_the_groin_jab_on_the_floor()
    {
        var l = Leveled("BBBB");
        l.Assign(Fist, T("saotang_tui_1"));
        var d = new Duel(Rules, l, new Loadout(Book), 0, 110, FighterStats.FromRules(Rules), FighterStats.Enemy(1000, 1000, 1000, 100, 0));
        d.FavourOne(false);
        bool down = false, floor = false;
        for (int i = 0; i < 260 && !floor; i++)
        {
            down |= d.Two.IsKnockedDown;
            var press = down ? P(Fist) : P(Crane);
            // Once it's down, a step in if need be.
            foreach (var h in d.Step(i % 2 == 0 ? press : None, None, down ? MoveInput.WalkForward : MoveInput.None, MoveInput.None))
                floor |= h.DownHit && h.Technique.Id == "saotang_tui_1";
        }
        Assert.True(down && floor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void They_get_up_from_their_face_smoothly(bool rolls)
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var (d, _) = FourthHit("BBBB");
        var shown = new PoseTracker();
        Pose? last = null;
        for (int i = 0; i < 200 && (i < 5 || d.Two.State != FighterState.Idle); i++)
        {
            d.Step(None, None, MoveInput.None, rolls && i > 40 ? MoveInput.WalkBack : MoveInput.None);
            var pose = shown.Next(d.Two, sheet);
            if (last != null && d.Two.State != FighterState.Idle)
            {
                int turned = ((pose.Pitch(Joint.Body) - last.Pitch(Joint.Body)) % 360 + 540) % 360 - 180;
                Assert.True(Math.Abs(turned) <= 30, $"tick {i} {d.Two.State}: the body turns {turned} in one frame");
            }
            last = pose;
        }
        Assert.Equal(FighterState.Idle, d.Two.State);
    }

    [Fact]
    public void The_command_list_shows_the_4th_hits_and_what_they_do()
    {
        string Glyph(Slot s) => "△";
        Assert.Contains(CommandList.Of(Leveled("AAAA"), Crane), c => c.Text(Glyph) == "△, △, △, △, △" && c.Effects.Contains(CommandEffect.Blind));
        Assert.Contains(CommandList.Of(Leveled("BBBB"), Crane), c => c.Text(Glyph) == "△, △, △, △, △" && c.Effects.Contains(CommandEffect.FallForward));
    }

    /// <summary>Chan (2026-12-24): 1b's way in and its strike's way out should be smooth, no sudden changes. Only the strike snaps.</summary>
    [Fact]
    public void The_swift_stance_and_the_double_strikes_recovery_have_no_jumps()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var d = Fight("B", apart: 900);
        var shown = new PoseTracker();
        Pose? last = null;
        for (int t = 0, held = 0; t < 140; t++)
        {
            bool press = t == 0 || d.One.IsHoldingReady && ++held == 5;
            d.Step(press ? P(Crane) : None, None, t == 0 ? MoveInput.WalkForward : MoveInput.None, MoveInput.None);
            var pose = shown.Next(d.One, sheet);
            bool smooth = d.One.Technique?.Id == "hexing_quan_1b" || d.One.State == FighterState.Recovery;
            if (last != null && smooth)
                foreach (var j in new[] { Joint.Hips, Joint.Chest, Joint.LegR, Joint.KneeR, Joint.LegL, Joint.KneeL, Joint.ElbowR, Joint.ElbowL })
                    Assert.True(Math.Abs(pose.Pitch(j) - last.Pitch(j)) <= 30, $"tick {t} {d.One.Technique?.Id} {d.One.State}: {j} jumps {last.Pitch(j)} to {pose.Pitch(j)}");
            last = pose;
        }
    }

    /// <summary>Chan (2026-12-24): 1a's way into its stance was "too abrupt and too sudden": it snapped there in one frame.</summary>
    [Fact]
    public void The_guarding_stance_is_entered_without_a_snap()
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var t = T("hexing_quan_1a");
        var way = sheet.TimelineOf(t);
        Pose Shown(int frame) => way.At(frame, sheet.Stance);
        // (Not the knees: the game bends a standing leg's knee to put its foot on the floor, whatever the sheet says.)
        for (int f = 0; f <= t.StartupFrames; f++)
            foreach (var j in new[] { Joint.Hips, Joint.Chest, Joint.Head, Joint.LegR, Joint.LegL, Joint.ElbowR, Joint.ArmL, Joint.ElbowL })
                Assert.True(Math.Abs(Shown(f).Pitch(j) - Shown(f - 1).Pitch(j)) <= 15, $"frame {f}: {j} jumps {Shown(f - 1).Pitch(j)} to {Shown(f).Pitch(j)}");
    }

    [Theory]
    [InlineData("hexing_quan_1a")]
    [InlineData("hexing_quan_1b")]
    public void The_new_stances_never_freeze_on_the_way_and_hold_exactly(string id)
    {
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var d = Fight(id.EndsWith('a') ? "A" : "B");
        var stick = id.EndsWith('a') ? MoveInput.WalkBack : MoveInput.WalkForward;
        var shown = new PoseTracker();
        var poses = new List<Pose>();
        int set = T(id).StartupFrames + T(id).ActiveFrames;
        for (int t = 0; t < set + 60; t++)
        {
            d.Step(t == 0 ? P(Crane) : None, None, t == 0 ? stick : MoveInput.None, MoveInput.None);
            poses.Add(shown.Next(d.One, sheet));
        }
        for (int i = 1; i < T(id).StartupFrames - 1; i++) Assert.False(poses[i].SameAngles(poses[i - 1]), $"froze on frame {i}");
        for (int i = set; i < poses.Count; i++) Assert.True(poses[i].SameAngles(sheet.Find(id + ".strike")!), $"tick {i}: not in the stance");
    }
}
