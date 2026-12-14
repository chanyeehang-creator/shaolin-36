using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The guard hand's lock on the enemy's head (Chan, look only): built by walking in the stance, guard_lock_steps steps from
/// the stance's own hand to locked on; kept standing still or quick stepping; dropped back by a move (轻功 too), a hit,
/// standing at ease with no enemy about, or a new fight.
/// </summary>
public class GuardLockTests
{
    private static PoseSheet RealSheet()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static Rules RealRules()
    {
        var r = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Rules!;
    }

    private static TechniqueBook Book() =>
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private static Loadout With(TechniqueBook book, string id)
    {
        var loadout = new Loadout(book);
        loadout.Assign(Slot.Square, book.Find(id)!);
        return loadout;
    }

    /// <summary>
    /// Walks whole steps (each one foot's: half a walk cycle), the tracker watching every tick; ends on the tick the last one
    /// is done (the walk cycle past 500, or round past 999 to 0).
    /// </summary>
    private static void Walk(Duel duel, PoseTracker tracker, PoseSheet sheet, MoveInput way, int steps, Action? eachTick = null)
    {
        int done = 0, last = duel.One.WalkStepPermille;
        for (int tick = 0; tick < 2000 && done < steps; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None, way, MoveInput.None);
            tracker.Next(duel.One, sheet);
            eachTick?.Invoke();
            int now = duel.One.WalkStepPermille;
            if (last >= 0 && (now < last || last < 500 && now >= 500)) done++;
            last = now;
        }
        Assert.Equal(steps, done);
    }

    /// <summary>The lock after <paramref name="steps"/> of <paramref name="of"/> steps: the last tick may go a little past.</summary>
    private static void AssertLock(int steps, int of, int actual) => Assert.InRange(actual, steps * 1000 / of - 2, steps * 1000 / of + 12);

    private static void Stand(Duel duel, PoseTracker tracker, PoseSheet sheet, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None);
            tracker.Next(duel.One, sheet);
        }
    }

    [Fact]
    public void The_game_locks_on_over_a_few_steps_and_turns_the_arm_subtly()
    {
        var rules = RealRules();
        Assert.InRange(rules.GuardLockSteps, 3, 4);
        Assert.InRange(rules.GuardLockTurn, 10, 30);
    }

    [Fact]
    public void Walking_in_the_stance_locks_on_step_by_step_and_standing_still_keeps_it()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        int steps = rules.GuardLockSteps;
        var duel = new Duel(rules, new Loadout(), new Loadout(), 0, 400);
        var tracker = new PoseTracker { GuardLockSteps = steps };

        // A fight starts with the stance's own hand, and standing still doesn't lock on.
        Stand(duel, tracker, sheet, 60);
        Assert.Equal(0, tracker.GuardLock);

        for (int k = 1; k <= steps; k++)
        {
            int before = tracker.GuardLock;
            int moved = 0, ticks = 0;
            Walk(duel, tracker, sheet, k % 2 == 1 ? MoveInput.WalkLeft : MoveInput.WalkRight, 1, () =>
            {
                ticks++;
                Assert.True(tracker.GuardLock >= before, "the lock never slips back while walking");
                if (tracker.GuardLock > before) moved++;
                before = tracker.GuardLock;
                // The game draws again while paused (or in slow motion): that alone mustn't lock on any further.
                tracker.Next(duel.One, sheet);
                Assert.Equal(before, tracker.GuardLock);
            });
            Assert.True(moved >= ticks - 2, $"step {k}: the lock moved on only {moved} of {ticks} ticks, not smoothly with the feet");
            if (k < steps) AssertLock(k, steps, tracker.GuardLock);
        }
        Assert.Equal(1000, tracker.GuardLock);
        Walk(duel, tracker, sheet, MoveInput.WalkLeft, 2);
        Assert.Equal(1000, tracker.GuardLock);
        Stand(duel, tracker, sheet, 120);
        Assert.Equal(1000, tracker.GuardLock);
    }

    [Fact]
    public void A_slow_walk_takes_as_many_steps()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var duel = new Duel(rules, new Loadout(), new Loadout(), 0, 400);
        var tracker = new PoseTracker { GuardLockSteps = rules.GuardLockSteps };
        // Half the stick: half the pace, so each step takes twice the ticks, but it's still one step.
        var slow = new MoveInput(0, -MoveInput.Full / 2);
        Walk(duel, tracker, sheet, slow, 1);
        AssertLock(1, rules.GuardLockSteps, tracker.GuardLock);
    }

    [Fact]
    public void A_quick_step_keeps_the_lock()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var duel = new Duel(rules, new Loadout(), new Loadout(), 0, 400);
        var tracker = new PoseTracker { GuardLockSteps = rules.GuardLockSteps };
        Walk(duel, tracker, sheet, MoveInput.WalkLeft, rules.GuardLockSteps);
        Assert.Equal(1000, tracker.GuardLock);
        Stand(duel, tracker, sheet, 30);

        bool stepped = false;
        for (int tick = 0; tick < 60; tick++)
        {
            duel.Step(SlotInput.None, SlotInput.None, tick == 0 ? MoveInput.Step(StepDirection.Right) : MoveInput.None, MoveInput.None);
            tracker.Next(duel.One, sheet);
            stepped |= duel.One.State == FighterState.QuickStep;
            Assert.Equal(1000, tracker.GuardLock);
        }
        Assert.True(stepped, "it quick stepped");
        Assert.Equal(FighterState.Idle, duel.One.State);
    }

    [Theory]
    [InlineData("luohan_quan_1")]  // an attack
    [InlineData("qinggong_dash")]  // 轻功
    [InlineData("timed_parry")]    // a parry: its guard
    public void A_move_drops_the_lock_back_to_the_stance_hand_and_walking_builds_it_again(string id)
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var book = Book();
        var duel = new Duel(rules, With(book, id), new Loadout(book), 0, 400);
        var tracker = new PoseTracker { GuardLockSteps = rules.GuardLockSteps };
        Walk(duel, tracker, sheet, MoveInput.WalkLeft, rules.GuardLockSteps);
        Assert.Equal(1000, tracker.GuardLock);

        duel.Step(SlotInput.Press(Slot.Square), SlotInput.None);
        tracker.Next(duel.One, sheet);
        Assert.NotEqual(FighterState.Idle, duel.One.State);
        Assert.Equal(0, tracker.GuardLock);
        // Back in the stance after the move (and any guard it holds), standing still: still the stance's own hand.
        Stand(duel, tracker, sheet, 240);
        Assert.Equal(FighterState.Idle, duel.One.State);
        Assert.Equal(0, tracker.GuardLock);

        Walk(duel, tracker, sheet, MoveInput.WalkRight, 1);
        AssertLock(1, rules.GuardLockSteps, tracker.GuardLock);
    }

    [Fact]
    public void A_hit_drops_the_lock()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var book = Book();
        var duel = new Duel(rules, new Loadout(book), With(book, "luohan_quan_1"), 0, 400);
        var tracker = new PoseTracker { GuardLockSteps = rules.GuardLockSteps };
        Walk(duel, tracker, sheet, MoveInput.WalkLeft, rules.GuardLockSteps);
        Assert.Equal(1000, tracker.GuardLock);

        // Stood in the opponent's reach, it's hit.
        var me = duel.One;
        var them = duel.Two;
        var away = me.Position - them.Position;
        me.Position = them.Position + new FloorPoint(
            (int)(away.X * (100.0 * FloorPoint.UnitsPerCm) / away.Length), (int)(away.Z * (100.0 * FloorPoint.UnitsPerCm) / away.Length));
        Stand(duel, tracker, sheet, 2);
        Assert.Equal(1000, tracker.GuardLock);
        bool hit = false;
        for (int tick = 0; tick < 60 && !hit; tick++)
        {
            duel.Step(SlotInput.None, tick == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None);
            tracker.Next(me, sheet);
            hit = me.State == FighterState.Hitstun;
            if (!hit) Assert.Equal(1000, tracker.GuardLock);
        }
        Assert.True(hit, "the punch landed");
        Assert.Equal(0, tracker.GuardLock);
        Stand(duel, tracker, sheet, 120);
        Assert.Equal(0, tracker.GuardLock);
    }

    [Fact]
    public void Standing_at_ease_or_a_new_fight_starts_from_the_stance_hand()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var duel = new Duel(rules, new Loadout(), new Loadout(), 0, 400);
        var tracker = new PoseTracker { GuardLockSteps = rules.GuardLockSteps };
        Walk(duel, tracker, sheet, MoveInput.WalkLeft, rules.GuardLockSteps);
        Assert.Equal(1000, tracker.GuardLock);
        tracker.NewFight();
        Assert.Equal(0, tracker.GuardLock);

        Walk(duel, tracker, sheet, MoveInput.WalkLeft, rules.GuardLockSteps);
        Assert.Equal(1000, tracker.GuardLock);
        duel.Roaming = true;
        Stand(duel, tracker, sheet, 1);
        Assert.Equal(0, tracker.GuardLock);
    }

    [Fact]
    public void No_steps_means_no_lock()
    {
        var rules = RealRules();
        var sheet = RealSheet();
        var duel = new Duel(rules, new Loadout(), new Loadout(), 0, 400);
        var tracker = new PoseTracker();
        Walk(duel, tracker, sheet, MoveInput.WalkLeft, 6);
        Assert.Equal(0, tracker.GuardLock);
    }
}
