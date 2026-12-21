using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Game;

/// <summary>One fighter's gauges as the HUD draws them; the arena fills it every frame.</summary>
public sealed class HudGauges
{
    public int Hp, MaxHp, Stamina, MaxStamina, Stun, MaxStun, DizzyLeft, DizzyFrames, Qi, MaxQi;
    public bool Exhausted;

    /// <summary>Statuses with no seal to strike through (Q13): plain words under the gauges.</summary>
    public readonly List<string> Words = new();
}

/// <summary>The corner bead on a seal (02-interface.md): the Qi version will come out, or the move needs Qi you lack.</summary>
public enum SealBead { None, QiReady, QiWanting }

/// <summary>One button's seal (02-interface.md Skill seals).</summary>
public sealed class HudSeal
{
    public Slot Slot;
    public bool Empty = true, Short, Sealed, Held;

    /// <summary>The category character cut into the seal (外 内 轻 点 防 擒 炼).</summary>
    public string Mark = "";
    public SealBead Bead;
}

/// <summary>Which glyphs the seals show: the last device touched (02-interface.md; Q19: keyboard and PlayStation now).</summary>
public enum GlyphSet { Keyboard, PlayStation }

/// <summary>Everything the fight HUD shows this frame.</summary>
public sealed class HudView
{
    public readonly HudGauges You = new(), Them = new();
    public readonly HudSeal[] Seals = new HudSeal[Slots.All.Length];

    /// <summary>Bumped for every new fight: the strokes draw in again.</summary>
    public int Fight;
    public bool Shown = true, ShowThem = true, ShowSeals = true;

    /// <summary>The playtest numbers by the gauges (F9, Q12: off by default).</summary>
    public bool Numbers;

    /// <summary>The opponent's name (none yet: Q21) and rank (Disciple, Monk, Abbot: 04-voice.md).</summary>
    public string Name = "", Rank = "";

    /// <summary>The chain counter (Q14): your chain's numbers and the hits in a row, plain ink at the right edge.</summary>
    public string Chain = "";
    public int Hits;
    public bool ShowChain;

    /// <summary>The event line under your gauges (BBCode; its colours are dropped: one ink, the bead in azurite).</summary>
    public string EventLine = "";
    public GlyphSet Glyphs;

    public HudView()
    {
        for (int i = 0; i < Seals.Length; i++) Seals[i] = new HudSeal { Slot = Slots.All[i] };
    }
}

/// <summary>
/// The fight HUD (phase 6; 02-interface.md, the Gauges and SkillSeal specimens): your gauges top left, the opponent's
/// mirrored top right, the eight seals down the left edge (Q18) with their button glyphs, the chain counter at the right edge,
/// nothing in the middle. Laid out at 1920 x 1080 and scaled to the screen's height; drawn in brush shapes copied from the
/// specimens (Q29), in token colours only. It announces no attack (Chan, 2026-12-20).
/// </summary>
public partial class FightHud : Control
{
    private HudView _view = new();
    private float _s = 1f;
    private RichTextLabel _line = null!;
    private string _lineSource = "";
    private int _lineSize = -1;

    // What is drawn may lag what is: a stroke draws in, the dry end wears away, a bead that fills lands like a stamp.
    private sealed class Shown
    {
        public float Hp, Stamina, Stun, DryFrom, DryAge = Brand.DryEndSeconds;
        public int LastHp = -1, FullBeads;
        public readonly float[] Pops = new float[32];
    }

