using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;
using Shaolin36.Core.Runs;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The playable test: you against an opponent brain (or a training dummy that never moves), on a square floor in full 3D.
/// This node only shows and drives the core: it turns button presses into slot presses and the
/// stick or WASD into lock-on-relative walking, steps the <see cref="Duel"/> once per 60 Hz physics tick
/// (through the <see cref="FeelClock"/>, which adds hit-stop), poses the stick-figure mannequins from the pose sheet, paints them by state and keeps a
/// third-person camera behind you, locked on to the opponent. The feel kit's sparks, sounds and camera
/// moves are in ArenaFeel.cs.
/// </summary>
public partial class Arena : Node3D
{
    // The stick figures' state colours, so the timing can be read by eye: a debug aid, off until F10 (Chan, Q11). In play a
    // wind-up shows only in the body's own movement: no rings, colours or other signals (Chan, 2026-12-20).
    private static readonly Color StartupColor = new(1.00f, 0.82f, 0.10f);
    private static readonly Color ActiveColor = new(0.95f, 0.15f, 0.10f);
    private static readonly Color ParryPerfectColor = new(0.20f, 1.00f, 0.35f);
    private static readonly Color ParryColor = new(0.20f, 0.75f, 1.00f);
    private static readonly Color RecoveryColor = new(0.25f, 0.35f, 0.95f);
    private static readonly Color HitstunColor = new(1.00f, 1.00f, 1.00f);
    private static readonly Color StaggerColor = new(0.85f, 0.30f, 0.95f);
    private static readonly Color DizzyColor = new(0.95f, 0.85f, 0.35f);
    private static readonly Color KneelColor = new(0.80f, 0.45f, 0.20f);
    private static readonly Color WallColor = new(0.85f, 0.80f, 0.70f);
    private static readonly Color RecoilColor = new(0.55f, 0.55f, 0.60f);
    private static readonly Color QuickStepColor = new(0.70f, 1.00f, 0.85f);
    private static readonly Color InvincibleColor = new(0.85f, 1.00f, 1.00f);
    /// <summary>A 擒拿 grab holding its catch, and the fighter held.</summary>
    private static readonly Color GrabColor = new(0.90f, 0.45f, 0.20f);
    /// <summary>Lying knocked down on the floor.</summary>
    private static readonly Color DownColor = new(0.45f, 0.38f, 0.32f);
    // Idle bodies are quiet colours, so the wind-up and hit colours stand out.
    private static readonly Color PlayerColor = new(0.30f, 0.62f, 0.50f);
    private static readonly Color DummyColor = new(0.40f, 0.40f, 0.47f);

    // Wind-up colour by weight (light yellow, medium orange, heavy crimson-magenta, so it never reads as the red of a live hit), glowing brighter as the strike nears. Grabs flash white and orange:
    // no parry or guard stops them. Pure energy (狮吼功) is violet.
    private static readonly Color LightWindUpColor = new(1.00f, 0.88f, 0.20f);
    private static readonly Color MediumWindUpColor = new(1.00f, 0.50f, 0.05f);
    private static readonly Color HeavyWindUpColor = new(0.80f, 0.04f, 0.42f);
    private static readonly Color EnergyWindUpColor = new(0.42f, 0.25f, 1.00f);
    private static readonly Color GrabFlashColor = new(1.00f, 1.00f, 1.00f);

    private const string Legend =
        "Wind-up: [color=#ffe033]■ light[/color] [color=#ff800d]■ medium[/color] [color=#cc0a6b]■ heavy[/color] [color=#6b40ff]■ energy[/color] [color=#e67333]■[/color][color=#ffffff]■[/color] flashing = grab (parry and guard can't stop it)\n" +
        "[color=#f2261a]■ active (hit)[/color]   [color=#33ff59]■ perfect parry[/color]   " +
        "[color=#33bfff]■ parry[/color]   [color=#4059f2]■ recovery[/color]   [color=#ffffff]■ hit[/color]   " +
        "[color=#d94df2]■ staggered (open!)[/color]   [color=#8c8c99]■ recoil / recovering from a parry[/color]   [color=#b3ffd9]■ quick step[/color]   [color=#7dffb0]■ healing[/color]   [color=#e67333]■ grab / held[/color]   [color=#736152]■ knocked down[/color]";

    /// <summary>
    /// Debug floating text over the capsules ("-6", "Blocked!", "Parried!"). A playtest aid,
    /// not the real game's UI: set this to false to start with it off, or press F2 in game.
    /// </summary>
    private const bool FloatingTextOnByDefault = false;
    private const float FloatSeconds = 0.9f;
    private const float FloatRise = 0.8f; // metres over its life

    private sealed class FloatText
    {
        public Label3D Label = null!;
        public float Age;
        public Vector3 Start;
    }

    private readonly List<FloatText> _floats = new();

    /// <summary>
    /// The moves of each category, as the pause menu switches them (Chan's brief: a second move for every category; 外功 has a
    /// third, 扫堂腿, a fourth, 鹤形拳: Chan 2026-12-17, to try on □ like the others, not on a button of its own, and a fifth, 通背拳). The first is
    /// the starting set; switching swaps it for the next on whatever button it sits on, round and round.
    /// </summary>
    private static readonly (string category, string[] moves)[] MoveSets =
    {
        ("外功", new[] { "luohan_quan_1", "huxing_quan_1", "saotang_tui_1", "hexing_quan_1", "tongbei_quan_1" }),
        ("内功", new[] { "tiesha_zhang", "shihou_gong" }),
        ("轻功", new[] { "qinggong_dash", "zongyun_ti" }),
        ("点穴", new[] { "fengxue", "wuxiang_zhi_1" }),
        ("防身", new[] { "timed_parry", "yingqi_gong" }),
        ("擒拿", new[] { "qinna_shou", "longzhua_shou" }),
        ("炼气", new[] { "xianliao_shu", "yijinjing" }),
    };

    /// <summary>Every technique that goes on a button (the move sets'), for the smoke check of their English names.</summary>
    public static string[] ButtonMoves => MoveSets.SelectMany(m => m.moves).ToArray();

    /// <summary>Menu rows above the technique list: one per move set, then the opponent-moves row.</summary>
    private static int SetRows => MoveSets.Length + 1;

    /// <summary>True: the opponent uses the same moves as you (Chan: for now). False: the starting set.</summary>
    private bool _opponentMirrors = true;
    private bool _floatingText = FloatingTextOnByDefault;

    private readonly Rules _rules = null!;
    private readonly TechniqueBook _book = null!;
    private readonly List<Technique> _starters = new();
    private readonly Loadout _playerLoadout = null!;
    private readonly Loadout _dummyLoadout = null!;
    private readonly BrainSheet _brains = null!;
    private Brain? _brain;
    /// <summary>Which opponent: an index into the brain sheet's rows, or the row count for the training dummy.</summary>
    private int _opponentMode;
    /// <summary>False: the opponent stands still and presses nothing (T / Select).</summary>
    private bool _opponentActive = true;
    private int _duelNumber;
    private readonly DoubleTap _doubleTap = null!;

    private Duel _duel = null!;
    private readonly FeelSheet _feel = null!;
    private readonly PoseSheet _poses = null!;
    private FeelClock _clock = null!;
    private bool _feelOn = true;
    private byte _pending; // slot presses since the last tick
    private bool _menuOpen;
    private int _menuRow;
    private bool _slowMotion;
    /// <summary>
    /// Sim ticks still to play slowed (feel.csv slow): after your just dodge (half speed), or the knockout (Chan, 2026-12-14:
    /// a second at quarter speed as the winner plays its move out).
    /// </summary>
    private int _feelSlowTicks;
    /// <summary>In that slowdown, a tick every this many frames (feel.csv slow_pct: 50% = every 2).</summary>
    private int _feelSlowEvery = 1;
    /// <summary>The slowdown is a big moment's (the knockout, a stun gauge broken): the bodies glide between ticks.</summary>
    private bool _feelSlowGlides;
    /// <summary>The frames that slowdown takes to come back up to full speed (feel.csv slow_out).</summary>
    private int _slowOut;
    /// <summary>Coming back up: frames left of how many, from what speed, and how far between two ticks the picture is (0-1).</summary>
    private int _slowOutLeft, _slowOutLength;
    private float _slowOutFrom, _slowOutPhase;
    private const float CatchUpSpeed = 1.1f;
    private int _physicsFrame;
    /// <summary>Ticks shown so far, and frames since the last: in the knockout's slowdown the bodies glide between ticks.</summary>
    private int _stepStamp, _framesSinceStep;
    private int _combo;
    private Side? _comboBy;

    private Mannequin _player = null!, _opponent = null!;
    // The hero as a 3D model (null if it didn't load), shown instead of the player's stick figure while _modelOn (F5).
    private FighterModel? _playerModel;
    // The opponent as a 3D model by tier (FighterModel.EnemyTiers; Chan, 2026-12-11: easy for the novice 弟子, medium for the
    // monk 武僧, one for the master 方丈 and every mini boss and boss; 2026-12-21: the thin mob, a second easy enemy), each loaded
    // the first time a fight needs it and kept.
    // Shown with the hero's (F5); the training dummy and a cleared chamber stay as they were.
    private readonly Dictionary<string, FighterModel?> _enemyModels = new();
    private FighterModel? _opponentModel;
    private readonly HandSheet? _hands;
    private readonly FaceSheet? _face;
    // On from the start since the brand update (Chan, Q31): the look is drawn on the models. F5 brings back the stick figures.
    private bool _modelOn = true;
    private MeshInstance3D _playerReach = null!, _opponentReach = null!;
    /// <summary>
    /// Whether a strike's hit area shows on the floor (the outline of its reach through the wind-up and the hit). Off:
    /// Chan (2026-12-14) wants to feel the fight without them. F8 brings them back.
    /// </summary>
    private bool _showHitboxes;
    /// <summary>The stick figures in their state colours, with the legend (F10; a debug aid).</summary>
    private bool _stateColours;
    private InkLabel _status = null!, _event = null!, _chainLabel = null!;
    private bool _textDue;   // a physics step ran since the text and HUD were last brought up to date
    /// <summary>The colour legend for the stick figures' states, shown only while one is on screen.</summary>
    private RichTextLabel _legend = null!;
    private RichTextLabel _menu = null!;
    // Each fighter's shadow: the ink pool under it (look only).
    private FootShadow _playerShadow = null!, _opponentShadow = null!;
    // Each fighter's contour and inner lines (look only).
    private FigureLines _playerLines = null!, _opponentLines = null!;
    private Label _help = null!, _pad = null!;
    private ColorRect _menuBack = null!;
    private string _lastPadInput = "";
    /// <summary>The HUD font (with Chinese), also used for the floating text.</summary>
    private Font? _font;

    /// <param name="techniques">Every technique from the sheet.</param>
    /// <param name="feel">The feel sheet: hit-stop, sparks, sound and camera for each kind of strike.</param>
    /// <param name="brains">The brain sheet: how each opponent plays. Practice starts against the "monk" row.</param>
    /// <param name="runSheet">The run sheet: the demo roguelike run the arena opens with (F4 switches to practice and back).</param>
    /// <param name="poses">The pose sheet: the mannequin's key poses for each move and state.</param>
    /// <param name="upgrades">The skill-level sheet: what each move's Lv1-3 options do in the run.</param>
    /// <param name="knacks">The 窍门 sheet: the passive knacks a run's Awakening doors offer.</param>
    /// <param name="runSeed">The run's seed (the game rolls one; the core's choices all follow from it).</param>
    /// <param name="hands">The hand forms (hands.csv) the hero's 3D model shapes its fingers from.</param>
    /// <param name="face">The face controls (face.csv) the hero's 3D model shapes its head by.</param>
    public Arena(Rules rules, IReadOnlyList<Technique> techniques, FeelSheet feel, BrainSheet brains, RunSheet runSheet, PoseSheet poses, UpgradeSheet upgrades,
        KnackSheet knacks, int runSeed, HandSheet? hands = null, FaceSheet? face = null, SoundSheet? sounds = null, InkSheet? ink = null, CameraShotSheet? shots = null, DuelCamera? duelCamera = null)
    {
        _shots = shots;
        _duelCamera = duelCamera;
        _inkSheet = ink;
        _soundSheet = sounds;
        _hands = hands;
        _face = face;
        _rules = rules;
        _poses = poses;
        _feel = feel;
        _brains = brains;
        _opponentMode = System.Math.Max(0, brains.Styles.ToList().FindIndex(b => b.Id == "monk"));
        _book = new TechniqueBook(techniques);
        // What can sit on a slot: everything that isn't a later hit of a string or a jump's air move.
        _starters = _book.Learnable.ToList();

        _playerLoadout = new Loadout(_book);
        _playerLoadout.Assign(Slot.Square, Find("luohan_quan_1"));
        _playerLoadout.Assign(Slot.L1, Find("timed_parry"));
        _playerLoadout.Assign(Slot.Triangle, Find("tiesha_zhang"));
        _playerLoadout.Assign(Slot.Cross, Find("qinggong_dash"));
        _playerLoadout.Assign(Slot.Circle, Find("fengxue"));
        _playerLoadout.Assign(Slot.R1, Find("xianliao_shu"));
        _playerLoadout.Assign(Slot.R2, Find("qinna_shou"));

        // The opponent gets the same starting techniques as you: 罗汉拳 on □, 铁砂掌 on △, 点穴 on ○, 轻功 dash on ✕, 少林柔掌 on L1, 佛心法 on R1,
        // 擒拿手 on R2.
        _dummyLoadout = new Loadout(_book);
        _dummyLoadout.Assign(Slot.Square, Find("luohan_quan_1"));
        _dummyLoadout.Assign(Slot.L1, Find("timed_parry"));
        _dummyLoadout.Assign(Slot.Triangle, Find("tiesha_zhang"));
        _dummyLoadout.Assign(Slot.Cross, Find("qinggong_dash"));
        _dummyLoadout.Assign(Slot.Circle, Find("fengxue"));
        _dummyLoadout.Assign(Slot.R1, Find("xianliao_shu"));
        _dummyLoadout.Assign(Slot.R2, Find("qinna_shou"));
        _doubleTap = new DoubleTap(rules.QuickStepTapWindow);
        foreach (var (_, moves) in MoveSets) foreach (var id in moves) Find(id);

        _run = new Run(runSheet, rules, _book, _starters, runSeed, upgrades, knacks);
        NewDuel();
    }

    /// <summary>Godot needs this; the arena is always built in code with the constructor above.</summary>
    public Arena() { }

    private Technique Find(string id) =>
        _book.Find(id) ?? throw new KeyNotFoundException($"techniques.csv has no '{id}', which the playtest needs");

    private int _practiceBout;

    /// <summary>
    /// The practice opponent's moves: an ordinary enemy's own strings, rolled afresh every bout (Chan, 2026-12-25); the boss, the
    /// dummy and a filmed scene keep the set they had.
    /// </summary>
    private Loadout PracticeFoe() =>
        UsingDummy || ShotFilming ? _dummyLoadout : _run.PracticeLoadout(_brains.Styles[_opponentMode].Id, ++_practiceBout) ?? _dummyLoadout;

