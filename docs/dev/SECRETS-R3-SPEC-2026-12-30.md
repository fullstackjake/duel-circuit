# Secrets, stage R3: build spec (JAK-60), 2026-12-30

Ten more secrets, for 37 in all: three you find by doing something on a screen, two about lessons and the Road, and five for a day of the week.
One of them brings a new hidden guest, Bryony. This page replaces the R3 parts of [SECRETS-SPEC-2026-12-01.md](SECRETS-SPEC-2026-12-01.md)
and its refresh. Every player-facing word is in [SECRETS-R3-WORDS-2026-12-30.md](SECRETS-R3-WORDS-2026-12-30.md) ("the words file"): paste from there.
This page wins on conditions, gates, files and code.

Line numbers were read at `f7a3231`. (`d95299e`, merged since, changes only Album screens and `DuelController.AlbumCheck.cs`, up to about 49 lines.) Short names:
`Camp/` is `src/Ygo.Engine/Campaign/`, `UI/` is `unity/Assets/Scripts/`, `Harness/` is `src/Ygo.Harness/`, `Acc` is `Camp/Accomplishments.cs`.

## 1. What the player gets

- After the story's finale, Gus's old bell hangs by Baz's chalkboard in the Back Alley. It can be rung with the mouse or the gamepad.
- On Mondays a delivery driver, Bryony, stops at the shop. Beat her to the first Pick of the week and she joins the guest list. She plays only on Mondays.
- She has a small story of her own over two more secrets: a card with no address, and a postcard.
- Each weekday from Monday to Friday, and Sunday, has something of its own to find. Saturday waits for R4.
- Two new card backs, the first secret mat tint (worn from the Locker), an Album page, three titles, a poster, a keepsake.
- Six new hints in the shop's footer, and 24 new everyday lines from Gus so the hints stay rare.
- Nothing pays DP. Nothing is given to an old save on load.

Not in R3: Old Timers' Night, `counter-fresh`, `all-week`, `old-timers` (R4), the dry-spell nudge (R2's D1), a portrait or card back for Bryony.

## 2. The secrets

### 2.1 The table

| # | id | scope | Name | `need:` | `pays:` | find |
|---|---|---|---|---|---|---|
| 28 | `ring-the-bell` | event | Ring the Bell | `event:bell seen:finale` | `scene:gus-bell title:rang-the-bell` | few |
| 29 | `twice-on-purpose` | event | Twice, On Purpose | `event:lessonagain` | `scene:vera-twice title:on-purpose` | curious |
| 30 | `early-delivery` | event | Early Delivery | `event:pickbought on:mon day.duels==0` | `scene:bryony-arrives` | curious |
| 31 | `signed-for` | duel | Signed For | `won vs:bryony` | `keepsake:37265642:common scene:bryony-signed` | most |
| 32 | `return-address` | event | Return Address | `event:postcard on:mon found:signed-for` | `back:parcel-tape scene:bryony-postcard` | few |
| 33 | `throwback` | duel | Throwback | `on:tue won own deckage>=10` | `scene:gus-throwback` | curious |
| 34 | `trade-night` | duel | Trade Night | `on:wed won own decksigs>=3 seen:tag-night` | `back:trade-binder` | curious |
| 35 | `homework` | duel | Did the Homework | `on:thu won firsttry scouted` | `title:homework` | curious |
| 36 | `ryos-night` | duel, `tag: yes` | Ryo's Night | `on:fri won tag partner:rookie-ryo youfinished==0 theirs==0 lasthit>=1` | `scene:ryos-night poster:ryos-night` | curious |
| 37 | `by-the-window` | duel | By the Window | `on:sun won turns>=20 vs:old-gus,hollis,goat-control` | `tint:window-seat` | curious |

`goat-control` is Wren's character id. All ten have `hidden:` and `find:`. An `event` entry has one `pays:` group and no `repeat:`.

### 2.2 Where each hint lives

| Secret | Hint | Gate |
|---|---|---|
| `ring-the-bell` | new footer | `after: finale` |
| `early-delivery` | new footer | `day: mon` |
| `throwback` | new footer | `day: tue`, `band: Intermediate+` |
| `trade-night` | new footer | `day: wed`, `after: tag-night` |
| `homework` | new footer | `day: thu` |
| `ryos-night` | new footer | `day: fri`, `after: tag-night` |
| `twice-on-purpose` | shipped: Vera, scene `gus-lessons` in `story.txt` | the scene's own |
| `signed-for` | the last line of the new scene `bryony-arrives` | found `early-delivery` |
| `return-address` | `lose:` in `bryony.profile` | you beat her |
| `by-the-window` | shipped: `calendar.txt:63` and Gus's Sunday `dayturn` | Sunday |

All four gate words (`hint: day: after: band:`) exist in `ShopVoice.Parse` today. A `day:` pool never plays without a calendar, and the secrets behind them can't be found without one
either, so the two agree. Throwback's trigger needs no gate of its own: in 2005 to 2012 no built-in deck is ten years old, and the condition can't be met before about 2012 (section 10).

### 2.3 New checks

| Key | Meaning | Source | Edges |
|---|---|---|---|
| `event:<name>` | the screen event being raised | the `name` given to `Raise` | On an `event` entry only, and exactly one there |
| `on:<day>[,<day>]` | today is one of these days | `IGameCalendar.Weekday`, 0 is Monday | False when the calendar is null or not `Running`. `NullCalendar.Weekday` is 0, so without that test every day would be a Monday |
| `firsttry` (flag) | the first win of this match, with no loss before it | `LostRun == 0 && Reward?.FirstWin == true` | False with no reward (Road, Time Capsule) and in any rematch |
| `scouted` (flag) | you opened the opponent's scouting report today | new `DuelContext.Scouted` (2.4) | A tag match: either opponent. No shipped entry uses that: `homework` has no `tag: yes`, so it is found one-on-one only (corrected 2026-12-30) |
| `deckage` (number) | the shop's year minus the year of the newest card in your main deck | new `SecretFacts.FirstYear`, `ShopYear` | A card with no known year counts as this year (age 0). An empty deck fails, whatever the operator |
| `decksigs` (number) | how many characters' signature cards are in your main or Extra Deck | new `SecretFacts.Signatures`, `DuelContext.ExtraDeck` | Base codes, each signature once. Copies don't add |
| `tint:<id>` (reward) | a mat tint | `road.txt` | As `back:` |

