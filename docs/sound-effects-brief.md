# Sound effects brief

Chan, 2026-12-24. Written against GitHub `main` at `92a6a6a`. If your local code differs, trust the code and tell Chan.

**The job:** generate the 28 sounds below with a sound-effects API, let Chan pick a take of each, then put the picks in the game.

**Why these:** strikes, blocks, clashes, footsteps, 炼气 and music already have files in `game/data/sounds.csv`. Menus, doors, cards, rewards and gauges are silent. This list fills only the silent parts.

## Rules

1. Do not generate, replace or retune any combat sound. Chan makes those himself. The list at the end is for his information.
2. Generate three takes of each sound. Chan chooses by ear. Nothing goes into the game before he picks.
3. Read the API key from an environment variable. Never write it into the code, a log, a commit or a chat message.
4. Before spending anything, tell Chan which API and model you will use, what the whole batch will cost, and what its licence says about selling a game on Steam. Then wait for his yes.

## How it should sound

A Shaolin temple and a Chinese opera pit: wood, bronze, paper, skin drum. Real instruments, recorded close, in a small stone hall.

- **Loudness follows frequency.** Moving through a menu happens hundreds of times a run, so it is the shortest and driest sound here. Long bronze tails are kept for things that happen once a chamber.
- **One family per job.** Wood for menus, paper for scrolls and pages, a seal stamp for anything made permanent, bronze for the big moments.
- **No melody.** Music plays under all of these. A tune or a clear chord will clash with it.
- **Nothing electronic.** No beeps, synths, sci-fi, magic sparkles or film trailer booms.
- **No voices.**

Add this line to the end of every prompt:

```
Single isolated sound effect, authentic traditional Chinese instrument or real object, close dry recording in a small stone hall, clean start, natural decay. No music, no melody, no voice, no synth, no electronic sound, no background noise.
```

## Chan's picks

2026-12-25, first round: `technique_bound` take 1. `ui_move`: none, "too strong for just focus movement, needs lighter and smoother". `chamber_card`: none, "would feel too repetitive, need something lighter, like chinese scroll roll open". Their rows below have new prompts; ideas split by `//` go one to a take.

2026-12-25, second round: `ui_move` take 2 (felt tap on bamboo), `chamber_card` take 2 (hanging silk scroll). The other menu sounds were rewritten to match: light, smooth, three ideas each. `choice_open` must not be a scroll too.

2026-12-25, third round: `ui_back` take 2, `ui_open` take 2, `ui_page` take 1, `ui_pause` take 3, `ui_resume` take 3. `ui_confirm`: none, "need a sound with more positive feedback and more satisfying effect". `ui_blocked`: none, "does not feel 'blocked' enough, need a stronger sound with more rejection or obstacle-like sounds". Both have new prompts below.

2026-12-25, fourth round: `ui_blocked` take 1 (door bar). `ui_confirm`: none, "Take 1 is closed, i think can add stronger reverb or echoes so the sounds spread further and last longer". Three new ones and that take with reverb (`scripts/sfx_echo.py`).

## The sounds

Length is the finished length in seconds. If the API cannot go that short, generate its shortest and trim.

### Menus (8)

| id | Plays when | Length | Prompt |
| --- | --- | --- | --- |
| `ui_move` | The focus moves to another row or button | 0.2 | One tiny soft brush of a fingertip across thick rice paper, airy and smooth, barely audible, no knock, no click. // One very light soft tap of a felt-tipped stick on a small thin bamboo tube, gentle rounded start, tiny and warm, no sharp click. // One small gentle flick of a silk sleeve, a soft short airy swish, smooth and quiet, no snap. |
| `ui_confirm` | A choice is accepted | 1.6 | One crisp woodblock tap and one bright bronze chime ringing upward, long spacious reverb spreading far through the hall, rewarding and positive. // One woodblock tap and two small bronze chimes rising one after the other, soft echoes repeating and fading away, long reverb, positive and satisfying. // One light woodblock tap blooming into a wide shimmering bronze bell ring, long smooth reverb tail, warm, bright and rewarding. // Last round's take 1 in a stone hall // Last round's take 1 in a big temple hall // Last round's take 1 with clear echoes |
| `ui_back` | Back, or "no" on the confirm step | 0.25 | One soft low tap of a felt-tipped stick on a wide bamboo tube, gentle rounded start, damped. // One soft hollow tap on a wooden fish (muyu), low, quiet and muffled by the hand. // One small silk sleeve drawn softly back, a short smooth falling swish. |
| `ui_open` | The confirm step appears | 0.3 | One small paper folding fan opened softly, a light quick papery flutter. // Two thin bamboo strips touched together once, light and gentle, tiny and dry. // One sheet of thick rice paper lifted lightly off a wooden desk, soft and smooth. |
| `ui_blocked` | A taken button or an option you cannot use | 0.45 | One heavy wooden door bar jolting hard against its iron bracket and stopping dead, a blunt solid clunk with a short rattle, locked, refused. // Two fast hard low knocks on a thick solid wooden door, blunt, dead and stern, the second lower, no ring. // One thick wooden staff blocked hard by another staff, a low blunt clack stopped dead, with a short rough wooden scrape. |
| `ui_page` | The techniques list opens in the pause menu, or the shown technique changes | 0.35 | One quick light turn of a thick old rice-paper book page, soft and smooth. // One thin sheet of rice paper slid lightly over another. // One single bamboo slip turned over lightly on a cloth. |
| `ui_pause` | The pause menu opens | 1.8 | One gentle soft strike on a small bronze temple singing bowl with a padded stick, calm, warm and quiet, ringing out smoothly. // One tiny clear hand bell (yinqing) touched very softly once, thin and pure, fading slowly. // One soft low bamboo tube tap followed by a faint warm bronze hum fading away. |
| `ui_resume` | The pause menu closes | 0.4 | One gentle soft touch on a small bronze temple singing bowl with a padded stick, choked by the hand almost at once. // One tiny clear hand bell (yinqing) touched very softly once and stopped by the fingers at once. // One soft light bamboo tube tap, a little high, with a very short warm bronze hum. |

