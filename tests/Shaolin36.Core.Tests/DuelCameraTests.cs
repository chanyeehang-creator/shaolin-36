using System;
using System.IO;
using Shaolin36.Core.Looks;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The boss camera (duel_camera.csv): behind the shoulder far apart, beside the two up close, both always in the picture.</summary>
public class DuelCameraTests
{
    private const string Header = "view,gap,turn,height,distance,look_height,lens,pace\n";
    private const string Far = "far,450,24,165,500,100,48,8\n", Near = "near,180,50,125,330,100,48,18\n";

    private static DuelCamera Read(string text)
    {
        var r = DuelCameraCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Camera!;
    }

    [Fact]
    public void TheGameSheetComesRoundBesideTheTwoAndNearerAsTheyCloseIn()
    {
        var c = Read(File.ReadAllText(GameDataTests.SheetPath("duel_camera.csv")));
        Assert.True(c.Near.Turn > c.Far.Turn && c.Near.Distance < c.Far.Distance);
        Assert.True(c.Near.Pace > c.Far.Pace, "it must come round for a rush quicker than it goes back for a push");
        float turn = -1;
        for (int gap = 1000; gap >= 80; gap -= 10)
        {
            var v = c.At(c.Closeness(gap));
            Assert.True(v.Turn >= turn);
            turn = v.Turn;
        }
        Assert.Equal(c.Near.Turn, turn);
    }

    [Fact]
    public void ItEasesTowardTheGapsPictureTheSameAtAnyFrameRate()
    {
        var c = Read(Header + Far + Near);
        Assert.Equal(0, c.Closeness(700));
        Assert.Equal(1, c.Closeness(90));
        Assert.Equal(0.5f, c.Closeness(315), 3);
        float at60 = 0, at30 = 0;
        for (int i = 0; i < 60; i++) at60 = c.Step(at60, 100, 1 / 60f);
        for (int i = 0; i < 30; i++) at30 = c.Step(at30, 100, 1 / 30f);
        Assert.Equal(at60, at30, 3);
        Assert.InRange(at60, 0.8f, 0.95f);         // mostly there a second after a rush in
        float back = 1;
        for (int i = 0; i < 15; i++) back = c.Step(back, 300, 1 / 60f);
        Assert.True(back > 0.88f, $"{back}");      // a quarter second's push hardly moves it
        Assert.Equal(1, c.Step(1, 100, 0));
    }

    [Theory]
    [InlineData(24)]
    [InlineData(50)]
    [InlineData(90)]
    public void BothFitInThePictureFromItsFitDistance(float turn)
    {
        const float aspect = 16 / 9f, lens = 48;
        foreach (float gap in new[] { 80f, 300f, 900f, 1900f })
        {
            double off = DuelCamera.FitDistance(gap, turn, lens, aspect), a = turn * Math.PI / 180;
            double half = Math.Tan(lens * Math.PI / 360) * aspect;
            foreach (int way in new[] { -1, 1 })   // you are nearer to the camera, the enemy further
            {
                double depth = off + way * gap / 2 * Math.Cos(a), across = gap / 2 * Math.Sin(a);
                Assert.True(depth > 0 && across / depth <= half * 0.61, $"{turn}° {gap} cm: {across / depth / half}");
            }
        }
    }

    [Fact]
    public void RightAcrossTheHallItStaysAtYourShoulder()
    {
        var c = Read(Header + Far + Near);
        // How far in front of the camera you stand.
        double Depth(float gap)
        {
            var (turn, distance) = c.Place(c.At(c.Closeness(gap)), gap, 16 / 9f);
            return distance - gap / 2 * Math.Cos(turn * Math.PI / 180);
        }
        for (float gap = 450; gap <= 1900; gap += 50) Assert.InRange(Depth(gap), 200, 320);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData(Header + Far, "no 'near' row")]
    [InlineData(Header + Far + Near + Near, "a second 'near'")]
    [InlineData(Header + Far + "near,500,50,125,330,100,48,18\n", "must be more than the near gap")]
    [InlineData(Header + Far + "near,180,95,125,330,100,48,18\n", "line 3 (near, turn): must be a whole number from 0 to 90, got '95'")]
    [InlineData(Header + Far + Near + "middle,180,50,125,330,100,48,18\n", "unknown view 'middle'")]
    [InlineData("view,gap,turn,height,distance,look_height,lens\n" + Far + Near, "missing column 'pace'")]
    public void MistakesAreNamed(string text, string expected)
    {
        var r = DuelCameraCsv.Parse(text);
        Assert.Null(r.Camera);
        Assert.Contains(r.Errors, e => e.Contains(expected));
    }
}
