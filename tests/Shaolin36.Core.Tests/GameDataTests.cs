using Shaolin36.Core.Data;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The real sheets shipped with the game must always pass the check.</summary>
public class GameDataTests
{
    /// <summary>Path to a sheet in game/data.</summary>
    internal static string SheetPath(string file) => Path.Combine(RepoRoot(), "game", "data", file);

    /// <summary>
    /// The game's rules.csv lines with a steady walk at walk_speed (walk_stride 0), for tests that walk only to get somewhere
    /// or that measure walking speeds per tick: the fight walk has tests of its own (WalkStepTests).
    /// </summary>
    internal static string[] SteadyWalkRuleLines() =>
        File.ReadAllLines(SheetPath("rules.csv")).Select(l => l.StartsWith("walk_stride,") ? "walk_stride,0,test" : l).ToArray();

    /// <summary>The game's rules.csv text with a steady walk (see <see cref="SteadyWalkRuleLines"/>).</summary>
    internal static string SteadyWalkRulesText() => string.Join("\n", SteadyWalkRuleLines());

    /// <summary>
    /// The game's techniques.csv text with 狮吼功 dizzying as it did until Chan took its dizzy off (Dec 2026), for the tests of
    /// the dizzy itself: no move on the sheet has it now, but it stays for the enemy-only moves to come that dizzy you.
    /// </summary>
    internal static string DizzyRoarTechniquesText()
    {
        var lines = File.ReadAllLines(SheetPath("techniques.csv"));
        var header = lines.First(l => l.StartsWith("id,name,")).Split(',');
        int dizzy = Array.IndexOf(header, "dizzy");
        return string.Join("\n", lines.Select(l =>
        {
            if (!l.StartsWith("shihou_gong,")) return l;
            var cells = l.Split(',');
            cells[dizzy] = "true";
            return string.Join(",", cells);
        }));
    }

    /// <summary>The moves of <see cref="DizzyRoarTechniquesText"/>: 狮吼功 dizzies as it used to.</summary>
    internal static TechniqueBook DizzyRoarBook() => new(TechniqueCsv.Parse(DizzyRoarTechniquesText()).Techniques);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Shaolin36.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Could not find the repo root (Shaolin36.sln)");
    }

    [Fact]
    public void Technique_sheet_passes_the_check()
    {
        var path = Path.Combine(RepoRoot(), "game", "data", "techniques.csv");
        var r = TechniqueCsv.Parse(File.ReadAllText(path));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.NotEmpty(r.Techniques);
    }

    [Fact]
    public void Rules_sheet_passes_the_check()
    {
        var path = Path.Combine(RepoRoot(), "game", "data", "rules.csv");
        var r = RulesCsv.Parse(File.ReadAllText(path));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
    }

    [Fact]
    public void Luohan_quan_is_a_four_hit_string()
    {
        var path = Path.Combine(RepoRoot(), "game", "data", "techniques.csv");
        var byId = TechniqueCsv.Parse(File.ReadAllText(path)).Techniques.ToDictionary(t => t.Id);
        var hits = new List<string>();
        for (var t = byId["luohan_quan_1"]; ; t = byId[t.Next])
        {
            hits.Add(t.Id);
            if (!t.HasNext || hits.Count > 10) break;
        }
        Assert.Equal(new[] { "luohan_quan_1", "luohan_quan_2", "luohan_quan_3", "luohan_quan_4" }, hits);
    }

    [Fact]
    public void Timed_parry_has_a_perfect_window()
    {
        var path = Path.Combine(RepoRoot(), "game", "data", "techniques.csv");
        var parry = TechniqueCsv.Parse(File.ReadAllText(path)).Techniques.Single(t => t.Id == "timed_parry");
        Assert.Equal(Category.Fangshen, parry.Category);
        Assert.True(parry.PerfectParryFrames > 0);
    }

    [Fact]
    public void Timed_parry_has_block_frames_either_side_of_the_perfect_ones_and_a_cooldown()
    {
        // Chan's design: a short block window (leeway for pressing early), then the perfect frames, then a longer
        // block window, then a cooldown so it can't be held.
        var path = Path.Combine(RepoRoot(), "game", "data", "techniques.csv");
        var parry = TechniqueCsv.Parse(File.ReadAllText(path)).Techniques.Single(t => t.Id == "timed_parry");
        Assert.True(parry.EarlyBlockFrames > 0, "the window needs block frames before the perfect ones");
        Assert.True(parry.ActiveFrames > parry.EarlyBlockFrames + parry.PerfectParryFrames, "the window needs block frames after the perfect ones");
        Assert.True(parry.RecoveryFrames > 0, "the parry needs a cooldown");
        Assert.Equal(Combat.ParryOutcome.Parried, Combat.Parry.Resolve(parry, parry.StartupFrames));
        Assert.Equal(Combat.ParryOutcome.PerfectParry, Combat.Parry.Resolve(parry, parry.PerfectParryStart));
        Assert.Equal(Combat.ParryOutcome.Parried, Combat.Parry.Resolve(parry, parry.PerfectParryStart + parry.PerfectParryFrames));
    }

    [Fact]
    public void Timed_parry_opens_in_2_frames_and_keeps_its_4_perfect_frames()
    {
        // Chan's balance patch: 2-frame wind-up, a 3-frame block before the perfect parry, the 4 perfect frames as they were.
        var path = Path.Combine(RepoRoot(), "game", "data", "techniques.csv");
        var parry = TechniqueCsv.Parse(File.ReadAllText(path)).Techniques.Single(t => t.Id == "timed_parry");
        Assert.Equal(2, parry.StartupFrames);
        Assert.Equal(3, parry.EarlyBlockFrames);
        Assert.Equal(4, parry.PerfectParryFrames);
        var rules = RulesCsv.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "game", "data", "rules.csv"))).Rules!;
        Assert.Equal(5, rules.ParryRecovery);
    }
}
