"""Shaolin 36: trim, level and check the takes scripts/sfx_generate.py made, and build the page Chan picks from.

  D:\\Tools\\Blender\\blender.cmd -b --python scripts/sfx_finish.py

Reads sfx-takes/raw/<id>_<n>.mp3 (never changed), writes sfx-takes/<id>_<n>.wav: the silence at the start cut, cut to the
brief's length with a fade out, every take of one sound at the same loudness (its loudest 50 ms), never clipped. Then writes
sfx-takes/listen.html: double-click it. A sound with a file in sfx-takes/picked is decided and left out. Blender's audio library decodes the mp3s, so nothing else is needed.
"""
import glob
import html
import os
import sys
import wave
import zlib

import aud
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sfx_generate import ROOT, brief, idea  # noqa: E402

OUT = os.path.join(ROOT, "sfx-takes")
LOUDNESS = 10 ** (-14 / 20)   # the loudest 50 ms, RMS
CEILING = 10 ** (-1 / 20)     # the highest peak
SQUEEZE = 10 ** (8 / 20)      # how far a take's sharpest spikes may be pressed down to reach that loudness


def volume(name, group):
    """The volume it will start from in the game, in dB (the brief's table), so the page plays it as loud as it will be."""
    if name in ("ui_move", "door_near"):
        return -14
    if name in ("run_start", "chamber_cleared", "run_victory", "run_defeat") or name.startswith("chamber_card"):
        return -3
    return -9 if group.startswith(("Menus", "Gauges")) else -6


def press(x):
    """Presses only what is above half the ceiling smoothly under it, so one spike doesn't keep a whole take quiet."""
    knee, level = CEILING / 2, np.abs(x)
    over = knee + (CEILING - knee) * np.tanh((level - knee) / (CEILING - knee))
    return np.where(level > knee, np.sign(x) * over, x)


def loudest(x, rate):
    n = min(len(x), int(rate * 0.05))
    power = np.convolve((x ** 2).mean(1), np.ones(n) / n, "valid")
    return float(np.sqrt(power.max()))


def finish(path, seconds):
    """The trimmed take (samples x channels), its rate and what looks wrong with it."""
    sound = aud.Sound(path)
    rate, x = int(sound.specs[0]), np.array(sound.data(), dtype=np.float64)
    if x.ndim == 1:
        x = x[:, None]
    level, problems = np.abs(x).max(1), []
    if level.max() < 0.01:
        return x, rate, ["silent"]
    if (level >= 0.999).sum() > 20:
        problems.append("clipped by the generator")
    start = max(0, int(np.argmax(level > 0.03 * level.max())) - int(rate * 0.005))
    x = x[start:start + int(rate * seconds)]
    if len(x) < rate * seconds * 0.6:
        problems.append(f"only {len(x) / rate:.2f} s long")
    fade = max(1, int(len(x) * 0.3))
    x[-fade:] *= (np.cos(np.linspace(0, np.pi, fade)) * 0.5 + 0.5)[:, None]
    x[:int(rate * 0.002)] *= np.linspace(0, 1, int(rate * 0.002))[:, None]
    return x, rate, problems


