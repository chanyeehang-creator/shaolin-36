using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;
using Shaolin36.Core.Combat;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The arena's side of the fight HUD (phase 6): fills <see cref="FightHud"/> every frame, writes the event line in the game's
/// voice (04-voice.md), and keeps the old playtest text behind F9 (Q12: off by default).
/// </summary>
public partial class Arena
{
    private FightHud _hud = null!;
    private readonly HudView _hudView = new();

    /// <summary>The playtest text (status, pad, help, the numbers by the gauges, the brain's intent) is on (F9).</summary>
    private bool _debugText;

    /// <summary>The voiced event line and when it goes (it is removed, not faded: README.md Motion).</summary>
    private string _voice = "";
    private ulong _voiceUntilMsec;

    /// <summary>Roaming at a door: what is behind it, up for as long as you stand there.</summary>
    private string _doorLine = "";

    /// <summary>How long a voiced line stays up when nothing replaces it.</summary>
    private const ulong VoiceHoldMsec = 2000;

    /// <summary>The seals' glyphs follow the last device touched.</summary>
    private GlyphSet _glyphs = GlyphSet.Keyboard;

    private void BuildHud(CanvasLayer layer)
    {
        _hud = new FightHud();
        layer.AddChild(_hud);
        layer.MoveChild(_hud, 0);   // under the playtest text and the menus
        // A pad that is plugged in starts the glyphs on the pad's.
        if (Input.GetConnectedJoypads().Count > 0) _glyphs = GlyphSet.PlayStation;
    }

    /// <summary>One line in the game's voice under your gauges, held for <see cref="VoiceHoldMsec"/> unless another replaces it.</summary>
    private void Say(string line)
    {
        if (line.Length == 0) return;
        _voice = line;
        _voiceUntilMsec = Time.GetTicksMsec() + VoiceHoldMsec;
    }

    private void ToggleDebugText()
    {
        _debugText = !_debugText;
        Say(Words.Of(_debugText ? "say.playtest_on" : "say.playtest_off"));
    }

    /// <summary>Called from <see cref="DrawText"/> once a drawn frame: what the HUD shows.</summary>
    private void UpdateHud()
    {
        foreach (var c in new Control[] { _status, _event, _pad, _help }) c.Visible = _debugText;
        _chainLabel.Visible &= _debugText;
        var v = _hudView;
        v.Shown = !RunScreenUp && !_menuOpen;
        v.ShowThem = !RunRoaming;
        v.ShowSeals = !RunRoaming;
        v.Numbers = _debugText;
        v.Glyphs = ShotGlyphs ?? _glyphs;
        Fill(v.You, _duel.One, seals: true);
        // A cleared chamber (and chamber 0) shows the run's own HP and Qi; stamina is live (Chan, 2026-12-22).
        if (RunRoaming)
        {
            v.You.Hp = _run.Hp;
            v.You.MaxHp = _run.MaxHp;
            v.You.Qi = _run.Qi;
            v.You.MaxQi = _run.MaxQi;
        }
        Fill(v.Them, _duel.Two, seals: false);
        v.Rank = UsingDummy || RunRoaming ? "" : RankOf(RunFighting ? RunBrainStyle.Id : _brains.Styles[_opponentMode].Id);
        v.Name = UsingDummy ? Words.Of("word.dummy") : "";
        foreach (var seal in v.Seals) FillSeal(seal, _duel.One);
        if (_voice.Length > 0 && Time.GetTicksMsec() > _voiceUntilMsec) _voice = "";
        v.EventLine = RunRoaming && _doorLine.Length > 0 ? _doorLine : _voice;
        _hud.Show(v);
    }

    /// <summary>The opponent's rank (04-voice.md Terms): 弟子, 武僧, 方丈.</summary>
    private static string RankOf(string brainId) => brainId switch
    {
        "novice" => Words.Of("rank.disciple"),
        "thin" => Words.Of("rank.disciple"),              // (the thin mob: his own name is Chan's to give)
        "monk" => Words.Of("rank.monk"),
        "skillful" => Words.Of("rank.monk"),              // (the skillful enemy: his own name is Chan's to give)
        "master" => Words.Of("rank.abbot"),
        _ => "",
    };

    private void Fill(HudGauges g, Fighter f, bool seals)
    {
        g.Hp = f.Hp;
        g.MaxHp = f.MaxHp;
        g.Stamina = f.Stamina;
        g.MaxStamina = f.MaxStamina;
        g.Exhausted = f.IsExhausted;
        g.Stun = f.StunGauge;
        g.MaxStun = f.MaxStunGauge;
        g.DizzyLeft = f.DizzyFramesLeft;
        g.DizzyFrames = f.StunRules?.DizzyFrames ?? 0;
        g.Qi = f.Qi;
        g.MaxQi = f.MaxQi;
        g.Words.Clear();
        // With seals on screen, 封, 封内 and 禁擒 strike them through (Q13); the opponent has none, so it gets the words.
        if (!seals)
        {
            Word(g, f.SealedFrames, "sealed");
            Word(g, f.NeigongSealedFrames, "inner_sealed");
            Word(g, f.NoGrabFrames, "no_grabs");
        }
        Word(g, f.CrippledFrames, "locked");
        Word(g, f.PetrifiedFrames, "petrified");
        Word(g, f.BlindedFrames, "blinded");
        Word(g, f.AttackDownFrames, "attack_down");
        Word(g, f.DefenseDownFrames, "defense_down");
        Word(g, f.IsBuffed ? f.BuffFramesLeft : 0, "empowered");
        Word(g, f.ArmorBuffFrames, "armored");
        Word(g, f.HasteFrames, "swift");
    }

