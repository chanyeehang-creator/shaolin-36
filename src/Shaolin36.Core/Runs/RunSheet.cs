using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Data;

namespace Shaolin36.Core.Runs
{
    /// <summary>
    /// The run sheet (game/data/run.csv): the numbers behind the demo roguelike run (Chan's room-and-door design). How many
    /// fights and where the mini boss is, the player's starting stats, what each reward gives, the door odds, and Chan's enemy
    /// table: how many moves and which brain each kind of door's enemy has on each floor band.
    /// </summary>
    public sealed class RunSheet
    {
        /// <summary>Every whole-number key the sheet must have, in sheet order.</summary>
        public static readonly string[] NumberKeys =
        {
            "fights", "miniboss_room", "deep_music_from", "player_hp", "player_stamina", "player_qi",
            "hp_up", "stamina_up", "qi_up",
            "rarity_common", "rarity_uncommon", "rarity_rare", "three_doors_pct",
            "moves_before_miniboss", "trial_choices", "awakening_choices",
            "band_rooms", "boss_moves",
            "enemy_hp", "enemy_hp_step", "miniboss_hp_bonus", "boss_hp", "enemy_stun", "rare_stun", "miniboss_stun", "boss_stun", "enemy_qi", "enemy_qi_start", "enemy_tiger_from",
            "miniboss_opening", "boss_opening", "miniboss_step_escape", "boss_step_escape",
            "boss_escape_hits", "boss_escape_hits_free",
            "enemy_tell", "borrowed_damage_pct", "borrowed_reach_pct", "enemy_clash_window", "enemy_perfect_clash", "enemy_high_hits",
        };

        /// <summary>Every text key the sheet must have: ids, categories or numbers, separated by spaces.</summary>
        public static readonly string[] TextKeys =
        {
            "three_door_windows",
            "enemy_moves_common", "enemy_moves_uncommon", "enemy_moves_rare", "enemy_moves_miniboss",
            "brain_common", "brain_uncommon", "brain_rare", "miniboss_brain", "boss_brain",
            "poise_common", "poise_uncommon", "poise_rare", "poise_trial", "poise_miniboss_room", "poise_boss",
            "starters", "enemy_first", "enemy_waigong", "first_doors_a", "first_doors_b",
        };

        /// <summary>
        /// What sets one ordinary enemy apart from another (Chan, 2026-12-24), as "brain:value" pairs: its HP and damage in percent,
        /// its poise and the categories its moves come from (joined by +). Optional; a brain not named is as its door makes it.
        /// Mini bosses and the boss never use them.
        /// </summary>
        public static readonly string[] OptionalTextKeys = { "brain_hp_pct", "brain_damage_pct", "brain_poise", "brain_moves", "brain_hits", "brain_strings", "brain_string_hits" };

        private string? OfBrain(string key, string brain)
        {
            if (!_texts.TryGetValue(key, out var pairs)) return null;
            foreach (var p in pairs)
                if (p.StartsWith(brain + ":", StringComparison.Ordinal)) return p.Substring(brain.Length + 1);
            return null;
        }

