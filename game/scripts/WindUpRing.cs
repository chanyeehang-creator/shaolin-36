using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Poses;

namespace Shaolin36.Game;

/// <summary>
/// A fighter's wind-up ring (docs/visual-update-plan.md, phase 3; the brand's 03-combat-ink.md): while they wind up an attack a
/// ring draws itself on the floor round their feet, from the point facing the opponent, and closes on the frame the strike
/// comes out, so it is a clock for the parry and the clash as well as a warning. It runs clockwise seen from above: up close your
/// own body hides the start of your opponent's ring, never its end (the other way round it looked closed a third too early). Its weight is the strike's weight; pure energy
/// is two azurite rings, a grab a cinnabar one with a flashing centre, and a strike hits can't stop carries a gamboge ring
/// inside. Interrupted, it breaks into dry-brush gaps. The only wind-up signal: no body is tinted. Look only: what is winding up
/// and how far is the core's (<see cref="WindUpCues"/>).
/// </summary>
public partial class WindUpRing : MeshInstance3D
{
    // Just above the floor and a door's pad, under the foot shadow (metres).
    private const float AboveFloor = 0.009f;

    /// <summary>The ring weights as the guide writes them (1, 2 and 12 px) instead of Brand.cs's: for the pictures that compare the two (Q9).</summary>
    public static bool AsWritten { get; set; }

    private enum Phase { Gone, Drawing, Closed, Breaking }

    private static Shader? _shader;
    private readonly ShaderMaterial _pen;
    private Phase _phase = Phase.Gone;
    private Technique? _technique;
    private int _frame;
    private long _since;

    /// <summary>How far the ring is broken up now, 0 (whole or gone) to 1 (for FightShots).</summary>
    public float Broken { get; private set; }

    public WindUpRing()
    {
        Name = "WindUpRing";
        _shader ??= GD.Load<Shader>("res://art/shaders/ink_ring.gdshader");
        // Over the room's lines, under the foot shadow and the fighters' own lines.
        _pen = new ShaderMaterial { Shader = _shader, RenderPriority = InkPage.RingOrder };
        _pen.SetShaderParameter("ink", Brand.Ink.Paper);
        _pen.SetShaderParameter("design_height", (float)Brand.DesignHeight);
        _pen.SetShaderParameter("radius", Brand.RingRadiusM);
        _pen.SetShaderParameter("half_width", Brand.RingRadiusM * QuadShare);
        _pen.SetShaderParameter("tick_px", Brand.StrokeLine.Px);
        _pen.SetShaderParameter("tick_reach_px", Brand.Space2.Px);
        Mesh = new PlaneMesh { Size = Vector2.One * (2 * Brand.RingRadiusM * QuadShare) };
        MaterialOverride = _pen;
        CastShadow = ShadowCastingSetting.Off;
        Visible = false;
        AddToGroup(Brand.SignalGroup);
    }

    // The quad reaches past the ring, for the line's outer half and the tick.
    private const float QuadShare = 1.25f;

    /// <summary>
    /// This tick's ring for <paramref name="f"/>, standing at <paramref name="feet"/> turned to <paramref name="yaw"/>, a body
    /// <paramref name="size"/> times the usual. <paramref name="tick"/>: the duel's (it stands still in hit-stop, and so does the ring).
    /// </summary>
    public void Follow(Fighter f, Vector3 feet, float yaw, float size, long tick)
    {
        var cue = WindUpCues.Of(f);
        if (cue != WindUpCue.None)
        {
            _technique = f.Technique;
            _frame = f.MoveFrame;
            Set(Phase.Drawing, tick);
            Ink(cue, f.HasArmor, tick);
            _pen.SetShaderParameter("drawn", WindUpCues.Progress(f) / 1000f);
        }
        else if (_phase == Phase.Drawing)
        {
            // Out came the strike: the ring stands closed on its first frame. Anything else cut the wind-up short.
            bool struck = f.State == FighterState.Active && f.Technique == _technique && f.MoveFrame >= _frame;
            Set(struck ? Phase.Closed : Phase.Breaking, tick);
            if (struck) _pen.SetShaderParameter("drawn", 1f);
        }
        else if (_phase == Phase.Closed && tick > _since) Set(Phase.Gone, tick);

        Broken = 0;
        if (_phase == Phase.Breaking)
        {
            Broken = (tick - _since + 1) / (float)Brand.RingBreakFrames;
            if (Broken > 1) Set(Phase.Gone, tick);
            _pen.SetShaderParameter("broken", Broken);
        }
        else _pen.SetShaderParameter("broken", 0f);
        // A broken ring stays where it broke.
        if (_phase == Phase.Drawing || _phase == Phase.Closed)
            Transform = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(new Vector3(size, 1, size)), new Vector3(feet.X, AboveFloor, feet.Z));
    }

    /// <summary>No ring (a new fight, or nobody there).</summary>
    public void Clear()
    {
        _phase = Phase.Gone;
        _technique = null;
        Visible = false;
    }

    private void Set(Phase phase, long tick)
    {
        if (phase == _phase) return;
        _phase = phase;
        _since = tick;
        Visible = phase != Phase.Gone;   // (only on a change, so the frame check can hide it)
    }

    /// <summary>The cue's ring: colour, weight, and what is inside it.</summary>
    private void Ink(WindUpCue cue, bool armoured, long tick)
    {
        var light = AsWritten ? Brand.StrokeHair : Brand.RingLight;
        var medium = AsWritten ? Brand.StrokeLine : Brand.RingMedium;
        var heavy = AsWritten ? Brand.StrokeBrush : Brand.RingHeavy;
        var (colour, weight) = cue switch
        {
            WindUpCue.Light => (Brand.Ink, light),
            WindUpCue.Medium => (Brand.Ink, medium),
            WindUpCue.Energy => (Brand.Azurite, medium),
            WindUpCue.Grab => (Brand.Cinnabar, heavy),
            _ => (Brand.Ink, heavy),
        };
        bool energy = cue == WindUpCue.Energy;
        _pen.SetShaderParameter("colour", colour.Paper);
        _pen.SetShaderParameter("ring_px", weight.Px);
        _pen.SetShaderParameter("brush", weight.Px >= Brand.StrokeBrush.Px);
        _pen.SetShaderParameter("inner", energy ? Brand.RingEnergyInner : armoured ? Brand.RingArmourInner : 0f);
        _pen.SetShaderParameter("inner_whole", !energy);
        _pen.SetShaderParameter("inner_colour", (energy ? Brand.Azurite : Brand.Gamboge).Paper);
        _pen.SetShaderParameter("inner_px", energy ? weight.Px : Brand.StrokeContour.Px);
        bool flash = WindUpCues.Flashes(cue) && tick / Brand.GrabFlashTicks % 2 == 0;
        _pen.SetShaderParameter("centre", flash ? Brand.RingGrabCentre : 0f);
    }
}
