using Shaolin36.Core.Data;

namespace Shaolin36.Core.Tests;

/// <summary>Builds techniques for tests with readable defaults.</summary>
internal static class Make
{
    public static Technique Move(
        string id = "test",
        Weight weight = Weight.Medium,
        bool weapon = false,
        int startup = 10,
        int active = 3,
        int recovery = 12,
        int window = 4,
        int perfect = 2,
        bool clashable = true,
        Category category = Category.Waigong,
        int hitstun = 18,
        int reach = 120,
        string next = "",
        int chain = 0,
        int perfectParry = 0,
        int stamina = 5,
        int damage = 5,
        int qi = 0,
        int hitAngle = Technique.FullCircle) =>
        new(id, id, category, weight, weapon, startup, active, recovery, window, perfect, stamina, qi, damage, clashable,
            hitstun, reach, next, chain, perfectParry, hitAngle: hitAngle);

    /// <summary>A parry like the sheet's: startup 3, a 10-frame window (frames 3-12), perfect on frames 3-6.</summary>
    public static Technique ParryMove(int stamina = 10) =>
        Move("parry", Weight.Light, startup: 3, active: 10, recovery: 20, window: 0, perfect: 0, clashable: false,
            category: Category.Fangshen, hitstun: 0, reach: 0, perfectParry: 4, stamina: stamina);

    /// <summary>
    /// Every rules key with a distinct value (its position in <see cref="Rules.Keys"/> plus 101),
    /// so a test can tell which key a number came from (exhausted_walk_pct, capped at 100, is 99).
    /// Pass overrides to change some.
    /// </summary>
    public static string RulesText(params (string key, string value)[] overrides)
    {
        var sb = new System.Text.StringBuilder("key,value,note\n");
        for (int i = 0; i < Rules.Keys.Length; i++)
        {
            var key = Rules.Keys[i];
            // A percentage capped at 100 gets a valid value of its own.
            // A push in centimetres would move fighters out of reach in tests that don't expect it: 0.
            // The quick-step tap window is capped at 30 frames, the relock turn at 120.
            var value = key == "exhausted_walk_pct" ? "99" : key == "block_heavy_damage_pct" ? "45" : key == "cripple_walk_pct" ? "55"
                : key == "grab_break_push" ? "0" : key == "clash_recoil_push" ? "0" : key == "quick_step_tap_window" ? "12"
                : key == "relock_turn_frames" ? "17" : key == "quick_step_invincible" ? "0"
                // The opponents' back walk is capped at 100%; no jump height, so a 纵云梯 can be hit all through the air as before.
                : key == "cpu_walk_back_pct" ? "95" : key == "jump_height" ? "0"
                // No dash ease or drift (capped at 60 frames anyway): dashes slide at one speed and stop on touchdown, as the tests were written for.
                : key == "dash_ease_frames" ? "0" : key == "dash_drift_frames" ? "0"
                // Opponents press only from inside their first hit's reach, unless a test asks.
                : key == "brain_press_beyond" ? "0"
                // No fall: a knockdown slides over knockback_frames and lies down at once, as the tests were written for.
                : key == "down_fall_frames" ? "0" : key == "down_fall_height" ? "0"
                // The big floor must be at least arena_width, which tests set as they like (up to the cap).
                : key == "boss_arena_width" ? "10000"
                // A steady walk at walk_speed, as the tests were written for (the fight walk is asked for by the tests that test it).
                : key == "walk_stride" ? "0" : key == "walk_back_stride" ? "70" : key == "walk_right_stride" ? "105"
                : key == "walk_left_stride" ? "105"
                : key == "fight_walk_speed" ? "72"
                // Attack down is a cut (capped at 100).
                : key == "attack_down_pct" ? "70"
                // Capped percentages and frames of the new actions.
                : key == "guard_walk_pct" ? "60" : key == "guard_parry_frames" ? "8" : key == "double_jump_pct" ? "40"
                // No dodge cancel (100 = never), as the tests were written for; the chain tests set it.
                : key == "dodge_cancel_pct" ? "100"
                // Two hits on a fighter lying down a knockdown (capped at 10), as the sheet.
                : key == "down_hits_max" ? "2"
                // Poise as the sheet (fighters only have it when a test gives it to them).
                : key == "poise_light" ? "0" : key == "poise_medium" ? "2" : key == "poise_heavy" ? "4"
                : key == "poise_damage_light" ? "1" : key == "poise_damage_medium" ? "2" : key == "poise_damage_heavy" ? "4"
                : key == "poise_refill_frames" ? "30"
                // Dizzy as the sheet (capped at 300).
                : key == "dizzy_frames" ? "60"
                // No wall collisions (the tests' floors are small), unless a test asks; the rest as the sheet (capped).
                : key == "wall_min_cut" ? "0" : key == "wall_stamina_pct" ? "30" : key == "wall_damage" ? "3" : key == "kneel_frames" ? "45"
                // No swept fall arc, like down_fall_height (look only).
                : key == "swept_fall_height" ? "0"
                // The head's lock (look only), as the sheet.
                : key == "head_lock_turn" ? "80" : key == "head_lock_behind" ? "150"
                // The guard hand's lock as the sheet (look only; capped at 20 steps and 60 degrees).
                : key == "guard_lock_steps" ? "4" : key == "guard_lock_turn" ? "25"
                // No running unless a test asks (capped numbers as the sheet's); the natural rise as long as the quick one, as the
                // tests were written for; the landing, bounce and push-back stumble are look only, off.
                : key == "run_speed" ? "0" : key == "run_stride" ? "352" : key == "run_stamina" ? "10" : key == "run_stop_frames" ? "30"
                : key == "run_stop_slide" ? "18" : key == "run_turn" ? "12"
                : key == "rise_natural_frames" ? RiseFramesOf(overrides)
                : key == "down_land_frames" ? "0" : key == "down_bounce_height" ? "0" : key == "pushback_min" ? "0" : key == "hit_return_frames" ? "0"
                // The roll slides its whole length, as the tests were written for.
                : key == "roll_slide_frames" ? RollFramesOf(overrides)
                // Qi is written in icons (QiIcons): 10.1 icons reads as 101 tenths, so RuleValue holds for Qi too.
                : Rules.QiKeys.Contains(key) ? QiIcons.Format(101 + i)
                : (101 + i).ToString();
            foreach (var (k, v) in overrides) if (k == key) value = v;
            sb.Append(key).Append(',').Append(value).Append(",test\n");
        }
        return sb.ToString();
    }

    public static int RuleValue(string key) => 101 + System.Array.IndexOf(Rules.Keys, key);

    /// <summary>rise_frames as these overrides set it (or its default): the tests' natural rise is as long as the quick one.</summary>
    private static string RiseFramesOf((string key, string value)[] overrides)
    {
        foreach (var (k, v) in overrides) if (k == "rise_frames") return v;
        return RuleValue("rise_frames").ToString();
    }

    /// <summary>roll_frames as these overrides set it (or its default): the tests' roll slides its whole length.</summary>
    private static string RollFramesOf((string key, string value)[] overrides)
    {
        foreach (var (k, v) in overrides) if (k == "roll_frames") return v;
        return RuleValue("roll_frames").ToString();
    }

    public static Rules TestRules()
    {
        // exhausted_until must not exceed stamina_max, qi_start must not exceed qi_max,
        // and input_buffer is at most 30.
        var r = RulesCsv.Parse(RulesText(("exhausted_until", "50"), ("qi_start", "0"), ("input_buffer", "6")));
        if (!r.Ok) throw new System.InvalidOperationException(string.Join("\n", r.Errors));
        return r.Rules!;
    }
}