        private int PctOfBrain(string key, string brain) =>
            int.TryParse(OfBrain(key, brain), NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? v : 100;

        /// <summary>The HP of an ordinary enemy with this brain, percent of its chamber's.</summary>
        public int HpPctOf(string brain) => PctOfBrain("brain_hp_pct", brain);
        /// <summary>The damage of its moves, percent of yours.</summary>
        public int DamagePctOf(string brain) => PctOfBrain("brain_damage_pct", brain);
        /// <summary>Its poise, or null for its door's.</summary>
        public Weight? PoiseOfBrain(string brain) => BrainCsv.TryParsePoise(OfBrain("brain_poise", brain) ?? "", out var p) ? p : (Weight?)null;
        /// <summary>The categories its moves beside its 外功 come from, or null for any.</summary>
        public IReadOnlyList<Category>? MovesOfBrain(string brain) =>
            OfBrain("brain_moves", brain)?.Split('+').Select(c => Enum.TryParse<Category>(c, true, out var v) ? (Category?)v : null)
                .Where(c => c != null).Select(c => c!.Value).ToList();

        /// <summary>The hits its own strings are rolled from (<see cref="EnemyStrings"/>), or null: it plays the player's moves.</summary>
        public IReadOnlyList<string>? HitsOfBrain(string brain) => OfBrain("brain_hits", brain)?.Split('+');
        /// <summary>The most strings it knows (each on a button of its own).</summary>
        public int StringsOf(string brain) => int.TryParse(OfBrain("brain_strings", brain), NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? v : 2;
        /// <summary>The shortest and longest string it throws, in hits.</summary>
        public (int Shortest, int Longest) StringHitsOf(string brain) => TryRange(OfBrain("brain_string_hits", brain) ?? "", out var r) ? r : (1, 2);

        /// <summary>The fewest wind-up frames any attack of an ordinary enemy has.</summary>
        public int EnemyTell => N("enemy_tell");
        public int BorrowedDamagePct => N("borrowed_damage_pct");
        public int BorrowedReachPct => N("borrowed_reach_pct");
        /// <summary>The last frames of an ordinary enemy's wind-up in which your strike clashes, and the first of those that are a perfect clash.</summary>
        public int EnemyClashWindow => N("enemy_clash_window");
        /// <summary>The most 上路 hits an ordinary enemy's strings have in a fight.</summary>
        public int EnemyHighHits => N("enemy_high_hits");
        public int EnemyPerfectClash => N("enemy_perfect_clash");

        private static bool TryRange(string raw, out (int Shortest, int Longest) range)
        {
            range = (1, 1);
            var parts = raw.Split('-');
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int a)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int b) || a < 1 || b < a || b > 6) return false;
            range = (a, b);
            return true;
        }

        private void CheckHits(TechniqueBook book, List<string> errors)
        {
            if (EnemyTell < 1 || EnemyTell > 120) errors.Add("enemy_tell: 1 to 120 frames");
            if (BorrowedDamagePct < 10 || BorrowedDamagePct > 100) errors.Add("borrowed_damage_pct: 10 to 100");
            if (EnemyClashWindow < 1 || EnemyClashWindow > EnemyTell) errors.Add("enemy_clash_window: 1 to enemy_tell frames");
            if (EnemyPerfectClash > EnemyClashWindow) errors.Add("enemy_perfect_clash: no longer than enemy_clash_window");
            if (BorrowedReachPct < 50 || BorrowedReachPct > 100) errors.Add("borrowed_reach_pct: 50 to 100");
            if (!_texts.TryGetValue("brain_hits", out var pairs)) return;
            foreach (var p in pairs)
            {
                var hits = p.Substring(p.IndexOf(':') + 1).Split('+');
                if (hits.Distinct().Count() != hits.Length) errors.Add($"brain_hits: '{p}' names a hit twice");
                foreach (var id in hits)
                {
                    var t = book.Find(id);
                    if (t == null) errors.Add($"brain_hits: no technique '{id}' in techniques.csv");
                    else if (t.ReachCm == 0 || t.IsGrab || t.AutoChain || t.ChargeFrames > 0 || t.IsMix) errors.Add($"brain_hits: '{id}' must be a plain strike (no grab, charge or hit that goes on by itself)");
                    else if (t.ChainWindowFrames == 0) errors.Add($"brain_hits: '{id}' has no chain_window, so nothing can follow it");
                    else if (t.EnemyOnly && t.StartupFrames < EnemyTell) errors.Add($"brain_hits: '{id}' has a wind-up of {t.StartupFrames} frames, under enemy_tell ({EnemyTell})");
                }
            }
        }