`day.duels` (shipped) now also works in secrets. It reads the calendar directly, false when none runs. All new checks are secret checks: refused on `day` and `week` entries.

The calendar counts a duel before `AfterDuel` runs and turns the day after it (`UI/CampaignState.Career.cs:84`), so `on:` always sees the duel's own day. A win that ends Tuesday still counts for Tuesday.

### 2.4 The two memories

| Total | Written | Read |
|---|---|---|
| `career lesson-<lesson id> <n>` | each time one of the three chain lessons is passed | all three at 2 or more: raise `lessonagain` |
| `career scouted-<character> <day+1>` | each time a scouting report shows a character | `scouted`, when it equals today + 1 |

- A lesson passed in an older save has no total. If its `Seen` key is there and its total is 0, count it as 1 first. So an old save needs each lesson once more, not twice.
- First Light (the first duel's lesson) never counts.
- Writing a `scouted-` total removes those from other days, so a save holds today's only. Nothing is written with no running calendar.

### 2.5 Why Trade Night has a gate

The starter `classic` (Legendary Dragons) and `classic-2011` already hold three signatures as sold: Gus's, Ryo's and Ilse's. A new save starts on a Wednesday (`Camp/GameCalendar.cs:117`), and that first
day lasts until the Beginner Circuit is cleared. Without a gate, that player finds Trade Night with their first win. `seen:tag-night` is also when its hint can first play. It only delays the problem for
that one starter: see D1.

## 3. Parts

A, B and C build at the same time against the stubs (section 4). D1 and D2 follow, side by side. No file is in two parts.

### 3.1 The file table

| Part | Agent | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose | `Acc`, `Camp/Secrets.cs`, `Camp/CareerStats.cs`, `Camp/Guests.cs`, `Camp/CalendarSchedule.cs`, `Camp/Road.cs`, `Camp/Souvenirs.cs` |
| **B** data | general-purpose | `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt`, `campaign/road.txt`, `campaign/spreads.txt`, `campaign/guests.txt`, `campaign/calendar.txt`, `personalities/bryony.profile` (new) |
| **C** harness | general-purpose | `Harness/SecretsTest.cs`, `Harness/Arbitrage.Secrets.cs`, `Harness/CareerTest.cs`, `Harness/RoadTest.cs`, `Harness/AlbumTest.cs`, `Harness/CampaignTest.cs`, `Harness/CalendarTest.cs`, `Harness/WallStudy.cs` |
| **D1** Unity, duel side | Unity Architect | `UI/DuelController.cs`, `UI/DuelController.Career.cs`, `UI/DuelController.Guests.cs`, `UI/DuelController.Scouting.cs`, `UI/CampaignScenes.cs`, `UI/DeckEditor.cs`, `UI/DuelistPickers.cs`, `UI/DuelController.FinalCheck.cs`, `UI/DuelController.ClimbCheck.cs` |
| **D2** Unity, screens and check | Unity Architect | `UI/CampaignState.Secrets.cs`, `UI/CampaignScreen.cs`, `UI/CampaignScreen.Alley.cs`, `UI/CampaignScreen.Pad.cs`, `UI/CampaignScreen.RoadLog.cs`, `UI/ShopScreen.cs`, `UI/ScorebookScreen.List.cs`, `UI/ScorebookScreen.Career.cs`, `UI/DuelController.SecretsCheck.cs`, `UI/DuelController.PadCheck.cs`, `UI/DuelController.PadCheck.Campaign.cs`, `UI/DuelController.AlbumCheck.cs` |

One new file, a `.profile`, outside Unity's `Assets`, so no new `.meta`.

**What differs from the old spec and the refresh, and why**

| Old | Now | Why |
|---|---|---|
| `event:shopbuy:pick` | `event:pickbought` | An id can't hold a colon; the shipped parser refuses the old form |
| A separate "Found" overlay on open screens (old 8.3) | The campaign screen's own unlock flow (3.6) | It already shows waiting cards and scenes in order. No new screen |
| One note in the scout panel's click covers every Scout button | The panel itself reports what it showed (3.5) | There are about 25 callers; every one ends in `ShowScouting` (`UI/CampaignScenes.cs:509`) |
| Ryo's Night: Ryo finishes | plus `theirs==0 lasthit>=1` | A deck-out or an opponent's own card also leaves `youfinished` at 0 |
| Trade Night: three signatures | plus `seen:tag-night` | 2.5 |
| Return Address: the back only | plus `scene:bryony-postcard` | The words file's scene. The reward kind exists |
| A secret `road.txt` item is a back | or a tint | `Road.cs:328` refuses the tint today |
| Bryony is only locked on other days | also hidden until found, in every list and total | An unknown `unlock:` rule opens a guest (`Guests.cs`, `Meets`), and Free Play offers every character with `ladder: 0` |

**Keep for R4** ([SECRETS-R4-DESIGN-2026-12-30.md](SECRETS-R4-DESIGN-2026-12-30.md), its section 7): the entry `throwback` by that id, a duel entry found by a win; entries checked in file order, each find written before the
next is checked; new lines appended at the end; the tests' lists as tables.

**Also no edit:** `Camp/CardRenumbers.cs` (section 5), `Camp/Profile.cs`, `Camp/RoadPlay.cs`, `Camp/GusPick.cs`, `Camp/ShopVoice.cs`, `Camp/GameCalendar.cs`, `UI/CampaignScreen.RoadStand.cs` (it draws `Souvenirs.Catalogue`),
`UI/CampaignState.Career.cs`, `Harness/FullStrengthTest.cs` (it reads every guest, and passed with Bryony added).

### 3.2 Part A: engine

**`Acc`**

```csharp
public enum AccScope { ..., Event }                       // appended last

// DuelContext
public IReadOnlyList<uint> ExtraDeck = Array.Empty<uint>();   // your Extra Deck, base codes
public bool Scouted;                                          // an opponent's report was opened today

// Accomplishments
/// <summary>A screen event happened: finds each hidden event entry that names it and whose checks hold. Found ones are skipped. The caller saves.</summary>
public CareerResult Raise(Profile profile, string name, IGameCalendar? calendar);
/// <summary>What only the loaded game can tell: character ids and card codes the data names that don't exist. Adds to Problems; returns the new ones.</summary>
public IReadOnlyList<string> CheckNames(Func<string, bool> characterExists, Func<uint, bool> cardExists);
```

*Lists.* `Flags` and `SecretFlags` gain `firsttry scouted`; `ContextKeys` gains `deckage decksigs`; `IdWords` gains `event on`; `RewardKinds` gains `tint`. The scope switch (`:339`) gains `event`.
In `CheckProblem` (`:525`), `on` may take several ids like `vs`; each must be in `Weekdays` and none twice. In `ReadRewards`, `tint:` is checked as `back:` is.

*Problems found in `Close()` (`:231`).* One bad line, one problem:

- an `event` entry that isn't hidden, or has no `event:` or two of them;
- on an `event` entry, any check but `event: seen: found: on: ngplus day.duels`: nothing else has an answer without a duel;
- `event:` on any other scope;
- **JAK-230, case 2:** comparisons with a number on one key that no number can meet (`endlp>=5 endlp<=1`). Keep a low and a high for each key over `>=`, `<=` and `==`; report the key when low is above high.
  Key-against-key checks are left out. Two `on:` checks with no day in common are the same problem.

*`CheckNames`,* **JAK-230, cases 1 and 3.** It reads `vs:`, `partner:`, `finisher:sig:` (character ids) and `finisher:code:`, `usedorplayed:code:`, `card:`, `keepsake:` (codes, through `CardRenumbers.Current.Map`).
Card checks are skipped when no card data is loaded (the caller passes `_ => true`). It must be safe to call twice: no problem is listed twice.

*`Met` (`:1106`)* gains a last parameter `IGameCalendar? calendar`. `on:` and `day.duels` read it and need `Running`. The other `day.` keys go on reading `facts`. An `event:` check compares with the raised name:
pass it as a private `string raised = ""`.

*`Raise`.* For each `Event` entry not yet found (`Secrets.Found`) whose `event:` is `name`: check `Need` with `stats` null and an empty context; on a match make the record with `Times = 1`, then `FirstTime`. At the end `NoteFirstFind`, and
insert the `scorebook` event under `AfterDuel`'s rule (`:954`). An unknown name returns an empty result. It never touches DP, the week's set, repeat pay or the calendar.

*Elsewhere.* `FindNow` (`:783`) also accepts `Event`. `Grant` (`:1500`): `case "back": case "tint":` share the one `profile.Road.Souvenirs.Add(r.Id)`, so step 10's source guard still counts the same giver lines. `Listed` (`:770`)
includes found `Event` entries. `UnlockText` and the back-fill skip hidden entries already.

**`Camp/CareerStats.cs`**

```csharp
public const string LessonPrefix = "lesson-", ScoutedPrefix = "scouted-";
```

Not added to `Keys`, so no data line can name them. Both are ordinary totals.

**`Camp/Secrets.cs`**

```csharp
// SecretFacts
/// <summary>The first year a card was printed in the TCG, by base code; 0 when unknown.</summary>
public Func<uint, int> FirstYear = _ => 0;
/// <summary>The shop's year for this save; 0 when unknown.</summary>
public Func<Profile, int> ShopYear = _ => 0;
/// <summary>Every character's signature, base codes, each once.</summary>
public Func<IReadOnlyCollection<uint>> Signatures = () => Array.Empty<uint>();

// Secrets
/// <summary>Counts a passed chain lesson; true when all three have now been passed twice or more.</summary>
public static bool PassLesson(Profile profile, string lessonId, bool seenBefore);
/// <summary>Remembers that a character's report was opened today; drops other days'. Nothing without a running calendar.</summary>
public static void NoteScouted(Profile profile, string character, IGameCalendar? calendar);
public static bool ScoutedToday(Profile profile, string character, IGameCalendar? calendar);
/// <summary>Shop year minus the newest card's year; -1 when the deck or the year is unknown.</summary>
public static int DeckAge(Profile profile, IReadOnlyList<uint> main, SecretFacts facts);
public static int DeckSignatures(IReadOnlyList<uint> main, IReadOnlyList<uint> extra, SecretFacts facts);
```

`deckage` fails when `DeckAge` is -1, whatever the operator. `FirstYear` is bound to `Printings.FirstYear(code, alias)` (`src/Ygo.Engine/Data/Printings.cs:319`), `ShopYear` to `Circuits.ShopYear` (`Camp/Profile.cs:2598`),
`Signatures` to the values of `CardUnlocks.Signatures` (`:324`) above 0. The shop's year is read after the win is recorded, so a win that brings in a new year uses the new year.

**`Camp/Guests.cs`**

```csharp
// Guest
public bool Hidden;           // "hidden: yes": in no list and no total until unlocked
public bool RateRematch;      // "rate: rematch": every win pays the rematch rate
// GuestList
/// <summary>The guests a screen may show: all but hidden ones that are still locked.</summary>
public IReadOnlyList<Guest> Listed(Circuits circuits, Profile profile);
```

- `Meets` (`:180`): `case "secret": return Secrets.Found(profile, arg);` before `default`, which goes on returning true. `RuleText` for it returns `""`.
- `Parse`: read `hidden:` and `rate:`. Any other `rate:` value is ignored.
- `Record`: for `RateRematch`, `FirstWin = false`, `Repeat = true`, `rematch = true` from the first win on. So a win pays 150 DP (75 with a loaner), a loss 50, a concession 0, and level-ups pay tokens only. `PrizeDue` is false for such a guest.

**`Camp/CalendarSchedule.cs`**: `TargetName` (`:270`) gains `case "guest" when arg.Length > 0: return arg;`. `Check` (`:303`) can't see the guests: C tests that the id is a guest's. Without this, one line in `calendar.txt` is a problem, and a problem turns the whole calendar off.

**`Camp/Road.cs:328`**: a secret item may be a `back` or a `tint`; the message becomes "a secret opens a back or a tint only". **`Camp/Souvenirs.cs`**: `Catalogue` and `Buy` go by `Secret`, not by kind; confirm that and correct the comments.

**A's test:** `--secrets-test` steps 2, 3, 8, 15, 16 and 17 (3.4). Each fails without A.

### 3.3 Part B: data

LF endings. Words come from the words file; the section is given each time.

**`campaign/accomplishments.txt`**, after R2's entries, in 2.1's order. `need:`, `pays:`, `find:`, `tag:` are 2.1's; `text:`, `hidden:`, titles and poster are the words file's section 2. For example:

```
acc: ring-the-bell | event | Ring the Bell
text: Ring the shop's old bell in the alley
hidden: Gus: My old bell's out back with Baz now. | shop.txt footer
need: event:bell seen:finale
pays: scene:gus-bell title:rang-the-bell
find: few
```

Extend the header:

```
#   scope event: a screen event finds it, not a duel. Hidden only, exactly one event:<name>, and no check but
#                                       seen: found: on: ngplus day.duels. Names: bell, lessonagain, pickbought, postcard
#   More secret checks: on:<day>[,<day>] (mon to sun; never without the calendar) firsttry (this match's first win, no loss
#                                       before it) scouted (you opened their report today) deckage (the shop's year minus your
#                                       main deck's newest card's) decksigs (characters whose signature is in your deck)
#   More rewards: tint:<id> (road.txt's souvenir, opens "secret <this entry>")
```

**`campaign/road.txt`**, the backs after `dented-armor`'s line, the tint after the last tint's (`:315`); the header's `opens:` words stay true:

```
souvenir: back | parcel-tape | Parcel Tape | 0 | secret return-address | bg=#C8A070 fg=#5A3F2A accent=#B8432F motif=ticket-punch
souvenir: back | trade-binder | Trade Binder | 0 | secret trade-night | bg=#1F3A5F fg=#F4EEE0 accent=#F2C14E motif=dotted-line
souvenir: tint | window-seat | Window Seat | 0 | secret by-the-window | bg=#2F4A5A motif=wash
```

**`campaign/spreads.txt`**, before `spread: the-road` (`:178`), which must stay last. `note:` and `done:` are the words file's section 6:

```
spread: the-shoebox | The Shoebox | old-gus
hidden: yes
count: no
opens: after:gus-throwback
note: (words file)
done: (words file)
slot: printed:2002-2004 rarity:common      (this line six times)
slot: printed:2002-2004 rarity:rare        (twice)
slot: printed:2002-2004 rarity:super
slot: printed:2002-2004 rarity:ultra
```

The remarks in brackets are not part of the lines. Ten slots, as the note says.

**`campaign/guests.txt`**, last block, and in the header `unlock: ... | secret:<id>`, `hidden: yes`, `rate: rematch`:

```
guest: bryony dinosaurs-rage
unlock: secret:early-delivery
hidden: yes
rate: rematch
blurb: Drives the Monday truck. Unloads one crate, then sits down for a duel while the engine cools.
prize: 0
```

**`campaign/calendar.txt`**: `event: bryony | guest:bryony | 1 | mon` after `capsule` (`:47`), and `guest:<id>` in the header's list of targets.

**`personalities/bryony.profile`**: the words file's section 5, as it is. It is a complete profile, with `skill: 1.0` and `decks: dinosaurs-rage`.

**`campaign/story.txt`**: the seven scenes of the words file's section 4, where it says. **`campaign/shop.txt`**: the words file's section 3 at the very end of the file, plain lines first. `numbered: footer 70` stays.

**B's check:** `--texts-check` and `--campaign-test` once A's parser and C's counts are in.

### 3.4 Part C: harness

`SecretsTest.Breaks` gains `events week bryony names`. `Fixtures` returns all 37 in the data's order. An event entry's fixture prepares a save and a calendar and calls `Raise`; `Table` gains a scope for it.

| Step | Asserts | `--break` expectation |
|---|---|---|
| 1 `data` (extended) | 37 entries with exact scope, need, tag, pays, find; the new titles and poster; each `back:` and `tint:` is a price-0 `secret <same entry>` item, and the other way round (2 secret backs become 4, plus 1 tint); `HintIds` gains the six of 2.2; 14 hints to 56 plain at most; `LateRecord` extended by the 30 new footers, after the old ones | as R1 |
| 2 `grammar` (extended) | one problem for each case in 3.2; a colon in an event name; `on:noday`; a `tint` with a price | as R1 |
| 3 `edges` (extended) | each fixture finds its own; near misses don't: the day before and after for every `on:`; no calendar; 19 turns; a loaner; a deck 9 years old; a card with no year; an empty deck; 2 signatures; a signature only in the Extra Deck counts; two copies of one count once; `tag-night` unseen; one loss before; a rematch; a report opened yesterday; the second tag opponent's report counts; you land the last hit; Ryo wins by deck-out | 19 turns still count |
| 4 `once`, 7 `save`, 8 `listing`, 9 `triggers`, 10 `guard` (extended) | as in R2, over 37; two tokens in all still; an R2 save writes the same bytes; found event entries are listed and unfound ones are in no list | as R2 |
| 13 `looks` (extended) | the tint: absent from `Catalogue` until found, `Buy` refuses it, `Equip("tint")` works, survives New Game+; `Souvenirs.Count` 2 becomes 5 | as R2 |
| 15 `events` | each event finds its entry once; the second `Raise` changes no byte of the save; an unknown name, a listed entry and a wrong day do nothing; DP, tokens and the calendar are the same after 100 raises; the lesson count from a new save (2 passes each) and an old one (1 more each); `pickbought` after one duel does nothing | the second raise pays again |
| 16 `week` | through a real `GameCalendar`: a duel that ends its day still has that day; `scouted-` totals of other days are dropped; both new totals save and load | the next day's weekday |
| 17 `bryony` | a new save: not in `Listed`, not unlocked. After Early Delivery: both. `StartBlocked("guest:bryony")` is null on a Monday and a text on the other six days, null with no calendar. Ten wins pay 150 each, `Repeat` true, no prize; loss 50; concession 0. The first win finds Signed For and gives one Common Sabersaurus. The calendar's `guest:` target is a guest in `guests.txt` | the first win at the circuit's rate |
| 18 `names` (JAK-230) | `finisher:sig:nobody`, `keepsake:99999999:common` and `endlp>=5 endlp<=1` give one problem each; the shipped file gives none; a second call adds none | no problem for each |

**`Arbitrage.Secrets.cs`**: X1 wants 37 and allows the kind `tint`. X2 and X3 expect one more keepsake copy (2). `Lap()` works through duels only: raise the four events next to it. **X9, new:** 200 Mondays of Bryony wins, with your own
deck and a loaner, never pay more than the same number of circuit rematches; raising all four events 1,000 times earns 0 DP and 0 tokens. Its control pays the first-win rate and must fail.

**Edits to existing tests**

| File | Edit |
|---|---|
| `CareerTest.cs:258` | hidden 27 becomes 37. The listed counts must not change |
| `RoadTest.cs:711-720` | 2 secret backs become 4; add the tint; one owned still makes 9 backs |
| `AlbumTest.cs:1840`, `:2547` | 10 spreads become 11 |
| `CampaignTest.cs:541` | `GuestDeckExists` also looks in `decks/structure`: `dinosaurs-rage.ydk` is there, and the check fails without this |
| `CampaignTest.cs:568` | add `dinosaurs-rage` to the exempt decks: Bryony isn't a late wall, and an open report for that deck would reach Vera's early match (`:575`) |
| `CampaignTest.cs:632-640` | `openAlone`: leave out hidden guests, and check Bryony is still locked there |
| `CampaignTest.cs:2126` | Vera is the sixth of seven, and the last guest that isn't hidden |
| `CampaignTest.cs:2187` | the prize-once loop skips `RateRematch` guests |
| `CalendarTest.cs:234-241` | `want` gains `("bryony", "guest:bryony", 1, false)`; `wantCount` 10 becomes 11 (its break, 9, becomes 10) |
| `WallStudy.cs:204` | skip `Hidden` guests: Bryony is no wall |

**C's test:** every `--break` must fail its step.

### 3.5 Part D1: Unity, duel side

**The names D1 calls** (D2 writes them; the stubs have them):

```csharp
// UI/CampaignState.Secrets.cs
/// <summary>A screen event: finds its secret, queues its card and scenes, and saves. False when nothing was found.</summary>
public bool RaiseSecret(string name);
/// <summary>A scouting report was shown for these characters.</summary>
public void NoteScouted(IEnumerable<string> characters);
/// <summary>Whether a duelist may be named outside the story: false for a hidden guest you haven't beaten.</summary>
public bool MayShow(string characterId);
```

**`UI/DuelController.cs`**

- `FinishChainLesson` (`:2974`): read `bool before = Seen.Contains(lesson.SeenKey)` first. Then `Seen.Add`, `Secrets.PassLesson(profile, lesson.Id, before)`, `Save()`, and when it returned true `RaiseSecret("lessonagain")`. Its card shows when you leave for the campaign screen.
- `IsFreeCharacter` (`:7169`): return false when `!MayShow(p.Id)`, before the `Ladder == 0` rule. The menu's "N of M duelists" (`:853`, `:6059`) counts only `MayShow` characters in M.
- The tag setup (`:882`) uses `IsFreeCharacter` already.

**`UI/DuelistPickers.cs:93`**: a deck's second column names the first character, by id, who plays it. For `dinosaurs-rage` that becomes Bryony (today it is Sorrel Kade, id `tri-brigade`). `DuelistPickerData` gains `public Func<string, bool> Named = _ => true;`, the owner
loop skips characters it refuses, and both callers (`DuelController.cs:7299`, `DeckEditor.cs:2967`) set it from `MayShow`.

**`UI/DeckEditor.cs:2967`**: `OpponentPickerData` has `Offered = _ => true`. Give the editor `public Func<string, bool>? MayShow;`, set by D1 in `DuelController.cs`, and offer `i => MayShow?.Invoke(_roster[i].Id) ?? true`.

**`UI/CampaignScenes.cs`**: `Scout` gains `public string Id = "";`. New `public Action<IReadOnlyList<string>>? ScoutShown;`, called once in `ShowScouting` (`:509`) with the ids that aren't empty.

**`UI/DuelController.Scouting.cs:29`**: `ScoutsFor` sets `Id` to the given character, or when that is empty to the roster character whose `Name` is `who`. Names are unique (checked). Don't pass the found id on to `_campaign.Scout`: that would change which report is shown.
So no caller changes. An alley regular's handle matches nobody and gives no id.

**`UI/DuelController.Career.cs`**: `CareerContext` (`:95`) sets `ExtraDeck` like `Main(0)`, and `Scouted` when `Secrets.ScoutedToday` holds for the opponent or, in a tag duel, the second opponent (`_partners[1]`). `InitCareer` sets `ScoutShown`.

**`UI/DuelController.Guests.cs`**

- `ShowGuests` (`:27`): take `GuestList.Listed(...)` once and use that list for the rows and for every lambda's index. `GuestVersus` (`:114`) uses `IndexOf` in `All`: change it to the same list.
- For a guest with a blocked day (`StartBlocked("guest:" + id)`), the row's status is that text ("Mondays · in 3 days"), its Duel button is dimmed, and its hover is the words file's line. Ask again in `GuestVersus` and at the duel's start, as the results' Rematch goes there.
  Never ask in `FinishGuestDuel`: a duel begun on Monday counts.
- For `RateRematch`, the status never says "First win: +0 DP". Before a win it is empty; after, "Beaten 3x: they can partner you in tag duels", as for others.
- Scout stays open on other days.

**Existing checks:** `DuelController.FinalCheck.cs:326` wants six rows on a save without her: compare with `Listed`, and keep 6. `ClimbCheck.cs:376` loops over `All`: use `Listed`.

**D1's test:** rows 25, 28 and 29. Until D2's rows exist, `-finalcheck`, `-careercheck` and `-padcheck`.

### 3.6 Part D2: Unity, screens and the check

**`UI/CampaignState.Secrets.cs`**

- `RaiseSecret`: `Career.Raise(Profile, name, Calendar)`; no finds, return false. Else do what `DebugFindSecret` does (cards to `PendingUnlocks`, `QueueAlleyStory`, `Save`).
- `BindSecrets` sets `FirstYear`, `ShopYear`, `Signatures`, and calls `Career.CheckNames` with the roster and `_cards`, logging each new problem as `LoadCareer` does.
- `MayShow`: true unless a hidden guest has that id and `Profile` hasn't beaten it (true with no such guest; false with no save).
- `SecretGave` and `SecretRewardWord`: the words file's section 6 (`tint`, "Mat tint"; Early Delivery's second line and "Guest"). "Guest" isn't a reward kind: it applies to an entry that a guest's `unlock: secret:<id>` names. `SecretRewardWord` is static and is called from
  `ScorebookScreen.List.cs:189`: make it an instance method.

