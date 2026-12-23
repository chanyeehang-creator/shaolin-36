using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Shaolin36.Core.Data;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// The boot check's look at the game's words (scripts/smoke.sh): every line has its Chinese and no English in it, everything the
/// data sheets name has a line, and the game's own fonts hold every character.
/// </summary>
public static class WordCheck
{
    /// <summary>What is wrong; <paramref name="notes"/>: what is only worth knowing (counts, lines to read again).</summary>
    public static List<string> Run(IReadOnlyList<Technique> techniques, UpgradeSheet upgrades, KnackSheet knacks, out List<string> notes)
    {
        var problems = new List<string>();
        notes = new List<string>();
        var english = new Regex("[A-Za-z]+");
        foreach (var (key, line) in Words.All)
        {
            if (line.By is not ("chan" or "draft" or "sheet")) problems.Add($"{key}: by is '{line.By}' (chan, draft or sheet)");
            if (line.En.Length == 0) problems.Add($"{key}: no English");
            if (line.By != "sheet" && line.Zh.Length == 0) problems.Add($"{key}: no Chinese");
            foreach (Match m in english.Matches(line.Zh))
                if (m.Value != "F") problems.Add($"{key}: English in the Chinese line ({m.Value})");   // (F9, F11: key names)
        }
        // Everything the sheets name.
        foreach (var t in techniques.Where(t => Array.IndexOf(Arena.ButtonMoves, t.Id) >= 0))
        {
            Words.Move(t);
            Words.MoveText(t);
            for (int level = 1; level <= upgrades.MaxLevel(t.Id); level++)
                foreach (var o in upgrades.At(t.Id, level))
                {
                    Words.OptionText(o);
                    Stale(Words.OptionKey(o), o.Text, notes);
                }
        }
        foreach (var k in knacks.All)
        {
            Words.KnackText(k);
            Stale($"knack.{k.Id}.text", k.Text, notes);
        }
        foreach (var kind in Enum.GetValues<DoorKind>())
        {
            Words.Door(kind);
            Words.Of("gives." + Words.DoorKey(kind));
        }
        foreach (var e in Enum.GetValues<CommandEffect>()) Words.Effect(e);
        Words.Of("word.hold");
        Words.Of("word.or");
        foreach (var c in Enum.GetValues<Category>()) Words.Category(c);
        foreach (var key in Words.Missing) problems.Add($"{key}: not in {Words.Path}");
        if (Tips.All.Count == 0) problems.Add($"no tips in {Tips.Path}");
        foreach (var t in Tips.All)
        {
            if (t.En.Length == 0 || t.Zh.Length == 0) problems.Add($"tip {t.Id}: needs its English and its Chinese");
            if (t.Zh.Length > 40) problems.Add($"tip {t.Id}: {t.Zh.Length} characters, more than two lines hold (40)");
            foreach (Match m in english.Matches(t.Zh)) problems.Add($"tip {t.Id}: English in the Chinese line ({m.Value})");
        }
        foreach (var twice in Tips.All.GroupBy(t => t.Id).Where(g => g.Count() > 1)) problems.Add($"tip {twice.Key} is there {twice.Count()} times");
        // Every tip once before any comes again, and never the same one twice running.
        var order = new Tips(1);
        var shown = Enumerable.Range(0, Tips.All.Count * 3).Select(_ => order.Next()).ToList();
        for (int i = 0; i < shown.Count; i += Tips.All.Count)
            if (shown.Skip(i).Take(Tips.All.Count).Distinct().Count() != Tips.All.Select(t => t.Text).Distinct().Count()) problems.Add("a tip came again before all were shown");
        for (int i = 1; i < shown.Count; i++)
            if (Tips.All.Count > 1 && shown[i] == shown[i - 1]) problems.Add("the same tip twice running");
        notes.Add($"{Tips.All.Count} tips ({Tips.All.Count(t => t.By == "draft")} drafts)");
        Fonts(techniques, knacks, problems, notes);
        notes.Add($"{Words.Count} lines in strings.csv: {By("chan")} Chan's, {By("draft")} drafts, {By("sheet")} named by the sheets");
        return problems;
    }

    private static int By(string who) => Words.All.Values.Count(l => l.By == who);

    /// <summary>The sheet's English has changed since the Chinese was written: that line wants reading again.</summary>
    private static void Stale(string key, string sheet, List<string> notes)
    {
        if (Words.All.TryGetValue(key, out var line) && line.En != sheet) notes.Add($"{key}: the data sheet now says \"{sheet}\": check its Chinese");
    }

    /// <summary>
    /// The characters each font lacks. Voice and System set any line; Brush only cuts seals and the chamber card's title.
    /// </summary>
    private static void Fonts(IReadOnlyList<Technique> techniques, KnackSheet knacks, List<string> problems, List<string> notes)
    {
        var all = new SortedSet<char>(Words.All.Values.SelectMany(l => l.Zh));
        foreach (var t in techniques) all.UnionWith(Words.Move(t));
        foreach (var k in knacks.All) all.UnionWith(k.Name);
        foreach (var t in Tips.All) all.UnionWith(t.Zh);
        var brush = new SortedSet<char>("卅六窍");
        foreach (var c in Enum.GetValues<Category>()) brush.UnionWith(Words.Seal(c));
        for (int n = 1; n <= 20; n++) brush.UnionWith(Words.Chamber(n));
        foreach (var family in Enum.GetValues<Brand.Family>())
        {
            var file = BrandTheme.File(family);
            string Lacks(IEnumerable<char> chars) => string.Concat(chars.Where(c => !char.IsWhiteSpace(c) && !file.HasChar(c)));
            var lacks = Lacks(all);
            notes.Add($"{file.GetFontName()} ({family}): {all.Count} characters in the table, " + (lacks.Length == 0 ? "all there" : $"lacks {lacks}"));
            var needed = family == Brand.Family.Brush ? Lacks(brush) : lacks;
            if (needed.Length > 0) problems.Add($"{file.GetFontName()} lacks characters the game sets in it: {needed}");
        }
    }
}
