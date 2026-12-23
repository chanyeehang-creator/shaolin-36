using System.Collections.Generic;
using Shaolin36.Core.Fighters;

namespace Shaolin36.Game;

/// <summary>Which menu screen is up (phase 8a; brand menus/).</summary>
public enum MenuScreen
{
    None,
    /// <summary>The title (menus/01, Q23: New Run and Quit) on the Ink page, the hero standing behind it.</summary>
    Title,
    /// <summary>The run's pause (menus/09) on the Ink page: the rows, the bagua with your seals, your buttons.</summary>
    Pause,
    /// <summary>"Choose one." (menus/07 and 08): the rows, the plate beside them, the confirm step in the plate.</summary>
    Choose,
    /// <summary>"Choose a button." (menus/04): the new technique's seal, the bagua's empty places.</summary>
    Place,
    /// <summary>The chamber card before a fight: 第二房 down the plate, a tip (the view's Line) and the seal.</summary>
    Card,
    /// <summary>The end of a run: defeat on the Ink page, victory on paper.</summary>
    Verdict,
}

/// <summary>The little picture at a row's left (menus/07): a gauge's stroke, a Qi bead, a seal or an option's letter.</summary>
public enum RowIcon { None, HpStroke, StaminaStroke, QiBead, Seal, Letter }

/// <summary>One row of a list.</summary>
public sealed class MenuRow
{
    public string Text = "";
    /// <summary>A small value beside the text (pause: 开, 关). The choice menus' rows are a mark and a name alone.</summary>
    public string Right = "";
    public RowIcon Icon;
    /// <summary>The seal's character or the option's letter.</summary>
    public string Mark = "";
}

/// <summary>
/// The box beside a choice menu's rows: the focused one's description, or the gauges it raises, now and after. Nothing the row
/// already says (Chan, 2026-12-22).
/// </summary>
public sealed class MenuDetail
{
    public string Body = "";
    /// <summary>The gauges this raises (the Elixirs raise two): which, its maximum now, and after.</summary>
    public readonly List<(RowIcon gauge, int now, int after)> Gauges = new();
}

/// <summary>A button prompt at the bottom right: the pad's glyph or the key's name, and what it does.</summary>
public readonly struct MenuPrompt
{
    public readonly Slot Pad;
    public readonly string Key, Text;

    public MenuPrompt(Slot pad, string key, string text)
    {
        Pad = pad;
        Key = key;
        Text = text;
    }
}

/// <summary>One place on the bagua (menus/04 and 09): its button, and the technique on it if any.</summary>
public sealed class BaguaPlace
{
    public Slot Slot;
    public bool Empty = true;
    public string Mark = "", Name = "";
    /// <summary>Skill levels taken (Lv), 0 for none.</summary>
    public int Level;
}

/// <summary>Everything a menu screen shows; the arena fills it, <see cref="MenuPage"/> draws it.</summary>
public sealed class MenuView
{
    public MenuScreen Screen;
    public Shaolin36.Game.Brand.Theme Page;
    public GlyphSet Glyphs;

    /// <summary>The small capital line over the title (sys-label, ink-faded), the title, and a line under it.</summary>
    public string Kicker = "", Title = "", Line = "";

    public readonly List<MenuRow> Rows = new();
    /// <summary>The focused row (the cinnabar dot and the brush underline), or -1.</summary>
    public int Focus = -1;

    public MenuDetail? Detail;

    /// <summary>The confirm step (menus/08) in the plate: its question and line; Confirm focused, or Back.</summary>
    public string Ask = "", AskLine = "";
    public bool AskBack;

    public readonly List<MenuPrompt> Prompts = new();

    /// <summary>The bagua (pause and choosing a button), in <see cref="Slots.All"/> order.</summary>
    public readonly BaguaPlace[] Places = new BaguaPlace[Slots.All.Length];

    /// <summary>The pause's list of your buttons: the focused one while browsing Techniques, or -1.</summary>
    public int ListFocus = -1;

    /// <summary>Lines in the left column under the rows (pause: you, or the focused technique's levels).</summary>
    public readonly List<string> Notes = new();
    public string NotesHeading = "";

    /// <summary>
    /// The focused technique's command list, in the bagua's place while browsing Techniques (Chan, 2026-12-23): its name, and a
    /// line per command, the presses and any special effect. Empty: the bagua shows.
    /// </summary>
    public string CommandsOf = "";
    public readonly List<Shaolin36.Core.Data.Command> Commands = new();

    /// <summary>The technique being put on a button (Place): its seal's character and its name.</summary>
    public string NewMark = "", NewName = "";

    public MenuView()
    {
        for (int i = 0; i < Places.Length; i++) Places[i] = new BaguaPlace { Slot = Slots.All[i] };
    }
}
