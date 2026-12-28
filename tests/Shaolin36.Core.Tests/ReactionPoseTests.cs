using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's reaction polish (Dec 2026; look only): the hit reactions by height, weight and side (mirrored for the attacker's
/// left), the push-back stumble and the wall slam over the hitstun; the fall and its landing, for a knockout too; the natural
/// rise and the kip-up; the tucked rolls turned the way the stick held; and techniques.csv's side column.
/// </summary>
public class ReactionPoseTests
{
    private const string Header = "pose,joint,pitch,yaw,roll\n";

    private static PoseSheet Sheet(string rows)
    {
        var r = PoseCsv.Parse(Header + "stance,chest,0,0,0\ndown,body,-90,0,0\n" + rows);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static Fighter Reeling(HitHeight height, Weight weight, HitSide side, bool pushedBack = false, int frames = 20)
    {
        var f = new Fighter(maxHp: 100);
        f.MarkHitHeight(height);
        f.MarkHitLook(weight, side, pushedBack);
        f.Stun(FighterState.Hitstun, frames);
        return f;
    }

    private static Rules DuelRules(params (string, string)[] extra)
    {
        var all = new List<(string, string)>
        {
            ("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"), ("hp_max", "100"), ("stamina_max", "100"),
            ("stamina_regen_delay", "0"), ("min_distance", "80"), ("start_distance", "100"), ("arena_width", "5000"),
            ("knockback_frames", "8"), ("down_fall_frames", "10"), ("down_min", "20"), ("down_land_frames", "8"),
            ("down_fall_height", "30"), ("down_bounce_height", "8"), ("pushback_min", "50"),
        };
        all.AddRange(extra);
        var r = RulesCsv.Parse(Make.RulesText(all.ToArray()));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Rules!;
    }

    /// <summary>Count <paramref name="f"/>'s stun down to <paramref name="frame"/> frames in.</summary>
    private static void At(Fighter f, int frame)
    {
        while (f.StunTotalFrames - f.StunFramesLeft < frame) f.Tick(SlotInput.None);
    }

    // ---------- the sheet ----------

    [Theory]
    [InlineData("react.high.light.side@0", true)]
    [InlineData("react.low.heavy.middle@100", true)]
    [InlineData("react.head.light.side@0", false)]
    [InlineData("react.high.huge.side@0", false)]
    [InlineData("react.high.light.left@0", false)]
    [InlineData("react.high.light.side@101", false)]
    [InlineData("rise@40", true)]
    [InlineData("kipup@100", true)]
    [InlineData("roll.back@50", true)]
    [InlineData("roll.sideways@50", false)]
    [InlineData("stop@20", true)]
    [InlineData("run@50", true)]
    [InlineData("run@100", false)]
    [InlineData("wall@0", true)]
    [InlineData("pushback@30", true)]
    [InlineData("land@35", true)]
    [InlineData("fall@50", true)]
    [InlineData("die@52", true)]
    public void The_new_key_names_are_checked(string name, bool ok)
    {
        var sheet = PoseCsv.Parse(Header + $"stance,chest,0,0,0\n{name},chest,10,0,0\nrun@0,chest,5,0,0\n").Sheet!;
        var errors = sheet.Check(new List<Technique>());
        if (ok) Assert.DoesNotContain(errors, e => e.Contains($"'{name}'"));
        else Assert.Contains(errors, e => e.Contains($"'{name}'"));
    }

    [Fact]
    public void The_reaction_name_is_its_height_weight_and_side()
    {
        Assert.Equal("react.high.light.side", PoseSheet.ReactionName(HitHeight.High, Weight.Light, HitSide.Right));
        Assert.Equal("react.high.light.side", PoseSheet.ReactionName(HitHeight.High, Weight.Light, HitSide.Left));
        Assert.Equal("react.mid.medium.middle", PoseSheet.ReactionName(HitHeight.Mid, Weight.Energy, HitSide.Middle));
        Assert.Equal("react.low.heavy.middle", PoseSheet.ReactionName(HitHeight.Low, Weight.Heavy, HitSide.Middle));
    }

    // ---------- hit reactions ----------

    [Fact]
    public void A_reaction_snaps_in_on_the_hit_holds_and_eases_back_into_the_stance_by_the_end_of_the_hitstun()
    {
        var sheet = Sheet("react.high.medium.middle@0,head,-40,0,0\nreact.high.medium.middle@50,head,-40,0,0\n");
        var f = Reeling(HitHeight.High, Weight.Medium, HitSide.Middle);
        Assert.Equal(-40, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Head));
        At(f, 9);
        Assert.Equal(-40, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Head));
        At(f, 15);
        int easing = sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Head);
        Assert.InRange(easing, -39, -1);
        At(f, 19);
        Assert.Equal(0, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Head));
    }

    [Fact]
    public void A_side_blow_from_the_left_hand_is_the_right_hands_reaction_mirrored()
    {
        var sheet = Sheet("react.mid.light.side@0,chest,10,-20,15\n");
        var right = sheet.PoseAt(Reeling(HitHeight.Mid, Weight.Light, HitSide.Right), sheet.Stance);
        var left = sheet.PoseAt(Reeling(HitHeight.Mid, Weight.Light, HitSide.Left), sheet.Stance);
        Assert.Equal((10, -20, 15), (right.Pitch(Joint.Chest), right.Yaw(Joint.Chest), right.Roll(Joint.Chest)));
        Assert.Equal((10, 20, -15), (left.Pitch(Joint.Chest), left.Yaw(Joint.Chest), left.Roll(Joint.Chest)));
    }

    [Fact]
    public void Without_its_reaction_a_hit_shows_the_heights_reel_and_a_far_push_shows_the_pushback()
    {
        var sheet = Sheet("hitstun.low,knee_l,50,0,0\npushback@0,chest,-30,0,0\n");
        Assert.Equal(50, sheet.PoseAt(Reeling(HitHeight.Low, Weight.Heavy, HitSide.Right), sheet.Stance).Pitch(Joint.KneeL));
        Assert.Equal(-30, sheet.PoseAt(Reeling(HitHeight.Low, Weight.Heavy, HitSide.Right, pushedBack: true), sheet.Stance).Pitch(Joint.Chest));
    }

    [Fact]
    public void Slammed_into_a_wall_the_wall_keys_play_from_that_frame()
    {
        var sheet = Sheet("react.mid.medium.middle@0,chest,20,0,0\nreact.mid.medium.middle@50,chest,20,0,0\nwall@0,chest,-15,0,0\n");
        var f = Reeling(HitHeight.Mid, Weight.Medium, HitSide.Middle);
        At(f, 4);
        Assert.Equal(20, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Chest));
        f.MarkWall();
        Assert.Equal(4, f.WallFrame);
        Assert.Equal(-15, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Chest));
        // A new stun is a new hit: no wall in it yet.
        f.Stun(FighterState.Hitstun, 20);
        Assert.Equal(-1, f.WallFrame);
    }

    [Fact]
    public void A_landed_hit_records_its_weight_side_and_whether_it_pushes_far()
    {
        var rules = DuelRules();
        var strike = new Technique("hook", "hook", Category.Waigong, Weight.Heavy, false, 5, 3, 10, 0, 0, 5, 0, 7, false, 20, 120,
            knockbackCm: 60, sides: new[] { HitSide.Left });
        var book = new TechniqueBook(new List<Technique> { strike });
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, strike);
        var d = new Duel(rules, mine, new Loadout(book), 0, 100);
        for (int t = 0; t < 10 && d.Two.State != FighterState.Hitstun; t++)
            d.Step(t == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
        Assert.Equal(Weight.Heavy, d.Two.LastHitWeight);
        Assert.Equal(HitSide.Left, d.Two.LastHitSide);
        Assert.True(d.Two.LastHitPushedBack);
    }

    // ---------- falls, landings and the knockout ----------

    [Fact]
    public void A_knockdown_falls_through_its_fall_keys_then_lands_through_its_land_keys_into_down()
    {
        var sheet = Sheet("fall@50,body,-45,0,0\nland@0,body,-90,0,0\nland@0,chest,15,0,0\n");
        var f = new Fighter(maxHp: 100, down: new DownRules(30, 90, 20, 24, 150, fallFrames: 10, riseNaturalFrames: 40, landFrames: 8));
        f.KnockDown();
        Assert.InRange(sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Body), -10, 0); // from the pose it was hit in, one frame on
        while (f.DownFrame < 4) f.Tick(SlotInput.None);
        Assert.Equal(-45, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Body));
        while (f.DownFrame < 10) f.Tick(SlotInput.None);
        var landed = sheet.PoseAt(f, sheet.Stance);
        Assert.Equal((-90, 15), (landed.Pitch(Joint.Body), landed.Pitch(Joint.Chest)));
        while (f.DownFrame < 18) f.Tick(SlotInput.None);
        Assert.Equal(0, sheet.PoseAt(f, sheet.Stance).Pitch(Joint.Chest));
    }

    [Fact]
    public void A_knockout_falls_and_lands_like_a_knockdown_counted_on_after_the_duel_is_over_and_flies_back()
    {
        var rules = DuelRules();
        var strike = new Technique("jab", "jab", Category.Waigong, Weight.Light, false, 5, 3, 10, 0, 0, 5, 0, 500, false, 20, 120,
            knockbackCm: 0);
        var book = new TechniqueBook(new List<Technique> { strike });
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, strike);
        var d = new Duel(rules, mine, new Loadout(book), 0, 100);
        while (!d.IsOver) d.Step(d.Tick == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
        Assert.Equal(0, d.Two.KoFrame);
        int at = d.Two.XCm;
        var sheet = Sheet("fall@50,body,-45,0,0\n");
        Assert.InRange(sheet.PoseAt(d.Two, sheet.Stance).Pitch(Joint.Body), -10, 0); // the pose it was hit in (the stance here)
        int top = 0;
        for (int i = 0; i < 4; i++)
        {
            d.TickOver();
            top = Math.Max(top, d.FallLiftCm(d.Two));
        }
        Assert.Equal(4, d.Two.KoFrame); // fall@50 of a 10-frame fall
        Assert.Equal(-45, sheet.PoseAt(d.Two, sheet.Stance).Pitch(Joint.Body));
        Assert.InRange(top, 25, 30);
        for (int i = 0; i < 30; i++) d.TickOver();
        Assert.Equal(-90, sheet.PoseAt(d.Two, sheet.Stance).Pitch(Joint.Body));
        Assert.Equal(0, d.FallLiftCm(d.Two));
        // At least pushback_min back along the floor, though the jab pushes nothing.
        Assert.InRange(d.Two.XCm - at, 49, 51);
    }

    /// <summary>The real sheets: One throws <paramref name="strike"/> at Two, who defends with <paramref name="defence"/> on their last HP.</summary>
    private static (Duel Duel, PoseSheet Sheet, PoseTracker Tracker) BlockedToDeath(string strike, string defence)
    {
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var book = new TechniqueBook(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        for (int press = 0; press < 90; press++)
        {
            var mine = new Loadout(book);
            mine.Assign(Slot.Triangle, book.Find(strike)!);
            var theirs = new Loadout(book);
            theirs.Assign(Slot.R1, book.Find(defence)!);
            var d = new Duel(rules, mine, theirs, 0, 100, book.Find(strike)!.QiCost);
            d.Two.TakeHit(d.Two.Hp - 1, 0);
            var tracker = new PoseTracker();
            while (!d.IsOver && d.Tick < 120)
            {
                d.Step(d.Tick == 0 ? SlotInput.Press(Slot.Triangle) : SlotInput.None,
                    d.Tick == press ? SlotInput.Press(Slot.R1) : d.Tick > press ? SlotInput.Hold(Slot.R1) : SlotInput.None);
                tracker.Next(d.Two, sheet);
            }
            if (d.Two.IsDown && d.Hits.Any(h => h.Guarded || h.Parry == ParryOutcome.Parried)) return (d, sheet, tracker);
        }
        throw new InvalidOperationException($"{defence} never blocked {strike}");
    }

    [Theory]
    [InlineData("timed_parry")]
    [InlineData("yingqi_gong")]
    public void A_knockout_by_a_blocked_blow_gives_way_where_it_stands_and_drops_face_down(string defence)
    {
        // Chan (2026-12-24): blocking, a heavy or energy blow's last damage left them frozen in their guard.
        var (d, sheet, tracker) = BlockedToDeath("tiesha_zhang", defence);
        Assert.True(d.Two.Collapses);
        Assert.Equal(FeelEvent.Ko, FeelCue.Classify(d.Hits[^1])); // the knockout's slowdown, as any other's
        int at = d.Two.XCm;
        int frames = d.Two.KoFallFrames;
        Assert.Equal(d.Rules.KoCollapseFrames, frames);
        for (int i = 0; i < frames / 2; i++)
        {
            d.TickOver();
            tracker.Next(d.Two, sheet);
            Assert.Equal(0, d.FallLiftCm(d.Two)); // not thrown off its feet
        }
        Assert.True(tracker.Last!.Pitch(Joint.KneeR) > 60, "half-way it is going down on its knee");
        for (int i = 0; i < frames; i++)
        {
            d.TickOver();
            tracker.Next(d.Two, sheet);
        }
        Assert.Equal(90, tracker.Last!.Pitch(Joint.Body)); // face down, and it stays there
        Assert.InRange(d.Two.XCm - at, d.Rules.PushbackMin - 2, d.Rules.PushbackMin + 2); // staggered back, clear of the winner's feet
    }

    [Fact]
    public void No_hit_reaction_flings_the_arms_wide()
    {
        // Chan (2026-12-24): "the hit character just open their arms big wide, looks kinda silly".
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var names = PoseSheet.ReactHeights.SelectMany(h => PoseSheet.ReactWeights.SelectMany(w => PoseSheet.ReactSides.Select(s => $"react.{h}.{w}.{s}")))
            .Append("pushback").Append("wall");
        foreach (var name in names)
        {
            var keys = sheet.TimelineKeys(name);
            Assert.Equal(0, keys[0].Percent); // the snap into the pose on the hit
            foreach (var key in keys)
                Assert.False(key.Pose.Roll(Joint.ArmR) > 40 && key.Pose.Pitch(Joint.ElbowR) < 70 || key.Pose.Roll(Joint.ArmL) > 40 && key.Pose.Pitch(Joint.ElbowL) < 70,
                    $"{name}@{key.Percent} has an arm out wide");
        }
    }

    [Theory]
    [InlineData("stance", true)]
    [InlineData("stance", false)]
    [InlineData("stance.easy", true)]
    [InlineData("stance.thin", true)]
    [InlineData("stance.thin", false)]
    [InlineData("stance.medium", false)]
    [InlineData("stance.skillful", true)]
    [InlineData("stance.boss", false)]
    public void Parried_or_clashed_it_reels_from_the_waist_up_and_flows_back_into_its_own_stance(string stance, bool parried)
    {
        // Chan (2026-12-26): "looked like a tumbler shaking front and back"; the legs stay, the hands are flung open off a parry,
        // "not static but flow back to enemy idle stance naturally".
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!.WithStance(stance);
        var none = new Loadout(new TechniqueBook(new List<Technique>()));
        var d = new Duel(DuelRules(), none, none, 0, 120);
        var tracker = new PoseTracker { HitReturnFrames = 20 };
        tracker.Next(d.Two, sheet);
        int frames = parried ? 30 : 40;
        d.Two.Stun(FighterState.Stagger, frames);
        if (parried) d.Two.MarkParried();
        Assert.Equal(parried, d.Two.WasParried);
        Pose last = tracker.Next(d.Two, sheet);
        int Lean(Pose p) => p.Pitch(Joint.Chest) + p.Pitch(Joint.Hips);
        int widest = 0, still = 0, leanTurns = 0, way = 0, extreme = Lean(last);
        for (int i = 1; i < frames + 20; i++)
        {
            d.Step(SlotInput.None, SlotInput.None);
            var p = tracker.Next(d.Two, sheet);
            foreach (var j in Pose.LegJoints) Assert.Equal((sheet.Stance.Pitch(j), sheet.Stance.Yaw(j)), (p.Pitch(j), p.Yaw(j)));
            Assert.Equal(sheet.Stance.Yaw(Joint.Hips), p.Yaw(Joint.Hips));
            if (i < frames && p.SameAngles(last)) still++;
            // Back, forward again and at rest: a sway of 4 degrees or more the other way counts.
            int sway = Lean(p) - extreme;
            if (Math.Sign(sway) == way) extreme = Lean(p);
            else if (Math.Abs(sway) >= 4) { way = Math.Sign(sway); extreme = Lean(p); leanTurns++; }
            widest = Math.Max(widest, p.Roll(Joint.ArmR));
            last = p;
        }
        Assert.True(still <= 3, $"{still} frozen frames");
        Assert.True(leanTurns <= 3, $"rocks {leanTurns} times");
        if (parried) Assert.True(widest >= 80, $"the hand is flung only {widest} degrees out");
        for (int i = 0; i < 4; i++) { d.Step(SlotInput.None, SlotInput.None); last = tracker.Next(d.Two, sheet); }
        Assert.True(last.SameAngles(sheet.Stance), "back in its own stance");
        // Any other stagger isn't a parry's.
        d.Two.Stun(FighterState.Stagger, 24);
        Assert.False(d.Two.WasParried);
    }

    [Fact]
    public void The_landing_bounces_down_bounce_height_off_the_floor()
    {
        var rules = DuelRules();
        var d = new Duel(rules, new Loadout(new TechniqueBook(new List<Technique>())), new Loadout(new TechniqueBook(new List<Technique>())), 0, 300);
        d.Two.KnockDown();
        int top = 0;
        while (d.Two.DownFrame < 10) d.Step(SlotInput.None, SlotInput.None);
        Assert.Equal(0, d.FallLiftCm(d.Two));
        while (d.Two.DownFrame < 18)
        {
            d.Step(SlotInput.None, SlotInput.None);
            top = Math.Max(top, d.FallLiftCm(d.Two));
        }
        Assert.Equal(8, top);
        Assert.Equal(0, d.FallLiftCm(d.Two));
    }

    // ---------- rising and rolling ----------

    [Fact]
    public void The_natural_rise_and_the_kip_up_play_their_own_keys_from_down_into_the_stance()
    {
        var sheet = Sheet("rise@50,knee_l,90,0,0\nkipup@50,body,-140,0,0\n");
        var slow = new Fighter(maxHp: 100, down: new DownRules(5, 10, 20, 24, 150, riseNaturalFrames: 40));
        slow.KnockDown();
        while (slow.State == FighterState.KnockedDown) slow.Tick(SlotInput.None);
        Assert.True(slow.RisesNaturally);
        Assert.Equal(40, slow.GetUpTotalFrames);
        while (slow.GetUpFrame < 19) slow.Tick(SlotInput.None);
        Assert.Equal(90, sheet.PoseAt(slow, sheet.Stance).Pitch(Joint.KneeL));

        var quick = new Fighter(maxHp: 100, down: new DownRules(5, 10, 20, 24, 150, riseNaturalFrames: 40));
        quick.KnockDown();
        while (quick.State == FighterState.KnockedDown) quick.Tick(SlotInput.Press(Slot.Square));
        Assert.False(quick.RisesNaturally);
        Assert.Equal(20, quick.GetUpTotalFrames);
        while (quick.GetUpFrame < 9) quick.Tick(SlotInput.None);
        Assert.Equal(-140, sheet.PoseAt(quick, sheet.Stance).Pitch(Joint.Body));
        while (quick.State == FighterState.Rising) quick.Tick(SlotInput.None);
        Assert.True(quick.CanAct);
    }

    [Theory]
    [InlineData(-100, 0, false, 0)]     // straight back: as posed
    [InlineData(0, 100, false, 90)]     // right: its back to the right, turned to its left
    [InlineData(0, -100, false, -90)]   // left
    [InlineData(-100, 100, false, 45)]
    [InlineData(100, 0, true, 0)]       // straight forward: as posed
    [InlineData(100, 100, true, -45)]   // forward and right: turned to its right
    public void A_roll_turns_its_keys_the_way_the_stick_held(int forward, int right, bool posedForward, int turn)
    {
        Assert.Equal(turn, PoseSheet.RollTurn(forward, right, posedForward));
    }

    // ---------- techniques.csv side ----------

    [Theory]
    [InlineData("r", HitSide.Right)]
    [InlineData("left", HitSide.Left)]
    [InlineData("中", HitSide.Middle)]
    [InlineData("", HitSide.Middle)]
    public void The_side_column_reads_the_attackers_hand(string cell, HitSide side)
    {
        var text = TechniqueCsvText(cell);
        var r = TechniqueCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(side, r.Techniques[0].Side);
    }

    [Fact]
    public void An_unknown_side_is_an_error_and_the_game_sheet_gives_the_strikes_theirs()
    {
        Assert.Contains(TechniqueCsv.Parse(TechniqueCsvText("up")).Errors, e => e.Contains("unknown side 'up'"));
        var game = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        Technique T(string id) => game.Single(t => t.Id == id);
        Assert.Equal(HitSide.Right, T("luohan_quan_1").Side);
        Assert.Equal(HitSide.Left, T("luohan_quan_4").Side);
        Assert.Equal(HitSide.Middle, T("huxing_quan_1").Side);
        // Chan's check (2026-12-14): 扫堂腿 1 and the charged sweep from the right, the back sweep (2) from the left.
        Assert.Equal(HitSide.Right, T("saotang_tui_1").Side);
        Assert.Equal(HitSide.Left, T("saotang_tui_2").Side);
        Assert.Equal(HitSide.Right, T("saotang_tui_c").Side);
        Assert.Equal(HitSide.Left, T("longzhua_shou").SideOfStrike(0));
        Assert.Equal(HitSide.Right, T("longzhua_shou").SideOfStrike(2));
    }

    private static string TechniqueCsvText(string side) =>
        "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,height,side\n"
        + $"jab,jab,waigong,light,false,5,3,10,0,0,5,0,7,false,20,120,,0,0,mid,{side}\n";

    // ---------- the game's sheet ----------

    [Fact]
    public void The_game_sheet_has_every_reaction_and_the_falls_rises_and_rolls()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var sheet = r.Sheet!;
        foreach (var h in PoseSheet.ReactHeights)
            foreach (var w in PoseSheet.ReactWeights)
                foreach (var s in PoseSheet.ReactSides)
                    Assert.True(sheet.TimelineKeys($"react.{h}.{w}.{s}").Count >= 2, $"react.{h}.{w}.{s}");
        foreach (var t in PoseSheet.Timelines) Assert.True(sheet.HasTimeline(t), t);
        Assert.True(sheet.HasRun);
        Assert.Equal(0, sheet.TimelineKeys("react.high.light.side")[0].Percent); // snaps in on the hit
    }
}
