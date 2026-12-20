using System;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// A fighter's shadow (docs/visual-update-plan.md, phases 1 and 4; 01-world.md: "a solid ink pool under the feet with a ragged
/// brush edge"): a hard-edged ink pool on the floor under whatever of the body is nearest it, its ends broken into bristles. Standing, that is the two feet; on one leg, the standing foot;
/// knocked down, the whole body. It shrinks as the fighter rises, so a jump's height can be read. It takes no light and no
/// shadow map. Look only.
/// </summary>
public partial class FootShadow : MeshInstance3D
{
    // Just above the floor (and a door's pad), so it never flickers against them.
    private const float AboveFloor = 0.012f;
    // Parts of the body up to this far above its lowest part count toward the pool, less and less (metres).
    private const float NearFloor = 0.45f;

    private static Shader? _shader;

    /// <param name="brushLoad">Which brush load: another number, another edge.</param>
    public FootShadow(int brushLoad)
    {
        Name = "FootShadow";
        _shader ??= GD.Load<Shader>("res://art/shaders/ink_shadow.gdshader");
        var ink = new ShaderMaterial { Shader = _shader, RenderPriority = InkPage.ShadowOrder };
        ink.SetShaderParameter("ink", Brand.Ink.Paper);
        ink.SetShaderParameter("ragged", Brand.ShadowRagged);
        ink.SetShaderParameter("wobble", Brand.ShadowWobble);
        ink.SetShaderParameter("bristles", Brand.ShadowBristles);
        ink.SetShaderParameter("seed", (float)brushLoad);
        Mesh = new PlaneMesh { Size = new Vector2(2, 2) };   // the oval's half sizes are the node's scale
        MaterialOverride = ink;
        CastShadow = ShadowCastingSetting.Off;
    }

    /// <summary>
    /// Lays the pool under <paramref name="body"/>'s points (feet, knees, hips, hands, head, in the world), for a body
    /// <paramref name="size"/> times the usual.
    /// </summary>
    public void Under(ReadOnlySpan<Vector3> body, float size)
    {
        float lowest = float.MaxValue;
        foreach (var p in body) lowest = Mathf.Min(lowest, p.Y);
        // The middle of what is near the floor, and how far it spreads each way.
        float sum = 0, x = 0, z = 0;
        foreach (var p in body)
        {
            float w = Weight(p.Y - lowest, size);
            sum += w;
            x += w * p.X;
            z += w * p.Z;
        }
        x /= sum;
        z /= sum;
        float xx = 0, zz = 0, xz = 0;
        foreach (var p in body)
        {
            float w = Weight(p.Y - lowest, size) / sum;
            xx += w * (p.X - x) * (p.X - x);
            zz += w * (p.Z - z) * (p.Z - z);
            xz += w * (p.X - x) * (p.Z - z);
        }
        // The spread's long and short ways (the 2 x 2 covariance's axes).
        float mean = (xx + zz) / 2, half = Mathf.Sqrt((xx - zz) * (xx - zz) / 4 + xz * xz);
        float turn = 0.5f * Mathf.Atan2(2 * xz, xx - zz);
        float rise = Mathf.Clamp(Mathf.Max(lowest, 0) / Brand.ShadowRiseM, 0, 1);
        float shrink = Mathf.Lerp(1, Brand.ShadowSmallest, rise);
        float around = Brand.ShadowPastFeetM * size;
        float along = (around + Mathf.Sqrt(mean + half)) * shrink;
        float across = (around + Mathf.Sqrt(Mathf.Max(mean - half, 0))) * shrink;
        Transform = new Transform3D(new Basis(Vector3.Up, -turn).ScaledLocal(new Vector3(along, 1, across)), new Vector3(x, AboveFloor, z));
    }

    private static float Weight(float above, float size)
    {
        float near = Mathf.Clamp(1 - above / (NearFloor * size), 0, 1);
        return near * near;
    }
}
