using System;
using System.Collections.Generic;
using System.Linq;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Core.Runs
{
    /// <summary>Where a run is.</summary>
    public enum RunPhase
    {
        /// <summary>At the start: read one of the scrolls (罗汉拳 or 虎形拳).</summary>
        ChooseStarter,
        /// <summary>A move was just learnt: choose an empty button for it.</summary>
        PlaceMove,
        /// <summary>In a cleared chamber (or chamber 0): walk about, try moves, then go through one of <see cref="Run.Doors"/>.</summary>
        Roam,
        /// <summary>Through a door: ready for, or in, the fight of chamber <see cref="Run.Chamber"/>.</summary>
        Fight,
        /// <summary>Won the chamber: choose one of <see cref="Run.Offers"/>.</summary>
        Reward,
        /// <summary>Beat the boss: the run is won.</summary>
        Victory,
        /// <summary>Lost a fight: the run is over and starts again from the beginning.</summary>
        Defeat,
    }

    /// <summary>How rare a door is: the chance it is rolled (rarity_common, rarity_uncommon and rarity_rare on the sheet).</summary>
    public enum Rarity
    {
        Common,
        Uncommon,
        Rare,
        /// <summary>The one door into the last chamber.</summary>
        Boss,
    }

    /// <summary>Which column of Chan's enemy table a chamber's enemy comes from: how many moves it knows on each floor band, and its brain.</summary>
    public enum EnemyTier
    {
        /// <summary>Behind a common door (and chamber 1's): the fewest moves, the lowest brain.</summary>
        Common,
        /// <summary>Behind an uncommon 顿悟之房 Awakening door (comes with 窍门): more moves, the lowest brain.</summary>
        Uncommon,
        /// <summary>Behind a rare door: more moves, a better brain.</summary>
        Rare,
        /// <summary>A 试炼之房 mini boss: the highest brain, more HP, an opening after its attacks.</summary>
        Miniboss,
        /// <summary>The last chamber's boss.</summary>
        Boss,
    }

    /// <summary>What lies behind a door, and so what winning its chamber gives (Chan's room list).</summary>
    public enum DoorKind
    {
        /// <summary>Into chamber 1: teaches <see cref="Door.Move"/>, named on the door (Chan: one move per door, Hades style).</summary>
        LearnMove,
        /// <summary>药之房 (common): raise max HP, stamina or Qi, and heal fully.</summary>
        Medicine,
        /// <summary>力之房 (common): power up a random 外功 or 内功 you know.</summary>
        Strength,
        /// <summary>技之房 (common, once you know a 点穴 or 擒拿): power up one of those.</summary>
        Skill,
        /// <summary>心之房 (common, once you know a 轻功 or 防身): power up one of those.</summary>
        Mental,
        /// <summary>气之房 (common, once you know a 炼气): power it up.</summary>
        Spirit,
        /// <summary>试炼之房 (uncommon): a mini boss, then learn one of trial_choices new moves. Always the one door into miniboss_room.</summary>
        Trial,
        /// <summary>顿悟之房 (uncommon): an uncommon enemy, then pick 1 of awakening_choices 窍门 knacks you don't have.</summary>
        Awakening,
        /// <summary>秘卷之房 (rare): power up a move of your choice, or learn a new move.</summary>
        SecretScroll,
        /// <summary>秘药之房 (rare): raise two of max HP, stamina and Qi, and heal fully.</summary>
        Elixirs,
        /// <summary>The boss's chamber, the last.</summary>
        Boss,
    }

    /// <summary>One door out of a cleared chamber.</summary>
    public sealed class Door
    {
        public Door(DoorKind kind, Technique? move = null)
        {
            Kind = kind;
            Move = move;
        }

        public DoorKind Kind { get; }

        /// <summary>For <see cref="DoorKind.LearnMove"/>: the move it teaches.</summary>
        public Technique? Move { get; }

        /// <summary>For <see cref="DoorKind.LearnMove"/>: the category of the move it teaches.</summary>
        public Category? Category => Move?.Category;

        public Rarity Rarity => RarityOf(Kind);

        /// <summary>The column of the enemy table its chamber's enemy comes from (the last chamber is always the boss).</summary>
        public EnemyTier Tier => TierOf(Kind);

        /// <summary>True for the doors to a mini boss.</summary>
        public bool IsMiniboss => Kind == DoorKind.Trial;

        /// <summary>Medicine and Elixirs heal you fully after the win (Chan); nothing else heals.</summary>
        public bool HealsFully => Kind == DoorKind.Medicine || Kind == DoorKind.Elixirs;

        /// <summary>For the rooms that power up a move (Strength, Skill, Mental, Spirit): the categories they pick it from.</summary>
        public IReadOnlyList<Category> UpgradeCategories => UpgradeCategoriesOf(Kind);

        public static Rarity RarityOf(DoorKind kind) => kind switch
        {
            DoorKind.Trial or DoorKind.Awakening => Rarity.Uncommon,
            DoorKind.SecretScroll or DoorKind.Elixirs => Rarity.Rare,
            DoorKind.Boss => Rarity.Boss,
            _ => Rarity.Common,
        };

        public static EnemyTier TierOf(DoorKind kind) => kind switch
        {
            DoorKind.Trial => EnemyTier.Miniboss,
            DoorKind.Awakening => EnemyTier.Uncommon,
            DoorKind.SecretScroll or DoorKind.Elixirs => EnemyTier.Rare,
            DoorKind.Boss => EnemyTier.Boss,
            _ => EnemyTier.Common,
        };

        public static IReadOnlyList<Category> UpgradeCategoriesOf(DoorKind kind) => kind switch
        {
            DoorKind.Strength => new[] { Data.Category.Waigong, Data.Category.Neigong },
            DoorKind.Skill => new[] { Data.Category.Dianxue, Data.Category.Qinna },
            DoorKind.Mental => new[] { Data.Category.Qinggong, Data.Category.Fangshen },
            DoorKind.Spirit => new[] { Data.Category.Lianqi },
            _ => Array.Empty<Category>(),
        };
    }

    /// <summary>The kinds of reward to choose from after a win.</summary>
    public enum OfferKind
    {
        /// <summary>Take <see cref="Offer.Option"/>, the next skill level of <see cref="Offer.Move"/> (the level's other option is gone).</summary>
        Upgrade,
        /// <summary>Raise max HP, stamina and/or Qi by <see cref="Offer.Hp"/>, <see cref="Offer.Stamina"/> and <see cref="Offer.Qi"/>.</summary>
        Stats,
        /// <summary>Learn <see cref="Offer.Move"/> (it then goes on an empty button).</summary>
        NewMove,
        /// <summary>秘卷之房: level up a skill of your choice. Taking it lists every move that can level up (<see cref="PickMove"/>).</summary>
        ChooseUpgrade,
        /// <summary>Level up <see cref="Offer.Move"/>: taking it lists the two options of its next level.</summary>
        PickMove,
        /// <summary>顿悟之房: take <see cref="Offer.Knack"/>, a 窍门, for the rest of the run.</summary>
        Knack,
    }

    /// <summary>One reward on offer after a win.</summary>
    public sealed class Offer
    {
        public Offer(OfferKind kind, Technique? move = null, SkillOption? option = null, int hp = 0, int stamina = 0, int qi = 0, Knack? knack = null)
        {
            Kind = kind;
            Knack = knack;
            Move = move;
            Option = option;
            Hp = hp;
            Stamina = stamina;
            Qi = qi;
        }

        public OfferKind Kind { get; }

        /// <summary>The move to level up (<see cref="OfferKind.Upgrade"/>, <see cref="OfferKind.PickMove"/>) or to learn (<see cref="OfferKind.NewMove"/>).</summary>
        public Technique? Move { get; }

        /// <summary>For <see cref="OfferKind.Upgrade"/>: the skill option (upgrades.csv) it takes.</summary>
        public SkillOption? Option { get; }

        /// <summary>For <see cref="OfferKind.Stats"/>: how much max HP goes up.</summary>
        public int Hp { get; }
        /// <summary>For <see cref="OfferKind.Stats"/>: how much max stamina goes up.</summary>
        public int Stamina { get; }
        /// <summary>For <see cref="OfferKind.Stats"/>: how much max Qi goes up.</summary>
        public int Qi { get; }

        /// <summary>For <see cref="OfferKind.Knack"/>: the 窍门 it gives.</summary>
        public Knack? Knack { get; }
    }

    /// <summary>Who a chamber's fight is against: its moves on its buttons, its stats and the brain that plays it.</summary>
    public sealed class EnemyPlan
    {
        public EnemyPlan(int number, bool isBoss, bool isMiniboss, Loadout loadout, FighterStats stats, string brainId, int brainSeed,
            int openingFrames = 0, int stepEscapePct = 0, EnemyTier tier = EnemyTier.Common, int? escapeHits = null, int? escapeHitsFree = null,
            Weight poise = Weight.Light)
        {
            Poise = poise;
            EscapeHits = escapeHits;
            EscapeHitsFree = escapeHitsFree;
            OpeningFrames = openingFrames;
            StepEscapePct = stepEscapePct;
            Number = number;
            IsBoss = isBoss;
            IsMiniboss = isMiniboss;
            Loadout = loadout;
            Stats = stats;
            BrainId = brainId;
            BrainSeed = brainSeed;
            Tier = tier;
        }

        /// <summary>Which chamber, from 1.</summary>
        public int Number { get; }
        public bool IsBoss { get; }
        /// <summary>A 试炼之房 mini boss: more HP and the miniboss_brain.</summary>
        public bool IsMiniboss { get; }
        public Loadout Loadout { get; }
        public FighterStats Stats { get; }
        /// <summary>A row id of brains.csv.</summary>
        public string BrainId { get; }
        /// <summary>The seed for its brain: fixed by the run's seed and the chamber.</summary>
        public int BrainSeed { get; }
        /// <summary>The column of Chan's enemy table it came from.</summary>
        public EnemyTier Tier { get; }

        /// <summary>
        /// Chan's 架势: light, medium or heavy (run.csv poise_*; only chamber miniboss_room's mini boss and the boss are heavy). The
        /// fight's duel gives it that much poise (<see cref="Run.StartFight"/>).
        /// </summary>
        public Weight Poise { get; }
        /// <summary>Its brain's <see cref="Brains.Brain.OpeningFrames"/>: miniboss_opening for a mini boss, boss_opening for the boss, else 0.</summary>
        public int OpeningFrames { get; }

        /// <summary>Its brain's <see cref="Brains.Brain.StepEscapePct"/>: miniboss_step_escape for a mini boss, boss_step_escape for the boss, else 0.</summary>
        public int StepEscapePct { get; }

        /// <summary>
        /// Its brain's <see cref="Brains.Brain.EscapeHits"/> when it isn't the brain row's own: the boss's boss_escape_hits (Chan:
        /// it gets out of a long combo sooner). Null = the brain row's escape_hits.
        /// </summary>
        public int? EscapeHits { get; }

        /// <summary>The same for <see cref="Brains.Brain.EscapeHitsFree"/> (boss_escape_hits_free). Null = the brain row's.</summary>
        public int? EscapeHitsFree { get; }

        /// <summary>Its brain's <see cref="Brains.Brain.PausesOnStepIn"/> (Chan): every chamber's enemy but a mini boss and the boss.</summary>
        public bool PausesOnStepIn => !IsBoss && !IsMiniboss;

        /// <summary>A mini boss or the boss fights on the bigger floor (rules boss_arena_width); everyone else on arena_width (Chan).</summary>
        public bool FightsOnBigFloor => IsBoss || IsMiniboss;
    }

    /// <summary>
    /// The demo roguelike run (Chan's room-and-door design, docs/action list.docx). Read one of two 外功 scrolls and put it on a
    /// button, then roam chamber 0 (no enemy) and pick one of its two doors: each names a move it teaches, one defensive
    /// (轻功 防身 炼气) and one not (内功 擒拿 点穴), against the same first enemy. After that each cleared chamber has 2 doors (3 once
    /// in each three_door_windows window) rolled by rarity: common 药 Medicine, 力 Strength, 技 Skill, 心 Mental and 气 Spirit,
    /// uncommon 试炼 Trial (a mini boss who teaches a new move) and 顿悟 Awakening (a 窍门 knack), rare 秘卷 Secret Scroll and 秘药
    /// Elixirs; never the same set twice
    /// running. Chamber miniboss_room is always a Trial and the last is the boss, each behind one door. No heal after a win:
    /// Medicine and Elixirs heal fully. Qi carries over. Lose once and the run starts again from scratch.
    ///
    /// Every random choice is rolled on a <see cref="Dice"/> from the run's seed, so the same seed and choices give the same run.
    /// The game asks for <see cref="StartFight"/>'s duel, plays it, and hands it back to <see cref="EndFight"/>.
    /// </summary>
    public sealed class Run
    {
        private readonly Rules _rules;
        private readonly TechniqueBook _book;
        private readonly List<Technique> _pool;
        private readonly List<Technique> _starters;
        private Dice _dice;
        private List<Offer> _offers = new List<Offer>();
        private List<Door> _doors = new List<Door>();
        /// <summary>How many doors lead out of this chamber, decided as it is entered (see <see cref="ExitDoorCount"/>).</summary>
        private int _plannedDoors;
        /// <summary>The kinds of the last set of doors, so the next set is never the same (Chan).</summary>
        private List<DoorKind> _lastKinds = new List<DoorKind>();
        /// <summary>For each three_door_windows window: have its 3 doors come up yet?</summary>
        private bool[] _threeShown = Array.Empty<bool>();

        /// <param name="learnable">Every move a run can teach or give an enemy (moves that sit on a button, not later hits of a string).</param>
        /// <param name="upgrades">The skill levels (upgrades.csv); null: no move can level up.</param>
        /// <param name="knacks">The 窍门 (knacks.csv); null: the Awakening door never comes up.</param>
        public Run(RunSheet sheet, Rules rules, TechniqueBook book, IEnumerable<Technique> learnable, int seed, UpgradeSheet? upgrades = null,
            KnackSheet? knacks = null)
        {
            Sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            Upgrades = upgrades ?? UpgradeSheet.Empty;
            Knacks = knacks ?? KnackSheet.Empty;
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _book = book ?? throw new ArgumentNullException(nameof(book));
            if (learnable == null) throw new ArgumentNullException(nameof(learnable));
            _pool = learnable.ToList();
            _starters = sheet.Starters.Select(Need).ToList();
            Seed = seed;
            _dice = new Dice(seed);
            Player = new Loadout(book);
            Restart();
        }

        public RunSheet Sheet { get; }

        /// <summary>The skill levels moves can take (upgrades.csv).</summary>
        public UpgradeSheet Upgrades { get; }

        /// <summary>The 窍门 knacks a run can find (knacks.csv).</summary>
        public KnackSheet Knacks { get; }

        /// <summary>The seed the current attempt rolls on (it changes on each <see cref="Restart"/>).</summary>
        public int Seed { get; private set; }

        /// <summary>How many times the run was started (1 for the first attempt).</summary>
        public int Attempt { get; private set; }

        public RunPhase Phase { get; private set; }

        /// <summary>The chamber you are in: 0 at the start (no enemy), then 1 to <see cref="RunSheet.Fights"/> (the boss).</summary>
        public int Chamber { get; private set; }

        /// <summary>The player's buttons. A run never replaces a move: new ones go on empty buttons.</summary>
        public Loadout Player { get; private set; }

        /// <summary>Max HP, stamina and Qi start at the sheet's player_hp, player_stamina and player_qi and have no cap (Chan).</summary>
        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public int MaxStamina { get; private set; }
        public int MaxQi { get; private set; }
        public int Qi { get; private set; }

        /// <summary>HP healed after the last win (Medicine and Elixirs heal fully, 阳气神功 heals some; nothing else heals). For the screen.</summary>
        public int LastHeal { get; private set; }

        /// <summary>The 外功 scrolls to choose from at the start.</summary>
        public IReadOnlyList<Technique> Starters => _starters;

        /// <summary>The move waiting for a button (<see cref="RunPhase.PlaceMove"/>).</summary>
        public Technique? Pending { get; private set; }

        /// <summary>The doors out of this chamber (<see cref="RunPhase.Roam"/>), leading to chamber <see cref="Chamber"/> + 1.</summary>
        public IReadOnlyList<Door> Doors => _doors;

        /// <summary>
        /// How many doors lead out of this chamber (Chan: the chamber shows exactly that many, locked through the fight, never a
        /// door that can't be gone through): <see cref="Doors"/>' count while roaming; through the fight and its rewards, the
        /// number decided as the chamber was entered (1 before the mini boss and the boss, none in the boss's chamber, else 2 or
        /// 3: the three-door chance is rolled then, not after the fight). The doors' kinds are still rolled after the win, from
        /// what you know by then. 0 before chamber 0's doors and once the run is over.
        /// </summary>
        public int ExitDoorCount => Phase == RunPhase.Roam ? _doors.Count
            : Chamber > 0 && (Phase == RunPhase.Fight || Phase == RunPhase.Reward || Phase == RunPhase.PlaceMove) ? _plannedDoors : 0;

        /// <summary>The door you came through into this chamber (null in chamber 0).</summary>
        public Door? Door { get; private set; }

        /// <summary>The rewards on offer (<see cref="RunPhase.Reward"/>).</summary>
        public IReadOnlyList<Offer> Offers => _offers;

        /// <summary>This chamber's enemy (<see cref="RunPhase.Fight"/>).</summary>
        public EnemyPlan? Enemy { get; private set; }

        /// <summary>The player's stats for the next fight: HP and Qi carried over, stamina full.</summary>
        public FighterStats PlayerStats => new FighterStats(MaxHp, Hp, MaxStamina, MaxQi, Qi);

        /// <summary>The moves the player has on a button.</summary>
        public IEnumerable<Technique> Learnt => Slots.All.Select(s => Player[s]).Where(t => t != null).Select(t => t!).Distinct();

        /// <summary>True if the player knows <paramref name="t"/>.</summary>
        public bool Knows(Technique t) => Learnt.Contains(t);

        /// <summary>The 窍门 an Awakening door could still offer: built, and not had yet this run.</summary>
        public IEnumerable<Knack> KnacksLeft => Knacks.All.Where(k => k.IsBuilt && !Player.HasKnack(k.Id));

        /// <summary>True if the player knows a move of category <paramref name="c"/>.</summary>
        public bool KnowsCategory(Category c) => Learnt.Any(t => t.Category == c);

        public bool HasEmptySlot => Slots.All.Any(s => Player.IsEmpty(s));

        /// <summary>Start again from scratch: base stats, no moves, chamber 0. A new seed, counted on from the first.</summary>
        public void Restart()
        {
            Attempt++;
            if (Attempt > 1)
            {
                Seed = unchecked(Seed * 31 + 7);
                _dice = new Dice(Seed);
            }
            Player = new Loadout(_book);
            MaxHp = Hp = Sheet.PlayerHp;
            MaxStamina = Sheet.PlayerStamina;
            MaxQi = Math.Min(Sheet.PlayerQi, _rules.QiMax);
            Qi = Math.Min(_rules.QiStart, MaxQi);
            Chamber = 0;
            LastHeal = 0;
            Pending = null;
            Enemy = null;
            Door = null;
            _offers = new List<Offer>();
            _doors = new List<Door>();
            _lastKinds = new List<DoorKind>();
            _threeShown = new bool[Sheet.ThreeDoorWindows.Count];
            Phase = RunPhase.ChooseStarter;
        }

        /// <summary>Read scroll <paramref name="index"/>; next, choose its button.</summary>
        public void ChooseStarter(int index)
        {
            Expect(RunPhase.ChooseStarter);
            if (index < 0 || index >= _starters.Count) throw new ArgumentOutOfRangeException(nameof(index));
            Pending = _starters[index];
            Phase = RunPhase.PlaceMove;
        }

        /// <summary>Put the pending move on <paramref name="slot"/>. False (nothing happens) if that button already has a move.</summary>
        public bool Place(Slot slot)
        {
            Expect(RunPhase.PlaceMove);
            if (!Player.IsEmpty(slot)) return false;
            Player.Assign(slot, Pending!);
            Pending = null;
            StartRoam();
            return true;
        }

        /// <summary>Go through door <paramref name="index"/> into the next chamber and its fight.</summary>
        public void EnterDoor(int index)
        {
            Expect(RunPhase.Roam);
            if (index < 0 || index >= _doors.Count) throw new ArgumentOutOfRangeException(nameof(index));
            Door = _doors[index];
            _doors = new List<Door>();
            Chamber++;
            Enemy = PlanEnemy(Chamber, Door);
            _plannedDoors = PlanDoorCount(Chamber);
            Phase = RunPhase.Fight;
        }

        /// <summary>The duel for this chamber: the player's buttons and stats against <see cref="Enemy"/>.</summary>
        public Duel StartFight()
        {
            Expect(RunPhase.Fight);
            var duel = Duel.Start(_rules, Player, Enemy!.Loadout, PlayerStats, Enemy.Stats);
            if (Enemy.FightsOnBigFloor) duel.ArenaWidthCm = _rules.BossArenaWidth;
            duel.Two.SetPoise(_rules.PoiseOf(Enemy.Poise), _rules.PoiseRefillFrames);
            return duel;
        }

        /// <summary>
        /// The fight is over. Lost: <see cref="RunPhase.Defeat"/>. Won: carry HP and Qi over (no heal, Chan; Medicine and
        /// Elixirs heal fully), then the door's reward, or <see cref="RunPhase.Victory"/> after the boss.
        /// </summary>
        public void EndFight(Duel duel)
        {
            Expect(RunPhase.Fight);
            if (duel == null) throw new ArgumentNullException(nameof(duel));
            if (!duel.IsOver) throw new InvalidOperationException("the fight isn't over yet");
            if (duel.One.IsDown)
            {
                Hp = 0;
                Phase = RunPhase.Defeat;
                return;
            }
            Qi = Math.Min(duel.One.Qi, MaxQi);
            Hp = Math.Min(MaxHp, duel.One.Hp);
            LastHeal = 0;
            // 阳气神功 (窍门): a win heals heal_pct of max HP (rounded half up).
            var yang = Player.KnackOf(KnackIds.YangqiShengong);
            if (yang != null)
            {
                LastHeal = Math.Min(MaxHp - Hp, (MaxHp * yang.Value("heal_pct") + 50) / 100);
                Hp += LastHeal;
            }
            if (Chamber >= Sheet.Fights)
            {
                Phase = RunPhase.Victory;
                return;
            }
            if (Door!.HealsFully)
            {
                LastHeal += MaxHp - Hp;
                Hp = MaxHp;
            }
            _offers = RewardsFor(Door);
            if (_offers.Count == 0) StartRoam();
            else Phase = RunPhase.Reward;
        }

        /// <summary>
        /// Take reward <paramref name="index"/>. A new move then waits for a button; the Secret Scroll's "level up a move of your
        /// choice" lists every move that can level up, and picking one lists its next level's A and B; anything else goes on to
        /// roaming the cleared chamber.
        /// </summary>
        public void Choose(int index)
        {
            Expect(RunPhase.Reward);
            if (index < 0 || index >= _offers.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var o = _offers[index];
            switch (o.Kind)
            {
                case OfferKind.Upgrade:
                    Player.AddPick(o.Move!, o.Option!);
                    break;
                case OfferKind.Stats:
                    MaxHp += o.Hp;
                    Hp += o.Hp;
                    MaxStamina += o.Stamina;
                    MaxQi = Math.Min(MaxQi + o.Qi, _rules.QiMax);
                    break;
                case OfferKind.NewMove:
                    _offers = new List<Offer>();
                    Pending = o.Move;
                    Phase = RunPhase.PlaceMove;
                    return;
                case OfferKind.ChooseUpgrade:
                    _offers = Learnt.Where(CanUpgrade).Select(t => new Offer(OfferKind.PickMove, t)).ToList();
                    if (_offers.Count == 0) StartRoam();
                    return;
                case OfferKind.PickMove:
                    _offers = UpgradesFor(o.Move!).ToList();
                    if (_offers.Count == 0) StartRoam();
                    return;
                case OfferKind.Knack:
                    Player.AddKnack(o.Knack!);
                    break;
            }
            StartRoam();
        }

        /// <summary>
        /// True if <paramref name="t"/> can take its next skill level: the sheet has it (Lv1-3) and both its options are built.
        /// </summary>
        public bool CanUpgrade(Technique t) => Upgrades.IsReady(t.Id, Player.LevelOf(t) + 1);

        /// <summary>
        /// True if a door into chamber <paramref name="next"/> may teach a new move: a free button, a move left to learn, and
        /// before miniboss_room fewer than moves_before_miniboss moves known (Chan's hidden cap).
        /// </summary>
        public bool NewMoveOpen(int next) =>
            HasEmptySlot && _pool.Any(t => !Knows(t))
            && (next >= Sheet.MinibossRoom || Learnt.Count() < Sheet.MovesBeforeMiniboss);

        // ------------------------------------------------------------ doors

        private void StartRoam()
        {
            _offers = new List<Offer>();
            _doors = RollDoors(Chamber);
            _lastKinds = _doors.Select(d => d.Kind).ToList();
            Phase = RunPhase.Roam;
        }

        /// <summary>The doors out of chamber <paramref name="here"/> into the next.</summary>
        private List<Door> RollDoors(int here)
        {
            int next = here + 1;
            if (next >= Sheet.Fights) return new List<Door> { new Door(DoorKind.Boss) };
            if (next == Sheet.MinibossRoom) return new List<Door> { new Door(DoorKind.Trial) };

            if (here == 0)
            {
                // Chamber 1 always teaches a move: one door from each list, each naming its move (Chan: a defensive one and the other).
                var first = new List<Door>();
                foreach (var list in new[] { Sheet.FirstDoorsA, Sheet.FirstDoorsB })
                {
                    var open = list.Where(c => HasEmptySlot && !KnowsCategory(c) && Unknown(c).Any()).ToList();
                    if (open.Count == 0) continue;
                    var moves = Unknown(open[_dice.Below(open.Count)]).ToList();
                    first.Add(new Door(DoorKind.LearnMove, moves[_dice.Below(moves.Count)]));
                }
                if (first.Count > 0) return first;
            }

            // The number was decided as this chamber was entered (chamber 0's, should its first doors fail, now).
            int count = here > 0 && _plannedDoors > 0 ? _plannedDoors : ThreeDoorsHere(here) ? 3 : 2;
            var doors = RollSet(next, count);
            // Never the same set twice running (Chan), unless no other set can be made (only Medicine and Elixirs open, say):
            // roll again, and if that keeps giving the same set, swap a door for an open kind that isn't in it.
            for (int i = 0; i < 20 && SameKinds(doors, _lastKinds); i++) doors = RollSet(next, count);
            if (SameKinds(doors, _lastKinds))
            {
                var others = RolledKinds.Where(k => IsOpen(k, next) && doors.All(d => d.Kind != k)).ToList();
                if (others.Count > 0) doors[_dice.Below(doors.Count)] = new Door(others[_dice.Below(others.Count)]);
            }
            Shuffle(doors);
            return doors;
        }

        /// <summary>
        /// How many doors will lead out of chamber <paramref name="here"/>, decided as it is entered: none out of the boss's (the
        /// run ends with the win), one into the boss's and the mini boss's, else 3 (once a window) or 2.
        /// </summary>
        private int PlanDoorCount(int here)
        {
            int next = here + 1;
            if (here >= Sheet.Fights) return 0;
            if (next >= Sheet.Fights || next == Sheet.MinibossRoom) return 1;
            return ThreeDoorsHere(here) ? 3 : 2;
        }

        /// <summary>True (once a window) if chamber <paramref name="here"/> gets 3 doors: by chance, or always in the window's last chamber.</summary>
        private bool ThreeDoorsHere(int here)
        {
            var windows = Sheet.ThreeDoorWindows;
            for (int w = 0; w < windows.Count; w++)
            {
                var (from, to) = windows[w];
                if (here < from || here > to || _threeShown[w]) continue;
                if (here == to || _dice.Chance(Sheet.ThreeDoorsPct))
                {
                    _threeShown[w] = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary><paramref name="count"/> doors of different kinds, each rolled by rarity (fewer if not enough kinds are open).</summary>
        private List<Door> RollSet(int next, int count)
        {
            var doors = new List<Door>();
            for (int tries = 0; doors.Count < count && tries < 40; tries++)
            {
                var kind = RollKind(next);
                if (kind != null && !doors.Any(d => d.Kind == kind)) doors.Add(new Door(kind.Value));
            }
            if (doors.Count == 0) doors.Add(new Door(DoorKind.Medicine));
            return doors;
        }

        /// <summary>One door kind: roll its rarity, then one of that rarity's kinds that's open. Null if none is.</summary>
        private DoorKind? RollKind(int next)
        {
            int roll = _dice.Below(100);
            var rarity = roll < Sheet.RarityCommon ? Rarity.Common
                : roll < Sheet.RarityCommon + Sheet.RarityUncommon ? Rarity.Uncommon
                : Rarity.Rare;
            var open = KindsOf(rarity).Where(k => IsOpen(k, next)).ToList();
            return open.Count == 0 ? (DoorKind?)null : open[_dice.Below(open.Count)];
        }

        /// <summary>Every kind of door the dice can roll (not chamber 1's LearnMove, the Trial at miniboss_room or the Boss).</summary>
        private static readonly DoorKind[] RolledKinds =
        {
            DoorKind.Medicine, DoorKind.Strength, DoorKind.Skill, DoorKind.Mental, DoorKind.Spirit, DoorKind.Trial,
            DoorKind.Awakening, DoorKind.SecretScroll, DoorKind.Elixirs,
        };

        private static IEnumerable<DoorKind> KindsOf(Rarity rarity) => rarity switch
        {
            Rarity.Common => new[] { DoorKind.Medicine, DoorKind.Strength, DoorKind.Skill, DoorKind.Mental, DoorKind.Spirit },
            Rarity.Uncommon => new[] { DoorKind.Trial, DoorKind.Awakening },
            Rarity.Rare => new[] { DoorKind.SecretScroll, DoorKind.Elixirs },
            _ => Array.Empty<DoorKind>(),
        };

        /// <summary>
        /// Can a rolled door of <paramref name="kind"/> lead into chamber <paramref name="next"/>? Medicine and Elixirs always (no
        /// caps); an upgrade room when you know a move of its categories that can level up; the Trial when there's a new move to
        /// learn (<see cref="NewMoveOpen"/>); the Awakening while there's a 窍门 left to find (<see cref="KnacksLeft"/>); the Secret
        /// Scroll when there's a new move to learn or a move that can level up.
        /// </summary>
        public bool IsOpen(DoorKind kind, int next)
        {
            switch (kind)
            {
                case DoorKind.Medicine:
                case DoorKind.Elixirs:
                    return true;
                case DoorKind.Trial:
                    return NewMoveOpen(next);
                case DoorKind.Awakening:
                    return KnacksLeft.Any();
                case DoorKind.SecretScroll:
                    return NewMoveOpen(next) || Learnt.Any(CanUpgrade);
                default:
                    var categories = Door.UpgradeCategoriesOf(kind);
                    return categories.Count > 0 && Learnt.Any(t => categories.Contains(t.Category) && CanUpgrade(t));
            }
        }

        private static bool SameKinds(List<Door> doors, List<DoorKind> kinds) =>
            doors.Count == kinds.Count && doors.All(d => kinds.Contains(d.Kind));

        private IEnumerable<Technique> Unknown(Category c) => _pool.Where(t => t.Category == c && !Knows(t));

        // ------------------------------------------------------------ rewards

        /// <summary>A Qi raise from a door right now: qi_up, or what is left below the rules' qi_max (0 there: no Qi offered).</summary>
        public int QiRoom => Math.Max(0, Math.Min(Sheet.QiUp, _rules.QiMax - MaxQi));

        private List<Offer> RewardsFor(Door door)
        {
            var offers = new List<Offer>();
            switch (door.Kind)
            {
                case DoorKind.LearnMove:
                    if (HasEmptySlot && door.Move != null && !Knows(door.Move)) offers.Add(new Offer(OfferKind.NewMove, door.Move));
                    break;
                // Max Qi stops at the rules' qi_max (Chan: 10 icons): once it's there, these doors stop offering Qi, and a raise
                // that would pass it gives what is left.
                case DoorKind.Medicine:
                    offers.Add(new Offer(OfferKind.Stats, hp: Sheet.HpUp));
                    offers.Add(new Offer(OfferKind.Stats, stamina: Sheet.StaminaUp));
                    if (QiRoom > 0) offers.Add(new Offer(OfferKind.Stats, qi: QiRoom));
                    break;
                case DoorKind.Elixirs:
                    offers.Add(new Offer(OfferKind.Stats, hp: Sheet.HpUp, stamina: Sheet.StaminaUp));
                    if (QiRoom > 0)
                    {
                        offers.Add(new Offer(OfferKind.Stats, stamina: Sheet.StaminaUp, qi: QiRoom));
                        offers.Add(new Offer(OfferKind.Stats, hp: Sheet.HpUp, qi: QiRoom));
                    }
                    break;
                case DoorKind.Trial:
                {
                    if (!HasEmptySlot) break;
                    var moves = _pool.Where(t => !Knows(t)).ToList();
                    Shuffle(moves);
                    offers.AddRange(moves.Take(Sheet.TrialChoices).Select(m => new Offer(OfferKind.NewMove, m)));
                    break;
                }
                case DoorKind.Awakening:
                {
                    // Chan: 2 random 窍门 you don't have, pick 1. Those that work with your moves come first (Claude's default).
                    var known = Learnt.Select(t => t.Category).Distinct().ToList();
                    var fits = KnacksLeft.Where(k => k.WorksWith(known)).ToList();
                    var others = KnacksLeft.Where(k => !k.WorksWith(known)).ToList();
                    Shuffle(fits);
                    Shuffle(others);
                    offers.AddRange(fits.Concat(others).Take(Sheet.AwakeningChoices).Select(k => new Offer(OfferKind.Knack, knack: k)));
                    break;
                }
                case DoorKind.SecretScroll:
                {
                    // A new move only if one could be learnt here (the hidden cap before miniboss_room still holds).
                    var moves = _pool.Where(t => !Knows(t)).ToList();
                    if (NewMoveOpen(Chamber) && moves.Count > 0) offers.Add(new Offer(OfferKind.NewMove, moves[_dice.Below(moves.Count)]));
                    if (Learnt.Any(CanUpgrade)) offers.Add(new Offer(OfferKind.ChooseUpgrade));
                    break;
                }
                case DoorKind.Strength:
                case DoorKind.Skill:
                case DoorKind.Mental:
                case DoorKind.Spirit:
                {
                    // One move of the room's categories, picked at random, and the ways it can go up (Chan).
                    var moves = Learnt.Where(t => door.UpgradeCategories.Contains(t.Category) && CanUpgrade(t)).ToList();
                    if (moves.Count > 0) offers.AddRange(UpgradesFor(moves[_dice.Below(moves.Count)]));
                    break;
                }
            }
            return offers;
        }

        /// <summary>The two options (A, B) of <paramref name="t"/>'s next skill level, or none if it can't level up.</summary>
        private IEnumerable<Offer> UpgradesFor(Technique t) =>
            CanUpgrade(t)
                ? Upgrades.At(t.Id, Player.LevelOf(t) + 1).Select(o => new Offer(OfferKind.Upgrade, t, o))
                : Enumerable.Empty<Offer>();

        // ------------------------------------------------------------ enemies

        /// <summary>
        /// Chamber <paramref name="n"/>'s enemy, from Chan's enemy table: the door's column (the last chamber is the boss) gives how
        /// many moves it knows on this floor band and its brain. Always one 外功 (enemy_first early, any of enemy_waigong from
        /// enemy_tiger_from on) on □, and the rest random moves from the other categories on random buttons. HP rises each
        /// chamber; a mini boss has miniboss_hp_bonus more.
        /// </summary>
        private List<List<string>> RollStrings(string brain, IReadOnlyList<string> hits, int count, int seed)
        {
            var (shortest, longest) = Sheet.StringHitsOf(brain);
            return EnemyStrings.Roll(hits.Select(id => _book.Find(id)!).ToList(), count, shortest, longest, Sheet.EnemyHighHits, new Dice(seed));
        }

        /// <summary>
        /// What an ordinary enemy with this brain fights with in practice: its own strings, rolled from <paramref name="seed"/>, and
        /// every move of its categories there's a button for. Null for a brain that plays the player's moves (mini boss, boss).
        /// </summary>
        public Loadout? PracticeLoadout(string brain, int seed)
        {
            var hits = Sheet.HitsOfBrain(brain);
            if (hits == null) return null;
            var strings = RollStrings(brain, hits, Sheet.StringsOf(brain), seed);
            var book = EnemyStrings.Book(_book, strings, Sheet.EnemyTell, Sheet.BorrowedDamagePct, Sheet.BorrowedReachPct, Sheet.DamagePctOf(brain),
                Sheet.EnemyClashWindow, Sheet.EnemyPerfectClash);
            var knows = Sheet.MovesOfBrain(brain) ?? Array.Empty<Category>();
            var moves = strings.Select(s => s[0]).Concat(_pool.Where(t => knows.Contains(t.Category)).Select(t => t.Id)).ToList();
            var loadout = new Loadout(book);
            for (int i = 0; i < moves.Count && i < Slots.Count; i++) loadout.Assign(Slots.All[i], book.Find(moves[i])!);
            return loadout;
        }

        private EnemyPlan PlanEnemy(int n, Door door)
        {
            var tier = n >= Sheet.Fights ? EnemyTier.Boss : door.Tier;
            bool boss = tier == EnemyTier.Boss;
            bool miniboss = tier == EnemyTier.Miniboss;
            // What its kind is like (Chan, 2026-12-24): HP, damage, poise and the categories it knows. Mini bosses and the boss as they were.
            string brain = PickBrain(tier, n);
            bool ordinary = !boss && !miniboss;
            var knows = ordinary ? Sheet.MovesOfBrain(brain) : null;
            var hits = ordinary ? Sheet.HitsOfBrain(brain) : null;
            int count = Sheet.EnemyMoves(tier, n);
            // The rolls every enemy uses, whoever it is, so who it is changes no other roll of the run.
            var waigong = n < Sheet.EnemyTigerFrom
                ? Need(Sheet.EnemyFirst)
                : Need(Sheet.EnemyWaigong[_dice.Below(Sheet.EnemyWaigong.Count)]);
            var others = _pool.Where(t => t.Category != Category.Waigong).ToList();
            Shuffle(others);
            if (knows != null || hits != null) others.RemoveAll(t => knows == null || !knows.Contains(t.Category));
            var free = Slots.All.Where(s => s != Slot.Square).ToList();
            Shuffle(free);

            // Its own attacks (Chan, 2026-12-25): enemy-only strings, rolled with dice of their own.
            var strings = new List<List<string>>();
            if (hits != null)
            {
                strings = RollStrings(brain, hits, Math.Min(count, Sheet.StringsOf(brain)), unchecked(Seed * 1000 + n));
            }
            var book = !ordinary ? _book
                : EnemyStrings.Book(_book, strings, Sheet.EnemyTell, Sheet.BorrowedDamagePct, Sheet.BorrowedReachPct, Sheet.DamagePctOf(brain),
                Sheet.EnemyClashWindow, Sheet.EnemyPerfectClash);
            var loadout = new Loadout(book);
            var moves = strings.Count > 0 ? strings.Select(s => book.Find(s[0])!).ToList() : new List<Technique> { book.Find(waigong.Id)! };
            moves.AddRange(others.Select(t => book.Find(t.Id)!));
            loadout.Assign(Slot.Square, moves[0]);
            for (int i = 1; i < count && i < moves.Count && i <= free.Count; i++) loadout.Assign(free[i - 1], moves[i]);

            int hp = boss ? Sheet.BossHp : Sheet.EnemyHp + (n - 1) * Sheet.EnemyHpStep + (miniboss ? Sheet.MinibossHpBonus : 0);
            if (ordinary) hp = Math.Max(1, hp * Sheet.HpPctOf(brain) / 100);
            // Chan's stun gauge: an enemy has no stamina; a harder tier's gauge is bigger (rare 1.5x, mini boss 2x, boss 3x).
            int stun = Sheet.StunOf(tier);
            int enemyQi = Math.Min(Sheet.EnemyQi, _rules.QiMax);
            var stats = FighterStats.Enemy(hp, hp, stun, enemyQi, Math.Min(Sheet.EnemyQiStart, enemyQi));
            int opening = miniboss ? Sheet.MinibossOpening : boss ? Sheet.BossOpening : 0;
            int stepEscape = miniboss ? Sheet.MinibossStepEscape : boss ? Sheet.BossStepEscape : 0;
            return new EnemyPlan(n, boss, miniboss, loadout, stats, brain, unchecked(Seed * 100 + n), opening, stepEscape, tier,
                boss ? Sheet.BossEscapeHits : (int?)null, boss ? Sheet.BossEscapeHitsFree : (int?)null, (ordinary ? Sheet.PoiseOfBrain(brain) : null) ?? Sheet.PoiseOf(tier, n));
        }

        /// <summary>
        /// Chamber <paramref name="n"/>'s brain: one of those its tier's row names (run.csv brain_common ...), picked by the run's seed
        /// and the chamber on dice of their own, so every other roll of the run stays as it was.
        /// </summary>
        private string PickBrain(EnemyTier tier, int n)
        {
            var brains = Sheet.BrainsOf(tier);
            return brains[new Dice(unchecked(Seed * 7919 + n * 104729 + 17)).Below(brains.Count)];
        }

        // ------------------------------------------------------------ helpers

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _dice.Below(i + 1);
                var t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }

        private Technique Need(string id) =>
            _book.Find(id) ?? throw new KeyNotFoundException($"run.csv names '{id}', but techniques.csv has no such technique");

        private void Expect(RunPhase phase)
        {
            if (Phase != phase) throw new InvalidOperationException($"the run is at {Phase}, not {phase}");
        }
    }
}
