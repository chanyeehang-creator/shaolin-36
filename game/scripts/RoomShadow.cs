using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The room's cast shadows (the environment brief, 2026-12-22), drawn once when a room is built and never again: a picture
/// taken from the sun, each dot holding how far along the sunlight the first thing it meets is. ink_room.gdshader looks a
/// surface up in it: something nearer the sun = in shadow, one tone step down with a hard edge. So a frame pays for one texture
/// look-up and no shadow pass. The shadows of hidden pieces stay (ChamberRoom.Cutaway), and a swinging door's doesn't move.
/// </summary>
public sealed class RoomShadow
{
    /// <summary>How the picture lies in the room: its two axes (dots per metre along each), the dot at the room's middle.</summary>
    public readonly Vector3 AcrossPerM, UpPerM, Travel;
    public readonly Vector2 Middle;
    public readonly Vector2I Size;
    public readonly ImageTexture Picture;

    /// <param name="triangles">Every casting triangle's corners in the room's space, three by three.</param>
    /// <param name="travel">The way the sunlight goes.</param>
    /// <param name="dotM">One dot of the picture, metres.</param>
    /// <param name="room">What can be seen in shadow: the picture stops at its edges.</param>
    public RoomShadow(IReadOnlyList<Vector3> triangles, Vector3 travel, float dotM, Aabb room)
    {
        Travel = travel.Normalized();
        var across = Travel.Cross(Vector3.Up).Normalized();
        var up = across.Cross(Travel);
        AcrossPerM = across / dotM;
        UpPerM = up / dotM;

        // Every corner as a dot and its distance along the light.
        var at = new Vector3[triangles.Count];
        var lo = new Vector2(float.MaxValue, float.MaxValue);
        var hi = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < at.Length; i++)
        {
            var p = triangles[i];
            at[i] = new Vector3(p.Dot(AcrossPerM), p.Dot(UpPerM), p.Dot(Travel));
            lo = new Vector2(Mathf.Min(lo.X, at[i].X), Mathf.Min(lo.Y, at[i].Y));
            hi = new Vector2(Mathf.Max(hi.X, at[i].X), Mathf.Max(hi.Y, at[i].Y));
        }
        Vector2 near = new(float.MaxValue, float.MaxValue), past = new(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var p = room.GetEndpoint(i);
            var dot = new Vector2(p.Dot(AcrossPerM), p.Dot(UpPerM));
            near = near.Min(dot);
            past = past.Max(dot);
        }
        lo = lo.Max(near);
        hi = hi.Min(past);
        if (at.Length == 0 || hi.X <= lo.X || hi.Y <= lo.Y) lo = hi = Vector2.Zero;
        Middle = new Vector2(2 - Mathf.Floor(lo.X), 2 - Mathf.Floor(lo.Y));   // a clear dot or two all round
        Size = new Vector2I((int)(hi.X + Middle.X) + 3, (int)(hi.Y + Middle.Y) + 3);

        // The picture in bands of rows, side by side: each band takes the part of every triangle that crosses it.
        var bytes = new byte[Size.X * Size.Y * 2];
        int bands = Math.Clamp(System.Environment.ProcessorCount, 1, 8), rows = (Size.Y + bands - 1) / bands;
        Parallel.For(0, bands, band =>
        {
            int from = band * rows, to = Math.Min(from + rows, Size.Y);
            if (from >= to) return;
            var nearest = new float[(to - from) * Size.X];
            Array.Fill(nearest, Nothing);
            for (int i = 0; i + 2 < at.Length; i += 3) Fill(nearest, from, to, at[i], at[i + 1], at[i + 2]);
            var halves = MemoryMarshal.Cast<byte, Half>(bytes.AsSpan(from * Size.X * 2, nearest.Length * 2));
            for (int i = 0; i < nearest.Length; i++) halves[i] = (Half)nearest[i];
        });
        Picture = ImageTexture.CreateFromImage(Image.CreateFromData(Size.X, Size.Y, false, Image.Format.Rh, bytes));
    }

    /// <summary>A dot no casting piece covers: past everything in a room.</summary>
    private const float Nothing = 1000f;

    /// <summary>One triangle into rows <paramref name="from"/> to <paramref name="to"/>, keeping the distance nearest the sun at each dot's middle.</summary>
    private void Fill(float[] nearest, int from, int to, Vector3 a, Vector3 b, Vector3 c)
    {
        float ax = a.X + Middle.X, ay = a.Y + Middle.Y, bx = b.X + Middle.X, by = b.Y + Middle.Y, cx = c.X + Middle.X, cy = c.Y + Middle.Y;
        float area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
        if (Math.Abs(area) < 1e-6f) return;
        // The distance is flat across the triangle's plane: a step along a row and a step up a row.
        float alongX = ((b.Z - a.Z) * (cy - ay) - (c.Z - a.Z) * (by - ay)) / area;
        float alongY = ((c.Z - a.Z) * (bx - ax) - (b.Z - a.Z) * (cx - ax)) / area;
        int y0 = Math.Max(from, (int)Math.Ceiling(Math.Min(ay, Math.Min(by, cy)) - 0.5f));
        int y1 = Math.Min(to - 1, (int)Math.Floor(Math.Max(ay, Math.Max(by, cy)) - 0.5f));
        for (int y = y0; y <= y1; y++)
        {
            // Where the row's middle line enters and leaves the triangle.
            float py = y + 0.5f, lo = float.MaxValue, hi = float.MinValue;
            Cross(ax, ay, bx, by, py, ref lo, ref hi);
            Cross(bx, by, cx, cy, py, ref lo, ref hi);
            Cross(cx, cy, ax, ay, py, ref lo, ref hi);
            if (hi < lo) continue;   // (a sliver the row's middle line only touches)
            int x0 = Math.Max(0, (int)Math.Ceiling(lo - 0.5f)), x1 = Math.Min(Size.X - 1, (int)Math.Floor(hi - 0.5f));
            float d = a.Z + (x0 + 0.5f - ax) * alongX + (py - ay) * alongY;
            int row = (y - from) * Size.X;
            for (int i = row + x0; i <= row + x1; i++, d += alongX)
                if (d < nearest[i]) nearest[i] = d;
        }
    }

    /// <summary>Widens lo..hi to where the edge crosses the line at <paramref name="y"/>, if it does.</summary>
    private static void Cross(float x0, float y0, float x1, float y1, float y, ref float lo, ref float hi)
    {
        if (y0 > y == y1 > y) return;
        float x = x0 + (y - y0) / (y1 - y0) * (x1 - x0);
        if (x < lo) lo = x;
        if (x > hi) hi = x;
    }

    /// <summary>Hands the picture to a material of ink_room.gdshader.</summary>
    public void Set(ShaderMaterial m)
    {
        m.SetShaderParameter("shadow_picture", Picture);
        m.SetShaderParameter("shadow_across", AcrossPerM);
        m.SetShaderParameter("shadow_up", UpPerM);
        m.SetShaderParameter("shadow_middle", Middle);
        m.SetShaderParameter("shadow_dot", Vector2.One / Size);
        m.SetShaderParameter("sun_travel", Travel);
    }
}
