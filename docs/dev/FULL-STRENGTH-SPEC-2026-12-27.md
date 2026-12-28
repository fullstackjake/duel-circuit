# Full strength everywhere (JAK-186), 2026-12-27

Owner rule: CPUs always play at full strength; difficulty comes from the deck a CPU plays. On main (57cc0a3) 49 of 113
profiles have `skill:` below 1.0 and the Back Alley's three bracket tables set 0.7, 0.85 and 0.95. This change makes
every CPU seat in the shipped game play at 1.0 and brings each band's difficulty back by deck choice.

Earlier work to read first: `THE-CLIMB-SPEC-2026-11-20.md` ("Full strength (2026-11-21)" and "As measured") and
`THE-CLIMB-FULL-STRENGTH-PLAN-2026-11-21.md`. That round raised 24 Novice and Intermediate characters and planned
swaps; its data was never committed. Its bands and method are the starting point here.

## What the player gets

- Every opponent and every tag partner plays its deck as well as the CPU can: no deliberate slips, the turn planner
  and the deck's playbook always on.
- The first hour stays winnable: where full strength makes a match too hard, the character brings a weaker deck (or a
  different character takes the slot). Nobody is made to play badly.

## Stage 1: the rule in code (engine, Unity wiring, harness)

**One place enforces it.** New in `src/Ygo.Engine/AI/Personality.cs`:

```csharp
/// <summary>Full strength: the skill every CPU seat in the game plays at (owner rule, JAK-186).</summary>
public const double FullSkill = 1.0;
/// <summary>This character as a CPU seat in the game plays them: itself when already at FullSkill, else a copy at
/// FullSkill (the profile's own skill: line is untouched, for mods, tests and the harness's studies).</summary>
public Personality AtFullStrength();
/// <summary>False only inside a harness study that asks for the profiles' own skills (--profile-skill).</summary>
public static bool EnforceFullStrength = true;   // AtFullStrength() returns this when false
```

- `unity/Assets/Scripts/DuelController.cs`: the three `new SmartDuelist(` sites (the `Character` local function and the
  QA advisor) seat `style.AtFullStrength()`. `PlansAhead`/`KnowsDeck` are read from the seated copy. This is the choke
  point for every mode the app plays: circuits, Tag Cups, guests, Library cups, Every Era, the alley's tables and
  brackets, the Weekend Cup, Locals, practice, attract mode, the Road, the Capsule, the Ladder.
- Engine: the places that already force 1.0 (`Circuits.ChampionSkill`, `Ladder.Skill`, `Road.Skill`, `Capsules.Skill`)
  stay and now equal `Personality.FullSkill`. `TagPartners.Playing` returns a full-strength partner always (Kit
  included; `SharpSkill`/`SharpBond` no longer change skill: keep what else the bond gives, and reword
  `TagPartners`' bond text if it promises "plays sharper"). `Alley.Events` and `BackAlley`'s seat skills
  (`BackAlley.cs` 273, 1257-1279, 1514-1533): every seat 1.0; the `Skill` fields stay parseable so old data and mods
  load, but are ignored. Any UI text that shows or promises a skill number or "plays sharper" is found and reworded.
- Harness: every study that plays the campaign (`WallStudy`, `CircuitStudy`, `AlleyStudy`, `CampaignSim`,
  `DifficultyTest`, `BracketStudy`, `RoadSim`, and any other that seats a campaign character) seats
  `AtFullStrength()`. New flag `--profile-skill`: sets `Personality.EnforceFullStrength = false` so the same study,
  same seeds, plays the profiles' and tables' old skills. This is the "before" side of the measurement. Studies of
  the sloppy-play paths themselves (`BlunderAudit`, `BattleMisplayTest` and the like) construct their own
  personalities and are not changed.
- Replays: a replay must play back exactly. Check how a replay's CPU seats are rebuilt (`ReplayMoments`, the replay
  player): a replay is a response log, so skill should not matter on playback; say what you found. Old saves: skill
  is not saved; confirm nothing in a save is keyed on it.

**Tests (each fails without its part):**

