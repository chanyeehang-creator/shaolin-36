using Godot;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Looks;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The dramatic camera (Chan, 2026-12-26): at a big moment the picture goes to one of the moment's angles (shots.csv, tuned in the
/// camera studio), stays through the freeze and the slow motion, and glides back to the fight's own camera. Look only. Off at first:
/// F12 steps through the boss camera alone (as the game starts), with the dramatic angles too, and neither.
/// </summary>
public partial class Arena
{
    /// <summary>The fight camera's field of view (degrees).</summary>
    private const float FightFov = 55;
    private float _fightFov = FightFov;     // the fight camera's now (the boss camera has its own)
    private const string DramaticKey = "dramatic_camera", BossKey = "boss_camera";
    // The slow motion an angle asks for, where the moment has none of its own: a third of the speed.
    private const int ShotSlowEvery = 3;
    // The camera follows the fighters at this pace while it holds an angle; the walls are this far past the floor's edge at the nearest (metres).
    private const float ShotFollowPerSecond = 9, WallM = 0.7f;

    private CameraShotSheet? _shots;
    private CameraShot? _shot;              // the angle the picture is in, or gliding back from
    private readonly CameraShot?[] _lastShot = new CameraShot?[6];
    private float _shotAge, _sinceShot = 1000, _shotTurn, _shotSide = 1, _shotRoll;
    private Vector3 _shotForward, _shotMe, _shotThem;

    /// <summary>The big moments get their angles (F12, saved).</summary>
    public bool DramaticCamera { get; set; }

    /// <summary>The camera studio: the angle for the next moment, instead of a random one (no random turn).</summary>
    internal CameraShot? ShotForced { get; set; }
    /// <summary>The camera studio, stopped in an angle to change it: the angle at its full, whatever its time.</summary>
    internal bool ShotHeld { get; set; }
    /// <summary>The angle now, how many frames into it, and whether it was turned to the other side for a wall.</summary>
    internal (CameraShot? Shot, float Age, bool Mirrored) ShotNow => (_shot, _shotAge, _shotSide < 0);
    /// <summary>The camera studio's undo: the angle showing now is <paramref name="shot"/>.</summary>
    internal void ShotSwap(CameraShot shot)
    {
        if (_shot != null) _shot = shot;
    }

    /// <summary>The camera studio plays a moment over and over: no music unless asked for.</summary>
    internal bool ShotNoMusic { set { if (_music != null) _music.StreamPaused = value; } }

    private static CameraMoment? MomentOf(FeelCue cue) => cue.Event switch
    {
        FeelEvent.JustDodge when cue.Hit.Defender == Side.One => CameraMoment.PerfectDodge,
        FeelEvent.PerfectParry when cue.Hit.Defender == Side.One => CameraMoment.PerfectParry,
        FeelEvent.PerfectClash => CameraMoment.PerfectClash,
        FeelEvent.StunBreak when cue.Hit.Defender == Side.Two => CameraMoment.StunBreak,
        FeelEvent.Ko => cue.Hit.Defender == Side.Two ? CameraMoment.Defeat : CameraMoment.YourDefeat,
        _ => null,
    };

    /// <summary>A strike's cue: if it is a big moment, one of its angles starts, with its slow motion.</summary>
    private void ShotFrom(FeelCue cue)
    {
        if (!DramaticCamera || !_feelOn || _shots == null || MomentOf(cue) is not { } moment) return;
        var shot = ShotForced ?? _shots.Pick(moment, (int)(GD.Randi() & 0x7fffffff), _lastShot[(int)moment], _sinceShot);
        if (shot == null) return;
        _lastShot[(int)moment] = _shot = shot;
        _shotAge = _sinceShot = 0;
        _shotRoll = ShotForced == null ? (float)GD.RandRange(-1.0, 1.0) : 0;
        _shotMe = Floor(_duel.One.Position);
        _shotThem = Floor(_duel.Two.Position);
        _shotForward = ((_shotThem - _shotMe) with { Y = 0 }).Normalized();
        if (_shotForward.LengthSquared() < 0.5f) _shotForward = -_player.GlobalBasis.Z;
        _shotSide = 1;
        if (OutsideBy(ShotEye(shot, 0).Eye) is var past && past > 0)
        {
            _shotSide = -1;
            if (OutsideBy(ShotEye(shot, 0).Eye) >= past) _shotSide = 1;
        }

        if (shot[CameraShot.Slow] == 0) return;
        int have = _feelSlowTicks * _feelSlowEvery;
        if (have >= shot[CameraShot.Slow]) return;
        if (_feelSlowTicks == 0) _feelSlowEvery = ShotSlowEvery;
        _feelSlowTicks = Mathf.CeilToInt(shot[CameraShot.Slow] / (float)_feelSlowEvery);
        _feelSlowGlides = true;
        _slowOut = cue.Row.SlowOutFrames;
    }

