# Duel Circuit audio routes — independent counterpoints and proposed pilot

**Date:** 2026-12-25  
**Author:** ChatGPT  
**Companion to:** `AUDIO-ROUTES-STUDY-2026-12-25.md` (Claude's Game Audio Engineer study)  
**Status:** Technical review and decision proposal, not an implementation. No repository changes, asset downloads, audio generation, gameplay tests or listening tests were performed for this review.

## Executive position

Claude's study is unusually good at identifying the value in Duel Circuit's existing audio system. I agree that we should retain its reactive musical layers, tuned effects, synchronized starts, music state transitions, tests, and synthesized fallbacks. I would not replace that architecture with a collection of background MP3s.

Where I disagree is the sequence of investment. Route 5 is a defensible long-term architecture, but building a custom sampler, an expanded score language and a new instrument bank before auditioning modern production-quality music risks solving the wrong problem.

My recommendation is **Route 5A: source-agnostic audio playback first, selective modernization second**. Keep today's renderer. Establish a common asset contract for full mixes and genuinely synchronized stems. Pilot original generated music, the existing music, and a polished rendering of the project's existing score material side by side. Let the owner decide which is worth scaling.

This is not an argument that AI-generated music automatically sounds better, that it is legally risk-free, or that a generated full mix is equivalent to an adaptive game score.

## 1. Corrections and additions to the study

### 1.1 ChatGPT can generate actual audio in the current session

The Route 3 provider comparison says that no released OpenAI music generator was found and that ChatGPT is limited to text-based musical ideas.

That is no longer accurate for this specific environment. This ChatGPT session has access to **Sound**, an audio generation capability that produces instrumental music, sound effects and ambience as actual WAV files. It accepts a duration of up to 180 seconds per generation and supports descriptions of instruments, atmosphere, timing and musical progression.

This is a directly observed capability in this session, not a claim about universal availability, an API for third-party developers, or a public release date. It is not a claim that the engine can deliver true isolated instrument stems, exact BPM or key, deterministic note-by-note scores, or perfect loop boundaries.

**Consequence:** ChatGPT should be included as an additional candidate for Route 3 auditions. Jake does not need to buy a separate music subscription just to discover whether this style of generated audio is promising for Duel Circuit. The account's applicable product limits and terms still need to be observed.

The first test should be two or three short original instrumental candidates and a few high-impact effects, not a commitment to generate 44 production-ready tracks.

### 1.2 Current alternatives deserve a more nuanced comparison

| Source | Useful for | Important limitation |
|---|---|---|
| ChatGPT Sound | Original instrumental drafts, produced menu/scene loops, foley and stylized effects; WAV delivery | No verified native seven-stem export or exact musical alignment guarantee; rights and output suitability must be checked |
| Stable Audio | Full-mix and advertised multitrack generation; instrumentals and sound design | Multitrack does not necessarily mean usable adaptive layers; verify redistribution and downstream-reuse rights |
| Suno | Polished instrumental ideas and highly produced mixes; paid WAV downloads | Paid commercial rights do not prove copyright ownership, uniqueness, or compatibility with all downstream licensing requirements |
| AIVA | Editable musical arrangements and MIDI-based workflows; potentially useful with existing score tooling | Its official Pro plan offers full monetization and WAV exports; legal copyrightability and exact rights still need independent review |
| Owner/composer-created music | Coherent themes, controlled arrangements, exact musical requirements and intentional revisions | More skill/time or budget required |
| Existing project scores | Exact tempo, key, transposition and synchronized musical structure | Production quality depends on arrangement, instruments, renderer and mixing |

Stable Audio's current official pricing page explicitly advertises commercial licensing even on its free tier, plus full-mix and multitrack options. AIVA's official page is accessible and lists its Pro features, including high-quality WAV exports and full monetization. Neither claim constitutes clearance for redistributing the resulting files under the project's content license.

Sources: [Stable Audio pricing](https://stableaudio.com/pricing), [AIVA](https://www.aiva.ai/), [Suno commercial use](https://help.suno.com/en/articles/9601665), [Suno download formats](https://help.suno.com/en/articles/13926081).

## 2. Where I agree with Claude

- **Keep the seven-layer adaptive system.** As described by the study, `bed`, `drums`, `lead`, `drive`, `dread`, `hope` and `lethal` already respond to meaningful duel states. This is a competitive advantage, not technical debt that must be discarded.
- **Keep the exact-key path.** The existing 35 theme/key combinations and key-aware chain, reward and result effects have value. A finished audio file cannot automatically preserve them.
- **Keep synthetic UI and tonal effects where they work.** A precisely timed, pitch-aware interface chime can be more appropriate than a realistic recording.
- **Keep generated assets and shipped assets distinct.** Retain lossless masters, source provenance, import settings and build outputs separately.
- **Keep the numerical QA harness.** Extend `--audio-check`, `--export-sounds`, `--boss-music`, `-soundcheck` and `-musiccheck` instead of discarding them.
- **Listen before committing.** Loudness, peak levels and sample alignment are necessary checks, not evidence that the music is enjoyable.
- **Avoid copying official Yu-Gi-Oh! music, distinctive melodies, effects or recordings.** References should describe genre, pacing, instrumentation and gameplay function, not request reproductions.

## 3. My main counterpoints

### A. A production sound is a content decision, not an engine decision

A bespoke sampler can improve instrumental timbre and preserve the score format, but doesn't automatically improve arrangement, rhythm, production, musical identity or long-session listenability. Conversely, a beautiful generated track can be poorly suited to a long tactical duel.

I would not make the sampler a prerequisite for evaluating the latter. There is no listening evidence yet that its quality ceiling is the one Jake wants. First establish a measurable quality bar, using the existing game as the baseline.

### B. Not every track needs seven stems

The study correctly identifies the difficulties of converting AI full mixes into six or seven musically compatible layers. I disagree with treating that as a requirement for the entire soundtrack.

- Main menu, deck editor, shop, album, character scenes and results can generally begin with a full-mix loop or a short cue.
- Everyday and boss duels should retain adaptive layers where they add meaningful gameplay context.
- A full-mix duel theme can support a controlled subset of adaptive behaviors: ducking, transitions, non-tonal heartbeat and carefully chosen stings. It must not pretend to support missing tonal layers.
- An external full-mix replacement should not be blended blindly with the existing melody, dread or hope layers. Missing layers should be explicitly disabled or the existing theme used intact.

This avoids paying the cost of elaborate reactive authoring for scenes that do not benefit from it. A highly reactive duel score can coexist with a beautiful produced menu soundtrack in the same game.

### C. The current Unity player may already be enough

I previously suggested considering FMOD for adaptive music. After reading the study, I would **not recommend introducing FMOD as a prerequisite**. The described `Sounds.cs` architecture already starts layers on a common DSP time and reacts to gameplay. Replacing it could duplicate working logic, introduce another dependency and expand the test surface.

Unity's own [PlayScheduled documentation](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource.PlayScheduled.html) supports scheduling clips on a DSP clock and identifies buffering as a reason to schedule early. That is a good basis for a file-backed player.

FMOD should only be reconsidered if the project hits a documented limitation that the existing mixer cannot economically solve.

### D. Source separation is not equivalent to composing adaptive stems

Even where a provider advertises multitrack export, check whether those tracks share a genuine arrangement, timing grid, coherent musical key and usable isolated sources. Separating a stereo mix may introduce bleed, artifacts and reverb discontinuities. Generating six separate clips from similar prompts is even less reliable: they need not share tempo, phrasing, harmony or timing.

True vertical remixing needs stems designed to work together. A useful full mix should remain a full mix until a stem audition passes. Do not use artificial seven-layer completeness as a quality metric.

### E. Some cost and memory assumptions need a correction or a benchmark

At 128 kbps, one stereo stream uses about 0.96 MB per minute in decimal units. An illustrative two-minute theme with six music stems uses about 11.52 MB before additional cues and container overhead. Nineteen such themes cost approximately 219 MB; all 35 theme/key combinations cost approximately 403 MB. Seven stems would increase the latter figure to about 470 MB.

These are illustrative worst-case budgeting numbers for that fixed duration/bitrate; actual themes, silence, variable bitrate, mono/stereo choices and reuse change the result. A 96 kbps target uses 75% of a 128 kbps target's nominal data rate, so that change alone reduces nominal size by 25%, not half.

Likewise, streamed audio is not memory-free or necessarily instant to load. Seven simultaneous streams can incur buffering, read/decode overhead and allocation. Unity's [DownloadHandlerAudioClip.streamAudio documentation](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Networking.DownloadHandlerAudioClip-streamAudio.html) describes the need to ensure data is sufficiently available before beginning playback. An imported AudioClip and a runtime-loaded mod file are different paths and should be profiled independently.

Claude's agent-day totals, load-time estimates and Steam Deck expectations are planning hypotheses, which its study acknowledges. Benchmark a representative build before committing to a full conversion.

### F. Licensing must be checked at the asset level, not merely by provider

I agree strongly with the study's warning about AI copyright and the project's CC BY-SA policy.

OpenAI's general [Terms of Use](https://openai.com/policies/terms-of-use/) assign the provider's interest in output to the user to the extent applicable law permits, but explicitly caution that output may not be unique. This is not a warranty of copyright, originality, non-infringement, or exclusive rights. Confirm which terms apply to Sound and whether any additional feature-specific terms apply before shipping.

The [U.S. Copyright Office's January 2025 report summary](https://www.copyright.gov/newsnet/2025/1060.html) explains that copyright protection for generative-AI-assisted works depends on sufficient human-determined creative expression; prompting alone is generally insufficient. [Creative Commons' explanation of generative AI and CC licenses](https://creativecommons.org/2023/08/18/understanding-cc-licenses-and-generative-ai/) similarly distinguishes a person's licensable creative contributions from potentially uncopyrightable generated material.

Importantly, permission to monetize a game containing an asset is different from permission to redistribute its WAV/OGG in a public repository and allow third parties to modify, sublicense or use it commercially. A plan's marketing description cannot answer all those questions. A paid plan or rights assignment alone is therefore not sufficient to declare an asset CC BY-SA.

If the required downstream rights are unclear, the audio stays in a private audition folder, not in the distributed build or repository. Record the source, generation date, applicable terms/plan, attribution requirements, license decision, human edits, asset hash and decision owner. Where rights exist, license only the rights the owner actually holds. Keep third-party exceptions explicit; do not silently expand the project's licensing policy.

This is a technical risk assessment, not legal advice. Neither this review nor Claude's review constitutes clearance of any particular asset.

## 4. Proposed Route 5A: a source-agnostic pipeline

Give each theme a manifest with explicit capabilities. A new renderer is not required to establish this interface. Suggested conceptual fields:

| Field | Purpose |
|---|---|
| Theme ID and version | Stable reference; mod compatibility |
| Mode | Existing synthesized score, full mix, or synchronized stems |
| File paths and sample rate | Resolve and validate assets |
| Loop range | Explicit start/end in source samples; validate the actual imported playback behavior |
| BPM, meter and key | Optional when uncertain; required when tonal alignment or bar scheduling depends on them |
| Stem roles | Only the layers actually provided and approved |
| Cue points and transitions | Optional intro, section, ending, victory/defeat or crossfade behavior |
| Gain and mixing policy | Existing mixer, headroom and allowed concurrent layers |
| Provenance and licensing reference | Gate public distribution |
| Fallback theme | Preserve functional gameplay if a file is missing, incompatible or invalid |

Prefer three compatibility classes:

1. **Synth:** existing reactive score; nothing regresses.
2. **Full mix:** one approved loop or cue, ordinary volume control and only compatible non-tonal/transition effects.
3. **Stem set:** approved, aligned layers, declared key and tempo, verified loop and transitions, existing reactive behavior.

For uncertain keys, do not pitch a tonal overlay based only on a chroma estimate. Use a verified compatible cue or the existing complete score path. Validate a mod's whole manifest before replacing a theme; a corrupt or partially missing stem set should not cause a silent duel or an accidental mix of unrelated asset sources.

Do not rewrite the existing 19 themes or collapse 35 boss key variants as part of the interface pilot. Those are separate content decisions after listening.

## 5. A fair pilot that can decide the debate

I propose an A/B/C listening session plus a small technical spike. Audition WAV masters outside Unity first so we can decide whether the content is worth integrating.

| Sample | Existing baseline (A) | Existing score polished/rendered (B) | Newly generated or externally produced original audio (C) |
|---|---|---|---|
| Menu loop | Current menu | Existing score, alternate instrument treatment | Produced full mix |
| Everyday duel | Current seven layers | Existing score, sample-assisted if cleared | Produced full mix; candidate stems only if genuinely available |
| One boss duel | Current boss theme | Existing score with improved instrumental treatment | Distinct original produced track, with candidate adaptive assets if available |
| Effects | Current sound family | Synthesis polish | A few original foley or generated effects |

Match playback levels for comparison; louder should not win merely for being louder. Keep any existing score material used in the pilot original to this project and only use it as authorized. No copying protected soundtracks.

Score each candidate from 1–5 after listening on headphones and speakers:

- Musical identity and memorability
- Sound/production quality
- Appropriateness for the scene
- Fatigue after repeated loops
- Loop/transition quality
- Reactive compatibility (where applicable)
- Owner time needed per approved track

The existing project may win on reactivity; a generated full mix may win on production; both are valid findings. Judge the menu and duels separately. Do not decide based on the provider label or the first impressive 15 seconds.

**Technical spike after auditions:** implement one file-backed menu theme and one test stem theme preserving the old synth fallback. Measure CPU, memory, first-play latency, loop seam, alignment and underruns in the actual Unity version across the intended platforms, including Steam Deck if supported. Exercise transitions, pause/resume, low-LP states, lethal state, ace trigger, results and missing/bad mod files.

A useful pilot can be done without committing to a new sampler, a complete soundtrack, a paid subscription or a middleware switch. The full implementation effort cannot responsibly be estimated until the spike has been run.

## 6. Decision gates

**Gate 1 — listening.** If produced audio is clearly preferred for nonreactive scenes, introduce it there. If the existing rendered scores sound better or more coherent, focus effort on their timbre and arrangement.

**Gate 2 — adaptive compatibility.** If no verified external stems preserve the duel features Jake wants, retain the existing reactive renderer for those duels. Pursue Route 5's sampler/rendering improvements if the pilot justifies them. Do not force all scenes to use the same production method.

**Gate 3 — asset rights.** Approve each provider/license and track for the actual distribution model before committing the masters or compressed assets. Keep uncertain material private.

**Gate 4 — performance.** Establish per-platform budgets using measured streaming and rendering costs. Confirm repeated-loop drift and sample alignment after actual import/compression/decode, not merely in uncompressed source files.

**Gate 5 — scale.** Decide the soundtrack count, instrumentation palette, recurring motifs, regional identities and boss treatment only after the quality benchmark is approved.

## Final recommendation

**Adopt the parts of Route 5 that make the player flexible and the project safe; do not prematurely commit to its most expensive content-authoring subsystem.**

I would preserve existing synthesized UI, tuned feedback and reactive duel music as the reference and fallback. Add a file-backed path to the same player and use carefully curated original produced music wherever it improves the game without erasing the features already built. Then let the pilot settle whether the long-term adaptive score authoring path should be a polished synth, a sample-based renderer, or professionally prepared stems.

The goal is to make Duel Circuit sound like a cohesive original game, not to maximize how much music is synthesized in code, how many AI tracks are generated, or how many audio layers the manifest advertises.

### What remains unverified

- I inspected Claude's attached study, not the repository, Unity project, builds, audio assets or the companion audit documents.
- Sound is available in this session, but no audio was generated or auditioned for this counterpoint.
- Native stems, predictable tempo/key, exact loops and long-session quality from any external generator remain unproven.
- Specific provider terms, sample-bank rights, third-party resemblance and downstream CC BY-SA compatibility require approval before distribution.
- All numerical examples are arithmetic based on stated assumptions, not profiled results.
