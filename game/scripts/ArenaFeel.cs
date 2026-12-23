using System.Collections.Generic;
using Godot;
using Shaolin36.Core;
using Shaolin36.Core.Combat;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Feel;
using Side = Shaolin36.Core.Combat.Side;

namespace Shaolin36.Game;

/// <summary>
/// The feel kit's show side (Stage 2 step 1): sparks, sound and camera shake and push for each strike.
/// The core decides which row of feel.csv a strike uses and freezes the fight for its hit-stop; this
/// only draws and plays it. Everything here runs on screen time, so the sparks keep flying and the
/// camera keeps shaking while the fighters are frozen.
/// </summary>
public partial class Arena
{
    // Third-person lock-on camera: behind you and a little to the right, looking past you at the dummy.
    // Chan's playtest: 30% further out than the first version (3.4, 2.7, 1.7).
    private const float CameraBack = 4.4f;    // metres behind you
    private const float CameraHeight = 3.5f;  // metres above the floor
    private const float CameraSide = 2.2f;    // metres to your right, so you don't block the view
    private const float CameraLookHeight = 0.9f;
    private const float CameraFollowPerSecond = 7f; // how quickly it swings round after you (exponential)
    private Vector3 _cameraBase, _cameraLook;
    private bool _cameraPlaced;
    private const float StrikeHeight = 1.3f; // metres: where on the capsule sparks fly
    private const float BodyRadius = 0.4f;
    private const float ShakeTailSeconds = 0.15f; // shake keeps dying away this long after the freeze
    private const float PushInSeconds = 0.04f;
    private const float PushOutSeconds = 0.3f;
    private const float SparkSeconds = 0.3f;
    private const float FlashSeconds = 0.12f;
    // Voices shared by every sound but the heal hum and the music: a string's whooshes and hits overlap.
    private const int Voices = 10;
    // The made-in-game sounds' level, and their random pitch shift (Chan: every sound, ±2 semitones, like the recordings'
    // sounds.csv pitch).
    private const float SynthVolumeDb = -4f;
    private const int SynthPitchSemitones = 2;
    private const int MixRate = 22050;

    private Camera3D _camera = null!;
    private float _shakeCm, _shakeAge, _shakeLength;
    private float _pushCm, _pushAge = 99f, _pushHold;
    private Vector3 _pushDir;

    private sealed class Spark
    {
        public Node3D Node = null!;
        public OmniLight3D Light = null!;
        public float Energy;
        public float Age;
    }

    private readonly List<Spark> _sparks = new();

    // ---- hit reactions: how far each capsule leans back (degrees), decaying back to upright.
    private readonly float[] _lean = new float[2];
    private const float LeanRecoverPerSecond = 7f; // exponential: about half gone in 0.1 s

    /// <summary>Lean kicks for each kind of strike: (defender, attacker) in degrees.</summary>
    private static (float defender, float attacker) LeanKick(FeelEvent e) => e switch
    {
        FeelEvent.Hit => (10f, 0f),
        FeelEvent.HeavyHit => (18f, 0f),
        FeelEvent.EmpoweredHit => (26f, 0f),
        FeelEvent.ArmorHit => (3f, 0f),
        FeelEvent.Block => (5f, 0f),
        FeelEvent.PerfectParry => (0f, 14f),
        FeelEvent.ClashRecoil => (10f, 10f),
        FeelEvent.ClashBreak => (18f, 0f),
        FeelEvent.ClashLost => (0f, 14f),
        FeelEvent.PerfectClash => (20f, 4f),
        FeelEvent.Ko => (35f, 0f),
        FeelEvent.Grab => (6f, 0f),
        FeelEvent.Throw => (30f, 0f),
        _ => (0f, 0f),
    };

    private void Kick(Side side, float degrees)
    {
        if (degrees > _lean[(int)side]) _lean[(int)side] = degrees;
    }

