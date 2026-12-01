using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 纵云梯 under control (Chan: "it always jumps the same height and the same distance"): hold the button for the full height,
/// let go sooner for a lower jump that lands sooner; it only travels while the stick is held, the way it was first held.
/// </summary>
public class JumpControlTests
{
    private static readonly Rules Rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly Technique Jump = Book.Find("zongyun_ti")!;

    private static Loadout Jumper()
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Cross, Jump);
        return l;
    }

    /// <summary>One at -300 jumps on tick 0, the button held on ticks before <paramref name="holdUntil"/> (the press is tick 0).</summary>
    private sealed class Leap
    {
        public readonly Duel Duel = new(Rules, Jumper(), new Loadout(Book), -300, 300);
        public readonly List<int> Heights = new();
        public int TotalTicks;
        public int LandedOnFrame = -1;

        public Leap(int holdUntil, Func<int, MoveInput>? stick = null, Func<int, bool>? held = null)
        {
            var d = Duel;
            for (int tick = 0; tick < 200; tick++)
            {
                bool down = held?.Invoke(tick) ?? tick < holdUntil;
                var slots = tick == 0 ? SlotInput.Press(Slot.Cross) : down ? SlotInput.Hold(Slot.Cross) : SlotInput.None;
                bool airBefore = tick > 0 && d.One.IsAirborne;
                // The stick only while it flies: once down, a held stick would walk.
                var move = tick == 0 || d.One.IsAirborne ? stick?.Invoke(tick) ?? MoveInput.None : MoveInput.None;
                d.Step(slots, SlotInput.None, move, MoveInput.None);
                if (d.One.IsAirborne) Heights.Add(d.HeightCm(d.One));
                if (airBefore && LandedOnFrame < 0 && d.HeightCm(d.One) == 0) LandedOnFrame = d.One.MoveFrame;
                if (!d.One.State.IsInMove()) { TotalTicks = tick; break; }
            }
        }

        /// <summary>Frames with the feet off the floor.</summary>
        public int AirFrames => Heights.Count(h => h > 0);
        public int Top => Heights.Max();
    }

    [Fact]
    public void Held_to_the_top_it_rises_to_jump_height_and_flies_its_whole_jump()
    {
        var full = new Leap(int.MaxValue);
        Assert.InRange(full.Top, Rules.JumpHeight - 5, Rules.JumpHeight);
        Assert.Equal(Jump.DashFrames - 1, full.AirFrames);
        Assert.Equal(Jump.TotalFrames, full.TotalTicks);
        // Holding it just to the top (half its time in the air) is the same jump.
        Assert.Equal(full.Heights, new Leap(Jump.DashFrames / 2).Heights);
    }

    [Fact]
    public void A_tap_is_a_hop_about_a_metre_high_that_lands_in_about_a_quarter_second()
    {
        var hop = new Leap(1);
        Assert.InRange(hop.Top, 90, 110);
        Assert.True(hop.Top < Rules.StrikeTop, "a hop never gets above the strikes");
        Assert.InRange(hop.AirFrames, 13, 17);
        // It lands on the jump's own landing frame (its landing pose), then plays the jump's recovery.
        Assert.Equal(Jump.DashFrames - 1, hop.LandedOnFrame);
        Assert.True(hop.TotalTicks <= Jump.TotalFrames - 12, $"done after {hop.TotalTicks} ticks");
    }

    [Fact]
    public void The_longer_the_button_is_held_the_higher_and_longer_it_flies()
    {
        var leaps = new[] { 1, 3, 6, 10, 15 }.Select(h => new Leap(h)).ToList();
        for (int i = 1; i < leaps.Count; i++)
        {
            Assert.True(leaps[i].Top > leaps[i - 1].Top, $"tops {string.Join(" ", leaps.Select(l => l.Top))}");
            Assert.True(leaps[i].AirFrames >= leaps[i - 1].AirFrames, $"air {string.Join(" ", leaps.Select(l => l.AirFrames))}");
        }
        // Let go a little way up, it still clears the strikes for a moment.
        Assert.Contains(new Leap(6).Heights, h => h >= Rules.StrikeTop);
    }

    [Fact]
    public void Pressing_the_button_again_in_the_air_doesnt_lift_it_again()
    {
        var once = new Leap(3);
        var again = new Leap(0, held: t => t < 3 || t >= 6);
        Assert.Equal(once.Heights, again.Heights);
    }

    [Fact]
    public void Held_straight_up_with_no_direction_it_lands_where_it_took_off()
    {
        var up = new Leap(int.MaxValue);
        Assert.Equal(-300, up.Duel.One.XCm);
        Assert.Equal(0, up.Duel.One.ZCm);
    }

    [Fact]
    public void It_only_travels_while_the_stick_is_held()
    {
        // Held all the way: its whole 300 cm, as before.
        var all = new Leap(int.MaxValue, _ => MoveInput.WalkForward);
        Assert.Equal(-300 + Jump.DashCm, all.Duel.One.XCm);
        // Let go half way through: half the distance, then it drops straight down.
        int half = Jump.DashFrames / 2;
        var part = new Leap(int.MaxValue, t => t < half ? MoveInput.WalkForward : MoveInput.None);
        Assert.Equal(-300 + Jump.DashCm * half / Jump.DashFrames, part.Duel.One.XCm);
        // Straight up first, then pushed forward from frame 10: it goes from there on.
        var late = new Leap(int.MaxValue, t => t >= 10 ? MoveInput.WalkForward : MoveInput.None);
        Assert.Equal(-300 + Jump.DashCm * (Jump.DashFrames - 10) / Jump.DashFrames, late.Duel.One.XCm);
    }

    [Fact]
    public void A_hop_with_the_stick_held_covers_less_ground_than_the_full_jump()
    {
        var hop = new Leap(1, _ => MoveInput.WalkForward);
        int went = hop.Duel.One.XCm + 300;
        Assert.InRange(went, 100, 200);
    }

    [Fact]
    public void Its_way_is_set_by_the_first_direction_held_and_stays()
    {
        // Took off to the right; pushing forward afterwards only keeps it going right.
        var leap = new Leap(int.MaxValue, t => t == 0 ? MoveInput.WalkRight : MoveInput.WalkForward);
        Assert.Equal(-300, leap.Duel.One.XCm);
        Assert.InRange(System.Math.Abs(leap.Duel.One.ZCm), Jump.DashCm - 2, Jump.DashCm + 2);
    }

    [Fact]
    public void A_hop_holds_the_flying_pose_in_the_air_and_lands_on_the_landing_pose()
    {
        var sheet = Shaolin36.Core.Poses.PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var d = new Duel(Rules, Jumper(), new Loadout(Book), -300, 300);
        Shaolin36.Core.Poses.Pose? flying = null;
        var landing = sheet.MovePose(Jump, Jump.DashFrames - 1);
        bool landed = false;
        d.Step(SlotInput.Press(Slot.Cross), SlotInput.None);
        while (d.One.State.IsInMove() && !landed)
        {
            var pose = sheet.PoseAt(d.One);
            if (d.HeightCm(d.One) > 0)
            {
                flying ??= pose;
                Assert.True(pose.SameAngles(flying), $"frame {d.One.MoveFrame}: moves in the air");
            }
            else { landed = true; Assert.True(pose.SameAngles(landing), "lands on the landing pose"); }
            d.Step(SlotInput.None, SlotInput.None);
        }
        Assert.True(landed);
    }

    [Fact]
    public void An_opponent_dodging_with_its_jump_holds_it_for_the_whole_leap()
    {
        // Its dodge is a 纵云梯 to the side; it keeps the button and the stick held, so it flies the whole jump as before.
        var style = new BrainStyle("test", "test", 0, 10, 0, 0, 0, 0, 0, 100, 0, 0, 0);
        var mine = new Loadout(Book);
        mine.Assign(Slot.Square, Book.Find("luohan_quan_1")!);
        var d = new Duel(Rules, mine, Jumper(), 0, 110);
        var brain = new Brain(style, 3);
        int top = 0, from = int.MinValue;
        int strikeAt = Rules.OpponentReady + 10; // once it is ready
        for (int i = 0; i < strikeAt + 60 && !d.IsOver; i++)
        {
            var b = brain.Think(d, Side.Two);
            d.Step(i == strikeAt ? SlotInput.Press(Slot.Square) : SlotInput.None, b.Slots, MoveInput.None, b.Move);
            if (d.Two.IsAirborne && from == int.MinValue) from = d.Two.ZCm;
            top = System.Math.Max(top, d.HeightCm(d.Two));
        }
        Assert.True(from != int.MinValue, "it jumped");
        Assert.InRange(top, Rules.JumpHeight - 5, Rules.JumpHeight);
        Assert.InRange(System.Math.Abs(d.Two.ZCm), Jump.DashCm - 20, Jump.DashCm + 2);
    }

    [Fact]
    public void Jump_cut_gravity_100_means_letting_go_changes_nothing()
    {
        for (int p = 1; p < 30; p++)
            Assert.Equal(Duel.JumpHeightCm(240, 300, 30, p, -1), Duel.JumpHeightCm(240, 100, 30, p, 2));
        Assert.Equal(300, Rules.JumpCutGravityPct);
    }
}
