using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// The 13 窍门 knacks the game knows (Chan, docs/action list.docx): passive effects the player finds in a run at the 顿悟之房
    /// Awakening door, gone when a new run starts. Each id's numbers sit on knacks.csv under the keys <see cref="KeysOf"/> names.
    /// </summary>
    public static class KnackIds
    {
        /// <summary>无招如意: in a chain window, an attack the chain numbers don't allow chains anyway, from its first hit, for qi_cost Qi.</summary>
        public const string WuzhaoRuyi = "wuzhao_ruyi";
        /// <summary>山穷仙境: running out of stamina with min_qi Qi or more turns all of it into stamina_pct as much stamina.</summary>
        public const string ShanqiongXianjing = "shanqiong_xianjing";
        /// <summary>身轻如燕: the quick step and 轻功 cost stamina_pct of their stamina.</summary>
        public const string ShenqingRuyan = "shenqing_ruyan";
        /// <summary>破功厉拳: every 外功 hit (landed or blocked) drains drain_stamina_pct of the opponent's max stamina.</summary>
        public const string PogongLiquan = "pogong_liquan";
        /// <summary>擒王气崩: every damaging 擒拿 hit drains drain_qi_pct of the opponent's Qi.</summary>
        public const string QinwangQibeng = "qinwang_qibeng";
        /// <summary>擒龙震魄 (Chan, 2026-12-25; draft name): grabs take stun, stun_pct of what their weight would.</summary>
        public const string QinlongZhenpo = "qinlong_zhenpo";
        /// <summary>阳气神功: a win heals heal_pct of max HP.</summary>
        public const string YangqiShengong = "yangqi_shengong";
        /// <summary>濒死逢生: once a chamber, at 0 HP, all your Qi drains and heals heal_pct of it.</summary>
        public const string BinsiFengsheng = "binsi_fengsheng";
        /// <summary>内劲惊天: with Qi at qi_pct of max or more, 内功 costs no stamina.</summary>
        public const string NeijinJingtian = "neijin_jingtian";
        /// <summary>解穴奇才: 点穴 effects on you last duration_pct as long.</summary>
        public const string JiexueQicai = "jiexue_qicai";
        /// <summary>绝境坚金: at hp_pct of max HP or less, 防身 costs stamina_pct of its stamina.</summary>
        public const string JuejingJianjin = "juejing_jianjin";
        /// <summary>气若泰山: hits during a 炼气's wind-up and channel deal damage_taken_pct of their damage.</summary>
        public const string QiruoTaishan = "qiruo_taishan";
        /// <summary>睿眼看破: just dodge, parry and perfect clash windows are window_pct as long.</summary>
        public const string RuiyanKanpo = "ruiyan_kanpo";

        /// <summary>The values written in Qi icons (qi_cost=1, min_qi=3); they come in tenths of an icon (<see cref="QiIcons"/>).</summary>
        public static readonly IReadOnlyCollection<string> QiKeys = new HashSet<string>(StringComparer.Ordinal) { "qi_cost", "min_qi" };

        private static readonly Dictionary<string, string[]> Keys = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [WuzhaoRuyi] = new[] { "qi_cost" },
            [ShanqiongXianjing] = new[] { "min_qi", "stamina_pct" },
            [ShenqingRuyan] = new[] { "stamina_pct" },
            [PogongLiquan] = new[] { "drain_stamina_pct" },
            [QinwangQibeng] = new[] { "drain_qi_pct" },
            [QinlongZhenpo] = new[] { "stun_pct" },
            [YangqiShengong] = new[] { "heal_pct" },
            [BinsiFengsheng] = new[] { "heal_pct" },
            [NeijinJingtian] = new[] { "qi_pct" },
            [JiexueQicai] = new[] { "duration_pct" },
            [JuejingJianjin] = new[] { "hp_pct", "stamina_pct" },
            [QiruoTaishan] = new[] { "damage_taken_pct" },
            [RuiyanKanpo] = new[] { "window_pct" },
        };

        /// <summary>The knacks whose effect the game plays so far: only these are offered. All of them (phase 6c).</summary>
        private static readonly HashSet<string> Built = new HashSet<string>(Keys.Keys, StringComparer.Ordinal);

        /// <summary>Every knack id, in the doc's order.</summary>
        public static IReadOnlyCollection<string> All => Keys.Keys;

        public static bool IsKnown(string id) => Keys.ContainsKey(id ?? "");

        /// <summary>The numbers <paramref name="id"/> needs on the sheet.</summary>
        public static IReadOnlyList<string> KeysOf(string id) =>
            Keys.TryGetValue(id ?? "", out var k) ? k : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>True once the game plays <paramref name="id"/>'s effect.</summary>
        public static bool IsBuilt(string id) => Built.Contains(id ?? "");
    }

    /// <summary>One 窍门 knack from knacks.csv: its numbers, the categories it works with, and the text the player reads.</summary>
    public sealed class Knack
    {
        private readonly Dictionary<string, int> _values;

        public Knack(string id, string name, IReadOnlyDictionary<string, int> values, IReadOnlyList<Category> favours, string text)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _values = new Dictionary<string, int>((IDictionary<string, int>)(values ?? throw new ArgumentNullException(nameof(values))), StringComparer.Ordinal);
            Favours = favours ?? Array.Empty<Category>();
            Text = text ?? "";
        }

        public string Id { get; }

        /// <summary>The name the player reads, such as 无招如意.</summary>
        public string Name { get; }

        /// <summary>What it does, for the player.</summary>
        public string Text { get; }

        /// <summary>The move categories it works with; empty = it helps whatever you know.</summary>
        public IReadOnlyList<Category> Favours { get; }

        public IReadOnlyDictionary<string, int> Values => _values;

        /// <summary>The number under <paramref name="key"/> (one of <see cref="KnackIds.KeysOf"/>).</summary>
        public int Value(string key) =>
            _values.TryGetValue(key, out int v) ? v : throw new KeyNotFoundException($"{Id} has no '{key}' on knacks.csv");

        /// <summary>True once the game plays its effect: only built knacks are offered.</summary>
        public bool IsBuilt => KnackIds.IsBuilt(Id);

        /// <summary>True if it works with what you know: it favours nothing in particular, or one of <paramref name="known"/>.</summary>
        public bool WorksWith(IEnumerable<Category> known) => Favours.Count == 0 || Favours.Any(known.Contains);

        public override string ToString() => $"{Name} ({Id})";
    }

    /// <summary>The 窍门 sheet (game/data/knacks.csv): one row per knack.</summary>
    public sealed class KnackSheet
    {
        private readonly List<Knack> _knacks;

        public KnackSheet(IEnumerable<Knack> knacks)
        {
            _knacks = (knacks ?? throw new ArgumentNullException(nameof(knacks))).ToList();
        }

        /// <summary>A sheet with no knacks: the Awakening door never comes up.</summary>
        public static readonly KnackSheet Empty = new KnackSheet(Array.Empty<Knack>());

        public IReadOnlyList<Knack> All => _knacks;

        public Knack? Find(string id) => _knacks.FirstOrDefault(k => k.Id == id);

        /// <summary>Problems a parse can't see on its own: a knack the game knows with no row. Empty when it's fine.</summary>
        public List<string> Check() =>
            KnackIds.All.Where(id => Find(id) == null).Select(id => $"{id}: a 窍门 the game knows, but it has no row").ToList();
    }

    /// <summary>Reads the 窍门 sheet: a header 'id,name,values,favours,text', then one row per knack.</summary>
    public static class KnackCsv
    {
        public sealed class Result
        {
            public Result(KnackSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public KnackSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static readonly string[] Columns = { "id", "name", "values", "favours", "text" };

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var knacks = new List<Knack>();
            var lines = CsvText.SplitLines(text);
            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add($"line 1: file is empty, expected a header row '{string.Join(",", Columns)}'");
                return new Result(null, errors);
            }
            var header = CsvText.SplitRow(lines[headerIndex]).Select(h => h.Trim()).ToList();
            if (header.Count < Columns.Length || !Columns.SequenceEqual(header.Take(Columns.Length)))
            {
                errors.Add($"line {headerIndex + 1}: header must start with '{string.Join(",", Columns)}'");
                return new Result(null, errors);
            }

            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]).Select(c => c.Trim()).ToList();
                while (cells.Count < Columns.Length) cells.Add("");
                string id = cells[0];
                if (!KnackIds.IsKnown(id))
                {
                    errors.Add($"line {lineNo} (id): '{id}' is not a 窍门 the game knows ({string.Join(" ", KnackIds.All)})");
                    continue;
                }
                if (seen.TryGetValue(id, out int first))
                {
                    errors.Add($"line {lineNo}: {id} again (first on line {first})");
                    continue;
                }
                seen[id] = lineNo;
                if (cells[1].Length == 0) errors.Add($"line {lineNo} (name): {id} needs a name");

                var values = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var token in cells[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = token.IndexOf('=');
                    string key = eq > 0 ? token.Substring(0, eq) : token;
                    int value = 0;
                    bool qi = eq > 0 && KnackIds.QiKeys.Contains(key);
                    if (eq <= 0 || (qi ? !QiIcons.TryParse(token.Substring(eq + 1), out value)
                        : !int.TryParse(token.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || value < 0))
                    {
                        errors.Add(qi ? $"line {lineNo} (values): '{token}': {key} must be {QiIcons.Expected}"
                            : $"line {lineNo} (values): '{token}' is not key=N with N a whole number 0 or more");
                        continue;
                    }
                    if (!KnackIds.KeysOf(id).Contains(key))
                    {
                        errors.Add($"line {lineNo} (values): {id} has no '{key}' (it takes: {string.Join(" ", KnackIds.KeysOf(id))})");
                        continue;
                    }
                    if (values.ContainsKey(key))
                    {
                        errors.Add($"line {lineNo} (values): '{key}' twice");
                        continue;
                    }
                    if (key.EndsWith("_pct", StringComparison.Ordinal) && value == 0)
                    {
                        errors.Add($"line {lineNo} (values): '{token}': a percentage of 0 does nothing");
                        continue;
                    }
                    values[key] = value;
                }
                foreach (var key in KnackIds.KeysOf(id))
                    if (!values.ContainsKey(key) && cells[2].IndexOf(key + "=", StringComparison.Ordinal) < 0)
                        errors.Add($"line {lineNo} (values): {id} needs '{key}=N'");

                var favours = new List<Category>();
                foreach (var name in cells[3].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (TechniqueCsv.TryParseCategory(name, out var c)) favours.Add(c);
                    else errors.Add($"line {lineNo} (favours): '{name}' is not a category (waigong neigong qinggong dianxue fangshen qinna lianqi)");
                }
                if (cells[4].Length == 0) errors.Add($"line {lineNo} (text): {id} needs the text the player reads");
                knacks.Add(new Knack(id, cells[1], values, favours, cells[4]));
            }
            return errors.Count == 0 ? new Result(new KnackSheet(knacks), errors) : new Result(null, errors);
        }
    }
}
