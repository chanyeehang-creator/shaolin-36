"""Shaolin 36: measure sound files for game/data/sounds.csv (where the sound starts, where it peaks, how loud it is).

  D:\\Tools\\Blender\\blender.cmd -b --python scripts/sound_scan.py -- game/audio/sfx/*.mp3

Blender's own audio library (aud) decodes mp3, ogg and wav, so nothing else is needed. For each file:
- start: the first moment it gets above 3% of its loudest sample, less 5 ms: the silence before it is skipped (a hit sound
  with 0.36 s of silence before the impact would land a third of a second late);
- peak: the middle of its loudest 10 ms (a whoosh is timed so this lands on the strike: lead = peak - start);
- its length, peak level and average (RMS) level in dBFS, for setting volumes.

  ... -- game/audio/sfx/jog.mp3 --steps     also lists each footfall (or other impact): its onset in ms (where it rises within
                                           10 dB of its peak: a footstep loop's steps column in sounds.csv), its peak and level.
"""
import glob
import os
import sys

import aud
import numpy as np


def scan(path):
    sound = aud.Sound(path)
    rate = sound.specs[0]
    data = sound.data()
    mono = data.mean(1) if data.ndim > 1 else data
    loud = float(np.abs(mono).max()) or 1e-9
    first = int(np.argmax(np.abs(mono) > 0.03 * loud))
    start = max(0.0, first / rate - 0.005)
    window = int(rate * 0.01)
    energy = np.array([float((mono[i:i + window] ** 2).mean()) for i in range(0, max(1, len(mono) - window), window)])
    peak = (int(energy.argmax()) + 0.5) * 0.01
    rms = float(np.sqrt((mono ** 2).mean()))
    return {"file": os.path.basename(path), "length_s": len(mono) / rate, "start_ms": round(start * 1000),
            "peak_ms": round(peak * 1000), "peak_dbfs": 20 * np.log10(loud), "rms_dbfs": 20 * np.log10(rms + 1e-12)}


def impacts(path):
    """Each loud moment (a footfall): the loudest 5 ms within 100 ms either way, above -22 dB of the loudest; (onset, peak, dB)."""
    sound = aud.Sound(path)
    rate = sound.specs[0]
    data = sound.data()
    mono = data.mean(1) if data.ndim > 1 else data
    w = int(rate * 0.005)
    env = np.array([float(np.sqrt((mono[i:i + w] ** 2).mean())) for i in range(0, max(1, len(mono) - w), w)])
    db = 20 * np.log10(env + 1e-9)
    db -= db.max()
    out = []
    for i in range(len(db)):
        lo, hi = max(0, i - 20), min(len(db), i + 21)
        if db[i] > -22 and db[i] == db[lo:hi].max():
            o = i
            while o > max(0, i - 16) and db[o - 1] > db[i] - 10:
                o -= 1
            out.append((o * 5, i * 5, float(db[i])))
    return out


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    steps = "--steps" in argv
    argv = [a for a in argv if a != "--steps"]
    paths = [p for a in argv for p in sorted(glob.glob(a))]
    if not paths:
        raise SystemExit(__doc__)
    print(f"{'file':28s} {'length':>7s} {'start':>6s} {'peak':>6s} {'lead':>6s} {'peak dB':>8s} {'rms dB':>7s}")
    for p in paths:
        r = scan(p)
        print(f"{r['file']:28s} {r['length_s']:6.2f}s {r['start_ms']:5d}ms {r['peak_ms']:5d}ms {r['peak_ms'] - r['start_ms']:5d}ms "
              f"{r['peak_dbfs']:8.1f} {r['rms_dbfs']:7.1f}")
        if steps:
            hits = impacts(p)
            for onset, peak, level in hits:
                print(f"    impact: onset {onset:5d} ms, peak {peak:5d} ms, {level:6.1f} dB below the loudest")
            print("    steps: " + ";".join(str(h[0]) for h in hits))


main()
