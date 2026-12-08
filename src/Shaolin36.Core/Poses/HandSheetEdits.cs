using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// Writes a hand edit back into the sheets' text (the hand studio's Save): a form's rows into hands.csv and a key's hand,
    /// arm and elbow rows into poses.csv, in place, leaving every other line (comments included) as it was.
    /// </summary>
    public static class HandSheetEdits
    {
        /// <summary>The start of the comment the hand studio puts above a form it made: its mode and settings, so it can reopen them.</summary>
        public const string StudioNote = "# hand studio: ";

        /// <summary>The hands.csv rows for <paramref name="form"/>: the four fingers, then the thumb bones, each one it gives.</summary>
        public static List<string> Rows(HandForm form)
        {
            var rows = new List<string>();
            foreach (var f in new[] { Finger.Index, Finger.Middle, Finger.Ring, Finger.Pinky })
            {
                var s = form.Shape(f);
                if (s != null)
                    rows.Add(string.Join(",", form.Name, HandSheet.Name(f), Int(s.Value.Spread), Int(s.Value.Curl1), Int(s.Value.Curl2), Int(s.Value.Curl3), "", "", ""));
            }
            foreach (var f in new[] { Finger.Thumb1, Finger.Thumb2, Finger.Thumb3 })
            {
                var a = form.Aim(f);
                if (a != null)
                    rows.Add(string.Join(",", form.Name, HandSheet.Name(f), "", "", "", "", Share(a.Value.Along), Share(a.Value.Palm), Share(a.Value.Across)));
            }
            return rows;
        }

        /// <summary>
        /// hands.csv's text with <paramref name="form"/>'s rows put in: in place of the form's old rows (and the studio note just
        /// above them) if it has some, else at the end. <paramref name="note"/>, if given, goes on a <see cref="StudioNote"/> line above.
        /// </summary>
        public static string PutForm(string text, HandForm form, string? note = null)
        {
            var lines = Lines(text, out var newline, out bool endsWithNewline);
            int header = HeaderIndex(lines, "hands.csv");
            var block = new List<string>();
            if (note != null) block.Add(StudioNote + note);
            block.AddRange(Rows(form));

            int first = -1;
            for (int i = lines.Count - 1; i > header; i--)
            {
                if (CsvText.IsBlankOrComment(lines[i]) || !SameName(FirstCell(lines[i]), form.Name)) continue;
                lines.RemoveAt(i);
                first = i;
            }
            if (first < 0)
            {
                lines.AddRange(block);
            }
            else
            {
                if (first - 1 > header && lines[first - 1].StartsWith(StudioNote, StringComparison.Ordinal))
                {
                    lines.RemoveAt(first - 1);
                    first--;
                }
                lines.InsertRange(first, block);
            }
            return Join(lines, newline, endsWithNewline);
        }

        /// <summary>The studio note above <paramref name="form"/>'s first row in hands.csv's text (without its "# hand studio: " start), or null.</summary>
        public static string? NoteOf(string text, string form)
        {
            var lines = Lines(text, out _, out _);
            int header = HeaderIndex(lines, "hands.csv");
            for (int i = header + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i]) || !SameName(FirstCell(lines[i]), form)) continue;
                var above = i - 1 > header ? lines[i - 1] : string.Empty;
                return above.StartsWith(StudioNote, StringComparison.Ordinal) ? above.Substring(StudioNote.Length).Trim() : null;
            }
            return null;
        }

        /// <summary>
        /// poses.csv's text with pose <paramref name="pose"/>'s row for <paramref name="hand"/> set to these wrist angles and
        /// <paramref name="form"/>: the row replaced if the pose has one, else added after the pose's last row.
        /// </summary>
        /// <exception cref="ArgumentException">The joint isn't a hand, or the sheet has no rows for the pose.</exception>
        /// <exception cref="InvalidOperationException">The sheet has no header or no "hand" column.</exception>
        public static string PutHand(string text, string pose, Joint hand, int pitch, int yaw, int roll, string form)
        {
            if (!Pose.IsHand(hand)) throw new ArgumentException($"{Joints.Name(hand)} is not a hand", nameof(hand));
            return PutRow(text, pose, hand, pitch, yaw, roll, form);
        }

        /// <summary>
        /// poses.csv's text with pose <paramref name="pose"/>'s row for <paramref name="joint"/> (not a hand: see
        /// <see cref="PutHand"/>) set to these angles: the row replaced if the pose has one, else added after its last row.
        /// </summary>
        /// <exception cref="ArgumentException">The joint is a hand, or the sheet has no rows for the pose.</exception>
        /// <exception cref="InvalidOperationException">The sheet has no header.</exception>
        public static string PutJoint(string text, string pose, Joint joint, int pitch, int yaw, int roll)
        {
            if (Pose.IsHand(joint)) throw new ArgumentException($"{Joints.Name(joint)} is a hand: its row names a form", nameof(joint));
            return PutRow(text, pose, joint, pitch, yaw, roll, null);
        }

        private static string PutRow(string text, string pose, Joint joint, int pitch, int yaw, int roll, string? form)
        {
            var lines = Lines(text, out var newline, out bool endsWithNewline);
            int header = HeaderIndex(lines, "poses.csv");
            var columns = CsvText.SplitRow(lines[header]);
            var at = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < columns.Count; c++) at[columns[c].Trim()] = c;
            if (form != null && !at.ContainsKey(PoseCsv.HandColumn)) throw new InvalidOperationException("poses.csv has no 'hand' column");

            var cells = new string[columns.Count];
            for (int c = 0; c < cells.Length; c++) cells[c] = string.Empty;
            cells[at["pose"]] = pose;
            cells[at["joint"]] = Joints.Name(joint);
            cells[at["pitch"]] = Int(pitch);
            cells[at["yaw"]] = Int(yaw);
            cells[at["roll"]] = Int(roll);
            if (form != null) cells[at[PoseCsv.HandColumn]] = form;
            // Empty cells at the end are left off, as the sheet's own arm and leg rows have them.
            int used = cells.Length;
            while (used > 0 && cells[used - 1].Length == 0) used--;
            var row = string.Join(",", cells, 0, used);

            int last = -1;
            for (int i = header + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                var cellsHere = CsvText.SplitRow(lines[i]);
                if (cellsHere[at["pose"]].Trim() != pose) continue;
                last = i;
                if (at["joint"] < cellsHere.Count && string.Equals(cellsHere[at["joint"]].Trim(), Joints.Name(joint), StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = row;
                    return Join(lines, newline, endsWithNewline);
                }
            }
            if (last < 0) throw new ArgumentException($"poses.csv has no pose '{pose}'", nameof(pose));
            lines.Insert(last + 1, row);
            return Join(lines, newline, endsWithNewline);
        }

        private static string Int(int v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Share(int thousandths) => (thousandths / 1000m).ToString("0.###", CultureInfo.InvariantCulture);

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static string FirstCell(string line)
        {
            int comma = line.IndexOf(',');
            return (comma < 0 ? line : line.Substring(0, comma)).Trim();
        }

        private static List<string> Lines(string text, out string newline, out bool endsWithNewline)
        {
            newline = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = CsvText.SplitLines(text);
            endsWithNewline = lines.Count > 1 && lines[lines.Count - 1].Length == 0;
            if (endsWithNewline) lines.RemoveAt(lines.Count - 1);
            return lines;
        }

        private static string Join(List<string> lines, string newline, bool endsWithNewline) =>
            string.Join(newline, lines) + (endsWithNewline ? newline : string.Empty);

        private static int HeaderIndex(List<string> lines, string sheet)
        {
            for (int i = 0; i < lines.Count; i++)
                if (!CsvText.IsBlankOrComment(lines[i])) return i;
            throw new InvalidOperationException($"{sheet} has no header row");
        }
    }
}
