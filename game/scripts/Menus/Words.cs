using System.Collections.Generic;
using System.Text;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// The words the menus show, from game/text/strings.csv (phase 8a): one language per screen (brand guides/04-voice.md), English
/// now; a zh column can be added later. A key the file lacks shows the game's own text and is listed in <see cref="Missing"/>
/// (the smoke check prints it).
/// </summary>
public static class Words
{
    public const string Path = "res://text/strings.csv";

    private static Dictionary<string, string>? _en;
    private static readonly SortedSet<string> _missing = new();

    /// <summary>Keys asked for that strings.csv doesn't have.</summary>
    public static IReadOnlyCollection<string> Missing => _missing;

    /// <summary>How many keys strings.csv has (0 if it didn't load).</summary>
    public static int Count => Table.Count;

    private static Dictionary<string, string> Table => _en ??= Load();

    private static Dictionary<string, string> Load()
    {
        var table = new Dictionary<string, string>();
        using var file = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushWarning($"{Path} didn't open: the menus show the game's own names");
            return table;
        }
        bool header = true;
        while (!file.EofReached())
        {
            var line = file.GetLine();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var cells = Cells(line);
            if (header)
            {
                header = false;
                continue;
            }
            if (cells.Count >= 2) table[cells[0].Trim()] = cells[1];
        }
        return table;
    }

    /// <summary>One CSV line's cells (quoted cells may hold commas; "" is a quote).</summary>
    private static List<string> Cells(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return cells;
    }

    /// <summary>The word for <paramref name="key"/>, or <paramref name="fallback"/> (and the key is noted as missing).</summary>
    public static string Of(string key, string? fallback = null)
    {
        if (Table.TryGetValue(key, out var word) && word.Length > 0) return word;
        _missing.Add(key);
        return fallback ?? key;
    }

    /// <summary>A technique's English name: its button move's (move.&lt;id&gt;), else the sheet's name.</summary>
    public static string Move(Technique t) => Of("move." + t.Id, t.Name);

    public static string Knack(Knack k) => Of("knack." + k.Id, k.Name);

    /// <summary>A knack's rules text (knacks.csv), its Chinese words in English.</summary>
    public static string KnackText(Knack k) => English(k.Text);

    public static string Category(Category c) => Of("category." + Key(c), c.ToString());

    /// <summary>What the category does (02-interface.md's table).</summary>
    public static string CategoryDoes(Category c) => Of("category." + Key(c) + ".does", "");

    /// <summary>The seal's character for a category (an icon in both languages).</summary>
    public static string Seal(Category c) => c switch
    {
        Shaolin36.Core.Data.Category.Waigong => "外", Shaolin36.Core.Data.Category.Neigong => "内",
        Shaolin36.Core.Data.Category.Qinggong => "轻", Shaolin36.Core.Data.Category.Dianxue => "点",
        Shaolin36.Core.Data.Category.Fangshen => "防", Shaolin36.Core.Data.Category.Qinna => "擒",
        _ => "炼",
    };

    public static string Door(DoorKind kind) => Of("door." + DoorKey(kind), kind.ToString());

    private static string Key(Category c) => c.ToString().ToLowerInvariant();

    private static string DoorKey(DoorKind kind) => kind switch
    {
        DoorKind.LearnMove => "learn_move",
        DoorKind.SecretScroll => "secret_scroll",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private static readonly (string zh, Category c)[] CategoryWords =
    {
        ("外功", Shaolin36.Core.Data.Category.Waigong), ("内功", Shaolin36.Core.Data.Category.Neigong),
        ("轻功", Shaolin36.Core.Data.Category.Qinggong), ("点穴", Shaolin36.Core.Data.Category.Dianxue),
        ("防身", Shaolin36.Core.Data.Category.Fangshen), ("擒拿", Shaolin36.Core.Data.Category.Qinna),
        ("炼气", Shaolin36.Core.Data.Category.Lianqi),
    };

    /// <summary>
    /// A sheet's English text (an upgrade's or a knack's) with the category words it names in Chinese (外功, 轻功...) put in
    /// English, so an English screen shows no Chinese.
    /// </summary>
    public static string English(string text)
    {
        foreach (var (zh, c) in CategoryWords)
            if (text.Contains(zh)) text = text.Replace(zh, Category(c));
        return text;
    }

    /// <summary>A chamber number in characters (一 ... 二十), for the chamber card's brush numeral and its vertical title.</summary>
    public static string Numeral(int n)
    {
        const string digits = "〇一二三四五六七八九";
        if (n <= 0) return "〇";
        if (n < 10) return digits[n].ToString();
        if (n < 20) return "十" + (n % 10 == 0 ? "" : digits[n % 10].ToString());
        if (n < 100) return digits[n / 10] + "十" + (n % 10 == 0 ? "" : digits[n % 10].ToString());
        return n.ToString();
    }
}
