using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// One change a skill option makes to a move: <see cref="Key"/> (one of <see cref="TechniqueUpgrades.Keys"/>) with
    /// <see cref="Value"/>, on every hit of the move's string or only on <see cref="Hit"/>.
    /// </summary>
    public sealed class UpgradeEffect
    {
        public UpgradeEffect(string key, int value, string? hit = null)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Value = value;
            Hit = string.IsNullOrEmpty(hit) ? null : hit;
        }

        public string Key { get; }
        public int Value { get; }

        /// <summary>The id of the one hit it changes, or null for every hit of the string.</summary>
        public string? Hit { get; }

        public override string ToString() => Hit == null ? $"{Key}={Value}" : $"{Key}@{Hit}={Value}";
    }

    /// <summary>
    /// One of the two choices at a skill level (Chan's Lv1-3 power-ups, docs/action list.docx): the move it belongs to, its
    /// level and letter, the text the player reads, and what it changes. An option with no effects isn't built yet.
    /// </summary>
    public sealed class SkillOption
    {
        public SkillOption(string moveId, int level, char option, string text, IReadOnlyList<UpgradeEffect> effects)
        {
            MoveId = moveId ?? throw new ArgumentNullException(nameof(moveId));
            Level = level;
            Option = option;
            Text = text ?? "";
            Effects = effects ?? Array.Empty<UpgradeEffect>();
        }

        /// <summary>The move on the button (the first hit of a string).</summary>
        public string MoveId { get; }

        /// <summary>1, 2 or 3.</summary>
        public int Level { get; }

        /// <summary>'A' or 'B'.</summary>
        public char Option { get; }

        public string Text { get; }

        public IReadOnlyList<UpgradeEffect> Effects { get; }

        /// <summary>False until its effects are on the sheet: a level is only offered when both its options are built.</summary>
        public bool IsBuilt => Effects.Count > 0;

        /// <summary>"Lv1 A".</summary>
        public string Label => $"Lv{Level} {Option}";
    }

    /// <summary>The skill-level sheet (game/data/upgrades.csv): every move's levels, two options each.</summary>
    public sealed class UpgradeSheet
    {
        private readonly List<SkillOption> _options;

        public UpgradeSheet(IEnumerable<SkillOption> options)
        {
            _options = (options ?? throw new ArgumentNullException(nameof(options))).ToList();
        }

        /// <summary>A sheet with no levels: nothing can level up.</summary>
        public static readonly UpgradeSheet Empty = new UpgradeSheet(Array.Empty<SkillOption>());

        public IReadOnlyList<SkillOption> Options => _options;

        /// <summary>The options of <paramref name="moveId"/> at <paramref name="level"/>, A first.</summary>
        public IReadOnlyList<SkillOption> At(string moveId, int level) =>
            _options.Where(o => o.MoveId == moveId && o.Level == level).OrderBy(o => o.Option).ToList();

        /// <summary>The highest level <paramref name="moveId"/> has on the sheet (0 = none).</summary>
        public int MaxLevel(string moveId) => _options.Where(o => o.MoveId == moveId).Select(o => o.Level).DefaultIfEmpty(0).Max();

        /// <summary>True if both options of <paramref name="moveId"/>'s <paramref name="level"/> are built.</summary>
        public bool IsReady(string moveId, int level)
        {
            var at = At(moveId, level);
            return at.Count == 2 && at.All(o => o.IsBuilt);
        }

        /// <summary>
        /// Problems with the sheet against the techniques it names: unknown moves or later hits of a string, levels that aren't
        /// 1, 2, 3 ... in order, a level without exactly an A and a B, effects on a hit that isn't the move's. Empty when it's fine.
        /// </summary>
        public List<string> Check(TechniqueBook book)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            var errors = new List<string>();
            var laterHits = new HashSet<string>(book.All.Where(t => t.HasNext).Select(t => t.Next), StringComparer.Ordinal);
            foreach (var move in _options.Select(o => o.MoveId).Distinct())
            {
                var t = book.Find(move);
                if (t == null)
                {
                    errors.Add($"{move}: no such technique in techniques.csv");
                    continue;
                }
                if (laterHits.Contains(move)) errors.Add($"{move}: a later hit of a string; levels go on the move on the button (its first hit)");
                if (t.Air) errors.Add($"{move}: a jump's air move; its levels are the jump's (纵云梯)");
                var hits = new HashSet<string>(StringComparer.Ordinal);
                for (var hit = t; hit != null; hit = hit.HasNext ? book.Find(hit.Next) : null) hits.Add(hit.Id);
                int max = MaxLevel(move);
                for (int level = 1; level <= max; level++)
                {
                    var at = At(move, level);
                    if (at.Count != 2 || at[0].Option != 'A' || at[1].Option != 'B')
                        errors.Add($"{move} Lv{level}: needs exactly one option A and one option B");
                }
                bool hitsOk = true;
                foreach (var o in _options.Where(o => o.MoveId == move))
                    foreach (var e in o.Effects)
                        if (e.Hit != null && !hits.Contains(e.Hit))
                        {
                            errors.Add($"{move} {o.Label}: {e} names '{e.Hit}', which isn't a hit of {move}'s string");
                            hitsOk = false;
                        }
                if (hitsOk) CheckPaths(book, t, max, errors);
            }
            return errors;
        }

        /// <summary>Every way through the move's levels (A or B at each) must make hits the game accepts.</summary>
        private void CheckPaths(TechniqueBook book, Technique move, int max, List<string> errors)
        {
            var paths = new List<List<SkillOption>> { new List<SkillOption>() };
            for (int level = 1; level <= max; level++)
            {
                var at = At(move.Id, level);
                paths = paths.SelectMany(p => at.Select(o => new List<SkillOption>(p) { o })).ToList();
            }
            foreach (var path in paths)
            {
                var effects = path.SelectMany(o => o.Effects).ToList();
                for (var hit = move; hit != null; hit = hit.HasNext ? book.Find(hit.Next) : null)
                {
                    var mine = effects.Where(e => e.Hit == null || e.Hit == hit.Id).ToList();
                    if (mine.Count == 0) continue;
                    try
                    {
                        TechniqueUpgrades.Apply(hit, mine);
                    }
                    catch (ArgumentException ex)
                    {
                        errors.Add($"{move.Id} {string.Join(" > ", path.Select(o => o.Label))}: {hit.Id} can't take it ({ex.Message})");
                        return;
                    }
                }
            }
        }
    }

    /// <summary>Reads the skill-level sheet: a header 'move,level,option,text,effects', then one row per option.</summary>
    public static class UpgradeCsv
    {
        public sealed class Result
        {
            public Result(UpgradeSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public UpgradeSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static readonly string[] Columns = { "move", "level", "option", "text", "effects" };

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var options = new List<SkillOption>();
            var lines = CsvText.SplitLines(text);
            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add("line 1: file is empty, expected a header row 'move,level,option,text,effects'");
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
                string move = cells[0];
                if (move.Length == 0) { errors.Add($"line {lineNo}: no move id"); continue; }
                if (!int.TryParse(cells[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) || level < 1)
                {
                    errors.Add($"line {lineNo} (level): a whole number 1 or more, got '{cells[1]}'");
                    continue;
                }
                if (cells[2] != "A" && cells[2] != "B")
                {
                    errors.Add($"line {lineNo} (option): A or B, got '{cells[2]}'");
                    continue;
                }
                char option = cells[2][0];
                string key = $"{move} {level}{option}";
                if (seen.TryGetValue(key, out int first)) { errors.Add($"line {lineNo}: {move} Lv{level} {option} again (first on line {first})"); continue; }
                seen[key] = lineNo;
                var effects = new List<UpgradeEffect>();
                foreach (var token in cells[4].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var effect = ParseEffect(token, out string? problem);
                    if (effect == null) errors.Add($"line {lineNo} (effects): {problem}");
                    else effects.Add(effect);
                }
                options.Add(new SkillOption(move, level, option, cells[3], effects));
            }
            return errors.Count == 0 ? new Result(new UpgradeSheet(options), errors) : new Result(null, errors);
        }

        /// <summary>One effect: key=value or key@hit_id=value.</summary>
        public static UpgradeEffect? ParseEffect(string token, out string? problem)
        {
            problem = null;
            int eq = token.IndexOf('=');
            if (eq <= 0)
            {
                problem = $"'{token}' is not key=value or key@hit=value";
                return null;
            }
            string left = token.Substring(0, eq), raw = token.Substring(eq + 1);
            int at = left.IndexOf('@');
            string key = at < 0 ? left : left.Substring(0, at);
            string? hit = at < 0 ? null : left.Substring(at + 1);
            if (!TechniqueUpgrades.Keys.Contains(key))
            {
                problem = $"'{key}' is not an effect ({string.Join(" ", TechniqueUpgrades.Keys)})";
                return null;
            }
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < 0)
            {
                problem = $"'{token}': the value must be a whole number 0 or more";
                return null;
            }
            if (key.EndsWith("_pct", StringComparison.Ordinal) && value == 0)
            {
                problem = $"'{token}': a percentage of 0 would wipe the number out (100 = unchanged)";
                return null;
            }
            if (TechniqueUpgrades.Switches.Contains(key) && value > 1)
            {
                problem = $"'{token}': 1 to switch it on, 0 to switch it off";
                return null;
            }
            return new UpgradeEffect(key, value, hit);
        }
    }
}
