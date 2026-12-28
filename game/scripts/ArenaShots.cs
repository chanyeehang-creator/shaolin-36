using System.Linq;
using System;
using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>Both fighters' buttons and sticks for one tick, from a <see cref="FightShots"/> script.</summary>
internal readonly struct ShotInput
{
    public readonly SlotInput One, Two;
    public readonly MoveInput OneWalk, TwoWalk;

    public ShotInput(SlotInput one, MoveInput oneWalk, SlotInput two, MoveInput twoWalk)
    {
        One = one;
        OneWalk = oneWalk;
        Two = two;
        TwoWalk = twoWalk;
    }

    public static readonly ShotInput None = new(SlotInput.None, MoveInput.None, SlotInput.None, MoveInput.None);
}

/// <summary>
/// The arena's hooks for <see cref="FightShots"/> (scripts\fight-shots.bat, the visual update's pictures): a script plays both
/// fighters instead of the pad, keyboard and brain, and the fight can be held still while a frame is filmed. Look only: the
/// fight itself runs exactly as in play.
/// </summary>
public partial class Arena
{
    /// <summary>Both fighters' input each tick, instead of the pad, keyboard and brain (null: play as usual). Real input is ignored.</summary>
    internal Func<Duel, ShotInput>? Script { get; set; }

    /// <summary>The practice opponent's Qi at the start (null: the rules' own), for a shot of a Qi strike.</summary>
    internal int? ShotFoeQi { get; set; }

    /// <summary>A film's or the camera studio's fighters start with the Qi their given move costs (铁砂掌), so it comes out.</summary>
    internal int? ShotQi { get; private set; }
    internal int? ShotFoeMoveQi { get; private set; }

    /// <summary>The model the opponent wears whatever style it fights with (a new enemy, before the sheets have his row).</summary>
    internal string? ShotFoeTier { get; set; }

    /// <summary>A camera that follows the fight, for pictures and speed tests: where it is, what it looks at and its field of view,
    /// from where you stand, where the opponent stands, the way from you to them and your right. Null: the game's.</summary>
    internal Func<Vector3, Vector3, Vector3, Vector3, (Vector3 Eye, Vector3 Look, float Fov)>? ShotView { get; set; }

    /// <summary>The camera beside the two fighters, both whole in the picture, instead of behind you (the line-up shots).</summary>
    internal bool ShotSideOn { get; set; }

    /// <summary>The fight's camera turned round to face you, as far from you as ever, with the opponent out of the picture: how
    /// your front reads at the size a fight shows you.</summary>
    internal bool ShotFromAhead { get; set; }

    private void FromAhead(Vector3 me, ref Vector3 spot, ref Vector3 look)
    {
        _opponent.Visible = false;
        spot = new Vector3(2 * me.X - spot.X, spot.Y, 2 * me.Z - spot.Z);
        look = new Vector3(2 * me.X - look.X, look.Y, 2 * me.Z - look.Z);
    }

    /// <summary>The camera round the opponent alone: the degrees round from their front (to their left), how far off and how high
    /// the spot it looks at is (metres).</summary>
    internal (float Degrees, float Off, float High)? ShotRoundFoe { get; set; }

    private void RoundFoe((float Degrees, float Off, float High) round, Vector3 me, Vector3 them, out Vector3 spot, out Vector3 look)
    {
        _player.Visible = _playerLines.Visible = _playerShadow.Visible = false;
        float size = _opponent.Scale.Y;
        var front = (me - them) with { Y = 0 };
        look = them with { Y = round.High * size };
        spot = look + front.Normalized().Rotated(Vector3.Up, Mathf.DegToRad(round.Degrees)) * round.Off * size;
    }

    /// <summary>
    /// Only you, seen from <c>Degrees</c> round you (0 = from in front), <c>Off</c> metres away and looking at <c>High</c>: to check
    /// the hero's drawing in a move. Null: the game's camera.
    /// </summary>
    internal (float Degrees, float Off, float High)? ShotRoundMe { get; set; }

