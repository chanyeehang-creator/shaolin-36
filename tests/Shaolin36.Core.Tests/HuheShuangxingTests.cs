using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// 虎鹤双形 (Chan 2026-12-23): the finisher 虎形拳 and 鹤形拳 share. Any hit of one straight into the other's button skips to it, whatever
/// number the string is at; another move between them breaks it. One press, three medium hits, no way out until late in the last recovery. Played on
/// the real sheets.
/// </summary>
public class HuheShuangxingTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly UpgradeSheet Upgrades = UpgradeCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("upgrades.csv"))).Sheet!;

    private const Slot Tiger = Slot.Square, Crane = Slot.Triangle, Sweep = Slot.Circle, Fist = Slot.R1, Dash = Slot.Cross;
    private static readonly string[] Three = { "huhe_shuangxing_1", "huhe_shuangxing_2", "huhe_shuangxing_3" };
    private static Technique T(string id) => Book.Find(id)!;

    private static Loadout Kit(string tigerPicks = "")
    {
        var l = new Loadout(Book);
        l.Assign(Tiger, T("huxing_quan_1"));
        l.Assign(Crane, T("hexing_quan_1"));
        l.Assign(Sweep, T("saotang_tui_1"));
        l.Assign(Fist, T("luohan_quan_1"));
        l.Assign(Dash, T("qinggong_dash"));
        for (int i = 0; i < tigerPicks.Length; i++) l.AddPick(T("huxing_quan_1"), Upgrades.At("huxing_quan_1", i + 1)[tigerPicks[i] - 'A']);
        return l;
    }

    private static Duel Fight(Loadout? you = null, int apart = 110)
    {
        var d = new Duel(Rules, you ?? Kit(), new Loadout(Book), 0, apart, FighterStats.FromRules(Rules), FighterStats.Enemy(1000, 1000, 1000, 100, 0));
        d.FavourOne(false);
        return d;
    }

    /// <summary>
    /// Presses each slot in turn, the next as soon as it can chain (or, from the crane's ready stance, unleash), then
    /// <paramref name="after"/> every tick; returns the techniques started and the hits you landed.
    /// </summary>
    private static (List<string> started, List<HitEvent> hits) Play(Duel d, SlotInput after, params Slot[] presses)
    {
        var started = new List<string>();
        var hits = new List<HitEvent>();
        int next = 0;
        Technique? pressedIn = null;
        for (int i = 0; i < 500; i++)
        {
            bool press = next < presses.Length && (next == 0 || (d.One.InChainWindow || d.One.IsHoldingReady) && d.One.Technique != pressedIn);
            if (press) pressedIn = d.One.Technique;
            var input = press ? SlotInput.Press(presses[next++]) : next == presses.Length ? after : SlotInput.None;
            hits.AddRange(d.Step(input, SlotInput.None).Where(h => h.Attacker == Side.One));
            var id = d.One.Technique?.Id;
            if (id != null && (started.Count == 0 || started[^1] != id)) started.Add(id);
            if (next == presses.Length && i > 2 && !d.One.State.IsInMove()) break;
        }
        return (started, hits);
    }

    private static List<string> Started(params Slot[] presses) => Play(Fight(), SlotInput.None, presses).started;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void From_any_hit_of_the_tiger_the_crane_button_skips_to_the_finisher(int hits)
    {
        var started = Started(Enumerable.Repeat(Tiger, hits).Append(Crane).ToArray());
        Assert.Equal(Enumerable.Range(1, hits).Select(n => $"huxing_quan_{n}").Concat(Three), started);
    }

    [Theory]
    [InlineData("AAAA")]
    [InlineData("BBBB")]
    public void From_the_tigers_4th_hit_too(string picks)
    {
        var d = Fight(Kit(picks));
        var started = Play(d, SlotInput.None, Tiger, Tiger, Tiger, Tiger, Crane).started;
        Assert.Contains(started, id => id.StartsWith("huxing_quan_4"));
        Assert.Equal(Three, started.TakeLast(3));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void From_any_hit_of_the_crane_the_tiger_button_skips_to_the_finisher(int hits)
    {
        // The stance and the kick are one move: two presses for the first hit.
        var started = Started(Enumerable.Repeat(Crane, hits + 1).Append(Tiger).ToArray());
        Assert.Equal(Enumerable.Range(1, hits + 1).Select(n => $"hexing_quan_{n}").Concat(Three), started);
    }

    [Fact]
    public void The_cranes_ready_stance_chains_into_nothing_before_its_kick()
    {
        var d = Fight();
        d.Step(SlotInput.Press(Crane), SlotInput.None);
        for (int i = 0; i < 60; i++)
        {
            d.Step(i % 4 == 0 ? SlotInput.Press(Tiger) : SlotInput.None, SlotInput.None);
            Assert.Equal("hexing_quan_1", d.One.Technique?.Id);
        }
    }

    [Fact]
    public void A_move_in_between_breaks_the_link_and_a_move_before_does_not()
    {
        var broken = Started(Tiger, Sweep, Crane);
        Assert.Equal(new[] { "huxing_quan_1", "saotang_tui_2", "hexing_quan_4" }, broken);
        var linked = Started(Fist, Tiger, Crane);
        Assert.Equal(new[] { "luohan_quan_1", "huxing_quan_2" }.Concat(Three), linked);
    }

    [Fact]
    public void Other_pairs_chain_by_number_as_before_and_an_opponent_never_links_it()
    {
        Assert.Equal(new[] { "huxing_quan_1", "luohan_quan_2" }, Started(Tiger, Fist));
        Assert.Equal(new[] { "luohan_quan_1", "hexing_quan_3" }, Started(Fist, Crane));
        var d = Fight();
        d.One.MixesMoves = false;
        Assert.Equal(new[] { "huxing_quan_1", "hexing_quan_3" }, Play(d, SlotInput.None, Tiger, Crane).started);
        Assert.False(d.Two.MixesMoves);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    [InlineData(false, 3)]
    public void All_three_hits_connect_as_one_combo_and_the_last_sends_them_far(bool tigerFirst, int hits)
    {
        var presses = tigerFirst ? Enumerable.Repeat(Tiger, hits).Append(Crane) : Enumerable.Repeat(Crane, hits + 1).Append(Tiger);
        var d = Fight();
        int apart = 0;
        var landed = Play(d, SlotInput.None, presses.ToArray()).hits;
        for (int i = 0; i < 40; i++) d.Step(SlotInput.None, SlotInput.None);
        apart = d.DistanceCm;
        var mine = landed.Where(h => h.Technique.Id.StartsWith("huhe") && !h.Wall).ToList();
        Assert.True(Three.SequenceEqual(mine.Select(h => h.Technique.Id)), string.Join(" ", mine.Select(h => $"{h.Technique.Id}:{h.Tick}:{h.Damage}:{h.HitstunFrames}")));
        Assert.All(mine, h => Assert.Equal(Weight.Medium, h.Technique.Weight));
        // Far, or into the wall (the usual slam).
        Assert.True(apart >= 280 || landed.Any(h => h.Wall), $"only {apart} cm apart after the double palm");
    }

    [Fact]
    public void A_quick_step_or_qinggong_cuts_only_the_end_of_the_last_recovery()
    {
        foreach (bool step in new[] { true, false })
        {
            var d = Fight();
            int frames = 0, whole = Three.Sum(id => T(id).TotalFrames) - T(Three[0]).RecoveryFrames - T(Three[1]).RecoveryFrames;
            bool inIt = false;
            int next = 0;
            for (int i = 0; i < 400; i++)
            {
                bool mix = d.One.Technique?.Id.StartsWith("huhe") == true;
                if (inIt && !mix) break;
                inIt |= mix;
                if (mix) frames++;
                var press = !mix && next < 2 && (next == 0 || d.One.InChainWindow) ? SlotInput.Press(next++ == 0 ? Tiger : Crane)
                    : mix && !step && i % 3 == 0 ? SlotInput.Press(Dash) : SlotInput.None;
                d.Step(press, SlotInput.None, mix && step && i % 3 == 0 ? new MoveInput(0, 0, StepDirection.Back) : MoveInput.None, MoveInput.None);
            }
            int early = whole - frames;
            // 70% of the last recovery (32 frames) must pass: 23 frames after the hit, up to 9 before the end.
            Assert.True(early is >= 5 and <= 9, $"cut after {frames} of {whole} frames ({(step ? "quick step" : "轻功")})");
        }
    }

    [Fact]
    public void It_costs_a_lot_pays_a_lot_of_Qi_and_damage_and_stuns_little()
    {
        var three = Three.Select(T).ToList();
        Assert.True(three[0].StaminaCost > Book.All.Where(t => t.Category == Category.Waigong && !t.Id.StartsWith("huhe")).Max(t => t.StaminaCost));
        Assert.Equal(0, three[1].StaminaCost + three[2].StaminaCost);   // paid at once: running dry can't cut it short
        // (Chan, 2026-12-28: 8 + 8 + 10, still the most of the finishers.)
        Assert.True(three.Sum(t => t.Damage) > Book.All.Where(t => t.Category == Category.Waigong && !t.Id.StartsWith("huhe")).Max(t => t.Damage));
        Assert.True(three.Sum(t => t.StunOnSheet) <= 40);

        var d = Fight();
        int before = 0;
        d.Step(SlotInput.Press(Tiger), SlotInput.None);
        for (int i = 0; i < 200 && d.One.Technique?.Id != Three[0]; i++)
        {
            before = d.One.Qi;
            d.Step(d.One.InChainWindow ? SlotInput.Press(Crane) : SlotInput.None, SlotInput.None);
        }
        for (int i = 0; i < 150; i++) d.Step(SlotInput.None, SlotInput.None);
        Assert.Equal(3 * (Rules.QiPerHit * 3 / 2), d.One.Qi - before);
    }

    [Fact]
    public void The_finisher_is_never_on_a_button_or_offered()
    {
        Assert.DoesNotContain(Book.Learnable, t => t.Id.StartsWith("huhe"));
        Assert.All(Three, id => Assert.True(Book.IsFollowUp(id)));
        Assert.Same(T(Three[0]), Book.MixOf("hexing_quan_1", "huxing_quan_1"));
        Assert.Null(Book.MixOf("luohan_quan_1", "huxing_quan_1"));
    }

    [Theory]
    [InlineData("huxing_quan_1", "two different moves")]
    [InlineData("huxing_quan_1+nobody", "no technique has that id")]
    [InlineData("huxing_quan_1+hexing_quan_2", "never on a button")]
    public void The_sheet_checks_the_pair(string pair, string expected)
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("techniques.csv"));
        int row = text.IndexOf("\nhuhe_shuangxing_1,", StringComparison.Ordinal);
        text = text[..row] + text[row..].Replace("huxing_quan_1+hexing_quan_1", pair);
        Assert.Contains(TechniqueCsv.Parse(text).Errors, e => e.Contains(expected));
    }

    // ---------- The command list ----------

    private static string Name(Slot s) => s switch { Tiger => "X", Crane => "Y", _ => s.ToString() };

    private static List<string> Commands(string id, string picks, params (Slot, string)[] others)
    {
        var l = new Loadout(Book);
        l.Assign(Tiger, T(id));
        foreach (var (slot, other) in others) l.Assign(slot, T(other));
        for (int i = 0; i < picks.Length; i++) l.AddPick(T(id), Upgrades.At(id, i + 1)[picks[i] - 'A']);
        return CommandList.Of(l, Tiger).Select(c => c.Text(Name) + (c.Effects.Count > 0 ? " = " + string.Join(" ", c.Effects) : "")).ToList();
    }

    [Theory]
    [InlineData("luohan_quan_1", "", "X, X, X, X")]
    [InlineData("luohan_quan_1", "A", "X, X, X, X|X (hold)")]
    [InlineData("luohan_quan_1", "BBAA", "X, X, X, X|X, X, X, X (hold) = FarPush|↑ + X|X, X, X, X, X = Knockdown")]
    [InlineData("luohan_quan_1", "AABB", "X, X, X, X|X (hold)|←/→ + X, X|X, X, X, X, X")]
    [InlineData("huxing_quan_1", "AAAA", "X, X, X|X (hold)|X, ↑ + X|X, X, X, X")]
    [InlineData("huxing_quan_1", "BBBB", "X, X, X|X (hold)|X, ←/→ + X, X|X, X, X, X = Stagger")]
    [InlineData("hexing_quan_1", "", "X, X, X, X")]
    [InlineData("saotang_tui_1", "", "X, X|X (hold) = Sweep")]
    [InlineData("yingqi_gong", "", "X (hold)")]
    [InlineData("longzhua_shou", "", "X, X, X, X")]
    [InlineData("qinggong_dash", "AA", "X|X, X")]
    [InlineData("fengxue", "", "X = Seal")]
    public void The_command_list_shows_the_presses_and_only_special_effects(string id, string picks, string expected) =>
        Assert.Equal(expected.Split('|'), Commands(id, picks));

    [Fact]
    public void The_finisher_is_listed_under_both_moves_only_when_you_have_both()
    {
        Assert.Contains("X, Y or Y, X = FarPush", Commands("huxing_quan_1", "", (Crane, "hexing_quan_1")));
        Assert.Contains("X, Y or Y, X = FarPush", Commands("hexing_quan_1", "", (Crane, "huxing_quan_1")));
        Assert.Single(Commands("huxing_quan_1", "", (Crane, "saotang_tui_1")));
    }
}