**How a find is shown.** On the campaign screen: raise, then `Open()` again; its card and scenes play at once. In the shop, a lesson or the Road: they wait and play when the campaign screen opens. If the game is closed before then, the record, the reward and the queued scene are safe
(`QueueAlleyStory` saves its queue, `UI/CampaignState.Alley.cs:87`). The Found card is lost, because `PendingUnlocks` isn't saved; the Scorebook still has the entry. Accepted: listed accomplishments work the same.

**`UI/CampaignScreen.Alley.cs`, the bell.** In `BuildAlleyMap` (`:282`), after the rows, only when `profile.Seen` has `finale`:

- a 40 x 48 hit box at x 0, 28 under the top of the chalkboard's row (index `Tables.Count + 1`), a child of `_circuitList`; in it a bell of 28 x 32 at (6, 8), drawn from theme colours;
- tooltip "The shop's old bell"; a click plays an existing bell sound if there is one, else "click", swings it 12 degrees each way over 0.4 s, and calls `RaiseSecret("bell")`; at most one ring a second;
- it rings every time, before and after it is found, and never says there is anything to find;
- after a find, `Open()`.

**`UI/CampaignScreen.Pad.cs`.** `Ui.Clickable` in `_circuitList` puts the bell in the "list" zone (`:66`). Left from the chalkboard's row must reach it and Right must go back; if the shared search doesn't, add both to `PadMove` (`:286`). A rings it.

