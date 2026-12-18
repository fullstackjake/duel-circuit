# Cyber Jar: the reveal tray and the one-screen summon form (JAK-119), spec, 2026-12-17

Ticket: JAK-119 (design approved and its four decisions answered by the owner on 2026-12-17). Built on top of board
redesign stage 1 (JAK-94, commit 0dff91e). Line numbers were read on 2026-12-17 and will drift: the code wins.

The exact layout, sizes, colours, words and controller map are in the UI Designer's note, `jak119-tray-design.md`, in
the shared notes folder
(`~/Library/Application Support/Claude/side-session-notes/local_9e313197-1698-4604-b4e3-b9b8ae42e610/`).
**This spec decides; the note gives the numbers.** Where they differ, this spec wins.

## What was observed first (2026-12-17, before any design)

Two observation runs, both on the real core. Full traces: `jak119-probe-harness.md` (harness `--reveal-probe`, 10 Cyber
Jar cases and three other cards) and `jak119-watch-app.md` (app `-revealcheck`, filmed at normal speed, 1280x720) in the
shared notes folder. The ticket's reading of the code was right in outline and wrong in three details (marked *).

1. Per summoned monster the core sends: `HINT` (2, type 3 "select message", data = **the card's code**), then
   `SELECT_PLACE` (18, no card in it), then `SELECT_POSITION` (19, the code, positions `0x09`), then `MOVE` (50) and
   `SPSUMMONING` (62). * The zone is asked **before** the position, and the zone prompt shows no card and no title: the
   player sees five yellow "Place here" zones and cannot tell which monster is being placed.
2. * The monsters come in the core's card-id order, not Deck order (5th, 3rd, 1st card in the filmed run). A client
   cannot predict the order from public data; only the hint before each zone prompt says which card is next.
3. Message 30 (`CONFIRM_DECKTOP`: player, count, then code, controller, location, sequence per card, top first) is sent
   for the turn player; then all of that player's prompts, moves and summons; **then** message 30 for the other player
   and theirs; then one `SPSUMMONED` (63), the moves to the hand, two `SHUFFLE_HAND` (33), the moves to the Graveyard,
   message 36 (`SHUFFLE_SET_CARD`), `CHAIN_SOLVED`, `CHAIN_END`. Nothing in the engine or the board handles 30 or 36:
   neither side's five cards are ever drawn.
4. More summonable monsters than free zones: `HINT` 509 then `SELECT_CARD` (15, Min = Max = free zones). No free zone:
   no prompt, the monsters go to the Graveyard.
5. * `Duel.ShuffleSetCard` does nothing and sends no message when the group holds cards of both players (or more than
   five). Cyber Jar passes both sides' face-down monsters, so when both players set a monster **nothing is shuffled**.
   With face-down monsters on one side only, 36 is sent (it lists the cards before the shuffle and never says where each
   went).
6. The CPU gets the same prompts and answers them itself (zones centre-out, Attack in every staged case). Nothing under
   `src/Ygo.Engine/AI/` reads message 30 or 36.
7. In the app: six prompts for three monsters, about 16 s from the flip to the chain's end (7 s of that the check's own
   waits). The position dialog draws the card at the centre of the field, not over the chosen zone. The CPU's three
   summons appear 0.75 s apart with no caption; its other two cards go to its hand face-down although they were
   revealed. The log says "Ryo adds a card, a card from the Deck to the hand".
8. Other cards with the same shape (traced): Morphing Jar #2 (79106360: hint and zone per monster, **no** position
   prompt, one 36 per player), Soul Charge (54447022: a target selection at activation, then hint, zone, position per
   monster with positions `0x05`), Pot of Duality (98645731: 30, then a card selection from the Deck). 160 scripts call
   `ConfirmDecktop`; about 180 summon in a `SpecialSummonStep` loop.
9. Feeding the same answers prompt by prompt in a second run gives the same final state in all 13 traced runs.

## What the player gets

A. **Reveal tray.** Whenever a player reveals cards from the top of their Deck (any card, any mode, replays too), the
   cards fan out in a tray on that player's side and the log names them ("Ryo reveals Battle Ox, Black Luster Ritual,
   Alexandrite Dragon, Dark Magician, Luster Dragon"). Each card carries a tag that says what becomes of it. The tray
   stays until the effect has finished.
