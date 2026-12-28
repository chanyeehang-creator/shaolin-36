using System.Linq;
using Godot;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Looks;

namespace Shaolin36.Game;

/// <summary>
/// The camera of a mini boss's and the boss's fight, and of practice against the 方丈 (Chan, 2026-12-26): behind your shoulder while the
/// two are apart, coming round beside them and nearer as they close in (duel_camera.csv). Every other fight keeps the camera from
/// above. Look only.
/// </summary>
public partial class Arena
{
    // It follows the fighters and swings round them at these paces (exponential), and turns this much a second at the most, so passing
    // by the enemy (轻功) swings it round over a moment instead of whipping it. It takes this long to settle in when it is turned on.
    private const float DuelFollowPerSecond = 7, DuelTurnPerSecond = 5, DuelTurnMostDegrees = 200, DuelSettleSeconds = 0.8f;
    // A fighter off the ground (纵云梯) lifts what it looks at by this share of the height, and it backs off by this share.
    private const float DuelLiftLook = 0.45f, DuelLiftBack = 0.8f;
    // The least its picture may shake against the other fights', which are seen from further off.
    private const float DuelShakeLeast = 0.45f;

    private readonly DuelCamera? _duelCamera;
    private bool _duelCameraUp;
    private float _duelCloseness, _duelBearing, _duelOff, _duelLift, _duelAge;
    private Vector3 _duelMiddle;

    /// <summary>The mini boss's and the boss's fights have their own camera (F12, saved).</summary>
    public bool BossCamera { get; set; }

    /// <summary>Practice against the 方丈, by hand: on the bosses' floor, in one of their rooms.</summary>
    private bool PracticeBoss => !_runMode && !UsingDummy && !ShotFilming && _brains.Styles[_opponentMode].Id == "master";

    private bool DuelCameraWanted => BossCamera && _duelCamera != null && !TitleUp && !RunRoaming
        && (_runMode ? ChamberEnemy is { FightsOnBigFloor: true } : !UsingDummy && _brains.Styles[_opponentMode].Id == "master");

    /// <summary>
    /// Where the boss camera is and looks this frame. Its way round the fight, its distance and its height each ease on their own, so it
    /// always goes round the two and never through them. Returns its field of view.
    /// </summary>
    private float DuelView(Vector3 me, Vector3 them, Vector3 forward, float delta, out Vector3 spot, out Vector3 look)
    {
        float gap = (them - me).Length() * 100;
        bool fresh = !_duelCameraUp || !_cameraPlaced;
        _duelCloseness = fresh ? _duelCamera!.Closeness(gap) : _duelCamera!.Step(_duelCloseness, gap, delta);
        var view = _duelCamera.At(_duelCloseness);
        var screen = GetViewport().GetVisibleRect().Size;
        float lift = Mathf.Max(_duel.HeightCm(_duel.One), _duel.HeightCm(_duel.Two)) / 100f;
        var (round, back) = _duelCamera.Place(view, gap, screen.X / Mathf.Max(1, screen.Y));
        float bearing = Mathf.Atan2(-forward.X, -forward.Z) + Mathf.DegToRad(round);

        float follow = fresh ? 1 : 1 - Mathf.Exp(-DuelFollowPerSecond * delta);
        _duelLift = Mathf.Lerp(_duelLift, lift, follow);
        _duelMiddle = _duelMiddle.Lerp((me + them) / 2, follow);
        float turn = Mathf.AngleDifference(_duelBearing, bearing) * (fresh ? 1 : 1 - Mathf.Exp(-DuelTurnPerSecond * delta));
        if (!fresh) turn = Mathf.Clamp(turn, -Mathf.DegToRad(DuelTurnMostDegrees) * delta, Mathf.DegToRad(DuelTurnMostDegrees) * delta);
        _duelBearing = Mathf.Wrap(_duelBearing + turn, -Mathf.Pi, Mathf.Pi);
        _duelOff = Mathf.Lerp(_duelOff, back / 100f + _duelLift * DuelLiftBack, follow);
        _duelCameraUp = true;

        spot = _duelMiddle + new Vector3(Mathf.Sin(_duelBearing), 0, Mathf.Cos(_duelBearing)) * _duelOff + Vector3.Up * view.Height / 100f;
        look = _duelMiddle + Vector3.Up * (view.LookHeight / 100f + _duelLift * DuelLiftLook);
        return view.Lens;
    }

    /// <summary>For the films: both sides fight by the 方丈's brain, so the camera has a real fight to follow.</summary>
    internal void ShotBrainFight(int seed)
    {
        var style = _brains.Styles.First(b => b.Id == "master");
        var (one, two) = (new Shaolin36.Core.Brains.Brain(style, seed), new Shaolin36.Core.Brains.Brain(style, seed + 100));
        Script = d =>
        {
            var (a, b) = (one.Think(d, Core.Combat.Side.One), two.Think(d, Core.Combat.Side.Two));
            return new ShotInput(a.Slots, a.Move, b.Slots, b.Move);
        };
    }

    /// <summary>For the films: the camera as it is now, in a line.</summary>
    internal string ShotCameraNow => $"{(_duelCameraUp ? "boss camera" : "from above")}, lens {_camera.Fov:0}, {_camera.Position.Y * 100:0} cm high, {_room!.Kind}, floor {_duel.ArenaWidthCm} cm (drawn {_floorWidthCm})";

    /// <summary>For the films: practice as reached by hand (F4), against the 方丈; again: a new bout.</summary>
    internal void ShotHandPractice()
    {
        if (_runMode)
        {
            LeaveTitle();
            _runFighting = false;
            ToggleRunMode();
            ShowModel(true);
        }
        do NextOpponent(1); while (!PracticeBoss);
    }

    internal void ShotStepCameras() => StepCameras(save: false);

    internal Vector3 ShotFloor(Core.Combat.Side side) => Floor(_duel[side].Position);

    /// <summary>For the films: where a spot of a fighter is in the picture, 0 to 1 across and down (null: behind the camera).</summary>
    internal Vector2? ShotInPicture(Core.Combat.Side side, float high)
    {
        var at = Floor(_duel[side].Position) + Vector3.Up * (high + _duel.HeightCm(_duel[side]) / 100f);
        return _camera.IsPositionBehind(at) ? null : _camera.UnprojectPosition(at) / GetViewport().GetVisibleRect().Size;
    }

    /// <summary>How much of a shake shows: the boss camera is nearer, so the same shake would look far stronger.</summary>
    private float ShakeShare => _duelCameraUp ? Mathf.Clamp(_cameraBase.DistanceTo(_cameraLook) / 8, DuelShakeLeast, 1) : 1;
}