    private void NewDuel()
    {
        _hudView.Fight++;
        _textDue = true;   // the HUD is right on the very next frame, physics step or not
        _voice = "";
        InkFlashReset();
        ClearShot();
        ClearMarks();
        _lean[0] = _lean[1] = 0;
        // A new fight: the guard hand starts from the stance's own, to be walked in again.
        _player?.NewFight();
        _opponent?.NewFight();
        _feelSlowTicks = 0;
        _feelSlowGlides = false;
        _slowOutLeft = 0;
        ClearKick();
        _cameraPlaced = false;
        _doubleTap?.Reset();
        _overFrames = 0;
        _duel = RunFighting ? _run.StartFight() : RunRoaming ? RoamDuel() : Duel.Start(_rules, _playerLoadout, PracticeFoe(), ShotQi, ShotFoeQi ?? ShotFoeMoveQi);
        // Chan's stun gauge (Dec 2026): the practice opponent (and the dummy) is an enemy too: no stamina, a stun gauge (rules stun_max).
        if (!RunFighting && !RunRoaming) _duel.Two.UseStunGauge(StunRules.FromRules(_rules));
        // A cleared chamber keeps the floor its fight was on (a mini boss's is bigger); chamber 0 has a normal one.
        if (_runMode) _duel.ArenaWidthCm = RunFloorCm;
        else if (PracticeBoss) _duel.ArenaWidthCm = _rules.BossArenaWidth;
        if (IsInsideTree()) BuildFloor(_duel.ArenaWidthCm);
        _healSeenTick[0] = _healSeenTick[1] = -1;
        PickOpponentModel();
        PickMusic();
        if (_healVoices[0] != null) { StopHealChannel(Side.One); StopHealChannel(Side.Two); }
        // A new seed each duel, counted up from 1: the brain's choices change from duel to duel but every run is repeatable.
        _duelNumber++;
        _brain = RunFighting ? new Brain(RunBrainStyle, _run.Enemy!.BrainSeed)
            {
                OpeningFrames = _run.Enemy.OpeningFrames, StepEscapePct = _run.Enemy.StepEscapePct, PausesOnStepIn = _run.Enemy.PausesOnStepIn,
            }
            .WithEscapeHits(_run.Enemy.EscapeHits, _run.Enemy.EscapeHitsFree)
            : RunRoaming || UsingDummy ? null : new Brain(_brains.Styles[_opponentMode], _duelNumber) { Active = _opponentActive };
        // A brain opponent loses you when you jump over it (纵云梯): it notices after its reaction time, then turns round over its
        // relock frames, backing away from you.
        _duel.Two.CanLoseLock = _brain != null;
        _brain?.SetUpLockOn(_duel.Two);
        // Chan's 架势: in practice the opponent's poise comes from its brain (novice light, monk medium, master heavy); a run's fight
        // already has its enemy's from run.csv. You and the dummy have none.
        if (!RunFighting) _brain?.SetUpPoise(_duel.Two, _rules);
        // Its body's size comes from its brain, in a run too (brains.csv size: the monk is bigger; the dummy and you are 100%).
        _brain?.SetUpSize(_duel.Two);
        // Single player, never PvP (Chan): you get the edge. Only the boss may block out of hitstun too.
        _duel.FavourOne(RunFighting && _run.Enemy!.IsBoss);
        // A cleared chamber (or chamber 0): nobody to fight, walk free with the camera.
        _duel.Roaming = RunRoaming;
        // Chan's run (Dec 2026): a quick step held on runs, for you only (fights and roaming alike).
        _duel.One.CanRun = true;
        if (RunRoaming) StartRoamFacing();
        // The training dummy (Chan, Dec 2026: to judge hits on) stands completely still: it never acts nor turns, only gets up.
        _duel.Two.HoldsFacing = UsingDummy;
        if (RunFighting) _brain!.Active = true;
        _clock = new FeelClock(_duel, _feel) { HitStopOn = _feelOn };
        _thudFor[0] = _thudFor[1] = -1;
        _thudKo[0] = _thudKo[1] = false;
        _combo = 0;
        _comboBy = null;
        ClearFloats();
    }

    private bool UsingDummy => !_runMode && _opponentMode >= _brains.Styles.Count;

    /// <summary>The opponent's name for the screen: the brain row's name, or "Training dummy".</summary>
    private string OpponentName => RunFighting ? RunBrainStyle.Name : RunRoaming ? "木人桩 (wooden dummy)" : UsingDummy ? "Training dummy" : _brains.Styles[_opponentMode].Name;

    /// <summary>This tick's buttons and stick for the opponent. Not called during hit-stop, so its timers stay in step with the fight.</summary>
    private BrainInput OpponentInput()
    {
        // (No brain: the training dummy, or roaming with nobody there. Nothing is ever pressed.)
        return _brain?.Think(_duel, Side.Two) ?? new BrainInput(SlotInput.None, MoveInput.None);
    }

    /// <summary>Switch to the next opponent (each brain row, then the training dummy) and start a new duel.</summary>
    private void NextOpponent(int by)
    {
        int count = _brains.Styles.Count + 1;
        _opponentMode = (_opponentMode + by + count) % count;
        NewDuel();
        _event.Text = $"New duel against: {OpponentName}.";
    }

    private void ToggleOpponent()
    {
        _opponentActive = !_opponentActive;
        if (_brain != null) _brain.Active = _opponentActive;
    }

    // ---------------------------------------------------------------- headless check

    /// <summary>
    /// Runs the duel for <paramref name="ticks"/> ticks with no screen, the player fighting
    /// back with a training dummy's presses against the opponent brain, hit-stop on. Returns how many hits landed, and how many
    /// ticks were hit-stop. Used by the boot check.
    /// </summary>
    public int Simulate(int ticks, out int frozenTicks)
    {
        var player = TrainingDummy.FromRules(_rules, Slot.Square);
        frozenTicks = 0;
        for (int i = 0; i < ticks && !_duel.IsOver; i++)
        {
            if (_clock.IsFrozen)
            {
                frozenTicks++;
                _clock.Step(SlotInput.None, SlotInput.None);
                continue;
            }
            // Circle and close in now and then, so the boot check walks the floor in 3D too.
            var walk = i % 90 < 10 ? MoveInput.WalkForward : i % 90 < 30 ? MoveInput.WalkRight : MoveInput.None;
            if (i % 150 == 75) walk = MoveInput.Step(StepDirection.Left);
            var opponent = OpponentInput();
            _clock.Step(player.Think(_duel.One), opponent.Slots, walk, opponent.Move);
        }
        return _duel.Hits.Count;
    }

    // ---------------------------------------------------------------- scene

