using System.IO;
using System.Linq;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Looks;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The ink marks' sheet (Chan's ink brief, 2026-12-23): look only, one row a mark.</summary>
public class InkSheetTests
{
    private const string Head = "event,weight,shape,size,drops,life,accent,floor,note\n";

    [Fact]
    public void Light_and_medium_hits_share_an_event_and_are_told_apart_by_weight()
    {
        var sheet = InkCsv.Parse(Head + "hit,light,a,100,3,14,,false,\nhit,medium,a,150,3,16,,false,\nheavy_hit,,b,138,5,18,gamboge,true,\n").Sheet!;
        Assert.Equal(100, sheet.For(FeelEvent.Hit, Weight.Light)!.SizePct);
        Assert.Equal(150, sheet.For(FeelEvent.Hit, Weight.Medium)!.SizePct);
        Assert.Null(sheet.For(FeelEvent.Hit, Weight.Heavy));
        var heavy = sheet.For(FeelEvent.HeavyHit, Weight.Light)!;   // (any weight)
        Assert.Equal(("b", 5, 18, "gamboge", true), (heavy.Shape, heavy.Drops, heavy.LifeFrames, heavy.Accent, heavy.Floor));
        Assert.Null(sheet.For(FeelEvent.Ko, Weight.Heavy));
    }

    [Fact]
    public void Medium_and_heavy_strikes_leave_a_trail_and_a_light_one_none()
    {
        var sheet = InkCsv.Parse(Head + "hit,medium,a,100,3,14,,false,\ntrail,medium,thin,200,0,9,,false,\ntrail,heavy,broad,400,0,12,,false,\n").Sheet!;
        Assert.Null(sheet.Trail(Weight.Light));
        Assert.Equal(("thin", 200), (sheet.Trail(Weight.Medium)!.Shape, sheet.Trail(Weight.Medium)!.SizePct));
        Assert.Equal(12, sheet.Trail(Weight.Heavy)!.LifeFrames);
        Assert.Equal("a", sheet.For(FeelEvent.Hit, Weight.Medium)!.Shape);
    }

    [Theory]
    [InlineData("trail,heavy,b,100,0,12,,false,", "shape")]
    [InlineData("trail,,broad,100,0,12,,false,", "weight")]
    [InlineData("bang,,a,100,3,14,,false,", "unknown event 'bang'")]
    [InlineData("hit,huge,a,100,3,14,,false,", "weight")]
    [InlineData("hit,,z,100,3,14,,false,", "shape")]
    [InlineData("hit,,a,0,3,14,,false,", "size")]
    [InlineData("hit,,a,100,33,14,,false,", "drops")]
    [InlineData("hit,,a,100,3,21,,false,", "life")]
    [InlineData("wall,,splat,100,3,41,,false,", "life")]
    [InlineData("just_dodge,,outline,100,0,61,,false,", "life")]
    [InlineData("spill,,b,100,0,20,,true,", "shape")]
    [InlineData("ko,,spill,100,0,20,,true,", "shape")]
    [InlineData("hit,,a,100,3,14,cinnabar,false,", "accent")]
    [InlineData("hit,,a,100,3,14,,maybe,", "floor")]
    [InlineData("hit,,a,100,3,14,,false,\nhit,,b,100,3,14,,false,", "a second row")]
    public void A_bad_row_is_reported_with_its_line(string rows, string says)
    {
        var result = InkCsv.Parse(Head + rows + "\n");
        Assert.Null(result.Sheet);
        Assert.Contains(result.Errors, e => e.StartsWith("line ") && e.Contains(says));
    }

    [Fact]
    public void The_games_sheet_marks_every_ordinary_hit()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Shaolin36.sln"))) dir = dir.Parent;
        var result = InkCsv.Parse(File.ReadAllText(Path.Combine(dir!.FullName, "game", "data", "ink.csv")));
        Assert.Empty(result.Errors);
        foreach (var weight in new[] { Weight.Light, Weight.Medium }) Assert.NotNull(result.Sheet!.For(FeelEvent.Hit, weight));
        Assert.NotNull(result.Sheet!.For(FeelEvent.HeavyHit, Weight.Heavy));
        // A blow that didn't go in never throws a burst (Chan).
        foreach (var e in new[] { FeelEvent.ArmorHit, FeelEvent.Block, FeelEvent.PerfectParry })
            Assert.Equal(InkSheet.DropsOnly, result.Sheet!.For(e, Weight.Heavy)!.Shape);
        foreach (var e in new[] { FeelEvent.Throw, FeelEvent.EmpoweredHit, FeelEvent.ClashRecoil, FeelEvent.ClashBreak, FeelEvent.ClashLost, FeelEvent.Grab,
                     FeelEvent.GrabBreak, FeelEvent.EnergyCancel, FeelEvent.Land, FeelEvent.PerfectClash })
            Assert.NotNull(result.Sheet!.For(e, Weight.Medium));
        Assert.NotNull(result.Sheet!.Trail(Weight.Medium));
        Assert.NotNull(result.Sheet!.Trail(Weight.Heavy));
        Assert.Null(result.Sheet!.Trail(Weight.Light));
        // The explosion is the stun break's and the knockout's alone (Chan).
        Assert.Equal(new[] { FeelEvent.Ko, FeelEvent.StunBreak }, result.Sheet.Rows.Where(r => r.Shape == InkSheet.Blast).Select(r => r.Event!.Value).OrderBy(e => e.ToString()));
        Assert.Equal(InkSheet.Splat, result.Sheet.For(FeelEvent.Wall, Weight.Medium)!.Shape);
        Assert.NotNull(result.Sheet.SpillRow);
        // Every event that has a spark in the feel sheet throws ink (there are no coloured sparks any more).
        var feel = FeelCsv.Parse(File.ReadAllText(Path.Combine(dir.FullName, "game", "data", "feel.csv"))).Sheet!;
        foreach (FeelEvent e in System.Enum.GetValues(typeof(FeelEvent)))
            if (feel[e].SparkCm > 0) Assert.NotNull(result.Sheet.For(e, Weight.Medium));
        // Your just dodge's afterimage stands as long as its slow motion.
        var dodge = result.Sheet.For(FeelEvent.JustDodge, Weight.Medium)!;
        Assert.Equal((InkSheet.Outline, feel[FeelEvent.JustDodge].SlowFrames), (dodge.Shape, dodge.LifeFrames));
        // Gone within 20 frames; a wall's splat within 40.
        Assert.All(result.Sheet.Rows.Where(r => r.Shape != InkSheet.Outline), r => Assert.InRange(r.LifeFrames, 1, r.Shape == InkSheet.Splat ? 40 : 20));
    }
}