def main():
    rows = []
    for name, group, when, seconds, prompt in brief()[0]:
        takes = [(p,) + finish(p, seconds) for p in sorted(glob.glob(os.path.join(OUT, "raw", name + "_[0-9]*.*")))]
        if not takes or glob.glob(os.path.join(OUT, "picked", name + ".*")):
            continue
        # One loudness for all its takes: the highest all of them reach with their spikes pressed at most SQUEEZE.
        good = [t for t in takes if "silent" not in t[3]]
        target = min([LOUDNESS] + [SQUEEZE * CEILING / np.abs(t[1]).max() * loudest(t[1], t[2]) for t in good])
        files = []
        for path, x, rate, problems in takes:
            if "silent" not in problems:
                clean, gain = x, target / loudest(x, rate)
                for _ in range(8):  # pressing the spikes takes a little loudness away: give it back
                    x = press(clean * gain)
                    gain *= min(1.5, target / loudest(x, rate))
            file = os.path.basename(path)[:-4] + ".wav"
            with wave.open(os.path.join(OUT, file), "wb") as w:
                w.setnchannels(x.shape[1])
                w.setsampwidth(2)
                w.setframerate(rate)
                w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
            print(f"TAKE {file}: {len(x) / rate:.2f} s, loudest 50 ms {20 * np.log10(loudest(x, rate) + 1e-9):.1f} dB, "
                  f"peak {20 * np.log10(np.abs(x).max() + 1e-9):.1f} dB{', PROBLEM: ' + ', '.join(problems) if problems else ''}")
            files.append((file, problems))
        rows.append((name, group, when, seconds, files, prompt))
    e, body, last = html.escape, [], None
    for name, group, when, seconds, files, prompt in rows:
        if group != last:
            body.append(f"<h2>{e(group)}</h2>")
            last = group
        gain = f"{10 ** (volume(name, group) / 20):.3f}"
        several = "//" in prompt
        buttons = "".join(
            f'<div class="take"><button onclick="play(\'{f}\',1,{gain})">▶ Take {i}</button><button class="again" onclick="play(\'{f}\',5,{gain})" '
            f'title="five times quickly, as in a menu">×5</button><label><input type="radio" name="{name}" value="{i}"> Pick</label>'
            f'{"<span>" + e(idea(prompt, i).split(",")[0]) + "</span>" if several else ""}'
            f'{"<small>" + e(", ".join(p)) + "</small>" if p else ""}</div>' for i, (f, p) in enumerate(files, 1))
        body.append(f'<section data-id="{name}" data-round="{zlib.crc32(prompt.encode())}"><h3>{name}</h3><p>{e(when)}. {seconds:g} s.</p><div class="takes">{buttons}'
                    f'<label class="take"><input type="radio" name="{name}" value="none"> None of these</label></div>'
                    f'<input class="note" placeholder="Note: what should change?"></section>')
    page = PAGE.replace("BODY", "\n".join(body))
    with open(os.path.join(OUT, "listen.html"), "w", encoding="utf-8") as f:
        f.write(page)
    print(f"PAGE {os.path.join(OUT, 'listen.html')} ({len(rows)} sounds)")


PAGE = """<!DOCTYPE html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Shaolin 36: pick the sounds</title>
<style>
body{background:#fcefd6;color:#14110f;font:17px/1.5 Georgia,serif;max-width:820px;margin:0 auto;padding:28px 20px 120px}
h1{margin:0}h2{border-bottom:3px solid;margin:36px 0 8px}h3{margin:0;font:700 18px Consolas,monospace}
section{padding:16px 0;border-bottom:1px solid #a59a86}section p{margin:2px 0 10px}
.takes{display:flex;flex-wrap:wrap;gap:10px 22px}.takes:has(span){flex-direction:column}.take{display:flex;align-items:center;gap:8px}
button{font:inherit;background:#14110f;color:#fcefd6;border:2px solid #14110f;padding:7px 14px;cursor:pointer}
button.again{background:none;color:inherit}button:focus-visible,input:focus-visible{outline:3px solid #b3261e;outline-offset:2px}
small{color:#b3261e}.note{width:100%;box-sizing:border-box;margin-top:10px;font:inherit;padding:6px 8px;background:#fff8e8;border:1px solid #a59a86;color:inherit}
footer{position:fixed;left:0;right:0;bottom:0;background:#14110f;color:#fcefd6;padding:12px 20px;display:flex;gap:16px;align-items:center;justify-content:center}
footer button{background:#fcefd6;color:#14110f}
</style><h1>Pick the sounds</h1><p>Play each take, pick the best and write a note if none fits. Each plays as loud as it will be in the game. When you're done, copy your picks and paste them in the chat.</p>
BODY
<footer><button onclick="copy()">Copy my picks</button><span id="said">Your picks stay here if you close the page.</span></footer>
<script>
let playing=[];
function play(file,times,gain){playing.forEach(p=>{clearTimeout(p.t);p.a.pause()});playing=[];
 for(let i=0;i<times;i++){const a=new Audio(file);a.volume=gain;playing.push({a,t:setTimeout(()=>a.play(),i*160)})}}
const key='shaolin36-sfx',saved=JSON.parse(localStorage.getItem(key)||'{}'),all=[...document.querySelectorAll('section')];
const read=s=>({pick:(s.querySelector('input:checked')||{}).value||'',note:s.querySelector('.note').value.trim()});
all.forEach(s=>{const v=saved[s.dataset.id+s.dataset.round];if(!v)return;s.querySelector('.note').value=v.note;const r=s.querySelector(`input[value="${v.pick}"]`);if(r)r.checked=true});
document.addEventListener('input',()=>{all.forEach(s=>saved[s.dataset.id+s.dataset.round]=read(s));localStorage.setItem(key,JSON.stringify(saved))});
function copy(){const text=all.map(s=>{const v=read(s);return s.dataset.id+': '+(v.pick||'not picked')+(v.note?' ('+v.note+')':'')}).join('\\n');
 const done=()=>document.getElementById('said').textContent='Copied. Paste it in the chat.';
 const t=document.createElement('textarea');t.value=text;document.body.append(t);t.select();document.execCommand('copy');t.remove();done()}
</script></html>"""

main()
