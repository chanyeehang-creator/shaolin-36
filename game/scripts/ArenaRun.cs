using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// The demo roguelike run (Chan's chamber-and-door design) on top of the arena: the screens (read a scroll, pick a button, the
/// chamber's enemy, the rewards, the end of the run), roaming a cleared chamber with a wooden dummy to try moves on and doors
/// to walk through, and the hand-off of each duel to and from the core's <see cref="Run"/>. The arena opens on the run; F4
/// switches to the practice arena and back.
/// </summary>
public partial class Arena
{
    private readonly Run _run = null!;
    /// <summary>True: the demo run. False: the practice arena (the old playtest, loadout menu and all).</summary>
    private bool _runMode = true;
    /// <summary>A run duel is under way (from the "fight" press until the KO has been acknowledged).</summary>
    private bool _runFighting;
    /// <summary>The highlighted row on a run screen.</summary>
    private int _runRow;
    /// <summary>A short line for the run screen: why the last press did nothing, or what was just picked.</summary>
    private string _runNote = "";
    /// <summary>Physics frames since the duel ended, so the button that landed the KO doesn't also skip the next screen.</summary>
    private int _overFrames;
    /// <summary>The door meshes standing in the chamber while you roam.</summary>
    private readonly List<Node3D> _doorNodes = new();
    /// <summary>The door you're standing in, or -1.</summary>
    private int _atDoor = -1;
    /// <summary>The □ prompt over each door, shown while you stand at it.</summary>
    private readonly List<Label3D> _doorPrompts = new();
    /// <summary>Roaming: which way the free camera looks across the floor, in radians (0 = +X, toward the doors).</summary>
    private float _roamYaw;
    /// <summary>Roaming: how fast the free camera turns at full stick, in radians per second.</summary>
    private const float RoamTurnPerSecond = 2.4f;

    /// <summary>Frames after a KO before a press goes on (0.75 s).</summary>
    private const int KoPause = 45;
    /// <summary>How far in from the floor's edge the doors stand, in cm.</summary>
    private const int DoorInsetCm = 100;
    /// <summary>The wall the doors stand along: this far along X from the centre, in cm (just inside the chamber's floor).</summary>
    private int DoorWallCm => _duel.ArenaWidthCm / 2 - DoorInsetCm;
    /// <summary>Space between doors along the wall, in cm.</summary>
    private const int DoorGapCm = 260;
    /// <summary>Come within this many cm of a door and its □ prompt shows: □ then goes through it.</summary>
    private const int DoorReachCm = 160;
    /// <summary>The wooden dummy's HP: it never goes down.</summary>
    private const int DummyHp = 99999;

    private bool RunFighting => _runMode && _runFighting;

    /// <summary>Walking about a chamber with no fight on: the wooden dummy and the doors.</summary>
    private bool RunRoaming => _runMode && !_runFighting && _run.Phase == RunPhase.Roam;

    /// <summary>A run screen covers the floor and the sim is paused.</summary>
    private bool RunScreenUp => _runMode && !_runFighting && !RunRoaming;

    private Loadout PlayerLoadout => _runMode ? _run.Player : _playerLoadout;

    private BrainStyle RunBrainStyle =>
        _brains.Find(_run.Enemy!.BrainId) ?? throw new KeyNotFoundException($"brains.csv has no '{_run.Enemy.BrainId}'");

    private void ToggleRunMode()
    {
        if (RunFighting && !_duel.IsOver && !_menuOpen)
        {
            _event.Text = "Finish the fight first (or pause with Tab / Start and press Enter to give the run up).";
            return;
        }
        _runMode = !_runMode;
        _runFighting = false;
        _menuOpen = false;
        _pending = 0;
        _runRow = 0;
        _runNote = "";
        NewDuel();
        RefreshDoors();
        _event.Text = _runMode ? "Back to the demo run." : "Practice arena: Tab / Start for the loadout menu. F4 goes back to the demo run.";
        RefreshMenu();
    }

