using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan (2026-12-14): the medium enemy, 武僧, bigger. A fighter's body size (brains.csv size, <see cref="Fighter.SizePct"/>)
/// makes it a bigger copy of the same body with the same timing: its strikes reach further, its moves step and lunge further,
/// its walking steps are longer and slower (the same speed), and it takes more room. Quick steps, dashes and knockback stay.
/// </summary>
public class SizeTests
{
    private static readonly SlotInput None = SlotInput.None;
    private static readonly SlotInput Square = SlotInput.Press(Slot.Square);

    /// <summary>Startup 6, active 3, reach <paramref name="reach"/>, steps <paramref name="advance"/> cm in, lunges <paramref name="lunge"/>.</summary>
    private static Technique Strike(int reach = 100, int advance = 0, int lunge = 0) =>
        new("strike", "strike", Category.Waigong, Weight.Medium, false, 6, 3, 12, 0, 0, 0, 0, 5, true, 20, reach,
            advanceCm: advance, lungeCm: lunge);

    private static Rules RulesWith(int minDistance = 80, int stepDistance = 0, int stepFrames = 15, int stepPause = 9) =>
        RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("hp_max", "1000"),
            ("min_distance", minDistance.ToString()), ("start_distance", "300"), ("arena_width", "2000"), ("knockback_frames", "8"),
            ("walk_step_distance", stepDistance.ToString()), ("walk_step_frames", stepFrames.ToString()),
            ("walk_step_pause", stepPause.ToString()))).Rules!;

    private static Loadout Holding(Technique t)
    {
        var l = new Loadout(new TechniqueBook(new[] { t }));
        l.Assign(Slot.Square, t);
        return l;
    }

    /// <summary>One strikes at Two standing <paramref name="apart"/> cm off, One's body <paramref name="size"/>%: the hits that land.</summary>
    private static int HitsFrom(int apart, int size, Technique t)
    {
        var d = new Duel(RulesWith(), Holding(t), Holding(Strike()), 0, apart);
        d.One.SetSize(size);
        for (int i = 0; i < 12; i++) d.Step(i == 0 ? Square : None, None);
        return d.Hits.Count;
    }

    [Fact]
    public void A_fighter_is_your_size_unless_given_one_within_half_to_twice_it()
    {
        var f = new Fighter(Holding(Strike()));
        Assert.Equal(100, f.SizePct);
        Assert.Equal(37, f.Sized(37));
        f.SetSize(115);
        Assert.Equal(115, f.Sized(100));
        Assert.Equal(35, f.Sized(30)); // 34.5 rounds up
        Assert.Equal(-35, f.Sized(-30));
        Assert.Throws<ArgumentOutOfRangeException>(() => f.SetSize(Fighter.MinSizePct - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => f.SetSize(Fighter.MaxSizePct + 1));
    }

    [Fact]
    public void A_bigger_body_reaches_that_much_further()
    {
        // Reach 100: at 140 cm only a body 140% or more connects.
        Assert.Equal(0, HitsFrom(140, 100, Strike(reach: 100)));
        Assert.Equal(0, HitsFrom(140, 139, Strike(reach: 100)));
        Assert.Equal(1, HitsFrom(140, 140, Strike(reach: 100)));
        Assert.Equal(1, HitsFrom(115, 115, Strike(reach: 100)));
        Assert.Equal(0, HitsFrom(116, 115, Strike(reach: 100)));
    }

    [Fact]
    public void Its_step_in_and_lunge_carry_it_that_much_further()
    {
        var d = new Duel(RulesWith(), Holding(Strike(advance: 32, lunge: 20)), Holding(Strike()), 0, 600);
        d.One.SetSize(150);
        for (int i = 0; i < 12; i++) d.Step(i == 0 ? Square : None, None);
        Assert.Equal(48 + 30, d.One.XCm); // 32 and 20, half as much again
        Assert.Equal(48 + 30 + 150, d.One.FullReachCm(d.One.Loadout[Slot.Square]!));
    }

    [Fact]
    public void Its_walking_steps_are_longer_and_slower_at_the_same_speed()
    {
        const int distance = 44, frames = 15, pause = 9;
        int Walked(int size, int ticks, out int firstStepEnds)
        {
            var book = new TechniqueBook(new[] { Make.Move() });
            var d = new Duel(RulesWith(minDistance: 60, stepDistance: distance, stepFrames: frames, stepPause: pause),
                new Loadout(book), new Loadout(book), 0, 1200);
            d.One.SetSize(size);
            firstStepEnds = -1;
            for (int i = 0; i < ticks; i++)
            {
                d.Step(None, None, MoveInput.WalkForward, MoveInput.None);
                if (firstStepEnds < 0 && d.One.WalkStepPermille >= 1000) firstStepEnds = i;
            }
            return d.One.XCm;
        }
        // Two whole cycles each (step, follow and pause): the big body's are 120% as long and go 120% as far.
        int bigCycle = 2 * 18 + 11, yourCycle = 2 * frames + pause;
        int big = Walked(120, 2 * bigCycle, out int bigStep);
        int you = Walked(100, 2 * yourCycle, out int yourStep);
        Assert.InRange(big, 2 * 53 - 2, 2 * 53 + 2); // two steps of 44 cm, 120% each
        Assert.InRange(you, 2 * distance - 2, 2 * distance + 2);
        Assert.InRange(big / (double)(2 * bigCycle), 0.98 * you / (2.0 * yourCycle), 1.02 * you / (2.0 * yourCycle)); // the same speed
        Assert.True(bigStep > yourStep, $"its step and follow end later ({bigStep} against your {yourStep})");
    }

    [Fact]
    public void A_bigger_body_keeps_more_room_the_two_sizes_averaged()
    {
        var d = new Duel(RulesWith(minDistance: 80), Holding(Strike()), Holding(Strike()), 0, 300);
        Assert.Equal(80, d.MinApartCm);
        d.Two.SetSize(150);
        Assert.Equal(100, d.MinApartCm);
        // Walked into it, you stop that far off.
        d.Two.Position = FloorPoint.FromCm(150, 0);
        for (int i = 0; i < 200; i++) d.Step(None, None, MoveInput.WalkForward, MoveInput.None);
        Assert.InRange(d.Two.XCm - d.One.XCm, 99, 101);
    }

    [Fact]
    public void A_grab_holds_a_bigger_body_further_off_the_two_sizes_averaged()
    {
        var rules = RulesCsv.Parse(string.Join("\n", File.ReadAllLines(GameDataTests.SheetPath("rules.csv"))
            .Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
        var book = new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
        var grab = book.Find("qinna_shou")!; // hold_distance 110
        int HeldApart(int theirSize)
        {
            var mine = new Loadout(book);
            mine.Assign(Slot.R2, grab);
            var d = new Duel(rules, mine, new Loadout(book), 0, 100);
            d.Two.SetSize(theirSize);
            int caught = -1;
            for (int t = 0; t < 60; t++)
            {
                var events = d.Step(t == 0 ? SlotInput.Press(Slot.R2) : None, None);
                if (caught < 0 && events.Any(e => e.Grab == GrabPhase.Caught)) caught = t;
                // the pull has slid (knockback_frames, 8) and the drag hasn't started (drag_from, 21)
                if (caught >= 0 && t == caught + 12) return d.DistanceCm;
            }
            return -1;
        }
        Assert.InRange(HeldApart(100), 109, 111);
        Assert.InRange(HeldApart(150), 137, 139); // 110 at (100 + 150) / 2 = 125%
    }

    [Fact]
    public void The_brain_sheet_gives_each_brain_a_size_your_size_when_left_empty()
    {
        const string header = "id,name,reaction,think_every,aggression,punish,chain,parry,perfect,step,circle,rest_below,heavy,guess,size,note\n";
        var r = BrainCsv.Parse(header + "big,Big,18,20,50,60,80,40,35,20,50,25,25,15,115,note\nsame,Same,18,20,50,60,80,40,35,20,50,25,25,15,,note\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(115, r.Sheet!.Find("big")!.Size);
        Assert.Equal(100, r.Sheet.Find("same")!.Size);
        var bad = BrainCsv.Parse(header + "x,X,18,20,50,60,80,40,35,20,50,25,25,15,250,note\n");
        Assert.False(bad.Ok);
        Assert.Contains(bad.Errors, e => e.Contains("size"));
    }

    [Fact]
    public void In_the_real_sheet_the_monk_is_bigger_than_you_and_the_novice_and_master_are_your_size()
    {
        var sheet = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        Assert.True(sheet.Find("monk")!.Size > 100);
        Assert.Equal(100, sheet.Find("novice")!.Size);
        Assert.Equal(100, sheet.Find("master")!.Size); // the mini boss and boss's brain: as they were (Chan)
    }

    [Fact]
    public void A_brain_gives_its_fighter_its_size_and_judges_its_reach_by_it()
    {
        var style = new BrainStyle("big", "big", 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, size: 120);
        var d = new Duel(RulesWith(), Holding(Strike(reach: 100, advance: 20)), Holding(Strike(reach: 100, advance: 20)), 0, 300);
        new Brain(style, 1).SetUpSize(d.Two);
        Assert.Equal(120, d.Two.SizePct);
        Assert.Equal(144, d.Two.FullReachCm(d.Two.Loadout[Slot.Square]!));
        Assert.Equal(144, Brain.LongestReach(d.Two));
        Assert.Equal(120, Brain.LongestReach(d.One));
        Assert.Equal(144 - Brain.EngageMarginCm, Brain.EngageDistance(d.Two));
        Assert.Equal(144, Brain.PressReach(d.Two.Loadout[Slot.Square]!, null, 0, d.Two.SizePct));
    }

    [Fact]
    public void A_big_brain_attacks_from_its_own_longer_reach()
    {
        // It goes in and presses the moment you're in its reach: at 120% from 120 cm, not 100.
        var style = new BrainStyle("big", "big", 0, 1, 100, 0, 0, 0, 0, 0, 0, 0, 0, size: 120);
        var d = new Duel(RulesWith(), Holding(Strike()), Holding(Strike()), 0, 300);
        var brain = new Brain(style, 1) { Active = true };
        brain.SetUpSize(d.Two);
        int pressedAt = -1;
        for (int i = 0; i < 300 && pressedAt < 0; i++)
        {
            var b = brain.Think(d, Side.Two);
            if (b.Slots.IsPressed(Slot.Square)) pressedAt = d.DistanceCm;
            d.Step(None, b.Slots, MoveInput.None, b.Move);
        }
        Assert.InRange(pressedAt, 101, 120);
    }
}