**`UI/ShopScreen.cs`.** A small `private void PickBought(PackSet set)` that raises `pickbought` when the calendar runs and the set is today's Pick (`IsPick`, `:363`). Call it after a successful `Charge` in both callers (about `:1495` and `:1654`), and in `BuyBox` (`:1712`) after `box.Opened`, which doesn't go through
`Charge`. Read `IsPick` before paying. Not from the deck editor's own Find in packs unless it goes through these paths.

**`UI/CampaignScreen.RoadLog.cs`, `BoonClicked` (`:110`).** Before `TakeBoon`, work out whether a postcard will really be sent: `boon == "postcard"`, the run is active and in its Boon phase, the boon is offered and unused, and the run isn't a route code. After `TakeBoon` and `Save`, raise `postcard`. Compare the state
before and after if that is simpler. No Road file may name DP (`Harness/LedgerCheck.cs:1494`).

**`UI/CampaignScreen.cs`, the Locker's Backs tab (`:1009`).** The tab shows when a back or a tint is owned. With a tint owned, the words file's line stands above, and under the backs a second row of tiles: "None", then each owned tint by `RoadArt.Thumb`. A click calls `Souvenirs.Equip(..., "tint", id)` and saves. Only owned ones, no count.
The backs' "None" and the tints' "None" are separate choices.

