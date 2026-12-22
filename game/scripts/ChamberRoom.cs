using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// A chamber (the environment brief, 2026-12-22), sized from the fight floor (arena_width, or boss_arena_width). Look only: the
/// rules and the floor's invisible walls are unchanged. The fight floor is the square ±half each way; fighters start along X,
/// the run's doors are on +X.
///
/// The shell every room shares (this file):
/// - The floor: large stone slabs with broken hair-line joints, a wash-mid border band just inside the fight floor's edge.
/// - Four round posts just outside its corners, on black bases.
/// - Two plain plaster door walls (±X). The far wall (+X) has exactly as many prison-cell doors as lead out of the chamber
///   (Chan: never a door that can't be gone through; 0 in the boss's chamber and the practice arena, 1, 2 or 3 side by side
///   2.6 m apart, centred); the near wall (-X) has the one you came in by (Chan: it stays). Each has a dark lintel (wash-dark: Chan, 2026-12-22) and a
///   plaque over it (<see cref="Plaque"/>: the arena letters it).
/// - The side walls (±Z), and beams with black ends overhead (above the camera).
/// What stands in the room is its own file: the scripture hall is ChamberRoomScripture.cs, the moon-gate hall ChamberRoomMoonGate.cs,
/// the Buddha hall ChamberRoomBuddha.cs; the summit courtyard, ChamberRoomSummit.cs, shares only the floor and the door.
///
/// The paint (the environment brief, 2026-12-22; it replaced phase 1's paper-or-ink threshold): every surface has one of five
/// flat tones (<see cref="Paper"/> to <see cref="Black"/>), and ink_room.gdshader takes it one step darker, with a hard edge,
/// where the face turns from the room's one sun or something casts a shadow on it (RoomShadow: drawn once, when the room is
/// built). It also draws the slabs' hair-line joints, the border's lines and the scrolls; ink_lines.gdshader
/// draws the black line on every edge. F7 (Inked) shows the grey blocks it was laid out with, to compare.
///
/// The prison doors (Chan): wooden bars, locked during a fight, unlocked when the opponent is beaten; going through one, its
/// right leaf is pushed open outward. Pieces between the camera and the fighters (a wall, a rack, a post) are hidden, so
/// the room never blocks the fight.
/// </summary>
public partial class ChamberRoom : Node3D
{
    /// <summary>The rooms of the environment brief.</summary>
    public enum RoomKind { ScriptureHall, MoonGate, BuddhaHall, Summit }

    private readonly RoomKind _kind;
    private bool HasGate => _kind == RoomKind.MoonGate;
    private bool HasBuddha => _kind == RoomKind.BuddhaHall;
    private bool OpenAir => _kind == RoomKind.Summit;

    /// <summary>Space between the doors' middles along the far wall, metres.</summary>
    public const float DoorGap = 2.6f;

    /// <summary>The sun's turn, degrees (InkPage.Sun): it lights only the stick figures and the grey blocks (F7); the painted room has its own (SunTravel).</summary>
    public static readonly Vector3 SunDegrees = new(-50, -30, 0);

    private const float DoorWidth = 1.8f, DoorHeight = 2.7f;
    private const float WallHeight = 5.8f, BeamBottom = 5.2f, BeamHeight = 0.4f, BeamEnd = 0.45f;   // (BeamEnd: how much is black)
    private const float PostRadius = 0.28f, BaseRadius = PostRadius + 0.1f, BaseHeight = 0.34f;
    /// <summary>A post's middle stands this far past the floor's edge both ways, so its base is just outside the floor.</summary>
    private const float PostOut = BaseRadius + 0.02f;
    /// <summary>The walls' faces past the floor's edge: the door walls just behind the posts, the side walls with room for the racks.</summary>
    private const float DoorWallOut = 0.85f, SideWallOut = 1.75f;
    /// <summary>The floor's border: a band this wide just inside the fight floor's edge, lying this much over the slabs.</summary>
    private const float BorderWidth = 0.25f, BorderUp = 0.003f;
    /// <summary>A wall runs on this far past the corner, behind the wall it meets, so the corner is shut.</summary>
    private const float PastCorner = 0.1f;
    private const float FloorPastWalls = 1f, WallBay = 2.6f, SkirtingHeight = 0.2f;
    private const float LintelHeight = 0.28f, LintelPast = 0.3f;   // (wider than the opening by this each side)
    private const float PlaqueWidth = 2.1f, PlaqueHeight = 0.6f, PlaqueUp = 3.42f, PlaqueTilt = 12f, PlaqueRim = 0.08f;
    private const float OpenDegrees = 72f;   // how far a leaf swings open
    private const float OpenSeconds = 0.6f;

