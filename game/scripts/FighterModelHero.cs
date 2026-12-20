using System;
using System.Collections.Generic;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The hero drawn from his ink sheets (Chan, 2026-12-21: bring back the face, muscles, scars, bagua, wraps and the torn robe's
/// separate pieces, every mark a deliberate line or flat shape). scripts/hero_sheets.py draws the sheets; ink_hero.gdshader
/// looks each spot of him up in them by where it sits in his rest pose, which is marked on his meshes here. Three trials for
/// Chan to pick from (<see cref="HeroLook"/>); until then the game keeps phase 4's look. The enemies never use any of this.
/// </summary>
public partial class FighterModel
{
    /// <summary>The hero's looks on trial: phase 4's (one cut-off on the painting), and three from his ink sheets.</summary>
    public enum HeroLook
    {
        /// <summary>Phase 4's, the game's until Chan picks.</summary>
        Phase4,
        /// <summary>Variant A: lines only, each robe piece one flat tone.</summary>
        Lines,
        /// <summary>Variant B: A, with a few small flat shade shapes on the cloth.</summary>
        Shades,
        /// <summary>Variant C: B, with the robe's old painted strokes brought down to four flat tones.</summary>
        Painted,
    }

    /// <summary>The look hero models are drawn in from now on (and <see cref="FigureLines"/>); "--hero-look a|b|c", or the hand studio's buttons.</summary>
    public static HeroLook HeroDrawn { get; set; } = HeroLook.Phase4;

    /// <summary>a, b or c, as the command line and the hand studio's script name the variants; anything else is phase 4's look.</summary>
    public static HeroLook DrawnOf(string name) => name.ToLowerInvariant() switch
    {
        "a" => HeroLook.Lines,
        "b" => HeroLook.Shades,
        "c" => HeroLook.Painted,
        _ => HeroLook.Phase4,
    };

    private const string HeroShaderPath = "res://art/shaders/ink_hero.gdshader", SheetFolder = "res://art/characters/zhizhu/ink/";

    // The rest pose rides on the meshes in two custom channels of four floats: the spot and its piece, the way it faces.
    private const Mesh.ArrayFormat RestFormat =
        (Mesh.ArrayFormat)(((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift)
        | ((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift));
    private const Mesh.ArrayFormat CustomFormats =
        (Mesh.ArrayFormat)(((long)Mesh.ArrayFormat.FormatCustomMask << (int)Mesh.ArrayFormat.FormatCustom0Shift)
        | ((long)Mesh.ArrayFormat.FormatCustomMask << (int)Mesh.ArrayFormat.FormatCustom1Shift));

    // Every surface, with its two materials: the painting's ink, and the hero's from his sheets.
    private readonly List<(MeshInstance3D mesh, int surface, ShaderMaterial ink, ShaderMaterial? drawn)> _dress = new();

    /// <summary>Puts every surface in the look <see cref="HeroDrawn"/> asks for now (the shaded look always uses the painting).</summary>
    public void PutOnLook()
    {
        foreach (var (mesh, surface, ink, drawn) in _dress)
        {
            bool sheets = drawn != null && !_shaded && HeroDrawn != HeroLook.Phase4;
            mesh.SetSurfaceOverrideMaterial(surface, sheets ? drawn : ink);
            if (!sheets) continue;
            drawn!.SetShaderParameter("shades", HeroDrawn != HeroLook.Lines);
            drawn.SetShaderParameter("painted", HeroDrawn == HeroLook.Painted);
        }
    }

    // The pieces a vertex can belong to, by its main bone: each is told from the next by a line (ink_figures.gdshader).
    private static int PieceOf(string bone)
    {
        // The robe's panels hang on Strip3 to Strip11 (1 to 9), the sash's tails on Strip0 to Strip2 (1 to 3).
        int strip = bone.IndexOf("Strip", StringComparison.Ordinal);
        if (strip >= 0 && int.TryParse(bone[(strip + 5)..].Split('_')[0], out int n)) return n >= 3 ? n - 2 : n + 1;
        // Fingers: no two neighbours the same.
        if (bone.Contains("HandIndex") || bone.Contains("HandRing")) return 1;
        if (bone.Contains("HandMiddle") || bone.Contains("HandPinky")) return 2;
        return bone.Contains("HandThumb") ? 3 : 0;
    }

    /// <summary>Marks on each point of a mesh where it sits in the rest pose, which piece it is of, and which way it faces there.</summary>
    private void MarkRest(MeshInstance3D m)
    {
        if (m.Mesh is not ArrayMesh source || source.GetBlendShapeCount() > 0 || m.Skin is not { } skin) return;
        var pieces = new int[skin.GetBindCount()];
        for (int k = 0; k < pieces.Length; k++)
        {
            int bone = skin.GetBindBone(k);
            pieces[k] = PieceOf(bone >= 0 ? Skeleton.GetBoneName(bone) : skin.GetBindName(k).ToString());
        }
        var mesh = new ArrayMesh { ResourceName = source.ResourceName };
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            var arrays = source.SurfaceGetArrays(s);
            var at = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
            var facing = (Vector3[])arrays[(int)Mesh.ArrayType.Normal];
            var bones = (int[])arrays[(int)Mesh.ArrayType.Bones];
            var weights = (float[])arrays[(int)Mesh.ArrayType.Weights];
            int each = bones.Length / at.Length;
            // A robe panel or a tail is one joined piece of cloth, its top row held by the hips: all of it takes its strip's number.
            var one = IsMainMesh(m) ? null : Joined((int[])arrays[(int)Mesh.ArrayType.Index], at);
            var pieceOf = new int[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                int most = i * each;
                for (int k = 1; k < each; k++)
                    if (weights[i * each + k] > weights[most]) most = i * each + k;
                int own = pieces[bones[most]];
                if (one == null) pieceOf[i] = own;
                else if (own > 0) pieceOf[one[i]] = own;
            }
            var rest = new float[at.Length * 4];
            var way = new float[at.Length * 4];
            for (int i = 0; i < at.Length; i++)
            {
                (rest[i * 4], rest[i * 4 + 1], rest[i * 4 + 2], rest[i * 4 + 3]) = (at[i].X, at[i].Y, at[i].Z, pieceOf[one?[i] ?? i]);
                (way[i * 4], way[i * 4 + 1], way[i * 4 + 2]) = (facing[i].X, facing[i].Y, facing[i].Z);
            }
            arrays[(int)Mesh.ArrayType.Custom0] = rest;
            arrays[(int)Mesh.ArrayType.Custom1] = way;
            mesh.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s), arrays, null, null,
                source.SurfaceGetFormat(s) & Mesh.ArrayFormat.FlagUse8BoneWeights | RestFormat);
            mesh.SurfaceSetMaterial(s, source.SurfaceGetMaterial(s));
        }
        m.Mesh = mesh;
    }

    /// <summary>For each point, the first point of the piece of surface it is joined to (through triangles; points in one spot count as one).</summary>
    private static int[] Joined(int[] triangles, Vector3[] at)
    {
        var first = new int[at.Length];
        var spots = new Dictionary<Vector3, int>();
        for (int i = 0; i < at.Length; i++)
            if (!spots.TryAdd(at[i], i)) first[i] = spots[at[i]];
            else first[i] = i;
        int Root(int i)
        {
            while (first[i] != i) i = first[i] = first[first[i]];
            return i;
        }
        for (int t = 0; t < triangles.Length; t += 3)
            for (int k = 1; k < 3; k++)
            {
                int a = Root(triangles[t]), b = Root(triangles[t + k]);
                first[Math.Max(a, b)] = Math.Min(a, b);
            }
        for (int i = 0; i < first.Length; i++) first[i] = Root(i);
        return first;
    }

    /// <summary>Makes the materials that draw him from his ink sheets, beside the painting's.</summary>
    private void DrawFromSheets(Brand.FigureInk look)
    {
        var shader = GD.Load<Shader>(HeroShaderPath);
        var made = new Dictionary<RobePart, ShaderMaterial>();
        var tones = new Color[Brand.HeroRobePanels.Length];
        for (int i = 0; i < tones.Length; i++)
            tones[i] = Brand.HeroRobePanels[i] switch
            {
                Brand.FlatTone.Ink => Brand.Ink.Paper,
                Brand.FlatTone.RobeGrey => look.Robe!.Value,
                Brand.FlatTone.PaleGrey => Brand.HeroPaleGrey,
                _ => Brand.Paper.Paper,
            };
        for (int i = 0; i < _dress.Count; i++)
        {
            var (mesh, surface, ink, _) = _dress[i];
            var part = IsMainMesh(mesh) ? RobePart.Trousers : mesh.Name.ToString().Contains("strips") ? RobePart.SashTails : RobePart.All;
            if (!made.TryGetValue(part, out var mat))
            {
                made[part] = mat = new ShaderMaterial { Shader = shader };
                mat.SetShaderParameter("figure", _figure);
                mat.SetShaderParameter("paper", Brand.Paper.Paper);
                mat.SetShaderParameter("ink", Brand.Ink.Paper);
                mat.SetShaderParameter("robe", look.Robe!.Value);
                mat.SetShaderParameter("pale", Brand.HeroPaleGrey);
                mat.SetShaderParameter("part", part == RobePart.All ? 1 : part == RobePart.SashTails ? 2 : 0);
                mat.SetShaderParameter("panel_tones", tones);
                foreach (var sheet in new[] { "front", "back", "side", "head", "robe" })
                    mat.SetShaderParameter(sheet + "_sheet", GD.Load<Texture2D>(SheetFolder + sheet + ".png"));
                mat.SetShaderParameter("robe_painted", GD.Load<Texture2D>(SheetFolder + "robe_painted.png"));
            }
            _dress[i] = (mesh, surface, ink, mat);
        }
    }
}