**`UI/ScorebookScreen.List.cs:91`**: found event secrets go under OVER A CAREER, after the career ones, drawn by `SecretRow`. Add `FoundSecrets(p, AccScope.Event)` to that group's "Found N secrets here". The header's tiers must not count them. **`ScorebookScreen.Career.cs:560`**: "Guests beaten X of Y" uses `Listed` for both numbers.

**Existing checks:** `DuelController.AlbumCheck.cs`, the spread count (`:3272` at `f7a3231`): 10 becomes 11.

**`UI/DuelController.SecretsCheck.cs`**: row 0 wants 37. New rows:

| Row | Proves | Mutant(s), each must fail the row |
|---|---|---|
| 24 | The bell: absent before the finale, there after; the pad reaches it from the chalkboard and leaves it; it rings with nothing said on another ring; the find's card, then its scene, on the campaign screen | `bellearly`, `bellpad`, `bellshow` |
| 25 | A lesson passed for real, twice each: nothing at five passes, found at six; an old save needs one each | `lessonagain` |
| 26 | The shop on a Monday: the Pick's pack finds it, the Pick's box finds it, another set doesn't, the Pick after a duel doesn't, Tuesday doesn't | `pickevent`, `pickbox` |
| 27 | The Postcard boon on a Monday's run finds it; "No boon", another boon and a route-code run don't | `postcard` |
| 28 | Bryony before: not in Guests, Free Play, the tag setup, the editor's picker or any total. Found: listed; on Tuesday the row, the versus and Rematch are blocked; on Monday a real duel starts, costs one part of the day, and pays 150 DP | `guestleak`, `guestday` |
| 29 | Real facts reach the engine: a card's year, the shop's year, 23 signatures, your Extra Deck; opening a report on the versus screen, the circuit row and a bracket marks that character | `unbindyear`, `unbindsigs`, `extradeck`, `scouted` |
| 30 | Window Seat: in the Backs tab once found, worn on your half of the mat in a duel, back to "None"; unfound, in neither the Locker nor the Road's stand | `tinttab` |
| 31 | The Found card's and the Scorebook's words for a tint and for the guest; an event secret's row under OVER A CAREER; no header number changes | `eventgroup`, `guestword` |

