using Godot;

namespace Shaolin36.Game;

/// <summary>
/// The Shaolin 36 brand in one place (docs/visual-update-plan.md). Every colour, line weight, type size, space and radius the
/// game draws with comes from here: never typed into a scene, a script or a shader (shaders get theirs as uniforms set from
/// here).
///
/// <para>The paper values (#fcf0d6, paper-shade #efdfbd) are Chan's of 2026-12-22, ahead of tokens.json: listed in
/// scripts/brand_check.py's APPROVED until the brand folder has them.</para>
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
    public static readonly Token Paper = new("paper", "#fcf0d6", "#100f0d");
    /// <summary>The one tint: inset fields in menus. Never in the 3D world, never as a shadow.</summary>
    public static readonly Token PaperShade = new("paper-shade", "#efdfbd", "#1f1c19");
    /// <summary>Line, solid black shapes and all primary text.</summary>
    public static readonly Token Ink = new("ink", "#12100e", "#fcf0d6");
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
    public static readonly Token OnPigment = new("on-pigment", "#fcf0d6", "#100f0d");
    /// <summary>Text and glyphs on a malachite-pale fill ({ink} in Paper, {paper} in Ink).</summary>
    public static readonly Token OnPale = new("on-pale", "#12100e", "#100f0d");

    /// <summary>Every colour token, in tokens.json's order.</summary>
    public static readonly Token[] Colours =
    {
        Paper, PaperShade, Ink, InkFaded, InkPale, Cinnabar, Azurite, Malachite, Gamboge, MalachitePale, Ochre, OnPigment, OnPale,
    };

    /// <summary>
    /// The three warm washes between paper and ink (Chan's environment brief, 2026-12-22): rooms only, always flat. wash-pale is
    /// the one tone allowed inside the fight floor's border beside paper; wash-dark is for small areas. Not in tokens.json yet.
    /// Their Ink-theme values keep their place between the neutral tokens'.
    /// </summary>
    public static readonly Token WashPale = new("wash-pale", "#cdbfa5", "#3f3b36"), WashMid = new("wash-mid", "#a69b87", "#655f57"),
        WashDark = new("wash-dark", "#6b6357", "#9f988c");

    /// <summary>
    /// The Ink theme's screen pass (phase 7, ink_invert.gdshader): the neutral tokens in order from paper to ink, each mapped to
    /// its Ink value with the tones between them, and the pigments, each mapped with its edges against paper and ink.
    /// </summary>
    public static readonly Token[] InkNeutrals = { Paper, PaperShade, WashPale, InkPale, WashMid, WashDark, InkFaded, Ink };
    public static readonly Token[] InkPigments = { Cinnabar, Azurite, Malachite, Gamboge, MalachitePale, Ochre };

    /// <summary>How far a pixel may sit from the page's colours (0-1 a channel) and still be mapped as one; past it, turned over.</summary>
    public const float InkMatchTolerance = 0.06f;

    /// <summary>
    /// At most one Ink flash (a perfect clash's or a KO's) in this many drawn frames: one a second (Q27, for players sensitive to
    /// flashing: no more than three full-screen flashes a second, and each flash here is two changes, in and out).
    /// </summary>
    public const int InkFlashGapFrames = 60;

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

    /// <summary>Each family's fonts in order of preference (tokens.json type.families). The game's own files (BrandTheme.cs) come before these.</summary>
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

    // The choice menus' and the chamber card's type, measured off Chan's pictures (ui-changes.md 2026-12-22, reference/ui): bigger
    // than tokens.json's, on those two screens only. Same families and weights.
    private static TypeStyle Sized(TypeStyle of, string name, float px, float lineHeight) =>
        new(name, of.Family, px, lineHeight, of.Weight, of.LetterSpacingEm);

    /// <summary>The small line over a choice menu's title, 心得 on the card, and those two screens' prompts.</summary>
    public static readonly TypeStyle ChoiceKicker = Sized(SysLabel, "choice-kicker", 24, 1.2f);
    public static readonly TypeStyle ChoiceTitle = Sized(DisplayChamber, "choice-title", 72, 1.05f);
    public static readonly TypeStyle ChoiceName = Sized(TextHeading, "choice-name", 44, 1.2f);
    public static readonly TypeStyle ChoiceBody = Sized(TextBody, "choice-body", 36, 1.7f);
    public static readonly TypeStyle ChoicePrompt = Sized(SysLabel, "choice-prompt", 26, 1.2f);
    /// <summary>A key's name in those prompts.</summary>
    public static readonly TypeStyle ChoiceKey = Sized(SysCaption, "choice-key", 20, 1.35f);
    /// <summary>The chamber card's title down its column, and its tip.</summary>
    public static readonly TypeStyle CardTitle = Sized(BrushNumeral, "card-title", 130, 1.04f);
    public static readonly TypeStyle CardTip = Sized(TextName, "card-tip", 42, 1.55f);

    /// <summary>
    /// The hero's robe (Chan, 2026-12-19, plan question Q1): one flat mid grey, with no wash, gradient or shading; with
    /// <see cref="HeroPaleGrey"/> the only greys on any fighter. It lives here so it can move toward black or white as the story
    /// goes. Since 2026-12-24 (Chan) the skillful enemy's sash, shade and beard too, and nothing in the scene; scripts/frame_check.py allows exactly this value, on the fighters only. Warmed to sit on the cream paper (Chan, 2026-12-22).
    /// </summary>
    public static readonly Color HeroRobeGrey = Color.FromHtml("#807767");

    /// <summary>
    /// The hero's second flat grey (Chan, 2026-12-21: at most two greys on a fighter, each one value): his shaved head, the
    /// paler patches of his torn robe, and the few small shade shapes on his cloth. Since 2026-12-24 (Chan) also the monk's shaved
    /// head, and the skillful enemy's with the shade in his robe. Never on skin; scripts/frame_check.py allows exactly this value, on the fighters only. Warmed with it (Chan, 2026-12-22).
    /// </summary>
    public static readonly Color HeroPaleGrey = Color.FromHtml("#d0c5ae");

    /// <summary>On the hero a part in front of another gets its line from this far off it (metres), and his fingers get lines
    /// between them while a screen pixel covers less than <see cref="FingerLinesM"/> of him (further off they would close up).</summary>
    public const float HeroOverlapM = 0.022f, FingerLinesM = 0.0065f;

    /// <summary>
    /// How one model is drawn flat (Chan, 2026-12-19, plan questions Q2 and Q3; 2026-12-21: every fighter from ink sheets, so
    /// every mark is a deliberate line or flat shape). What is paper and what is ink is settled in the sheets
    /// (scripts/hero_sheets.py, scripts/enemy_sheets.py), never by the light.
    /// </summary>
    public readonly struct FigureInk
    {
        /// <summary>The folder of the model's ink sheets (FighterModelHero.cs).</summary>
        public readonly string Sheets;
        /// <summary>An enemy's hem: above this height at rest (metres) what faces sideways is drawn from the side.</summary>
        public readonly float SideFromM;
        /// <summary>One small flat emblem (allowed for an enemy later, Q2; none yet): its pigment, and its mask picture (white the
        /// pigment, black the ink line round it, clear elsewhere).</summary>
        public readonly Token? Emblem;
        public readonly string? EmblemMask;

        public FigureInk(string model, float sideFromM = 0f, Token? emblem = null, string? emblemMask = null)
        {
            Sheets = $"res://art/characters/{model}/ink/";
            SideFromM = sideFromM;
            Emblem = emblem;
            EmblemMask = emblemMask;
        }
    }

    /// <summary>智诛: paper skin with its detail in line, the torn robe in four flat tones (scripts/hero_sheets.py).</summary>
    public static readonly FigureInk HeroInk = new("zhizhu");
    /// <summary>The enemies, paper and ink only (Chan's trial, Q3; scripts/enemy_sheets.py): easy mostly black, medium mostly
    /// white, the mini boss and boss a mix; the thin mob (a second easy enemy) a white tunic over black trousers; the skillful one
    /// mostly white, shaded in the hero's two greys.</summary>
    public static readonly FigureInk EasyInk = new("enemy_easy", 0.36f), MediumInk = new("enemy_medium", 0.36f), BossInk = new("enemy_boss", 0.24f),
        ThinInk = new("enemy_thin", 0.36f), SkillfulInk = new("enemy_skillful", 0.36f);

    /// <summary>The flat look of a model by its file's name (game/art/characters); any other file is one being tried for the hero.</summary>
    public static FigureInk InkOf(string model) => model switch
    {
        "enemy_easy" => EasyInk,
        "enemy_medium" => MediumInk,
        "enemy_boss" => BossInk,
        "enemy_thin" => ThinInk,
        "enemy_skillful" => SkillfulInk,
        _ => HeroInk,
    };

    /// <summary>The head's contour against the body's (Chan, Q4: the same). His earlier pick was 0.84: put it back here.</summary>
    public const float HeadLine = 1f;

    /// <summary>A contour's brush swell: this share wider underneath and to the right, and as much thinner on top (01-world.md: "a slight swell").</summary>
    public const float ContourSwell = 0.25f;

    /// <summary>A fighter's fold lines (Chan, Q5) are drawn where the surface turns this sharply, in degrees: more = fewer lines, 180 = none.</summary>
    public const float FoldCreaseDegrees = 45f;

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

    // ================================================================ the HUD (02-interface.md; the Gauges and SkillSeal specimens), at 1080p

    /// <summary>
    /// How big the health, stamina and stun gauges are drawn: track length per point, each stroke's half height, and the paper
    /// band behind it (its margin round the stroke and its ink edge; 0: the specimen's hair track and end tick instead).
    /// </summary>
    public readonly struct GaugeLook
    {
        public readonly string Name;
        public readonly float PxPerPoint, HpHalf, ThinHalf, BandInset, BandEdge;

        public GaugeLook(string name, float pxPerPoint, float hpHalf, float thinHalf, float bandInset, float bandEdge)
        {
            Name = name;
            PxPerPoint = pxPerPoint;
            HpHalf = hpHalf;
            ThinHalf = thinHalf;
            BandInset = bandInset;
            BandEdge = bandEdge;
        }
    }

    /// <summary>The Gauges specimen's own sizes: 2.6 px a point (Q16), stroke-brush health, stroke-contour stamina, a hair track.</summary>
    public static readonly GaugeLook GaugesSpecimen = new("as built", 2.6f, StrokeBrush.Px / 2, StrokeContour.Px / 2, 0f, 0f);
    /// <summary>Half way to <see cref="GaugesBig"/>.</summary>
    public static readonly GaugeLook GaugesHalfWay = new("half way", 3.3f, 8f, 3.5f, Space1.Px, StrokeHair.Px);
    /// <summary>
    /// Chan, 2026-12-21: "a bit too small and hard to read, need to increase their width and length, and maybe give some more
    /// highlights so they stand out just a bit more". Longer (4 px a point, half as long again), taller strokes (20 px health,
    /// 10 px stamina and stun), each on a paper band (space-1 round it) with a stroke-line ink edge and cut corners
    /// (radius-none: gauges), so it stands off the room behind. The game's default.
    /// </summary>
    public static readonly GaugeLook GaugesBig = new("bigger", 4f, 10f, 5f, Space1.Px, StrokeLine.Px);
    /// <summary>The longest track (Q16: past it, both fighters' tracks scale down together).</summary>
    public const float GaugeTrackMax = 800f;
    /// <summary>The health row's centre from the top (level for both fighters), and the space between the gauge rows.</summary>
    public const float GaugeHpY = 136f, GaugeRowGap = 24f;
    /// <summary>Half the height of a hair track's end tick (the specimen look only): on health, on stamina and stun.</summary>
    public const float HpTickHalf = 9f, ThinTickHalf = 6f;
    /// <summary>A stroke starts this far before its track (Gauges specimen: 185 against 188).</summary>
    public const float StrokeLead = 3f;
    /// <summary>A Qi bead: its radius, the step between beads, the first one's centre in from the track's start (Gauges specimen).</summary>
    public const float BeadRadius = 9f, BeadPitch = 26f, BeadInset = 12f;
    /// <summary>The dry end of the HP stroke (recent damage) wears away over this long (02-interface.md: about half a second).</summary>
    public const float DryEndSeconds = 0.5f;
    /// <summary>A stroke draws in over this many frames; a stamp (a bead that fills) lands in this many (README.md Motion: 12-18, 5-7).</summary>
    public const int StrokeDrawFrames = 15, StampFrames = 6;
    /// <summary>A bead that fills lands from this much bigger, with no bounce (the "pop", Chan 2026-12-21).</summary>
    public const float StampStartScale = 1.35f;
    /// <summary>A seal is 72 px (02-interface.md); the gap down the rack; the corner bead; the held frame's margin (SkillSeal specimen).</summary>
    public const float SealSize = 72f, SealGap = 14f, SealBeadRadius = 7f, SealHeldMargin = 7f;
    /// <summary>A face-button glyph's ring and the mark inside it; a shoulder or key glyph's box (SkillSeal specimen).</summary>
    public const float GlyphRadius = 12f, GlyphMark = 5f, KeyBoxWidth = 34f, KeyBoxHeight = 22f;
    /// <summary>The dashed square of an empty slot: dash and gap (SkillSeal specimen: 4 5).</summary>
    public const float EmptyDash = 4f, EmptyGap = 5f;
    /// <summary>How wide the event lines run under your gauges, and the chain counter's column at the right edge.</summary>
    public const float EventLineWidth = 760f, ChainColumnWidth = 320f;

    /// <summary>A paper edge round ink text on screen (the HUD and the F9 playtest text), so it reads over the black racks (pixels).</summary>
    public const int PlaytestTextEdge = 6;

    /// <summary>The pause and run screens' backing until phase 7 turns them into the Ink page: ink, a little see-through as before.</summary>
    public static readonly Color MenuBack = new(Ink.Paper, 0.8f);

    /// <summary>
    /// Node group for the frame check (scripts/fight-shots.bat): a signal (a gauge, a seal) may carry a pigment.
    /// </summary>
    public const string SignalGroup = "brand_signal";
}
