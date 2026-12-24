using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Poses;
using PoseJoint = Shaolin36.Core.Poses.Joint;

namespace Shaolin36.Game;

/// <summary>
/// The hand studio's swing warnings (Chan, 2026-12-24): when the way from one key to the next would take a limb a needlessly
/// long way round (<see cref="SwingCheck"/>), both keys say so, with the numbers that cause it and, where there are any, the
/// numbers that look the same without the swing. Checked on every change, with the changes not saved.
/// </summary>
public partial class HandStudio
{
    private Label _swingLine = null!;
    private List<Swing> _swings = new();

    /// <summary>Frames between two keys of a state's own timeline, whose length in the game varies.</summary>
    private const int StateFrames = 12;

    /// <summary>The swings of move <paramref name="move"/> (its place in the list), with the changes not saved.</summary>
    private List<Swing> SwingsOf(int move)
    {
        var found = new List<Swing>();
        var (id, _, names) = _moves[move];
        var left = new List<string>(names);
        if (_techniques.FirstOrDefault(t => t.Id == id) is { } technique)
        {
            // The move's own keys on the frames the game reaches them, then the stance it settles into.
            var keys = new List<Pose>();
            var at = new List<int>();
            foreach (var phase in new[] { MovePhase.WindUp, MovePhase.Strike, MovePhase.Recovery })
            {
                var list = _poses.KeysOf(technique, phase);
                for (int i = 0; i < list.Count; i++)
                {
                    keys.Add(EditedAngles(list[i].Pose.Name));
                    at.Add(MoveTimeline.KeyFrame(technique, phase, i, list[i].Percent));
                    left.Remove(list[i].Pose.Name);
                }
            }
            keys.Add(EditedAngles("stance"));
            at.Add(technique.TotalFrames - 1);
            found.AddRange(SwingCheck.Find(keys, at.Zip(at.Skip(1), (a, b) => Mathf.Max(1, b - a)).ToList()));
        }
        // Everything else (a charge, a grab's hold, a fall, a rise): the keys of one name in order of their percent.
        foreach (var group in left.Where(k => _poses.Find(k) != null).GroupBy(k => k.Split('@')[0]))
        {
            var keys = group.OrderBy(k => k.Contains('@') && int.TryParse(k.Split('@')[1], out int p) ? p : 0).Select(EditedAngles).ToList();
            found.AddRange(SwingCheck.Find(keys, Enumerable.Repeat(StateFrames, keys.Count).ToList()));
        }
        return found;
    }

    /// <summary>A key's angles with its changes not saved (the hands' shapes aside: they don't swing).</summary>
    private Pose EditedAngles(string name)
    {
        var pose = _poses.Find(name)!;
        for (int side = 0; side < 2; side++)
        {
            if (!_edits.TryGetValue(Key(name, side), out var e)) continue;
            pose = pose.With(ArmOf(side), e.Arm[0], e.Arm[1], e.Arm[2])
                .With(LegOf(side), e.Leg[0], e.Leg[1], e.Leg[2])
                .With(JointOf(side), e.Wrist[0], e.Wrist[1], e.Wrist[2]);
        }
        return WithTorso(pose, name);
    }

    /// <summary>The part button a joint is under (0-4), its name, its three settings' rows and their names (pitch, yaw, roll).</summary>
    private static (int part, string name, string[] rows, string[] titles) SettingsOf(PoseJoint j)
    {
        bool left = j is PoseJoint.ArmL or PoseJoint.LegL or PoseJoint.HandL;
        string zh = left ? "左" : "右", en = left ? "Left" : "Right";
        switch (j)
        {
            case PoseJoint.ArmR:
            case PoseJoint.ArmL:
                return (left ? 1 : 0, $"{zh}臂 {en} arm", new[] { "arm_pitch", "arm_yaw", "arm_roll" },
                    new[] { "肩前后 Arm swing", "上臂旋 Arm twist", "肩外展 Arm out to the side" });
            case PoseJoint.LegR:
            case PoseJoint.LegL:
                return (left ? 3 : 2, $"{zh}腿 {en} leg", new[] { "leg_pitch", "leg_yaw", "leg_roll" },
                    new[] { "腿前后 Leg swing", "腿旋 Leg twist", "腿外展 Leg out to the side" });
            case PoseJoint.HandR:
            case PoseJoint.HandL:
                return (left ? 1 : 0, $"{zh}腕 {en} wrist", new[] { "pitch", "yaw", "roll" },
                    new[] { "腕屈伸 Wrist bend", "前臂旋 Twist", "腕侧偏 Tilt" });
            default:
                var (key, name) = j == PoseJoint.Hips ? ("hips", "腰 Hips") : j == PoseJoint.Chest ? ("chest", "胸 Chest") : ("head", "头 Head");
                return (4, name, new[] { $"{key}_bend", $"{key}_turn", $"{key}_tilt" }, new[] { "俯仰 bend", "转 turn", "侧倾 tilt" });
        }
    }

