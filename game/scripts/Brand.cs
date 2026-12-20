using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The Shaolin 36 brand in one place (docs/visual-update-plan.md). Every colour, line weight, type size, space and radius the
/// game draws with comes from here: never typed into a scene, a script or a shader (shaders get theirs as uniforms set from
/// here).
///
/// <para><b>Copied from</b> <c>D:\Shaolin 36 pose reference\shaolin-36-brand\brand\tokens.json</c> ("version": 1) on
/// 2026-12-19. The game can't read that folder at run time, so the values are copied. <c>scripts/brand_check.py</c> compares
/// every one of them with tokens.json whenever the folder is there, and fails on any difference: change the brand there first,
/// then here.</para>
///
/// <para>The last section, <b>Look settings</b>, holds the numbers tokens.json doesn't give. Each says where it comes from.</para>
/// </summary>
public static class Brand
{
    // ================================================================ tokens.json: colour

    /// <summary>Paper is the game. Ink is the same page inverted, reserved for pause, defeat and the perfect-clash and KO freezes.</summary>
    public enum Theme { Paper, Ink }

    /// <summary>One colour token: its value in each theme (tokens.json color.tokens).</summary>
    public readonly struct Token
    {
        public readonly string Name;
        public readonly Color Paper, Ink;

        public Token(string name, string paper, string ink)
        {
            Name = name;
            Paper = Color.FromHtml(paper);
            Ink = Color.FromHtml(ink);
        }

        public Color In(Theme theme) => theme == Theme.Ink ? Ink : Paper;
    }

    /// <summary>The page: every background and the white of the 3D world.</summary>
    public static readonly Token Paper = new("paper", "#f5f1e8", "#100f0d");
    /// <summary>The one tint: inset fields in menus. Never in the 3D world, never as a shadow.</summary>
    public static readonly Token PaperShade = new("paper-shade", "#e8e1d1", "#1f1c19");
    /// <summary>Line, solid black shapes and all primary text.</summary>
    public static readonly Token Ink = new("ink", "#12100e", "#f5f1e8");
    /// <summary>Secondary text only. Never a fill, never in the 3D world.</summary>
    public static readonly Token InkFaded = new("ink-faded", "#55504a", "#b3ab9d");
    /// <summary>淡墨: far scenery in the 3D world only. Never on fighters, the floor or the interface, and never for text.</summary>
    public static readonly Token InkPale = new("ink-pale", "#a39d94", "#615b54");
    /// <summary>朱砂: health, damage taken, grabs, the KO verdict, the seal and the focus mark.</summary>
    public static readonly Token Cinnabar = new("cinnabar", "#b3261a", "#e5553f");
    /// <summary>石青: Qi, pure-energy moves (狮吼功), rare doors.</summary>
    public static readonly Token Azurite = new("azurite", "#28588c", "#74a8dc");
    /// <summary>石绿: stamina, healing (炼气), uncommon doors.</summary>
    public static readonly Token Malachite = new("malachite", "#2c6e51", "#66b88f");
    /// <summary>藤黄: perfect parry, perfect clash, Qi-empowered strikes, the super rare door.</summary>
    public static readonly Token Gamboge = new("gamboge", "#8f6200", "#e3ae2c");
    /// <summary>三绿: forms only (the 巽风 aura), always a fill inside an ink line.</summary>
    public static readonly Token MalachitePale = new("malachite-pale", "#8cc7a2", "#b9e6c8");
    /// <summary>赭石: forms only (the 艮山 aura).</summary>
    public static readonly Token Ochre = new("ochre", "#70401f", "#cf9566");
    /// <summary>Text and glyphs on a cinnabar, azurite, malachite, gamboge or ochre fill ({paper} in each theme).</summary>
    public static readonly Token OnPigment = new("on-pigment", "#f5f1e8", "#100f0d");
    /// <summary>Text and glyphs on a malachite-pale fill ({ink} in Paper, {paper} in Ink).</summary>
    public static readonly Token OnPale = new("on-pale", "#12100e", "#100f0d");

    /// <summary>Every colour token, in tokens.json's order.</summary>
    public static readonly Token[] Colours =
    {
        Paper, PaperShade, Ink, InkFaded, InkPale, Cinnabar, Azurite, Malachite, Gamboge, MalachitePale, Ochre, OnPigment, OnPale,
    };

    // ================================================================ tokens.json: stroke, spacing, radius

