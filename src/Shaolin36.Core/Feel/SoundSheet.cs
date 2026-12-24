using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Feel
{
    /// <summary>One recorded sound file: a row of the sound sheet (game/data/sounds.csv).</summary>
    public sealed class SoundFile
    {
        public const int MaxStartMs = 60000;
        public const int MaxLeadMs = 5000;
        public const int MinVolumeDb = -60, MaxVolumeDb = 12;
        public const int MaxPitchSemitones = 12;

        public SoundFile(string id, string file, int startMs, int leadMs, int volumeDb, int pitchSemitones, int endMs = 0,
            IReadOnlyList<int>? stepsMs = null)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("a sound needs an id", nameof(id));
            if (string.IsNullOrEmpty(file)) throw new ArgumentException("a sound needs a file", nameof(file));
            if (startMs < 0 || startMs > MaxStartMs) throw new ArgumentOutOfRangeException(nameof(startMs), startMs, $"0 to {MaxStartMs} ms");
            if (leadMs < 0 || leadMs > MaxLeadMs) throw new ArgumentOutOfRangeException(nameof(leadMs), leadMs, $"0 to {MaxLeadMs} ms");
            if (volumeDb < MinVolumeDb || volumeDb > MaxVolumeDb) throw new ArgumentOutOfRangeException(nameof(volumeDb), volumeDb, $"{MinVolumeDb} to {MaxVolumeDb} dB");
            if (pitchSemitones < 0 || pitchSemitones > MaxPitchSemitones)
                throw new ArgumentOutOfRangeException(nameof(pitchSemitones), pitchSemitones, $"0 to {MaxPitchSemitones} semitones");
            var steps = stepsMs ?? Array.Empty<int>();
            string? bad = Problem(startMs, leadMs, endMs, steps);
            if (bad != null) throw new ArgumentException(bad, nameof(endMs));
            EndMs = endMs;
            StepsMs = steps;
            Id = id;
            File = file;
            StartMs = startMs;
            LeadMs = leadMs;
            VolumeDb = volumeDb;
            PitchSemitones = pitchSemitones;
        }

        /// <summary>What plays it (see <see cref="SoundSheet"/>).</summary>
        public string Id { get; }

        /// <summary>The file, under game/audio/ ("sfx/hit_light.mp3").</summary>
        public string File { get; }

        /// <summary>Milliseconds into the file it starts playing: the silence before the sound is skipped (scripts/sound_scan.py measures it).</summary>
        public int StartMs { get; }

        /// <summary>
        /// Milliseconds of the sound (from <see cref="StartMs"/>) before its moment: a strike's whoosh starts this long before the
        /// strike comes out, so its loudest point lands on it. 0 = it starts on its moment.
        /// </summary>
        public int LeadMs { get; }

        /// <summary>Its volume, dB (0 = as recorded).</summary>
        public int VolumeDb { get; }

        /// <summary>
        /// Each play shifts its pitch at random by up to this many semitones either way (Chan: 2, so it plays at 0.89 to 1.12 the
        /// speed; 5 changed the speed too much), so it never sounds the same twice. 0 = as recorded (the music).
        /// </summary>
        public int PitchSemitones { get; }

        /// <summary>
        /// Milliseconds into the file it stops (a part of a file: the quick step's two feet share one recording), or 0 to play on
        /// to the end of the file.
        /// </summary>
        public int EndMs { get; }

        /// <summary>
        /// A footstep loop's footfalls (Chan, 2026-12-14: the jog and the run): the milliseconds into the file each foot lands,
        /// rising. Each plays as one of the animation's feet lands (<see cref="Step"/>), in turn, round and round. Empty = not a
        /// footstep loop.
        /// </summary>
        public IReadOnlyList<int> StepsMs { get; }

        public bool IsFootsteps => StepsMs.Count > 0;

        /// <summary>
        /// The <paramref name="n"/>th footfall played (counting on round the loop): from <see cref="LeadMs"/> before its footfall
        /// in the file to as long before the next one (so the next footfall is never heard early), the last to <see cref="EndMs"/>
        /// (0 = the end of the file).
        /// </summary>
        public (int fromMs, int untilMs) Step(long n)
        {
            if (StepsMs.Count == 0) throw new InvalidOperationException($"sound '{Id}' has no footfalls");
            int i = (int)(((n % StepsMs.Count) + StepsMs.Count) % StepsMs.Count);
            int until = i + 1 < StepsMs.Count ? StepsMs[i + 1] - LeadMs : EndMs;
            return (StepsMs[i] - LeadMs, until);
        }

        /// <summary>What is wrong with an end and footfalls for a row starting at <paramref name="startMs"/>, or null.</summary>
        public static string? Problem(int startMs, int leadMs, int endMs, IReadOnlyList<int> stepsMs)
        {
            if (endMs < 0 || endMs > MaxStartMs) return $"end must be 0 (to the end of the file) or up to {MaxStartMs} ms";
            if (endMs > 0 && endMs <= startMs) return $"end ({endMs} ms) must come after start ({startMs} ms)";
            for (int i = 0; i < stepsMs.Count; i++)
            {
                if (stepsMs[i] - leadMs < 0) return $"footfall {stepsMs[i]} ms is less than the lead ({leadMs} ms) into the file";
                if (i > 0 && stepsMs[i] - stepsMs[i - 1] <= leadMs)
                    return $"footfalls must rise, each more than the lead ({leadMs} ms) after the one before ({stepsMs[i - 1]} then {stepsMs[i]})";
                if (endMs > 0 && stepsMs[i] >= endMs) return $"footfall {stepsMs[i]} ms is past the end ({endMs} ms)";
            }
            if (stepsMs.Count == 1) return "a footstep loop needs at least two footfalls";
            return null;
        }

        /// <summary>The playback speed (Godot's pitch scale) for a shift of <paramref name="semitones"/>: twice as fast an octave (12) up.</summary>
        public static double SpeedOf(double semitones) => Math.Pow(2, semitones / 12);

        /// <summary>
        /// When to start it for a moment <paramref name="momentFrame"/> sim frames into a move (a strike's first active frame), and
        /// how far into the file: <see cref="LeadMs"/> early, from <see cref="StartMs"/>; if the move has less time than that
        /// before its moment, at once (frame 0), that much further in. Played at <paramref name="speed"/> (a pitch shift: higher
        /// plays faster), its lead takes that much less time, so its loudest point still lands on the moment.
        /// </summary>
        public (int frame, int fromMs) PlayFor(int momentFrame, double speed = 1)
        {
            if (speed <= 0) throw new ArgumentOutOfRangeException(nameof(speed), speed, "a playback speed above 0");
            double momentMs = Math.Max(0, momentFrame) * 1000.0 / Sim.TicksPerSecond;
            double leadMs = LeadMs / speed;
            if (leadMs <= momentMs)
            {
                int leadFrames = (int)Math.Ceiling(leadMs * Sim.TicksPerSecond / 1000 - 1e-9);
                return (Math.Max(0, momentFrame - leadFrames), StartMs);
            }
            return (0, StartMs + (int)Math.Round((leadMs - momentMs) * speed));
        }
    }

    /// <summary>
    /// Chan's recorded sounds (2026-12-14), from game/data/sounds.csv: each row one file, rows sharing an id alternatives the game
    /// picks from at random. The ids the game plays: <see cref="Named"/> (hits by weight, block, parry, a strike's whoosh by weight,
    /// the fight music), and any move's id (techniques.csv), which plays when that move comes out (纵云梯, 瞬身术).
    /// </summary>
    public sealed class SoundSheet
    {
        public const string HitLight = "hit_light", HitMedium = "hit_medium", HitHeavy = "hit_heavy";
        public const string Block = "block", Parry = "parry";
        public const string WhooshLight = "whoosh_light", WhooshMedium = "whoosh_medium", WhooshHeavy = "whoosh_heavy";

        /// <summary>
        /// Footsteps (Chan 2026-12-14): <see cref="JogSteps"/> and <see cref="RunSteps"/> loop while jogging at ease and running,
        /// each footfall in the file on a foot landing (<see cref="SoundFile.StepsMs"/>); a quick step plays
        /// <see cref="QuickStepLead"/> as its leading foot lands and <see cref="QuickStepFollow"/> as the other does
        /// (<see cref="Poses.PoseSheet.QuickStepLandings"/>). The run's stop is silent.
        /// </summary>
        public const string JogSteps = "jog_steps", RunSteps = "run_steps", QuickStepLead = "quick_step_lead", QuickStepFollow = "quick_step_follow";

        /// <summary>The finishing hit, you or the enemy beaten, whatever the hit (feel.csv ko plays "finisher"; Chan 2026-12-14).</summary>
        public const string Finisher = "finisher";

        /// <summary>
        /// Chan (Dec 2026): <see cref="PerfectClash"/> for a perfect clash (feel.csv perfect_clash), and <see cref="StunBreak"/> as an
        /// enemy's stun gauge breaks, instead of the hit's own sound (feel.csv stun_break).
        /// </summary>
        public const string PerfectClash = "perfect_clash", StunBreak = "stun_break";

        /// <summary>A grab catches (feel.csv grab; Chan, 2026-12-23). One that touches but fails plays <see cref="Block"/>.</summary>
        public const string Grab = "grab";

        /// <summary>
        /// 炼气 (Chan 2026-12-14): <see cref="Lianqi"/> as a heal or buff starts channelling (cut short if it's broken), then
        /// <see cref="LianqiBuff"/> as a buff goes up (易筋经) or <see cref="LianqiHeal"/> as a heal lands (佛心法).
        /// </summary>
        public const string Lianqi = "lianqi", LianqiBuff = "lianqi_buff", LianqiHeal = "lianqi_heal";

        /// <summary>The fights' music, looped (its loop point is in the file's import settings). <see cref="MusicBoss"/>, if there is one, for the boss.</summary>
        public const string MusicFight = "music_fight", MusicBoss = "music_boss";

        /// <summary>The later floors' music (Chan, 2026-12-22: 11 to 20; run.csv deep_music_from), instead of <see cref="MusicFight"/>.</summary>
        public const string MusicFightDeep = "music_fight_deep";

        /// <summary>The opening theme (Chan, 2026-12-22): on the title screen, until a run starts; then <see cref="MusicFight"/>.</summary>
        public const string MusicTitle = "music_title";

        /// <summary>
        /// The menus' own sounds (Chan's sound brief, picked 2026-12-25): the focus moves, a choice is accepted, back, the confirm step
        /// comes up, something can't be done, the technique shown changes, the pause opens and closes; then a technique put on its
        /// button and the chamber card. Not part of the fight: they play whatever the feel kit (F3) is.
        /// </summary>
        public const string UiMove = "ui_move", UiConfirm = "ui_confirm", UiBack = "ui_back", UiOpen = "ui_open", UiBlocked = "ui_blocked",
            UiPage = "ui_page", UiPause = "ui_pause", UiResume = "ui_resume", TechniqueBound = "technique_bound", ChamberCard = "chamber_card";

        /// <summary>Every menu sound.</summary>
        public static readonly string[] Menus =
        {
            UiMove, UiConfirm, UiBack, UiOpen, UiBlocked, UiPage, UiPause, UiResume, TechniqueBound, ChamberCard,
        };

        /// <summary>Every id the game plays by name (besides move ids).</summary>
        public static readonly string[] Named =
        {
            HitLight, HitMedium, HitHeavy, Block, Parry, WhooshLight, WhooshMedium, WhooshHeavy, Finisher, PerfectClash, StunBreak, Grab,
            Lianqi, LianqiBuff, LianqiHeal, JogSteps, RunSteps, QuickStepLead, QuickStepFollow, MusicFight, MusicFightDeep, MusicBoss, MusicTitle,
            UiMove, UiConfirm, UiBack, UiOpen, UiBlocked, UiPage, UiPause, UiResume, TechniqueBound, ChamberCard,
        };

        private readonly List<SoundFile> _all;
        private readonly Dictionary<string, List<SoundFile>> _byId = new Dictionary<string, List<SoundFile>>(StringComparer.Ordinal);

        public SoundSheet(IEnumerable<SoundFile> files)
        {
            _all = new List<SoundFile>(files);
            foreach (var f in _all)
            {
                if (!_byId.TryGetValue(f.Id, out var list)) _byId[f.Id] = list = new List<SoundFile>();
                list.Add(f);
            }
        }

        /// <summary>Every row, in sheet order.</summary>
        public IReadOnlyList<SoundFile> All => _all;

        /// <summary>The files for <paramref name="id"/> (alternatives), or none.</summary>
        public IReadOnlyList<SoundFile> Of(string id) => _byId.TryGetValue(id, out var list) ? list : (IReadOnlyList<SoundFile>)Array.Empty<SoundFile>();

        public bool Has(string id) => _byId.ContainsKey(id);

        /// <summary>The hit sound for a strike of <paramref name="weight"/> (a pure energy one counts as heavy).</summary>
        public static string HitFor(Weight weight) => weight == Weight.Light ? HitLight : weight == Weight.Medium ? HitMedium : HitHeavy;

        /// <summary>The whoosh for a strike of <paramref name="weight"/>.</summary>
        public static string WhooshFor(Weight weight) => weight == Weight.Light ? WhooshLight : weight == Weight.Medium ? WhooshMedium : WhooshHeavy;

        /// <summary>
        /// True if <paramref name="t"/> swings through the air (Chan: a punch's whoosh, whether it hits or not): a strike with a
        /// reach, not a grab, a guard, a dash or pure energy.
        /// </summary>
        public static bool Whooshes(Technique t) => t.ReachCm > 0 && !t.IsGrab && !t.IsGuard && !t.IsDash && !t.IsEnergy;

        /// <summary>The ids a feel sheet's recorded sounds need (hit needs all three weights).</summary>
        public static IEnumerable<string> Needs(FeelSound sound)
        {
            switch (sound)
            {
                case FeelSound.Hit:
                case FeelSound.Hits: return new[] { HitLight, HitMedium, HitHeavy };
                case FeelSound.Heavy: return new[] { HitHeavy };
                case FeelSound.Block: return new[] { Block };
                case FeelSound.Parry: return new[] { Parry };
                case FeelSound.Finisher: return new[] { Finisher };
                case FeelSound.PerfectClash: return new[] { PerfectClash };
                case FeelSound.StunBreak: return new[] { StunBreak };
                case FeelSound.Grab: return new[] { Grab };
                default: return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Problems between this sheet and the others: an id that is neither one the game plays (<see cref="Named"/>) nor a move,
        /// and a recorded sound the feel sheet uses with no file.
        /// </summary>
        public List<string> Check(IEnumerable<Technique> techniques, FeelSheet feel)
        {
            var errors = new List<string>();
            var moves = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in techniques) moves.Add(t.Id);
            var named = new HashSet<string>(Named, StringComparer.Ordinal);
            foreach (var id in _byId.Keys)
                if (!named.Contains(id) && !moves.Contains(id))
                    errors.Add($"sound '{id}': not one the game plays ({string.Join(", ", Named)}) or a move's id");
            foreach (var f in _all)
            {
                bool loop = f.Id == JogSteps || f.Id == RunSteps;
                if (loop && !f.IsFootsteps) errors.Add($"sound '{f.Id}' ({f.File}): a footstep loop needs its footfalls (steps)");
                if (!loop && f.IsFootsteps) errors.Add($"sound '{f.Id}' ({f.File}): only {JogSteps} and {RunSteps} take footfalls (steps)");
            }
            foreach (var pair in FeelSheet.EventNames)
                foreach (var need in Needs(feel[pair.Value].Sound))
                    if (!Has(need)) errors.Add($"feel.csv {pair.Key} plays '{feel[pair.Value].Sound.ToString().ToLowerInvariant()}': no '{need}' row in sounds.csv");
            return errors;
        }
    }

    /// <summary>Reads and checks the sound sheet. Bad rows are reported, never loaded.</summary>
    public static class SoundCsv
    {
        public static readonly string[] Columns = { "id", "file", "start", "lead", "volume", "pitch" };

        /// <summary>Columns a sheet may leave out: end (0 = to the end of the file) and steps (a footstep loop's footfalls, ms; ms; ...).</summary>
        public static readonly string[] OptionalColumns = { "end", "steps" };

        public sealed class Result
        {
            public Result(SoundSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public SoundSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        private static bool IsId(string s)
        {
            if (s.Length == 0) return false;
            foreach (char c in s)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_')) return false;
            return true;
        }

        private static bool IsFile(string s)
        {
            if (s.Length == 0 || s.StartsWith("/", StringComparison.Ordinal) || s.Contains("..")) return false;
            foreach (char c in s)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-' || c == '.' || c == '/')) return false;
            string lower = s.ToLowerInvariant();
            return lower.EndsWith(".mp3", StringComparison.Ordinal) || lower.EndsWith(".ogg", StringComparison.Ordinal)
                || lower.EndsWith(".wav", StringComparison.Ordinal);
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var files = new List<SoundFile>();
            var lines = CsvText.SplitLines(text);
            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add($"line 1: file is empty, expected a header row '{string.Join(",", Columns)}'");
                return new Result(null, errors);
            }
            var header = CsvText.SplitRow(lines[headerIndex]);
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            foreach (var name in Columns)
                if (!col.ContainsKey(name)) errors.Add($"line {headerIndex + 1}: missing column '{name}'");
            if (errors.Count > 0) return new Result(null, errors);

            var seenFile = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                string Cell(string name) => col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;
                var id = Cell("id");
                var file = Cell("file");
                bool ok = true;
                if (!IsId(id))
                {
                    errors.Add($"line {lineNo}: id '{id}' must be lower-case letters, digits and _");
                    ok = false;
                }
                if (!IsFile(file))
                {
                    errors.Add($"line {lineNo} ({id}, file): '{file}' must be a path under game/audio/ (letters, digits, _ - . /) ending .mp3, .ogg or .wav");
                    ok = false;
                }
                else if (seenFile.TryGetValue(id + " " + file, out var first))
                {
                    errors.Add($"line {lineNo} ({id}): '{file}' is already on line {first}");
                    ok = false;
                }
                else seenFile[id + " " + file] = lineNo;
                int Number(string name, int min, int max, string unit)
                {
                    var raw = Cell(name);
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max) return v;
                    errors.Add($"line {lineNo} ({id}, {name}): must be a whole number from {min} to {max}{unit}, got '{raw}'");
                    ok = false;
                    return 0;
                }
                int start = Number("start", 0, SoundFile.MaxStartMs, " ms");
                int lead = Number("lead", 0, SoundFile.MaxLeadMs, " ms");
                int volume = Number("volume", SoundFile.MinVolumeDb, SoundFile.MaxVolumeDb, " dB");
                int pitch = Number("pitch", 0, SoundFile.MaxPitchSemitones, " semitones");
                int end = col.ContainsKey("end") && Cell("end").Length > 0 ? Number("end", 0, SoundFile.MaxStartMs, " ms") : 0;
                var steps = new List<int>();
                var stepsRaw = col.ContainsKey("steps") ? Cell("steps") : string.Empty;
                if (stepsRaw.Length > 0)
                    foreach (var part in stepsRaw.Split(';'))
                    {
                        if (int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) && ms >= 0 && ms <= SoundFile.MaxStartMs)
                            steps.Add(ms);
                        else
                        {
                            errors.Add($"line {lineNo} ({id}, steps): '{stepsRaw}' must be footfall times in ms, split by ;");
                            ok = false;
                            break;
                        }
                    }
                if (ok && SoundFile.Problem(start, lead, end, steps) is string bad)
                {
                    errors.Add($"line {lineNo} ({id}, {(steps.Count > 0 ? "steps" : "end")}): {bad}");
                    ok = false;
                }
                if (ok) files.Add(new SoundFile(id, file, start, lead, volume, pitch, end, steps));
            }
            if (errors.Count == 0 && files.Count == 0) errors.Add($"line {lines.Count}: no sound rows, expected at least one");
            return new Result(errors.Count == 0 ? new SoundSheet(files) : null, errors);
        }
    }
}
