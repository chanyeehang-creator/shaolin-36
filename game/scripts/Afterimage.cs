using System.Collections.Generic;
using Godot;
using Shaolin36.Core.Looks;

namespace Shaolin36.Game;

/// <summary>
/// The hero's outline left where they stood as a strike passed through them (Chan's ink brief, V5): one contour and nothing inside it, for as
/// long as the just dodge's slow motion. The model's own meshes, held in the pose of that moment by a skeleton of their own; made
/// once and hidden until needed. Look only.
/// </summary>
public partial class Afterimage : Node3D
{
    private const int WarmFrames = 3;
    // It stands whole for this much of its life, then breaks up.
    private const float WholeFor = 0.45f;

    private readonly ShaderMaterial _body, _line;
    private readonly List<(MeshInstance3D of, MeshInstance3D copy, Rid bones)> _parts = new();
    private float _age, _life;
    private bool _alive;
    private int _warm = WarmFrames;

    public Afterimage()
    {
        Name = "Afterimage";
        _body = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_afterimage_body.gdshader"), RenderPriority = InkPage.AfterimageOrder };
        _line = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_afterimage.gdshader"), RenderPriority = InkPage.AfterimageOrder + 1 };
        _line.SetShaderParameter("ink", Brand.Ink.Paper);
        _line.SetShaderParameter("design_height", (float)Brand.DesignHeight);
        _line.SetShaderParameter("swell", Brand.ContourSwell);
        _body.NextPass = _line;
        TopLevel = true;
    }

    public bool Alive => _alive;

    /// <summary>Makes the copies of <paramref name="model"/>'s meshes (both in the tree).</summary>
    public void Copy(FighterModel model)
    {
        foreach (var of in model.Meshes)
        {
            if (of.GetSkinReference() is not { } skin) continue;
            int count = RenderingServer.SkeletonGetBoneCount(skin.GetSkeleton());
            var bones = RenderingServer.SkeletonCreate();
            RenderingServer.SkeletonAllocateData(bones, count);
            var copy = new MeshInstance3D
            {
                Mesh = of.Mesh, MaterialOverride = _body, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-50, -50, -50), new Vector3(100, 100, 100)),
            };
            AddChild(copy);
            RenderingServer.InstanceAttachSkeleton(copy.GetInstance(), bones);
            _parts.Add((of, copy, bones));
        }
    }

    public void Clear() => _alive = false;

    /// <summary>The strike passes through now: the model as it stands. <paramref name="row"/>: the contour's width (% of the brand's) and life.</summary>
    public void Begin(InkRow row)
    {
        foreach (var (of, copy, bones) in _parts)
        {
            if (of.GetSkinReference() is not { } skin) continue;
            var now = skin.GetSkeleton();
            for (int b = RenderingServer.SkeletonGetBoneCount(bones) - 1; b >= 0; b--)
                RenderingServer.SkeletonBoneSetTransform(bones, b, RenderingServer.SkeletonBoneGetTransform(now, b));
            copy.GlobalTransform = of.GlobalTransform;
        }
        _line.SetShaderParameter("width_px", Brand.StrokeFigure.Px * row.SizePct / 100f);
        _age = 0;
        _life = row.LifeFrames;
        _alive = _parts.Count > 0;
    }

    /// <summary>The fight's screen time goes on (0 in hit-stop).</summary>
    public void Advance(float frames)
    {
        if (!_alive) return;
        _age += frames;
        if (_age >= _life) _alive = false;
    }

    /// <summary>Once a drawn frame.</summary>
    public void Frame()
    {
        Visible = _alive || _warm > 0;   // (the first frames draw it empty, to build its shaders while loading)
        if (_warm > 0) _warm--;
        _line.SetShaderParameter("worn", _alive ? Mathf.Clamp((_age / _life - WholeFor) / (1 - WholeFor), 0f, 1f) : 1f);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete) return;
        foreach (var (_, _, bones) in _parts) RenderingServer.FreeRid(bones);
        _parts.Clear();
    }
}