    private readonly Shown _you = new(), _them = new();
    private int _fight = -1;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddToGroup(Brand.SignalGroup);   // its pigment is the signals' (the frame check)
        _line = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _line.AddThemeColorOverride("default_color", Brand.Ink.Paper);
        // A thin paper edge, so ink text still reads where it crosses the racks' black (as the playtest text had).
        _line.AddThemeColorOverride("font_outline_color", Brand.Paper.Paper);
        _line.AddThemeFontOverride("normal_font", BrandTheme.Font(Brand.TextBody));
        _line.AddThemeFontOverride("bold_font", BrandTheme.Font(Brand.TextBody, Brand.TextName.Weight));
        AddChild(_line);
    }

    /// <summary>What to show this frame. Its own Visible is left alone: the frame check hides it from outside (FightShots).</summary>
    public void Show(HudView view)
    {
        _view = view;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var size = GetViewportRect().Size;
        _s = size.Y / Brand.DesignHeight;
        float dt = (float)delta;
        if (_view.Fight != _fight)
        {
            _fight = _view.Fight;
            foreach (var sh in new[] { _you, _them })
            {
                sh.Hp = sh.Stamina = sh.Stun = 0;
                sh.LastHp = -1;
                sh.DryAge = Brand.DryEndSeconds;
                sh.FullBeads = int.MaxValue;   // no pops for the Qi carried in
            }
        }
        Follow(_you, _view.You, dt);
        Follow(_them, _view.Them, dt);
        PlaceLine();
        QueueRedraw();
    }

    /// <summary>The strokes draw in (a rise takes StrokeDrawFrames), a loss cuts at once and leaves the dry end; beads pop as they fill.</summary>
    private static void Follow(Shown sh, HudGauges g, float dt)
    {
        float rate = dt * Engine.PhysicsTicksPerSecond / Brand.StrokeDrawFrames;
        if (sh.LastHp >= 0 && g.Hp < sh.LastHp)
        {
            if (sh.DryAge >= Brand.DryEndSeconds) sh.DryFrom = sh.LastHp;
            sh.DryAge = 0;
        }
        sh.DryAge += dt;
        sh.LastHp = g.Hp;
        sh.Hp = g.Hp < sh.Hp ? g.Hp : Mathf.MoveToward(sh.Hp, g.Hp, Math.Max(1, g.MaxHp) * rate);
        sh.Stamina = g.Stamina < sh.Stamina ? g.Stamina : Mathf.MoveToward(sh.Stamina, g.Stamina, Math.Max(1, g.MaxStamina) * rate);
        float stun = StunShown(g);
        sh.Stun = stun < sh.Stun ? stun : Mathf.MoveToward(sh.Stun, stun, Math.Max(1, g.MaxStun) * rate);
        int full = g.Qi / QiIcons.Tenths;
        if (full > sh.FullBeads)
            for (int i = sh.FullBeads; i < full && i < sh.Pops.Length; i++) sh.Pops[i] = 0;
        sh.FullBeads = full;
        for (int i = 0; i < sh.Pops.Length; i++) sh.Pops[i] += dt;
    }

    /// <summary>The stun gauge as drawn: while dizzy it empties and refills over the dizzy time (Q15).</summary>
    private static float StunShown(HudGauges g) =>
        g.DizzyLeft > 0 && g.DizzyFrames > 0 ? g.MaxStun * (1f - (float)g.DizzyLeft / g.DizzyFrames) : g.Stun;

    // ------------------------------------------------------------------ drawing

    private float W => GetViewportRect().Size.X / _s;   // the screen's width in design pixels
    private Vector2 P(float x, float y) => new(x * _s, y * _s);
    private static Color C(Brand.Token t) => t.Paper;

    public override void _Draw()
    {
        if (!_view.Shown) return;
        float px = Brand.GaugePxPerPoint;
        int longest = Math.Max(_view.You.MaxHp, _view.ShowThem ? _view.Them.MaxHp : 0);
        if (longest * px > Brand.GaugeTrackMax) px = Brand.GaugeTrackMax / longest;
        float m = Brand.Space6.Px;
        Cluster(_view.You, _you, m, 1, px);
        if (_view.ShowThem)
        {
            Cluster(_view.Them, _them, W - m, -1, px);
            float y = Brand.GaugeHpY - Brand.GaugeRowStep * 0.7f;
            if (_view.Rank.Length > 0) Text(_view.Rank.ToUpperInvariant(), Brand.SysLabel, W - m, y, HorizontalAlignment.Right, C(Brand.Ink));
            if (_view.Name.Length > 0) Text(_view.Name, Brand.TextName, W - m, y - Brand.GaugeRowStep * 0.75f, HorizontalAlignment.Right, C(Brand.Ink));
        }
        if (_view.ShowSeals) Rack(m);
        if (_view.ShowChain) Chain(W - m);
    }

    /// <summary>One fighter's cluster, its track starting at <paramref name="x0"/> and running <paramref name="dir"/> (+1 right, -1 left).</summary>
    private void Cluster(HudGauges g, Shown sh, float x0, int dir, float px)
    {
        float y = Brand.GaugeHpY, step = Brand.GaugeRowStep;
        // Health: a brush stroke of cinnabar on a hair track, its dry end the damage just taken.
        Track(x0, y, g.MaxHp * px, dir, Brand.HpTickHalf);
        float hpLen = sh.Hp * px;
        Stroke(x0, y, hpLen, dir, Brand.StrokeBrush.Px / 2, C(Brand.Cinnabar), hollow: false);
        float dry = (sh.DryFrom - g.Hp) * px * (1f - Mathf.Clamp(sh.DryAge / Brand.DryEndSeconds, 0, 1));
        if (dry > 0.5f && g.Hp > 0) DryEnd(x0 + dir * hpLen, y, dry, dir);
        if (_view.Numbers) Number($"{g.Hp}/{g.MaxHp}", x0 + dir * (g.MaxHp * px + Brand.Space3.Px), y, dir);
        // Stamina (a thin malachite stroke, hollow while exhausted), or the stun gauge (a hairline of gamboge, Q15).
        if (g.MaxStamina > 0)
        {
            Track(x0, y + step, g.MaxStamina * px, dir, Brand.ThinTickHalf);
            Stroke(x0, y + step, sh.Stamina * px, dir, Brand.StrokeContour.Px / 2, C(Brand.Malachite), g.Exhausted);
            if (_view.Numbers) Number($"{g.Stamina}/{g.MaxStamina}", x0 + dir * (g.MaxStamina * px + Brand.Space3.Px), y + step, dir);
        }
        else if (g.MaxStun > 0)
        {
            float full = g.MaxHp * px;   // as long as the HP track: a gauge, not a count
            Track(x0, y + step, full, dir, Brand.ThinTickHalf);
            Stroke(x0, y + step, full * sh.Stun / g.MaxStun, dir, Brand.StrokeLine.Px / 2, C(Brand.Gamboge), hollow: false);
            if (_view.Numbers) Number($"{g.Stun}/{g.MaxStun}", x0 + dir * (full + Brand.Space3.Px), y + step, dir);
        }
        // Qi: one bead per icon, the one charging filling from the bottom.
        Beads(g, sh, x0, y + 2 * step, dir);
        // The words hang under the beads by their real size: on a small screen the type holds its floor and the layout shrinks.
        if (g.Words.Count > 0)
        {
            var font = BrandTheme.Font(Brand.SysLabel);
            float top = (y + 2 * step + Brand.BeadRadius + Brand.Space2.Px) * _s;
            Text(string.Join("   ", g.Words), Brand.SysLabel, x0, (top + font.GetAscent(BrandTheme.Size(Brand.SysLabel, _s))) / _s,
                dir > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, C(Brand.Ink));
        }
    }

    /// <summary>A hair track as long as the maximum, with its end tick in stroke-line.</summary>
    private void Track(float x0, float y, float len, int dir, float tick)
    {
        if (len <= 0) return;
        float x1 = x0 + dir * len;
        DrawLine(P(x0, y), P(x1, y), C(Brand.Ink), Brand.StrokeHair.At(GetViewportRect().Size.Y), true);
        DrawLine(P(x1, y - tick), P(x1, y + tick), C(Brand.Ink), Brand.StrokeLine.Px * _s, true);
    }

    // The health stroke's edges in the Gauges specimen (its centre line at 0, half height 6, a point every 14.65 px from the
    // start), and its torn tip (x back from the tip's end): copied, then stretched to any length and height.
    private static readonly float[] TopEdge = { -6.2f, -6.3f, -6.7f, -6.6f, -6.5f, -6.1f, -6.3f, -5.7f, -5.7f, -5.2f, -5.2f, -5.9f };
    private static readonly float[] BottomEdge = { 6.0f, 6.2f, 6.2f, 6.1f, 5.7f, 6.3f, 5.6f, 6.3f, 5.7f, 5.2f, 5.4f, 6.1f };
    private static readonly Vector2[] Tip = { new(-8.6f, -5.9f), new(0, -3.7f), new(-8.2f, -1.5f), new(-1.6f, 0.7f), new(-9.6f, 2.9f), new(-3.1f, 5.1f) };
    private const float EdgeStep = 14.65f, SpecimenHalf = 6f, StartCap = 1.5f, StartHalf = 4.6f;

    /// <summary>A brush stroke from <paramref name="x0"/> (less the lead) to <paramref name="len"/> along, <paramref name="half"/> half high.</summary>
    private void Stroke(float x0, float y, float len, int dir, float half, Color colour, bool hollow)
    {
        if (len <= 0.5f) return;
        float k = half / SpecimenHalf, start = x0 - dir * Brand.StrokeLead, total = len + Brand.StrokeLead;
        float tipLen = Mathf.Min(-Tip[4].X, total * 0.6f), squeeze = tipLen / -Tip[4].X;
        var top = new List<Vector2> { new(start, y), new(start + dir * StartCap, y - StartHalf * k) };
        var bottom = new List<Vector2> { new(start + dir * StartCap, y + StartHalf * k) };
        float end = start + dir * total;
        int i = 1;
        for (float d = StartCap + EdgeStep; d < total - tipLen; d += EdgeStep, i++)
        {
            float x = start + dir * d;
            top.Add(new Vector2(x, y + TopEdge[(i - 1) % TopEdge.Length] * k));
            bottom.Add(new Vector2(x, y + BottomEdge[(i - 1) % BottomEdge.Length] * k));
        }
        foreach (var t in Tip) top.Add(new Vector2(end + dir * t.X * squeeze, y + t.Y * k));
        bottom.Reverse();
        top.AddRange(bottom);
        var points = new Vector2[top.Count];
        for (int j = 0; j < points.Length; j++) points[j] = P(top[j].X, top[j].Y);
        if (hollow)
        {
            DrawColoredPolygon(points, C(Brand.Paper));   // the track doesn't show through
            var closed = new Vector2[points.Length + 1];
            points.CopyTo(closed, 0);
            closed[^1] = points[0];
            DrawPolyline(closed, colour, Brand.StrokeHair.At(GetViewportRect().Size.Y), true);
        }
        else DrawColoredPolygon(points, colour);
    }

    // The dry end's four bristles in the Gauges specimen: height off the centre line, width, how far back into the stroke each
    // starts, how far along the damage each reaches, and where its one gap falls (fractions of the damage).
    private static readonly (float y, float w, float back, float reach, float gap)[] Bristles =
        { (-4.4f, 1.5f, 3.5f, 0.65f, 0.31f), (-1.9f, 1.2f, 5.6f, 0.98f, 0.33f), (2.0f, 1.5f, 3.8f, 0.98f, 0.44f), (3.7f, 1.6f, 3.2f, 1.0f, 0.48f) };
    private const float BristleGap = 6f;

    /// <summary>The recent damage: dry bristles of cinnabar from the tip, <paramref name="len"/> long, wearing away (shrinking) with age.</summary>
    private void DryEnd(float tip, float y, float len, int dir)
    {
        foreach (var b in Bristles)
        {
            float a = tip - dir * b.back, gapAt = tip + dir * len * b.gap, far = tip + dir * len * b.reach;
            Bristle(a, gapAt, y + b.y, b.w, dir);
            if (len * (b.reach - b.gap) > BristleGap) Bristle(gapAt + dir * BristleGap, far, y + b.y, b.w, dir);
        }
    }

    private void Bristle(float from, float to, float y, float width, int dir)
    {
        if ((to - from) * dir <= 0) return;
        DrawLine(P(from, y), P(to, y), C(Brand.Cinnabar), Mathf.Max(1f, width * _s), true);
    }

    /// <summary>The Qi beads: azurite in an ink ring when full, the ring when empty, the one charging filled from the bottom.</summary>
    private void Beads(HudGauges g, Shown sh, float x0, float y, int dir)
    {
        int count = (g.MaxQi + QiIcons.Tenths - 1) / QiIcons.Tenths;
        if (count <= 0) return;
        float r = Brand.BeadRadius, ring = Brand.StrokeLine.Px * _s;
        DrawLine(P(x0, y), P(x0 + dir * (count * Brand.BeadPitch - Brand.StrokeLine.Px), y), C(Brand.Ink),
            Brand.StrokeHair.At(GetViewportRect().Size.Y), true);
        for (int i = 0; i < count; i++)
        {
            var c = P(x0 + dir * (Brand.BeadInset + i * Brand.BeadPitch), y);
            int inBead = Math.Clamp(g.Qi - i * QiIcons.Tenths, 0, QiIcons.Tenths);
            float pop = sh.Pops[Math.Min(i, sh.Pops.Length - 1)];
            float scale = inBead == QiIcons.Tenths && pop < Brand.StampFrames / (float)Engine.PhysicsTicksPerSecond
                ? Mathf.Lerp(Brand.StampStartScale, 1f, pop * Engine.PhysicsTicksPerSecond / Brand.StampFrames) : 1f;
            float rr = r * _s * scale;
            DrawCircle(c, rr, C(Brand.Paper));
            if (inBead == QiIcons.Tenths) DrawCircle(c, rr, C(Brand.Azurite));
            else if (inBead > 0)
            {
                float level = c.Y + rr - 2 * rr * inBead / QiIcons.Tenths;
                var clipped = Geometry2D.IntersectPolygons(Circle(c, rr), new[]
                    { new Vector2(c.X - rr, level), new Vector2(c.X + rr, level), new Vector2(c.X + rr, c.Y + rr), new Vector2(c.X - rr, c.Y + rr) });
                foreach (var part in clipped) DrawColoredPolygon(part, C(Brand.Azurite));
            }
            DrawArc(c, rr, 0, Mathf.Tau, 48, C(Brand.Ink), ring, true);
        }
        if (_view.Numbers)
            Number($"{QiIcons.Format(g.Qi)}/{QiIcons.Format(g.MaxQi)}", x0 + dir * (count * Brand.BeadPitch + Brand.Space3.Px), y, dir);
    }

    private static Vector2[] Circle(Vector2 c, float r, int n = 40)
    {
        var p = new Vector2[n];
        for (int i = 0; i < n; i++) p[i] = c + Vector2.FromAngle(Mathf.Tau * i / n) * r;
        return p;
    }

    // ------------------------------------------------------------------ the seals

    // The 点穴 strike through a sealed seal in the SkillSeal specimen, from the seal's top left corner.
    private static readonly Vector2[] Strike =
        { new(-4.6f, 77.4f), new(39.8f, 40f), new(80.4f, -1.5f), new(80.5f, -6.4f), new(75.6f, -6.5f), new(32.6f, 32.4f), new(-7.4f, 74.6f) };

    /// <summary>The eight seals down the left edge, each with its button glyph to its right.</summary>
    private void Rack(float x)
    {
        float size = Brand.SealSize, gap = Brand.SealGap;
        float top = Brand.DesignHeight - Brand.Space6.Px - (Slots.All.Length * size + (Slots.All.Length - 1) * gap);
        for (int i = 0; i < _view.Seals.Length; i++)
        {
            var seal = _view.Seals[i];
            float y = top + i * (size + gap);
            Seal(seal, x, y);
            Glyph(seal.Slot, x + size + Brand.Space2.Px, y + size / 2);
        }
    }

    private void Seal(HudSeal seal, float x, float y)
    {
        float size = Brand.SealSize;
        var rect = new Rect2(P(x, y), new Vector2(size, size) * _s);
        if (seal.Empty)
        {
            float w = Brand.StrokeHair.At(GetViewportRect().Size.Y);
            var a = P(x, y); var b = P(x + size, y); var c = P(x + size, y + size); var d = P(x, y + size);
            foreach (var (from, to) in new[] { (a, b), (b, c), (c, d), (d, a) })
                DrawDashedLine(from, to, C(Brand.Ink), w, Brand.EmptyDash * _s, true, true);
            return;
        }
        bool cut = !seal.Short;
        DrawStyleBox(Box(cut ? C(Brand.Ink) : C(Brand.Paper), cut ? 0 : Brand.StrokeLine.Px), rect);
        var font = BrandTheme.Font(Brand.BrushSeal);
        int fs = BrandTheme.Size(Brand.BrushSeal, _s);
        float ascent = font.GetAscent(fs), descent = font.GetDescent(fs);
        DrawString(font, new Vector2(rect.Position.X, rect.GetCenter().Y + (ascent - descent) / 2), seal.Mark,
            HorizontalAlignment.Center, rect.Size.X, fs, cut ? C(Brand.Paper) : C(Brand.Ink));
        if (seal.Sealed)
        {
            var points = new Vector2[Strike.Length];
            for (int j = 0; j < Strike.Length; j++) points[j] = P(x + Strike[j].X, y + Strike[j].Y);
            DrawColoredPolygon(points, C(Brand.Cinnabar));
        }
        if (seal.Held)
        {
            float mgn = Brand.SealHeldMargin;
            DrawStyleBox(Box(null, Brand.StrokeContour.Px), new Rect2(P(x - mgn, y - mgn), new Vector2(size + 2 * mgn, size + 2 * mgn) * _s));
        }
        if (seal.Bead != SealBead.None)
        {
            var c = P(x + size - Brand.StrokeLine.Px, y + Brand.StrokeLine.Px);
            DrawCircle(c, Brand.SealBeadRadius * _s, seal.Bead == SealBead.QiReady ? C(Brand.Gamboge) : C(Brand.Paper));
            DrawArc(c, Brand.SealBeadRadius * _s, 0, Mathf.Tau, 32, C(Brand.Ink), Brand.StrokeLine.Px * _s, true);
        }
    }

    /// <summary>A radius-seal box: filled with <paramref name="fill"/> (or not), with an ink border <paramref name="border"/> px wide.</summary>
    private StyleBoxFlat Box(Color? fill, float border)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill ?? C(Brand.Paper), DrawCenter = fill != null, BorderColor = C(Brand.Ink), AntiAliasing = true,
        };
        box.SetBorderWidthAll(Mathf.RoundToInt(border * _s));
        box.SetCornerRadiusAll(Mathf.RoundToInt(Brand.RadiusSeal.Px * _s));
        return box;
    }

    /// <summary>A slot's button glyph, left edge at <paramref name="x"/>: ink on paper in a ring, or a box for shoulders and keys.</summary>
    private void Glyph(Slot slot, float x, float cy)
    {
        float line = Brand.StrokeLine.Px * _s;
        string? key = _view.Glyphs == GlyphSet.Keyboard ? Controls.KeyName(slot) : slot switch
        {
            Slot.L1 => "L1", Slot.L2 => "L2", Slot.R1 => "R1", Slot.R2 => "R2", _ => null,
        };
        if (key != null)
        {
            var font = BrandTheme.Font(Brand.SysCaption);
            int fs = BrandTheme.Size(Brand.SysCaption, _s);
            // The box grows round its text where the text holds its floor (a small screen).
            float pad = Mathf.Max(1f, Brand.Space1.Px * _s);
            float w = Mathf.Max(Brand.KeyBoxWidth * _s, font.GetStringSize(key, HorizontalAlignment.Left, -1, fs).X + 2 * Brand.Space2.Px * _s);
            float h = Mathf.Max(Brand.KeyBoxHeight * _s, font.GetHeight(fs) + pad);
            var rect = new Rect2(new Vector2(x * _s, cy * _s - h / 2), new Vector2(w, h));
            DrawStyleBox(Box(C(Brand.Paper), Brand.StrokeLine.Px), rect);
            DrawString(font, new Vector2(rect.Position.X, rect.GetCenter().Y + (font.GetAscent(fs) - font.GetDescent(fs)) / 2), key,
                HorizontalAlignment.Center, rect.Size.X, fs, C(Brand.Ink));
            return;
        }
        float r = Brand.GlyphRadius, mark = Brand.GlyphMark;
        var c = P(x + r, cy);
        DrawCircle(c, r * _s, C(Brand.Paper));
        DrawArc(c, r * _s, 0, Mathf.Tau, 40, C(Brand.Ink), line, true);
        switch (slot)
        {
            case Slot.Square:
                DrawRect(new Rect2(c - Vector2.One * mark * _s, Vector2.One * 2 * mark * _s), C(Brand.Ink), false, line);
                break;
            case Slot.Triangle:
                var tri = new[] { c + new Vector2(0, -1.3f * mark) * _s, c + new Vector2(1.3f * mark, 0.9f * mark) * _s,
                    c + new Vector2(-1.3f * mark, 0.9f * mark) * _s, c + new Vector2(0, -1.3f * mark) * _s };
                DrawPolyline(tri, C(Brand.Ink), line, true);
                break;
            case Slot.Circle:
                DrawArc(c, 1.1f * mark * _s, 0, Mathf.Tau, 32, C(Brand.Ink), line, true);
                break;
            default:
                DrawLine(c + new Vector2(-mark, -mark) * _s, c + new Vector2(mark, mark) * _s, C(Brand.Ink), line, true);
                DrawLine(c + new Vector2(mark, -mark) * _s, c + new Vector2(-mark, mark) * _s, C(Brand.Ink), line, true);
                break;
        }
    }

    // ------------------------------------------------------------------ the chain counter, words, numbers, the event line

    private void Chain(float right)
    {
        float y = Brand.DesignHeight / 2f;
        if (_view.Chain.Length > 0) Text(_view.Chain, Brand.TextHeading, right, y, HorizontalAlignment.Right, C(Brand.Ink));
        if (_view.Hits >= 2) Text($"{_view.Hits} hits", Brand.TextBody, right, y + Brand.GaugeRowStep, HorizontalAlignment.Right, C(Brand.Ink));
    }

    private void Number(string text, float x, float y, int dir) =>
        Text(text, Brand.SysData, x, y + Brand.SysData.SizePx / 3, dir > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, C(Brand.Ink));

    /// <summary>One line of <paramref name="style"/> with its baseline at <paramref name="baseline"/>, from <paramref name="x"/> (or ending there).</summary>
    private void Text(string text, Brand.TypeStyle style, float x, float baseline, HorizontalAlignment align, Color colour)
    {
        var font = BrandTheme.Font(style);
        int fs = BrandTheme.Size(style, _s);
        float w = Brand.ChainColumnWidth * 3 * _s;
        float left = align == HorizontalAlignment.Right ? x * _s - w : x * _s;
        DrawStringOutline(font, new Vector2(left, baseline * _s), text, align, w, fs, Edge, C(Brand.Paper));
        DrawString(font, new Vector2(left, baseline * _s), text, align, w, fs, colour);
    }

    /// <summary>The paper edge round the HUD's text, in pixels at this screen size.</summary>
    private int Edge => Mathf.Max(1, Mathf.RoundToInt(Brand.PlaytestTextEdge * _s));

    private static readonly Regex Colours = new(@"\[/?(bg)?color[^\]]*\]");

    /// <summary>The event line under your gauges: the arena's event text in one ink, in the Voice type, the Qi bead in azurite.</summary>
    private void PlaceLine()
    {
        string text = Colours.Replace(_view.EventLine, "").Replace(QiText.Bead, $"[color={Brand.Azurite.Paper.ToHtml(false)}]{QiText.Bead}[/color]");
        if (text != _lineSource)
        {
            _lineSource = text;
            _line.Text = text;
        }
        int fs = BrandTheme.Size(Brand.TextBody, _s);
        if (fs != _lineSize)
        {
            _lineSize = fs;
            _line.AddThemeConstantOverride("outline_size", Edge);
            _line.AddThemeFontSizeOverride("normal_font_size", fs);
            _line.AddThemeFontSizeOverride("bold_font_size", fs);
        }
        _line.Position = P(Brand.Space6.Px, Brand.GaugeHpY + 3 * Brand.GaugeRowStep + Brand.Space2.Px);
        _line.Size = new Vector2(Brand.EventLineWidth * _s, 0);
        _line.Visible = _view.Shown && text.Length > 0;
    }
}
