using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's dizzy and the new 狮吼功 (poise update, step 3, Dec 2026). 狮吼功 is a 中路 energy ring that no longer knocks down: on a
/// standing fighter with no poise left who isn't blocking it pushes them 80 cm and leaves them dizzy for dizzy_frames (60, 1 s). Dizzy: the
/// head shakes, they can't act or escape, their stamina doesn't refill, and the first hit ends it into that hit's own reaction.
/// The ring also strikes a fighter lying down in range (damage only). Played on the real sheets, but with 狮吼功 dizzying as it
/// did: Chan took its dizzy off (Dec 2026), and no move has one now, but the dizzy stays for the enemy-only moves to come.
/// </summary>
public class DizzyTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    /// <summary>The real moves, with 狮吼功 dizzying as it used to (<see cref="GameDataTests.DizzyRoarBook"/>).</summary>
    private static readonly TechniqueBook Book = GameDataTests.DizzyRoarBook();
    private static readonly PoseSheet Poses = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;

    private static Technique T(string id) => Book.Find(id)!;
    private static Technique Roar => T("shihou_gong");
    private static readonly SlotInput None = SlotInput.None;
    private static SlotInput P(Slot s) => SlotInput.Press(s);

    private static Loadout With(params (Slot slot, string id)[] moves)
    {
        var l = new Loadout(Book);
        foreach (var (slot, id) in moves) l.Assign(slot, T(id));
        return l;
    }

    /// <summary>One roars from △ (and has 罗汉拳 1 on □, 小擒拿手 on R2), <paramref name="apart"/> cm from Two (no poise unless given).</summary>
    private static Duel Roaring(int apart, Loadout? two = null, int poise = 0, int? twoQi = null)
    {
        var one = With((Slot.Triangle, "shihou_gong"), (Slot.Square, "luohan_quan_1"), (Slot.R2, "qinna_shou"));
        var d = new Duel(Rules, one, two ?? new Loadout(Book), 0, apart, Roar.QiCost, twoQi);
        d.Two.SetPoise(poise, Rules.PoiseRefillFrames);
        return d;
    }

    /// <summary>Steps until <paramref name="until"/> says stop (or 400 ticks), One and Two pressing as told; every event.</summary>
    private static List<HitEvent> Run(Duel d, Func<int, SlotInput> one, Func<int, SlotInput>? two = null, Func<Duel, bool>? until = null,
        MoveInput twoMove = default)
    {
        var hits = new List<HitEvent>();
        for (int i = 0; i < 400 && !d.IsOver; i++)
        {
            int t = d.Tick;
            hits.AddRange(d.Step(one(t), two?.Invoke(t) ?? None, MoveInput.None, twoMove));
            if (until != null && until(d)) break;
        }
        return hits;
    }

    private static Func<int, SlotInput> At(int tick, Slot slot) => t => t == tick ? P(slot) : None;
    private static Func<int, SlotInput> At(int tick, Slot slot, int tick2, Slot slot2) =>
        t => t == tick ? P(slot) : t == tick2 ? P(slot2) : None;

    /// <summary>Roars on tick 0 and steps up to the tick the roar lands (that tick included); the roar's event.</summary>
    private static HitEvent RoarLands(Duel d, Func<int, SlotInput>? two = null, MoveInput twoMove = default)
    {
        var hits = Run(d, At(0, Slot.Triangle), two, x => x.Tick > 0 && x.Hits.Any(h => h.Attacker == Side.One), twoMove);
        return Assert.Single(hits, h => h.Attacker == Side.One);
    }

    // ---------- The sheets ----------

    [Fact]
    public void Shihou_gong_is_a_mid_energy_ring_that_pushes_and_hits_the_floor_and_no_move_on_the_sheet_dizzies()
    {
        var real = new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
        var roar = real.Find("shihou_gong")!;
        Assert.True(roar.IsEnergy);
        Assert.Equal(Technique.FullCircle, roar.HitAngle);
        Assert.Equal(HitHeight.Mid, roar.Height);
        Assert.False(roar.Dizzy); // Chan (Dec 2026): no dizzy any more, on anyone
        Assert.False(roar.Knockdown);
        Assert.Equal(80, roar.KnockbackCm); // Chan: the push stays
        Assert.Equal(30, roar.HitstunFrames);
        Assert.True(roar.HitsDown);
        Assert.Equal(20, roar.QiCost); // Chan: the Qi cost stays (2 icons: 1.5 rounded up, 2026-12-21)
        Assert.Equal(60, Rules.DizzyFrames);
        Assert.DoesNotContain(real.All, t => t.Dizzy);
        // The tests below play the old dizzying roar.
        Assert.True(Roar.Dizzy);
    }

    [Theory]
    [InlineData("knockdown", "pick one")]
    [InlineData("reach0", "never hits")]
    public void The_technique_sheet_refuses_a_dizzy_that_cant_work(string clash, string expected)
    {
        var lines = File.ReadAllLines(GameDataTests.SheetPath("techniques.csv"));
        var header = lines.First(l => l.StartsWith("id,name,")).Split(',');
        int Col(string name) => Array.IndexOf(header, name);
        var row = lines.First(l => l.StartsWith("luohan_quan_1,")).Split(',').ToList();
        while (row.Count < header.Length) row.Add("");
        row[Col("dizzy")] = "true";
        if (clash == "knockdown") row[Col("knockdown")] = "true";
        if (clash == "reach0") row[Col("reach")] = "0";
        var text = string.Join("\n", lines.Select(l => l.StartsWith("luohan_quan_1,") ? string.Join(",", row) : l));
        var parsed = TechniqueCsv.Parse(text);
        Assert.Contains(parsed.Errors, e => e.Contains("luohan_quan_1") && e.Contains(expected));
    }

    [Fact]
    public void Dizzy_frames_must_be_from_1_to_300()
    {
        Assert.Contains(RulesCsv.Parse(Make.RulesText(("dizzy_frames", "0"))).Errors, e => e.Contains("dizzy_frames"));
        Assert.Contains(RulesCsv.Parse(Make.RulesText(("dizzy_frames", "301"))).Errors, e => e.Contains("dizzy_frames"));
        var ok = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("dizzy_frames", "300")));
        Assert.True(ok.Ok, string.Join("; ", ok.Errors));
    }

    // ---------- Dizzy ----------

    [Fact]
    public void A_roar_pushes_a_fighter_with_no_poise_back_and_leaves_them_dizzy_for_dizzy_frames()
    {
        var d = Roaring(150);
        var hit = RoarLands(d);
        Assert.True(hit.Landed && hit.Dizzied && hit.Flinched);
        Assert.False(hit.KnockedDown);
        Assert.Equal(Rules.DizzyFrames, hit.HitstunFrames);
        Assert.Equal(Roar.Damage, hit.Damage);
        Assert.Equal(Roar.KnockbackCm, hit.KnockbackCm);
        int dizzyTicks = 0;
        while (d.Two.State == FighterState.Dizzy)
        {
            dizzyTicks++;
            Assert.Equal(1, d.Two.ComboHitsTaken); // dizzy counts as reeling: the combo isn't over
            d.Step(None, None);
        }
        Assert.Equal(Rules.DizzyFrames, dizzyTicks);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.Equal(150 + Roar.KnockbackCm, d.DistanceCm); // the push and the dizzy together (Chan)
    }

    [Fact]
    public void A_dizzy_fighter_cant_act_escape_parry_jump_or_step_out()
    {
        var two = With((Slot.Cross, "qinggong_dash"), (Slot.L1, "timed_parry"), (Slot.Square, "luohan_quan_1"), (Slot.R1, "zongyun_ti"));
        var d = Roaring(150, two);
        // Everything a combo escape could use (the boss's parry, your jump and quick step), pressed every tick, with a step back.
        d.Two.StepsInHitstun = d.Two.JumpsInHitstun = d.Two.DefendsInHitstun = true;
        var mash = new[] { Slot.Cross, Slot.L1, Slot.Square, Slot.R1 };
        Func<int, SlotInput> pressAll = t => P(mash[t % mash.Length]);
        RoarLands(d);
        var back = MoveInput.Step(StepDirection.Back);
        for (int i = 1; i < Rules.DizzyFrames; i++)
        {
            int t = d.Tick;
            d.Step(None, pressAll(t), MoveInput.None, back);
            Assert.Equal(FighterState.Dizzy, d.Two.State);
            Assert.Null(d.Two.Technique);
        }
    }

    [Fact]
    public void Stamina_doesnt_refill_while_dizzy_and_does_once_free()
    {
        var d = Roaring(150);
        d.Two.LoseStamina(60);
        RoarLands(d);
        int atHit = d.Two.Stamina;
        while (d.Two.State == FighterState.Dizzy)
        {
            Assert.Equal(atHit, d.Two.Stamina);
            d.Step(None, None);
        }
        for (int i = 0; i < 90; i++) d.Step(None, None);
        Assert.True(d.Two.Stamina > atHit, "it refills again once the dizzy is over");
    }

    [Fact]
    public void Broken_poise_doesnt_refill_while_dizzy()
    {
        var d = Roaring(150);
        d.Two.SetPoise(2, Rules.PoiseRefillFrames);
        Assert.True(d.Two.TakePoiseDamage(2));
        d.Two.Stun(FighterState.Dizzy, Rules.DizzyFrames);
        for (int i = 0; i < Rules.DizzyFrames; i++) d.Step(None, None);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.Equal(0, d.Two.Poise);
        for (int i = 0; i < Rules.PoiseRefillFrames; i++) d.Step(None, None);
        Assert.Equal(2, d.Two.Poise);
    }

    [Fact]
    public void The_first_hit_ends_the_dizzy_into_its_own_hitstun()
    {
        var jab = T("luohan_quan_1");
        var d = Roaring(100);
        d.Two.Stun(FighterState.Dizzy, Rules.DizzyFrames);
        var hit = Assert.Single(Run(d, At(0, Slot.Square), until: x => x.Hits.Count > 0));
        Assert.True(hit.Landed);
        Assert.False(hit.Dizzied);
        Assert.Equal(jab.HitstunFrames, hit.HitstunFrames);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    [Fact]
    public void A_second_roar_on_a_dizzy_fighter_is_plain_hitstun_not_more_dizzy()
    {
        var d = Roaring(150);
        d.Two.Stun(FighterState.Dizzy, Rules.DizzyFrames);
        var hit = RoarLands(d);
        Assert.True(hit.Landed);
        Assert.False(hit.Dizzied);
        Assert.Equal(Roar.HitstunFrames, hit.HitstunFrames);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    [Fact]
    public void With_a_longer_dizzy_a_tiger_pounce_after_the_roar_lands_while_they_are_still_dizzy()
    {
        // The roarer is free roar active + recovery frames (48) after the hit, and the push has put them 80 cm further off. At
        // dizzy_frames 75, 虎形拳 1's pounce (a 125 cm leap) pressed on the first free frame still catches them dizzy.
        var roar = Roar;
        var rules = RulesCsv.Parse(string.Join("\n", File.ReadAllLines(GameDataTests.SheetPath("rules.csv"))
            .Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l.StartsWith("dizzy_frames,") ? "dizzy_frames,75,test" : l))).Rules!;
        var one = With((Slot.Triangle, "shihou_gong"), (Slot.Square, "huxing_quan_1"));
        var d = new Duel(rules, one, new Loadout(Book), 0, 150, roar.QiCost, null);
        var hits = Run(d, At(0, Slot.Triangle, roar.TotalFrames, Slot.Square), until: x => x.Hits.Any(h => h.Technique.Id == "huxing_quan_1"));
        var roared = hits.First(h => h.Technique.Id == "shihou_gong");
        Assert.True(roared.Dizzied);
        var pounce = hits.Single(h => h.Technique.Id == "huxing_quan_1");
        Assert.True(pounce.Landed);
        Assert.True(pounce.Tick < roared.Tick + rules.DizzyFrames, "it lands while they're still dizzy");
        Assert.False(pounce.Dizzied);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    // ---------- When it doesn't dizzy ----------

    [Fact]
    public void Poise_left_holds_and_takes_none()
    {
        var d = Roaring(150, poise: 2);
        var hit = RoarLands(d);
        Assert.True(hit.PoiseHeld);
        Assert.False(hit.Dizzied);
        Assert.Equal(0, hit.KnockbackCm); // no push either while poise is left
        for (int i = 0; i < Rules.KnockbackFrames + 1; i++) d.Step(None, None);
        Assert.Equal(150, d.DistanceCm);
    }

    [Fact]
    public void A_guard_blocks_the_dizzy_and_lets_half_the_damage_through()
    {
        var d = Roaring(150, With((Slot.L1, "yingqi_gong")));
        var hit = RoarLands(d, t => t == 0 ? P(Slot.L1) : SlotInput.Hold(Slot.L1));
        Assert.True(hit.Guarded);
        Assert.False(hit.Dizzied);
        Assert.Equal(0, hit.KnockbackCm);
        Assert.Equal((Roar.Damage * Rules.BlockHeavyDamagePct + 50) / 100, hit.Damage);
        Assert.NotEqual(FighterState.Dizzy, d.Two.State);
    }

    [Fact]
    public void Hyper_armor_takes_the_damage_but_isnt_dizzied()
    {
        // Two's empowered 铁砂掌 (30 Qi) has hyper armor through its 36-frame wind-up; the roar lands on frame 24.
        var d = Roaring(150, With((Slot.Triangle, "tiesha_zhang")), twoQi: 30);
        var hit = RoarLands(d, At(0, Slot.Triangle));
        Assert.True(hit.DefenderArmored);
        Assert.False(hit.Dizzied);
        Assert.Equal(0, hit.KnockbackCm);
        Assert.Equal(FighterState.Startup, d.Two.State);
    }

    [Fact]
    public void The_KO_hit_just_KOs()
    {
        var d = Roaring(150);
        d.Two.TakeHit(d.Two.Hp - Roar.Damage, 0);
        var hit = RoarLands(d);
        Assert.Equal(0, hit.DefenderHpAfter);
        Assert.False(hit.Dizzied);
        Assert.True(d.IsOver);
    }

    [Fact]
    public void The_ring_strikes_a_fighter_lying_down_in_range_damage_only()
    {
        var d = Roaring(150);
        d.Two.KnockDown();
        Assert.True(Rules.DownFallFrames < Roar.StartupFrames, "they've landed by the time it goes off");
        var hit = RoarLands(d);
        Assert.True(hit.Landed && hit.DownHit);
        Assert.False(hit.Dizzied);
        Assert.Equal(Roar.Damage, hit.Damage);
        Assert.Equal(0, hit.KnockbackCm);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        Assert.Equal(1, d.Two.DownHitsTaken);
    }

    // ---------- The opponents ----------

    [Fact]
    public void An_opponent_punishes_you_dizzy()
    {
        // You (One) dizzy 100 cm from a brain that always punishes, 罗汉拳 on □: it hits you before the dizzy is over.
        var d = new Duel(Rules, new Loadout(Book), With((Slot.Square, "luohan_quan_1")), 0, 100);
        var brain = new Brain(new BrainStyle("test", "test", 6, 1, 0, 100, 0, 0, 0, 0, 0, 0, 0), 1);
        d.One.Stun(FighterState.Dizzy, Rules.DizzyFrames);
        HitEvent? hit = null;
        for (int t = 0; t < Rules.DizzyFrames && hit == null; t++)
        {
            var b = brain.Think(d, Side.Two);
            hit = d.Step(None, b.Slots, MoveInput.None, b.Move).FirstOrDefault(h => h.Attacker == Side.Two);
        }
        Assert.NotNull(hit);
        Assert.True(hit!.Landed);
        Assert.Equal(FighterState.Hitstun, d.One.State);
    }

    // ---------- The look ----------

    [Fact]
    public void Dizzy_first_reels_from_the_mid_hit_then_shakes_its_head_side_to_side_in_a_loop()
    {
        Assert.True(Poses.HasDizzy);
        var reel = Poses.Reeling(HitHeight.Mid);
        Assert.Equal(reel.Pitch(Joint.Chest), Poses.Dizzy(HitHeight.Mid, 0).Pitch(Joint.Chest));
        Assert.Equal(reel.Pitch(Joint.Chest), Poses.Dizzy(HitHeight.Mid, PoseSheet.DizzyReelFrames - 1).Pitch(Joint.Chest));
        // Once in the loop: one way at the start of a round, the other halfway, and back again a round later.
        int start = PoseSheet.DizzyReelFrames + PoseSheet.DizzyCycleFrames;
        int left = Poses.Dizzy(HitHeight.Mid, start).Yaw(Joint.Head);
        int right = Poses.Dizzy(HitHeight.Mid, start + PoseSheet.DizzyCycleFrames / 2).Yaw(Joint.Head);
        Assert.True(left >= 20 && right <= -20, $"head yaw {left} then {right}");
        Assert.Equal(left, Poses.Dizzy(HitHeight.Mid, start + PoseSheet.DizzyCycleFrames).Yaw(Joint.Head));
    }

    [Fact]
    public void The_fighter_shows_the_dizzy_pose_in_the_fight()
    {
        var d = Roaring(150);
        RoarLands(d);
        for (int i = 0; i < 30; i++) d.Step(None, None);
        int since = d.Two.StunTotalFrames - d.Two.StunFramesLeft;
        Assert.Equal(30, since);
        var shown = Poses.PoseAt(d.Two);
        var expected = Poses.Dizzy(HitHeight.Mid, since);
        foreach (Joint j in Enum.GetValues(typeof(Joint)))
            Assert.Equal((expected.Pitch(j), expected.Yaw(j), expected.Roll(j)), (shown.Pitch(j), shown.Yaw(j), shown.Roll(j)));
    }

    [Theory]
    [InlineData("dizzy@0,head,0,30,0", "at least 2 keys")]
    [InlineData("dizzy@100,head,0,30,0\ndizzy@0,head,0,-30,0", "@0 to @99")]
    public void The_pose_sheet_checks_the_dizzy_keys(string rows, string expected)
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
        text = string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("dizzy@"))) + "\n" + rows + "\n";
        var parsed = PoseCsv.Parse(text);
        var errors = parsed.Errors.Concat(parsed.Sheet?.Check(Book.All) ?? new List<string>()).ToList();
        Assert.Contains(errors, e => e.Contains(expected));
    }
}
