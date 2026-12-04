using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's 三路 (Dec 2026): every hit lands 上路 (the head), 中路 (the body) or 下路 (the legs). A standing fighter reels its own
/// way for each (look only), and a 下路 strike also hits a fighter lying down, which the monk and the master now do. The new
/// weights are on the sheet too. Played on the real sheets.
/// </summary>
public class HitHeightTests
{
    private static readonly Rules Rules = RulesCsv.Parse(string.Join("\n",
        File.ReadAllLines(GameDataTests.SheetPath("rules.csv")).Select(l => l.StartsWith("opponent_ready,") ? "opponent_ready,0,test" : l))).Rules!;
    private static readonly List<Technique> Sheet = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
    private static readonly TechniqueBook Book = new(Sheet);

    private static Technique T(string id) => Book.Find(id)!;

    private static Loadout With(Slot slot, string id)
    {
        var l = new Loadout(Book);
        l.Assign(slot, T(id));
        return l;
    }

    // ---------- The sheet ----------

    [Fact]
    public void Chans_heights_and_weights_are_on_the_sheet()
    {
        var want = new Dictionary<string, (Weight weight, HitHeight height)>
        {
            ["luohan_quan_1"] = (Weight.Light, HitHeight.Mid),
            ["luohan_quan_2"] = (Weight.Light, HitHeight.Mid),
            ["luohan_quan_3"] = (Weight.Light, HitHeight.Mid),
            ["luohan_quan_4"] = (Weight.Medium, HitHeight.Mid),
            ["huxing_quan_1"] = (Weight.Medium, HitHeight.Low),
            ["huxing_quan_2"] = (Weight.Light, HitHeight.Mid),
            ["huxing_quan_3"] = (Weight.Light, HitHeight.Mid),
            ["tiesha_zhang"] = (Weight.Heavy, HitHeight.Mid),
            ["shihou_gong"] = (Weight.Energy, HitHeight.Mid),
            ["fengxue"] = (Weight.Medium, HitHeight.Mid),
            ["wuxiang_zhi_1"] = (Weight.Light, HitHeight.High),
            ["wuxiang_zhi_2"] = (Weight.Light, HitHeight.High),
            ["qinna_shou"] = (Weight.Medium, HitHeight.Mid),
        };
        foreach (var (id, (weight, height)) in want)
        {
            Assert.Equal(weight, T(id).Weight);
            Assert.Equal(height, T(id).Height);
        }
        var claw = T("longzhua_shou");
        Assert.Equal(Weight.Light, claw.Weight);
        Assert.Equal(new[] { HitHeight.Mid, HitHeight.High, HitHeight.Low }, claw.Heights);
        // Every move that hits says where.
        Assert.All(Sheet.Where(t => t.ReachCm > 0), t => Assert.True(t.HasHeight, $"{t.Id} has no height"));
    }

    // ---------- Reading the column ----------

    private const string Head =
        "id,name,category,weight,weapon,startup,active,recovery,clash_window,perfect_clash,stamina,qi,damage,clashable,hitstun,reach,next,chain_window,perfect_parry,hold,grab_hits,height\n";

    private static TechniqueCsv.Result Row(string height, int reach = 100) =>
        TechniqueCsv.Parse(Head + $"a,a,waigong,light,false,5,3,10,0,0,5,0,5,true,10,{reach},,0,0,,,{height}\n");

    [Theory]
    [InlineData("上路", HitHeight.High)]
    [InlineData("high", HitHeight.High)]
    [InlineData("中", HitHeight.Mid)]
    [InlineData("mid", HitHeight.Mid)]
    [InlineData("下路", HitHeight.Low)]
    [InlineData("LOW", HitHeight.Low)]
    public void The_height_reads_in_chinese_or_english(string cell, HitHeight expected)
    {
        var r = Row(cell);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(expected, r.Techniques[0].Height);
        Assert.True(r.Techniques[0].HasHeight);
    }

    [Fact]
    public void No_height_is_mid_and_a_low_strike_hits_the_floor()
    {
        var none = Row("").Techniques[0];
        Assert.False(none.HasHeight);
        Assert.Equal(HitHeight.Mid, none.Height);
        Assert.False(none.HitsDown);
        Assert.True(Row("下路").Techniques[0].HitsDown);
    }

