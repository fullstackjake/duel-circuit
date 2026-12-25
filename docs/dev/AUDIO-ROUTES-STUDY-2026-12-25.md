# Audio routes study: how Duel Circuit could make new music and sound (2026-12-25)

A study, not a build. No code, assets or other docs changed. Nothing was downloaded, nothing was heard, the game and
Unity were not run. Written by a Game Audio Engineer agent (Opus).

**The question.** The owner wants to redo the game's music and sound. Today every sound and every track is synthesized
in C# at startup and no audio files ship. Which way of making the new audio should the game take?

**Read with:** [PRODUCTION-REVIEW-AUDIO-2026-11-20.md](PRODUCTION-REVIEW-AUDIO-2026-11-20.md) (what the synth lacks),
[AUDIO-PASS-1-SPEC-2026-11-20.md](AUDIO-PASS-1-SPEC-2026-11-20.md) (the mixer, the limiter and the checks, as built),
and the two studies written beside this one: `AUDIO-AUDIT-2026-12-25.md` (what plays today) and
`AUDIO-CONTENT-MAP-2026-12-25.md` (characters, modes and events).

**Licensing is not legal advice.** Every licensing claim below links its source. Where a source was secondary, or a
term could not be read in full, it says **UNCERTAIN**. Terms change: each link was read on 2026-12-24/25.

## What the game has today (the facts the routes must fit)

- **Effects:** about 50 named effects in `Sfx.Effects` (`src/Ygo.Engine/Audio/Sfx.cs`), each a `Func<float[]>`: mono,
  44.1 kHz, built into a Unity clip at startup (`Sounds.Build`, `unity/Assets/Scripts/Sounds.cs`). Oscillators are
  naive square and saw (`Osc`), so they alias. Noise has a fixed seed. The only space is a one-tap `Echo`.
- **Music is already data-like.** Each of the 19 themes in `Sfx.Themes.cs` is a `Theme` record: tempo, key, a chord
  string (`"Am | F | C | G"`), a melody string (`"E5:1 G5:1 C6:2"`), a voice, a groove name and a bass pattern. The
  menu loop is one more `Song`. That is a small score format already. It has no sections: each theme is one 16-bar
  loop of 24 to 49 s.
- **The reactive system** (`Sounds.cs`, `LayerTargets`): every theme renders seven layers of exactly the same length
  (`bed`, `drums`, `lead`, `drive`, `dread`, `hope`, `lethal`) that start on the same DSP sample and crossfade by
  volume. `lead` (the boss's tune) comes in with their ace; `drive` plus `dread` or `hope` at low LP; `lethal` (a
  heartbeat alone) while a lethal attack is pending. A sting on the versus screen ducks the menu music to 0.35. Boss
  themes end with their own victory or defeat ending, rendered from the theme's first bar in its key. The everyday
  theme carries on under `win`/`lose`, which are pitched to the music's key (`Sfx.Tuning.cs`, `KeyRatio`), as are the
  chain steps and prize chimes.
- **Transposition is free today.** `Sfx.Render(theme, transpose)` renders any theme in any key. The 38 boss duels use
  35 distinct theme-and-key pairs from 19 themes (`--boss-music`, EVIDENCE-2026-11-21). A file-based route loses this.
- **Memory:** a theme is "tens of MB" (comment in `Sounds.Prepare`): 7 layers x about 40 s x 44.1 kHz mono is about
  25 MB at 16-bit, 49 MB as float. One boss theme is kept beside the everyday one.
- **Checks that exist because nobody can listen:** harness `--audio-check` (BS.1770 loudness meter in `Loudness.cs`,
  peaks, seams, layer lengths, family loudness rules, the limiter, aliasing and small-speaker warnings, a baseline in
  `fixtures/audio-baseline.txt`), `--export-sounds` (WAV renders and a demo tour), `--boss-music`; app `-soundcheck`
  (51 steps) and `-musiccheck` (20 steps), both run with `-mute`, which zeroes output after the limiter so levels are
  still read; the sound log (`Sounds.Log`: name, group, volume, pitch, played or why not).
- **Mods:** `docs/MODDING.md` covers decks, ban lists, portraits, card backs, mats, map pictures and text data. There
  is no audio mod slot today. A modder cannot change any sound without rebuilding the game.
- **Build:** the Mac app in `build/unity` is 633 MB. `unity/Assets/StreamingAssets` is 7.5 MB.

