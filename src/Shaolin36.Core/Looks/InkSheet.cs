using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;

namespace Shaolin36.Core.Looks
{
    /// <summary>One brush mark (ink.csv): what an event of the feel sheet throws on the page. Look only.</summary>
    public sealed class InkRow
    {
        public InkRow(FeelEvent? @event, Weight? weight, string shape, int sizePct, int drops, int lifeFrames, string accent, bool floor)
        {
            Event = @event;
            Weight = weight;
            Shape = shape;
            SizePct = sizePct;
            Drops = drops;
            LifeFrames = lifeFrames;
            Accent = accent;
            Floor = floor;
        }

        /// <summary>The feel sheet's event; null = a strike's trail (<see cref="InkSheet.Trail"/>) or the knockout's spill.</summary>
        public FeelEvent? Event { get; }

        /// <summary>The weight of strike this row is for; null = any.</summary>
        public Weight? Weight { get; }

        /// <summary>The sheet its picture comes from (scripts/ink_atlas.py): a, b...</summary>
        public string Shape { get; }

        /// <summary>How much ink: a solid round blot this % of the event's spark in radius holds as much.</summary>
        public int SizePct { get; }

        public int Drops { get; }

        /// <summary>Frames of the fight's own time until it is gone.</summary>
        public int LifeFrames { get; }

        /// <summary>The pigment some of its droplets take, or "" for ink only.</summary>
        public string Accent { get; }

        public bool Floor { get; }
    }

    /// <summary>The ink sheet (game/data/ink.csv). An event without a row has no mark yet.</summary>
    public sealed class InkSheet
    {
        public const int MaxDrops = 32;
        public const int MaxLife = 20;
        /// <summary>A wall's splat may last longer (Chan's brief).</summary>
        public const int MaxSplatLife = 40;
        /// <summary>A just dodge's afterimage lasts through its slow motion.</summary>
        public const int MaxOutlineLife = 60;
        public const int MinSize = 10, MaxSize = 1000;
        public static readonly string[] Columns = { "event", "weight", "shape", "size", "drops", "life", "accent", "floor" };
        public static readonly string[] Shapes = { "a", "b", DropsOnly, Cross, Close, Apart, Meet, Dust, Blast, Splat, Outline };
        /// <summary>No burst: the blow didn't go in (armor, poise that held, a block, a parry), so only droplets fly off the contact point (Chan).</summary>
        public const string DropsOnly = "none";
        /// <summary>Two brush arcs crossing (a clash), closing from both sides (a grab), or thrown apart (one broken).</summary>
        public const string Cross = "cross", Close = "close", Apart = "apart";
        /// <summary>Two bursts flattened against each other, a line of bare paper between them, its edges in the row's accent (energy moves cancelling).</summary>
        public const string Meet = "meet";
        /// <summary>Hairlines sweeping out low over the floor (a body landing).</summary>
        public const string Dust = "dust";
        /// <summary>The explosion (an enemy's stun gauge broken, an enemy beaten).</summary>
        public const string Blast = "blast";
        /// <summary>Flat against the edge of the floor, running down (a body slammed into the wall).</summary>
        public const string Splat = "splat";
        /// <summary>No ink where the strike passed: the dodger's contour, left standing (your just dodge). Its size is the line's width, % of the fighters' own.</summary>
        public const string Outline = "outline";
        /// <summary>The row, and its shape, of the ink spreading under the one beaten: its size is its radius in cm.</summary>
        public const string Spill = "spill";
        /// <summary>The spark (cm) a row's size is measured against when its event has none in feel.csv (a grab): a light hit's.</summary>
        public const int NoSparkCm = 25;
        /// <summary>The trail rows' event, and the shapes a trail can have.</summary>
        public const string TrailEvent = "trail";
        public static readonly string[] TrailShapes = { "claw", "thin", "broad" };
        public static readonly string[] Accents = { "gamboge", "azurite" };

        private readonly List<InkRow> _rows;

        public InkSheet(IEnumerable<InkRow> rows) => _rows = new List<InkRow>(rows);

        public IReadOnlyList<InkRow> Rows => _rows;

        /// <summary>The trail a strike of <paramref name="weight"/> leaves along its path; null if none (a light one).</summary>
        public InkRow? Trail(Weight weight)
        {
            foreach (var row in _rows)
                if (row.Event == null && row.Weight == weight) return row;
            return null;
        }

