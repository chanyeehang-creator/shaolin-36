using System.IO;
using System.Linq;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Look only (Chan, 2026-12-10): a fighter held by 小擒拿手 has its left forearm in the grabber's right hand, the grip easing
/// in over the catch, held through the hold, and let go at the throw. 龙爪手 holds the collar: no grip.
/// </summary>
public class GripHoldTests
{
    private static (Duel duel, Technique grab) Grab(string id)
    {
        var sheet = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var book = new TechniqueBook(sheet);
        var mine = new Loadout(book);
        var grab = book.Find(id)!;
        mine.Assign(Slot.R2, grab);
        return (new Duel(rules, mine, new Loadout(book), 0, rules.MinDistance + 20), grab);
    }

    [Fact]
    public void The_grip_eases_in_over_the_catch_holds_through_the_hold_and_lets_go_at_the_throw()
    {
        var (d, grab) = Grab("qinna_shou");
        var shares = new System.Collections.Generic.List<(bool holding, int hand, int arm, int permille, int to)>();
        for (int t = 0; t < 120; t++)
        {
            d.Step(t == 0 ? SlotInput.Press(Slot.R2) : SlotInput.None, SlotInput.None);
            var g = GripHold.Of(d.Two, d.One);
            shares.Add((d.One.IsHolding, g.Hand, g.Arm, g.Permille, g.ToPermille));
        }
        int caught = shares.FindIndex(s => s.holding);
        Assert.True(caught > 0, "the grab caught");
        Assert.All(shares.Take(caught), s => Assert.Equal(0, s.permille));             // not before the catch
        Assert.Equal((1, -1), (shares[caught].hand, shares[caught].arm));               // the right hand, the left forearm
        for (int i = caught + 1; i < caught + GripHold.EaseInFrames; i++)
            Assert.True(shares[i].permille > shares[i - 1].permille, "it takes hold over the catch's first frames");
        int released = shares.FindIndex(caught, s => !s.holding);
        Assert.All(shares.Skip(caught + GripHold.EaseInFrames - 1).Take(released - caught - GripHold.EaseInFrames + 1),
            s => Assert.Equal(1000, s.permille));                                           // held firm through the hold
        // let go over the throw's first frames (no jump), then gone
        for (int i = released; i < released + GripHold.EaseOutFrames - 1; i++)
            Assert.True(shares[i].permille < shares[i - 1].permille && shares[i].permille > 0, $"throw frame {i - released}: the grip should be letting go");
        Assert.All(shares.Skip(released + GripHold.EaseOutFrames), s => Assert.Equal(0, s.permille));
        Assert.Equal(grab.HoldFrames, released - caught);

        // The handover (Chan): in the right hand until hold@15, passing to the left until hold@37, in the left to the kick.
        int from = caught + GripHold.KeyFrame(grab.HoldFrames, 15), until = caught + GripHold.KeyFrame(grab.HoldFrames, 37);
        Assert.All(shares.Skip(caught).Take(from - caught + 1), s => Assert.Equal(0, s.to));
        for (int i = from + 1; i <= until; i++) Assert.True(shares[i].to > shares[i - 1].to, $"hold frame {i - caught}: the handover stalled");
        Assert.All(shares.Skip(until).Take(released - until + GripHold.EaseOutFrames - 1), s => Assert.Equal(1000, s.to));
    }

    [Fact]
    public void The_handover_lands_on_the_same_frames_as_the_hold_keys()
    {
        // A key at p% of a 40-frame hold is reached on frame ceil(40p/100) - 1 (MoveTimeline): hold@15 on 5, hold@37 on 14.
        Assert.Equal(5, GripHold.KeyFrame(40, 15));
        Assert.Equal(14, GripHold.KeyFrame(40, 37));
        Assert.Equal(0, GripHold.KeyFrame(40, 0));
        Assert.Equal(39, GripHold.KeyFrame(40, 100));
    }

    [Fact]
    public void A_grab_by_the_collar_has_no_grip()
    {
        var (d, _) = Grab("longzhua_shou");
        for (int t = 0; t < 120; t++)
        {
            d.Step(t == 0 ? SlotInput.Press(Slot.R2) : SlotInput.None, SlotInput.None);
            Assert.Equal(0, GripHold.Of(d.Two).Permille);
        }
    }
}
