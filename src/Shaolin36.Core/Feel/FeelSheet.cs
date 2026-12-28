using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Feel
{
    /// <summary>The kinds of strike the feel kit tells apart. Each is one row of the feel sheet.</summary>
    public enum FeelEvent
    {
        /// <summary>A light or medium hit lands.</summary>
        Hit,
        /// <summary>A heavy hit lands.</summary>
        HeavyHit,
        /// <summary>A Qi-empowered hit lands.</summary>
        EmpoweredHit,
        /// <summary>A hit lands on hyper armor: damage, no flinch.</summary>
        ArmorHit,
        /// <summary>A 化劲 parry blocks the hit (not perfect).</summary>
        Block,
        /// <summary>A perfect parry.</summary>
        PerfectParry,
        /// <summary>Same-weight clash: both recoil.</summary>
        ClashRecoil,
        /// <summary>The heavier move wins its clash and its hit lands.</summary>
        ClashBreak,
        /// <summary>The lighter striker is knocked aside in a clash.</summary>
        ClashLost,
        /// <summary>A perfect clash.</summary>
        PerfectClash,
        /// <summary>The hit that takes the last HP.</summary>
        Ko,
        /// <summary>A strike passes through a 轻功 dash's invincible frames (a just dodge).</summary>
        JustDodge,
        /// <summary>A 擒拿 grab catches (the hold starts).</summary>
        Grab,
        /// <summary>A 擒拿 grab's throw lands (and 龙爪手's knockdown strike).</summary>
        Throw,
        /// <summary>Two pure energy moves meet and cancel out (狮吼功 into 狮吼功).</summary>
        EnergyCancel,
        /// <summary>A held fighter breaks out of a grab with a grab of their own, or slips a 龙爪手 that ran out of taps.</summary>
        GrabBreak,
        /// <summary>Chan's walls: a fighter pushed by an attack slams into the arena's edge.</summary>
        Wall,
        /// <summary>
        /// A body knocked down or out hits the floor at the end of its fall (Chan, Dec 2026; look only: the game plays its
        /// shake, spark and sound, never a freeze).
        /// </summary>
        Land,
        /// <summary>
        /// Chan's stun gauge (Dec 2026): the event that empties an enemy's stun gauge, so it's dizzy (not the KO hit, which is
        /// <see cref="Ko"/>). The big beat: the enemy is open for stun_dizzy_frames.
        /// </summary>
        StunBreak,
    }

    /// <summary>The sounds the game can make for a strike (synthesised in game until there are real sound files).</summary>
    /// <summary>
    /// A feel event's sound. Chan's recordings (2026-12-14; files and timing in game/data/sounds.csv): <see cref="Hit"/>,
    /// <see cref="Heavy"/>, <see cref="Block"/> and <see cref="Parry"/>. The rest are made in game, placeholders until recorded.
    /// </summary>
    public enum FeelSound
    {
        None,
        Thud,
        Smack,
        Crack,
        /// <summary>Recorded: a block (sounds.csv block).</summary>
        Block,
        Ring,
        Clang,
        Gong,
        /// <summary>A light rush of air, for a just dodge.</summary>
        Whoosh,
        /// <summary>Recorded: a hit, light, medium or heavy as the strike's weight is (sounds.csv hit_light / hit_medium / hit_heavy).</summary>
        Hit,
        /// <summary>Recorded: the heavy hit, whatever the move's weight (a throw, a slam into the wall).</summary>
        Heavy,
        /// <summary>Recorded: a parry (sounds.csv parry).</summary>
        Parry,
        /// <summary>Recorded: the finishing hit, whatever it was (sounds.csv finisher; Chan 2026-12-14: you or the enemy beaten).</summary>
        Finisher,
        /// <summary>
        /// Recorded: both moves' hit sounds at once, each by its own weight (Chan, Dec 2026: a clash has no sound of its own, just
        /// the two hits). Written "hits" in the sheet.
        /// </summary>
        Hits,
        /// <summary>Recorded: the perfect clash (sounds.csv perfect_clash; Chan, Dec 2026). Written "perfect_clash".</summary>
        PerfectClash,
        /// <summary>
        /// Recorded: an enemy's stun gauge broken (sounds.csv stun_break; Chan, Dec 2026), instead of the hit's own sound.
        /// Written "stun_break".
        /// </summary>
        StunBreak,
        /// <summary>Recorded: a grab catches (sounds.csv grab; Chan, 2026-12-23).</summary>
        Grab,
    }

    /// <summary>One row of the feel sheet: what one kind of strike looks, sounds and feels like.</summary>
    public sealed class FeelRow
    {
        public FeelRow(FeelEvent @event, int hitStopFrames, int shakeCm, int pushCm, int sparkCm, FeelSound sound, int slowFrames = 0,
            int slowPct = FeelSheet.DefaultSlowPct, int kickCm = 0, int hurtPct = 100, int slowOutFrames = 0, int hushFrames = 0,
            int hushPct = FeelSheet.DefaultHushPct)
        {
            KickCm = kickCm;
            HurtPct = hurtPct;
            SlowOutFrames = slowOutFrames;
            HushFrames = hushFrames;
            HushPct = hushPct;
            SlowFrames = slowFrames;
            SlowPct = slowPct;
            Event = @event;
            HitStopFrames = hitStopFrames;
            ShakeCm = shakeCm;
            PushCm = pushCm;
            SparkCm = sparkCm;
            Sound = sound;
        }

        public FeelEvent Event { get; }

        /// <summary>Sim ticks the whole fight freezes right after the strike.</summary>
        public int HitStopFrames { get; }

        /// <summary>Camera shake, in centimetres.</summary>
        public int ShakeCm { get; }

        /// <summary>Camera push toward the strike, in centimetres.</summary>
        public int PushCm { get; }

        /// <summary>Size of the spark burst, in centimetres (0 = none).</summary>
        public int SparkCm { get; }

        public FeelSound Sound { get; }

        /// <summary>
        /// Sim ticks the game then plays slowed (at <see cref="SlowPct"/>). Only the screen slows: the rules still run tick by
        /// tick, so frame data and stamina are unchanged. The playtest slows for your own just dodge and for the knockout.
        /// </summary>
        public int SlowFrames { get; }

        /// <summary>
        /// How fast the slowdown plays, % of normal speed (50 = half): the screen shows a tick every 100 / SlowPct frames.
        /// <see cref="SlowFrames"/> x 100 / SlowPct frames is how long it lasts (15 ticks at 25 = 60 frames, a second).
        /// </summary>
        public int SlowPct { get; }

        /// <summary>How far the camera is knocked along the blow, in centimetres (0 = not at all).</summary>
        public int KickCm { get; }

        /// <summary>The share of the shake and the kick left when you are the one struck, %.</summary>
        public int HurtPct { get; }

        /// <summary>Screen frames the game takes to come back up to full speed after a slowdown (0 = at once).</summary>
        public int SlowOutFrames { get; }

        /// <summary>Screen frames the music is lowered from the strike on, before it comes back (0 = plays on).</summary>
        public int HushFrames { get; }

        /// <summary>How loud the music stays while it is lowered, % of its own level.</summary>
        public int HushPct { get; }
    }

    /// <summary>The feel sheet (game/data/feel.csv): one row per <see cref="FeelEvent"/>.</summary>
    public sealed class FeelSheet
    {
        public const int MaxHitStop = 30;
        public const int MaxShake = 50;
        public const int MaxPush = 100;
        public const int MaxSpark = 200;
        public const int MaxSlow = 120;
        public const int DefaultSlowPct = 50;
        public const int MaxKick = 50;
        public const int MaxSlowOut = 60;
        public const int MaxHush = 300;
        public const int DefaultHushPct = 70;

        /// <summary>The optional row for a light strike's hit; without it, it has the "hit" row like a medium one.</summary>
        public const string LightHitName = "light_hit";

        /// <summary>The sheet name of every event, in sheet order.</summary>
        public static readonly IReadOnlyDictionary<string, FeelEvent> EventNames = new Dictionary<string, FeelEvent>(StringComparer.Ordinal)
        {
            ["hit"] = FeelEvent.Hit,
            ["heavy_hit"] = FeelEvent.HeavyHit,
            ["empowered_hit"] = FeelEvent.EmpoweredHit,
            ["armor_hit"] = FeelEvent.ArmorHit,
            ["block"] = FeelEvent.Block,
            ["perfect_parry"] = FeelEvent.PerfectParry,
            ["clash_recoil"] = FeelEvent.ClashRecoil,
            ["clash_break"] = FeelEvent.ClashBreak,
            ["clash_lost"] = FeelEvent.ClashLost,
            ["perfect_clash"] = FeelEvent.PerfectClash,
            ["ko"] = FeelEvent.Ko,
            ["just_dodge"] = FeelEvent.JustDodge,
            ["grab"] = FeelEvent.Grab,
            ["throw"] = FeelEvent.Throw,
            ["energy_cancel"] = FeelEvent.EnergyCancel,
            ["grab_break"] = FeelEvent.GrabBreak,
            ["wall"] = FeelEvent.Wall,
            ["land"] = FeelEvent.Land,
            ["stun_break"] = FeelEvent.StunBreak,
        };

        public static readonly string[] Columns = { "event", "hitstop", "shake", "push", "spark", "sound" };

        private readonly Dictionary<FeelEvent, FeelRow> _rows;

        private readonly FeelRow? _lightHit;

        internal FeelSheet(Dictionary<FeelEvent, FeelRow> rows, FeelRow? lightHit = null)
        {
            _rows = rows;
            _lightHit = lightHit;
        }

        public FeelRow this[FeelEvent e] => _rows[e];

        /// <summary>
        /// The row for <paramref name="hit"/>: its event's, or the light_hit row for a light strike that lands without knocking
        /// down. (That row's event is still <see cref="FeelEvent.Hit"/>, so its ink and its lean are a hit's.)
        /// </summary>
        public FeelRow For(HitEvent hit)
        {
            var e = FeelCue.Classify(hit);
            return e == FeelEvent.Hit && _lightHit != null && hit.Technique.Weight == Weight.Light && !hit.KnockedDown ? _lightHit : _rows[e];
        }

        /// <summary>A sheet with every event at zero: no hit-stop, no effects. Handy for tests and for turning the kit off.</summary>
        public static FeelSheet Silent()
        {
            var rows = new Dictionary<FeelEvent, FeelRow>();
            foreach (FeelEvent e in Enum.GetValues(typeof(FeelEvent))) rows[e] = new FeelRow(e, 0, 0, 0, 0, FeelSound.None);
            return new FeelSheet(rows);
        }
    }

    /// <summary>Reads and checks the feel sheet. Bad rows are reported, never loaded.</summary>
    public static class FeelCsv
    {
        public sealed class Result
        {
            public Result(FeelSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public FeelSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var rows = new Dictionary<FeelEvent, FeelRow>();
            var lineOf = new Dictionary<FeelEvent, int>();
            FeelRow? lightHit = null;
            int lightLine = 0;
            var lines = CsvText.SplitLines(text);

            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add("line 1: file is empty, expected a header row 'event,hitstop,shake,push,spark,sound'");
                return new Result(null, errors);
            }

            var header = CsvText.SplitRow(lines[headerIndex]);
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            foreach (var name in FeelSheet.Columns)
            {
                if (!col.ContainsKey(name)) errors.Add($"line {headerIndex + 1}: missing column '{name}'");
            }
            if (errors.Count > 0) return new Result(null, errors);

            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                string Cell(string name) => !col.ContainsKey(name) ? string.Empty : col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;

                var eventName = Cell("event");
                bool light = eventName == FeelSheet.LightHitName;
                var e = FeelEvent.Hit;
                if (!light && !FeelSheet.EventNames.TryGetValue(eventName, out e))
                {
                    errors.Add($"line {lineNo}: unknown event '{eventName}' (expected one of {string.Join(", ", FeelSheet.EventNames.Keys)})");
                    continue;
                }
                int first = light ? lightLine : lineOf.TryGetValue(e, out var line) ? line : 0;
                if (first > 0)
                {
                    errors.Add($"line {lineNo}: duplicate event '{eventName}' (first on line {first})");
                    continue;
                }
                if (light) lightLine = lineNo;
                else lineOf[e] = lineNo;

                bool ok = true;
                int Number(string name, int max)
                {
                    var raw = Cell(name);
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= 0 && v <= max) return v;
                    errors.Add($"line {lineNo} ({eventName}, {name}): must be a whole number from 0 to {max}, got '{raw}'");
                    ok = false;
                    return 0;
                }

                int hitStop = Number("hitstop", FeelSheet.MaxHitStop);
                int shake = Number("shake", FeelSheet.MaxShake);
                int push = Number("push", FeelSheet.MaxPush);
                int spark = Number("spark", FeelSheet.MaxSpark);
                int slow = col.ContainsKey("slow") && Cell("slow").Length > 0 ? Number("slow", FeelSheet.MaxSlow) : 0;
                int slowPct = FeelSheet.DefaultSlowPct;
                if (col.ContainsKey("slow_pct") && Cell("slow_pct").Length > 0)
                {
                    slowPct = Number("slow_pct", 100);
                    if (ok && slowPct < 10)
                    {
                        errors.Add($"line {lineNo} ({eventName}, slow_pct): must be from 10 to 100 (% of normal speed), got '{Cell("slow_pct")}'");
                        ok = false;
                    }
                }

                int Optional(string name, int max, int empty) => Cell(name).Length > 0 ? Number(name, max) : empty;
                int kick = Optional("kick", FeelSheet.MaxKick, 0);
                int hurtPct = Optional("hurt_pct", 100, 100);
                int slowOut = Optional("slow_out", FeelSheet.MaxSlowOut, 0);
                int hush = Optional("hush", FeelSheet.MaxHush, 0);
                int hushPct = Optional("hush_pct", 100, FeelSheet.DefaultHushPct);

                var soundRaw = Cell("sound");
                // perfect_clash, stun_break: the sheet's words may have underscores between them.
                if (!Enum.TryParse<FeelSound>(soundRaw.Replace("_", ""), true, out var sound) || !Enum.IsDefined(typeof(FeelSound), sound)
                    || int.TryParse(soundRaw, out _))
                {
                    errors.Add($"line {lineNo} ({eventName}, sound): unknown sound '{soundRaw}' (expected none, hit, hits, heavy, block, parry, finisher, perfect_clash, stun_break, grab, thud, smack, crack, ring, clang, gong or whoosh)");
                    ok = false;
                }

                if (!ok) continue;
                var row = new FeelRow(e, hitStop, shake, push, spark, sound, slow, slowPct, kick, hurtPct, slowOut, hush, hushPct);
                if (light) lightHit = row;
                else rows[e] = row;
            }

            foreach (var pair in FeelSheet.EventNames)
            {
                if (!lineOf.ContainsKey(pair.Value)) errors.Add($"line {lines.Count}: missing event '{pair.Key}'");
            }

            return new Result(errors.Count == 0 ? new FeelSheet(rows, lightHit) : null, errors);
        }
    }
}
