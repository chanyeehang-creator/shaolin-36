using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Looks
{
    /// <summary>
    /// Writes the face studio's values back into face.csv's text (its Save): only each control's "value" cell changes; every
    /// other cell and line (comments included) stays as it was.
    /// </summary>
    public static class FaceSheetEdits
    {
        /// <summary>face.csv's text with every control of <paramref name="sheet"/> at its value.</summary>
        /// <exception cref="InvalidOperationException">The text has no header, no "control" or "value" column, or lacks one of the controls.</exception>
        public static string PutValues(string text, FaceSheet sheet)
        {
            foreach (var c in sheet.Controls) text = PutValue(text, c.Name, c.Value);
            return text;
        }

        /// <summary>face.csv's text with control <paramref name="control"/>'s value set to <paramref name="value"/>.</summary>
        /// <exception cref="InvalidOperationException">The text has no header, no "control" or "value" column, or no such control.</exception>
        public static string PutValue(string text, string control, int value)
        {
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = CsvText.SplitLines(text);
            bool endsWithNewline = lines.Count > 1 && lines[lines.Count - 1].Length == 0;
            if (endsWithNewline) lines.RemoveAt(lines.Count - 1);
            int header = -1;
            for (int i = 0; i < lines.Count; i++)
                if (!CsvText.IsBlankOrComment(lines[i])) { header = i; break; }
            if (header < 0) throw new InvalidOperationException("face.csv has no header row");
            var columns = CsvText.SplitRow(lines[header]);
            int nameAt = -1, valueAt = -1;
            for (int c = 0; c < columns.Count; c++)
            {
                if (string.Equals(columns[c].Trim(), "control", StringComparison.OrdinalIgnoreCase)) nameAt = c;
                if (string.Equals(columns[c].Trim(), "value", StringComparison.OrdinalIgnoreCase)) valueAt = c;
            }
            if (nameAt < 0 || valueAt < 0) throw new InvalidOperationException("face.csv has no 'control' or 'value' column");
            for (int i = header + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                var cells = CsvText.SplitRow(lines[i]);
                if (nameAt >= cells.Count || !string.Equals(cells[nameAt].Trim(), control, StringComparison.OrdinalIgnoreCase)) continue;
                while (cells.Count <= valueAt) cells.Add(string.Empty);
                cells[valueAt] = value.ToString(CultureInfo.InvariantCulture);
                lines[i] = string.Join(",", cells.ConvertAll(Quote));
                return string.Join(newline, lines) + (endsWithNewline ? newline : string.Empty);
            }
            throw new InvalidOperationException($"face.csv has no control '{control}'");
        }

        // A cell with a comma or a quote goes back in quotes, as it came.
        private static string Quote(string cell) =>
            cell.IndexOf(',') >= 0 || cell.IndexOf('"') >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }
}
