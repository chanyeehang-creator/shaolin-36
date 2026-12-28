"""Shaolin 36: make takes of the sounds in docs/sound-effects-brief.md with ElevenLabs, for Chan to pick from.

  python scripts/sfx_generate.py ui_move technique_bound chamber_card     three takes of each
  python scripts/sfx_generate.py ui_move --takes 1                        just one
  python scripts/sfx_generate.py --cost                                   what every sound still missing would cost (spends nothing)

Ids, lengths and prompts come from the brief's tables. Takes land in sfx-takes/raw/<id>_<n>.mp3 (not in git); one that exists is
never made again (a rejected one is moved to sfx-takes/raw/rejected). Then run scripts/sfx_finish.py (see there) to trim and level them and build the listening page.
The key is read from the environment variable ELEVENLABS_API_KEY and is never printed or saved.
"""
import json
import os
import re
import sys
import urllib.error
import urllib.request
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BRIEF = os.path.join(ROOT, "docs", "sound-effects-brief.md")
RAW = os.path.join(ROOT, "sfx-takes", "raw")
MODEL = "eleven_text_to_sound_v3"
SHORTEST = 0.5          # the API's shortest; shorter sounds are trimmed afterwards
CREDITS_PER_SECOND = 40
INFLUENCE = 0.6


def brief(path=BRIEF):
    """[(id, group, plays when, length in seconds, prompt)] in the brief's order, and the line added to every prompt."""
    sounds, group = [], ""
    text = open(path, encoding="utf-8-sig").read()
    for line in text.splitlines():
        if line.startswith("### "):
            group = re.sub(r"\s*\(\d+\)", "", line[4:]).strip()
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) == 4 and re.fullmatch(r"`\w+`", cells[0]) and re.fullmatch(r"[\d.]+", cells[2]):
            sounds.append((cells[0].strip("`"), group, cells[1], float(cells[2]), cells[3]))
    ending = re.search(r"end of every prompt:\s*```\s*(.+?)\s*```", text, re.S).group(1)
    return sounds, ending


def idea(prompt, take):
    """The prompt of one take: a row may hold several ideas split by //, one to a take in turn."""
    ideas = [p.strip() for p in prompt.split("//")]
    return ideas[(take - 1) % len(ideas)]


def wording(prompt, ending):
    """The whole prompt. The brief asks for dry sounds; one that asks for reverb itself gets a big hall instead."""
    if "reverb" in prompt:
        ending = ending.replace("close dry recording in a small stone hall", "recorded in a huge empty stone temple hall")
    return f"{prompt} {ending}"


def make(job):
    name, seconds, prompt, key = job
    body = json.dumps({"text": prompt, "duration_seconds": seconds, "prompt_influence": INFLUENCE, "model_id": MODEL}).encode()
    request = urllib.request.Request("https://api.elevenlabs.io/v1/sound-generation?output_format=mp3_44100_128", data=body,
                                     headers={"xi-api-key": key, "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=90) as reply:
            data, cost = reply.read(), reply.headers.get("character-cost")
    except urllib.error.HTTPError as e:
        return name, None, f"HTTP {e.code}: {e.read().decode(errors='replace')[:300]}"
    except OSError as e:
        return name, None, str(e)
    with open(os.path.join(RAW, name + ".mp3"), "wb") as f:
        f.write(data)
    return name, cost, f"{len(data)} bytes"


def main():
    args = sys.argv[1:]
    takes = 3
    if "--takes" in args:
        at = args.index("--takes")
        takes = int(args[at + 1])
        del args[at:at + 2]
    only_cost = "--cost" in args
    ids = [a for a in args if not a.startswith("--")]
    sounds, ending = brief()
    unknown = set(ids) - {s[0] for s in sounds}
    if unknown or not (ids or only_cost):
        sys.exit(f"not in the brief: {', '.join(sorted(unknown))}" if unknown else __doc__)
    os.makedirs(RAW, exist_ok=True)
    key = os.environ.get("ELEVENLABS_API_KEY", "")
    jobs = [(f"{i}_{n}", max(SHORTEST, length), wording(idea(prompt, n), ending), key)
            for i, _, _, length, prompt in sounds if not ids or i in ids
            for n in range(1, takes + 1) if not os.path.exists(os.path.join(RAW, f"{i}_{n}.mp3"))]
    print(f"{len(jobs)} take(s) to make, about {round(sum(j[1] for j in jobs) * CREDITS_PER_SECOND)} credits")
    if only_cost or not jobs:
        return
    if not key:
        sys.exit("ELEVENLABS_API_KEY is not set")
    failed = 0
    with ThreadPoolExecutor(2) as pool:
        for name, cost, note in pool.map(make, jobs):
            failed += cost is None and not note.endswith("bytes")
            print(f"{name}: cost {cost}, {note}")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