    private void RoundMe((float Degrees, float Off, float High) round, Vector3 me, Vector3 them, out Vector3 spot, out Vector3 look)
    {
        _opponent.Visible = _opponentLines.Visible = _opponentShadow.Visible = false;
        var front = (them - me) with { Y = 0 };
        look = me with { Y = round.High };
        spot = look + front.Normalized().Rotated(Vector3.Up, Mathf.DegToRad(round.Degrees)) * round.Off;
    }

    /// <summary>The room to build whatever the chamber, for its pictures (null: the chamber's own, <see cref="RoomWanted"/>).</summary>
    internal ChamberRoom.RoomKind? ShotRoom { get; private set; }

    /// <param name="big">On the mini boss's and the boss's floor (boss_arena_width).</param>
    internal void ShotBuildRoom(ChamberRoom.RoomKind kind, bool big = false)
    {
        ShotRoom = kind;
        if (big)
        {
            _duel.ArenaWidthCm = _rules.BossArenaWidth;
            BuildFloor(_duel.ArenaWidthCm);   // (the chamber with it)
            return;
        }
        BuildRoom(_floorWidthCm, RoomExits);
    }

    /// <summary>The run's chamber as it stands: its enemy's tier, its room, its floor (cm), and what is wrong with them ("" if nothing).</summary>
    internal (EnemyTier? Tier, ChamberRoom.RoomKind Room, int Floor, string Wrong) ShotChamber()
    {
        var tier = _run.Chamber == 0 ? (EnemyTier?)null : _run.Enemy!.Tier;
        var (room, floor) = tier switch
        {
            EnemyTier.Rare => (ChamberRoom.RoomKind.MoonGate, _rules.ArenaWidth),
            EnemyTier.Miniboss => (ChamberRoom.RoomKind.BuddhaHall, _rules.BossArenaWidth),
            EnemyTier.Boss => (ChamberRoom.RoomKind.Summit, _rules.BossArenaWidth),
            _ => (ChamberRoom.RoomKind.ScriptureHall, _rules.ArenaWidth),
        };
        string wrong = _room!.Kind != room ? $"the room should be {room}"
            : _floorWidthCm != floor || _duel.ArenaWidthCm != floor || Mathf.RoundToInt(_room.Half * 200) != floor ? $"the floor should be {floor} (duel {_duel.ArenaWidthCm}, room {_room.Half * 200:0})"
            : _room.Exits != _run.ExitDoorCount ? $"{_room.Exits} doors, not {_run.ExitDoorCount}" : "";
        return (tier, _room.Kind, _floorWidthCm, wrong);
    }

    /// <summary>Who the run's enemy is (its brains.csv row; "" before the first fight).</summary>
    internal string ShotRunBrain => _run.Chamber == 0 ? "" : _run.Enemy!.BrainId;

    internal float ShotSolid => _room!.ShotSolid;
    internal Vector3 ShotCameraAt => _camera.GlobalPosition;

    /// <summary>Moves the fighters without placing the camera anew: it follows as in play.</summary>
    internal void ShotMove((int x, int z) you, (int x, int z) foe)
    {
        ShotStand(you, foe);
        _cameraPlaced = true;
    }

    /// <summary>The summit courtyard with its sky or without (for the speed test).</summary>
    internal void ShotSky(bool shown) => _room!.SkyShown = shown;

    /// <summary>A free camera (where it is, what it looks at; metres), for a close look at the room.</summary>
    internal (Vector3 Eye, Vector3 Look)? ShotLook { get; set; }

    private static void SideOn(Vector3 me, Vector3 them, Vector3 right, out Vector3 spot, out Vector3 look)
    {
        look = (me + them) / 2 + Vector3.Up * 0.95f;
        spot = look + right * 3.1f + Vector3.Up * 0.35f;
    }

    /// <summary>The seals' glyphs in a shot (null: the last device used, as in play; a pad plugged in would pick its glyphs).</summary>
    internal GlyphSet? ShotGlyphs { get; set; }

