using System;
using Godot;
using Shaolin36.Core.Looks;

namespace Shaolin36.Game;

/// <summary>
/// The ink a strike throws on the page (Chan's ink brief, 2026-12-23; docs/visual-update/ink-v0/plan.md): a burst where the blow lands and
/// droplets along it, cut from Chan's sheets (scripts/ink_atlas.py). One fixed pool, made with the fight and drawn in one call by
/// ink_mark.gdshader; nothing is made or freed during a fight, and with no mark alive nothing is drawn. Its time is the fight's
/// screen time (<see cref="Advance"/>): held in hit-stop, slow in slow motion. Look only.
/// </summary>
public partial class InkMarks : MultiMeshInstance3D
{
    private const int Bursts = 8, Drops = 96;
    private const int MaxCells = 64;   // the shader's CELLS
    private const int MeshSplits = 6;  // so the backdrop can fold where the wall meets the floor
    private const int WarmFrames = 3;
    // In front of the fighters a burst stands this much nearer the camera than the contact point, clear of the body.
    private const float DotM = 0.020f;      // a spray's dot: about five pixels in radius from the fight camera
    private const float InFrontM = 0.3f;
    // How many of a hit's droplets fly in front of the fighters when its burst is behind them: never upward, so never over a head.
    private const int FrontDrops = 3;

    private readonly ShaderMaterial _ink;
    private readonly int[] _dropCells = InkAtlas.Shape("drop");
    // The same sheet's round and oval blots, without the ones with a tail: a blow that didn't go in throws dots, not water (Chan).
    private readonly int[] _dotCells = Array.FindAll(InkAtlas.Shape("drop"), c => InkAtlas.Cells[c].Size.Y < 1.2f * InkAtlas.Cells[c].Size.X);
    private int _nextBurst, _nextDrop, _warm = WarmFrames;
    private float _clock, _until = -1;

    /// <summary>The burst behind both fighters (true: Chan's choice for now), or in front of the one who was struck.</summary>
    public bool Behind { get; set; } = true;

