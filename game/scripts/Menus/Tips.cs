using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The chamber card's tips (game/text/tips.csv, Chan's to edit): one a card, in a random order, none twice until every one has
/// been shown. Only the words are random, so this has nothing to do with the run's own seed.
/// </summary>
public sealed class Tips
{
    public const string Path = "res://text/tips.csv";

    public readonly record struct Tip(string Id, string En, string Zh, string By)
    {
        public string Text => Words.Chinese ? Zh : En;
    }

    private static List<Tip>? _all;

    public static IReadOnlyList<Tip> All => _all ??= Words.Rows(Path).Where(r => r.Count >= 4)
        .Select(r => new Tip(r[0].Trim(), r[1], r[2], r[3].Trim())).ToList();

    private readonly Random _random;
    private readonly List<Tip> _left = new();
    private string _last = "";

    public Tips(int seed) => _random = new Random(seed);

    /// <summary>The next tip's words (none if the file is empty).</summary>
    public string Next()
    {
        if (All.Count == 0) return "";
        bool again = _left.Count == 0;
        if (again) _left.AddRange(All);
        // Starting over: not the one just shown.
        var from = again && All.Count > 1 ? _left.Where(t => t.Id != _last).ToList() : _left;
        var tip = from[_random.Next(from.Count)];
        _left.Remove(tip);
        _last = tip.Id;
        return tip.Text;
    }
}