16 new mutants, 55 in all. `lessonagain`, `guestday`, `extradeck` and `scouted` are read in D1's files. `-padcheck` gains a row for the bell in `DuelController.PadCheck.Campaign.cs`.

**D2's test:** the whole check.

## 4. Stubs

One commit, made by the coordinator when the owner says commits are fine. It must build in the harness and in Unity, and `--secrets-test` must still pass.

| File | Stub |
|---|---|
| `Acc` | `AccScope.Event`; `DuelContext.ExtraDeck`, `Scouted`; `Raise` returning `new CareerResult()`; `CheckNames` returning an empty list |
| `Camp/CareerStats.cs` | `LessonPrefix`, `ScoutedPrefix` |
| `Camp/Secrets.cs` | `SecretFacts.FirstYear`, `ShopYear`, `Signatures`; `PassLesson` and `ScoutedToday` false; `NoteScouted` empty; `DeckAge` -1; `DeckSignatures` 0 |
| `Camp/Guests.cs` | `Guest.Hidden`, `RateRematch`; `Listed` returning `All` |
| `UI/CampaignState.Secrets.cs` | `RaiseSecret` false; `NoteScouted` empty; `MayShow` true |
| `UI/CampaignScenes.cs` | `Scout.Id`; `ScoutShown` |
| `UI/DeckEditor.cs` | `MayShow` |
| `UI/DuelistPickers.cs` | `DuelistPickerData.Named` |

