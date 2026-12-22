using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The summit courtyard (the environment brief, step E5), the boss's: no roof and no shell walls. A bagua on the floor, a low stone
/// wall at its edge with lanterns on its piers, the one door (the way in, -X) under a small roof, an old pine outside one corner, and
/// all round it mountains in a sea of drifting cloud (cloud_sea.gdshader).
/// </summary>
public partial class ChamberRoom
{
    private const float CourtWallIn = 0.12f, CourtWallThick = 0.4f, CourtWallHeight = 1f, CopingHeight = 0.12f;
    private const float CourtDoorOut = CourtWallIn + CourtWallThick / 2;
    private const float PierWide = 0.56f, PierHeight = 1.3f;
    private const float SkyRadius = 60f;
    private ShaderMaterial? _clouds;

    /// <summary>For the speed test: the courtyard without its sky.</summary>
    internal bool SkyShown { set => GetNode<Node3D>("CloudSea").Visible = value; }

    private void Courtyard(Wall far, Wall near)
    {
        FloorBagua();
        float line = _half + CourtWallIn + CourtWallThick / 2;
        var left = new Wall(new Vector3(0, 0, line), Vector3.Left, Vector3.Forward);
        var right = new Wall(new Vector3(0, 0, -line), Vector3.Right, Vector3.Back);
        far = new Wall(new Vector3(line, 0, 0), far.Along, far.Inward);
        near = new Wall(new Vector3(-line, 0, 0), near.Along, near.Inward);
        foreach (var (w, name) in new[] { (far, "Far"), (left, "Left"), (right, "Right") })
        {
            StoneWall(w, -line, 0, name + "WallA");
            StoneWall(w, 0, line, name + "WallB");
            Lantern(w.At(0, 0, 0), name + "Lantern");
        }
        float jamb = DoorWidth / 2 + LintelPast;
        StoneWall(near, -line, -jamb, "NearWallA");
        StoneWall(near, jamb, line, "NearWallB");
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 }) Lantern(new Vector3(x * line, 0, z * line), $"Corner{(x < 0 ? "Near" : "Far")}{(z < 0 ? "Right" : "Left")}");
        GateRoof(near);
        Pine(new Vector3(line + 2.3f, -1.6f, -line - 2.3f));
        CloudSea();
    }

    // ------------------------------------------------------------------ the floor

    /// <summary>The trigrams round the bagua by where they lie, degrees from +X (away from the entry) toward +Z: their lines from the
    /// middle out, true for a whole one. The pause menu's (MenuPage.Trigrams), its top toward +X: 乾 there, 坤 at the entry.</summary>
    private static readonly (float turn, bool[] lines)[] FloorTrigrams =
    {
        (0, new[] { true, true, true }), (180, new[] { false, false, false }),
        (-90, new[] { true, false, true }), (90, new[] { false, true, false }),
        (-45, new[] { true, true, false }), (45, new[] { false, true, true }),
        (-135, new[] { true, false, false }), (135, new[] { false, false, true }),
    };

    /// <summary>
    /// The bagua, laid a few millimetres over the slabs in wash-pale and paper; its hair lines are the line pass's, drawn where two
    /// parts meet. An octagon band, eight panels each carrying a trigram, a yin-yang in the middle.
    /// </summary>
    private void FloorBagua()
    {
        const float inner = 2.6f, panels = 4.9f, yard = 5.95f, band = 6.25f, yinYang = 1.75f;   // (each octagon: middle to side, metres)
        const float low = 0.002f, high = 0.004f, top = 0.005f;
        var p = new Piece(this);
        float half = Mathf.Tan(Mathf.Pi / 8);
        Vector3 At(float turn, float out_, float along, float y)
        {
            float a = Mathf.DegToRad(turn);
            return new Vector3(out_ * Mathf.Cos(a) - along * Mathf.Sin(a), y, out_ * Mathf.Sin(a) + along * Mathf.Cos(a));
        }
        void Bar(float turn, float r0, float r1, float a0, float a1, float b0, float b1, float y, float tone, int part) =>
            p.Quad(At(turn, r0, a0, y), At(turn, r0, a1, y), At(turn, r1, b1, y), At(turn, r1, b0, y), Vector3.Up, tone, part);
        int middle = NextPart(), edge = NextPart(), marks = NextPart();
        int[] ring = { NextPart(), NextPart(), NextPart(), NextPart() };
        for (int i = 0; i < 8; i++)
        {
            var (turn, lines) = FloorTrigrams[i];
            int odd = Mathf.RoundToInt((turn + 180) / 45) % 2;   // (neighbours differ, so a line runs between them)
            void Side(float r0, float r1, float tone, int part) => Bar(turn, r0, r1, -r0 * half, r0 * half, -r1 * half, r1 * half, low, tone, part);
            Side(0, inner, Paper, middle);
            Side(inner, panels, Paper, ring[odd]);
            Side(panels, yard, Paper, ring[2 + odd]);
            Side(yard, band, WashPale, edge);
            for (int k = 0; k < 3; k++)
            {
                const float length = 0.92f, thick = 0.13f, gap = 0.14f;   // (half of each)
                float r = 3.25f + 0.45f * k;
                if (lines[k]) Bar(turn, r - thick, r + thick, -length, length, -length, length, high, WashPale, marks);
                else
                    foreach (int s in new[] { -1, 1 }) Bar(turn, r - thick, r + thick, s * gap, s * length, s * gap, s * length, high, WashPale, marks);
            }
        }
        // The yin-yang: the pale half on 坎's side (+Z), as in the menu; each half with the other's dot.
        const int steps = 48;
        int light = NextPart(), dark = NextPart(), dots = NextPart();
        void Strips(float radius, float from, System.Func<float, (float lo, float hi)> across, float y, float tone, int part)
        {
            for (int i = 0; i < steps; i++)
            {
                float u0 = -radius * Mathf.Cos(Mathf.Pi * i / steps), u1 = -radius * Mathf.Cos(Mathf.Pi * (i + 1) / steps);
                var (a, b) = across(u0);
                var (c, d) = across(u1);
                p.Quad(new Vector3(from + u0, y, a), new Vector3(from + u0, y, b), new Vector3(from + u1, y, d), new Vector3(from + u1, y, c), Vector3.Up, tone, part);
            }
        }
        float Round(float radius, float u) => Mathf.Sqrt(Mathf.Max(0, radius * radius - u * u));
        float Bend(float u) => Mathf.Sign(u) * Round(yinYang / 2, Mathf.Abs(u) - yinYang / 2);
        Strips(yinYang, 0, u => (-Round(yinYang, u), Bend(u)), high, Paper, light);
        Strips(yinYang, 0, u => (Bend(u), Round(yinYang, u)), high, WashPale, dark);
        const float dot = 0.22f;
        Strips(dot, yinYang / 2, u => (-Round(dot, u), Round(dot, u)), top, WashPale, dots);
        Strips(dot, -yinYang / 2, u => (-Round(dot, u), Round(dot, u)), top, Paper, dots);
        Place(p, "Bagua", false, false);
    }

    // ------------------------------------------------------------------ the wall, its lanterns, the gate

    /// <summary>A stretch of the low wall: bricks (their joints the shader's) under a coping that stands out a little.</summary>
    private void StoneWall(Wall w, float from, float to, string name)
    {
        var p = new Piece(this);
        float middle = (from + to) / 2, length = to - from, brick = CourtWallHeight - CopingHeight;
        p.Box(w.At(middle, brick / 2, 0), new Vector3(length, brick, CourtWallThick), Timber, Ink.Brick, w.Turn);
        p.Box(w.At(middle, brick + CopingHeight / 2, 0), new Vector3(length, CopingHeight, CourtWallThick + 0.1f), Stone, turn: w.Turn);
        Place(p, name, true, true);
    }

    /// <summary>A stone lantern on its pier: a black foot, the pier and its cap, a light box with dark windows, a flared roof, a ball.</summary>
    private void Lantern(Vector3 at, string name)
    {
        var p = new Piece(this);
        void Block(float y0, float y1, float wide, float tone) => p.Box(at + Vector3.Up * (y0 + y1) / 2, new Vector3(wide, y1 - y0, wide), tone);
        Block(0, 0.26f, PierWide + 0.1f, StoneBase);
        Block(0.26f, PierHeight, PierWide, Timber);
        Block(PierHeight, PierHeight + 0.1f, PierWide + 0.1f, Stone);
        float foot = PierHeight + 0.1f, box = foot + 0.36f;
        Block(foot, box, 0.36f, Timber);
        int dark = NextPart();
        foreach (var way in new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back })
        {
            var along = Vector3.Up.Cross(way);
            Vector3 P(float x, float y) => at + way * 0.183f + along * x + Vector3.Up * y;
            p.Quad(P(-0.08f, foot + 0.08f), P(0.08f, foot + 0.08f), P(0.08f, box - 0.06f), P(-0.08f, box - 0.06f), way, Black, dark);
        }
        // the roof: four sides, steep above and flaring out at the eaves
        int roof = NextPart();
        (float y, float r)[] rings = { (box, 0.42f), (box + 0.05f, 0.43f), (box + 0.14f, 0.25f), (box + 0.3f, 0.07f) };
        for (int i = 0; i + 1 < rings.Length; i++)
            p.Cylinder(at + Vector3.Up * (rings[i].y + rings[i + 1].y) / 2, rings[i].r * 1.3f, rings[i + 1].y - rings[i].y, Beam, sides: 4, topRadius: rings[i + 1].r * 1.3f,
                part: roof, caps: i == 0);
        p.Cylinder(at + Vector3.Up * (box + 0.35f), 0.075f, 0.12f, Timber, sides: 10);
        Place(p, name, true, true);
    }

    /// <summary>What holds the entry's plaque without a wall behind it, and the small roof over it.</summary>
    private void GateRoof(Wall w)
    {
        var p = new Piece(this);
        float under = DoorHeight + 0.03f + LintelHeight, eaves = 3.86f, half = DoorWidth / 2 + LintelPast;
        p.Box(w.At(0, (under + eaves) / 2, -0.2f), new Vector3(2 * half - 0.1f, eaves - under, 0.2f), Plaster, turn: w.Turn);
        foreach (int s in new[] { -1, 1 })
            p.Box(w.At(s * (half - 0.07f), eaves / 2, -0.2f), new Vector3(0.2f, eaves, 0.3f), Timber, turn: w.Turn);
        // the roof: two slopes, its ends turned up, a ridge along the top
        int part = NextPart();
        const int steps = 12;
        const float reach = 1.75f, deep = 0.75f, high = 0.42f, thick = 0.1f;
        Vector3 R(float x, float up, float z) => w.At(x, eaves + up + 0.22f * Mathf.Pow(Mathf.Abs(x) / reach, 3), z - 0.15f);
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.Lerp(-reach, reach, (float)i / steps), b = Mathf.Lerp(-reach, reach, (i + 1f) / steps);
            foreach (int s in new[] { -1, 1 })
            {
                p.Quad(R(a, thick, s * deep), R(b, thick, s * deep), R(b, high, 0), R(a, high, 0), (w.Inward * s * high + Vector3.Up * deep).Normalized(), Lintel, part);
                p.Quad(R(a, 0, s * deep), R(b, 0, s * deep), R(b, thick, s * deep), R(a, thick, s * deep), w.Inward * s, Black, part);
            }
            p.Quad(R(a, 0, -deep), R(b, 0, -deep), R(b, 0, deep), R(a, 0, deep), Vector3.Down, Lintel, part);
            const float crest = high + 0.14f, thin = 0.08f;
            foreach (int s in new[] { -1, 1 })
                p.Quad(R(a, high - 0.06f, s * thin), R(b, high - 0.06f, s * thin), R(b, crest, s * thin), R(a, crest, s * thin), w.Inward * s, Black, part);
            p.Quad(R(a, crest, -thin), R(b, crest, -thin), R(b, crest, thin), R(a, crest, thin), Vector3.Up, Black, part);
        }
        foreach (int s in new[] { -1, 1 })
            p.Quad(R(s * reach, 0, -deep), R(s * reach, 0, deep), R(s * reach, high, 0), R(s * reach, high, 0), w.Along * s, Lintel, part);
        Place(p, "GateRoof", true, true);
    }

    // ------------------------------------------------------------------ outside the wall

    private void Pine(Vector3 foot)
    {
        const float high = 8f, wide = high * 0.75f;
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pine.gdshader") };
        paint.SetShaderParameter("picture", GD.Load<Texture2D>("res://art/room/pine.png"));
        paint.SetShaderParameter("paper", Brand.Paper.Paper);
        paint.SetShaderParameter("wash", Brand.WashPale.Paper);
        paint.SetShaderParameter("ink", Brand.Ink.Paper);
        var card = new MeshInstance3D
        {
            Name = "Pine", Mesh = new QuadMesh { Size = new Vector2(wide, high), CenterOffset = new Vector3(0, high / 2, 0) }, Position = foot,
            MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // (it turns to the camera, so it can be anywhere in the round it sweeps)
            CustomAabb = new Aabb(new Vector3(-wide / 2, 0, -wide / 2), new Vector3(wide, high, wide)),
        };
        AddChild(card);
        AddBlocker(card, new Aabb(foot + new Vector3(-0.9f, 0, -0.9f), new Vector3(1.8f, high, 1.8f)));
    }

    /// <summary>The mountains and the moving clouds: a ball round the whole courtyard, painted by the way it is looked through.</summary>
    private void CloudSea()
    {
        _clouds = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/cloud_sea.gdshader") };
        _clouds.SetShaderParameter("ridges", GD.Load<Texture2D>("res://art/room/summit_ridges.png"));
        _clouds.SetShaderParameter("clouds", GD.Load<Texture2D>("res://art/room/summit_clouds.png"));
        _clouds.SetShaderParameter("paper", Brand.Paper.Paper);
        _clouds.SetShaderParameter("farthest", Brand.PaperShade.Paper);
        _clouds.SetShaderParameter("nearer", Brand.WashPale.Paper);
        _clouds.SetShaderParameter("line", Brand.WashDark.Paper);
        _clouds.SetShaderParameter("far_line", Brand.WashMid.Paper);
        AddChild(new MeshInstance3D
        {
            Name = "CloudSea", Mesh = new SphereMesh { Radius = SkyRadius, Height = 2 * SkyRadius, RadialSegments = 24, Rings = 12 }, MaterialOverride = _clouds,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