    /// <summary>
    /// Handles a press in run mode. True if it was used (or swallowed); false lets the arena treat it as a fight press or
    /// one of the F-key toggles.
    /// </summary>
    private bool RunInput(InputEvent e, Command command, Slot? slot)
    {
        // The F-key toggles work everywhere.
        if (command == Command.SlowMotion || command == Command.FloatingText || command == Command.FeelKit || command == Command.ModelToggle
            || command == Command.RoomToggle || command == Command.InkToggle || command == Command.HitboxToggle || command == Command.StateColours
            || command == Command.DebugText || command == Command.ReduceFlashing || command == Command.DramaticCamera) return false;

        if (TitleUp) return TitleInput(e, command, slot);
        if (_runFighting || RunRoaming)
        {
            if (_runFighting && _duel.IsOver)
            {
                bool press = slot != null || command == Command.Restart || command == Command.Menu;
                if (press && _overFrames >= KoPause) FinishRunFight();
                return true;
            }
            if (_menuOpen) return PauseInput(e, command, slot);
            if (command == Command.Menu)
            {
                OpenPause();
                PlayUi(SoundSheet.UiPause);
                RefreshMenu();
                return true;
            }
            // At a door, □ goes through it instead of doing its move (Chan: the pad has no other button for it).
            if (RunRoaming && slot == Slot.Square && _atDoor >= 0)
            {
                GoThrough(_atDoor);
                return true;
            }
            if (RunRoaming && (command == Command.Restart || command == Command.DummyToggle))
            {
                if (_atDoor >= 0) GoThrough(_atDoor);
                else _event.Text = "Walk up to a door: when its □ shows, press □ to go through.";
                return true;
            }
            // No restarting a duel or freezing the enemy in a run.
            return command == Command.Restart || command == Command.DummyToggle;
        }

        return ScreenInput(e, command, slot);
    }

    /// <summary>How many rows the current run screen lets you pick from.</summary>
    private int RunRows() => _run.Phase switch
    {
        RunPhase.ChooseStarter => _run.Starters.Count,
        RunPhase.Reward => _run.Offers.Count,
        _ => 0,
    };

    /// <summary>A button (or Enter) on a run screen.</summary>
    private void Confirm(Slot? slot)
    {
        _runNote = "";
        switch (_run.Phase)
        {
            case RunPhase.ChooseStarter:
                var starter = _run.Starters[_runRow];
                _run.ChooseStarter(_runRow);
                _runNote = Words.Fill("word.learnt", Words.Move(starter));
                break;
            case RunPhase.PlaceMove:
                if (slot == null)
                {
                    _runNote = Words.Of("word.press_button");
                    PlayUi(SoundSheet.UiBlocked);
                    return;
                }
                var move = _run.Pending!;
                if (!_run.Place(slot.Value))
                {
                    _runNote = Words.Fill("word.button_taken", Words.Move(_run.Player[slot.Value]!));
                    PlayUi(SoundSheet.UiBlocked);
                    return;
                }
                _runNote = $"{Words.Move(move)} is on its button.";
                PlayUi(SoundSheet.TechniqueBound);
                break;
            case RunPhase.Fight:
                StartRunFight();
                return;
            case RunPhase.Reward:
                var offer = _run.Offers[_runRow];
                var said = OfferText(offer);
                _run.Choose(_runRow);
                _runNote = offer.Kind == OfferKind.NewMove ? Words.Fill("word.learnt", Words.Move(offer.Move!)) : $"You took: {said}.";
                break;
            case RunPhase.Victory:
            case RunPhase.Defeat:
                GoToTitle();
                return;
        }
        _runRow = 0;
        if (_run.Phase == RunPhase.Roam) StartRoam();
    }

    // ------------------------------------------------------------ roaming and doors

    /// <summary>Into a cleared chamber (or chamber 0): the doors and free walking with the camera (no dummy, Chan).</summary>
    private void StartRoam()
    {
        _menuOpen = false;
        _pending = 0;
        _atDoor = -1;
        NewDuel();
        RefreshDoors();
        _event.Text = (_runNote.Length > 0 ? _runNote + "\n" : "") + "Walk to a door (turn the camera with the right stick or Z / C). At its □, press □ to go through.";
        _doorLine = "";
        Say(_run.Chamber == 0 ? Words.Of("say.choose_door") : Words.Fill("say.chamber_falls", Words.Number(_run.Chamber)));
        RefreshMenu();
    }

    /// <summary>
    /// The chamber with no fight: you (HP and Qi as they are; nothing done here carries over). The duel needs a second fighter, so
    /// there is one, but the duel is set to roaming (no hits, no bumping, no lock-on) and it isn't drawn.
    /// </summary>
    private Duel RoamDuel()
    {
        var dummy = new Loadout(_book);
        return Duel.Start(_rules, _run.Player, dummy, _run.PlayerStats, FighterStats.Enemy(DummyHp, DummyHp, _run.Sheet.EnemyStun, 0, 0));
    }