- `--campaign-test`: (a) for every `match:`/`tag:` character, guest, Library cup seat, alley table and bracket seat,
  Weekend Cup seat and tag partner the campaign data can seat, the seated `Personality.Skill == 1.0`, `PlansAhead` and
  `KnowsDeck` true; (b) `AtFullStrength()` leaves the roster's object untouched; (c) with `EnforceFullStrength = false`
  a 0.3 profile seats at 0.3 (so the flag is real), then the flag is restored.
- A source guard in `--campaign-test` (or `--texts-check`): no file under `unity/Assets/Scripts` (outside `*Check.cs`
  and `Qa`) constructs `SmartDuelist` with a personality that did not come through `AtFullStrength()`. A plain text
  scan with a short allow-list is fine.
- App: `-championscheck`, `-laddercheck`, `-capsulecheck` rows that compare seat skill to the roster's skill are
  updated to the new truth; add one row to an existing app check that reads the live seat in an ordinary first-circuit
  duel (Rookie Ryo) and expects 1.00, with a mutant that seats the raw profile.

**Not in stage 1:** no `skill:` line in `personalities/` changes, no deck changes, no docs beyond code comments.

## Stage 2: measure, then plan the decks (Game Designer)

Measure before (`--profile-skill`) and after (default) with the same seeds, from `build/bin/<name>` snapshots, in the
background: every circuit match and Tag Cup in every band, guests, the alley tables, Ryo's first duel with each
starter. Use the 2026-11-21 method (gate starters per band, `--circuit-study`/`--wall-study`; say exactly which
commands). Deliver a table per band: before, after, target band, lowest match.

The Game Designer then writes `docs/dev/FULL-STRENGTH-DECK-PLAN-2026-12-27.md`: for each match outside its band, the
deck swap (or character swap) that brings it back, the recipes that must stay winnable, the `was:` lines old saves
need, and new lines only where a character's words name a deck they no longer play. Targets: the 2026-11-21 bands
where they exist; for the rest, the "before" number of that match within 5 points, and no match under 20%.
Ryo plays the weakest deck in the game (decided).

## Stage 3: the data round

Apply the plan to `campaign/*.txt` and `personalities/*.profile` (set every `skill:` to 1.0 or remove the line, so the
data says what the game does), re-measure with the same seeds, one correction round. Then the docs: the header of
`campaign/circuits.txt`, `docs/PLAYING.md`, `docs/CAMPAIGN.md`, the README's "The CPU duelists", `docs/DEVELOPING.md`
(the new flag and test).

## Verification before merge

`--campaign-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage` (0 DP-positive), `--champions-test`,
`--road-test`, `--capsule-test`, `--weekend-test`, `--calendar-test`, `--daytime-test`, `--career-test`,
`python3 tools/check_history_decks.py`; the app checks named above plus `-campaigncheck`, `-alleycheck`, `-roadcheck`.
An old save loads and its won matches stay won.

## Owner decisions

All five were answered on the ticket (owner, 2026-12-26): Ryo at full strength on the weakest deck; partners at full
strength; shop staff at full strength; the `skill:` line stays readable and the campaign ignores it; the sloppy-play
code stays for the harness.

New, with the default taken:

1. **Tag partner bond.** Today a partner "plays sharper" (skill raised to the sharp level) after enough wins together.
   At full strength that reward is empty. Default: the bond keeps its other effects and its words stop promising
   sharper play. Alternative: a new bond reward (a Game Designer question, a separate ticket).
2. **Targets for the bands never planned before (Advanced and up, the alley).** Default: keep each match within 5
   points of what it measures today, so the campaign's curve does not move; only the means change.

## As built (stage 1, 2026-12-27)

- `Personality.FullSkill`, `EnforceFullStrength` and `AtFullStrength()` as specified. `AtFullStrength()` returns a
  `Copy()` (a shallow copy: knobs, decks and lines are shared, never written) at 1.0, or the profile itself when it is
  already at 1.0 or the flag is off. `SmartDuelist` is unchanged: its `(1 - Skill)` dice are rolled at 1.0 too, so a
  character already at 1.0 plays exactly as before (three studies, same seeds, identical W/L strings).
