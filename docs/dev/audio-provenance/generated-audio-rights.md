# Rights note: generated audio for the listening pilot (2026-12-26)

**This is a reading of the terms, not legal advice. The owner decides.** It is the rights note of
`docs/dev/AUDIO-REDO-SPEC-2026-12-25.md` 8.8. Its status, decided by the owner on 2026-12-25: generated music is
approved for the private listening pilot only. It is not approved for shipping or for the repository. Generated files
stay in the private audition folder outside the repository (spec 8.5). This note is here so that a pilot win isn't
held up waiting for it. All pages below were read on 2026-12-26.

## 1. The tool, from OpenAI's own pages

- **What it is.** OpenAI calls it "sound generation in ChatGPT and Codex". It makes sound effects, ambience,
  instrumental music and speech from a text prompt. Music is instrumental only. Songs, lyrics, singing and music "in
  the style of a specific artist" are not supported. It cannot take an audio file as input, so it can't edit, extend
  or match a clip: a wrong result has to be generated again. The output is described as "high-fidelity stereo".
  ([help article](https://help.openai.com/en/articles/20001764-generating-sound-in-chatgpt-and-codex), marked
  "Updated: yesterday", so about 2026-12-25)
- **Plans.** All paid ChatGPT plans, on web and desktop. In ChatGPT it needs Work mode with higher reasoning, and it
  isn't in Instant. It isn't in the API, and "usage limits apply" with no numbers given. The
  [release notes](https://help.openai.com/en/articles/6825453-chatgpt-release-notes) entry of 2026-12-23 says it is
  "rolling out globally to all paid ChatGPT plans". The
  [Sound System Card](https://deploymentsafety.openai.com/sound) (published 2026-12-23) says "Go and above".
- **Watermark.** The system card says every clip carries an inaudible SynthID watermark, which can be checked with
  OpenAI's public verification tool. It also says the model was trained partly on music data accessed through third-party
  partners.
- **Not confirmed: "up to 180 s of instrumental WAV per generation."** That claim comes from the counterpoints file
  only. Neither the help article, the release notes nor the system card gives a maximum length or a file format. A
  community post (not by OpenAI staff) and the press coverage I searched don't give them either. **The length limit,
  the format, the sample rate and how to download the file are unknown until the owner sees them.** The request sheets
  ask for 60-90 s, so the limit only matters if it turns out to be under 90 s.
- **No feature-specific terms were found.** The general terms below are what apply.

## 2. What the terms say about the output

- **Ownership.** The [Terms of Use](https://openai.com/policies/terms-of-use/) (effective 2026-01-01) cover individual
  plans such as Go, Plus and Pro. Under them, the user owns the Output, and OpenAI assigns "all our right, title, and
  interest, if any" in it. The [Services Agreement](https://openai.com/policies/services-agreement/) (effective
  2026-01-01) covers ChatGPT Business and Enterprise, and its section 4.1 says the same. **"If any" matters here:**
  OpenAI hands over whatever rights exist, and it doesn't promise that any exist.
- **Uniqueness.** Both documents say output "may not be unique" and that other users may receive similar output. They
  promise nothing about originality, exclusivity or non-infringement.
- **Restrictions that matter here.** The Terms of Use forbid saying output was made by a person when it wasn't, so any
  credit or notice must say the track was AI-made. They also forbid using output to build models that compete with
  OpenAI. The [usage policies](https://openai.com/policies/usage-policies/) (effective 2026-12-17) forbid attempts to
  infringe others' intellectual property. The [service terms](https://openai.com/policies/service-terms/) (updated
  2026-12-14) limit **ChatGPT Voice Output** to non-commercial use, with no distribution. That restriction is about
  voice conversations, not sound generation, but **keep every piece instrumental, with no speech**, so the question
  never arises. The [sharing and publication policy](https://openai.com/policies/sharing-publication-policy/) (dated
  2022, about text and social posts) asks that AI-made content be labelled.
- **Commercial use and redistribution.** I found no clause that forbids selling, redistributing or openly licensing
  sound output, and none that grants it in words. The terms give what rights exist and leave the rest to the law. A
  public repository under an open licence is not ruled out by the terms. What limits it is section 3: there may be
  no rights to license.

## 3. Does a purely generated track have copyright?

- **United States.** In [*Copyright and Artificial Intelligence, Part 2*](https://www.copyright.gov/newsnet/2025/1060.html)
  (2025-01-29), the Copyright Office found that material whose expressive elements a machine determined is not
  protected, and that prompts alone don't make the user an author. A person's creative selection, arrangement or
  changes can be protected, but only those parts.
- **European Union.** No EU law speaks to it. The courts' test is the author's "own intellectual creation", which is
  read as needing a human. In 2026-02 a German first-instance court refused protection where general, open-ended
  instructions left the creative choices to the AI
  ([DLA Piper, 2026-04-28](https://www.dlapiper.com/en-us/insights/publications/2026/04/ai-and-copyright-major-issues-and-direction-of-travel-in-the-uk-eu-and-china-in-q2-2026/can-ai-generated-content-be-protected-by-copyright)).
  The European Parliament's 2025 briefing returned 403 and was not read.
- **United Kingdom.** Section 9(3) of the CDPA still protects "computer-generated works", with the author being the
  person who made the arrangements. That is untested for AI, and it might even be read as the developer. The
  government's report of 2026-03-18 leans towards repealing it but sets no date
  ([Lewis Silkin, 2026-03-19](https://www.lewissilkin.com/en/insights/2026/03/19/unfinished-works-uk-government-kicks-ai-copyright-reform-down-the-road-102mnep)).
  The gov.uk page returned 404, so this rests on law-firm summaries.
- **What it means for a CC BY-SA project.** A CC licence only works where there is copyright to license. The
  [CC FAQ](https://creativecommons.org/faq/) says CC licences should not be applied to public-domain works. CC's
  [guide on generative AI](https://creativecommons.org/2023/08/18/understanding-cc-licenses-and-generative-ai/) (2023)
  says: license your human contribution, and for work with little human creativity, "We encourage the use of CC0."
  A track generated from a prompt and kept as it came out is, in the US and probably the EU, likely to have no
  copyright. The project would be licensing nothing, and the project's licence can't change that. `LICENSING.md` already
  takes this line for the AI-made portraits ("Where we do hold rights, this license applies").

## 4. Three licence choices for a generated file in the public repository

| Choice | What it needs | Risk |
|---|---|---|
| **A. Claim CC BY-SA 4.0**, like the rest of the content | Real human authorship in the file: the owner's own edits, arrangement, or a layer written by the project (a B1 score part mixed in). Record what was changed | For an unedited track it claims a right that probably doesn't exist, which the CC FAQ advises against. Downstream users may rely on a ShareAlike claim that wouldn't stand. It is honest only for the human part |
| **B. Dedicate with CC0 1.0** | A `LICENSING.md` row and a `THIRD_PARTY_NOTICES.md`-style row per file: "made with ChatGPT sound generation, AI-made, may have no copyright; any rights we hold are dedicated under CC0". The `LICENSES/` folder gets the CC0 text | It gives away the human part too, unless that part is kept separate. It solves neither uniqueness nor resemblance. It adds a second content licence to `LICENSING.md`. CC0 material may sit inside CC BY-SA content, since CC0 sets no conditions |
| **C. Separate notice that claims no rights** | A notice that names the tool, plan, date, says AI-made, and says "no rights claimed; provided as is" | The clearest about uncertainty, but it grants nothing. If a right does exist (for example under the UK's s9(3) with the owner as author), people who use the file have no written permission. Packagers and modders prefer a named licence |

Under every choice, these risks stay the same: another user may get a similar track, a track may echo existing music
(only ears can catch that, and no number rules it out), and the SynthID watermark stays in the file.

## 5. Recommendation

If the owner decides after the pilot that a generated track may ship, **use B: dedicate the generated file under CC0
1.0, labelled as AI-made**. That matches CC's own advice and claims nothing doubtful, and it adds no condition to the
project's CC BY-SA content. Anything a person really made on top of it stays CC BY-SA: a B1 layer, or a rearranged
version with substantial edits. Keep it as a separate file or record, and say which part is which. Until that decision,
nothing generated is committed or built in (spec 11.0, decisions 5 and 8).

## 6. What the owner records on the day they generate

One provenance record per kept track (`docs/dev/audio-provenance/<theme>.md`, written only if the track is approved;
until then, a text file beside the master in the audition folder):

1. **Plan:** the plan's name (Go, Plus, Pro, Business...), and so which terms applied: Terms of Use or Services
   Agreement. No account name or email.
2. **Date and time** of each generation, and the date of the terms in force (Terms of Use: effective 2026-01-01).
3. **Prompt:** the exact text pasted, every retry and follow-up included, and which sheet and wording it came from.
4. **Tool version:** the model name shown in ChatGPT (or "not shown"), the mode (Work, higher reasoning), and web or
   desktop.
5. **The file as received:** file name, format, sample rate, channels and length, which also settles section 1's unknowns.
6. **Edits made:** none for the master. Any later trim, loop point or fade goes on a copy, written down step by step
   with the tool used.
7. **SHA-256 of the master**, untouched (`shasum -a 256 <file>` on the Mac).
8. **Resemblance check:** whether the owner heard any likeness to an existing piece (yes, no, or unsure, and to what).
9. **Decision:** kept for the pilot or rejected, and later the licence choice and who decided (the owner).
