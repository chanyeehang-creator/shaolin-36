using Godot;
using Shaolin36.Core.Feel;

namespace Shaolin36.Game;

/// <summary>
/// The Ink theme (phase 7; README.md:32, 02-interface.md:49-51): the page inverts while paused, on the run's defeat screen, for a
/// perfect clash's freeze and for a KO's first frames, with a hard cut in and a hard cut out. The 3D world is turned over by a
/// screen pass (ink_invert.gdshader) under the HUD; the HUD draws itself in the tokens' Ink values; the menus above are phase 8's.
/// <para>
/// Flashes (the clash and the KO) come at most once a second (Q27), and none at all with reduce flashing on (F11, saved for the
/// next launch). Pause and defeat hold, so they always invert.
/// </para>
/// </summary>
public partial class Arena
{
    private const string InvertShaderPath = "res://art/shaders/ink_invert.gdshader";
    private const string SettingsPath = "user://settings.cfg";
    private const string SettingsSection = "accessibility";
    private const string ReduceFlashingKey = "reduce_flashing";

    private ColorRect _inkPass = null!;
    private bool _inkClash;          // a perfect clash's freeze is inverting the page
    private int _inkKoFrames;        // drawn frames the KO keeps the page inverted
    private long _inkFlashFrame = long.MinValue / 2;   // the physics frame the last flash began on

    /// <summary>The page held in Ink, for timing the pass (the perf_ink probe).</summary>
    internal bool ShotInkHeld { get; set; }

    /// <summary>The frame check's mask picture: its flat mask colours must not be turned over.</summary>
    internal bool ShotNoInkPass { get; set; }

    /// <summary>Perfect clashes and knockouts don't invert the page (F11; saved in user://settings.cfg).</summary>
    public bool ReduceFlashing { get; set; }

    /// <summary>The theme the page is in this frame.</summary>
    private Brand.Theme PageTheme =>
        ShotInkHeld || (_menuOpen && !TitleUp) || (RunScreenUp && _run.Phase == Shaolin36.Core.Runs.RunPhase.Defeat) || InkFlashing ? Brand.Theme.Ink : Brand.Theme.Paper;

    private bool InkFlashing => (_inkClash && _clock.IsFrozen) || _inkKoFrames > 0;

    /// <summary>The screen pass, on a layer just under the HUD's (so the HUD and menus are never turned pixel by pixel).</summary>
    private void BuildInkPass(CanvasLayer hudLayer)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(InvertShaderPath) };
        var neutralPaper = new Vector3[Brand.InkNeutrals.Length];
        var neutralInk = new Vector3[Brand.InkNeutrals.Length];
        var at = new float[Brand.InkNeutrals.Length];
        var first = Rgb(Brand.InkNeutrals[0].Paper);
        var axis = Rgb(Brand.InkNeutrals[^1].Paper) - first;
        for (int i = 0; i < Brand.InkNeutrals.Length; i++)
        {
            neutralPaper[i] = Rgb(Brand.InkNeutrals[i].Paper);
            neutralInk[i] = Rgb(Brand.InkNeutrals[i].Ink);
            at[i] = Mathf.Clamp((neutralPaper[i] - first).Dot(axis) / axis.Dot(axis), 0f, 1f);
        }
        var pigmentPaper = new Vector3[Brand.InkPigments.Length];
        var pigmentInk = new Vector3[Brand.InkPigments.Length];
        for (int i = 0; i < Brand.InkPigments.Length; i++)
        {
            pigmentPaper[i] = Rgb(Brand.InkPigments[i].Paper);
            pigmentInk[i] = Rgb(Brand.InkPigments[i].Ink);
        }
        material.SetShaderParameter("neutral_paper", neutralPaper);
        material.SetShaderParameter("neutral_ink", neutralInk);
        material.SetShaderParameter("neutral_at", at);
        material.SetShaderParameter("pigment_paper", pigmentPaper);
        material.SetShaderParameter("pigment_ink", pigmentInk);
        material.SetShaderParameter("match_tolerance", Brand.InkMatchTolerance);

        var layer = new CanvasLayer { Layer = hudLayer.Layer - 1 };
        AddChild(layer);
        _inkPass = new ColorRect { Material = material, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _inkPass.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_inkPass);
        ReduceFlashing = LoadReduceFlashing();
    }

    private static Vector3 Rgb(Color c) => new(c.R, c.G, c.B);

    /// <summary>After a tick: a perfect clash inverts the page for its freeze, a KO for its first frames (feel kit on, F3).</summary>
    private void InkFlashFrom(System.Collections.Generic.IReadOnlyList<FeelCue> cues)
    {
        if (!_feelOn || ReduceFlashing) return;
        foreach (var cue in cues)
        {
            bool clash = cue.Event == FeelEvent.PerfectClash, ko = cue.Event == FeelEvent.Ko;
            if ((clash || ko) && cue.Row.HitStopFrames > 0)
            {
                TryInkFlash(ko, cue.Row.HitStopFrames);
                return;
            }
        }
    }

    /// <summary>
    /// Inverts the page for a clash's freeze or a KO's <paramref name="koFrames"/>, unless the last flash began under a second
    /// ago (Q27). The KO has no freeze of its own (the fight is over, so it goes straight into its slowdown): it inverts for as
    /// many drawn frames as its hit-stop would have been. False if refused.
    /// </summary>
    private bool TryInkFlash(bool ko, int koFrames)
    {
        if (_physicsFrame - _inkFlashFrame < Brand.InkFlashGapFrames) return false;
        _inkFlashFrame = _physicsFrame;
        if (ko) _inkKoFrames = koFrames;
        else _inkClash = true;
        return true;
    }

    /// <summary>Each physics frame the fight runs: the KO's inverted frames count down; a clash's ends with its freeze.</summary>
    private void InkFlashTick()
    {
        if (_inkKoFrames > 0) _inkKoFrames--;
        if (_inkClash && !_clock.IsFrozen) _inkClash = false;
    }

    /// <summary>A new fight: no flash carries over.</summary>
    private void InkFlashReset()
    {
        _inkClash = false;
        _inkKoFrames = 0;
    }

    /// <summary>Once a drawn frame: the pass on or off and the HUD's colours, a hard cut either way.</summary>
    private void UpdatePage()
    {
        var theme = PageTheme;
        bool ink = theme == Brand.Theme.Ink && !ShotNoInkPass;
        if (_inkPass.Visible != ink) _inkPass.Visible = ink;
        _hud.Page = theme;
    }

    private void ToggleReduceFlashing()
    {
        ReduceFlashing = !ReduceFlashing;
        if (ReduceFlashing) InkFlashReset();
        SaveReduceFlashing(ReduceFlashing);
        if (_menuOpen) RefreshMenu();   // the pause screen shows the switch
        Say(ReduceFlashing
            ? "Reduce flashing on: clashes and knockouts no longer invert the screen. F11 turns it off."
            : "Reduce flashing off. F11 turns it on.");
    }

    private static bool LoadReduceFlashing()
    {
        var config = new ConfigFile();
        return config.Load(SettingsPath) == Error.Ok && (bool)config.GetValue(SettingsSection, ReduceFlashingKey, false);
    }

    private static void SaveReduceFlashing(bool on)
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);   // keep anything else saved there
        config.SetValue(SettingsSection, ReduceFlashingKey, on);
        config.Save(SettingsPath);
    }
}
