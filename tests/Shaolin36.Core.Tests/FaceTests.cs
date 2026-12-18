using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Shaolin36.Core.Looks;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The face studio's sheet (face.csv), what its controls do to the head, and its Save.</summary>
public class FaceTests
{
    private const string Header = "control,title,group,value,min,max,centre_x,centre_y,centre_z,reach_x,reach_y,reach_z,move_x,move_y,move_z\n";

    private static FaceSheet Sheet(string text)
    {
        var r = FaceCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    // A two-sided control (cheekbones 6 cm out) and a midline one (the chin), both 2 cm across.
    private static readonly string Two =
        "# a comment\n" + Header
        + "cheek,颧骨 cheek,Cheeks,0,-8,8,6,160,3,2,2,2,1,0,0\n"
        + "chin,下巴 chin,Jaw,0,-10,10,0,155,6,2,2,2,0,-1,0\n";

    [Fact]
    public void TheGameSheetLoadsAtZero()
    {
        var r = FaceCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("face.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.True(r.Sheet!.Count >= 10);
        Assert.Contains(r.Sheet.Controls, c => c.Name == "cheekbone_width" && c.Mirrored);
        Assert.Contains(r.Sheet.Controls, c => c.Name == "chin_length" && !c.Mirrored);
    }

    [Fact]
    public void ReadsCentimetresAsMetresAndMakesTheMoveLengthOne()
    {
        var cheek = Sheet(Two).Find("cheek")!;
        Assert.Equal(new Vector3(0.06f, 1.60f, 0.03f), cheek.Centre);
        Assert.Equal(new Vector3(0.02f, 0.02f, 0.02f), cheek.Reach);
        Assert.Equal(1f, cheek.Move.Length(), 4);
        Assert.Equal("Cheeks", cheek.Group);
    }

    [Theory]
    [InlineData("cheek,t,g,9,-8,8,6,160,3,2,2,2,1,0,0", "outside")]
    [InlineData("cheek,t,g,0,1,8,6,160,3,2,2,2,1,0,0", "at most 0")]
    [InlineData("cheek,t,g,0,-8,8,6,160,3,0,2,2,1,0,0", "reach_x")]
    [InlineData("cheek,t,g,0,-8,8,6,160,3,2,2,2,0,0,0", "can't all be 0")]
    [InlineData("Cheek!,t,g,0,-8,8,6,160,3,2,2,2,1,0,0", "not a control name")]
    [InlineData("cheek,,g,0,-8,8,6,160,3,2,2,2,1,0,0", "title")]
    [InlineData("cheek,t,g,1.5,-8,8,6,160,3,2,2,2,1,0,0", "whole number")]
    public void ReportsBadRows(string row, string expected)
    {
        var r = FaceCsv.Parse(Header + row + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.StartsWith("line 2:") && e.Contains(expected));
    }

    [Fact]
    public void ReportsAControlGivenTwice()
    {
        var r = FaceCsv.Parse(Header + "a,t,g,0,-1,1,0,1,0,1,1,1,0,1,0\na,t,g,0,-1,1,0,1,0,1,1,1,0,1,0\n");
        Assert.Contains(r.Errors, e => e.Contains("twice"));
    }

    [Fact]
    public void AtZeroNothingMoves()
    {
        var shape = new FaceShape(Sheet(Two).Controls);
        Assert.True(shape.IsFlat);
        var p = new Vector3(0.06f, 1.60f, 0.03f);
        Assert.Equal(Vector3.Zero, shape.Offset(p));
        Assert.Equal(p, shape.Move(p, 1.5f));
    }

    [Fact]
    public void TheMiddleMovesTheFullValueAndPastTheReachNothing()
    {
        var shape = new FaceShape(Sheet(Two).Controls);
        shape.Set(shape.IndexOf("cheek"), 5);
        var left = new Vector3(0.06f, 1.60f, 0.03f);
        Assert.Equal(0.005f, shape.Offset(left).X, 5);
        // His right cheek moves out to his right: the mirror.
        var right = new Vector3(-0.06f, 1.60f, 0.03f);
        Assert.Equal(-0.005f, shape.Offset(right).X, 5);
        Assert.Equal(Vector3.Zero, shape.Offset(new Vector3(0.06f, 1.625f, 0.03f)));    // 2.5 cm up: past the 2 cm reach
        Assert.Equal(Vector3.Zero, shape.Offset(new Vector3(0f, 1.60f, 0.03f)));         // the midline, 6 cm away
    }

    [Fact]
    public void TheMoveEasesOffTowardTheEdge()
    {
        var shape = new FaceShape(Sheet(Two).Controls);
        shape.Set(shape.IndexOf("chin"), -10);
        float Down(float dx) => shape.Offset(new Vector3(dx, 1.55f, 0.06f)).Y;
        Assert.Equal(0.010f, Down(0), 5);                              // a shorter chin: up by 10 mm
        Assert.Equal(0.010f, Down(0.006f), 5);                         // still full within 35% of the reach
        Assert.True(Down(0.012f) > 0 && Down(0.012f) < 0.010f);
        Assert.True(Down(0.016f) < Down(0.012f));
        Assert.Equal(0f, Down(0.0201f), 6);
    }

    [Fact]
    public void ATwoSidedControlKeepsTheFaceSymmetricAcrossTheMiddle()
    {
        var text = Header + "wide,t,g,8,-8,8,1,155,6,2,2,2,1,0,0\n";      // areas 1 cm either side overlap at the midline
        var shape = new FaceShape(Sheet(text).Controls);
        var mid = shape.Offset(new Vector3(0, 1.55f, 0.06f));
        Assert.Equal(0f, mid.X, 6);                                    // the middle doesn't move sideways...
        var a = shape.Offset(new Vector3(0.004f, 1.55f, 0.06f));
        var b = shape.Offset(new Vector3(-0.004f, 1.55f, 0.06f));
        Assert.Equal(a.X, -b.X, 6);                                    // ...and either side moves alike, mirrored
        Assert.True(a.X > 0);
    }

    [Fact]
    public void TheSeamRingStaysPut()
    {
        var shape = new FaceShape(Sheet(Two).Controls);
        shape.Set(shape.IndexOf("chin"), 10);
        var atSeam = new Vector3(0, 1.55f, 0.06f);
        Assert.Equal(atSeam, shape.Move(atSeam, 1.55f));
        Assert.Equal(0.5f, FaceShape.SeamFade(1.552f, 1.55f), 3);
        Assert.Equal(1f, FaceShape.SeamFade(1.56f, 1.55f));
        Assert.NotEqual(atSeam, shape.Move(atSeam, 1.54f));
    }

    [Fact]
    public void ApplyMovesOnlyTheHeadAndTurnsItsNormals()
    {
        var shape = new FaceShape(Sheet(Two).Controls);
        shape.Set(shape.IndexOf("cheek"), 8);
        // A point toward the front of the cheek's area, on skin facing out to the side: the area pushes the skin out less
        // the further forward it is, so that skin now slopes back and its normal tips forward.
        var slope = new Vector3(0.06f, 1.60f, 0.045f);
        var positions = new[] { slope, slope };
        var normals = new[] { Vector3.UnitX, Vector3.UnitX };
        var head = new[] { true, false };
        var outP = new Vector3[2];
        var outN = new Vector3[2];
        shape.Apply(positions, normals, head, 1.0f, outP, outN);
        Assert.True(outP[0].X > slope.X);
        Assert.Equal(slope, outP[1]);
        Assert.Equal(Vector3.UnitX, outN[1]);
        Assert.Equal(1f, outN[0].Length(), 4);
        Assert.True(outN[0].Z > 0.02f, $"normal {outN[0]}");
    }

    [Fact]
    public void SetKeepsWithinMinAndMax()
    {
        var shape = new FaceShape(Sheet(Two).Controls);
        int i = shape.IndexOf("cheek");
        Assert.Equal(8, shape.Set(i, 30));
        Assert.Equal(-8, shape.Set(i, -30));
        Assert.Equal(-1, shape.IndexOf("nose"));
    }

    [Fact]
    public void SaveWritesOnlyTheValues()
    {
        var text = Two.Replace("\n", "\r\n");
        var shape = new FaceShape(Sheet(text).Controls);
        shape.Set(shape.IndexOf("cheek"), -3);
        shape.Set(shape.IndexOf("chin"), 7);
        var saved = FaceSheetEdits.PutValues(text, shape.ToSheet());
        Assert.Equal(text.Replace("cheek,颧骨 cheek,Cheeks,0,", "cheek,颧骨 cheek,Cheeks,-3,").Replace("chin,下巴 chin,Jaw,0,", "chin,下巴 chin,Jaw,7,"), saved);
        var again = Sheet(saved);
        Assert.Equal(-3, again.Find("cheek")!.Value);
        Assert.Equal(7, again.Find("chin")!.Value);
        Assert.Equal(2, again.Edited);
    }

    [Fact]
    public void SaveKeepsAQuotedTitleQuoted()
    {
        var text = Header + "cheek,\"颧骨, cheek\",Cheeks,0,-8,8,6,160,3,2,2,2,1,0,0\n";
        var saved = FaceSheetEdits.PutValue(text, "cheek", 4);
        Assert.Contains("\"颧骨, cheek\",Cheeks,4,", saved);
        Assert.Equal("颧骨, cheek", Sheet(saved).Find("cheek")!.Title);
    }

    [Fact]
    public void SaveRefusesAControlTheSheetLacks()
    {
        Assert.Throws<InvalidOperationException>(() => FaceSheetEdits.PutValue(Two, "nose", 3));
    }

    [Fact]
    public void TheGameSheetsAreasStopShortOfTheFacesFeatures()
    {
        // The eyes, nose tip, mouth corners and ear middles of art-source/work/20261208_char_zhizhu_12_face.glb (metres, model
        // space): every control at its far end moves none of them more than half a millimetre.
        var sheet = FaceCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("face.csv"))).Sheet!;
        var features = new[]
        {
            new Vector3(0.038f, 1.667f, 0.072f), new Vector3(-0.038f, 1.667f, 0.072f),   // eyes
            new Vector3(0.062f, 1.667f, 0.055f),                                         // an eye's outer corner
            new Vector3(0.001f, 1.622f, 0.100f),                                         // nose tip
            new Vector3(0.0225f, 1.596f, 0.075f), new Vector3(-0.0225f, 1.596f, 0.075f), // mouth corners
            new Vector3(0.08f, 1.65f, -0.057f), new Vector3(-0.08f, 1.65f, -0.057f),     // ears
        };
        foreach (var far in new[] { true, false })
        {
            var shape = new FaceShape(sheet.Controls);
            for (int i = 0; i < sheet.Count; i++) shape.Set(i, far ? sheet.Controls[i].Max : sheet.Controls[i].Min);
            foreach (var f in features)
                Assert.True(shape.Offset(f).Length() < 0.0005f, $"{f} moves {shape.Offset(f).Length() * 1000:0.0} mm");
        }
    }
}
