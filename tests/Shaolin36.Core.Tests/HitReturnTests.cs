using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;
using Xunit.Abstractions;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan (2026-12-24, look only): after a hit the arms ease back into the stance (rules.csv hit_return_frames) instead of snapping,
/// while the fighter is already free to walk, step or strike; and a broken stun gauge goes from the hit's own reaction
/// straight into the head shake, with no second hit pose in between.
/// </summary>
public class HitReturnTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly PoseSheet Sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
    private static readonly Joint[] Upper = { Joint.Hips, Joint.Chest, Joint.Head, Joint.ArmL, Joint.ElbowL, Joint.ArmR, Joint.ElbowR };
    private static readonly Joint[] Arms = { Joint.ArmL, Joint.ElbowL, Joint.ArmR, Joint.ElbowR };

    private readonly ITestOutputHelper _out;

    public HitReturnTests(ITestOutputHelper output) => _out = output;

    private static int Apart(Pose a, Pose b, Joint[] joints) =>
        joints.Max(j => Math.Max(Math.Abs(a.Pitch(j) - b.Pitch(j)), Math.Max(Math.Abs(a.Yaw(j) - b.Yaw(j)), Math.Abs(a.Roll(j) - b.Roll(j)))));

    private static Duel Fight(string strike, int stun = 10000, int poise = 0)
    {
        var mine = new Loadout(Book);
        mine.Assign(Slot.Triangle, Book.Find(strike)!);
        var theirs = new Loadout(Book);
        theirs.Assign(Slot.Triangle, Book.Find("luohan_quan_1")!);
        var d = new Duel(Rules, mine, theirs, 0, 100, FighterStats.FromRules(Rules, 100), FighterStats.Enemy(5000, 5000, stun, 100, 0));
        d.Two.SetPoise(poise, Rules.PoiseRefillFrames);
        return d;
    }

    private static PoseTracker Tracker(int? back = null) => new() { HitReturnFrames = back ?? Rules.HitReturnFrames, RunStrideCm = Rules.RunStride };

    /// <summary>One strikes; steps until Two's hitstun is over.</summary>
    private static void HitAndFree(Duel d, PoseTracker t)
    {
        bool hit = false;
        for (int i = 0; i < 300; i++)
        {
            d.Step(i == 0 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, SlotInput.None);
            t.Next(d.Two, Sheet);
            hit |= d.Two.State == FighterState.Hitstun;
            if (hit && d.Two.State != FighterState.Hitstun) return;
        }
        throw new InvalidOperationException("no hit");
    }

    [Theory]
    [InlineData("luohan_quan_1", 0)]
    [InlineData("tiesha_zhang", 0)]
    [InlineData("huxing_quan_1", 0)]
    [InlineData("tiesha_zhang", 2)] // a stumble: one pose held to the end of the hitstun
    public void The_arms_ease_back_into_the_stance_after_the_hitstun(string strike, int poise)
    {
        var d = Fight(strike, poise: poise);
        var t = Tracker();
        HitAndFree(d, t);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.True(Apart(t.Last!, Sheet.Stance, Arms) > 5, "still on the way back when free");
        int most = 0, frames = 0;
        while (t.Returning)
        {
            var before = t.Last!;
            d.Step(SlotInput.None, SlotInput.None);
            t.Next(d.Two, Sheet);
            most = Math.Max(most, Apart(before, t.Last!, Arms));
            Assert.True(++frames <= Rules.HitReturnFrames);
        }
        _out.WriteLine($"{strike}/{poise}: {frames} frames, {most} degrees a frame at most");
        Assert.Equal(0, Apart(t.Last!, Sheet.Stance, Arms));
        Assert.True(most <= 10, $"{most} degrees in a frame");
    }

    [Fact]
    public void Walking_off_early_the_legs_walk_while_the_arms_finish()
    {
        var d = Fight("tiesha_zhang");
        var t = Tracker();
        HitAndFree(d, t);
        int x = d.Two.XCm;
        bool legsWalked = false;
        for (int i = 0; i < Rules.HitReturnFrames - 4; i++)
        {
            var before = t.Last!;
            d.Step(SlotInput.None, SlotInput.None, MoveInput.None, MoveInput.WalkBack);
            t.Next(d.Two, Sheet);
            Assert.True(Apart(before, t.Last!, Arms) <= 10, "the arms snapped");
            legsWalked |= t.WalkIn == PoseTracker.WalkEaseFrames && t.Returning;
        }
        Assert.NotEqual(x, d.Two.XCm); // free: it really walks
        Assert.True(legsWalked);
    }

    [Fact]
    public void A_strike_on_the_way_back_starts_at_once()
    {
        var d = Fight("tiesha_zhang");
        var t = Tracker();
        HitAndFree(d, t);
        d.Step(SlotInput.None, SlotInput.Press(Slot.Triangle));
        t.Next(d.Two, Sheet);
        Assert.Equal(FighterState.Startup, d.Two.State);
        Assert.False(t.Returning);
        while (d.Two.State == FighterState.Startup)
        {
            d.Step(SlotInput.None, SlotInput.None);
            t.Next(d.Two, Sheet);
        }
        Assert.Equal(0, Apart(t.Last!, Sheet.StrikeOf(d.Two.Technique!), Upper));
    }

    [Theory]
    [InlineData("luohan_quan_1", 0)]
    [InlineData("tiesha_zhang", 0)]
    [InlineData("tiesha_zhang", 2)]
    [InlineData("luohan_quan_1", 3)] // poise left: it flinches from the hit that breaks the gauge all the same
    public void A_broken_stun_gauge_goes_from_the_hit_into_the_head_shake_with_no_other_hit_pose(string strike, int poise)
    {
        var d = Fight(strike, stun: 1, poise: poise);
        var t = Tracker();
        for (int blow = 0; blow < 2; blow++) // the blow that breaks it, then one on the dizzy enemy
        {
            int from = d.Hits.Count, since = -1, most = 0;
            for (int i = 0; i < 90; i++)
            {
                var before = t.Last;
                d.Step(i == 0 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, SlotInput.None);
                t.Next(d.Two, Sheet);
                if (d.Hits.Count > from && since < 0) { since = 0; continue; } // the hit's own snap
                if (since < 0) continue;
                since++;
                most = Math.Max(most, Apart(before!, t.Last!, Upper));
                if (since == 65) break;
            }
            _out.WriteLine($"{strike}/{poise} blow {blow}: {most} degrees a frame at most");
            Assert.True(d.Two.IsStunDizzy);
            Assert.Equal(FighterState.Dizzy, d.Two.State);
            Assert.True(most <= 14, $"blow {blow}: a jump of {most} degrees after the hit");
        }
    }

    [Fact]
    public void Pushed_back_into_a_dizzy_the_guard_never_comes_up_again()
    {
        var d = Fight("luohan_quan_4", stun: 1);
        var t = Tracker();
        // (The blow that breaks the gauge has its own reel, Chan 2026-12-26: this is the next one, on the dizzy enemy.)
        for (int blow = 1; blow <= 2; blow++)
        {
            while (d.Hits.Count < blow)
            {
                Assert.True(d.Tick < 400);
                bool near = d.DistanceCm <= 100;
                d.Step(near && d.One.CanAct ? SlotInput.Press(Slot.Triangle) : SlotInput.None, SlotInput.None,
                    near ? MoveInput.None : MoveInput.WalkForward, MoveInput.None);
                t.Next(d.Two, Sheet);
            }
        }
        Assert.True(d.Two.LastHitPushedBack);
        Assert.Equal(-1, d.Two.StunBreakFrame);
        static int Guard(Pose p) => p.Pitch(Joint.ArmL); // the guard's arm (the right hand goes to the brow)
        int arm = Guard(t.Last!), hangs = Guard(Sheet.Find("dizzy@25")!);
        for (int i = 0; i < 70 && d.Two.DizzyFramesLeft > 1; i++)
        {
            d.Step(SlotInput.None, SlotInput.None);
            int now = Guard(t.Next(d.Two, Sheet));
            // It may swing back to where it hangs while dizzy; raising the guard again would go well past that.
            Assert.True(now <= Math.Max(arm, hangs) + 3, $"frame {i}: the arms lift again, {arm} to {now}");
            arm = Math.Min(arm, now);
        }
        Assert.Equal(FighterState.Dizzy, d.Two.State);
    }

    [Fact]
    public void The_blow_that_breaks_the_stun_gauge_folds_it_over_with_the_arms_flung_out_then_a_hand_goes_to_the_brow()
    {
        var d = Fight("luohan_quan_1", stun: 1);
        var t = Tracker();
        int most = 0, bow = 0, brow = -1;
        for (int i = 0; i < 100; i++)
        {
            d.Step(i == 0 ? SlotInput.Press(Slot.Triangle) : SlotInput.None, SlotInput.None);
            var p = t.Next(d.Two, Sheet);
            int since = d.Two.StunBreakFrame;
            if (since < 0) continue;
            most = Math.Max(most, Math.Min(p.Pitch(Joint.ArmR), p.Pitch(Joint.ArmL)));
            bow = Math.Max(bow, p.Pitch(Joint.Hips) + p.Pitch(Joint.Chest));
            if (brow < 0 && p.Hand(Joint.HandR).ShareOf("brow") == 1000) brow = since;
        }
        Assert.True(most >= 100, $"both arms out in front, past level: {most}");
        Assert.True(bow >= 70, $"folded over: {bow}");
        Assert.InRange(brow, PoseSheet.StunBreakFrames - 2, PoseSheet.StunBreakFrames);
        Assert.Equal(FighterState.Dizzy, d.Two.State);
    }

    [Fact]
    public void The_stun_break_never_stands_still_through_its_slowdown()
    {
        // Chan (2026-12-26): "instead of a freeze pose it should be a slowed down motion".
        var from = Sheet.Stance;
        int slow = Shaolin36.Core.Feel.FeelCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("feel.csv"))).Sheet![Shaolin36.Core.Feel.FeelEvent.StunBreak].SlowFrames;
        for (int i = 1; i <= slow; i++)
            Assert.True(Apart(Sheet.StunBreak(from, i - 1, false), Sheet.StunBreak(from, i, false), Upper) > 0, $"still on frame {i}");
    }
}
