using System.Collections.Generic;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The Buddha hall (the environment brief, step E4), the mini boss's: the shared shell on the big floor. Chan's seated Buddha
/// (scripts/buddha_statue.py), solid black with a few paper lines, sits against the middle of the right side wall (-Z, in the
/// sun) on a pale stone plinth, tall so the black starts at about a fighter's head (Chan, 2026-12-22). Beside it an altar table
/// with incense. The left side wall (+Z) has high windows: their piers and rails lay long bars of shadow across the floor.
/// </summary>
public partial class ChamberRoom
{
    private const float HallSideOut = 2.9f;   // the side walls past the floor's edge: room for the plinth
    private const float StatueHeight = 3.6f, PlinthHeight = 1.5f, PlinthWidth = 3.7f, PlinthDepth = 2.15f;
    private const float TableAt = 3.5f, TableWidth = 1.7f, TableHeight = 1.0f, TableDepth = 0.6f;
    private const int HighWindows = 4;
    private const float WindowBottom = 3f, WindowTop = 5f, PierWidth = 0.5f, RailHeight = 0.3f;

    private readonly List<MeshInstance3D> _altar = new();   // the statue on its plinth: seen through as one (SeeThrough)

    private void BuddhaAltar(Wall w)
    {
        const float face = -0.05f;
        // The plinth: a foot, a body and a top slab standing out a little.
        var plinth = new Piece(this);
        float middle = face + 0.05f + PlinthDepth / 2;
        void Slab(float bottom, float top, float grow, float tone) =>
            plinth.Box(w.At(0, (bottom + top) / 2, middle), new Vector3(PlinthWidth + 2 * grow, top - bottom, PlinthDepth + 2 * Mathf.Min(grow, 0.05f)), tone, turn: w.Turn);
        Slab(0, 0.24f, 0.12f, Timber);
        Slab(0.24f, PlinthHeight - 0.2f, 0, Stone);
        Slab(PlinthHeight - 0.2f, PlinthHeight, 0.12f, Stone);
        _altar.Add(Place(plinth, "Plinth", true, false));

        var statue = new Piece(this);
        statue.Model(StatueMesh(), new Transform3D(w.Turn.Scaled(Vector3.One * StatueHeight), w.At(0, PlinthHeight, middle)), Black, Ink.Statue);
        _altar.Add(Place(statue, "Buddha", true, false));

        // The altar table: a plain top on four legs, a rail under it; a black bowl of incense on it.
        var table = new Piece(this);
        float at = face + 0.25f + TableDepth / 2;
        table.Box(w.At(TableAt, TableHeight - 0.05f, at), new Vector3(TableWidth, 0.1f, TableDepth), Timber, Ink.Grain, w.Turn);
        int legs = NextPart();
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
                table.Box(w.At(TableAt + x * (TableWidth / 2 - 0.16f), (TableHeight - 0.1f) / 2, at + z * (TableDepth / 2 - 0.09f)),
                    new Vector3(0.1f, TableHeight - 0.1f, 0.1f), Timber, Ink.Grain, w.Turn, legs);
        table.Box(w.At(TableAt, TableHeight - 0.18f, at + TableDepth / 2 - 0.09f), new Vector3(TableWidth - 0.3f, 0.14f, 0.06f), Beam, turn: w.Turn);
        table.Cylinder(w.At(TableAt, TableHeight + 0.09f, at), 0.1f, 0.18f, Black, sides: 16, topRadius: 0.17f);
        Place(table, "AltarTable", true, true);

        // Two threads of smoke, still: ink ribbons standing flat to the wall, winding wider and thinner as they rise.
        var smoke = new Piece(this);
        int ink = NextPart();
        const int steps = 60;
        for (int thread = 0; thread < 2; thread++)
        {
            float high = thread == 0 ? 2.5f : 1.7f, lean = thread == 0 ? 0.35f : -0.3f, turnAt = thread * 2.1f;
            Vector3 Middle(float t) => w.At(TableAt + lean * t * t + (0.03f + 0.2f * t) * (Mathf.Sin(turnAt + 9f * t) - Mathf.Sin(turnAt)) * Mathf.Min(1, 4 * t),
                TableHeight + 0.18f + high * t, at);
            for (int i = 0; i < steps; i++)
            {
                float t0 = (float)i / steps, t1 = (i + 1f) / steps;
                Vector3 Side(float t) => w.Inward.Cross(Middle(t + 0.01f) - Middle(t - 0.01f)).Normalized() * Mathf.Lerp(0.013f, 0.005f, t);
                smoke.Quad(Middle(t0) - Side(t0), Middle(t0) + Side(t0), Middle(t1) + Side(t1), Middle(t1) - Side(t1), w.Inward, Black, ink);
            }
        }
        Place(smoke, "Smoke", false, true);
    }

