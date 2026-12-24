using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Game;

/// <summary>
/// The menu screens (phase 8a; brand menus/01, 04, 07, 08, 09, the ChamberCard and TitleLockup specimens): book-plate panels,
/// rows with a cinnabar dot and a brush underline on the focused one, button glyphs, seals and the bagua, in token colours on
/// the paper page or the Ink page. Laid out at 1920 x 1080, scaled to the screen's height and centred across it. It redraws
/// only when given a new view or a new screen size.
/// </summary>
public partial class MenuPage : Control
{
    private MenuView _view = new();
    private float _s = 1f, _ox;
    private Vector2 _screen;

    /// <summary>
    /// Stands for the page's pigment marks (the focus dots, the seals, the gauge strokes and beads) in the frame check's
    /// signal group: hidden by the shot tool, the page redraws without them and keeps its paper, rules and words.
    /// </summary>
    private readonly Control _signals = new() { Name = "Signals", MouseFilter = MouseFilterEnum.Ignore };

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_signals);
        _signals.AddToGroup(Brand.SignalGroup);
        _signals.VisibilityChanged += QueueRedraw;
    }

    /// <summary>Shows <paramref name="view"/> (none: <see cref="MenuScreen.None"/> hides the page).</summary>
    public void Show(MenuView view)
    {
        _view = view;
        Visible = view.Screen != MenuScreen.None;
        QueueRedraw();
    }

    public MenuScreen Screen => _view.Screen;

    public override void _Process(double delta)
    {
        var screen = GetViewportRect().Size;
        if (screen == _screen) return;
        _screen = screen;
        QueueRedraw();
    }

    // ------------------------------------------------------------------ units

    private Color C(Brand.Token t) => t.In(_view.Page);

    /// <summary>A pigment on a signal: nothing while the frame check hides the signals.</summary>
    private Color Sig(Brand.Token t)
    {
        var colour = C(t);
        if (!_signals.Visible) colour.A = 0;
        return colour;
    }
    private Vector2 P(float x, float y) => new(_ox + x * _s, y * _s);
    private float Px(float v) => v * _s;
    private float Hair => Mathf.Max(1f, Brand.StrokeHair.Px * _s);
    private float Line => Mathf.Max(1f, Brand.StrokeLine.Px * _s);
    private float Contour => Mathf.Max(1f, Brand.StrokeContour.Px * _s);

    public override void _Draw()
    {
        _screen = GetViewportRect().Size;
        _s = Mathf.Min(_screen.Y / Brand.DesignHeight, _screen.X / Brand.DesignWidth);
        _ox = (_screen.X - Brand.DesignWidth * _s) / 2;
        // The page: paper or Ink, edge to edge, except the title, where the hero stands on the Ink page behind it.
        if (_view.Screen != MenuScreen.Title) DrawRect(new Rect2(Vector2.Zero, _screen), C(Brand.Paper));
        switch (_view.Screen)
        {
            case MenuScreen.Title: DrawTitle(); break;
            case MenuScreen.Pause: DrawPause(); break;
            case MenuScreen.Choose: DrawChoose(); break;
            case MenuScreen.Place: DrawPlace(); break;
            case MenuScreen.Card: DrawCard(); break;
            case MenuScreen.Verdict: DrawVerdict(); break;
        }
        DrawPrompts();
    }

    // ------------------------------------------------------------------ the screens

    private void DrawTitle()
    {
        Lockup(120, 96);
        Rows(1412, 430, 78, Brand.TextHeading, 0);
        if (_view.Line.Length > 0) Paragraph(_view.Line, Brand.TextBody, 120, 980, 1200, C(Brand.InkFaded), 2);
    }

    private void DrawPause()
    {
        Text(_view.Title, Brand.DisplayTitle, 120, 190, C(Brand.Ink));
        Kicker(_view.Kicker, 120, 231);
        Rows(152, 430, 73, Brand.TextHeading, 0);
        // Under the rows: you (HP, stamina, Qi, knacks), or the technique being browsed and its levels.
        float y = 430 + 73 * _view.Rows.Count + 24;
        if (_view.NotesHeading.Length > 0)
        {
            Kicker(_view.NotesHeading, 152, y);
            y += 30;
        }
        foreach (var note in _view.Notes) y = Paragraph(note, Brand.TextBody, 152, y + SizeOf(Brand.TextBody) / _s, 400, C(Brand.Ink), 3) + 6;
        if (_view.CommandsOf.Length > 0) Commands(640, 252, 800);
        else Bagua(1010, 540, placing: false);
        TechniqueList(1520, 252, 336, 73);
        // Abandoning: the confirm step on a plate over the bagua.
        if (_view.Ask.Length > 0)
        {
            Plate(650, 330, 720, 422);
            AskStep(650, 330, 720, 422);
        }
    }

    // The choice menus, measured off Chan's picture (reference/ui/choice-menu-zh.png).
    private const float RowsTop = 330, RowPitch = 133, BoxX = 1080, BoxY = 330, BoxW = 742, BoxH = 418;

    /// <summary>
    /// "择其一": the rows are a mark and a name, the box beside them the focused one's description alone (Chan, 2026-12-22).
    /// </summary>
    private void DrawChoose()
    {
        Text(_view.Kicker, Brand.ChoiceKicker, 120, 115, C(Brand.InkFaded));
        Text(_view.Title, Brand.ChoiceTitle, 120, 247, C(Brand.Ink));
        ListRows(120, RowsTop, 860, RowPitch);
        Plate(BoxX, BoxY, BoxW, BoxH);
        if (_view.Ask.Length > 0) AskStep(BoxX, BoxY, BoxW, BoxH);
        else if (_view.Detail != null) DetailIn(BoxX + 57, BoxY, BoxW - 2 * 51);
    }

    private void DrawPlace()
    {
        Kicker(_view.Kicker, 120, 96);
        SealBox(_view.NewMark, 120, 150, 72, cut: true);
        Text(_view.NewName, Brand.TextHeading, 212, 198, C(Brand.Ink));
        Text(_view.Title, Brand.DisplayChamber, 120, 300, C(Brand.Ink));
        if (_view.Line.Length > 0) Paragraph(_view.Line, Brand.TextBody, 120, 360, 600, C(Brand.Ink), 3);
        Bagua(1260, 540, placing: true);
    }

    /// <summary>
    /// The chamber card, measured off Chan's picture (reference/ui/chamber-card-zh.png): the chamber's name in the brush face down
    /// the plate, a rule, one tip under 心得, and the seal.
    /// </summary>
    private void DrawCard()
    {
        const float top = 330, bottom = 772, middle = (top + bottom) / 2;
        Plate(360, 270, 1222, 562);
        // Three characters fill the column; four and five (第十一房, 第二十一房) shrink to it.
        float scale = Mathf.Min(1f, 3f / Mathf.Max(1, _view.Title.Length) * 1.06f);
        VerticalIn(_view.Title, Brand.CardTitle, 486, middle, scale);
        DrawLine(P(609, top), P(609, bottom), C(Brand.Ink), Line, true);
        if (_view.Line.Length > 0)
        {
            Text(Words.Of("word.tip"), Brand.ChoiceKicker, 667, 515, C(Brand.InkFaded));
            Paragraph(_view.Line, Brand.CardTip, 667, 601, 860, C(Brand.Ink), 2);
        }
        Stamp(1496 - 40, 750 - 40, 80);
    }

    private void DrawVerdict()
    {
        Kicker(_view.Kicker, 120, 160);
        Text(_view.Title, Brand.DisplayTitle, 120, 280, C(Brand.Ink));
        Stamp(120 + Width(_view.Title, Brand.DisplayTitle) + 24, 214, 56);
        float y = 340;
        foreach (var note in _view.Notes) y = Paragraph(note, Brand.TextBody, 120, y + SizeOf(Brand.TextBody) / _s, 760, C(Brand.Ink), 3) + 10;
        TechniqueList(1100, 252, 600, 73);
    }

    // ------------------------------------------------------------------ parts

    /// <summary>The game's name in the screen's language and one seal beside it (one language a screen: Chan, 2026-12-22).</summary>
    private void Lockup(float x, float top)
    {
        string name = Words.Of("word.title");
        float baseline = top + Brand.DisplayTitle.SizePx * 0.8f;
        Text(name, Brand.DisplayTitle, x, baseline, C(Brand.Ink));
        Stamp(x + Width(name, Brand.DisplayTitle) + 28, top + 12, 72);
    }

    /// <summary>One cinnabar seal, 卅六 down it in the brush face, turned 3 degrees (the specimens' stamp).</summary>
    private void Stamp(float x, float y, float size)
    {
        if (!_signals.Visible) return;
        var centre = P(x + size / 2, y + size / 2);
        DrawSetTransform(centre, Mathf.DegToRad(-3f), Vector2.One);
        float half = Px(size) / 2;
        DrawRect(new Rect2(-half, -half, 2 * half, 2 * half), Sig(Brand.Cinnabar));
        var font = BrandTheme.Font(Brand.BrushSeal);
        int fs = Mathf.RoundToInt(Px(size * 0.42f));
        float lineH = fs * 1.02f;
        DrawString(font, new Vector2(-half, -lineH * 0.15f), "卅", HorizontalAlignment.Center, 2 * half, fs, C(Brand.OnPigment));
        DrawString(font, new Vector2(-half, lineH * 0.85f), "六", HorizontalAlignment.Center, 2 * half, fs, C(Brand.OnPigment));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>A plate: an outer rule in stroke-contour, an inner rule in stroke-hair inset space-2 (02-interface.md).</summary>
    private void Plate(float x, float y, float w, float h)
    {
        DrawRect(new Rect2(P(x, y), new Vector2(Px(w), Px(h))), C(Brand.Paper));
        float c = Brand.StrokeContour.Px / 2f;
        DrawRect(new Rect2(P(x + c, y + c), new Vector2(Px(w - 2 * c), Px(h - 2 * c))), C(Brand.Ink), false, Contour);
        float i = Brand.StrokeContour.Px + Brand.Space2.Px;
        DrawRect(new Rect2(P(x + i, y + i), new Vector2(Px(w - 2 * i), Px(h - 2 * i))), C(Brand.Ink), false, Hair);
    }

    /// <summary>Plain rows (title and pause): the text, a right-hand value, the dot and underline on the focused one.</summary>
    private void Rows(float x, float firstBaseline, float pitch, Brand.TypeStyle style, float rightX)
    {
        for (int i = 0; i < _view.Rows.Count; i++)
        {
            var row = _view.Rows[i];
            float b = firstBaseline + i * pitch;
            Text(row.Text, style, x, b, C(Brand.Ink));
            if (row.Right.Length > 0)
                Text(row.Right.ToUpperInvariant(), Brand.SysLabel, x + Width(row.Text, style) + 20, b, C(Brand.InkFaded));
            if (i == _view.Focus) Focus(x, b, Width(row.Text, style), style);
        }
    }

    /// <summary>The focus mark (README Layout): a cinnabar dot before the item and a brush underline in ink under it.</summary>
    private void Focus(float x, float baseline, float width, Brand.TypeStyle style)
    {
        float mid = baseline - style.SizePx * 0.32f;
        DrawCircle(P(x - 26, mid), Px(7), Sig(Brand.Cinnabar));
        Brush(x, baseline + 12, x + width, Brand.StrokeBrush.Px / 3f, C(Brand.Ink), 3);
    }

    /// <summary>The list rows of menus/07: hair rules between, the focused row on paper-shade with the dot, an icon, the text.</summary>
    private void ListRows(float x, float top, float w, float h)
    {
        for (int i = 0; i < _view.Rows.Count; i++)
        {
            var row = _view.Rows[i];
            float y = top + i * h;
            if (i == _view.Focus)
            {
                DrawRect(new Rect2(P(x, y), new Vector2(Px(w), Px(h))), C(Brand.PaperShade));
                DrawCircle(P(x + 27, y + h / 2), Px(7), Sig(Brand.Cinnabar));
            }
            DrawLine(P(x, y), P(x + w, y), C(Brand.Ink), Hair, true);
            Icon(row, x + 94, y + h / 2);
            Text(row.Text, Brand.ChoiceName, x + 155, Centred(row.Text, Brand.ChoiceName, y + h / 2), C(Brand.Ink));
        }
        DrawLine(P(x, top + _view.Rows.Count * h), P(x + w, top + _view.Rows.Count * h), C(Brand.Ink), Hair, true);
    }

    /// <summary>A row's icon, centred on (<paramref name="cx"/>, <paramref name="cy"/>), about 64 px wide.</summary>
    private void Icon(MenuRow row, float cx, float cy)
    {
        switch (row.Icon)
        {
            case RowIcon.HpStroke:
                Brush(cx - 30, cy, cx + 30, Brand.StrokeBrush.Px / 2f, Sig(Brand.Cinnabar), 1);
                break;
            case RowIcon.StaminaStroke:
                Brush(cx - 30, cy, cx + 30, Brand.StrokeContour.Px / 2f, Sig(Brand.Malachite), 2);
                break;
            case RowIcon.QiBead:
                DrawLine(P(cx - 32, cy), P(cx + 32, cy), C(Brand.InkFaded), Hair, true);
                Bead(cx, cy, 16, true);
                break;
            case RowIcon.Seal:
                SealBox(row.Mark, cx - 32, cy - 32, 64, cut: true);
                break;
            case RowIcon.Letter:
                DrawArc(P(cx, cy), Px(30), 0, Mathf.Tau, 48, C(Brand.Ink), Line, true);
                Text(row.Mark, Brand.TextHeading, cx, Centred(row.Mark, Brand.TextHeading, cy), C(Brand.Ink), HorizontalAlignment.Center);
                break;
        }
    }

    /// <summary>A Qi bead: azurite in an ink ring when full, the ring when empty.</summary>
    private void Bead(float cx, float cy, float r, bool full)
    {
        DrawCircle(P(cx, cy), Px(r), full ? Sig(Brand.Azurite) : C(Brand.Paper));
        DrawArc(P(cx, cy), Px(r), 0, Mathf.Tau, 40, C(Brand.Ink), Line, true);
    }

    /// <summary>The box's one content: the focused row's description, or its gauges now and after.</summary>
    private void DetailIn(float x, float top, float w)
    {
        var d = _view.Detail!;
        if (d.Gauges.Count == 0)
        {
            if (d.Body.Length > 0) Paragraph(d.Body, Brand.ChoiceBody, x, top + 100, w, C(Brand.Ink), 5);
            return;
        }
        float each = (BoxH - 48) / d.Gauges.Count, labels = 84;
        for (int i = 0; i < d.Gauges.Count; i++)
        {
            var (gauge, now, after) = d.Gauges[i];
            float len = w - labels - 10, most = Mathf.Max(1, Mathf.Max(now, after));
            float mid = top + 24 + each * (i + 0.5f), gap = each * 0.24f;
            foreach (var (word, value, y) in new[] { ("word.now", now, mid - gap), ("word.after", after, mid + gap) })
            {
                Text(Words.Of(word), Brand.ChoiceKicker, x, Centred(Words.Of(word), Brand.ChoiceKicker, y), C(Brand.InkFaded));
                GaugeStroke(gauge, x + labels, y, len * value / most, value);
            }
        }
    }

    /// <summary>A stat drawn as the HUD draws it: HP a cinnabar brush stroke, stamina a malachite one, Qi a row of beads.</summary>
    private void GaugeStroke(RowIcon gauge, float x, float y, float len, int value)
    {
        if (gauge == RowIcon.QiBead)
        {
            int beads = Mathf.Max(0, value / 10);
            for (int i = 0; i < beads; i++) Bead(x + 12 + i * 34, y, 12, true);
            return;
        }
        var colour = gauge == RowIcon.HpStroke ? Sig(Brand.Cinnabar) : Sig(Brand.Malachite);
        float half = gauge == RowIcon.HpStroke ? Brand.StrokeBrush.Px / 2f : Brand.StrokeContour.Px / 2f + 1;
        Brush(x, y, x + len, half, colour, 5);
        DrawLine(P(x + len + 2, y - 12), P(x + len + 2, y + 12), C(Brand.Ink), Line, true);
    }

    /// <summary>The confirm step inside the plate (menus/08): the question, its line, Confirm and Back.</summary>
    private void AskStep(float x, float y, float w, float h)
    {
        float mid = x + w / 2;
        bool big = _view.Screen == MenuScreen.Choose;   // (the pause keeps its own type)
        Text(_view.Ask, big ? Brand.ChoiceName : Brand.TextHeading, mid, y + (big ? 128 : 140), C(Brand.Ink), HorizontalAlignment.Center);
        if (_view.AskLine.Length > 0) Paragraph(_view.AskLine, big ? Brand.ChoiceBody : Brand.TextBody, x + 40, y + (big ? 196 : 200), w - 80, C(Brand.Ink), big ? 1 : 2, HorizontalAlignment.Center);
        float bw = 230, bh = 64, gap = 20, by = y + 252, left = mid - (bw + gap + bw * 0.72f) / 2;   // the pair in the middle
        Button(Words.Of("word.confirm"), left, by, bw, bh, filled: true, focused: !_view.AskBack, Slot.Cross);
        Button(Words.Of("word.back"), left + bw + gap, by, bw * 0.72f, bh, filled: false, focused: _view.AskBack, Slot.Circle);
    }

    /// <summary>A button (menus/08): Confirm cut in ink, Back framed; the dot when focused; its glyph after the word.</summary>
    private void Button(string text, float x, float y, float w, float h, bool filled, bool focused, Slot glyph)
    {
        var rect = new Rect2(P(x, y), new Vector2(Px(w), Px(h)));
        var fg = filled ? C(Brand.Paper) : C(Brand.Ink);
        if (filled) DrawRect(rect, C(Brand.Ink));
        else
        {
            float c = Brand.StrokeContour.Px / 2f;
            DrawRect(new Rect2(P(x + c, y + c), new Vector2(Px(w - 2 * c), Px(h - 2 * c))), C(Brand.Ink), false, Contour);
        }
        float tw = Width(text, Brand.TextName);
        float tx = x + (w - tw - 44) / 2 + 8;
        Text(text, Brand.TextName, tx, y + h / 2 + Brand.TextName.SizePx * 0.35f, fg);
        GlyphMark(glyph, tx + tw + 14, y + h / 2, fg, filled ? C(Brand.Ink) : C(Brand.Paper));
        if (focused) DrawCircle(P(tx - 20, y + h / 2), Px(6), Sig(Brand.Cinnabar));
    }

    /// <summary>
    /// The browsed technique's command list (Chan, 2026-12-23; brand menus/10 without the forms' names): a line per command, its
    /// buttons in order, 长按 boxed before a held one, the stick's arrow and + before a directed one, any special effect at the right.
    /// </summary>
    private void Commands(float x, float top, float w)
    {
        Text(_view.CommandsOf, Brand.TextHeading, x, top - 26, C(Brand.Ink));
        const float h = 92;
        float y = top;
        foreach (var command in _view.Commands)
        {
            DrawLine(P(x, y), P(x + w, y), C(Brand.Ink), Hair, true);
            float cy = y + h / 2, at = Presses(command.Presses, x + 8, cy);
            if (command.Or.Count > 0)
            {
                var or = Words.Of("word.or");
                Text(or, Brand.TextBody, at + 28, Centred(or, Brand.TextBody, cy), C(Brand.InkFaded));
                at = Presses(command.Or, at + 56 + Width(or, Brand.TextBody), cy);
            }
            var note = string.Join(Words.Chinese ? "，" : ", ", command.Effects.Select(Words.Effect));
            Text(note, Brand.TextBody, x + w - 8, Centred(note, Brand.TextBody, cy), C(Brand.Ink), HorizontalAlignment.Right);
            y += h;
        }
        DrawLine(P(x, y), P(x + w, y), C(Brand.Ink), Hair, true);
    }

    /// <summary>A command's presses from <paramref name="x"/>, a comma between them; returns where they end.</summary>
    private float Presses(IReadOnlyList<CommandPress> presses, float x, float cy)
    {
        for (int i = 0; i < presses.Count; i++)
        {
            var p = presses[i];
            if (i > 0)
            {
                Text(",", Brand.TextHeading, x + 6, cy + 14, C(Brand.Ink));
                x += 30;
            }
            if (p.Stick != CommandStick.None)
            {
                if (p.Stick == CommandStick.Forward) x = Arrow(x, cy, Vector2.Up);
                else if (p.Stick == CommandStick.Back) x = Arrow(x, cy, Vector2.Down);
                else
                {
                    x = Arrow(x, cy, Vector2.Left) + 6;
                    Text("/", Brand.TextBody, x, Centred("/", Brand.TextBody, cy), C(Brand.InkFaded));
                    x = Arrow(x + Width("/", Brand.TextBody) + 6, cy, Vector2.Right);
                }
                Text("+", Brand.TextBody, x + 8, Centred("+", Brand.TextBody, cy), C(Brand.Ink));
                x += 16 + Width("+", Brand.TextBody);
            }
            if (p.Hold)
            {
                var hold = Words.Of("word.hold");
                KeyBox(hold, x, cy, big: true);
                x += KeyBoxSize(hold, true).X / _s + 10;
            }
            x = BigGlyph(p.Slot, x, cy);
        }
        return x;
    }

    /// <summary>A button at the command list's size; returns its right edge.</summary>
    private float BigGlyph(Slot slot, float x, float cy)
    {
        string? key = _view.Glyphs == GlyphSet.Keyboard ? Controls.KeyName(slot) : slot is Slot.L1 or Slot.L2 or Slot.R1 or Slot.R2 ? slot.ToString() : null;
        if (key != null)
        {
            KeyBox(key, x, cy, big: true);
            return x + KeyBoxSize(key, true).X / _s;
        }
        GlyphMark(slot, x, cy, C(Brand.Ink), C(Brand.Paper), 1.9f);
        return x + 2 * 1.9f * Brand.GlyphRadius;
    }

    /// <summary>The stick's way, an arrow drawn in a 30-unit square from <paramref name="x"/>; returns its right edge.</summary>
    private float Arrow(float x, float cy, Vector2 way)
    {
        var c = P(x + 15, cy);
        var tip = c + way * Px(13);
        var side = new Vector2(-way.Y, way.X);
        DrawLine(c - way * Px(13), tip, C(Brand.Ink), Line, true);
        DrawLine(tip, tip - way * Px(9) + side * Px(8), C(Brand.Ink), Line, true);
        DrawLine(tip, tip - way * Px(9) - side * Px(8), C(Brand.Ink), Line, true);
        return x + 30;
    }

    /// <summary>The pause's (and the verdict's) list of your eight buttons: glyph, technique, its level; EMPTY where none.</summary>
    private void TechniqueList(float x, float top, float w, float h)
    {
        // The words start clear of the widest key (Shift, whose box grows on a small screen).
        float tx = x + 90;
        if (_view.Glyphs == GlyphSet.Keyboard)
            foreach (var place in _view.Places) tx = Mathf.Max(tx, x + 30 + KeyBoxSize(Controls.KeyName(place.Slot)).X / _s + 16);
        for (int i = 0; i < _view.Places.Length; i++)
        {
            var place = _view.Places[i];
            float y = top + i * h;
            if (i == _view.ListFocus)
            {
                DrawRect(new Rect2(P(x, y), new Vector2(Px(w), Px(h))), C(Brand.PaperShade));
                DrawCircle(P(x + 6, y + h / 2), Px(6), Sig(Brand.Cinnabar));
            }
            DrawLine(P(x, y), P(x + w, y), C(Brand.Ink), Hair, true);
            Glyph(place.Slot, x + 30, y + h / 2);
            if (place.Empty) Kicker(Words.Of("word.empty"), tx, Centred(Words.Of("word.empty"), Brand.SysLabel, y + h / 2));
            else
            {
                Text(place.Name, Brand.TextName, tx, y + h / 2 + Brand.TextName.SizePx * 0.35f, C(Brand.Ink), weight: 700);
                if (place.Level > 0)
                    Text(Words.Level(place.Level).ToUpperInvariant(), Brand.SysLabel, x + w - 16, y + h / 2 + 6, C(Brand.InkFaded), HorizontalAlignment.Right);
            }
        }
        DrawLine(P(x, top + _view.Places.Length * h), P(x + w, top + _view.Places.Length * h), C(Brand.Ink), Hair, true);
    }

    // ------------------------------------------------------------------ the bagua (menus/04, 09)

    /// <summary>Where each button sits round the bagua, as an angle (0 = right, clockwise): △ top, □ left, ○ right, ✕ bottom.</summary>
    private static float AngleOf(Slot slot) => slot switch
    {
        Slot.Triangle => -90, Slot.Square => 180, Slot.Circle => 0, Slot.Cross => 90,
        Slot.L2 => -135, Slot.R2 => -45, Slot.L1 => 135, _ => 45,
    };

    /// <summary>
    /// The trigrams at each place (the Earlier Heaven order): their lines from the inside out, true for a whole line. 乾 at the
    /// top, 坤 at the bottom, 离 at the left, 坎 at the right; 兑 top left, 巽 top right, 震 bottom left, 艮 bottom right.
    /// </summary>
    private static readonly (float angle, bool[] lines)[] Trigrams =
    {
        (-90, new[] { true, true, true }), (90, new[] { false, false, false }),
        (180, new[] { true, false, true }), (0, new[] { false, true, false }),
        (-135, new[] { true, true, false }), (-45, new[] { false, true, true }),
        (135, new[] { true, false, false }), (45, new[] { false, false, true }),
    };

    private const float SealRing = 368, SealSize = 92, GlyphRing = 446;

    private void Bagua(float cx, float cy, bool placing)
    {
        // The trigrams: three brush lines each, across the octagon's sides; a broken line in two halves.
        int seed = 0;
        foreach (var (angle, lines) in Trigrams)
        {
            float a = Mathf.DegToRad(angle);
            var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var along = new Vector2(-radial.Y, radial.X);
            for (int k = 0; k < 3; k++)
            {
                float r = 220 + 32 * k, len = 2 * r * Mathf.Tan(Mathf.Pi / 8) * 0.82f;
                var mid = new Vector2(cx, cy) + radial * r;
                var a0 = mid - along * len / 2;
                var a1 = mid + along * len / 2;
                if (lines[k]) BrushAlong(a0, a1, 7.5f, C(Brand.Ink), seed++);
                else
                {
                    float gap = len * 0.16f;
                    BrushAlong(a0, mid - along * gap / 2, 7.5f, C(Brand.Ink), seed++);
                    BrushAlong(mid + along * gap / 2, a1, 7.5f, C(Brand.Ink), seed++);
                }
            }
        }
        YinYang(cx, cy, 118);
        // The eight places: a seal on each button with a technique, a dashed square on an empty one, its glyph outside.
        foreach (var place in _view.Places)
        {
            float a = Mathf.DegToRad(AngleOf(place.Slot));
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var c = new Vector2(cx, cy) + dir * SealRing;
            float x = c.X - SealSize / 2, y = c.Y - SealSize / 2;
            if (place.Empty) Dashed(x, y, SealSize);
            else SealBox(place.Mark, x, y, SealSize, cut: true);
            bool diagonal = Mathf.Abs(dir.X) > 0.3f && Mathf.Abs(dir.Y) > 0.3f;
            if (diagonal) Glyph(place.Slot, c.X + Mathf.Sign(dir.X) * 55 - 17, c.Y + Mathf.Sign(dir.Y) * 56);
            else
            {
                var g = new Vector2(cx, cy) + dir * GlyphRing;
                Glyph(place.Slot, g.X - Brand.GlyphRadius * 1.4f, g.Y, ring: 1.4f);
            }
        }
    }

    /// <summary>The yin-yang at the bagua's middle: a hair circle, its S line and two dashed eyes (menus/09).</summary>
    private void YinYang(float cx, float cy, float r)
    {
        var c = P(cx, cy);
        float R = Px(r);
        DrawArc(c, R, 0, Mathf.Tau, 96, C(Brand.Ink), Line, true);
        DrawArc(c + new Vector2(0, -R / 2), R / 2, -Mathf.Pi / 2, Mathf.Pi / 2, 48, C(Brand.Ink), Line, true);
        DrawArc(c + new Vector2(0, R / 2), R / 2, Mathf.Pi * 1.5f, Mathf.Pi / 2, 48, C(Brand.Ink), Line, true);
        foreach (float dy in new[] { -0.5f, 0.5f })
        {
            var e = c + new Vector2(0, R * dy);
            for (int i = 0; i < 10; i++)
            {
                float a0 = i * Mathf.Tau / 10;
                DrawArc(e, Px(15), a0, a0 + Mathf.Tau / 20, 4, C(Brand.Ink), Hair, true);
            }
        }
    }

    // ------------------------------------------------------------------ seals and glyphs (02-interface.md)

    /// <summary>A seal: cut (ink field, paper character) or uninked (paper field, line frame, ink character).</summary>
    private void SealBox(string mark, float x, float y, float size, bool cut)
    {
        var rect = new Rect2(P(x, y), new Vector2(Px(size), Px(size)));
        if (cut) DrawRect(rect, C(Brand.Ink));
        else
        {
            DrawRect(rect, C(Brand.Paper));
            DrawRect(rect, C(Brand.Ink), false, Line);
        }
        var font = BrandTheme.Font(Brand.BrushSeal);
        int fs = Mathf.RoundToInt(Px(Brand.BrushSeal.SizePx * size / Brand.SealSize));
        float ascent = font.GetAscent(fs), descent = font.GetDescent(fs);
        DrawString(font, new Vector2(rect.Position.X, rect.GetCenter().Y + (ascent - descent) / 2), mark, HorizontalAlignment.Center,
            rect.Size.X, fs, cut ? C(Brand.Paper) : C(Brand.Ink));
    }

    /// <summary>An empty place: a dashed hair square (02-interface.md).</summary>
    private void Dashed(float x, float y, float size)
    {
        var a = P(x, y); var b = P(x + size, y); var c = P(x + size, y + size); var d = P(x, y + size);
        float dash = Px(Brand.EmptyDash);
        DrawDashedLine(a, b, C(Brand.Ink), Hair, dash, true, true);
        DrawDashedLine(b, c, C(Brand.Ink), Hair, dash, true, true);
        DrawDashedLine(c, d, C(Brand.Ink), Hair, dash, true, true);
        DrawDashedLine(d, a, C(Brand.Ink), Hair, dash, true, true);
    }

    /// <summary>A button's glyph, left edge at <paramref name="x"/>: ink on paper in a ring, or a box for shoulders and keys.</summary>
    private void Glyph(Slot slot, float x, float cy, float ring = 1f)
    {
        string? key = _view.Glyphs == GlyphSet.Keyboard ? Controls.KeyName(slot) : slot switch
        {
            Slot.L1 => "L1", Slot.L2 => "L2", Slot.R1 => "R1", Slot.R2 => "R2", _ => null,
        };
        if (key != null)
        {
            KeyBox(key, x, cy);
            return;
        }
        GlyphMark(slot, x, cy, C(Brand.Ink), C(Brand.Paper), ring);
    }

    /// <summary>A key's box in pixels, as it is really drawn.</summary>
    private Vector2 KeyBoxSize(string key, bool big = false)
    {
        var style = big ? Brand.ChoiceKey : Brand.SysCaption;
        var font = BrandTheme.Font(style);
        int fs = SizeOf(style);
        return new Vector2(Mathf.Max(Px(Brand.KeyBoxWidth), font.GetStringSize(key, HorizontalAlignment.Left, -1, fs).X + Px(2 * Brand.Space2.Px)),
            Mathf.Max(Px(Brand.KeyBoxHeight), font.GetHeight(fs) + Px(Brand.Space1.Px)));
    }

    /// <summary>A key's name in a box (radius-seal), left edge at <paramref name="x"/>.</summary>
    private void KeyBox(string key, float x, float cy, bool big = false)
    {
        var style = big ? Brand.ChoiceKey : Brand.SysCaption;
        var font = BrandTheme.Font(style);
        int fs = SizeOf(style);
        var size = KeyBoxSize(key, big);
        var rect = new Rect2(new Vector2(P(x, 0).X, Px(cy) - size.Y / 2), size);
        DrawRect(rect, C(Brand.Paper));
        DrawRect(rect, C(Brand.Ink), false, Line);
        DrawString(font, new Vector2(rect.Position.X, rect.GetCenter().Y + (font.GetAscent(fs) - font.GetDescent(fs)) / 2), key,
            HorizontalAlignment.Center, rect.Size.X, fs, C(Brand.Ink));
    }

    /// <summary>The pad's □ △ ○ ✕ in a ring, in <paramref name="ink"/> on <paramref name="field"/>.</summary>
    private void GlyphMark(Slot slot, float x, float cy, Color ink, Color field, float ring = 1f)
    {
        float r = Brand.GlyphRadius * ring, mark = Brand.GlyphMark * ring;
        var c = P(x + r, cy);
        DrawCircle(c, Px(r), field);
        DrawArc(c, Px(r), 0, Mathf.Tau, 40, ink, Line, true);
        float m = Px(mark);
        switch (slot)
        {
            case Slot.Square:
                DrawRect(new Rect2(c - Vector2.One * m, Vector2.One * 2 * m), ink, false, Line);
                break;
            case Slot.Triangle:
                DrawLine(c + new Vector2(0, -1.3f * m), c + new Vector2(1.3f * m, 0.9f * m), ink, Line, true);
                DrawLine(c + new Vector2(1.3f * m, 0.9f * m), c + new Vector2(-1.3f * m, 0.9f * m), ink, Line, true);
                DrawLine(c + new Vector2(-1.3f * m, 0.9f * m), c + new Vector2(0, -1.3f * m), ink, Line, true);
                break;
            case Slot.Circle:
                DrawArc(c, 1.1f * m, 0, Mathf.Tau, 32, ink, Line, true);
                break;
            default:
                DrawLine(c + new Vector2(-m, -m), c + new Vector2(m, m), ink, Line, true);
                DrawLine(c + new Vector2(m, -m), c + new Vector2(-m, m), ink, Line, true);
                break;
        }
    }

    /// <summary>The prompts at the bottom right (menus/01, 07): glyph and word, right to left, each clear of the next.</summary>
    private void DrawPrompts()
    {
        bool big = _view.Screen is MenuScreen.Choose or MenuScreen.Card;
        var style = big ? Brand.ChoicePrompt : Brand.SysLabel;
        float right = big ? 1852 : Brand.DesignWidth - Brand.Space6.Px, cy = 1004;
        for (int i = _view.Prompts.Count - 1; i >= 0; i--)
        {
            var p = _view.Prompts[i];
            var word = p.Text.ToUpperInvariant();
            Text(word, style, right, Centred(word, style, cy), C(Brand.Ink), HorizontalAlignment.Right);
            right -= Width(word, style) + 12;
            if (_view.Glyphs == GlyphSet.Keyboard)
            {
                right -= KeyBoxSize(p.Key, big).X / _s;
                KeyBox(p.Key, right, cy, big);
            }
            else
            {
                const float ring = 1.6f;
                right -= 2 * Brand.GlyphRadius * ring;
                GlyphMark(p.Pad, right, cy, C(Brand.Ink), C(Brand.Paper), ring);
            }
            right -= 40;
        }
    }

    // ------------------------------------------------------------------ brush and type

    // The brush line's edge wobble, in fractions of its half height (as the HUD's stroke, from the Gauges specimen's shape).
    private static readonly float[] Wobble = { 0.10f, -0.06f, 0.14f, 0.02f, -0.10f, 0.08f, -0.04f, 0.12f, -0.08f, 0.05f };

    private void Brush(float x0, float y, float x1, float half, Color colour, int seed) =>
        BrushAlong(new Vector2(x0, y), new Vector2(x1, y), half, colour, seed);

    /// <summary>
    /// A brush line from <paramref name="a"/> to <paramref name="b"/> (design units), <paramref name="half"/> half its height:
    /// a soft start, wobbling edges and a split dry tip (the specimens' strokes). One polygon, token colour, no gradient.
    /// </summary>
    private void BrushAlong(Vector2 a, Vector2 b, float half, Color colour, int seed)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1) return;
        var u = d / len;
        var n = new Vector2(-u.Y, u.X);
        var top = new List<Vector2>();
        var bottom = new List<Vector2>();
        int steps = Mathf.Clamp((int)(len / 14), 3, 40);
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float along = t * len;
            // Thicker just after the start, thinning a little to the tip.
            float w = half * (t < 0.06f ? 0.65f + t / 0.06f * 0.35f : 1f - 0.18f * t);
            float wt = w * (1 + Wobble[(i + seed) % Wobble.Length]);
            float wb = w * (1 + Wobble[(i + seed + 5) % Wobble.Length]);
            var p = a + u * along;
            top.Add(p - n * wt);
            bottom.Add(p + n * wb);
        }
        // The dry tip: the end splits, a notch running back into the stroke.
        var tip = a + u * len;
        var points = new List<Vector2>();
        points.AddRange(top);
        points.Add(tip + u * half * 0.6f - n * half * 0.5f);
        points.Add(tip - u * half * 0.7f);
        points.Add(tip + u * half * 0.6f + n * half * 0.5f);
        bottom.Reverse();
        points.AddRange(bottom);
        var screen = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++) screen[i] = P(points[i].X, points[i].Y);
        DrawColoredPolygon(screen, colour);
    }

    private void Kicker(string text, float x, float baseline) =>
        Text(text.ToUpperInvariant(), Brand.SysLabel, x, baseline, C(Brand.InkFaded));

    /// <summary>
    /// <paramref name="text"/>'s width in design units as it is really drawn: on a small screen the type holds its floor while the
    /// layout shrinks, so it takes more of the layout there (what follows a word must make room for that).
    /// </summary>
    private float Width(string text, Brand.TypeStyle style, float fontScale = 1f) =>
        BrandTheme.Font(style).GetStringSize(text, HorizontalAlignment.Left, -1, SizeOf(style, fontScale)).X / _s;

    /// <summary>The size in pixels <paramref name="style"/> is drawn at.</summary>
    private int SizeOf(Brand.TypeStyle style, float fontScale = 1f) =>
        Mathf.Max(BrandTheme.Size(style, _s), Mathf.RoundToInt(style.SizePx * fontScale * _s));

    /// <summary>The distance between two lines of <paramref name="style"/>, in design units, from the size it is really drawn at.</summary>
    private float LineOf(Brand.TypeStyle style) => SizeOf(style) * style.LineHeight / _s;

    /// <summary>The baseline that puts <paramref name="text"/>'s middle on <paramref name="cy"/>.</summary>
    private float Centred(string text, Brand.TypeStyle style, float cy) =>
        cy + SizeOf(style) * (text.Length > 0 && text[0] >= 0x2E80 ? 0.38f : 0.35f) / _s;   // a character's middle, a capital's middle

    /// <summary>One line of <paramref name="style"/>, its baseline at <paramref name="baseline"/>, from (or ending at, or centred on) x.</summary>
    private void Text(string text, Brand.TypeStyle style, float x, float baseline, Color colour,
        HorizontalAlignment align = HorizontalAlignment.Left, float fontScale = 1f, int weight = 0)
    {
        if (text.Length == 0) return;
        var font = weight > 0 ? BrandTheme.Font(style, weight) : BrandTheme.Font(style);
        int fs = SizeOf(style, fontScale);
        float w = font.GetStringSize(text, HorizontalAlignment.Left, -1, fs).X;
        float left = align switch
        {
            HorizontalAlignment.Right => P(x, 0).X - w,
            HorizontalAlignment.Center => P(x, 0).X - w / 2,
            _ => P(x, 0).X,
        };
        DrawString(font, new Vector2(left, Px(baseline)), text, HorizontalAlignment.Left, -1, fs, colour);
    }

    /// <summary>Text down a column centred on (<paramref name="x"/>, <paramref name="middle"/>), one character under another.</summary>
    private void VerticalIn(string text, Brand.TypeStyle style, float x, float middle, float scale)
    {
        var font = BrandTheme.Font(style);
        int fs = Mathf.RoundToInt(style.SizePx * scale * _s);
        float step = fs * style.LineHeight, first = Px(middle) - step * (text.Length - 1) / 2;
        for (int i = 0; i < text.Length; i++)
        {
            float baseline = first + i * step + fs * 0.36f;
            DrawString(font, new Vector2(P(x, 0).X - fs, baseline), text[i].ToString(), HorizontalAlignment.Center, 2 * fs, fs, C(Brand.Ink));
        }
    }

    /// <summary>
    /// What a line may break between: each Chinese character, each run of Latin letters or figures with the space after it. A
    /// closing mark (，。、) never starts a line and an opening one never ends it; what Words.Whole joined stays together.
    /// </summary>
    private static IEnumerable<string> Pieces(string text)
    {
        const string closing = "，。、：；？！）」』》…·%", opening = "（「『《";
        int start = 0;
        for (int i = 1; i <= text.Length; i++)
        {
            if (i < text.Length)
            {
                char before = text[i - 1], now = text[i];
                if (closing.Contains(now) || opening.Contains(before) || now == ' ' || now == Words.Join || before == Words.Join) continue;
                if (before != ' ' && before < 0x2E80 && now < 0x2E80) continue;   // inside a word or a number
            }
            yield return text.Substring(start, i - start);
            start = i;
        }
    }

    /// <summary>
    /// Running text wrapped to <paramref name="width"/>, its first baseline at <paramref name="firstBaseline"/>, at most
    /// <paramref name="maxLines"/> lines (an ellipsis ends a cut one). Returns the last line's baseline.
    /// </summary>
    private float Paragraph(string text, Brand.TypeStyle style, float x, float firstBaseline, float width, Color colour, int maxLines,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var font = BrandTheme.Font(style);
        int fs = BrandTheme.Size(style, _s);
        float max = Px(width), lineH = LineOf(style);
        var lines = new List<string>();
        foreach (var para in text.Split('\n'))
        {
            var line = "";
            foreach (var joined in Pieces(para))
            {
                var piece = joined.Replace(Words.Join.ToString(), "");
                if (line.Length > 0 && font.GetStringSize((line + piece).TrimEnd(), HorizontalAlignment.Left, -1, fs).X > max)
                {
                    lines.Add(line.TrimEnd());
                    line = piece.TrimStart();
                }
                else line += piece;
            }
            lines.Add(line.TrimEnd());
        }
        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
            lines[maxLines - 1] = lines[maxLines - 1].TrimEnd('.', ',', ' ', '，', '。') + "…";
        }
        float b = firstBaseline;
        for (int i = 0; i < lines.Count; i++)
        {
            b = firstBaseline + i * lineH;
            float lx = align == HorizontalAlignment.Center ? x + width / 2 : x;
            Text(lines[i], style, lx, b, colour, align);
        }
        return b;
    }
}
