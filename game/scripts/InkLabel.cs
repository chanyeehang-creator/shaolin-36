using System.Text.RegularExpressions;
using Godot;

namespace Shaolin36.Game;

/// <summary>
/// A line of the playtest text, set in ink so it can be read on paper (docs/visual-update-plan.md, phase 1). A stopgap until
/// phase 6 draws the real HUD: the colours written into the text (made for a dark screen) are left out, except on the gauges'
/// bars (█), which keep theirs until then.
/// </summary>
public partial class InkLabel : RichTextLabel
{
    private static readonly Regex Coloured = new(@"\[color=[^\]]*\](?!█)(.*?)\[/color\]", RegexOptions.Singleline);
    private static readonly Regex Backed = new(@"\[/?bgcolor[^\]]*\]");

    private string _given = "";

    /// <summary>The text as written, colours and all; it shows in ink.</summary>
    public new string Text
    {
        get => _given;
        set
        {
            if (value == _given) return;
            _given = value;
            base.Text = OnPaper(value);
        }
    }

    private static string OnPaper(string text) => Coloured.Replace(Backed.Replace(text, ""), "$1");
}
