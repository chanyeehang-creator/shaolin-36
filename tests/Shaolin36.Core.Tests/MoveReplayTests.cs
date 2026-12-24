using System.IO;
using System.Linq;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>The hand studio's replay: a move recorded tick by tick as the game plays it, from the game's own sheets.</summary>
public class MoveReplayTests
{
    private static Rules GameRules() => RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;

    private static System.Collections.Generic.IReadOnlyList<Technique> GameTechniques() =>
        TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;

    private static PoseSheet GamePoses() => PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;

    [Fact]
    public void ALaterHitReplaysFromTheStringsFirst()
    {
        var techniques = GameTechniques();
        Assert.Equal("luohan_quan_1", MoveReplay.StringStart(techniques, "luohan_quan_3")!.Id);
        Assert.Equal("tiesha_zhang", MoveReplay.StringStart(techniques, "tiesha_zhang")!.Id);
        Assert.Null(MoveReplay.StringStart(techniques, "stance"));
    }

    [Fact]
    public void AStringPlaysEveryHitThenSettles()
    {
        var techniques = GameTechniques();
        var first = techniques.First(t => t.Id == "luohan_quan_1");
        var frames = MoveReplay.Record(GameRules(), techniques, first, GamePoses(), tailTicks: 20);
        Assert.StartsWith("hit 1 wind-up 1/", frames[0].Label);
        int hits = 1;
        for (var t = first; t.HasNext; t = techniques.First(x => x.Id == t.Next)) hits++;
        for (int h = 1; h <= hits; h++)
            Assert.Contains(frames, f => f.Label.StartsWith($"hit {h} HIT"));
        Assert.Contains(frames, f => f.Active);
        // the last 20 frames are standing: done, no hit frames
        Assert.All(frames.Skip(frames.Count - 20), f => Assert.False(f.Active));
        Assert.StartsWith("done", frames[frames.Count - 1].Label);
        // the strike moves the fighter forward, toward the opponent, who stands ahead
        Assert.True(frames.Max(f => f.ForwardCm) > 0);
        Assert.True(frames[0].FoeForwardCm > 0);
    }

    [Fact]
    public void ItShowsThePosesOfTheSheetGiven()
    {
        var techniques = GameTechniques();
        var first = techniques.First(t => t.Id == "tiesha_zhang");
        var sheet = GamePoses();
        var strike = sheet.Find("tiesha_zhang.strike")!;
        // an edit: the strike pose's chest turned 30 degrees more
        var edited = strike.With(Joint.Chest, strike.Pitch(Joint.Chest), strike.Yaw(Joint.Chest) + 30, strike.Roll(Joint.Chest));
        var editedSheet = new PoseSheet(sheet.Names.Select(n => n == edited.Name ? edited : sheet.Find(n)!));
        var plain = MoveReplay.Record(GameRules(), techniques, first, sheet);
        var withEdit = MoveReplay.Record(GameRules(), techniques, first, editedSheet);
        Assert.Equal(plain.Count, withEdit.Count);
        int hit = plain.FindIndex(f => f.Active);
        Assert.Equal(plain[hit].Pose.Yaw(Joint.Chest) + 30, withEdit[hit].Pose.Yaw(Joint.Chest));
        Assert.Equal(plain[hit].Label, withEdit[hit].Label);
    }

    [Fact]
    public void AGrabRecordsItsHoldAgainstTheOpponent()
    {
        var techniques = GameTechniques();
        var grab = techniques.First(t => t.IsGrab);
        var frames = MoveReplay.Record(GameRules(), techniques, grab, GamePoses());
        Assert.Contains(frames, f => f.Label.StartsWith("hold"));
        Assert.Contains(frames, f => f.Label.Contains("cm apart"));
    }

    [Fact]
    public void AJumpRisesOffTheFloor()
    {
        var techniques = GameTechniques();
        var jump = techniques.FirstOrDefault(t => t.IsJump);
        if (jump == null) return;
        var frames = MoveReplay.Record(GameRules(), techniques, jump, GamePoses());
        Assert.True(frames.Max(f => f.UpCm) > 100);
        Assert.Equal(0, frames[frames.Count - 1].UpCm);
    }
}

/// <summary>Chan (2026-12-08): the head locks on to the opponent through 扫堂腿 only (techniques.csv head_lock), look only.</summary>
public class HeadLockTests
{
    private static System.Collections.Generic.IReadOnlyList<Technique> GameTechniques() =>
        TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;

    private static System.Collections.Generic.List<ReplayFrame> Play(string id)
    {
        var techniques = GameTechniques();
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        return MoveReplay.Record(rules, techniques, techniques.First(t => t.Id == id), sheet);
    }

