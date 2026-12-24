using Shaolin36.Core.Data;
using Xunit;

namespace Shaolin36.Core.Tests;

public class RulesCsvTests
{
    [Fact]
    public void Reads_every_key()
    {
        var r = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6")));
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal(Make.RuleValue("hp_max"), r.Rules!.HpMax);
        Assert.Equal(Make.RuleValue("clash_perfect_qi"), r.Rules.ClashPerfectQi);
        Assert.Equal(Make.RuleValue("parry_perfect_qi"), r.Rules.ParryPerfectQi);
        Assert.Equal(50, r.Rules.ExhaustedUntil);
        Assert.Equal(6, r.Rules.InputBuffer);
    }

    [Fact]
    public void Every_key_has_its_own_property()
    {
        // Distinct values per key: if two properties read the same key, two values here collide.
        // (clash_recoil_push is 0 by default in tests, like qi_start, so give it its own value here.)
        var rules = RulesCsv.Parse(Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6"),
            ("clash_recoil_push", Make.RuleValue("clash_recoil_push").ToString()),
            ("grab_break_push", Make.RuleValue("grab_break_push").ToString()),
            ("jump_height", Make.RuleValue("jump_height").ToString()),
            ("dash_ease_frames", "5"), ("dash_drift_frames", "49"), // at most 60, and 0 by default in tests
            ("brain_press_beyond", "11"), // at most 100, and 0 by default in tests
            ("down_fall_frames", "13"), ("down_fall_height", "14"), // at most down_min and 200, and 0 by default in tests
            ("quick_step_invincible", "7"), // at most quick_step_frames, so not its distinct default
            ("walk_stride", "16"), ("walk_back_stride", "19"), ("walk_right_stride", "21"), ("walk_left_stride", "22"), ("fight_walk_speed", "23"), // 0 / as the sheet in tests
            // Poise: at most 100 and going up from light to heavy.
            ("poise_light", "31"), ("poise_medium", "32"), ("poise_heavy", "33"),
            ("poise_damage_light", "34"), ("poise_damage_medium", "35"), ("poise_damage_heavy", "36"), ("poise_refill_frames", "37"),
            ("dizzy_frames", "38"), // at most 300, and 60 by default in tests
            ("wall_min_cut", "41"), ("wall_stamina_pct", "42"), ("wall_damage", "43"), ("kneel_frames", "44"),
            ("swept_fall_height", "46"), // capped, and as the sheet (no walls) in tests
            ("head_lock_turn", "47"), ("head_lock_behind", "48"), // the head's lock: capped, as the sheet in tests
            // The run (0 / capped in tests), the natural rise (rise_frames in tests), the landing and the push-back stumble (0).
            ("run_speed", "1501"), ("run_stride", "501"), ("run_stamina", "94"), ("run_stop_frames", "96"), ("run_stop_slide", "93"),
            ("run_turn", "92"), ("rise_natural_frames", "297"), ("down_land_frames", "59"), ("down_bounce_height", "91"),
            ("pushback_min", "497"), ("hit_return_frames", "58"), ("roll_slide_frames", "89"))).Rules!;
        var values = typeof(Rules).GetProperties()
            .Where(p => p.PropertyType == typeof(int))
            .Select(p => (int)p.GetValue(rules)!)
            .ToList();
        Assert.Equal(Rules.Keys.Length, values.Count);
        Assert.Equal(values.Count, values.Distinct().Count());
    }

    [Fact]
    public void Reports_a_missing_key()
    {
        var text = string.Join("\n", Make.RulesText().Split('\n').Where(l => !l.StartsWith("qi_per_hit,")));
        var r = RulesCsv.Parse(text);
        Assert.False(r.Ok);
        Assert.Null(r.Rules);
        Assert.Contains(r.Errors, e => e.Contains("missing key 'qi_per_hit'"));
    }

    [Theory]
    [InlineData("hp_maxx,100,typo", "unknown key 'hp_maxx'")]
    [InlineData("hp_max,100,again", "duplicate key 'hp_max'")]
    public void Reports_bad_keys_with_a_line_number(string extra, string expected)
    {
        var lines = Make.RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6")).TrimEnd('\n') + "\n" + extra;
        var r = RulesCsv.Parse(lines);
        int lineNo = Rules.Keys.Length + 2;
        Assert.Contains(r.Errors, e => e.StartsWith($"line {lineNo}") && e.Contains(expected));
    }

    [Theory]
    [InlineData("stamina_regen", "fast", "whole number 0 or more")]
    [InlineData("stamina_regen", "-1", "whole number 0 or more")]
    [InlineData("hp_max", "0", "must be at least 1")]
    [InlineData("exhausted_until", "500", "cannot be more than 'stamina_max'")]
    [InlineData("qi_start", "500", "cannot be more than 'qi_max'")]
    [InlineData("exhausted_damage_pct", "80", "must be 100 or more")]
    [InlineData("input_buffer", "31", "must be 30 frames or fewer")]
    [InlineData("walk_speed", "2001", "2000 cm per second or less")]
    [InlineData("walk_stride", "251", "250 cm or less")]
    [InlineData("walk_back_stride", "9", "between 10 and 250 cm")]
    [InlineData("walk_right_stride", "251", "between 10 and 250 cm")]
    [InlineData("walk_left_stride", "9", "between 10 and 250 cm")]
    [InlineData("fight_walk_speed", "9", "between 10 and 600 cm per second")]
    [InlineData("jog_stride", "19", "between 20 and 300 cm")]
    [InlineData("guard_lock_steps", "21", "between 0 (off) and 20 steps")]
    [InlineData("guard_lock_turn", "61", "between 0 and 60 degrees")]
    [InlineData("head_lock_turn", "121", "between 0 (off) and 120 degrees")]
    [InlineData("head_lock_behind", "29", "between 30 and 180 degrees")]
    [InlineData("run_speed", "2001", "2000 cm a second or less")]
    [InlineData("run_stride", "19", "between 20 and 600 cm")]
    [InlineData("run_stamina", "101", "100 a second or less")]
    [InlineData("run_stop_frames", "121", "between 1 and 120 frames")]
    [InlineData("run_stop_slide", "31", "cannot be more than 'run_stop_frames'")]
    [InlineData("run_turn", "0", "between 1 and 180 degrees")]
    [InlineData("rise_natural_frames", "301", "between 1 and 300 frames")]
    [InlineData("roll_slide_frames", "0", "between 1 and 'roll_frames'")]
    [InlineData("down_land_frames", "61", "60 frames (1 s) or fewer")]
    [InlineData("hit_return_frames", "61", "60 frames (1 s) or fewer")]
    [InlineData("ko_collapse_frames", "301", "300 frames (5 s) or fewer")]
    [InlineData("down_bounce_height", "101", "100 cm or less")]
    [InlineData("pushback_min", "501", "500 cm or less")]
    [InlineData("min_distance", "0", "must be at least 1")]
    [InlineData("start_distance", "10", "cannot be less than 'min_distance'")]
    [InlineData("start_distance", "100000", "cannot be more than 'arena_width'")]
    public void Rejects_bad_values(string key, string value, string expected)
    {
        var overrides = new List<(string, string)> { ("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6") };
        overrides.Add((key, value)); // later override wins
        var r = RulesCsv.Parse(Make.RulesText(overrides.ToArray()));
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains($"({key})") && e.Contains(expected));
    }

    [Fact]
    public void Rejects_a_bad_header()
    {
        var r = RulesCsv.Parse("name,amount\nhp_max,100");
        Assert.Contains(r.Errors, e => e.StartsWith("line 1") && e.Contains("'key,value'"));
    }
}
