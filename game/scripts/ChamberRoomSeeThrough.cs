using System.Collections.Generic;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// Big things that turn half see-through instead of vanishing (Chan, 2026-12-23: the Buddha was gone as soon as the camera passed
/// its plinth's front, seen or not, and stayed gone until it was all the way back). One gives way only while it stands between
/// the camera and a fighter, or the camera is in it: it thins to <see cref="SeenThrough"/>, the fight showing through, and fills in
/// again once the view is clear. Solid, it is painted as the rest of the room; thinning, by the same paint with an even veil, laid over
/// the finished room but never over the fighters, who stay as clear as ever.
/// </summary>
public partial class ChamberRoom
{
    /// <summary>How solid a big thing stays while the fight is seen through it (0 gone, 1 solid).</summary>
    internal static float SeenThrough = 0.5f;
    private const float ThinSeconds = 0.2f, FillSeconds = 0.6f;
    // Metres round it that count as in the way; more to leave than to come, so it can't flicker at the edge.
    private const float InTheWay = 0.3f, ClearOfIt = 0.6f;

    private sealed class BigThing
    {
        public readonly List<MeshInstance3D> Meshes = new();
        public Aabb Box;
        public ShaderMaterial Veil = null!;
        public bool Way;
        public float Solid = 1;
    }

    private readonly List<BigThing> _bigThings = new();
    private static Shader? _veilShader;

    /// <summary>These pieces, together, are one big thing.</summary>
    private void SeeThrough(params MeshInstance3D[] pieces)
    {
        // The room's own paint, see-through and unlit (its colour is the whole of it; cheaper), with nothing discarded, so the chip
        // can skip a hidden face before painting it: each pixel takes the veil once, however many faces lie behind one another there.
        _veilShader ??= new Shader
        {
            Code = _roomShader!.Code
                .Replace("render_mode specular_disabled,", "render_mode unshaded, depth_draw_never, specular_disabled,")
                .Replace("void fragment() {", "stencil_mode read, write, compare_not_equal, 1;\nuniform float solid = 1.0;\n"
                    + "uniform sampler2D normal_tex : hint_normal_roughness_texture, filter_nearest, repeat_disable;\n\nvoid fragment() {\n"
                    + "\t// (a fighter's pixels, numbered from 101 in the roughness as ink_figures.gdshader has them, stay clear)\n"
                    + "\tif (texture(normal_tex, SCREEN_UV).a * 127.0 > 100.5) ALPHA = 0.0;\n\telse ALPHA = solid;"),
        };
        var big = new BigThing { Veil = (ShaderMaterial)_ink.Duplicate(), Box = pieces[0].GetAabb() };
        big.Veil.Shader = _veilShader;
        big.Veil.RenderPriority = InkPage.VeilOrder;
        foreach (var p in pieces)
        {
            big.Meshes.Add(p);
            big.Box = big.Box.Merge(p.GetAabb());
        }
        _bigThings.Add(big);
    }

    private void SeeThroughStep(Vector3 camera, Vector3[] targets, float delta)
    {
        foreach (var big in _bigThings)
        {
            var box = big.Box.Grow(big.Way ? ClearOfIt : InTheWay);
            big.Way = box.HasPoint(camera);
            foreach (var t in targets) big.Way |= Crosses(box, camera, t);
            float to = big.Way ? SeenThrough : 1;
            float solid = Mathf.MoveToward(big.Solid, to, delta * (1 - SeenThrough) / (big.Way ? ThinSeconds : FillSeconds));
            if (solid == big.Solid) continue;
            big.Solid = solid;
            big.Veil.SetShaderParameter("solid", solid);
            PaintBig(big);
        }
    }

    /// <summary>Solid: the room's paint (and its lines). Thinning: the veil.</summary>
    private void PaintBig(BigThing big)
    {
        foreach (var m in big.Meshes)
        {
            m.Visible = big.Solid > 0;
            m.MaterialOverride = big.Solid < 1 ? big.Veil : _inked ? _ink : _blocks;
        }
    }

    /// <summary>How solid the first big thing is now (for its check).</summary>
    internal float ShotSolid => _bigThings.Count > 0 ? _bigThings[0].Solid : 1;
}