    /// <summary>
    /// The HUD scenes (phase 6): you lose <paramref name="hpLost"/> HP and <paramref name="staminaLost"/> stamina and hold
    /// <paramref name="qi"/> Qi (tenths of an icon); the opponent loses <paramref name="foeHpLost"/> HP and
    /// <paramref name="foeStunLost"/> stun; <paramref name="sealYou"/>: your 外功 is sealed (点穴), and a few statuses for the words.
    /// </summary>
    internal void ShotHudState(int hpLost, int staminaLost, int qi, int foeHpLost, int foeStunLost, bool sealYou = false, bool statuses = false)
    {
        var you = _duel.One;
        var foe = _duel.Two;
        if (hpLost > 0) you.TakeHit(hpLost, 0);
        if (staminaLost > 0) you.LoseStamina(staminaLost);
        // Run dry, some breath is back but not enough: the stroke shows hollow, as while exhausted in play.
        if (you.IsExhausted) you.GainStamina(you.MaxStamina / 4);
        you.LoseQi(you.Qi);
        if (qi > 0) you.GainQi(qi);
        if (foeHpLost > 0) foe.TakeHit(foeHpLost, 0);
        if (foeStunLost > 0) foe.TakeStunDamage(foeStunLost);
        if (sealYou) you.Seal(600);
        if (!statuses) return;
        you.WeakenAttack(600, _rules.AttackDownPct);
        foe.Cripple(600);
        foe.WeakenDefense(600, _rules.DefenseDownPct);
    }

    /// <summary>No ticks while true (the frame being filmed); the screen still draws.</summary>
    internal bool HoldStill { get; set; }

    /// <summary>Called after every physics frame, ticked or not.</summary>
    internal Action? Ticked { get; set; }

    internal Duel ShotDuel => _duel;
    internal FeelClock ShotClock => _clock;
    internal Node3D ShotPlayer => _player;
    internal Node3D ShotOpponent => _opponent;
    internal CanvasLayer ShotHud => _hudLayer;
    /// <summary>The pigment of the opponent's emblem (Brand.cs, one allowed per model), or "" for none.</summary>
    internal string ShotEmblem => _opponentModel is { Visible: true } m ? m.Look.Emblem?.Name ?? "" : "";
    internal Godot.Environment ShotEnvironment => _world;

    /// <summary>
    /// The practice arena against <paramref name="brainId"/> (brains.csv), the 3D models on; <paramref name="put"/>: a move put
    /// on one of your buttons first; <paramref name="foePut"/>: one on the opponent's.
    /// </summary>
    /// <summary>A scene is being filmed: the practice opponent keeps the moves the scene gives it.</summary>
    internal bool ShotFilming;

    internal void ShotPractice(string brainId, (Slot slot, string id)? put = null, (Slot slot, string id)? foePut = null)
    {
        ShotFilming = true;
        if (put is { } p) _playerLoadout.Assign(p.slot, Find(p.id));
        if (foePut is { } q) _dummyLoadout.Assign(q.slot, Find(q.id));
        static int? Needed(int cost) => cost > 0 ? cost : null;
        ShotQi = put is { } mine ? Needed(Find(mine.id).QiCost) : null;
        ShotFoeMoveQi = foePut is { } its ? Needed(Find(its.id).QiCost) : null;
        if (_runMode) ToggleRunMode();
        int at = -1;
        for (int i = 0; i < _brains.Styles.Count; i++)
            if (_brains.Styles[i].Id == brainId) at = i;
        if (brainId == "dummy") at = _brains.Styles.Count;
        if (at < 0) throw new ArgumentException($"brains.csv has no '{brainId}'");
        _opponentMode = at;
        NewDuel();
        ShowModel(true);
    }

    /// <summary>Your <paramref name="id"/> at the skill levels <paramref name="options"/> ("AAB": Lv1 A, Lv2 A, Lv3 B).</summary>
    internal void ShotLevels(string id, string options)
    {
        var move = Find(id);
        _playerLoadout.ClearPicks(move);
        for (int level = 1; level <= options.Length; level++) _playerLoadout.AddPick(move, _run.Upgrades.At(id, level)[options[level - 1] == 'B' ? 1 : 0]);
    }

    /// <summary>How high your 3D model's lowest point is drawn, in centimetres.</summary>
    internal float ShotLowestCm => _playerModel!.BodyLowest() * 100;

