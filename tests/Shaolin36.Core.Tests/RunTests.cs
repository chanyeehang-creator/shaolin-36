using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The demo roguelike run (Chan's 20-chamber room-and-door design, docs/action list.docx), on the real sheets.</summary>
public class RunTests
{
    private static readonly Rules Rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
    private static readonly IReadOnlyList<Technique> All = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
    private static readonly TechniqueBook Book = new(All);
    private static readonly BrainSheet Brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
    private static readonly RunSheet Sheet = RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    /// <summary>Moves that go on a button: everything that isn't a later hit of a string.</summary>
    private static readonly List<Technique> Learnable = Book.Learnable.ToList();

    private static readonly DoorKind[] UpgradeRooms = { DoorKind.Strength, DoorKind.Skill, DoorKind.Mental, DoorKind.Spirit };

    private static Technique T(string id) => Book.Find(id)!;

    private static Run NewRun(int seed = 1) => new(Sheet, Rules, Book, Learnable, seed, Upgrades);

    /// <summary>A run past the start: 罗汉拳 (or the other scroll) on □, roaming chamber 0.</summary>
    private static Run Started(int seed = 1, int starter = 0)
    {
        var run = NewRun(seed);
        run.ChooseStarter(starter);
        Assert.True(run.Place(Slot.Square));
        return run;
    }

    /// <summary>Go through door <paramref name="door"/> and win the fight (the enemy is simply knocked out).</summary>
    private static Duel Win(Run run, int door = 0, int damageTaken = 0)
    {
        run.EnterDoor(door);
        var duel = run.StartFight();
        if (damageTaken > 0) duel.One.TakeHit(damageTaken, 0);
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
        return duel;
    }

    /// <summary>Take rewards (the first each time) until roaming again, putting a new move on the first empty button.</summary>
    private static void TakeRewards(Run run)
    {
        while (run.Phase == RunPhase.Reward || run.Phase == RunPhase.PlaceMove)
        {
            if (run.Phase == RunPhase.Reward) run.Choose(0);
            else run.Place(Slots.All.First(s => run.Player.IsEmpty(s)));
        }
    }

    private static int DoorOf(Run run, DoorKind kind) => run.Doors.ToList().FindIndex(d => d.Kind == kind);

    [Fact]
    public void Rare_doors_bring_the_monk_or_the_skillful_enemy()
    {
        // Chan (2026-12-24): a second medium enemy, the skillful one, with the monk's numbers for now.
        var met = new HashSet<string>();
        for (int from = 1; from <= 200; from += 10)
        {
            var (run, door) = FindDoor(DoorKind.Elixirs, from);
            var (again, sameDoor) = FindDoor(DoorKind.Elixirs, from);
            run.EnterDoor(door);
            again.EnterDoor(sameDoor);
            Assert.Equal(EnemyTier.Rare, run.Enemy!.Tier);
            Assert.Equal(run.Enemy.BrainId, again.Enemy!.BrainId); // the same seed, the same enemy
            met.Add(run.Enemy.BrainId);
        }
        Assert.Equal(new[] { "monk", "skillful" }, met.OrderBy(b => b));
    }

    [Fact]
    public void Easy_doors_bring_the_novice_or_the_thin_mob_and_the_pick_changes_no_other_roll()
    {
        // Chan (2026-12-21): a second easy enemy, the thin mob, with the novice's numbers for now. Each chamber's is one of the two.
        var met = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var run = Started(seed);
            run.EnterDoor(0);
            if (run.Enemy!.Tier is EnemyTier.Common or EnemyTier.Uncommon) met.Add(run.Enemy.BrainId);
            var again = Started(seed);
            again.EnterDoor(0);
            Assert.Equal(run.Enemy.BrainId, again.Enemy!.BrainId); // the same seed, the same enemy
        }
        Assert.Equal(new[] { "novice", "thin" }, met.OrderBy(b => b));

        // The pick has dice of its own: with the novice alone at those doors, a run is the same in everything but the brain (and its HP).
        var text = File.ReadAllText(GameDataTests.SheetPath("run.csv"))
            .Replace("brain_common,novice thin,", "brain_common,novice,").Replace("brain_uncommon,novice thin,", "brain_uncommon,novice,");
        var alone = RunCsv.Parse(text).Sheet!;
        Assert.Equal(new[] { "novice" }, alone.BrainsOf(EnemyTier.Common));
        foreach (int seed in new[] { 3, 11 })
        {
            var a = Started(seed);
            var b = new Run(alone, Rules, Book, Learnable, seed, Upgrades);
            b.ChooseStarter(0);
            Assert.True(b.Place(Slot.Square));
            for (int n = 1; n <= 6 && a.Phase == RunPhase.Roam; n++)
            {
                Assert.Equal(a.Doors.Select(d => (d.Kind, d.Tier)), b.Doors.Select(d => (d.Kind, d.Tier)));
                int door = a.Doors.Count - 1;
                a.EnterDoor(door);
                b.EnterDoor(door);
                // (Its attacks are its own kind's, so only the same brain has the same ones.)
                if (a.Enemy!.BrainId == b.Enemy!.BrainId)
                    Assert.Equal(Slots.All.Select(s => a.Enemy!.Loadout[s]?.Id), Slots.All.Select(s => b.Enemy!.Loadout[s]?.Id));
                foreach (var r in new[] { a, b })
                {
                    var duel = r.StartFight();
                    duel.Two.TakeHit(duel.Two.Hp, 0);
                    r.EndFight(duel);
                    TakeRewards(r);
                }
            }
        }
    }

    /// <summary>
    /// Try seeds until the doors into some chamber include <paramref name="kind"/> (and <paramref name="when"/> holds there);
    /// returns the run roaming in front of them.
    /// </summary>
    private static (Run run, int door) FindDoor(DoorKind kind, int fromSeed = 1, Func<Run, bool>? when = null)
    {
        for (int seed = fromSeed; seed < fromSeed + 400; seed++)
        {
            var run = Started(seed);
            while (run.Phase == RunPhase.Roam && run.Chamber + 1 < Sheet.Fights)
            {
                int i = DoorOf(run, kind);
                if (i >= 0 && (when == null || when(run))) return (run, i);
                Win(run);
                TakeRewards(run);
            }
        }
        throw new InvalidOperationException($"no {kind} door came up");
    }

    /// <summary>Play a whole run from <paramref name="run"/>, calling <paramref name="look"/> in front of each set of doors.</summary>
    private static void PlayThrough(Run run, Action<Run>? look = null, Func<Run, int>? pick = null)
    {
        while (run.Phase == RunPhase.Roam)
        {
            look?.Invoke(run);
            Win(run, pick?.Invoke(run) ?? 0);
            if (run.Phase == RunPhase.Victory) return;
            TakeRewards(run);
        }
    }

    // ---------------------------------------------------------------- the sheet

    [Fact]
    public void Run_sheet_passes_the_check()
    {
        var r = RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Empty(r.Sheet!.Check(Book, Brains));
    }

    [Fact]
    public void Chans_numbers_are_on_the_sheet()
    {
        Assert.Equal((20, 10), (Sheet.Fights, Sheet.MinibossRoom));
        Assert.Equal((100, 100, 50), (Sheet.PlayerHp, Sheet.PlayerStamina, Sheet.PlayerQi));
        Assert.Equal(0, Rules.QiStart); // Chan: Qi starts at 0/50, built in fights
        Assert.Equal((20, 20, 10), (Sheet.HpUp, Sheet.StaminaUp, Sheet.QiUp));
        Assert.Equal((50, 30, 20), (Sheet.RarityCommon, Sheet.RarityUncommon, Sheet.RarityRare));
        Assert.Equal(new[] { (1, 8), (11, 18) }, Sheet.ThreeDoorWindows);
        Assert.Equal(4, Sheet.MovesBeforeMiniboss);
        Assert.Equal(2, Sheet.TrialChoices);
        Assert.Equal(new[] { Category.Qinggong, Category.Fangshen, Category.Lianqi }, Sheet.FirstDoorsA);
        Assert.Equal(new[] { Category.Neigong, Category.Qinna, Category.Dianxue }, Sheet.FirstDoorsB);

        // Chan's enemy table: moves per floor band (chambers 1-5, 6-10, 11-15, 16-20), and the brain by rarity.
        int[] Moves(EnemyTier tier) => new[] { 1, 6, 11, 16 }.Select(n => Sheet.EnemyMoves(tier, n)).ToArray();
        Assert.Equal(new[] { 2, 3, 4, 5 }, Moves(EnemyTier.Common));
        Assert.Equal(new[] { 4, 5, 6, 7 }, Moves(EnemyTier.Uncommon));
        Assert.Equal(new[] { 4, 5, 6, 7 }, Moves(EnemyTier.Rare));
        Assert.Equal(new[] { 4, 5, 6, 7 }, Moves(EnemyTier.Miniboss));
        Assert.Equal(8, Sheet.EnemyMoves(EnemyTier.Boss, 20));
        Assert.Equal(3, Sheet.EnemyMoves(EnemyTier.Common, 10)); // the end of a band
        Assert.Equal(new[] { "novice", "novice", "monk", "master", "master" },
            new[] { EnemyTier.Common, EnemyTier.Uncommon, EnemyTier.Rare, EnemyTier.Miniboss, EnemyTier.Boss }.Select(Sheet.BrainOf));
        // Chan (2026-12-21): the novice and the thin mob are both easy enemies, met at common and uncommon doors.
        Assert.Equal(new[] { "novice", "thin" }, Sheet.BrainsOf(EnemyTier.Common));
        Assert.Equal(new[] { "novice", "thin" }, Sheet.BrainsOf(EnemyTier.Uncommon));
        // Chan (2026-12-24): the monk and the skillful enemy are both medium enemies, met at rare doors.
        Assert.Equal(new[] { "monk", "skillful" }, Sheet.BrainsOf(EnemyTier.Rare));
        Assert.Equal((80, 6, 40, 300), (Sheet.EnemyHp, Sheet.EnemyHpStep, Sheet.MinibossHpBonus, Sheet.BossHp));
        Assert.Equal((100, 0), (Sheet.EnemyQi, Sheet.EnemyQiStart));
        // Chan's stun gauge (Dec 2026): enemies have no stamina. The base is the lowest difficulty's: three whole 罗汉拳 strings
        // (20 + 10 + 10 + 40 = 80 each) empty it on the 12th hit. Medium difficulty (a rare door) takes 1.5 times as long, a mini
        // boss 2 times, the boss 3 times.
        Assert.Equal((240, 360, 480, 720), (Sheet.EnemyStun, Sheet.RareStun, Sheet.MinibossStun, Sheet.BossStun));
        Assert.Equal(new[] { 240, 240, 360, 480, 720 },
            new[] { EnemyTier.Common, EnemyTier.Uncommon, EnemyTier.Rare, EnemyTier.Miniboss, EnemyTier.Boss }.Select(Sheet.StunOf));
    }

    // ---------------------------------------------------------------- poise (Chan's 架势)

    [Fact]
    public void Only_chamber_tens_mini_boss_and_the_boss_are_heavy_on_the_sheet()
    {
        Assert.Equal(Weight.Light, Sheet.PoiseOf(EnemyTier.Common, 3));
        Assert.Equal(Weight.Light, Sheet.PoiseOf(EnemyTier.Uncommon, 3)); // 顿悟 Awakening
        Assert.Equal(Weight.Medium, Sheet.PoiseOf(EnemyTier.Rare, 3));
        Assert.Equal(Weight.Medium, Sheet.PoiseOf(EnemyTier.Miniboss, 5)); // a 试炼 Trial mini boss anywhere but chamber 10
        Assert.Equal(Weight.Medium, Sheet.PoiseOf(EnemyTier.Miniboss, 15));
        Assert.Equal(Weight.Heavy, Sheet.PoiseOf(EnemyTier.Miniboss, Sheet.MinibossRoom));
        Assert.Equal(Weight.Heavy, Sheet.PoiseOf(EnemyTier.Boss, Sheet.Fights));
    }

    [Fact]
    public void Each_fight_gives_its_enemy_the_sheets_poise_and_only_ten_and_twenty_are_heavy()
    {
        var heavyAt = new SortedSet<int>();
        bool trialElsewhere = false, rare = false;
        for (int seed = 1; seed <= 12; seed++)
        {
            var run = Started(seed);
            while (run.Phase == RunPhase.Roam)
            {
                // Through a Trial or a rare door when there is one, to meet every kind of enemy.
                int pick = run.Doors.ToList().FindIndex(d => d.Tier is EnemyTier.Miniboss or EnemyTier.Rare);
                run.EnterDoor(Math.Max(pick, 0));
                var duel = run.StartFight();
                var e = run.Enemy!;
                // An ordinary enemy's poise is its own kind's (Chan, 2026-12-24): 巨僧 holds, 修行僧 flinches like a common one.
                bool ordinary = !e.IsBoss && !e.IsMiniboss;
                Assert.Equal(ordinary ? (e.BrainId == "monk" ? Weight.Medium : Weight.Light) : Sheet.PoiseOf(e.Tier, e.Number), e.Poise);
                Assert.Equal(Rules.PoiseOf(e.Poise), duel.Two.Poise);
                Assert.Equal(Rules.PoiseOf(e.Poise), duel.Two.MaxPoise);
                Assert.Equal(0, duel.One.Poise); // you have none
                if (e.Poise == Weight.Heavy) heavyAt.Add(e.Number);
                if (e.IsMiniboss && e.Number != Sheet.MinibossRoom) trialElsewhere = true;
                if (e.Tier == EnemyTier.Rare) rare = true;
                duel.Two.TakeHit(duel.Two.Hp, 0);
                run.EndFight(duel);
                if (run.Phase == RunPhase.Victory) break;
                TakeRewards(run);
            }
        }
        Assert.Equal(new[] { Sheet.MinibossRoom, Sheet.Fights }, heavyAt);
        Assert.True(trialElsewhere, "no Trial mini boss came up outside chamber 10");
        Assert.True(rare, "no rare enemy came up");
    }

    [Fact]
    public void Every_enemy_has_a_stun_gauge_by_its_tier_and_no_stamina()
    {
        // Chan's stun gauge (Dec 2026): 100 for an enemy, 150 for a mini boss, 200 for the boss; you keep your stamina.
        bool miniboss = false, boss = false;
        for (int seed = 1; seed <= 6; seed++)
        {
            var run = Started(seed);
            while (run.Phase == RunPhase.Roam)
            {
                int pick = run.Doors.ToList().FindIndex(d => d.Tier == EnemyTier.Miniboss);
                run.EnterDoor(Math.Max(pick, 0));
                var duel = run.StartFight();
                var e = run.Enemy!;
                int want = Sheet.StunOf(e.Tier);
                Assert.Equal(want, e.Stats.MaxStun);
                Assert.Equal(want, duel.Two.MaxStunGauge);
                Assert.Equal(want, duel.Two.StunGauge);
                Assert.False(duel.Two.UsesStamina);
                Assert.True(duel.One.UsesStamina);
                Assert.False(duel.One.HasStunGauge);
                miniboss |= e.IsMiniboss;
                boss |= e.IsBoss;
                duel.Two.TakeHit(duel.Two.Hp, 0);
                run.EndFight(duel);
                if (run.Phase == RunPhase.Victory) break;
                TakeRewards(run);
            }
        }
        Assert.True(miniboss && boss, "met a mini boss and the boss");
    }

    [Fact]
    public void A_bad_sheet_is_reported()
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("run.csv"))
            .Replace("starters,luohan_quan_1 huxing_quan_1", "starters,luohan_quan_1 nope")
            .Replace("enemy_moves_rare,4 5 6 7", "enemy_moves_rare,4 5 6")
            .Replace("rarity_rare,20", "rarity_rare,30")
            .Replace("first_doors_a,qinggong", "first_doors_a,flying")
            .Replace("three_door_windows,1 8 11 18", "three_door_windows,1 9 11 18")
            .Replace("brain_rare,monk", "brain_rare,abbot")
            .Replace("poise_rare,medium", "poise_rare,huge");
        var r = RunCsv.Parse(text);
        Assert.True(r.Ok);
        var errors = r.Sheet!.Check(Book, Brains);
        Assert.Contains(errors, e => e.Contains("'nope'"));
        Assert.Contains(errors, e => e.Contains("enemy_moves_rare: one number per floor band"));
        Assert.Contains(errors, e => e.Contains("add up to 100"));
        Assert.Contains(errors, e => e.Contains("'flying' is not a category"));
        Assert.Contains(errors, e => e.Contains("whose one door leads to the mini boss"));
        Assert.Contains(errors, e => e.Contains("no brain 'abbot'"));
        Assert.Contains(errors, e => e.Contains("poise_rare: light, medium or heavy"));
        Assert.Contains(RunCsv.Parse("key,value,note\nfights,x,\n").Errors, e => e.Contains("whole number"));
        Assert.Contains(RunCsv.Parse("key,value,note\nfights,20,\n").Errors, e => e.Contains("missing key 'boss_hp'"));
    }

    // ---------------------------------------------------------------- the start and chamber 1

    [Fact]
    public void The_run_starts_with_three_外功_scrolls_then_an_empty_chamber_0()
    {
        var run = NewRun();
        Assert.Equal(RunPhase.ChooseStarter, run.Phase);
        Assert.Equal(new[] { "luohan_quan_1", "huxing_quan_1", "saotang_tui_1", "hexing_quan_1", "tongbei_quan_1" }, run.Starters.Select(t => t.Id));
        run.ChooseStarter(1);
        Assert.Equal(RunPhase.PlaceMove, run.Phase);
        Assert.True(run.Place(Slot.R2));
        Assert.Equal(T("huxing_quan_1"), run.Player[Slot.R2]);
        Assert.Equal(RunPhase.Roam, run.Phase);
        Assert.Equal(0, run.Chamber);
        Assert.Null(run.Enemy);
        // Chan: 100 HP, 100 stamina, a 50 Qi bar starting empty.
        Assert.Equal((100, 100, 100, 50, 0), (run.MaxHp, run.Hp, run.MaxStamina, run.MaxQi, run.Qi));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Chamber_1_has_a_defensive_move_door_and_another_move_door_each_naming_its_move(int seed)
    {
        var run = Started(seed);
        Assert.Equal(2, run.Doors.Count);
        Assert.All(run.Doors, d => Assert.Equal(DoorKind.LearnMove, d.Kind));
        Assert.All(run.Doors, d => Assert.False(run.Knows(d.Move!)));
        Assert.Contains(run.Doors[0].Move!.Category, new[] { Category.Qinggong, Category.Fangshen, Category.Lianqi });
        Assert.Contains(run.Doors[1].Move!.Category, new[] { Category.Neigong, Category.Qinna, Category.Dianxue });
    }

    [Fact]
    public void All_six_categories_and_both_moves_of_each_come_up_on_the_chamber_1_doors()
    {
        var categories = new HashSet<Category>();
        var moves = new HashSet<string>();
        for (int seed = 1; seed <= 100; seed++)
            foreach (var d in Started(seed).Doors)
            {
                categories.Add(d.Category!.Value);
                moves.Add(d.Move!.Id);
            }
        Assert.Equal(6, categories.Count);
        Assert.Equal(12, moves.Count);
    }

    [Fact]
    public void Chamber_1_teaches_the_move_on_its_door_against_the_same_first_enemy_either_way()
    {
        var a = Started();
        var b = Started();
        var move = b.Doors[1].Move!;
        a.EnterDoor(0);
        b.EnterDoor(1);
        Assert.Equal(1, b.Chamber);
        var e = b.Enemy!;
        Assert.Equal(Slots.All.Select(s => a.Enemy!.Loadout[s]?.Id), Slots.All.Select(s => e.Loadout[s]?.Id));
        Assert.Contains(e.Loadout[Slot.Square]!.Id, Sheet.HitsOfBrain(e.BrainId)!); // its own attacks (Chan, 2026-12-25)
        Assert.Equal(2, Slots.All.Count(s => !e.Loadout.IsEmpty(s))); // Chan's table: 2 moves on floors 1-5
        Assert.Equal(e.BrainId == "thin" ? 60 : 80, e.Stats.MaxHp); // 鼠头僧 has less HP (Chan)
        Assert.Contains(e.BrainId, new[] { "novice", "thin" });
        Assert.Equal(EnemyTier.Common, e.Tier);
        Assert.False(e.IsMiniboss);
        Assert.Equal(0, e.OpeningFrames); // only mini bosses (and the boss, at boss_opening) get the opening
        Assert.Equal(0, e.StepEscapePct); // ordinary opponents never quick-step out of your combo (Chan)

        var duel = b.StartFight();
        duel.Two.TakeHit(duel.Two.Hp, 0);
        b.EndFight(duel);
        Assert.Equal(RunPhase.Reward, b.Phase);
        var offer = Assert.Single(b.Offers);
        Assert.Equal(OfferKind.NewMove, offer.Kind);
        Assert.Equal(move, offer.Move);
        b.Choose(0);
        Assert.Equal(RunPhase.PlaceMove, b.Phase);
        Assert.False(b.Place(Slot.Square)); // taken: a move is never replaced
        Assert.True(b.Place(Slot.L1));
        Assert.Equal(move, b.Player[Slot.L1]);
        Assert.Equal(RunPhase.Roam, b.Phase);
        Assert.Equal(1, b.Chamber);
    }

    // ---------------------------------------------------------------- the doors

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(99)]
    public void Twenty_chambers_mini_boss_in_10_boss_in_20_and_three_doors_once_in_each_window(int seed)
    {
        var run = Started(seed);
        int threesEarly = 0, threesLate = 0;
        PlayThrough(run, r =>
        {
            int here = r.Chamber;
            var kinds = r.Doors.Select(d => d.Kind).ToList();
            string what = $"in chamber {here}: {string.Join(",", kinds)}";
            if (here == 0) Assert.Equal(new[] { DoorKind.LearnMove, DoorKind.LearnMove }, kinds);
            else if (here == 9) Assert.True(kinds.SequenceEqual(new[] { DoorKind.Trial }), what);
            else if (here == 19) Assert.True(kinds.SequenceEqual(new[] { DoorKind.Boss }), what);
            else
            {
                Assert.True(kinds.Count == 2 || kinds.Count == 3, what);
                Assert.Equal(kinds.Count, kinds.Distinct().Count()); // never two of a kind
                Assert.DoesNotContain(DoorKind.Boss, kinds);
                Assert.DoesNotContain(DoorKind.LearnMove, kinds);
                if (kinds.Count == 3)
                {
                    Assert.True(here is >= 1 and <= 8 or >= 11 and <= 18, what);
                    if (here <= 8) threesEarly++;
                    else threesLate++;
                }
            }
        });
        Assert.Equal(RunPhase.Victory, run.Phase);
        Assert.Equal(20, run.Chamber);
        Assert.Equal((1, 1), (threesEarly, threesLate));
    }

    [Fact]
    public void The_number_of_doors_is_known_from_the_start_of_the_fight_and_is_the_number_you_get()
    {
        // Chan: a chamber shows exactly its doors, locked through the fight; never a door that can't be gone through.
        for (int seed = 1; seed <= 120; seed++)
        {
            var run = Started(seed);
            Assert.Equal(run.Doors.Count, run.ExitDoorCount);
            while (run.Phase == RunPhase.Roam)
            {
                Assert.Equal(run.Doors.Count, run.ExitDoorCount);
                run.EnterDoor(0);
                int planned = run.ExitDoorCount;
                int here = run.Chamber;
                Assert.Equal(here >= Sheet.Fights ? 0 : here + 1 >= Sheet.Fights || here + 1 == Sheet.MinibossRoom ? 1 : planned, planned);
                var duel = run.StartFight();
                Assert.Equal(planned, run.ExitDoorCount);
                duel.Two.TakeHit(duel.Two.Hp, 0);
                run.EndFight(duel);
                if (run.Phase == RunPhase.Victory)
                {
                    Assert.Equal(0, planned);
                    Assert.Equal(0, run.ExitDoorCount);
                    break;
                }
                while (run.Phase == RunPhase.Reward || run.Phase == RunPhase.PlaceMove)
                {
                    Assert.Equal(planned, run.ExitDoorCount);
                    if (run.Phase == RunPhase.Reward) run.Choose(0);
                    else run.Place(Slots.All.First(s => run.Player.IsEmpty(s)));
                }
                Assert.True(planned == run.Doors.Count, $"seed {seed} chamber {here}: {planned} doors shown in the fight, {run.Doors.Count} after it");
            }
        }
    }

    [Fact]
    public void The_three_doors_come_up_by_chance_and_always_by_chambers_8_and_18()
    {
        var early = new HashSet<int>();
        var late = new HashSet<int>();
        for (int seed = 1; seed <= 60; seed++)
            PlayThrough(Started(seed), r =>
            {
                if (r.Doors.Count == 3) (r.Chamber <= 8 ? early : late).Add(r.Chamber);
            });
        Assert.Contains(8, early);
        Assert.Contains(18, late);
        Assert.True(early.Count >= 4, string.Join(",", early)); // spread over the window, not always the last
        Assert.True(late.Count >= 4, string.Join(",", late));
    }

    [Fact]
    public void The_same_set_of_doors_never_comes_up_twice_running_unless_no_other_set_can_be_made()
    {
        var rolled = new[] { DoorKind.Medicine, DoorKind.Strength, DoorKind.Skill, DoorKind.Mental, DoorKind.Spirit, DoorKind.Trial,
            DoorKind.SecretScroll, DoorKind.Elixirs };
        int repeats = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            List<DoorKind>? last = null;
            PlayThrough(Started(seed), r =>
            {
                var kinds = r.Doors.Select(d => d.Kind).OrderBy(k => k).ToList();
                if (last != null && kinds.SequenceEqual(last))
                {
                    int open = rolled.Count(k => r.IsOpen(k, r.Chamber + 1));
                    Assert.True(open <= kinds.Count, $"seed {seed}, chamber {r.Chamber}: {string.Join(",", kinds)} again with {open} kinds open");
                    repeats++;
                }
                last = kinds;
            });
        }
        Assert.True(repeats < 60, $"{repeats} repeats in 60 runs");
    }

    [Fact]
    public void Rarities_come_up_about_50_30_20()
    {
        int common = 0, uncommon = 0, rare = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var run = Started(seed);
            Win(run);
            TakeRewards(run);
            foreach (var d in run.Doors) // the doors into chamber 2: plenty still to learn
            {
                if (d.Rarity == Rarity.Common) common++;
                else if (d.Rarity == Rarity.Uncommon) uncommon++;
                else if (d.Rarity == Rarity.Rare) rare++;
            }
        }
        int all = common + uncommon + rare;
        // Two doors of one kind are rolled again, so the split leans away from the rarities with few kinds; roughly right is enough.
        Assert.InRange(common * 100 / all, 38, 65);
        Assert.InRange(uncommon * 100 / all, 15, 35);
        Assert.InRange(rare * 100 / all, 13, 33);
    }

    [Fact]
    public void A_power_up_room_comes_up_only_with_a_move_of_its_categories_that_can_go_up()
    {
        var seen = new HashSet<DoorKind>();
        for (int seed = 1; seed <= 60; seed++)
            PlayThrough(Started(seed), r =>
            {
                foreach (var d in r.Doors.Where(d => UpgradeRooms.Contains(d.Kind)))
                {
                    seen.Add(d.Kind);
                    Assert.Contains(r.Learnt, t => d.UpgradeCategories.Contains(t.Category) && r.CanUpgrade(t));
                }
            });
        Assert.Equal(UpgradeRooms.Length, seen.Count);
    }

    [Fact]
    public void You_know_at_most_4_moves_before_chamber_10_so_its_mini_boss_teaches_at_most_the_5th()
    {
        int capped = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var run = Started(seed);
            // Always go for a new move: through a Trial or Secret Scroll door when there is one (its first reward is the move).
            while (run.Chamber + 1 < Sheet.MinibossRoom)
            {
                bool full = run.Learnt.Count() >= Sheet.MovesBeforeMiniboss;
                if (full)
                {
                    Assert.DoesNotContain(run.Doors, d => d.Kind == DoorKind.Trial);
                    // A Secret Scroll can still come up to level a move, but it teaches none.
                    if (run.Doors.Any(d => d.Kind == DoorKind.SecretScroll)) Assert.Contains(run.Learnt, run.CanUpgrade);
                }
                int pick = run.Doors.ToList().FindIndex(d => d.Kind is DoorKind.Trial or DoorKind.SecretScroll);
                Win(run, Math.Max(0, pick));
                if (full) Assert.DoesNotContain(run.Offers, o => o.Kind == OfferKind.NewMove);
                TakeRewards(run);
            }
            Assert.InRange(run.Learnt.Count(), 2, 4);
            if (run.Learnt.Count() == 4) capped++;
            Assert.Equal(DoorKind.Trial, Assert.Single(run.Doors).Kind);
            Win(run);
            Assert.All(run.Offers, o => Assert.Equal(OfferKind.NewMove, o.Kind));
            Assert.Equal(2, run.Offers.Count);
            TakeRewards(run);
            Assert.InRange(run.Learnt.Count(), 3, 5);
        }
        Assert.True(capped > 10, $"only {capped} runs reached the cap");
    }

    [Fact]
    public void With_all_8_buttons_full_no_door_teaches_a_move_and_chamber_10_gives_nothing()
    {
        for (int seed = 1; seed <= 20; seed++)
        {
            var run = Started(seed);
            foreach (var (slot, id) in new[] { (Slot.Triangle, "tiesha_zhang"), (Slot.Circle, "fengxue"), (Slot.Cross, "qinggong_dash"),
                         (Slot.L1, "timed_parry"), (Slot.L2, "shihou_gong"), (Slot.R1, "xianliao_shu"), (Slot.R2, "qinna_shou") })
                run.Player.Assign(slot, T(id));
            Win(run); // chamber 1: its move has no button to go on
            Assert.Equal(RunPhase.Roam, run.Phase);
            PlayThrough(run, r =>
            {
                if (r.Chamber == 9) return;
                Assert.DoesNotContain(r.Doors, d => d.Kind == DoorKind.Trial);
                if (r.Doors.Any(d => d.Kind == DoorKind.SecretScroll)) Assert.Contains(r.Learnt, r.CanUpgrade);
            }, r =>
            {
                // Go through a Secret Scroll when there is one: it offers no move, only a level.
                int i = r.Doors.ToList().FindIndex(d => d.Kind == DoorKind.SecretScroll);
                return Math.Max(0, i);
            });
            Assert.Equal(RunPhase.Victory, run.Phase);
        }
    }

    // ---------------------------------------------------------------- the rewards

    [Fact]
    public void Medicine_raises_one_of_max_hp_stamina_or_qi_and_heals_fully()
    {
        var (run, i) = FindDoor(DoorKind.Medicine);
        Assert.Equal(EnemyTier.Common, run.Doors[i].Tier);
        int maxHp = run.MaxHp, maxQi = run.MaxQi;
        Win(run, i, damageTaken: 30);
        Assert.Equal(run.MaxHp, run.Hp);
        Assert.Equal(30, run.LastHeal);
        Assert.Equal(3, run.Offers.Count);
        Assert.All(run.Offers, o => Assert.Equal(OfferKind.Stats, o.Kind));
        Assert.Equal(new[] { (20, 0, 0), (0, 20, 0), (0, 0, 10) }, run.Offers.Select(o => (o.Hp, o.Stamina, o.Qi)));
        run.Choose(0);
        Assert.Equal(maxHp + 20, run.MaxHp);
        Assert.Equal(run.MaxHp, run.Hp); // HP rises with max
        Assert.Equal(maxQi, run.MaxQi);
        Assert.Equal(RunPhase.Roam, run.Phase);
    }

    [Fact]
    public void Max_hp_stamina_and_qi_have_no_cap()
    {
        int best = 0;
        for (int seed = 1; seed <= 30; seed++)
        {
            var run = Started(seed);
            int hpUps = 0;
            // Take every Medicine door there is, and its max HP each time (an Elixirs door taken instead gives max HP first too).
            PlayThrough(run, pick: r =>
            {
                int i = Math.Max(0, DoorOf(r, DoorKind.Medicine));
                if (r.Doors[i].Kind is DoorKind.Medicine or DoorKind.Elixirs) hpUps++;
                return i;
            });
            Assert.Equal(Sheet.PlayerHp + hpUps * Sheet.HpUp, run.MaxHp);
            best = Math.Max(best, run.MaxHp);
        }
        Assert.True(best > 200, $"best max HP {best}");
    }

    [Theory]
    [InlineData(DoorKind.Strength)]
    [InlineData(DoorKind.Skill)]
    [InlineData(DoorKind.Mental)]
    [InlineData(DoorKind.Spirit)]
    public void An_upgrade_room_offers_A_or_B_of_the_next_level_of_one_random_move_of_its_categories(DoorKind kind)
    {
        var (run, i) = FindDoor(kind);
        var categories = run.Doors[i].UpgradeCategories;
        Win(run, i);
        Assert.Equal(RunPhase.Reward, run.Phase);
        Assert.All(run.Offers, o => Assert.Equal(OfferKind.Upgrade, o.Kind));
        var move = run.Offers[0].Move!;
        Assert.All(run.Offers, o => Assert.Equal(move, o.Move)); // one move: its next level's two options
        Assert.Contains(move.Category, categories);
        Assert.True(run.Knows(move));
        int before = run.Player.LevelOf(move);
        Assert.Equal(new[] { 'A', 'B' }, run.Offers.Select(o => o.Option!.Option));
        Assert.All(run.Offers, o => Assert.Equal(before + 1, o.Option!.Level));
        Assert.All(run.Offers, o => Assert.Equal(move.Id, o.Option!.MoveId));
        var b = run.Offers[1].Option!;
        run.Choose(1);
        Assert.Equal(before + 1, run.Player.LevelOf(move));
        Assert.Same(b, run.Player.PicksOf(move)[^1]);
        Assert.Equal(RunPhase.Roam, run.Phase);
    }

    [Fact]
    public void The_trial_is_a_mini_boss_who_teaches_one_of_two_new_moves()
    {
        var (run, i) = FindDoor(DoorKind.Trial);
        int next = run.Chamber + 1;
        run.EnterDoor(i);
        var e = run.Enemy!;
        Assert.True(e.IsMiniboss);
        Assert.Equal(EnemyTier.Miniboss, e.Tier);
        Assert.Equal(80 + 6 * (next - 1) + 40, e.Stats.MaxHp);
        Assert.Equal("master", e.BrainId);
        Assert.Equal(Sheet.EnemyMoves(EnemyTier.Miniboss, next), Slots.All.Count(s => !e.Loadout.IsEmpty(s)));
        // Chan: an opening after each of its attacks; caught doing nothing it sometimes gets out of your combo.
        Assert.Equal(30, e.OpeningFrames);
        Assert.Equal(30, e.StepEscapePct);
        // Chan: no step-in pause, and the big floor.
        Assert.False(e.PausesOnStepIn);
        var duel = run.StartFight();
        Assert.Equal(Rules.BossArenaWidth, duel.ArenaWidthCm);
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
        Assert.Equal(2, run.Offers.Count);
        Assert.All(run.Offers, o => Assert.Equal(OfferKind.NewMove, o.Kind));
        Assert.All(run.Offers, o => Assert.False(run.Knows(o.Move!)));
        Assert.NotEqual(run.Offers[0].Move, run.Offers[1].Move);
    }

    [Fact]
    public void The_secret_scroll_teaches_a_new_move_or_levels_up_a_move_of_your_choice()
    {
        var (run, i) = FindDoor(DoorKind.SecretScroll, when: r => r.NewMoveOpen(r.Chamber + 1));
        run.EnterDoor(i);
        Assert.Equal(EnemyTier.Rare, run.Enemy!.Tier);
        Assert.Contains(run.Enemy.BrainId, Sheet.BrainsOf(EnemyTier.Rare)); // Chan: a normal enemy with a better brain
        Assert.False(run.Enemy.IsMiniboss);
        var duel = run.StartFight();
        Assert.Equal(Rules.ArenaWidth, duel.ArenaWidthCm);
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
        Assert.Equal(new[] { OfferKind.NewMove, OfferKind.ChooseUpgrade }, run.Offers.Select(o => o.Kind));
        Assert.False(run.Knows(run.Offers[0].Move!));

        run.Choose(1);
        Assert.Equal(RunPhase.Reward, run.Phase);
        Assert.All(run.Offers, o => Assert.Equal(OfferKind.PickMove, o.Kind));
        // Every move you know that can level up is on the list, once.
        Assert.Equal(run.Learnt.Where(run.CanUpgrade).ToHashSet(), run.Offers.Select(o => o.Move!).ToHashSet());
        Assert.Equal(run.Offers.Count, run.Offers.Select(o => o.Move!).Distinct().Count());
        var move = run.Offers[^1].Move!;
        int before = run.Player.LevelOf(move);

        // Then that move's next level: A or B.
        run.Choose(run.Offers.Count - 1);
        Assert.Equal(RunPhase.Reward, run.Phase);
        Assert.Equal(new[] { 'A', 'B' }, run.Offers.Select(o => o.Option!.Option));
        Assert.All(run.Offers, o => Assert.Equal(move, o.Move));
        run.Choose(0);
        Assert.Equal(before + 1, run.Player.LevelOf(move));
        Assert.Equal(RunPhase.Roam, run.Phase);
    }

    [Fact]
    public void A_secret_scroll_with_no_move_to_learn_only_offers_a_level()
    {
        var (run, i) = FindDoor(DoorKind.SecretScroll, when: r => !r.NewMoveOpen(r.Chamber + 1));
        Assert.Contains(run.Learnt, run.CanUpgrade);
        Win(run, i);
        Assert.Equal(OfferKind.ChooseUpgrade, Assert.Single(run.Offers).Kind);
    }

    [Fact]
    public void Elixirs_raise_two_of_max_hp_stamina_and_qi_and_heal_fully()
    {
        var (run, i) = FindDoor(DoorKind.Elixirs);
        run.EnterDoor(i);
        Assert.Equal(EnemyTier.Rare, run.Enemy!.Tier);
        Assert.Contains(run.Enemy.BrainId, Sheet.BrainsOf(EnemyTier.Rare));
        var duel = run.StartFight();
        duel.One.TakeHit(25, 0);
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
        Assert.Equal(run.MaxHp, run.Hp);
        Assert.Equal(RunPhase.Reward, run.Phase);
        Assert.Equal(new[] { (20, 20, 0), (0, 20, 10), (20, 0, 10) }, run.Offers.Select(o => (o.Hp, o.Stamina, o.Qi)));
        int stamina = run.MaxStamina, qi = run.MaxQi;
        run.Choose(1);
        Assert.Equal((stamina + 20, qi + 10), (run.MaxStamina, run.MaxQi));
        Assert.Equal(RunPhase.Roam, run.Phase);
    }

    [Fact]
    public void No_heal_after_a_win_and_qi_carries_over()
    {
        var run = Started();
        run.EnterDoor(0);
        var duel = run.StartFight();
        duel.One.TakeHit(70, 0);
        duel.One.GainQi(33);
        duel.Two.TakeHit(duel.Two.Hp, 0);
        run.EndFight(duel);
        Assert.Equal(30, run.Hp);
        Assert.Equal(0, run.LastHeal);
        Assert.Equal(33, run.Qi);
        TakeRewards(run);

        // The next duel starts with what was carried over, stamina full.
        run.EnterDoor(0);
        var next = run.StartFight();
        Assert.Equal(30, next.One.Hp);
        Assert.Equal(33, next.One.Qi);
        Assert.Equal(run.MaxStamina, next.One.Stamina);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Each_enemy_follows_chans_table_and_the_boss_has_8_moves_and_300_hp(int seed)
    {
        var run = Started(seed);
        var tiers = new HashSet<EnemyTier>();
        // Take the last door each time, so the rarer doors (shuffled in) come up too.
        while (run.Phase == RunPhase.Roam)
        {
            int n = run.Chamber + 1;
            int door = run.Doors.Count - 1;
            var tier = run.Doors[door].Tier;
            run.EnterDoor(door);
            var e = run.Enemy!;
            Assert.Equal(n, e.Number);
            Assert.Equal(tier, e.Tier);
            tiers.Add(tier);
            var moves = Slots.All.Where(s => !e.Loadout.IsEmpty(s)).Select(s => e.Loadout[s]!).ToList();
            bool ordinary = tier != EnemyTier.Boss && tier != EnemyTier.Miniboss;
            // An ordinary enemy knows only its own kinds of moves (Chan, 2026-12-24; none has 轻功), so it may know fewer.
            var kinds = ordinary ? Sheet.MovesOfBrain(e.BrainId) ?? Array.Empty<Category>() : null;
            int most = kinds == null ? 8 : Math.Min(Sheet.EnemyMoves(tier, n), Sheet.StringsOf(e.BrainId)) + Learnable.Count(m => m.Category != Category.Waigong && kinds.Contains(m.Category));
            Assert.Equal(Math.Min(Sheet.EnemyMoves(tier, n), most), moves.Count);
            if (ordinary) Assert.All(moves, m => Assert.True(m.Category == Category.Waigong || kinds!.Contains(m.Category), m.Id));
            if (ordinary) Assert.DoesNotContain(moves, m => m.Category == Category.Qinggong);
            if (!ordinary) Assert.Single(moves, m => m.Category == Category.Waigong);
            else Assert.All(moves.Where(m => m.Category == Category.Waigong), m => Assert.Contains(m.Id, Sheet.HitsOfBrain(e.BrainId)!));
            if (!ordinary) Assert.DoesNotContain(moves, m => m.EnemyOnly);
            bool boss = n == 20, miniboss = tier == EnemyTier.Miniboss;
            Assert.Equal(boss, e.IsBoss);
            Assert.Equal(boss ? 300 : miniboss ? 80 + 6 * (n - 1) + 40 : (80 + 6 * (n - 1)) * Sheet.HpPctOf(e.BrainId) / 100, e.Stats.MaxHp);
            Assert.Contains(e.BrainId, Sheet.BrainsOf(tier));
            if (n == 10) Assert.Equal((EnemyTier.Miniboss, 5), (tier, moves.Count));
            if (boss) Assert.Equal((EnemyTier.Boss, 8, "master"), (tier, moves.Count, e.BrainId));
            Assert.Equal(boss ? Sheet.BossStepEscape : miniboss ? Sheet.MinibossStepEscape : 0, e.StepEscapePct);
            // Chan: the boss gets out of a long combo sooner than its brain row; everyone else uses the row's escape_hits.
            Assert.Equal(boss ? Sheet.BossEscapeHits : (int?)null, e.EscapeHits);
            Assert.Equal(boss ? Sheet.BossEscapeHitsFree : (int?)null, e.EscapeHitsFree);
            // Chan: every chamber's enemy pauses when you step in, on the smaller floor; a mini boss and the boss don't, on the big one.
            Assert.Equal(!boss && !miniboss, e.PausesOnStepIn);
            var duel = run.StartFight();
            Assert.Equal(boss || miniboss ? Rules.BossArenaWidth : Rules.ArenaWidth, duel.ArenaWidthCm);
            duel.Two.TakeHit(duel.Two.Hp, 0);
            run.EndFight(duel);
            if (run.Phase == RunPhase.Victory) break;
            TakeRewards(run);
        }
        Assert.Equal(RunPhase.Victory, run.Phase);
        Assert.Contains(EnemyTier.Common, tiers);
        Assert.Contains(EnemyTier.Miniboss, tiers);
        Assert.Contains(EnemyTier.Boss, tiers);
    }

    // ---------------------------------------------------------------- skill levels in the run

    [Fact]
    public void A_move_levels_up_one_level_at_a_time_and_only_when_both_options_are_built()
    {
        // A made-up sheet (the game's grows as the phases are built): 狮吼功's Lv1 has only one option built, 瞬身术's Lv2 too.
        var half = UpgradeCsv.Parse("move,level,option,text,effects\n" +
            "shihou_gong,1,A,x,\nshihou_gong,1,B,x,reach_pct=150\n" +
            "qinggong_dash,1,A,x,stamina_pct=67\nqinggong_dash,1,B,x,dash_pct=130\n" +
            "qinggong_dash,2,A,x,\nqinggong_dash,2,B,x,just_dodge_qi=10\n" +
            "luohan_quan_1,1,A,x,armor@luohan_quan_1=1\nluohan_quan_1,1,B,x,unblockable@luohan_quan_1=1\n").Sheet!;
        var run = new Run(Sheet, Rules, Book, Learnable, 1, half);
        run.ChooseStarter(0);
        Assert.True(run.Place(Slot.Square)); // 罗汉拳 on □
        Assert.True(run.CanUpgrade(T("luohan_quan_1")));
        var roar = T("shihou_gong");
        run.Player.Assign(Slot.Triangle, roar);
        Assert.False(half.IsReady(roar.Id, 1));
        Assert.False(run.CanUpgrade(roar));

        var dash = T("qinggong_dash");
        run.Player.Assign(Slot.Cross, dash);
        Assert.True(run.CanUpgrade(dash));
        run.Player.AddPick(dash, half.At(dash.Id, 1)[1]);
        Assert.Equal(1, run.Player.LevelOf(dash));
        // Its Lv2 is half built, so it stops at Lv1.
        Assert.False(run.CanUpgrade(dash));

        // 罗汉拳 has only a Lv1 on this sheet: once taken, no more.
        run.Player.AddPick(T("luohan_quan_1"), half.At("luohan_quan_1", 1)[0]);
        Assert.False(run.CanUpgrade(T("luohan_quan_1")));
    }

    [Fact]
    public void A_new_run_starts_with_no_levels()
    {
        var run = Started();
        var dash = T("qinggong_dash");
        run.Player.Assign(Slot.Cross, dash);
        run.Player.AddPick(dash, Upgrades.At(dash.Id, 1)[0]);
        run.Restart();
        run.ChooseStarter(0);
        run.Place(Slot.Square);
        run.Player.Assign(Slot.Cross, dash);
        Assert.Equal(0, run.Player.LevelOf(dash));
        Assert.Same(dash, run.Player.Effective(dash));
    }

    [Fact]
    public void With_no_move_able_to_level_and_every_button_full_only_medicine_and_elixirs_come_up()
    {
        var run = Started();
        // Fill the other buttons, then take every level each move can take (to Lv3, or up to a level that isn't built yet).
        foreach (var (slot, id) in new[] { (Slot.Triangle, "tiesha_zhang"), (Slot.Circle, "fengxue"), (Slot.Cross, "qinggong_dash"),
                     (Slot.L1, "timed_parry"), (Slot.L2, "shihou_gong"), (Slot.R1, "xianliao_shu"), (Slot.R2, "qinna_shou") })
            run.Player.Assign(slot, T(id));
        foreach (var t in run.Learnt.ToList())
        {
            while (run.CanUpgrade(t)) run.Player.AddPick(t, Upgrades.At(t.Id, run.Player.LevelOf(t) + 1)[0]);
            Assert.False(run.CanUpgrade(t));
        }
        Assert.Equal(4, run.Player.LevelOf(T("luohan_quan_1"))); // Chan's 罗汉拳 rework: four levels
        Win(run);
        Assert.Equal(RunPhase.Roam, run.Phase);
        PlayThrough(run, r =>
        {
            if (r.Chamber == 9 || r.Chamber == 19) return;
            Assert.All(r.Doors, d => Assert.Contains(d.Kind, new[] { DoorKind.Medicine, DoorKind.Elixirs }));
        });
        Assert.Equal(RunPhase.Victory, run.Phase);
    }

    // ---------------------------------------------------------------- losing, seeds, order

    [Fact]
    public void Losing_anywhere_restarts_the_run_from_scratch()
    {
        var run = Started();
        Win(run);
        TakeRewards(run);
        run.EnterDoor(0);
        var duel = run.StartFight();
        duel.One.TakeHit(duel.One.Hp, 0);
        run.EndFight(duel);
        Assert.Equal(RunPhase.Defeat, run.Phase);

        run.Restart();
        Assert.Equal(RunPhase.ChooseStarter, run.Phase);
        Assert.Equal(2, run.Attempt);
        Assert.Equal(0, run.Chamber);
        Assert.Empty(run.Learnt);
        Assert.Equal((100, 100, 100, 50, 0), (run.MaxHp, run.Hp, run.MaxStamina, run.MaxQi, run.Qi));
    }

    [Fact]
    public void The_same_seed_and_choices_give_the_same_run()
    {
        string Trace(int seed)
        {
            var run = Started(seed);
            var sb = new System.Text.StringBuilder();
            while (run.Phase == RunPhase.Roam)
            {
                sb.Append(string.Join(",", run.Doors.Select(d => $"{d.Kind}:{d.Move?.Id}"))).Append('|');
                Win(run);
                if (run.Phase == RunPhase.Victory) break;
                sb.Append(string.Join(",", run.Offers.Select(o => $"{o.Kind}:{o.Move?.Id}:{o.Option?.Label}:{o.Hp}:{o.Stamina}:{o.Qi}"))).Append('\n');
                TakeRewards(run);
            }
            return sb.ToString();
        }
        Assert.Equal(Trace(5), Trace(5));
        Assert.NotEqual(Trace(5), Trace(6));
    }

    [Fact]
    public void Steps_out_of_order_throw()
    {
        var run = NewRun();
        Assert.Throws<InvalidOperationException>(() => run.StartFight());
        Assert.Throws<InvalidOperationException>(() => run.EnterDoor(0));
        Assert.Throws<InvalidOperationException>(() => run.Choose(0));
        run.ChooseStarter(0);
        Assert.Throws<InvalidOperationException>(() => run.ChooseStarter(0));
    }
}