### Starting a run (1)

| id | Plays when | Length | Prompt |
| --- | --- | --- | --- |
| `run_start` | New Run is chosen on the title | 4.0 | One deep solemn strike of a huge bronze Buddhist temple bell with a wooden log, long low hum fading slowly. |

### Rewards (6)

| id | Plays when | Length | Prompt |
| --- | --- | --- | --- |
| `choice_open` | A "choose one" screen opens (see "Overlaps") | 0.8 | An old paper scroll unrolled quickly on a wooden table, dry paper rustle ending in a small wooden tap of the roller. |
| `technique_learnt` | A new technique is taken and the bagua screen opens | 1.2 | One low beat on a Chinese opera hall drum (tanggu) with a light brush of small cymbals just after it. |
| `technique_bound` | The technique is put on a button | 0.9 | A heavy stone seal stamped firmly onto paper on a wooden desk, followed at once by one tiny clear hand bell (yinqing). |
| `level_up` | A technique's level-up is taken | 1.2 | One long firm calligraphy brush stroke on rough paper, ending on one small bright bronze chime. |
| `stats_up` | Max HP, stamina or Qi goes up | 1.0 | Three quick rising taps on wooden temple blocks, each higher than the last, ending on a soft low drum. |
| `knack_gained` | A 窍门 is taken | 1.8 | One small clear hand bell (yinqing) struck once in deep silence, thin and pure, like a sudden realisation. |

### Chambers (9)

| id | Plays when | Length | Prompt |
| --- | --- | --- | --- |
| `door_unlock` | You start walking about in a cleared chamber and its exits unlock | 0.9 | A heavy wooden door bar lifted out of its iron brackets and set down. |
| `door_near` | The □ prompt appears at a door | 0.25 | One soft low creak of old wood under light pressure, very short. |
| `door_open` | You go through a door | 1.6 | A heavy old wooden temple door pushed open, slow deep creak of its wooden hinge. |
| `chamber_card` | The chamber card appears | 1.4 | An old paper scroll rolled open smoothly on a table, light dry papery rustle, gentle and quick, no knock at the end. // A hanging silk scroll painting let down and unrolling open, soft smooth silk and paper glide, ending in one faint light tap of its wooden roller. // A bamboo slip scroll rolled open quickly, many thin bamboo strips rippling lightly and softly one after another. |
| `chamber_card_boss` | The same, for the mini boss and the boss | 3.2 | Two slow heavy beats on a big war drum, then one huge dark Chinese gong with a long threatening swell. |
| `fight_start` | The card closes and the fight begins | 0.7 | Three very fast accelerating clacks of Chinese opera wooden clappers (bangzi), ending sharply. |
| `chamber_cleared` | You win a chamber and its reward screen opens | 2.0 | A short Peking opera percussion flourish of drum, small gong and cymbals, a quick roll ending on one firm unison hit. |
| `run_victory` | The boss is beaten and the victory screen opens | 5.0 | A triumphant Chinese opera percussion finale of big drum, gongs and cymbals building fast to one grand unison crash, then a long bronze tail. |
| `run_defeat` | The defeat screen opens | 4.0 | One large Chinese opera gong (daluo) struck once, its pitch falling, long lonely decay into silence. |

### Gauges, during a fight (4)

These must sit under the combat sounds and never sound like a hit.