B. **One screen for your summons.** When an effect makes you Special Summon several monsters in a row, one form
   replaces the chain of zone and position prompts: a two-way switch per monster (decision 1: it starts on face-up
   Attack), zones filled left to right with an optional move (decision 2), "Summon N of M" when there are more
   monsters than zones, one Confirm. The banner names the card that is resolving ("Cyber Jar: Special Summon these
   monsters"). For Cyber Jar the form is your tray.
C. **The rest plays out.** Your summons land one after another, the other cards fly to the hand from the tray, and when
   the core shuffles face-down monsters they riffle and the log says "Face-down monsters are shuffled".
D. **The opponent's side.** Their tray shows their five when the core reveals them (never earlier); their summons
   leave the tray one by one; the cards that go to their hand are named in the log, since they were revealed.
E. **Fallback, better than today.** Where the form does not apply, the zone prompt now names the card: "Choose a zone
   for La Jinn the Mystical Genie of the Lamp".

Not changed: the rules engine, the prompts the core sends, the bytes answered, the CPUs, saves, settings, replay files.

## How it works

- **The tray is a model in the engine** (`RevealTracker`), fed every core message. The board only draws it.
- **The form is a plan of answers.** The core still asks one prompt at a time. On Confirm the form becomes a
  `SummonPlan`; `HumanDuelist` answers each prompt from the plan as it arrives (matching by the hint's card code for
  the zone prompt and the prompt's own code for the position prompt, so the core's order does not matter). The
  `ResponseLog` holds exactly the bytes the same clicks would have produced.
- **The form is found by looking ahead, not by reading scripts.** When the human gets a zone prompt whose hint names a
  card (or a "Special Summon" card selection) while a chain link resolves, `SummonLookahead.Probe` replays the duel in
  a scratch copy (recipe + the answers so far, as `TurnPlanner` does), answers with defaults and records the run of
  zone and position prompts that follows for that seat. It then plays the scratch copy on to the link's end with
  first-legal answers for every seat to predict where the viewer's own revealed cards go (the tags "To hand", "To
  Graveyard"). Only the prompted seat's own prompts and own cards are read from the scratch copy.
- **Anything unexpected drops the plan** and the game shows today's prompts from that prompt on: a prompt the plan has
  no answer for, a hint naming a card not in the plan, a planned zone that is no longer free, a position not offered, an
  answer the core rejects (attempt > 0).
- **Information rule.** A tray exists only from that player's message 30. The form opens at the first prompt, as
  today. Nothing read from the scratch copy about the other seat is kept.

## Parts, owners, order

| Part | Agent (model) | Files it owns (touch nothing else) |
|---|---|---|
| D | UI Designer (Opus), no code | `jak119-tray-design.md` in the shared notes |
| E | general-purpose (Opus) | `src/Ygo.Engine/Constants.cs` (two constants), `Presentation/DuelEvents.cs`, `Presentation/DuelNarrator.cs`, new `Presentation/RevealTracker.cs`, `Interactive/HumanDuelist.cs`, `Interactive/ChoiceSet.cs` (one field), `Interactive/PromptPresenter.cs` (the zone title only), new `Interactive/SummonForm.cs`, new `Interactive/SummonLookahead.cs`, new `src/Ygo.Harness/RevealTest.cs`, `src/Ygo.Harness/RevealProbe.cs`, `src/Ygo.Harness/Program.cs` (one flag) |
| U | Unity Architect (Opus), **after E and D** | new `BoardView.Tray.cs`, `BoardView.cs`, `BoardView.Pad.cs`, `BoardFx.cs`, `PromptDialogs.cs`, `Ui.cs` (helpers only), `DuelController.cs` (wiring), `DuelController.RevealCheck.cs`, new `DuelController.PadCheck.Reveal.cs`, `DuelController.PadCheck.cs` (the `-padrows reveal` hook) |

D and E run side by side. U starts when both are done. `src/Ygo.Engine/AI/**` is read-only for everyone (owner rule:
CPUs are not touched). All Unity files are under `unity/Assets/Scripts/`.

## Shared interfaces (fixed: build against these)

```csharp
// E. Constants.cs, class Msg
public const byte ConfirmDecktop = 30;
public const byte ShuffleSetCard = 36;

// E. Presentation/DuelEvents.cs
// DuelEventKind gains:  Reveal  (Player reveals Cards from the top of their Deck, top first)
//                       ShuffleSet (the face-down cards in Cards were shuffled among their zones; Player = their controller)
public List<CardRef>? Cards;      // on DuelEvent; null for every other kind

// E. Presentation/RevealTracker.cs
namespace Ygo.Engine.Presentation {
    public enum RevealFate { Pending, Summoned, Set, ToHand, ToGraveyard, Banished, Deck, Elsewhere }
    public sealed class RevealedCard {
        public uint Code;
        public int Index;             // place in the reveal, 0 = top of the Deck
        public RevealFate Fate;       // Pending until the core moves it, or until a prediction is set
        public bool Predicted;        // Fate came from SummonRun.Fates, the core has not moved the card yet
        public CardRef? Now;          // where the card is once it has moved
    }
    public sealed class RevealTray {
        public int Player;
        public uint Source;           // the card whose effect is resolving, 0 unknown
        public int Serial;            // a new number per reveal
        public List<RevealedCard> Cards = new List<RevealedCard>();
        public bool Closed;           // the effect finished: the view lets it go (after its minimum time)
    }
    public sealed class RevealTracker {
        public IReadOnlyList<RevealTray> Trays { get; }   // open trays, at most one per player (a new reveal replaces it)
        public event Action? Changed;
        public void Observe(byte[] message);              // 30 opens; MOVE of a tray card sets its fate; CHAIN_SOLVED,
                                                          // CHAIN_END, NEW_TURN and a win close
        public void Predict(int player, IReadOnlyList<(uint code, int index, RevealFate fate)> fates);
        public void Reset();
    }
}

// E. Interactive/SummonForm.cs
namespace Ygo.Engine.Interactive {
    public sealed class SummonEntry {
        public uint Code;
        public uint Positions;        // the mask offered; 0 = the core asks no position for this card
        public uint Position;         // chosen; default face-up Attack when offered, else the first offered
        public int Zone;              // chosen own Main Monster Zone sequence, -1 = not summoned (N of M)
        public int RevealIndex;       // its RevealedCard.Index in the player's open tray, -1 = not from a tray
    }
    public sealed class SummonForm {
        public int Player;
        public uint Source;                       // the resolving card's code (banner), 0 unknown
        public IReadOnlyList<SummonEntry> Entries;
        public IReadOnlyList<int> FreeZones;      // own Main Monster Zone sequences, as the first prompt offers them
        public int Summon;                        // how many must be summoned (== Entries.Count unless N of M)
        public bool IsSelection => Summon < Entries.Count;
        public void SetPosition(int entry, uint position);
        public void SetIncluded(int entry, bool included);   // N of M only
        public void MoveTo(int entry, int zone);  // a free zone; if another entry holds it, the two swap
        public string? Problem { get; }           // null when Confirm is allowed ("Choose 2 more monsters")
        public SummonPlan BuildPlan();            // throws when Problem != null
    }
    public sealed class SummonPlan { /* the answers; opaque to the UI */ }
}

// E. Interactive/SummonLookahead.cs
public sealed class SummonRun { /* what Probe found: entries, free zones, selection, predicted fates */ }
public static class SummonLookahead {
    /// The run of Special Summon prompts that starts at the prompt `player` is waiting on, or null: not such a
    /// prompt, a tag duel, the run cannot be planned safely, or the scratch copy disagrees with the live duel.
    public static SummonRun? Probe(DuelRecipe recipe, ResponseLog answers, int player, int maxPrompts = 80);
    public static double LastProbeMs;             // for the report and the cost row
}

// E. Interactive/ChoiceSet.cs
public SummonForm? Form;       // set on the first prompt of a run. The set is still that prompt's normal ChoiceSet:
                               // Choose(...) answers it as today and uses no plan.

// E. Interactive/HumanDuelist.cs
public Func<int, SummonRun?>? Lookahead { get; set; }   // the host sets it: seat => SummonLookahead.Probe(recipe, answers, seat)
public RevealTracker? Reveals { get; set; }             // the host's tracker: predictions go to it, entries get RevealIndex
public void SubmitPlan(SummonPlan plan);                // answers the current prompt from the plan and keeps the rest
public bool PlanActive { get; }
public int PlansCompleted { get; }
public int PlansDropped { get; }
public string LastPlanDrop { get; }                     // why, for the log and the checks

// For mutant runs (never set outside checks):
public static string HumanDuelist.DebugRevealMutant = "";   // E reads it; names in "Checks"
public static string BoardView.DebugRevealMutant = "";      // U reads it; set by `-revealmutant <name>`
```

## Part E. Engine and harness

**Events.** `DuelEvent.Parse`: 30 becomes `Reveal` (`Player`, `Cards` with code, controller, Deck, sequence; `Amount`
= count); 36 becomes `ShuffleSet` (`Cards` = the listed cards before the shuffle, `Player` = their controller). A 36
with no card: null.

**Narrator.** 30: "{Name} reveals A, B, C" ("You reveal ..."), one line, names from the message (a revealed card is
public; code 0 reads "a card"). 36: "Face-down monsters are shuffled" ("Face-down cards are shuffled" when the listed
cards are not all in Monster Zones). 30 and 36 must no longer flush the pending "adds ... to the hand" line early (add
them to the list at `DuelNarrator.cs:88`). A card that moves to a hand while it is in that player's open tray is named
even for the hidden seat ("Ryo adds Dark Magician, Black Luster Ritual from the Deck to the hand"): the narrator gets
`public RevealTracker? Reveals { get; set; }` and asks it; with no tracker the line is as today. A card revealed and
then set face-down is still logged "a face-down monster" (unchanged).

**RevealTracker.** Rules above. It matches a `MOVE` to a tray card by code and Deck sequence (sequences shift as cards
leave: keep them right; two copies of one card must both end with the right fate). `Summoned` = to a Monster Zone
face-up, `Set` = face-down, `Deck` = still in the Deck when the tray closes. A prediction never overrides a fate the
core has already given, and a real move replaces a prediction. Closing: the `CHAIN_SOLVED` of the link that was
resolving at the reveal (a reveal with no link resolving closes at the next `CHAIN_END`, new turn or win).

**Lookahead.** `Probe` builds a scratch duel from the recipe, feeds the recorded answers (reuse the feeding approach of
`TurnPlanner`'s scratch rollouts: read it, do not edit it; copy what you need into your file), and checks it stops on
the same prompt type for the same seat as the live duel (else null). From there:

1. A `SelectCardPrompt` with hint 509 and Min == Max < count: note the candidates, answer with the first Min.
2. Then, while the next prompt is for `player`: hint code c + `PlacePrompt` (Count 1, not DisableField, only own Main
   Monster Zones free) starts an entry; a `PositionPrompt` for c completes it (no position prompt: `Positions` 0).
   Answer with the first free zone and the first offered position.
3. The run ends at any other prompt of `player`, any prompt of another seat, or the link's `CHAIN_SOLVED`.
4. Null unless: at least 2 entries, or at least 1 entry whose card is in the player's open tray, or a selection. Null
   when the free-zone sets do not shrink by exactly the zone just answered (some rule restricts zones per card), when
   offered zones include anything but own Main Monster Zones, in a tag duel (`recipe.IsTag`), or over `maxPrompts`.
5. For a selection the candidates that were not picked get the mask of the picked ones when all picked masks are equal;
   otherwise null.
6. Fates: play the scratch copy on to the link's `CHAIN_SOLVED` (first-legal answers for every seat, at most
   `maxPrompts` prompts) and record where `player`'s own revealed cards that were not summoned went. Nothing about the
   other seat is stored. If the scratch copy does not reach the end, no fates.

The live duel must not be disturbed (its RNG, its `ResponseLog`, its `DuelContext`): prove it (row R9).

**HumanDuelist.** In `Respond`, before `AutoAnswer`: with a plan active, answer from it or drop it (rules in "How it
works"). With no plan and `Lookahead` set, a qualifying first prompt (chain resolving; `PlacePrompt` whose
`DuelContext.PromptHint` names a card in the card data, or the 509 selection) calls `Lookahead`; a non-null run makes
the `SummonForm` (defaults: decision 1 and 2; N of M: the first N in tray order, else prompt order) and attaches it to
the `ChoiceSet` it publishes. `Lookahead` is called at most once per prompt. `SubmitPlan` with no current prompt, or a
plan for another prompt, is ignored. Zones "left to right" are as the player sees their own row: sequence 0 first.

**Zone title.** `PromptPresenter.Place`: when the hint names a card in the card data, the title is "Choose a zone for
{name}" (the callers match `StartsWith("Choose a zone")`: grep and confirm none breaks). A hint that is a system string
(509 and the like) changes nothing.

**Harness test `--reveal-test [--mutant <name>]`** (new `RevealTest.cs`, staged on the real core with the probe's
staging; logs `ok`/`FAIL` rows like `--board-words-test` and exits non-zero on a failure):

| Row | Asserts | Mutant that fails it |
|---|---|---|
| R1 | Cyber Jar, human turn player, 3 monsters: the same choices given (a) click by click and (b) through the form and plan produce byte-identical `ResponseLog`s and the same final-state hash. Also with the human not the turn player, with 1 and with 5 monsters, and for Morphing Jar #2 (zone only) and Soul Charge | `planbytes` (the plan answers positions with the first offered) |
| R2 | Each drop rule: a plan naming a wrong code, a zone no longer free, a position not offered, a rejected answer: the plan is dropped at that prompt, `PlansDropped` 1, the prompt is presented as today, the duel finishes | `nodrop` |
| R3 | The run `Probe` finds equals the real prompt sequence (codes as a multiset, masks, free zones) in probe cases 1 to 6c; null for a single ordinary Special Summon (Monster Reborn), for a tag duel, and when `Probe` is called at a prompt that is not a run's first | `shortrun` (the run stops after its first entry) |
| R4 | N of M (3 monsters, 2 zones; and 3 for 1): the form lets exactly N be included, the plan answers the selection and then each chosen monster; the others end in the Graveyard; free zones 0: no form, no prompt | `selectfirst` (the plan always picks the first N) |
| R5 | Information: with the human as turn player, at the form's first prompt the tracker holds no tray for the other seat, and the `SummonRun` and the predictions name only cards of the human's own five; the other seat's tray appears at its own message 30 | `earlytray` (the tracker opens both trays at the first 30, reading the other Deck) |
| R6 | Tracker fates for cases 1 to 8 and Pot of Duality (`Deck`, `ToHand`); predictions equal the real fates in cases 1 to 6c; two copies of one card; the tray closes at the link's `CHAIN_SOLVED` | `nofates` |
| R7 | Narrator: the reveal line for both seats and for a watcher, the shuffle line exactly when 36 arrives (not in case 8), the named add-to-hand line only for tray cards, the add line no longer flushed by 30 or 36 | `quiet` |
| R8 | Nothing changes a duel: (a) every `.replay` the harness can find (`--replays <folder>`, read only, as W5 of `--board-words-test`) ends as recorded; (b) a staged CPU-vs-CPU Cyber Jar duel and three seeded CPU-vs-CPU duels with `decks/headliners/scientist-turtle.ydk` give the same `ResponseLog` hash as the harness built before this change (`build/bin/jak119-probe`: record its hashes in the test as constants and say how they were taken) | none |
| R9 | `Probe` leaves the live duel alone: the final hash with probing at every prompt equals the hash with none; `LastProbeMs` at the last prompt of the longest replay found is logged (target under 200 ms; a slower figure is a note, not a failure) | `sharedlog` (the scratch copy appends to the live `ResponseLog`) |
| R10 | Zone title: "Choose a zone for {name}" with a card hint, "Choose a zone" without; `--board-words-test` still passes | `plainzone` |
| R11 | Added in the fix round (2026-12-18). A plain "Special Summon 1 from your Deck" (Unexpected Dai, 7 targets) gets no form; the log equals clicking | `anyselection` |
| R12 | Fix round. Probe counts: Monster Reborn 1, Cyber Jar 1, a run dropped at monster 1 still 1 (at most one probe per chain link) | `probeagain` (`nodrop` also fails this row) |
| R13 | Fix round. Tracker and narrator go by place, not by code: a copy that was not revealed is never claimed or named; DRAW; nothing matches after a Deck shuffle | `codematch` |
| R14 | Fix round. A plan whose chain link ends with steps never asked closes quietly (`PlansEndedEarly`), no drop line | `noendquiet` |
| R15 | Fix round. A form only names monsters the player can already see (`PublicOrigin`) | `leakorigin` |

R1 also gained two N of M cases whose SELECT_CARD answer bytes are compared with clicking (mutant `selbytes`).

Must still pass: `--campaign-test`, `--texts-check`, `--board-words-test`, `--human-turn-test`, `--shuffle-test`,
`--games 3`, and the narrator-reading tests (`LessonTest`, `ReplayAnalyzer` users). `--reveal-probe` keeps working.

## Part U. The board

**Wiring** (`DuelController.cs`, where the duel is made, ~2387 and the replay path): one `RevealTracker` per duel,
fed from the same place the narrator is fed; `_narrator.Reveals`, `_human.Reveals`, `_human.Lookahead = seat =>
SummonLookahead.Probe(recipe, answers, seat)`; the tracker is reset on a replay jump and rebuilt by the jump's replay
of messages as the narrator is. `Reveal` and `ShuffleSet` events reach `BoardFx.Play` in their batch like any event.

**Tray** (`BoardView.Tray.cs`, design note section A): drawn from `RevealTracker.Trays`, one per side, with the
existing card view (never a new picture path), over the board and under dialogs. The cards fan in when the `Reveal`
event plays; a card leaves the tray toward its destination when its move plays; tags as the note says. A closed tray
stays for the note's minimum time, then fades. Fast-forward: no fan, no flight, the tray appears and goes at once. Reduced
motion: no fan and no flight, but the note's read times stay (a card is readable before it goes). The hover and read-card paths work on tray cards. The opponent's tray shows faces (the cards are
revealed).

**Form** (design note section B): when `set.Form != null`, the board draws the form on your tray (or as a tray of its
own when the monsters are not from a reveal: Soul Charge) in place of the zone highlight and the position dialog.
Switch per monster, the target zone of each monster shown on the board, move by picking the monster then a free zone
(by mouse: also a click on its target zone, then a zone), the N-of-M counter and its line, Confirm (disabled with
`Form.Problem` as its reason). Confirm calls `_human.SubmitPlan(form.BuildPlan())` and sets the answer flag exactly as
`Prompt.Answered` does. While a plan is active no prompt is drawn; if the plan drops, the log gets one line ("The plan
no longer fits: choosing one at a time") and today's prompts show. The "hide to look at the board" pill works on the
form as on a dialog. `-autoclick` and every existing check keep answering through `set.Choose`, which uses no plan:
they must run unchanged.

**Zone banner** (design note): the zone prompt draws no title today, so "Choose a zone for X" would never be seen.
The plain zone prompt gets the note's banner with its title, everywhere a zone is asked.

**Controller** (design note section C; Highlight style): the tray is a row; A flips the switch (or toggles "summon"
in N of M), X confirms (Start stays pause: decision 12), Y reads the card, moving a monster by A on its zone chip then A on a free zone; B
does not cancel (there is nothing to cancel to) but closes a pending move. The Cursor style clicks the same targets.

**Effects** (design note section D): `ShuffleSet` riffles the listed face-down cards (a short swap animation; none in
Reduced motion or fast-forward); the board is redrawn from the core after it as today.

**Checks.** `-revealcheck <folder> [-revealmutant <name>] [-revealrows <part>]` becomes the feature's check (staged
duels as built for the observation run; rows log `reveal check: ok   <id> ...` / `FAIL`; the filming of the
observation run stays behind `-revealrows watch`). Rows that measure layout run at 1280x720, 1280x800 and 1920x1080
and put the window back on every exit path. Rows never write settings.

| Row | Asserts | Mutants that fail it (as built: every row each fails) |
|---|---|---|
| T1 | Your tray after your message 30: five faces in reveal order, inside the field, clear of the plates, the hand, the piles and the chain panel at the three sizes; text at least the floor; the log line | `notray` |
| T2 | The opponent's tray does not exist on any frame before their message 30 plays, and shows their five after it (human turn player and human second) | `earlytray` |
| T3 | Tags: each card's tag follows its fate (summoned, set, to hand, to Graveyard), predicted tags are marked as the note says, and a card leaves the tray when its move plays | `notags`, `notray`, `earlytray` |
| T4 | The tray stays until the link has resolved, then goes within the note's time (1.2 s after the close plus the 0.25 s fade, or 1.0 s after its last card landed plus the fade, whichever is later); none left at the next prompt of a new chain; a jump's redraw leaves no stale tray | `staytray`, `notray` |
| F1 | 3 monsters: the form shows at the first prompt, with no zone highlight and no position dialog; the switches start on face-up Attack; zones left to right | `noform` |
| F2 | Flip one switch, move one monster, Confirm: the board ends with those zones and positions, the six answers are in the `ResponseLog`, no prompt was drawn after Confirm, `PlansCompleted` 1 | `ignoreform` (Confirm submits the defaults), `noform` |
| F3 | 0 summonable: tray, no form, no prompt. 1 summonable: the form with one row. 5: five rows, all inside the field at the three sizes, no two columns overlapping | `noform` |
| F4 | More monsters than zones: the counter, Confirm off until exactly N are in; a left-out monster is tagged only with a predicted fate (none is predicted for selection candidates: no "To GY" tag); the others end in the GY | `nocount`, `gytag`, `noform` |
| F5 | A dropped plan (the form's codes made wrong before Confirm, in this row only; the engine's `nodrop` keeps that tamper): the log line, today's prompts with the zone banner, the banner hidden while checking the field, the duel goes on | `nodrop`, `bannerstays`, `noform` |
| F6 | Soul Charge (no reveal): the form as its own tray; Morphing Jar #2: rows with no switch | `noform` |
| F7 | The same staged duel answered by the form and by `set.Choose` clicks ends on the same board | `ignoreform`, `noform` |
| F8 | Leaving mid-form (a concession; a new duel started over it): nothing of the form, its ghosts, slots or banner exists at that moment, as the new duel starts or at its first prompt, and a Confirm then submits no plan and no answer | `keepform`, `noform` |
| F9 | The column cap: 1 to 5 columns fit; 6 or more: no form (the decision is asked one prompt at a time) | `nocap` |
| C1 | Normal speed: after Confirm each summon lands at least 0.4 s after the one before; the hand cards leave the tray; with 36 the riffle plays and the log says "Face-down monsters are shuffled"; Reduced motion: none of the motion, the same end state | `noshuffle`, `quiet` |
| C2 | The opponent's summons leave their tray one at a time, and the add line names their two cards | `quiet` |
| P1 to P9 (`-padcheck -padrows reveal`) | By test gamepad, every move a real press. P1 the frame starts on the first row and the D-pad never leaves the form (nothing under it acts); P2 A flips; P3 a move by A, D-pad, A, and B closes a pending move only; P4 X confirms; P5 Start on the form pauses and confirms nothing, and Start again resumes; P6 Y reads and B closes the reader; P7 during the tray's fan (the form not drawn) X confirms nothing and Start pauses as today; P8 the same staged duel by mouse and by pad gives byte-equal `ResponseLog`s; P9 the Cursor style reaches every target | `p:noflip` (P2, P8), `p:noconfirm` (P4), `p:blindconfirm` (P7), `p:startconfirm` (P5) |

Shots (looked at by the Evidence Collector, never attached anywhere): `reveal-tray-<side>-<w>x<h>.png`,
`reveal-form-<n>-<w>x<h>.png`, `reveal-form-select-<w>x<h>.png`, `reveal-pad-<w>x<h>.png`.

Must still pass: `-boardcheck`, `-controlscheck`, `-ordercheck`, `-pilecheck`, `-layoutcheck`, `-replaycheck`,
`-tagcheck`, `-padcheck -padrows board`.

## Verify

- E: `dotnet build src/Ygo.Harness -c Release -o build/bin/jak119-e`, then `--reveal-test`, each mutant once, and the
  "must still pass" list.
- U: a check copy in `build/qa-jak119-u` (never `build/unity`), every build and run under the shared lock
  (`build/.unity-lock`; one build or run per hold, at most about 9 minutes, `sleep 100` before re-taking; another
  session runs long studies in short holds), `-mute`, a fresh absolute `-mods`, `-pics` at the real images, the window
  confirmed on screen.
- Evidence Collector, fresh build in `build/qa-jak119-ev` and `build/bin/jak119-ev`: every row and every mutant once,
  every shot looked at, the checks named in "must still pass", the owner's replays (copies) through R8, an old save
  loaded, a real duel with `decks/headliners/scientist-turtle.ydk` watched at normal speed, awkward inputs (Confirm
  twice, a click during the fan, a jump in a replay mid-tray, Settings opened over the form, the window resized).

## Leftovers to file

- `DuelContext.MonsterIdentity` keeps a zone's identity after `ShuffleSetCard` moves cards (AI ground, not touched
  here).