    /// <summary>The key's name without its move: "recovery@64".</summary>
    private static string ShortKey(string pose) => pose[(pose.IndexOf('.') + 1)..];

    /// <summary>What a warning says on key <paramref name="here"/>, one of the swing's two.</summary>
    private static string SwingText(Swing s, string here)
    {
        bool next = s.From == here;
        var (_, name, _, titles) = SettingsOf(s.Joint);
        string causes = string.Join(", ", s.Causes.Select(c => $"{titles[c.Axis]} {c.From}° → {c.To}°"));
        string Numbers(int[] a) => $"{titles[0]} {a[0]}, {titles[1]} {a[1]}, {titles[2]} {a[2]}";
        var (mine, other, otherKey) = next ? (s.NewFrom, s.NewTo, s.To) : (s.NewTo, s.NewFrom, s.From);
        string fix = mine == null && other == null
            ? "Fix: bring those numbers closer together on the two keys, or add a key halfway."
            : "Fix (looks the same, no swing): " + string.Join("; ", new[]
                {
                    mine == null ? null : $"on this key set {Numbers(mine)}",
                    other == null ? null : $"on {ShortKey(otherKey)} set {Numbers(other)}",
                }.Where(x => x != null)) + ".";
        return $"⚠ {name}, " + (next ? $"from here to the next key ({ShortKey(s.To)})" : $"from the last key ({ShortKey(s.From)}) to here")
            + $": turns {s.Turns}° where {s.Needed}° would do.\n   Cause: {causes}\n   {fix}";
    }

    /// <summary>
    /// Shows the move's swings: the warnings of the key shown under the part buttons, "⚠" on its part buttons and before every
    /// key with one in the list. The part shown comes first.
    /// </summary>
    private void SyncSwings(int move)
    {
        _swings = SwingsOf(move);
        var keys = _moves[move].keys;
        for (int i = 0; i < keys.Count && i < _keyList.ItemCount; i++)
        {
            if (!_swings.Any(s => s.From == keys[i] || s.To == keys[i])) continue;
            var text = _keyList.GetItemText(i);
            _keyList.SetItemText(i, text.StartsWith("● ") ? "● ⚠ " + text[2..] : "⚠ " + text);
        }
        var here = _swings.Where(s => s.From == _edit.Pose || s.To == _edit.Pose).OrderBy(s => SettingsOf(s.Joint).part == Shown.Index ? 0 : 1).ToList();
        foreach (int part in here.Select(s => SettingsOf(s.Joint).part).Distinct()) _partButtons[part].Text += " ⚠";
        const int most = 2;
        _swingLine.Visible = here.Count > 0;
        _swingLine.Text = string.Join("\n", here.Take(most).Select(s => SwingText(s, _edit.Pose)))
            + (here.Count > most ? $"\n⚠ and {here.Count - most} more" : "");
    }

    /// <summary>True if setting <paramref name="row"/> of the part shown is one of the numbers a warning here blames.</summary>
    private bool CausesSwing(string row) => _swings.Any(s =>
        (s.From == _edit.Pose || s.To == _edit.Pose) && SettingsOf(s.Joint) is var at && at.part == Shown.Index && s.Causes.Any(c => at.rows[c.Axis] == row));
}