    /// <summary>A size token, in pixels at 1920 × 1080 (or a fraction, for radius-bead's 50%).</summary>
    public readonly struct Size
    {
        public readonly string Name;
        public readonly float Px;

        public Size(string name, float px)
        {
            Name = name;
            Px = px;
        }

        /// <summary>This size on a viewport <paramref name="viewportHeight"/> pixels tall, never under 1 px.</summary>
        public float At(float viewportHeight) => Mathf.Max(1f, Px * viewportHeight / DesignHeight);
    }

    /// <summary>Background detail in the world; gauge tracks; a plate's inner rule.</summary>
    public static readonly Size StrokeHair = new("stroke-hair", 1);
    /// <summary>Interior lines on figures; seal frames; the rings round button glyphs.</summary>
    public static readonly Size StrokeLine = new("stroke-line", 2);
    /// <summary>A plate's outer rule; the stamina stroke; the frame of a held skill seal.</summary>
    public static readonly Size StrokeContour = new("stroke-contour", 4);
    /// <summary>The outer contour of a fighter in the 3D world.</summary>
    public static readonly Size StrokeFigure = new("stroke-figure", 6);
    /// <summary>The health stroke; heavy trails; the focus stroke under a menu item.</summary>
    public static readonly Size StrokeBrush = new("stroke-brush", 12);

    public static readonly Size Space1 = new("space-1", 4);
    public static readonly Size Space2 = new("space-2", 8);
    public static readonly Size Space3 = new("space-3", 16);
    public static readonly Size Space4 = new("space-4", 24);
    public static readonly Size Space5 = new("space-5", 40);
    /// <summary>The screen margin: nothing but the 3D world crosses it.</summary>
    public static readonly Size Space6 = new("space-6", 64);

    /// <summary>Plates, panels, gauges, rows: corners are cut, not rounded.</summary>
    public static readonly Size RadiusNone = new("radius-none", 0);
    /// <summary>Seals and skill seals only: the worn corner of carved stone.</summary>
    public static readonly Size RadiusSeal = new("radius-seal", 3);
    /// <summary>Qi beads and button glyph rings: 50% (a circle).</summary>
    public static readonly Size RadiusBead = new("radius-bead", 0.5f);

    public static readonly Size[] Sizes =
    {
        StrokeHair, StrokeLine, StrokeContour, StrokeFigure, StrokeBrush,
        Space1, Space2, Space3, Space4, Space5, Space6,
        RadiusNone, RadiusSeal, RadiusBead,
    };

    /// <summary>The design size every pixel token is given for (README.md: design at 1920 × 1080).</summary>
    public const int DesignWidth = 1920, DesignHeight = 1080;

    // ================================================================ tokens.json: type

    /// <summary>The three voices: the novel speaking, the brush (Chinese characters only), the machine speaking.</summary>
    public enum Family { Voice, Brush, System }

    /// <summary>Each family's fonts in order of preference (tokens.json type.families). The font files aren't in the game yet.</summary>
    public static readonly string[] VoiceFonts = { "Source Serif 4", "Noto Serif SC", "Songti SC", "SimSun", "serif" };
    public static readonly string[] BrushFonts = { "Ma Shan Zheng", "Kaiti SC", "KaiTi", "STKaiti", "serif" };
    public static readonly string[] SystemFonts = { "Source Sans 3", "Noto Sans SC", "PingFang SC", "Microsoft YaHei", "sans-serif" };

    /// <summary>One type style: size in px at 1080p, line height (a multiple of the size), weight, letter spacing in em.</summary>
    public readonly struct TypeStyle
    {
        public readonly string Name;
        public readonly Family Family;
        public readonly float SizePx, LineHeight, LetterSpacingEm;
        public readonly int Weight;

        public TypeStyle(string name, Family family, float sizePx, float lineHeight, int weight, float letterSpacingEm)
        {
            Name = name;
            Family = family;
            SizePx = sizePx;
            LineHeight = lineHeight;
            Weight = weight;
            LetterSpacingEm = letterSpacingEm;
        }
    }

