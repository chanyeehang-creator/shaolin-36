using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's walls and the kneel (poise update, step 4, Dec 2026). The arena's edges are invisible walls. When they cut off at least
/// wall_min_cut (20 cm) of the push from one attack, the pushed fighter hits the wall: wall_damage (3) and wall_stamina_pct (30%) of
/// their max stamina, with no extra stun. If that exhausts them on their feet, they kneel for kneel_frames (45): they can't act or
/// escape, and the first hit ends it. A knock-back-down into a wall counts too (they stay down). Clash recoils and grab pulls
/// aren't an attack's push.
/// </summary>
public class WallTests
{
    private static readonly SlotInput None = SlotInput.None;
    private static readonly SlotInput Square = SlotInput.Press(Slot.Square);

    // ---------- A plain push on a small floor (400 cm: the walls are at -200 and 200) ----------

    /// <summary>Lands on frame 5 (reach 200) and pushes <paramref name="cm"/> (60) over 8 ticks: 8, 8, 8, 8, 7, 7, 7, 7.</summary>
    private static Technique Shove(int hitstun = 30, bool knockdown = false, int cm = 60, Weight weight = Weight.Medium,
        int startup = 5, int window = 0) =>
        new("shove", "shove", Category.Waigong, weight, false, startup, 3, 12, window, 0, 0, 0, 6, true, hitstun, 200, "", 0, 0,
            knockbackCm: cm, knockdown: knockdown);

