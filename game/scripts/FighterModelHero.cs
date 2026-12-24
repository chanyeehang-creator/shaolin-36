using System;
using System.Collections.Generic;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The fighters drawn from ink sheets. The hero first (Chan, 2026-12-21: bring back the face, muscles, scars, bagua, wraps and the torn robe's
/// separate pieces, every mark a deliberate line or flat shape; of three trials Chan picked the robe in its old painted strokes,
/// brought down to four flat tones). scripts/hero_sheets.py draws the sheets; ink_hero.gdshader looks each spot of him up in
/// them by where it sits in his rest pose, which is marked on his meshes here. Then the enemies the same way
/// (scripts/enemy_sheets.py, ink_foe.gdshaderinc), in paper and ink; the hero's greys only where a sheet has them (shaved hair, the skillful enemy's robe).
/// </summary>
public partial class FighterModel
{
    private const string HeroShaderPath = "res://art/shaders/ink_hero.gdshader", FoeShaderPath = "res://art/shaders/ink_foe.gdshader",
        FoeClothShaderPath = "res://art/shaders/ink_foe_cloth.gdshader";
    private static readonly string[] Sheets = { "front", "back", "side", "head" };

    // The rest pose rides on the meshes in two custom channels of four floats: the spot and its piece, the way it faces.
    private const Mesh.ArrayFormat RestFormat =
        (Mesh.ArrayFormat)(((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift)
        | ((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift));
    private const Mesh.ArrayFormat CustomFormats =
        (Mesh.ArrayFormat)(((long)Mesh.ArrayFormat.FormatCustomMask << (int)Mesh.ArrayFormat.FormatCustom0Shift)
        | ((long)Mesh.ArrayFormat.FormatCustomMask << (int)Mesh.ArrayFormat.FormatCustom1Shift));

    // Every surface, with its two materials: the painting's ink, and the one from the sheets (the game's look).
    private readonly List<(MeshInstance3D mesh, int surface, ShaderMaterial ink, ShaderMaterial? drawn)> _dress = new();

    /// <summary>Puts every surface in the look it has now: drawn from the sheets, but the shaded look from the painting.</summary>
    private void PutOnLook()
    {
        foreach (var (mesh, surface, ink, drawn) in _dress)
            mesh.SetSurfaceOverrideMaterial(surface, _shaded ? ink : drawn ?? ink);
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

    /// <summary>Makes the materials that draw him from his ink sheets, beside the painting's. (<paramref name="cloth"/>: an enemy
    /// whose cloth hangs on chains, drawn on both sides.)</summary>
    private void DrawFromSheets(Brand.FigureInk look, bool cloth)
    {
        bool hero = look.Sheets == Brand.HeroInk.Sheets;
        var shader = GD.Load<Shader>(hero ? HeroShaderPath : cloth ? FoeClothShaderPath : FoeShaderPath);
        var made = new Dictionary<int, ShaderMaterial>();
        for (int i = 0; i < _dress.Count; i++)
        {
            var (mesh, surface, ink, _) = _dress[i];
            // (the shader's part: his body and head, the torn robe's panels, the sash's tails)
            int part = IsMainMesh(mesh) ? 0 : mesh.Name.ToString().Contains("strips") ? 2 : 1;
            if (!made.TryGetValue(part, out var mat))
            {
                made[part] = mat = new ShaderMaterial { Shader = shader };
                mat.SetShaderParameter("figure", _figure);
                mat.SetShaderParameter("paper", Brand.Paper.Paper);
                mat.SetShaderParameter("ink", Brand.Ink.Paper);
                foreach (var sheet in Sheets) mat.SetShaderParameter(sheet + "_sheet", GD.Load<Texture2D>(look.Sheets + sheet + ".png"));
                if (hero)
                {
                    mat.SetShaderParameter("robe", Brand.HeroRobeGrey);
                    mat.SetShaderParameter("pale", Brand.HeroPaleGrey);
                    mat.SetShaderParameter("part", part);
                    mat.SetShaderParameter("robe_sheet", GD.Load<Texture2D>(look.Sheets + "robe.png"));
                }
                else
                {
                    mat.SetShaderParameter("side_from", look.SideFromM);
                    mat.SetShaderParameter("pale", Brand.HeroPaleGrey);
                    mat.SetShaderParameter("robe", Brand.HeroRobeGrey);
                    if (look.Emblem is { } emblem && look.EmblemMask != null)
                    {
                        mat.SetShaderParameter("emblem", GD.Load<Texture2D>(look.EmblemMask));
                        mat.SetShaderParameter("emblem_colour", emblem.Paper);
                    }
                }
            }
            _dress[i] = (mesh, surface, ink, mat);
        }
    }
}