    /// <summary>A status word while <paramref name="frames"/> is above 0, with its seconds when the numbers are on (F9).</summary>
    private void Word(HudGauges g, int frames, string status)
    {
        if (frames <= 0) return;
        var word = Words.Of("status." + status);
        g.Words.Add(_debugText ? $"{word} {Seconds(frames)}" : word);
    }

    /// <summary>The category characters cut into the seals (02-interface.md).</summary>
    private static string MarkOf(Category c) => c switch
    {
        Category.Waigong => "外",
        Category.Neigong => "内",
        Category.Qinggong => "轻",
        Category.Dianxue => "点",
        Category.Fangshen => "防",
        Category.Qinna => "擒",
        _ => "炼",
    };

    private void FillSeal(HudSeal seal, Fighter f)
    {
        var t = PlayerLoadout[seal.Slot];
        seal.Empty = t == null;
        if (t == null) return;
        seal.Mark = MarkOf(t.Category);
        seal.Sealed = f.IsSealedFrom(t);
        seal.Short = !seal.Sealed && !f.CanAfford(t);
        seal.Held = f.Slot == seal.Slot && f.State.IsInMove();
        seal.Bead = !t.CanEmpower ? SealBead.None : QiIcons.FullPart(f.Qi) >= t.EmpowerQi ? SealBead.QiReady : SealBead.QiWanting;
    }

    // ---------------------------------------------------------------- the event line in the game's voice

    /// <summary>
    /// A hit in the game's voice (04-voice.md): short, present tense, no exclamation marks, nothing the screen already shows
    /// (no damage: the health stroke shows it; no debuffs: the seals and the status words show them). Empty for a plain hit.
    /// </summary>
    private static string Voice(HitEvent hit)
    {
        bool mine = hit.Attacker == Side.One;
        // "you" when it happens to you (or you do it), "it" for the opponent.
        switch (hit.Grab)
        {
            case GrabPhase.TooHeavy: return Words.Told("say.too_firm", !mine);
            case GrabPhase.Broken: return Words.Told("say.broke_free", mine);
            case GrabPhase.Released: return Words.Told("say.slip_free", !mine);
            case GrabPhase.Caught:
                bool throughParry = hit.DefenderTechnique != null && hit.DefenderTechnique.Category == Category.Fangshen;
                return throughParry ? Words.Of("say.grab_passes") : Words.Told("say.caught", !mine);
            case GrabPhase.Strike: return hit.KnockedDown ? Words.Told("say.down", !mine) : "";
            case GrabPhase.Thrown: return hit.KnockedDown ? Words.Told("say.thrown_down", !mine) : Words.Of("say.thrown");
        }
        if (hit.Wall) return Words.Told(hit.Knelt ? "say.wall_kneel" : "say.wall", !mine);
        if (hit.Wave)
            return hit.Guarded ? Words.Of("say.wave_guarded") : hit.HitstunFrames == 0 ? Words.Of("say.wave_armor") : Words.Told("say.wave", !mine);
        if (hit.Parry == ParryOutcome.PerfectParry) return Words.Told("say.parry", !mine);
        if (hit.Guarded) return Words.Of("say.guarded");
        if (hit.JustDodged) return Words.Told("say.dodge", !mine);
        if (hit.Parry == ParryOutcome.Parried) return Words.Of("say.blocked");
        switch (hit.Clash)
        {
            case ClashOutcome.BothRecoil: return Words.Of("say.clash_recoil");
            case ClashOutcome.EnergyCancel: return Words.Of("say.clash_energy");
            case ClashOutcome.PerfectClash: return Words.Told("say.clash_perfect", mine);
            case ClashOutcome.TargetWins: return Words.Of(mine ? "say.clash_lost" : "say.clash_won");
        }
        if (hit.Swept) return Words.Told("say.swept", !mine);
        if (hit.FellForward) return Words.Told("say.down", !mine);
        if (hit.Afflictions is { BlindFrames: > 0 }) return Words.Told("say.blinded", !mine);
        if (hit.Dizzied) return Words.Told("say.dizzy", !mine);
        if (mine && hit.Stumbled) return Words.Of("say.stumbles");
        if (mine && hit.PoiseHeld) return Words.Of("say.firm");
        if (hit.Clash == ClashOutcome.StrikerWins) return Words.Of(mine ? "say.clash_won" : "say.clash_lost");
        return "";
    }

    /// <summary>A move the player pressed but can't use, in the voice: sealed, or "0.5 ● short."</summary>
    private static string VoiceBlocked(Fighter f, Technique t) =>
        f.IsSealedFrom(t) ? Words.Of("say.sealed") : f.Qi < t.QiCost ? Words.Fill("say.short", QiText.Of(t.QiCost - f.Qi)) : "";

    /// <summary>The chain counter (Q14): your chain's numbers (a Qi link marked with the bead) and the hits in a row.</summary>
    private void FillChain(Fighter f, bool show)
    {
        _hudView.ShowChain = show;
        if (!show) return;
        _hudView.Chain = string.Join(" › ", f.Chain.Select(l => (l.QiChain ? QiText.Bead : "") + l.Number));
        _hudView.Hits = _comboShown;
    }
}
