using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's 架势 (poise, hidden; Dec 2026). Light fighters (you, the novice) have none; medium enemies (the monk) 2, heavy ones (the
/// master, mini bosses, the boss) 4. Hits wear it down by their weight (light 1, medium 2, heavy 4, energy 0). While some is left a
/// hit deals damage only; the hit that takes the last of it is a stumble; only after that do hits push and knock down. Broken
/// poise fills back up once they've been free 30 frames; unbroken poise never comes back. Blocks and hyper armor take none, a
/// stagger works through it, and a grab only catches a fighter with none left or a staggered one. Played on the real sheets.
/// </summary>
public class PoiseTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private static Technique T(string id) => Book.Find(id)!;
    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    private static Loadout With(params (Slot slot, string id)[] moves)
    {
        var l = new Loadout(Book);
        foreach (var (slot, id) in moves) l.Assign(slot, T(id));
        return l;
    }

    /// <summary>One (no poise) <paramref name="apart"/> cm from Two, which has <paramref name="poise"/> poise.</summary>
    private static Duel Vs(int poise, int apart, Loadout one, Loadout? two = null, int? oneQi = null, int? twoQi = null)
    {
        var d = new Duel(Rules, one, two ?? new Loadout(Book), 0, apart, oneQi, twoQi);
        d.Two.SetPoise(poise, Rules.PoiseRefillFrames);
        return d;
    }

    /// <summary>Steps <paramref name="ticks"/> ticks, One pressing on the given ticks (and Two as <paramref name="two"/> says); every event.</summary>
    private static List<HitEvent> Run(Duel d, int ticks, Func<int, SlotInput> one, Func<int, SlotInput>? two = null)
    {
        var hits = new List<HitEvent>();
        for (int i = 0; i < ticks; i++)
        {
            int t = d.Tick;
            hits.AddRange(d.Step(one(t), two?.Invoke(t) ?? None));
        }
        return hits;
    }

    private static Func<int, SlotInput> At(int tick, Slot slot) => t => t == tick ? P(slot) : None;

    // ---------- The sheets ----------

    [Fact]
    public void Novice_light_monk_medium_master_heavy_and_the_rules_numbers()
    {
        var brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        Assert.Equal(Weight.Light, brains.Find("novice")!.Poise);
        Assert.Equal(Weight.Medium, brains.Find("monk")!.Poise);
        Assert.Equal(Weight.Heavy, brains.Find("master")!.Poise);

        Assert.Equal(0, Rules.PoiseOf(Weight.Light));
        Assert.Equal(2, Rules.PoiseOf(Weight.Medium));
        Assert.Equal(4, Rules.PoiseOf(Weight.Heavy));
        Assert.Equal(1, Rules.PoiseDamage(Weight.Light));
        Assert.Equal(2, Rules.PoiseDamage(Weight.Medium));
        Assert.Equal(4, Rules.PoiseDamage(Weight.Heavy));
        Assert.Equal(0, Rules.PoiseDamage(Weight.Energy)); // Chan: pure energy never wears poise down
        Assert.Equal(30, Rules.PoiseRefillFrames);
    }

    [Theory]
    [InlineData("sideways")]
    [InlineData("energy")]
    public void A_brains_poise_is_light_medium_or_heavy(string poise)
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("brains.csv")).Replace(",40,medium,", $",40,{poise},");
        Assert.Contains(BrainCsv.Parse(text).Errors, e => e.Contains("poise"));
    }

    [Fact]
    public void A_brain_gives_its_fighter_its_poise()
    {
        var brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        var f = new Fighter();
        new Brain(brains.Find("master")!, 1).SetUpPoise(f, Rules);
        Assert.Equal(4, f.MaxPoise);
        Assert.Equal(4, f.Poise);
        new Brain(brains.Find("novice")!, 1).SetUpPoise(f, Rules);
        Assert.Equal(0, f.Poise);
    }

    // ---------- Hits while poise is left ----------

    [Fact]
    public void A_hit_that_leaves_poise_deals_damage_only()
    {
        var d = Vs(2, 110, With((Slot.Square, "luohan_quan_1")));
        var hit = Assert.Single(Run(d, 20, At(0, Slot.Square)));
        Assert.True(hit.Landed);
        Assert.True(hit.PoiseHeld);
        Assert.False(hit.Flinched);
        Assert.False(hit.Stumbled);
        Assert.Equal(T("luohan_quan_1").Damage, hit.Damage);
        Assert.Equal(Rules.HpMax - hit.Damage, d.Two.Hp);
        Assert.Equal(0, hit.HitstunFrames);
        Assert.Equal(0, hit.KnockbackCm);
        Assert.Equal(1, d.Two.Poise);
        Assert.False(d.Two.PoiseBroken);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.Equal(0, d.Two.ComboHitsTaken); // only hits that make them reel count (Chan)
    }

    [Fact]
    public void A_hit_that_leaves_poise_doesnt_interrupt_their_move()
    {
        // Their 打穴冲指 winds up 30 frames; your jab lands on its frame 13, before its clash window.
        var d = Vs(2, 110, With((Slot.Square, "luohan_quan_1")), With((Slot.Triangle, "fengxue")));
        var hits = Run(d, 14, At(0, Slot.Square), At(0, Slot.Triangle));
        var jab = Assert.Single(hits);
        Assert.True(jab.PoiseHeld);
        Assert.Equal("fengxue", d.Two.Technique?.Id);
        Assert.Equal(FighterState.Startup, d.Two.State);
    }

    [Fact]
    public void The_hit_that_takes_the_last_of_it_is_a_stumble_and_the_next_pushes()
    {
        // 罗汉拳 1, 2, 3, tapping □ all the way: hit 1 (light) leaves 1, hit 2 breaks it, hit 3 reels them as before.
        var d = Vs(2, 110, With((Slot.Square, "luohan_quan_1")));
        var hits = new List<HitEvent>();
        var combo = new List<int>(); // their combo count right after each hit
        for (int t = 0; t < 90 && hits.Count < 3; t++)
            foreach (var h in d.Step(t % 3 == 0 ? P(Slot.Square) : None, None).Where(h => h.Landed))
            {
                hits.Add(h);
                combo.Add(d.Two.ComboHitsTaken);
            }
        Assert.Equal(3, hits.Count);

        Assert.True(hits[0].PoiseHeld);

        var stumble = hits[1];
        Assert.Equal("luohan_quan_2", stumble.Technique.Id);
        Assert.True(stumble.Stumbled);
        Assert.True(stumble.Flinched);
        Assert.Equal(T("luohan_quan_2").HitstunFrames, stumble.HitstunFrames); // the hit's own hitstun (Chan)
        Assert.Equal(0, stumble.KnockbackCm);

        var third = hits[2];
        Assert.False(third.PoiseHeld);
        Assert.False(third.Stumbled);
        Assert.Equal(T("luohan_quan_3").KnockbackCm, third.KnockbackCm);

        // The held hit doesn't count in the combo; the stumble starts it.
        Assert.Equal(new[] { 0, 1, 2 }, combo);
    }

    [Fact]
    public void The_stumble_puts_them_in_hitstun_with_the_stumble_pose_flag()
    {
        var d = Vs(2, 110, With((Slot.Triangle, "tiesha_zhang")), oneQi: 20); // heavy: 4 poise in one hit
        var hit = Assert.Single(Run(d, 40, At(0, Slot.Triangle)));
        Assert.True(hit.Stumbled);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        Assert.True(d.Two.LastHitStumbled);
        Assert.True(d.Two.PoiseBroken);
        Assert.Equal(0, d.Two.Poise);
        Assert.Equal(1, d.Two.ComboHitsTaken);
    }

    [Fact]
    public void A_heavy_hit_breaks_a_heavy_enemys_poise_at_once()
    {
        var d = Vs(4, 110, With((Slot.Triangle, "tiesha_zhang")), oneQi: 20);
        var hit = Assert.Single(Run(d, 40, At(0, Slot.Triangle)));
        Assert.True(hit.Stumbled);
        Assert.Equal(0, hit.KnockbackCm);
    }

    [Fact]
    public void With_no_poise_every_hit_reacts_as_before()
    {
        var d = Vs(0, 110, With((Slot.Triangle, "tiesha_zhang")), oneQi: 20);
        var hit = Assert.Single(Run(d, 40, At(0, Slot.Triangle)));
        Assert.False(hit.PoiseHeld);
        Assert.False(hit.Stumbled);
        Assert.True(hit.Flinched);
        Assert.Equal(T("tiesha_zhang").KnockbackCm, hit.KnockbackCm);
        Assert.False(d.Two.PoiseBroken);
    }

    // ---------- Getting it back ----------

    [Fact]
    public void Broken_poise_fills_up_after_thirty_free_frames()
    {
        var d = Vs(2, 110, With((Slot.Triangle, "tiesha_zhang")), oneQi: 20);
        Run(d, 40, At(0, Slot.Triangle));
        Assert.True(d.Two.PoiseBroken);
        // Still reeling: nothing counts yet.
        while (d.Two.IsReeling) d.Step(None, None);
        Assert.Equal(0, d.Two.Poise);
        int free = 1; // the tick the hitstun ran out on was its first free frame
        while (d.Two.PoiseBroken && free < 100)
        {
            d.Step(None, None);
            free++;
        }
        Assert.Equal(Rules.PoiseRefillFrames, free);
        Assert.Equal(2, d.Two.Poise);
    }

    [Fact]
    public void Poise_that_isnt_broken_never_comes_back()
    {
        var d = Vs(4, 110, With((Slot.Square, "luohan_quan_1")));
        Run(d, 20, At(0, Slot.Square));
        Assert.Equal(3, d.Two.Poise);
        Run(d, 600, _ => None);
        Assert.Equal(3, d.Two.Poise);
    }

    // ---------- What doesn't wear it down ----------

    [Fact]
    public void A_blocked_hit_takes_no_poise()
    {
        var d = Vs(2, 110, With((Slot.Square, "luohan_quan_1")), With((Slot.L1, "yingqi_gong")));
        var hit = Assert.Single(Run(d, 20, At(0, Slot.Square), t => t == 0 ? P(Slot.L1) : SlotInput.Hold(Slot.L1)));
        Assert.True(hit.Guarded);
        Assert.Equal(2, d.Two.Poise);
    }

    [Fact]
    public void Hits_on_hyper_armor_take_no_poise()
    {
        // Their 铁砂掌 has hyper armor through its wind-up.
        var palm = T("tiesha_zhang");
        var d = Vs(2, 110, With((Slot.Square, "luohan_quan_1")), With((Slot.Triangle, "tiesha_zhang")), twoQi: palm.QiCost);
        var jab = Assert.Single(Run(d, 14, At(0, Slot.Square), At(0, Slot.Triangle)));
        Assert.True(jab.DefenderArmored);
        Assert.False(jab.PoiseHeld); // the armor held it, not the poise
        Assert.False(jab.Flinched);
        Assert.Equal(2, d.Two.Poise);
        Assert.Equal(0, d.Two.ComboHitsTaken);
    }

    [Fact]
    public void Pure_energy_takes_no_poise_and_only_dizzies_with_none_left()
    {
        var roar = T("shihou_gong");
        var firm = Vs(2, 150, With((Slot.Triangle, "shihou_gong")), oneQi: roar.QiCost);
        var hit = Run(firm, 40, At(0, Slot.Triangle)).First(h => h.Landed);
        Assert.True(hit.PoiseHeld);
        Assert.False(hit.Dizzied);
        Assert.NotEqual(FighterState.Dizzy, firm.Two.State);
        Assert.Equal(roar.Damage, hit.Damage);
        Assert.Equal(2, firm.Two.Poise);

        // No poise left: the real roar (no dizzy since Chan took it off, Dec 2026) makes them reel.
        var light = Vs(0, 150, With((Slot.Triangle, "shihou_gong")), oneQi: roar.QiCost);
        Assert.False(Run(light, 40, At(0, Slot.Triangle)).First(h => h.Landed).Dizzied);
        Assert.Equal(FighterState.Hitstun, light.Two.State);

        // A dizzy move (the old dizzying roar) dizzies them.
        var dizzyBook = GameDataTests.DizzyRoarBook();
        var dizzying = new Loadout(dizzyBook);
        dizzying.Assign(Slot.Triangle, dizzyBook.Find("shihou_gong")!);
        var dizzied = Vs(0, 150, dizzying, oneQi: roar.QiCost);
        Assert.True(Run(dizzied, 40, At(0, Slot.Triangle)).First(h => h.Landed).Dizzied);
        Assert.Equal(FighterState.Dizzy, dizzied.Two.State);
    }

    [Fact]
    public void A_seal_goes_through_poise()
    {
        var d = Vs(4, 150, With((Slot.Circle, "fengxue")));
        var hit = Run(d, 60, At(0, Slot.Circle)).First(h => h.Landed);
        Assert.True(hit.PoiseHeld);
        Assert.True(hit.SealFrames > 0);
        Assert.True(d.Two.SealedFrames > 0);
        Assert.Equal(2, d.Two.Poise); // 打穴冲指 is medium
    }

    [Fact]
    public void A_perfect_parry_staggers_a_fighter_with_poise()
    {
        var jab = T("luohan_quan_1");
        var parry = T("timed_parry");
        int press = jab.StartupFrames - parry.PerfectParryStart;
        Assert.True(press >= 0);
        // Two (heavy) jabs you; you parry it perfectly.
        var d = new Duel(Rules, With((Slot.L1, "timed_parry")), With((Slot.Square, "luohan_quan_1")), 0, 110);
        d.Two.SetPoise(4, Rules.PoiseRefillFrames);
        var hit = Run(d, 20, At(press, Slot.L1), At(0, Slot.Square)).First();
        Assert.Equal(ParryOutcome.PerfectParry, hit.Parry);
        Assert.Equal(FighterState.Stagger, d.Two.State);
        Assert.Equal(4, d.Two.Poise);
    }

    // ---------- Grabs ----------

    [Fact]
    public void A_grab_cant_catch_a_fighter_with_poise_left()
    {
        var d = Vs(2, 90, With((Slot.R2, "qinna_shou")));
        var hits = Run(d, 60, At(0, Slot.R2));
        var miss = Assert.Single(hits);
        Assert.Equal(GrabPhase.TooHeavy, miss.Grab);
        Assert.False(miss.Landed);
        Assert.Equal(0, miss.Damage);
        Assert.NotEqual(FighterState.Grabbed, d.Two.State);
        Assert.False(d.One.IsHolding);
        Assert.Equal(Rules.HpMax, d.Two.Hp);
        Assert.Equal(2, d.Two.Poise);
    }

    [Fact]
    public void A_grab_catches_a_staggered_fighter_with_poise_and_plays_out_in_full()
    {
        var d = Vs(4, 90, With((Slot.R2, "qinna_shou")));
        d.Two.Stun(FighterState.Stagger, 60);
        var hits = Run(d, 80, At(0, Slot.R2));
        Assert.Contains(hits, h => h.Grab == GrabPhase.Caught);
        var thrown = Assert.Single(hits, h => h.Grab == GrabPhase.Thrown);
        Assert.True(thrown.KnockedDown); // the throw knocks down whatever poise is left (Chan)
        Assert.Equal(4, d.Two.Poise); // 小擒拿手's kick takes no poise
    }

    [Fact]
    public void A_grab_catches_a_fighter_whose_poise_is_broken()
    {
        var d = Vs(2, 90, With((Slot.R2, "qinna_shou")));
        d.Two.TakePoiseDamage(2);
        Assert.Contains(Run(d, 20, At(0, Slot.R2)), h => h.Grab == GrabPhase.Caught);
    }

    [Fact]
    public void Longzhua_shous_strikes_wear_poise_down_and_the_grab_plays_out_in_full()
    {
        var d = Vs(4, 90, With((Slot.R2, "longzhua_shou")));
        d.Two.Stun(FighterState.Stagger, 60);
        var hits = Run(d, 240, t => t % 15 == 0 ? P(Slot.R2) : None);
        var strikes = hits.Where(h => h.Grab == GrabPhase.Strike).ToList();
        Assert.Equal(3, strikes.Count);
        Assert.Equal(1, d.Two.Poise); // 3 light strikes: 4 - 3
        Assert.All(strikes, h => Assert.False(h.PoiseHeld)); // a grab's strikes play out whatever poise is left
        Assert.Equal(3 * T("longzhua_shou").Damage, Rules.HpMax - d.Two.Hp);

        // With its knockdown level, the last strike still knocks down with poise left.
        var level = new Loadout(Book);
        level.Assign(Slot.R2, TechniqueUpgrades.Apply(T("longzhua_shou"), new[] { new UpgradeEffect("knockdown", 1) }));
        var k = Vs(4, 90, level);
        k.Two.Stun(FighterState.Stagger, 60);
        var last = Run(k, 240, t => t % 15 == 0 ? P(Slot.R2) : None).Last(h => h.Grab == GrabPhase.Strike);
        Assert.True(last.KnockedDown);
    }

    // ---------- How it looks and feels ----------

    [Fact]
    public void The_stumble_has_its_own_pose_else_the_heights()
    {
        string Sheet(string extra)
        {
            var text = "pose,joint,pitch,yaw,roll\n";
            int n = 1;
            foreach (var name in PoseSheet.BasePoses) text += $"{name},chest,{n++},0,0\n";
            return text + "waigong.windup,arm_r,-40,0,10\nwaigong.strike,arm_r,90,0,-8\nhitstun.high,head,-45,0,0\n" + extra;
        }
        Pose At(PoseSheet sheet, bool stumble)
        {
            var f = new Fighter();
            f.MarkHitHeight(HitHeight.High, stumble);
            f.Stun(FighterState.Hitstun, 10);
            return sheet.PoseAt(f);
        }
        var with = PoseCsv.Parse(Sheet("stumble,hips,-10,15,6\n")).Sheet!;
        Assert.Same(with.Find("stumble"), At(with, true));
        Assert.Same(with.Find("hitstun.high"), At(with, false));
        var without = PoseCsv.Parse(Sheet("")).Sheet!;
        Assert.Same(without.Find("hitstun.high"), At(without, true));

        var game = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(game.Ok, string.Join("\n", game.Errors));
        Assert.NotNull(game.Sheet!.Find("stumble"));
    }

    [Fact]
    public void A_held_hit_feels_like_armor_and_a_grab_too_heavy_bounces_off()
    {
        var d = Vs(2, 110, With((Slot.Square, "luohan_quan_1")));
        Assert.Equal(FeelEvent.ArmorHit, FeelCue.Classify(Assert.Single(Run(d, 20, At(0, Slot.Square)))));
        var g = Vs(2, 90, With((Slot.R2, "qinna_shou")));
        Assert.Equal(FeelEvent.GrabBreak, FeelCue.Classify(Assert.Single(Run(g, 20, At(0, Slot.R2)))));
    }
}
