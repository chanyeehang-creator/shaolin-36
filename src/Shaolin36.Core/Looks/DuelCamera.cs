using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Looks
{
    /// <summary>One end of the boss camera (a row of duel_camera.csv): the picture when the two are this far apart. Look only.</summary>
    public sealed class DuelView
    {
        public DuelView(float gap, float turn, float height, float distance, float lookHeight, float lens, float pace)
        {
            Gap = gap;
            Turn = turn;
            Height = height;
            Distance = distance;
            LookHeight = lookHeight;
            Lens = lens;
            Pace = pace;
        }

        /// <summary>How far apart the two are (cm) for this picture.</summary>
        public float Gap { get; }
        /// <summary>Degrees round the fight: 0 behind you, 90 beside the two on your right.</summary>
        public float Turn { get; }
        /// <summary>How high the camera is (cm).</summary>
        public float Height { get; }
        /// <summary>How far it is from the middle of the two, along the floor (cm).</summary>
        public float Distance { get; }
        /// <summary>How high the spot it looks at is, between the two (cm).</summary>
        public float LookHeight { get; }
        /// <summary>Its opening (degrees).</summary>
        public float Lens { get; }
        /// <summary>How quickly it goes toward this picture: the % of the way left that it covers in a tenth of a second.</summary>
        public float Pace { get; }
    }

    /// <summary>
    /// The camera of a mini boss's and the boss's fight (Chan, 2026-12-26): behind your shoulder while the two are far apart, coming
    /// round beside them and nearer as they close in (game/data/duel_camera.csv: far and near). Look only: no rule reads it.
    /// </summary>
    public sealed class DuelCamera
    {
        /// <summary>How much of the half picture a fighter may stand out from its middle (the gauges and buttons have the rest).</summary>
        private const float FitShare = 0.6f;

        public DuelCamera(DuelView far, DuelView near)
        {
            Far = far;
            Near = near;
        }

        public DuelView Far { get; }
        public DuelView Near { get; }

        /// <summary>How near the picture should be, 0 (far) to 1 (near), with the two <paramref name="gapCm"/> apart.</summary>
        public float Closeness(float gapCm) => Math.Max(0, Math.Min(1, (Far.Gap - gapCm) / (Far.Gap - Near.Gap)));

        /// <summary>
        /// The closeness after <paramref name="seconds"/> more: eased toward the gap's own, at the pace of the picture it goes to, so a
        /// push or a hop back doesn't swing the camera.
        /// </summary>
        public float Step(float closeness, float gapCm, float seconds)
        {
            float to = Closeness(gapCm);
            float keep = 1 - (to > closeness ? Near.Pace : Far.Pace) / 100f;
            return to + (closeness - to) * (float)Math.Pow(keep, seconds * 10);
        }

        /// <summary>The picture at <paramref name="closeness"/>, between the two of the sheet.</summary>
        public DuelView At(float closeness)
        {
            float t = Math.Max(0, Math.Min(1, closeness));
            t = t * t * (3 - 2 * t);
            float Mix(float far, float near) => far + (near - far) * t;
            return new DuelView(Mix(Far.Gap, Near.Gap), Mix(Far.Turn, Near.Turn), Mix(Far.Height, Near.Height), Mix(Far.Distance, Near.Distance),
                Mix(Far.LookHeight, Near.LookHeight), Mix(Far.Lens, Near.Lens), Mix(Far.Pace, Near.Pace));
        }

        /// <summary>
        /// The degrees round and the distance from the middle of the two (cm) of <paramref name="view"/> with them <paramref name="gapCm"/>
        /// apart. Further apart than the far picture's gap, it stays as near behind your shoulder as there; nearer, it still has both in.
        /// </summary>
        public (float Turn, float Distance) Place(DuelView view, float gapCm, float aspect)
        {
            float turn = view.Turn, beyond = Math.Max(0, gapCm - Far.Gap);
            if (beyond > 0) turn = (float)(Math.Asin(Math.Sin(turn * Math.PI / 180) * Far.Gap / gapCm) * 180 / Math.PI);
            return (turn, Math.Max(view.Distance + beyond / 2, FitDistance(gapCm, turn, view.Lens, aspect)));
        }

        /// <summary>
        /// How far from the middle of the two the camera must be (cm) to have both in the picture, <paramref name="gapCm"/> apart, seen
        /// from <paramref name="turn"/> degrees round with a <paramref name="lens"/> degree opening on a picture <paramref name="aspect"/>
        /// times as wide as high. The one nearer to the camera (you) decides.
        /// </summary>
        public static float FitDistance(float gapCm, float turn, float lens, float aspect)
        {
            double angle = turn * Math.PI / 180, half = Math.Tan(lens * Math.PI / 360) * aspect * FitShare;
            return (float)(gapCm / 2 * (Math.Abs(Math.Cos(angle)) + Math.Abs(Math.Sin(angle)) / half));
        }
    }

    /// <summary>Reads and checks duel_camera.csv: a "far" and a "near" row.</summary>
    public static class DuelCameraCsv
    {
        public sealed class Result
        {
            public Result(DuelCamera? camera, List<string> errors)
            {
                Camera = camera;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public DuelCamera? Camera { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        // The columns after "view", and what each may be.
        private static readonly (string Name, int Min, int Max)[] Columns =
        {
            ("gap", 80, 1500), ("turn", 0, 90), ("height", 30, 600), ("distance", 150, 900), ("look_height", 0, 250), ("lens", 20, 90), ("pace", 1, 99),
        };

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var views = new Dictionary<string, DuelView>(StringComparer.OrdinalIgnoreCase);
            var lines = CsvText.SplitLines(text);
            int head = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (head < 0)
            {
                errors.Add("line 1: file is empty, expected a header row");
                return new Result(null, errors);
            }
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var header = CsvText.SplitRow(lines[head]);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            if (!col.ContainsKey("view")) errors.Add($"line {head + 1}: missing column 'view'");
            foreach (var c in Columns)
                if (!col.ContainsKey(c.Name)) errors.Add($"line {head + 1}: missing column '{c.Name}'");
            if (errors.Count > 0) return new Result(null, errors);

            for (int i = head + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                var cells = CsvText.SplitRow(lines[i]);
                string Cell(string name) => col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;
                string view = Cell("view");
                if (view != "far" && view != "near") errors.Add($"line {i + 1}: unknown view '{view}' (expected far or near)");
                else if (views.ContainsKey(view)) errors.Add($"line {i + 1}: a second '{view}'");
                var v = new float[Columns.Length];
                for (int c = 0; c < v.Length; c++)
                {
                    var (name, min, max) = Columns[c];
                    if (int.TryParse(Cell(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max) v[c] = n;
                    else errors.Add($"line {i + 1} ({view}, {name}): must be a whole number from {min} to {max}, got '{Cell(name)}'");
                }
                views[view] = new DuelView(v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
            }
            foreach (var view in new[] { "far", "near" })
                if (!views.ContainsKey(view)) errors.Add($"line {lines.Count}: no '{view}' row");
            if (errors.Count == 0 && views["far"].Gap <= views["near"].Gap)
                errors.Add($"line {head + 1}: the far gap ({views["far"].Gap}) must be more than the near gap ({views["near"].Gap})");
            return new Result(errors.Count == 0 ? new DuelCamera(views["far"], views["near"]) : null, errors);
        }
    }
}
