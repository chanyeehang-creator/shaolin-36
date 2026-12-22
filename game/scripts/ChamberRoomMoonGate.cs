using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The moon-gate hall (the environment brief, step E3): the scripture hall with its left side wall (+Z, the sun's side) opened by
/// a round moon gate, a lattice window each side of it, and the mountains beyond. A sill closes the gate. The
/// wall shades the floor, and the gate and the lattices let the light fall on it (Chan's pick of two versions, 2026-12-22).
/// </summary>
public partial class ChamberRoom
{
    private const float GateRadius = 2f, GateMiddle = 2.45f, GateRim = 0.16f, GateDeep = 0.3f;   // (its sill: 0.45 m)
    private const float GateBay = 2.45f;                                      // the gate's share of the wall, either way
    private const float LatticeBottom = 1f, LatticeTop = 4.1f, LatticeMargin = 0.6f, Bar = 0.045f, BarGap = 0.23f;
    private const float FarViewOut = 1.2f;
    private static Shader? _farShader;

    private void GateWall(Wall w)
    {
        const float face = -0.06f;
        float end = _doorWallX + PastCorner, window = _doorWallX - LatticeMargin;
        Vector3 P(float x, float y, float z = face) => w.At(x, y, z);
        void Plaster(Piece p, float x0, float x1, float y0, float y1) =>
            p.Quad(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1), w.Inward, ChamberRoom.Plaster, PlasterPart);
        void Along(Piece p, float x0, float x1, float y, float high, float deep, float tone, int part) =>
            p.Box(P((x0 + x1) / 2, y + high / 2, face + deep / 2), new Vector3(x1 - x0, high, deep), tone, turn: w.Turn, part: part);
        void Upright(Piece p, float x, float y0, float y1, float wide, float deep, float tone, int part) =>
            p.Box(P(x, (y0 + y1) / 2, face + deep / 2), new Vector3(wide, y1 - y0, deep), tone, turn: w.Turn, part: part);

        // The gate's bay: plaster round the opening, in upright strips from it to the floor and to the top.
        var wall = new Piece(this);
        const int steps = 48;
        for (int i = 0; i < steps; i++)
        {
            float a0 = Mathf.Pi * i / steps, a1 = Mathf.Pi * (i + 1) / steps;
            float x0 = GateRadius * Mathf.Cos(a0), x1 = GateRadius * Mathf.Cos(a1), h0 = GateRadius * Mathf.Sin(a0), h1 = GateRadius * Mathf.Sin(a1);
            wall.Quad(P(x0, GateMiddle + h0), P(x1, GateMiddle + h1), P(x1, WallHeight), P(x0, WallHeight), w.Inward, ChamberRoom.Plaster, PlasterPart);
            wall.Quad(P(x0, GateMiddle - h0), P(x1, GateMiddle - h1), P(x1, 0), P(x0, 0), w.Inward, ChamberRoom.Plaster, PlasterPart);
        }
        Plaster(wall, -GateBay, -GateRadius, 0, WallHeight);
        Plaster(wall, GateRadius, GateBay, 0, WallHeight);
        Along(wall, -GateBay, GateBay, 0, SkirtingHeight, 0.05f, Beam, SkirtingPart);
        Along(wall, -GateBay, GateBay, BeamBottom, BeamHeight, 0.16f, Beam, WallBeamPart);
        Place(wall, "GateWall", true, true);

        // Its rim: a ring standing proud of the plaster, and the wall's thickness inside it.
        var rim = new Piece(this);
        int ring = NextPart(), inside = NextPart();
        const float proud = face + 0.07f, behind = face - GateDeep;
        for (int i = 0; i < 2 * steps; i++)
        {
            float a0 = Mathf.Pi * i / steps, a1 = Mathf.Pi * (i + 1) / steps;
            Vector3 R(float a, float r, float z) => P(r * Mathf.Cos(a), GateMiddle + r * Mathf.Sin(a), z);
            var outward = w.Along * Mathf.Cos((a0 + a1) / 2) + Vector3.Up * Mathf.Sin((a0 + a1) / 2);
            const float r0 = GateRadius, r1 = GateRadius + GateRim;
            rim.Quad(R(a0, r0, proud), R(a1, r0, proud), R(a1, r1, proud), R(a0, r1, proud), w.Inward, Beam, ring);
            rim.Quad(R(a0, r1, face), R(a1, r1, face), R(a1, r1, proud), R(a0, r1, proud), outward, Beam, ring);
            rim.Quad(R(a0, r0, behind), R(a1, r0, behind), R(a1, r0, proud), R(a0, r0, proud), -outward, Timber, inside);
        }
        Place(rim, "GateRim", true, true);

        // A lattice window each side: upright bars crossed by two rows of small squares at the top and at the bottom.
        foreach (int side in new[] { -1, 1 })
        {
            float lo = side < 0 ? -window : GateBay, hi = side < 0 ? -GateBay : window, outer = side * end, edge = side * window;
            string name = side < 0 ? "Near" : "Far";
            var solid = new Piece(this);
            Plaster(solid, lo, hi, 0, LatticeBottom);
            Plaster(solid, lo, hi, LatticeTop, WallHeight);
            Plaster(solid, Mathf.Min(outer, edge), Mathf.Max(outer, edge), 0, WallHeight);
            float from = Mathf.Min(outer, side * GateBay), to = Mathf.Max(outer, side * GateBay);
            Along(solid, from, to, 0, SkirtingHeight, 0.05f, Beam, SkirtingPart);
            Along(solid, from, to, BeamBottom, BeamHeight, 0.16f, Beam, WallBeamPart);
            Place(solid, $"GateSide{name}", true, true);

            var lattice = new Piece(this);
            int frame = NextPart(), bars = NextPart();
            foreach (float x in new[] { lo + 0.05f, hi - 0.05f }) Upright(lattice, x, LatticeBottom - 0.1f, LatticeTop + 0.1f, 0.1f, 0.1f, Timber, frame);
            foreach (float y in new[] { LatticeBottom - 0.1f, LatticeTop }) Along(lattice, lo, hi, y, 0.1f, 0.1f, Timber, frame);
            int count = Mathf.RoundToInt((hi - lo - 0.2f) / BarGap);
            for (int i = 1; i < count; i++) Upright(lattice, lo + 0.1f + i * (hi - lo - 0.2f) / count, LatticeBottom, LatticeTop, Bar, 0.05f, Timber, bars);
            foreach (float up in new[] { 0.24f, 0.48f, 0.56f })
            {
                Along(lattice, lo, hi, LatticeBottom + up, Bar, 0.05f, Timber, bars);
                Along(lattice, lo, hi, LatticeTop - up - Bar, Bar, 0.05f, Timber, bars);
            }
            Place(lattice, $"Lattice{name}", true, true);
        }
        // The wall's shadow runs on past its ends, where the door walls would close the room.
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 a = P(side * end, 0), b = P(side * (end + 6), 0), up = Vector3.Up * WallHeight;
            _shades.AddRange(new[] { a, b, b + up, a, b + up, a + up });
        }
        FarView(w);
    }

    /// <summary>
    /// The mountains past the gate: a card just outside the wall, painted by the way it is looked through (far_view.gdshader), so
    /// they stay as far off as the sky wherever the camera goes.
    /// </summary>
    private void FarView(Wall w)
    {
        _farShader ??= GD.Load<Shader>("res://art/shaders/far_view.gdshader");
        var paint = new ShaderMaterial { Shader = _farShader };
        paint.SetShaderParameter("view", GD.Load<Texture2D>("res://art/room/far_view.png"));
        paint.SetShaderParameter("paper", Brand.Paper.Paper);
        paint.SetShaderParameter("farthest", Brand.PaperShade.Paper);
        paint.SetShaderParameter("nearer", Brand.WashPale.Paper);
        paint.SetShaderParameter("line", Brand.InkPale.Paper);
        paint.SetShaderParameter("outward", -w.Inward);
        var card = new MeshInstance3D
        {
            Name = "FarView",
            Mesh = new QuadMesh { Size = new Vector2(2 * _doorWallX + 8, 14) },
            Transform = new Transform3D(w.Turn, w.At(0, 1, -FarViewOut)),
            MaterialOverride = paint,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(card);
        AddBlocker(card, card.Transform * card.GetAabb());
    }
}
