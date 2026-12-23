using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shaolin36.Game;

/// <summary>Chan's brush marks as the game draws them (scripts/ink_atlas.py builds the picture and the list of where each lies). Read once.</summary>
public static class InkAtlas
{
    public const string CellsPath = "res://art/fx/ink_atlas.json";
    private const string AtlasPath = "res://art/fx/ink_atlas.png";

    /// <summary>
    /// One mark: what ink.csv calls its shape; where it lies in the picture (left, top, width, height, 0..1); and its width, height and
    /// contact point in metres when its ink would fill a solid blot one metre in radius; and its page (0 red and green, 1 blue and alpha).
    /// </summary>
    public readonly record struct Cell(string Shape, Vector4 Rect, Vector4 Size, int Page);

    private static Texture2D? _texture;
    private static List<Cell>? _cells;
    private static readonly Dictionary<string, int[]> Shapes = new();

    public static Texture2D Texture => _texture ??= GD.Load<Texture2D>(AtlasPath);

    public static IReadOnlyList<Cell> Cells => _cells ??= Read();

    /// <summary>The marks (their numbers in <see cref="Cells"/>) of a shape; none if there is no such shape.</summary>
    public static int[] Shape(string shape)
    {
        if (Shapes.TryGetValue(shape, out var found)) return found;
        found = Enumerable.Range(0, Cells.Count).Where(i => Cells[i].Shape == shape).ToArray();
        if (found.Length == 0) GD.PushError($"{CellsPath} has no '{shape}' marks: run scripts/ink_atlas.py");
        return Shapes[shape] = found;
    }

    private static List<Cell> Read()
    {
        var json = Json.ParseString(FileAccess.GetFileAsString(CellsPath)).AsGodotDictionary();
        float w = json["width"].AsSingle(), h = json["height"].AsSingle();
        var cells = new List<Cell>();
        foreach (var cell in json["cells"].AsGodotArray())
        {
            var c = cell.AsGodotDictionary();
            float cw = c["w"].AsSingle(), ch = c["h"].AsSingle(), per = Mathf.Sqrt(Mathf.Pi / c["ink"].AsSingle());
            cells.Add(new Cell(c["shape"].AsString(), new Vector4(c["x"].AsSingle() / w, c["y"].AsSingle() / h, cw / w, ch / h),
                new Vector4(cw * per, ch * per, c["ax"].AsSingle() * per, c["ay"].AsSingle() * per), c["page"].AsInt32()));
        }
        return cells;
    }
}