- The narrator's "You's LP becomes 5000" (Soul Charge's LP update).
- The form in tag duels.
- Cyber Jar's shuffle never happens when both players set a monster (the core's `ShuffleSetCard` refuses a group with
  two controllers): rules-engine behaviour, upstream.
- Deck-reversed reveals (message 38) and `CONFIRM_EXTRATOP` (42) get no tray.

## Deviations (as built)

Part U, after the fix round (2026-12-18). The code wins where this list and the sections above disagree.

- **Column cap: 5.** The form lays out at most five 128 px columns. A tray of more than five cards whose monsters all
  come from it gets one column per monster (still in tray order, still drawn after the fan) instead of a column per
  tray card. A form of more than five monsters is not drawn: the decision is asked one prompt at a time (F9).
- **The panel's skirt.** Below the panel an opaque skirt runs to the field's bottom edge, sized every frame to the live
  field, so no strip of your hand shows under the form at any window size (intended: the form is modal).
- **Pad and mouse act only on a live form**: drawn (past its tray's fan), not under Check Field, not hidden by the
  pill. During the fan X does nothing and Start pauses as today (P7).
- **Leaving mid-form.** A concession (the choices are cleared) and any new duel, replay or lesson (the board's
  tracker is replaced) switch the form, ghosts, slots, banner and pad frame off at once and destroy them; F8 checks the
  concession and a new duel. The menu opens over a live duel, so "quit to menu" leaves the duel paused under it and the
  next duel tears it down. Replays have no human seat, so no form exists to jump away from. The controller also refuses
  a Confirm whose choice set is not the duelist's current one.
- **The zone banner hides with Check Field** from the tray code (`TickTrays`), since `BoardView.CheckField.cs` is
  not Part U's file.
- **Not built:** scroll arrows on a long tray, a face-down phase in the fan, and unmoved tray cards flying home.
- **T4's jump** is tested by clearing the effects queue and syncing the trays (`Fx.Clear` + `SyncTraysNow`), not by a
  replay's jump.
- **The Vapor zone blocker** in the staged duels keeps zone choices fixed for the byte-equal rows.
- **`earlytray`** is a board-level mutant (the tray drawn before its message plays), not an engine one.
- **F5's tamper** is done by the board (`DebugFormTamper`, the form's codes flipped before Confirm) in every run of F5;
  the engine's `nodrop` only turns the drop handling off.