    /// <summary>How far <paramref name="eye"/> is behind the room's nearest wall, or 0.</summary>
    private float OutsideBy(Vector3 eye) => Mathf.Max(0, Mathf.Max(Mathf.Abs(eye.X), Mathf.Abs(eye.Z)) - _duel.ArenaWidthCm / 200f - WallM);

    /// <summary>Where an angle has the camera and what it looks at, <paramref name="crept"/> of its creep done.</summary>
    private (Vector3 Eye, Vector3 Look) ShotEye(CameraShot shot, float crept)
    {
        var right = new Vector3(-_shotForward.Z, 0, _shotForward.X) * _shotSide;
        float turn = Mathf.DegToRad(shot[CameraShot.Turn] + _shotRoll * shot[CameraShot.Wobble]);
        var off = -_shotForward * Mathf.Cos(turn) + right * Mathf.Sin(turn);
        var look = _shotMe.Lerp(_shotThem, shot[CameraShot.Focus] / 100f) + Vector3.Up * shot[CameraShot.FocusHeight] / 100f;
        var eye = look with { Y = shot[CameraShot.Height] / 100f } + off * shot[CameraShot.Distance] / 100f;
        var toward = look - eye;
        float far = toward.Length();
        eye += toward / Mathf.Max(far, 0.01f) * Mathf.Min(shot[CameraShot.Push] / 100f * crept, far - 0.3f);
        var slide = toward.Cross(Vector3.Up).Normalized() * (_shotSide * shot[CameraShot.Side] / 100f);
        return (eye + slide, look + slide);
    }

    /// <summary>
    /// After the fight's own camera is worked out: the picture in the angle, or on its way in or back. It goes round the fight, never
    /// through it. True while an angle has any part in the picture.
    /// </summary>
    private bool ShotCamera(float delta)
    {
        if (!HoldStill && !_menuOpen) _sinceShot += delta;
        if (_shot == null) return false;
        if (!HoldStill && !_menuOpen) _shotAge += delta * 60;
        float share = ShotHeld ? 1 : _shot.WeightAt(_shotAge);
        if (share <= 0 && _shotAge >= _shot.TotalFrames)
        {
            _shot = null;
            return false;
        }
        float k = 1 - Mathf.Exp(-ShotFollowPerSecond * (HoldStill ? 0 : delta));
        _shotMe = _shotMe.Lerp(Floor(_duel.One.Position), k);
        _shotThem = _shotThem.Lerp(Floor(_duel.Two.Position), k);
        var (eye, look) = ShotEye(_shot, Mathf.Clamp(_shotAge / Mathf.Max(1, _shot[CameraShot.Hold]), 0, 1));
        // Round the middle of the two: its bearing, how far off and how high, each on its own way between the two cameras.
        var middle = (_shotMe + _shotThem) / 2;
        var (from, to) = (_cameraBase - middle, eye - middle);
        float bearing = Mathf.LerpAngle(Mathf.Atan2(from.X, from.Z), Mathf.Atan2(to.X, to.Z), share);
        float off = Mathf.Lerp(new Vector2(from.X, from.Z).Length(), new Vector2(to.X, to.Z).Length(), share);
        var at = middle + new Vector3(Mathf.Sin(bearing) * off, Mathf.Lerp(from.Y, to.Y, share), Mathf.Cos(bearing) * off);
        _camera.Position = at.Y < 0.05f ? at with { Y = 0.05f } : at;
        _camera.LookAt(_cameraLook.Lerp(look, share), Vector3.Up);
        _camera.RotateObjectLocal(Vector3.Forward, Mathf.DegToRad(_shot[CameraShot.Tilt] * _shotSide * share));
        _camera.Fov = Mathf.Lerp(_fightFov, _shot[CameraShot.Lens], share);
        return true;
    }

    /// <summary>A new fight: the fight's own camera.</summary>
    private void ClearShot()
    {
        _shot = null;
        _sinceShot = 1000;
    }

    /// <summary>F12: the boss camera, then the dramatic angles with it, then neither (the camera from above in every fight).</summary>
    private void StepCameras(bool save = true)
    {
        (BossCamera, DramaticCamera) = !BossCamera ? (true, false) : !DramaticCamera ? (true, true) : (false, false);
        Say(Words.Of(DramaticCamera ? "say.camera_full" : BossCamera ? "say.camera_boss" : "say.camera_plain"));
        if (!save) return;
        var config = new ConfigFile();
        config.Load(SettingsPath);   // keep anything else saved there
        config.SetValue(SettingsSection, DramaticKey, DramaticCamera);
        config.SetValue(SettingsSection, BossKey, BossCamera);
        config.Save(SettingsPath);
    }

    private void LoadCameras()
    {
        var config = new ConfigFile();
        bool saved = config.Load(SettingsPath) == Error.Ok;
        DramaticCamera = !saved || (bool)config.GetValue(SettingsSection, DramaticKey, true);
        BossCamera = !saved || (bool)config.GetValue(SettingsSection, BossKey, true);
    }
}