    /// <summary>How far the fighter on <paramref name="side"/> leans back now, with a wobble while staggered.</summary>
    private float LeanDegrees(Side side)
    {
        var f = _duel[side];
        // Lying down, falling, rolling and rising are in the poses (the pose sheet's "down" lies face up).
        if (f.IsDown || Shaolin36.Core.Fighters.FighterStates.IsGroundState(f.State)) return 0f;
        float wobble = f.State == Shaolin36.Core.Fighters.FighterState.Stagger && _feelOn
            ? 4f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 14f)
            : 0f;
        return _lean[(int)side] + wobble;
    }
    private readonly Dictionary<FeelSound, AudioStreamWav> _sounds = new();
    private readonly List<AudioStreamPlayer> _voices = new();
    private int _nextVoice;

    // Chan's recorded sounds (sounds.csv), by id: each alternative file's row and its stream (the music's are kept apart).
    private SoundSheet? _soundSheet;
    private readonly Dictionary<string, List<(SoundFile row, AudioStream stream)>> _recorded = new();
    private readonly Dictionary<string, (SoundFile row, AudioStream stream)> _musicTracks = new();
    private AudioStreamPlayer? _music;
    private string? _musicId;
    private int _musicAttempt = -1;

    /// <summary>Spark colour for each kind of strike.</summary>
    private static Color SparkColor(FeelEvent e) => e switch
    {
        FeelEvent.Hit => new Color(1.00f, 0.85f, 0.55f),
        FeelEvent.HeavyHit => new Color(1.00f, 0.55f, 0.20f),
        FeelEvent.EmpoweredHit => new Color(1.00f, 0.80f, 0.15f),
        FeelEvent.ArmorHit => new Color(0.90f, 0.65f, 0.20f),
        FeelEvent.Block => new Color(0.45f, 0.80f, 1.00f),
        FeelEvent.PerfectParry => new Color(0.55f, 1.00f, 0.60f),
        FeelEvent.ClashRecoil or FeelEvent.ClashBreak or FeelEvent.ClashLost => new Color(1.00f, 0.95f, 0.60f),
        FeelEvent.PerfectClash => new Color(1.00f, 1.00f, 0.90f),
        FeelEvent.Ko => new Color(1.00f, 0.30f, 0.20f),
        FeelEvent.Throw => new Color(0.95f, 0.55f, 0.25f),
        FeelEvent.Wall => new Color(0.85f, 0.80f, 0.70f),
        FeelEvent.Land => new Color(0.35f, 0.33f, 0.30f), // ink dust
        _ => new Color(1, 1, 1),
    };

    private void PlayCue(FeelCue cue)
    {
        var row = cue.Row;
        var at = StrikePoint(cue.Hit);
        float freezeSeconds = row.HitStopFrames / 60f;

        // An ink mark (ArenaMarks.cs), or for the events still without one the old placeholder sparks.
        if (!QueueMark(cue) && row.SparkCm > 0) SpawnSpark(at, row.SparkCm / 100f, SparkColor(cue.Event));

        var (defenderLean, attackerLean) = LeanKick(cue.Event);
        Kick(cue.Hit.Defender, defenderLean);
        Kick(cue.Hit.Attacker, attackerLean);

        if (row.ShakeCm > 0 && row.ShakeCm >= _shakeCm * Remaining(_shakeAge, _shakeLength))
        {
            _shakeCm = row.ShakeCm;
            _shakeAge = 0;
            _shakeLength = freezeSeconds + ShakeTailSeconds;
        }

        if (row.PushCm > 0)
        {
            _pushCm = row.PushCm;
            _pushAge = 0;
            _pushHold = freezeSeconds;
            _pushDir = (at - _cameraBase).Normalized();
        }

        if (row.Sound == FeelSound.Hits)
        {
            // Chan's clashes (Dec 2026): no sound of their own, just both moves' hit sounds, each by its own weight.
            PlayRecordedOr(SoundSheet.HitFor(cue.Hit.Technique.Weight), FeelSound.Smack);
            if (cue.Hit.DefenderTechnique != null) PlayRecordedOr(SoundSheet.HitFor(cue.Hit.DefenderTechnique.Weight), FeelSound.Smack);
        }
        else if (row.Sound != FeelSound.None)
        {
            // Chan's recording for it (a hit by the strike's weight); the made-in-game one if there's no file.
            string? id = row.Sound switch
            {
                FeelSound.Hit => SoundSheet.HitFor(cue.Hit.Technique.Weight),
                FeelSound.Heavy => SoundSheet.HitHeavy,
                FeelSound.Block => SoundSheet.Block,
                FeelSound.Parry => SoundSheet.Parry,
                FeelSound.Finisher => SoundSheet.Finisher,
                FeelSound.PerfectClash => SoundSheet.PerfectClash,
                FeelSound.StunBreak => SoundSheet.StunBreak,
                FeelSound.Grab => SoundSheet.Grab,
                _ => null,
            };
            if (id == null) PlaySynth(row.Sound);
            else PlayRecordedOr(id, Fallback(row.Sound));
        }
    }

    /// <summary>Chan's recording <paramref name="id"/> (one of its alternatives), or the made-in-game <paramref name="fallback"/> if there's no file.</summary>
    private void PlayRecordedOr(string id, FeelSound fallback)
    {
        var (file, recording) = PickRecorded(id);
        if (file == null || recording == null) PlaySynth(fallback);
        else Play(file, recording, file.StartMs);
    }

    // The knockdown (by its count) and the knockout each fighter last thudded onto the floor for, so each lands once.
    private readonly int[] _thudFor = { -1, -1 };
    private readonly bool[] _thudKo = new bool[2];

    /// <summary>
    /// Chan's impact (Dec 2026): a body knocked down or out hits the floor at the end of its fall: feel.csv land's shake, ink
    /// dust and thud (no freeze), once a knockdown.
    /// </summary>
    private void LandingThuds()
    {
        foreach (var side in new[] { Side.One, Side.Two })
        {
            var f = _duel[side];
            var down = f.DownRules;
            if (down == null) continue;
            int i = (int)side;
            bool ko = f.IsDown && f.KoFrame == down.FallFrames && !_thudKo[i];
            bool knocked = !f.IsDown && f.State == FighterState.KnockedDown && f.DownFrame == down.FallFrames && _thudFor[i] != f.Knockdowns;
            if (!f.IsDown) _thudKo[i] = false;
            if (!ko && !knocked) continue;
            if (ko) _thudKo[i] = true;
            else _thudFor[i] = f.Knockdowns;
            if (!_feelOn) continue;
            var row = _feel[FeelEvent.Land];
            var at = Floor(f.Position) + new Vector3(0, 0.15f, 0);
            if (!LandingMark(at, side) && row.SparkCm > 0) SpawnSpark(at, row.SparkCm / 100f, SparkColor(FeelEvent.Land));
            if (row.ShakeCm > 0 && row.ShakeCm >= _shakeCm * Remaining(_shakeAge, _shakeLength))
            {
                _shakeCm = row.ShakeCm;
                _shakeAge = 0;
                _shakeLength = ShakeTailSeconds * 2;
            }
            if (row.Sound != FeelSound.None)
            {
                var (file, recording) = row.Sound == FeelSound.Heavy ? PickRecorded(SoundSheet.HitHeavy) : ((SoundFile?)null, (AudioStream?)null);
                if (file == null || recording == null) PlaySynth(Fallback(row.Sound));
                else Play(file, recording, file.StartMs);
            }
        }
    }

    /// <summary>A made-in-game sound standing in for a recorded one whose file is missing.</summary>
    private static FeelSound Fallback(FeelSound s) => s switch
    {
        FeelSound.Hit => FeelSound.Smack,
        FeelSound.Heavy => FeelSound.Thud,
        FeelSound.Parry => FeelSound.Ring,
        FeelSound.Finisher => FeelSound.Gong,
        FeelSound.Hits => FeelSound.Smack,
        FeelSound.PerfectClash => FeelSound.Clang,
        FeelSound.StunBreak => FeelSound.Gong,
        FeelSound.Grab => FeelSound.Smack,
        _ => s,
    };

    private AudioStreamPlayer NextVoice()
    {
        var voice = _voices[_nextVoice];
        _nextVoice = (_nextVoice + 1) % _voices.Count;
        return voice;
    }

    /// <summary>
    /// A random playback speed for a pitch shift of up to <paramref name="semitones"/> either way, any amount between (Chan: ±2,
    /// so no sound repeats exactly): 2 semitones down plays at 0.89 the speed, 2 up at 1.12.
    /// </summary>
    private static float RandomPitch(int semitones) =>
        semitones <= 0 ? 1f : (float)SoundFile.SpeedOf(GD.RandRange(-(double)semitones, semitones));

    private void PlaySynth(FeelSound s)
    {
        if (!_sounds.TryGetValue(s, out var stream)) return;
        var voice = NextVoice();
        voice.Stream = stream;
        voice.VolumeDb = SynthVolumeDb;
        voice.PitchScale = RandomPitch(SynthPitchSemitones);
        voice.Play();
    }

    /// <summary>One of <paramref name="id"/>'s files, picked at random, or (null, null) with none.</summary>
    private (SoundFile? row, AudioStream? stream) PickRecorded(string id)
    {
        if (!_recorded.TryGetValue(id, out var files) || files.Count == 0) return (null, null);
        var (row, stream) = files[files.Count == 1 ? 0 : (int)(GD.Randi() % (uint)files.Count)];
        return (row, stream);
    }

    /// <summary>
    /// Plays a recorded file from <paramref name="fromMs"/> into it, at its volume and <paramref name="speed"/> (its pitch shift;
    /// by default a random one within its sounds.csv pitch), up to <paramref name="untilMs"/> into the file if that is above 0
    /// (by default its sounds.csv end: a part of a file).
    /// </summary>
    private void Play(SoundFile row, AudioStream stream, int fromMs, float? speed = null, int? untilMs = null)
    {
        var voice = NextVoice();
        voice.Stream = stream;
        voice.VolumeDb = row.VolumeDb;
        voice.PitchScale = speed ?? RandomPitch(row.PitchSemitones);
        voice.Play(fromMs / 1000f);
        int until = untilMs ?? row.EndMs;
        _voiceUntil[voice] = until > fromMs ? (stream, until / 1000f, row.VolumeDb) : default;
    }

    // A part of a file (sounds.csv end, a footfall of a footstep loop): where each voice stops, for the stream it was given.
    private readonly Dictionary<AudioStreamPlayer, (AudioStream? stream, float until, float volumeDb)> _voiceUntil = new();

    /// <summary>The last of a fade a part of a file gets before its end, so it doesn't click off (seconds into the file).</summary>
    private const float PartFade = 0.03f;

    /// <summary>Stops each voice playing a part of a file at that part's end, fading it over its last <see cref="PartFade"/>.</summary>
    private void EndParts()
    {
        foreach (var (voice, part) in _voiceUntil)
        {
            if (part.stream == null || !voice.Playing || voice.Stream != part.stream) continue;
            float left = part.until - voice.GetPlaybackPosition();
            if (left <= 0) { voice.Stop(); continue; }
            if (left < PartFade) voice.VolumeDb = part.volumeDb + 20f * Mathf.Log(left / PartFade) / Mathf.Log(10f);
        }
    }

    // ---------------------------------------------------------------- footsteps (Chan, 2026-12-14)

    // Per side: the footstep loop playing (jog_steps, run_steps or none), the next whole step to sound (thousandths), the
    // clock last frame and how far it moved, and how many footfalls it has played (round the recording).
    private readonly string?[] _stepsId = new string?[2];
    private readonly long[] _stepsNext = new long[2];
    private readonly long[] _stepsClock = new long[2];
    private readonly long[] _stepsRate = new long[2];
    private readonly long[] _stepsPlayed = new long[2];

    /// <summary>
    /// Jogging at ease or running, Chan's footstep recording (sounds.csv jog_steps, run_steps) loops locked to the feet: as
    /// each foot lands its footfall in the file plays (its lead early, cut before the next one), the next footfall next, round
    /// and round, so the steps never drift from the feet whatever the speed. The first step of a jog or run is its push-off,
    /// not a landing, so it starts on the second. The run's stop is silent (Chan: none for now).
    /// </summary>
    private void FootstepsThisFrame(Side side, Mannequin body)
    {
        int i = (int)side;
        long jog = body.JogSteps, run = body.RunSteps;
        string? id = run >= 0 ? SoundSheet.RunSteps : jog >= 0 ? SoundSheet.JogSteps : null;
        long clock = run >= 0 ? run : jog;
        if (id != _stepsId[i] || clock < _stepsClock[i])
        {
            _stepsId[i] = id;
            _stepsClock[i] = clock;
            _stepsRate[i] = 0;
            _stepsNext[i] = (clock / 1000 + 1) * 1000;
            return;
        }
        if (id == null) return;
        long rate = clock - _stepsClock[i];
        _stepsClock[i] = clock;
        if (rate <= 0) return;
        _stepsRate[i] = rate;
        var (row, stream) = PickRecorded(id);
        if (row == null || stream == null || !row.IsFootsteps) return;
        float frameMs = 1000f / Engine.PhysicsTicksPerSecond;
        // Start each footfall its lead before the foot lands (at this pace), so its impact is heard as it touches down.
        long leadSteps = (long)(row.LeadMs / frameMs * rate);
        while (clock + leadSteps >= _stepsNext[i])
        {
            float toLand = (_stepsNext[i] - clock) * frameMs / rate;
            var (fromMs, untilMs) = row.Step(_stepsPlayed[i]++);
            _stepsNext[i] += 1000;
            if (!_feelOn) continue;
            int from = Mathf.Max(fromMs, fromMs + row.LeadMs - Mathf.RoundToInt(toLand));
            if (untilMs > 0 && from >= untilMs) continue;
            Play(row, stream, from, 1f, untilMs);
        }
    }

    // Per side: the quick step last seen (its frame, to tell a new one), and its two feet's sounds still to come: on which
    // step frame, from how far into the file, at what speed (one pitch for both feet).
    private readonly int[] _quickFrame = { -1, -1 };
    private readonly List<(int frame, int fromMs, float speed, SoundFile row, AudioStream stream)>[] _quickDue = { new(), new() };

    /// <summary>
    /// A quick step's footwork (Chan, 2026-12-14): sounds.csv quick_step_lead as the leading foot lands and quick_step_follow
    /// as the other does (the frames its keys put them down on: <see cref="PoseSheet.QuickStepLandings"/>), each its lead early
    /// so its movement leads into the landing. Cut short if the step is.
    /// </summary>
    private void QuickStepSoundsThisTick(Side side)
    {
        int i = (int)side;
        var f = _duel[side];
        bool stepping = f.State == FighterState.QuickStep && f.QuickStepRules != null;
        int frame = stepping ? f.QuickStepFrame : -1;
        bool fresh = stepping && (_quickFrame[i] < 0 || frame < _quickFrame[i]);
        _quickFrame[i] = frame;
        var due = _quickDue[i];
        if (!stepping) { due.Clear(); return; }
        if (fresh)
        {
            due.Clear();
            var lands = _poses.QuickStepLandings(f.QuickStepDirection, f.QuickStepRules!.TotalFrames);
            float speed = 1f;
            bool picked = false;
            string[] parts = { SoundSheet.QuickStepLead, SoundSheet.QuickStepFollow };
            for (int n = 0; n < parts.Length && n < lands.Count; n++)
            {
                var (row, stream) = PickRecorded(parts[n]);
                if (row == null || stream == null) continue;
                if (!picked) { speed = RandomPitch(row.PitchSemitones); picked = true; }
                var (at, fromMs) = row.PlayFor(lands[n], speed);
                due.Add((at, fromMs, speed, row, stream));
            }
        }
        for (int n = due.Count - 1; n >= 0; n--)
        {
            var d = due[n];
            if (frame < d.frame) continue;
            due.RemoveAt(n);
            if (_feelOn) Play(d.row, d.stream, d.fromMs + (int)((frame - d.frame) * 1000f / Sim.TicksPerSecond * d.speed), d.speed);
        }
    }

    /// <summary>Loads the recorded sounds and the music (sounds.csv); a missing file is reported and left out.</summary>
    private void LoadRecorded()
    {
        if (_soundSheet == null) return;
        foreach (var row in _soundSheet.All)
        {
            var path = "res://audio/" + row.File;
            if (!ResourceLoader.Exists(path) || GD.Load<AudioStream>(path) is not AudioStream stream)
            {
                GD.PushWarning($"sounds.csv {row.Id}: {path} is missing");
                continue;
            }
            if (row.Id.StartsWith("music_"))
            {
                _musicTracks[row.Id] = (row, stream);
                continue;
            }
            if (!_recorded.TryGetValue(row.Id, out var files)) _recorded[row.Id] = files = new();
            files.Add((row, stream));
        }
        _music = new AudioStreamPlayer { Name = "Music" };
        AddChild(_music);
    }

    // ---------------------------------------------------------------- a move's own sound (Chan, 2026-12-14)

    // Per side: the move last seen and its frame (to tell a new move, even the same one again), the tick it was seen on (hit-stop
    // freezes the duel), and the sound due for the move now: which file, on which move frame, from how far into it, at what
    // speed (its pitch shift, picked as the move starts, so its lead is timed at that speed).
    private readonly Technique?[] _soundMove = new Technique?[2];
    private readonly int[] _soundMoveFrame = { -1, -1 };
    private readonly int[] _soundSeenTick = { -1, -1 };
    private readonly (Technique? move, int frame, int fromMs, float speed, SoundFile? row, AudioStream? stream)[] _soundDue =
        new (Technique?, int, int, float, SoundFile?, AudioStream?)[2];

    /// <summary>
    /// A move's sound (Chan's recordings, sounds.csv): its own if it has a row (纵云梯's leap, 瞬身术), else a strike's whoosh by
    /// its weight, hit or miss. Picked as the move starts and timed for its moment, the first active frame: started the file's
    /// lead early, so a whoosh's loudest point lands as the strike comes out.
    /// </summary>
    private void MoveSoundsThisTick(Side side)
    {
        int i = (int)side;
        if (_soundSeenTick[i] == _duel.Tick) return;
        _soundSeenTick[i] = _duel.Tick;
        var f = _duel[side];
        var t = f.State == FighterState.Startup || f.State == FighterState.Active ? f.Technique : null;
        bool fresh = t != null && (t != _soundMove[i] || f.MoveFrame < _soundMoveFrame[i]);
        _soundMove[i] = t;
        _soundMoveFrame[i] = t == null ? -1 : f.MoveFrame;
        if (fresh && t != null)
        {
            _soundDue[i] = default;
            string? id = _soundSheet != null && _soundSheet.Has(t.Id) ? t.Id : SoundSheet.Whooshes(t) ? SoundSheet.WhooshFor(t.Weight) : null;
            var (row, stream) = id == null ? ((SoundFile?)null, (AudioStream?)null) : PickRecorded(id);
            if (row != null && stream != null)
            {
                // Higher plays faster: the lead takes less time, so the whoosh's loudest point still lands on the strike.
                float speed = RandomPitch(row.PitchSemitones);
                var (frame, fromMs) = row.PlayFor(t.StartupFrames, speed);
                _soundDue[i] = (t, frame, fromMs, speed, row, stream);
            }
        }
        var due = _soundDue[i];
        if (due.move == null || due.move != t || f.MoveFrame < due.frame) return;
        _soundDue[i] = default;
        if (_feelOn)
            Play(due.row!, due.stream!, due.fromMs + (int)((f.MoveFrame - due.frame) * 1000f / Sim.TicksPerSecond * due.speed), due.speed);
    }

    // ---------------------------------------------------------------- music

    /// <summary>
    /// Chan's room-climb music (sounds.csv music_fight, looped by its import settings): from the start of a run, on through every
    /// chamber and fight, from the top again for a new attempt; from chamber run.csv deep_music_from (11) its later floors' track
    /// (music_fight_deep, Chan 2026-12-22), which plays on from floor to floor the same way; music_boss for the boss once there is one. The title plays the
    /// opening theme (music_title, Chan 2026-12-22) until New Run. The practice arena is quiet.
    /// </summary>
    private void PickMusic()
    {
        if (_music == null) return;
        string? id = !_runMode ? null
            : TitleUp ? (_musicTracks.ContainsKey(SoundSheet.MusicTitle) ? SoundSheet.MusicTitle : null)
            : RunFighting && _run.Enemy!.IsBoss && _musicTracks.ContainsKey(SoundSheet.MusicBoss) ? SoundSheet.MusicBoss
            : _run.Sheet.MusicOf(_run.Chamber);
        bool newAttempt = _runMode && _run.Attempt != _musicAttempt;
        if (id == _musicId && !newAttempt && (_music.Playing || id == null)) return;
        _musicId = id;
        if (_runMode) _musicAttempt = _run.Attempt;
        if (id == null || !_musicTracks.TryGetValue(id, out var track))
        {
            _music.Stop();
            return;
        }
        _music.Stream = track.stream;
        _music.VolumeDb = track.row.VolumeDb;
        _music.Play(track.row.StartMs / 1000f);
    }

    // ---------------------------------------------------------------- 佛心法 sounds (Chan's ask: placeholders to feel the heal)

    private AudioStreamWav _healChannel = null!, _healDone = null!;
    /// <summary>One channel voice per fighter, so a broken heal can cut its own hum short.</summary>
    private readonly AudioStreamPlayer[] _healVoices = new AudioStreamPlayer[2];
    private readonly bool[] _healHumming = new bool[2];

    private void BuildHealSounds()
    {
        _healChannel = Wav(HealChannelSamples());
        _healDone = Wav(HealDoneSamples());
        for (int i = 0; i < 2; i++)
        {
            _healVoices[i] = new AudioStreamPlayer { VolumeDb = -8f };
            AddChild(_healVoices[i]);
        }
    }

    /// <summary>
    /// A 炼气 heal or buff starts: Chan's 炼气 recording (sounds.csv lianqi, 2026-12-14) through the wind-up and channel, or
    /// without it the made-in-game hum.
    /// </summary>
    private void PlayHealChannel(Side side)
    {
        if (!_feelOn) return;
        var v = _healVoices[(int)side];
        if (!PlayOn(v, SoundSheet.Lianqi))
        {
            v.Stream = _healChannel;
            v.VolumeDb = -8f;
            v.PitchScale = 1f;
            v.Play();
        }
        _healHumming[(int)side] = true;
    }

    /// <summary>
    /// The heal lands or the buff goes up: the channel stops and Chan's recording plays (sounds.csv lianqi_heal for a heal,
    /// lianqi_buff for 易筋经's buff), or without it the made-in-game chime.
    /// </summary>
    private void PlayHealDone(Side side, bool buff)
    {
        var v = _healVoices[(int)side];
        v.Stop();
        _healHumming[(int)side] = false;
        if (!_feelOn) return;
        if (PlayOn(v, buff ? SoundSheet.LianqiBuff : SoundSheet.LianqiHeal)) return;
        v.Stream = _healDone;
        v.VolumeDb = -5f;
        v.PitchScale = 1f;
        v.Play();
    }

    /// <summary>Plays a recording of <paramref name="id"/> on <paramref name="voice"/> (its volume, start and pitch); false if there is none.</summary>
    private bool PlayOn(AudioStreamPlayer voice, string id)
    {
        var (row, stream) = PickRecorded(id);
        if (row == null || stream == null) return false;
        voice.Stream = stream;
        voice.VolumeDb = row.VolumeDb;
        voice.PitchScale = RandomPitch(row.PitchSemitones);
        voice.Play(row.StartMs / 1000f);
        return true;
    }

    /// <summary>The heal was broken before it landed: cut the hum (the success chime is left to ring).</summary>
    private void StopHealChannel(Side side)
    {
        if (!_healHumming[(int)side]) return;
        _healHumming[(int)side] = false;
        _healVoices[(int)side].Stop();
    }

    private static AudioStreamWav Wav(float[] samples) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = MixRate,
        Stereo = false,
        Data = Pcm16(samples),
    };

    /// <summary>1.5 s (the wind-up and channel): a low drone with a fifth above, a tone gliding up an octave, and a slow shimmer.</summary>
    private static float[] HealChannelSamples()
    {
        const float seconds = 1.5f;
        var buf = new float[(int)(seconds * MixRate)];
        float phase = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            float t = i / (float)MixRate;
            float k = t / seconds;
            float swell = Mathf.Min(1f, t / 0.25f) * (0.5f + 0.5f * k);
            float glide = 330f * Mathf.Pow(2f, k); // 330 Hz rising to 660 Hz
            phase += Mathf.Tau * glide / MixRate;
            float shimmer = 0.5f + 0.5f * Mathf.Sin(Mathf.Tau * 6f * t);
            buf[i] = swell * (0.5f * Sine(t, 165f) + 0.3f * Sine(t, 247.5f) + 0.35f * Mathf.Sin(phase) * shimmer);
        }
        return Normalise(buf, 0.55f);
    }

    /// <summary>0.9 s: a quick C-E-G-C chime, each note ringing on, like a small bell tree.</summary>
    private static float[] HealDoneSamples()
    {
        const float seconds = 0.9f;
        float[] notes = { 523.3f, 659.3f, 784f, 1046.5f };
        var buf = new float[(int)(seconds * MixRate)];
        for (int i = 0; i < buf.Length; i++)
        {
            float t = i / (float)MixRate;
            float v = 0;
            for (int n = 0; n < notes.Length; n++)
            {
                float start = n * 0.07f;
                if (t < start) continue;
                float u = t - start;
                v += (Sine(u, notes[n]) + 0.3f * Sine(u, notes[n] * 2.01f)) * Mathf.Exp(-u * 4f) * Mathf.Min(1f, u * 400f);
            }
            buf[i] = v;
        }
        return Normalise(buf, 0.7f);
    }

    /// <summary>Scale to <paramref name="level"/> peak, with a 3 ms fade out so nothing clicks.</summary>
    private static float[] Normalise(float[] buf, float level)
    {
        float peak = 0.0001f;
        foreach (var x in buf) peak = Mathf.Max(peak, Mathf.Abs(x));
        int fade = MixRate * 3 / 1000;
        for (int i = 0; i < buf.Length; i++)
            buf[i] = buf[i] / peak * level * Mathf.Min(1f, (buf.Length - 1 - i) / (float)fade);
        return buf;
    }

    private static float Remaining(float age, float length) => length <= 0 ? 0 : Mathf.Max(0, 1 - age / length);

    /// <summary>Where the strike meets: the defender's near side for a hit or a parry, between the two for a clash.</summary>
    private Vector3 StrikePoint(HitEvent hit)
    {
        var a = Floor(_duel[hit.Attacker].Position);
        var d = Floor(_duel[hit.Defender].Position);
        // Chan's walls: the dust flies off the fighter's back, where it meets the wall.
        if (hit.Wall) return d + (d - a).Normalized() * BodyRadius + new Vector3(0, StrikeHeight, 0);
        var at = hit.Clash is ClashOutcome.BothRecoil or ClashOutcome.TargetWins or ClashOutcome.PerfectClash or ClashOutcome.StrikerWins
            ? (a + d) / 2
            : d + (a - d).Normalized() * BodyRadius;
        return at + new Vector3(0, StrikeHeight, 0);
    }

    /// <summary>
    /// Where the camera sits and looks before shake and push: behind the player on the line from the dummy,
    /// eased so it swings round smoothly as you circle.
    /// </summary>
    private void FollowCamera(float delta)
    {
        if (RunRoaming)
        {
            RoamCamera(delta);
            return;
        }
        var me = Floor(_duel.One.Position);
        var them = Floor(_duel.Two.Position);
        var toward = them - me;
        if (toward.LengthSquared() < 0.0001f) toward = -_player.GlobalTransform.Basis.Z;
        toward.Y = 0;
        var forward = toward.Normalized();
        var right = new Vector3(-forward.Z, 0, forward.X);
        var spot = me - forward * CameraBack + right * CameraSide + Vector3.Up * CameraHeight;
        // Look at the dummy itself: you stand to the left of the picture, the dummy is in the middle.
        var look = them + Vector3.Up * CameraLookHeight;

        float k = _cameraPlaced ? 1 - Mathf.Exp(-CameraFollowPerSecond * delta) : 1;
        if (ShotSideOn) SideOn(me, them, right, out spot, out look);
        if (ShotFromAhead) FromAhead(me, ref spot, ref look);
        if (ShotRoundFoe is { } round) RoundFoe(round, me, them, out spot, out look);
        if (ShotLook is { } free) (spot, look) = free;
        if (TitleUp)
        {
            TitleCamera(me, them, out spot, out look);
            k = 1;
        }
        _cameraBase = _cameraBase.Lerp(spot, k);
        _cameraLook = _cameraLook.Lerp(look, k);
        _cameraPlaced = true;
    }

    private void SpawnSpark(Vector3 at, float sizeM, Color color)
    {
        var particles = new CpuParticles3D
        {
            Position = at,
            OneShot = true,
            Explosiveness = 1f,
            Amount = 14 + (int)(sizeM * 40),
            Lifetime = SparkSeconds,
            Direction = new Vector3(0, 1, 0),
            Spread = 180f,
            // Most sparks travel about sizeM before they fade.
            InitialVelocityMin = sizeM * 2.5f,
            InitialVelocityMax = sizeM * 7f,
            DampingMin = sizeM * 6f,
            DampingMax = sizeM * 10f,
            Gravity = new Vector3(0, -6f, 0),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.4f,
            Color = color,
            Mesh = new SphereMesh
            {
                Radius = 0.03f,
                Height = 0.06f,
                RadialSegments = 6,
                Rings = 3,
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                },
            },
        };
        AddChild(particles);
        particles.Emitting = true;

        float energy = 1.5f + sizeM * 4f;
        var light = new OmniLight3D { Position = at, LightColor = color, LightEnergy = energy, OmniRange = 1.5f + sizeM * 2f };
        AddChild(light);
        // Placeholders (Chan, Q10) until the ink marks are built: the frame check reports their colour apart, not as a failure.
        particles.AddToGroup(Brand.PlaceholderGroup);
        light.AddToGroup(Brand.PlaceholderGroup);
        _sparks.Add(new Spark { Node = particles, Light = light, Energy = energy });
    }

    /// <summary>Screen-time part of the kit: camera shake and push, spark flashes fading out.</summary>
    private void UpdateFeel(float delta)
    {
        EndParts();
        if (_camera == null) return;
        FollowCamera(delta);
        _camera.Position = _cameraBase;
        _camera.LookAt(_cameraLook, Vector3.Up);

        var offset = Vector3.Zero;
        if (_shakeLength > 0 && _shakeAge < _shakeLength)
        {
            _shakeAge += delta;
            float left = Remaining(_shakeAge, _shakeLength);
            float amp = _shakeCm / 100f * left * left;
            float t = _shakeAge;
            var b = _camera.Basis;
            offset += (b.X * (Mathf.Sin(t * 83f) + 0.5f * Mathf.Sin(t * 147f)) + b.Y * Mathf.Sin(t * 61f + 1.3f)) * amp;
        }

        _pushAge += delta;
        float push = _pushAge < PushInSeconds ? _pushAge / PushInSeconds
            : _pushAge < PushInSeconds + _pushHold ? 1f
            : Mathf.Max(0, 1 - (_pushAge - PushInSeconds - _pushHold) / PushOutSeconds);
        push = push * push * (3 - 2 * push); // ease in and out
        offset += _pushDir * (_pushCm / 100f * push);

        _camera.Position = _cameraBase + offset;

        // Leans hold while the fight is frozen in hit-stop, then spring back upright.
        if (!_clock.IsFrozen)
        {
            float keep = Mathf.Exp(-LeanRecoverPerSecond * delta);
            _lean[0] *= keep;
            _lean[1] *= keep;
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.Age += delta;
            s.Light.LightEnergy = s.Energy * Mathf.Max(0, 1 - s.Age / FlashSeconds);
            if (s.Age < SparkSeconds + 0.2f) continue;
            s.Node.QueueFree();
            s.Light.QueueFree();
            _sparks.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- sounds

    /// <summary>
    /// Placeholder sounds, made in code so the kit works before there are real recordings: a few
    /// sine partials and filtered noise per sound. Swap in real files later; feel.csv stays the same.
    /// </summary>
    private void BuildSounds()
    {
        foreach (FeelSound s in System.Enum.GetValues(typeof(FeelSound)))
        {
            if (s == FeelSound.None) continue;
            _sounds[s] = new AudioStreamWav
            {
                Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = MixRate,
                Stereo = false,
                Data = Pcm16(Synth(s)),
            };
        }
        for (int i = 0; i < Voices; i++)
        {
            var p = new AudioStreamPlayer { VolumeDb = SynthVolumeDb };
            AddChild(p);
            _voices.Add(p);
        }
        LoadRecorded();
    }

    private static float[] Synth(FeelSound sound)
    {
        float seconds = sound switch
        {
            FeelSound.Thud => 0.25f,
            FeelSound.Smack => 0.14f,
            FeelSound.Crack => 0.45f,
            FeelSound.Block => 0.1f,
            FeelSound.Ring => 0.75f,
            FeelSound.Clang => 0.55f,
            FeelSound.Gong => 1.6f,
            FeelSound.Whoosh => 0.35f,
            _ => 0.1f,
        };
        var buf = new float[(int)(seconds * MixRate)];
        uint seed = 0x9E3779B9u ^ (uint)sound;
        float low = 0, phase = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            float t = i / (float)MixRate;
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            float noise = (seed / (float)uint.MaxValue) * 2f - 1f;
            float v;
            switch (sound)
            {
                case FeelSound.Thud:
                {
                    float f = 45f + 85f * Mathf.Exp(-t * 25f); // 130 Hz falling to 45 Hz
                    phase += Mathf.Tau * f / MixRate;
                    low += 0.15f * (noise - low);
                    v = Mathf.Sin(phase) * Mathf.Exp(-t * 16f) + low * 2.5f * Mathf.Exp(-t * 60f);
                    break;
                }
                case FeelSound.Smack:
                    low += 0.45f * (noise - low);
                    v = low * Mathf.Exp(-t * 40f) + 0.5f * Sine(t, 210f) * Mathf.Exp(-t * 35f);
                    break;
                case FeelSound.Crack:
                {
                    float f = 40f + 70f * Mathf.Exp(-t * 15f);
                    phase += Mathf.Tau * f / MixRate;
                    v = noise * Mathf.Exp(-t * 30f) + 1.2f * Mathf.Sin(phase) * Mathf.Exp(-t * 7f)
                        + 0.25f * Sine(t, 1400f) * Mathf.Exp(-t * 25f);
                    break;
                }
                case FeelSound.Block:
                    low += 0.2f * (noise - low);
                    v = low * 2f * Mathf.Exp(-t * 70f) + 0.6f * Sine(t, 330f) * Mathf.Exp(-t * 45f);
                    break;
                case FeelSound.Ring:
                    v = Sine(t, 1320f) * Mathf.Exp(-t * 5f) + 0.6f * Sine(t, 1998f) * Mathf.Exp(-t * 7f)
                        + 0.4f * Sine(t, 2830f) * Mathf.Exp(-t * 10f) + noise * Mathf.Exp(-t * 250f);
                    break;
                case FeelSound.Clang:
                    v = 1.2f * noise * Mathf.Exp(-t * 45f) + Sine(t, 523f) * Mathf.Exp(-t * 6f)
                        + 0.7f * Sine(t, 807f) * Mathf.Exp(-t * 7f) + 0.5f * Sine(t, 1187f) * Mathf.Exp(-t * 9f)
                        + 0.35f * Sine(t, 1663f) * Mathf.Exp(-t * 12f);
                    break;
                case FeelSound.Gong:
                    low += 0.1f * (noise - low);
                    v = (Sine(t, 98f) + 0.7f * Sine(t, 147.5f) + 0.5f * Sine(t, 196.8f) + 0.3f * Sine(t, 262f))
                        * Mathf.Exp(-t * 2.2f) * Mathf.Min(1f, t * 200f) + low * 3f * Mathf.Exp(-t * 30f);
                    break;
                case FeelSound.Whoosh:
                {
                    // Band of noise swelling in and out, its pitch sweeping down: a light rush of air.
                    float cut = 0.05f + 0.25f * Mathf.Exp(-t * 6f);
                    low += cut * (noise - low);
                    float swell = Mathf.Sin(Mathf.Pi * Mathf.Min(1f, t / 0.35f));
                    v = low * swell;
                    break;
                }
                default:
                    v = 0;
                    break;
            }
            buf[i] = v;
        }

        // Normalise to the same peak, with a 3 ms fade out so nothing clicks.
        float peak = 0.0001f;
        foreach (var x in buf) peak = Mathf.Max(peak, Mathf.Abs(x));
        int fade = MixRate * 3 / 1000;
        for (int i = 0; i < buf.Length; i++)
        {
            float tail = Mathf.Min(1f, (buf.Length - 1 - i) / (float)fade);
            // The whoosh is a light sound: quieter than the strikes.
            buf[i] = buf[i] / peak * (sound == FeelSound.Whoosh ? 0.45f : 0.8f) * tail;
        }
        return buf;
    }

    private static float Sine(float t, float hz) => Mathf.Sin(Mathf.Tau * hz * t);

    private static byte[] Pcm16(float[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)Mathf.Clamp(samples[i] * 32767f, -32768f, 32767f);
            bytes[2 * i] = (byte)(v & 0xff);
            bytes[2 * i + 1] = (byte)((v >> 8) & 0xff);
        }
        return bytes;
    }
}
