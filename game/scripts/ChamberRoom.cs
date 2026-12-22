using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The test chamber (Chan, 2026-12-09, sketches "Chamber 1" and "Chamber 2", art-source/concept/20261209_concept_chamber_1.png
/// and _2.png): a 藏经阁 scripture hall that is one cell of a big prison maze, sized from the fight floor (arena_width, or
/// boss_arena_width). Look only: the rules and the floor's invisible walls are unchanged.
///
/// Layout (approved by Chan, 2026-12-09; the fight floor is the square ±half each way; fighters start along X, the run's doors
/// are on +X):
/// - Stone slabs in staggered rows over the whole room.
/// - The two door walls (±X) stand right at the floor's edge: book racks flush with it, pillars between the doors. The far
///   wall (+X) has exactly as many prison-cell doors as lead out of the chamber (Chan: never a door that can't be gone
///   through; 0 in the boss's chamber and the practice arena, 1, 2 or 3 side by side 2.6 m apart, centred); the near wall
///   (-X) has the one you came in by (Chan: it stays).
/// - The two side edges (±Z) are marked by a row of pillars and a low wooden railing (the railings in front of the sketches),
///   with an aisle behind (standing lamps, the incense table) and book racks along the wall, clerestory windows above.
/// - Beams, bracket sets and lanterns overhead (all above the camera).
///
/// The paint (the environment brief, 2026-12-22; it replaced phase 1's paper-or-ink threshold): every surface has one of five
/// flat tones (<see cref="Paper"/> to <see cref="Black"/>), and ink_room.gdshader takes it one step darker, with a hard edge,
/// where the face turns from the room's one sun or something casts a shadow on it (RoomShadow: drawn once, when the room is
/// built). It also draws the slabs' hair-line joints, the carved boards and panels and the lantern frames; ink_lines.gdshader
/// draws the black line on every edge. F7 (Inked) shows the grey blocks it was laid out with, to compare.
///
/// The prison doors (Chan): wooden bars, locked during a fight, unlocked when the opponent is beaten; going through one, its
/// right leaf is pushed open outward. Pieces between the camera and the fighters (a wall, a rack, a pillar) are hidden, so
/// the room never blocks the fight.
/// </summary>
public partial class ChamberRoom : Node3D
{
    /// <summary>Space between the doors' middles along the far wall, metres.</summary>
    public const float DoorGap = 2.6f;

    /// <summary>The sun's turn, degrees (InkPage.Sun): it lights only the stick figures and the grey blocks (F7); the painted room has its own (SunTravel).</summary>
    public static readonly Vector3 SunDegrees = new(-50, -30, 0);

    private const float DoorWidth = 1.8f, DoorHeight = 2.7f;
    private const float WallHeight = 8.6f, PillarHeight = 6.4f, PillarRadius = 0.28f, BaseRadius = PillarRadius + 0.08f;
    /// <summary>A pillar's centre stands this far past the floor's edge, so its base is just outside the floor.</summary>
    private const float PillarOut = BaseRadius + 0.03f;
    private const float RackHeight = 3.0f, RackDepth = 0.42f;
    private const float AisleWidth = 2.0f;   // from the side railing to the racks
    private const float OpenDegrees = 72f;   // how far a leaf swings open
    private const float OpenSeconds = 0.6f;
    // The clerestory windows over the side racks: bottom, top, the inset in their bay, the lattice's cell.
    private const float WindowBottom = 4.5f, WindowTop = 6.3f, WindowInset = 0.35f, LatticeCell = 0.3f;

    // The five tones (the environment brief; ink_room.gdshader reads them back as steps): paper, wash-pale, wash-mid, wash-dark,
    // ink. The grey blocks (F7) show them as greys.
    private const float Paper = 1f, WashPale = 0.75f, WashMid = 0.5f, WashDark = 0.25f, Black = 0f;
    // What each thing is laid in. Posts, door timber and rack frames are wash-pale (Chan, 2026-12-22): wash-mid in shade.
    private const float Plaster = Paper, Stone = Paper, StoneBase = Black, Timber = WashPale, Beam = WashMid, Boards = WashPale,
        Panel = Paper, RackBack = WashDark, Beyond = WashDark, Iron = Black;
    private static readonly float[] BookTones = { Paper, Paper, Paper, Paper, Paper, Paper, Paper, WashPale, WashPale, WashPale, WashMid };

    /// <summary>
    /// The room's one sun: the way its light goes, high from one side (the turn InkPage.Sun has, a little lower for longer
    /// shadows). The far wall and the left side are lit, the near wall and the right side in shade.
    /// </summary>
    private static readonly Vector3 SunTravel = new Vector3(0.36f, -0.7f, -0.62f).Normalized();
    /// <summary>One dot of the shadow picture (metres), and how high things still cast: the brackets, beams and lanterns overhead
    /// don't (they would shade the whole floor).</summary>
    private const float ShadowDotM = 0.01f, CastsBelow = 0.3f + PillarHeight, PostShadowM = 24f;

    /// <summary>The paint's patterns (ink_room.gdshader's kinds, carried in UV2.y).</summary>
    private enum Ink { Plain = 0, Grain = 1, Floor = 2, ScrollEnd = 3, Board = 4, Panel = 5, Lantern = 6, Void = 7, Glow = 8, Book = 9 }

    // Part numbers for the line pass (0..99 here, 1..100 in the shaders): a line is drawn where two parts meet. Surfaces that
    // run on across pieces share one, so the plaster, the floor and the ceiling boards have no seams.
    private const int FloorPart = 0, PlasterPart = 1, CeilingPart = 2, TieBeamPart = 97, SillBeamPart = 98, HeadBeamPart = 99;
    private int _part = 3;
    private float _seed;

    private int NextPart()
    {
        int p = _part;
        _part = _part >= 96 ? 3 : _part + 1;
        return p;
    }

    private float NextSeed() => _seed = (_seed + 0.6180339f) % 1f;

    private readonly float _half;            // the fight floor's half width
    private readonly float _doorWallX;       // the door walls' rack front (just outside the floor)
    private readonly float _sideRailZ;       // the side railing line
    private readonly float _sideWallZ;       // the side walls' inner face
    private float _windowBay;                // the side walls' bays (windows), even along the wall

    private static Shader? _roomShader, _lineShader;
    private readonly ShaderMaterial _ink;
    // F7: the grey blocks the chamber was laid out with (the same tones, plain light, no lines).
    private readonly StandardMaterial3D _blocks = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };
    private readonly List<MeshInstance3D> _meshes = new();
    private readonly List<(MeshInstance3D mesh, Piece piece)> _casting = new();   // what casts (RoomShadow)
    private readonly List<Vector3> _posts = new();   // where each post stands
    private MeshInstance3D _lines = null!;
    private bool _inked = true;

    /// <summary>
    /// Pieces that can stand between the camera and the fighters: their box in the room, and the sides of the floor they stand
    /// beyond (axis 0 = X, 2 = Z; the face toward the floor; +1 or -1).
    /// </summary>
    private readonly List<(Node3D node, Aabb box, List<(int axis, float face, int sign)> sides)> _blockers = new();

    /// <param name="footprint">What decides which side of the floor it stands beyond (a pillar: its base, not its brackets).</param>
    private void AddBlocker(Node3D node, Aabb box, Aabb? footprint = null)
    {
        var sides = new List<(int, float, int)>();
        var foot = box;
        box = footprint ?? box;
        if (box.Position.X > _half - 0.05f) sides.Add((0, box.Position.X, 1));
        if (box.End.X < -_half + 0.05f) sides.Add((0, box.End.X, -1));
        if (box.Position.Z > _half - 0.05f) sides.Add((2, box.Position.Z, 1));
        if (box.End.Z < -_half + 0.05f) sides.Add((2, box.End.Z, -1));
        _blockers.Add((node, foot, sides));
    }

    private sealed class Door
    {
        public Node3D Root = null!;
        public Node3D LeafRight = null!;
        public Node3D Lock = null!;
        public float OpenAt = -1, CloseAt = -1;   // seconds on the room's clock; -1 = not moving
        public bool Open;
    }

    private readonly Door[] _exits;
    private Door _entrance = null!;
    private float _clock;

    /// <param name="floorWidthCm">The fight floor's width each way (arena_width or boss_arena_width).</param>
    /// <param name="exits">How many doors lead out (0 to 3; Run.ExitDoorCount): the far wall has exactly these.</param>
    /// <param name="inked">The ink paint (true) or the grey blocks (F7).</param>
    public ChamberRoom(int floorWidthCm, int exits, bool inked = true)
    {
        Name = "ChamberRoom";
        _exits = new Door[System.Math.Clamp(exits, 0, 3)];
        _half = floorWidthCm / 200f;
        _doorWallX = _half + 0.05f;
        _sideRailZ = _half + 0.05f;
        _sideWallZ = _sideRailZ + AisleWidth + 0.3f + RackDepth + 0.05f;
        _roomShader ??= GD.Load<Shader>("res://art/shaders/ink_room.gdshader");
        _lineShader ??= GD.Load<Shader>("res://art/shaders/ink_lines.gdshader");
        _ink = new ShaderMaterial { Shader = _roomShader };
        _ink.SetShaderParameter("board_carving", GD.Load<Texture2D>("res://art/room/carving_board.png"));
        _ink.SetShaderParameter("panel_carving", GD.Load<Texture2D>("res://art/room/carving_panel.png"));
        _ink.SetShaderParameter("wash_pale", Brand.WashPale.Paper);
        _ink.SetShaderParameter("wash_mid", Brand.WashMid.Paper);
        _ink.SetShaderParameter("wash_dark", Brand.WashDark.Paper);
        InkPage.Set(_ink);
        _inked = inked;
        Build();
        Inked = inked;
    }

    /// <summary>The fight floor's half width this room was built for, in metres.</summary>
    public float Half => _half;

    /// <summary>The ink paint and lines (true), or the grey blocks the chamber was laid out with (F7).</summary>
    public bool Inked
    {
        get => _inked;
        set
        {
            _inked = value;
            foreach (var m in _meshes) m.MaterialOverride = value ? _ink : _blocks;
            _lines.Visible = value;
        }
    }

    // ------------------------------------------------------------------ the run's doors

    /// <summary>How many doors lead out of this chamber (the far wall's doors).</summary>
    public int Exits => _exits.Length;

    /// <summary>Where along the far wall (z, metres) door <paramref name="i"/> of <paramref name="count"/> stands: side by side, centred.</summary>
    public static float DoorZ(int i, int count) => (i - (count - 1) / 2f) * DoorGap;

    /// <summary>True while a door is swinging open (going through it): the chamber isn't rebuilt under it.</summary>
    public bool Busy => AllDoors().Any(d => d.OpenAt >= 0);

    /// <summary>Locks every door (a fight is on) and shuts any that aren't swinging open.</summary>
    public void LockAll()
    {
        foreach (var d in AllDoors())
        {
            if (d.OpenAt >= 0) continue;   // swinging open: it shuts by itself
            d.Lock.Visible = true;
            Shut(d);
        }
    }

    /// <summary>Unlocks every way out (the opponent is beaten; or chamber 0, with no one to beat).</summary>
    public void UnlockExits()
    {
        foreach (var d in _exits) d.Lock.Visible = false;
    }

    /// <summary>Pushes door <paramref name="i"/>'s right leaf open, outward (going through it); it shuts again a moment later.</summary>
    public void OpenDoor(int i)
    {
        if (i < 0 || i >= _exits.Length) return;
        var d = _exits[i];
        d.Lock.Visible = false;
        d.OpenAt = _clock;
        d.CloseAt = _clock + OpenSeconds + 0.5f;   // then the next chamber is built (its own ways out)
    }

    private IEnumerable<Door> AllDoors()
    {
        foreach (var d in _exits) yield return d;
        yield return _entrance;
    }

    private static void Shut(Door d)
    {
        d.OpenAt = d.CloseAt = -1;
        d.Open = false;
        d.LeafRight.Rotation = Vector3.Zero;
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        foreach (var d in AllDoors())
        {
            if (d.OpenAt < 0) continue;
            if (_clock >= d.CloseAt)
            {
                Shut(d);
                continue;
            }
            float t = Mathf.Clamp((_clock - d.OpenAt) / OpenSeconds, 0, 1);
            t = t * t * (3 - 2 * t);
            // Outward is away from the room: the leaf's free end swings to local -Z.
            d.LeafRight.Rotation = new Vector3(0, Mathf.DegToRad(-OpenDegrees * t), 0);
        }
    }

    // ------------------------------------------------------------------ the camera

    /// <summary>
    /// Hides every tall piece (a wall, a rack, a pillar, a door, a lamp) that stands between <paramref name="camera"/> and any of
    /// <paramref name="targets"/> (the fighters' chests), and every piece on a side of the room the camera has gone out past
    /// (behind a wall, or into an aisle past its pillars), so nothing looms in front of the lens; shows the rest.
    /// A piece a fighter touches stays (Chan, 2026-12-21): every piece stands beyond the floor's edge, and while the camera is
    /// over the floor too, nothing beyond the edge can come between them (a fighter's chest is always over the floor). So the
    /// in-the-way test runs only once the camera is out past the floor's edge on that piece's side; its box is grown by
    /// <see cref="CutawayMargin"/> for the fighter's width, which, with the camera over the floor, used to catch the chest of a
    /// fighter pressed against a door or a rack and hide it.
    /// </summary>
    public void Cutaway(Vector3 camera, params Vector3[] targets)
    {
        foreach (var (node, box, sides) in _blockers)
        {
            bool hide = false, outside = sides.Count == 0;
            foreach (var (axis, face, sign) in sides)
            {
                if (sign > 0 ? camera[axis] > face : camera[axis] < face) { hide = true; break; }
                if (sign > 0 ? camera[axis] > _half : camera[axis] < -_half) outside = true;
            }
            if (!hide && outside)
                foreach (var t in targets)
                    if (Crosses(box.Grow(CutawayMargin), camera, t)) { hide = true; break; }
            node.Visible = !hide;
        }
    }

    /// <summary>How far round a piece (metres) the in-the-way test reaches, for the fighter's width past their chest.</summary>
    private const float CutawayMargin = 0.12f;

    /// <summary>True if the segment from <paramref name="a"/> to <paramref name="b"/> passes through <paramref name="box"/> (slabs).</summary>
    private static bool Crosses(Aabb box, Vector3 a, Vector3 b)
    {
        var d = b - a;
        float lo = 0, hi = 1;
        for (int i = 0; i < 3; i++)
        {
            float o = a[i], v = d[i], min = box.Position[i], max = box.End[i];
            if (Mathf.Abs(v) < 1e-6f)
            {
                if (o < min || o > max) return false;
                continue;
            }
            float t1 = (min - o) / v, t2 = (max - o) / v;
            if (t1 > t2) (t1, t2) = (t2, t1);
            lo = Mathf.Max(lo, t1);
            hi = Mathf.Min(hi, t2);
            if (lo > hi) return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ building

    /// <summary>
    /// Boxes and cylinders gathered into one mesh (one draw), each vertex carrying what the ink paint needs: its tone and a seed
    /// (colour), the pattern's coordinates (UV) and its part and pattern kind (UV2).
    /// </summary>
    private sealed class Piece
    {
        private readonly ChamberRoom _room;
        private readonly List<Vector3> _v = new(), _n = new();
        private readonly List<Vector2> _uv = new(), _uv2 = new();
        private readonly List<Color> _c = new();
        private readonly List<int> _i = new();

        public Piece(ChamberRoom room) => _room = room;

        private int Vertex(Transform3D at, Vector3 p, Vector3 n, Vector2 uv, float tone, float seed, int part, Ink kind)
        {
            _v.Add(at * p);
            _n.Add((at.Basis * n).Normalized());
            _uv.Add(uv);
            _uv2.Add(new Vector2(part, (int)kind));
            _c.Add(new Color(tone, tone, tone, seed));
            return _v.Count - 1;
        }

        /// <summary>A triangle facing <paramref name="facing"/> (local): Godot's front faces wind clockwise seen from the front.</summary>
        private void Triangle(int a, int b, int c, Vector3 facing)
        {
            var cross = (_v[b] - _v[a]).Cross(_v[c] - _v[a]);
            if (cross.Dot(facing) > 0) (b, c) = (c, b);
            _i.Add(a);
            _i.Add(b);
            _i.Add(c);
        }

        /// <summary>
        /// A box. Board, Panel and Book paint only the front (local +Z, facing into the room); the other faces are plain.
        /// <paramref name="hidden"/> leaves out faces never seen: "back" (-Z) and "bottom" (-Y).
        /// </summary>
        public void Box(Vector3 centre, Vector3 size, float tone, Ink kind = Ink.Plain, Basis? turn = null, int part = -1,
            bool hidden = false)
        {
            if (part < 0) part = _room.NextPart();
            float seed = _room.NextSeed();
            var at = new Transform3D(turn ?? Basis.Identity, centre);
            var h = size / 2;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (hidden && sign < 0 && axis != 0) continue;
                    int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
                    var normal = Vector3.Zero;
                    normal[axis] = sign;
                    bool front = axis == 2 && sign > 0;
                    var face = kind;
                    if ((kind == Ink.Board || kind == Ink.Panel || kind == Ink.Book) && !front) face = Ink.Plain;
                    int along = size[a1] >= size[a2] ? a1 : a2, across = along == a1 ? a2 : a1;
                    int[] corner = new int[4];
                    for (int k = 0; k < 4; k++)
                    {
                        var c = Vector3.Zero;
                        c[axis] = sign * h[axis];
                        c[a1] = (k == 1 || k == 2 ? 1 : -1) * h[a1];
                        c[a2] = (k >= 2 ? 1 : -1) * h[a2];
                        var uv = face switch
                        {
                            Ink.Grain => new Vector2(c[across] + seed * 10, c[along] + seed * 10),
                            Ink.Board or Ink.Panel => new Vector2(c.X / size.X + 0.5f, 0.5f - c.Y / size.Y),
                            Ink.Book => new Vector2(c.X / size.X + 0.5f, c.Y / size.Y + 0.5f),
                            _ => Vector2.Zero,
                        };
                        corner[k] = Vertex(at, c, normal, uv, tone, seed, part, face);
                    }
                    var facing = at.Basis * normal;
                    Triangle(corner[0], corner[1], corner[2], facing);
                    Triangle(corner[0], corner[2], corner[3], facing);
                }
        }

        /// <summary>
        /// A round post along local Y (a cone if <paramref name="topRadius"/> differs). Fewer than 8 sides are flat faced (a
        /// lantern's panels); more are smooth. ScrollEnd paints the two ends; Lantern the sides (its ends plain).
        /// </summary>
        public void Cylinder(Vector3 centre, float radius, float height, float tone, Ink kind = Ink.Plain, Basis? turn = null,
            int sides = 12, float topRadius = -1, int part = -1, bool caps = true)
        {
            if (part < 0) part = _room.NextPart();
            if (topRadius < 0) topRadius = radius;
            float seed = _room.NextSeed();
            var at = new Transform3D(turn ?? Basis.Identity, centre);
            float hh = height / 2, slope = radius - topRadius;
            float start = sides < 8 ? Mathf.Pi / sides : 0;   // flat-faced: a face, not a corner, to the front
            var sideKind = kind == Ink.ScrollEnd ? Ink.Plain : kind;
            var endKind = kind == Ink.Lantern ? Ink.Plain : kind;
            Vector3 Out(float a) => new Vector3(Mathf.Cos(a) * height, slope, Mathf.Sin(a) * height).Normalized();
            for (int s = 0; s < sides; s++)
            {
                float a0 = start + s * Mathf.Tau / sides, a1 = start + (s + 1) * Mathf.Tau / sides;
                bool flat = sides < 8;
                var n0 = flat ? Out((a0 + a1) / 2) : Out(a0);
                var n1 = flat ? n0 : Out(a1);
                Vector2 Uv(float a, int side, float y) => sideKind switch
                {
                    Ink.Grain => new Vector2((a - start) * radius + seed * 10, y),
                    Ink.Lantern => new Vector2(side, y > 0 ? 1 : 0),
                    _ => Vector2.Zero,
                };
                int b0 = Vertex(at, new Vector3(radius * Mathf.Cos(a0), -hh, radius * Mathf.Sin(a0)), n0, Uv(a0, s, -hh), tone, seed, part, sideKind);
                int b1 = Vertex(at, new Vector3(radius * Mathf.Cos(a1), -hh, radius * Mathf.Sin(a1)), n1, Uv(a1, s + 1, -hh), tone, seed, part, sideKind);
                int t1 = Vertex(at, new Vector3(topRadius * Mathf.Cos(a1), hh, topRadius * Mathf.Sin(a1)), n1, Uv(a1, s + 1, hh), tone, seed, part, sideKind);
                int t0 = Vertex(at, new Vector3(topRadius * Mathf.Cos(a0), hh, topRadius * Mathf.Sin(a0)), n0, Uv(a0, s, hh), tone, seed, part, sideKind);
                var facing = at.Basis * Out((a0 + a1) / 2);
                Triangle(b0, b1, t1, facing);
                Triangle(b0, t1, t0, facing);
            }
            if (!caps) return;
            foreach (int end in new[] { -1, 1 })
            {
                float r = end > 0 ? topRadius : radius;
                if (r < 0.001f) continue;
                var n = new Vector3(0, end, 0);
                Vector2 Uv(float x, float z) => endKind switch
                {
                    Ink.ScrollEnd => new Vector2(x / r, z / r),
                    Ink.Grain => new Vector2(x + seed * 10, z),
                    _ => Vector2.Zero,
                };
                int middle = Vertex(at, new Vector3(0, end * hh, 0), n, Uv(0, 0), tone, seed, part, endKind);
                var rim = new int[sides + 1];
                for (int s = 0; s <= sides; s++)
                {
                    float a = start + s * Mathf.Tau / sides;
                    float x = r * Mathf.Cos(a), z = r * Mathf.Sin(a);
                    rim[s] = Vertex(at, new Vector3(x, end * hh, z), n, Uv(x, z), tone, seed, part, endKind);
                }
                var facing = at.Basis * n;
                for (int s = 0; s < sides; s++) Triangle(middle, rim[s], rim[s + 1], facing);
            }
        }

        /// <summary>Adds the piece's triangles (three corners each, moved by <paramref name="at"/>) that start under <paramref name="below"/>.</summary>
        public void Triangles(Transform3D at, float below, List<Vector3> corners)
        {
            for (int i = 0; i < _i.Count; i += 3)
            {
                Vector3 a = at * _v[_i[i]], b = at * _v[_i[i + 1]], c = at * _v[_i[i + 2]];
                if (Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y)) >= below - 0.001f) continue;
                corners.Add(a);
                corners.Add(b);
                corners.Add(c);
            }
        }

        public MeshInstance3D Make(string name)
        {
            var mesh = new ArrayMesh();
            if (_v.Count > 0)
            {
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
                arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
                arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
                arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            }
            return new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,   // (RoomShadow draws them, once)
            };
        }
    }

    /// <summary>A wall's frame: <paramref name="along"/> runs along the wall, <paramref name="inward"/> faces into the room.</summary>
    private readonly struct Wall
    {
        public readonly Vector3 Origin, Along, Inward;
        public Wall(Vector3 origin, Vector3 along, Vector3 inward) { Origin = origin; Along = along; Inward = inward; }
        public Basis Turn => new(Along, Vector3.Up, Inward);
        public Vector3 At(float along, float up, float inward) => Origin + Along * along + Vector3.Up * up + Inward * inward;
    }

    /// <summary>A finished piece, painted with the room's ink (or the blocks, F7).</summary>
    private MeshInstance3D Made(Piece p, string name, bool shadows)
    {
        var mi = p.Make(name);
        mi.MaterialOverride = _inked ? _ink : _blocks;
        _meshes.Add(mi);
        if (shadows) _casting.Add((mi, p));
        return mi;
    }

    /// <summary>Adds a piece to the room; <paramref name="blocks"/>: it can stand between the camera and the fighters.</summary>
    private MeshInstance3D Place(Piece p, string name, bool shadows, bool blocks, Node3D? parent = null, Aabb? footprint = null)
    {
        var mi = Made(p, name, shadows);
        (parent ?? this).AddChild(mi);
        if (blocks) AddBlocker(mi, (parent ?? this).Transform * mi.GetAabb(), footprint);
        return mi;
    }

    private void Build()
    {
        float roomX = _doorWallX + RackDepth + 0.25f;   // the door walls' outer face
        float roomZ = _sideWallZ + 0.2f;

        // The floor: stone slabs in staggered rows (painted by the shader).
        var floor = new Piece(this);
        floor.Box(new Vector3(0, -0.05f, 0), new Vector3(2 * roomX + 2, 0.1f, 2 * roomZ + 2), Stone, Ink.Floor, part: FloorPart);
        Place(floor, "Floor", false, false);

        // The two door walls: +X far (the ways out), -X near (the way in).
        var far = new Wall(new Vector3(_doorWallX, 0, 0), Vector3.Back, Vector3.Left);
        var near = new Wall(new Vector3(-_doorWallX, 0, 0), Vector3.Forward, Vector3.Right);
        var farDoors = Enumerable.Range(0, _exits.Length).Select(i => DoorZ(i, _exits.Length)).ToList();
        DoorWall(far, "Far", farDoors, roomZ);
        DoorWall(near, "Near", new List<float> { 0 }, roomZ);
        for (int i = 0; i < _exits.Length; i++) _exits[i] = PrisonDoor(far, farDoors[i], $"Exit{i}");
        _entrance = PrisonDoor(near, 0, "Entrance");

        // The two side walls (±Z): pillars and a railing at the floor's edge, the aisle, racks, windows above.
        _windowBay = 2 * roomX / Mathf.Max(1, Mathf.RoundToInt(2 * roomX / 2.6f));
        SideWall(new Wall(new Vector3(0, 0, _sideRailZ), Vector3.Left, Vector3.Forward), "Left", roomX);
        SideWall(new Wall(new Vector3(0, 0, -_sideRailZ), Vector3.Right, Vector3.Back), "Right", roomX);

        Ceiling(roomX, roomZ);
        Aisles();
        DrawLines();
        LockAll();
        CastShadows();
    }

    /// <summary>The last shadow picture and the room it is of: the same room again (the next chamber) needs no new one.</summary>
    private static (float half, int exits, RoomShadow picture)? _shadow;

    /// <summary>Draws the shadow picture, once: every casting piece as it stands now (the doors shut).</summary>
    private void CastShadows()
    {
        if (_shadow is not { } last || last.half != _half || last.exits != _exits.Length)
        {
            var corners = new List<Vector3>();
            foreach (var (mesh, piece) in _casting)
            {
                var at = Transform3D.Identity;
                for (Node3D n = mesh; n != this; n = n.GetParent<Node3D>()) at = n.Transform * at;
                piece.Triangles(at, CastsBelow, corners);
            }
            // A post's shadow runs on across the room to the wall, as in the reference pictures: cut off at the post's top, it
            // ended in a round stump in the middle of the floor.
            foreach (var foot in _posts)
            {
                var post = new Piece(this);
                post.Cylinder(foot + new Vector3(0, PostShadowM / 2, 0), PillarRadius, PostShadowM, Paper, sides: 16, part: 0, caps: false);
                post.Triangles(Transform3D.Identity, float.MaxValue, corners);
            }
            float x = _doorWallX + RackDepth + 1.25f, z = _sideWallZ + 1.2f;   // the floor's own edges (Build)
            ulong from = Time.GetTicksUsec();
            last = (_half, _exits.Length, new RoomShadow(corners, SunTravel, ShadowDotM, new Aabb(new Vector3(-x, 0, -z), new Vector3(2 * x, WallHeight, 2 * z))));
            GD.Print($"room shadow: {corners.Count / 3} triangles, {last.picture.Size.X} x {last.picture.Size.Y}, {(Time.GetTicksUsec() - from) / 1000} ms");
            _shadow = last;
        }
        _casting.Clear();
        last.picture.Set(_ink);
    }

    /// <summary>The line pass (a screen-wide quad, drawn first among the see-through).</summary>
    private void DrawLines()
    {
        var pen = new ShaderMaterial { Shader = _lineShader, RenderPriority = InkPage.RoomLinesOrder };
        InkPage.Set(pen);
        pen.SetShaderParameter("pale", Brand.InkPale.Paper);
        _lines = new MeshInstance3D
        {
            Name = "InkLines",
            Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            MaterialOverride = pen,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = 16384,
        };
        AddChild(_lines);
    }

    /// <summary>A door wall: racks flush with the floor's edge, a pillar either side of each door, plaster above.</summary>
    private void DoorWall(Wall w, string name, List<float> doors, float roomZ)
    {
        float wallIn = -(RackDepth + 0.1f);          // the plaster's inner face, behind the racks
        float end = roomZ - 0.2f;
        // Pillars: at the floor's corners (where the side railings meet) and between and beside the doors.
        var pillars = new List<float> { -(_half + PillarOut), _half + PillarOut };
        if (doors.Count > 1) for (int i = 1; i < doors.Count; i++) pillars.Add((doors[i - 1] + doors[i]) / 2);
        else if (doors.Count == 1) { pillars.Add(doors[0] - DoorWidth / 2 - 0.5f); pillars.Add(doors[0] + DoorWidth / 2 + 0.5f); }
        else { pillars.Add(-DoorGap / 2); pillars.Add(DoorGap / 2); }   // no door: the same rhythm, racks between
        // (their front just outside the floor's edge)
        foreach (float z in pillars) Pillar(w.At(z, 0, -(PillarOut - 0.05f)), $"{name}Pillar{z:0.0}");

        // What's taken along the wall: the doors (and their frames) and the pillars.
        var taken = new List<(float from, float to)>();
        foreach (float d in doors) taken.Add((d - DoorWidth / 2 - 0.15f, d + DoorWidth / 2 + 0.15f));
        foreach (float p in pillars) taken.Add((p - PillarRadius - 0.02f, p + PillarRadius + 0.02f));
        taken.Sort((a, b) => a.from.CompareTo(b.from));
        float at = -end;
        int bay = 0;
        foreach (var (from, to) in taken)
        {
            Racks(w, at, from, $"{name}Rack{bay++}");
            at = Mathf.Max(at, to);
        }
        Racks(w, at, end, $"{name}Rack{bay}");

        // The plaster wall behind, in bays (so only the part in the way hides), with the door openings left open, and a pale
        // tie beam across it.
        float step = 2.6f;
        for (float a = -end; a < end - 0.01f; a += step)
        {
            float b = Mathf.Min(end, a + step);
            var p = new Piece(this);
            float lo = a;
            foreach (float d in doors)
            {
                float dl = d - DoorWidth / 2, dr = d + DoorWidth / 2;
                if (dr <= a || dl >= b) continue;
                if (dl > lo) WallSlab(p, w, lo, dl, 0, WallHeight, wallIn);
                // over the doorway
                WallSlab(p, w, Mathf.Max(dl, a), Mathf.Min(dr, b), DoorHeight + 0.75f, WallHeight, wallIn);
                lo = Mathf.Max(lo, dr);
            }
            if (lo < b) WallSlab(p, w, lo, b, 0, WallHeight, wallIn);
            p.Box(w.At((a + b) / 2, 5.0f, wallIn + 0.09f), new Vector3(b - a, 0.38f, 0.18f), Beam, Ink.Grain, w.Turn, part: TieBeamPart);
            Place(p, $"{name}Wall{a:0.0}", false, true);
        }
    }

    private void WallSlab(Piece p, Wall w, float from, float to, float bottom, float top, float inward)
    {
        if (to - from < 0.01f || top - bottom < 0.01f) return;
        p.Box(w.At((from + to) / 2, (bottom + top) / 2, inward - 0.1f), new Vector3(to - from, top - bottom, 0.2f), Plaster, Ink.Plain,
            w.Turn, PlasterPart);
    }

    /// <summary>
    /// Book racks along a wall between <paramref name="from"/> and <paramref name="to"/>, in bays about 1.6 m wide: a near-black
    /// frame on a carved plinth, five shelves of white volumes, flat stacks and pyramids of scrolls (the sketches).
    /// </summary>
    private void Racks(Wall w, float from, float to, string name)
    {
        float length = to - from;
        if (length < 0.5f) return;
        int bays = Mathf.Max(1, Mathf.RoundToInt(length / 1.6f));
        float each = length / bays;
        var turn = w.Turn;
        // A scroll lies along the shelf's depth, its end to the room.
        var lying = turn * new Basis(Vector3.Right, Mathf.Pi / 2);
        for (int i = 0; i < bays; i++)
        {
            float a = from + i * each, b = a + each;
            var p = new Piece(this);
            // the volumes and scrolls: their own mesh, casting no shadow (the frame round them does)
            var books = new Piece(this);
            float mid = (a + b) / 2, depth = -RackDepth / 2;
            int frame = NextPart();
            // ends, cornice, plinth and its carved panel, the back
            p.Box(w.At(a + 0.035f, RackHeight / 2, depth), new Vector3(0.07f, RackHeight, RackDepth), Timber, turn: turn, part: frame);
            p.Box(w.At(b - 0.035f, RackHeight / 2, depth), new Vector3(0.07f, RackHeight, RackDepth), Timber, turn: turn, part: frame);
            p.Box(w.At(mid, RackHeight - 0.05f, depth + 0.02f), new Vector3(each + 0.03f, 0.1f, RackDepth + 0.04f), Timber, turn: turn);
            p.Box(w.At(mid, 0.2f, depth), new Vector3(each - 0.14f, 0.4f, RackDepth), Timber, turn: turn);
            p.Box(w.At(mid, 0.21f, 0.01f), new Vector3(each - 0.3f, 0.27f, 0.02f), Panel, Ink.Panel, turn);
            p.Box(w.At(mid, RackHeight / 2, -RackDepth + 0.02f), new Vector3(each - 0.14f, RackHeight - 0.2f, 0.04f), RackBack, turn: turn);
            for (int s = 0; s < 5; s++)
            {
                float y = 0.42f + s * 0.5f;
                p.Box(w.At(mid, y, depth), new Vector3(each - 0.14f, 0.04f, RackDepth - 0.04f), Timber, turn: turn, part: frame);
                float x = a + 0.08f, sit = y + 0.02f;
                int n = 0;
                while (x < b - 0.12f)
                {
                    uint h = Hash(name, i, s, n++);
                    int pick = (int)(h % 100);
                    float room = b - 0.08f - x;
                    if (pick < 7)
                    {
                        x += 0.06f + (h / 100 % 8) / 100f;   // a gap
                        continue;
                    }
                    if (pick < 17 && room > 0.3f)
                    {
                        // a pyramid of scrolls, three, two, one
                        const float r = 0.045f;
                        int rows = 2 + (int)(h / 100 % 2);
                        for (int row = 0; row < rows; row++)
                            for (int k = 0; k < rows - row; k++)
                                books.Cylinder(w.At(x + 0.02f + r + row * r + k * 2 * r, sit + r + row * r * 1.72f, depth + 0.03f), r,
                                    RackDepth - 0.12f, Paper, Ink.ScrollEnd, lying, 10);
                        x += 0.04f + rows * 2 * r;
                        continue;
                    }
                    if (pick < 24 && room > 0.3f)
                    {
                        // volumes lying flat in a stack
                        int count = 3 + (int)(h / 100 % 4);
                        float lay = 0;
                        for (int k = 0; k < count; k++)
                        {
                            uint hk = Hash(name, i, s, 1000 + n * 10 + k);
                            float thick = 0.04f + (hk % 3) / 100f;
                            float wide = 0.22f + (hk / 3 % 5) / 100f;
                            books.Box(w.At(x + 0.02f + wide / 2 + ((hk / 15 % 3) - 1) * 0.01f, sit + lay + thick / 2, depth + 0.03f),
                                new Vector3(wide, thick - 0.004f, RackDepth - 0.14f), BookTones[hk / 45 % BookTones.Length], Ink.Plain, turn,
                                hidden: true);
                            lay += thick;
                        }
                        x += 0.3f;
                        continue;
                    }
                    // an upright volume
                    float width = Mathf.Min(0.05f + (h / 100 % 8) / 100f, room);
                    float height = 0.22f + (h / 800 % 18) / 100f;
                    float front = (h / 14400 % 4) * 0.01f;
                    if (width > 0.03f)
                        books.Box(w.At(x + width / 2, sit + height / 2, depth + 0.01f + front), new Vector3(width - 0.006f, height, RackDepth - 0.1f),
                            BookTones[h / 57600 % BookTones.Length], Ink.Book, turn, hidden: true);
                    x += width;
                }
            }
            var rack = Place(p, $"{name}_{i}", true, true);
            rack.AddChild(Made(books, $"{name}_{i}_books", false));   // hides with its rack
        }
    }

    private static uint Hash(string s, int a, int b, int c)
    {
        uint h = 2166136261;
        foreach (char ch in s) h = (h ^ ch) * 16777619;
        h = (h ^ (uint)a) * 16777619;
        h = (h ^ (uint)b) * 16777619;
        h = (h ^ (uint)c) * 16777619;
        return h ^ (h >> 13);
    }

    /// <summary>A round timber pillar (pale, grained) on a stone drum, with a dark bracket set (斗拱) on top.</summary>
    private void Pillar(Vector3 at, string name)
    {
        var p = new Piece(this);
        p.Cylinder(at + new Vector3(0, 0.12f, 0), BaseRadius, 0.24f, StoneBase, sides: 20);
        p.Cylinder(at + new Vector3(0, 0.27f, 0), BaseRadius - 0.05f, 0.06f, StoneBase, sides: 20);
        p.Cylinder(at + new Vector3(0, 0.3f + PillarHeight / 2, 0), PillarRadius, PillarHeight, Timber, Ink.Grain, sides: 16);
        // 斗拱: the big block, crossed arms with small blocks at their ends, longer arms above, small blocks again
        float y = 0.3f + PillarHeight;
        p.Box(at + new Vector3(0, y + 0.12f, 0), new Vector3(0.62f, 0.24f, 0.62f), Beam);
        p.Box(at + new Vector3(0, y + 0.33f, 0), new Vector3(1.3f, 0.18f, 0.28f), Beam);
        p.Box(at + new Vector3(0, y + 0.33f, 0), new Vector3(0.28f, 0.18f, 1.3f), Beam);
        foreach (var (dx, dz) in new[] { (0.55f, 0f), (-0.55f, 0f), (0f, 0.55f), (0f, -0.55f) })
            p.Box(at + new Vector3(dx, y + 0.49f, dz), new Vector3(0.24f, 0.14f, 0.24f), Beam);
        p.Box(at + new Vector3(0, y + 0.63f, 0), new Vector3(1.9f, 0.16f, 0.3f), Beam);
        p.Box(at + new Vector3(0, y + 0.63f, 0), new Vector3(0.3f, 0.16f, 1.9f), Beam);
        foreach (var (dx, dz) in new[] { (0.85f, 0f), (-0.85f, 0f), (0f, 0.85f), (0f, -0.85f) })
            p.Box(at + new Vector3(dx, y + 0.78f, dz), new Vector3(0.24f, 0.14f, 0.24f), Beam);
        _posts.Add(at);
        Place(p, name, true, true, null, new Aabb(at - new Vector3(BaseRadius, 0, BaseRadius), new Vector3(2 * BaseRadius, y, 2 * BaseRadius)));
    }

    /// <summary>
    /// A prison-cell door (Chan's design: the whole area is a prison maze): a pale timber frame with a white board carved with
    /// clouds over it, the dark beyond, and two leaves of round pale bars held by paired cross bars, locked by an iron bar and lock.
    /// </summary>
    private Door PrisonDoor(Wall w, float along, string name)
    {
        var root = new Node3D { Name = name, Position = w.At(along, 0, 0), Basis = w.Turn };
        AddChild(root);
        var frame = new Piece(this);
        float half = DoorWidth / 2;
        frame.Box(new Vector3(-half - 0.08f, (DoorHeight + 0.15f) / 2, -0.1f), new Vector3(0.18f, DoorHeight + 0.15f, 0.3f), Timber, Ink.Grain);
        frame.Box(new Vector3(half + 0.08f, (DoorHeight + 0.15f) / 2, -0.1f), new Vector3(0.18f, DoorHeight + 0.15f, 0.3f), Timber, Ink.Grain);
        frame.Box(new Vector3(0, DoorHeight + 0.15f, -0.1f), new Vector3(DoorWidth + 0.4f, 0.22f, 0.32f), Timber, Ink.Grain);
        frame.Box(new Vector3(0, DoorHeight + 0.55f, -0.14f), new Vector3(DoorWidth + 0.5f, 0.56f, 0.05f), Paper, Ink.Board);
        frame.Box(new Vector3(0, 0.04f, -0.1f), new Vector3(DoorWidth + 0.3f, 0.08f, 0.3f), Timber);
        // the dark corridor beyond the bars
        int dark = NextPart();
        frame.Box(new Vector3(0, DoorHeight / 2, -1.2f), new Vector3(DoorWidth, DoorHeight, 0.05f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(-half, DoorHeight / 2, -0.7f), new Vector3(0.05f, DoorHeight, 1.0f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(half, DoorHeight / 2, -0.7f), new Vector3(0.05f, DoorHeight, 1.0f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(0, DoorHeight, -0.7f), new Vector3(DoorWidth, 0.05f, 1.0f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(0, 0.002f, -0.7f), new Vector3(DoorWidth, 0.004f, 1.0f), Beyond, Ink.Void, part: dark);
        var frameMesh = Made(frame, name + "Frame", true);
        root.AddChild(frameMesh);
        AddBlocker(root, root.Transform * frameMesh.GetAabb());

        var door = new Door { Root = root };
        Leaf(root, -half, +1, name + "LeafLeft");
        door.LeafRight = Leaf(root, half, -1, name + "LeafRight");
        var lockNode = new Piece(this);
        lockNode.Box(new Vector3(0, 1.25f, 0.13f), new Vector3(0.75f, 0.09f, 0.05f), Iron);
        lockNode.Box(new Vector3(0, 1.12f, 0.16f), new Vector3(0.14f, 0.18f, 0.08f), Iron);
        door.Lock = Made(lockNode, name + "Lock", false);
        root.AddChild(door.Lock);
        return door;
    }

    /// <summary>One leaf: hinged at <paramref name="hinge"/>, its bars running toward the middle (<paramref name="toward"/>).</summary>
    private Node3D Leaf(Node3D root, float hinge, int toward, string name)
    {
        var pivot = new Node3D { Name = name, Position = new Vector3(hinge, 0, 0) };
        root.AddChild(pivot);
        var p = new Piece(this);
        float width = DoorWidth / 2;
        float h = DoorHeight - 0.1f;
        for (int i = 0; i < 4; i++)
        {
            float x = toward * (0.1f + i * (width - 0.16f) / 3);
            p.Cylinder(new Vector3(x, 0.05f + h / 2, 0), 0.055f, h, Timber, Ink.Grain, sides: 10);
        }
        p.Box(new Vector3(toward * width / 2, 0.1f, 0), new Vector3(width, 0.12f, 0.14f), Timber, Ink.Grain);
        p.Box(new Vector3(toward * width / 2, h, 0), new Vector3(width, 0.12f, 0.14f), Timber, Ink.Grain);
        // paired round cross bars near the top and the bottom (the sketches)
        var across = new Basis(Vector3.Back, Mathf.Pi / 2);
        foreach (float y in new[] { 0.38f, 0.62f, h - 0.62f, h - 0.38f })
            p.Cylinder(new Vector3(toward * width / 2, y, 0.1f), 0.06f, width + 0.08f, Timber, Ink.Grain, across, 10);
        var bars = Made(p, name + "Bars", true);
        pivot.AddChild(bars);
        return pivot;
    }

    /// <summary>A side: pillars and a low railing on the floor's edge, racks against the wall, windows above.</summary>
    private void SideWall(Wall w, string name, float roomX)
    {
        // Pillars along the edge, about 2.6 m apart, the corners shared with the door walls.
        float reach = _half + PillarOut;
        int gaps = Mathf.Max(2, Mathf.RoundToInt(2 * reach / 2.6f));
        var pillars = new List<float>();
        for (int i = 0; i <= gaps; i++) pillars.Add(-reach + i * 2 * reach / gaps);
        for (int i = 0; i < pillars.Count; i++)
            if (i > 0 && i < pillars.Count - 1) Pillar(w.At(pillars[i], 0, -(PillarOut - 0.05f)), $"{name}Pillar{i}");
        // The railing between them (low: the camera sees over it, so it never hides): rails and posts with caps.
        var rail = new Piece(this);
        for (int i = 0; i + 1 < pillars.Count; i++)
        {
            float a = pillars[i] + PillarRadius, b = pillars[i + 1] - PillarRadius;
            // (the railing runs along the floor's edge, in front of the pillars)
            float mid = (a + b) / 2, len = b - a;
            rail.Box(w.At(mid, 0.86f, 0), new Vector3(len, 0.1f, 0.13f), Timber, turn: w.Turn);
            rail.Box(w.At(mid, 0.45f, 0), new Vector3(len, 0.06f, 0.07f), Timber, turn: w.Turn);
            rail.Box(w.At(mid, 0.06f, 0), new Vector3(len, 0.12f, 0.14f), Timber, turn: w.Turn);
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 1.1f));
            for (int k = 0; k <= posts; k++)
            {
                rail.Box(w.At(a + k * len / posts, 0.5f, 0), new Vector3(0.1f, 1.0f, 0.1f), Timber, turn: w.Turn);
                rail.Box(w.At(a + k * len / posts, 1.03f, 0), new Vector3(0.14f, 0.07f, 0.14f), Timber, turn: w.Turn);
            }
        }
        Place(rail, name + "Railing", true, false);

        // Racks and the wall behind the aisle: plaster in bays, a pale beam under and over each clerestory window, the
        // window a paper panel in a dark frame with a square lattice.
        float back = AisleWidth + 0.3f;
        var rackWall = new Wall(w.At(0, 0, -back), w.Along, w.Inward);
        Racks(rackWall, -_doorWallX, _doorWallX, name + "Rack");
        float wallIn = -(back + RackDepth + 0.05f);
        int bays = Mathf.RoundToInt(2 * roomX / _windowBay);
        for (int bay = 0; bay < bays; bay++)
        {
            float a = -roomX + bay * _windowBay, b = a + _windowBay;
            var p = new Piece(this);
            p.Box(w.At((a + b) / 2, WallHeight / 2, wallIn - 0.1f), new Vector3(b - a, WallHeight, 0.2f), Plaster, Ink.Plain, w.Turn, PlasterPart);
            p.Box(w.At((a + b) / 2, WindowBottom - 0.3f, wallIn + 0.08f), new Vector3(b - a, 0.3f, 0.16f), Beam, Ink.Grain, w.Turn, part: SillBeamPart);
            p.Box(w.At((a + b) / 2, WindowTop + 0.3f, wallIn + 0.08f), new Vector3(b - a, 0.3f, 0.16f), Beam, Ink.Grain, w.Turn, part: HeadBeamPart);
            float wa = a + WindowInset, wb = b - WindowInset, mid = (wa + wb) / 2, ww = wb - wa, wh = WindowTop - WindowBottom;
            float wy = (WindowBottom + WindowTop) / 2;
            p.Box(w.At(mid, wy, wallIn + 0.01f), new Vector3(ww, wh, 0.02f), Paper, Ink.Glow, w.Turn);
            int frame = NextPart();
            p.Box(w.At(wa - 0.04f, wy, wallIn + 0.05f), new Vector3(0.08f, wh + 0.16f, 0.1f), Timber, turn: w.Turn, part: frame);
            p.Box(w.At(wb + 0.04f, wy, wallIn + 0.05f), new Vector3(0.08f, wh + 0.16f, 0.1f), Timber, turn: w.Turn, part: frame);
            p.Box(w.At(mid, WindowBottom - 0.04f, wallIn + 0.05f), new Vector3(ww, 0.08f, 0.1f), Timber, turn: w.Turn, part: frame);
            p.Box(w.At(mid, WindowTop + 0.04f, wallIn + 0.05f), new Vector3(ww, 0.08f, 0.1f), Timber, turn: w.Turn, part: frame);
            int lattice = NextPart();
            int cols = Mathf.Max(2, Mathf.RoundToInt(ww / LatticeCell)), rows = Mathf.Max(2, Mathf.RoundToInt(wh / LatticeCell));
            for (int k = 1; k < cols; k++)
                p.Box(w.At(wa + k * ww / cols, wy, wallIn + 0.03f), new Vector3(0.035f, wh, 0.04f), Timber, turn: w.Turn, part: lattice);
            for (int k = 1; k < rows; k++)
                p.Box(w.At(mid, WindowBottom + k * wh / rows, wallIn + 0.03f), new Vector3(ww, 0.035f, 0.04f), Timber, turn: w.Turn, part: lattice);
            Place(p, $"{name}Wall{a:0.0}", false, true);
        }
    }

    /// <summary>
    /// Timber beams over the pillar rows and across the hall, white ceiling boards striped by dark rafters, and hanging lanterns
    /// (paper panels in a dark six-sided frame, a cap and a tassel): all above the camera.
    /// </summary>
    private void Ceiling(float roomX, float roomZ)
    {
        var p = new Piece(this);
        float beamY = 0.3f + PillarHeight + 1.12f;
        float line = _half + PillarOut;
        foreach (float z in new[] { -line, line })
            p.Box(new Vector3(0, beamY, z), new Vector3(2 * roomX, 0.45f, 0.36f), Beam, Ink.Grain);
        foreach (float x in new[] { -line, line })
            p.Box(new Vector3(x, beamY, 0), new Vector3(0.36f, 0.45f, 2 * roomZ), Beam, Ink.Grain);
        for (float x = -line + 2.6f; x < line - 1f; x += 2.6f)
            p.Box(new Vector3(x, beamY + 0.5f, 0), new Vector3(0.4f, 0.5f, 2 * roomZ), Beam, Ink.Grain);
        p.Box(new Vector3(0, WallHeight + 0.05f, 0), new Vector3(2 * roomX + 0.4f, 0.1f, 2 * roomZ + 0.4f), Boards, part: CeilingPart);
        int rafters = NextPart();
        for (float z = -roomZ; z <= roomZ; z += 0.34f)
            p.Box(new Vector3(0, WallHeight - 0.08f, z), new Vector3(2 * roomX, 0.12f, 0.13f), Beam, part: rafters);
        // Lanterns: four over the floor and two over each aisle, hanging well above the camera.
        var spots = new List<Vector3> { new(-2.6f, 0, -2.6f), new(2.6f, 0, -2.6f), new(-2.6f, 0, 2.6f), new(2.6f, 0, 2.6f) };
        float aisle = _half + 0.3f + AisleWidth / 2;
        foreach (float x in new[] { -2.6f, 2.6f }) { spots.Add(new Vector3(x, 0, aisle)); spots.Add(new Vector3(x, 0, -aisle)); }
        foreach (var s in spots)
        {
            const float bottom = 5.4f;
            p.Box(s + new Vector3(0, (bottom + 0.95f + beamY) / 2, 0), new Vector3(0.025f, beamY - bottom - 0.95f, 0.025f), Iron);
            p.Cylinder(s + new Vector3(0, bottom + 0.36f, 0), 0.26f, 0.62f, Paper, Ink.Lantern, sides: 6);
            p.Cylinder(s + new Vector3(0, bottom + 0.76f, 0), 0.34f, 0.18f, Beam, sides: 6, topRadius: 0.06f);
            p.Cylinder(s + new Vector3(0, bottom + 0.9f, 0), 0.04f, 0.1f, Beam, sides: 6);
            p.Cylinder(s + new Vector3(0, bottom + 0.03f, 0), 0.3f, 0.06f, Beam, sides: 6);
            p.Cylinder(s + new Vector3(0, bottom - 0.18f, 0), 0.07f, 0.36f, Beam, sides: 6, topRadius: 0.025f);
        }
        Place(p, "Ceiling", false, false);
    }

    /// <summary>
    /// The aisles: a standing lamp by each side pillar (a small four-sided lantern on a pole) and the incense table with its
    /// burner (sketch 1, left).
    /// </summary>
    private void Aisles()
    {
        float z = _half + PillarOut + 0.55f;
        int n = 0;
        foreach (float side in new[] { -1f, 1f })
            for (float x = -2.6f; x <= 2.61f; x += 5.2f)
            {
                var lamp = new Piece(this);
                var at = new Vector3(x + 1.3f, 0, side * z);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * Mathf.Tau / 3;
                    lamp.Box(at + new Vector3(0.14f * Mathf.Cos(a), 0.03f, 0.14f * Mathf.Sin(a)), new Vector3(0.3f, 0.05f, 0.05f), Timber,
                        turn: new Basis(Vector3.Up, -a));
                }
                lamp.Cylinder(at + new Vector3(0, 0.1f, 0), 0.09f, 0.14f, Timber, sides: 6, topRadius: 0.04f);
                lamp.Cylinder(at + new Vector3(0, 0.85f, 0), 0.025f, 1.5f, Timber, sides: 8);
                lamp.Cylinder(at + new Vector3(0, 1.6f, 0), 0.2f, 0.04f, Timber, sides: 4);
                lamp.Cylinder(at + new Vector3(0, 1.8f, 0), 0.16f, 0.36f, Paper, Ink.Lantern, sides: 4);
                lamp.Cylinder(at + new Vector3(0, 2.05f, 0), 0.24f, 0.14f, Timber, sides: 4, topRadius: 0.03f);
                lamp.Cylinder(at + new Vector3(0, 2.15f, 0), 0.025f, 0.08f, Timber, sides: 6);
                Place(lamp, $"Lamp{n++}", true, true);
            }
        var p = new Piece(this);
        // The incense table in the near left aisle, the bronze burner on it.
        var table = new Vector3(-_half + 1.2f, 0, -(_half + 0.3f + AisleWidth / 2 + 0.1f));
        p.Box(table + new Vector3(0, 0.62f, 0), new Vector3(1.6f, 0.08f, 0.6f), Timber);
        p.Box(table + new Vector3(0, 0.53f, 0.27f), new Vector3(1.44f, 0.1f, 0.03f), Timber);
        p.Box(table + new Vector3(0, 0.53f, -0.27f), new Vector3(1.44f, 0.1f, 0.03f), Timber);
        foreach (var (dx, dz) in new[] { (-0.72f, -0.24f), (0.72f, -0.24f), (-0.72f, 0.24f), (0.72f, 0.24f) })
            p.Box(table + new Vector3(dx, 0.3f, dz), new Vector3(0.08f, 0.6f, 0.08f), Timber);
        for (int k = 0; k < 3; k++)
        {
            float a = k * Mathf.Tau / 3 + 0.5f;
            p.Cylinder(table + new Vector3(0.13f * Mathf.Cos(a), 0.71f, 0.13f * Mathf.Sin(a)), 0.025f, 0.1f, Iron, sides: 6);
        }
        p.Cylinder(table + new Vector3(0, 0.86f, 0), 0.2f, 0.22f, Iron, sides: 14, topRadius: 0.22f);
        p.Cylinder(table + new Vector3(0, 0.98f, 0), 0.24f, 0.04f, Iron, sides: 14);
        foreach (float dx in new[] { -0.2f, 0.2f })
            p.Box(table + new Vector3(dx, 1.06f, 0), new Vector3(0.04f, 0.13f, 0.06f), Iron);
        Place(p, "Aisles", true, false);
    }
}