- **The P rows** run only with `-padcheck -padrows reveal` (not in the default pad parts).
- `DebugRevealsPlayed` keeps the last 64 entries; `DebugDropLines` is a counter.

Found by the evidence pass (2026-12-18), not fixed (the one fix round was used; filed as tickets):

- **Token summons get no form.** Scapegoat's four Sheep Tokens are still asked one zone at a time: a token comes from
  no location, and the "public origin" guard (R15) refuses it. This falls short of decision 3.
- **The pad legend on the form is the plain duel's** ("X pin"), though X confirms and Y reads.
- **The lookahead still runs once per chain link for a single effect summon** (Monster Reborn): about 130 ms on the
  main thread late in a long duel; the in-app cost was not measured.
- Long names are cut with no ellipsis; predicted tags show under tray slots before their cards land; "Swap" pills
  cover the ghosts' stats; the `reveal-form-5` shot is taken with a move pending, so no plain five-row or N of M shot
  exists; harness mutant `nodrop` fails R12 as well as R2.

## Owner decisions

1. **Default switch position: face-up Attack.** Decided (owner, 2026-12-17).
2. **Zones fill automatically, left to right, with an optional move.** Decided (owner, 2026-12-17).
3. **The tray covers every effect that reveals Deck-top cards; the form covers any effect that summons several
   monsters.** Decided (owner, 2026-12-17).
