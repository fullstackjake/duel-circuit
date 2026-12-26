# Audio S3, the listening pilot: build plan (2026-12-26)

> **What it is:** the build plan for stage S3 of [the audio redo spec](AUDIO-REDO-SPEC-2026-12-25.md) (sections 8.5,
> 8.7, 8.9, row S3 of 9.1). The owner gets blind, level-matched WAV files that compare **A** (today's sound), **B1**
> (one new short score with polished synth voices) and **C** (tracks the owner generates outside the game). Written by
> a Game Audio Engineer agent (Opus) from the code at `audio-pilot` (`6674b5c`). **Design only: no code, nothing
> heard.** Nobody on the build side can hear; every musical claim here is a design, checked only by numbers.
>
> **Three parts on files that don't overlap** (section 8): (a) engine voices and the two scores, (b) the harness render
> tool, meter, blind pack and C checks, (c) the two sync scripts. (d), docs only, is the rights note and the C request
> sheets the spec also puts in S3.
>
> **Standing rules carried in:** generated (C) audio is for the private pilot only: never committed, never under the
> repository folder (not even `build/`), never in a build. No card pictures. No real people's names. CPUs and game rules
> untouched. `--audio-check`'s baseline (`src/Ygo.Harness/fixtures/audio-baseline.txt`) does not change in S3. Today's
> 19 themes, 49 effects, the menu loop and the rain bed render sample-identical before and after (section 3.3).

**Read with:** spec 4.1-4.2 (motifs, "warm wood, neon edge"), 5 (duel music behaviour), 7.1 (loudness), 8.5 (the
pilot), 8.7, 8.9; [the brief](AUDIO-THEMES-BRIEF-2026-12-25.md) 5.1 (Home) and 5.4 (the Table);
[the audit](AUDIO-AUDIT-2026-12-25.md) 1.1, 5.

**Facts checked on this machine (2026-12-26):**

| Fact | Found |
|---|---|
| ffmpeg | `/opt/homebrew/bin/ffmpeg`, version 9.0.2, with the `ebur128`, `loudnorm` and `astats` filters |
| sox | not installed |
| rsync | `/usr/bin/rsync` is **openrsync** (protocol 29). Has `-r -t -u -b --backup-dir --ignore-existing --exclude --itemize-changes -n`. Not GNU rsync |
| pwsh | not installed: `audio-sync.ps1` can't be run on this Mac |
| shasum | `/usr/bin/shasum` |
| .NET SDK | 7.0.201 |
| Audition folder | `~/Games/audio-audition/` does not exist yet. The main checkout `YgoCampaign` and this worktree `YgoCampaign-audio` both sit in `~/Games/`, so the folder is beside either |
| Today's render is deterministic | two runs of a hash over every theme, effect, `menu` and the rain bed gave the same digest (appendix A has the hashes) |

---

## 1. What the owner gets

### 1.1 The files

All listening files are 44.1 kHz, 16-bit, stereo PCM WAV (A's mono render duplicated to both channels), fresh headers
with no metadata chunks, 0.5 s of silence first, a 3 s fade at the end, every file of a piece the same length and the
same timestamp. So nothing but the sound tells them apart.

| # | Piece | Length | A (today) | B1 (new score, polished voices) | C (owner, later) |
|---|---|---|---|---|---|
| 1 | **Home, Morning** | 100 s | `menu` (22.9 s loop) looped to 100 s | `home.morning`: 2-bar intro, then the 24-bar loop (62.6 s), then the loop again from its top to 100 s (the seam is crossed once, at 68.3 s) | `masters/pilot-c/home-morning.wav`, looped only if its seam passes (6), else played once and padded with silence |
| 2 | **The Table's hook** | 100 s | `duel` theme: bed + drums, then + lead from 40 s (the ace) | `table`: 4-bar intro (versus), A 16 bars bed + drums, lead (the ace) entering at the first phrase start after 40 s, then B; the loop seam (77.6 s) crossed once | `masters/pilot-c/table.wav` as given (a full mix can't react) |
| 3 | **The sequence** | 175 s | today's behaviour (section 5.4, A column) | B1 throughout | **CB1:** C's Home with B1's duel (a mixed set). **C:** C throughout, only if `table.wav` exists |

Sets per session: pieces 1 and 2 have 2 or 3 files each (A, B1, C if present), piece 3 has 2-4 (A, B1, CB1, C).
About 21-24 minutes of listening per session, matching spec 8.5's 20-30.

**Not in the sessions (heard after session 2, not scored):**

| File | What | Length |
|---|---|---|
| `extras/colours.wav` | the colour appendix: Home's bars 1-2 on accordion, harmonica and harpsichord, each over the Keys left hand, 1 s apart | about 18 s |
| `extras/sketch-h1.wav`, `sketch-h2.wav` | Home's two sketches, 16 bars each (8.9) | 41.7 s each |
| `extras/sketch-t1.wav`, `sketch-t2.wav` | the Table's two sketches, 16 bars each | 34.3 s each |
| `check/` | the first-five-minutes files (section 9.3): channel test, -23 LUFS pink noise, a clean loop and a clicking loop | 60 s in all |

Why the sketches wait: hearing a B1 sketch before the sessions tells the owner B1's tune, and the codes stop hiding
anything. The sessions use the recommended sketches (H1, T1), written out in full below. If the owner later prefers
H2 or T2, the B1 builder writes that one out in full (about half a day) and only those pieces are re-listened.

### 1.2 Where everything goes

Every file the owner listens to contains, or sits beside, C. C may never be under the repository. So **the coded
listening set (A, B1 and C together) lives in the audition folder**, and `build/audio-pilot/` gets everything that
holds no C. This differs from spec 8.5's wording ("B files, codes and the sheet go in `build/audio-pilot/`"): playing
B1 from `build/` and C from the audition folder would tell the owner which is which by the folder. Owner decision 10.2.

```
~/Games/audio-audition/        (outside every repository; synced by tools/audio-sync.*)
  masters/pilot-c/home-morning.wav  .txt         C originals + a sidecar: tool, date, request sheet, takes tried
  masters/pilot-c/table.wav         .txt         (optional; enables the "C throughout" sequence)
  pilot/check/                                   section 9.3's test files
  pilot/session-1/p-NNNN.wav ... SHEET.txt       the coded set, in a fresh random order
  pilot/session-2/p-NNNN.wav ... SHEET.txt       new codes, a different order
  pilot/extras/                                  colours, sketches (after session 2)
  pilot/KEY-open-after-session-2.txt             code -> session, piece, source, gains, levels
  pilot/c-report.txt                             the number checks on C (section 6)
  work/                                          temporary conversions of C (ffmpeg); emptied after each pack
  SHA256SUMS                                     written by the sync scripts (section 7)

<repo>/build/audio-pilot/                       (git-ignored by the existing build/ line; never holds C)
  renders/a/{home,table,sequence}.wav            A by name
  renders/b1/home.morning/{mix,<part>}.wav       B1 by name, each part as a stem (--stems)
  renders/b1/table/<section>/<layer>.wav
  renders/b1/{home,table,sequence}.wav
  sheets/session-{1,2}.txt                       copies of the sheets (codes only, no sources)
  pack-report.txt                                per code: final LUFS, true peak, length; no source, no gain
  agent-notes.md                                 spec 8.5's notes beside the sheet (owner time per C track; could a shippable source reach the winner)
```

### 1.3 The listening sheet (one per session)

```
Duel Circuit listening pilot, session N (date: ____)
Play the files in this order, at the volume you set with check/pink-23.wav. Don't skip ahead: let each one play
to the end at least once (one full loop) before you answer.

Piece 1: the shop in the morning
  Files: p-4817, p-0392, p-7720
  1. Which do you prefer? Rank the codes, best first: ____  ____  ____
  2. Could you stand an hour of it?  p-4817 yes/maybe/no   p-0392 yes/maybe/no   p-7720 yes/maybe/no
  3. Does it sound like the same game as the rest you've heard today?  p-4817 yes/no  ...

Piece 2: an everyday duel (the music changes once, about 40 s in: someone's strongest card came out)
  (same three questions)

Piece 3: a whole visit: shop, versus screen, a duel (strong card, low LP, a winning attack), the last hit,
         results, back to the map
  (same three questions; question 3 matters most here)

Notes (anything: speakers or headphones, what you liked, what grated): ______________________
```

"Clearly wins" (spec 8.5): preferred in both sessions and "yes" to the hour question in both. The outcome table of
spec 8.5 then applies.

---

## 2. The two new scores

### 2.1 Notation (extends today's `Theme` syntax; parsed by part (a))

| Item | Syntax | Example |
|---|---|---|
| Notes | `<note><octave>:<eighths>`, `r` a rest, `\|` between bars, eighths may be fractional (0.5 = a sixteenth). Each bar sums to 8 (4/4). Repeats to fill its section | `C5:3 G4:3 r:1 G4:1` |
| Stacked notes | `+` between notes: struck together (or strummed by `Strum` seconds) | `A3+C#4+E4+A4:8` |
| Chords | one bar per `\|`; two chords in a bar split it in halves. Qualities as today: `""`, `m`, `7`, `m7`, `maj7`, `dim`, `sus` | `Gm7 C7` |
| Chord-relative pattern | tokens `1 3 5 7 8 10 12 15` (root, third, fifth, seventh or octave if the chord has none, octave, third+8, fifth+8, double octave), `s` (shell: third and seventh, or third and fifth, voiced E3-D4), `c` (the whole chord, today's close voicing G3-F#4), `+` stacks, `:` length in eighths. The root sits in `Octave` (MIDI octave: 2 = C2-B2). A token starting in the second half of a two-chord bar uses the second chord | `1:1.5 1:1.5 5:1 r:1 8:1 1:2` |
| Drum or shaker grid | 16 characters a bar: `x` 1.0, `o` 0.6, `g` 0.35, `.` none; `\|` between bars; repeats | `x.......x.x.....` |

### 2.2 Home, Morning: sketch H1 (recommended), "the counter cloth"

| | |
|---|---|
| Key, mode | F major (Home and the alley share a key family: today's alley is D minor, the relative minor, so "Home in minor, swung" can be D minor later) |
| Tempo, meter, swing | 92 bpm, 4/4, swing 0.12 (barely: Morning is straight-ish; Afternoon can take more) |
| Form | intro 2 bars (plays once) / loop: A 8, B 8, A2 8 = 24 bars = 62.6 s |
| Mood words (brief 5.1) | warm, unhurried, a little dry-humoured; a walk; never heroic, never a fanfare, never a "village" bounce |
| Motifs | M1 the Bell in the intro only (spec 4.1's overuse rule); M2 Home is the tune. No leaps in the tune except the Bell's fourth |
| Colour | solo Keys (piano), high and airy, light shaker, a soft Bell. No bass instrument, no drums |
| Lead range | F4-F5, 12 semitones (spec 8.7 asks 5-19). Notes per bar 1-4 (menus family 0-4) |

**The tune (right hand, Keys):**

| Section | Bar | Chords | Melody |
|---|---|---|---|
| intro | 1 | F | `r:8` (the Bell sounds: struck C6, its ring settling to G5) |
| intro | 2 | F | `r:8` |
| A | 1 | F | `C5:3 G4:3 r:1 G4:1` (the Bell's two notes, then a pickup) |
| A | 2 | Bbmaj7 | `A4:1 Bb4:1 C5:2 D5:4` (climbs back past them by steps: out) |
| A | 3 | Gm7 C7 | `C5:2 Bb4:2 A4:2 G4:2` (back) |
| A | 4 | F | `r:2 G4:1 Bb4:1 A4:4` (rest: settles on the middle note with a small pickup) |
| A | 5 | F | `C5:3 G4:3 r:1 G4:1` |
| A | 6 | Dm7 | `A4:1 C5:1 D5:2 E5:4` |
| A | 7 | Bbmaj7 C7 | `F5:2 E5:1 D5:1 C5:4` |
| A | 8 | F | `r:2 Bb4:1 G4:1 F4:4` (home) |
| B | 9 | Bbmaj7 | `D5:4 C5:2 D5:2` |
| B | 10 | Am7 | `E5:4 C5:4` |
| B | 11 | Gm7 | `Bb4:2 C5:2 D5:2 F5:2` |
| B | 12 | C7 | `E5:6 r:2` |
| B | 13 | Dm7 | `F5:4 E5:2 D5:2` |
| B | 14 | Bbmaj7 | `D5:2 C5:2 A4:4` |
| B | 15 | Gm7 | `Bb4:2 A4:2 G4:2 A4:2` |
| B | 16 | Csus C7 | `G4:4 r:4` |
| A2 | 17-21 | as A 1-5 | as A 1-5 |
| A2 | 22 | Dm7 | `A4:1 C5:1 D5:2 F5:4` |
| A2 | 23 | Bbmaj7 C7 | `E5:2 D5:1 C5:1 Bb4:4` |
| A2 | 24 | F C7 | `r:2 G4:1 Bb4:1 A4:2 r:2` (left open, so the loop's return to bar 1 is the resolution) |

**The other parts:**

| Part | Instrument | Sections | Pattern or grid | Octave | Gain | Pan | Room send |
|---|---|---|---|---|---|---|---|
| RH (the tune) | Keys | A, B, A2 | the melody above | | 1.0 | by pitch: F4 -0.10 ... F5 +0.10 | 0.25 |
| LH, intro | Keys | intro | `1+5:8` (an open fifth, F2 C3) | 2 | 0.55 | -0.15 | 0.25 |
| LH, walk | Keys | A | `1:4 s:4` (root on 1, shell on 3) | 2 | 0.55 | -0.15 | 0.25 |
| LH, broken tenths | Keys | B, A2 | `1:1 5:1 10:1 5:1 1:1 5:1 10:1 5:1` | 2 | 0.50 | -0.15 | 0.25 |
| Shaker | Shaker | A, A2 | `..o...o...o...o.` (off-beat eighths) | | 0.35 | +0.30 | 0.10 |
| Shaker | Shaker | B | `o.x.o.x.o.x.o.x.` | | 0.30 | +0.30 | 0.10 |
| Bell (M1) | Bell | intro bar 1 only | struck `C6`, beat 1 | | 0.50 | -0.15 | 0.45 |

Render gain: the whole mix to `MixRms` 0.06 (calibrated by part (a) so the mix measures -25 LUFS ±1, spec 7.1's map
and shop target).

### 2.3 Home, sketch H2, "the doorstep" (16 bars, not recommended)

Same key, tempo, LH and shaker. The Bell's notes held longer, then a climb in plain quarters.

| Bar | Chords | Melody |
|---|---|---|
| 1 | F | `C5:4 G4:4` |
| 2 | Bbmaj7 | `A4:2 Bb4:2 C5:2 D5:2` |
| 3 | C7 | `E5:4 D5:2 C5:2` |
| 4 | F | `Bb4:2 A4:6` |
| 5 | F | `C5:4 G4:4` |
| 6 | Dm7 | `A4:2 Bb4:2 C5:2 D5:2` |
| 7 | Gm7 C7 | `C5:2 Bb4:2 A4:2 G4:2` |
| 8 | F | `F4:8` |
| 9-16 | as H1's B | as H1's B |

**Recommendation: H1.** H1's short-short-long pickups and the rests in bars 1, 4 and 8 give the "dry-humoured, never
hurried" feel and leave space around the tune (brief: "the tune with space around it"). H2 is all quarters: squarer,
closer to a hymn or a "village theme" bounce, which the brief rules out.

### 2.4 The Table: sketch T1 (recommended), "tick and answer"

| | |
|---|---|
| Key, mode | A dorian (A minor with F#): friendly competition, not dark. Differs from Home's F major and today's `duel` (E minor) |
| Tempo, meter, swing | 112 bpm, 4/4, straight |
| Form | intro 4 bars (versus, loops) / loop: A 16, B 16 = 32 bars = 68.6 s / tension 8 bars (loops) / win 2 bars / lose 2 bars. No `bridge` or `finale` in the pilot (spec 5.1 has them; written in C1 if B1 wins) |
| Mood words (brief 5.4) | focused, friendly, a good game at a shop table; a steady groove that sits under thinking; a hook more than a melody; no motif on purpose; never boss-like, never busy, never a tune that demands to be hummed |
| Colour | the Beginner band colour (spec 4.2): acoustic guitar riff (`Guitar`), glockenspiel counter-line, handclaps, a small kit |
| Riff range | E4-G5, 15 semitones. Notes per bar 3-6 (Table family 2-8) |

**The hook (the riff, in the `bed` layer so it plays all duel long):**

| Section | Bars | Chords (per bar) | Riff (Guitar), per bar |
|---|---|---|---|
| A, a 4-bar phrase played 4 times (bars 1-4, 5-8, 9-12, 13-16) | 1 | Am7 | `E5:1.5 D5:1.5 A4:1 r:1 F#5:1 E5:2` |
| | 2 | D | `D5:1.5 C5:1.5 A4:1 r:1 B4:1 C5:1 D5:1` |
| | 3 | Fmaj7 | `E5:1.5 C5:1.5 A4:1 r:1 G5:1 E5:2` |
| | 4 | Esus E | `D5:1.5 B4:1.5 E4:1 r:1 G#4:1 A4:1 B4:1` |
| A, bar 16 only (turnaround into B) | 16 | Esus E | `D5:1.5 B4:1.5 E4:1 r:1 E5:1 D5:1 B4:1` |
| B, an 8-bar phrase played twice (bars 1-8, 9-16): the riff's head, then an answer, with room to think | 1 | Fmaj7 | `E5:1.5 C5:1.5 A4:1 r:4` |
| | 2 | G | `r:4 B4:1 D5:1 G5:2` |
| | 3 | Am7 | `E5:1.5 D5:1.5 A4:1 r:4` |
| | 4 | Am7 | `r:4 C5:1 E5:1 F#5:2` |
| | 5 | Fmaj7 | `E5:1.5 C5:1.5 A4:1 r:4` |
| | 6 | G | `r:4 D5:1 B4:1 G4:2` |
| | 7 | Esus | `A4:1.5 B4:1.5 E5:1 r:4` |
| | 8 | E | `r:4 G#4:1 B4:1 D5:2` |
| B, bar 16 only (back to A) | 16 | E | `r:4 G#4:1 A4:1 B4:2` |
| intro (4 bars, loops) | 1-4 | Am7, D, Fmaj7, Esus E | no riff: pad, bass and soft hats only |
| tension (8 bars, loops) | 1-8 | Am7, Am7, Fmaj7, Fmaj7, D, D, Esus, E | `E5:1.5 D5:1.5 A4:1 r:4` every bar (the head alone, insistent) |

**The seven layers, per section:**

| Layer | Plays when (spec 5.2) | A and B | tension | Instrument, gain, pan, room |
|---|---|---|---|---|
| `bed` | always | the riff; bass `1:1.5 1:1.5 5:1 r:1 8:1 1:2` (follows the riff's 3+3+2), Octave 1; pad `c:8` (two-chord bars `c:4 c:4`) | the head riff; bass `1:1 1:1 1:1 1:1 1:1 1:1 8:1 1:1`, Octave 1; pad `c:8` | Guitar 1.0, pan -0.20, chorus 0.25, room 0.15. Bass 0.8, pan 0, room 0. Pad 0.35, room 0.30, its three voices panned -0.5/0/+0.5 |
| `drums` | always | Kick `x.......x.x.....`; Snare `....x.......x...`; Clap `....o.......o...`; Hat `x.o.x.o.x.o.x.o.`; every 8th bar Snare `....x...x.xgxxxx` (today's fill); Crash `x...............` on bar 1 of each 8 | Kick `x...x...x...x...`; Snare `....x.......x...`; Clap `....o.......o...`; Hat `x.x.x.x.x.x.x.x.` | Kick 0.9 pan 0; Snare 0.7 pan 0; Clap 0.45 pan +0.10; Hat 0.35 pan +0.25; Crash 0.4 pan -0.20, room 0.3 |
| `lead` | **the ace**: a counter-line, colour, not a new song (spec 5.3) | A, per 4-bar phrase: `r:4 C6:4 \| B5:6 r:2 \| A5:4 G5:4 \| B5:4 G#5:2 r:2`. B, per 8 bars: `A5:8 \| B5:8 \| C6:6 r:2 \| E6:4 D6:4 \| C6:8 \| D6:4 B5:4 \| A5:4 B5:4 \| G#5:6 r:2` | `A5:8 \| C6:8 \| A5:8 \| G5:8 \| F#5:8 \| A5:8 \| B5:8 \| G#5:8` | Glock 0.55, pan +0.30, room 0.30 |
| `drive` | **low LP** (either side): adds urgency | Hat `xoooxoooxoooxooo`; bass pump `1:1 8:1 1:1 8:1 1:1 8:1 1:1 8:1`, Octave 1; in every 4th bar a snare roll `........xxxxxxxx` rising 0.10 to 0.40 | same | Hat 0.30 pan +0.35; bass 0.45 pan 0; Snare roll pan 0 |
| `dread` | **you are low**: adds weight and a clock | a drone `1+8:8` on E (the dominant pedal: Notes `E1+E2:8` every bar); a minor-second swell `E4+F4:16` (two bars, 1 s attack) every 2 bars; Rim on each beat `x...x...x...x...` alternating pan -0.3/+0.3 (tick, tock) | same | Pad drone 0.50 pan 0; Pad swell 0.20 room 0.40; Rim 0.25 |
| `hope` | **they are low** (and you aren't): adds lift | Guitar climbing in sixteenths: `1:0.5 3:0.5 5:0.5 8:0.5 3:0.5 5:0.5 8:0.5 10:0.5 5:0.5 8:0.5 10:0.5 12:0.5 8:0.5 10:0.5 12:0.5 15:0.5`, Octave 4, gain rising 0.5 to 1.0 across each bar | same | Guitar 0.35, pan +0.20, room 0.20 |
| `lethal` | **an attack that ends the duel**: plays alone, at once | a heartbeat Kick `xo......xo......` (lub on beats 1 and 3, dub a sixteenth later, as today); drone `A1:8`; a trembling fifth `E5:8` with tremolo at the sixteenth | same | Kick lub 0.8, dub 0.5; Pad 0.50; Pad fifth 0.15 tremolo 1/16; all dry, pan 0 |

**The endings** (spec 5.5: they replace the `win`/`lose` effects in duels; start at once after the final blow's hold):

| Ending | Bars | Chords | Parts |
|---|---|---|---|
| `win` | 2 (+2.5 s ring) | Fmaj7 G / A | bar 1 Guitar `E5:1.5 D5:1.5 A4:1 r:1 F#5:1 E5:2`, Kick `x.......x.......`; bar 2 Guitar strum `A3+C#4+E4+A4:8` (Strum 0.015 s), Glock `C#6:2 E6:2 A6:4`, Kick + Crash on beat 1, Bass `A1:8`. The A major (dorian brightened) is the landing |
| `lose` (kind) | 2 (+2.5 s ring) | Fmaj7 / Am | Guitar `E5:2 D5:2 A4:4 \| C5:4 B4:4`, Pad `c:8` both bars, Bass `F1:8 \| A1:8`, no drums, room 0.40. It ends on A minor with the B (a ninth) left hanging: soft, not sad |

Render gain: `bed + drums + lead` to `MixRms` 0.085 (today's `ThemeRms`), calibrated so it measures -23 LUFS ±1
(spec 7.1). The loudest allowed layer set stays under a 0.95 peak (today's rule, `Sfx.Themes.cs:561-572`).

### 2.5 The Table, sketch T2, "two-step" (16 bars, not recommended)

Same key, tempo, chords and layers as T1. A different riff, built on a repeated note and a neighbour:

| Bar | Chords | Riff |
|---|---|---|
| 1 | Am7 | `A4:1 A4:1 r:0.5 C5:1.5 B4:1 A4:1 r:2` |
| 2 | D | `F#4:1 A4:1 r:0.5 D5:1.5 C5:1 A4:1 r:2` |
| 3 | Fmaj7 | `A4:1 A4:1 r:0.5 C5:1.5 E5:1 D5:1 r:2` |
| 4 | Esus E | `B4:1 A4:1 r:0.5 G#4:1.5 E4:2 r:2` |
| 5-8 | as 1-4 | as 1-4 |
| 9-16 | as T1's B bars 1-8 | as T1's B bars 1-8 |

**Recommendation: T1.** T1's rising sixth (A4 to F#5) is the one distinctive interval, then each bar rests for an
eighth and answers: a hook with room to think. T2's repeated notes risk nagging over a ten-minute duel (brief 5.4:
"never busy enough to tire"). Risk of T1: the sixth could make it hummable; the owner's ears decide (8.9).

### 2.6 The colour appendix (`colours`, not scored)

H1's bars 1-2 (`C5:3 G4:3 r:1 G4:1 | A4:1 Bb4:1 C5:2 D5:4`, chords F, Bbmaj7) three times: on Accordion, Harmonica,
Harpsichord, each over the Keys LH walk at 0.4, 1 s of silence between. 92 bpm. Spec 8.5 says one bar each; one bar
(2.6 s) is too short to judge a timbre, so two bars (5.2 s). Owner decision 10.6.

### 2.7 Originality: how the tunes were checked

Everything here is original, written for this brief. What was checked, and how:

| Check | Method | Result |
|---|---|---|
| Against our own 19 themes (spec 8.7's self-echo rule) | interval pattern of the first 8 notes, computed by a scratch program from `Sfx.Themes` and these melodies | H1 `-5,0,2,1,2,2,-2`; H2 `-5,2,1,2,2,2,-2`; T1 `-2,-5,9,-2,-2,-2,-3`; T2 `0,3,-1,-2,-3,3,5`. None equals any of the 17 tuned themes' patterns |
| Every bar's length | the same program summed each bar | every bar of H1, H2, T1, T1's B and T2 sums to 8 eighths |
| Plain figures (allowed) | by reading | H1 is a descending fourth (the Bell, two notes) then a stepwise scale climb and fall: a scale run, no borrowed phrase. T1's chords are a common dorian/aeolian movement; chord progressions alone are not a tune |
| Risks considered and steered away from | by reading the shapes against well-known material I can recall | A first T1 draft opened `A C D` (0-3-5 in minor), the opening cell of a very famous rock riff: **rejected and rewritten**. H1 avoids the four-note door-chime patterns (it uses two pitches). Neither tune starts with the rising-fourth pickup of the best-known wedding march, hymns or New Year songs. Neither uses a "victory fanfare", item-get, coin or healing-jingle shape from well-known games. The Am7-D vamp of a famous Latin-rock song was avoided: T1 moves on to Fmaj7 and E in every phrase |
| Accepted risk (spec 8.7, 10) | | I can't compare against the world's music, and I can't recall every game or show theme. **The owner's ears are the only real check.** The first-five-minutes list (9.3) doesn't expose the tunes; the sheet's notes line is where a "this sounds like ..." goes |

---

## 3. The polished voices for B1

### 3.1 Where the code goes, and the one rule

All B1 sound is **new code in new classes**: `Polish` (voices and effects), `Score`/`Section`/`Part` (data),
`ScoreRenderer` (rendering) and `PilotScores` (the two scores). **No existing file in `src/Ygo.Engine/Audio/` is
edited, and nothing is added to `partial class Sfx`** (adding a member there could change `Sfx.Effects`, `Sfx.Music`
or `Sfx.Themes`, which `--audio-check` and the game read). The new scores are **not** registered in `Sfx.Themes`:
row 4 of `--audio-check` would warn about new themes and the baseline would have to change. Today's themes cannot opt
in during S3; the opt-in (a theme choosing polished voices) comes with S5's score format.

### 3.2 What changes against today's voices (audit 5)

| Today (audit) | B1 voice change | Numbers |
|---|---|---|
| Naive square and saw (`Sfx.cs:112-122`); aliasing warnings at -25 to -44 dB | **Band-limited wavetable oscillators** (saw, square, pulse): one single-cycle table per octave, 2048 samples, built additively with harmonics up to 18 kHz / the octave's top note; 4-point Hermite interpolation. Pulse = saw(t) - saw(t + width). Triangle and sine as today (a triangle's harmonics fall 12 dB an octave). PolyBLEP was considered and rejected: borderline for -50 dB above C6 | alias components under -50 dB against the fundamental at G6 (1568 Hz) |
| Linear envelopes, linear release (`Sfx.Themes.cs:313-314`) | **Exponential envelopes**: linear attack; decay and release exponential with time constant T/6.9 (-60 dB at T) | per voice below |
| Mono, no panning | **Stereo**: every part has a pan; constant-power law L = cos((p+1)π/4), R = sin((p+1)π/4); a mono-safety check (correlation > 0, mono-sum drop under 1.5 LU, spec 7.3) | pans in section 2 |
| No room, only a feedback echo (`Sfx.cs:217-224`) | **A small room**: one shared send bus into a Freeverb-style reverb (8 parallel combs, 4 series allpasses per channel, right channel's delays +23 samples). Comb delays 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 samples; allpasses 556, 441, 341, 225 (feedback 0.5); room size 0.21 (comb feedback 0.76), damping 0.5, pre-delay 12 ms. Loops wrap: the room runs over the loop twice and keeps the second pass | RT60 0.8 s ±0.15 (spec 7.4's small room) |
| One take per noise sound; ±3% jitter only | **Seeded variation per note**: timing ±4 ms (Keys, Guitar), velocity ±6%, drum takes rotate over 4 seeds, ±0.5 dB, ±10 cents. Seeds are FNV-1a 32-bit hashes of `"{score}/{section}/{part}/{note}"` (never `string.GetHashCode`, which .NET randomizes per process) | deterministic: two renders hash the same |
| Instruments are filtered oscillators | **New instruments** (table 3.3) | |
| Peak limiter on the game's output | The pilot master runs the engine's existing `Limiter` (unchanged) at threshold 0.80, lookahead 2 ms, release 120 ms, after level matching (section 4.4) | true peak at most -1.0 dBTP |
| `damage_big` not louder than `damage` on small speakers | not in S3 (effects are S4). The Kick gets a 100-200 Hz tanh-saturated layer so the Table's pulse survives a 150 Hz high-pass | |

### 3.3 The instruments (`Polish.Instrument`)

| Instrument | Used by | Design and numbers |
|---|---|---|
| `Keys` (piano) | Home | additive, partials 1-8, amplitude 1/n^1.2; inharmonicity f_n = n·f·sqrt(1 + 0.0004 n²); decay per partial T_n = T_1 / n^0.7 with T_1 = 2.4 s × sqrt(261.6 / f); two strings per note detuned ±0.6 cents; a 6 ms hammer noise band-passed at 2.5 kHz, -24 dB; attack 2 ms; release (damper) 0.25 s; partials above the 4th scaled by velocity^1.5 |
| `Guitar` (acoustic, plucked) | Table riff, hope | Karplus-Strong: delay Rate/f with an allpass fractional delay (tuning error under 1 cent); excitation one period of seeded noise through a one-pole low-pass (coefficient 0.5); loop filter 0.5(x[n] + x[n-1]) times a decay giving T60 1.2 s at A4 (scaled by pitch); pick position comb at 1/7; body: peaking EQs +4 dB at 110 Hz (Q 1.2), +3 dB at 220 Hz (Q 1.5), +2 dB at 3.2 kHz (Q 0.8). Stereo chorus option: two taps at 12 ms ±3 ms, LFOs 0.6 and 0.8 Hz, one per channel |
| `Bass` (electric) | Table | band-limited saw + a sine an octave down at -10 dB; two cascaded 2-pole state-variable low-passes (24 dB/oct), cutoff 900 Hz plus 600 Hz that decays in 0.12 s, Q 0.7; attack 3 ms, decay 0.3 s to sustain 0.6, release 60 ms. Centred |
| `Pad` | Table bed, drones, swells | three band-limited saws at -7, 0, +7 cents, panned -0.5, 0, +0.5; SVF low-pass 1.4 kHz; attack 0.4 s (1.0 s for swells), release 1.0 s; optional tremolo |
| `Glock` | Table lead and endings | modal: partial ratios 1, 2.756, 5.404, 8.933, amplitudes 1, 0.25, 0.08, 0.03, decays 1.6, 0.5, 0.25, 0.12 s; attack 1 ms; a 2 ms mallet click high-passed at 4 kHz, -30 dB |
| `Bell` (M1) | Home intro | a struck note (today's four inharmonic partials, decay 0.6 s) crossfading over 0.4 s into a hum a fourth lower (sine plus a second partial at -12 dB, decay 2.5 s, -6 dB): "a bright struck note, then its ring settling a fourth lower" (brief M1) |
| `Shaker` | Home | seeded noise, SVF band-pass at 7.5 kHz, Q 1.5; attack 8 ms, decay 60 ms; two seeds alternating |
| `Kick` | Table | sine sweep 120 to 48 Hz over 60 ms, decay 0.35 s; a 2 ms click; a tanh-saturated copy (drive 1.5) band-passed 100-200 Hz at -8 dB for small speakers |
| `Snare` | Table | tones 190 and 330 Hz decaying in 0.08 s; noise high-passed at 1.5 kHz decaying in 0.18 s |
| `Clap` | Table | three noise bursts 10 ms apart, band-passed at 1.2 kHz (Q 0.8), a 0.12 s tail |
| `Rim` | Table dread | today's rim recipe through the new oscillators; two pitches (1700 and 1500 Hz) for tick and tock |
| `Hat`, `OpenHat`, `Crash` | Table | noise high-passed at 7 kHz, decay 40 ms (Hat) or 0.3 s (OpenHat); Crash high-passed at 3 kHz, decay 1.6 s, four seeded takes |
| `Accordion` | colours | two band-limited pulses (width 0.3) a musette +8 cents apart; band-pass formant at 1.1 kHz; bellows tremolo 5 Hz ±1.5 dB; attack 40 ms |
| `Harmonica` | colours | band-limited pulse (width 0.2) plus breath noise band-passed at 2 kHz, -26 dB; vibrato 5.5 Hz, ±0.3 semitone, entering after 0.3 s; formant 1.6 kHz; attack 30 ms |
| `Harpsichord` | colours | Karplus-Strong as `Guitar` but brighter (no excitation low-pass, loop gain 0.998, pick at 1/10), a second string an octave up at -10 dB (the 4' stop), a 10 ms release thump |

### 3.4 A stays A: how it's guaranteed and checked

| Guard | How |
|---|---|
| No edits to existing audio code | part (a) owns only new files (8.1). The reviewer runs `git diff --stat -- src/Ygo.Engine/Audio/` and expects only added files |
| Render hashes | part (b)'s `--audio-hash` renders every `Sfx.Themes` entry (transpose 0), every `Sfx.Effects` entry, `Sfx.Music["menu"]` and `Sfx.RainBed()`, and compares with `src/Ygo.Harness/fixtures/audio-render-hashes.txt`. Hash: SHA-256 over the little-endian float32 bytes, themes in the order of `Sfx.LayerNames` then `Sting`, `Victory`, `Defeat`; the first 16 lowercase hex characters. The fixture's content is appendix A, measured on this Mac before any S3 code. Any mismatch is a FAIL |
| `--audio-check` unchanged | it must still report `60 ok, 0 FAIL, 4 warn` with the same four warnings as the audit (section 7 there), and `git diff -- src/Ygo.Harness/fixtures/audio-baseline.txt` must be empty |
| `--export-sounds`, `--boss-music` | still "Wrote 19 themes", "38 boss duels, 35 theme keys, all fine" |
| Platform note | float rendering is deterministic on one machine and runtime, not guaranteed across CPUs. Appendix A is for this Mac (Apple silicon, .NET 7). On Windows, write a local fixture from a build of the base commit first (`--audio-hash --write <file>`) and compare against that |

---

## 4. The render tool (part (b))

### 4.1 Flags (added to `src/Ygo.Harness/Program.cs`)

```
--audio-hash [--write [file]]
    Today's renders against fixtures/audio-render-hashes.txt (3.4). Exit 1 on any mismatch.

--render-music <name> --out <dir> [--transpose N] [--stems] [--section <name>] [--bars N]
    <name>: a PilotScores name (home.morning, table, home.morning.h2, table.t2, colours) or any Sfx.Themes name
    (A). Writes <dir>/<name>.wav (the everyday mix: the loop once, then the intro and the other sections after a
    second of silence each) and, with --stems, one file per part (pilot scores) or per layer (Sfx themes).
    --out is required (no default under build/: a named render is something a listener could compare against).
    Prints each file's integrated LUFS, true peak and loop seam.

--render-sequence <script> --set <A|B1|CB1|C> --out <file> [--audition <dir>]
    Renders a state script (4.2) for one set. CB1 and C read C files from <audition>; their output never goes under
    the repository or into work/ (refused otherwise), and work/ is emptied afterwards.

--pilot-measure <file.wav> [...] [--bars-at <bpm>] [--intended <seconds-min>-<seconds-max>]
    The number checks of section 6 on any WAV; prints one block per file.

--pilot-check-c [--audition <dir>]
    --pilot-measure over <audition>/masters/pilot-c/*.wav with each slot's intended length; writes
    <audition>/pilot/c-report.txt.

--pilot-pack [--audition <dir>] [--no-c] [--report-dir <dir>] [--renders <dir>]
    Builds the three pieces per set, level matching, the codes, both sessions, the sheets, the key and the check
    files, in pilot/.staging/, and swaps them in only when every check passes (section 5). Refuses to run if
    <audition> is inside any git work tree. No extras (see --pilot-extras), no named renders unless --renders.

--pilot-extras --after-session-2 [--audition <dir>]
    The sketches and the colour appendix into pilot/extras/. Refused without the flag: they name B1.

--pilot-test
    Part (b)'s self-test (8.2).

--score-test
    Part (a)'s self-test (8.1); part (a) writes ScoreTest.cs, part (b) adds this one case line.
```

`<audition>` defaults to `<project root>/../audio-audition` (project root from `FindProjectRoot()`), resolved with
`Path.GetFullPath`. It is refused if it is under the project root, or if `git -C <dir> rev-parse --show-toplevel`
succeeds (it is inside some repository). C files are read only from `<audition>/masters/pilot-c/`.

### 4.2 The state script (`src/Ygo.Harness/fixtures/pilot-sequence.txt`)

Times are when the game would ask, in seconds. Each set applies its own rules to them (4.3), so the same script drives
A, B1 and C. One event a line; `#` starts a comment.

```
# Duel Circuit listening pilot: the sequence (spec 8.5), about 3 minutes.
0.0     place  home              # the shop
26.0    versus                   # versus screen
26.4    sfx    coin_spin
27.7    sfx    coin_land
34.0    duel                     # the duel starts
36.0    sfx    draw
40.0    sfx    summon
48.0    sfx    attack
48.3    sfx    impact
49.0    sfx    damage
64.0    ace    on                # their ace comes out
64.0    sfx    summon_big
72.0    sfx    attack
72.3    sfx    damage
96.0    low    me                # you drop to 25% of your LP
96.0    sfx    damage_big
112.0   sfx    activate
128.0   lethal on                # your attack would end the duel
128.0   sfx    attack
134.0   final  1.4               # the last hit; the hold lasts 1.4 s
134.0   sfx    impact
134.0   sfx    damage_big
135.4   ending win
141.0   results
142.0   sfx    dp
150.0   place  map
172.0   end    3.0               # fade out over 3 s; the file ends at 175 s
```

Events: `place <home|map>`, `versus`, `duel`, `ace <on|off>`, `low <me|them|none>`, `lethal <on|off>`,
`final <hold seconds>`, `ending <win|lose>`, `results`, `sfx <effect name> [gain]`, `end <fade seconds>`. Unknown
events or effect names are an error (exit 1), not skipped.

### 4.3 What each set does with the script

| Event | A (today, from the code) | B1 (spec 5.2, 5.5) | C sets |
|---|---|---|---|
| `place home` | `menu` from the top | `home.morning` from its intro | CB1 and C: C's `home-morning.wav` from its start |
| `versus` | `menu` carries on (no sting for an everyday opponent) | place music fades over 1 s; the Table's `intro` (bed only) through a 2-pole low-pass at 1.5 kHz, looping | CB1: as B1. C: C's `table.wav` from its start, low-passed at 1.5 kHz |
| `duel` | the `duel` theme, bed + drums, 1 s crossfade from `menu` (`Sounds.Switch`) | the low-pass opens over one bar; section A at the next bar line | C: the low-pass opens over 1 s; the file plays on |
| `ace on` | lead layer fades in over 1 s at once | lead at the next 4-bar phrase start; if that is more than 2 bars away, at the next bar | C: nothing (a full mix can't react) |
| `low me` | drive + dread fade in over 1 s at once (today's fixed 2000 LP line) | drive + dread at the next bar; `tension` replaces A/B at the next phrase start | C: nothing |
| `lethal on` | lethal alone, others fade over 1 s | at once: `lethal` alone, the others fade in 1/6 s | C: nothing |
| `final h` | the state stays frozen: `UpdateMusic` returns before `DuelState` once there is a winner (`DuelController.cs:3193`), so the heartbeat carries on | every layer cut to silence in 30 ms; silence for h seconds | C: the file cut in 30 ms; silence for h |
| `ending win` | the `win` effect (an everyday theme has no ending: `Sounds.Ending` returns false for `Everyday`, `Sounds.cs:580`); the heartbeat carries on under it | the Table's `win` section at once, from the top | CB1: B1's `win`. C: `table-win.wav` if the owner made one, else nothing |
| `results` | `menu` from the top, 1 s crossfade (assuming the results screen counts as a menu: not run) | the ending rings out; then silence until `place` | as B1 |
| `place map` | `menu` carries on | `home.morning` **resumes** where it left (spec 3: back within 3 minutes), fading in over 2 s. Stand-in: no Circuit score exists in S3 (owner decision 10.4) | C's `home-morning.wav` resumes where it left |
| `sfx` | today's `Sfx.Effects` render, mono, centred, at gain × 0.8 (the default effects volume against music 0.5): **identical in every set** | same | same |

**Mix inside a sequence:** A keeps today's relative levels (Music 0.5 for every track; `menu` -21.2 LUFS and `duel`
-23 to -20 as rendered). B1 and C follow spec 7.1: place music 2 LU under the duel's `bed + drums + lead`; the ending's
short-term maximum 4 LU over it. Then each set's **music bus** is scaled to -24 LUFS integrated, the identical effects
track is added, and the whole file is level-matched (4.4).

### 4.4 Loudness, level matching and true peak

| Item | Method |
|---|---|
| Meter | **Written in C#** (`AudioMeter.cs`, part (b)), so it runs on the Mac and the PC with no tool installed: ITU-R BS.1770-4 K-weighting (the two biquads of today's `Loudness.cs`, rebuilt per sample rate), channel weights 1.0 for L and R, 400 ms blocks with 75% overlap, the -70 LUFS absolute and -10 LU relative gates. Short-term (3 s) and momentary (400 ms) maxima too |
| Cross-check | if `ffmpeg` is on the PATH (it is on this Mac: 9.0.2), every pack file is also run through `ffmpeg -hide_banner -nostats -i <f> -af ebur128=peak=true -f null -`; the "I:" and "Peak:" lines are parsed. A difference over 0.3 LU or 0.3 dB is a warning in `pack-report.txt`. Absent ffmpeg: a note, not a failure |
| Mono reference | the C# meter's mono result must equal today's `Loudness.Integrated` within 0.05 LU on every A render (they share the method) |
| True peak | BS.1770-4 Annex 2: 4× oversampling with a 48-tap windowed-sinc interpolator (Kaiser β 8), maximum absolute value, in dBTP |
| Target | **every listening file: -23.0 LUFS integrated, ±0.5 LU** (pieces and sequences alike: equal loudness is the point of the comparison). Owner decision 10.5 |
| Matching | gain = target - measured; apply; run the engine's `Limiter` (threshold 0.80, lookahead 2 ms, release 120 ms; stereo-linked); re-measure; correct by the residual; at most 3 rounds. The file **fails the pack** if it ends outside ±0.5 LU or over -1.0 dBTP. Limiter gain reduction over 2 dB is a warning (that file was much quieter or peakier than the rest) |
| Sample rate | A and B1 render at 44.1 kHz. A C file at another rate is converted with `ffmpeg -i <in> -ar 44100 -c:a pcm_f32le <audition>/work/<slot>.wav`. Without ffmpeg, a non-44.1 kHz C file is refused with a message |

### 4.5 Loop-seam measurement

| Measure | Rule (pass) |
|---|---|
| Sample jump | for a loop L (B1 loop, A theme, or a C file taken as a loop): \|x[0] - x[N-1]\| per channel is no bigger than the 99.9th percentile of \|x[i] - x[i-1]\| inside it (today's rain-bed rule, `SoundExport.cs:44-46`) |
| Level step | short-term loudness of the last 400 ms and the first 400 ms within 3 LU |
| Gap or fade | no more than 50 ms under -60 dBFS at either end; the last 400 ms no more than 12 dB under the loop's mean (a faded ending isn't a loop) |
| B1 loops after a round trip | the B1 loop written, read back and concatenated 3 times passes all three rules at both joins |
| Verdict wording | `seamless`, `click`, `gap`, `fade` or `level step` |

---

## 5. The blind pack (`--pilot-pack`)

| Rule | How |
|---|---|
| Codes | `p-NNNN`, 4 digits from `System.Security.Cryptography.RandomNumberGenerator` (never seeded, so no agent can recompute the key from a seed), unique across both sessions. Session 2 gets new codes for the same files |
| Order, session 1 | pieces in order 1, 2, 3; within each piece the files shuffled (crypto RNG) |
| Order, session 2 | pieces in order 3, 2, 1; within each piece a derangement of session 1's order (no file in the position it held in session 1, when the piece has 2 or more files; with 2 files that means swapped) |
| The key | `<audition>/pilot/KEY-open-after-session-2.txt`: per code the session, the position, the piece, the source (A, B1, CB1, C), the source file, the gain applied, the LUFS and true peak before and after, the limiter's reduction. **Only there.** `build/audio-pilot/` gets the sheets and `pack-report.txt` with codes, final LUFS, true peak and length only |
| Nothing gives the source away | same length per piece, same 0.5 s lead-in and 3 s fade, stereo for all, 44.1 kHz 16-bit, fresh headers with no `LIST`/`bext` chunks, every file's timestamp set to the pack's start time, file names only the code |
| Without C | `--no-c` (or no files in `masters/pilot-c/`) builds the sessions with A and B1 only and says so on the sheet. Rebuilding after C arrives makes all new codes |
| The sheet | section 1.3, filled with the codes in play order, written to `<audition>/pilot/session-N/SHEET.txt` and copied to `build/audio-pilot/sheets/` |
| What the codes can't hide | The codes hide the source from the eye, not from analysis: a session-1 file and its session-2 twin are the same audio, so a loudness envelope or a true-peak trace pairs them, and the tool does not try to prevent that. The sheet asks the listener not to compare the files with tools. (Added after the test pass, 2026-12-26.) |
| Staging, extras, renders | Added after the test pass, 2026-12-26. The pack is built and checked in `<audition>/pilot/.staging/<stamp>/`. The live pack moves to `pilot/.old/<stamp>/`, and the new one takes its place, only when every check passes. A failure leaves the live pack untouched and deletes the staging folder. The sketches and the colour appendix are not in the pack: `--pilot-extras --after-session-2` writes them after session 2. Named renders are written only with `--renders <dir>`, outside the repository. `pack-report.txt` gives code, session, piece and length only |
| Agent notes | `build/audio-pilot/agent-notes.md` (spec 8.5): owner time per C track (generating, choosing, fixing), whether a shippable source could reach the winner. Filled by the coordinating session from the owner's answers, not by the tool |

---

## 6. The number checks on C files (`--pilot-check-c`)

Read from `<audition>/masters/pilot-c/`. Estimates are reported as estimates and never become a manifest key
(spec 8.5). All in C# in `AudioMeter.cs` unless said.

| Check | Tool and method | Reported as |
|---|---|---|
| Format | the C# WAV reader: PCM 16/24/32-bit, float 32, `WAVE_FORMAT_EXTENSIBLE`, mono or stereo, any rate. Other formats (mp3, m4a) through ffmpeg into `work/` | rate, bits, channels, length |
| Integrated loudness | C# BS.1770 (4.4); ffmpeg `ebur128` cross-check | LUFS, and the gain the pack will apply |
| True peak | C# 4× oversampling (4.4); ffmpeg cross-check | dBTP before gain |
| Clipping, DC | count of samples at ±0.999 or more; mean over the file | count; DC as a % |
| Loop seam | 4.5's rules on the file as given | the verdict word |
| Length against intended bars | the slot's intended length (Home and Table: 60-90 s, from the request sheets) and, from the tempo estimate, bars = seconds × bpm / 240 | seconds; estimated bars; whether within 0.25 bar of a multiple of 4 (loopable on a phrase) |
| Tempo estimate | STFT (2048-point Hann, hop 512, a radix-2 FFT in C#), half-wave rectified log-magnitude spectral flux, autocorrelation over 60-200 bpm, weighted by a log-normal around 110 bpm (σ one octave) | top two bpm with strengths, "estimate" |
| Key estimate | chroma from a 4096-point STFT, 65 Hz-2.1 kHz, magnitudes to the nearest pitch class, mean chroma correlated with the Krumhansl-Kessler major and minor profiles (24 keys) | best and runner-up with their correlations and the margin, "estimate" |
| Mono compatibility | Pearson correlation of L and R over the file; loudness drop = LUFS(L, R) - LUFS(M, M) with M = (L+R)/2 | correlation (pass > 0); drop (pass < 1.5 LU, spec 7.3) |
| Silence at the ends | time under -60 dBFS at the start and the end | seconds |

The estimators are tested on B1's own renders, where the answer is known (8.2).

---

## 7. The sync scripts (part (c))

### 7.1 Behaviour

| | `tools/audio-sync.sh` (Mac) | `tools/audio-sync.ps1` (Windows) |
|---|---|---|
| Call | `tools/audio-sync.sh <pull\|push\|status> <audio\|art> [--dry-run]` | `tools\audio-sync.ps1 <pull\|push\|status> <audio\|art> [-DryRun]` |
| Copier | `/usr/bin/rsync` (openrsync on macOS; GNU rsync also works) | `robocopy` |
| Ordinary folders | `rsync -rt -u -b --backup-dir=.sync-backup/<UTC stamp> --exclude=.sync-backup/ --exclude=SHA256SUMS --exclude=work/ <from>/ <to>/` | a listing pass `robocopy <from> <to> /E /XO /L /NJH /NJS /NDL /FP /XD .sync-backup work /XF SHA256SUMS` finds files it would overwrite; those are copied to `<to>\.sync-backup\<UTC stamp>\` first; then the same command without `/L`, plus `/R:2 /W:5 /FFT /NP` |
| `masters/` | never overwritten: `rsync -rt --ignore-existing` | `robocopy ... /E /XC /XN /XO` (new files only) |
| Deleting | **never** on either side: no `--delete*`, no `--remove-source-files`; no `/MIR`, `/PURGE`, `/MOV`, `/MOVE` | |
| Overwrites | only by a newer file, and the overwritten copy is kept in `.sync-backup/<stamp>/` on the receiving side | same |
| `pull` | NAS to this computer | |
| `push` | this computer to the NAS; then writes `SHA256SUMS` (7.3) locally and copies it to the NAS | |
| `status` | hashes the local folder, reads the NAS's `SHA256SUMS`, prints "only here", "only on the NAS", "differ"; copies nothing | |
| `audio` | local `<local_root>/<audio_folder>` ↔ NAS `<nas>/<audio_folder>` | |
| `art` | each local `<repo>/build/*-inbox/` ↔ NAS `<nas>/<art_folder>/<inbox name>/` (spec 8.5: `art-drafts/` is the shared copy of each computer's draft inbox). No card pictures, there or anywhere | |
| Exit | 0 on success; 1 with a message if the settings file is missing, a key is empty, the remote isn't reachable, or the settings file isn't git-ignored (`git check-ignore -q`) | robocopy codes 0-7 are success, 8 or more is failure (exit 1) |
| `--dry-run` | `rsync -n --itemize-changes` | robocopy `/L` |
| Self-test | `tools/audio-sync.sh selftest`: two temp folders as "local" and "NAS" (no network) | `tools\audio-sync.ps1 selftest` (Windows only; pwsh isn't on this Mac) |

### 7.2 The settings file

`tools/audio-sync.local`, one `key=value` a line, `#` comments, read by both scripts. Git-ignored. The repository
carries only `tools/audio-sync.local.example` with placeholders, never an address.

| Key | Meaning | Example placeholder |
|---|---|---|
| `mac_remote` | the NAS share as rsync sees it from the Mac: a mounted volume path or `user@host:/path` over ssh | `/Volumes/<share>/duel-circuit` |
| `win_remote` | the NAS share as robocopy sees it | `\\<nas-host>\<share>\duel-circuit` |
| `mac_local_root` | the folder that holds the audition folder on the Mac | `/Users/<you>/Games` |
| `win_local_root` | the same on the PC | `C:\Users\<you>\Games` |
| `audio_folder` | the audition folder's name | `audio-audition` |
| `art_folder` | the NAS folder for art drafts | `art-drafts` |

### 7.3 `SHA256SUMS`

Written by `push` (and by `status --write`): one line per file, `<64 lowercase hex>  <relative path with />`, sorted
ordinally, excluding `SHA256SUMS`, `.sync-backup/` and `work/`; first line `# <computer label> <UTC ISO time>`, where
the label is `computer_label=` from the settings file (default `this computer`, never the host name). The Mac
writes it with `shasum -a 256`, Windows with `Get-FileHash -Algorithm SHA256`; the byte format is the same, so
`shasum -a 256 -c` verifies either.

### 7.4 `.gitignore` lines (part (c) adds them)

```
# Audio pilot (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 7): the sync settings (a NAS address), and the
# audition and art folders in case one is ever made inside the repository by mistake.
/tools/audio-sync.local
/audio-audition/
/art-drafts/
```

`build/` is already ignored (it covers `build/audio-pilot/`).

---

## 8. Parts and file ownership

The suggested split holds, with one change the code calls for: part (a) also owns one harness file (`ScoreTest.cs`),
because its test needs the harness's loudness meter and Goertzel scan; part (b) owns `Program.cs` and adds the
`--score-test` case line. Two agents never write the same file.

**Order:** part (a) first writes the public types of 8.1 with stub bodies (`Render` returns silence of the right
lengths) and tells the coordinator, within its first hour; part (b) builds against them from then on. Part (b) writes
`--audio-hash` and its fixture first, before part (a) adds anything that renders. Part (c) is independent.
Harness builds: (a) in `build/bin/audio-s3-a`, (b) in `build/bin/audio-s3-b`. Nobody opens Unity in S3.

### 8.1 Part (a): engine voices and the two scores

**Files (new only; each `.cs` with a `.meta` beside it, two lines like `Sfx.Tuning.cs.meta` with a fresh 32-hex GUID):**
`src/Ygo.Engine/Audio/Polish.cs`, `src/Ygo.Engine/Audio/Score.cs`, `src/Ygo.Engine/Audio/ScoreRenderer.cs`,
`src/Ygo.Engine/Audio/PilotScores.cs`, `src/Ygo.Harness/ScoreTest.cs`. Touch nothing else.

**Public interface** (netstandard2.1, C# 9, `namespace Ygo.Engine.Audio`, nullable enabled):

```csharp
/// <summary>Two channels of equal length at Sfx.Rate.</summary>
public sealed class Stereo
{
    public readonly float[] L, R;
    public Stereo(int length);
    public Stereo(float[] l, float[] r);                 // ArgumentException if the lengths differ
    public int Length { get; }
    public static Stereo FromMono(float[] mono);         // L and R are copies of mono
    public void Add(Stereo other, int at, double gain = 1, bool wrap = false);
}

public enum Instrument { Keys, Guitar, Bass, Pad, Glock, Bell, Shaker, Kick, Snare, Clap, Rim, Hat, OpenHat, Crash,
                         Accordion, Harmonica, Harpsichord }

public sealed class Part
{
    public string Layer = "bed";      // a Sfx.LayerNames name (duel scores) or "mix" (place scores)
    public Instrument Instrument;
    public string Notes = "";         // 2.1's note syntax
    public string Pattern = "";       // 2.1's chord-relative syntax
    public string Grid = "";          // 2.1's drum grid
    public int Octave = 4;            // Pattern's root octave
    public double Gain = 1, Pan, Room, Chorus, Strum;
    public double GainRampTo = -1;    // >= 0: gain moves from Gain to this across each bar
    public double Tremolo;            // tremolo rate in notes per bar (16 = sixteenths); 0 off
    public string Bars = "";          // "" every bar of the section; else bar numbers, e.g. "1" or "8,16"
}

public sealed class Section
{
    public string Name = "";          // intro, A, B, A2, tension, win, lose
    public string Chords = "";
    public bool Loops;                // intro and tension wrap; win and lose ring out
    public double TailSeconds = 2.5;
    public List<Part> Parts = new List<Part>();
    public int Bars { get; }          // from Chords
}

public sealed class Score
{
    public string Name = "";
    public double Bpm = 120;
    public int Key;                   // tonic pitch class, C = 0
    public string Mode = "major";     // major, minor, dorian
    public double Swing;
    public double MixRms = 0.085;
    public string[] Everyday = { "bed", "drums", "lead" };   // the layers MixRms is set on ("mix" for place scores)
    public string[] Loop = new string[0];                    // section names, in order, forming the main loop
    public List<Section> Sections = new List<Section>();
}

public sealed class ScoreMusic
{
    public Score Score = new Score();
    public double BarSeconds;
    public int BarSamples;
    public int LoopBars;
    public IReadOnlyList<(string section, int bar)> LoopMap = new List<(string, int)>();   // where each loop section starts
    public IReadOnlyList<string> Layers = new List<string>();
    public Dictionary<string, Stereo> Loop = new Dictionary<string, Stereo>();              // layer -> the whole loop, wraps
    public Dictionary<string, Dictionary<string, Stereo>> Sections = new Dictionary<string, Dictionary<string, Stereo>>();
                                                                                            // other sections: name -> layer -> audio
}

public static class ScoreRenderer
{
    /// Pure, deterministic, safe off the main thread. Throws FormatException naming the score, section, part and bar
    /// for a bar that doesn't sum to 8 eighths, an unknown chord or token, or a section without chords.
    public static ScoreMusic Render(Score score, int transpose = 0);
    /// Every part of one section on its own (for --stems), by part index and instrument.
    public static IReadOnlyList<(string name, Stereo audio)> Stems(Score score, string section, int transpose = 0);
}

public static class PilotScores
{
    public static Score HomeMorning { get; }     // "home.morning": H1 in full (2.2)
    public static Score Table { get; }           // "table": T1 in full (2.4)
    public static Score HomeSketch2 { get; }     // "home.morning.h2": 16 bars (2.3)
    public static Score TableSketch2 { get; }    // "table.t2": 16 bars (2.5)
    public static Score Colours { get; }         // "colours" (2.6)
    public static IReadOnlyDictionary<string, Score> All { get; }   // by Name
}

public static class Polish
{
    public static float[] Note(Instrument instrument, double midi, double seconds, double velocity, int seed);
    public static float[] Hit(Instrument drum, double velocity, int seed);
    public static Stereo Room(Stereo send, bool wrap);                 // 3.2's room; wrap = loop twice, keep the second
    public static Stereo Chorus(float[] mono, double wet);
    public static (double left, double right) Pan(double pan);        // constant power, pan in -1..1
    public static float[] Saw(double hz, double seconds);              // the band-limited oscillator, for the alias test
}
```

**Test: `--score-test`** (`ScoreTest.Run()`, exit 1 on any failure). Each line fails without the feature:

| Line | Fails when |
|---|---|
| Parse | any bar of any part of the five scores doesn't sum to 8 eighths; a section's chord count is wrong |
| Lengths | any loop layer isn't `LoopBars × BarSamples` long; layers differ in length; Home's loop isn't 24 bars, the Table's 32 |
| Seams | any loop layer (L or R), the room included, fails 4.5's sample-jump rule |
| Peaks | any of today's allowed layer sets (`AudioCheck.Allowed`, copied) peaks at 0.95 or more |
| Loudness | Home's mix outside -25 ±1 LUFS; the Table's `bed+drums+lead` outside -23 ±1 (stereo, from `Loudness.Integrated` per channel combined as 10·log10(10^(L/10) + 10^(R/10)): an approximation within the ±1 window) |
| Aliasing | `Polish.Saw(1568, 0.5)`'s strongest component off the harmonic series (Goertzel every 25 Hz, 100 Hz-20 kHz, skipping ±30 Hz around each harmonic) is -50 dB or more under the fundamental. The same scan on today's naive saw (`Sfx.Tone(1568, 1568, 0.5, Sfx.Wave.Saw, ...)`) must report over -50 dB, so the test is shown to catch aliasing |
| Room | the room's impulse response RT60 (Schroeder integration, -5 to -35 dB fit) outside 0.65-0.95 s |
| Stereo | the Table's bed L/R correlation is 0.98 or more (it's mono), or 0 or less (not mono-safe); mono-sum drop 1.5 LU or more |
| Determinism | two renders of each score differ (SHA-256 of all layers) |
| Motif rule | a `Bell` part appears in any loop section (M1 only in the intro, spec 4.1) |
| 8.7 warnings | H1 lead notes per bar over 4 or its range outside 5-19 semitones; the Table riff's notes per bar outside 2-8 in A and B. Warnings, printed as `warn` |
| A unchanged | runs `AudioHash.Check()` (part (b)'s, called in-process once it exists): any mismatch fails |

**Also run:** `--audio-check` (60 ok, 0 FAIL, 4 warn, the same four), `--audio-hash`, `--export-sounds` into
`build/audio-s3-a-export` (still 19 themes).

### 8.2 Part (b): render tool, meter, blind pack, C checks

**Files:** `src/Ygo.Harness/Program.cs` (case lines and usage comments only), new
`src/Ygo.Harness/AudioHash.cs`, `src/Ygo.Harness/fixtures/audio-render-hashes.txt` (content: appendix A, exactly),
`src/Ygo.Harness/AudioMeter.cs`, `src/Ygo.Harness/WavFile.cs`, `src/Ygo.Harness/AudioPilot.cs`,
`src/Ygo.Harness/AudioPilot.Sequence.cs`, `src/Ygo.Harness/AudioPilot.Pack.cs`, `src/Ygo.Harness/AudioPilotTest.cs`,
`src/Ygo.Harness/fixtures/pilot-sequence.txt` (4.2). Touch nothing else (`Loudness.cs`, `AudioCheck.cs`,
`SoundExport.cs` are read, not edited).

**Public interface** (`namespace Ygo.Harness`):

```csharp
public static class AudioHash
{
    public static string FixturePath(string root);                      // src/Ygo.Harness/fixtures/audio-render-hashes.txt
    public static IReadOnlyList<(string kind, string name, string hash)> Compute();   // kinds: theme, effect, music, rain
    public static bool Check(string root, TextWriter log);              // true when every line matches
    public static int Run(string[] args);                               // --audio-hash [--write [file]]
}

public static class WavFile
{
    public static Stereo Read(string path, out int rate);               // PCM 16/24/32, float 32, extensible; mono -> L = R
    public static void Write(string path, Stereo audio, int rate = 44100, int bits = 16);   // no metadata chunks
}

public static class AudioMeter
{
    public static double Integrated(Stereo s, int rate);                // LUFS, BS.1770-4
    public static double ShortTermMax(Stereo s, int rate);
    public static double TruePeakDb(Stereo s, int rate);                // dBTP, 4x oversampled
    public static (string verdict, double jump, double typical) Seam(Stereo loop);
    public static (double correlation, double monoDropLu) Mono(Stereo s, int rate);
    public static IReadOnlyList<(double bpm, double strength)> Tempo(Stereo s, int rate);   // top 2, estimates
    public static IReadOnlyList<(string key, double r)> Key(Stereo s, int rate);            // top 2, estimates
    public static (double lufs, double peakDb)? Ffmpeg(string path);    // null when ffmpeg isn't on the PATH
}

public static class AudioPilot
{
    public static int RenderMusic(string[] args);      // --render-music
    public static int RenderSequence(string[] args);   // --render-sequence
    public static int Measure(string[] args);          // --pilot-measure
    public static int CheckC(string[] args);           // --pilot-check-c
    public static int Pack(string[] args);             // --pilot-pack
    public static string AuditionFolder(string root, string? given);   // throws InvalidOperationException if inside a repository
}

public static class AudioPilotTest { public static int Run(); }       // --pilot-test
```

**Test: `--pilot-test`** (fails without each feature):

| Line | Fails when |
|---|---|
| Meter, EBU Tech 3341 case 1 | a stereo 1 kHz sine at -23 dBFS per channel, 20 s, doesn't read -23.0 ±0.1 LUFS |
| Meter vs today | the mono result on `menu` and `duel` (bed+drums+lead) differs from `Loudness.Integrated` by 0.05 LU or more |
| Meter vs ffmpeg | (only if ffmpeg is present) over 0.3 LU apart on the same files |
| True peak | a sine at 11025 Hz, phase π/4, amplitude 1.0 (sample peak 0.707) doesn't read 0.0 ±0.5 dBTP |
| Seam | a clean B1 loop isn't `seamless`; the same loop with one sample set to +0.5 at the end isn't `click`; with 0.2 s of silence appended isn't `gap` |
| Estimators | Home's B1 render: tempo not within 2 bpm of 92, 46 or 184; key not F major or D minor. The Table's: not 112, 56 or 224; key not A minor, D major or E minor (dorian's neighbours). Reported as estimates; the test only proves the estimator works on known material |
| Level match | any pack file built from fixtures (A, B1 and a synthetic "C": pink noise at -14 LUFS, stereo) outside -23 ±0.5 LU or over -1.0 dBTP |
| Blindness | a file name not `p-NNNN.wav`; two equal codes; lengths differ within a piece; a `LIST` chunk present; the key file under the project root; `build/audio-pilot/` containing the words A, B1 or C beside a code |
| Folder guard | `AuditionFolder` accepts a folder inside the project root, or a temp folder made into a git repository (`git init`) |
| Script | an unknown event or effect name in a script is accepted |
| A unchanged | `AudioHash.Check` fails |

Test fixtures make their own synthetic audio (sines, pink noise, today's renders). Never a card picture; no generated
C file is ever read by a test.

### 8.3 Part (c): the sync scripts

**Files:** new `tools/audio-sync.sh` (bash, `set -euo pipefail`, LF, executable), new `tools/audio-sync.ps1` (LF),
new `tools/audio-sync.local.example`, `.gitignore` (the three lines of 7.4, appended). Touch nothing else.

**Interface:** section 7.1's calls and the settings keys of 7.2.

**Test: `tools/audio-sync.sh selftest`** (fails without each rule): in a temp folder, make "local" and "nas" with a
settings file pointing at them; `push` copies a new file; a file only on the NAS survives a `push` (no delete); a newer
local file overwrites the NAS copy and the old one appears under `.sync-backup/`; a changed file under `masters/` is
**not** overwritten; `SHA256SUMS` passes `shasum -a 256 -c`; a missing settings key exits 1; a settings file that
isn't git-ignored exits 1 (checked against a temp repo); `--dry-run` changes nothing (a hash of both trees before and
after). `audio-sync.ps1 selftest` has the same lines; it runs only on Windows (not verified on this Mac).

### 8.4 Part (d), docs only (not code; any writer, a cheaper model is fine)

`docs/dev/audio-provenance/generated-audio-rights.md` (spec 8.8, before the owner generates anything) and the two C
request sheets (Home Morning and the Table, from brief 5.1 and 5.4: moods, instruments, tempo feel, 60-90 s, loopable
on a phrase, never a named song, game, show or composer), saved as `docs/dev/AUDIO-S3-REQUEST-SHEETS-2026-12-26.md`.
No overlap with (a)-(c).

### 8.5 Who reviews what

Per CLAUDE.md's pipeline: one Code Reviewer on all three diffs with this plan; one fix round to the authors; an
Evidence Collector reruns `--audio-check`, `--audio-hash`, `--score-test`, `--pilot-test`, `audio-sync.sh selftest`
and a full `--pilot-pack --no-c` from a fresh build, opens `pack-report.txt` and the key, and confirms no audio file
of any kind was added under `src/`, `unity/`, `campaign/`, `art/` or `tools/` (`git status --ignore-submodules=all`).

---

## 9. How to verify by numbers, and what only ears can judge

### 9.1 By numbers (all muted, all automated)

| What | Where | Pass |
|---|---|---|
| A unchanged | `--audio-hash`, `--audio-check` | every hash of appendix A; 60 ok, 0 FAIL, the same 4 warns; baseline file untouched |
| B1 builds and loops | `--score-test` | section 8.1's table |
| Meter, seams, estimators, pack, blindness | `--pilot-test` | section 8.2's table |
| Pack levels | `pack-report.txt` | every file -23.0 ±0.5 LUFS, ≤ -1.0 dBTP; ffmpeg within 0.3 LU where present |
| C hygiene | `c-report.txt` | reported; failures there are warnings for the owner, except an unreadable file |
| Sync | `audio-sync.sh selftest` | 8.3 |
| Nothing private in the repository | `git status --ignore-submodules=all`; `git check-ignore -q tools/audio-sync.local` | no WAV anywhere in the diff; no network address in any tracked file (grep for `\\\\`, `smb://`, `@`, and dotted quads in the diff) |

### 9.2 What only ears can judge

Nobody on the build side can hear; every check above is hygiene (spec 8.7). Only the owner can judge: whether either
tune is good; whether Home survives an hour and the Table ten-minute duels; whether the Keys sound like a piano or a
toy; whether the guitar's Karplus-Strong sounds plucked or plastic; whether the room is a room or a smear; whether the
ace's glockenspiel adds colour or noise; whether the 30 ms cut and 1.4 s silence after the final blow feel intended;
whether a tune echoes something known; whether menu, duel and results sound like one game; speakers against
headphones.

### 9.3 The owner's first five minutes (from `pilot/check/`, before session 1)

These files contain no A, B1 or C music, so they spoil nothing.

| # | File | Confirms |
|---|---|---|
| 1 | `channels.wav`: a soft tone left, then right, then both | left is left; nothing missing on one side; on speakers and on headphones |
| 2 | `pink-23.wav`: 20 s of pink noise at -23 LUFS | set a comfortable volume once and leave it for both sessions; turn off the player's own loudness levelling ("Sound Check", "normalize") and shuffle |
| 3 | `loop-clean.wav` then `loop-click.wav`: a pad crossing a seam four times, without and with a click | what a seam click sounds like, so it can be noted in the sessions |
| 4 | the sheet against the folder | the codes on the sheet are the files in the folder, in that order; the player plays them gaplessly to the end |
| 5 | the room | the same room and device for both sessions (or note the change on the sheet) |

The colour appendix and the sketches are heard **after** session 2, with the key.

---

## 10. Owner decisions (recommendation first; the default the plan is built on)

1. **Skip the sample-bank round (B2) in the first pilot.** Decided (owner, 2026-12-25; spec 11.1).
2. **The coded listening set (A, B1 and C) lives in the audition folder, not in `build/audio-pilot/`.**
   *Recommended:* yes, so the folder doesn't reveal the source and C never touches the repository. `build/` keeps the
   named renders, the code-only sheets and the report. *Default:* built this way.
3. **The sessions use sketches H1 and T1; the sketches are compared after session 2.** *Recommended:* yes (hearing a
   sketch first would tell you B1's tune). If you then prefer H2 or T2, that piece is written out and re-listened.
   *Default:* H1 and T1.
4. **The sequence's "back to the map" plays Home Morning resuming, as a stand-in** (no Circuit score exists in S3).
   *Recommended:* yes; the Circuit is C-stage work. *Default:* Home resumes.
5. **Every listening file is level-matched to -23 LUFS, ±0.5 LU, true peak ≤ -1 dBTP.** *Recommended:* yes (one
   loudness for all, so louder never wins). *Default:* -23.
6. **The colour appendix plays two bars per instrument, not one.** *Recommended:* two (one bar is 2.6 s, too short to
   judge a timbre). *Default:* two.
7. **The Table pilot is in the Beginner colour** (guitar riff, glockenspiel ace line, handclaps). *Recommended:* yes,
   the first colour every player hears. *Default:* Beginner.
8. **The sequence carries today's effects, identical in every set.** *Recommended:* yes; effects polish is S4's
   listening pass (spec 8.5). *Default:* today's effects.
9. **Run the sessions only once C exists.** *Recommended:* yes; an A-and-B1-only session can't answer the outcome
   table's C rows. *Default:* `--pilot-pack` builds without C (`--no-c`) for the build side's checks; the sessions
   wait for C.
10. **Home Morning at 92 bpm in F major; the Table at 112 bpm in A dorian.** *Recommended:* as written (Home and the
    alley share a key family and can share a tempo grid). *Default:* as written; changed only after the sessions.

---

## 11. Not determined from the code, and not verified

- **Today's A at the end of a duel** is read from code, not run: the music state freezes once there's a winner
  (`DuelController.cs:3193`), so the heartbeat seems to carry on until the results screen; whether the results screen
  counts as a menu (and switches to `menu`) wasn't traced. Part (b) traces `BoardFx` and the results screen and records
  what A's sequence does in `pack-report.txt`.
- **Today's layer fade time** taken as 1 s from the audit; the `layerSpeed` constant in `Sounds.cs` wasn't read.
- **Unity and the new engine files:** the `.meta` files are hand-made; whether Unity accepts them in the local package
  wasn't checked (nobody opens Unity in S3; the next Unity run will show it).
- **The generator's output** (format, rate, length, whether it can make stems): unknown; the WAV reader and the ffmpeg
  path cover the likely cases.
- **Cross-platform hashes:** appendix A is valid on this Mac only (3.4).
- **The NAS:** its address, share type (SMB mount or ssh) and whether it keeps timestamps: unknown; the settings file
  carries them. `audio-sync.ps1` can't be run here (no pwsh, no robocopy).
- **The originality check** covers our own themes and the obvious risks I could recall (2.7). It can't cover the
  world's music.
- **Nothing was heard.**

---

## Appendix A: render hashes of today's audio (the fixture's content)

Measured 2026-12-26 on this Mac (Apple silicon, .NET 7) from `audio-pilot` at `6674b5c`, before any S3 code, by a
scratch program outside the repository: SHA-256 as in 3.4, first 16 hex characters. Themes at transpose 0, with the
loop length in samples. Two runs gave identical output. `src/Ygo.Harness/fixtures/audio-render-hashes.txt` holds these
lines with a `#` header saying how they were made.

```
theme duel c90e8bf515680cb7 1435118
theme beginner 878f8eec9b58bf7d 1209600
theme novice cdc45e310877e179 1344000
theme intermediate f3d64a1c77777b47 1176000
theme advanced 360b7fb9e8492291 1411200
theme expert 9e37b686513d05f5 1114105
theme master cc499553313fd9ef 1693440
theme gauntlet 8deb325781f08ac8 1058400
theme tagcup 7f1b25d4a2c92f96 1245176
theme ines 08f2c54b6cc554fe 1512000
theme nocturne b93db425a6401e25 1840695
theme ilse 22f74c63b9dab01e 1840695
theme rhea 0501bedfdb436f9b 1128960
theme vera eef229a26cafada9 1128960
theme seraph 2ee67a6ac9f5f637 2016000
theme alley 530be5a59b295e5b 1801531
theme orvel 14b7693d785f19a1 1568000
theme nyx c9b459f046aa8257 2171076
theme no-limits b3f3a5dd4b9641c7 1764000
effect draw cecc91ce49dc4136
effect shuffle e20f9ab6e9141f60
effect move c8bb5bce35cf97e7
effect place 6057e9969ab14004
effect flip d9a5410066e0a7b1
effect summon 9da83b4e7e2bf459
effect special 0abcfe1da49ef386
effect summon_big 16c02f728cef1084
effect activate 81e878d86ad5b5e6
effect negate_effect cb2d64db67b94292
effect negate 5bda388a7f1f1001
effect attack 80ad89410d3455ea
effect impact e6dcbeb4826870a7
effect destroy 9bed9110f623882e
effect damage d0f74a7d3d1470ec
effect damage_big 9d4af66620a31b90
effect recover 6d27107e876953a5
effect cost 38c6e4063eaf315b
effect lp_tick f99b2f033aeb0d11
effect turn 8b058ff30750a535
effect win 6933887ac22c62b7
effect lose 7fb3a48da025e3bc
effect click f84b9ccb7f56c6ba
effect hover d1ece09dc3df4cc9
effect error 7f6f156596cf3669
effect pack_tear 74d1ff1294c50137
effect rare 7625845c26e0db3c
effect burst c316b69cc8e43185
effect dp b7490cdbe1d5fda6
effect level_up fa1df01ba68756f3
effect prize_secret 34de946080b91938
effect prize_ghost 961981e811380bbe
effect prize_starlight 2d14211845279aad
effect prize_ping 12b22db8b58e6997
effect prize_glint 1f08da2e9c1ba56d
effect token 34fe8971c22994c0
effect coin_spin 7b6487eda8c8dd43
effect coin_land d80fbc65e939ad05
effect phase d37b19192c04e227
effect set b8fbfefcbdd092ee
effect banish 8d1db616989169cb
effect chain_resolve 144265b05b162f8c
effect draw_game b35b1ce6cb8807d5
effect pageturn bf0910ce89e13208
effect pageturn_2 95ffd58cbf6d6ec0
effect pageturn_3 f75c96641bcd11d3
effect pageturn_fast d560d4bdf857d64d
effect pageturn_fast_2 cc5aa8008fad515e
effect stamp 5f1085ee5dc37146
music menu 8bb862d6e62372ce
rain ff0481f3603bdd87
```