- `DuelController.Character` seats `style.AtFullStrength()` and keeps what it seated in `_seatedStyles[seat]`
  (cleared at every duel's setup) for the app checks; `PlansAhead`/`KnowsDeck` come from the seated copy. The QA
  advisor seats `QaStyle().AtFullStrength()`. `DuelController.DebugRawSeat` (set only by `-championsmutant rawseat`)
  seats the raw profile.
- `TagPartners.Playing`: the champion-lap branch first (unchanged), then full strength; the old sharp rule runs only
  under `--profile-skill`. The bond line no longer promises sharper play: at 3-4 wins it names the bond-5 card, at 5+ it
  says only what it gives. (`CampaignScreen.cs`'s `.Replace(": sharper play", ...)` is now a no-op; not changed here.)
- `BackAlley`: `Complete` records 1.0 on every seat (`Seated()`), and `PersonalityOf` returns `AtFullStrength()`; the
  authored skills (`Alley.Events`, `alley-events.txt` seat `skill` words) are still parsed, and used only under
  `--profile-skill`.
- Beyond the spec, two more engine CPU seats go through `AtFullStrength()`: the Replay Lesson's rival
  (`ReplayLesson.Make`) and the deck editor's test duel (`DeckTester`).
- Replays: playback feeds the recorded responses (`ReplayDuelist`); no personality or skill is involved, and a replay
  file stores ids, names and decks, never a skill. Saves: no skill is saved (`AlleyOpponent.Skill` is filled by
  `Complete` on load); `LiveDuel` stores which duel, not who sat at which skill. Nothing to migrate.
- Harness: `--profile-skill` (any study), `--full-strength-test` (the checks alone; they also run in
  `--campaign-test`), and for stage 2 `--wall-study --every-wall` (every first-lap Tag Cup and every guest, a guest
  under the rules of the last circuit its unlock needs) and `--you-deck <deck>` (a gate starter in place of the
  Mekk-Knight starter; never writes).
- App checks: `-championscheck` row 1b (a Rookie Ryo duel on a first lap: the live seat at 1.00, the roster's Ryo at
  0.30) with `-championsmutant rawseat`; rows 4 and 8 read the live seats; `-capsulecheck` row 10 reads the live seat
  too. `-laddercheck` needed no change (it reads `Ladder.Opponent`, already 1.0).
- Fix round (review, 2026-12-27):
  - What the harness does not test: the app's wiring. `--full-strength-test` (a) seats each personality through
    `AtFullStrength()` itself, as `DuelController.Character` does, so it would still pass if `Character` seated the raw
    profile. The wiring is covered by the source guard (d) and by `-championscheck` row 1b (the live seat of a real duel;
    `-championsmutant rawseat` fails it).
  - (b) and (c) run on personalities the test makes (a parsed 0.3 profile, a made-up partner at 0.5), and (a) no longer
    needs a profile below 1.0, so all of it holds once stage 3 sets every `skill:` to 1.0. Row 1b seats a check-made copy
    of Ryo at 0.3 for its one duel (Ryo's slot in the app's roster list, put back after; his profile is never touched).
  - The source guard (d) scans `unity/Assets/Scripts` and `src/Ygo.Engine` with comments and strings blanked. A
    personality argument passes when it is `receiver.AtFullStrength()` (one member/call chain or one parenthesised
    expression, never a ternary or `??` seating one side), `null`, absent, `Personality.Balanced`, or a local whose every
    assignment in the method (local function or lambda) around the site is such an expression. An allow-list by file and
    text names the rest: `DuelController.Character`'s `DebugRawSeat` ternary (the mutant), the Replay Lesson's stand-in for
    you, and `TurnPlanner`'s rollouts of its own `_style`. It also checks that it sees the known sites in each file.
  - `--analyze-replay --as-played`: an app replay (no sidecar) dated from `ReplayAnalyzer.FullStrengthSince` (2026-12-27)
    rebuilds its CPU seats at full strength; an older one keeps the profile's skill. The replay file carries a date but no
    game version, so a replay from a build of that day without the change would be misread.
