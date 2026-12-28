using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Shaolin36.Core.Data
{
    /// <summary>
    /// Reads the technique sheet (CSV exported from the xlsx) and checks every row.
    /// Bad rows are reported, never silently loaded.
    /// </summary>
    public static class TechniqueCsv
    {
        public static readonly string[] Columns =
        {
            "id", "name", "category", "weight", "weapon",
            "startup", "active", "recovery", "clash_window", "perfect_clash",
            "stamina", "qi", "damage", "clashable",
            "hitstun", "reach", "next", "chain_window", "perfect_parry",
        };

        /// <summary>Columns a sheet may leave out; an empty cell means the default (no empowered version).</summary>
        public static readonly string[] OptionalColumns = { "empower_qi", "empower_damage_pct", "empower_armor", "knockback", "hit_angle", "advance", "dash", "invincible", "escape", "seal", "heal", "lunge", "hold", "knockdown", "hits_down", "early_block", "hit_recovery", "jump", "cripple", "auto_chain", "guard", "grab_hits", "buff", "buff_damage_pct", "lunge_stops", "recovery_advance", "advance_frames", "recovery_advance_frames", "evade_cancel", "hold_distance", "break_frames", "hold_drag", "drag_from", "dodge_window_pct", "double_jump", "dive_kick", "air", "chain", "dodge_cancel", "height", "dizzy", "sweep", "charge", "charge_frames", "charge_at", "chain_at", "head_lock", "grip", "dash_from", "side", "stun", "upgrade_of", "circle", "lose_lock", "circle_in", "ready", "hop", "hop_from", "mix_of", "qi_gain_pct", "dodge_cancel_from", "strike_guard", "fall_forward", "enemy_only", "block_touch", "next_startup_pct" };

        /// <summary>Most a hit can push the defender back, in centimetres.</summary>
        public const int MaxKnockback = 500;

        /// <summary>Most a move can step the attacker forward, in centimetres.</summary>
        public const int MaxAdvance = 300;

        /// <summary>Most a 轻功 dash can carry the fighter, in centimetres.</summary>
        public const int MaxDash = 600;

        /// <summary>Highest a move's look-only hop (techniques.csv hop) can leap, in centimetres.</summary>
        public const int MaxHop = 200;

        /// <summary>Longest 点穴 seal, in frames (30 s).</summary>
        public const int MaxSeal = 1800;

        /// <summary>Longest 擒拿 hold before the throw, in frames (5 s).</summary>
        public const int MaxHold = 300;

        /// <summary>Most HP one heal can restore.</summary>
        public const int MaxHeal = 1000;

        private static readonly Dictionary<string, Category> CategoryNames =
            new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase)
            {
                ["waigong"] = Category.Waigong, ["外功"] = Category.Waigong,
                ["neigong"] = Category.Neigong, ["内功"] = Category.Neigong,
                ["qinggong"] = Category.Qinggong, ["轻功"] = Category.Qinggong,
                ["dianxue"] = Category.Dianxue, ["点穴"] = Category.Dianxue,
                ["fangshen"] = Category.Fangshen, ["防身"] = Category.Fangshen,
                ["huajin"] = Category.Fangshen, ["化劲"] = Category.Fangshen,
                ["qinna"] = Category.Qinna, ["擒拿"] = Category.Qinna,
                ["lianqi"] = Category.Lianqi, ["炼气"] = Category.Lianqi,
                ["qigong"] = Category.Lianqi, ["气功"] = Category.Lianqi,
            };

        /// <summary>A category as the sheets write it (waigong or 外功 ...; 防身 also as huajin / 化劲), any case.</summary>
        public static bool TryParseCategory(string name, out Category category) => CategoryNames.TryGetValue(name ?? "", out category);

        private static readonly Dictionary<string, Weight> WeightNames =
            new Dictionary<string, Weight>(StringComparer.OrdinalIgnoreCase)
            {
                ["light"] = Weight.Light, ["轻"] = Weight.Light,
                ["medium"] = Weight.Medium, ["中"] = Weight.Medium,
                ["heavy"] = Weight.Heavy, ["重"] = Weight.Heavy,
                ["energy"] = Weight.Energy, ["气"] = Weight.Energy,
            };

        private static readonly Dictionary<string, HitHeight> HeightNames =
            new Dictionary<string, HitHeight>(StringComparer.OrdinalIgnoreCase)
            {
                ["high"] = HitHeight.High, ["上"] = HitHeight.High, ["上路"] = HitHeight.High,
                ["mid"] = HitHeight.Mid, ["中"] = HitHeight.Mid, ["中路"] = HitHeight.Mid,
                ["low"] = HitHeight.Low, ["下"] = HitHeight.Low, ["下路"] = HitHeight.Low,
            };

        private static readonly Dictionary<string, HitSide> SideNames =
            new Dictionary<string, HitSide>(StringComparer.OrdinalIgnoreCase)
            {
                ["r"] = HitSide.Right, ["right"] = HitSide.Right, ["右"] = HitSide.Right,
                ["l"] = HitSide.Left, ["left"] = HitSide.Left, ["左"] = HitSide.Left,
                ["m"] = HitSide.Middle, ["middle"] = HitSide.Middle, ["中"] = HitSide.Middle,
            };

        /// <summary>A hit side as the sheet writes it (r / l / m, right / left / middle or 右 / 左 / 中), any case.</summary>
        public static bool TryParseSide(string name, out HitSide side) => SideNames.TryGetValue((name ?? "").Trim(), out side);

        /// <summary>A hit height as the sheet writes it (high / mid / low, 上 / 中 / 下 or 上路 / 中路 / 下路), any case.</summary>
        public static bool TryParseHeight(string name, out HitHeight height) => HeightNames.TryGetValue((name ?? "").Trim(), out height);

        public sealed class Result
        {
            public Result(List<Technique> techniques, List<string> errors)
            {
                Techniques = techniques;
                Errors = errors;
            }

            public List<Technique> Techniques { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static Result Parse(string text)
        {
            var techniques = new List<Technique>();
            var errors = new List<string>();
            var lines = CsvText.SplitLines(text);

            int headerIndex = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (!CsvText.IsBlankOrComment(lines[i])) { headerIndex = i; break; }
            }

            if (headerIndex < 0)
            {
                errors.Add("line 1: file is empty, expected a header row");
                return new Result(techniques, errors);
            }

            var header = CsvText.SplitRow(lines[headerIndex]);
            var col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < header.Count; c++) col[header[c].Trim()] = c;

            foreach (var name in Columns)
            {
                if (!col.ContainsKey(name)) errors.Add($"line {headerIndex + 1}: missing column '{name}'");
            }

            if (errors.Count > 0) return new Result(techniques, errors);

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var chains = new List<(int line, string id, string next)>();

            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;

                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                var rowErrors = new List<string>();

                string Cell(string name)
                {
                    if (!col.ContainsKey(name)) return string.Empty;
                    int idx = col[name];
                    return idx < cells.Count ? cells[idx].Trim() : string.Empty;
                }

                int Int(string name)
                {
                    var raw = Cell(name);
                    if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= 0) return v;
                    rowErrors.Add($"'{name}' must be a whole number 0 or more, got '{raw}'");
                    return 0;
                }

                // Qi columns (qi, empower_qi) are written in icons and read in tenths of an icon (QiIcons).
                int Qi(string name)
                {
                    var raw = Cell(name);
                    if (QiIcons.TryParse(raw, out var v)) return v;
                    rowErrors.Add($"'{name}' must be {QiIcons.Expected}, got '{raw}'");
                    return 0;
                }

                bool Bool(string name)
                {
                    var raw = Cell(name).ToLowerInvariant();
                    switch (raw)
                    {
                        case "true": case "yes": case "y": case "1": return true;
                        case "false": case "no": case "n": case "0": return false;
                    }
                    rowErrors.Add($"'{name}' must be true or false, got '{Cell(name)}'");
                    return false;
                }

                var id = Cell("id");
                var displayName = Cell("name");
                if (id.Length == 0) rowErrors.Add("'id' is empty");
                else if (!seenIds.Add(id)) rowErrors.Add($"duplicate id '{id}'");
                if (displayName.Length == 0) rowErrors.Add("'name' is empty");

                if (!CategoryNames.TryGetValue(Cell("category"), out var category))
                    rowErrors.Add($"unknown category '{Cell("category")}'");
                if (!WeightNames.TryGetValue(Cell("weight"), out var weight))
                    rowErrors.Add($"unknown weight '{Cell("weight")}' (light, medium, heavy or energy)");

                bool weapon = Bool("weapon");
                int startup = Int("startup");
                int active = Int("active");
                int recovery = Int("recovery");
                int window = Int("clash_window");
                int perfect = Int("perfect_clash");
                int stamina = Int("stamina");
                int qi = Qi("qi");
                int damage = Int("damage");
                bool clashable = Bool("clashable");
                int hitstun = Int("hitstun");
                int reach = Int("reach");
                var next = Cell("next");
                int chain = Int("chain_window");
                int perfectParry = Int("perfect_parry");
                int empowerQi = Cell("empower_qi").Length == 0 ? 0 : Qi("empower_qi");
                int empowerPct = Cell("empower_damage_pct").Length == 0 ? 100 : Int("empower_damage_pct");
                bool empowerArmor = Cell("empower_armor").Length != 0 && Bool("empower_armor");
                int knockback = Cell("knockback").Length == 0 ? 0 : Int("knockback");
                int hitAngle = Cell("hit_angle").Length == 0 ? Technique.FullCircle : Int("hit_angle");
                int advance = Cell("advance").Length == 0 ? 0 : Int("advance");
                int dash = Cell("dash").Length == 0 ? 0 : Int("dash");
                int dashFrom = Cell("dash_from").Length == 0 ? 0 : Int("dash_from");
                int invincible = Cell("invincible").Length == 0 ? 0 : Int("invincible");
                bool escape = Cell("escape").Length != 0 && Bool("escape");
                int seal = Cell("seal").Length == 0 ? 0 : Int("seal");
                int heal = Cell("heal").Length == 0 ? 0 : Int("heal");
                int lunge = Cell("lunge").Length == 0 ? 0 : Int("lunge");
                bool lungeStops = Cell("lunge_stops").Length != 0 && Bool("lunge_stops");
                int recoveryAdvance = Cell("recovery_advance").Length == 0 ? 0 : Int("recovery_advance");
                int advanceFrames = Cell("advance_frames").Length == 0 ? 0 : Int("advance_frames");
                int recoveryAdvanceFrames = Cell("recovery_advance_frames").Length == 0 ? 0 : Int("recovery_advance_frames");
                bool evadeCancel = Cell("evade_cancel").Length != 0 && Bool("evade_cancel");
                bool headLock = Cell("head_lock").Length != 0 && Bool("head_lock");
                // grip: "r>l" = the grabber's right hand holds the held fighter's left forearm; ";l@15-37" passes it to the left
                // hand from 15% to 37% of the hold (look only)
                string grip = Cell("grip").Trim().ToLowerInvariant();
                int gripHand = 0, grippedArm = 0, handoverHand = 0, handoverFrom = 0, handoverTo = 0;
                if (grip.Length > 0)
                {
                    var parts = grip.Split(';');
                    var g = parts[0].Split('>');
                    int SideOf(string x) => x.Trim() == "r" ? 1 : x.Trim() == "l" ? -1 : 0;
                    if (g.Length == 2) { gripHand = SideOf(g[0]); grippedArm = SideOf(g[1]); }
                    if (gripHand == 0 || grippedArm == 0 || parts.Length > 2)
                        rowErrors.Add($"'grip' ({grip}) must be the grabber's hand > the held fighter's arm, each r or l (\"r>l\"), optionally then ;hand@from-to (\"r>l;l@15-37\"), or empty");
                    else if (parts.Length == 2)
                    {
                        var h = parts[1].Split('@');
                        var span = h.Length == 2 ? h[1].Split('-') : new string[0];
                        handoverHand = h.Length == 2 ? SideOf(h[0]) : 0;
                        bool ok = handoverHand != 0 && span.Length >= 1 && span.Length <= 2
                            && int.TryParse(span[0], out handoverFrom) && int.TryParse(span[span.Length - 1], out handoverTo);
                        if (!ok || handoverHand == gripHand || handoverFrom < 0 || handoverTo > 100 || handoverTo < handoverFrom)
                            rowErrors.Add($"'grip' ({grip}): the handover must be the other hand @ the hold's percent it starts at, and optionally - the percent it is done by (\"l@15-37\", 0-100)");
                    }
                }
                int hold = Cell("hold").Length == 0 ? 0 : Int("hold");
                int holdDistance = Cell("hold_distance").Length == 0 ? 0 : Int("hold_distance");
                int breakFrames = Cell("break_frames").Length == 0 ? 0 : Int("break_frames");
                int holdDrag = Cell("hold_drag").Length == 0 ? 0 : Int("hold_drag");
                int dragFrom = Cell("drag_from").Length == 0 ? 0 : Int("drag_from");
                int dodgeWindowPct = Cell("dodge_window_pct").Length == 0 ? 100 : Int("dodge_window_pct");
                var doubleJump = Cell("double_jump");
                var diveKick = Cell("dive_kick");
                bool air = Cell("air").Length != 0 && Bool("air");
                int chainNumber = Cell("chain").Length == 0 ? 0 : Int("chain");
                // Dodge cancel (Chan): every attack and 防身 by default; 轻功 and 炼气 never.
                bool cancelCategory = category != Category.Qinggong && category != Category.Lianqi;
                bool dodgeCancel = Cell("dodge_cancel").Length == 0 ? cancelCategory : Bool("dodge_cancel");
                bool knockdown = Cell("knockdown").Length != 0 && Bool("knockdown");
                bool hitsDown = Cell("hits_down").Length != 0 && Bool("hits_down");
                bool dizzy = Cell("dizzy").Length != 0 && Bool("dizzy");
                bool sweep = Cell("sweep").Length != 0 && Bool("sweep");
                bool fallForward = Cell("fall_forward").Length != 0 && Bool("fall_forward");
                bool blockTouch = Cell("block_touch").Length != 0 && Bool("block_touch");
                int nextStartup = Cell("next_startup_pct").Length == 0 ? 100 : Int("next_startup_pct");
                if (Cell("next_startup_pct").Length > 0 && (nextStartup < 10 || nextStartup > 200 || Cell("next").Length == 0))
                    rowErrors.Add($"'next_startup_pct' ({nextStartup}) must be 10 to 200, on a hit with a 'next'");
                bool enemyOnly = Cell("enemy_only").Length != 0 && Bool("enemy_only");
                int stun = Cell("stun").Length == 0 ? -1 : Int("stun");
                // Chan's 罗汉拳 rework: a hit a skill level adds, the side attack's circle, and the lock it takes off them.
                var upgradeOf = Cell("upgrade_of");
                int circle = Cell("circle").Length == 0 ? 0 : Int("circle");
                int loseLock = Cell("lose_lock").Length == 0 ? 0 : Int("lose_lock");
                int circleIn = Cell("circle_in").Length == 0 ? 0 : Int("circle_in");
                bool ready = Cell("ready").Length != 0 && Bool("ready");
                int hop = Cell("hop").Length == 0 ? 0 : Int("hop");
                int hopFrom = Cell("hop_from").Length == 0 ? 0 : Int("hop_from");
                // Chan's shared finisher (虎鹤双形): "a+b", the two moves on buttons that make it.
                var mixOf = new List<string>();
                if (Cell("mix_of").Length > 0) foreach (var part in Cell("mix_of").Split('+')) mixOf.Add(part.Trim());
                int qiGain = Cell("qi_gain_pct").Length == 0 ? 100 : Int("qi_gain_pct");
                int cancelFrom = Cell("dodge_cancel_from").Length == 0 ? 0 : Int("dodge_cancel_from");
                int strikeGuard = Cell("strike_guard").Length == 0 ? 0 : Int("strike_guard");
                if (strikeGuard > Technique.FullCircle) rowErrors.Add($"'strike_guard' ({strikeGuard}) must be {Technique.FullCircle} degrees or less");
                if (strikeGuard > 0 && (reach == 0 || Cell("hold").Length > 0 && Cell("hold") != "0"))
                    rowErrors.Add("only a strike ('reach', not a grab) can block as it attacks ('strike_guard')");
                if (blockTouch && (strikeGuard == 0 || !clashable || damage != 0 || hitstun != 0 || knockback != 0 || knockdown || sweep || dizzy || fallForward))
                    rowErrors.Add("a 'block_touch' only blocks and clashes: it needs 'strike_guard' and 'clashable' true, and no 'damage', 'hitstun', 'knockback' or knockdown");
                if (cancelFrom > 99) rowErrors.Add($"'dodge_cancel_from' must be 99 or less (a % of the recovery), got {cancelFrom}");
                if (cancelFrom > 0 && !dodgeCancel) rowErrors.Add("'dodge_cancel_from' is set, but this move can't be dodge-cancelled ('dodge_cancel')");
                if (mixOf.Count > 0 && (mixOf.Count != 2 || mixOf[0].Length == 0 || mixOf[1].Length == 0 || mixOf[0] == mixOf[1]))
                    rowErrors.Add($"'mix_of' ({Cell("mix_of")}) must name two different moves, as a+b");
                if (mixOf.Count > 0 && chainNumber != Technique.MaxChainNumber)
                    rowErrors.Add($"a finisher two moves share ('mix_of') needs 'chain' {Technique.MaxChainNumber}: it comes after any hit of either");
                if (mixOf.Count > 0 && upgradeOf.Length > 0) rowErrors.Add("'mix_of' and 'upgrade_of' can't both be set");
                if (qiGain != 100 && reach == 0) rowErrors.Add("'qi_gain_pct' is set but 'reach' is 0, so the move never hits");
                if (qiGain > 1000) rowErrors.Add($"'qi_gain_pct' must be 1000 or less, got {qiGain}");
                if (stun > 1000) rowErrors.Add($"'stun' must be 1000 or less, got {stun}");
                var charge = Cell("charge");
                int chargeFrames = Cell("charge_frames").Length == 0 ? 0 : Int("charge_frames");
                int chargeAt = Cell("charge_at").Length == 0 ? 0 : Int("charge_at");
                int chainAt = Cell("chain_at").Length == 0 ? 0 : Int("chain_at");
                int earlyBlock = Cell("early_block").Length == 0 ? 0 : Int("early_block");
                int hitRecovery = Cell("hit_recovery").Length == 0 ? 0 : Int("hit_recovery");
                bool jump = Cell("jump").Length != 0 && Bool("jump");
                int cripple = Cell("cripple").Length == 0 ? 0 : Int("cripple");
                bool autoChain = Cell("auto_chain").Length != 0 && Bool("auto_chain");
                bool guard = Cell("guard").Length != 0 && Bool("guard");
                int grabHits = Cell("grab_hits").Length == 0 ? 0 : Int("grab_hits");
                int buff = Cell("buff").Length == 0 ? 0 : Int("buff");
                int buffPct = Cell("buff_damage_pct").Length == 0 ? 100 : Int("buff_damage_pct");
                // Chan's 三路: one height, or for a multi-strike grab one per strike ("中;上;下"); empty = none given (中路).
                var heights = new List<HitHeight>();
                foreach (var part in Cell("height").Split(';'))
                {
                    if (part.Trim().Length == 0) continue;
                    if (TryParseHeight(part, out var h)) heights.Add(h);
                    else rowErrors.Add($"unknown height '{part.Trim()}' in 'height' (上路 high, 中路 mid or 下路 low)");
                }

                // Chan's hit sides (look only): which hand or foot each strike comes from, one for all or one per strike like 'height'.
                var sides = new List<HitSide>();
                foreach (var part in Cell("side").Split(';'))
                {
                    if (part.Trim().Length == 0) continue;
                    if (TryParseSide(part, out var sd)) sides.Add(sd);
                    else rowErrors.Add($"unknown side '{part.Trim()}' in 'side' (r right, l left or m middle: the attacker's hand or foot)");
                }

                if (startup < 1) rowErrors.Add("'startup' must be at least 1 frame");
                if (active < 1) rowErrors.Add("'active' must be at least 1 frame");
                if (window > startup) rowErrors.Add($"'clash_window' ({window}) cannot be longer than 'startup' ({startup})");
                if (perfect > window) rowErrors.Add($"'perfect_clash' ({perfect}) cannot be longer than 'clash_window' ({window})");
                if (!clashable && window > 0) rowErrors.Add("an unclashable technique must have 'clash_window' 0");
                if (chain > recovery) rowErrors.Add($"'chain_window' ({chain}) cannot be longer than 'recovery' ({recovery})");
                if (next.Length > 0 && chain == 0) rowErrors.Add($"'next' is '{next}' but 'chain_window' is 0, so the string can never continue");
                if (next.Length == 0 && chain > 0 && chainNumber == 0 && !enemyOnly)
                    rowErrors.Add("'chain_window' is set but 'next' and 'chain' are empty, so nothing can chain from it");
                if (next.Length > 0 && next == id) rowErrors.Add("'next' cannot be the technique itself");
                if ((doubleJump.Length > 0 || diveKick.Length > 0) && !(jump && dash > 0))
                    rowErrors.Add("only a jump ('jump' true, with a 'dash') can have a 'double_jump' or 'dive_kick'");
                if (air && (doubleJump.Length > 0 || diveKick.Length > 0)) rowErrors.Add("an 'air' move can't lead to another air move");
                if (air && next.Length > 0) rowErrors.Add("an 'air' move can't start a string ('next')");
                if (perfectParry > 0 && category != Category.Fangshen) rowErrors.Add("only 防身 (fangshen) techniques can have 'perfect_parry'");
                if (perfectParry > active) rowErrors.Add($"'perfect_parry' ({perfectParry}) cannot be longer than 'active' ({active}), which is the parry window");
                if (earlyBlock > 0 && perfectParry == 0) rowErrors.Add("'early_block' is set but 'perfect_parry' is 0: only a 防身 (fangshen) parry has a block window");
                if (earlyBlock + perfectParry > active)
                    rowErrors.Add($"'early_block' + 'perfect_parry' ({earlyBlock} + {perfectParry}) cannot be longer than 'active' ({active}), which is the parry window");
                if (hitRecovery > 0 && reach == 0) rowErrors.Add("'hit_recovery' is set but 'reach' is 0, so the move never hits");
                if (hitRecovery > 0 && hitRecovery >= active + recovery)
                    rowErrors.Add($"'hit_recovery' ({hitRecovery}) must be shorter than 'active' + 'recovery' ({active + recovery}), or it isn't a shorter recovery");

                if (empowerQi == 0 && qi == 0 && (empowerPct != 100 || empowerArmor))
                    rowErrors.Add("'empower_damage_pct' or 'empower_armor' is set but 'empower_qi' and 'qi' are 0, so the empowered version can never happen");
                if (knockback > MaxKnockback) rowErrors.Add($"'knockback' ({knockback}) must be {MaxKnockback} cm or less");
                if (knockback > 0 && reach == 0) rowErrors.Add("'knockback' is set but 'reach' is 0, so the move never hits");
                if (hitAngle < 1 || hitAngle > Technique.FullCircle) rowErrors.Add($"'hit_angle' ({hitAngle}) must be between 1 and {Technique.FullCircle} degrees ({Technique.FullCircle} = all round)");
                if (advance > MaxAdvance) rowErrors.Add($"'advance' ({advance}) must be {MaxAdvance} cm or less");
                if (dash > MaxDash) rowErrors.Add($"'dash' ({dash}) must be {MaxDash} cm or less");
                if (dash > 0 && advance > 0) rowErrors.Add("a move can have 'dash' or 'advance', not both");
                if (dash > 0 && category != Category.Qinggong) rowErrors.Add("only 轻功 (qinggong) techniques can have 'dash'");
                if (escape && category != Category.Qinggong) rowErrors.Add("only 轻功 (qinggong) techniques can have 'escape'");
                if (invincible > startup + active + recovery)
                    rowErrors.Add($"'invincible' ({invincible}) cannot be longer than the whole move ({startup + active + recovery} frames)");
                if (seal > MaxSeal) rowErrors.Add($"'seal' ({seal}) must be {MaxSeal} frames or less");
                if (seal > 0 && category != Category.Dianxue) rowErrors.Add("only 点穴 (dianxue) techniques can have 'seal'");
                if (seal > 0 && reach == 0) rowErrors.Add("'seal' is set but 'reach' is 0, so the move never hits");
                if (lunge > MaxDash) rowErrors.Add($"'lunge' ({lunge}) must be {MaxDash} cm or less");
                if (lunge > 0 && reach == 0) rowErrors.Add("'lunge' is set but 'reach' is 0, so the move never hits");
                if (lunge > 0 && dash > 0) rowErrors.Add("a move can have 'dash' or 'lunge', not both");
                if (heal > MaxHeal) rowErrors.Add($"'heal' ({heal}) must be {MaxHeal} HP or less");
                if (heal > 0 && category != Category.Lianqi) rowErrors.Add("only 炼气 (lianqi) techniques can have 'heal'");
                if (heal > 0 && recovery == 0) rowErrors.Add("a heal lands on its first recovery frame, so it needs 'recovery' 1 or more");
                if (heal > 0 && reach > 0) rowErrors.Add("a heal can't also be a strike: 'heal' needs 'reach' 0");
                if (hold > MaxHold) rowErrors.Add($"'hold' ({hold}) must be {MaxHold} frames or less");
                if (hold > 0 && category != Category.Qinna) rowErrors.Add("only 擒拿 (qinna) techniques can have 'hold'");
                if (hold == 0 && category == Category.Qinna)
                    rowErrors.Add("a 擒拿 (qinna) technique is a grab: it needs 'hold' 1 or more");
                if (hold > 0 && reach == 0) rowErrors.Add("'hold' is set but 'reach' is 0, so the grab never catches");
                if (hold > 0 && clashable) rowErrors.Add("a grab can't be clashed: it needs 'clashable' false");
                if (hold > 0 && hitstun == 0 && !knockdown) rowErrors.Add("a grab's throw needs 'hitstun' 1 or more, or 'knockdown' true");
                if (knockdown && reach == 0) rowErrors.Add("'knockdown' is set but 'reach' is 0, so the move never hits");
                if (hitsDown && reach == 0) rowErrors.Add("'hits_down' is set but 'reach' is 0, so the move never hits");
                if (hitsDown && hold > 0) rowErrors.Add("a grab can't catch a downed fighter: leave 'hits_down' false");
                if (dizzy && reach == 0) rowErrors.Add("'dizzy' is set but 'reach' is 0, so the move never hits");
                if (dizzy && knockdown) rowErrors.Add("a hit can't both 'dizzy' and 'knockdown': pick one");
                if (dizzy && hold > 0) rowErrors.Add("a grab can't 'dizzy' (yet): leave it false");
                if (sweep && reach == 0) rowErrors.Add("'sweep' is set but 'reach' is 0, so the move never hits");
                if (stun >= 0 && reach == 0) rowErrors.Add("'stun' is set but 'reach' is 0, so the move never hits");
                if (fallForward && (reach == 0 || hold > 0)) rowErrors.Add("'fall_forward' needs a strike with a 'reach', not a grab");
                if (fallForward && (knockdown || dizzy || sweep)) rowErrors.Add("'fall_forward' already knocks down: leave 'knockdown', 'dizzy' and 'sweep' false");
                if (sweep && (knockdown || dizzy)) rowErrors.Add("a sweep already knocks down: leave 'knockdown' and 'dizzy' false");
                if (sweep && hold > 0) rowErrors.Add("a grab can't 'sweep': leave it false");
                if (sweep && (heights.Count != 1 || heights[0] != HitHeight.Low))
                    rowErrors.Add("only a 下路 (low) hit can 'sweep' (Chan): set 'height' to 下路");
                if (charge.Length > 0 && (reach == 0 || hold > 0))
                    rowErrors.Add("only a strike (a 'reach', not a grab) can have a 'charge'd version");
                if (charge.Length > 0 && charge == id) rowErrors.Add("'charge' cannot be the technique itself");
                if (charge.Length > 0 && chargeFrames > 0) rowErrors.Add("a charged hit can't be charged again: leave 'charge' empty on it");
                if (chargeFrames < 0) rowErrors.Add($"'charge_frames' ({chargeFrames}) can't be negative");
                if (chargeFrames > 0 && chargeFrames >= startup)
                    rowErrors.Add($"'charge_frames' ({chargeFrames}) must be shorter than 'startup' ({startup}): the charge is the start of the wind-up, the swing comes after it");
                // A charged hit may go on to a next hit (Chan: 罗汉拳 1's charged hit chains into 罗汉拳 2), but it's one strike.
                if (chargeFrames > 0 && (reach == 0 || hold > 0))
                    rowErrors.Add("a charged hit ('charge_frames') is one strike: it needs a 'reach', and no 'hold'");
                if (chargeAt != 0 && charge.Length == 0) rowErrors.Add("'charge_at' is set but 'charge' is empty: there's no charge to start");
                if (chargeAt < 0 || chargeAt > startup)
                    rowErrors.Add($"'charge_at' ({chargeAt}) must be a frame of the wind-up: 1 to 'startup' ({startup}), or empty for the last");
                if (chainAt < 0) rowErrors.Add($"'chain_at' ({chainAt}) can't be negative");
                if (chainAt > 0 && chainAt >= chain)
                    rowErrors.Add($"'chain_at' ({chainAt}) must be inside the 'chain_window' ({chain}): the chain starts on that recovery frame");
                if (chainAt > 0 && autoChain) rowErrors.Add("an 'auto_chain' hit goes on by itself: leave 'chain_at' empty");
                if (hold > 0 && lunge > 0) rowErrors.Add("a grab can't have 'lunge' yet (use 'advance' to step in)");
                if (recoveryAdvance > MaxAdvance) rowErrors.Add($"'recovery_advance' ({recoveryAdvance}) must be {MaxAdvance} cm or less");
                if (recoveryAdvance > 0 && recovery == 0) rowErrors.Add("'recovery_advance' is set but 'recovery' is 0, so there's no recovery to move in");
                if (advanceFrames < 0 || advanceFrames > startup) rowErrors.Add($"'advance_frames' ({advanceFrames}) must be 1 to 'startup' ({startup}): the step is part of the wind-up; empty for all of it");
                if (advanceFrames > 0 && advance == 0) rowErrors.Add("'advance_frames' is set but 'advance' is 0, so there's no step to time");
                if (recoveryAdvanceFrames < 0 || recoveryAdvanceFrames > recovery) rowErrors.Add($"'recovery_advance_frames' ({recoveryAdvanceFrames}) must be 1 to 'recovery' ({recovery}); empty for all of it");
                if (recoveryAdvanceFrames > 0 && recoveryAdvance == 0) rowErrors.Add("'recovery_advance_frames' is set but 'recovery_advance' is 0, so there's no slide to time");
                if (lungeStops && lunge == 0) rowErrors.Add("'lunge_stops' is set but 'lunge' is 0, so there's no lunge to stop");
                if (evadeCancel && recovery == 0) rowErrors.Add("'evade_cancel' is set but 'recovery' is 0, so there's no recovery to cut short");
                if (hold > 0 && empowerQi > 0) rowErrors.Add("a grab has no empowered version yet: leave 'empower_qi' 0");
                if (empowerPct == 0) rowErrors.Add("'empower_damage_pct' must be above 0");
                if (jump && dash == 0) rowErrors.Add("'jump' is set but 'dash' is 0: a jump is a dash that leaps, so it needs a distance");
                if (dashFrom != 0 && (dash == 0 || jump)) rowErrors.Add("'dash_from' is set, but only a 轻功 dash that isn't a jump slides from a later frame");
                if (dashFrom < 0 || dashFrom >= startup + active)
                    rowErrors.Add($"'dash_from' ({dashFrom}) must be a frame before the end of the flight: 0 to {startup + active - 1}");
                if (jump && escape) rowErrors.Add("a jump can't 'escape' a combo");
                if (cripple > MaxSeal) rowErrors.Add($"'cripple' ({cripple}) must be {MaxSeal} frames or less");
                if (cripple > 0 && category != Category.Dianxue) rowErrors.Add("only 点穴 (dianxue) techniques can have 'cripple'");
                if (cripple > 0 && reach == 0) rowErrors.Add("'cripple' is set but 'reach' is 0, so the move never hits");
                if (autoChain && next.Length == 0) rowErrors.Add("'auto_chain' is set but 'next' is empty");
                if (guard && category != Category.Fangshen) rowErrors.Add("only 防身 (fangshen) techniques can 'guard'");
                if (guard && perfectParry > 0) rowErrors.Add("a guard has no parry: leave 'perfect_parry' 0");
                if (guard && reach > 0) rowErrors.Add("a guard can't also be a strike: 'guard' needs 'reach' 0");
                if (grabHits > 10) rowErrors.Add($"'grab_hits' ({grabHits}) must be 10 or fewer");
                if (grabHits > 0 && hold == 0) rowErrors.Add("'grab_hits' is set but 'hold' is 0: only a grab can strike while it holds");
                if (holdDistance > 0 && hold == 0) rowErrors.Add("'hold_distance' is set but 'hold' is 0: only a grab holds anyone");
                if (grip.Length > 0 && hold == 0) rowErrors.Add("'grip' is set but 'hold' is 0: only a grab holds anyone by the forearm");
                if (holdDistance > MaxKnockback) rowErrors.Add($"'hold_distance' ({holdDistance}) must be {MaxKnockback} cm or less");
                if (breakFrames > 0 && hold == 0) rowErrors.Add("'break_frames' is set but 'hold' is 0: only a grab's hold can be broken");
                if (breakFrames > 0 && grabHits > 0) rowErrors.Add("'break_frames' doesn't apply to a multi-strike grab: it can be broken before its last strike");
                if (breakFrames > hold && hold > 0) rowErrors.Add($"'break_frames' ({breakFrames}) must be at most 'hold' ({hold})");
                if (holdDrag < 0) rowErrors.Add($"'hold_drag' ({holdDrag}) can't be negative");
                if (holdDrag > 0 && (hold == 0 || grabHits > 0 || dragFrom < 1 || dragFrom >= hold))
                    rowErrors.Add("'hold_drag' needs a single grab with 'drag_from' set during its 'hold' (1 to hold - 1): the drag starts once the lock is set");
                if (dragFrom != 0 && holdDrag == 0) rowErrors.Add("'drag_from' is set but 'hold_drag' isn't: there's no drag to start");
                if (dodgeWindowPct < 0 || dodgeWindowPct > 100) rowErrors.Add($"'dodge_window_pct' ({dodgeWindowPct}) must be between 0 and 100 (% of the wind-up)");
                if (dodgeWindowPct != 100 && (reach == 0 || hold > 0))
                    rowErrors.Add("'dodge_window_pct' is set but the move is no strike (a grab or 'reach' 0), so nothing can just-dodge it early");
                if (holdDrag > MaxKnockback) rowErrors.Add($"'hold_drag' ({holdDrag}) must be {MaxKnockback} cm or less");
                if (buff > MaxSeal) rowErrors.Add($"'buff' ({buff}) must be {MaxSeal} frames or less");
                if (buff > 0 && category != Category.Lianqi && category != Category.Waigong) rowErrors.Add("only 炼气 (lianqi) and 外功 (waigong) techniques can have 'buff'");
                if (buff > 0 && recovery == 0) rowErrors.Add("a buff lands on its first recovery frame, so it needs 'recovery' 1 or more");
                if (buff > 0 && reach > 0) rowErrors.Add("a buff can't also be a strike: 'buff' needs 'reach' 0");
                if (buff == 0 && buffPct != 100) rowErrors.Add("'buff_damage_pct' is set but 'buff' is 0, so the buff never happens");
                if (buff > 0 && (buffPct == 0 || buffPct > 1000)) rowErrors.Add("'buff_damage_pct' must be between 1 and 1000");
                if (weight == Weight.Energy && weapon) rowErrors.Add("a pure energy move can't be a weapon");
                if (chainNumber < 0 || chainNumber > Technique.MaxChainNumber)
                    rowErrors.Add($"'chain' ({chainNumber}) must be from 1 (a starter) to {Technique.MaxChainNumber} (a finisher), or empty");
                if (chainNumber > 0 && (reach == 0 && buff == 0 || air || category == Category.Qinggong || category == Category.Fangshen || category == Category.Lianqi))
                    rowErrors.Add("only an attack (外功, 内功, 点穴 or 擒拿 with a 'reach') can have a 'chain' number");
                if (heights.Count > 0 && reach == 0) rowErrors.Add("'height' is set but 'reach' is 0, so the move never hits");
                if (sides.Count > 0 && reach == 0) rowErrors.Add("'side' is set but 'reach' is 0, so the move never hits");
                if (sides.Count > 1 && sides.Count != grabHits)
                    rowErrors.Add(grabHits > 1
                        ? $"'side' gives {sides.Count} sides but the grab strikes {grabHits} times: give one for all, or one per strike"
                        : $"'side' gives {sides.Count} sides: only a multi-strike grab ('grab_hits') can have one per strike");
                if (heights.Count > 1 && heights.Count != grabHits)
                    rowErrors.Add(grabHits > 0
                        ? $"'height' gives {heights.Count} heights but the grab strikes {grabHits} times: give one for all, or one per strike"
                        : $"'height' gives {heights.Count} heights: only a multi-strike grab ('grab_hits') can have one per strike");
                if (dodgeCancel && !cancelCategory) rowErrors.Add("a 轻功 or 炼气 move can't be dodge-cancelled (Chan): leave 'dodge_cancel' empty or false");
                if (upgradeOf.Length > 0 && upgradeOf == id) rowErrors.Add("'upgrade_of' cannot be the technique itself");
                if (circle < 0 || circle > MaxDash) rowErrors.Add($"'circle' ({circle}) must be 0 to {MaxDash} cm");
                if (circle > 0 && (reach == 0 || hold > 0 || dash > 0 || advance > 0))
                    rowErrors.Add("only a strike ('reach', not a grab) with no 'dash' or 'advance' can 'circle' round the opponent");
                if (loseLock < 0 || loseLock > MaxSeal) rowErrors.Add($"'lose_lock' ({loseLock}) must be 0 to {MaxSeal} frames");
                if (loseLock > 0 && reach == 0 && dash == 0)
                    rowErrors.Add("'lose_lock' is set but 'reach' and 'dash' are 0: only an attack (as it starts) or a 瞬身术 dash (on a just dodge) takes the lock off them");
                if (circleIn < 0 || circleIn > MaxDash) rowErrors.Add($"'circle_in' ({circleIn}) must be 0 to {MaxDash} cm");
                if (circleIn > 0 && circle == 0) rowErrors.Add("'circle_in' is set but 'circle' is 0: only a move that circles round them closes in as it goes");
                if (ready && (reach > 0 || dash > 0 || heal > 0 || buff > 0 || guard))
                    rowErrors.Add("a ready stance ('ready') has no hit: it needs 'reach' 0, and no 'dash', 'heal', 'buff' or 'guard'");
                if (ready && next.Length == 0) rowErrors.Add("a ready stance ('ready') needs a 'next': the hit pressing its button again unleashes");
                if (ready && chainNumber > 0) rowErrors.Add("a ready stance ('ready') isn't a link of a chain (Chan): leave 'chain' empty");
                if (ready && recovery < 2) rowErrors.Add("a ready stance ('ready') holds on its first recovery frame: it needs 'recovery' of 2 frames or more");
                if (hop < 0 || hop > MaxHop) rowErrors.Add($"'hop' ({hop}) must be 0 to {MaxHop} cm");
                if (hop > 0 && (reach == 0 || dash > 0 || hold > 0))
                    rowErrors.Add("only a strike ('reach', not a grab or a 'dash') can 'hop' off the floor");
                if (hopFrom < 0 || hopFrom >= startup + active)
                    rowErrors.Add($"'hop_from' ({hopFrom}) must be a frame of the startup or the active frames (0 to {startup + active - 1})");
                if (hopFrom > 0 && hop == 0) rowErrors.Add("'hop_from' is set but 'hop' is 0, so the move never leaves the floor");

                if (rowErrors.Count > 0)
                {
                    foreach (var e in rowErrors) errors.Add($"line {lineNo} ({(id.Length > 0 ? id : "?")}): {e}");
                    continue;
                }

                if (next.Length > 0) chains.Add((lineNo, id, next));
                techniques.Add(new Technique(id, displayName, category, weight, weapon,
                    startup, active, recovery, window, perfect, stamina, qi, damage, clashable,
                    hitstun, reach, next, chain, perfectParry, empowerQi, empowerPct, empowerArmor, knockback, hitAngle, advance, dash, invincible, escape, seal, heal, lunge, hold, knockdown, hitsDown, earlyBlock, hitRecovery,
                    jump, cripple, autoChain, guard, grabHits, buff, buffPct, lungeStops, recoveryAdvance, evadeCancel, holdDistance, breakFrames, holdDrag, dragFrom, dodgeWindowPct,
                    doubleJump, diveKick, air, chainNumber, dodgeCancel, heights, dizzy, sweep, charge, chargeFrames, chargeAt, chainAt, headLock, gripHand, grippedArm, handoverHand, handoverFrom, handoverTo, dashFrom, sides, stun, upgradeOf, forward: "", sideways: "", circleCm: circle, loseLockFrames: loseLock, circleInCm: circleIn, ready: ready, hopCm: hop, hopFrom: hopFrom, mixOf: mixOf, qiGainPct: qiGain, dodgeCancelFrom: cancelFrom, strikeGuardAngle: strikeGuard, fallForward: fallForward, enemyOnly: enemyOnly, advanceFrames: advanceFrames, recoveryAdvanceFrames: recoveryAdvanceFrames, blockTouch: blockTouch, nextStartupPct: nextStartup));
            }

            foreach (var (line, id, next) in chains)
            {
                if (!seenIds.Contains(next)) errors.Add($"line {line} ({id}): 'next' is '{next}', but no technique has that id");
            }

            // Chain numbers climb along a string: each next hit of a numbered hit has a higher number (Chan: 罗汉拳 1, 2, 3, 4).
            var hitsById = new Dictionary<string, Technique>(StringComparer.Ordinal);
            foreach (var t in techniques) hitsById[t.Id] = t;
            foreach (var t in techniques)
            {
                if (!t.HasNext || !hitsById.TryGetValue(t.Next, out var n)) continue;
                // A ready stance (鹤形拳 1, Chan) is no link of the chain: the string's numbers start at the hit it unleashes.
                if (t.Ready) continue;
                if (t.Chains != n.Chains)
                    errors.Add($"{t.Id}: 'chain' is {(t.Chains ? t.ChainNumber.ToString(CultureInfo.InvariantCulture) : "empty")} but its next hit {n.Id} has {(n.Chains ? n.ChainNumber.ToString(CultureInfo.InvariantCulture) : "none")}: number every hit of a string, or none");
                // One press, one link (Chan, 罗汉拳's triple palm): a hit that goes on by itself may keep its number.
                else if (t.Chains && (t.AutoChain ? n.ChainNumber < t.ChainNumber : n.ChainNumber <= t.ChainNumber))
                    errors.Add($"{t.Id}: its next hit {n.Id} has 'chain' {n.ChainNumber}, which must be higher than {t.ChainNumber}{(t.AutoChain ? " (or the same: it goes on by itself)" : "")}");
            }

            // A jump's air moves: each names an 'air' row of the right kind, and every 'air' row is some jump's.
            var byId = new Dictionary<string, Technique>(StringComparer.Ordinal);
            foreach (var t in techniques) byId[t.Id] = t;
            var linked = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in techniques)
            {
                void Link(string column, string target, bool mustJump)
                {
                    if (target.Length == 0) return;
                    linked.Add(target);
                    if (!byId.TryGetValue(target, out var to)) errors.Add($"{t.Id}: '{column}' is '{target}', but no technique has that id");
                    else if (!to.Air) errors.Add($"{t.Id}: '{column}' is '{target}', which needs 'air' true (it only starts in the air)");
                    else if (to.IsJump != mustJump)
                        errors.Add($"{t.Id}: '{column}' is '{target}', which {(mustJump ? "must be a jump ('jump' true, with a 'dash')" : "can't be a jump")}");
                }
                Link("double_jump", t.DoubleJump, true);
                Link("dive_kick", t.DiveKick, false);
            }
            foreach (var t in techniques)
                if (t.Air && !linked.Contains(t.Id)) errors.Add($"{t.Id}: 'air' is true, but no jump names it as its 'double_jump' or 'dive_kick'");

            // A charged hit (扫堂腿, Chan): each 'charge' names a row with 'charge_frames' of the same category, and every such row is
            // some hit's charge.
            var charged = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in techniques)
            {
                if (!t.HasCharge) continue;
                charged.Add(t.Charge);
                if (!byId.TryGetValue(t.Charge, out var to)) errors.Add($"{t.Id}: 'charge' is '{t.Charge}', but no technique has that id");
                else if (to.ChargeFrames == 0) errors.Add($"{t.Id}: 'charge' is '{t.Charge}', which needs 'charge_frames' (how long its charge lasts)");
                else if (to.Category != t.Category) errors.Add($"{t.Id}: 'charge' is '{t.Charge}', which must be the same category");
            }
            foreach (var t in techniques)
                if (t.ChargeFrames > 0 && !charged.Contains(t.Id) && !t.IsUpgradeHit)
                    errors.Add($"{t.Id}: 'charge_frames' is set, but no hit names it as its 'charge' (or give it an 'upgrade_of': a skill level links it)");

            // Chan's 罗汉拳 rework: a hit a skill level adds belongs to a move on a button of the same category.
            foreach (var t in techniques)
            {
                if (!t.IsUpgradeHit) continue;
                if (!byId.TryGetValue(t.UpgradeOf, out var of)) errors.Add($"{t.Id}: 'upgrade_of' is '{t.UpgradeOf}', but no technique has that id");
                else if (of.IsUpgradeHit) errors.Add($"{t.Id}: 'upgrade_of' is '{t.UpgradeOf}', which is itself a level's hit: name the move on the button");
                else if (of.Category != t.Category) errors.Add($"{t.Id}: 'upgrade_of' is '{t.UpgradeOf}', which must be the same category");
                else if (techniques.Any(o => o.FollowUps.Contains(of.Id))) errors.Add($"{t.Id}: 'upgrade_of' is '{t.UpgradeOf}', a later hit of a string: name the move on the button (its first hit)");
            }

            // Chan's shared finisher (虎鹤双形): both its moves are ones that sit on buttons, of its category, and a pair has one.
            var pairs = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in techniques)
            {
                if (!t.IsMix) continue;
                foreach (var id in t.MixOf)
                {
                    if (!byId.TryGetValue(id, out var of)) errors.Add($"{t.Id}: 'mix_of' names '{id}', but no technique has that id");
                    else if (of.IsMix || of.IsUpgradeHit || of.Air || techniques.Any(o => o.FollowUps.Contains(id)))
                        errors.Add($"{t.Id}: 'mix_of' names '{id}', which is never on a button: name the move's first hit");
                    else if (of.Category != t.Category) errors.Add($"{t.Id}: 'mix_of' names '{id}', which must be the same category");
                }
                if (techniques.Any(o => o.FollowUps.Contains(t.Id))) errors.Add($"{t.Id}: has 'mix_of', but another hit already leads to it");
                if (!pairs.Add(string.Join("+", t.MixOf.OrderBy(x => x, StringComparer.Ordinal)))) errors.Add($"{t.Id}: another row already has 'mix_of' for the same two moves");
            }

            return new Result(techniques, errors);
        }
    }
}
