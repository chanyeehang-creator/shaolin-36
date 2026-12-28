"""Shaolin 36: put a hall's reverb or echoes on a take Chan likes, as new takes to compare (nothing is generated or paid for).

  D:\\Tools\\Blender\\blender.cmd -b --python scripts/sfx_echo.py -- sfx-takes/raw/rejected/ui_confirm_round2_1.mp3 ui_confirm 4

Writes sfx-takes/raw/<id>_<n>.wav, _<n+1> and _<n+2>: a stone hall, a big temple hall, and clear echoes dying away in a hall.
Then run sfx_finish.py. The noise is seeded: the same take always gives the same files.
"""
import os
import sys
import wave

import aud
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def hall(rate, seconds, wet, early):
    """A room's answer to one click: the sound itself, then smooth noise dying by 60 dB over `seconds`, duller as it goes."""
    rng, n = np.random.default_rng(36), int(rate * seconds)
    out, t = np.zeros((n, 2)), np.arange(n) / rate
    for side in range(2):
        bright = rng.standard_normal(n)
        dull = np.convolve(bright, np.hanning(24) / np.hanning(24).sum(), "same") * 3
        mix = np.exp(-t / (seconds * 0.12))
        tail = (bright * mix * 0.5 + dull * (1 - mix)) * 10 ** (-3 * t / seconds)
        tail[:int(rate * early)] = 0
        out[:, side] = tail / np.sqrt((tail ** 2).sum()) * wet
    out[0] += 1
    return out


def through(x, answer):
    n = len(x) + len(answer)
    return np.stack([np.fft.irfft(np.fft.rfft(x[:, s], n) * np.fft.rfft(answer[:, s], n), n) for s in range(2)], 1)


def main():
    source, name, first = sys.argv[sys.argv.index("--") + 1:][:3]
    sound = aud.Sound(source)
    rate, x = int(sound.specs[0]), np.array(sound.data(), dtype=np.float64)
    x = np.repeat(x.reshape(len(x), -1)[:, :1], 2, 1) if x.ndim == 1 or x.shape[1] == 1 else x[:, :2]
    fade = int(rate * 0.12)     # the generator's own cut-off end, so the tail carries on instead
    x[-fade:] *= np.linspace(1, 0, fade)[:, None]
    echoes = np.zeros((int(rate * 0.8), 2))
    echoes[0] = 1
    for i, (gap, loud) in enumerate(((0.17, 0.5), (0.34, 0.3), (0.51, 0.18), (0.68, 0.1))):
        echoes[int(rate * gap)] = (loud, loud * 0.6) if i % 2 else (loud * 0.6, loud)
    versions = [through(x, hall(rate, 1.6, 0.55, 0.012)), through(x, hall(rate, 3.0, 0.9, 0.025)),
                through(through(x, echoes), hall(rate, 1.8, 0.4, 0.015))]
    for i, y in enumerate(versions):
        y = y / np.abs(y).max() * 0.9
        path = os.path.join(ROOT, "sfx-takes", "raw", f"{name}_{int(first) + i}.wav")
        with wave.open(path, "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(rate)
            w.writeframes((y * 32767).astype("<i2").tobytes())
        print("ECHO", path)


main()
