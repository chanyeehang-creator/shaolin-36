using System;
using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Looks;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The fight's side of the ink marks (<see cref="InkMarks"/>, ink.csv): which strikes throw one, where the blow lands and which way it
/// goes, read from the hand or foot that struck. Look only.
/// </summary>
public partial class Arena
{
    private const int Limbs = 4;   // right hand, left hand, right foot, left foot
    // A foot this low is standing, not striking (unless the move strikes low: a sweep). Metres.
    private const float StandingFootM = 0.25f;
    // The backdrop stands this far behind the farther fighter's farthest joint, past the robe. Metres.
    private const float BackdropM = 0.4f;

    private readonly InkSheet? _inkSheet;
    private InkMarks? _marks;
    private readonly List<FeelCue> _markCues = new();
    // Each fighter's hands and feet as drawn now and on the tick before: how a strike was moving when it landed.
    private readonly Vector3[][] _limbs = { new Vector3[Limbs], new Vector3[Limbs] }, _limbsBefore = { new Vector3[Limbs], new Vector3[Limbs] };

    internal InkMarks? ShotMarks => _marks;

    /// <summary>The probe's: the old sparks for every event, as before the ink marks.</summary>
    internal bool ShotOldSparks { get; set; }

    private void BuildMarks()
    {
        if (_inkSheet != null) AddChild(_marks = new InkMarks());
    }

    /// <summary>The cue has an ink mark: it is thrown once this tick's poses are drawn. False: it has none yet (the old sparks).</summary>
    private bool QueueMark(FeelCue cue)
    {
        if (_marks == null || ShotOldSparks || _inkSheet!.For(cue.Event, cue.Hit.Technique.Weight) == null) return false;
        _markCues.Add(cue);
        return true;
    }

    /// <summary>
    /// Each physics frame, after the bodies are drawn: the marks' time goes on by <paramref name="frames"/> (0 while the fight is held),
    /// and this tick's strikes throw theirs. <paramref name="moved"/>: the fight moved on a tick.
    /// </summary>
    private void MarksThisFrame(float frames, bool moved)
    {
        if (_marks == null) return;
        _marks.Advance(frames);
        if (!moved) return;
        for (int i = 0; i < 2; i++)
        {
            (_limbs[i], _limbsBefore[i]) = (_limbsBefore[i], _limbs[i]);
            LimbPoints(i == 0 ? _player : _opponent, _limbs[i]);
        }
        for (int i = 0; i < _markCues.Count; i++)
        {
            var cue = _markCues[i];
            var (at, blow) = Contact(cue.Hit);
            uint seed = (uint)(_duel.Tick * 31 + (int)cue.Event * 7 + i);
            _marks.Throw(_inkSheet!.For(cue.Event, cue.Hit.Technique.Weight)!, cue.Row.SparkCm / 100f, at, blow, seed, _camera.GlobalPosition);
        }
        _markCues.Clear();
    }

    /// <summary>The probe's marks (FightShots.MarkCostProbe): 0 nothing, 1 a medium hit's, 2 a heavy hit's, 5 the old sparks.</summary>
    internal void ShotMarkNow(int kind)
    {
        _marks!.Clear();
        if (kind == 0) return;
        var at = (Floor(_duel.One.Position) + Floor(_duel.Two.Position)) / 2 + Vector3.Up * StrikeHeight;
        var e = kind == 2 ? FeelEvent.HeavyHit : FeelEvent.Hit;
        float spark = _feel[e].SparkCm / 100f;
        if (kind == 5)
        {
            SpawnSpark(at, spark, SparkColor(e));
            return;
        }
        _marks.Throw(_inkSheet!.For(e, e == FeelEvent.Hit ? Weight.Medium : Weight.Heavy)!, spark, at, Floor(_duel.Two.Position) - Floor(_duel.One.Position), 1, _camera.GlobalPosition);
    }

    private static void LimbPoints(Mannequin body, Vector3[] at)
    {
        Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        body.BodyPoints(points);
        at[0] = body.HandPoint(1);
        at[1] = body.HandPoint(-1);
        at[2] = points[0];
        at[3] = points[1];
    }

    /// <summary>Where a strike landed and which way it was going: the attacker's hand or foot reaching farthest toward the one struck.</summary>
    private (Vector3 at, Vector3 blow) Contact(HitEvent hit)
    {
        var a = Floor(_duel[hit.Attacker].Position);
        var d = Floor(_duel[hit.Defender].Position);
        var toward = d - a;
        toward.Y = 0;
        float apart = toward.Length();
        toward = apart > 0.01f ? toward / apart : -_player.GlobalBasis.Z;
        var limbs = _limbs[(int)hit.Attacker];
        bool low = hit.Technique.Height == HitHeight.Low;
        int best = -1;
        float farthest = 0.1f;
        for (int i = 0; i < Limbs; i++)
        {
            if (i >= 2 && limbs[i].Y < StandingFootM && !low) continue;
            if (low && i < 2) continue;
            float reach = (limbs[i] - a).Dot(toward);
            if (reach <= farthest) continue;
            farthest = reach;
            best = i;
        }
        if (best < 0) return (StrikePoint(hit), toward);
        var at = limbs[best];
        // On the near side of the one struck: a fist drawn through the body still lands on it.
        float past = (at - a).Dot(toward) - (apart - 0.15f);
        if (past > 0) at -= toward * past;
        var moving = limbs[best] - _limbsBefore[(int)hit.Attacker][best];
        var blow = toward;
        if (moving.Length() > 0.02f) blow = (toward + moving.Normalized()).Normalized();
        return (at, blow.LengthSquared() > 0.01f ? blow : toward);
    }

    /// <summary>Once a drawn frame, the camera placed: the backdrop stands just behind the farther fighter.</summary>
    private void DrawMarks()
    {
        if (_marks == null) return;
        Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        float far = 0;
        var eye = _camera.GlobalPosition;
        var look = -_camera.GlobalBasis.Z;
        foreach (var body in new[] { _player, _opponent })
        {
            if (!body.Visible) continue;
            body.BodyPoints(points);
            foreach (var p in points) far = Mathf.Max(far, (p - eye).Dot(look));
        }
        _marks.Frame(far + BackdropM);
    }
}