4. **Built after board redesign stage 1 (JAK-94) landed.** Decided (owner, 2026-12-17). It landed as 0dff91e.

Defaults taken while building (recommendation first; say if another was meant):

5. **The form is found by a scratch-copy lookahead, not by card-specific rules** (taken: it is what makes decision 3
   true for cards nobody listed). Offered: a list of known cards.
6. **A single summon uses the form only when its monster comes from your open tray** (taken: an ordinary Special
   Summon keeps today's two prompts, now with the card named). Offered: the form for every Special Summon.
7. **"To hand" and "To Graveyard" tags are predictions until the core moves the card**, marked as the design note
   says (taken: the core does not tell a client in advance). Offered: no tag until the card moves.
8. **No form in tag duels in this stage** (taken; the tray works there). Offered: build it now.
9. **The checks live in `-revealcheck` and `-padcheck -padrows reveal`, not in `-boardcheck`** (taken: the staged
   duels are its own; `-boardcheck` must still pass). The ticket named `-boardcheck` rows.
10. **A revealed card that goes to the opponent's hand is named in the log** (taken: it was revealed to both
    players). Offered: keep "a card".
12. **Only X confirms the form; Start stays pause, also while the form is up.** Decided (owner, 2026-12-18): X only.
    This was the designer's recommendation. First built as "X or Start confirms", as the ticket said (39493c2); changed
    in the follow-up: pad row P5 is now "Start on the form pauses and confirms nothing", with the mutant
    `p:startconfirm`.
13. **Reduced motion keeps the tray's read times** and drops only the motion (taken, the designer's point).
14. **The N-of-M counter reads "1 of 2 chosen"**: chosen of how many can be summoned (taken).
11. **The zone prompt names its card everywhere** ("Choose a zone for X"), not only in the fallback (taken).
