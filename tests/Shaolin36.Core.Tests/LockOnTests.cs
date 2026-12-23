using System.IO;
using System.Linq;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan: jumping over the opponent with 纵云梯 makes them lose you. They keep going the way they were moving or attacking for their
/// reaction time, then notice and turn round to you gradually (novice 1 s, monk 0.75 s, master 0.5 s), backing away to keep their
/// distance as they turn: not frozen standing still, not snapping round. Getting hit or knocked down finds you at once.
/// </summary>
public class LockOnTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        GameDataTests.SteadyWalkRuleLines().Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly BrainSheet Brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;

    private static Loadout Set()
    {
        var l = new Loadout(Book);
        l.Assign(Slot.Square, T("huxing_quan_1"));
        l.Assign(Slot.Cross, T("zongyun_ti"));
        l.Assign(Slot.L1, T("timed_parry"));
        return l;
    }

    /// <summary>
    /// One jumps over Two from 150 cm (the button and the stick held forward all the way: the whole jump); Two can lose its lock,
    /// notices <paramref name="relock"/> frames after it lands and turns round at <paramref name="turn"/> frames per half turn.
    /// </summary>
    private static Duel Jumped(int relock, MoveInput twoMove, bool canLose = true, int turn = 0)
    {
        var d = new Duel(Rules, Set(), Set(), 0, 150);
        d.Two.CanLoseLock = canLose;
        d.Two.RelockFrames = relock;
        d.Two.JumpTurnFrames = turn;
        d.Step(SlotInput.Press(Slot.Cross), SlotInput.None, MoveInput.WalkForward, MoveInput.None);
        while (d.One.IsAirborne) d.Step(SlotInput.Hold(Slot.Cross), SlotInput.None, MoveInput.WalkForward, twoMove);
        return d;
    }

    /// <summary>How squarely Two faces One: 1 straight at them, -1 straight away.</summary>
    private static double TwoFacesOne(Duel d) =>
        FloorPoint.Dot(d.Two.Facing, d.One.Position - d.Two.Position) / (d.Two.Facing.Length * (d.One.Position - d.Two.Position).Length);

    [Fact]
    public void Landing_behind_a_fighter_that_can_lose_its_lock_leaves_it_facing_the_wrong_way()
    {
        var d = Jumped(90, MoveInput.None);
        Assert.True(d.One.XCm > d.Two.XCm, "landed behind");
        Assert.False(d.Two.IsLockedOn);
        Assert.True(TwoFacesOne(d) < -0.9, "still facing where One took off");
    }

    [Fact]
    public void The_player_never_loses_its_lock_and_turns_at_once_as_before()
    {
        var d = Jumped(90, MoveInput.None, canLose: false);
        d.Step(SlotInput.None, SlotInput.None);
        Assert.True(d.Two.IsLockedOn);
        Assert.True(TwoFacesOne(d) > 0.99);
    }

    [Fact]
    public void A_fighter_that_holds_its_facing_stands_still_while_you_circle_it_and_only_gets_up_when_knocked_down()
    {
        var d = new Duel(Rules, Set(), Set(), 0, 150);
        d.Two.HoldsFacing = true;
        var (at, facing) = (d.Two.Position, d.Two.Facing);
        for (int i = 0; i < 100; i++) d.Step(SlotInput.None, SlotInput.None, MoveInput.WalkRight, MoveInput.None);
        Assert.Equal((at.X, at.Z, facing.X, facing.Z), (d.Two.Position.X, d.Two.Position.Z, d.Two.Facing.X, d.Two.Facing.Z));
        Assert.True(TwoFacesOne(d) < 0, "walked round behind it");

        d.Two.KnockDown();
        for (int i = 0; i < 400 && d.Two.State != FighterState.Idle; i++) d.Step(SlotInput.None, SlotInput.None);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.Equal((facing.X, facing.Z), (d.Two.Facing.X, d.Two.Facing.Z));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_notices_after_its_relock_time_whatever_it_does_then_turns_round_slowly(bool walking)
    {
        const int relock = 30;
        var move = walking ? MoveInput.WalkForward : MoveInput.None;
        var d = Jumped(relock, move, turn: 45);
        int lost = 0;
        while (!d.Two.IsLockedOn) { d.Step(SlotInput.None, SlotInput.None, MoveInput.None, move); lost++; Assert.True(lost < 200); }
        Assert.Equal(relock, lost);
        Assert.True(d.Two.IsTurning);
        Assert.True(d.Two.IsTurningFromJump);
    }

    [Fact]
    public void Walking_on_while_it_hasnt_noticed_carries_it_away_the_way_it_was_going()
    {
        var d = Jumped(60, MoveInput.WalkForward);
        int x = d.Two.XCm;
        for (int i = 0; i < 50; i++) d.Step(SlotInput.None, SlotInput.None, MoveInput.None, MoveInput.WalkForward);
        Assert.False(d.Two.IsLockedOn);
        Assert.True(d.Two.XCm < x - 100, $"walked on away from One: {x} -> {d.Two.XCm}");
        Assert.True(TwoFacesOne(d) < -0.9);
    }

    [Fact]
    public void Attacking_before_it_notices_goes_the_way_it_faces_and_whiffs()
    {
        var d = Jumped(600, MoveInput.None);
        var strike = T("huxing_quan_1");
        // Its 虎形拳 leaps off the way it faces, away from One, and the hit whiffs.
        var hits = d.Step(SlotInput.None, SlotInput.Press(Slot.Square)).ToList();
        for (int i = 0; i < strike.TotalFrames - 1; i++) hits.AddRange(d.Step(SlotInput.None, SlotInput.None));
        Assert.Empty(hits);
        Assert.False(d.Two.IsLockedOn);
        Assert.True(TwoFacesOne(d) < -0.9);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(0)] // none of its own: the rules' relock_turn_frames
    public void Noticing_by_itself_it_turns_round_over_its_jump_turn_frames_per_half_turn(int turn)
    {
        int expect = turn > 0 ? turn : Rules.RelockTurnFrames;
        var d = Jumped(0, MoveInput.None, turn: turn);
        int turning = 0;
        while (!d.Two.IsLockedOn || d.Two.IsTurning) { d.Step(SlotInput.None, SlotInput.None); turning++; Assert.True(turning < 200); }
        Assert.InRange(turning, expect - 2, expect + 2);
        Assert.True(TwoFacesOne(d) > 0.99);
    }

    [Fact]
    public void Half_way_through_the_turn_it_faces_side_on()
    {
        const int turn = 45;
        var d = Jumped(0, MoveInput.None, turn: turn);
        d.Step(SlotInput.None, SlotInput.None);
        Assert.True(d.Two.IsTurning);
        for (int i = 0; i < turn / 2; i++) d.Step(SlotInput.None, SlotInput.None);
        Assert.InRange(TwoFacesOne(d), -0.35, 0.35);
    }

    [Fact]
    public void A_relock_of_zero_notices_the_next_frame_even_walking()
    {
        var d = Jumped(0, MoveInput.WalkForward);
        Assert.False(d.Two.IsLockedOn);
        d.Step(SlotInput.None, SlotInput.None, MoveInput.None, MoveInput.WalkForward);
        Assert.True(d.Two.IsLockedOn);
    }

    [Fact]
    public void Walking_back_while_it_turns_round_backs_away_from_you_not_the_way_it_faces()
    {
        var d = Jumped(0, MoveInput.None, turn: 60);
        d.Step(SlotInput.None, SlotInput.None);
        Assert.True(d.Two.IsTurning);
        int before = d.DistanceCm;
        for (int i = 0; i < 30; i++) d.Step(SlotInput.None, SlotInput.None, MoveInput.None, MoveInput.WalkBack);
        Assert.True(d.Two.IsTurning);
        // Facing away from One at first, a back walk relative to its facing would have walked it into One.
        Assert.True(d.DistanceCm > before + 80, $"{before} -> {d.DistanceCm}");
    }

    [Fact]
    public void Getting_hit_locks_it_back_on_at_once()
    {
        var d = Jumped(600, MoveInput.None);
        while (d.One.State != FighterState.Idle) d.Step(SlotInput.None, SlotInput.None);
        Assert.False(d.Two.IsLockedOn);
        var strike = T("huxing_quan_1");
        var hits = d.Step(SlotInput.Press(Slot.Square), SlotInput.None).ToList();
        for (int i = 0; i < strike.StartupFrames + strike.ActiveFrames && !hits.Any(h => h.Landed); i++)
            hits.AddRange(d.Step(SlotInput.None, SlotInput.None));
        Assert.Contains(hits, h => h.Landed && h.Attacker == Side.One);
        Assert.True(d.Two.IsLockedOn);
        Assert.False(d.Two.IsTurningFromJump, "hit, it turns at the usual speed");
    }

    [Fact]
    public void Getting_hit_in_its_slow_turn_turns_it_the_rest_of_the_way_at_the_usual_speed()
    {
        var d = Jumped(0, MoveInput.None, turn: 120);
        d.Step(SlotInput.None, SlotInput.None);
        Assert.True(d.Two.IsTurningFromJump);
        while (d.One.State != FighterState.Idle) d.Step(SlotInput.None, SlotInput.None);
        var strike = T("huxing_quan_1");
        var hits = d.Step(SlotInput.Press(Slot.Square), SlotInput.None).ToList();
        for (int i = 0; i < strike.StartupFrames + strike.ActiveFrames && !hits.Any(h => h.Landed); i++)
            hits.AddRange(d.Step(SlotInput.None, SlotInput.None));
        Assert.Contains(hits, h => h.Landed && h.Attacker == Side.One);
        Assert.False(d.Two.IsTurningFromJump);
    }

    [Fact]
    public void The_brain_sheet_turns_the_novice_round_in_1_s_the_monk_in_0_75_s_and_the_master_in_0_5_s()
    {
        Assert.Equal(60, Brains.Find("novice")!.Relock);
        Assert.Equal(45, Brains.Find("monk")!.Relock);
        Assert.Equal(30, Brains.Find("master")!.Relock);
    }

    [Theory]
    [InlineData("novice")]
    [InlineData("monk")]
    [InlineData("master")]
    public void A_brain_that_loses_you_notices_in_its_reaction_time_then_backs_away_as_it_turns_round(string id)
    {
        var style = Brains.Find(id)!;
        var d = new Duel(Rules, Set(), Set(), 0, 150);
        var brain = new Brain(style, 7) { Active = true };
        brain.SetUpLockOn(d.Two);
        Assert.True(d.Two.CanLoseLock);
        bool lost = false;
        int landed = -1, found = -1, faced = -1, freeTurning = 0, stoodStill = 0, distFound = 0, distFaced = 0;
        while (d.Tick < 600 && !d.IsOver && faced < 0)
        {
            var b = brain.Think(d, Side.Two);
            bool jumping = d.Tick == 0 || d.One.IsAirborne;
            var at = d.Two.Position;
            bool free = d.Two.IsTurning && d.Two.State == FighterState.Idle;
            d.Step(d.Tick == 0 ? SlotInput.Press(Slot.Cross) : jumping ? SlotInput.Hold(Slot.Cross) : SlotInput.None, b.Slots,
                jumping ? MoveInput.WalkForward : MoveInput.None, b.Move);
            if (free)
            {
                freeTurning++;
                Assert.Equal(BrainIntent.Turning, brain.Intent);
                if (d.Two.Position == at) stoodStill++;
            }
            if (!d.Two.IsLockedOn && !lost) { lost = true; landed = d.Tick; }
            if (lost && found < 0 && d.Two.IsLockedOn) { found = d.Tick; distFound = d.DistanceCm; }
            if (found > 0 && faced < 0 && !d.Two.IsTurning) { faced = d.Tick; distFaced = d.DistanceCm; }
        }
        Assert.True(lost, "lost track of the jump");
        // It notices its reaction time after you land (whatever it was doing), not after standing still for seconds.
        Assert.Equal(style.Reaction, found - landed);
        Assert.True(faced > 0, "faced One again");
        // Turned round in about its relock frames (a half turn), 0.5-1 s, ...
        Assert.InRange(freeTurning, style.Relock - 3, style.Relock + 3);
        Assert.InRange(freeTurning, 27, 63);
        // ... backing away all the while: never standing still, and further away at the end.
        Assert.Equal(0, stoodStill);
        Assert.True(distFaced > distFound + style.Relock * 2, $"{distFound} -> {distFaced} cm");
        Assert.True(TwoFacesOne(d) > 0.99);
    }
}