    [Fact]
    public void Bad_heights_are_rejected()
    {
        Assert.Contains(Row("sideways").Errors, e => e.Contains("unknown height"));
        Assert.Contains(Row("上路", reach: 0).Errors, e => e.Contains("'height' is set but 'reach' is 0"));
        Assert.Contains(Row("上路;中路").Errors, e => e.Contains("only a multi-strike grab"));
    }

    [Fact]
    public void A_multi_strike_grab_gives_one_height_per_strike()
    {
        string Grab(string heights) => Head + $"g,g,qinna,light,false,10,4,30,0,0,15,0,7,false,10,100,,0,0,45,3,{heights}\n";
        var r = TechniqueCsv.Parse(Grab("中;上;下"));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var g = r.Techniques[0];
        Assert.Equal(HitHeight.Mid, g.HeightOfStrike(0));
        Assert.Equal(HitHeight.High, g.HeightOfStrike(1));
        Assert.Equal(HitHeight.Low, g.HeightOfStrike(2));
        Assert.False(g.HitsDown); // a grab never catches a fighter on the floor
        Assert.Contains(TechniqueCsv.Parse(Grab("中;上")).Errors, e => e.Contains("strikes 3 times"));
        var one = TechniqueCsv.Parse(Grab("上")).Techniques[0];
        Assert.Equal(HitHeight.High, one.HeightOfStrike(2)); // one height covers every strike
    }

    // ---------- In a duel ----------

    /// <summary>One presses <paramref name="slot"/> on tick 0 with Two <paramref name="apart"/> cm away; the first hit that lands.</summary>
    private static (Duel duel, HitEvent hit) Strike(string id, int apart, Slot slot = Slot.Square)
    {
        var d = new Duel(Rules, With(slot, id), new Loadout(Book), 0, apart);
        for (int t = 0; t < 120; t++)
        {
            var hits = d.Step(t == 0 ? SlotInput.Press(slot) : SlotInput.None, SlotInput.None);
            var hit = hits.FirstOrDefault(h => h.Landed);
            if (hit != null) return (d, hit);
        }
        throw new Xunit.Sdk.XunitException($"{id} never landed");
    }

    [Theory]
    [InlineData("wuxiang_zhi_1", 90, HitHeight.High)]
    [InlineData("luohan_quan_1", 110, HitHeight.Mid)]
    [InlineData("huxing_quan_1", 200, HitHeight.Low)]
    public void A_landed_hit_records_where_it_struck(string id, int apart, HitHeight expected)
    {
        var (d, hit) = Strike(id, apart);
        Assert.False(hit.DownHit);
        Assert.Equal(expected, d.Two.LastHitHeight);
        Assert.Equal(FighterState.Hitstun, d.Two.State);
    }

    [Fact]
    public void Each_longzhua_strike_records_its_own_height()
    {
        var d = new Duel(Rules, With(Slot.R2, "longzhua_shou"), new Loadout(Book), 0, 90);
        var seen = new List<HitHeight>();
        for (int t = 0; t < 240 && seen.Count < 3; t++)
        {
            var press = t % 15 == 0 ? SlotInput.Press(Slot.R2) : SlotInput.None;
            foreach (var h in d.Step(press, SlotInput.None))
                if (h.Grab == GrabPhase.Strike) seen.Add(d.Two.LastHitHeight);
        }
        Assert.Equal(new[] { HitHeight.Mid, HitHeight.High, HitHeight.Low }, seen);
    }

    // ---------- Poses ----------

