using Shaolin36.Core.Brains;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The brain sheet check (game/data/brains.csv).</summary>
public class BrainCsvTests
{
    private const string Header = "id,name,reaction,think_every,aggression,punish,chain,parry,perfect,step,circle,rest_below,heavy,guess,note\n";

    [Fact]
    public void The_real_sheet_passes_and_has_the_five_brains()
    {
        var r = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(new[] { "novice", "thin", "monk", "skillful", "master" }, r.Sheet!.Styles.Select(s => s.Id));
        var monk = r.Sheet.Find("monk")!;
        Assert.InRange(monk.Reaction, 15, 20); // reacts like a person
    }

    [Fact]
    public void The_thin_mob_plays_as_the_novice_for_now()
    {
        // Chan (2026-12-21): a second easy enemy that differs only in his look until Chan gives him his own behaviour.
        var sheet = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        var novice = sheet.Find("novice")!;
        var thin = sheet.Find("thin")!;
        var differ = typeof(BrainStyle).GetProperties()
            .Where(p => p.Name != nameof(BrainStyle.Id) && p.Name != nameof(BrainStyle.Name) && p.Name != "Note")
            .Where(p => !Equals(p.GetValue(novice), p.GetValue(thin)))
            .Select(p => p.Name);
        Assert.Empty(differ);
    }

    [Fact]
    public void The_skillful_enemy_plays_as_the_monk_for_now()
    {
        // Chan (2026-12-24): a second medium enemy that differs only in his look until Chan designs his moves and numbers.
        var sheet = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        var monk = sheet.Find("monk")!;
        var skillful = sheet.Find("skillful")!;
        var differ = typeof(BrainStyle).GetProperties()
            .Where(p => p.Name != nameof(BrainStyle.Id) && p.Name != nameof(BrainStyle.Name) && p.Name != "Note")
            .Where(p => !Equals(p.GetValue(monk), p.GetValue(skillful)))
            .Select(p => p.Name);
        Assert.Empty(differ);
    }

    [Fact]
    public void A_good_row_loads_every_column()
    {
        var r = BrainCsv.Parse(Header + "x,X brain,18,20,50,60,80,40,35,20,50,25,25,15,note\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var s = r.Sheet!.Styles.Single();
        Assert.Equal(("x", "X brain", 18, 20, 50, 60, 80), (s.Id, s.Name, s.Reaction, s.ThinkEvery, s.Aggression, s.Punish, s.Chain));
        Assert.Equal((40, 35, 20, 50, 25, 25, 15), (s.Parry, s.Perfect, s.Step, s.Circle, s.RestBelow, s.Heavy, s.Guess));
    }

    [Theory]
    [InlineData("x,X,61,20,50,60,80,40,35,20,50,25,25,15", "reaction")]
    [InlineData("x,X,18,0,50,60,80,40,35,20,50,25,25,15", "think_every")]
    [InlineData("x,X,18,20,101,60,80,40,35,20,50,25,25,15", "aggression")]
    [InlineData("x,X,18,20,50,60,80,-1,35,20,50,25,25,15", "parry")]
    [InlineData("x,X,18,20,50,60,80,40,35,20,50,25,lots,15", "heavy")]
    [InlineData("x,X,18,20,50,60,80,40,35,20,50,25,25,200", "guess")]
    public void Bad_numbers_are_reported_with_line_and_column(string row, string column)
    {
        var r = BrainCsv.Parse(Header + row + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.StartsWith("line 2 (x, " + column + ")"));
    }

    [Fact]
    public void The_clash_column_is_optional_and_checked()
    {
        const string h = "id,name,reaction,think_every,aggression,punish,chain,parry,perfect,step,circle,rest_below,heavy,guess,clash,note\n";
        var r = BrainCsv.Parse(h + "x,X,18,20,50,60,80,40,35,20,50,25,25,15,30,note\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(30, r.Sheet!.Styles.Single().Clash);
        Assert.Equal(0, BrainCsv.Parse(Header + "x,X,18,20,50,60,80,40,35,20,50,25,25,15,note\n").Sheet!.Styles.Single().Clash);
        var bad = BrainCsv.Parse(h + "x,X,18,20,50,60,80,40,35,20,50,25,25,15,150,note\n");
        Assert.Contains(bad.Errors, e => e.StartsWith("line 2 (x, clash)"));
    }

    [Fact]
    public void Duplicate_ids_missing_columns_and_empty_sheets_are_reported()
    {
        var dup = BrainCsv.Parse(Header + "x,X,18,20,50,60,80,40,35,20,50,25,25,15\nx,X,18,20,50,60,80,40,35,20,50,25,25,15\n");
        Assert.Contains(dup.Errors, e => e.Contains("duplicate id 'x'"));

        var missing = BrainCsv.Parse("id,name,reaction\nx,X,18\n");
        Assert.Contains(missing.Errors, e => e.Contains("missing column 'think_every'"));

        Assert.False(BrainCsv.Parse(Header).Ok);
        Assert.False(BrainCsv.Parse("").Ok);
    }

    [Fact]
    public void Get_up_times_are_optional_and_checked()
    {
        const string head = "id,name,reaction,think_every,aggression,punish,chain,parry,perfect,step,circle,rest_below,heavy,guess,get_up_min,get_up_max\n";
        const string row = "x,X,18,20,50,60,80,40,35,20,50,25,25,15,";
        var none = BrainCsv.Parse(Header + "x,X,18,20,50,60,80,40,35,20,50,25,25,15,note\n").Sheet!.Styles.Single();
        Assert.Equal((0, 0), (none.GetUpMin, none.GetUpMax)); // up as soon as it can
        var s = BrainCsv.Parse(head + row + "60,90\n").Sheet!.Styles.Single();
        Assert.Equal((60, 90), (s.GetUpMin, s.GetUpMax));
        Assert.Equal((45, 45), (BrainCsv.Parse(head + row + "45,\n").Sheet!.Styles.Single() is var f ? (f.GetUpMin, f.GetUpMax) : default));
        Assert.Contains(BrainCsv.Parse(head + row + "90,60\n").Errors, e => e.Contains("get_up_max"));
        Assert.Contains(BrainCsv.Parse(head + row + "-1,60\n").Errors, e => e.Contains("get_up_min"));
        Assert.Contains(BrainCsv.Parse(head + row + "0,301\n").Errors, e => e.Contains("get_up_max"));
    }

    [Fact]
    public void The_real_brains_stay_down_a_while_before_getting_up()
    {
        // Chan: novice and monk lie there 1-1.5 s, the master (mini boss and boss too) 0.5-1 s; none springs straight back up.
        var sheet = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        foreach (var id in new[] { "novice", "monk" }) Assert.Equal((60, 90), (sheet.Find(id)!.GetUpMin, sheet.Find(id)!.GetUpMax));
        Assert.Equal((30, 60), (sheet.Find("master")!.GetUpMin, sheet.Find("master")!.GetUpMax));
    }
}
