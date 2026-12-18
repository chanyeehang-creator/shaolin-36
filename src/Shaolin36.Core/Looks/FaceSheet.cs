using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Looks
{
    /// <summary>
    /// One of the face studio's controls (face.csv): an area of the head (an ellipsoid round <see cref="Centre"/>, its radii
    /// <see cref="Reach"/>) that moves <see cref="Value"/> millimetres along <see cref="Move"/> at its middle, easing to nothing
    /// at its edge. Positions are in the model's own space (metres: x toward his left, y up, z toward his face). A control off
    /// the midline (centre x not 0) works on both sides: the other side's area is its mirror and its move's x is mirrored too,
    /// so a plus x moves both sides outward.
    /// </summary>
    public sealed class FaceControl
    {
        public FaceControl(string name, string title, string group, int value, int min, int max, Vector3 centre, Vector3 reach, Vector3 move)
        {
            Name = name;
            Title = title;
            Group = group;
            Value = value;
            Min = min;
            Max = max;
            Centre = centre;
            Reach = reach;
            Move = move.LengthSquared() > 0 ? Vector3.Normalize(move) : move;
        }

        public string Name { get; }

        /// <summary>The name the studio shows (头宽 head width...).</summary>
        public string Title { get; }

        /// <summary>The heading it sits under in the studio.</summary>
        public string Group { get; }

        /// <summary>How far the area moves at its middle, in whole millimetres (0: the model as made).</summary>
        public int Value { get; }

        public int Min { get; }
        public int Max { get; }

        /// <summary>The middle of the area, metres (its right-hand side for a mirrored control is its mirror).</summary>
        public Vector3 Centre { get; }

        /// <summary>The area's radii, metres: past them the control moves nothing.</summary>
        public Vector3 Reach { get; }

        /// <summary>The way it moves (length 1).</summary>
        public Vector3 Move { get; }

        /// <summary>Works on both sides of the face (its centre is off the midline).</summary>
        public bool Mirrored => Math.Abs(Centre.X) > 1e-6f;

        /// <summary>The same control with another value.</summary>
        public FaceControl WithValue(int value) => new FaceControl(Name, Title, Group, value, Min, Max, Centre, Reach, Move);
    }

    /// <summary>The face studio's controls (game/data/face.csv), in the sheet's order. Look only: the 3D model's head takes them.</summary>
    public sealed class FaceSheet
    {
        private readonly List<FaceControl> _controls;

        public FaceSheet(IEnumerable<FaceControl> controls) => _controls = new List<FaceControl>(controls);

        public IReadOnlyList<FaceControl> Controls => _controls;

        public int Count => _controls.Count;

        public FaceControl? Find(string name)
        {
            foreach (var c in _controls)
                if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        /// <summary>How many controls are set to something other than 0.</summary>
        public int Edited
        {
            get
            {
                int n = 0;
                foreach (var c in _controls)
                    if (c.Value != 0) n++;
                return n;
            }
        }
    }

    /// <summary>
    /// Reads face.csv: "control,title,group,value,min,max,centre_x,centre_y,centre_z,reach_x,reach_y,reach_z,move_x,move_y,move_z".
    /// value, min and max are whole millimetres (min at most 0, max at least 0, value between them); centre and reach are
    /// centimetres in the model's space (reach over 0); move is a direction (not all 0). Bad rows are reported, never silently loaded.
    /// </summary>
    public static class FaceCsv
    {
        public static readonly string[] Columns =
        {
            "control", "title", "group", "value", "min", "max", "centre_x", "centre_y", "centre_z", "reach_x", "reach_y", "reach_z",
            "move_x", "move_y", "move_z",
        };

        /// <summary>Most a control may move, either way, in millimetres.</summary>
        public const int MaxMillimetres = 50;

        /// <summary>Farthest an area's centre may be from the model's origin, and largest its reach, in centimetres.</summary>
        public const int MaxCentimetres = 250;

        public sealed class Result
        {
            public Result(FaceSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            public FaceSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        /// <summary>A control's name: lower-case letters, digits and _, starting with a letter.</summary>
        public static bool IsName(string name)
        {
            if (name.Length == 0 || name[0] < 'a' || name[0] > 'z') return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var lines = CsvText.SplitLines(text);
            int headerIndex = -1;
            for (int i = 0; i < lines.Count; i++)
                if (!CsvText.IsBlankOrComment(lines[i])) { headerIndex = i; break; }
            if (headerIndex < 0)
            {
                errors.Add("line 1: file is empty, expected a header row");
                return new Result(null, errors);
            }
            var header = CsvText.SplitRow(lines[headerIndex]);
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            foreach (var name in Columns)
                if (!col.ContainsKey(name)) errors.Add($"line {headerIndex + 1}: missing column '{name}'");
            if (errors.Count > 0) return new Result(null, errors);

            var controls = new List<FaceControl>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                var rowErrors = new List<string>();
                string Cell(string name) => col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;

                int Whole(string name)
                {
                    var raw = Cell(name);
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && Math.Abs(v) <= MaxMillimetres) return v;
                    rowErrors.Add($"'{name}' must be a whole number of millimetres from -{MaxMillimetres} to {MaxMillimetres}, got '{raw}'");
                    return 0;
                }

                float Number(string name, float limit, bool positive)
                {
                    var raw = Cell(name);
                    if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !float.IsNaN(v) && Math.Abs(v) <= limit
                        && (!positive || v > 0)) return v;
                    rowErrors.Add(positive
                        ? $"'{name}' must be a number over 0, at most {limit}, got '{raw}'"
                        : $"'{name}' must be a number from -{limit} to {limit}, got '{raw}'");
                    return 0;
                }

                var name = Cell("control");
                if (!IsName(name)) rowErrors.Add($"'{name}' is not a control name (lower-case letters, digits and _)");
                var title = Cell("title");
                if (title.Length == 0) rowErrors.Add("'title' is empty: the studio shows it");
                var group = Cell("group");
                int value = Whole("value"), min = Whole("min"), max = Whole("max");
                if (rowErrors.Count == 0 && (min > 0 || max < 0))
                    rowErrors.Add($"min ({min}) must be at most 0 and max ({max}) at least 0, so 0 (the model as made) is always allowed");
                if (rowErrors.Count == 0 && (value < min || value > max))
                    rowErrors.Add($"value {value} is outside {min} to {max}");
                var centre = new Vector3(Number("centre_x", MaxCentimetres, false), Number("centre_y", MaxCentimetres, false),
                    Number("centre_z", MaxCentimetres, false)) / 100f;
                var reach = new Vector3(Number("reach_x", MaxCentimetres, true), Number("reach_y", MaxCentimetres, true),
                    Number("reach_z", MaxCentimetres, true)) / 100f;
                var move = new Vector3(Number("move_x", 1, false), Number("move_y", 1, false), Number("move_z", 1, false));
                if (rowErrors.Count == 0 && move.LengthSquared() < 1e-6f)
                    rowErrors.Add("move_x, move_y and move_z can't all be 0: the control needs a way to move");
                if (rowErrors.Count == 0 && !seen.Add(name))
                    rowErrors.Add($"control '{name}' is in the sheet twice");
                if (rowErrors.Count > 0)
                {
                    foreach (var e in rowErrors) errors.Add($"line {lineNo}: {e}");
                    continue;
                }
                controls.Add(new FaceControl(name.ToLowerInvariant(), title, group, value, min, max, centre, reach, move));
            }
            return new Result(errors.Count == 0 ? new FaceSheet(controls) : null, errors);
        }
    }
}