    // The five tones (the environment brief; ink_room.gdshader reads them back as steps): paper, wash-pale, wash-mid, wash-dark,
    // ink. The grey blocks (F7) show them as greys.
    private const float Paper = 1f, WashPale = 0.75f, WashMid = 0.5f, WashDark = 0.25f, Black = 0f;
    // What each thing is laid in. Posts, door timber and rack frames are wash-pale (Chan, 2026-12-22): wash-mid in shade.
    private const float Plaster = Paper, Stone = Paper, StoneBase = Black, Timber = WashPale, Beam = WashMid, Border = WashMid, Lintel = WashDark,
        Boards = WashPale, RackBack = WashDark, Beyond = WashDark, Iron = Black;

    /// <summary>
    /// The room's one sun: the way its light goes, high from one side (the turn InkPage.Sun has, a little lower for longer
    /// shadows). The far wall and the left side are lit, the near wall and the right side in shade. In the moon-gate hall it
    /// stands lower, so what comes through the gate reaches the middle of the floor; in the Buddha hall between the two, for its high windows.
    /// </summary>
    private static readonly Vector3 HighSun = new Vector3(0.36f, -0.7f, -0.62f).Normalized(), GateSun = new Vector3(0.2f, -0.5f, -0.84f).Normalized(),
        WindowSun = new Vector3(0.3f, -0.55f, -0.78f).Normalized();
    private Vector3 SunTravel => HasGate ? GateSun : HasBuddha ? WindowSun : HighSun;
    /// <summary>One dot of the shadow picture (metres). The gate's low sun draws each dot out longer on the floor, so it gets finer ones; so do the two big rooms.</summary>
    private float ShadowDotM => HasGate ? 0.006f : HasBuddha || OpenAir ? 0.007f : 0.01f;
    /// <summary>How high things still cast: the beams overhead don't (they would shade
    /// the whole floor).</summary>
    private const float CastsBelow = BeamBottom, PostShadowM = 24f;

    /// <summary>The paint's patterns (ink_room.gdshader's kinds, carried in UV2.y).</summary>
    private enum Ink { Plain = 0, Grain = 1, Floor = 2, ScrollEnd = 3, Border = 4, Writing = 5, Void = 6, Statue = 7, Brick = 8 }

    // Part numbers for the line pass (0..99 here, 1..100 in the shaders): a line is drawn where two parts meet. Surfaces that
    // run on across pieces share one, so the plaster, the floor and the ceiling boards have no seams.
    private const int FloorPart = 0, PlasterPart = 1, CeilingPart = 2, SkirtingPart = 98, WallBeamPart = 99;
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
    private readonly float _doorWallX;       // the door walls' plane: the bars stand in it, the plaster just behind
    private readonly float _sideWallZ;       // the side walls' inner face