    /// <summary>
    /// Nothing you do in a cleared chamber changes the run (Chan, 2026-12-22): Qi a move spends there comes straight back, so
    /// practice costs none. The rules are untouched: this is the arena giving it back after the tick.
    /// </summary>
    private void KeepRunQi()
    {
        int off = _run.Qi - _duel.One.Qi;
        if (off > 0) _duel.One.GainQi(off);
        else if (off < 0) _duel.One.LoseQi(-off);
    }

    private void GoThrough(int door)
    {
        var d = _run.Doors[door];
        // The chamber's prison door: its right leaf pushed open outward (Chan).
        if (_room != null && _roomOn) _room.OpenDoor(door);
        _run.EnterDoor(door);
        _runNote = $"Through the {DoorName(d)} door.";
        PlayUi(SoundSheet.ChamberCard);
        _runRow = 0;
        RefreshDoors();
        RefreshMenu();
    }

    /// <summary>Build the door meshes for the doors on offer while roaming; clear them otherwise.</summary>
    private void RefreshDoors()
    {
        foreach (var n in _doorNodes) n.QueueFree();
        _doorNodes.Clear();
        _doorPrompts.Clear();
        _atDoor = -1;
        // The chamber's prison doors: locked through a fight, the run's doors unlocked once the opponent is beaten (Chan).
        bool room = _room != null && _roomOn;
        if (room)
        {
            // exactly the chamber's ways out (Chan: never a door that can't be gone through)
            SyncRoomExits();
            if (RunRoaming) _room!.UnlockExits();
            else _room!.LockAll();
        }
        if (!RunRoaming || !IsInsideTree()) return;
        for (int i = 0; i < _run.Doors.Count; i++)
        {
            var d = _run.Doors[i];
            var at = DoorPoint(i);
            var color = DoorColor(d);
            var door = new Node3D { Position = new Vector3(at.X / (100f * FloorPoint.UnitsPerCm), 0, at.Z / (100f * FloorPoint.UnitsPerCm)) };
            // Flat pigment, no glow: rarity is a signal (the brand's doors), so it may carry one.
            var mat = InkPage.Flat(color);
            // Two posts and a lintel, facing back toward the middle of the floor (the plain floor; the chamber has its prison doors).
            if (!room)
            {
                door.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.25f, 2.6f, 0.25f) }, Position = new Vector3(0, 1.3f, -0.8f), MaterialOverride = mat });
                door.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.25f, 2.6f, 0.25f) }, Position = new Vector3(0, 1.3f, 0.8f), MaterialOverride = mat });
                door.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.25f, 0.3f, 1.85f) }, Position = new Vector3(0, 2.6f, 0), MaterialOverride = mat });
            }
            // The way in: a pad on the floor, in the door's pigment (paper for a door with none) inside an ink line.
            door.AddChild(Pad(DoorPigment(d)?.Paper ?? Brand.Paper.Paper));
            // Its rarity as short strokes over its name (02-interface.md: common one in ink, uncommon two in malachite, rare
            // three in azurite, the boss four in gamboge; Q20: none on chamber 1's new-technique doors), the name in ink.
            int strokes = RarityStrokes(d);
            if (strokes > 0)
            {
                var marks = new Label3D
                {
                    Text = string.Join(" ", Enumerable.Repeat("━", strokes)),
                    Position = new Vector3(0, 3.5f, 0),
                    Modulate = color,
                    OutlineModulate = Brand.Paper.Paper,
                    OutlineSize = 10,
                    FontSize = 96,
                    Font = _font,
                    PixelSize = 0.006f,
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    NoDepthTest = true,
                };
                marks.AddToGroup(Brand.SignalGroup);
                door.AddChild(marks);
                if (room) OnPlaque(marks, door, i, 0.15f, 0.42f);
            }
            var label = new Label3D
            {
                Text = DoorName(d),
                Position = new Vector3(0, 3.1f, 0),
                Modulate = Brand.Ink.Paper,
                OutlineModulate = Brand.Paper.Paper,
                OutlineSize = 10,
                FontSize = 56,
                Font = BrandTheme.Font(Brand.TextName),
                PixelSize = 0.006f,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
            };
            label.AddToGroup(Brand.SignalGroup);
            door.AddChild(label);
            if (room) OnPlaque(label, door, i, strokes > 0 ? -0.03f : 0.02f, 0.27f);
            // The □ button: shows over the door while you stand at it.
            var prompt = new Label3D
            {
                Text = "□  " + Words.Of("door.enter"),
                Position = new Vector3(-0.6f, 1.6f, 0),
                Modulate = Brand.Ink.Paper,
                OutlineModulate = Brand.Paper.Paper,
                OutlineSize = 14,
                FontSize = 96,
                Font = BrandTheme.Font(Brand.TextName),
                PixelSize = 0.006f,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                Visible = false,
            };
            door.AddChild(prompt);
            _doorPrompts.Add(prompt);
            AddChild(door);
            _doorNodes.Add(door);
        }
    }

    /// <summary>
    /// Lays a door's label flat on the plaque over its way out (ChamberRoom.Plaque), <paramref name="up"/> metres from the face's
    /// middle: letters <paramref name="tall"/> metres high, smaller where the words would run past the plaque.
    /// </summary>
    private void OnPlaque(Label3D label, Node3D door, int way, float up, float tall)
    {
        var words = label.Font.GetStringSize(label.Text, fontSize: label.FontSize);
        label.PixelSize = Mathf.Min(tall / label.FontSize, 0.94f * ChamberRoom.PlaqueFace.X / Mathf.Max(1, words.X));
        label.Billboard = BaseMaterial3D.BillboardModeEnum.Disabled;
        label.NoDepthTest = false;
        label.DoubleSided = false;
        label.OutlineSize = 0;
        label.Transform = door.Transform.AffineInverse() * _room!.Plaque(way, _run.Doors.Count) * new Transform3D(Basis.Identity, new Vector3(0, up, 0));
    }

    // A door's pad on the floor: how wide each way, and just above the floor (under a fighter's shadow), metres.
    private const float DoorPadSize = 1.6f, DoorPadUp = 0.006f;

    private static MeshInstance3D Pad(Color fill)
    {
        var plate = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_pad.gdshader") };
        InkPage.Set(plate);
        plate.SetShaderParameter("fill", fill);
        var pad = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(DoorPadSize, DoorPadSize) }, Position = new Vector3(-0.6f, DoorPadUp, 0), MaterialOverride = plate };
        pad.AddToGroup(Brand.SignalGroup);
        return pad;
    }

    /// <summary>Where door <paramref name="i"/> stands: along the far wall, spread out and centred (in front of its prison door in the chamber).</summary>
    private FloorPoint DoorPoint(int i)
    {
        int count = _run.Doors.Count;
        int z = (int)((i - (count - 1) / 2.0) * DoorGapCm);
        return FloorPoint.FromCm(DoorWallCm, z);
    }

    /// <summary>Each roaming tick: which door you stand in, and say what's behind it when that changes.</summary>
    private void UpdateDoorHint()
    {
        int at = -1;
        for (int i = 0; i < _run.Doors.Count; i++)
            if (FloorPoint.DistanceCm(_duel.One.Position, DoorPoint(i)) <= DoorReachCm) at = i;
        if (at == _atDoor) return;
        _atDoor = at;
        for (int i = 0; i < _doorPrompts.Count; i++) _doorPrompts[i].Visible = i == at;
        _doorLine = "";
        if (at < 0) return;
        var d = _run.Doors[at];
        _doorLine = $"{DoorName(d)}{(Words.Chinese ? "：" : ". ")}{DoorWhat(d)}";
        _event.Text = $"{DoorName(d)}: chamber {_run.Chamber + 1} of {_run.Sheet.Fights}. {DoorWhat(d)}\n□ ({Controls.LabelOf(Slot.Square)}) goes through.";
    }

    /// <summary>Roaming starts facing the doors, with the camera behind you.</summary>
    private void StartRoamFacing()
    {
        _roamYaw = 0;
        _duel.One.Facing = new FloorPoint(1, 0);
    }

    /// <summary>The way the free camera looks across the floor, as a unit vector in the scene (Y = 0).</summary>
    private Vector3 RoamForward => new(Mathf.Cos(_roamYaw), 0, Mathf.Sin(_roamYaw));

    /// <summary>
    /// Roaming: turn the stick (relative to the camera) into the way you face, then walk straight ahead that fast. A quick step
    /// goes the way you turn to, so it is always a forward one. You only turn while free (a move keeps the way it started).
    /// </summary>
    private void RoamWalk(ref MoveInput walk, ref StepDirection quickStep)
    {
        if (!walk.IsWalking && quickStep == StepDirection.None) return;
        var f = RoamForward;
        var r = new Vector3(-f.Z, 0, f.X);
        var way = f * walk.Forward + r * walk.Right;
        if (quickStep != StepDirection.None && way.LengthSquared() < 0.0001f)
        {
            way = quickStep switch
            {
                StepDirection.Forward => f,
                StepDirection.Back => -f,
                StepDirection.Right => r,
                _ => -r,
            };
        }
        if (_duel.One.CanAct && way.LengthSquared() > 0.0001f)
            _duel.One.Facing = new FloorPoint(Mathf.RoundToInt(way.X * 1000), Mathf.RoundToInt(way.Z * 1000));
        int tilt = Mathf.RoundToInt(Mathf.Min(MoveInput.Full, Mathf.Sqrt((float)walk.Forward * walk.Forward + (float)walk.Right * walk.Right)));
        walk = new MoveInput(tilt, 0);
        if (quickStep != StepDirection.None) quickStep = StepDirection.Forward;
    }

    /// <summary>The free camera while roaming: behind you along its own yaw (right stick or Z / C turns it), looking past you.</summary>
    private void RoamCamera(float delta)
    {
        _roamYaw += Controls.CameraTurnInput() * RoamTurnPerSecond * delta;
        var me = Floor(_duel.One.Position);
        var f = RoamForward;
        var spot = me - f * CameraBack + Vector3.Up * CameraHeight;
        var look = me + f * 3f + Vector3.Up * CameraLookHeight;
        float k = _cameraPlaced ? 1 - Mathf.Exp(-CameraFollowPerSecond * delta) : 1;
        _cameraBase = _cameraBase.Lerp(spot, k);
        _cameraLook = _cameraLook.Lerp(look, k);
        _cameraPlaced = true;
    }

    /// <summary>
    /// A door's pigment by rarity (the brand's tokens: uncommon malachite, rare azurite, super rare gamboge, which is the boss:
    /// Chan, Q20). None for a common door, or for chamber 1's doors that name their move.
    /// </summary>
    private static Brand.Token? DoorPigment(Door d) => d.Kind == DoorKind.LearnMove ? null : d.Rarity switch
    {
        Rarity.Common => null,
        Rarity.Uncommon => Brand.Malachite,
        Rarity.Rare => Brand.Azurite,
        _ => Brand.Gamboge,
    };

    /// <summary>A door's colour for its name and posts: its pigment, or ink.</summary>
    private static Color DoorColor(Door d) => (DoorPigment(d) ?? Brand.Ink).Paper;

    /// <summary>How many rarity strokes a door shows: 1 common to 4 the boss; none on chamber 1's new-technique doors (Q20).</summary>
    private static int RarityStrokes(Door d) => d.Kind == DoorKind.LearnMove ? 0 : d.Rarity switch
    {
        Rarity.Common => 1,
        Rarity.Uncommon => 2,
        Rarity.Rare => 3,
        _ => 4,
    };

    private static string DoorRarityName(Door d) => d.Kind == DoorKind.LearnMove ? "New move" : d.Rarity switch
    {
        Rarity.Common => "Common",
        Rarity.Uncommon => "Uncommon",
        Rarity.Rare => "Rare",
        _ => "Boss",
    };

    private string DoorName(Door d) => d.Kind == DoorKind.LearnMove ? Words.Move(d.Move!) : Words.Door(d.Kind);

    /// <summary>What winning behind a door gives (the chamber card's line).</summary>
    private string DoorWhat(Door d) => DoorGives(d);

    // ------------------------------------------------------------ fights

    private void StartRunFight()
    {
        _runFighting = true;
        _menuOpen = false;
        _pending = 0;
        NewDuel();
        var e = _run.Enemy!;
        _event.Text = $"Chamber {e.Number}.";
        RefreshMenu();
    }

    private void FinishRunFight()
    {
        bool won = _duel.Two.IsDown;
        int chamber = _run.Chamber;
        _run.EndFight(_duel);
        _runFighting = false;
        _runRow = 0;
        _runNote = won && _run.Phase != RunPhase.Victory
            ? $"Chamber {chamber} falls. {(_run.LastHeal == 0 ? "" : $"+{_run.LastHeal} HP. ")}HP {_run.Hp} / {_run.MaxHp}."
            : "";
        if (_run.Phase == RunPhase.Roam) StartRoam();
        else RefreshMenu();
    }

    /// <summary>
    /// Headless check of the menus' sounds: presses its way from the title to the first chamber and through the pause, and compares
    /// what played with what should. Null: right; otherwise what is wrong.
    /// </summary>
    public string? CheckMenuSounds()
    {
        var wrong = new List<string>();
        _uiHeard = new List<string>();
        _titleSeen = true; // so leaving the title here saves nothing
        void Press(Command command, Slot? slot, params string[] expected)
        {
            _uiHeard!.Clear();
            RunInput(new InputEventKey(), command, slot);
            if (!_uiHeard.SequenceEqual(expected))
                wrong.Add($"{command} {slot}: expected [{string.Join(" ", expected)}], heard [{string.Join(" ", _uiHeard)}]");
        }
        GoToTitle();
        Press(Command.MenuDown, null, SoundSheet.UiMove);
        Press(Command.MenuUp, null, SoundSheet.UiMove);
        Press(Command.None, Slot.Cross, SoundSheet.UiConfirm);     // New Run
        Press(Command.MenuDown, null, SoundSheet.UiMove);          // the scrolls
        Press(Command.None, Slot.Cross, SoundSheet.UiOpen);
        Press(Command.MenuRight, null, SoundSheet.UiMove);
        Press(Command.None, Slot.Cross, SoundSheet.UiBack);        // on Back
        Press(Command.None, Slot.Cross, SoundSheet.UiOpen);
        Press(Command.None, Slot.Circle, SoundSheet.UiBack);
        Press(Command.None, Slot.Cross, SoundSheet.UiOpen);
        Press(Command.None, Slot.Cross, SoundSheet.UiConfirm);
        Press(Command.Restart, null, SoundSheet.UiBlocked);        // no button named
        Press(Command.None, Slot.Square, SoundSheet.TechniqueBound);
        Press(Command.Menu, null, SoundSheet.UiPause);
        Press(Command.MenuDown, null, SoundSheet.UiMove);
        Press(Command.None, Slot.Cross, SoundSheet.UiPage);        // Techniques
        Press(Command.MenuDown, null, SoundSheet.UiPage);
        Press(Command.None, Slot.Circle, SoundSheet.UiBack);
        Press(Command.None, Slot.Circle, SoundSheet.UiResume);
        _uiHeard.Clear();
        GoThrough(0);
        if (!_uiHeard.SequenceEqual(new[] { SoundSheet.ChamberCard })) wrong.Add("the chamber card: heard [" + string.Join(" ", _uiHeard) + "]");
        foreach (var id in SoundSheet.Menus) if (_soundSheet?.Has(id) != true) wrong.Add($"no '{id}' row in sounds.csv");
        _uiHeard = null;
        GoToTitle();
        return wrong.Count == 0 ? null : string.Join("; ", wrong);
    }

    /// <summary>
    /// Headless check of the run glue: reads the first scroll onto □, goes through the first door, starts chamber 1's fight
    /// through the arena (the run's duel and brain) and plays it for <paramref name="ticks"/> ticks with a training dummy's
    /// presses. Returns the hits landed.
    /// </summary>
    public int SimulateRun(int ticks, out string summary)
    {
        _runMode = true;
        _run.ChooseStarter(0);
        _run.Place(Slot.Square);
        NewDuel(); // chamber 0: the wooden dummy
        int doors = _run.Doors.Count;
        _run.EnterDoor(0);
        _runFighting = true;
        NewDuel();
        var player = TrainingDummy.FromRules(_rules, Slot.Square);
        for (int i = 0; i < ticks && !_duel.IsOver; i++)
        {
            if (_clock.IsFrozen)
            {
                _clock.Step(SlotInput.None, SlotInput.None);
                continue;
            }
            var opponent = OpponentInput();
            _clock.Step(player.Think(_duel.One), opponent.Slots, MoveInput.WalkForward, opponent.Move);
        }
        summary = $"{doors} doors out of chamber 0; chamber 1: you {_duel.One.Hp}/{_duel.One.MaxHp} HP, {RunBrainStyle.Name} {_duel.Two.Hp}/{_duel.Two.MaxHp} HP";
        return _duel.Hits.Count;
    }

    // ------------------------------------------------------------ the screens

    private void RefreshRunScreen()
    {
        _menu.Visible = false;
        _menuBack.Visible = false;
        ShowRunPage();
        if (_runNote.Length > 0 && !RunScreenUp) _event.Text = _runNote;
    }

    private void Row(System.Text.StringBuilder sb, int i, string text) =>
        sb.Append(i == _runRow ? $"[color=#ffd11a]▶ {text}[/color]\n" : $"   {text}\n");

    /// <summary>Your stats and buttons, with each move's skill levels.</summary>
    private void AppendPlayer(System.Text.StringBuilder sb)
    {
        sb.Append($"[b]You[/b]   HP {_run.Hp}/{_run.MaxHp}   ·   stamina {_run.MaxStamina}   ·   Qi {QiText.OutOf(_run.Qi, _run.MaxQi)}\n");
        foreach (var s in Slots.All)
        {
            var t = _run.Player[s];
            if (t == null) continue;
            var picks = _run.Player.PicksOf(t);
            var ups = picks.Count == 0 ? "" : $"   [color=#ffd640]Lv{picks.Count}: {string.Join(" · ", picks.Select(p => $"{p.Option} {p.Text}"))}[/color]";
            sb.Append($"   {Slots.Label(s),-3} {t.Name}{ups}\n");
        }
        if (_run.Player.Knacks.Count > 0)
            sb.Append("   [color=#ffd640]窍门: ").Append(string.Join(" · ", _run.Player.Knacks.Select(k => k.Name))).Append("[/color]\n");
    }

    /// <summary>A reward in words.</summary>
    private string OfferText(Offer o)
    {
        switch (o.Kind)
        {
            case OfferKind.Upgrade:
                return $"{o.Move!.Name} {o.Option!.Label}: {o.Option.Text}";
            case OfferKind.PickMove:
                return $"Level up {CategoryName(o.Move!.Category)} · {o.Move.Name} to Lv{_run.Player.LevelOf(o.Move) + 1} (see its A and B next)";
            case OfferKind.Stats:
                var parts = new List<string>();
                if (o.Hp > 0) parts.Add($"max HP +{o.Hp} ({_run.MaxHp} → {_run.MaxHp + o.Hp})");
                if (o.Stamina > 0) parts.Add($"max stamina +{o.Stamina} ({_run.MaxStamina} → {_run.MaxStamina + o.Stamina})");
                if (o.Qi > 0) parts.Add($"max Qi +{QiText.Of(o.Qi)} ({QiIcons.Format(_run.MaxQi)} → {QiText.Of(_run.MaxQi + o.Qi)})");
                var text = string.Join(" and ", parts);
                return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
            case OfferKind.NewMove: return $"Learn {CategoryName(o.Move!.Category)} · {o.Move!.Name} (goes on an empty button)";
            case OfferKind.ChooseUpgrade: return "Level up a move of your choice (choose which next)";
            case OfferKind.Knack: return $"窍门 · {o.Knack!.Name}: {o.Knack.Text}";
            default: return o.Kind.ToString();
        }
    }

    /// <summary>The category's name as the pause menu shows it (外功, 内功 ... 炼气).</summary>
    private string CategoryName(Category c)
    {
        foreach (var (category, moves) in MoveSets)
            if (Find(moves[0]).Category == c) return category;
        return c.ToString();
    }

    /// <summary>" Lv2" after a move's name on the HUD when it has skill levels.</summary>
    private static string UpgradeMark(Loadout loadout, Technique t)
    {
        int level = loadout.LevelOf(t);
        return level == 0 ? "" : $" Lv{level}";
    }

    /// <summary>The run's line at the top of the HUD during a fight or while roaming.</summary>
    private string RunStatusLine()
    {
        if (_runFighting && _run.Enemy != null)
            return $"[b]Chamber {_run.Enemy.Number}/{_run.Sheet.Fights}{(_run.Enemy.IsBoss ? " · BOSS" : _run.Enemy.IsMiniboss ? " · MINI BOSS" : "")}[/b]   ·   ";
        if (RunRoaming)
            return $"[b]Chamber {_run.Chamber}{(_run.Chamber == 0 ? "" : " (cleared)")}[/b] · {_run.Doors.Count} door{(_run.Doors.Count == 1 ? "" : "s")}   ·   ";
        return "";
    }
}