        private void CheckBrains(BrainSheet brains, List<string> errors)
        {
            foreach (var key in OptionalTextKeys)
                if (_texts.TryGetValue(key, out var pairs))
                    foreach (var p in pairs)
                    {
                        int at = p.IndexOf(':');
                        string id = at < 0 ? p : p.Substring(0, at), value = at < 0 ? "" : p.Substring(at + 1);
                        if (brains.Find(id) == null) errors.Add($"{key}: no brain '{id}' in brains.csv");
                        bool ok = key == "brain_poise" ? BrainCsv.TryParsePoise(value, out _)
                            : key == "brain_moves" ? value.Split('+').All(c => Enum.TryParse<Category>(c, true, out _))
                            : key == "brain_hits" ? value.Length > 0
                            : key == "brain_string_hits" ? TryRange(value, out _)
                            : int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int v) && (key == "brain_strings" ? v >= 1 && v <= 4 : v >= 10 && v <= 500);
                        if (!ok) errors.Add($"{key}: '{p}' needs {(key == "brain_poise" ? "light, medium or heavy" : key == "brain_moves" ? "categories joined by +" : key == "brain_hits" ? "techniques joined by +" : key == "brain_string_hits" ? "the shortest and longest string (1-2)" : key == "brain_strings" ? "1 to 4 strings" : "a percent from 10 to 500")} after the colon");
                    }
        }

        private readonly Dictionary<string, int> _numbers;
        private readonly Dictionary<string, string[]> _texts;

        internal RunSheet(Dictionary<string, int> numbers, Dictionary<string, string[]> texts)
        {
            _numbers = numbers;
            _texts = texts;
        }

        /// <summary>A sheet from code (tests): every key of <see cref="NumberKeys"/> and <see cref="TextKeys"/> must be given.</summary>
        public static RunSheet Of(IDictionary<string, int> numbers, IDictionary<string, string> texts)
        {
            var n = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var k in NumberKeys) n[k] = numbers[k];
            var t = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var k in TextKeys) t[k] = Split(texts[k]);
            foreach (var k in OptionalTextKeys) if (texts.TryGetValue(k, out var own)) t[k] = Split(own);
            return new RunSheet(n, t);
        }

        internal static string[] Split(string raw) =>
            raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        private int N(string key) => _numbers[key];

        /// <summary>Fights in a run; the last is the boss.</summary>
        public int Fights => N("fights");
        /// <summary>This chamber is always a 试炼之房 mini boss, behind the one door out of the chamber before it.</summary>
        public int MinibossRoom => N("miniboss_room");
        /// <summary>From this chamber to the last, the later floors' music plays (Chan: 11).</summary>
        public int DeepMusicFrom => N("deep_music_from");
        /// <summary>The music (sounds.csv id) of a chamber's floor: the same id from floor to floor, so it plays on.</summary>
        public string MusicOf(int chamber) => chamber >= DeepMusicFrom ? Feel.SoundSheet.MusicFightDeep : Feel.SoundSheet.MusicFight;
        public int PlayerHp => N("player_hp");
        public int PlayerStamina => N("player_stamina");
        /// <summary>The starting max Qi. The run starts with the rules' qi_start (0), so Qi is built in fights.</summary>
        public int PlayerQi => N("player_qi");

        /// <summary>
        /// The keys the sheet writes in Qi icons (such as 1, or 0.5); this class gives them in tenths of an icon
        /// (<see cref="Data.QiIcons"/>).
        /// </summary>
        public static readonly HashSet<string> QiKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "player_qi", "qi_up", "enemy_qi", "enemy_qi_start",
        };
        /// <summary>药之房 Medicine's max HP reward (Elixirs give the same in a pair). No cap.</summary>
        public int HpUp => N("hp_up");
        public int StaminaUp => N("stamina_up");
        public int QiUp => N("qi_up");
        /// <summary>Chance out of 100 that a door is common (Medicine, Strength, Skill, Mental, Spirit).</summary>
        public int RarityCommon => N("rarity_common");
        /// <summary>Chance out of 100 that a door is uncommon (试炼之房 Trial).</summary>
        public int RarityUncommon => N("rarity_uncommon");
        /// <summary>Chance out of 100 that a door is rare (秘卷之房 Secret Scroll, 秘药之房 Elixirs).</summary>
        public int RarityRare => N("rarity_rare");
        /// <summary>Chance out of 100 that the 3 doors come up in each chamber of a window before its last.</summary>
        public int ThreeDoorsPct => N("three_doors_pct");
        /// <summary>Hidden (Chan): the most moves you can know before <see cref="MinibossRoom"/>. New-move doors stay away until then.</summary>
        public int MovesBeforeMiniboss => N("moves_before_miniboss");
        /// <summary>New moves offered after a 试炼之房 mini boss (the player learns one).</summary>
        public int TrialChoices => N("trial_choices");
        /// <summary>窍门 knacks offered after a 顿悟之房 Awakening fight (the player takes one).</summary>
        public int AwakeningChoices => N("awakening_choices");
        /// <summary>Chambers in each floor band of the enemy table (5: chambers 1-5, 6-10 ...).</summary>
        public int BandRooms => N("band_rooms");
        /// <summary>Moves the boss knows.</summary>
        public int BossMoves => N("boss_moves");
        /// <summary>The first enemy's HP.</summary>
        public int EnemyHp => N("enemy_hp");
        /// <summary>HP each later chamber's enemy adds.</summary>
        public int EnemyHpStep => N("enemy_hp_step");
        /// <summary>A mini boss has this much more HP than that chamber's enemy.</summary>
        public int MinibossHpBonus => N("miniboss_hp_bonus");
        /// <summary>The last fight's enemy (the boss) has this HP instead.</summary>
        public int BossHp => N("boss_hp");

        /// <summary>Frames after each of its attacks in which a mini boss's brain won't parry, clash, guard or dodge: your opening (Chan).</summary>
        public int MinibossOpening => N("miniboss_opening");

        /// <summary>The same opening for the boss. 0 = none.</summary>
        public int BossOpening => N("boss_opening");

        /// <summary>
        /// The chance (0-100) a mini boss gets out of a combo that caught it doing nothing (<see cref="Brains.Brain.StepEscapePct"/>).
        /// Other opponents never quick-step out of a combo (Chan).
        /// </summary>
        public int MinibossStepEscape => N("miniboss_step_escape");

        /// <summary>The same chance for the boss: higher than the mini boss's (Chan).</summary>
        public int BossStepEscape => N("boss_step_escape");

        /// <summary>
        /// Chan: the boss gets out of a combo after this many hits in a row when it caught it attacking (<see cref="Brains.Brain.EscapeHits"/>),
        /// sooner than any brain row. 0 = never.
        /// </summary>
        public int BossEscapeHits => N("boss_escape_hits");

        /// <summary>The same when the combo caught the boss doing nothing (<see cref="Brains.Brain.EscapeHitsFree"/>).</summary>
        public int BossEscapeHitsFree => N("boss_escape_hits_free");
        /// <summary>Chan's stun gauge (Dec 2026): an enemy's max stun gauge (enemies have no stamina).</summary>
        public int EnemyStun => N("enemy_stun");

        /// <summary>A rare door's enemy's max stun gauge (Chan: medium difficulty, 1.5 times the base).</summary>
        public int RareStun => N("rare_stun");

        /// <summary>A mini boss's max stun gauge.</summary>
        public int MinibossStun => N("miniboss_stun");

        /// <summary>The boss's max stun gauge.</summary>
        public int BossStun => N("boss_stun");

        /// <summary>The max stun gauge of an enemy of <paramref name="tier"/> (common and uncommon doors share the base).</summary>
        public int StunOf(EnemyTier tier) => tier switch
        {
            EnemyTier.Boss => BossStun,
            EnemyTier.Miniboss => MinibossStun,
            EnemyTier.Rare => RareStun,
            _ => EnemyStun,
        };
        public int EnemyQi => N("enemy_qi");
        public int EnemyQiStart => N("enemy_qi_start");
        /// <summary>From this fight on, the enemy's 外功 is any of <see cref="EnemyWaigong"/>; before it, <see cref="EnemyFirst"/>.</summary>
        public int EnemyTigerFrom => N("enemy_tiger_from");

        /// <summary>
        /// The 3-door windows as (from, to) pairs of the chamber you stand in: once in each you choose from 3 doors, at the latest
        /// in its last chamber.
        /// </summary>
        public IReadOnlyList<(int From, int To)> ThreeDoorWindows
        {
            get
            {
                var n = Ints("three_door_windows");
                var pairs = new List<(int, int)>();
                for (int i = 0; i + 1 < n.Count; i += 2) pairs.Add((n[i], n[i + 1]));
                return pairs;
            }
        }

        /// <summary>The number of floor bands the enemy table needs: <see cref="Fights"/> / <see cref="BandRooms"/>, rounded up.</summary>
        public int Bands => BandRooms < 1 ? 0 : (Fights + BandRooms - 1) / BandRooms;

        /// <summary>Moves an enemy of <paramref name="tier"/> knows in chamber <paramref name="chamber"/>.</summary>
        public int EnemyMoves(EnemyTier tier, int chamber)
        {
            if (tier == EnemyTier.Boss) return BossMoves;
            var list = Ints(MovesKey(tier));
            int band = Math.Min(Math.Max(0, (chamber - 1) / Math.Max(1, BandRooms)), list.Count - 1);
            return list[band];
        }

        /// <summary>The brain id of an enemy of <paramref name="tier"/> (the first, where its row names several).</summary>
        public string BrainOf(EnemyTier tier) => Text(BrainKey(tier));

        /// <summary>
        /// Every brain an enemy of <paramref name="tier"/> may have: each chamber's enemy is one of them (Chan, 2026-12-21: the
        /// novice 弟子 and the thin mob are both easy enemies, met at common and uncommon doors).
        /// </summary>
        public IReadOnlyList<string> BrainsOf(EnemyTier tier) => _texts[BrainKey(tier)];

        private static string BrainKey(EnemyTier tier) => tier switch
        {
            EnemyTier.Common => "brain_common",
            EnemyTier.Uncommon => "brain_uncommon",
            EnemyTier.Rare => "brain_rare",
            EnemyTier.Miniboss => "miniboss_brain",
            _ => "boss_brain",
        };

        /// <summary>
        /// Chan's 架势: how much poise chamber <paramref name="chamber"/>'s enemy of <paramref name="tier"/> has, light, medium or heavy
        /// (rules.csv gives the amounts). Only chamber miniboss_room's mini boss (poise_miniboss_room) and the boss (poise_boss)
        /// are heavy on Chan's sheet; a 试炼 Trial mini boss anywhere else has poise_trial.
        /// </summary>
        public Weight PoiseOf(EnemyTier tier, int chamber)
        {
            var key = PoiseKey(tier, chamber);
            return BrainCsv.TryParsePoise(Text(key), out var poise) ? poise : Weight.Light;
        }

        private string PoiseKey(EnemyTier tier, int chamber) => tier switch
        {
            EnemyTier.Common => "poise_common",
            EnemyTier.Uncommon => "poise_uncommon",
            EnemyTier.Rare => "poise_rare",
            EnemyTier.Miniboss => chamber == MinibossRoom ? "poise_miniboss_room" : "poise_trial",
            _ => "poise_boss",
        };

        /// <summary>The mini boss's brain id.</summary>
        public string MinibossBrain => BrainOf(EnemyTier.Miniboss);

        /// <summary>The 外功 moves the player chooses between at the start.</summary>
        public IReadOnlyList<string> Starters => _texts["starters"];
        /// <summary>The 外功 the early enemies know.</summary>
        public string EnemyFirst => Text("enemy_first");
        /// <summary>The 外功 moves later enemies pick from.</summary>
        public IReadOnlyList<string> EnemyWaigong => _texts["enemy_waigong"];

        /// <summary>The categories the first door into chamber 1 teaches from (the defensive one).</summary>
        public IReadOnlyList<Category> FirstDoorsA => Categories("first_doors_a");
        /// <summary>The categories the second door into chamber 1 teaches from.</summary>
        public IReadOnlyList<Category> FirstDoorsB => Categories("first_doors_b");

        private static string MovesKey(EnemyTier tier) => tier switch
        {
            EnemyTier.Common => "enemy_moves_common",
            EnemyTier.Uncommon => "enemy_moves_uncommon",
            EnemyTier.Rare => "enemy_moves_rare",
            _ => "enemy_moves_miniboss",
        };

        private string Text(string key) => _texts[key].FirstOrDefault() ?? "";

        private IReadOnlyList<int> Ints(string key) =>
            _texts[key].Select(t => int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : -1).ToList();

        private IReadOnlyList<Category> Categories(string key) =>
            _texts[key].Select(t => Enum.TryParse<Category>(t, true, out var c) ? (Category?)c : null).Where(c => c != null).Select(c => c!.Value).ToList();

        /// <summary>
        /// Problems with this sheet against the techniques and brains it names: unknown ids, an enemy table that doesn't cover
        /// every floor band, a 3-door window on a chamber with one door. Empty when it's fine.
        /// </summary>
        public List<string> Check(TechniqueBook book, BrainSheet brains)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            if (brains == null) throw new ArgumentNullException(nameof(brains));
            var errors = new List<string>();
            int slots = Fighters.Slots.Count;
            void Ids(string key, IEnumerable<string> ids)
            {
                foreach (var id in ids)
                    if (book.Find(id) == null) errors.Add($"{key}: no technique '{id}' in techniques.csv");
                    else if (book.IsFollowUp(id)) errors.Add($"{key}: '{id}' is a later hit of a string or a jump's air move, never on a button");
            }
            CheckBrains(brains, errors);
            CheckHits(book, errors);
            Ids("starters", Starters);
            Ids("enemy_first", new[] { EnemyFirst });
            Ids("enemy_waigong", EnemyWaigong);
            if (Starters.Count == 0) errors.Add("starters: name at least one technique");
            if (EnemyWaigong.Count == 0) errors.Add("enemy_waigong: name at least one technique");
            foreach (var key in new[] { "brain_common", "brain_uncommon", "brain_rare", "miniboss_brain", "boss_brain" })
            {
                foreach (var id in _texts[key])
                    if (brains.Find(id) == null) errors.Add($"{key}: no brain '{id}' in brains.csv");
                if (_texts[key].Length == 0) errors.Add($"{key}: name at least one brain");
            }
            foreach (var key in new[] { "poise_common", "poise_uncommon", "poise_rare", "poise_trial", "poise_miniboss_room", "poise_boss" })
                if (!BrainCsv.TryParsePoise(Text(key), out _)) errors.Add($"{key}: light, medium or heavy (轻 中 重), got '{Text(key)}'");
            foreach (var key in new[] { "first_doors_a", "first_doors_b" })
            {
                foreach (var t in _texts[key])
                    if (!Enum.TryParse<Category>(t, true, out _)) errors.Add($"{key}: '{t}' is not a category (waigong neigong qinggong dianxue fangshen qinna lianqi)");
                if (_texts[key].Length == 0) errors.Add($"{key}: name at least one category");
            }

            if (Fights < 3) errors.Add("fights: at least 3");
            if (MinibossRoom < 2 || MinibossRoom >= Fights) errors.Add($"miniboss_room: a chamber from 2 to {Fights - 1}");
            if (Ints("three_door_windows").Count % 2 != 0) errors.Add("three_door_windows: pairs of chambers, from and to");
            foreach (var (from, to) in ThreeDoorWindows)
            {
                if (from < 1 || to < from || to > Fights - 2)
                    errors.Add($"three_door_windows: {from} {to} must be chambers from 1 to {Fights - 2}, from no later than to");
                else if (from <= MinibossRoom - 1 && MinibossRoom - 1 <= to)
                    errors.Add($"three_door_windows: {from} {to} takes in chamber {MinibossRoom - 1}, whose one door leads to the mini boss");
            }
            if (RarityCommon + RarityUncommon + RarityRare != 100) errors.Add("rarity_common + rarity_uncommon + rarity_rare: must add up to 100");
            if (ThreeDoorsPct > 100) errors.Add("three_doors_pct: at most 100");
            if (MovesBeforeMiniboss < 2 || MovesBeforeMiniboss > slots) errors.Add($"moves_before_miniboss: 2 to {slots} (the starting 外功 and chamber 1's move come first)");
            if (TrialChoices < 1) errors.Add("trial_choices: at least 1");
            if (AwakeningChoices < 1) errors.Add("awakening_choices: at least 1");
            if (BandRooms < 1) errors.Add("band_rooms: at least 1");
            foreach (var tier in new[] { EnemyTier.Common, EnemyTier.Uncommon, EnemyTier.Rare, EnemyTier.Miniboss })
            {
                var key = MovesKey(tier);
                var list = Ints(key);
                if (list.Count != Bands) errors.Add($"{key}: one number per floor band ({Bands}: fights / band_rooms), got {list.Count}");
                if (list.Any(m => m < 1 || m > slots)) errors.Add($"{key}: each 1 to {slots}");
            }
            if (BossMoves < 1 || BossMoves > slots) errors.Add($"boss_moves: 1 to {slots}");
            if (PlayerHp < 1) errors.Add("player_hp: at least 1");
            if (PlayerStamina < 1) errors.Add("player_stamina: at least 1");
            if (EnemyHp < 1 || BossHp < 1) errors.Add("enemy_hp and boss_hp: at least 1");
            if (MinibossOpening > 300 || BossOpening > 300) errors.Add("miniboss_opening and boss_opening: 300 frames (5 s) or fewer");
            if (MinibossStepEscape > 100 || BossStepEscape > 100) errors.Add("miniboss_step_escape and boss_step_escape: a chance, 0 to 100");
            if (BossEscapeHits > Brains.BrainStyle.MaxEscapeHits || BossEscapeHitsFree > Brains.BrainStyle.MaxEscapeHits)
                errors.Add($"boss_escape_hits and boss_escape_hits_free: 0 (never) to {Brains.BrainStyle.MaxEscapeHits} hits");
            if (new[] { EnemyStun, RareStun, MinibossStun, BossStun }.Any(s => s < 1 || s > 1000))
                errors.Add("enemy_stun, rare_stun, miniboss_stun and boss_stun: 1 to 1000");
            if (EnemyQiStart > EnemyQi) errors.Add("enemy_qi_start: above enemy_qi");
            return errors;
        }
    }

    /// <summary>Reads the run sheet: a header 'key,value,note', then one row per key.</summary>
    public static class RunCsv
    {
        public sealed class Result
        {
            public Result(RunSheet? sheet, List<string> errors)
            {
                Sheet = sheet;
                Errors = errors;
            }

            /// <summary>Null when there are errors.</summary>
            public RunSheet? Sheet { get; }

            /// <summary>Human-readable problems, each starting with "line N:".</summary>
            public List<string> Errors { get; }

            public bool Ok => Errors.Count == 0;
        }

        public static Result Parse(string text)
        {
            var errors = new List<string>();
            var lines = CsvText.SplitLines(text);
            var numberKeys = new HashSet<string>(RunSheet.NumberKeys, StringComparer.Ordinal);
            var textKeys = new HashSet<string>(RunSheet.TextKeys.Concat(RunSheet.OptionalTextKeys), StringComparer.Ordinal);
            var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            var texts = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);

            int headerIndex = lines.FindIndex(l => !CsvText.IsBlankOrComment(l));
            if (headerIndex < 0)
            {
                errors.Add("line 1: file is empty, expected a header row 'key,value,note'");
                return new Result(null, errors);
            }
            var header = CsvText.SplitRow(lines[headerIndex]);
            if (header.Count < 2 || header[0].Trim() != "key" || header[1].Trim() != "value")
            {
                errors.Add($"line {headerIndex + 1}: header must start with 'key,value'");
                return new Result(null, errors);
            }

            for (int i = headerIndex + 1; i < lines.Count; i++)
            {
                if (CsvText.IsBlankOrComment(lines[i])) continue;
                int lineNo = i + 1;
                var cells = CsvText.SplitRow(lines[i]);
                var key = cells[0].Trim();
                var raw = cells.Count > 1 ? cells[1].Trim() : string.Empty;
                if (lineOf.ContainsKey(key)) { errors.Add($"line {lineNo}: duplicate key '{key}' (first on line {lineOf[key]})"); continue; }
                if (RunSheet.QiKeys.Contains(key))
                {
                    if (!Data.QiIcons.TryParse(raw, out var q))
                    {
                        errors.Add($"line {lineNo} ({key}): value must be {Data.QiIcons.Expected}, got '{raw}'");
                        continue;
                    }
                    numbers[key] = q;
                }
                else if (numberKeys.Contains(key))
                {
                    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) || v < 0)
                    {
                        errors.Add($"line {lineNo} ({key}): value must be a whole number 0 or more, got '{raw}'");
                        continue;
                    }
                    numbers[key] = v;
                }
                else if (textKeys.Contains(key))
                {
                    texts[key] = RunSheet.Split(raw);
                }
                else
                {
                    errors.Add($"line {lineNo}: unknown key '{key}'");
                    continue;
                }
                lineOf[key] = lineNo;
            }

            foreach (var key in RunSheet.NumberKeys.Concat(RunSheet.TextKeys))
                if (!lineOf.ContainsKey(key)) errors.Add($"missing key '{key}'");

            return errors.Count == 0 ? new Result(new RunSheet(numbers, texts), errors) : new Result(null, errors);
        }
    }
}