    private static Shader? _roomShader, _lineShader;
    private readonly ShaderMaterial _ink;
    // F7: the grey blocks the chamber was laid out with (the same tones, plain light, no lines).
    private readonly StandardMaterial3D _blocks = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };
    private readonly List<MeshInstance3D> _meshes = new();
    private readonly List<(MeshInstance3D mesh, Piece piece)> _casting = new();   // what casts (RoomShadow)
    private readonly List<Vector3> _shades = new();   // triangles that cast and are not there to see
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
    /// <param name="kind">Which of the brief's rooms.</param>
    public ChamberRoom(int floorWidthCm, int exits, bool inked = true, RoomKind kind = RoomKind.ScriptureHall)
    {
        _kind = kind;
        Name = "ChamberRoom";
        _exits = new Door[System.Math.Clamp(exits, 0, 3)];
        _half = floorWidthCm / 200f;
        _doorWallX = _half + (OpenAir ? CourtDoorOut : DoorWallOut);
        _sideWallZ = _half + (HasBuddha ? HallSideOut : SideWallOut);
        _roomShader ??= GD.Load<Shader>("res://art/shaders/ink_room.gdshader");
        _lineShader ??= GD.Load<Shader>("res://art/shaders/ink_lines.gdshader");
        _ink = new ShaderMaterial { Shader = _roomShader };
        _ink.SetShaderParameter("writing", GD.Load<Texture2D>("res://art/room/hanging_scroll.png"));
        if (HasBuddha) _ink.SetShaderParameter("statue_lines", GD.Load<Texture2D>("res://art/room/buddha_lines.png"));
        _ink.SetShaderParameter("border", new Vector2(_half - BorderWidth, _half));
        _ink.SetShaderParameter("wash_pale", Brand.WashPale.Paper);
        _ink.SetShaderParameter("wash_mid", Brand.WashMid.Paper);
        _ink.SetShaderParameter("wash_dark", Brand.WashDark.Paper);
        InkPage.Set(_ink);
        _inked = inked;
        Build();
        Inked = inked;
    }

    /// <summary>Which of the brief's rooms this is.</summary>
    public RoomKind Kind => _kind;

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
            foreach (var big in _bigThings) PaintBig(big);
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

    /// <summary>
    /// Where the lettering over way out <paramref name="i"/> of <paramref name="count"/> goes, in the room: the middle of its
    /// plaque's face, X along the words, Z out of the face. (The count is asked for, since the arena letters the doors before
    /// the room with that many is built: a door may still be swinging.) The words are the arena's (ArenaRun.RefreshDoors); <see cref="PlaqueFace"/> is the room they have.
    /// </summary>
    public Transform3D Plaque(int i, int count) =>
        new Transform3D(FarWall.Turn, FarWall.At(DoorZ(i, count), 0, 0)) * PlaqueAt * new Transform3D(Basis.Identity, new Vector3(0, 0, 0.05f));

    private Wall FarWall => new(new Vector3(_doorWallX, 0, 0), Vector3.Back, Vector3.Left);

    /// <summary>The size of a plaque's face, metres.</summary>
    public static readonly Vector2 PlaqueFace = new(PlaqueWidth - 2 * PlaqueRim, PlaqueHeight - 2 * PlaqueRim);

    /// <summary>A plaque in its door's frame: over the lintel, its top leaning out into the room.</summary>
    private static readonly Transform3D PlaqueAt = new(new Basis(Vector3.Right, Mathf.DegToRad(PlaqueTilt)), new Vector3(0, PlaqueUp, 0.05f));

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        _clouds?.SetShaderParameter("seconds", _clock);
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
    public void Cutaway(Vector3 camera, float delta, params Vector3[] targets)
    {
        SeeThroughStep(camera, targets, delta);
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

        /// <summary>A flat four-sided face (its corners in order round it) facing <paramref name="n"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float tone, int part)
        {
            float seed = _room.NextSeed();
            int V(Vector3 p) => Vertex(Transform3D.Identity, p, n, Vector2.Zero, tone, seed, part, Ink.Plain);
            int i = V(a), j = V(b), k = V(c), l = V(d);
            Triangle(i, j, k, n);
            Triangle(i, k, l, n);
        }

        /// <summary>A model's own triangles, with the UV it came with, all in one tone.</summary>
        public void Model(Mesh mesh, Transform3D at, float tone, Ink kind)
        {
            int part = _room.NextPart();
            float seed = _room.NextSeed();
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var arrays = mesh.SurfaceGetArrays(s);
                var corners = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                int first = _v.Count;
                for (int i = 0; i < corners.Length; i++) Vertex(at, corners[i], normals[i], uv[i], tone, seed, part, kind);
                foreach (int i in arrays[(int)Mesh.ArrayType.Index].AsInt32Array()) _i.Add(first + i);
            }
        }

        /// <summary>
        /// A box. Writing paints only the front (local +Z, facing into the room); the other faces are plain.
        /// <paramref name="frontOnly"/>: only that face (a wall slab, whose other faces are never seen).
        /// </summary>
        public void Box(Vector3 centre, Vector3 size, float tone, Ink kind = Ink.Plain, Basis? turn = null, int part = -1,
            bool frontOnly = false)
        {
            if (part < 0) part = _room.NextPart();
            float seed = _room.NextSeed();
            var at = new Transform3D(turn ?? Basis.Identity, centre);
            var h = size / 2;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
                    var normal = Vector3.Zero;
                    normal[axis] = sign;
                    bool front = axis == 2 && sign > 0;
                    if (frontOnly && !front) continue;
                    var face = kind;
                    if (kind == Ink.Writing && !front) face = Ink.Plain;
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
                            Ink.Brick => new Vector2(axis == 0 ? c.Z : c.X, c.Y + h.Y),
                            Ink.Writing => new Vector2(c.X / size.X + 0.5f, 0.5f - c.Y / size.Y),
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
        /// A round post along local Y (a cone if <paramref name="topRadius"/> differs). Fewer than 8 sides are flat faced; more are
        /// smooth. ScrollEnd paints the two ends.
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
            Vector3 Out(float a) => new Vector3(Mathf.Cos(a) * height, slope, Mathf.Sin(a) * height).Normalized();
            for (int s = 0; s < sides; s++)
            {
                float a0 = start + s * Mathf.Tau / sides, a1 = start + (s + 1) * Mathf.Tau / sides;
                bool flat = sides < 8;
                var n0 = flat ? Out((a0 + a1) / 2) : Out(a0);
                var n1 = flat ? n0 : Out(a1);
                Vector2 Uv(float a, float y) => sideKind switch
                {
                    Ink.Grain => new Vector2((a - start) * radius + seed * 10, y),
                    _ => Vector2.Zero,
                };
                int b0 = Vertex(at, new Vector3(radius * Mathf.Cos(a0), -hh, radius * Mathf.Sin(a0)), n0, Uv(a0, -hh), tone, seed, part, sideKind);
                int b1 = Vertex(at, new Vector3(radius * Mathf.Cos(a1), -hh, radius * Mathf.Sin(a1)), n1, Uv(a1, -hh), tone, seed, part, sideKind);
                int t1 = Vertex(at, new Vector3(topRadius * Mathf.Cos(a1), hh, topRadius * Mathf.Sin(a1)), n1, Uv(a1, hh), tone, seed, part, sideKind);
                int t0 = Vertex(at, new Vector3(topRadius * Mathf.Cos(a0), hh, topRadius * Mathf.Sin(a0)), n0, Uv(a0, hh), tone, seed, part, sideKind);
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
                Vector2 Uv(float x, float z) => kind switch
                {
                    Ink.ScrollEnd => new Vector2(x / r, z / r),
                    Ink.Grain => new Vector2(x + seed * 10, z),
                    _ => Vector2.Zero,
                };
                int middle = Vertex(at, new Vector3(0, end * hh, 0), n, Uv(0, 0), tone, seed, part, kind);
                var rim = new int[sides + 1];
                for (int s = 0; s <= sides; s++)
                {
                    float a = start + s * Mathf.Tau / sides;
                    float x = r * Mathf.Cos(a), z = r * Mathf.Sin(a);
                    rim[s] = Vertex(at, new Vector3(x, end * hh, z), n, Uv(x, z), tone, seed, part, kind);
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
        // The floor: stone slabs (painted by the shader), and the border band just inside the fight floor's edge.
        var floor = new Piece(this);
        // (a gate looks out over the clouds: the floor stops at its wall)
        float past = HasGate ? 0.1f : FloorPastWalls;
        if (OpenAir)
        {
            float wide = 2 * (_half + CourtWallIn + CourtWallThick);
            floor.Box(new Vector3(0, -0.05f, 0), new Vector3(wide, 0.1f, wide), Stone, Ink.Floor, part: FloorPart);
        }
        else
            floor.Box(new Vector3(0, -0.05f, (past - FloorPastWalls) / 2), new Vector3(2 * (_doorWallX + FloorPastWalls), 0.1f, 2 * _sideWallZ + FloorPastWalls + past), Stone,
            Ink.Floor, part: FloorPart);
        Place(floor, "Floor", false, false);
        FloorBorder();

        // The two door walls: +X far (the ways out), -X near (the way in).
        var far = FarWall;
        var near = new Wall(new Vector3(-_doorWallX, 0, 0), Vector3.Forward, Vector3.Right);
        var ways = Enumerable.Range(0, _exits.Length).Select(i => DoorZ(i, _exits.Length)).ToList();
        if (!OpenAir)
        {
            PlainWall(far, "Far", _sideWallZ, ways);
            PlainWall(near, "Near", _sideWallZ, new List<float> { 0 });
        }
        for (int i = 0; i < _exits.Length; i++) _exits[i] = PrisonDoor(far, ways[i], $"Exit{i}", true);
        // (what hangs on the near wall casts nothing: the sun is behind that wall, and without it the shadows lay loose on the floor)
        _entrance = PrisonDoor(near, 0, "Entrance", OpenAir);
        if (OpenAir) Courtyard(far, near);
        else Halls(far, near, ways);
        DrawLines();
        LockAll();
        CastShadows();
        if (HasBuddha) SeeThrough(_altar.ToArray());   // (after the shadows: its paint is a copy of the finished room's)
    }

    /// <summary>What the three halls have and the open courtyard has not: side walls, posts, beams, and what stands against the walls.</summary>
    private void Halls(Wall far, Wall near, List<float> ways)
    {
        // The two side walls (±Z).
        var left = new Wall(new Vector3(0, 0, _sideWallZ), Vector3.Left, Vector3.Forward);
        var right = new Wall(new Vector3(0, 0, -_sideWallZ), Vector3.Right, Vector3.Back);
        if (HasGate) GateWall(left);
        else if (HasBuddha) WindowWall(left);
        else PlainWall(left, "Left", _doorWallX, new List<float>());
        PlainWall(right, "Right", _doorWallX, new List<float>());

        float corner = _half + PostOut;
        foreach (float x in new[] { -corner, corner })
            foreach (float z in new[] { -corner, corner }) Post(new Vector3(x, 0, z), $"Post{(x < 0 ? "Near" : "Far")}{(z < 0 ? "Right" : "Left")}");
        Ceiling(corner);
        if (HasBuddha) BuddhaAltar(right);
        else Racks(right, "Right");
        if (_kind == RoomKind.ScriptureHall) Racks(left, "Left");
        HangingScrolls(far, near, ways);
    }

    /// <summary>The last shadow picture and the room it is of: the same room again (the next chamber) needs no new one.</summary>
    private static (float half, int exits, RoomKind kind, RoomShadow picture)? _shadow;

    /// <summary>Draws the shadow picture, once: every casting piece as it stands now (the doors shut).</summary>
    private void CastShadows()
    {
        if (_shadow is not { } last || last.half != _half || last.exits != _exits.Length || last.kind != _kind)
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
                post.Cylinder(foot + new Vector3(0, PostShadowM / 2, 0), PostRadius, PostShadowM, Paper, sides: 16, part: 0, caps: false);
                post.Triangles(Transform3D.Identity, float.MaxValue, corners);
            }
            corners.AddRange(_shades);
            float x = _doorWallX + FloorPastWalls, z = _sideWallZ + FloorPastWalls;   // the floor's own edges (Build)
            ulong from = Time.GetTicksUsec();
            last = (_half, _exits.Length, _kind, new RoomShadow(corners, SunTravel, ShadowDotM, new Aabb(new Vector3(-x, 0, -z), new Vector3(2 * x, WallHeight, 2 * z))));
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

    /// <summary>The border band just inside the fight floor's edge (its two ink lines are the shader's).</summary>
    private void FloorBorder()
    {
        var p = new Piece(this);
        int part = NextPart();
        float middle = _half - BorderWidth / 2, between = 2 * (_half - BorderWidth);
        foreach (int side in new[] { -1, 1 })
        {
            p.Box(new Vector3(side * middle, BorderUp / 2, 0), new Vector3(BorderWidth, BorderUp, 2 * _half), Border, Ink.Border, part: part);
            p.Box(new Vector3(0, BorderUp / 2, side * middle), new Vector3(between, BorderUp, BorderWidth), Border, Ink.Border, part: part);
        }
        Place(p, "Border", false, false);
    }

    /// <summary>
    /// A plaster wall reaching <paramref name="end"/> either way from its middle, in bays (so only the part in the way hides), with
    /// the openings of <paramref name="doors"/> left open, a skirting along its foot and a beam along its top.
    /// </summary>
    private void PlainWall(Wall w, string name, float end, List<float> doors)
    {
        end += PastCorner;
        const float face = -0.06f;   // the plaster stands just behind the doors' timber
        int bays = Mathf.Max(1, Mathf.RoundToInt(2 * end / WallBay));
        float step = 2 * end / bays;
        for (int i = 0; i < bays; i++)
        {
            float a = -end + i * step, b = a + step, lo = a;
            var p = new Piece(this);
            void Plain(float from, float to)
            {
                WallSlab(p, w, from, to, 0, WallHeight, face);
                if (to - from > 0.01f)
                    p.Box(w.At((from + to) / 2, SkirtingHeight / 2, face + 0.025f), new Vector3(to - from, SkirtingHeight, 0.05f), Beam, turn: w.Turn, part: SkirtingPart);
            }
            foreach (float d in doors)
            {
                float dl = d - DoorWidth / 2, dr = d + DoorWidth / 2;
                if (dr <= a || dl >= b) continue;
                if (dl > lo) Plain(lo, dl);
                WallSlab(p, w, Mathf.Max(dl, a), Mathf.Min(dr, b), DoorHeight, WallHeight, face);   // over the doorway
                lo = Mathf.Max(lo, dr);
            }
            if (lo < b) Plain(lo, b);
            p.Box(w.At((a + b) / 2, BeamBottom + BeamHeight / 2, face + 0.08f), new Vector3(step, BeamHeight, 0.16f), Beam, turn: w.Turn, part: WallBeamPart);
            Place(p, $"{name}Wall{i}", false, true);
        }
    }

    /// <summary>Slabs of one wall lap over each other by this much (metres), so no pixel between two shows as a speck.</summary>
    private const float Overlap = 0.004f;

    private static void WallSlab(Piece p, Wall w, float from, float to, float bottom, float top, float face)
    {
        if (to - from < 0.01f || top - bottom < 0.01f) return;
        p.Box(w.At((from + to) / 2, (bottom + top) / 2, face - 0.1f), new Vector3(to - from + Overlap, top - bottom + Overlap, 0.2f), Plaster,
            Ink.Plain, w.Turn, PlasterPart, frontOnly: true);
    }

    /// <summary>A round timber post on a black stone drum, up to the beams.</summary>
    private void Post(Vector3 at, string name)
    {
        var p = new Piece(this);
        int drum = NextPart();
        // the drum: swelling out from its foot, then in again under the post
        (float y, float r)[] rings = { (0, BaseRadius - 0.05f), (0.09f, BaseRadius), (0.22f, BaseRadius), (BaseHeight, PostRadius + 0.02f) };
        for (int i = 0; i + 1 < rings.Length; i++)
            p.Cylinder(at + new Vector3(0, (rings[i].y + rings[i + 1].y) / 2, 0), rings[i].r, rings[i + 1].y - rings[i].y, StoneBase, sides: 20,
                topRadius: rings[i + 1].r, part: drum, caps: i + 2 == rings.Length);
        p.Cylinder(at + new Vector3(0, (BaseHeight + BeamBottom) / 2, 0), PostRadius, BeamBottom - BaseHeight, Timber, Ink.Grain, sides: 20, caps: false);
        _posts.Add(at);
        Place(p, name, true, true, null, new Aabb(at - new Vector3(BaseRadius, 0, BaseRadius), new Vector3(2 * BaseRadius, BeamBottom, 2 * BaseRadius)));
    }

    /// <summary>
    /// Beams over the posts and across the hall, wash-mid with black ends, under plain boards: all above the camera.
    /// </summary>
    private void Ceiling(float corner)
    {
        var p = new Piece(this);
        void Across(Vector3 middle, int axis, float half, float wide)
        {
            Vector3 Size(float length) => axis == 0 ? new Vector3(length, BeamHeight, wide) : new Vector3(wide, BeamHeight, length);
            p.Box(middle, Size(2 * (half - BeamEnd)), Beam, Ink.Grain);
            foreach (int end in new[] { -1, 1 })
            {
                var off = Vector3.Zero;
                off[axis] = end * (half - BeamEnd / 2);
                p.Box(middle + off, Size(BeamEnd), Black);
            }
        }
        float y = BeamBottom + BeamHeight / 2;
        foreach (float side in new[] { -corner, corner })
        {
            Across(new Vector3(0, y, side), 0, _doorWallX, 0.32f);
            Across(new Vector3(side, y + 0.02f, 0), 2, _sideWallZ, 0.32f);
        }
        int between = Mathf.RoundToInt(2 * corner / 3.5f);
        for (int i = 1; i < between; i++) Across(new Vector3(-corner + i * 2 * corner / between, y + 0.04f, 0), 2, _sideWallZ, 0.26f);
        p.Box(new Vector3(0, WallHeight + 0.05f, 0), new Vector3(2 * _doorWallX + 0.4f, 0.1f, 2 * _sideWallZ + 0.4f), Boards, part: CeilingPart);
        Place(p, "Ceiling", false, false);
    }

    /// <summary>
    /// A prison-cell door (Chan's design: the whole area is a prison maze): timber jambs under a heavy dark lintel wider than the
    /// opening, a plaque over it leaning out into the room, the dark beyond, and two leaves of round pale bars held by paired cross
    /// bars, locked by an iron bar and lock.
    /// </summary>
    private Door PrisonDoor(Wall w, float along, string name, bool casts)
    {
        var root = new Node3D { Name = name, Position = w.At(along, 0, 0), Basis = w.Turn };
        AddChild(root);
        var frame = new Piece(this);
        float half = DoorWidth / 2;
        float top = DoorHeight + 0.03f;
        foreach (int side in new[] { -1, 1 })
            frame.Box(new Vector3(side * (half + 0.08f), top / 2, -0.1f), new Vector3(0.18f, top, 0.3f), Timber, Ink.Grain);
        frame.Box(new Vector3(0, top + LintelHeight / 2, -0.04f), new Vector3(DoorWidth + 2 * LintelPast, LintelHeight, 0.4f), Lintel);
        var plaque = PlaqueAt;
        frame.Box(plaque.Origin, new Vector3(PlaqueWidth, PlaqueHeight, 0.06f), Beam, turn: plaque.Basis);
        frame.Box(plaque * new Vector3(0, 0, 0.03f), new Vector3(PlaqueFace.X, PlaqueFace.Y, 0.02f), Timber, turn: plaque.Basis);
        frame.Box(new Vector3(0, 0.04f, -0.1f), new Vector3(DoorWidth + 0.3f, 0.08f, 0.3f), Timber);
        // the dark corridor beyond the bars
        int dark = NextPart();
        frame.Box(new Vector3(0, DoorHeight / 2, -1.2f), new Vector3(DoorWidth, DoorHeight, 0.05f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(-half, DoorHeight / 2, -0.7f), new Vector3(0.05f, DoorHeight, 1.0f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(half, DoorHeight / 2, -0.7f), new Vector3(0.05f, DoorHeight, 1.0f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(0, DoorHeight, -0.7f), new Vector3(DoorWidth, 0.05f, 1.0f), Beyond, Ink.Void, part: dark);
        frame.Box(new Vector3(0, 0.002f, -0.7f), new Vector3(DoorWidth, 0.004f, 1.0f), Beyond, Ink.Void, part: dark);
        var frameMesh = Made(frame, name + "Frame", casts);
        root.AddChild(frameMesh);
        AddBlocker(root, root.Transform * frameMesh.GetAabb());

        var door = new Door { Root = root };
        Leaf(root, -half, +1, name + "LeafLeft", casts);
        door.LeafRight = Leaf(root, half, -1, name + "LeafRight", casts);
        var lockNode = new Piece(this);
        lockNode.Box(new Vector3(0, 1.25f, 0.13f), new Vector3(0.75f, 0.09f, 0.05f), Iron);
        lockNode.Box(new Vector3(0, 1.12f, 0.16f), new Vector3(0.14f, 0.18f, 0.08f), Iron);
        door.Lock = Made(lockNode, name + "Lock", false);
        root.AddChild(door.Lock);
        return door;
    }

    /// <summary>One leaf: hinged at <paramref name="hinge"/>, its bars running toward the middle (<paramref name="toward"/>).</summary>
    private Node3D Leaf(Node3D root, float hinge, int toward, string name, bool casts)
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
        var bars = Made(p, name + "Bars", casts);
        pivot.AddChild(bars);
        return pivot;
    }
}