    public override void _Ready()
    {
        _world = InkPage.World();
        AddChild(new WorldEnvironment { Environment = _world });
        AddChild(InkPage.Sun());
        _camera = new Camera3D { Fov = FightFov };
        AddChild(_camera);
        BuildSounds();
        BuildHealSounds();
        PickMusic();
        BuildFloor(_duel.ArenaWidthCm);

        _player = Body("Player");
        _opponent = Body("Opponent");
        _playerModel = FighterModel.Load(FighterModel.HeroPath, _hands, _face, out var modelProblem);
        if (_playerModel != null)
        {
            _player.AddChild(_playerModel);
            _player.Model = _playerModel;
        }
        else GD.PushWarning($"Hero model: {modelProblem}");
        PickOpponentModel();
        ShowModel(_modelOn);
        _player.Figure = FighterModel.HeroFigure;
        _opponent.Figure = FighterModel.OpponentFigure;
        AddChild(_playerShadow = new FootShadow(1));
        AddChild(_opponentShadow = new FootShadow(2));
        AddChild(_playerLines = new FigureLines(FighterModel.HeroFigure));
        AddChild(_opponentLines = new FigureLines(FighterModel.OpponentFigure));
        BuildMarks();
        _playerReach = ReachBar();
        _opponentReach = ReachBar();

        var layer = _hudLayer = new CanvasLayer();
        AddChild(layer);
        // A font with Chinese and the □△○✕ symbols: Windows' Microsoft YaHei, with fallbacks for other systems.
        var font = _font = new SystemFont
        {
            FontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Segoe UI Symbol", "sans-serif" },
            AllowSystemFallback = true,
        };
        var hud = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = PlaytestTheme(font) };
        hud.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(hud);
        BuildHud(layer);
        BuildInkPass(layer);
        _status = Rich(new Vector2(16, 12), new Vector2(1100, 90));
        _event = Rich(new Vector2(16, 100), new Vector2(1100, 70));
        _pad = new Label { Position = new Vector2(16, 170) };
        _help = new Label
        {
            AnchorTop = 1, AnchorBottom = 1, AnchorRight = 1,
            OffsetLeft = 16, OffsetRight = -16, OffsetTop = -64, OffsetBottom = -8,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _legend = new RichTextLabel
        {
            AnchorTop = 1, AnchorBottom = 1, AnchorRight = 1,
            OffsetLeft = 16, OffsetRight = -16, OffsetTop = -150, OffsetBottom = -66,
            VerticalAlignment = VerticalAlignment.Bottom,
            BbcodeEnabled = true,
            ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Text = Legend,
        };
        // Chan's combo chains: your chain's numbers and the hits in a row, at the right like a fighting game's counter.
        _chainLabel = new InkLabel
        {
            AnchorLeft = 1, AnchorRight = 1,
            OffsetLeft = -420, OffsetRight = -24, OffsetTop = 230, OffsetBottom = 380,
            BbcodeEnabled = true,
            ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        // The pause menu fills most of the screen and scrolls (Chan, 2026-12-17: the list ran off the bottom, so 鹤形拳 at its end
        // couldn't be seen): it follows the highlighted row, and the mouse wheel scrolls it too.
        _menuBack = new ColorRect
        {
            Color = Brand.MenuBack, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 60, OffsetTop = 40, OffsetRight = -60, OffsetBottom = -40,
        };
        _menu = new RichTextLabel
        {
            AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 80, OffsetTop = 56, OffsetRight = -80, OffsetBottom = -56,
            BbcodeEnabled = true,
            ScrollActive = true,
            FitContent = false,
            MouseFilter = Control.MouseFilterEnum.Pass,
            Visible = false,
        };
        // The menus are light text on a dark panel (the Ink page comes in phase 7).
        _menu.AddThemeColorOverride("default_color", Brand.Ink.Ink);
        _menu.AddThemeConstantOverride("outline_size", 0);
        foreach (var c in new Control[] { _status, _event, _pad, _help, _legend, _chainLabel, _menuBack, _menu }) hud.AddChild(c);
        BuildMenuPage(layer, hud);

        _event.Text = _runMode ? "Demo run: choose your first move. (F4 switches to the practice arena.)" : "Walk any way with W/A/S/D or the left stick: the camera stays behind you, locked on to your opponent. Fight with your slot buttons. Tab / Start pauses: switch each category between its two moves (your opponent copies you), or pick the opponent. T / Select makes it stand still.";
        RefreshMenu();
    }

    /// <summary>The floor that is built, and how wide it is each way in cm (0 before the first).</summary>
    private Node3D? _floor;
    private int _floorWidthCm;

    /// <summary>
    /// The test chamber (Chan's sketches: a 藏经阁 hall in a prison maze; ChamberRoom), built round the floor, on by default;
    /// F6 goes back to the plain floor. Look only.
    /// </summary>
    private ChamberRoom? _room;
    private bool _roomOn = true;
    /// <summary>The chamber's ink paint (Chan's sketches); F7 shows the grey blocks it was laid out with.</summary>
    private bool _inkOn = true;
    private Godot.Environment _world = null!;
    /// <summary>The HUD's layer (FightShots hides it for its check renders).</summary>
    private CanvasLayer _hudLayer = null!;

    /// <summary>Shows the chamber or the plain floor, on the same page.</summary>
    private void ShowRoom(bool on)
    {
        _roomOn = on;
        if (_room != null) _room.Visible = on;
        if (_floor != null) _floor.Visible = !on;
    }

    /// <summary>Each frame: whatever of the chamber stands between the camera and the fighters is hidden.</summary>
    private void RoomCutaway(float delta)
    {
        if (_room == null || !_roomOn || _camera == null) return;
        SyncRoomExits();
        var chest = new Vector3(0, 1.2f, 0);
        _room.Cutaway(_camera.GlobalPosition, delta, _player.GlobalPosition + chest, _opponent.GlobalPosition + chest);
    }

    /// <summary>
    /// The square floor (<paramref name="widthCm"/> each way: arena_width, or boss_arena_width for a mini boss or the boss): paper
    /// with a hair line every metre out from the middle and a heavier one round its edge (ink_floor.gdshader), so movement reads
    /// at a glance. Rebuilt only when the width changes; the chamber round it, when that or its kind does.
    /// </summary>
    private void BuildFloor(int widthCm)
    {
        if (_floor != null && widthCm == _floorWidthCm)
        {
            if (_room!.Kind != RoomWanted) BuildRoom(widthCm, RoomExits);
            return;
        }
        _floor?.QueueFree();
        _floor = new Node3D { Name = "Floor" };
        AddChild(_floor);
        _floorWidthCm = widthCm;
        float size = widthCm / 100f;
        var page = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/ink_floor.gdshader") };
        InkPage.Set(page);
        page.SetShaderParameter("half_width", size / 2);
        _floor.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(size + 2, size + 2) }, MaterialOverride = page });
        // The chamber round it, sized to this floor (a mini boss's and the boss's are bigger).
        BuildRoom(widthCm, RoomExits);
    }

    /// <summary>How many ways out the chamber shows: the run's (Run.ExitDoorCount); none in the practice arena.</summary>
    private int RoomExits => _runMode ? _run.ExitDoorCount : 0;

    /// <summary>Whose chamber you are in, or about to fight in (its card is up): null in the practice arena, on the title and in chamber 0.</summary>
    private EnemyPlan? ChamberEnemy => _runMode && !TitleUp && _run.Chamber > 0 ? _run.Enemy : null;

    /// <summary>The run's floor here: a mini boss's and the boss's are bigger, after the fight too.</summary>
    private int RunFloorCm => ChamberEnemy is { FightsOnBigFloor: true } ? _rules.BossArenaWidth : _rules.ArenaWidth;

    /// <summary>
    /// The room by the chamber's enemy (Chan's environment brief, 2026-12-22): the scripture hall for the common and uncommon,
    /// chamber 0 and the practice arena; the moon-gate hall behind the rare doors; the Buddha hall for a mini boss; the summit
    /// courtyard for the boss.
    /// </summary>
    private ChamberRoom.RoomKind RoomWanted => ShotRoom ?? ChamberEnemy?.Tier switch
    {
        EnemyTier.Rare => ChamberRoom.RoomKind.MoonGate,
        EnemyTier.Miniboss => ChamberRoom.RoomKind.BuddhaHall,
        EnemyTier.Boss => ChamberRoom.RoomKind.Summit,
        // (practice against the 方丈: the mini boss's hall and the boss's courtyard, bout by bout)
        null when PracticeBoss => _practiceBout % 2 == 1 ? ChamberRoom.RoomKind.BuddhaHall : ChamberRoom.RoomKind.Summit,
        _ => ChamberRoom.RoomKind.ScriptureHall,
    };

    private void BuildRoom(int widthCm, int exits)
    {
        _room?.QueueFree();
        _room = new ChamberRoom(widthCm, exits, _inkOn, RoomWanted);
        AddChild(_room);
        ShowRoom(_roomOn);
    }

    /// <summary>
    /// Rebuilds the chamber when it should be another (a new chamber's room, floor or number of ways out), once no door is
    /// swinging open, so the far wall always has exactly the doors that can be gone through (Chan). The next chamber is built
    /// behind its card, which covers the screen: the change isn't seen, and the fight starts without a wait.
    /// </summary>
    private void SyncRoomExits()
    {
        if (_room == null || _room.Busy) return;
        if (_runMode) BuildFloor(RunFloorCm);
        if (_room.Exits != RoomExits) BuildRoom(_floorWidthCm, RoomExits);
        if (RunRoaming) _room.UnlockExits();
    }

    /// <summary>Shows the player (and the opponent, if it has a model) as the 3D model (if it loaded) or as the stick figure.</summary>
    private void ShowModel(bool on)
    {
        _modelOn = on && _playerModel != null;
        if (_playerModel != null) _playerModel.Visible = _modelOn;
        _player.FigureVisible = !_modelOn;
        bool foe = _modelOn && _opponentModel != null;
        if (_opponentModel != null) _opponentModel.Visible = foe;
        _opponent.FigureVisible = !foe;
    }

    /// <summary>The opponent's model tier for this fight (null: none, the stick figure stays).</summary>
    private string? OpponentTier()
    {
        if (ShotFoeTier != null) return ShotFoeTier;
        if (RunRoaming || UsingDummy) return null;
        if (RunFighting && (_run.Enemy!.IsBoss || _run.Enemy.IsMiniboss)) return "boss";
        string brain = RunFighting ? _run.Enemy!.BrainId : _brains.Styles[_opponentMode].Id;
        return brain switch { "novice" => "easy", "thin" => "thin", "skillful" => "skillful", "monk" => "medium", "master" => "boss", _ => null };
    }

    /// <summary>Puts this fight's opponent model on the opponent (loading it the first time), the others hidden.</summary>
    private void PickOpponentModel()
    {
        if (_opponent == null || !IsInsideTree()) return;
        var tier = OpponentTier();
        FighterModel? model = null;
        if (tier != null && !_enemyModels.TryGetValue(tier, out model))
        {
            model = FighterModel.Load(FighterModel.EnemyPath(tier), _hands, out var problem);
            if (model == null) GD.PushWarning($"Enemy model ({tier}): {problem}");
            else
            {
                model.Visible = false;
                model.Figure = FighterModel.OpponentFigure;
                _opponent.AddChild(model);
            }
            _enemyModels[tier] = model;
        }
        if (_opponentModel != null && _opponentModel != model) _opponentModel.Visible = false;
        _opponentModel = model;
        _opponent.Model = model;
        ShowModel(_modelOn);
        model?.ResetSprings();
    }

    private Mannequin Body(string name)
    {
        // Jogging at ease plays the pose sheet's jog cycle, moved on by the distance covered (jog_stride per cycle; look only).
        // The guard hand's lock on the enemy's head (look only): only your fighter is given a head to lock on to (Place).
        // The head's lock on the opponent (look only; the head_lock moves, 扫堂腿): both fighters look at each other (Place).
        var m = new Mannequin
        {
            Name = name, JogStrideCm = _rules.JogStride, RunStrideCm = _rules.RunStride, RunStopFrames = _rules.RunStopFrames, HitReturnFrames = _rules.HitReturnFrames, GuardLockSteps = _rules.GuardLockSteps, GuardLockTurn = _rules.GuardLockTurn,
            HeadLockTurn = _rules.HeadLockTurn, HeadLockBehind = _rules.HeadLockBehind,
        };
        AddChild(m);
        return m;
    }

    /// <summary>The strike's reach shown on the floor: a wedge as wide as its hit angle, as long as its reach, in outline (one pixel, no fill).</summary>
    private MeshInstance3D ReachBar()
    {
        var m = new MeshInstance3D { MaterialOverride = InkPage.Flat(Brand.Ink.Paper), Visible = false };
        AddChild(m);
        return m;
    }

    private readonly Dictionary<int, ArrayMesh> _wedges = new();

    /// <summary>The outline of a flat wedge of radius 1 m, <paramref name="degrees"/> wide, pointing along -Z (a node's forward).</summary>
    private ArrayMesh Wedge(int degrees)
    {
        if (_wedges.TryGetValue(degrees, out var mesh)) return mesh;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.LineStrip);
        int segments = System.Math.Max(2, degrees / 6);
        float half = Mathf.DegToRad(degrees / 2f);
        st.AddVertex(Vector3.Zero);
        for (int i = 0; i <= segments; i++)
        {
            float a = -half + 2 * half * i / segments;
            st.AddVertex(new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)));
        }
        st.AddVertex(Vector3.Zero);
        mesh = st.Commit();
        _wedges[degrees] = mesh;
        return mesh;
    }

    /// <summary>The playtest text in ink on paper, with a paper edge so it reads over the black racks too. A stopgap until phase 6's HUD.</summary>
    private static Theme PlaytestTheme(Font font)
    {
        var theme = new Theme { DefaultFont = font, DefaultFontSize = 18 };
        foreach (var (type, colour) in new[] { ("Label", "font_color"), ("RichTextLabel", "default_color") })
        {
            theme.SetColor(colour, type, Brand.Ink.Paper);
            theme.SetColor("font_outline_color", type, Brand.Paper.Paper);
            theme.SetConstant("outline_size", type, Brand.PlaytestTextEdge);
        }
        return theme;
    }

    private static InkLabel Rich(Vector2 position, Vector2 size) => new()
    {
        Position = position,
        Size = size,
        BbcodeEnabled = true,
        ScrollActive = false,
        FitContent = true,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    // ---------------------------------------------------------------- input

    public override void _Input(InputEvent e)
    {
        // Played by a FightShots script: the pad, keyboard and mouse do nothing.
        if (Script != null) return;
        if (Controls.DeviceOf(e) is { } device) _glyphs = device;
        var described = Controls.Describe(e);
        if (described != null) _lastPadInput = described;

        var command = Controls.CommandOf(e);
        var slot = Controls.SlotPressed(e);

        if (command == Command.ModeToggle)
        {
            ToggleRunMode();
            return;
        }
        if (_runMode && RunInput(e, command, slot)) return;

        if (command == Command.DummyToggle)
        {
            if (UsingDummy)
            {
                _event.Text = "The training dummy always stands still. Hit it as much as you like.";
                return;
            }
            ToggleOpponent();
            _event.Text = _opponentActive ? "Your opponent fights again." : "Your opponent stands still. Hit it as much as you like.";
            RefreshMenu();
            return;
        }
        // On a pad, Start after a KO starts the next duel instead of opening the loadout.
        if (command == Command.Menu && e is InputEventJoypadButton && _duel.IsOver && !_menuOpen) command = Command.Restart;
        if (command == Command.Menu)
        {
            _menuOpen = !_menuOpen;
            _pending = 0;
            RefreshMenu();
            return;
        }
        if (command == Command.Restart)
        {
            NewDuel();
            _pending = 0;
            _event.Text = "New duel.";
            return;
        }
        if (command == Command.SlowMotion)
        {
            _slowMotion = !_slowMotion;
            return;
        }
        if (command == Command.ModelToggle)
        {
            ShowModel(!_modelOn);
            _event.Text = _playerModel == null ? "The hero's 3D model didn't load (see the Output panel)."
                : _modelOn ? "3D model [b]on[/b]: you are 智诛, posed by poses.csv with hands.csv's hand shapes (your opponent too, if it has a model). F5 goes back to the stick figure."
                : "Stick figure. F5 shows the 3D model.";
            return;
        }
        if (command == Command.RoomToggle)
        {
            ShowRoom(!_roomOn);
            if (_runMode) RefreshDoors();
            _event.Text = _roomOn
                ? "The test chamber [b]on[/b] (Chan's 藏经阁 prison hall; anything between the camera and the fighters hides). F6 goes back to the plain floor, F7 switches its ink paint and the grey blocks."
                : "The plain floor. F6 shows the test chamber.";
            return;
        }
        if (command == Command.HitboxToggle)
        {
            _showHitboxes = !_showHitboxes;
            _event.Text = _showHitboxes
                ? "Hit areas [b]on[/b]: a strike's reach shows as a wedge outlined on the floor through its wind-up and hit. F8 hides them."
                : "Hit areas [b]off[/b]: no wedges on the floor. F8 shows them.";
            return;
        }
        if (command == Command.StateColours)
        {
            _stateColours = !_stateColours;
            _event.Text = _stateColours
                ? "State colours [b]on[/b] (a debug aid): the stick figures (F5) are painted by state. F10 hides them."
                : "State colours [b]off[/b]: the stick figures are plain. F10 shows them.";
            return;
        }
        if (command == Command.InkToggle)
        {
            _inkOn = !_inkOn;
            if (_room != null) _room.Inked = _inkOn;
            _event.Text = _inkOn
                ? "The chamber's ink paint [b]on[/b]: paper, ink and black lines. F7 shows the grey blocks."
                : "The chamber's grey blocks (the layout version). F7 brings back the ink paint.";
            return;
        }
        if (command == Command.FeelKit)
        {
            _feelOn = !_feelOn;
            _clock.HitStopOn = _feelOn;
            _event.Text = _feelOn
                ? "Feel kit [b]on[/b]: hit-stop, sparks, sound, camera shake and hit reactions. F3 turns it off to compare."
                : "Feel kit [b]off[/b]: no hit-stop, sparks, sound, camera moves or hit reactions. Knockback still happens (it's a rule). F3 turns it back on.";
            return;
        }
        if (command == Command.FloatingText)
        {
            _floatingText = !_floatingText;
            if (!_floatingText) ClearFloats();
            Say(Words.Of(_floatingText ? "say.floats_on" : "say.floats_off"));
            return;
        }
        if (command == Command.DebugText)
        {
            ToggleDebugText();
            return;
        }
        if (command == Command.ReduceFlashing)
        {
            ToggleReduceFlashing();
            return;
        }
        if (command == Command.DramaticCamera)
        {
            StepCameras();
            return;
        }

        if (_menuOpen)
        {
            int rows = SetRows + _starters.Count + 2; // move sets, opponent moves, techniques, the opponent row, the restart row
            bool sideways = command == Command.MenuLeft || command == Command.MenuRight;
            if (command == Command.MenuUp) _menuRow = (_menuRow + rows - 1) % rows;
            else if (command == Command.MenuDown) _menuRow = (_menuRow + 1) % rows;
            else if (_menuRow < MoveSets.Length && (sideways || slot != null)) SwitchSet(_menuRow);
            else if (_menuRow == MoveSets.Length && (sideways || slot != null)) ToggleMirror();
            else if (slot != null) PutOnSlot(slot.Value);
            else if (sideways && _menuRow == OpponentRow)
                NextOpponent(command == Command.MenuLeft ? -1 : 1);
            else if (sideways && _menuRow >= SetRows && _menuRow < OpponentRow)
                StepLevels(_starters[_menuRow - SetRows], command == Command.MenuLeft ? -1 : 1);
            RefreshMenu();
            return;
        }

        if (slot != null) _pending |= (byte)(1 << (int)slot.Value);
    }

    private int OpponentRow => SetRows + _starters.Count;
    private int RestartRow => OpponentRow + 1;

    /// <summary>Which of a category's moves you have on a button (its index in the set), or -1 for none.</summary>
    private int SetChoice(int set)
    {
        var (_, moves) = MoveSets[set];
        foreach (var s in Slots.All)
            for (int i = 0; i < moves.Length; i++)
                if (_playerLoadout[s] == Find(moves[i])) return i;
        return -1;
    }

    /// <summary>Swap a category's move for the next one in its set, on whatever button it sits on (the opponent too, while it mirrors you).</summary>
    private void SwitchSet(int set)
    {
        var (category, moves) = MoveSets[set];
        int now = SetChoice(set);
        if (now < 0)
        {
            _event.Text = $"No {category} move is on a button: put one on a button below first.";
            return;
        }
        var next = Find(moves[(now + 1) % moves.Length]);
        _playerLoadout.Replace(Find(moves[now]), next);
        MirrorLoadout();
        _event.Text = $"{category}: now {next.Name}.";
    }

    /// <summary>
    /// Practice (Chan, to try 罗汉拳's rework): the build of skill levels <paramref name="move"/> has: 0 = none, else 1 + the
    /// options taken from Lv1 to its top level read as a binary number (A = 0, B = 1), so 1 is all A and the last all B.
    /// -1 when it has some other set of levels (fewer than all).
    /// </summary>
    private int LevelBuild(Technique move)
    {
        var picks = _playerLoadout.PicksOf(move);
        if (picks.Count == 0) return 0;
        if (picks.Count != _run.Upgrades.MaxLevel(move.Id)) return -1;
        return 1 + picks.Aggregate(0, (bits, p) => bits * 2 + (p.Option == 'B' ? 1 : 0));
    }

    /// <summary>"Lv1 A · Lv2 B ..." for the levels <paramref name="move"/> has, or "no levels".</summary>
    private string LevelsText(Technique move)
    {
        var picks = _playerLoadout.PicksOf(move);
        return picks.Count == 0 ? "no levels" : string.Join(" ", picks.Select(p => p.Option));
    }

    /// <summary>
    /// Practice: ←/→ on a move's row steps through its whole builds (none, then every A/B choice at every level), so each
    /// option can be tried without a run. Only moves whose every level is built.
    /// </summary>
    private void StepLevels(Technique move, int step)
    {
        var sheet = _run.Upgrades;
        int max = sheet.MaxLevel(move.Id);
        if (max == 0 || !Enumerable.Range(1, max).All(l => sheet.IsReady(move.Id, l)))
        {
            _event.Text = $"{move.Name}: no skill levels to try yet.";
            return;
        }
        int builds = (1 << max) + 1;
        int now = System.Math.Max(0, LevelBuild(move));
        int next = (now + step + builds) % builds;
        _playerLoadout.ClearPicks(move);
        for (int level = 1; next > 0 && level <= max; level++)
        {
            bool b = (((next - 1) >> (max - level)) & 1) == 1;
            _playerLoadout.AddPick(move, sheet.At(move.Id, level)[b ? 1 : 0]);
        }
        _event.Text = next == 0 ? $"{move.Name}: no levels." :
            $"{move.Name}: " + string.Join("  ·  ", _playerLoadout.PicksOf(move).Select(p => $"{p.Label}: {p.Text}"));
    }

    private void ToggleMirror()
    {
        _opponentMirrors = !_opponentMirrors;
        MirrorLoadout();
    }

    /// <summary>While mirroring, the opponent gets exactly your buttons; otherwise the starting set.</summary>
    private void MirrorLoadout()
    {
        foreach (var s in Slots.All)
        {
            var t = _opponentMirrors ? _playerLoadout[s] : StartingSet(s);
            if (t == null) _dummyLoadout.Clear(s);
            else _dummyLoadout.Assign(s, t);
        }
    }

    /// <summary>The starting set on each button: 罗汉拳 □, 铁砂掌 △, 打穴冲指 ○, dash ✕, 少林柔掌 L1, 佛心法 R1, 小擒拿手 R2.</summary>
    private Technique? StartingSet(Slot s) => s switch
    {
        Slot.Square => Find("luohan_quan_1"),
        Slot.Triangle => Find("tiesha_zhang"),
        Slot.Circle => Find("fengxue"),
        Slot.Cross => Find("qinggong_dash"),
        Slot.L1 => Find("timed_parry"),
        Slot.R1 => Find("xianliao_shu"),
        Slot.R2 => Find("qinna_shou"),
        _ => null,
    };

    /// <summary>In the loadout screen, a slot button puts the highlighted technique on that slot.</summary>
    private void PutOnSlot(Slot target)
    {
        if (_menuRow == OpponentRow)
        {
            NextOpponent(1);
            return;
        }
        if (_menuRow == RestartRow)
        {
            NewDuel();
            _menuOpen = false;
            _event.Text = "New duel.";
            return;
        }
        var technique = _starters[_menuRow - SetRows];
        Slot? from = null;
        foreach (var s in Slots.All) if (_playerLoadout[s] == technique) from = s;
        if (from == target) return;
        if (from != null) _playerLoadout.Swap(from.Value, target); // whatever was on target moves to the old slot
        else _playerLoadout.Assign(target, technique);
        MirrorLoadout();
    }

    private void RefreshMenu()
    {
        _textDue = true;   // a page that opens or closes takes the HUD with it on the same frame
        if (_runMode)
        {
            RefreshRunScreen();
            return;
        }
        if (_page.Screen != MenuScreen.None || !_playtest.Visible) ShowRunPage();   // the practice arena: no run page
        _menu.Visible = _menuOpen;
        _menuBack.Visible = _menuOpen;
        if (!_menuOpen) return;

        var sb = new System.Text.StringBuilder();
        int picked = 0; // the paragraph (text line) of the highlighted row, for the scroll
        void Row(bool on, string line, bool wholeLine = true)
        {
            if (on) picked = Paragraph(sb);
            sb.Append(!on ? $"   {line}\n" : wholeLine ? $"[color=#ffd11a]▶ {line}[/color]\n" : $"[color=#ffd11a]▶[/color] {line}\n");
        }
        sb.Append("[font_size=26][b]Loadout[/b][/font_size]   (the fight is paused)   [color=#aaaaaa]↑/↓ scrolls the list[/color]\n\n");
        sb.Append("[b]Moves[/b]: pick a category with W/S, ↑/↓ or the D-pad, then ←/→ (or any button) switches to its next move.\n");
        for (int i = 0; i < MoveSets.Length; i++)
        {
            var (category, moves) = MoveSets[i];
            int choice = SetChoice(i);
            string Pick(string id, int which) => choice == which ? $"[b][color=#7dffb0]【{Find(id).Name}】[/color][/b]" : Find(id).Name;
            var line = $"{category}   {string.Join("   /   ", moves.Select((id, k) => Pick(id, k)))}" + (choice < 0 ? "   (none is on a button)" : "");
            Row(i == _menuRow, line, wholeLine: false);
        }
        var mirrorLine = $"Opponent's moves: {(_opponentMirrors ? "[b]the same as yours[/b]" : "[b]the starting set[/b]")}  (←/→ to change)";
        Row(_menuRow == MoveSets.Length, mirrorLine);
        sb.Append("\n[b]Buttons[/b]: choose a technique, then press the button you want it on. If something was already there, the two swap.\n");
        sb.Append("←/→ on a technique tries its skill levels: no levels, then every build (A or B at each level, Lv1 first).\n");
        for (int i = 0; i < _starters.Count; i++)
        {
            var t = _starters[i];
            var on = Slots.All.Where(s => _playerLoadout[s] == t).Select(Slots.Label).ToList();
            var where = on.Count == 0 ? "not on a button" : "on " + string.Join(", ", on);
            var line = $"{t.Name}  ·  {t.Category}  ·  {where}  ·  levels: {LevelsText(t)}";
            Row(i + SetRows == _menuRow, line);
            // Its command list, while it is highlighted and on a button (the run's pause draws the same).
            if (i + SetRows == _menuRow && on.Count > 0)
                foreach (var command in CommandList.Of(_playerLoadout, Slots.All.First(s => _playerLoadout[s] == t)))
                    sb.Append($"         {command.Text(Controls.KeyName)}\n");
        }
        var what = UsingDummy ? "never moves or attacks, only gets up" : "walks in, attacks, parries, steps aside";
        var dummyLine = $"Opponent: {OpponentName} ({what}){(_opponentActive || UsingDummy ? "" : ", standing still")}  (any button or ←/→ to change and restart; Select or T: stand still)";
        Row(_menuRow == OpponentRow, dummyLine);
        var restartLine = "Restart the duel  (press any button)";
        Row(_menuRow == RestartRow, restartLine);

        sb.Append("\n[b]Your buttons[/b]\n");
        foreach (var s in Slots.All)
        {
            var t = _playerLoadout[s];
            sb.Append($"{Slots.Label(s),-3}  {(t == null ? "—" : t.Name),-22}  [color=#aaaaaa]{Controls.LabelOf(s)}[/color]\n");
        }
        sb.Append("\nTab, Esc or the pad's Start button closes this screen.");
        sb.Append($"\nF11: reduce flashing ({(ReduceFlashing ? "on" : "off")}).");
        _menu.Text = sb.ToString();
        // Keep the highlighted row in view, with a few rows above it (the top rows show the heading too).
        _menu.ScrollToParagraph(picked < 8 ? 0 : picked - 4);
    }

    /// <summary>How many text lines (paragraphs) the menu text holds so far: the next one's number.</summary>
    private static int Paragraph(System.Text.StringBuilder sb)
    {
        int n = 0;
        for (int i = 0; i < sb.Length; i++) if (sb[i] == '\n') n++;
        return n;
    }

    // ---------------------------------------------------------------- the fixed tick

    public override void _PhysicsProcess(double delta)
    {
        _physicsFrame++;
        // A tick every frame; every second frame at half speed (F1); slower in a feel slowdown (a just dodge, a stun gauge
        // broken, the knockout). A hit-stop freeze plays out at its own pace first: the slowdown starts after it.
        bool slowNow = _feelSlowTicks > 0 && !(_clock.IsFrozen && !_duel.IsOver);
        int every = slowNow ? _feelSlowEvery : _slowMotion ? 2 : 1;
        if (_duel.IsOver) _overFrames++;
        // A slowdown over: back up to full speed over its slow_out frames, the bodies gliding between ticks.
        bool easing = _slowOutLeft > 0 && _feelSlowTicks == 0 && !_slowMotion && !(_clock.IsFrozen && !_duel.IsOver)
            && !_menuOpen && !RunScreenUp && !HoldStill;
        float easeSpeed = 1f;
        bool due = _framesSinceStep + 1 >= every;
        if (easing)
        {
            float t = (_slowOutLength - _slowOutLeft + 1f) / (_slowOutLength + 1f);
            easeSpeed = Mathf.Lerp(_slowOutFrom, 1f, t * t * (3 - 2 * t));
            // (at the end a touch over full speed until the picture has caught up with the latest tick, so nothing skips)
            if (_slowOutLeft > 1) _slowOutLeft--;
            else easeSpeed = CatchUpSpeed;
            _slowOutPhase += easeSpeed;
            due = _slowOutPhase > 1.0001f;
            if (due) _slowOutPhase -= 1f;
            if (_slowOutLeft == 1 && _slowOutPhase >= 2f - CatchUpSpeed) _slowOutLeft = 0;
        }
        // The ink marks' time: the fight's on screen, held in hit-stop, a part of a frame at a time in slow motion.
        bool paused = _menuOpen || RunScreenUp || HoldStill, held = _clock.IsFrozen && !_duel.IsOver, stepped = false;
        if (!_menuOpen && !RunScreenUp && !HoldStill && due)
        {
            if (slowNow && --_feelSlowTicks == 0)
            {
                _slowOutLeft = _slowOutLength = _slowOut;
                _slowOutFrom = _slowOutPhase = 1f / _feelSlowEvery;
            }
            stepped = true;
            Step();
            LandingThuds();
            _stepStamp++;
            _framesSinceStep = 0;
        }
        else _framesSinceStep++;
        if (!_menuOpen && !RunScreenUp && !HoldStill) InkFlashTick();
        // The knockout's slowdown: each body glides from what it showed toward the latest tick (look only), so a quarter
        // speed plays smoothly instead of in jumps. Otherwise each frame shows the latest tick as it is.
        bool glide = easing || (_duel.IsOver || _feelSlowGlides) && slowNow && _feelSlowEvery > 1;
        float tween = easing ? System.Math.Min(1f, _slowOutPhase) : glide ? System.Math.Min(1f, (_framesSinceStep + 1f) / _feelSlowEvery) : 1f;
        foreach (var body in new[] { _player, _opponent })
        {
            body.StepStamp = glide ? _stepStamp : -1;
            body.Tween = tween;
        }
        Draw();
        MarksThisFrame(paused || held ? 0f : easing ? easeSpeed : 1f / every, stepped && !held);
        if (stepped) KickThisTick();
        _textDue = true;
        Ticked?.Invoke();
    }

    private void Step()
    {
        if (_duel.IsOver)
        {
            _pending = 0;
            // The knocked-out body falls on, lands and lies there (look only).
            _duel.TickOver();
            return;
        }

        bool oneWasStunned = _duel.One.State == FighterState.Hitstun;
        bool twoWasStunned = _duel.Two.State == FighterState.Hitstun;
        // Still reeling (hitstun, dizzy, kneeling, staggered): a hit now carries the combo on.
        bool oneWasReeling = _duel.One.IsReeling, twoWasReeling = _duel.Two.IsReeling;
        bool oneWasExhausted = _duel.One.IsExhausted, twoWasExhausted = _duel.Two.IsExhausted;
        var oneMoveBefore = _duel.One.Technique;
        var twoMoveBefore = _duel.Two.Technique;
        int oneChainBefore = _duel.One.ChainVersion;
        // Presses since the last tick, and what's held down now (for the 硬气功 guard); or a FightShots script's.
        var scripted = Script?.Invoke(_duel);
        var input = scripted?.One ?? new SlotInput(_pending, Controls.SlotsHeld());
        _pending = 0;
        if (_duel.One.IsExhausted && PressedUnaffordable(input))
        {
            Say(Words.Of("say.no_stamina"));
            if (_floatingText) Float(Side.One, "No stamina!", ExhaustedColor);
        }
        if (_duel.One.CanAct) PressedBlocked(input);
        else DiveKickPressed(input);

        // The opponent doesn't think during hit-stop, so its own timers stay in step with the fight.
        var opponent = _clock.IsFrozen ? BrainInput.None
            : scripted != null ? new BrainInput(scripted.Value.Two, scripted.Value.TwoWalk) : OpponentInput();
        // Double-tapping one of the four directions asks for a quick step that way.
        var walk = scripted?.OneWalk ?? Controls.WalkInput();
        var quickStep = _doubleTap.Update(DoubleTap.Cardinal(walk));
        // Roaming: the stick is relative to the free camera; you turn to face the way you go and walk (or step) forward.
        if (RunRoaming) RoamWalk(ref walk, ref quickStep);
        if (_floatingText && quickStep != StepDirection.None && _duel.One.IsExhausted && !_duel.One.CanQuickStep
            && (_duel.One.CanAct || _duel.One.State == FighterState.Hitstun))
            Float(Side.One, "No stamina!", ExhaustedColor);
        int tickBefore = _duel.Tick;
        var hits = _clock.Step(input, opponent.Slots, walk.WithQuickStep(quickStep), opponent.Move);
        InkFlashFrom(_clock.Cues);
        if (_feelOn) foreach (var cue in _clock.Cues) PlayCue(cue);
        // Your own just dodge slows the screen for a moment (only the screen: the rules still run tick by tick).
        foreach (var cue in _clock.Cues)
        {
            // The knockout (Chan, 2026-12-14): a second's dramatic slowdown, whoever fell; an enemy's stun gauge broken (Chan,
            // Dec 2026): a quick one for the moment; your own just dodge: half a second.
            bool big = cue.Row.Event == FeelEvent.Ko || cue.Row.Event == FeelEvent.StunBreak;
            bool slows = big || cue.Hit.JustDodged && cue.Hit.Defender == Side.One;
            if (_feelOn && slows && cue.Row.SlowFrames > 0)
            {
                _feelSlowTicks = System.Math.Max(_feelSlowTicks, cue.Row.SlowFrames);
                _feelSlowEvery = System.Math.Max(1, (int)System.Math.Round(100.0 / cue.Row.SlowPct));
                _feelSlowGlides = big;
                _slowOut = cue.Row.SlowOutFrames;
            }
        }
        foreach (var cue in _clock.Cues) ShotFrom(cue);   // (after the slowdowns: an angle may make one longer)
        EscapeStarted(Side.One, oneWasStunned);
        EscapeStarted(Side.Two, twoWasStunned);
        foreach (var hit in hits)
        {
            // Chan's walls: not a hit of the combo, so it neither adds to the count nor breaks it.
            if (hit.Wall)
            {
                _event.Text = Describe(hit);
                Say(Voice(hit));
                if (_floatingText) FloatsFor(hit);
                continue;
            }
            if (hit.Landed)
            {
                // Only hits that made them reel count (Chan): one their poise or armor held neither adds nor breaks the count.
                if (hit.Flinched)
                {
                    bool comboing = hit.Attacker == Side.One ? twoWasReeling : oneWasReeling;
                    _combo = comboing && _comboBy == hit.Attacker ? _combo + 1 : 1;
                    _comboBy = hit.Attacker;
                }
            }
            else
            {
                _combo = 0;
            }
            _event.Text = Describe(hit);
            Say(Voice(hit));
            if (_floatingText) FloatsFor(hit);
        }

        HealsThisTick(Side.One, oneMoveBefore, hits);
        HealsThisTick(Side.Two, twoMoveBefore, hits);
        MoveSoundsThisTick(Side.One);
        MoveSoundsThisTick(Side.Two);
        QuickStepSoundsThisTick(Side.One);
        QuickStepSoundsThisTick(Side.Two);
        EmpoweredStarted(Side.One, oneMoveBefore);
        EmpoweredStarted(Side.Two, twoMoveBefore);
        QiChainStarted(oneChainBefore);
        KnacksThisTick(Side.One);
        ExhaustionChanged(Side.One, oneWasExhausted);
        ExhaustionChanged(Side.Two, twoWasExhausted);
        // Hit-stop doesn't step the duel: only a real tick says what the stun gauge did.
        if (_duel.Tick != tickBefore)
        {
            StunThisTick(Side.One);
            StunThisTick(Side.Two);
        }

        if (RunRoaming)
        {
            KeepRunQi();
            UpdateDoorHint();
        }
        if (_duel.IsOver && _runMode)
        {
            _event.Text += _duel.Two.IsDown
                ? $"\n[font_size=28][b]You clear chamber {_run.Chamber}![/b][/font_size]  Press any button to go on."
                : "\n[font_size=28][b]You were defeated.[/b][/font_size]  Press any button.";
            Say(_duel.Two.IsDown ? Words.Fill("say.chamber_falls", Words.Number(_run.Chamber)) : Words.Of("say.fall.you"));
        }
        else if (_duel.IsOver)
        {
            var winner = _duel.Two.IsDown ? "You win" : "Your opponent wins";
            _event.Text += $"\n[font_size=28][b]{winner}![/b][/font_size]  Press Enter, or Start on the pad, to fight again.";
            Say(Words.Told("say.fall", _duel.One.IsDown));
        }
    }

    /// <summary>Say so when a fighter dashes or quick-steps out of hitstun (a combo escape).</summary>
    private void EscapeStarted(Side side, bool wasStunned)
    {
        var f = _duel[side];
        if (wasStunned && f.EscapedHitstun && f.State == FighterState.QuickStep && f.QuickStepFrame == 0)
        {
            _event.Text = side == Side.One
                ? $"[color=#ccffff][b]Escaped![/b][/color] You quick-stepped out of the combo ({f.QuickStepStamina} stamina). No just dodge from an escape."
                : "[color=#ccffff][b]Your opponent stepped out[/b][/color] of your combo.";
            Say(Words.Told("say.step_out", side == Side.One));
            if (_floatingText) Float(side, "Escape!", InvincibleColor);
            return;
        }
        if (!wasStunned || !f.EscapedHitstun || f.MoveFrame != 0) return;
        _event.Text = side == Side.One
            ? $"[color=#ccffff][b]Escaped![/b][/color] You broke out of the combo with {f.Technique!.Name} ({f.Technique.StaminaCost} stamina). No just dodge from an escape."
            : $"[color=#ccffff][b]Your opponent escaped[/b][/color] your combo with {f.Technique!.Name}.";
        Say(Words.Told("say.break_out", side == Side.One, Words.Move(f.Technique!)));
        if (_floatingText) Float(side, "Escape!", InvincibleColor);
    }

    /// <summary>Say why a pressed move won't come out: sealed by 点穴, or short of Qi.</summary>
    private void PressedBlocked(SlotInput input)
    {
        var f = _duel.One;
        foreach (var s in Slots.All)
        {
            var t = PlayerLoadout[s];
            if (!input.IsPressed(s) || t == null) continue;
            Say(VoiceBlocked(f, t));
            if (!_floatingText) { if (f.IsSealedFrom(t) || f.Qi < t.QiCost) return; continue; }
            if (f.IsSealedFrom(t))
                Float(Side.One, t.Category == Category.Qinggong ? (f.IsPetrified ? "Petrified!" : "轻功 locked!")
                    : t.Category == Category.Neigong ? "内功 sealed!" : t.IsGrab ? "No grabs!" : "外功 sealed!", SealColor);
            else if (f.Qi < t.QiCost) Float(Side.One, $"{QiText.Of(t.QiCost - f.Qi)} short", QiColor);
            else continue;
            return;
        }
    }

    /// <summary>
    /// 纵云梯's dive kick pressed in the air without the Qi it costs. Practice gives you what is missing, so it can be tried (you start with
    /// none); in a run the screen says how much you are short, as for any move.
    /// </summary>
    private void DiveKickPressed(SlotInput input)
    {
        var f = _duel.One;
        if (_clock.IsFrozen || !f.IsAirborne || f.Technique is not { Air: false } jump || !jump.Level.DiveKick || f.Slot is not { } slot || !input.IsPressed(slot)) return;
        if (_book.Find(jump.DiveKick) is not { } dive || f.Qi >= dive.QiCost) return;
        if (_runMode) Say(VoiceBlocked(f, dive));
        else f.GainQi(dive.QiCost - f.Qi);
    }

    private static string Seconds(int frames) => $"{frames / (double)Sim.TicksPerSecond:0.0}s";

    /// <summary>Say so when a 炼气 heal lands, or when a hit cancels one before it does.</summary>
    private readonly int[] _healSeenTick = { -1, -1 };

    /// <summary>A 炼气 channel (its hum, and what breaking it says), not 通背拳's quick power-up.</summary>
    private static bool IsChannel(Technique t) => t.IsHeal || t.IsBuff && t.Category == Category.Lianqi;

    private void HealsThisTick(Side side, Technique? before, IReadOnlyList<HitEvent> hits)
    {
        var f = _duel[side];
        bool you = side == Side.One;
        // During hit-stop the duel doesn't tick, so only act on a tick the duel actually ran.
        if (_healSeenTick[(int)side] == _duel.Tick) return;
        _healSeenTick[(int)side] = _duel.Tick;
        if (f.Technique != before && f.Technique != null && IsChannel(f.Technique)) PlayHealChannel(side);
        if (f.BuffedThisTick)
        {
            PlayHealDone(side, buff: true);
            _event.Text = $"[color=#ffd640][b]{f.Technique!.Name}[/b][/color] {(you ? "Your" : "Your opponent's")} damage is x{f.BuffDamagePct / 100.0:0.0#} for {Seconds(f.BuffFramesLeft)}.";
            if (_floatingText) Float(side, $"{f.Technique!.Name.Split(' ')[0]} x{f.BuffDamagePct / 100.0:0.0#}!", QiColor);
            return;
        }
        if (f.HealedThisTick > 0 || f.CleansedThisTick)
        {
            PlayHealDone(side, buff: false);
            _event.Text = $"[color=#7dffb0][b]{f.Technique!.Name}[/b][/color] {(you ? "You heal" : "Your opponent heals")} {f.HealedThisTick} HP."
                + (f.CleansedThisTick ? " Debuffs cleared." : "")
                + (f.ArmorBuffFrames > 0 && f.Technique.Level.HealArmorFrames > 0 ? $" Hyper armor for {Seconds(f.ArmorBuffFrames)}." : "")
                + (f.IsHasted && f.Technique.Level.HealHasteFrames > 0 ? $" Fast walking for {Seconds(f.HasteFrames)}." : "");
            if (_floatingText) Float(side, $"+{f.HealedThisTick} HP", HealColor);
            if (_floatingText && f.CleansedThisTick) Float(side, "Debuffs cleared!", HealColor);
            return;
        }
        if (before == null || !IsChannel(before) || f.Technique == before) return;
        // Interrupted any way (a hit, a parry stagger, a clash): cut the hum.
        if (f.Technique != before) StopHealChannel(side);
        foreach (var hit in hits)
        {
            if (hit.Defender != side || !hit.Landed) continue;
            _event.Text += you
                ? $"\n[color=#ff6666][b]{before.Name} broken![/b][/color] The hit stopped it; the {QiText.Of(before.QiCost)} is gone."
                : $"\n[color=#7dffb0][b]You broke its {before.Name}![/b][/color] Nothing from it, and its {QiText.Of(before.QiCost)} is gone.";
            Say(Words.Told("say.channel_broken", you, Words.Move(before), QiText.Of(before.QiCost)));
            if (_floatingText) Float(side, before.IsHeal ? "Heal broken!" : "易筋经 broken!", DamageOnYouColor);
            return;
        }
    }

    /// <summary>True if a slot pressed this tick holds a move the player can't pay for.</summary>
    private bool PressedUnaffordable(SlotInput input)
    {
        foreach (var s in Slots.All)
        {
            var t = PlayerLoadout[s];
            if (input.IsPressed(s) && t != null && !_duel.One.CanAfford(t)) return true;
        }
        return false;
    }

    /// <summary>Say so when a fighter starts the Qi-empowered version of a move (not one that always needs its Qi, 铁砂掌).</summary>
    private void EmpoweredStarted(Side side, Technique? before)
    {
        var f = side == Side.One ? _duel.One : _duel.Two;
        if (!f.Empowered || f.Technique == before || f.MoveFrame != 0 || f.Technique!.AlwaysEmpowered) return;
        var t = f.Technique!;
        if (side == Side.One && !RunRoaming) Say(Words.Fill("say.with_qi", Words.Move(t), QiText.Of(t.EmpowerQi)));
        _event.Text = $"[color=#ffd640][b]Qi {t.Name}![/b][/color] {(side == Side.One ? "You spent" : "Your opponent spent")} {QiText.Of(t.EmpowerQi)}: " +
                      $"{t.EmpowerDamagePct}% damage{(t.EmpowerArmor ? ", and hits won't stop it until it lands (hyper armor)" : "")}.";
        if (_floatingText)
        {
            Float(side, $"Qi {t.Name}!", QiColor);
            Float(side, QiText.Spent(t.EmpowerQi), QiColor);
        }
    }

    /// <summary>One of your knacks' names.</summary>
    private string KnackName(string id) => _duel.One.Loadout.KnackOf(id) is { } k ? Words.Knack(k) : "";

    /// <summary>Say so when a 窍门 kicks in: 山穷仙境 turning Qi into stamina, 濒死逢生 standing you back up.</summary>
    private void KnacksThisTick(Side side)
    {
        var f = _duel[side];
        if (f.SecondWindThisTick > 0)
        {
            _event.Text += $"\n[color=#ffd640][b]山穷仙境![/b][/color] Your full Qi icons became {f.SecondWindThisTick} stamina: you're not exhausted.";
            if (side == Side.One && !RunRoaming) Say(Words.Fill("say.second_wind", KnackName(KnackIds.ShanqiongXianjing)));
            if (_floatingText) Float(side, $"山穷仙境 +{f.SecondWindThisTick} stamina", StaminaColor);
        }
        if (f.LastStandThisTick > 0)
        {
            _event.Text = $"[color=#ffd640][b]濒死逢生![/b][/color] Knocked out, but your full Qi icons turned into {f.LastStandThisTick} HP (once a chamber).";
            if (side == Side.One) Say(Words.Fill("say.last_stand", KnackName(KnackIds.BinsiFengsheng)));
            if (_floatingText) Float(side, $"濒死逢生 +{f.LastStandThisTick} HP", HealColor);
        }
    }

    /// <summary>Say so when 无招如意 (窍门) paid Qi to chain your last press.</summary>
    private void QiChainStarted(int chainBefore)
    {
        var f = _duel.One;
        if (f.ChainVersion == chainBefore || f.Chain.Count == 0 || !f.Chain[f.Chain.Count - 1].QiChain) return;
        int cost = f.Loadout.KnackOf(KnackIds.WuzhaoRuyi)?.Value("qi_cost") ?? 0;
        _event.Text = $"[color=#ffd640][b]Qi chain![/b][/color] 无招如意 spent {QiText.Of(cost)} to chain {f.Technique!.Name} from its first hit.";
        if (!RunRoaming) Say(Words.Fill("say.knack_spent", KnackName(KnackIds.WuzhaoRuyi), QiText.Of(cost)));
        if (_floatingText) Float(Side.One, $"Qi chain! {QiText.Spent(cost)}", QiColor);
    }

    private static readonly Color StunColor = new(1.00f, 0.70f, 0.25f);
    private static readonly Color StunDizzyColor = new(1.00f, 0.30f, 0.30f);

    /// <summary>
    /// Chan's stun gauge (Dec 2026): the stun an enemy lost this tick floats over it ("-20 stun"); emptied, "DIZZY!" and what
    /// it means; the dizzy over, its gauge is full again.
    /// </summary>
    private void StunThisTick(Side side)
    {
        var f = _duel[side];
        if (!f.HasStunGauge || _duel.IsOver) return;
        bool you = side == Side.One;
        if (_floatingText && f.StunLostThisTick > 0) Float(side, $"-{f.StunLostThisTick} stun", StunColor);
        if (f.StunBrokeThisTick)
        {
            if (_floatingText) Float(side, "DIZZY!", StunDizzyColor);
            Say(Words.Told("say.dizzy", you));
            _event.Text += you
                ? "\n[color=#ff4d4d][b]Stun broken: you're dizzy![/b][/color]"
                : $"\n[color=#ff4d4d][b]Stun broken: your opponent is dizzy for {Seconds(f.DizzyFramesLeft)}![/b][/color] It can't act or " +
                  $"escape, every hit makes it reel, grabs catch, and it takes {f.StunRules!.DizzyDamagePct - 100}% extra damage. Go!";
        }
        if (f.DizzyEndedThisTick)
        {
            _event.Text += you ? "\nYou shake off the dizzy." : "\nYour opponent shakes off the dizzy: its stun gauge is full again.";
            if (_floatingText) Float(side, "Recovered", StunColor);
        }
    }

    /// <summary>Say so when a fighter runs out of stamina or gets their breath back.</summary>
    private void ExhaustionChanged(Side side, bool wasExhausted)
    {
        var f = _duel[side];
        if (f.IsExhausted == wasExhausted || _duel.IsOver) return;
        bool you = side == Side.One;
        if (f.IsExhausted)
        {
            _event.Text += you
                ? "\n[color=#ff8c1a][b]You're exhausted![/b][/color] No moves (and no 少林柔掌) until your stamina is back to " +
                  $"{_rules.ExhaustedUntil}. You walk slower and take {_rules.ExhaustedDamagePct - 100}% extra damage. Stand still to recover faster."
                : $"\n[color=#ff8c1a][b]Your opponent is exhausted![/b][/color] It can't attack or parry, and takes {_rules.ExhaustedDamagePct - 100}% extra damage. Punish it!";
            if (_floatingText) Float(side, "Exhausted!", ExhaustedColor);
        }
        else
        {
            _event.Text += you ? "\nYou have your breath back." : "\nYour opponent has its breath back.";
            if (_floatingText) Float(side, "Breath back", StaminaColor);
        }
    }

    /// <summary>
    /// What a fighter lost to a drain, in words: "<paramref name="stamina"/> stamina", or for an enemy with a stun gauge (Chan,
    /// Dec 2026) the stun it lost this tick.
    /// </summary>
    private string WornOff(Side side, int stamina)
    {
        var f = _duel[side];
        return f.HasStunGauge ? $"{f.StunLostThisTick} stun" : $"{stamina} stamina";
    }

    private string Describe(HitEvent hit)
    {
        bool mine = hit.Attacker == Side.One;
        var name = hit.Technique.Name;

        if (hit.Grab == GrabPhase.TooHeavy)
            return mine
                ? $"[color=#ffd11a][b]Too heavy![/b][/color] Your {name} can't move your opponent: it's still standing firm. Stagger it first (a perfect parry), or hit it until it stumbles."
                : $"[color=#ccffff][b]Too heavy![/b][/color] Your opponent's {name} couldn't catch you. Punish its recovery!";
        if (hit.Grab == GrabPhase.Broken)
            return mine
                ? $"[color=#ccffff][b]Broke free![/b][/color] Your {name} broke out of the grab. Both of you reel back."
                : $"[color=#ccffff][b]It broke free![/b][/color] Your opponent's {name} broke out of your grab.";
        if (hit.Grab == GrabPhase.Released)
            return mine
                ? $"[color=#ffd11a][b]Slipped free.[/b][/color] No tap in time: your opponent wriggled out of {name}. Tap again quicker (within {Seconds(hit.Technique.HoldFrames)})."
                : $"[color=#ccffff][b]Slipped free![/b][/color] Your opponent stopped striking and you wriggled out of {name}. Punish its recovery!";
        if (hit.Grab == GrabPhase.Caught)
        {
            bool throughParry = hit.DefenderTechnique != null && hit.DefenderTechnique.Category == Category.Fangshen;
            var breakHint = hit.Technique.IsMultiGrab
                ? $" Press your grab button to break out before its 2nd strike."
                : hit.Technique.BreakFrames > 0
                    ? $" Press your grab button to break out now, before the lock sets ({Seconds(hit.Technique.BreakFrames)})."
                    : $" Press your grab button to break out before the throw ({Seconds(hit.Technique.HoldFrames)}).";
            return mine
                ? hit.Technique.IsMultiGrab
                    ? $"[color=#e67333][b]Grabbed![/b][/color] {name} caught your opponent{(throughParry ? " right through its guard" : "")}. [b]Tap your grab button[/b] to strike, up to {hit.Technique.GrabHits} times (the last knocks down)."
                    : $"[color=#e67333][b]Grabbed![/b][/color] {name} caught your opponent{(throughParry ? " right through its guard" : "")}. The throw comes in {Seconds(hit.Technique.HoldFrames)}."
                : $"[color=#e67333][b]Grabbed![/b][/color] Your opponent's {name} caught you{(throughParry ? ": a parry or guard can't stop a grab" : "")}.{breakHint}";
        }
        if (hit.Grab == GrabPhase.Strike)
        {
            var count = _duel[hit.Attacker].GrabHitsDone;
            var down = hit.KnockedDown ? " Knocked down!" : "";
            return mine
                ? $"[color=#ffb347][b]{name} strike {count}/{hit.Technique.GrabHits}![/b] {hit.Damage} damage.{down}[/color]"
                : $"[color=#ff6666][b]{name} strike {count}/{hit.Technique.GrabHits}:[/b] {hit.Damage} damage.{down}[/color]" +
                  (_duel[hit.Attacker].HoldCanBeBroken ? " Press your grab button to break out now!" : hit.KnockedDown ? "" : " Too late to break out.");
        }
        if (hit.Wall)
        {
            var kneel = hit.Knelt
                ? mine
                    ? $" [color=#cc7333][b]It kneels, out of breath![/b][/color] It can't act or escape for {Seconds(hit.HitstunFrames)}: get in and hit it (your first hit ends the kneel)."
                    : $" [color=#cc7333][b]You kneel, out of breath![/b][/color] You can't act or escape for {Seconds(hit.HitstunFrames)}; the next hit ends it."
                : mine ? "" : " Get off the wall!";
            return mine
                ? $"[color=#ffb347][b]Wall![/b] Your {name} slammed your opponent into the wall: {hit.Damage} damage and {WornOff(hit.Defender, hit.StaminaLost)}.[/color]{kneel}"
                : $"[color=#ff6666][b]Wall![/b] Its {name} slammed you into the wall: {hit.Damage} damage and {hit.StaminaLost} stamina.[/color]{kneel}";
        }
        if (hit.Wave)
        {
            var reach = $"{_rules.WaveReach} cm";
            if (hit.Guarded)
                return mine
                    ? $"[color=#33bfff][b]Wave blocked.[/b][/color] Your opponent's guard took the wave from your {name}."
                    : $"[color=#33bfff][b]Wave blocked.[/b][/color] Your guard took the wave from {name}.";
            if (hit.HitstunFrames == 0)
                return mine
                    ? $"[color=#ffb347][b]Wave![/b][/color] Your {name} rocked your opponent, but its armor held."
                    : $"[color=#33ff59][b]Armor held[/b][/color] against the wave from {name}.";
            return mine
                ? $"[color=#ffb347][b]Wave![/b] Your {name} staggered your opponent for {Seconds(hit.HitstunFrames)}. Hit it now![/color]"
                : $"[color=#ff6666][b]Wave![/b] {name} staggered you for {Seconds(hit.HitstunFrames)}.[/color] No damage: a guard or a parry blocks it, or keep {reach} away.";
        }
        if (hit.Parry == ParryOutcome.PerfectParry && hit.DefenderTechnique != null && hit.DefenderTechnique.IsGuard)
            return mine
                ? $"[color=#33ff59][b]PERFECT PARRY![/b][/color] Your opponent's 硬气功 went up just in time and caught your {name}. You're staggered."
                : $"[color=#33ff59][b]PERFECT PARRY![/b][/color] Your 硬气功 went up just in time and caught {name}; your opponent is staggered and lost {WornOff(hit.Attacker, hit.ParryEffect!.AttackerStaminaLoss)}. Hit it now!";
        if (hit.Guarded)
        {
            var through = hit.Damage > 0 ? $"{hit.Damage} damage through it" : "no damage";
            return mine
                ? $"[color=#33bfff][b]Guarded.[/b][/color] Your opponent's 硬气功 took your {name}: {through}. Get round its back, or grab it."
                : $"[color=#33bfff][b]硬气功 guarded[/b][/color] {name}: {through}, -{_rules.BlockStamina(hit.Technique.Weight)} stamina. A grab or a strike from behind gets through.";
        }
        if (hit.Grab == GrabPhase.Thrown)
            return mine
                ? $"[color=#ffb347][b]Thrown![/b] {name}: {hit.Damage} damage, sent {hit.KnockbackCm} cm{(hit.KnockedDown ? $" and knocked down. Only a 下路 strike hits it on the floor ({_rules.DownHitsMax} at most)" : "")}.[/color]"
                : $"[color=#ff6666][b]Thrown![/b] {name}: {hit.Damage} damage, sent {hit.KnockbackCm} cm.[/color]" +
                  (hit.KnockedDown ? $"\n[b]You're down.[/b] In {Seconds(_rules.DownMin)}: press any button to rise, or hold a direction to roll away (both invincible)." : "");

        if (hit.JustDodged && hit.EarlyDodge)
            return mine
                ? $"[color=#ccffff][b]Just dodged.[/b][/color] Your opponent read your {name} and dashed clear before it came out ({QiText.Gained(hit.DefenderQiGained)} to it)."
                : $"[color=#ccffff][b]JUST DODGE![/b][/color] You read {name} and dashed clear before it came out. {QiText.Gained(hit.DefenderQiGained)}.";
        if (hit.JustDodged)
            return mine
                ? $"[color=#ccffff][b]Just dodged.[/b][/color] Your opponent's 轻功 dash slipped your {name} ({QiText.Gained(hit.DefenderQiGained)} to it)."
                : $"[color=#ccffff][b]JUST DODGE![/b][/color] {name} passed through your 轻功 dash. {QiText.Gained(hit.DefenderQiGained)}.";

        switch (hit.Parry)
        {
            case ParryOutcome.PerfectParry:
                return mine
                    ? $"[color=#33ff59][b]PERFECT PARRY![/b][/color] Your opponent caught your {name}. You're staggered."
                    : $"[color=#33ff59][b]PERFECT PARRY![/b][/color] You stopped {name}; your opponent is staggered. Hit it now! " +
                      $"Your {hit.ParryEffect!.DefenderStaminaRefund} stamina came back and your opponent lost {WornOff(hit.Attacker, hit.ParryEffect.AttackerStaminaLoss)}.";
            case ParryOutcome.Parried:
                return mine
                    ? $"[color=#33bfff][b]Blocked.[/b][/color] Your opponent blocked your {name}{(hit.Damage > 0 ? $" ({hit.Damage} damage got through)" : "")}; your string can carry on."
                    : $"[color=#33bfff][b]Blocked[/b][/color] {name}: {(hit.Damage > 0 ? $"{hit.Damage} damage through the block (heavy and energy hits get half through)" : "no damage")}, but its string carries on, so tap again for the next hit " +
                      $"(each tap costs {hit.DefenderTechnique!.StaminaCost} stamina). " +
                      $"({PerfectMiss(hit.DefenderTechnique!, hit.DefenderMoveFrame)} for a perfect parry.)";
        }

        switch (hit.Clash)
        {
            case ClashOutcome.BothRecoil:
                return "[color=#ffd11a][b]CLASH![/b][/color] Same weight: both of you bounce off.";
            case ClashOutcome.EnergyCancel:
                return "[color=#ffd640][b]ENERGY MEETS ENERGY![/b][/color] The two pure energy moves cancel out.";
            case ClashOutcome.PerfectClash:
                return mine
                    ? $"[color=#33ff59][b]PERFECT CLASH![/b][/color] You broke your opponent's wind-up and your {name} carries on. It's wide open: keep your string going!"
                    : $"[color=#ff6666][b]PERFECT CLASH[/b][/color] by your opponent: your wind-up was broken and its {name} carries on.";
            case ClashOutcome.TargetWins:
                return mine
                    ? $"[color=#ff6666][b]Clash lost.[/b][/color] Your {name} was lighter and got knocked aside."
                    : $"[color=#ffd11a][b]Clash won![/b][/color] Your heavier move knocked {name} aside.";
        }

        var combo = (_combo > 1 ? $"   [b]{_combo} hit combo[/b]" : "") +
                    (hit.DefenderExhausted ? $"   [color=#ff8c1a]exhausted: +{_rules.ExhaustedDamagePct - 100}% damage[/color]" : "");
        var clash = hit.Clash == ClashOutcome.StrikerWins ? "[b]Clash won, breaking through![/b] " : "";
        var seal = hit.SealFrames > 0
            ? mine
                ? $"\n[color=#c58cff][b]封 Sealed![/b][/color] Your opponent can't use 外功 (罗汉拳) for {Seconds(hit.SealFrames)}."
                : $"\n[color=#c58cff][b]封 Sealed![/b][/color] You can't use 外功 (罗汉拳) for {Seconds(hit.SealFrames)}. 铁砂掌, parry, dash and 点穴 still work."
            : "";
        if (hit.CrippleFrames > 0)
            seal += mine
                ? $"\n[color=#c58cff][b]困 Locked![/b][/color] Your opponent can't quick step or use 轻功, and walks at half speed, for {Seconds(hit.CrippleFrames)}."
                : $"\n[color=#c58cff][b]困 Locked![/b][/color] No quick step and no 轻功 (dash, 纵云梯) for {Seconds(hit.CrippleFrames)}; you walk at half speed.";
        seal += Afflicted(hit.Afflictions, mine);
        if (hit.DownHit)
            return mine
                ? $"[color=#ffb347][b]Floor hit![/b] Your {(hit.Technique.Height == HitHeight.Low ? "下路 " : "")}{name} struck your opponent lying down: {hit.Damage} damage. It stays down.[/color]{seal}"
                : $"[color=#ff6666][b]Floor hit![/b] {name} struck you lying down: {hit.Damage} damage.[/color] Get up or roll away!{seal}";
        if (mine && hit.PoiseHeld)
            return $"[color=#ffb347]{clash}You hit with {name}: {hit.Damage} damage,[/color] but your opponent stands firm: no flinch, and it can hit back. Keep hitting until it stumbles, or stagger it.{seal}";
        if (mine && hit.Stumbled)
            return $"[color=#ffb347]{clash}You hit with {name}: {hit.Damage} damage. [b]It stumbles![/b] Its footing is broken: now your hits push, knock down and grab.[/color]{combo}{seal}";
        if (hit.Swept)
            return mine
                ? $"[color=#ffb347]You hit with {name}: {hit.Damage} damage. [b]Swept![/b] Its legs are gone, poise or not: it's down. Quick-step in and strike it on the floor with 下路 ({_rules.DownHitsMax} at most).[/color]{combo}{seal}"
                : $"[color=#ff6666]{name} hit you: {hit.Damage} damage. [b]Swept![/b][/color] You're down: rise or roll away before its 下路 kicks land.{combo}{seal}";
        if (hit.Dizzied)
            return mine
                ? $"[color=#ffb347]You hit with {name}: {hit.Damage} damage. [color=#f2d959][b]Dizzy![/b][/color] Your opponent can't act or escape for {Seconds(hit.HitstunFrames)}: get in and hit it (your first hit ends the dizzy).[/color]{combo}{seal}"
                : $"[color=#ff6666]{name} hit you: {hit.Damage} damage. [color=#f2d959][b]Dizzy![/b][/color] You can't act or escape for {Seconds(hit.HitstunFrames)}; the next hit ends it.[/color]{combo}{seal}";
        if (mine)
            return $"[color=#ffb347]{clash}You hit with {name}: {hit.Damage} damage.[/color]{combo}{seal}";

        var line = $"[color=#ff6666]{(clash.Length > 0 ? "[b]Clash lost.[/b] " : "")}{name} hit you: {hit.Damage} damage.[/color]{combo}{seal}";
        return hit.DefenderTechnique != null && hit.DefenderTechnique.Category == Category.Fangshen
            && hit.DefenderTechnique.PerfectParryFrames > 0
            ? line + "\n" + MissedParry(hit.DefenderTechnique, hit.DefenderMoveFrame)
            : line;
    }

    /// <summary>The event lines for the skill levels' debuffs a hit put on (<paramref name="mine"/>: on your opponent).</summary>
    private string Afflicted(Afflictions? a, bool mine)
    {
        if (a == null) return "";
        string who = mine ? "Your opponent" : "You";
        var text = "";
        if (a.AttackDownFrames > 0)
            text += $"\n[color=#c58cff][b]弱 Attack down![/b][/color] {who} deal{(mine ? "s" : "")} {100 - _rules.AttackDownPct}% less damage for {Seconds(a.AttackDownFrames)}.";
        if (a.DefenseDownFrames > 0)
            text += $"\n[color=#c58cff][b]破 Defense down![/b][/color] {who} take{(mine ? "s" : "")} {_rules.DefenseDownPct - 100}% more damage for {Seconds(a.DefenseDownFrames)}.";
        if (a.NoGrabFrames > 0)
            text += $"\n[color=#c58cff][b]禁擒 No grabs![/b][/color] {who} can't use 擒拿 for {Seconds(a.NoGrabFrames)}.";
        if (a.NeigongSealFrames > 0)
            text += $"\n[color=#c58cff][b]封内 内功 sealed![/b][/color] {who} can't use 内功 for {Seconds(a.NeigongSealFrames)}.";
        if (a.PetrifyFrames > 0)
            text += $"\n[color=#c58cff][b]石 Petrified![/b][/color] {who} can't walk, quick step or use 轻功 for {Seconds(a.PetrifyFrames)}; attacks still work.";
        if (a.BlindFrames > 0)
            text += $"\n[color=#{SealColor.ToHtml(false)}][b]盲 Blinded![/b][/color] {who} can't track {(mine ? "you: get beside or behind it" : "your opponent: aim with the stick")} for {Seconds(a.BlindFrames)}.";
        return text;
    }

    /// <summary>How far a block was from the perfect parry: "N frame(s) early" or "N frame(s) late".</summary>
    private static string PerfectMiss(Technique parry, int frame) =>
        frame < parry.PerfectParryStart
            ? $"{parry.PerfectParryStart - frame} frame(s) early"
            : $"{frame - parry.PerfectParryStart - parry.PerfectParryFrames + 1} frame(s) late";

    /// <summary>You were parrying but outside the window: say whether it was early or late, and by how much.</summary>
    private static string MissedParry(Technique parry, int frame)
    {
        int windowStart = parry.StartupFrames;
        int windowEnd = parry.StartupFrames + parry.ActiveFrames; // first frame after the window
        return frame < windowStart
            ? $"少林柔掌 [b]too late[/b]: it was still winding up. Press {windowStart - frame} frame(s) earlier."
            : $"少林柔掌 [b]too early[/b]: the window had closed. Press {frame - windowEnd + 1} frame(s) later.";
    }

    // ---------------------------------------------------------------- floating debug text

    private static readonly Color DamageOnYouColor = new(1.00f, 0.35f, 0.35f);
    private static readonly Color DamageOnDummyColor = new(1.00f, 0.80f, 0.30f);
    private static readonly Color StaminaColor = new(0.40f, 0.85f, 1.00f);
    private static readonly Color ExhaustedColor = new(1.00f, 0.55f, 0.10f);
    private static readonly Color QiColor = new(1.00f, 0.84f, 0.25f);
    /// <summary>The 点穴 seal: its icon by the HP bar and its floating text.</summary>
    private static readonly Color SealColor = new(0.77f, 0.55f, 1.00f);
    /// <summary>A 炼气 heal: its channel colour and its "+N HP".</summary>
    private static readonly Color HealColor = new(0.49f, 1.00f, 0.69f);
    /// <summary>Wind-up of a Qi-empowered move with hyper armor: deep gold instead of yellow.</summary>
    private static readonly Color ArmorColor = new(0.85f, 0.55f, 0.05f);

    /// <summary>Text over the fighters for one strike: who took what.</summary>
    private void FloatsFor(HitEvent hit)
    {
        var attacker = hit.Attacker;
        var defender = hit.Defender;

        if (hit.Wall)
        {
            Float(defender, $"Wall! -{hit.Damage}", WallColor);
            if (hit.StaminaLost > 0) Float(defender, $"-{hit.StaminaLost} stamina", StaminaColor);
            if (hit.Knelt) Float(defender, "Kneel!", KneelColor);
            return;
        }
        if (hit.Grab == GrabPhase.Caught)
        {
            Float(defender, "Grabbed!", GrabColor);
            if (hit.DefenderTechnique != null && hit.DefenderTechnique.Category == Category.Fangshen)
                Float(defender, "Parry can't stop a grab!", new Color(1, 1, 1));
            return;
        }
        if (hit.Grab == GrabPhase.Broken)
        {
            Float(attacker, "Broke free!", InvincibleColor);
            return;
        }
        if (hit.Grab == GrabPhase.Released)
        {
            Float(defender, "Slipped free", InvincibleColor);
            return;
        }
        if (hit.Grab == GrabPhase.TooHeavy)
        {
            Float(defender, "Too heavy!", GrabColor);
            return;
        }
        if (hit.Wave)
        {
            Float(attacker, "Wave!", QiColor);
            if (hit.Guarded) Float(defender, "Blocked!", ParryColor);
            else if (hit.HitstunFrames > 0) Float(defender, "Stagger!", StaggerColor);
            else Float(defender, "Armor!", QiColor);
            return;
        }
        if (hit.Guarded)
        {
            Float(defender, hit.Damage > 0 ? $"Guarded -{hit.Damage}" : "Guarded!", ParryColor);
            return;
        }
        if (hit.Grab == GrabPhase.Thrown) Float(defender, "Thrown!", GrabColor);
        if (hit.KnockedDown) Float(defender, hit.Swept ? "Swept!" : "Down!", DownColor);
        if (hit.DownHit) Float(defender, "Floor hit!", DownColor);

        if (hit.JustDodged)
        {
            Float(defender, "Just dodge!", InvincibleColor);
            if (hit.DefenderQiGained > 0) Float(defender, QiText.Gained(hit.DefenderQiGained), QiColor);
            return;
        }

        switch (hit.Parry)
        {
            case ParryOutcome.PerfectParry:
                Float(defender, "Parried!", ParryPerfectColor);
                if (hit.ParryEffect!.DefenderStaminaRefund > 0) Float(defender, $"+{hit.ParryEffect.DefenderStaminaRefund} stamina", StaminaColor);
                Float(attacker, "Stagger!", StaggerColor);
                if (_duel[attacker].UsesStamina) Float(attacker, $"-{hit.ParryEffect.AttackerStaminaLoss} stamina", StaminaColor);
                if (hit.DefenderQiGained > 0) Float(defender, QiText.Gained(hit.DefenderQiGained), QiColor);
                return;
            case ParryOutcome.Parried:
                Float(defender, hit.Damage > 0 ? $"Blocked -{hit.Damage}" : "Blocked!", ParryColor);
                return;
        }

        switch (hit.Clash)
        {
            case ClashOutcome.BothRecoil:
                Float(attacker, "CLASH!", StartupColor);
                Float(defender, "CLASH!", StartupColor);
                return;
            case ClashOutcome.EnergyCancel:
                Float(attacker, "Cancelled!", QiColor);
                Float(defender, "Cancelled!", QiColor);
                return;
            case ClashOutcome.PerfectClash:
                Float(attacker, "Perfect clash!", ParryPerfectColor);
                Float(defender, "Stagger!", StaggerColor);
                if (hit.AttackerQiGained > 0) Float(attacker, QiText.Gained(hit.AttackerQiGained), QiColor);
                return;
            case ClashOutcome.TargetWins:
                Float(defender, "CLASH!", StartupColor);
                Float(attacker, "Stagger!", StaggerColor);
                return;
            case ClashOutcome.StrikerWins:
                Float(attacker, "CLASH!", StartupColor);
                break;
        }

        if (hit.Landed)
        {
            Float(defender, $"-{hit.Damage}{(hit.Empowered && hit.Technique.EmpowerDamagePct != 100 ? $" (x{hit.Technique.EmpowerDamagePct / 100.0:0.#})" : "")}{(hit.DefenderExhausted ? " (exhausted)" : "")}",
                defender == Side.One ? DamageOnYouColor : DamageOnDummyColor);
            if (hit.DefenderArmored) Float(defender, "Armor!", QiColor);
            if (hit.PoiseHeld) Float(defender, "Unmoved", new Color(0.75f, 0.75f, 0.75f));
            if (hit.Stumbled) Float(defender, "Stumble!", StaggerColor);
            if (hit.Dizzied) Float(defender, "Dizzy!", DizzyColor);
            if (hit.SealFrames > 0) Float(defender, "封 外功 sealed!", SealColor);
            if (hit.CrippleFrames > 0) Float(defender, "困 轻功 locked!", SealColor);
            if (hit.Afflictions is { } a)
            {
                if (a.AttackDownFrames > 0) Float(defender, "弱 Attack down!", SealColor);
                if (a.DefenseDownFrames > 0) Float(defender, "破 Defense down!", SealColor);
                if (a.NoGrabFrames > 0) Float(defender, "禁擒 No grabs!", SealColor);
                if (a.NeigongSealFrames > 0) Float(defender, "封内 内功 sealed!", SealColor);
                if (a.PetrifyFrames > 0) Float(defender, "石 Petrified!", SealColor);
                if (a.BlindFrames > 0) Float(defender, "盲 Blinded!", SealColor);
            }
            if (hit.DefenderTechnique != null && hit.DefenderTechnique.PerfectParryFrames > 0)
                Float(defender, hit.DefenderMoveFrame < hit.DefenderTechnique.StartupFrames ? "Too late!" : "Too early!",
                    new Color(1, 1, 1));
        }
    }

    private void Float(Side side, string text, Color color)
    {
        var f = side == Side.One ? _duel.One : _duel.Two;
        var at = Floor(f.Position);
        // Stack new text above any that is still young over the same fighter.
        int young = _floats.Count(t => t.Age < 0.3f && new Vector2(t.Start.X - at.X, t.Start.Z - at.Z).Length() < 0.01f);
        var label = new Label3D
        {
            Text = text,
            Modulate = color,
            OutlineModulate = new Color(0, 0, 0),
            OutlineSize = 10,
            FontSize = 64,
            Font = _font,
            PixelSize = 0.006f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
        };
        // Above the head, a bigger body's too (brains.csv size).
        var start = at + new Vector3(0, 2.3f * Mathf.Max(1f, f.SizePct / 100f) + young * 0.35f, 0);
        label.Position = start;
        AddChild(label);
        _floats.Add(new FloatText { Label = label, Start = start });
    }

    public override void _Process(double delta)
    {
        if (_textDue)
        {
            _textDue = false;
            DrawText();
        }
        UpdatePage();
        TitleStage();
        UpdateFeel((float)delta);
        RoomCutaway((float)delta);
        // The camera is placed for this frame: the ink marks and the fighters' lines follow.
        DrawMarks();
        _playerLines.Pieces = _modelOn;
        _opponentLines.Pieces = _modelOn && _opponentModel != null;
        DrawLines(_playerLines, _player, true);
        DrawLines(_opponentLines, _opponent, _opponent.Visible);
        for (int i = _floats.Count - 1; i >= 0; i--)
        {
            var t = _floats[i];
            t.Age += (float)delta;
            if (t.Age >= FloatSeconds)
            {
                t.Label.QueueFree();
                _floats.RemoveAt(i);
                continue;
            }
            float k = t.Age / FloatSeconds;
            t.Label.Position = t.Start + new Vector3(0, FloatRise * k, 0);
            var c = t.Label.Modulate;
            t.Label.Modulate = new Color(c.R, c.G, c.B, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
            t.Label.OutlineModulate = new Color(0, 0, 0, t.Label.Modulate.A);
        }
    }

    private void DrawLines(FigureLines lines, Mannequin body, bool there)
    {
        System.Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        body.BodyPoints(points);
        lines.Frame(_camera, points, body.Scale.Y, there);
    }

    private void ClearFloats()
    {
        foreach (var t in _floats) t.Label.QueueFree();
        _floats.Clear();
    }

    // ---------------------------------------------------------------- drawing

    private void Draw()
    {
        Place(_player, _playerReach, Side.One, PlayerColor);
        Place(_opponent, _opponentReach, Side.Two, DummyColor);
        FootstepsThisFrame(Side.One, _player);
        FootstepsThisFrame(Side.Two, _opponent);
        // Roaming a chamber there is nobody else: the hidden fighter Two isn't shown.
        _opponent.Visible = !RunRoaming;
        _opponentShadow.Visible = !RunRoaming;
        // The colour legend is the stick figures' state colours' (F10): nothing to read by it otherwise.
        _legend.Visible = _stateColours && (_player.FigureVisible || (!RunRoaming && _opponent.FigureVisible));
        if (RunRoaming) _opponentReach.Visible = false;
    }

    /// <summary>
    /// The HUD and the playtest text, once a drawn frame (from _Process). On a slow frame Godot runs up to 8 physics steps to
    /// catch up; building all this on every one of them made the slow frame slower still, until the game crawled (Chan,
    /// 2026-12-21). The playtest text (F9) is only built while it shows.
    /// </summary>
    private void DrawText()
    {
        DrawChain();
        UpdateHud();
        if (!_debugText) return;
        _status.Text =
            $"[b]You[/b]    HP {Bar(_duel.One)}{StatusIcons(_duel.One)}  stamina {StaminaBar(_duel.One)}  Qi {QiBar(_duel.One)}  {Doing(_duel.One)}\n" +
            $"[b]Foe[/b]   HP {Bar(_duel.Two)}{StatusIcons(_duel.Two)}  {GaugeBar(_duel.Two)}  Qi {QiBar(_duel.Two)}  {Doing(_duel.Two)}\n" +
            (_runMode ? RunStatusLine() : "") +
            $"Distance {_duel.DistanceCm} cm   ·   {OpponentName}: {(_opponentActive || RunFighting ? Thinking() : "[color=#ffd11a]standing still[/color]")}   ·   tick {_duel.Tick}{(_clock.IsFrozen ? " [color=#ffd11a](hit-stop)[/color]" : "")}   ·   feel kit {(_feelOn ? "on" : "[color=#ffd11a]off[/color]")} (F3){(_slowMotion ? "   ·   [color=#ffd11a]half speed (F1)[/color]" : "")}";

        if (RunRoaming)
            _status.Text =
                $"[b]You[/b]    HP {Bar(_duel.One)}{StatusIcons(_duel.One)}  stamina {StaminaBar(_duel.One)}  Qi {QiBar(_duel.One)}  {Doing(_duel.One)}\n" +
                RunStatusLine() + "Walk with the left stick or W/A/S/D (the way the camera looks)  ·  turn the camera: right stick or Z / C  ·  at a door: □ goes through";
        if (RunScreenUp) _status.Text = ""; // a run screen is up: no duel to show
        // The status wraps on a narrow window: keep the event line and pad line just under it, never on top of it.
        float below = 12 + Mathf.Max(88f, _status.GetContentHeight()) + 2;
        _event.Position = new Vector2(16, below);
        _pad.Position = new Vector2(16, below + Mathf.Max(70f, _event.GetContentHeight()));
        _pad.Text = Controls.PadStatus() + (_lastPadInput.Length > 0 ? $"   ·   last pad input: {_lastPadInput}" : "");
        _help.Text =
            (_runMode ? "Demo run (F4: practice arena)  ·  " : "Practice arena (F4: back to the demo run)  ·  ") + "Walk any way: W/A/S/D, arrows, D-pad or left stick (forward = toward your opponent)  ·  Quick step: double-tap a direction  ·  ✕ 轻功 (aim with a direction; the dash breaks combos, 纵云梯 jumps over)  ·  ○ 点穴  ·  R1 炼气  ·  R2 擒拿 (beats parry and guard; grabbed: press a grab to break out)  ·  L1 防身 (硬气功: hold)  ·  Knocked down: any button rises, a direction rolls  ·  " + (_runMode ? "Pause: Tab / Esc / pad Start  ·  " : "Pause menu (switch each category's move): Tab / Esc / pad Start  ·  Opponent still/fight: T / pad Select  ·  Restart: Enter  ·  ") + "Half speed: F1  ·  Floating text: F2  ·  Feel kit: F3  ·  3D model: F5  ·  Chamber: F6  ·  Ink paint: F7  ·  Hit areas: F8  ·  Playtest text: F9  ·  State colours: F10  ·  Reduce flashing: F11\n" +
            "Buttons: " + string.Join("   ", Slots.All.Where(s => PlayerLoadout[s] != null)
                .Select(s => $"{Slots.Label(s)} {PlayerLoadout[s]!.Name}{UpgradeMark(PlayerLoadout, PlayerLoadout[s]!)} ({Controls.LabelOf(s)})"));
    }

    /// <summary>A floor point in metres in the scene (core X and Z are the scene's X and Z).</summary>
    private static Vector3 Floor(FloorPoint p) =>
        new(p.X / (100f * FloorPoint.UnitsPerCm), 0, p.Z / (100f * FloorPoint.UnitsPerCm));

    /// <summary>The scene rotation (about Y) that points a node's forward (-Z) along <paramref name="facing"/>.</summary>
    private static float Yaw(FloorPoint facing) => Mathf.Atan2(-facing.X, -facing.Z);

    private void Place(Mannequin body, MeshInstance3D reach, Side side, Color idle)
    {
        var f = _duel[side];
        var feet = Floor(f.Position);
        // Hit reaction: lean back from the feet, away from the way the fighter faces (see ArenaFeel.cs).
        float lean = Mathf.DegToRad(LeanDegrees(side));
        var basis = new Basis(Vector3.Up, Yaw(f.Facing)) * new Basis(Vector3.Right, lean);
        // A bigger body (brains.csv size) is drawn that much bigger, its feet on the floor where they were.
        float size = f.SizePct / 100f;
        if (f.SizePct != 100) basis = basis.Scaled(new Vector3(size, size, size));
        // Leaning back from a hit, lift by the body's thickness so it doesn't sink into the floor.
        var lift = new Vector3(0, 0.15f * size * Mathf.Sin(lean), 0);
        // 纵云梯: up and over on the rules' own curve (jump_height at the top; above strike_top nothing can reach you).
        // 瞬身术: a float through the dash's flight (dash_float_height; look only). 鹤形拳's kick: its hop (look only).
        // Knocked down: the fall's arc (down_fall_height).
        lift.Y += (_duel.HeightCm(f) + _duel.DashLiftCm(f) + _duel.HopLiftCm(f) + _duel.FallLiftCm(f)) / 100f;
        body.Transform = new Transform3D(basis, body.Glided(feet + lift));
        // Held by the forearm (小擒拿手's grip, look only): the held arm reaches into the grabber's hand (as shown this frame).
        var grip = GripHold.Of(f, _duel[side == Side.One ? Side.Two : Side.One]);
        var other = side == Side.One ? _opponent : _player;
        body.Grip = grip.Permille > 0 ? (other.GripPoint(grip.Hand, grip.ToHand, grip.ToPermille / 1000f), grip.Arm, grip.Permille / 1000f) : null;
        // Chan's guard hand lock: as you walk in your stance, your guard hand slowly turns to point at the opponent's head.
        // An opponent stands in its own stance (poses.csv "stance.<tier>"; Chan: only the hero has his 起式).
        var poses = side == Side.One ? _poses : _poses.WithStance(OpponentTier() ?? "");
        body.Show(f, poses, side == Side.One ? _opponent.HeadCentre : null, (side == Side.One ? _opponent : _player).HeadCentre);
        // A wind-up is read from the body alone: nothing is tinted and nothing is drawn round it (Chan, 2026-12-20).
        if (_stateColours)
        {
            // The debug colours: by state, the wind-up glowing brighter as the strike nears.
            var cue = WindUpCues.Of(f);
            var color = cue != WindUpCue.None && !f.HasArmor ? CueColor(cue, _duel.Tick) : ColorOf(f, idle);
            float glow = cue == WindUpCue.None ? 0f : 0.15f + 0.65f * WindUpCues.Progress(f) / 1000f;
            body.Paint(color, color, glow);
        }
        else body.PaintPlain();
        System.Span<Vector3> points = stackalloc Vector3[Mannequin.BodyPointCount];
        body.BodyPoints(points);
        (side == Side.One ? _playerShadow : _opponentShadow).Under(points, size);

        var t = f.Technique;
        bool show = _showHitboxes && t != null && t.ReachCm > 0 && !f.IsHolding && (f.State == FighterState.Startup || f.State == FighterState.Active);
        reach.Visible = show;
        if (!show) return;
        float length = f.Sized(t!.ReachCm) / 100f;
        reach.Mesh = Wedge(t.HitAngle);
        reach.Transform = new Transform3D(new Basis(Vector3.Up, Yaw(f.Facing)).Scaled(new Vector3(length, 1, length)),
            feet + new Vector3(0, 0.03f, 0));
    }

    /// <summary>
    /// The wind-up tell `pose-shots.bat tells --model` films on the 3D model (brief F): the stick figure's wind-up colour (the
    /// cue's, or the armour's) and how strongly, building to the strike as the stick figure's glow does. Never in the game:
    /// Chan's ruling of 2026-12-08 ("kinda unnecessary and not good looking after some test ... remove it for now"), and the
    /// brand never tints a body. Amount 0 when it isn't winding up.
    /// </summary>
    internal static (Color color, float amount) ModelTell(Fighter f, long tick)
    {
        var cue = WindUpCues.Of(f);
        if (cue == WindUpCue.None) return (Colors.White, 0f);
        return (f.HasArmor ? ArmorColor : CueColor(cue, tick), 0.15f + 0.65f * WindUpCues.Progress(f) / 1000f);
    }

    /// <summary>The wind-up colour for a cue; a grab flashes, every <see cref="Brand.GrabFlashTicks"/> ticks.</summary>
    private static Color CueColor(WindUpCue cue, long tick) => cue switch
    {
        WindUpCue.Light => LightWindUpColor,
        WindUpCue.Medium => MediumWindUpColor,
        WindUpCue.Heavy => HeavyWindUpColor,
        WindUpCue.Energy => EnergyWindUpColor,
        WindUpCue.Grab => tick / Brand.GrabFlashTicks % 2 == 0 ? GrabFlashColor : GrabColor,
        _ => StartupColor,
    };

    private static Color ColorOf(Fighter f, Color idle)
    {
        if (f.IsHolding) return GrabColor;
        if (f.State == FighterState.KnockedDown) return DownColor;
        if (f.IsInvincible) return InvincibleColor;
        if (f.IsDashing) return QuickStepColor;
        switch (f.State)
        {
            case FighterState.Startup when f.Technique!.IsGuard: return ParryColor;
            case FighterState.Startup: return f.HasArmor ? ArmorColor : StartupColor;
            case FighterState.Active when f.Technique!.IsGuard: return ParryColor;
            case FighterState.Active:
                if (f.Technique!.Category == Category.Fangshen)
                    return f.Technique.IsInPerfectParry(f.MoveFrame) ? ParryPerfectColor : ParryColor;
                if (f.Technique.IsHeal) return HealColor;
                return ActiveColor;
            case FighterState.Recovery: return RecoveryColor;
            case FighterState.Hitstun: return HitstunColor;
            case FighterState.Stagger: return StaggerColor;
            case FighterState.Dizzy: return DizzyColor;
            case FighterState.Kneel: return KneelColor;
            case FighterState.Recoil: return RecoilColor;
            case FighterState.QuickStep: return QuickStepColor;
            case FighterState.Grabbed: return GrabColor;
            default: return idle;
        }
    }

    private static string Bar(Fighter f)
    {
        const int width = 24;
        int filled = (int)System.Math.Round(width * (double)f.Hp / f.MaxHp);
        return $"[color=#5fd35f]{new string('█', filled)}[/color][color=#444444]{new string('█', width - filled)}[/color] {f.Hp}/{f.MaxHp}";
    }

    /// <summary>Stamina in blue; orange with EXHAUSTED and the refill mark while out of breath.</summary>
    private string StaminaBar(Fighter f)
    {
        const int width = 16;
        int filled = (int)System.Math.Round(width * (double)f.Stamina / f.MaxStamina);
        var color = f.IsExhausted ? "#ff8c1a" : "#66d9ff";
        var text = $"[color={color}]{new string('█', filled)}[/color][color=#444444]{new string('█', width - filled)}[/color] {f.Stamina}/{f.MaxStamina}";
        return f.IsExhausted ? text + $" [color=#ff8c1a][b]EXHAUSTED[/b] until {_rules.ExhaustedUntil}[/color]" : text;
    }

    /// <summary>An enemy's stun gauge (Chan, Dec 2026), or stamina for a fighter without one.</summary>
    private string GaugeBar(Fighter f) => f.HasStunGauge ? "stun " + StunBar(f) : "stamina " + StaminaBar(f);

    /// <summary>
    /// The stun gauge in amber. Dizzy (emptied): the bar is the dizzy's time left, in red, with DIZZY and the seconds.
    /// </summary>
    private static string StunBar(Fighter f)
    {
        const int width = 16;
        if (f.IsStunDizzy)
        {
            int left = (int)System.Math.Round(width * (double)f.DizzyFramesLeft / f.StunRules!.DizzyFrames);
            return $"[color=#ff4d4d]{new string('█', left)}[/color][color=#444444]{new string('█', width - left)}[/color] " +
                   $"[color=#ff4d4d][b]DIZZY[/b] {Seconds(f.DizzyFramesLeft)}[/color]";
        }
        int filled = (int)System.Math.Round(width * (double)f.StunGauge / f.MaxStunGauge);
        return $"[color=#ffb340]{new string('█', filled)}[/color][color=#444444]{new string('█', width - filled)}[/color] {f.StunGauge}/{f.MaxStunGauge}";
    }

    /// <summary>The 点穴 debuff icon by the HP bar: 【封】 and the seconds left while 外功 is sealed.</summary>
    private static string SealIcon(Fighter f) =>
        f.IsSealed ? $" [bgcolor=#3a2352][color=#c58cff][b]【封】[/b][/color][/bgcolor][color=#c58cff]{Seconds(f.SealedFrames)}[/color]" : "";

    /// <summary>无相劫指's movement lock by the HP bar: 【困】 and the seconds left.</summary>
    private static string LockIcon(Fighter f) =>
        f.IsCrippled ? $" [bgcolor=#3a2352][color=#c58cff][b]【困】[/b][/color][/bgcolor][color=#c58cff]{Seconds(f.CrippledFrames)}[/color]" : "";

    /// <summary>易筋经's damage buff by the HP bar: 【气 x1.5】 and the seconds left.</summary>
    private static string BuffIcon(Fighter f) =>
        f.IsBuffed ? $" [bgcolor=#4a3a10][color=#ffd640][b]【气 x{f.BuffDamagePct / 100.0:0.0#}】[/b][/color][/bgcolor][color=#ffd640]{Seconds(f.BuffFramesLeft)}[/color]" : "";

    /// <summary>A debuff icon (purple) by the HP bar while <paramref name="frames"/> is above 0: 【label】 and the seconds left.</summary>
    private static string DebuffIcon(int frames, string label) =>
        frames > 0 ? $" [bgcolor=#3a2352][color=#c58cff][b]【{label}】[/b][/color][/bgcolor][color=#c58cff]{Seconds(frames)}[/color]" : "";

    /// <summary>A buff icon (gold) by the HP bar while <paramref name="frames"/> is above 0.</summary>
    /// <summary>How long the chain counter stays up after your last link or hit (0.75 s).</summary>
    private const int ChainLingerTicks = 45;

    private int _chainVersionSeen = -1, _chainUntilTick = -1, _comboShown;

    /// <summary>
    /// Chan's combo chains: while you chain (and a moment after), your chain's numbers (1 › 2 › 3 ...; the hit under way
    /// bright, a 无招如意 Qi chain in gold with 气) and, from 2, the hits your combo landed in a row on your opponent.
    /// </summary>
    private void DrawChain()
    {
        var f = _duel.One;
        if (f.ChainVersion != _chainVersionSeen)
        {
            _chainVersionSeen = f.ChainVersion;
            _chainUntilTick = _duel.Tick + ChainLingerTicks;
        }
        int combo = _duel.Two.ComboHitsTaken;
        if (combo > _comboShown || combo >= 2)
        {
            if (combo > _comboShown) _chainUntilTick = Mathf.Max(_chainUntilTick, _duel.Tick + ChainLingerTicks);
            _comboShown = Mathf.Max(_comboShown, combo);
        }
        bool live = f.State.IsInMove() && f.Technique!.Chains;
        bool show = !RunRoaming && !RunScreenUp && f.Chain.Count > 0 && (live || _duel.Tick < _chainUntilTick);
        _chainLabel.Visible = show;
        FillChain(f, show);
        if (!show)
        {
            _comboShown = combo;
            return;
        }
        var links = string.Join(" [color=#777777]›[/color] ", f.Chain.Select((l, i) =>
        {
            bool now = live && i == f.Chain.Count - 1;
            string color = l.QiChain ? (now ? "#ffe066" : "#b89b3a") : (now ? "#ffffff" : "#9a9a9a");
            return $"[color={color}]{(l.QiChain ? "气" : "")}{l.Number}[/color]";
        }));
        var hits = _comboShown >= 2 ? $"\n[font_size=22][color=#ffd640]{_comboShown} hits[/color][/font_size]" : "";
        _chainLabel.Text = $"[right][font_size=15][color=#bbbbbb]连招 chain[/color][/font_size]\n[font_size=36][b]{links}[/b][/font_size]{hits}[/right]";
    }

    private static string GoodIcon(int frames, string label) =>
        frames > 0 ? $" [bgcolor=#4a3a10][color=#ffd640][b]【{label}】[/b][/color][/bgcolor][color=#ffd640]{Seconds(frames)}[/color]" : "";

    /// <summary>
    /// Every debuff and buff on <paramref name="f"/>, by the HP bar: 【封】 外功 sealed, 【封内】 内功 sealed, 【禁擒】 no grabs, 【困】
    /// movement lock, 【石】 petrified, 【弱】 attack down, 【破】 defense down; 【气】 易筋经, 【金刚】 hyper armor, 【疾】 fast walking.
    /// </summary>
    private static string StatusIcons(Fighter f) =>
        SealIcon(f) + DebuffIcon(f.NeigongSealedFrames, "封内") + DebuffIcon(f.NoGrabFrames, "禁擒") + LockIcon(f)
        + DebuffIcon(f.PetrifiedFrames, "石") + DebuffIcon(f.BlindedFrames, "盲") + DebuffIcon(f.AttackDownFrames, "弱") + DebuffIcon(f.DefenseDownFrames, "破")
        + BuffIcon(f) + GoodIcon(f.ArmorBuffFrames, "金刚") + GoodIcon(f.HasteFrames, "疾");

    /// <summary>Qi in gold, spent by 铁砂掌's empowered version and by 佛心法.</summary>
    private static string QiBar(Fighter f)
    {
        const int width = 10;
        int filled = f.MaxQi == 0 ? 0 : (int)System.Math.Round(width * (double)f.Qi / f.MaxQi);
        return $"[color=#ffd640]{new string('█', filled)}[/color][color=#444444]{new string('█', width - filled)}[/color] {QiText.OutOf(f.Qi, f.MaxQi)}";
    }

    /// <summary>What the opponent brain is up to, in plain words.</summary>
    private string Thinking()
    {
        if (RunRoaming) return "standing still: try your moves on it";
        if (_brain == null) return "standing still";
        switch (_brain.Intent)
        {
            case BrainIntent.Closing: return "[color=#ff9966]coming in to attack[/color]";
            case BrainIntent.Waiting: return "watching you";
            case BrainIntent.Circling: return "circling you, watching";
            case BrainIntent.BackingOff: return "backing off to watch you";
            case BrainIntent.Attacking: return "attacking";
            case BrainIntent.Punishing: return "[color=#ff6666]punishing your opening[/color]";
            case BrainIntent.Parrying: return "[color=#33bfff]saw your strike, parrying[/color]";
            case BrainIntent.Clashing: return "[color=#ffd11a]saw your strike, clashing into it (拼招)[/color]";
            case BrainIntent.Guessing: return "[color=#33bfff]parrying on a guess[/color]";
            case BrainIntent.Dodging: return "saw your strike, stepping aside";
            case BrainIntent.Resting: return "[color=#ff8c1a]backing off to breathe[/color]";
            case BrainIntent.Escaping: return "[color=#ccffff]dashed out of your combo[/color]";
            case BrainIntent.SteppingOut: return "[color=#ccffff]stepped out of your combo[/color]";
            case BrainIntent.Healing: return "[color=#7dffb0]healing with 佛心法: hit it to break it![/color]";
            case BrainIntent.GettingUp: return "getting up off the floor";
            case BrainIntent.Grabbing: return "[color=#e67333]going for a grab: strike it or step back[/color]";
            case BrainIntent.Guarding: return "[color=#33bfff]holding its 硬气功 guard: grab it or get behind it[/color]";
            case BrainIntent.BreakingOut: return "[color=#ccffff]breaking out of your grab[/color]";
            case BrainIntent.Clawing: return "[color=#e67333]holding you in 龙爪手: press your grab to break out![/color]";
            case BrainIntent.Searching: return "[color=#ccffff]lost you after your jump: hit it from behind![/color]";
            case BrainIntent.Turning: return "[color=#ccffff]turning round to find you: hit it before it faces you![/color]";
            case BrainIntent.Buffing: return "[color=#ffd640]channelling 易筋经: hit it to break it![/color]";
            case BrainIntent.Pausing: return "[color=#99ff99]you stepped in: it waits a moment, strike first![/color]";
            case BrainIntent.Jumping: return "leaping (纵云梯)";
            default: return "still";
        }
    }

    private static string Doing(Fighter f)
    {
        if (f.IsHolding)
            return f.Technique!.IsMultiGrab
                ? $"{f.Technique.Name} · holding · strike {f.GrabHitsDone}/{f.Technique.GrabHits} · lets go in {f.HoldFramesLeft} frames"
                : $"{f.Technique.Name} · holding · throw in {f.HoldFramesLeft} frames";
        if (f.State == FighterState.Grabbed)
            return f.GrabbedBy?.HoldCanBeBroken == true
                ? "[color=#e67333]grabbed · press a grab button to break out[/color]"
                : "[color=#e67333]grabbed · locked: too late to break out[/color]";
        if (f.State.IsInMove() && f.Technique!.IsGuard && f.State != FighterState.Recovery)
            return $"{f.Technique.Name} · [color=#33bfff]guarding[/color] (hold the button)";
        if (f.State == FighterState.KnockedDown)
            return f.IsExhausted ? "[color=#ff8c1a]down · exhausted: wait for stamina to get up[/color]"
                : f.CanGetUp ? "[color=#ffd11a]down · any button: rise · direction: roll away[/color]"
                : $"down · {f.DownRules!.MinFrames - f.DownFrame} frames before you can get up";
        if (f.State == FighterState.Rising || f.State == FighterState.Rolling)
            return $"{(f.State == FighterState.Rising ? "rising" : "rolling away")} · frame {f.GetUpFrame + 1}/{f.GetUpTotalFrames}  [color=#ccffff]invincible[/color]";
        if (f.State == FighterState.QuickStep)
            return $"quick step {f.QuickStepDirection.ToString().ToLowerInvariant()} · frame {f.QuickStepFrame + 1}/{f.QuickStepRules!.TotalFrames}";
        if (f.State.IsInMove())
        {
            var t = f.Technique!;
            var chain = f.InChainWindow ? "  [color=#ffd11a]chain now![/color]"
                : f.IsInvincible ? "  [color=#ccffff]invincible[/color]" : "";
            return $"{t.Name} · {f.State} · frame {f.MoveFrame + 1}/{t.TotalFrames}{chain}";
        }
        if (f.State.IsStunned()) return $"{f.State} · {f.StunFramesLeft} frames left";
        return f.IsDown ? "down" : "ready";
    }
}