    private static Rules RulesWith(int minCut = 20, int recoilPush = 0, int arena = 400)
    {
        var r = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("input_buffer", "6"), ("hp_max", "1000"),
            ("qi_max", "100"), ("qi_start", "0"), ("knockback_frames", "8"), ("clash_recoil_push", recoilPush.ToString()),
            ("arena_width", arena.ToString()), ("start_distance", "100"), ("min_distance", "80"), ("wall_min_cut", minCut.ToString())));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Rules!;
    }

    private static Loadout Holding(Technique square)
    {
        var l = new Loadout(new TechniqueBook(new[] { square }));
        l.Assign(Slot.Square, square);
        return l;
    }

    /// <summary>One (at <paramref name="oneX"/>) shoves Two (at <paramref name="twoX"/>) on tick 0; the hit lands on tick 5.</summary>
    private static Duel Shoving(int twoX, Technique? shove = null, int oneX = -1, Rules? rules = null)
    {
        var s = shove ?? Shove();
        return new Duel(rules ?? RulesWith(), Holding(s), Holding(s), oneX >= 0 ? oneX : twoX - 100, twoX, 0, 0);
    }

    /// <summary>Steps <paramref name="ticks"/> times (One presses on <paramref name="press"/>); every event.</summary>
    private static List<HitEvent> Run(Duel d, int ticks, params int[] press)
    {
        var hits = new List<HitEvent>();
        for (int i = 0; i < ticks && !d.IsOver; i++)
            hits.AddRange(d.Step(press.Contains(d.Tick) ? Square : None, None));
        return hits;
    }

    private static int WallLoss(Fighter f, Rules rules) => (f.MaxStamina * rules.WallStaminaPct + 50) / 100;

    [Fact]
    public void A_push_the_wall_cuts_short_by_20_cm_takes_30_percent_stamina_and_3_damage_and_adds_no_stun()
    {
        // Two at 170 is pushed toward 230: the wall at 200 cuts off 30 cm. The push slides 8, 8, 8, 8 (to 200, 2 cut on tick 9),
        // then 7 cut a tick: 20 is reached on tick 12.
        var rules = RulesWith();
        var d = Shoving(170);
        var calm = Shoving(170, rules: RulesWith(minCut: 0)); // the same fight without wall collisions
        int full = d.Two.Stamina;
        var hits = Run(d, 13, 0);
        Run(calm, 13, 0);
        var hit = Assert.Single(hits, h => !h.Wall);
        var wall = Assert.Single(hits, h => h.Wall);
        Assert.Equal(5, hit.Tick);
        Assert.Equal(12, wall.Tick);
        Assert.Equal(Side.One, wall.Attacker);
        Assert.Equal(Side.Two, wall.Defender);
        Assert.Equal("shove", wall.Technique.Id);
        Assert.Equal(rules.WallDamage, wall.Damage);
        Assert.Equal(3, rules.WallDamage);
        Assert.Equal(WallLoss(d.Two, rules), wall.StaminaLost);
        Assert.Equal(full - WallLoss(d.Two, rules), d.Two.Stamina);
        Assert.Equal(1000 - 6 - 3, d.Two.Hp);
        Assert.False(wall.Knelt);
        // No extra stun: the shove's own hitstun runs on exactly as it would have.
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        Assert.Equal(calm.Two.StunFramesLeft, d.Two.StunFramesLeft);
        Assert.Equal(200, d.Two.XCm);
        Assert.Equal(1000 - 6, calm.Two.Hp);
    }

    [Theory]
    [InlineData(155, false)] // 15 cm cut off
    [InlineData(160, true)]  // exactly 20
    [InlineData(100, false)] // pushed to 160: never reaches the wall
    public void Only_a_push_cut_short_by_at_least_wall_min_cut_hits_the_wall(int twoX, bool walls)
    {
        var d = Shoving(twoX);
        var hits = Run(d, 30, 0);
        Assert.Equal(walls ? 1 : 0, hits.Count(h => h.Wall));
        Assert.Equal(System.Math.Min(200, twoX + 60), d.Two.XCm); // the edge still stops the push either way
    }

    [Fact]
    public void Wall_min_cut_0_turns_wall_collisions_off()
    {
        var d = Shoving(170, rules: RulesWith(minCut: 0));
        Assert.DoesNotContain(Run(d, 30, 0), h => h.Wall);
        Assert.Equal(200, d.Two.XCm);
    }

    [Fact]
    public void A_push_hits_the_wall_once_and_a_new_push_can_hit_it_again()
    {
        // Pinned at the wall, a second shove's whole push is cut off: a second collision.
        var d = Shoving(170);
        var hits = Run(d, 60, 0, 20);
        Assert.Equal(2, hits.Count(h => h.Wall));
        Assert.Equal(2, hits.Count(h => h.Landed));
    }

    [Fact]
    public void A_clash_recoil_into_the_wall_is_no_collision()
    {
        // A same-weight clash pushes both back 40 cm. Two, at 180, loses 20 cm of it to the wall, but a recoil isn't an attack's push.
        var slow = Shove(startup: 10, window: 4);
        var one = Holding(Shove());
        var d = new Duel(RulesWith(recoilPush: 40), one, Holding(slow), 80, 180, 0, 0);
        var hits = new List<HitEvent>();
        for (int t = 0; t <= 30; t++) hits.AddRange(d.Step(t == 2 ? Square : None, t == 0 ? Square : None));
        Assert.Equal(ClashOutcome.BothRecoil, hits[0].Clash);
        Assert.Equal(200, d.Two.XCm);
        Assert.DoesNotContain(hits, h => h.Wall);
    }

    [Fact]
    public void A_wall_collision_is_not_a_hit_of_the_combo()
    {
        var d = Shoving(170);
        var wall = Assert.Single(Run(d, 13, 0), h => h.Wall);
        Assert.False(wall.Landed);
        Assert.False(wall.Flinched);
        Assert.Equal(1, d.Two.ComboHitsTaken);
        Assert.Equal(FeelEvent.Wall, FeelCue.Classify(wall));
        Assert.Contains("hits the wall", wall.ToString());
    }

    [Fact]
    public void A_wall_that_takes_the_last_hp_ends_the_fight()
    {
        var d = Shoving(170);
        d.Two.TakeHit(d.Two.Hp - 8, 0); // 8 HP: the shove leaves 2, the wall takes them
        var hits = Run(d, 30, 0);
        var wall = Assert.Single(hits, h => h.Wall);
        Assert.Equal(2, wall.Damage);
        Assert.Equal(0, wall.DefenderHpAfter);
        Assert.True(d.IsOver);
        Assert.Equal(12, d.Tick - 1); // the fight stopped on the wall's tick
        Assert.Equal(FeelEvent.Ko, FeelCue.Classify(wall));
    }

    // ---------- The kneel ----------

    [Fact]
    public void A_wall_that_exhausts_them_makes_them_kneel_for_kneel_frames()
    {
        var rules = RulesWith();
        var d = Shoving(170);
        d.Two.LoseStamina(d.Two.Stamina - 10); // 10 left (the regen delay is long in these rules)
        var wall = Assert.Single(Run(d, 13, 0), h => h.Wall);
        Assert.Equal(10, wall.StaminaLost);
        Assert.True(wall.Knelt);
        Assert.True(wall.DefenderExhausted);
        Assert.Equal(45, rules.KneelFrames);
        Assert.Equal(rules.KneelFrames, wall.HitstunFrames); // 23 frames of hitstun were left: the kneel is longer
        Assert.Equal(FighterState.Kneel, d.Two.State);
        Assert.Equal(1, d.Two.ComboHitsTaken); // still reeling
        int kneeling = 0;
        while (d.Two.State == FighterState.Kneel)
        {
            kneeling++;
            d.Step(None, None);
        }
        Assert.Equal(rules.KneelFrames, kneeling);
        Assert.Equal(FighterState.Idle, d.Two.State);
        Assert.True(d.Two.IsExhausted, "they stand up before their breath is back");
    }

    [Fact]
    public void A_kneeling_fighter_cant_act_or_escape()
    {
        var d = Shoving(170);
        d.Two.StepsInHitstun = d.Two.JumpsInHitstun = d.Two.DefendsInHitstun = true;
        d.Two.LoseStamina(d.Two.Stamina - 10);
        Run(d, 13, 0);
        Assert.Equal(FighterState.Kneel, d.Two.State);
        var back = MoveInput.Step(StepDirection.Back);
        for (int i = 1; i < 45; i++)
        {
            d.Step(None, Square, MoveInput.None, back);
            Assert.Equal(FighterState.Kneel, d.Two.State);
            Assert.Null(d.Two.Technique);
        }
    }

    [Fact]
    public void The_first_hit_ends_the_kneel_and_an_exhausted_fighter_doesnt_kneel_again()
    {
        // Kneeling from tick 12 to 57; the second shove (pressed on 20) lands on 25 and slams them into the wall again.
        var d = Shoving(170);
        d.Two.LoseStamina(d.Two.Stamina - 10);
        var hits = Run(d, 60, 0, 20);
        var walls = hits.Where(h => h.Wall).ToList();
        Assert.Equal(2, walls.Count);
        Assert.True(walls[0].Knelt);
        var second = hits.Single(h => h.Landed && h.Tick == 25);
        Assert.Equal(30, second.HitstunFrames);
        Assert.False(walls[1].Knelt); // already out of breath: no kneel loop
        Assert.Equal(0, walls[1].StaminaLost);
        Assert.Equal(3, walls[1].Damage);
        Assert.Equal(FighterState.Idle, d.Two.State); // the shove's 30 frames of hitstun (25-54), not the kneel, then free
    }

    [Fact]
    public void The_kneel_lasts_as_long_as_the_stun_had_left_if_that_is_longer()
    {
        // 80 frames of hitstun from tick 5: 73 are left when they hit the wall on tick 12.
        var d = Shoving(170, Shove(hitstun: 80));
        d.Two.LoseStamina(d.Two.Stamina - 10);
        var wall = Assert.Single(Run(d, 13, 0), h => h.Wall);
        Assert.True(wall.Knelt);
        Assert.Equal(73, wall.HitstunFrames);
        Run(d, 72);
        Assert.Equal(FighterState.Kneel, d.Two.State);
        Run(d, 1);
        Assert.Equal(FighterState.Idle, d.Two.State); // free on tick 85, as the hitstun would have been
    }

    [Fact]
    public void A_knock_back_down_into_the_wall_counts_but_they_stay_down()
    {
        var d = Shoving(170, Shove(knockdown: true));
        d.Two.LoseStamina(d.Two.Stamina - 10);
        var hits = Run(d, 13, 0);
        Assert.True(Assert.Single(hits, h => !h.Wall).KnockedDown);
        var wall = Assert.Single(hits, h => h.Wall);
        Assert.False(wall.Knelt);
        Assert.Equal(3, wall.Damage);
        Assert.Equal(10, wall.StaminaLost);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
        Assert.True(d.Two.IsExhausted); // so they can't get up until their stamina is back
    }

    [Fact]
    public void The_wall_rules_are_range_checked()
    {
        Rules? Parse(string key, string value) =>
            RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), (key, value))).Rules;
        Assert.Null(Parse("wall_min_cut", "501"));
        Assert.Null(Parse("wall_stamina_pct", "101"));
        Assert.Null(Parse("wall_damage", "101"));
        Assert.Null(Parse("kneel_frames", "0"));
        Assert.Null(Parse("kneel_frames", "301"));
        Assert.NotNull(Parse("kneel_frames", "300"));
        Assert.NotNull(Parse("wall_min_cut", "0"));
    }

    // ---------- On the real sheets (the 980 cm floor: walls at -490 and 490) ----------

    private static readonly Rules Sheet = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
    private static readonly PoseSheet Poses = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;

    private static Loadout With(Slot slot, string id)
    {
        var l = new Loadout(Book);
        l.Assign(slot, Book.Find(id)!);
        return l;
    }

    /// <summary>Steps (One pressing <paramref name="slot"/> on tick 0) until <paramref name="until"/> or 300 ticks; every event.</summary>
    private static List<HitEvent> RunSheet(Duel d, Slot slot, Func<Duel, bool> until)
    {
        var hits = new List<HitEvent>();
        for (int i = 0; i < 300 && !d.IsOver; i++)
        {
            hits.AddRange(d.Step(d.Tick == 0 ? SlotInput.Press(slot) : None, None));
            if (until(d)) break;
        }
        return hits;
    }

    [Fact]
    public void The_sheet_has_walls_at_20_cm_30_percent_3_damage_and_a_45_frame_kneel()
    {
        Assert.Equal(20, Sheet.WallMinCut);
        Assert.Equal(30, Sheet.WallStaminaPct);
        Assert.Equal(3, Sheet.WallDamage);
        Assert.Equal(45, Sheet.KneelFrames);
        var feel = FeelCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("feel.csv"))).Sheet!;
        Assert.True(feel[FeelEvent.Wall].HitStopFrames > 0);
    }

    [Fact]
    public void Tiesha_zhang_at_the_edge_of_the_floor_slams_them_into_the_wall()
    {
        // 铁砂掌 (50 cm push) from 120 cm: Two at 470 is pushed toward 520, 30 cm past the wall.
        var palm = Book.Find("tiesha_zhang")!;
        var d = new Duel(Sheet, With(Slot.Square, "tiesha_zhang"), new Loadout(Book), 350, 470, 20, null);
        var hits = RunSheet(d, Slot.Square, x => x.Hits.Any(h => h.Wall));
        var hit = Assert.Single(hits, h => h.Landed);
        var wall = Assert.Single(hits, h => h.Wall);
        Assert.Equal(30, wall.StaminaLost);
        Assert.Equal(70, d.Two.Stamina);
        Assert.Equal(Sheet.HpMax - palm.Damage - 3, d.Two.Hp);
        Assert.False(wall.Knelt);
        // Its own 40 frames of hitstun, no more.
        int reeling = d.Tick - 1 - hit.Tick; // hitstun from the hit's tick up to the wall's (the loop counts the wall's)
        while (d.Two.State == FighterState.Hitstun)
        {
            reeling++;
            d.Step(None, None);
        }
        Assert.Equal(palm.HitstunFrames, reeling);
    }

    [Fact]
    public void Stamina_refills_while_kneeling()
    {
        var d = new Duel(Sheet, With(Slot.Square, "tiesha_zhang"), new Loadout(Book), 350, 470, 20, null);
        var palm = Book.Find("tiesha_zhang")!;
        // Out of breath just before the palm lands (so it doesn't refill first).
        for (int i = 0; i < palm.StartupFrames - 1; i++) d.Step(i == 0 ? Square : None, None);
        d.Two.LoseStamina(d.Two.Stamina - 20);
        RunSheet(d, Slot.Square, x => x.Hits.Any(h => h.Wall));
        Assert.Equal(FighterState.Kneel, d.Two.State);
        int atKneel = d.Two.Stamina;
        Assert.Equal(0, atKneel);
        while (d.Two.State == FighterState.Kneel) d.Step(None, None);
        Assert.True(d.Two.Stamina > atKneel, "unlike dizzy, the kneel doesn't stop the stamina refilling");
    }

    [Fact]
    public void A_roar_that_walls_a_dizzy_fighter_out_of_breath_kneels_them_for_the_rest_of_the_dizzy()
    {
        // 狮吼功 from 200 cm: Two at 450 is pushed 80 cm (10 a tick): to the wall in 4 ticks, 20 cut off 2 ticks later. The old
        // dizzying roar (Chan took its dizzy off, Dec 2026; a dizzy move works so still).
        var book = GameDataTests.DizzyRoarBook();
        var roar = book.Find("shihou_gong")!;
        var one = new Loadout(book);
        one.Assign(Slot.Triangle, roar);
        var d = new Duel(Sheet, one, new Loadout(book), 250, 450, roar.QiCost, null);
        for (int i = 0; i < roar.StartupFrames - 1; i++) d.Step(i == 0 ? SlotInput.Press(Slot.Triangle) : None, None);
        d.Two.LoseStamina(d.Two.Stamina - 20);
        var hits = RunSheet(d, Slot.Triangle, x => x.Hits.Any(h => h.Wall));
        var roared = d.Hits.Single(h => h.Landed);
        Assert.True(roared.Dizzied);
        var wall = Assert.Single(hits, h => h.Wall);
        Assert.True(wall.Knelt);
        Assert.Equal(6, wall.Tick - roared.Tick);
        Assert.Equal(Sheet.DizzyFrames - 6, wall.HitstunFrames); // 54: longer than kneel_frames
        Assert.Equal(FighterState.Kneel, d.Two.State);
    }

    [Fact]
    public void The_qinna_throw_into_the_wall_knocks_back_down_and_counts()
    {
        // 小擒拿手 throws 130 cm: caught at 110 cm and dragged out to 140, Two lands far past the wall at 490.
        var d = new Duel(Sheet, With(Slot.R2, "qinna_shou"), new Loadout(Book), 300, 390, 0, null);
        var hits = RunSheet(d, Slot.R2, x => x.Hits.Any(h => h.Wall));
        var thrown = Assert.Single(hits, h => h.Grab == GrabPhase.Thrown);
        Assert.True(thrown.KnockedDown);
        var wall = Assert.Single(hits, h => h.Wall);
        Assert.Equal("qinna_shou", wall.Technique.Id);
        Assert.False(wall.Knelt);
        Assert.Equal(FighterState.KnockedDown, d.Two.State);
    }

    // ---------- The look ----------

    [Fact]
    public void The_kneel_drops_onto_one_knee_pants_and_stands_up_at_the_end()
    {
        Assert.True(Poses.HasKneel);
        var from = Poses.Reeling(HitHeight.Mid);
        var kneel = Poses.Find("kneel@0")!;
        // The first frame is still mostly the reel; by the end of the drop it kneels.
        var first = Poses.Kneel(from, 0, 45);
        Assert.True(System.Math.Abs(first.Pitch(Joint.LegL) - from.Pitch(Joint.LegL)) < 10);
        Assert.Equal(kneel.Pitch(Joint.LegL), Poses.Kneel(from, PoseSheet.KneelDropFrames, 30).Pitch(Joint.LegL));
        Assert.Equal(kneel.Pitch(Joint.KneeR), Poses.Kneel(from, PoseSheet.KneelCycleFrames, 15).Pitch(Joint.KneeR));
        // Breathing: the chest lifts halfway round the breath and bows again a breath later.
        int bowed = Poses.Kneel(from, PoseSheet.KneelCycleFrames, 15).Pitch(Joint.Chest);
        int lifted = Poses.Kneel(from, PoseSheet.KneelCycleFrames + PoseSheet.KneelCycleFrames / 2, 15).Pitch(Joint.Chest);
        Assert.True(lifted < bowed, $"chest {bowed} then {lifted}");
        // The last frame of the kneel is the stance.
        var last = Poses.Kneel(from, 44, 1);
        foreach (Joint j in Enum.GetValues(typeof(Joint)))
            Assert.Equal(Poses.Stance.Pitch(j), last.Pitch(j));
        // The kneel's front thigh is up (so the knee that's down stays down), the back knee bent past square.
        Assert.Equal(1000, FootLift.Of(kneel, out bool right));
        Assert.False(right);
        Assert.True(kneel.Pitch(Joint.KneeR) >= 90);
    }

    [Fact]
    public void The_fighter_shows_the_kneel_pose_in_the_fight()
    {
        var d = Shoving(170);
        d.Two.LoseStamina(d.Two.Stamina - 10);
        Run(d, 13, 0);
        Run(d, 20);
        Assert.Equal(FighterState.Kneel, d.Two.State);
        int since = d.Two.StunTotalFrames - d.Two.StunFramesLeft;
        Assert.Equal(20, since);
        var shown = Poses.PoseAt(d.Two);
        var expected = Poses.Kneel(Poses.Reeling(d.Two.LastHitHeight), since, d.Two.StunFramesLeft);
        foreach (Joint j in Enum.GetValues(typeof(Joint)))
            Assert.Equal((expected.Pitch(j), expected.Yaw(j), expected.Roll(j)), (shown.Pitch(j), shown.Yaw(j), shown.Roll(j)));
    }

    [Theory]
    [InlineData("kneel@0,head,10,0,0", "at least 2 keys")]
    [InlineData("kneel@100,head,10,0,0\nkneel@0,head,20,0,0", "@0 to @99")]
    public void The_pose_sheet_checks_the_kneel_keys(string rows, string expected)
    {
        var text = File.ReadAllText(GameDataTests.SheetPath("poses.csv"));
        text = string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("kneel@"))) + "\n" + rows + "\n";
        var parsed = PoseCsv.Parse(text);
        var errors = parsed.Errors.Concat(parsed.Sheet?.Check(Book.All) ?? new List<string>()).ToList();
        Assert.Contains(errors, e => e.Contains(expected));
    }
}