    private static Mesh? _statue;

    private static Mesh StatueMesh()
    {
        if (_statue != null) return _statue;
        var scene = GD.Load<PackedScene>("res://art/room/buddha.glb").Instantiate();
        _statue = ((MeshInstance3D)scene.FindChildren("*", nameof(MeshInstance3D), owned: false)[0]).Mesh;
        scene.Free();
        return _statue;
    }

    /// <summary>The left side wall with a row of high windows. The wall itself doesn't cast (the floor would lie in shade): the
    /// piers between the windows do, drawn on upward as the posts' shadows are, and the rails under and over them.</summary>
    private void WindowWall(Wall w)
    {
        const float face = -0.06f;
        float end = _doorWallX + PastCorner, reach = _half - 0.2f, step = 2 * reach / HighWindows;
        Vector3 P(float x, float y, float z = face) => w.At(x, y, z);
        void Plain(Piece p, float x0, float x1, float y0, float y1) => p.Quad(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1), w.Inward, Plaster, PlasterPart);
        void Shade(float x0, float x1, float y0, float y1) => _shades.AddRange(new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y0), P(x1, y1), P(x0, y1) });
        for (int i = 0; i < HighWindows; i++)
        {
            float a = -reach + i * step, b = a + step, lo = a + PierWidth / 2, hi = b - PierWidth / 2;
            float from = i == 0 ? -end : a, to = i == HighWindows - 1 ? end : b;
            var wall = new Piece(this);
            Plain(wall, from, to, 0, WindowBottom);
            Plain(wall, from, to, WindowTop, WallHeight);
            Plain(wall, from, lo, WindowBottom, WindowTop);
            Plain(wall, hi, to, WindowBottom, WindowTop);
            wall.Box(P((from + to) / 2, SkirtingHeight / 2, face + 0.025f), new Vector3(to - from, SkirtingHeight, 0.05f), Beam, turn: w.Turn, part: SkirtingPart);
            wall.Box(P((from + to) / 2, BeamBottom + BeamHeight / 2, face + 0.08f), new Vector3(to - from, BeamHeight, 0.16f), Beam, turn: w.Turn, part: WallBeamPart);
            int frame = NextPart(), bars = NextPart();
            foreach (float x in new[] { lo, hi })
                wall.Box(P(x, (WindowBottom + WindowTop) / 2, face + 0.05f), new Vector3(0.1f, WindowTop - WindowBottom + 0.1f, 0.1f), Beam, turn: w.Turn, part: frame);
            foreach (float y in new[] { WindowBottom, WindowTop })
                wall.Box(P((lo + hi) / 2, y, face + 0.05f), new Vector3(hi - lo, 0.1f, 0.1f), Beam, turn: w.Turn, part: frame);
            for (int k = 1; k < 8; k++)
                wall.Box(P(Mathf.Lerp(lo, hi, k / 8f), (WindowBottom + WindowTop) / 2), new Vector3(0.06f, WindowTop - WindowBottom, 0.06f), Timber, turn: w.Turn, part: bars);
            Place(wall, $"WindowWall{i}", false, true);
            if (i > 0) Shade(a - PierWidth / 2, a + PierWidth / 2, 0, PostShadowM);
        }
        foreach (float y in new[] { WindowBottom - RailHeight, WindowTop }) Shade(-end, end, y, y + RailHeight);
        FarView(w);
    }
}
