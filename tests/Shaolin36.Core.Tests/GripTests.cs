using System.IO;
using System.Linq;
using Shaolin36.Core.Data;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// The grip (Chan, 2026-12-10, 小擒拿手): a grab that holds the opponent by a forearm says which of the grabber's hands holds
/// which of the held fighter's forearms (techniques.csv grip, "r>l"). Look only: the game draws the held arm into the hand.
/// </summary>
public class GripTests
{
    private const string Header =
        "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,hold,knockdown,grip";
    private static string Grab(string grip) => $"\ngrab,grab,qinna,medium,false,10,4,32,0,0,15,0,14,false,0,100,,0,0,40,true,{grip}\n";

    [Fact]
    public void A_grip_names_the_grabbers_hand_and_the_held_fighters_arm()
    {
        var t = TechniqueCsv.Parse(Header + Grab("r>l")).Techniques.Single();
        Assert.True(t.HasGrip);
        Assert.Equal(1, t.GripHand);
        Assert.Equal(-1, t.GrippedArm);
        var none = TechniqueCsv.Parse(Header + Grab("")).Techniques.Single();
        Assert.False(none.HasGrip);
    }

    [Fact]
    public void A_grip_can_pass_to_the_other_hand_during_the_hold()
    {
        var t = TechniqueCsv.Parse(Header + Grab("r>l;l@15-37")).Techniques.Single();
        Assert.Equal((1, -1), (t.GripHand, t.GrippedArm));
        Assert.Equal((-1, 15, 37), (t.HandoverHand, t.HandoverFromPct, t.HandoverToPct));
        var once = TechniqueCsv.Parse(Header + Grab("r>l;l@15")).Techniques.Single();
        Assert.Equal((-1, 15, 15), (once.HandoverHand, once.HandoverFromPct, once.HandoverToPct));
    }

    [Theory]
    [InlineData("r")]
    [InlineData("r>x")]
    [InlineData("left>right")]
    [InlineData("r>l;r@15-37")]
    [InlineData("r>l;l@37-15")]
    [InlineData("r>l;l@15-120")]
    [InlineData("r>l;l")]
    public void A_grip_that_isnt_two_sides_is_an_error(string grip)
    {
        Assert.Contains(TechniqueCsv.Parse(Header + Grab(grip)).Errors, e => e.Contains("'grip'"));
    }

    [Fact]
    public void Only_a_grab_has_a_grip()
    {
        var strike = "\npunch,punch,waigong,medium,false,10,3,14,4,2,8,0,6,true,18,120,,0,0,0,false,r>l\n";
        Assert.Contains(TechniqueCsv.Parse(Header + strike).Errors, e => e.Contains("only a grab holds anyone by the forearm"));
    }

    [Fact]
    public void Xiao_qinna_shou_holds_the_left_forearm_in_the_right_hand_and_longzhua_shou_holds_the_collar()
    {
        var sheet = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var qinna = sheet.Single(t => t.Id == "qinna_shou");
        Assert.Equal((1, -1), (qinna.GripHand, qinna.GrippedArm));
        // Chan, 2026-12-10: the left hand takes it over at hold@15 and has it by hold@37.
        Assert.Equal((-1, 15, 37), (qinna.HandoverHand, qinna.HandoverFromPct, qinna.HandoverToPct));
        Assert.False(sheet.Single(t => t.Id == "longzhua_shou").HasGrip);
    }
}
