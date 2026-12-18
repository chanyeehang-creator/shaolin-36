using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// After a knockout (Chan, 2026-12-14): the winner isn't stopped mid-move. What it was doing plays out, through its recovery,
/// back into its stance, acting on nothing new and hitting nothing, while the loser falls and lies there.
/// </summary>
public class KoPlayOutTests
{
    private static Rules DuelRules()
    {
        var r = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("hp_max", "100"),
            ("stamina_max", "100"), ("stamina_regen_delay", "0"), ("min_distance", "80"), ("start_distance", "100"),
            ("arena_width", "5000"), ("knockback_frames", "8"), ("down_fall_frames", "10"), ("down_min", "20"),
            ("down_land_frames", "8")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Rules!;
    }

    /// <summary>One fist that knocks out in one hit: startup 5, active 3, recovery 10.</summary>
    private static Duel KoDuel()
    {
        var strike = new Technique("jab", "jab", Category.Waigong, Weight.Light, false, 5, 3, 10, 0, 0, 5, 0, 500, false, 20, 120,
            knockbackCm: 0);
        var book = new TechniqueBook(new List<Technique> { strike });
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, strike);
        return new Duel(DuelRules(), mine, new Loadout(book), 0, 100);
    }

    [Fact]
    public void The_winner_plays_its_move_out_through_its_recovery_into_its_stance_and_nothing_hits()
    {
        var d = KoDuel();
        // Pressed again just before the knockout: kept for after the jab, but the fight is over by then.
        while (!d.IsOver) d.Step(d.Tick == 0 || d.Tick == 6 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
        var me = d.One;
        Assert.True(me.State == FighterState.Active || me.State == FighterState.Recovery, $"mid-move at the knockout ({me.State})");
        int frame = me.MoveFrame, hits = d.Hits.Count;
        d.TickOver();
        Assert.Equal(frame + 1, me.MoveFrame); // not frozen
        int ticks = 1;
        while (me.State != FighterState.Idle && ticks < 60)
        {
            d.TickOver();
            ticks++;
        }
        Assert.Equal(FighterState.Idle, me.State);
        Assert.InRange(ticks, 2, 14); // the rest of the jab's 3 active and 10 recovery frames
        for (int i = 0; i < 60; i++)
        {
            d.TickOver();
            Assert.Equal(FighterState.Idle, me.State); // the press kept for after the jab is dropped
        }
        Assert.Equal(hits, d.Hits.Count);
        Assert.True(d.Two.IsDown);
        Assert.True(d.IsOver);
    }

    [Fact]
    public void A_walking_winner_stops_where_it_is()
    {
        var d = KoDuel();
        while (!d.IsOver) d.Step(d.Tick == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
        while (d.One.State != FighterState.Idle) d.TickOver();
        var at = d.One.Position;
        for (int i = 0; i < 30; i++) d.TickOver();
        Assert.Equal(at, d.One.Position);
        Assert.Equal(-1, d.One.WalkStepPermille);
    }
}
