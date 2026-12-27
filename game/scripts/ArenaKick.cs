using Godot;
using Shaolin36.Core.Combat;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// Chan's step 1 of the combat polish (2026-12-26), look and sound only: the camera knocked along the blow (feel.csv kick), the
/// music dipping a little at the biggest moments (hush). The slowdowns' way back to full
/// speed (slow_out) is in Arena._PhysicsProcess; light hits' own row is FeelSheet.For.
/// </summary>
public partial class Arena
{
    private const float KickOutSeconds = 0.03f, KickBackSeconds = 0.22f;
    private const float HushOutPerSecond = 5f;      // down to 70% in four frames
    private const float HushBackSeconds = 0.8f;     // and back at this pace (from silence)

    // The kick due once this tick's poses are drawn (the blow's way is read off the striking hand or foot), then the one playing.
    private (HitEvent Hit, float Cm, float Hold)? _kickDue;
    private float _kickCm, _kickHold, _kickAge = 99f;
    private Vector3 _kickDir;

    private float _hush, _hushLevel = 1f, _musicLevel = 1f;

    /// <summary>For the films' frame-by-frame trace (InkShots): the tick, how far it is shown, the camera, the music's level and the one struck.</summary>
    internal string ShotTrace
    {
        get
        {
            var off = _camera.Position - _cameraBase;
            var two = _opponent.Position;
            return System.FormattableString.Invariant($"{_duel.Tick},{_clock.FrozenFor},{_opponent.Tween:0.00},{off.X * 100:0.0},{off.Y * 100:0.0},{off.Z * 100:0.0},{_musicLevel:0.00},{two.X * 100:0.0},{two.Z * 100:0.0}");
        }
    }

    private void ClearKick()
    {
        _kickDue = null;
        _kickAge = 99f;
    }

    /// <summary>After the poses are drawn: the camera is knocked the way the blow went.</summary>
    private void KickThisTick()
    {
        if (_kickDue is not { } due) return;
        _kickDue = null;
        // (the limbs are followed for the ink; without it, straight from one fighter to the other)
        _kickDir = _limbs[(int)due.Hit.Attacker].Count > 0 ? Contact(due.Hit).blow : Toward(due.Hit.Attacker).toward;
        _kickCm = due.Cm;
        _kickHold = due.Hold;
        _kickAge = 0;
    }

    /// <summary>The music's level: a little lower through a hush (feel.csv hush_pct), then back. Chan, 2026-12-28: always still heard.</summary>
    private void HushMusic(float delta)
    {
        if (_hush <= 0 && _musicLevel >= 1) return;
        if (_hush > 0)
        {
            _hush -= delta;
            _musicLevel = Mathf.MoveToward(_musicLevel, _hushLevel, HushOutPerSecond * delta);
        }
        else _musicLevel = Mathf.Min(1, _musicLevel + delta / HushBackSeconds);
        if (_music == null || _musicId == null || !_musicTracks.TryGetValue(_musicId, out var track)) return;
        _music.VolumeDb = track.row.VolumeDb + (_musicLevel > 0.001f ? Mathf.LinearToDb(_musicLevel) : -80f);
    }
}