B's data needs A's parser: until A is in, B's checks wait. After the stubs only the part named in 3.1 edits a file.

## 5. Save lines

**No new kind of line.**

| What | Kept as |
|---|---|
| Found, event secrets too | `acc <id> ...` |
| Lessons passed | `career lesson-<id> <n>` |
| Reports opened today | `career scouted-<character> <day+1>` |
| Backs and the tint; worn | the Road's souvenir line; its equipped line |
| Sabersaurus | a copy with the keepsake `secret:signed-for` |
| Bryony | derived from `acc early-delivery`; wins as any guest's |

`acc` and `career` are in `CardRenumbers.KeysWithoutIds` already (`:211-235`), and the keepsake's card id is on the collection's own line, so neither `IdFields` nor `KeysWithoutIds` changes. `CareerStats.cs:386` keeps any total whose name it doesn't know, so an older build doesn't lose them.
Proof wanted: `--renumber-test`; step 7's R2 save with the same bytes after load and save; a **copy** of the owner's save (section 8).

An event can't be farmed: `Raise` skips a found entry, and the record is written by the same call that gives the reward.

## 6. Text slots

Every slot has its words in the words file. Rule for all: a hint never names the secret, the reward or a number still to do.

| Slot | Key | Speaker | Longest allowed | Words file |
|---|---|---|---|---|
| 10 names, `text:`, `hidden:` | `accomplishments.txt` | Gus's notes quote the hint | name 32, text 70 (`Acc:166`) | 2 |
| 3 titles, 1 poster | `title:`, `poster:` | none | title 22 | 2 |
| 24 plain footers | `shop.txt`, `pool: footer` | Gus | 110 | 3 |
| 6 hint footers | the same, with `hint:` | Gus 4, Kit 1, Hollis 1 | 110 | 3 |
| 7 scenes | `story.txt`, `when: accomplish:<id>` | as listed | about 105 a line, 5 lines | 4 |
| Bryony's lines | `bryony.profile` | Bryony | as other guests | 5 |
| Blurb | `guests.txt` | none | 98 | 5 |
| Reward words, Locker line, tooltip, guest row | code, 3.5 and 3.6 | none | one line in its box | 6 |
| Shoebox note and done | `spreads.txt` | Gus | about 100 | 6 |

**The two files agree.** The words file's four requests (its section 9) are taken as they are. No line in it has to change. One thing it doesn't mention: Trade Night's extra `seen:tag-night`, which matches its hint's gate. Its `text:` stays true.

## 7. Traps

1. **`NullCalendar.Weekday` is 0, a Monday** (`Camp/GameCalendar.cs:51`). Always test `Running`.
2. **An unknown `unlock:` opens the guest** (`Camp/Guests.cs`, `Meets`, `default: return true`). With B's line and no A, Bryony is open on a new save (probe).
3. **An unknown calendar target turns the calendar off** (`UI/CampaignState.Calendar.cs:282`). A's `guest:` case must be in before B's line.
4. **Boxes don't go through `Charge`** (`UI/ShopScreen.cs:1712`).
5. **Free Play opens every `ladder: 0` character** (`UI/DuelController.cs:7169`), and the editor's bot picker offers the whole roster (`UI/DeckEditor.cs:2969`). A deck's owner in the pickers is the first by id (`UI/DuelistPickers.cs:93`).
6. **Guest rows are indexed by position** in `All` (`UI/DuelController.Guests.cs:27-64`, `:114`). A filtered list with old indexes starts a duel with the wrong guest.
7. **`AccScope` loops name their scopes** (`ScorebookScreen.List.cs:91`). A new scope is silently absent.
8. **`numbered: footer 70`.** New footers only at the end of the file.
9. **`the-road` must stay the last spread** (`AlbumTest.cs:2547`).
10. **An alley regular borrows the style of the first roster character whose first deck is its base** (`Camp/BackAlley.cs:1530`). No one's first deck was `dinosaurs-rage`, so such a regular was Balanced; now it plays with Bryony's knobs. Its skill, name and lines don't change, and it isn't weaker by rule. Accepted.
11. **`Seen.Add` before counting a lesson** would make a first pass look like a second.
12. **The day turns after `AfterDuel`.** Don't read the weekday again later in the results.
13. **`_opponentIndex` in the editor starts at 0**, the first character by id. That isn't Bryony today; don't rely on it.
14. **CPUs aren't touched.** `skill: 1.0`; difficulty comes from the deck.
15. LF endings; no `bin/` or `obj/` under `src/`; no card pictures; the owner's save is read or copied only; one Unity at a time (`mkdir build/.unity-lock`).

## 8. Verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/secrets
H="dotnet build/bin/secrets/Ygo.Harness.dll"      # run both blocks with bash: zsh doesn't split $H
$H --secrets-test
for s in data grammar edges once losses keepsake save listing triggers guard counters decks looks gift events week bryony names; do
  $H --secrets-test --break $s && echo "MUTANT PASSED: $s"; done
