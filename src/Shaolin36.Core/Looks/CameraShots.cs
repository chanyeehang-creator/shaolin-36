using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Looks
{
    /// <summary>The big moments of a fight that get a camera angle of their own (Chan, 2026-12-26).</summary>
    public enum CameraMoment
    {
        PerfectDodge = 0,
        PerfectParry,
        PerfectClash,
        StunBreak,
        /// <summary>The enemy beaten.</summary>
        Defeat,
        /// <summary>You beaten.</summary>
        YourDefeat,
    }

    /// <summary>One number of a camera angle: its column in shots.csv, what it may be, and the words the camera studio shows for it.</summary>
    public sealed class ShotControl
    {
        internal ShotControl(string name, string title, string unit, string group, int min, int max, int step, string help)
        {
            Name = name;
            Title = title;
            Unit = unit;
            Group = group;
            Min = min;
            Max = max;
            Step = step;
            Help = help;
        }

        public string Name { get; }
        public string Title { get; }
        public string Unit { get; }
        public string Group { get; }
        public int Min { get; }
        public int Max { get; }

        /// <summary>How much one press of a key changes it in the studio.</summary>
        public int Step { get; }
        public string Help { get; }
    }

    /// <summary>One camera angle for a moment (a row of shots.csv). The camera studio edits it as it plays. Look only.</summary>
    public sealed class CameraShot
    {
        // The controls' places in Controls.
        public const int Turn = 0, Height = 1, Distance = 2, Focus = 3, FocusHeight = 4, Side = 5, Tilt = 6, Lens = 7, Push = 8,
            CutIn = 9, Hold = 10, Slow = 11, EaseOut = 12, Wobble = 13, Rest = 14;

        public static readonly IReadOnlyList<ShotControl> Controls = new[]
        {
            new ShotControl("turn", "环绕 Turn", "°", "Where the camera is", -180, 180, 5, "0 = behind you, 90 = your right side, 180 = behind the enemy, -90 = your left side"),
            new ShotControl("height", "高度 Height", "cm", "Where the camera is", 5, 500, 5, "How high the camera is. Low makes the fighters look big, high looks down on them"),
            new ShotControl("distance", "距离 Distance", "cm", "Where the camera is", 40, 900, 5, "How far the camera is from what it looks at"),
            new ShotControl("focus", "看谁 Looks at", "%", "What it looks at", -50, 150, 5, "0 = you, 50 = between the two, 100 = the enemy"),
            new ShotControl("focus_height", "看多高 Looks how high", "cm", "What it looks at", 0, 250, 5, "20 = the feet, 100 = the belt, 160 = the face"),
            new ShotControl("side", "左右 Slide", "cm", "What it looks at", -200, 200, 5, "Slides the whole picture: plus moves the camera to its right"),
            new ShotControl("tilt", "倾斜 Tilt", "°", "The picture", -45, 45, 1, "Leans the picture over, like a comic panel. 0 = level"),
            new ShotControl("lens", "镜头 Lens", "°", "The picture", 15, 100, 1, "Small = zoomed in and flat, large = wide and stretched. The fight's own is 55"),
            new ShotControl("push", "推近 Creep in", "cm", "The picture", -200, 300, 5, "How far the camera creeps closer while the angle is held (minus = backs away)"),
            new ShotControl("cut_in", "切入 Move in", "frames", "Its timing (60 frames = 1 second)", 0, 60, 1, "0 = a sudden cut. More = the camera flies there"),
            new ShotControl("hold", "停留 Hold", "frames", "Its timing (60 frames = 1 second)", 5, 240, 5, "How long the angle stays, from the moment of the hit"),
            new ShotControl("slow", "慢动作 Slow motion", "frames", "Its timing (60 frames = 1 second)", 0, 180, 5, "At least this long in slow motion after the freeze. 0 = only what the moment has already"),
            new ShotControl("ease_out", "回位 Glide back", "frames", "Its timing (60 frames = 1 second)", 1, 180, 5, "How long the camera takes to glide back to the fight's own"),
            new ShotControl("wobble", "随机 Random turn", "°", "In the game", 0, 45, 1, "Each time, turned up to this much either way, so it never looks quite the same"),
            new ShotControl("rest", "间隔 Rest", "seconds", "In the game", 0, 60, 1, "Not used again until this long after the last dramatic angle. 0 = every time"),
        };

        private readonly int[] _values = new int[Controls.Count];

        public CameraShot(CameraMoment moment, string name, bool on = true)
        {
            Moment = moment;
            Name = name;
            On = on;
            for (int i = 0; i < _values.Length; i++) _values[i] = Clamp(i, 0);
        }

        public CameraMoment Moment { get; }

        /// <summary>What Chan calls it.</summary>
        public string Name { get; set; }

        /// <summary>The game picks it; off, it is only kept in the sheet.</summary>
        public bool On { get; set; }

        /// <summary>A control's number; setting one out of its range takes the nearest it may be.</summary>
        public int this[int control]
        {
            get => _values[control];
            set => _values[control] = Clamp(control, value);
        }

        private static int Clamp(int control, int value) => Math.Max(Controls[control].Min, Math.Min(Controls[control].Max, value));

        public static int IndexOf(string control)
        {
            for (int i = 0; i < Controls.Count; i++)
                if (string.Equals(Controls[i].Name, control, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public CameraShot Copy(string? name = null)
        {
            var copy = new CameraShot(Moment, name ?? Name, On);
            Array.Copy(_values, copy._values, _values.Length);
            return copy;
        }

        /// <summary>
        /// How far the picture has gone from the fight's own camera to this angle, 0 to 1, <paramref name="frames"/> after the moment:
        /// in over cut_in, held until hold, and back over ease_out, all eased.
        /// </summary>
        public float WeightAt(float frames)
        {
            int cutIn = this[CutIn], hold = Math.Max(this[Hold], cutIn);
            if (frames < cutIn) return Ease(frames / cutIn);
            return frames <= hold ? 1 : 1 - Ease((frames - hold) / this[EaseOut]);
        }

        /// <summary>The frames from the moment until the fight's own camera is back.</summary>
        public int TotalFrames => Math.Max(this[Hold], this[CutIn]) + this[EaseOut];

        private static float Ease(float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }
    }

    /// <summary>The camera angles of the big moments (game/data/shots.csv), several to a moment; the game picks one of them.</summary>
    public sealed class CameraShotSheet
    {
        public static readonly IReadOnlyDictionary<string, CameraMoment> MomentNames = new Dictionary<string, CameraMoment>(StringComparer.OrdinalIgnoreCase)
        {
            ["perfect_dodge"] = CameraMoment.PerfectDodge,
            ["perfect_parry"] = CameraMoment.PerfectParry,
            ["perfect_clash"] = CameraMoment.PerfectClash,
            ["stun_break"] = CameraMoment.StunBreak,
            ["defeat"] = CameraMoment.Defeat,
            ["your_defeat"] = CameraMoment.YourDefeat,
        };

        public CameraShotSheet(IEnumerable<CameraShot> shots) => All = new List<CameraShot>(shots);

        /// <summary>Every angle, in the sheet's order (the studio adds to it and takes from it).</summary>
        public List<CameraShot> All { get; }

        public List<CameraShot> For(CameraMoment moment) => All.FindAll(s => s.Moment == moment);

        public CameraShotSheet Copy() => new CameraShotSheet(All.ConvertAll(s => s.Copy()));

        /// <summary>
        /// One of <paramref name="moment"/>'s angles that are on and rested (<paramref name="secondsSinceLast"/> since the last dramatic
        /// angle), by <paramref name="roll"/> (any number, 0 or more), never <paramref name="last"/> again while there is another; null if none.
        /// </summary>
        public CameraShot? Pick(CameraMoment moment, int roll, CameraShot? last, float secondsSinceLast = float.MaxValue)
        {
            var may = All.FindAll(s => s.Moment == moment && s.On && s[CameraShot.Rest] <= secondsSinceLast);
            if (may.Count > 1 && last != null) may.Remove(last);
            return may.Count == 0 ? null : may[roll % may.Count];
        }

        public static string NameOf(CameraMoment moment)
        {
            foreach (var pair in MomentNames)
                if (pair.Value == moment) return pair.Key;
            throw new ArgumentOutOfRangeException(nameof(moment));
        }
    }

    /// <summary>Reads, checks and writes shots.csv: "moment,name,on" and a column for each of <see cref="CameraShot.Controls"/>.</summary>
    public static class CameraShotCsv
    {
        public sealed class Result
        {
            public Result(CameraShotSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public CameraShotSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static string Header
        {
            get
            {
                var head = new StringBuilder("moment,name,on");
                foreach (var c in CameraShot.Controls) head.Append(',').Append(c.Name);
                return head.ToString();
            }
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var shots = new List<CameraShot>();
            var lines = CsvText.SplitLines(text);
            int head = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (head < 0)
            {
                errors.Add($"line 1: file is empty, expected a header row '{Header}'");
                return new Result(null, errors);
            }
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var header = CsvText.SplitRow(lines[head]);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            foreach (var name in Header.Split(','))
                if (!col.ContainsKey(name)) errors.Add($"line {head + 1}: missing column '{name}'");
            if (errors.Count > 0) return new Result(null, errors);

            for (int i = head + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int line = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                string Cell(string name) => col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;
                if (!CameraShotSheet.MomentNames.TryGetValue(Cell("moment"), out var moment))
                {
                    errors.Add($"line {line}: unknown moment '{Cell("moment")}' (expected one of {string.Join(", ", CameraShotSheet.MomentNames.Keys)})");
                    continue;
                }
                var called = Cell("name");
                if (called.Length == 0) errors.Add($"line {line}: the angle needs a name");
                if (shots.Exists(s => s.Moment == moment && s.Name == called)) errors.Add($"line {line}: a second '{called}' for {Cell("moment")}");
                if (!bool.TryParse(Cell("on"), out var on)) errors.Add($"line {line} ({called}, on): must be true or false, got '{Cell("on")}'");
                var shot = new CameraShot(moment, called, on);
                for (int c = 0; c < CameraShot.Controls.Count; c++)
                {
                    var control = CameraShot.Controls[c];
                    if (int.TryParse(Cell(control.Name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= control.Min && v <= control.Max) shot[c] = v;
                    else errors.Add($"line {line} ({called}, {control.Name}): must be a whole number from {control.Min} to {control.Max}, got '{Cell(control.Name)}'");
                }
                shots.Add(shot);
            }
            return new Result(errors.Count == 0 ? new CameraShotSheet(shots) : null, errors);
        }

        /// <summary>shots.csv's text with <paramref name="sheet"/>'s angles: the notes above its header stay, its rows are written anew.</summary>
        public static string Write(string text, CameraShotSheet sheet)
        {
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            var written = new StringBuilder();
            foreach (var line in text.Length == 0 ? new List<string>() : CsvText.SplitLines(text))
            {
                if (!CsvText.IsBlankOrComment(line)) break;
                written.Append(line).Append(newline);
            }
            written.Append(Header).Append(newline);
            foreach (var shot in sheet.All)
            {
                written.Append(CameraShotSheet.NameOf(shot.Moment)).Append(',').Append(Quote(shot.Name)).Append(',').Append(shot.On ? "true" : "false");
                for (int c = 0; c < CameraShot.Controls.Count; c++) written.Append(',').Append(shot[c].ToString(CultureInfo.InvariantCulture));
                written.Append(newline);
            }
            return written.ToString();
        }

        private static string Quote(string cell) =>
            cell.IndexOf(',') >= 0 || cell.IndexOf('"') >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }
}
