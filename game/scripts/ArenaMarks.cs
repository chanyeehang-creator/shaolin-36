using System;
using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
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
    private const int Chest = 4, Hips = 5, LimbPointCount = 6;   // and what they swing round
    // A foot this low is standing, not striking (unless the move strikes low: a sweep). Metres.
    private const float StandingFootM = 0.25f;
    // The backdrop stands this far behind the farther fighter's farthest joint, past the robe. Metres.
    private const float BackdropM = 0.4f;

    private readonly InkSheet? _inkSheet;
    private InkMarks? _marks;
    private readonly List<FeelCue> _markCues = new();
    // Each fighter's hands and feet as drawn over the last ticks, the newest first: how a strike was moving when it landed, and the way
    // its trail draws.
    private const int LimbTicks = 16;
    private readonly List<Vector3[]>[] _limbs = { new(), new() };
    // Trails: two a fighter, the last strike's still drying as the next begins.
    private readonly StrikeTrail[] _trails = new StrikeTrail[4];
    private readonly int[] _trailNow = { 0, 0 };
    private readonly bool[] _striking = { false, false };
    // This tick a strike of theirs met something (a body, a guard, another strike).
    private readonly bool[] _landed = { false, false };
    // How far back along its way a trail starts, at most; and a limb slower than this a tick is at rest (the top of its swing). Metres.
    private const float LongestTrailM = 1.8f, RestM = 0.012f;
    // Our strikes snap: the limb holds at the top of its wind-up and is there the next tick. The stroke is the swing the eye would see:
    // round the shoulder (a foot: the hip), a point every SwingStep, and on back past where it began, opening out, until it is this long.
    private const float SwungTrailM = 2.4f, SwingOutM = 0.7f;
    private static readonly float SwingStep = Mathf.DegToRad(12), SwingBack = Mathf.DegToRad(150);

    // How far inside the floor's edge the ink stops (the posts stand on that edge), how far behind a body leaning past it, and how far past it at
    // most, whatever an arm flung back does: the nearest wall is 0.85 out (ChamberRoom DoorWallOut). Metres.
    private const float InsideEdgeM = 0.15f, BehindBodyM = 0.22f, PastEdgeM = 0.7f;
    // The summit's low wall stands right at the edge: its cap from this far out, and its height with some of its top (seen
    // from above; ChamberRoomSummit). Metres.
    private const float LedgeOutM = 0.02f, LedgeHighM = 1.2f;
    // A body beaten bleeds its ink once its hips are this low. Metres.
    private const float SpillHipsM = 0.55f;
    private readonly bool[] _spilt = { false, false };
    private int _markHold;   // drawn frames the marks are still held on the knockout's inverted page, which has no hit-stop

    internal InkMarks? ShotMarks => _marks;

    private Afterimage? _afterimage;   // your just dodge's

    private void BuildMarks()
    {
        if (_inkSheet == null) return;
        AddChild(_marks = new InkMarks());
        for (int i = 0; i < _trails.Length; i++) AddChild(_trails[i] = new StrikeTrail { Name = $"StrikeTrail{i}" });
        if (_playerModel == null) return;
        AddChild(_afterimage = new Afterimage());
        _afterimage.Copy(_playerModel);
    }

    /// <summary>A new fight: no ink is left of the last one.</summary>
    private void ClearMarks()
    {
        _markCues.Clear();
        if (_marks == null) return;
        _marks.Clear();
        _afterimage?.Clear();
        foreach (var trail in _trails) trail.Clear();
        foreach (var limbs in _limbs) limbs.Clear();
        _spilt[0] = _spilt[1] = false;
        _markHold = 0;
        _striking[0] = _striking[1] = _landed[0] = _landed[1] = false;
    }

    /// <summary>The cue has an ink mark: it is thrown once this tick's poses are drawn.</summary>
    private void QueueMark(FeelCue cue)
    {
        if (cue.Event != FeelEvent.JustDodge) _landed[(int)cue.Hit.Attacker] = true;
        if (_marks != null && _inkSheet!.For(cue.Event, cue.Hit.Technique.Weight) != null) _markCues.Add(cue);
    }

    /// <summary>What an ink row's size is measured against: the event's spark, or a light hit's for one without (a grab). Metres.</summary>
    private static float SparkM(FeelRow row) => (row.SparkCm > 0 ? row.SparkCm : InkSheet.NoSparkCm) / 100f;

    /// <summary>A body has hit the floor at <paramref name="at"/>: its ink dust.</summary>
    private void LandingMark(Vector3 at, Side side)
    {
        if (_marks == null || _inkSheet!.For(FeelEvent.Land, Weight.Light) is not { } row) return;
        _marks.Dust(row, SparkM(_feel[FeelEvent.Land]), at, (uint)(_duel.Tick * 31 + (int)side), _camera.GlobalPosition);
    }

    /// <summary>
    /// Each physics frame, after the bodies are drawn: the marks' time goes on by <paramref name="frames"/> (0 while the fight is held),
    /// and this tick's strikes throw theirs. <paramref name="moved"/>: the fight moved on a tick.
    /// </summary>
    private void MarksThisFrame(float frames, bool moved)
    {
        if (_marks == null) return;
        if (_markHold > 0 && frames > 0)
        {
            _markHold--;
            frames = 0;
        }
        _marks.Advance(frames);
        foreach (var trail in _trails) trail.Advance(frames);
        _afterimage?.Advance(frames);
        if (!moved) return;
        for (int i = 0; i < 2; i++)
        {
            var kept = _limbs[i];
            var now = kept.Count < LimbTicks ? new Vector3[LimbPointCount] : kept[^1];
            if (kept.Count == LimbTicks) kept.RemoveAt(LimbTicks - 1);
            LimbPoints(i == 0 ? _player : _opponent, now);
            kept.Insert(0, now);
            TrailThisTick((Side)i);
            SpillThisTick(i);
        }
        for (int i = 0; i < _markCues.Count; i++)
        {
            var cue = _markCues[i];
            if (_inkSheet!.For(cue.Event, cue.Hit.Technique.Weight)! is { Shape: InkSheet.Outline } outline)
            {
                // (only yours: it stands through the slow motion, and only your just dodge has one)
                if (cue.Hit.Defender == Side.One && _modelOn) _afterimage?.Begin(outline);
                continue;
            }
            var (at, blow) = Contact(cue.Hit);
            uint seed = (uint)(_duel.Tick * 31 + (int)cue.Event * 7 + i);
            if (cue.Event is FeelEvent.PerfectClash or FeelEvent.ClashRecoil or FeelEvent.ClashBreak or FeelEvent.ClashLost or FeelEvent.EnergyCancel)
            {
                // Two strikes met: between the two fighters, as high as the hands (energy: the chest).
                float high = cue.Event == FeelEvent.EnergyCancel ? StrikeHeight : at.Y;
                at = (Floor(_duel.One.Position) + Floor(_duel.Two.Position)) / 2;
                at.Y += high;
                blow = Toward(cue.Hit.Attacker).toward;
            }
            var row = _inkSheet!.For(cue.Event, cue.Hit.Technique.Weight)!;
            float spark = SparkM(cue.Row);
            if (cue.Event == FeelEvent.Ko)
            {
                _markHold = cue.Row.HitStopFrames - 1;
                // You beaten: no explosion, a heavy blow's burst (Chan's brief).
                if (cue.Hit.Defender == Side.One && _inkSheet.For(FeelEvent.HeavyHit, Weight.Heavy) is { } heavy) (row, spark) = (heavy, SparkM(_feel[FeelEvent.HeavyHit]));
            }
            if (row.Shape == InkSheet.Splat) SplatAtEdge(row, spark, cue.Hit.Defender, seed);
            else _marks.Throw(row, spark, at, blow, seed, _camera.GlobalPosition);
        }
        _markCues.Clear();
        _landed[0] = _landed[1] = false;
    }

    /// <summary>The one beaten is all but on the floor: the ink spreads there.</summary>
    private void SpillThisTick(int side)
    {
        if (_spilt[side] || !_feelOn || !_duel[(Side)side].IsDown || _inkSheet!.SpillRow is not { } row) return;
        var limbs = _limbs[side][0];
        if (limbs[Hips].Y > SpillHipsM) return;
        _spilt[side] = true;
        _marks!.Spill(row, limbs[Hips].Lerp(limbs[Chest], 0.5f), (uint)(_duel.Tick * 31 + side));
    }

    /// <summary>The splat of a body slammed into the floor's edge: on the side it is nearest, as high as its chest.</summary>
    private void SplatAtEdge(InkRow row, float sparkM, Side struck, uint seed)
    {
        var chest = _limbs[(int)struck][0][Chest];
        var body = Floor(_duel[struck].Position);
        var room = InkRoom();
        bool alongX = Mathf.Abs(body.X) >= Mathf.Abs(body.Z);
        var inward = alongX ? Vector3.Left * Mathf.Sign(body.X) : Vector3.Forward * Mathf.Sign(body.Z);
        var at = chest;
        if (alongX) at.X = body.X > 0 ? room.X : -room.Y;
        else at.Z = body.Z > 0 ? room.Z : -room.W;
        _marks!.Splat(row, sparkM, at, inward, seed, _camera.GlobalPosition);
    }

    /// <summary>How far the ink behind the fighters may lie toward +x, -x, +z and -z: the floor's edge, or just behind a body past it.</summary>
    private Vector4 InkRoom()
    {
        float edge = _duel.ArenaWidthCm / 200f - InsideEdgeM;
        var room = new Vector4(edge, edge, edge, edge);
        Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        foreach (var body in new[] { _player, _opponent })
        {
            if (!body.Visible) continue;
            body.BodyPoints(points);
            foreach (var p in points)
                room = new Vector4(Mathf.Max(room.X, p.X + BehindBodyM), Mathf.Max(room.Y, BehindBodyM - p.X), Mathf.Max(room.Z, p.Z + BehindBodyM), Mathf.Max(room.W, BehindBodyM - p.Z));
        }
        float most = edge + InsideEdgeM + PastEdgeM;
        return room.Min(new Vector4(most, most, most, most));
    }

    /// <summary>The probe's marks (FightShots.MarkCostProbe): 0 nothing, 1 a medium hit's, 2 a heavy hit's, 6 one heavy trail, 7 a heavy hit and two trails, 8 a perfect parry's droplets, 9 a clash, 10 energies cancelling, 11 a landing, 12 the stun break's explosion, 13 the knockout's with its spill and a heavy trail, 14 a perfect clash, 15 your afterimage.</summary>
    internal void ShotMarkNow(int kind)
    {
        _marks!.Clear();
        _afterimage?.Clear();
        foreach (var trail in _trails) trail.Clear();
        if (kind == 0) return;
        if (kind == 15)
        {
            _afterimage!.Begin(_inkSheet!.For(FeelEvent.JustDodge, Weight.Light)!);
            _afterimage.Position = Vector3.Right * 0.6f;   // (beside you, not hidden behind you)
            return;
        }
        var at = (Floor(_duel.One.Position) + Floor(_duel.Two.Position)) / 2 + Vector3.Up * StrikeHeight;
        if (kind == 11)
        {
            LandingMark(Floor(_duel.Two.Position), Side.Two);
            return;
        }
        if (kind == 13) _marks.Spill(_inkSheet!.SpillRow!, Floor(_duel.Two.Position), 1);
        if (kind is 6 or 7 or 13)
        {
            // A swing as long as they come, over the head and down to the contact point.
            var row = _inkSheet!.Trail(Weight.Heavy)!;
            for (int t = 0; t < (kind == 7 ? 2 : 1); t++)
            {
                var way = new List<Vector3>();
                for (int k = 0; k <= 12; k++) way.Add(at + Vector3.Left * 0.8f + new Vector3(-Mathf.Cos(k * 0.2f) * (t == 0 ? 1 : -1), Mathf.Sin(k * 0.2f), 0) * 0.9f);
                _trails[t].Begin(row, InkAtlas.Shape(row.Shape)[t], way);
            }
            if (kind == 6) return;
        }
        var e = kind switch { 2 or 7 => FeelEvent.HeavyHit, 8 => FeelEvent.PerfectParry, 9 => FeelEvent.ClashRecoil, 10 => FeelEvent.EnergyCancel, 12 => FeelEvent.StunBreak, 13 => FeelEvent.Ko, 14 => FeelEvent.PerfectClash, _ => FeelEvent.Hit };
        float spark = _feel[e].SparkCm / 100f;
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
        at[Hips] = points[4];
        at[Chest] = points[4].Lerp(points[7], 0.6f);
    }

    /// <summary>
    /// A medium or heavy strike's trail: from its first hit frame (never earlier, so it announces nothing) the way the striking hand or
    /// foot came, then on with it while the strike can hit. A heavy one is brushed on with every swing; a medium one only as it lands.
    /// </summary>
    private void TrailThisTick(Side side)
    {
        int s = (int)side;
        var f = _duel[side];
        var move = f.Technique;
        bool striking = _feelOn && !_duel.IsOver && f.State == FighterState.Active && move != null && move.Damage > 0
            && move.Category != Category.Qinna;
        var row = striking ? _inkSheet!.Trail(move!.Weight) : null;
        if (row == null)
        {
            if (_striking[s]) _trails[2 * s + _trailNow[s]].Release();
            _striking[s] = false;
            return;
        }
        int limb;
        if (_striking[s])
        {
            limb = _trailLimb[s];
            _trails[2 * s + _trailNow[s]].Grow(_limbs[s][0][limb]);
            if (_landed[s]) _trails[2 * s + _trailNow[s]].Complete();
            return;
        }
        // A medium strike's stroke is its impact's: a miss leaves none. A heavy one's follows the swing, hit or miss (Chan).
        if (move!.Weight != Weight.Heavy && !_landed[s]) return;
        _striking[s] = true;
        limb = StrikingLimb(side, move!);
        if (limb < 0) return;
        _trailLimb[s] = limb;
        _trailNow[s] = 1 - _trailNow[s];
        var strokes = InkAtlas.Shape(row.Shape);
        if (strokes.Length == 0) return;
        _trails[2 * s + _trailNow[s]].Begin(row, strokes[_duel.Tick % strokes.Length], WayOf(s, limb, f.MoveFrame), sweep: !_landed[s]);
    }

    private readonly int[] _trailLimb = { 0, 0 };

    /// <summary>The way a limb came to where it is, oldest first: back to the top of its swing, within this move, and the swing's run-up.</summary>
    private List<Vector3> WayOf(int side, int limb, int ticks)
    {
        var kept = _limbs[side];
        int round = limb < 2 ? Chest : Hips;
        var way = new List<Vector3> { kept[0][limb] };
        float length = 0;
        int last = 0;
        for (int i = 1; i < kept.Count && i <= ticks && length < LongestTrailM; i++)
        {
            var step = way[^1] - kept[i][limb];
            if (way.Count > 1 && (step.Length() < RestM || step.Dot(way[^2] - way[^1]) < 0)) break;
            if (step.Length() < RestM) continue;   // (already still on its first hit frame)
            var (fromPivot, toPivot) = (kept[last][round], kept[i][round]);
            var (from, to) = (way[^1] - fromPivot, kept[i][limb] - toPivot);
            float turn = from.AngleTo(to);
            int pieces = Mathf.Max(1, Mathf.CeilToInt(turn / SwingStep));
            var axis = from.Cross(to);
            axis = axis.LengthSquared() > 1e-6f ? axis.Normalized() : Vector3.Up;
            for (int k = 1; k <= pieces; k++)
            {
                float t = k / (float)pieces;
                var at = k == pieces ? kept[i][limb]
                    : fromPivot.Lerp(toPivot, t) + from.Normalized().Rotated(axis, turn * t) * Mathf.Lerp(from.Length(), to.Length(), t);
                length += at.DistanceTo(way[^1]);
                way.Add(at);
            }
            last = i;
        }
        // The run-up: on round the same way, further and further out.
        if (way.Count > 1 && length < SwungTrailM)
        {
            var pivot = kept[last][round];
            var (first, start) = (kept[0][limb] - kept[0][round], way[^1] - pivot);
            var axis = first.Cross(start);
            axis = axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Up;
            for (float turn = SwingStep; turn <= SwingBack && length < SwungTrailM; turn += SwingStep)
            {
                var at = pivot + start.Normalized().Rotated(axis, turn) * (start.Length() + SwingOutM * turn / SwingBack);
                length += at.DistanceTo(way[^1]);
                way.Add(at);
            }
        }
        way.Reverse();
        return way;
    }

    /// <summary>From the attacker to the one struck, along the floor, and how far.</summary>
    private (Vector3 toward, float apart) Toward(Side attacker)
    {
        var toward = Floor(_duel[attacker == Side.One ? Side.Two : Side.One].Position) - Floor(_duel[attacker].Position);
        toward.Y = 0;
        float apart = toward.Length();
        return (apart > 0.01f ? toward / apart : -_player.GlobalBasis.Z, apart);
    }

    /// <summary>
    /// The hand or foot (its number in the limbs) that strikes: the one reaching farthest toward the one struck; low down, where the
    /// standing foot reaches too, the one that moved most as it landed. -1 if none.
    /// </summary>
    private int StrikingLimb(Side attacker, Technique move)
    {
        var a = Floor(_duel[attacker].Position);
        var toward = Toward(attacker).toward;
        var limbs = _limbs[(int)attacker][0];
        bool low = move.Height == HitHeight.Low;
        int best = -1;
        const int LowTicks = 4;
        float farthest = 0.1f;
        for (int i = 0; i < Limbs; i++)
        {
            if (i >= 2 && limbs[i].Y < StandingFootM && !low) continue;
            float reach = (limbs[i] - a).Dot(toward);
            if (low && reach > farthest)
            {
                var then = _limbs[(int)attacker][Mathf.Min(LowTicks, _limbs[(int)attacker].Count - 1)];
                reach = 0.1f + (limbs[i] - limbs[Hips]).DistanceTo(then[i] - then[Hips]);
            }
            if (reach <= farthest) continue;
            farthest = reach;
            best = i;
        }
        return best;
    }

    /// <summary>Where a strike landed and which way it was going: the attacker's hand or foot reaching farthest toward the one struck.</summary>
    private (Vector3 at, Vector3 blow) Contact(HitEvent hit)
    {
        var (toward, apart) = Toward(hit.Attacker);
        int best = StrikingLimb(hit.Attacker, hit.Technique);
        if (best < 0) return (StrikePoint(hit), toward);
        var limbs = _limbs[(int)hit.Attacker];
        var at = limbs[0][best];
        // On the near side of the one struck: a fist drawn through the body still lands on it.
        float past = (at - Floor(_duel[hit.Attacker].Position)).Dot(toward) - (apart - 0.15f);
        if (past > 0) at -= toward * past;
        var moving = limbs.Count > 1 ? limbs[0][best] - limbs[1][best] : Vector3.Zero;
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
        var room = InkRoom();
        _afterimage?.Frame();
        var ledge = RoomWanted == ChamberRoom.RoomKind.Summit ? new Vector2(_duel.ArenaWidthCm / 200f + LedgeOutM, LedgeHighM) : Vector2.Zero;
        _marks.Frame(far + BackdropM, room, ledge);
        foreach (var trail in _trails) trail.Frame(far + BackdropM, room, ledge);
    }
}