    /// <summary>The game title and the two-character verdicts. One per screen.</summary>
    public static readonly TypeStyle DisplayTitle = new("display-title", Family.Voice, 96, 0.95f, 900, -0.01f);
    /// <summary>Chamber title cards and screen titles.</summary>
    public static readonly TypeStyle DisplayChamber = new("display-chamber", Family.Voice, 56, 1.05f, 900, 0f);
    /// <summary>Panel headings and a technique's name on its detail panel.</summary>
    public static readonly TypeStyle TextHeading = new("text-heading", Family.Voice, 32, 1.2f, 700, 0f);
    /// <summary>Fighter names, menu items, technique names in lists.</summary>
    public static readonly TypeStyle TextName = new("text-name", Family.Voice, 24, 1.25f, 600, 0f);
    /// <summary>Descriptions and scroll text: the smallest running text.</summary>
    public static readonly TypeStyle TextBody = new("text-body", Family.Voice, 20, 1.5f, 400, 0f);
    /// <summary>Chamber numerals on title cards. Chinese characters only.</summary>
    public static readonly TypeStyle BrushNumeral = new("brush-numeral", Family.Brush, 160, 1f, 400, 0f);
    /// <summary>The category character cut into a skill seal, and seal stamps. Chinese characters only.</summary>
    public static readonly TypeStyle BrushSeal = new("brush-seal", Family.Brush, 40, 1f, 400, 0f);
    /// <summary>Gauge labels, button hints. Latin set in capitals.</summary>
    public static readonly TypeStyle SysLabel = new("sys-label", Family.System, 16, 1.2f, 600, 0.08f);
    /// <summary>Numbers, settings values, key bindings.</summary>
    public static readonly TypeStyle SysData = new("sys-data", Family.System, 18, 1.3f, 500, 0f);
    /// <summary>Footnotes: the floor, nothing smaller ships.</summary>
    public static readonly TypeStyle SysCaption = new("sys-caption", Family.System, 14, 1.35f, 400, 0f);

    public static readonly TypeStyle[] TypeStyles =
    {
        DisplayTitle, DisplayChamber, TextHeading, TextName, TextBody, BrushNumeral, BrushSeal, SysLabel, SysData, SysCaption,
    };

    // ================================================================ Look settings (not from tokens.json)

    /// <summary>
    /// The hero's robe (Chan, 2026-12-19, plan question Q1): one flat mid grey, with no wash, gradient or shading; with
    /// <see cref="HeroPaleGrey"/> the only greys on any fighter. It lives here so it can move toward black or white as the story goes. No other fighter and nothing
    /// in the scene uses it; scripts/frame_check.py allows exactly this value, on the hero only. A starting value, Chan's to tune.
    /// </summary>
    public static readonly Color HeroRobeGrey = Color.FromHtml("#807a72");

    /// <summary>
    /// The hero's second flat grey (Chan, 2026-12-21: at most two greys on a fighter, each one value): his shaved head, the
    /// paler pieces of his torn robe, and the few small shade shapes on his cloth. On the hero only, never on skin;
    /// scripts/frame_check.py allows exactly this value there. A starting value, Chan's to tune.
    /// </summary>
    public static readonly Color HeroPaleGrey = Color.FromHtml("#c9c3b8");

    /// <summary>One of a fighter's four flat tones.</summary>
    public enum FlatTone { Ink, RobeGrey, PaleGrey, Paper }

    /// <summary>
    /// The torn robe's nine panels, round him from his right side behind him to his left, each one flat tone (Chan,
    /// 2026-12-21: "the pieces differ from each other across black, white and grey as before"). Each takes the tone that covers
    /// most of it in the old painting, changed only where two neighbours would be alike.
    /// </summary>
    public static readonly FlatTone[] HeroRobePanels =
    {
        FlatTone.PaleGrey, FlatTone.RobeGrey, FlatTone.Paper, FlatTone.Ink, FlatTone.PaleGrey, FlatTone.Ink, FlatTone.RobeGrey, FlatTone.Paper, FlatTone.RobeGrey,
    };

    /// <summary>On the hero a part in front of another gets its line from this far off it (metres), and his fingers get lines
    /// between them while a screen pixel covers less than <see cref="FingerLinesM"/> of him (further off they would close up).</summary>
    public const float HeroOverlapM = 0.022f, FingerLinesM = 0.0065f;

    /// <summary>
    /// How one model's painting becomes flat ink (Chan, 2026-12-19, plan questions Q2, Q3 and Q30). A tone painted darker than
    /// <see cref="InkBelow"/> (as seen, 0 black to 1 white) is ink, anything lighter paper: the painting's own tones, never the
    /// light. One number per model, to tune by eye.
    /// </summary>
    public readonly struct FigureInk
    {
        public readonly float InkBelow;
        /// <summary>The robe's one grey (the hero's only; null: no robe grey on this model).</summary>
        public readonly Color? Robe;
        /// <summary>In the robe, ink is darker than this, and everything lighter the robe grey.</summary>
        public readonly float RobeInkBelow;
        /// <summary>On the trousers under the robe, paper from this tone up (the sash's white ties).</summary>
        public readonly float RobePaperFrom;
        /// <summary>The sash round his waist, its knot and its tails are solid ink: one large black shape (01-world.md).</summary>
        public readonly bool InkSash;
        /// <summary>One small flat emblem (allowed for an enemy later, Q2; none yet): its pigment, and its mask picture (white the
        /// pigment, black the ink line round it, clear elsewhere).</summary>
        public readonly Token? Emblem;
        public readonly string? EmblemMask;

        public FigureInk(float inkBelow, Color? robe = null, float robeInkBelow = 0, float robePaperFrom = 1, bool inkSash = false, Token? emblem = null, string? emblemMask = null)
        {
            InkBelow = inkBelow;
            Robe = robe;
            RobeInkBelow = robeInkBelow;
            RobePaperFrom = robePaperFrom;
            InkSash = inkSash;
            Emblem = emblem;
            EmblemMask = emblemMask;
        }
    }