## The comparison

| | 1. Better synth in code | 2. Code scores + sampled instruments | 3. Audio files for music, code for effects | 4. Audio files for everything | 5. Recommended hybrid: scores rendered to stems at build time, OGG slot per theme |
|---|---|---|---|---|---|
| **Quality ceiling, music** | Polished retro synth: a good 16-bit console or modern chiptune-plus sound | Sequenced game score of the PS1/GBA-to-PS2 kind: real instrument colours, not a recording | As good as the source: up to fully produced modern tracks | Same as 3 | Route 2's sound everywhere; Route 3's ceiling for any theme where the owner drops in a file |
| **Quality ceiling, effects and UI** | High for UI and stylized effects (synth suits them) | Same as 1 | Same as 1 | Higher for physical foley (cards, paper), lower consistency | Same as 1, plus optional CC0 or self-made foley layers |
| **Reactive music kept** | All of it, unchanged, plus sections | All of it, plus sections | Most of it, if stems are delivered to a spec; transposition lost; key must be declared | Same as 3; tuned effects become pitch-shifted files | All of it; transposition costs one render per key at build time |
| **Who makes it** | Agents write scores and DSP; owner listens | Agents write scores and the sampler; owner listens; sample bank chosen once | Owner (or a composer, or an AI tool driven by the owner) makes and edits every track; agents integrate and measure | Owner or libraries for every sound; agents integrate | Agents write scores; owner listens; owner may add files later |
| **Licensing risk** | None new | Low: one CC0 bank, credited | Medium to high: AI terms, AI copyright, library credits per track | Highest: about 60 effects plus tracks to source and credit | Low (as 2); per-file risk only where a file is added |
| **Build size added** | 0 | About 10-40 MB of samples (estimate) | About 100-300 MB (stems as Vorbis; estimate) | About 110-320 MB | About 150-300 MB of rendered stems, or 10-40 MB if rendered at runtime (see costs) |
| **Runtime memory** | Grows with longer scores (renders in RAM) | Same as 1 | Small (streamed) | Small | Small (streamed) |
| **Work to build (agent-days)** | 12-16 | 16-22 | 6-9 to integrate | 9-13 to integrate | 18-24 |
| **Work per new track** | 1-2 agent-days + owner listen | 1-2 agent-days + owner listen | 1-3 owner hours of tool/DAW work + 0.5 agent-day to check | Same as 3 | 1-2 agent-days + owner listen, or a file as in 3 |
| **Moddable** | Yes, if scores move to text files | Yes, scores and instrument files | Yes, easiest: drop in OGG | Yes, easiest | Yes, both: a score or an OGG per theme |
| **What would make me drop it** | The owner hears the polished pilot and still finds it cheap | The CC0 bank's instruments don't blend; the pilot sounds worse than synth | No source of licensable, original, loopable stems at the owner's time budget | The tuned and chained effects lose their musical fit | The build-time render or the 150-300 MB size is refused |

Agent-day figures are estimates from the size of `Sfx*.cs` and `Sounds.cs` and the costs recorded in the 2026-11-20
review (its M5, M6, B1, B3). Sizes are arithmetic, not measured builds. Nothing here was profiled on a Steam Deck.

## Route 1: stay in code, better synth

**What it is.** Keep `Sfx` and add what the review found missing:

- Band-limited oscillators (PolyBLEP square and saw) to remove the measured aliasing (`dp` alias at -25 dB).
- Two or three new voice types: 2-operator FM (bells, electric piano, brass bite, bass), a small wavetable voice
  (single-cycle tables in code), and a Karplus-Strong pluck (guitar and harp-like).
