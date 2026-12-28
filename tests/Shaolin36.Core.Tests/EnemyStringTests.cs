using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Shaolin36.Core.Runs;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>Chan, 2026-12-25: ordinary enemies throw their own simple attacks, slower, weaker and shorter than yours, in random strings.</summary>
public class EnemyStringTests
{
    private static string Text(string file) => File.ReadAllText(GameDataTests.SheetPath(file));
    private static readonly TechniqueBook Book = new(TechniqueCsv.Parse(Text("techniques.csv")).Techniques);
    private static readonly RunSheet Sheet = RunCsv.Parse(Text("run.csv")).Sheet!;
    private static readonly BrainSheet Brains = BrainCsv.Parse(Text("brains.csv")).Sheet!;
    private static readonly Rules Rules = RulesCsv.Parse(Text("rules.csv")).Rules!;
    private static readonly string[] Ordinary = { "novice", "thin", "monk", "skillful" };

    private static List<List<string>> Roll(string brain, int seed)
    {
        var (a, b) = Sheet.StringHitsOf(brain);
        return EnemyStrings.Roll(Sheet.HitsOfBrain(brain)!.Select(id => Book.Find(id)!).ToList(), Sheet.StringsOf(brain), a, b, Sheet.EnemyHighHits, new Dice(seed));
    }

    private static TechniqueBook BookOf(string brain, List<List<string>> strings) =>
        EnemyStrings.Book(Book, strings, Sheet.EnemyTell, Sheet.BorrowedDamagePct, Sheet.BorrowedReachPct, Sheet.DamagePctOf(brain), Sheet.EnemyClashWindow, Sheet.EnemyPerfectClash);

    [Fact]
    public void You_can_never_learn_an_enemy_only_move()
    {
        Assert.Equal(10, Book.All.Count(t => t.EnemyOnly));
        Assert.DoesNotContain(Book.Learnable, t => t.EnemyOnly);
    }

    [Fact]
    public void Enemy_attacks_are_slower_weaker_and_shorter_than_the_players_and_leave_an_opening()
    {
        var yours = Book.Find("luohan_quan_1")!;
        double Avg(Weight w, bool enemy) => Book.All.Where(t => t.Category == Category.Waigong && t.ReachCm > 0 && t.Weight == w && t.EnemyOnly == enemy).Average(t => t.Damage);
        foreach (var t in Book.All.Where(t => t.EnemyOnly))
        {
            Assert.True(t.StartupFrames >= Sheet.EnemyTell && t.StartupFrames >= 2 * yours.StartupFrames, t.Id);
            Assert.True(t.ReachCm < yours.ReachCm, t.Id);
            Assert.True(t.RecoveryFrames >= 28, t.Id);
            // The next hit of a string takes longer to come than the last one stuns for: every hit can be answered.
            Assert.True(t.HitstunFrames <= t.RecoveryFrames && t.HitstunFrames < Sheet.EnemyTell + t.ActiveFrames || t.Weight >= Weight.Medium, t.Id);
        }
        foreach (var w in new[] { Weight.Light, Weight.Medium, Weight.Heavy }) Assert.True(Avg(w, true) < Avg(w, false), w.ToString());
    }

    [Fact]
    public void Every_enemy_only_wind_up_has_its_own_pose()
    {
        var poses = PoseCsv.Parse(Text("poses.csv")).Sheet!;
        foreach (var t in Book.All.Where(t => t.EnemyOnly))
            foreach (var key in new[] { ".windup@60", ".windup@100", ".strike", ".recovery@35" }) Assert.NotNull(poses.Find(t.Id + key));
    }