    [Fact]
    public void OnlyTheSaotangMovesLockTheHead()
    {
        Assert.Equal(new[] { "saotang_tui_1", "saotang_tui_2", "saotang_tui_4a", "saotang_tui_c" }, // (not 4b: its posed head is the one shown)
            GameTechniques().Where(t => t.HeadLock).Select(t => t.Id).OrderBy(x => x).ToArray());
        Assert.All(Play("luohan_quan_1"), f => Assert.Equal(0, f.HeadLock));
    }

    [Fact]
    public void ItEasesInStaysOnThroughTheChainAndLetsGoAsTheBodySettles()
    {
        var frames = Play("saotang_tui_1");
        Assert.Equal((1000 + PoseTracker.HeadLockEaseIn - 1) / PoseTracker.HeadLockEaseIn, frames[0].HeadLock);
        Assert.Equal(1000, frames[PoseTracker.HeadLockEaseIn].HeadLock);
        // kick 1 chains into kick 2 without a dip
        int kick2 = frames.FindIndex(f => f.Label.StartsWith("hit 2"));
        int lastHit = frames.FindLastIndex(f => f.Active);
        for (int i = PoseTracker.HeadLockEaseIn; i <= lastHit + 20; i++) Assert.Equal(1000, frames[i].HeadLock);
        Assert.True(kick2 > 0);
        // it lets go over the last recovery frames, a little each frame, and is off once it stands
        int done = frames.FindIndex(f => f.Label.StartsWith("done"));
        Assert.Equal(0, frames[done].HeadLock);
        for (int i = lastHit + 21; i < done; i++) Assert.True(frames[i].HeadLock <= frames[i - 1].HeadLock);
    }

    [Fact]
    public void TheRulesSetHowFarItTurns()
    {
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        Assert.Equal(80, rules.HeadLockTurn);
        Assert.Equal(150, rules.HeadLockBehind);
    }
}

/// <summary>
/// Chan (2026-12-08): 打穴冲指's recovery settles straight into the idle stance (no guarded-stance key); a landed hit, which
/// ends the move early (hit_recovery), plays the same recovery over the frames it has left, so it never jumps into the stance.
/// </summary>
public class HitRecoveryPoseTests
{
    private static int Change(Pose a, Pose b) => System.Enum.GetValues<Joint>().Where(j => !Pose.IsHand(j))
        .Sum(j => System.Math.Abs(a.Pitch(j) - b.Pitch(j)) + System.Math.Abs(a.Yaw(j) - b.Yaw(j)) + System.Math.Abs(a.Roll(j) - b.Roll(j)));

    [Fact]
    public void ALandedThrustSettlesIntoTheStanceAsItEnds()
    {
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        Assert.DoesNotContain(sheet.Names, n => n.StartsWith("fengxue.recovery@35"));
        var frames = MoveReplay.Record(rules, techniques, techniques.First(t => t.Id == "fengxue"), sheet, 2);
        int done = frames.FindIndex(f => f.Label.StartsWith("done"));
        int first = frames.FindIndex(f => f.Label.Contains("recovery"));
        Assert.True(done - first < 60, "the hit landed, so the recovery is cut short");
        Assert.True(frames[done - 1].Pose.SameAngles(sheet.Stance), "it reaches the stance on the move's last frame");
        for (int i = first; i <= done; i++)
            Assert.True(Change(frames[i - 1].Pose, frames[i].Pose) <= 120, $"frame {i + 1} jumps {Change(frames[i - 1].Pose, frames[i].Pose)}");
    }

    [Fact]
    public void AMissTakesItsWholeRecoveryIntoTheStance()
    {
        var techniques = TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques;
        var rules = RulesCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("rules.csv"))).Rules!;
        var sheet = PoseCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("poses.csv"))).Sheet!;
        var book = new TechniqueBook(techniques);
        var thrust = book.Find("fengxue")!;
        var mine = new Loadout(book);
        mine.Assign(Slot.Square, thrust);
        var d = new Shaolin36.Core.Combat.Duel(rules, mine, new Loadout(book), 0, 900);
        var tracker = new PoseTracker();
        var shown = new System.Collections.Generic.List<(FighterState state, Pose pose)>();
        for (int tick = 0; tick < 200; tick++)
        {
            d.Step(tick == 0 ? SlotInput.Press(Slot.Square) : SlotInput.None, SlotInput.None);
            if (tick > 0 && !d.One.State.IsInMove()) break;
            shown.Add((d.One.State, tracker.Next(d.One, sheet)));
        }
        Assert.Equal(thrust.RecoveryFrames, shown.Count(s => s.state == FighterState.Recovery));
        Assert.True(shown[shown.Count - 1].pose.SameAngles(sheet.Stance));
        for (int i = shown.FindIndex(s => s.state == FighterState.Recovery) + 1; i < shown.Count; i++)
            Assert.True(Change(shown[i - 1].pose, shown[i].pose) <= 60, $"recovery tick {i} jumps");
    }
}
