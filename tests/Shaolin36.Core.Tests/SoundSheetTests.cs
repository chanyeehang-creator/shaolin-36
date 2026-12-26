using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Xunit;

namespace Shaolin36.Core.Tests;

/// <summary>
/// Chan's recorded sounds (2026-12-14; game/data/sounds.csv): hits by weight, block, parry, a strike's whoosh by weight, 纵云梯
/// and 瞬身术's own sounds, the room climb's music; each play at a random pitch, ±2 semitones.
/// </summary>
public class SoundSheetTests
{
    private const string Header = "id,file,start,lead,volume,pitch,note\n";
    private const string FullHeader = "id,file,start,lead,volume,pitch,end,steps,note\n";

    private static SoundSheet RealSheet()
    {
        var r = SoundCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("sounds.csv")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        return r.Sheet!;
    }

    private static readonly TechniqueBook Book =
        new(TechniqueCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("techniques.csv"))).Techniques);

    private static FeelSheet RealFeel() => FeelCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("feel.csv"))).Sheet!;

    [Fact]
    public void The_real_sheet_passes_its_files_are_there_and_it_fits_the_moves_and_the_feel_sheet()
    {
        var sheet = RealSheet();
        var audio = Path.Combine(Path.GetDirectoryName(GameDataTests.SheetPath("sounds.csv"))!, "..", "audio");
        Assert.All(sheet.All, f => Assert.True(File.Exists(Path.Combine(audio, f.File)), $"{f.Id}: {f.File} is missing"));
        Assert.Empty(sheet.Check(Book.All, RealFeel()));
        foreach (var id in new[] { SoundSheet.HitLight, SoundSheet.HitMedium, SoundSheet.HitHeavy, SoundSheet.Block, SoundSheet.Parry,
                     SoundSheet.WhooshLight, SoundSheet.WhooshMedium, SoundSheet.WhooshHeavy, SoundSheet.MusicFight, SoundSheet.MusicFightDeep, SoundSheet.MusicTitle, "zongyun_ti", "qinggong_dash" })
            Assert.True(sheet.Has(id), id);
        Assert.Equal(2, sheet.Of(SoundSheet.WhooshMedium).Count); // punch whoosh 1 and 3
        Assert.Equal(2, sheet.Of(SoundSheet.WhooshHeavy).Count);  // punch whoosh 4 and 5
    }

    [Fact]
    public void Floors_11_to_20_have_their_own_music_and_the_floors_before_keep_theirs()
    {
        var run = Shaolin36.Core.Runs.RunCsv.Parse(File.ReadAllText(GameDataTests.SheetPath("run.csv"))).Sheet!;
        for (int chamber = 0; chamber <= run.Fights; chamber++)
            Assert.Equal(chamber >= 11 ? SoundSheet.MusicFightDeep : SoundSheet.MusicFight, run.MusicOf(chamber));
    }

    [Fact]
    public void Every_sound_effect_plays_at_a_random_pitch_two_semitones_either_way_and_the_music_at_its_own()
    {
        // Chan: semitones, not percent; 5 changed the speed too much, so 2. The finisher, the 炼气 sounds and the qi attack
        // play as recorded (Chan, 2026-12-14).
        var sheet = RealSheet();
        var asRecorded = new[] { "finisher", "lianqi", "lianqi_buff", "lianqi_heal", "shihou_gong", "jog_steps", "run_steps",
            "perfect_clash", "stun_break" }; // and (Chan, Dec 2026) the perfect clash and the stun break
        Assert.All(sheet.All.Where(f => !f.Id.StartsWith("music_") && !asRecorded.Contains(f.Id) && !SoundSheet.Menus.Contains(f.Id)), f => Assert.Equal(2, f.PitchSemitones));
        Assert.All(asRecorded, id => Assert.Equal(0, sheet.Of(id).Single().PitchSemitones));
        Assert.Equal(0, sheet.Of(SoundSheet.MusicFight).Single().PitchSemitones);
        Assert.Equal(0, sheet.Of(SoundSheet.MusicFightDeep).Single().PitchSemitones);
        Assert.Equal(0, sheet.Of(SoundSheet.MusicTitle).Single().PitchSemitones);   // the opening theme (Chan, 2026-12-22)
        // The menus' (Chan's sound brief, 2026-12-25): each has its row; the ones heard most vary by 1, the others not at all.
        Assert.All(SoundSheet.Menus, id => Assert.Equal(id is "ui_move" or "ui_back" or "ui_page" ? 1 : 0, sheet.Of(id).Single().PitchSemitones));
        Assert.Equal(1.0, SoundFile.SpeedOf(0), 6);
        Assert.Equal(2.0, SoundFile.SpeedOf(12), 6);   // an octave up: twice as fast
        Assert.InRange(SoundFile.SpeedOf(2), 1.12, 1.123);
        Assert.InRange(SoundFile.SpeedOf(-2), 0.890, 0.891);
    }

    [Fact]
    public void The_feel_sheet_plays_the_recordings_for_hits_blocks_and_parries()
    {
        var feel = RealFeel();
        Assert.Equal(FeelSound.Hit, feel[FeelEvent.Hit].Sound);
        Assert.Equal(FeelSound.Hit, feel[FeelEvent.HeavyHit].Sound);
        Assert.Equal(FeelSound.Hit, feel[FeelEvent.ArmorHit].Sound);
        Assert.Equal(FeelSound.Heavy, feel[FeelEvent.EmpoweredHit].Sound);
        Assert.Equal(FeelSound.Heavy, feel[FeelEvent.Throw].Sound);
        Assert.Equal(FeelSound.Heavy, feel[FeelEvent.Wall].Sound);
        Assert.Equal(FeelSound.Block, feel[FeelEvent.Block].Sound);
        Assert.Equal(FeelSound.Block, feel[FeelEvent.GrabBreak].Sound);
        Assert.Equal(FeelSound.Parry, feel[FeelEvent.PerfectParry].Sound);
        // Chan's finisher (2026-12-14): the finishing hit, whatever it was.
        Assert.Equal(FeelSound.Finisher, feel[FeelEvent.Ko].Sound);
        Assert.Equal(new[] { SoundSheet.Finisher }, SoundSheet.Needs(FeelSound.Finisher));
        // Chan (Dec 2026): a clash has no sound of its own, just both moves' hits; the perfect clash and a stun gauge broken
        // have their recordings (the stun break's instead of the hit's own sound).
        Assert.Equal(FeelSound.Hits, feel[FeelEvent.ClashRecoil].Sound);
        Assert.Equal(FeelSound.Hits, feel[FeelEvent.ClashBreak].Sound);
        Assert.Equal(FeelSound.Hits, feel[FeelEvent.ClashLost].Sound);
        Assert.Equal(FeelSound.PerfectClash, feel[FeelEvent.PerfectClash].Sound);
        Assert.Equal(FeelSound.StunBreak, feel[FeelEvent.StunBreak].Sound);
        // Chan (2026-12-23): a grab that catches has its own; one that touches but fails sounds like a block.
        Assert.Equal(FeelSound.Grab, feel[FeelEvent.Grab].Sound);
        Assert.Equal(FeelSound.Block, feel[FeelEvent.GrabBreak].Sound);
        var sheet = RealSheet();
        Assert.Equal("sfx/grab.mp3", sheet.Of(SoundSheet.Grab).Single().File);
        Assert.Single(sheet.Of(SoundSheet.HitLight));
        Assert.Equal("sfx/perfect_clash.mp3", sheet.Of(SoundSheet.PerfectClash).Single().File);
        // (Chan's playtest, 2026-12-23: the stun break and the finisher swapped recordings.)
        Assert.Equal("sfx/finisher.mp3", sheet.Of(SoundSheet.StunBreak).Single().File);
        // The stun break's slowdown (Chan, 2026-12-26: the reel moves through it, so hardly a freeze): 20 ticks at a third of the speed.
        Assert.True(feel[FeelEvent.StunBreak].HitStopFrames <= 5);
        Assert.Equal((20, 33), (feel[FeelEvent.StunBreak].SlowFrames, feel[FeelEvent.StunBreak].SlowPct));
    }

    [Fact]
    public void The_finisher_the_lianqi_sounds_and_the_roars_qi_attack_are_chans_recordings()
    {
        var sheet = RealSheet();
        Assert.Equal("sfx/stun_break.mp3", sheet.Of(SoundSheet.Finisher).Single().File);
        Assert.Equal("sfx/lianqi.mp3", sheet.Of(SoundSheet.Lianqi).Single().File);
        Assert.Equal("sfx/yijinjing_buff.mp3", sheet.Of(SoundSheet.LianqiBuff).Single().File);
        Assert.Equal("sfx/foxin_heal.mp3", sheet.Of(SoundSheet.LianqiHeal).Single().File);
        // 狮吼功's own sound (a move's row), timed for its release; pure energy, so no whoosh either way.
        Assert.Equal("sfx/qi_attack.mp3", sheet.Of("shihou_gong").Single().File);
        Assert.False(SoundSheet.Whooshes(Book.Find("shihou_gong")!));
    }

    [Fact]
    public void A_footstep_loop_plays_each_footfall_from_its_lead_to_the_next_ones_round_and_round()
    {
        var jog = new SoundFile("jog_steps", "sfx/j.mp3", 0, 25, 0, 0, 0, new[] { 40, 450, 910 });
        Assert.True(jog.IsFootsteps);
        Assert.Equal((15, 425), jog.Step(0));
        Assert.Equal((425, 885), jog.Step(1));
        Assert.Equal((885, 0), jog.Step(2));      // the last plays on to the end of the file
        Assert.Equal((15, 425), jog.Step(3));     // and round again
        var cut = new SoundFile("run_steps", "sfx/r.mp3", 0, 25, 0, 0, 1000, new[] { 40, 450 });
        Assert.Equal((425, 1000), cut.Step(1));   // or to its end
        Assert.False(new SoundFile("hit_light", "sfx/h.mp3", 0, 0, 0, 2).IsFootsteps);
    }

    [Fact]
    public void Chans_footsteps_loop_the_jog_and_the_run_and_split_the_quick_step_between_its_feet()
    {
        var sheet = RealSheet();
        var jog = sheet.Of(SoundSheet.JogSteps).Single();
        var run = sheet.Of(SoundSheet.RunSteps).Single();
        Assert.Equal("sfx/jog.mp3", jog.File);
        Assert.Equal("sfx/sprint.mp3", run.File);
        Assert.Equal(8, jog.StepsMs.Count);
        Assert.Equal(12, run.StepsMs.Count);
        // The recordings' pace is the animation's: the jog lands a foot every 0.42 s, the run every 0.27 s.
        Assert.InRange((jog.StepsMs[^1] - jog.StepsMs[0]) / (jog.StepsMs.Count - 1.0), 390, 440);
        Assert.InRange((run.StepsMs[^1] - run.StepsMs[0]) / (run.StepsMs.Count - 1.0), 250, 280);
        // One recording, two feet: the first foot's part ends where the second's starts.
        var lead = sheet.Of(SoundSheet.QuickStepLead).Single();
        var follow = sheet.Of(SoundSheet.QuickStepFollow).Single();
        Assert.Equal(lead.File, follow.File);
        Assert.Equal(lead.EndMs, follow.StartMs);
        Assert.Equal(0, follow.EndMs);
        // The run's stop has no sound (Chan: none for now).
        Assert.DoesNotContain(sheet.All, f => f.Id.Contains("stop"));
    }

    [Theory]
    [InlineData("jog_steps,sfx/a.mp3,0,25,0,0,,40;30,", "rise")]
    [InlineData("jog_steps,sfx/a.mp3,0,25,0,0,,10;400,", "less than the lead")]
    [InlineData("jog_steps,sfx/a.mp3,0,25,0,0,,40;50,", "rise")]
    [InlineData("jog_steps,sfx/a.mp3,0,25,0,0,,40,", "at least two")]
    [InlineData("jog_steps,sfx/a.mp3,0,25,0,0,,40;x,", "footfall times")]
    [InlineData("jog_steps,sfx/a.mp3,0,25,0,0,300,40;450,", "past the end")]
    [InlineData("quick_step_lead,sfx/a.mp3,600,0,0,2,500,,", "after start")]
    public void Bad_ends_and_footfalls_are_reported(string row, string what)
    {
        var r = SoundCsv.Parse(FullHeader + row + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(what));
    }

    [Fact]
    public void Ends_and_footfalls_are_optional_and_a_footstep_loop_must_have_footfalls_and_only_it()
    {
        Assert.True(SoundCsv.Parse(Header + "hit_light,sfx/a.mp3,0,0,0,5,\n").Ok);
        var r = SoundCsv.Parse(FullHeader + "jog_steps,sfx/a.mp3,0,25,0,0,,,\nhit_light,sfx/b.mp3,0,25,0,0,,40;450,\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        var errors = r.Sheet!.Check(Book.All, RealFeel());
        Assert.Contains(errors, e => e.Contains("'jog_steps'") && e.Contains("needs its footfalls"));
        Assert.Contains(errors, e => e.Contains("'hit_light'") && e.Contains("only jog_steps and run_steps"));
    }

    [Fact]
    public void A_hit_and_a_whoosh_sound_by_the_strikes_weight()
    {
        Assert.Equal(SoundSheet.HitLight, SoundSheet.HitFor(Weight.Light));
        Assert.Equal(SoundSheet.HitMedium, SoundSheet.HitFor(Weight.Medium));
        Assert.Equal(SoundSheet.HitHeavy, SoundSheet.HitFor(Weight.Heavy));
        Assert.Equal(SoundSheet.HitHeavy, SoundSheet.HitFor(Weight.Energy));
        Assert.Equal(SoundSheet.WhooshLight, SoundSheet.WhooshFor(Weight.Light));
        Assert.Equal(SoundSheet.WhooshMedium, SoundSheet.WhooshFor(Weight.Medium));
        Assert.Equal(SoundSheet.WhooshHeavy, SoundSheet.WhooshFor(Weight.Heavy));
    }

    [Fact]
    public void Strikes_whoosh_through_the_air_grabs_guards_dashes_parries_and_pure_energy_dont()
    {
        bool W(string id) => SoundSheet.Whooshes(Book.Find(id)!);
        Assert.True(W("luohan_quan_1"));
        Assert.True(W("tiesha_zhang"));
        Assert.True(W("saotang_tui_1"));
        Assert.True(W("fengxue"));
        Assert.False(W("qinna_shou"));
        Assert.False(W("timed_parry"));
        Assert.False(W("yingqi_gong"));
        Assert.False(W("qinggong_dash"));
        Assert.False(W("shihou_gong"));
        Assert.False(W("xianliao_shu"));
    }

    [Fact]
    public void A_sound_with_a_lead_starts_that_early_or_at_once_further_in_when_the_wind_up_is_shorter()
    {
        var whoosh = new SoundFile("whoosh_light", "sfx/w.mp3", 200, 100, 0, 5);
        // 罗汉拳 1: 13 frames (216 ms) to its first active frame: 100 ms (6 frames) early, from the start.
        Assert.Equal((7, 200), whoosh.PlayFor(13));
        // A 3-frame wind-up (50 ms): at once, 50 ms further into the file, so its peak still lands on the strike.
        Assert.Equal((0, 250), whoosh.PlayFor(3));
        // No lead: on its moment.
        Assert.Equal((4, 10), new SoundFile("zongyun_ti", "sfx/j.mp3", 10, 0, 0, 5).PlayFor(4));
        // Pitched up it plays faster: its 100 ms lead takes 50 ms at twice the speed, so it starts 3 frames early, not 6.
        Assert.Equal((10, 200), whoosh.PlayFor(13, 2.0));
        // Pitched down, slower: at half speed the lead takes 200 ms (12 frames), so it starts on frame 1.
        Assert.Equal((1, 200), whoosh.PlayFor(13, 0.5));
        // Too short a wind-up at twice the speed: at once, 50 ms of the lead already gone (30 ms of real time short).
        Assert.Equal((0, 200 + 100 - 33), whoosh.PlayFor(1, 2.0));
    }

    [Fact]
    public void Rows_sharing_an_id_are_alternatives()
    {
        var r = SoundCsv.Parse(Header + "whoosh_medium,sfx/a.mp3,10,20,0,5,\nwhoosh_medium,sfx/b.ogg,0,0,-3,5,\nhit_light,sfx/c.wav,0,0,0,0,\n");
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(new[] { "sfx/a.mp3", "sfx/b.ogg" }, r.Sheet!.Of("whoosh_medium").Select(f => f.File));
        Assert.Empty(r.Sheet.Of("parry"));
    }

    [Theory]
    [InlineData("Hit,sfx/a.mp3,0,0,0,5", "id")]
    [InlineData("hit_light,sfx\\a.mp3,0,0,0,5", "file")]
    [InlineData("hit_light,../a.mp3,0,0,0,5", "file")]
    [InlineData("hit_light,sfx/a.flac,0,0,0,5", "file")]
    [InlineData("hit_light,sfx/a.mp3,-1,0,0,5", "start")]
    [InlineData("hit_light,sfx/a.mp3,0,9000,0,5", "lead")]
    [InlineData("hit_light,sfx/a.mp3,0,0,20,5", "volume")]
    [InlineData("hit_light,sfx/a.mp3,0,0,0,80", "pitch")]
    public void Bad_rows_are_reported(string row, string what)
    {
        var r = SoundCsv.Parse(Header + row + "\n");
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(what));
    }

    [Fact]
    public void Missing_columns_and_empty_sheets_are_reported()
    {
        Assert.False(SoundCsv.Parse("id,file\nhit_light,sfx/a.mp3\n").Ok);
        Assert.False(SoundCsv.Parse(Header).Ok);
        Assert.False(SoundCsv.Parse("").Ok);
    }

    [Fact]
    public void An_id_the_game_never_plays_and_a_recorded_feel_sound_with_no_file_are_reported()
    {
        var r = SoundCsv.Parse(Header + "punch,sfx/a.mp3,0,0,0,5,\nhit_light,sfx/b.mp3,0,0,0,5,\n");
        var errors = r.Sheet!.Check(Book.All, RealFeel());
        Assert.Contains(errors, e => e.Contains("'punch'"));
        Assert.Contains(errors, e => e.Contains("hit_medium")); // feel.csv's hit needs all three weights
        Assert.Contains(errors, e => e.Contains("'parry'"));
    }
}