    /// <summary>Stands both fighters at these spots on the floor (centimetres), facing each other; the camera goes straight there.</summary>
    internal void ShotStand((int x, int z) you, (int x, int z) foe)
    {
        _duel.One.Position = Shaolin36.Core.FloorPoint.FromCm(you.x, you.z);
        _duel.Two.Position = Shaolin36.Core.FloorPoint.FromCm(foe.x, foe.z);
        _duel.One.Facing = _duel.Two.Position - _duel.One.Position;
        _duel.Two.Facing = _duel.One.Position - _duel.Two.Position;
        _cameraPlaced = false;
    }

    /// <summary>The plain practice floor instead of the chamber (F6).</summary>
    internal void ShotPlainFloor() => ShowRoom(false);

    /// <summary>No foot shadows (to measure the fighters' contour down to the feet).</summary>
    internal void ShotNoShadows() => _playerShadow.Mesh = _opponentShadow.Mesh = null;

    /// <summary>The demo run's first screen (choosing a scroll), the 3D models on.</summary>
    internal void ShotRun()
    {
        ShowModel(true);
        if (_onTitle) LeaveTitle();
        RefreshMenu();
    }

    /// <summary>The title, as the game opens (the 3D models on).</summary>
    internal void ShotTitle(bool firstLaunch)
    {
        ShowModel(true);
        _titleSeen = !firstLaunch;
        RefreshMenu();
    }

    /// <summary>A run screen's focused row, and the confirm step up (Back focused if <paramref name="back"/>).</summary>
    internal void ShotRunRow(int row, bool ask = false, bool back = false)
    {
        _runRow = row;
        _asking = ask;
        _askBack = back;
        RefreshMenu();
    }

    /// <summary>The run's pause: open, a row focused, browsing a button (or -1), the abandon step up.</summary>
    internal void ShotRunPause(int row, int list = -1, bool ask = false)
    {
        OpenPause();
        _pauseRow = row;
        _listRow = list;
        _asking = ask;
        RefreshMenu();
    }

    /// <summary>Puts <paramref name="id"/> on a button of the run's, with levels taken ("AB" = Lv1 A, Lv2 B): for the command list's shots.</summary>
    internal void ShotLearn(Slot slot, string id, string picks = "")
    {
        var move = Find(id);
        _run.Player.Assign(slot, move);
        _run.Player.ClearPicks(move);
        for (int i = 0; i < picks.Length; i++) _run.Player.AddPick(move, _run.Upgrades.At(id, i + 1)[picks[i] - 'A']);
    }

    /// <summary>A button (or null: Enter) on the run's current screen, as a press would.</summary>
    internal void ShotRunPress(Slot? slot)
    {
        Confirm(slot);
        RefreshMenu();
    }

    /// <summary>The page's theme this frame (phase 7): Ink while paused, defeated, or in a clash's or KO's flash.</summary>
    internal Brand.Theme ShotPage => PageTheme;

    /// <summary>The title is up: the hero as on paper over the Ink page (the frame check's "title" theme).</summary>
    internal bool ShotTitleUp => TitleUp;

    /// <summary>The music playing (its sounds.csv id; empty when none), for the shot's note.</summary>
    internal string ShotMusic => _musicId ?? "";

    /// <summary>Drawn frames since the last Ink flash began.</summary>
    internal long ShotInkAge => _physicsFrame - _inkFlashFrame;

    /// <summary>A KO's flash, as a knockout would start one (refused within a second of the last: false).</summary>
    internal bool ShotKoFlash(int frames) => TryInkFlash(frames);

    /// <summary>The run's fight ends now, as a press after its knockout would.</summary>
    internal void ShotFinishRunFight() => FinishRunFight();

    internal Shaolin36.Core.Runs.RunPhase ShotRunPhase => _run.Phase;

    /// <summary>The kind of the first reward on offer (none: null), and whether it raises two gauges.</summary>
    internal Shaolin36.Core.Runs.OfferKind? ShotOffer => _run.Phase == Shaolin36.Core.Runs.RunPhase.Reward && _run.Offers.Count > 0 ? _run.Offers[0].Kind : null;
    internal bool ShotOfferIsPair => ShotOffer == Shaolin36.Core.Runs.OfferKind.Stats && (_run.Offers[0].Hp > 0 ? 1 : 0) + (_run.Offers[0].Stamina > 0 ? 1 : 0) + (_run.Offers[0].Qi > 0 ? 1 : 0) > 1;

