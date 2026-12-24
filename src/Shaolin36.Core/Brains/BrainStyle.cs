using System;
using System.Collections.Generic;
using System.Globalization;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Brains
{
    /// <summary>
    /// One row of the brain sheet (game/data/brains.csv): the knobs that make an opponent brain
    /// slow or sharp, timid or aggressive. Percentages are chances out of 100; frames are sim ticks.
    /// </summary>
    public sealed class BrainStyle
    {
        public const int MaxReaction = 60;
        public const int MaxThinkEvery = 120;

        public BrainStyle(string id, string name, int reaction, int thinkEvery, int aggression, int punish, int chain,
            int parry, int perfect, int step, int circle, int restBelow, int heavy, int guess = 0, int heal = 0, int grab = 0, int clash = 0, int breakOut = 0, int relock = 0,
            int getUpMin = 0, int getUpMax = 0, int stepInPause = 0, int crossChain = 0, int escapeHits = 0, int escapeHitsFree = 0, int downHit = 0,
            Weight poise = Weight.Light, int charge = 0, int size = 100, int observe = 0, int backOff = 100, int walk = 100, int flee = 0)
        {
            if (walk < Fighter.MinWalkPct || walk > Fighter.MaxWalkPct)
                throw new ArgumentOutOfRangeException(nameof(walk), walk, $"a walking speed from {Fighter.MinWalkPct} to {Fighter.MaxWalkPct}%");
            Walk = walk;
            if (flee < 0 || flee > 100) throw new ArgumentOutOfRangeException(nameof(flee), flee, "a chance from 0 to 100%");
            Flee = flee;
            if (backOff < 0 || backOff > 100) throw new ArgumentOutOfRangeException(nameof(backOff), backOff, "a chance from 0 to 100%");
            BackOff = backOff;
            if (observe < 0 || observe > MaxObserve) throw new ArgumentOutOfRangeException(nameof(observe), observe, $"from 0 to {MaxObserve} frames");
            Observe = observe;
            if (size < Fighter.MinSizePct || size > Fighter.MaxSizePct)
                throw new ArgumentOutOfRangeException(nameof(size), size, $"a body size from {Fighter.MinSizePct} to {Fighter.MaxSizePct}%");
            Size = size;
            if (charge < 0 || charge > 100) throw new ArgumentOutOfRangeException(nameof(charge), charge, "a chance from 0 to 100");
            Charge = charge;
            if (poise == Weight.Energy) throw new ArgumentOutOfRangeException(nameof(poise), poise, "light, medium or heavy");
            Poise = poise;
            DownHit = downHit;
            if (escapeHits < 0 || escapeHits > MaxEscapeHits) throw new ArgumentOutOfRangeException(nameof(escapeHits), escapeHits, $"from 0 to {MaxEscapeHits} hits");
            if (escapeHitsFree < 0 || escapeHitsFree > MaxEscapeHits) throw new ArgumentOutOfRangeException(nameof(escapeHitsFree), escapeHitsFree, $"from 0 to {MaxEscapeHits} hits");
            CrossChain = crossChain;
            EscapeHits = escapeHits;
            EscapeHitsFree = escapeHitsFree;
            if (getUpMin < 0 || getUpMax < getUpMin) throw new ArgumentOutOfRangeException(nameof(getUpMax), getUpMax, "from get_up_min up");
            if (stepInPause < 0 || stepInPause > MaxStepInPause) throw new ArgumentOutOfRangeException(nameof(stepInPause), stepInPause, $"from 0 to {MaxStepInPause} frames");
            StepInPause = stepInPause;
            GetUpMin = getUpMin;
            GetUpMax = getUpMax;
            Relock = relock;
            BreakOut = breakOut;
            Clash = clash;
            Grab = grab;
            Heal = heal;
            Id = id;
            Name = name;
            Reaction = reaction;
            ThinkEvery = thinkEvery;
            Aggression = aggression;
            Punish = punish;
            Chain = chain;
            Parry = parry;
            Perfect = perfect;
            Step = step;
            Circle = circle;
            RestBelow = restBelow;
            Heavy = heavy;
            Guess = guess;
        }

        public string Id { get; }
        public string Name { get; }

        /// <summary>Frames between something happening and the brain noticing it (a person takes 15 to 20).</summary>
        public int Reaction { get; }

        /// <summary>In range with nothing to react to, it makes a new choice (attack, circle or wait) this often, in frames.</summary>
        public int ThinkEvery { get; }

        /// <summary>Chance, at each choice in range, that it attacks.</summary>
        public int Aggression { get; }

        /// <summary>Chance that it attacks when it sees you open (recovering, staggered or recoiling) and in reach.</summary>
        public int Punish { get; }

        /// <summary>Chance, at each link of a string, that it presses for the next hit.</summary>
        public int Chain { get; }

        /// <summary>Chance that it answers a strike it sees coming with its 化劲 parry.</summary>
        public int Parry { get; }

        /// <summary>When it parries, the chance it aims for the perfect part of the window (otherwise the plain block part).</summary>
        public int Perfect { get; }

        /// <summary>Chance that it quick-steps to the side to slip a strike it sees coming (tried if it didn't parry), and the chance per choice of a quick step forward to close a long gap.</summary>
        public int Step { get; }

        /// <summary>Chance, at each choice in range where it doesn't attack, that it circles round you instead of waiting.</summary>
        public int Circle { get; }

        /// <summary>Below this much stamina it stops attacking and backs off to breathe (it still defends).</summary>
        public int RestBelow { get; }

        /// <summary>Chance that it picks a heavy technique (such as 铁砂掌) over a lighter one when it attacks.</summary>
        public int Heavy { get; }

        /// <summary>
        /// Chance, at each choice in your reach where it doesn't attack, that it throws its parry on a guess, the way a
        /// person predicts a strike too fast to react to (罗汉拳 hit 1 lands in 13 frames). A wrong guess costs it the
        /// parry's stamina and leaves it open for 27 frames: bait it and punish.
        /// </summary>
        public int Guess { get; }

        /// <summary>
        /// Chance, rolled every think_every frames while it is hurt by at least a heal's worth and well out of your reach,
        /// that it channels its 炼气 heal (佛心法). Hit it during the wind-up or channel to cancel the heal.
        /// </summary>
        public int Heal { get; }

        /// <summary>
        /// Chance, at each choice in reach of its 擒拿 grab where the other fighter can be grabbed, that it grabs (rolled
        /// before <see cref="Aggression"/>). A grab beats a parry, so it is its answer to a fighter who guards a lot.
        /// </summary>
        public int Grab { get; }

        /// <summary>
        /// Chance that it answers a clashable strike it sees coming with a clash (拼招): one of its own strikes timed to land in the
        /// strike's clash window (rolled before <see cref="Parry"/>). <see cref="Perfect"/> is the chance it aims for the perfect frames.
        /// It needs a move quick enough to land in the window after its reaction time, so in practice it clashes slow strikes like 铁砂掌.
        /// </summary>
        public int Clash { get; }

        /// <summary>
        /// Chance, each time it is grabbed (and again at each 龙爪手 strike window), that it breaks out with a grab of its own, pressed
        /// its reaction time after the window opens. Too slow and the window closes first. 0 = never (the novice has no grab at all).
        /// </summary>
        public int BreakOut { get; }

        /// <summary>Slowest relock turn the sheet allows: 2 s per half turn.</summary>
        public const int MaxRelock = 120;

        /// <summary>
        /// After you jump over it (纵云梯) it loses track of you and keeps going the way it was for its reaction time; then it notices
        /// and turns back round to you over this many frames per half turn, backing away from you as it turns (Chan: 0.5-1 s, no
        /// standing still). 0 = the rules' relock_turn_frames. Getting hit turns it the rest of the way at once (relock_turn_frames).
        /// </summary>
        public int Relock { get; }

        /// <summary>Longest stay on the floor the sheet allows: 5 s (the rules' down_max still stands it up by itself sooner).</summary>
        public const int MaxGetUp = 300;

        /// <summary>
        /// Knocked down, it lies on the floor a number of frames rolled from <see cref="GetUpMin"/> to <see cref="GetUpMax"/> (each knockdown)
        /// before it rises or rolls away, even with stamina to spare, so you have a moment to reposition and breathe (Chan). Never sooner than
        /// the rules' down_min; the rules' down_max still stands it up by itself. 0 and 0 = as soon as it can.
        /// </summary>
        public int GetUpMin { get; }

        /// <inheritdoc cref="GetUpMin"/>
        public int GetUpMax { get; }

        /// <summary>Longest observe pause the sheet allows: 3 s.</summary>
        public const int MaxObserve = 180;

        /// <summary>
        /// Chan's rhythm (Dec 2026, with the stun gauge: enemies never tire, but they don't attack forever): after each attack of its
        /// own ends (a strike or a grab, its whole string), it watches you this many frames before it attacks again: no going in,
        /// no punishing, no answering your step in with an attack. It still defends (parry, guard, clash, dodge, escape). That
        /// pause is your opening: long for an easy opponent, short for a hard one. 0 = none.
        /// </summary>
        public int Observe { get; }

        /// <summary>
        /// Chance (0-100%) that after an attack of its own it steps back out of its reach before it watches (Chan: so it isn't left
        /// face to face doing nothing). Chan (Dec 2026): an easy opponent doesn't: it stands its ground right there, and the
        /// observe pause is yours to punish. Decided once an attack. 100 = always (the default), 0 = never.
        /// </summary>
        public int BackOff { get; }

        /// <summary>How fast it walks in a fight, percent of your speed (Chan, 2026-12-24: 巨僧 is slow). Its quick steps are as yours.</summary>
        public int Walk { get; }

        /// <summary>Backing off after its own attack, the chance (0-100) it runs with a quick step back instead of walking (Chan, 2026-12-24: 鼠头僧).</summary>
        public int Flee { get; }

        /// <summary>Longest step-in pause the sheet allows: 1 s.</summary>
        public const int MaxStepInPause = 60;

        /// <summary>
        /// Chan: walk or quick-step in to the reach of one of its attacks and it holds its attacks this many frames, so your quick
        /// step in and 罗汉拳 lands first; after that it is free to attack or move away. It still parries, guards, clashes and dodges,
        /// and punishes an opening. Only your own move in counts (not it walking in to you). 0 = no pause. A mini boss or the boss
        /// never pauses (<see cref="Brain.PausesOnStepIn"/>).
        /// </summary>
        public int StepInPause { get; }

        /// <summary>
        /// Chan's combo chains: at the end of its own string (a numbered hit with no next hit), the chance it chains on into
        /// another of its attacks whose next hit in line has a higher chain number and reaches (the lowest such number first:
        /// 罗汉拳 1-4 then 狮吼功 5).
        /// </summary>
        public int CrossChain { get; }

        /// <summary>Most hits <see cref="EscapeHits"/> may be set to.</summary>
        public const int MaxEscapeHits = 99;

        /// <summary>
        /// Chan: after this many hits in a row of one combo (<see cref="Fighters.Fighter.ComboHitsTaken"/>) it quick-steps out of
        /// the hitstun (a dash if it can't step), when the combo caught it attacking: punishing it or interrupting it. 0 = never.
        /// </summary>
        public int EscapeHits { get; }

        /// <summary>The same when the combo caught it doing nothing: sooner (Chan).</summary>
        public int EscapeHitsFree { get; }

        /// <summary>
        /// Chan: once each time you're knocked down, the chance it goes in and strikes you on the floor with a 下路 attack it knows
        /// (the novice never; the monk, the master and the bosses do). Otherwise it waits for you to stand, as before.
        /// </summary>
        public int DownHit { get; }

        /// <summary>
        /// Chan (扫堂腿): each time it starts a move that can be charged, the chance it holds the button and charges it. Its charge
        /// shows from the first frame of the wind-up (the tell), so the two versions look different at once.
        /// </summary>
        public int Charge { get; }

        /// <summary>
        /// Chan's 架势: how much poise a fighter with this brain has in the practice arena, light, medium or heavy (the numbers are
        /// rules.csv poise_light, poise_medium and poise_heavy): novice light, monk medium, master heavy. A run's enemies take
        /// theirs from run.csv instead (see <see cref="Runs.RunSheet.PoiseOf"/>).
        /// </summary>
        public Weight Poise { get; }

        /// <summary>
        /// Chan (2026-12-14, the medium enemy bigger): its body's size, percent of the stick figure's (100 = yours). A bigger copy of
        /// the same body with the same timing (see <see cref="Fighter.SizePct"/>): longer reach, steps and strides, more room.
        /// In a run too: the enemy has its brain's size (the mini boss and boss are the master's).
        /// </summary>
        public int Size { get; }

        public override string ToString() => $"{Id} ({Name})";
    }

    /// <summary>The brain sheet: one <see cref="BrainStyle"/> per row.</summary>
    public sealed class BrainSheet
    {
        public static readonly string[] Columns =
        {
            "id", "name", "reaction", "think_every", "aggression", "punish", "chain", "parry", "perfect", "step", "circle",
            "rest_below", "heavy", "guess",
        };

        /// <summary>Columns a sheet may leave out (an empty or missing cell is 0).</summary>
        public static readonly string[] OptionalColumns = { "heal", "grab", "clash", "break", "relock", "get_up_min", "get_up_max", "step_in_pause", "cross_chain", "escape_hits", "escape_hits_free", "down_hit", "poise", "charge", "size", "observe", "back_off", "walk", "flee" };

        private readonly List<BrainStyle> _styles;

        internal BrainSheet(List<BrainStyle> styles) => _styles = styles;

        /// <summary>Every style, in sheet order.</summary>
        public IReadOnlyList<BrainStyle> Styles => _styles;

        /// <summary>The style with this id, or null.</summary>
        public BrainStyle? Find(string id) => _styles.Find(s => s.Id == id);
    }

    /// <summary>Reads and checks the brain sheet. Bad rows are reported, never loaded.</summary>
    public static class BrainCsv
    {
        private static readonly Dictionary<string, Weight> PoiseNames =
            new Dictionary<string, Weight>(StringComparer.OrdinalIgnoreCase)
            {
                ["light"] = Weight.Light, ["轻"] = Weight.Light,
                ["medium"] = Weight.Medium, ["中"] = Weight.Medium,
                ["heavy"] = Weight.Heavy, ["重"] = Weight.Heavy,
            };

        /// <summary>Reads a poise cell: light, medium or heavy (轻 中 重), any case. False for anything else.</summary>
        public static bool TryParsePoise(string text, out Weight poise) => PoiseNames.TryGetValue(text ?? "", out poise);

        public sealed class Result
        {
            public Result(BrainSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public BrainSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var styles = new List<BrainStyle>();
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var lines = CsvText.SplitLines(text);

            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add($"line 1: file is empty, expected a header row '{string.Join(",", BrainSheet.Columns)}'");
                return new Result(null, errors);
            }

            var header = CsvText.SplitRow(lines[headerIndex]);
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;
            foreach (var name in BrainSheet.Columns)
            {
                if (!col.ContainsKey(name)) errors.Add($"line {headerIndex + 1}: missing column '{name}'");
            }
            if (errors.Count > 0) return new Result(null, errors);

            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                string Cell(string name) => col.ContainsKey(name) && col[name] < cells.Count ? cells[col[name]].Trim() : string.Empty;

                var id = Cell("id");
                if (id.Length == 0)
                {
                    errors.Add($"line {lineNo}: id is empty");
                    continue;
                }
                if (lineOf.TryGetValue(id, out var first))
                {
                    errors.Add($"line {lineNo}: duplicate id '{id}' (first on line {first})");
                    continue;
                }
                lineOf[id] = lineNo;

                bool ok = true;
                int Number(string name, int min, int max, string unit)
                {
                    var raw = Cell(name);
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max) return v;
                    errors.Add($"line {lineNo} ({id}, {name}): must be a whole number from {min} to {max}{unit}, got '{raw}'");
                    ok = false;
                    return 0;
                }
                int Pct(string name) => Number(name, 0, 100, " (a chance out of 100)");

                int reaction = Number("reaction", 0, BrainStyle.MaxReaction, " frames");
                int thinkEvery = Number("think_every", 1, BrainStyle.MaxThinkEvery, " frames");
                int aggression = Pct("aggression");
                int punish = Pct("punish");
                int chain = Pct("chain");
                int parry = Pct("parry");
                int perfect = Pct("perfect");
                int step = Pct("step");
                int circle = Pct("circle");
                int restBelow = Number("rest_below", 0, 1000, " stamina");
                int heavy = Pct("heavy");
                int guess = Pct("guess");
                int heal = Cell("heal").Length == 0 ? 0 : Pct("heal");
                int grab = Cell("grab").Length == 0 ? 0 : Pct("grab");
                int clash = Cell("clash").Length == 0 ? 0 : Pct("clash");
                int breakOut = Cell("break").Length == 0 ? 0 : Pct("break");
                int relock = Cell("relock").Length == 0 ? 0 : Number("relock", 0, BrainStyle.MaxRelock, " frames");
                int getUpMin = Cell("get_up_min").Length == 0 ? 0 : Number("get_up_min", 0, BrainStyle.MaxGetUp, " frames");
                int getUpMax = Cell("get_up_max").Length == 0 ? getUpMin : Number("get_up_max", 0, BrainStyle.MaxGetUp, " frames");
                int stepInPause = Cell("step_in_pause").Length == 0 ? 0 : Number("step_in_pause", 0, BrainStyle.MaxStepInPause, " frames");
                int crossChain = Cell("cross_chain").Length == 0 ? 0 : Pct("cross_chain");
                int escapeHits = Cell("escape_hits").Length == 0 ? 0 : Number("escape_hits", 0, BrainStyle.MaxEscapeHits, " hits (0 = never)");
                int escapeHitsFree = Cell("escape_hits_free").Length == 0 ? 0 : Number("escape_hits_free", 0, BrainStyle.MaxEscapeHits, " hits (0 = never)");
                int downHit = Cell("down_hit").Length == 0 ? 0 : Pct("down_hit");
                int charge = Cell("charge").Length == 0 ? 0 : Pct("charge");
                int size = Cell("size").Length == 0 ? 100 : Number("size", Fighter.MinSizePct, Fighter.MaxSizePct, "% of your size");
                int observe = Cell("observe").Length == 0 ? 0 : Number("observe", 0, BrainStyle.MaxObserve, " frames");
                int backOff = Cell("back_off").Length == 0 ? 100 : Number("back_off", 0, 100, "%");
                int walk = Cell("walk").Length == 0 ? 100 : Number("walk", Fighter.MinWalkPct, Fighter.MaxWalkPct, "% of your walking speed");
                int flee = Cell("flee").Length == 0 ? 0 : Pct("flee");
                var poise = Weight.Light;
                var poiseCell = Cell("poise");
                if (poiseCell.Length > 0 && !PoiseNames.TryGetValue(poiseCell, out poise))
                {
                    errors.Add($"line {lineNo} ({id}, poise): must be light, medium or heavy (轻 中 重), got '{poiseCell}'");
                    ok = false;
                }
                if (ok && getUpMax < getUpMin)
                {
                    errors.Add($"line {lineNo} ({id}, get_up_max): can't be less than get_up_min ({getUpMin}), got {getUpMax}");
                    ok = false;
                }
                var name = Cell("name");

                if (ok)
                    styles.Add(new BrainStyle(id, name.Length > 0 ? name : id, reaction, thinkEvery, aggression, punish, chain,
                        parry, perfect, step, circle, restBelow, heavy, guess, heal, grab, clash, breakOut, relock, getUpMin, getUpMax, stepInPause,
                        crossChain, escapeHits, escapeHitsFree, downHit, poise, charge, size, observe, backOff, walk, flee));
            }

            if (errors.Count == 0 && styles.Count == 0) errors.Add($"line {lines.Count}: no brain rows, expected at least one");

            return new Result(errors.Count == 0 ? new BrainSheet(styles) : null, errors);
        }
    }
}