    public InkMarks()
    {
        Name = "InkMarks";
        _ink = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_mark.gdshader") };
        _ink.SetShaderParameter("atlas", InkAtlas.Texture);
        _ink.SetShaderParameter("pigments", new[] { Brand.Ink.Paper, Brand.Gamboge.Paper, Brand.Azurite.Paper });
        ReadCells();
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            CustomAabb = new Aabb(new Vector3(-50, -5, -50), new Vector3(100, 30, 100)),
        };
        // (a flat square facing us, split so it can fold)
        Multimesh.Mesh = new PlaneMesh { Size = new Vector2(2, 2), Orientation = PlaneMesh.OrientationEnum.Z, SubdivideWidth = MeshSplits - 1, SubdivideDepth = MeshSplits - 1 };
        Multimesh.InstanceCount = Bursts + Drops;
        MaterialOverride = _ink;
        CastShadow = ShadowCastingSetting.Off;
        Clear();
    }

    private void ReadCells()
    {
        var cells = InkAtlas.Cells;
        if (cells.Count > MaxCells) GD.PushError($"{InkAtlas.CellsPath}: {cells.Count} marks, the shader holds {MaxCells}");
        var rects = new Vector4[MaxCells];
        var sizes = new Vector4[MaxCells];
        for (int i = 0; i < Math.Min(cells.Count, MaxCells); i++) (rects[i], sizes[i]) = (cells[i].Rect, cells[i].Size);
        _ink.SetShaderParameter("cell_rect", rects);
        _ink.SetShaderParameter("cell_size", sizes);
    }

    /// <summary>A new fight: no mark is left.</summary>
    public void Clear()
    {
        _clock = 0;
        _until = -1;
        _nextBurst = _nextDrop = 0;
        var none = new Transform3D(new Basis(Vector3.Right, Vector3.Zero, Vector3.Zero), Vector3.Zero);
        for (int i = 0; i < Bursts + Drops; i++) Multimesh.SetInstanceTransform(i, none);
        _ink.SetShaderParameter("clock", 0f);
    }

    /// <summary>The fight's screen time goes on by <paramref name="frames"/> (0 in hit-stop, a part of one in slow motion).</summary>
    public void Advance(float frames)
    {
        if (_until < 0) return;   // nothing alive: the clock may stand
        _clock += frames;
        // The clock only ever goes on (until Clear): set back, it would bring the finished marks still in the pool to life again.
        if (_clock >= _until) _until = -1;
    }

    /// <summary>Once a drawn frame, the camera placed: how far from it the farther fighter's back is.</summary>
    public void Frame(float behindM)
    {
        bool alive = _until >= 0;
        // The first frames draw the empty pool, so its shader is built while loading and not on the first hit.
        Visible = alive || _warm > 0;
        if (_warm > 0) _warm--;
        if (!alive) return;
        _ink.SetShaderParameter("clock", _clock);
        _ink.SetShaderParameter("behind_m", behindM);
    }

    /// <summary>
    /// Throws a strike's mark on the page: <paramref name="row"/>'s burst at <paramref name="at"/> and its droplets along
    /// <paramref name="blow"/>. The same <paramref name="seed"/> always draws the same mark.
    /// </summary>
    public void Throw(InkRow row, float sparkM, Vector3 at, Vector3 blow, uint seed, Vector3 camera)
    {
        bool glanced = row.Shape == InkSheet.DropsOnly;
        var cells = glanced ? _dotCells : InkAtlas.Shape(row.Shape);
        if (cells.Length == 0) return;
        var dice = new Dice(seed);
        blow = blow.LengthSquared() > 1e-6f ? blow.Normalized() : Vector3.Right;
        float radius = sparkM * row.SizePct / 100f;
        int pigment = row.Accent == "gamboge" ? 1 : row.Accent == "azurite" ? 2 : 0;

        var front = at + (camera - at).Normalized() * InFrontM;
        if (!glanced)
        {
            Put(_nextBurst, Behind ? at : front, blow, radius, cells[dice.Next(cells.Length)], row.LifeFrames, Behind, dice.Next(2) == 1, drop: false, 0);
            _nextBurst = (_nextBurst + 1) % Bursts;
        }

        if (glanced)
        {
            Spray(row, radius, at, front, ref dice, pigment);
            return;
        }
        var side = blow.Cross(Vector3.Up);
        side = side.LengthSquared() > 1e-6f ? side.Normalized() : Vector3.Right;
        var up = side.Cross(blow);
        for (int i = 0; i < row.Drops && _dropCells.Length > 0; i++)
        {
            // A cone of about 120 degrees round the blow, thicker in the middle.
            float lean = Mathf.DegToRad(60) * Mathf.Sqrt(dice.Share()), turn = Mathf.Tau * dice.Share();
            bool ahead = !Behind || i < Math.Min(FrontDrops, row.Drops / 3);
            var away = side * Mathf.Cos(turn) + up * Mathf.Sin(turn);
            if (ahead && Behind) away.Y = -Mathf.Abs(away.Y) - 0.3f;
            var fly = (blow * Mathf.Cos(lean) + away.Normalized() * Mathf.Sin(lean)).Normalized();
            // Already on their way on the frozen frame: that frame is the picture.
            var from = (ahead ? front : at) + fly * radius * (0.9f + 1.5f * dice.Share());
            float speed = radius * (0.10f + 0.16f * dice.Share());
            float size = radius * (0.05f + 0.09f * dice.Share() * dice.Share());
            Put(Bursts + _nextDrop, from, fly * speed, size, _dropCells[dice.Next(_dropCells.Length)], row.LifeFrames * (0.7f + 0.3f * dice.Share()),
                !ahead, false, drop: true, i % 2 == 0 ? pigment : 0);
            _nextDrop = (_nextDrop + 1) % Drops;
        }
        _until = Mathf.Max(_until, _clock + row.LifeFrames);
    }

    /// <summary>
    /// A blow that didn't go in: small dots of ink off the contact point every way, as sparks fly, gone within <paramref name="reach"/>
    /// (metres). Two in three fly in front of the fighters, never upward (never over a head); the rest behind them.
    /// </summary>
    private void Spray(InkRow row, float reach, Vector3 at, Vector3 front, ref Dice dice, int pigment)
    {
        for (int i = 0; i < row.Drops; i++)
        {
            bool ahead = !Behind || i % 3 != 0;
            float turn = Mathf.Tau * dice.Share(), rise = 2 * dice.Share() - 1;
            if (ahead && Behind) rise = -Mathf.Abs(rise);
            float flat = Mathf.Sqrt(1 - rise * rise);
            var fly = new Vector3(Mathf.Cos(turn) * flat, rise, Mathf.Sin(turn) * flat);
            float speed = reach * (0.06f + 0.10f * dice.Share());
            float size = DotM * (0.6f + 0.8f * dice.Share());   // (the same small dots however far they fly)
            Put(Bursts + _nextDrop, (ahead ? front : at) + fly * reach * (0.3f + 0.6f * dice.Share()), fly * speed, size, _dotCells[dice.Next(_dotCells.Length)],
                row.LifeFrames * (0.6f + 0.4f * dice.Share()), !ahead, false, drop: true, i % 2 == 0 ? pigment : 0);
            _nextDrop = (_nextDrop + 1) % Drops;
        }
        _until = Mathf.Max(_until, _clock + row.LifeFrames);
    }

    private void Put(int slot, Vector3 at, Vector3 thrown, float radius, int cell, float life, bool behind, bool mirrored, bool drop, int pigment)
    {
        Multimesh.SetInstanceTransform(slot, new Transform3D(new Basis(thrown, new Vector3(radius, cell, _clock), new Vector3(life, (behind ? 1 : 0) + (drop ? 2 : 0), (mirrored ? 1 : 0) + 2 * pigment)), at));
    }

    /// <summary>A mark's own small dice, from its seed: never the game's (the sounds use those).</summary>
    private struct Dice
    {
        private uint _state;

        public Dice(uint seed) => _state = seed * 2654435769u ^ 0x5bd1e995u | 1u;

        private uint Roll()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }

        public int Next(int below) => (int)(Roll() >> 8) % below;
        public float Share() => (Roll() >> 8) / (float)(1 << 24);
    }
}
