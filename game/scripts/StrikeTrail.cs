using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Looks;

namespace Shaolin36.Game;

/// <summary>
/// One brush stroke along the way a striking hand or foot went (Chan's ink brief, V2), drawn behind both fighters by
/// ink_trail.gdshader. It grows with the limb while the strike can hit, then dries from its tail over its row's life. The fight owns a
/// few of them, made once (ArenaMarks.cs). Look only.
/// </summary>
public partial class StrikeTrail : MeshInstance3D
{
    private const int Points = 24;      // the shader's POINTS
    private const int WarmFrames = 3;
    private const float ShortestM = 0.25f;   // a limb that barely moved leaves nothing

    private readonly ShaderMaterial _ink;
    private readonly List<Vector3> _way = new();
    private readonly Vector3[] _even = new Vector3[Points];
    private const float SweepFrames = 5, SweptAtFirst = 0.5f;   // a miss's stroke is brushed on at this pace, this much of it there as the limb drops
    private float _age, _life, _width, _drawn = 1;
    private bool _alive, _growing, _changed;
    private int _warm = WarmFrames;

    public StrikeTrail()
    {
        _ink = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_trail.gdshader") };
        _ink.SetShaderParameter("atlas", InkAtlas.Texture);
        _ink.SetShaderParameter("ink", Brand.Ink.Paper);
        Mesh = new PlaneMesh { Size = new Vector2(2, 2), Orientation = PlaneMesh.OrientationEnum.Z, SubdivideWidth = 2 * Points - 1, SubdivideDepth = 1 };
        CustomAabb = new Aabb(new Vector3(-50, -5, -50), new Vector3(100, 30, 100));
        MaterialOverride = _ink;
        CastShadow = ShadowCastingSetting.Off;
        Clear();
    }

    public bool Alive => _alive;

    /// <summary>Its limb is still striking: it goes on growing.</summary>
    public bool Growing => _alive && _growing;

    public void Clear()
    {
        _alive = _growing = false;
        _ink.SetShaderParameter("width_px", 0f);
    }

    /// <summary>A strike's first hit frame: the way its limb came, oldest first. <paramref name="cell"/>: which stroke of the atlas.</summary>
    /// <param name="sweep">Brushed on over a few frames, from where the swing began down to the limb; false: whole at once.</param>
    public void Begin(InkRow row, int cell, IEnumerable<Vector3> way, bool sweep = false)
    {
        _drawn = sweep ? SweptAtFirst : 1;
        _way.Clear();
        _way.AddRange(way);
        _age = 0;
        _life = row.LifeFrames;
        _width = Brand.StrokeBrush.Px * row.SizePct / 100f;
        _alive = _growing = _changed = true;
        _ink.SetShaderParameter("cell_rect", InkAtlas.Cells[cell].Rect);
    }

    /// <summary>The limb went on to <paramref name="to"/>. Drawn back, the stroke is over.</summary>
    public void Grow(Vector3 to)
    {
        if (!Growing) return;
        var step = to - _way[^1];
        if (step.Length() < 0.01f) return;
        if (_way.Count > 1 && step.Dot(_way[^1] - _way[^2]) < 0) { _growing = false; return; }
        _way.Add(to);
        _changed = true;
    }

    /// <summary>The blow landed: the stroke is whole on the frozen frame.</summary>
    public void Complete()
    {
        if (_drawn < 1) _changed = true;
        _drawn = 1;
    }

    /// <summary>The strike can hit no more: from now it dries.</summary>
    public void Release() => _growing = false;

    /// <summary>The fight's screen time goes on (0 in hit-stop).</summary>
    public void Advance(float frames)
    {
        if (!_alive) return;
        if (_drawn < 1 && frames > 0)
        {
            _drawn = Mathf.Min(1, _drawn + frames / SweepFrames);
            _changed = true;
        }
        if (_growing || _drawn < 1) return;
        _age += frames;
        if (_age >= _life) Clear();
    }

    /// <summary>Once a drawn frame: how far behind the fighters the backdrop is.</summary>
    public void Frame(float behindM, Vector4 room, Vector2 ledge)
    {
        Visible = _alive || _warm > 0;   // (the first frames draw it empty, to build its shader while loading)
        if (_warm > 0) _warm--;
        if (!_alive) return;
        if (_changed)
        {
            _ink.SetShaderParameter("width_px", Spread() >= ShortestM ? _width : 0f);
            _ink.SetShaderParameter("path", _even);
            _changed = false;
        }
        _ink.SetShaderParameter("worn", _age / _life);
        _ink.SetShaderParameter("behind_m", behindM);
        _ink.SetShaderParameter("room", room);
        _ink.SetShaderParameter("ledge", ledge);
    }

    /// <summary>The way as a smooth curve through its points, evenly spaced; returns its length.</summary>
    private float Spread()
    {
        const int between = 6;
        var fine = new List<Vector3>(_way.Count * between);
        for (int i = 0; i + 1 < _way.Count; i++)
        {
            var (a, b) = (_way[System.Math.Max(i - 1, 0)], _way[i]);
            var (c, d) = (_way[i + 1], _way[System.Math.Min(i + 2, _way.Count - 1)]);
            for (int k = 0; k < between; k++) fine.Add(b.CubicInterpolate(c, a, d, k / (float)between));
        }
        fine.Add(_way[^1]);
        float length = 0;
        for (int i = 1; i < fine.Count; i++) length += fine[i].DistanceTo(fine[i - 1]);
        float shown = length * _drawn;
        int at = 0;
        float passed = 0;
        for (int i = 0; i < Points; i++)
        {
            float want = shown * i / (Points - 1);
            while (at + 2 < fine.Count && passed + fine[at].DistanceTo(fine[at + 1]) < want) passed += fine[at].DistanceTo(fine[++at]);
            float piece = at + 1 < fine.Count ? fine[at].DistanceTo(fine[at + 1]) : 0;
            _even[i] = piece > 1e-5f ? fine[at].Lerp(fine[at + 1], Mathf.Clamp((want - passed) / piece, 0f, 1f)) : fine[at];
        }
        return length;
    }
}
