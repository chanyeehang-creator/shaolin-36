using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Poses
{
    /// <summary>The fingers a hand form shapes. The thumb has three bones, each aimed on its own (1 = nearest the wrist).</summary>
    public enum Finger { Thumb1, Thumb2, Thumb3, Index, Middle, Ring, Pinky }

    /// <summary>
    /// How one of the four fingers lies in a hand form: its sideways angle and how far each of its three joints curls, in whole
    /// degrees, all in the hand's own frame (so the same numbers fit either hand and any rig).
    /// </summary>
    public readonly struct FingerShape
    {
        public FingerShape(int spread, int curl1, int curl2, int curl3)
        {
            Spread = spread;
            Curl1 = curl1;
            Curl2 = curl2;
            Curl3 = curl3;
        }

        /// <summary>The finger's angle from the hand's long line, across the palm: plus toward the little finger.</summary>
        public int Spread { get; }

        /// <summary>The knuckle's curl toward the palm (minus bends it back).</summary>
        public int Curl1 { get; }

        /// <summary>The middle joint's curl.</summary>
        public int Curl2 { get; }

        /// <summary>The joint nearest the tip.</summary>
        public int Curl3 { get; }
    }

    /// <summary>
    /// Where a thumb bone points in a hand form: a direction in the hand's frame, in thousandths (it needn't be of length 1000):
    /// along the hand toward the fingers, out of the palm's side, and across toward the little finger.
    /// </summary>
    public readonly struct ThumbAim
    {
        public ThumbAim(int along, int palm, int across)
        {
            Along = along;
            Palm = palm;
            Across = across;
        }

        public int Along { get; }
        public int Palm { get; }
        public int Across { get; }
    }

    /// <summary>One hand form (a fist, a palm, sword fingers...): the fingers it shapes. A finger it leaves out keeps the rig's rest.</summary>
    public sealed class HandForm
    {
        private readonly Dictionary<Finger, FingerShape> _fingers = new Dictionary<Finger, FingerShape>();
        private readonly Dictionary<Finger, ThumbAim> _thumb = new Dictionary<Finger, ThumbAim>();

        public HandForm(string name) => Name = name;

        public string Name { get; }

        /// <summary>The shape of the index, middle, ring or little finger, if the form gives it.</summary>
        public FingerShape? Shape(Finger f) => _fingers.TryGetValue(f, out var s) ? s : (FingerShape?)null;

        /// <summary>Where a thumb bone points (<see cref="Finger.Thumb1"/> to <see cref="Finger.Thumb3"/>), if the form gives it.</summary>
        public ThumbAim? Aim(Finger thumb) => _thumb.TryGetValue(thumb, out var a) ? a : (ThumbAim?)null;

        /// <summary>Gives the index, middle, ring or little finger this shape (for building a form; a sheet's forms stay as read).</summary>
        public void Set(Finger f, FingerShape s) => _fingers[f] = s;

        /// <summary>Points a thumb bone this way (for building a form; a sheet's forms stay as read).</summary>
        public void Set(Finger f, ThumbAim a) => _thumb[f] = a;

        /// <summary>A copy of this form under another name, to change without touching this one.</summary>
        public HandForm Copy(string name)
        {
            var copy = new HandForm(name);
            foreach (var pair in _fingers) copy._fingers[pair.Key] = pair.Value;
            foreach (var pair in _thumb) copy._thumb[pair.Key] = pair.Value;
            return copy;
        }

        /// <summary>True if both forms shape the same fingers the same way (names aside).</summary>
        public bool SameShapeAs(HandForm other)
        {
            if (_fingers.Count != other._fingers.Count || _thumb.Count != other._thumb.Count) return false;
            foreach (var pair in _fingers)
            {
                if (!other._fingers.TryGetValue(pair.Key, out var s)) return false;
                var a = pair.Value;
                if (a.Spread != s.Spread || a.Curl1 != s.Curl1 || a.Curl2 != s.Curl2 || a.Curl3 != s.Curl3) return false;
            }
            foreach (var pair in _thumb)
            {
                if (!other._thumb.TryGetValue(pair.Key, out var t)) return false;
                var a = pair.Value;
                if (a.Along != t.Along || a.Palm != t.Palm || a.Across != t.Across) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// The hand forms (game/data/hands.csv) the pose sheet's hand rows name. Look only: the 3D model shapes its fingers from them.
    /// </summary>
    public sealed class HandSheet
    {
        private readonly Dictionary<string, HandForm> _forms;

        public HandSheet(IEnumerable<HandForm> forms)
        {
            _forms = new Dictionary<string, HandForm>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in forms) _forms[f.Name] = f;
        }

        public int Count => _forms.Count;

        public IEnumerable<HandForm> Forms => _forms.Values;

        public HandForm? Find(string name) => _forms.TryGetValue(name, out var f) ? f : null;

        /// <summary>A form's name: lower-case letters, digits and _, starting with a letter.</summary>
        public static bool IsFormName(string name)
        {
            if (name.Length == 0 || name[0] < 'a' || name[0] > 'z') return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        /// <summary>Problems with the sheet on its own: the relaxed form (every hand a pose leaves out) must be there.</summary>
        public List<string> Check()
        {
            var errors = new List<string>();
            if (Find(HandMix.RelaxedForm) == null)
                errors.Add($"missing hand form '{HandMix.RelaxedForm}' (a hand no pose shapes is relaxed)");
            return errors;
        }

        /// <summary>The finger's name in the sheet.</summary>
        public static string Name(Finger f) => f.ToString().ToLowerInvariant();

        public static bool TryParse(string name, out Finger finger)
        {
            foreach (Finger f in Enum.GetValues(typeof(Finger)))
            {
                if (string.Equals(Name(f), name, StringComparison.OrdinalIgnoreCase))
                {
                    finger = f;
                    return true;
                }
            }
            finger = Finger.Index;
            return false;
        }

        public static bool IsThumb(Finger f) => f <= Finger.Thumb3;
    }

    /// <summary>
    /// Reads hands.csv: "form,finger,spread,curl1,curl2,curl3,along,palm,across". A finger's row (index, middle, ring, pinky)
    /// gives its spread and three curls in whole degrees; a thumb bone's row (thumb1, thumb2, thumb3) gives where it points
    /// (along, palm, across: decimals from -1 to 1, not all 0). Bad rows are reported, never silently loaded.
    /// </summary>
    public static class HandCsv
    {
        public static readonly string[] Columns = { "form", "finger", "spread", "curl1", "curl2", "curl3", "along", "palm", "across" };

        /// <summary>Most a finger angle can be, either way, in degrees.</summary>
        public const int MaxAngle = 180;

        public sealed class Result
        {
            public Result(HandSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            public HandSheet? Sheet { get; }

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

            var forms = new Dictionary<string, HandForm>(StringComparer.OrdinalIgnoreCase);
            var order = new List<HandForm>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                var rowErrors = new List<string>();
                string Cell(string name) => col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;

                var formName = Cell("form");
                if (!HandSheet.IsFormName(formName)) rowErrors.Add($"'{formName}' is not a hand form name (lower-case letters, digits and _)");
                var fingerName = Cell("finger");
                if (!HandSheet.TryParse(fingerName, out var finger))
                    rowErrors.Add($"unknown finger '{fingerName}' (thumb1, thumb2, thumb3, index, middle, ring, pinky)");
                bool thumb = HandSheet.IsThumb(finger);

                int Angle(string name)
                {
                    var raw = Cell(name);
                    if (raw.Length == 0) return 0;
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && Math.Abs(v) <= MaxAngle) return v;
                    rowErrors.Add($"'{name}' must be a whole number of degrees from -{MaxAngle} to {MaxAngle}, got '{raw}'");
                    return 0;
                }

                int Share(string name)
                {
                    var raw = Cell(name);
                    if (raw.Length == 0) return 0;
                    if (decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && Math.Abs(v) <= 1)
                        return (int)Math.Round(v * 1000, MidpointRounding.AwayFromZero);
                    rowErrors.Add($"'{name}' must be a number from -1 to 1, got '{raw}'");
                    return 0;
                }

                if (rowErrors.Count == 0)
                {
                    var unused = thumb ? new[] { "spread", "curl1", "curl2", "curl3" } : new[] { "along", "palm", "across" };
                    foreach (var name in unused)
                        if (Cell(name).Length > 0)
                            rowErrors.Add(thumb
                                ? $"a thumb bone's row gives where it points (along, palm, across), not '{name}'"
                                : $"a finger's row gives its spread and curls, not '{name}' (that's for the thumb bones)");
                }
                int spread = 0, c1 = 0, c2 = 0, c3 = 0, along = 0, palm = 0, across = 0;
                if (rowErrors.Count == 0)
                {
                    if (thumb)
                    {
                        along = Share("along");
                        palm = Share("palm");
                        across = Share("across");
                        if (rowErrors.Count == 0 && along == 0 && palm == 0 && across == 0)
                            rowErrors.Add("a thumb bone needs a direction: along, palm and across can't all be 0");
                    }
                    else
                    {
                        spread = Angle("spread");
                        c1 = Angle("curl1");
                        c2 = Angle("curl2");
                        c3 = Angle("curl3");
                    }
                }
                if (rowErrors.Count == 0 && !seen.Add(formName + "|" + HandSheet.Name(finger)))
                    rowErrors.Add($"form '{formName}' shapes '{HandSheet.Name(finger)}' twice");
                if (rowErrors.Count > 0)
                {
                    foreach (var e in rowErrors) errors.Add($"line {lineNo}: {e}");
                    continue;
                }
                if (!forms.TryGetValue(formName, out var form))
                {
                    form = new HandForm(formName.ToLowerInvariant());
                    forms[formName] = form;
                    order.Add(form);
                }
                if (thumb) form.Set(finger, new ThumbAim(along, palm, across));
                else form.Set(finger, new FingerShape(spread, c1, c2, c3));
            }
            return new Result(errors.Count == 0 ? new HandSheet(order) : null, errors);
        }
    }
}
