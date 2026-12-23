using System.Collections.Generic;
using System.Text;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// Every line the player reads, from game/text/strings.csv (one table, Chinese beside English: Chan, 2026-12-22). One language
/// per screen (brand guides/04-voice.md): Chinese for now, English once Chan has rewritten it. Names come from techniques.csv
/// and knacks.csv in Chinese. A key the file lacks is listed in <see cref="Missing"/> (the smoke check prints it).
/// </summary>
public static class Words
{
    public const string Path = "res://text/strings.csv";

    /// <summary>The language on screen. There is no option for it in the menus yet.</summary>
    public static bool Chinese { get; set; } = true;

    /// <summary>One line of the table: its two languages and whose Chinese it is (chan, draft, or sheet: a data sheet's name).</summary>
    public readonly record struct Line(string En, string Zh, string By);

    private static Dictionary<string, Line>? _table;
    private static readonly SortedSet<string> _missing = new();

    /// <summary>Keys asked for that strings.csv doesn't have.</summary>
    public static IReadOnlyCollection<string> Missing => _missing;

    /// <summary>How many keys strings.csv has (0 if it didn't load).</summary>
    public static int Count => Table.Count;

    public static IReadOnlyDictionary<string, Line> All => Table;

    private static Dictionary<string, Line> Table => _table ??= Load();

    private static Dictionary<string, Line> Load()
    {
        var table = new Dictionary<string, Line>();
        foreach (var cells in Rows(Path))
            if (cells.Count >= 4) table[cells[0].Trim()] = new Line(cells[1], cells[2], cells[3].Trim());
            else GD.PushWarning($"{Path}: '{cells[0]}' needs four cells (key,en,zh,by)");
        return table;
    }

    /// <summary>A text file's rows below its header, without the notes (# lines).</summary>
    public static List<List<string>> Rows(string path)
    {
        var rows = new List<List<string>>();
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushWarning($"{path} didn't open");
            return rows;
        }
        bool header = true;
        while (!file.EofReached())
        {
            var line = file.GetLine();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (!header) rows.Add(Cells(line));
            header = false;
        }
        return rows;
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

    /// <summary>The line for <paramref name="key"/> in the screen's language (the key itself if the file lacks it: noted as missing).</summary>
    public static string Of(string key)
    {
        if (Table.TryGetValue(key, out var line))
        {
            var text = Chinese ? line.Zh : line.En;
            if (text.Length > 0) return text;
        }
        _missing.Add(key);
        return key;
    }

    /// <summary>The line for <paramref name="key"/> with its {0}, {1} filled in.</summary>
    public static string Fill(string key, params object[] with) => string.Format(Of(key), with);

    /// <summary>A line about what happened: "<paramref name="key"/>.you" or ".it" (the opponent).</summary>
    public static string Told(string key, bool you, params object[] with) => Fill(key + (you ? ".you" : ".it"), with);

    /// <summary>Between two characters a line must not break at (a word joiner; the page leaves it out when it draws).</summary>
    public const char Join = '\u2060';

    /// <summary><paramref name="text"/> kept on one line: a name, or a label with its number.</summary>
    public static string Whole(string text) => string.Join(Join, text.ToCharArray());

    /// <summary>A number in a line: characters in Chinese (第三房), figures in English.</summary>
    public static string Number(int n) => Chinese ? Numeral(n) : n.ToString();

    /// <summary>第三房, Chamber 3.</summary>
    public static string Chamber(int n) => Fill("word.chamber", Number(n));

    /// <summary>二级, Lv2.</summary>
    public static string Level(int n) => Fill("word.level", Number(n));

    /// <summary>An A or B option's mark: 甲, 乙.</summary>
    public static string Option(char option) => Of(option == 'A' ? "word.option_a" : "word.option_b");

    /// <summary>
    /// A technique's name. In Chinese techniques.csv's own, without what follows it (铁砂掌 (iron palm), 罗汉拳 1 冲拳); in
    /// English its button move's (move.&lt;id&gt;).
    /// </summary>
    public static string Move(Technique t) => Chinese ? t.Name.Split(' ')[0] : Of("move." + t.Id);

    /// <summary>What a technique is (the box beside a choice).</summary>
    public static string MoveText(Technique t) => Of($"move.{t.Id}.text");

    /// <summary>What a command's hit does beyond striking (the command list's note).</summary>
    public static string Effect(CommandEffect e) => Of("effect." + e.ToString().ToLowerInvariant());

    public static string Knack(Knack k) => Chinese ? k.Name : Of("knack." + k.Id);

    /// <summary>A knack's mark in the choice menus: 窍 on a seal.</summary>
    public const string KnackSeal = "窍";

    /// <summary>What a knack does.</summary>
    public static string KnackText(Knack k) => Of($"knack.{k.Id}.text");

    /// <summary>What a level-up option does.</summary>
    public static string OptionText(SkillOption o) => Of(OptionKey(o));

    public static string OptionKey(SkillOption o) => $"up.{o.MoveId}.{o.Level}{o.Option}";

    public static string Category(Category c) => Of("category." + Key(c));

    /// <summary>The seal's character for a category (an icon in both languages).</summary>
    public static string Seal(Category c) => c switch
    {
        Shaolin36.Core.Data.Category.Waigong => "外", Shaolin36.Core.Data.Category.Neigong => "内",
        Shaolin36.Core.Data.Category.Qinggong => "轻", Shaolin36.Core.Data.Category.Dianxue => "点",
        Shaolin36.Core.Data.Category.Fangshen => "防", Shaolin36.Core.Data.Category.Qinna => "擒",
        _ => "炼",
    };

    public static string Door(DoorKind kind) => Of("door." + DoorKey(kind));

    private static string Key(Category c) => c.ToString().ToLowerInvariant();

    public static string DoorKey(DoorKind kind) => kind switch
    {
        DoorKind.LearnMove => "learn_move",
        DoorKind.SecretScroll => "secret_scroll",
        _ => kind.ToString().ToLowerInvariant(),
    };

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