    private static PoseSheet Poses(string extra)
    {
        var text = "pose,joint,pitch,yaw,roll\n";
        int n = 1;
        foreach (var name in PoseSheet.BasePoses) text += $"{name},chest,{n++},0,0\n";
        text += "waigong.windup,arm_r,-40,0,10\nwaigong.strike,arm_r,90,0,-8\n" + extra;
        var r = PoseCsv.Parse(text);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    [Fact]
    public void Reeling_shows_the_pose_for_where_the_hit_struck_or_plain_hitstun()
    {
        var sheet = Poses("hitstun.high,head,-45,0,0\nhitstun.low,leg_l,30,0,0\n");
        Pose Reeling(HitHeight h)
        {
            var f = new Fighter();
            f.MarkHitHeight(h);
            f.Stun(FighterState.Hitstun, 10);
            return sheet.PoseAt(f);
        }
        Assert.Same(sheet.Find("hitstun.high"), Reeling(HitHeight.High));
        Assert.Same(sheet.Find("hitstun.low"), Reeling(HitHeight.Low));
        Assert.Same(sheet.Find("hitstun"), Reeling(HitHeight.Mid)); // no hitstun.mid on this sheet
    }

    [Fact]
    public void A_hit_on_the_floor_flinches_then_eases_back_to_lying()
    {
        var sheet = Poses("down_hit,chest,40,0,0\n");
        var downHit = sheet.Find("down_hit")!;
        var down = sheet.Find("down")!;
        Assert.Same(downHit, sheet.LyingHit(0));
        Assert.Same(downHit, sheet.LyingHit(PoseSheet.DownHitHoldFrames - 1));
        var between = sheet.LyingHit(PoseSheet.DownHitHoldFrames + PoseSheet.DownHitEaseFrames / 2);
        Assert.InRange(between.Pitch(Joint.Chest), down.Pitch(Joint.Chest) + 1, downHit.Pitch(Joint.Chest) - 1);
        Assert.Same(down, sheet.LyingHit(PoseSheet.DownHitHoldFrames + PoseSheet.DownHitEaseFrames));

        // Through a fighter: knocked down (no fall), then hit.
        var f = new Fighter(down: new DownRules(20, 90, 20, 24, 150));
        f.KnockDown();
        Assert.Same(down, sheet.PoseAt(f));
        f.TakeDownHit();
        Assert.Same(downHit, sheet.PoseAt(f));
    }

    [Fact]
    public void The_game_sheet_has_a_pose_for_each_height_and_the_floor_hit()
    {
        var r = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        foreach (var name in new[] { "hitstun.high", "hitstun.mid", "hitstun.low", "down_hit" }) Assert.NotNull(r.Sheet!.Find(name));
    }

    // ---------- Opponents strike you on the floor ----------

    private static BrainStyle Style(int downHit) =>
        new("test", "test", 12, 20, 0, 0, 100, 0, 0, 0, 0, 0, 0, downHit: downHit);

    /// <summary>You (One) knocked down 200 cm from a brain (Two) with 虎形拳 on □; every hit until you're up again.</summary>
    private static List<HitEvent> KnockedDownBefore(int downHit)
    {
        var d = new Duel(Rules, new Loadout(Book), With(Slot.Square, "huxing_quan_1"), 0, 200);
        var brain = new Brain(Style(downHit), 1);
        d.One.KnockDown();
        var hits = new List<HitEvent>();
        for (int t = 0; t < 300 && d.One.State == FighterState.KnockedDown; t++)
        {
            var b = brain.Think(d, Side.Two);
            hits.AddRange(d.Step(SlotInput.None, b.Slots, MoveInput.None, b.Move));
        }
        Assert.NotEqual(FighterState.KnockedDown, d.One.State);
        return hits;
    }

    [Fact]
    public void A_brain_with_down_hit_pounces_on_you_lying_down_once_and_doesnt_chain_over_you()
    {
        var hits = KnockedDownBefore(100);
        var hit = Assert.Single(hits);
        Assert.Equal(Side.Two, hit.Attacker);
        Assert.Equal("huxing_quan_1", hit.Technique.Id);
        Assert.True(hit.Landed && hit.DownHit);
    }

    [Fact]
    public void A_brain_without_it_waits_for_you_to_stand()
    {
        Assert.Empty(KnockedDownBefore(0));
    }

    [Fact]
    public void The_brain_sheet_has_the_novice_never_strike_you_on_the_floor_and_the_others_do()
    {
        var brains = BrainCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("brains.csv"))).Sheet!;
        Assert.Equal(0, brains.Find("novice")!.DownHit);
        Assert.True(brains.Find("monk")!.DownHit > 0);
        Assert.True(brains.Find("master")!.DownHit > brains.Find("monk")!.DownHit);
    }
}