    /// <summary>智诛: paper skin, the grey robe, black accents.</summary>
    public static readonly FigureInk HeroInk = new(0.45f, HeroRobeGrey, robeInkBelow: 0f, robePaperFrom: 0.72f, inkSash: true);
    /// <summary>The enemies (Chan's trial, Q3): easy mostly black, medium mostly white, the mini boss and boss a mix.</summary>
    public static readonly FigureInk EasyInk = new(0.7f), MediumInk = new(0.5f), BossInk = new(0.6f);

    /// <summary>The flat look of a model by its file's name (game/art/characters); any other file is one being tried for the hero.</summary>
    public static FigureInk InkOf(string model) => model switch
    {
        "enemy_easy" => EasyInk,
        "enemy_medium" => MediumInk,
        "enemy_boss" => BossInk,
        _ => HeroInk,
    };

    /// <summary>The head's contour against the body's (Chan, Q4: the same). His earlier pick was 0.84: put it back here.</summary>
    public const float HeadLine = 1f;

    /// <summary>A contour's brush swell: this share wider underneath and to the right, and as much thinner on top (01-world.md: "a slight swell").</summary>
    public const float ContourSwell = 0.25f;

    /// <summary>A fighter's fold lines (Chan, Q5) are drawn where the surface turns this sharply, in degrees: more = fewer lines, 180 = none.</summary>
    public const float FoldCreaseDegrees = 45f;

    /// <summary>
    /// The chamber: a surface laid out darker than this (ChamberRoom's tones, 0 black to 1 white) is ink, the rest paper. At
    /// 0.15 the racks' insides, the doorways and the iron are black and every frame, railing and beam is paper with its lines:
    /// about 15% of a fight frame is black, and a fighter in black stands out from the racks. At 0.5 the racks and railings are
    /// solid black too, about 23% (the brand asks for under a fifth).
    /// </summary>
    public const float RoomInkBelow = 0.15f;

    /// <summary>The foot shadow: how far the pool reaches past the feet (metres), and how it shrinks to
    /// <see cref="ShadowSmallest"/> of its size for a fighter <see cref="ShadowRiseM"/> metres up (the top of a full 纵云梯).</summary>
    public const float ShadowPastFeetM = 0.2f, ShadowSmallest = 0.35f, ShadowRiseM = 2.4f;

    /// <summary>The pool's ragged brush edge (01-world.md): how far the bristles at its two ends and the wobble all round eat into
    /// it (shares of its half size; 0 = a plain oval), and how many bristles cross its half width.</summary>
    public const float ShadowRagged = 0.34f, ShadowWobble = 0.06f, ShadowBristles = 12f;

    /// <summary>The stick figures' debug colours (F10): a grab's wind-up flashes, on then off, this many ticks each.</summary>
    public const int GrabFlashTicks = 4;

    /// <summary>The flat light on the stick figures when their state colours are on (F10), and on the chamber's grey blocks (F7).</summary>
    public const float StickFigureAmbient = 0.8f;

    /// <summary>The playtest HUD until phase 6: a paper edge round its ink text, so it reads over the black racks too (pixels).</summary>
    public const int PlaytestTextEdge = 6;

    /// <summary>The pause and run screens' backing until phase 7 turns them into the Ink page: ink, a little see-through as before.</summary>
    public static readonly Color MenuBack = new(Ink.Paper, 0.8f);

    /// <summary>
    /// Node groups for the frame check (scripts/fight-shots.bat): a signal (a gauge, a seal) may carry a
    /// pigment; a placeholder (today's coloured sparks and hit flashes, Chan's Q10, until the ink marks are built) is
    /// reported apart, not as a failure.
    /// </summary>
    public const string SignalGroup = "brand_signal", PlaceholderGroup = "brand_placeholder";
}
