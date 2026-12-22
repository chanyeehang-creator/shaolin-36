using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The scripture hall (藏经阁; the environment brief, 2026-12-22): what stands in the shared shell (ChamberRoom.cs). Scroll racks on
/// the side walls only, three bays a side with gaps between, and a tall hanging scroll of abstract brush strokes on each door wall.
/// </summary>
public partial class ChamberRoom
{
    private const int RackBays = 3;
    private const float RackWidth = 2.3f, RackDepth = 0.5f, RackHeight = 3.0f, RackBoard = 0.07f;
    private static readonly float[] ShelfAt = { 0.8f, 1.52f, 2.24f };
    private const float ScrollRadius = 0.08f;
    private const float HangWidth = 0.95f, HangHeight = 2.5f, HangMiddle = 2.7f;

    private void ScriptureHall(Wall far, Wall near, Wall left, Wall right, List<float> ways)
    {
        foreach (var (wall, name) in new[] { (left, "Left"), (right, "Right") })
            for (int i = 0; i < RackBays; i++)
            {
                // (their middles spread with the floor, so the gaps grow on the big one)
                float middle = (i - (RackBays - 1) / 2f) * 2 * (_half + 0.5f) / RackBays;
                ScrollRack(wall, middle, $"{name}Rack{i}");
            }
        // Beside the doors, half way to the corner post; in the middle where there is none.
        HangingScroll(far, ways.Count == 0 ? 0 : -(ways.Max() + DoorWidth / 2 + LintelPast + _half) / 2, "FarScroll", true);
        HangingScroll(near, (DoorWidth / 2 + LintelPast + _half) / 2, "NearScroll", false);
    }

    /// <summary>
    /// A scroll rack against a wall, its middle at <paramref name="middle"/>: a cupboard with paired doors, and over it open shelves
    /// in two halves, piled with paper scrolls. Deep shade lies black under each shelf.
    /// </summary>
    private void ScrollRack(Wall w, float middle, string name)
    {
        var p = new Piece(this);
        var scrolls = new Piece(this);   // their own mesh, casting nothing: the rack's own shadow keeps a straight edge
        var turn = w.Turn;
        var lying = turn * new Basis(Vector3.Right, Mathf.Pi / 2);   // a scroll lies along the shelf's depth, its end to the room
        const float back = -0.05f;   // (the plaster's face)
        float deep = back + RackDepth / 2, front = back + RackDepth;
        int frame = NextPart();
        foreach (float x in new[] { -1f, 0f, 1f })
            p.Box(w.At(middle + x * (RackWidth - RackBoard) / 2, RackHeight / 2, deep), new Vector3(RackBoard, RackHeight, RackDepth), Timber, turn: turn, part: frame);
        p.Box(w.At(middle, RackHeight / 2, back + 0.02f), new Vector3(RackWidth - 0.02f, RackHeight - 0.02f, 0.04f), RackBack, turn: turn);
        p.Box(w.At(middle, RackHeight + RackBoard / 2, deep + 0.01f), new Vector3(RackWidth + 0.06f, RackBoard, RackDepth + 0.04f), Timber, turn: turn);
        // the cupboard: a plain body, two doors in each half with a small black pull
        float half = (RackWidth - 3 * RackBoard) / 2, low = ShelfAt[0];
        p.Box(w.At(middle, low / 2, deep - 0.02f), new Vector3(RackWidth - 0.02f, low, RackDepth - 0.04f), Timber, turn: turn);
        for (int column = 0; column < 2; column++)
        {
            float centre = middle + (column - 0.5f) * (half + RackBoard);
            for (int leaf = -1; leaf <= 1; leaf += 2)
            {
                p.Box(w.At(centre + leaf * half / 4, low / 2 + 0.02f, front - 0.025f), new Vector3(half / 2 - 0.03f, low - 0.2f, 0.03f), Timber, turn: turn);
                p.Box(w.At(centre + leaf * 0.05f, low / 2 + 0.06f, front), new Vector3(0.025f, 0.12f, 0.03f), Black, turn: turn);
            }
            for (int s = 0; s < ShelfAt.Length; s++)
            {
                float y = ShelfAt[s];
                p.Box(w.At(centre, y, deep), new Vector3(half, 0.05f, RackDepth - 0.02f), Timber, turn: turn, part: frame);
                if (s > 0) p.Box(w.At(centre, y - 0.17f, back + 0.06f), new Vector3(half, 0.3f, 0.04f), Black, turn: turn);
                // a pyramid of scrolls, leaning to one side of its half
                uint h = Hash(name, column, s, 0);
                int across = 4 + (int)(h % 3), rows = 2 + (int)(h / 3 % 2);
                float spare = half - across * 2 * ScrollRadius, start = centre - half / 2 + spare * (0.15f + 0.7f * (h / 6 % 10) / 9f);
                for (int row = 0; row < rows; row++)
                    for (int k = 0; k < across - row; k++)
                    {
                        uint hk = Hash(name, column, s, 1 + row * 10 + k);
                        if (row == rows - 1 && hk % 4 == 0) continue;   // (the top row is not always full)
                        float length = RackDepth - 0.12f + (hk / 4 % 4) * 0.015f;
                        scrolls.Cylinder(w.At(start + ScrollRadius * (1 + row + 2 * k), y + 0.025f + ScrollRadius * (1 + 1.73f * row), back + 0.04f + length / 2),
                            ScrollRadius - 0.003f, length, Paper, Ink.ScrollEnd, lying, 12);
                    }
            }
        }
        Place(p, name, true, true).AddChild(Made(scrolls, name + "Scrolls", false));   // (hides with its rack)
    }

    /// <summary>A tall hanging scroll on a wall: a cord, black rods, a pale mount, and the paper with its strokes (scripts/room_carvings.py).</summary>
    private void HangingScroll(Wall w, float along, string name, bool casts)
    {
        var p = new Piece(this);
        var turn = w.Turn;
        const float at = -0.035f;
        p.Box(w.At(along, HangMiddle, at), new Vector3(HangWidth, HangHeight, 0.02f), WashPale, turn: turn);
        p.Box(w.At(along, HangMiddle - 0.05f, at + 0.01f), new Vector3(HangWidth - 0.24f, HangHeight - 0.6f, 0.02f), Paper, Ink.Writing, turn);
        var level = turn * new Basis(Vector3.Back, Mathf.Pi / 2);
        foreach (int end in new[] { -1, 1 })
        {
            p.Cylinder(w.At(along, HangMiddle + end * HangHeight / 2, at + 0.02f), 0.035f, HangWidth + 0.12f, Black, turn: level, sides: 10);
            // the cord: from the rod's end up to its nail
            var cord = new Vector2(-end * 0.3f, 0.22f);
            p.Box(w.At(along + end * 0.15f, HangMiddle + HangHeight / 2 + cord.Y / 2 + 0.02f, at), new Vector3(cord.Length(), 0.015f, 0.015f), Black,
                turn: turn * new Basis(Vector3.Back, Mathf.Atan2(cord.Y, cord.X)));
        }
        Place(p, name, casts, true);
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
}
