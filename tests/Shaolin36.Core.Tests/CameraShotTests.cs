using System;
using System.IO;
using System.Linq;
using Shaolin36.Core.Looks;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The camera angles of the big moments (shots.csv): reading, picking, timing and the camera studio's Save.</summary>
public class CameraShotTests
{
    private static CameraShot Shot(CameraMoment moment, string name, bool on = true, params (int Control, int Value)[] values)
    {
        var shot = new CameraShot(moment, name, on);
        foreach (var (control, value) in values) shot[control] = value;
        return shot;
    }

    private static CameraShotSheet Read(string text)
    {
        var r = CameraShotCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    [Fact]
    public void TheGameSheetHasThreeAnglesOrMoreForEveryMoment()
    {
        var sheet = Read(File.ReadAllText(GameDataTests.SheetPath("shots.csv")));
        foreach (CameraMoment moment in Enum.GetValues(typeof(CameraMoment))) Assert.True(sheet.For(moment).Count(s => s.On) >= 3, $"{moment}");
    }

    [Fact]
    public void WhatIsWrittenReadsBackTheSameAndTheNotesStay()
    {
        var sheet = new CameraShotSheet(new[]
        {
            Shot(CameraMoment.Defeat, "low, from behind", true, (CameraShot.Turn, -170), (CameraShot.Lens, 70)),
            Shot(CameraMoment.PerfectParry, "近 \"close\"", false, (CameraShot.Height, 120)),
        });
        var text = CameraShotCsv.Write("# Chan's notes\r\n\r\nold,header\r\nold,row\r\n", sheet);
        Assert.StartsWith("# Chan's notes\r\n\r\n" + CameraShotCsv.Header + "\r\n", text);
        var again = Read(text);
        Assert.Equal(2, again.All.Count);
        Assert.Equal("low, from behind", again.All[0].Name);
        Assert.Equal("近 \"close\"", again.All[1].Name);
        Assert.False(again.All[1].On);
        for (int c = 0; c < CameraShot.Controls.Count; c++) Assert.Equal(sheet.All[0][c], again.All[0][c]);
        Assert.Equal(text, CameraShotCsv.Write(text, again));
    }

    [Theory]
    [InlineData("lunch,a,true", "unknown moment")]
    [InlineData("defeat,,true", "needs a name")]
    [InlineData("defeat,a,maybe", "true or false")]
    public void ReportsBadRows(string start, string expected)
    {
        var good = CameraShotCsv.Write("", new CameraShotSheet(new[] { Shot(CameraMoment.Defeat, "x") })).Split('\n')[1];
        var r = CameraShotCsv.Parse(CameraShotCsv.Header + "\n" + start + good.Substring("defeat,x,true".Length) + "\n");
        Assert.Contains(r.Errors, e => e.StartsWith("line 2") && e.Contains(expected));
        Assert.Null(r.Sheet);
    }

    [Fact]
    public void ReportsANumberOutOfRangeAndASecondAngleOfTheSameName()
    {
        var row = CameraShotCsv.Write("", new CameraShotSheet(new[] { Shot(CameraMoment.Defeat, "x") })).Split('\n')[1];
        var r = CameraShotCsv.Parse(CameraShotCsv.Header + "\n" + row + "\n" + row.Replace("x,true,0", "x,true,999") + "\n");
        Assert.Contains(r.Errors, e => e.Contains("turn") && e.Contains("999"));
        Assert.Contains(r.Errors, e => e.Contains("second 'x'"));
    }

    [Fact]
    public void AControlStaysInItsRange()
    {
        var shot = Shot(CameraMoment.Defeat, "x");
        shot[CameraShot.Lens] = 500;
        Assert.Equal(CameraShot.Controls[CameraShot.Lens].Max, shot[CameraShot.Lens]);
    }

    [Fact]
    public void PicksAmongThoseOnNeverTheSameTwiceRunning()
    {
        var a = Shot(CameraMoment.PerfectDodge, "a");
        var b = Shot(CameraMoment.PerfectDodge, "b");
        var off = Shot(CameraMoment.PerfectDodge, "off", false);
        var sheet = new CameraShotSheet(new[] { a, off, b, Shot(CameraMoment.Defeat, "other") });
        for (int roll = 0; roll < 10; roll++)
        {
            Assert.Same(b, sheet.Pick(CameraMoment.PerfectDodge, roll, a));
            Assert.Same(a, sheet.Pick(CameraMoment.PerfectDodge, roll, b));
        }
        Assert.Equal(2, Enumerable.Range(0, 10).Select(r => sheet.Pick(CameraMoment.PerfectDodge, r, null)).Distinct().Count());
        // The only one there is comes again, and a moment with none has none.
        Assert.Equal("other", sheet.Pick(CameraMoment.Defeat, 3, sheet.All[3])!.Name);
        Assert.Null(sheet.Pick(CameraMoment.StunBreak, 0, null));
    }

    [Fact]
    public void ARestingAngleWaits()
    {
        var sheet = new CameraShotSheet(new[] { Shot(CameraMoment.PerfectClash, "a", true, (CameraShot.Rest, 8)) });
        Assert.Null(sheet.Pick(CameraMoment.PerfectClash, 0, null, 7.9f));
        Assert.NotNull(sheet.Pick(CameraMoment.PerfectClash, 0, null, 8f));
    }

    [Fact]
    public void GoesInHoldsAndGlidesBack()
    {
        var cut = Shot(CameraMoment.Defeat, "cut", true, (CameraShot.CutIn, 0), (CameraShot.Hold, 40), (CameraShot.EaseOut, 20));
        Assert.Equal(1f, cut.WeightAt(0));
        Assert.Equal(1f, cut.WeightAt(40));
        Assert.Equal(0.5f, cut.WeightAt(50), 3);
        Assert.Equal(0f, cut.WeightAt(cut.TotalFrames));
        var fly = Shot(CameraMoment.Defeat, "fly", true, (CameraShot.CutIn, 10), (CameraShot.Hold, 40), (CameraShot.EaseOut, 20));
        Assert.Equal(0f, fly.WeightAt(0));
        Assert.Equal(0.5f, fly.WeightAt(5), 3);
        Assert.Equal(1f, fly.WeightAt(10));
    }
}
