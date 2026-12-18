using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Poses
{
    /// <summary>
    /// Reads the pose sheet: one row per joint of a pose, "pose,joint,pitch,yaw,roll" in whole degrees, and on a hand's row
    /// (hand_r, hand_l) a "hand" column naming its hand form (hands.csv; <see cref="PoseSheet.CheckHands"/> checks the names).
    /// Joints a pose leaves out stay at 0; a hand it leaves out is relaxed. Bad rows are reported, never silently loaded.
    /// </summary>
    public static class PoseCsv
    {
        public static readonly string[] Columns = { "pose", "joint", "pitch", "yaw", "roll" };

        /// <summary>The optional column with a hand's form, on hand_r and hand_l rows.</summary>
        public const string HandColumn = "hand";

        public sealed class Result
        {
            public Result(PoseSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            public PoseSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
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

            var poses = new Dictionary<string, Pose>(StringComparer.OrdinalIgnoreCase);
            var order = new List<Pose>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                var rowErrors = new List<string>();

                string Cell(string name)
                {
                    if (!col.TryGetValue(name, out int idx)) return string.Empty;
                    return idx < cells.Count ? cells[idx].Trim() : string.Empty;
                }

                var poseName = Cell("pose");
                if (poseName.Length == 0) rowErrors.Add("'pose' is empty");
                var jointName = Cell("joint");
                if (!Joints.TryParse(jointName, out var joint))
                {
                    var known = new List<string>();
                    for (int j = 0; j < Joints.Count; j++) known.Add(Joints.Name((Joint)j));
                    rowErrors.Add($"unknown joint '{jointName}' ({string.Join(", ", known)})");
                }

                int Angle(string name)
                {
                    var raw = Cell(name);
                    if (raw.Length == 0) return 0;
                    bool yaw = name == "yaw";
                    int max = Pose.MaxAngleOf(joint, yaw);
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && Pose.InRange(joint, v, yaw)) return v;
                    rowErrors.Add($"'{name}' must be a whole number of degrees from -{max} to {max}, got '{raw}'");
                    return 0;
                }
                int pitch = Angle("pitch"), yaw = Angle("yaw"), roll = Angle("roll");
                bool knee = joint == Joint.KneeR || joint == Joint.KneeL;
                if (rowErrors.Count == 0 && knee && (roll < 0 || roll > Pose.MaxStepLift))
                    rowErrors.Add($"a knee's roll is how far its foot is lifted off the floor in a step, 0 to {Pose.MaxStepLift} cm, got {roll}");
                if (rowErrors.Count == 0 && PoseSheet.IsLegsOnlyKey(poseName) && Array.IndexOf(Pose.LegJoints, joint) < 0)
                    rowErrors.Add($"'{poseName}': walk and quick step keys pose the legs only (leg_r, knee_r, leg_l, knee_l); the rest of the body keeps the stance");
                var form = Cell(HandColumn);
                if (rowErrors.Count == 0 && form.Length > 0 && !Pose.IsHand(joint))
                    rowErrors.Add($"only a hand's row (hand_r, hand_l) takes a '{HandColumn}' form, not {Joints.Name(joint)}");
                if (rowErrors.Count == 0 && form.Length > 0 && !HandSheet.IsFormName(form))
                    rowErrors.Add($"'{form}' is not a hand form name (lower-case letters, digits and _)");
                if (rowErrors.Count == 0 && !seen.Add(poseName + "|" + Joints.Name(joint)))
                    rowErrors.Add($"pose '{poseName}' sets '{Joints.Name(joint)}' twice");

                if (rowErrors.Count > 0)
                {
                    foreach (var e in rowErrors) errors.Add($"line {lineNo}: {e}");
                    continue;
                }
                if (!poses.TryGetValue(poseName, out var pose))
                {
                    pose = new Pose(poseName);
                    poses[poseName] = pose;
                    order.Add(pose);
                }
                pose.Set(joint, pitch, yaw, roll);
                if (Pose.IsHand(joint)) pose.SetHand(joint, form.Length > 0 ? HandMix.Of(form) : HandMix.Relaxed);
            }
            return new Result(errors.Count == 0 ? new PoseSheet(order) : null, errors);
        }
    }
}