    [Theory]
    [InlineData("novice")]
    [InlineData("thin")]
    [InlineData("monk")]
    [InlineData("skillful")]
    public void Strings_are_random_the_right_length_and_end_on_their_heaviest_hit(string brain)
    {
        var (shortest, longest) = Sheet.StringHitsOf(brain);
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var strings = Roll(brain, seed);
            seen.Add(string.Join("|", strings.Select(s => string.Join(">", s))));
            Assert.Equal(strings.SelectMany(s => s).Count(), strings.SelectMany(s => s).Distinct().Count());
            Assert.True(strings.SelectMany(s => s).Count(id => Book.Find(id)!.Height == HitHeight.High) <= 1);
            foreach (var s in strings)
            {
                Assert.InRange(s.Count, shortest, longest);
                Assert.Equal(s.Max(id => Book.Find(id)!.Weight), Book.Find(s.Last())!.Weight);
                Assert.True(s.Count(id => Book.Find(id)!.Weight == Weight.Heavy) <= 1);
            }
            Assert.Equal(strings, Roll(brain, seed)); // the same seed, the same enemy
            var book = BookOf(brain, strings);
            foreach (var s in strings)
                for (int i = 0; i < s.Count; i++)
                {
                    var t = book.Find(s[i])!;
                    Assert.Equal(i + 1 < s.Count ? s[i + 1] : "", t.Next);
                    Assert.True(t.StartupFrames >= Sheet.EnemyTell, t.Id);
                    Assert.False(t.HasCharge);
                }
        }
        Assert.True(seen.Count > 20, $"{seen.Count} different sets in 40 fights");
        Assert.True(Sheet.StringHitsOf("skillful").Shortest > Sheet.StringHitsOf("novice").Longest);
    }

    [Fact]
    public void Your_strike_has_eight_frames_to_clash_a_slow_enemy_attack_perfectly()
    {
        // Chan, 2026-12-25: even slow attacks were hard to clash perfectly (2 frames). The bosses' and your own moves stay at 2.
        var fist = Book.Find("luohan_quan_1")!;
        foreach (var brain in Ordinary)
        {
            var strings = Roll(brain, 1);
            foreach (var t in strings.SelectMany(s => s).Select(id => BookOf(brain, strings).Find(id)!))
                Assert.Equal(8, Enumerable.Range(0, t.StartupFrames).Count(f => Clash.Resolve(fist, t, f) == ClashOutcome.PerfectClash));
        }
        Assert.Equal(2, fist.PerfectClashFrames);
    }

    [Fact]
    public void Every_attack_of_an_ordinary_enemy_in_a_run_gives_the_full_tell()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var run = new Run(Sheet, Rules, Book, Book.Learnable.ToList(), seed);
            run.ChooseStarter(0);
            run.Place(Slot.Square);
            run.EnterDoor(seed % 2);
            var e = run.Enemy!;
            foreach (var move in Slots.All.Select(s => e.Loadout[s]).Where(t => t != null && t.ReachCm > 0))
                for (var t = move; t != null; t = e.Loadout.Book!.NextOf(t)) Assert.True(t.StartupFrames >= Sheet.EnemyTell, $"{e.BrainId} {t.Id}");
        }
    }

    [Theory]
    [InlineData("novice")]
    [InlineData("thin")]
    [InlineData("monk")]
    [InlineData("skillful")]
    public void In_a_fight_it_lands_its_own_hits_and_carries_its_strings_on(string brain)
    {
        var landed = new HashSet<string>();
        int second = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var strings = Roll(brain, seed);
            var book = BookOf(brain, strings);
            var loadout = new Loadout(book);
            for (int i = 0; i < strings.Count; i++) loadout.Assign(Slots.All[i], book.Find(strings[i][0])!);
            var duel = new Duel(Rules, new Loadout(Book), loadout, 0, 250, FighterStats.FromRules(Rules), FighterStats.Enemy(300, 300, 240, 100, 0));
            var b = new Brain(Brains.Find(brain)!, seed);
            var starts = strings.Select(s => s[0]).ToHashSet();
            for (int i = 0; i < 1800 && !duel.IsOver; i++)
            {
                var press = b.Think(duel, Side.Two);
                duel.Step(SlotInput.None, press.Slots, MoveInput.None, press.Move);
                if (duel.Two.State == FighterState.Active && !starts.Contains(duel.Two.Technique!.Id)) second++;
            }
            foreach (var h in duel.Hits.Where(h => h.Attacker == Side.Two)) landed.Add(h.Technique.Id);
        }
        Assert.All(landed, id => Assert.Contains(id, Sheet.HitsOfBrain(brain)!));
        Assert.True(landed.Count >= Sheet.HitsOfBrain(brain)!.Count - 1, string.Join(" ", landed));
        Assert.True(second > 0);
    }
}