        /// <summary>The ink that spreads under the one beaten; null if none.</summary>
        public InkRow? SpillRow => _rows.Find(r => r.Shape == Spill);

        /// <summary>The mark for <paramref name="e"/> by a strike of <paramref name="weight"/>: its own weight's row, else the event's; null if none.</summary>
        public InkRow? For(FeelEvent e, Weight weight)
        {
            InkRow? any = null;
            foreach (var row in _rows)
            {
                if (row.Event != e) continue;
                if (row.Weight == weight) return row;
                if (row.Weight == null) any = row;
            }
            return any;
        }
    }

    /// <summary>Reads and checks the ink sheet. Bad rows are reported, never loaded.</summary>
    public static class InkCsv
    {
        public sealed class Result
        {
            public Result(InkSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public InkSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var rows = new List<InkRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var lines = CsvText.SplitLines(text);
            int head = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (head < 0)
            {
                errors.Add($"line 1: file is empty, expected a header row '{string.Join(",", InkSheet.Columns)}'");
                return new Result(null, errors);
            }
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var header = CsvText.SplitRow(lines[head]);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            foreach (var name in InkSheet.Columns)
                if (!col.ContainsKey(name)) errors.Add($"line {head + 1}: missing column '{name}'");
            if (errors.Count > 0) return new Result(null, errors);

            for (int i = head + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int line = i + 1, before = errors.Count;
                var cells = CsvText.SplitRow(lines[i]);
                string Cell(string name) => col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;
                var id = Cell("event");
                int Number(string name, int min, int max)
                {
                    if (int.TryParse(Cell(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max) return v;
                    errors.Add($"line {line} ({id}, {name}): must be a whole number from {min} to {max}, got '{Cell(name)}'");
                    return min;
                }

                bool trail = id == InkSheet.TrailEvent, spill = id == InkSheet.Spill;
                FeelEvent e = default;
                if (!trail && !spill && !FeelSheet.EventNames.TryGetValue(id, out e))
                    errors.Add($"line {line}: unknown event '{id}' (expected {InkSheet.TrailEvent}, {InkSheet.Spill} or one of {string.Join(", ", FeelSheet.EventNames.Keys)})");
                Weight? weight = null;
                switch (Cell("weight"))
                {
                    case "": break;
                    case "light": weight = Weight.Light; break;
                    case "medium": weight = Weight.Medium; break;
                    case "heavy": weight = Weight.Heavy; break;
                    default: errors.Add($"line {line} ({id}, weight): must be light, medium, heavy or empty, got '{Cell("weight")}'"); break;
                }
                if (trail && weight == null) errors.Add($"line {line} ({id}, weight): a trail's row needs its strike's weight");
                var shape = Cell("shape");
                var shapes = trail ? InkSheet.TrailShapes : spill ? new[] { InkSheet.Spill } : InkSheet.Shapes;
                if (Array.IndexOf(shapes, shape) < 0)
                    errors.Add($"line {line} ({id}, shape): unknown shape '{shape}' (expected one of {string.Join(", ", shapes)})");
                int size = Number("size", InkSheet.MinSize, InkSheet.MaxSize);
                int drops = Number("drops", 0, InkSheet.MaxDrops);
                int life = Number("life", 1, shape == InkSheet.Splat ? InkSheet.MaxSplatLife : shape == InkSheet.Outline ? InkSheet.MaxOutlineLife : InkSheet.MaxLife);
                var accent = Cell("accent");
                if (accent.Length > 0 && Array.IndexOf(InkSheet.Accents, accent) < 0)
                    errors.Add($"line {line} ({id}, accent): must be {string.Join(", ", InkSheet.Accents)} or empty, got '{accent}'");
                if (!bool.TryParse(Cell("floor"), out var floor))
                    errors.Add($"line {line} ({id}, floor): must be true or false, got '{Cell("floor")}'");
                if (!seen.Add(id + "/" + Cell("weight")))
                    errors.Add($"line {line}: a second row for '{id}' {Cell("weight")}".TrimEnd());
                if (errors.Count == before) rows.Add(new InkRow(trail || spill ? (FeelEvent?)null : e, weight, shape, size, drops, life, accent, floor));
            }
            return new Result(errors.Count == 0 ? new InkSheet(rows) : null, errors);
        }
    }
}