for t in career calendar campaign renumber weekend daytime road deckbuilding champions ladder full-strength album; do $H --$t-test || echo "FAILED: $t"; done
$H --texts-check
$H --road-check                 # read its text: it exits 0 even with problems
$H --arbitrage --only Secrets
$H --arbitrage --only Calendar
$H --arbitrage
python3 tools/check_color_literals.py
```

`--album-test` has four timing checks that failed on this Mac while other work was running; run it alone before blaming the change.

App checks, one at a time, from a check build ([DEVELOPING.md, App checks](../DEVELOPING.md#app-checks)):

```bash
/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath unity \
  -buildTarget OSXUniversal -executeMethod ProjectSetup.BuildMac -buildout "build/qa-secrets/Duel Circuit.app" -logFile build/qa-secrets/build.log
APP="$PWD/build/qa-secrets/Duel Circuit.app/Contents/MacOS/Duel Circuit"
run() { OUT="$PWD/build/qa-secrets/checks/$1${2:+-$2}"; mkdir -p "$OUT/mods" "$OUT/out"
        "$APP" -mods "$OUT/mods" "-$1" "$OUT/out" ${2:+-secretsmutant $2} -mute -logFile "$OUT/log.txt"; }
run secretscheck
for m in bellearly bellpad bellshow lessonagain pickevent pickbox postcard guestleak guestday unbindyear unbindsigs extradeck scouted \
  tinttab eventgroup guestword rewardword backtab backleak scene spread unbindvoice; do
  run secretscheck $m; done   # each must fail its row
for c in padcheck careercheck scorebookcheck campaigncheck rewardscheck layoutcheck tagcheck calendarcheck roadcheck shopcheck pickcheck \
  finalcheck climbcheck albumcheck editorcheck; do run $c; done
```

(`guestword` and `eventgroup` are row 31's; the last six mutants are R1's and R2's for rows this stage touches.) Delete a check's folder before running it again. Last: load a **copy** of the owner's save. Expect only what was found before, the same DP and tokens, no Bryony
in any list, and the original unchanged byte for byte.

Then Code Reviewer, one fix round, Evidence Collector, Technical Writer (`docs/DEVELOPING.md`; `docs/MODDING.md`, "Secrets (data)" at `:836`: the event scope, the new checks, `tint:`, `unlock: secret:`, `hidden:`, `rate:`, and JAK-230's three reports).

## 9. Not verified

- No R3 code exists. Every rule here comes from reading the code, except the probes below.
- **Needs the app:** where the bell sits and whether it is clear of the row beside it; the pad's way to it; how a find looks when it waits for the campaign screen; tint tiles in the Backs tab; Bryony's title on her plate.
- How often players will meet each secret. By the Window was measured with bots only.

**Probes run (2026-12-30, scratch copies; nothing in the repository changed).**

| Probe | Result |
|---|---|
| `--secrets-test`, `--campaign-test` on `f7a3231` | all 244 passed; all passed |
| The words file pasted in: hints to plain lines | Beginner 12:56, Novice 13:56, Intermediate and later 14:56; the check passes. Longest footer 90 characters, ASCII only |
| The same, `--secrets-test` | 243 pass; only the `HintIds` list fails, as expected |
| Bryony's profile and guest block added, `unlock: band:Novice` as a stand-in | full-strength, champions, ladder, renumber, daytime and calendar tests pass. `--campaign-test` fails five checks: scene triggers and `HintIds` (expected), the guest-deck line (it doesn't look in `decks/structure`), no written report for `dinosaurs-rage`, and Vera "6 of 7" |
| Her profile alone | road, deckbuilding, weekend, capsule and career tests pass |
| `unlock: secret:early-delivery` in today's code | unlocked on a brand-new save, empty text |
| `event: ... guest:bryony` in today's calendar | one problem, "unknown event target kind" |
| JAK-230's three lines in today's parser | 0 problems each |
| `event:shopbuy:pick`, scope `event`, `on:tue`, `tint:` today | each refused |
| Built-in decks (115) at least 10 years old, by shop year | 2005 to 2012: 0; 2013: 1; 2014: 3; 2015: 4; 2018: 11; 2020: 17; 2024: 36; 2026: 43 |
| Cards at least 10 years old, by shop year | 2011: 50; 2012: 613; 2013: 1,165; 2015: 1,840; 2026: 7,703 |
| Signatures | 23 characters, 23 cards, 4 of them Extra Deck |
| Signatures in the 115 decks | none in 70, one in 28, two in 14, three in 3: `classic`, `classic-2011`, `goat-control` |
| Turns, 600 bot duels against Gus's, Hollis's and Wren's decks | 58.7% reach turn 20; 25.2% are wins at 20 or more |
| The same, 120 duels with the planner on your side | 40.0% and 19.2% |
| Cards for the Shoebox (first printed 2002 to 2004) | Common 1,427, Rare 506, Super 370, Ultra 289 |
| Sabersaurus | 37265642, first printed 2006, has a Common |

## 10. Owner decisions

**Open.** Recommendation first; the build starts on the first option of each.

- **D1. Trade Night and Legendary Dragons.** Only after Tag Night / only after Tag Night, and a starter or structure deck exactly as sold doesn't count / four signatures instead of three. That starter comes with three signature cards, so even after Tag Night its owner may find this by accident on a Wednesday.
  The second needs a small rule in the engine; the third fits no built-in deck, so everyone must build for it.
- **D2. A box of the Pick counts for Early Delivery.** Yes / packs only. A player who buys the box has bought the Pick.
- **D3. Tints in the Locker.** Wear them from the Backs tab / only from the stand on the Road, as today's tints. Without the first, a player who has never opened the Road can't wear Window Seat.
- **D4. Bryony's title.** "the Truck Out Front" / "the Courier". The Blackwing duelist is already a courier. One word in her profile.
- **D5. How plain the hints are.** Oblique, as written / closer to the act. Only words change.
- **D6. Return Address's scene.** Keep it / the card back alone.
- **D7. Name Sabersaurus in the scene.** Yes, as Ines's scene names Mystical Elf / "a dinosaur card".

**Decided (owner, 2026-12-29).** Bryony plays `dinosaurs-rage` and ships without a portrait or card back; Did the Homework stays; four stages, of which this is the third.

**Decided (owner, 2026-12-01).** Her card is a Common Sabersaurus; she comes on Mondays only, always; a bell by the chalkboard; secrets may cost DP to try; nothing granted on load.