    /// <summary>The chamber card at its fullest: chamber <paramref name="number"/> with the longest tip.</summary>
    internal void ShotCard(int number)
    {
        var v = new MenuView { Screen = MenuScreen.Card, Glyphs = GlyphSet.Keyboard, Title = Words.Chamber(number) };
        v.Line = Tips.All.Select(t => t.Text).OrderByDescending(t => t.Length).First();
        v.Prompts.Add(Choose("word.fight"));
        _page.Show(v);
    }

    /// <summary>
    /// What is wrong with the gauges on the frame just drawn ("" when nothing is): with no page over the screen they are up, and
    /// your HP and Qi are the run's (in a fight, the fight's), whole, from the first frame (Chan, 2026-12-22).
    /// </summary>
    internal string ShotGaugeFault(bool fightJustBegan)
    {
        if (RunScreenUp || _menuOpen) return _hud.Drawn.shown ? "the gauges are up behind a page" : "";
        var d = _hud.Drawn;
        var you = _duel.One;
        int hp = _runFighting ? you.Hp : _run.Hp, qi = _runFighting ? you.Qi : _run.Qi;
        if (!d.shown) return "no gauges";
        if (d.hp != hp) return $"HP drawn {d.hp:0.0}, true {hp}";
        if (d.qi != qi) return $"Qi drawn {d.qi}, true {qi}";
        if (d.foe != _runFighting) return "the opponent's gauges are " + (d.foe ? "up with nobody there" : "missing");
        if (_runFighting && d.foeHp != _duel.Two.Hp) return $"the opponent's HP drawn {d.foeHp:0.0}, true {_duel.Two.Hp}";
        if (fightJustBegan && d.stamina != you.Stamina) return $"stamina drawn {d.stamina:0.0}, true {you.Stamina}";
        if (fightJustBegan && _runFighting && d.foeStun != _duel.Two.StunGauge) return $"stun drawn {d.foeStun:0.0}, true {_duel.Two.StunGauge}";
        return "";
    }

    internal int ShotDuelNumber => _duelNumber;
    internal (int hp, int qi) ShotRunStats => (_run.Hp, _run.Qi);

    /// <summary>One step on through the run, winning every fight at once: the next door (one of <paramref name="want"/> if there is
    /// one), the first reward, a technique on the first empty button.</summary>
    internal void ShotRunOn(params Shaolin36.Core.Runs.DoorKind[] want)
    {
        if (_onTitle) LeaveTitle();   // the last run is over: another, on the next seed
        if (_runFighting)
        {
            if (!_duel.IsOver) _duel.Two.TakeHit(_duel.Two.Hp, 0);
            else FinishRunFight();
            return;
        }
        switch (_run.Phase)
        {
            case Shaolin36.Core.Runs.RunPhase.PlaceMove:
                foreach (var s in Slots.All)
                    if (_run.Player.IsEmpty(s)) { ShotRunPress(s); return; }
                break;
            case Shaolin36.Core.Runs.RunPhase.Roam:
                int door = 0;
                for (int i = 0; i < _run.Doors.Count; i++)
                    if (Array.IndexOf(want, _run.Doors[i].Kind) >= 0) door = i;
                GoThrough(door);
                break;
            default:
                ShotRunPress(Slot.Square);
                break;
        }
    }

    /// <summary>The run's chamber (0 before the first fight).</summary>
    internal int ShotRunChamber => _run.Chamber;

    /// <summary>A run duel is on (from the fight press until its knockout is acknowledged).</summary>
    internal bool ShotRunFighting => _runFighting;

    /// <summary>Roaming in a run: walk through door <paramref name="door"/> (as □ at it would).</summary>
    internal void ShotGoThrough(int door) => GoThrough(door);

    /// <summary>Opens or closes the pause menu.</summary>
    internal void ShotPause(bool open)
    {
        _menuOpen = open;
        _pending = 0;
        RefreshMenu();
    }
}