| id | Plays when | Length | Prompt |
| --- | --- | --- | --- |
| `qi_filled` | One of your Qi beads becomes full | 0.4 | One polished jade bead dropped lightly onto another, tiny clear click with a short glassy ring. |
| `hp_low` | Your HP falls to 30% or less. Once each time it crosses the line, no loop | 1.0 | Two soft muffled low drum beats like a slow heartbeat. |
| `stamina_out` | Your stamina runs out and you are exhausted | 0.6 | A slack drum skin hit softly, dull and airless, pitch sagging downward. |
| `technique_sealed` | One of your techniques is sealed by 点穴 | 0.5 | A paper talisman slapped flat onto wood, with one short dead metal tick. |

The 30% for `hp_low` is a suggestion. If the game already has a low-HP line, use that.

## No new file needed

- The flashing on/off row in the pause menu: `ui_confirm`.
- Moving between the bagua's buttons: `ui_move`, pitched about 3 semitones lower.
- Choosing to abandon a run: `ui_confirm`, then the title's music.

## Overlaps

Only one sound from this file plays for one press or one screen change.

- Winning: the finisher rings out first. `chamber_cleared` plays when the reward screen opens and takes the place of `choice_open` there.
- Taking a reward: its own sound (`technique_learnt`, `level_up`, `stats_up`, `knack_gained`) takes the place of `ui_confirm`.
- 秘卷之房 opens one list after another. Use `choice_open` for each list, and `level_up` only when the level-up is really taken.
- `door_unlock` waits until the sound of the reward or the bound technique has mostly finished.
- In the pause menu's techniques list, `ui_page` takes the place of `ui_move`.
- Reopening a screen, and a screen that only redraws, stay silent.

## Generating

1. Write a script (`scripts/sfx_generate.py`) that reads the ids, lengths and prompts from this file.
2. Save the takes outside the game's folders, as `sfx-takes/<id>_1`, `_2`, `_3`, and keep that folder out of git. Skip takes that already exist, so a rerun costs nothing.
3. Ask for WAV where the API offers it. Follow the prompt fairly strictly: if there is a 0 to 1 setting for this, start at 0.6.
4. Check every take by script: right length, not silent, not clipped. Trim the silence at the start and the tail at the end, with a short fade out. Bring the takes of one sound to the same loudness, so Chan compares the sound and not the volume.
5. Make one local web page that lists every sound with its moment and a play button for each take, plus a box for a note. Chan opens it, listens and picks.
6. For a sound where no take works, change the prompt from Chan's note and generate three more. Do not regenerate the rest.

If the API is ElevenLabs, read its current sound effects page first. On 2026-12-24 it listed a longest length of 30 seconds, a price of 40 credits a second when a length is given, and `eleven_text_to_sound_v2` as due to be removed on 2027-03-01, so choose the newer model if it does the job.

## Putting the picks in the game

1. Copy each pick to `game/audio/sfx/<id>`, in a format the game already loads.
2. Add a row per sound to `game/data/sounds.csv`, following the notes at the top of that sheet. Measure `start` with `scripts/sound_scan.py`; `lead` is 0.
3. The sheet's check refuses ids it does not know: add the new ids to `SoundSheet.Named`.
4. `pitch`: 1 for `ui_move`, `ui_back`, `ui_page` and `qi_filled`, so they do not tire the ear. 0 for the rest.
5. `volume`, to start from, once every file has the same loudness. Chan tunes it later in the sheet:

| Group | dB |
| --- | --- |
| `ui_move`, `door_near` | -14 |
| Other menu sounds, gauges | -9 |
| Rewards, doors, `fight_start` | -6 |
| Cards, `run_start`, `chamber_cleared`, `run_victory`, `run_defeat` | -3 |

6. These play while the fight is paused and are not touched by hit-stop or slow motion. They follow the screen and the gauges, not the fight's clock.
7. Follow F3 (the feel kit switch) only for the four gauge sounds. Menus keep their sounds.
8. No change to rules or frame data. Run `scripts/test.sh`.

## Steps

Stop after each one and wait for Chan.

| Step | Work | Chan gets |
| --- | --- | --- |
| S0 | No code, no spending. Name the API and model, the cost, the licence, and anything here that does not match the code | The answers |
| S1 | The script, and three sounds only: `ui_move`, `technique_bound`, `chamber_card` | The listening page, to judge the style |
| S2 | The other 25 sounds | The full listening page |
| S3 | The picks in the game | A run to play, from the title to the first cleared chamber |

## For Chan: combat sounds still missing or borrowed

Not part of this job. From `feel.csv`:

| Event | Now plays |
| --- | --- |
| `land` (a body hits the floor) | A placeholder made in code (thud) |
| `energy_cancel` (two Qi attacks cancel out) | A placeholder made in code (gong) |
| `throw`, `wall` | The heavy hit |
| `grab_break` | The block |
| `just_dodge` | A placeholder made in code (whoosh) |