- An algorithmic reverb (Freeverb-style comb and all-pass network) and a chorus, as sends. Stereo output with panning
  by layer and by board side (the review's M4).
- Drum synthesis: a pitched kick with a click layer, a snare from tone plus band-passed noise, metallic hats from six
  square partials, toms. Seeded noise per take so hits vary.
- A small-speaker layer (saturated harmonics at 100-300 Hz) under the heavy hits (the review's finding 11).
- **Sections in the score:** intro, A, B, bridge, tension, finale, each a chord and melody block; the game chooses the
  next section at a bar line (`PlayScheduled` on the bar). This is the review's B3.
- **Scores out of C# into text files** (for example `campaign/music/<theme>.txt`, in the `Theme` record's existing
  syntax plus a `section:` line). They become content, which also makes them moddable.

**Quality ceiling.** Menu music: pleasant, characterful, clearly synthetic. Duel themes: a good retro-console sound;
the tunes carry them. Boss themes: energetic and distinct, but brass, choir and strings will read as synth
imitations. Stings and endings: good; short synthetic gestures work well. Interface sounds: as good as any route.
Synthesis is the natural tool for clicks, ticks and chimes.

**Reactive music.** Kept in full and improved. Layers are rendered from the same score, so they stay sample-aligned.
Sections add horizontal re-sequencing on top of today's vertical layers. Keys are known by construction, so tuned
effects, chain steps and endings stay in key. Transposition stays free.

**Who makes it and how it's checked.** Agents write the DSP and the scores. The owner listens.

- By numbers: everything `--audio-check` checks today (loudness per family, true peak, seams, equal layer lengths),
  plus aliasing below -50 dB (Goertzel, already a warning), the 150 Hz high-passed loudness rule, reverb tail length
  and decay (RT60 from the impulse response), stereo correlation (no phase cancellation in mono), section boundaries
  on bar lines (`-musiccheck` can assert the change lands within a few ms of a bar), determinism (two renders hash the
  same). Key and tempo are exact by construction.
- By ears only: whether a tune is catchy, whether it tires after 30 minutes, whether a melody accidentally echoes a
  known tune (the 2026-11-20 review flagged this for the existing tunes too), whether the mix is balanced, whether
  the FM brass is acceptable or embarrassing.

**Licensing.** No change. Code under AGPL-3.0-or-later, as `LICENSING.md` says today. If scores move to text files,
add a `LICENSING.md` row for them under CC BY-SA 4.0 (they are content, like `campaign/`). Nothing goes in
`THIRD_PARTY_NOTICES.md`.

**Costs.** Build size: 0. Memory: grows with length and stereo. A 2.5-minute sectioned theme, 7 layers, stereo, 16-bit,
is 150 s x 44,100 x 2 channels x 2 bytes x 7 = **about 185 MB**; mono about 93 MB. That is too much to hold two of.
Mitigations: stereo only for `bed` and `lead`; render sections on demand; or a real-time sequencer in
`OnAudioFilterRead` instead of pre-rendered clips (low memory, more CPU, harder to keep deterministic). Load time:
renders today take 0.5-1.3 s per theme on the Mac off the main thread (review section 9); reverb and FM could make it
2-4x that (estimate). The Steam Deck's CPU is slower per core than an Apple-silicon Mac; renders must stay on a worker
thread and start at the versus screen, as they do now. Build work: DSP polish 3-4 agent-days (review M5), FM,
wavetable and pluck voices 2, reverb, chorus and stereo 2, sections and bar-line switching 5-8 (review B3), text
scores and loader 1. About **12-16 agent-days**. Per new track: 1-2 agent-days plus an owner listening pass.

**Moddability.** With text scores: a modder can write or replace a theme in a text file. Without them: no.

**Risks.** The ceiling is the risk: no amount of polish makes FM brass sound like a brass section. The agent cannot
hear its own mixes, so errors in voicing and balance survive until the owner listens. **Drop it if** the owner hears a
polished pilot and still finds the sound cheap.

## Route 2: code-played scores with sampled instruments

**What it is.** Route 1's score format and DSP, plus a small sampler: each instrument is a set of short recorded notes
(one or two velocity layers, a note every 3-4 semitones, loop points for sustained ones), pitched to the score's
notes, with an envelope and the same reverb. Drums become samples too. Synth voices stay available beside the samples.

**Where samples could come from.**

- **VSCO 2 Community Edition** (Versilian Studios): strings, brass, woodwinds, keys and percussion. Its GitHub
  repository is labelled **CC0-1.0** ([github.com/sgossner/VSCO-2-CE](https://github.com/sgossner/VSCO-2-CE)). Size not
  shown there; a subset is assumed below. The license file itself was not opened: **check it before use**.
- **Samples we make ourselves:** our own synth rendered into notes (a sample bank that is just Route 1 baked), or notes
  the owner records (a guitar, a voice, a pen tap, card foley). Ours, under CC BY-SA 4.0.
- **Freesound** sounds under CC0 or CC BY, one by one. Freesound now offers CC0, CC BY and CC BY-NC; older sounds may
  still be under Sampling Plus ([Freesound FAQ](https://freesound.org/help/faq/)). Only CC0 and CC BY are usable here.
- **Avoid:** GeneralUser GS. Its license is permissive for music-making, but its author says he cannot be sure where
  every sample came from ([license on ScanCode LicenseDB](https://scancode-licensedb.aboutcode.org/generaluser-gs-2.0.LICENSE),
  [author's 2009 mailing-list note](https://lists.gnu.org/archive/html/fluid-dev/2009-09/msg00000.html)). Other free
  General MIDI banks were not checked; treat their provenance as **UNCERTAIN** until each is read.

**Quality ceiling.** Menu music: warm and convincing (piano, strings, a soft pad). Duel themes: a band or orchestra
sound like a late-1990s to early-2000s game score. Boss themes: brass, choir-like pads and timpani carry weight; better
than Route 1 by a clear step. Stings and endings: good (a brass hit and timpani roll beats a synth sweep). Interface
sounds: as Route 1. The ceiling is set by the bank (a free CC0 bank is decent, not top tier) and by arrangement
craft, which the agent does blind.

**Reactive music.** Kept in full, as in Route 1. Transposition is free (samples are pitched per note; large shifts
change timbre a little, so keep each instrument within a few semitones of a recorded note).

**Who makes it and how it's checked.** As Route 1, plus once: the sample bank is chosen, trimmed and normalised.

- By numbers: as Route 1, plus each sample's loop seam (no jump at the loop point), each note's pitch (an
  autocorrelation pitch estimate within 5 cents of its file name), level matching between layers of the same
  instrument (loudness within 1 LU), no clipping when the densest chord plays.
- By ears: whether the instruments blend, whether the sampled brass sounds stiff, everything listed for Route 1.

**Licensing.** CC0 needs no credit by law, but the project credits everything. Add a `THIRD_PARTY_NOTICES.md` section
(source URL, pinned version or commit, license, what we trimmed and resampled, "ships in the game: yes, as OGG under
`StreamingAssets/instruments/`") and a summary row. Add a `LICENSING.md` row: "Instrument samples: CC0, see
THIRD_PARTY_NOTICES". For any CC BY sound: credit by title, author, source and license (the "TASL" practice in
[Creative Commons' recommended practices](https://wiki.creativecommons.org/wiki/Recommended_practices_for_attribution)),
in `THIRD_PARTY_NOTICES.md` and on the About screen. CC BY material can go into a CC BY-SA work
([CC FAQ](https://creativecommons.org/faq/)). CC BY-NC and ND cannot: our content license lets others use it
commercially and change it, which NC and ND forbid ([CC license compatibility chart](https://creativecommons.org/faq/#can-i-combine-material-under-different-creative-commons-licenses-in-my-work)).

**Costs.** Build size: a trimmed bank of about 15-25 instruments, one or two velocity layers, a note every 3-4
semitones, as Vorbis: **about 10-40 MB** (estimate; VSCO 2 CE's full size was not read). Memory: samples in RAM
(tens of MB) plus rendered music, as Route 1 (the 185 MB problem stays). Load time: rendering from samples is cheaper
per voice than FM synthesis; reverb dominates. Steam Deck: as Route 1. Build work: Route 1's DSP minus the FM voices
(they become optional), plus a sampler (key zones, loop points, envelopes, a tiny instrument file format) 3-4
agent-days, bank selection and preparation 2 (needs the owner's go-ahead to download), converting the 19 themes to
the new format 2-3 (mostly automatic). About **16-22 agent-days**. Per new track: as Route 1.

**Moddability.** Scores are text; instruments are a folder of OGG files plus a text file. A modder can add a theme, an
instrument or both.

**Risks.** A free bank's instruments may not blend, and the agent can't hear that. The memory problem of long
pre-rendered sections stays unless rendering moves to build time (Route 5). **Drop it if** the owner hears a
two-theme pilot and prefers the synth, or if the chosen bank's license turns out not to be CC0.

## Route 3: audio files for music, code for effects

**What it is.** Each theme becomes a set of OGG Vorbis files: one stem per reactive layer, all the same length, each
looping on a bar line, plus a sting, a victory and a defeat ending. A manifest per theme gives tempo, bars, key and
which file is which layer. Unity plays them as streamed clips started on the same DSP time, as it starts layers today
(`NewTrack`, `PlayScheduled`). Effects stay synthesized (Route 1 polish recommended anyway).

**Where tracks could come from.**

- **The owner**, in a DAW, from scratch or around an AI draft.
- **An AI music tool.** Terms as of late 2026:
  - **Suno.** Terms effective 2026-09-03. Free plan: personal, non-commercial use only; Suno keeps ownership. Pro and
    Premier: Suno assigns its rights in output to the user, for songs downloaded within the plan's monthly allotment,
    and "makes no representation or warranty to you that any copyright will vest". Suno keeps a perpetual,
    sublicensable license to all output. Users may not use output to train other AI models
    ([Suno terms](https://suno.com/legal/terms), [Suno help: ownership](https://help.suno.com/en/articles/2416769-do-i-own-the-songs-i-create-with-suno),
    [Suno help: download changes](https://help.suno.com/en/articles/13614785),
    [Suno blog on the change](https://about.suno.com/blog/suno-updates-tos)).
    **Free-plan output cannot ship here:** CC BY-SA 4.0 lets anyone use the game's content commercially, which a
    non-commercial license can't grant. Paid-plan output can ship as far as Suno's terms go.
    Training data is in dispute: Warner settled with Suno in November 2025
    ([Bloomberg Law](https://news.bloomberglaw.com/litigation/warner-music-settles-lawsuit-with-ai-music-startup-suno));
    UMG's and Sony's US suits appear to be ongoing ([Music Business Worldwide](https://www.musicbusinessworldwide.com/suno-fights-to-keep-warner-music-settlement-terms-away-from-umg-and-sony/),
    **UNCERTAIN**: no current docket read); and in Germany, the Munich Regional Court held on 2026-07-31 that Suno's
    model stored protected songs and that making them available through outputs infringed, a ruling not yet final
    ([CMS case tracker](https://cms.law/en/deu/publication/artificial-intelligence-and-copyright-case-tracker/germany-gema-v.-suno-31-july-2026)).
  - **Udio.** After its settlement with UMG in October 2025, Udio cut off downloads and moved to a "walled garden"
    ([Bloomberg](https://www.bloomberg.com/news/articles/2025-10-30/ai-firm-udio-angers-users-with-universal-deal-restricting-songs),
    [AP via Yahoo](https://www.yahoo.com/news/articles/ai-song-generator-udio-offers-132621881.html)). Its 2026 terms
    were not found: **UNCERTAIN**. Treat Udio as unable to supply files for the game.
  - **ElevenLabs (Eleven Music).** Music terms last updated 2026-10-09. "You retain any and all rights in and to your
    Input and Output." Every self-serve plan allows "online and offline commercial use, except film, TV, radio, &
    Studio Games"; the free plan cannot download and needs an "Eleven Music" credit; Starter and up can download.
    "Studio Games" are games "commercialized by sale, advertising, or other monetization", and exclude "Indie Games".
    Output may not be used to build a "Music Library" made available for third parties to use or incorporate
    ([ElevenLabs music terms](https://elevenlabs.io/music-terms)). Trained on licensed material through deals with
    Merlin and Kobalt ([Music Business Worldwide](https://musicbusinessworldwide.com/eleven-music-new-ai-rival-to-suno-launches-with-merlin-kobalt-licensing-deals-in-the-bag)).
    **UNCERTAIN:** Duel Circuit is never monetized, so it reads as outside "Studio Games", but the "Indie Games"
    definition was not read; and whether CC BY-SA files in a public repository count as a "Music Library" is open.
    Ask ElevenLabs in writing before relying on it.
  - **Stability AI (Stable Audio).** "As between you and Stability, you own outputs", under the Community License for
    those under USD 1M revenue; the license page names Stable Audio 3.0
    ([Stability license](https://stability.ai/license), [terms of service](https://stability.ai/terms-of-service)).
    Stability says Stable Audio 2.5 is trained on a licensed dataset
    ([announcement](https://stability.ai/news/stability-ai-introduces-stable-audio-25-the-first-audio-model-built-for-enterprise-sound-production-at-scale)).
    Which version's terms apply to which product: **UNCERTAIN**.
  - **Google Lyria.** Commercial distribution of output is unanswered in Google's own developer forum
    ([thread](https://discuss.ai.google.dev/t/commercial-distribution-and-licensing-rights-for-lyria-3-5-generated-music/203822));
    preview products may not be used in production ([Google Cloud preview terms](https://cloud.google.com/terms/genai-preview-products)).
    **UNCERTAIN**; don't use until Google answers.
  - **AIVA.** Secondary sources agree only the Pro plan transfers copyright and the free plan needs a credit and is
    non-commercial ([Toolradar summary](https://toolradar.com/tools/aiva/pricing)); AIVA's own page could not be fetched:
    **UNCERTAIN**. Useful because it exports MIDI, which fits Routes 2 and 5.
  - **ChatGPT.** No released OpenAI audio music generator was found; reports describe one in development
    ([Digital Music News](https://www.digitalmusicnews.com/2025/10/27/openai-music-tool/)). ChatGPT can write chord
    progressions and melodies as text, which is Route 1 or 2 work, not Route 3.
  - **Copyright in AI output.** The US Copyright Office's Part 2 report (January 2025): purely AI-generated material
    is not protected; prompts alone generally aren't enough; human selection, arrangement and changes can be
    ([Copyright Office](https://www.copyright.gov/newsnet/2025/1060.html), [report hub](https://www.copyright.gov/ai/)).
    CC licenses only operate where copyright exists ([CC FAQ](https://creativecommons.org/faq/)). So an AI track may
    ship with no copyright at all, as `LICENSING.md` already says of the AI-made portraits.
- **CC0 or CC BY library tracks** (OpenGameArt, Freesound, others), one by one, each with its source recorded. They
  rarely match each other in sound, and almost never come as layer stems.

**Quality ceiling.** Menu music: as good as the source; produced AI or library tracks can sound like a finished
record. Duel themes: high, if the stems are delivered to spec; otherwise the reactive layers fall back to one mixed
loop. Boss themes: high, but each AI track is a separate draw, so a set of 19 is hard to keep consistent. Stings and
endings: fine as files, but each must be made per theme. Interface sounds: unchanged (synth).

**Reactive music.** Kept only if every theme is delivered as stems on a strict spec: same length, same start, bar-line
loop, a fixed layer list (`bed`, `drums`, `lead`, `drive`, `dread`, `hope`; `lethal` can stay a synthesized heartbeat
in code). AI tools give a full mix; stem separation afterwards gives stems that don't loop cleanly and bleed into
each other, so a DAW pass by the owner is needed per track. Sections (horizontal re-sequencing) need cue points in the
manifest. Transposition is lost: today's 35 theme-and-key pairs need separate files, or each boss gets one track in
one key (pitch-shifting a file changes its tempo in Unity unless a pitch-shift effect is used, which colours the
sound). Endings in key: the manifest must declare the key; a chroma estimate can check it. Ducking and the pause dip
work as today (they are volume).

**Who makes it and how it's checked.** The owner, or a composer, or the owner driving an AI tool. Agents integrate and
measure. By numbers: integrated loudness per stem and for each allowed mix (the existing meter), true peak, stem
lengths equal to the sample, loop seam (end-to-start sample jump and spectral continuity), length equal to bars x
60/BPM x 4 (catches wrong tempo), tempo by onset autocorrelation, key by chroma profile (a check of the manifest, not
proof), spectrum and the small-speaker rule, mono compatibility. By ears: everything musical, plus the originality
question: an AI track can echo an existing song or an official game's music, and no number can rule that out. The
GEMA ruling above is about exactly that kind of reproduction.

**Licensing: what goes in the files.** `LICENSING.md`: a row per source type, for example "Music made with
<tool> (<plan>), <dates>: may have no copyright; where we hold rights, CC BY-SA 4.0", and "Library tracks: their own
licenses, see THIRD_PARTY_NOTICES". `THIRD_PARTY_NOTICES.md`: one row per track or per tool: title, author or tool,
source URL, license or terms version and date, plan used, what we changed, credit wording the terms require (for
example "Eleven Music" on that plan). Keep each AI track's prompt, date and plan in `docs/dev/` as a provenance
record. Note also that CC BY-SA 4.0 treats music "synched in timed relation with a moving image" as an adaptation
([CC BY-SA 4.0 legal code, section 1(a)](https://creativecommons.org/licenses/by-sa/4.0/legalcode.en)): a third-party
CC BY-SA track used in the game is fine (our content is CC BY-SA too), but a CC BY-NC one is not.

**Costs.** Build size: stems at about 1 MB per stereo minute (Vorbis about 128 kbps): a 2-minute theme with 6 stems
plus endings is about 13-15 MB; 19 themes and the menu-side tracks come to **about 100-300 MB**, more if each boss key
is its own file. Against today's 633 MB app that is +15-50%. Memory: small if streamed (Unity's Streaming load type).
Load time: near zero (no render). Steam Deck: six or seven Vorbis streams at once is light decode work, but reading
seven files at once from the Deck's storage was not tested. Build work: a manifest format, a clip-theme path in
`Sounds.cs` beside the synthesized one, runtime loading from `StreamingAssets` and `mods/` (Unity's
`UnityWebRequestMultimedia.GetAudioClip` loads OGG at runtime; not tried in this project), checks in `--audio-check`
for files: about **6-9 agent-days**. Per new track: 1-3 hours of the owner's tool and DAW time, then half an agent-day
to measure, wire and baseline.

**Moddability.** The easiest of all: `mods/music/<theme>/<layer>.ogg` plus a manifest, following the portraits'
"your file wins" rule.

**Risks.** Licensing and originality can't be checked by an agent. The owner's time becomes the bottleneck. AI
terms change every few months (Suno's in September, ElevenLabs' in October 2026). A set of AI tracks may not sound like
one game. **Drop it if** no source gives licensable, original, loopable stems within the owner's time.

## Route 4: audio files for everything

**What it is.** Route 3, plus every effect as a file.

**Quality ceiling.** Physical sounds (card slides, paper, packs, coins, stamps) can sound more real from recorded
foley. Musical effects (summon chords, chain steps, prize chimes, win and lose) gain little over synthesis and must be
re-made per key or pitch-shifted, which shifts their length and timbre.

**Reactive music.** As Route 3. The tuned effects (`TunedRoots`) and chain steps keep working by pitch, but pitch-
shifting a recorded sound by up to six semitones is audible.

**Who makes it and how it's checked.** The owner or libraries for about 60 effects. The existing checks keep working
on files (the baseline, families, peaks), and the sound log is name-based, so `-soundcheck` still runs. Variation (two
or three takes) multiplies the sourcing work.

**Licensing.** About 60 effects, each needing a source and a credit if CC BY. The highest bookkeeping of any route.

**Costs.** Effects add about 5-20 MB. Build work: Route 3 plus 3-4 agent-days for effect files, takes and tuned
pitching: **about 9-13 agent-days**, plus the owner's sourcing time.

**Moddability.** Easy, as Route 3.

**Risks.** Gives up what synthesis does best (UI, tuned and chained sounds) for little gain. **I would not take it.**
A few recorded foley layers mixed under synthesized effects (Route 5) get the physical part without the rest.

## Route 5 (recommended): scores rendered to stems at build time, with an OGG slot per theme

**What it is.** Author music as Route 2 (text scores, a CC0 sample bank, Route 1's polished synth voices beside it).
Play it as Route 3 (streamed stems). The bridge is a build step:

1. Scores live as text (`campaign/music/<theme>.txt` or similar): sections, chords, melody, instruments per layer.
2. The harness renders every score, and every boss key it is used in (`BossMusic.All`), to stereo WAV stems
   (`--render-music`), deterministic, with the existing seam and loudness checks.
3. Unity imports those WAVs and compresses them to Vorbis itself (import settings: Vorbis, Streaming), so no outside
   encoder is needed. The rendered stems are build output (not committed), like the core library.
4. At runtime, `Sounds.cs` plays a theme from a manifest: stems, tempo, bars, key, section cue points. Ducking, the
   pause dip, endings and tuned effects read the manifest's key and tempo.
5. **An OGG slot per theme.** If `mods/music/<theme>/` (or a shipped folder) holds files with a manifest, they win.
   This is where an owner-made, composer-made or (if the owner allows) AI-made track goes, without code changes.
6. **Effects stay in code** with Route 1's polish (PolyBLEP, reverb send, small-speaker layer, seeded takes),
   optionally with a few CC0 or owner-recorded foley samples mixed in.
7. A runtime render fallback for modders' score files (renders as today, on a worker thread, shorter memory budget).

**Why it wins.**

- It is the only route that lifts the sound clearly (real instrument colours) while the agent can still make every
  track and prove most of it by numbers. The owner's time goes to listening, not producing.
- It keeps every reactive feature: layers, sections at bar lines, the ace's tune, the heartbeat, endings and effects
  in the music's key, every boss's key.
- It removes the memory problem of long sections: stems stream instead of sitting in RAM as floats.
- Licensing stays as clean as today: our scores (CC BY-SA 4.0), our code (AGPL), one CC0 bank credited.
- It leaves the door open for Route 3 track by track, with no rework.

**Costs.** Build size: rendered stems, about 150-300 MB with every boss key (estimate; fewer keys or 96 kbps Vorbis
roughly halve it); the sample bank (10-40 MB) is needed only by the build and by the runtime fallback. Memory: small.
Load time: none for shipped music. Steam Deck: streaming only, as Route 3. Build work: about **18-24 agent-days**:
Route 1's DSP polish (3-4), sampler and bank (5-6), sectioned score format and converter (3-4), build-time render and
Unity import (2-3), manifest player with section switching on bar lines (4-5), the OGG slot and mods docs (1), checks
(1-2). Per new track: 1-2 agent-days plus the owner's listening pass; or a file through the slot.

**Fallback: Route 1 alone,** with text scores and the same manifest player later. Take it if the owner's pilot
listening (below) prefers the polished synth, or if the sample bank fails its license check. It costs 12-16
agent-days and keeps the door open to the OGG slot.

**A pilot before the full build (about 3 agent-days).** Render the everyday duel theme and one boss theme three
ways (today, Route 1 polish, Route 2 with the CC0 bank), as WAV files from the harness, with a short listening guide.
The owner listens on speakers and headphones and picks. That decides between Route 5 and its fallback before most of
the money is spent. Downloading the bank for the pilot needs the owner's yes.

## Recommendation

Build **Route 5**: music written as text scores, played by a small sampler with a CC0 instrument bank and polished
synth voices, rendered to stems at build time and streamed, with an OGG slot per theme for any track the owner later
wants to make outside the game. Effects and interface sounds stay synthesized, with the band-limiting, reverb and
small-speaker fixes the November review listed. Start with a three-day pilot that renders two themes three ways for
the owner to hear; if the polished synth wins, fall back to Route 1 with the same text scores and manifest player.

## Questions only the owner can answer

1. **Which sound do you want?** A polished synth identity (Route 1), real instrument colours (Routes 2 and 5), or
   produced modern tracks (Route 3)? The pilot is the cheap way to answer.
2. **AI music: allowed at all?** The rule is "original, nothing copied". No agent can check an AI track for
   echoes of existing music. If yes: which tool and plan would you pay for? Suno's free plan and Udio are out; Suno
   Pro or Premier and an ElevenLabs paid plan are possible, ElevenLabs only after a written answer on "Studio Games",
   "Indie Games" and "Music Library".
3. **Your time per track.** Would you spend 1-3 hours per track in a DAW cutting stems and loops? If not, Route 3 is
   out except for single-loop menu tracks.
4. **Download size.** Is +150-300 MB acceptable? If not: fewer boss keys (one key per theme), lower bitrate, or
   runtime rendering with shorter themes.
5. **Boss keys.** Keep the 35 theme-and-key pairs, or give fewer bosses their own key?
6. **The sample bank.** May an agent download VSCO 2 Community Edition (CC0) for the pilot? Credit it on the About
   screen as well as in `THIRD_PARTY_NOTICES.md`?
7. **Mods.** Should modders be able to replace music and effects (`mods/music/`, `mods/sounds/`)? Recommended yes for
   music; effects later.
8. **The listening pass.** Every route needs your ears. Will you do a 20-minute pass after each music stage?

## Not verified

- **Nothing was heard.** Every quality judgment is an informed expectation, not a measurement.
- **No sizes or timings were measured.** Build sizes, memory and render times are arithmetic and estimates. The Steam
  Deck was not tested at all. Today's render times are from the 2026-11-20 review.
- **VSCO 2 CE:** license read from the GitHub page's label, not the license file; its size was not read.
- **AI tool terms** were read from their live pages on 2026-12-24/25 where possible; Udio's 2026 terms, AIVA's own
  page and Google Lyria's commercial terms were not found. The Suno lawsuits' current status comes from news reports.
- **Unity:** runtime OGG loading with `UnityWebRequestMultimedia.GetAudioClip` and seven sample-aligned streamed
  clips were not tried in this project. Unity's Vorbis import of harness-written WAVs was not tried.
- **Not legal advice.** The open licensing points (AI copyright, ElevenLabs' definitions, CC0 bank provenance) should
  be settled before any third-party audio ships.
