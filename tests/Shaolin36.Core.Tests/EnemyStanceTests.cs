using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The opponents' own idle stances (Chan, 2026-12-24): "stance.&lt;enemy&gt;" in poses.csv; only the hero has his 起式.</summary>
public class EnemyStanceTests
{
    private static PoseSheet Sheet { get; } = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;

    [Theory]
    [InlineData("easy")]
    [InlineData("thin")]
    [InlineData("medium")]
    [InlineData("skillful")]
    [InlineData("boss")]
    public void Each_enemy_stands_in_a_stance_of_its_own(string enemy)
    {
        var sheet = Sheet;
        var own = sheet.WithStance(enemy);
        Assert.True(own.Stance.SameAngles(sheet.Find("stance." + enemy)!));
        Assert.False(own.Stance.SameAngles(sheet.Stance));
        Assert.Same(own, sheet.WithStance(enemy)); // made once: fighters ask every frame
    }

    [Fact]
    public void An_enemy_walks_with_its_own_arms_on_the_shared_legs()
    {
        var sheet = Sheet;
        var boss = sheet.WithStance("boss");
        Pose hero = sheet.WalkPose(0, 250), walk = boss.WalkPose(0, 250);
        foreach (var j in new[] { Joint.ArmR, Joint.ArmL, Joint.ElbowR, Joint.ElbowL, Joint.Chest })
            Assert.Equal((boss.Stance.Pitch(j), boss.Stance.Yaw(j), boss.Stance.Roll(j)), (walk.Pitch(j), walk.Yaw(j), walk.Roll(j)));
        foreach (var j in Pose.LegJoints) Assert.Equal((hero.Pitch(j), hero.Roll(j)), (walk.Pitch(j), walk.Roll(j)));
    }

    [Fact]
    public void A_name_with_no_stance_keeps_the_sheet_as_it_is()
    {
        var sheet = Sheet;
        Assert.Same(sheet, sheet.WithStance("nobody"));
        Assert.Same(sheet, sheet.WithStance(""));
    }
}
