# Secrets: build spec, 2026-12-01

The build of [SECRETS-CONCEPT-2026-12-01.md](SECRETS-CONCEPT-2026-12-01.md) (the concept, revised) and
[SECRETS-REALITY-CHECK-2026-12-01.md](SECRETS-REALITY-CHECK-2026-12-01.md) (the check), in five stages S1-S5. Where this
page and those two disagree, this page wins; section 2 says where and why. The code wins over all of it. `Camp/` is
`src/Ygo.Engine/Campaign/`, `UI/` is `unity/Assets/Scripts/`, `Harness/` is `src/Ygo.Harness/`.

**Base.** The Scorebook (JAK-57) is built and pushed, its Unity parts included (`main` at 15909d2). This page is written
against that committed code. Where it differs from `CAREER-SPEC-2026-12-01.md`, the code wins (section 2.3; the Unity facts
are in 2.3.1). The calendar (`CALENDAR-SPEC-2026-12-01.md`) is designed and decided, not built; S4 needs its Stage 1 and S5
its Stage 2. Line numbers are from the tree of 2026-12-01 and will drift.

Code read for this page: `Camp/Accomplishments.cs`, `CareerStats.cs`, `DuelStats.cs`, `DuelTally.cs`, `GameCalendar.cs`,
`Profile.cs` (`NoteResult`, `LossStreaks`, `NewGamePlus`, `New`, `Load`/`Save`, `Circuits.Record`/`RecordTag`/`Migrate`/
`IsTagCupOpen`/`IsFinal`, `CopySource`, `SellPrice`), `Guests.cs`, `Keepsakes.cs`, `CardUnlocks.cs` (`GiveKeepsake`,
`MeetCircuit`, `SignatureOf`), `ShopVoice.cs`, `Story.cs` (`LossEvents`, triggers), `Posters.cs`, `RecipeBook.cs`,
`DeckAccess.cs` (`RecipeShop`), `Souvenirs.cs`, `Road.cs` (souvenir parse), `RoadPlay.cs` (`TakeBoon`), `Spreads.cs`,
`ChainLessons.cs`, `GradeEconomy.cs` (`GradingDesk`), `Brackets.cs`, `Ladder.cs`, `Library.cs`, `Audio/Sfx.cs`,
`Data/Printings.cs`; `Harness/CareerTest.cs`, `ChampionsTest.cs`, `Arbitrage.Champions.cs`, `LedgerCheck.cs` (the Road
guard); `UI/CampaignScreen.cs` (bar, Locker, districts), `CampaignScreen.Alley.cs`, `CampaignScenes.cs` (lessons, coin
toss, Scout), `DuelController.cs` (`FinishChainLesson`, `BeginCampaignResults`), `DuelController.Toss.cs`,
`BoardView.Concede.cs`, `ShopScreen.cs`, `TraderScreen.cs`, `AlbumScreen.Spreads.cs`, `AlbumScreen.Panel.cs`,
`AlbumScreen.Appraisal.cs`, `CardView.cs`, `RoadArt.cs`, `Portraits.cs`; data `campaign/story.txt`, `shop.txt`,
`guests.txt`, `circuits.txt`, `spreads.txt`, `road.txt`, `mats.txt`, `alley-voice.txt`, `deck-ratings.txt`,
`decks/recipes/starters.txt`, `structure.txt`, `decks/*.ydk`, `personalities/*.profile`; card data
`vendor/BabelCDB/cards.cdb` and the printing data `data/ygoprodeck/cardinfo.json`.

## 0. Decided (owner)

Built on as written; not reopened here.

- **Decided (owner, 2026-11-30 / 2026-12-01): the game has secrets,** things players find out by playing or unlock.
- **Decided (owner, 2026-11-30 / 2026-12-01): a secret is an accomplishment that isn't listed until found.** The Scorebook
  shows "Found N" only, never "N of M".
- **Decided (owner, 2026-11-30 / 2026-12-01): rewards are a mix:** mostly story scenes, posters and Album pages, a few real
  prizes. Secrets pay no DP; two give a Card Token. (Decision 13, 2026-12-01: the Tag Cup one secret opens pays as any Tag
  Cup; the secret itself still pays no DP, 6.1.)
- **Decided (owner, 2026-11-30 / 2026-12-01): a secret may be tied to a weekday** once the calendar exists.
- **Decided (owner, 2026-11-30 / 2026-12-01): build order:** the Scorebook, then the calendar, then secrets.
- **Decided (owner, 2026-11-30 / 2026-12-01): content rules (`CLAUDE.md`):** original characters and story, no echo of the
  franchise's story, no real people, all-ages, no card pictures; card references only to cards the game already loads,
  shown through the existing card view; keepsakes through `CardUnlocks.GiveKeepsake`, worth 0 DP.
- **Decided (owner, 2026-11-30 / 2026-12-01): economy taste:** farming by playing is fine; nothing DP-positive; no pay for
  not playing.

**On the order, plainly.** S1, S2 and S3 read nothing of the calendar; their code depends only on the committed Scorebook.
So they **may** be built before the calendar. They may **not** be built at the same time as a calendar stage: both touch
`Profile.cs`, `ShopVoice.cs`, `CampaignState.cs`, `DuelController.cs`, `shop.txt`, `story.txt` and `CampaignTest.cs`, and two
agents never write one file. The recommended order (section 9.0, owner decision 1) keeps the decided order.

## 1. What the player gets

Nothing in the game ever says "secret". A player meets them as odd moments, in this order of stages.

**S1, the back pages (14 secrets).** Lose a duel early and Gus says "Second cup's on me". Win that match later and he pours
the second cup, turns his scorebook over and shows you the back pages: "Front's for the numbers. Back's for the things
nobody asked you to do." From then on, odd feats land there: beat Gus without attacking; win with exactly 1 LP; finish a
duel with Vera's own Gearfried against her; beat a match after losing it five times. A three-step story about the shop's
first final (Gus, Shepherd Wren, Ines keeping score in an exercise book) ends with Ines handing you the card Gus drew last
that night, Mystical Elf, as a keepsake. A 20,000-damage hit is worth a Card Token. Hollis opens a hidden Album page.
After a duel a small **wax seal** presses into the results tray; after Continue a paper card says "Found: Exact Change",
Gus's note in quotes, and the reward. The Scorebook's Accomplishments tab gains "Back pages · 3 found", and found secrets
sit in their groups with the seal and Gus's note. Nothing is ever listed before it is found.

**S2, deck tricks and long habits (13).** Win a circuit final with Ryo's Luster Dragon; finish with Cyber Dragon from the
brink; beat Brask after ten attacks; play out 15 losses without conceding; let your tag partner finish five wins; win a
bracket with a deck straight out of the box; borrow an opponent's own deck to beat them; finish with a card you also own as
a Gem Mint 10; use Penny's Kuriboh; win ten in a row with one unchanged deck (a Card Token); 25 Fridays with Kit (Kit's deck
list in the Recipe Book); in New Game+, beat Ryo with your starter. Rewards add two card backs worn from a new Locker tab.
If 25 counted duels pass with nothing found, Kit (or Gus, before Tag Night) says the back of the book has been quiet, and
the next shop footer is a hint.

**S3, poking around (2).** After the finale, a brass bell hangs by Baz's chalkboard in the alley. Click it and it rings.
Pass each of Gus's three lessons twice and Vera says "Now you get it."

**S4, the week (8, needs calendar Stage 1).** Buy Gus's Pick on a Monday before your first duel and you beat the delivery
driver to it: Bryony Tumbrel, an original new character, becomes a hidden guest. She only drives the Monday run, so every
duel with her, rematches too, is on a Monday. Beat her
for a keepsake from the bottom of her crate; send a Road postcard on a Monday for a card back. Tuesday's old-cards deck,
Wednesday's three-gifts deck, Thursday's scouted first try, Friday's last hit for Ryo and Sunday's long game by the window
each have a find.

**S5, the big week (3, needs calendar Stage 2).** Win with a fresh Tournament Pack card at a Saturday big event; win on all
seven days of one week; and when Gus, Wren and Ines have told all their old stories, a Sunday Tag Cup opens: Old Timers'
Night. It is no tea party: each old-timer brings the strongest deck they own, a Master-band challenge (decision 3), and it
pays like any Tag Cup: 1,100 a first win, a 3,800 prize and a Card Token at the first clear (decision 13).

## 2. What the code says, and where this page overrules

### 2.1 Did the revision close the check's findings?

| Finding | Closed? | Where it stands |
|---|---|---|
| **B1** first-cut facts | Yes | First Dragon reads a circuit final (`boss`, S2); Top of the Deck takes `used:` and is post-game S2; The First Page's hint names the act; Thousand Cuts' hint is a footer, Hollis's `intro:` untouched. One leftover fixed here: chain B's footers were gated `after: second-cup` (a scene id), but the reward scene has two variants (1.4 of the concept), so the gate is `found: second-cup` (4.4) |
| **B2** first-cut plumbing | Yes, as listed; four gaps found here | The check's list is all in S1. New: (a) a `poster:` reward outside a career tier never writes its Locker Seen key (2.3 row 4), so a secret poster would be owned but never shown; (b) the Scorebook spec's Locker lists locked titles with how to earn them, which would spoil secret titles; (c) `card:<exact name>` can't parse (need: and pays: split on spaces), so cards are `code:` or `sig:` only; (d) `CareerTest` step 1 asserts 0 hidden entries and exactly 26 titles and 24 posters |
| **S1** the bell | Yes, with a correction | Drawn in code (8.4). The concept's spot (top-left, above the list) has no room: the header strip y 100-136 holds the map title and the district tabs, and the list starts 24 px below its top. The story puts the bell on Baz's crate ("That bell used to hang over a shop door, Baz", story.txt 1543; "one bell", 1204), so it hangs beside Baz's chalkboard row. "The existing shop-door bell sound" does not exist: every sound is synthesized in `Audio/Sfx.cs` and none is a bell |
| **S2** Dot's name | Yes | Bryony Tumbrel: no first name, diminutive or surname close to any of the 113 profiles. Title "the Courier" (no "Monday": Lux is "the Monday After"; no "Driver": Mass Driver Moss) |
| **S3** guest pay | Yes | `rate: rematch` (6.2) |
| **S4** Monday gate | Overruled by the owner | Decided (owner, 2026-12-01): every duel with her, rematches included, is Mondays only: a stated exception to the calendar's "rematches are never gated" (4.7). A `guest:` event never makes a duel free and never holds the day |
| **S5** keepsakes and sets | Yes, with a correction | They count (decision 4). The concept calls both commons; Mystical Elf's first printing is Legend of Blue Eyes White Dragon at Super Rare (2.2) |
| **S6** Kit they/them | Yes | |
| **S7** 2005 canon | Yes | The shop's own first final; nothing of a franchise duel; Restrict never in it |
| **S8** Kit's recipe | Yes, plus one gap | Gated `seen:kit-own-deck`. New: `RecipeShop.PackPriceFor` prices any recipe outside the circuits at the base 300 DP, so the gift is priced at the Master band (6.6) |
| **S9** Old Timers' Night | Yes, plus six gaps; the decks and the pay changed by the owner (decisions 3, 13) | The `hidden:` key, migration and `ngplus:` are in; the concept's `rate: rematch` and zeroed prize, tokens and champion rate are dropped (decision 13: it pays as any Tag Cup). New: `ChampionsTest` asserts every Tag Cup pays first-win DP and a prize key; `CardUnlocks.MeetCircuit` would move Ines's meeting circuit; `RecipeBook.All` would list a new locked `ines|goat-control` row; `Story.Events` raises `open:<cup>` at its `after:` clear; every "of N" count of Tag Cups would leak an eighth; `CardUnlocks`' per-character deck pools (drops, signature checks) would take in the cup's decks (5.6, 9.6) |
| **S10** backs | Motifs yes; wearing no | Existing motifs only. But a back is worn only through the Road's souvenir stand (`RoadState.Equipped`, post-game), and the game has no player mat outside the Library's 8,000 DP era mats. So secret backs and the "mat" are Road souvenirs (a back and a tint), shown only once owned, worn from a new Locker tab (decision 8) |
| **S11** Stage 2 keys | Yes | 37 and 39 are S5; Plain Truth uses `extrakinds` |
| **S12** Second Cup likely | Yes | Any loss counts (decision 2) |

The concept also used a pool gate `on: <weekday>`. The calendar already specifies the same gate as `day:`
(`CALENDAR-SPEC` 9.2, `ShopVoice.cs`). This page uses `day:` only.

### 2.2 Facts settled by reading code and data

| Question | Answer | Source |
|---|---|---|
| Mystical Elf | **15025844**, Normal Monster, LIGHT Spellcaster 800/2000. First printed in Legend of Blue Eyes White Dragon (LOB-EN062) at **Super Rare**; later Commons (DB1, LCYW, YS15). Already a pocket of Gus's First Box (`spreads.txt`, `first-box`) | cards.cdb; cardinfo.json; spreads.txt 67-77 |
| Sabersaurus | **37265642**, Normal 1900/500; 2 copies in `decks/structure/dinosaurs-rage.ydk` (lines 16-17); first printings Power of the Duelist and Structure Deck: Dinosaur's Rage, **Common** | cards.cdb; cardinfo.json |
| Kuriboh | **40640057** (40640058, 40640059 are alternates, alias 40640057), Effect Monster. In no built-in deck | cards.cdb; decks |
| Luster Dragon (Ryo) | **11091375**, Normal 1900/1600 | rookie-ryo.profile |
| Cyber Dragon (Tink) | **70095154** (alt 70095155) | tink.profile |
| Gearfried the Swordmaster (Vera) | **57046845**, Effect, special-summon-only type bit (0x2000000): needs Release Restraint and Gearfried the Iron Knight. The `warriors` starter carries 2 Swordmasters and its combo ("#about" line), so a warriors starter finds The Keychain easily; others need the combo | cards.cdb; decks/warriors.ydk |
| Wave-Motion Cannon (Hollis) | **38992735**, Continuous Spell; in `decks/stall-burn.ydk` | cards.cdb |
| Does the card view show a first-printing year? | **Yes**, in two places: the Album card panel ("First printed: <set> · <year>", `AlbumScreen.Panel.cs` 311-313) and the Card Trader's detail ("First printed <year>", `TraderScreen.cs` 276). Throwback's "ten years" is learnable in game | UI |
| When does the Grading Desk open? | **From the first shop visit.** The shop header always draws its "Grading Desk" button (`ShopScreen.cs` 254), and its click opens the desk with no gate (`DuelController.cs` 281) | UI |
| Is Wave-Motion Cannon's damage credited as the finisher? | **Yes, by the code path.** Its effect is a `Chaining` (the tally's `Activate` puts 38992735 on the chain); `ChainSolving` sets `_resolving` to that link's code; the damage arrives outside battle, so `FinisherCode = 38992735`, `Finisher = Effect` (`DuelTally.cs` 92-95, 116-119, 150-155). The Scorebook's `DuelStats` reads the tally's finisher. Not yet seen in a real duel (probe P2) | engine |
| Do Library, Ladder and alley results write `LossStreaks`? | **Yes, all of them.** `Profile.NoteResult` (which also counts `DuelsPlayed`) is called by `Circuits.Record`, `RecordTag`, `GuestList.Record`, `Library.Record` and `RecordFinal`, `Ladder` (a seat and its settled loss), `BackAlley` tables, `Ante.SettleAbandoned` and `Brackets.RecordYours` (your match only). The Road never calls it. `NewGamePlus` clears `LossStreaks` and `MatchWins` | Profile.cs 921-926, 1159-1160; callers |
| The first-loss scene on a conceded loss | **Plays.** `Circuits.Record` and `GuestList.Record` add to `Profile.Losses` on any loss, conceded too, and `Story.LossEvents` reads only `winner == 1` and the losses' sum, not the end reason. The circuit, guest and ladder result paths call it (`DuelController.cs` 6342, `.Guests.cs` 269, `.Ladder.cs` 175). Read, not run (probe P4) | engine, UI |
| Old Timers' pairs: decks and ratings | The concept's old decks: `classic` 1276, `stall-burn` 1367, `goat-control` 1401, `warriors` 1418, `gadgets` 1480. **Replaced by decision 3** with the strongest repo decks that fit each character (4.6): `kozmo` 1613, `k9-vanquish-soul` 1673, `radiant-typhoon` 1674, `kashtira` 1828, `eldlich` 1764, `chaos-ritual` 1896, each a `.ydk` in `decks/history/`, each rated. Profiles: Old Gus plays stall-burn, classic (zombies at the Town Tournament); Ines goat-control; Wren goat-control; Hollis stall-burn, modern; Brask warriors, gadgets; Tink gadgets | deck-ratings.txt; profiles; circuits.txt; a race and trap count of each deck from cards.cdb |
| Free space for the bell (layout code) | The alley list lives in a scroll viewport at (40,138, 800x868). Rows are drawn at list-local x 40, width 720 (`Ui.Box(_circuitList, 40, y, MapWidth - 80, 104)`), every 116 px from y 24. The **left gutter, list-local x 0-40, is free at every row** (only the backdrop is drawn there). The strip above (y 100-136) holds the map title (x 40-440 with three tabs) and the district switch (x 450-840) | CampaignScreen.cs 340-363, 1857-1866; CampaignScreen.Alley.cs 126-133, 270, 316-327 |
| Portraits for a new character | Art is a transparent PNG `art/portraits/<id>.png`, about 300x350, trimmed to the figure (docs/MODDING.md). A character with no file shows **no portrait** and the game runs: Baz, Penny, Odile and Sasha have none today (`Portraits.Get` returns null and the callers skip it) | Portraits.cs; art/portraits |
| Sounds | All synthesized in `Audio/Sfx.cs` by name (click, dp, stamp, pageturn, coin_spin...). No bell, pencil or seal | Sfx.cs |
| Card-name grammar | `need:`, `pays:` and `repeat:` split on spaces and tabs, so a card name with a space can't be a token | Accomplishments.cs 315, 377 |
| Deck size | Main 40-60 (`DeckRules.MainMax = 60`), so Sixty Cards is the legal maximum | DeckRules.cs 19 |
| Who sells `dinosaurs-rage` | The shop (Structure Deck: Dinosaur's Rage, era 2009, 1,500 DP) and the Road's deck table (`uses 0`); no circuit, cup or guest seats it | structure.txt 98-101; road.txt 136 |

### 2.3 The committed Scorebook against its spec (the code wins)

| # | Spec said | Committed code | What secrets do about it |
|---|---|---|---|
| 1 | `CareerResult.Tokens` a field | a computed property (tokens of first-times and tiers) | nothing |
| 2 | scenes play through `when: accomplish:<id>` | `CareerResult.Scenes` exists, but Unity never reads it, and `CampaignState.CareerEvents` **drops every `accomplish:<id>` event** (2.3.1) | as committed, no secret scene would ever play. S1-D lets `accomplish:<id>` through for hidden entries, and `secretfirst` (2.3.1) |
| 3 | - | `Accomplishments.Find`, `PosterSeenPrefix`, `NameMax`/`TextMax`/`TitleMax` (32/70/22), `Roman`, `AccDef.Repeats` | used as is |
| 4 | trophy posters listed from the tier before | the Seen key `career-poster:<id>` is written **only in `Tiers`**; a `poster:` reward on a duel entry is owned but `Posters.Shown` stays false forever | S1 writes the Seen key whenever any reward group naming a poster is granted |
| 5 | `album:<id>` a reward kind | parsed, then ignored by `Grant` | secrets don't use it; Album pages open by `opens: after:<scene>` |
| 6 | first-times once | a duel entry met again adds `Times` and a non-first `AccEarned` (empty rewards) to `Earned` | the committed badges show it as "<name> again" (2.3.1); S1-D drops hidden entries from badges |
| 7 | - | a career entry may not have `need:` (a parse problem) | career-scope secrets (2, 18, 23) carry no gates |
| 8 | the back-fill pays tiers met | `Backfill` runs `Tiers` over every career entry, hidden ones too | S1 skips hidden entries in the back-fill (they read counters an old save doesn't have) |
| 9 | `tag: yes` counts in tag duels | a `tag: yes` entry is also checked in one-on-one duels unless its `need:` has `tag` | each secret's `need:` says `tag` where only tag duels count |
| 10 | `IGameCalendar` per 5.4 | as spec; the doc comment still says "a week takes at least 30 counted duels" and "a pure function of (Salt, Day)" (superseded by `CALENDAR-SPEC` 2.9) | nothing; the calendar's part fixes the comment |
| 11 | dormant content not shipped | `CareerTest` step 1 asserts 26 duel and 24 career entries, 26 titles, 24 posters and 0 day/week/hidden | S1 changes step 1 to count non-hidden entries and the Scorebook's own titles and posters; the calendar's Stage 2 edits the same lines (shared file, 9.6) |
| 12 | `mode:<mode>` | one mode only | `mode:a,b` lands with S2 or calendar Stage 2, whichever is first |
| 13 | `Listed`, `FoundSecrets(profile, scope)` | as spec: a hidden entry is listed once earned (`Times > 0 or Tier > 0`) | used as is |

### 2.3.1 The committed Scorebook Unity code (read at 15909d2)

| Question | Answer (code) | What secrets do |
|---|---|---|
| **P1, settled.** How do career scenes play? | `CampaignState.CareerEvents(result)` returns `result.Events` **minus every `accomplish:<id>`** (`CampaignState.Career.cs` 92-93); every settle path queues only that (`AddCareerEvents` in `DuelController.Career.cs` 79-83, used by guests, ladder, alley, brackets; `QueueAlleyStory` in `CampaignState.Career.cs` 87, 107). `CareerResult.Scenes` is read nowhere in Unity | As built, a secret scene never plays. S1-D changes `CareerEvents` to keep `accomplish:<id>` when that entry is hidden, and `secretfirst`; scenes stay Seen-once, so no double play. `CareerResult.Scenes` stays unused |
| Results badges | `CampaignScenes.BadgesOf` (1019-1031) adds, for a won result, a gold "1" per first-time, a green numeral per tier, a blue "B" per best, and a soft-gold "+" "<name> again" for **every non-first `Earned` entry**, hidden ones included; a loss returns no badges | S1-D filters hidden entries out of `BadgesOf` (no name, no "again", not in "+n more") and draws the seal (8.1) itself, on a loss too |
| Unlock cards | `CampaignState.CareerCards` (166-191) puts **every** first-time and tier, hidden included, into the merged ACCOMPLISHED card, with "New title" and "New poster" lines; tokens into the Tokens card | S1-D excludes hidden entries there and builds the Secret card (8.2); a secret's token still joins the Tokens card |
| Locker Titles tab | `CampaignScreen.TitleGrid` (910-918) lists "None", every owned title, then **every unowned title** from `Career.Titles` as a locked cell; the tab shows once one title is owned (696-710) | as built, the 12 secret titles would be listed locked. S1-D lists unowned titles from `Accomplishments.TitlesListed` |
| Scorebook list | `ScorebookScreen.List` takes `acc.Listed(p)` (39) and loops Duel, Day, Week, Career (73); headers count the listed group, **found secrets included** ("14 of 27"), and the filter counts too (40); after each group a row "Found N secret(s) here" (Small, `T.TextSoft`, 36 high) from `FoundSecrets(p, scope)` is **already built** (97-101). Event scope has no group | S1-E: headers and filter counts skip hidden entries; event-scope secrets go under OVER A CAREER, counted in its "Found N" row; found rows per 8.5 |
| Counting twice | `DuelContext.Counted` (internal): `AfterDuel` refuses to count one context twice (commit f83b260) | `Raise` and follow-ons never reuse a duel's context |
| Ids | titles and posters must be lower-case letters, digits and `-` (a parse problem otherwise) | every secret id here complies |

### 2.4 Where this page changes the concept

1. Cards in conditions and rewards are `code:<n>` or `sig:<character id>`; no `card:<name>` (2.2).
2. Chain B's footer gates are `found:<secret>`, never `after:<scene>` (2.1, B1).
3. `on:` pool gate is the calendar's `day:` (2.1).
4. Scene ids that would equal a secret id are named for their speaker (`gus-second-cup`, `wren-four-hours`...), so `seen:` and
   `found:` never read alike.
5. The bell hangs beside Baz's chalkboard row (8.4), with a new synthesized bell sound.
6. Backs and the "mat" are Road souvenirs (`road.txt`), hidden until owned; By the Window pays a mat tint, not a `mats.txt` mat.
7. Keepsakes: Mystical Elf at Super Rare (its first printing, LOB); Sabersaurus Common.
8. Kit's gift recipe is priced at the Master band.
9. Bryony duels on Mondays only, every duel, rematches included (decision 5); a `guest:` event spends 1 a duel and never
   holds the day.
10. Secrets with a count (Plays It Out, Lend a Hand, After You) are hidden **career** entries with one tier; The Bottom of the
    Binder, Deck Whisperer and All Week Long are duel entries checked on a win.
11. Old Timers' Night (40) is a hidden **event** entry with only `found:` checks: a "follow-on", checked after every find.
12. Ryo's Notebook's `done:` echo for Plain Truth is not built (it would rewrite an existing line).
13. The hint density check lives in `--secrets-test`, not `--texts-check`.
14. The dry spell's anchor starts at the save's first evaluation, so an old save doesn't start dry.

## 3. The 40 secrets

### 3.1 Columns and rules every row shares

**Columns.** `#` the concept's number. **Scope** `duel` (checked after a counted win, or any counted result for career
entries), `career` (one tier), `event` (checked when a screen raises it, or after any find). **need** is pasted as is into
`need:`; career rows give `count:`/`tiers:`. **Find**: most / curious / few (the `find:` key). **Gus's note** is the
`hidden:` hint field, shown under the secret once found. **Where** is where the primary hint lives.

**Edges for every row** (a row's own edge column only adds to these):

| Case | Rule |
|---|---|
| Old save, first load | Nothing is granted. State gates (`seen:`, `found:`, `partnerduels`, `careerpartner`) read what the save has, so a save past the finale can ring the bell at once. Counters start at 0 ("counted since"): `sinceconcede`, `assists`, `choosesecondwins`, deck runs, lesson passes (an old `lesson:<id>` Seen counts as 1 pass) |
| New Game+ | Found stays found; rewards are never paid again (the `acc` line survives). `NewGamePlus` clears `LossStreaks` and `MatchWins`, so loss runs restart and first tries reopen. Rookie Again exists only there |
| Start over | A new save: every secret can be found again, tokens and keepsakes too |
| Conceded duel | Counts only as a loss in `LossStreaks` (so 1 and 11 count it) and resets `sinceconcede`. It carries no stats, so it meets nothing else |
| Quit mid-duel (settled at load, `Left`) | Counts as a loss in `LossStreaks` where its record path calls `NoteResult`; changes no secret counter; meets nothing |
| Tag duel | Only rows with `tag: yes`; one-on-one rows skip tag duels |
| Draw | Meets nothing (every duel row needs `won`) |
| Replays, free play, lessons, show duels, watched duels | Never (no context). A lesson counts only toward Twice, On Purpose (S3) |
| Loaner, lent or rental deck | Allowed unless the row says `own` |
| The Road | Its duels count, but `lostrun` is -1 (no match key), `boss` and `firsttry` are false |

### 3.2 S1: core (14)

| # | id | Scope | Name | text: | need | tag | pays | Find |
|---|---|---|---|---|---|---|---|---|
| 1 | `second-cup` | duel | Second Cup | Win a match whose last result was your loss | `won lostrun>=1` | yes | `scene:gus-second-cup` | most |
| 3 | `plain-truth` | duel | Plain Truth | Win after playing five monsters, every one a Normal Monster | `won monsters>=5 monsters==normalmon extrakinds==0` | | `poster:plain-truth` | curious |
| 4 | `fortress` | duel | Fortress Patience | Beat Gus without declaring a single attack | `won vs:old-gus attacks==0` | | `scene:gus-patience` | few |
| 7 | `keychain` | duel | The Keychain | Beat Vera with her own Gearfried the Swordmaster | `won vs:vera finisher:sig:vera` | | `poster:keychain scene:vera-keychain` | curious |
| 8 | `patience-weapon` | duel | Patience Is a Weapon | Win with Wave-Motion Cannon's damage | `won finisher:sig:hollis` | | `scene:hollis-patience` | curious |
| 9 | `exact-change` | duel | Exact Change | Win with a last hit of 1,000 or less that matched their LP | `won exact==1 lasthit<=1000` | | `poster:exact-change` | curious |
| 10 | `one-to-spare` | duel | One to Spare | Win with exactly 1 LP left | `won endlp==1` | | `title:one-to-spare` | few |
| 11 | `stubborn` | duel | Stubborn | Win a match after losing it five times in a row | `won lostrun>=5` | yes | `scene:vera-stubborn title:stubborn` | curious |
| 12 | `thousand-cuts` | duel | Thousand Cuts | Win after dealing 8,000 damage with no hit over 500 | `won bighit<=500 dealt>=8000` | | `title:thousand-cuts` | few |
| 13 | `first-page` | duel | The First Page | Beat Gus after you've beaten Ines | `won vs:old-gus seen:gift-ines` | | `scene:gus-2005` | curious |
| 14 | `sixty-cards` | duel | Sixty Cards | Beat Ines with a sixty-card deck | `won vs:ines decksize==60 found:first-page` | | `scene:ines-2005 poster:first-page` | curious |
| 15 | `last-line` | duel | The Last Line | With Wren as your partner, beat Ines and Gus | `won tag vs:ines partner:goat-control found:sixty-cards` | yes | `keepsake:15025844:super scene:ines-last-line` | few |
| 16 | `four-hours` | duel | Four Hours | Beat Shepherd Wren in a duel of 30 turns or more | `won vs:goat-control turns>=30` | | `scene:wren-four-hours title:four-hours` | few |
| 24 | `overkill` | duel | Overkill | Win after landing one hit of 20,000 damage or more | `won bighit>=20000` | | `tokens:1` | few |

| # | Gus's note (`hidden:` hint) | Where the hint lives | Edges |
|---|---|---|---|
| 1 | Gus: "Go beat 'em back sometime. Second cup's on me." | story.txt `first-loss`, a new last line | Any loss counts, conceded included. Tag Cup and guest-tag keys count (tag: yes). A strong player who never loses meets the reveal on their first secret of any kind (`gus-back-pages`, 4.10) |
| 3 | Gus: "Ryo built a deck of nothing but plain monsters once. Says it was honest." | shop.txt footer, `hint: plain-truth`, band Beginner+ | Spells and traps are allowed; only monsters played are counted. Tokens don't count as monsters |
| 4 | Gus: "Back in my day we didn't attack. We waited." | old-gus.profile `intro:` (existing) | Gus sits at the Rookie Cup (classic) and Town Tournament (zombies); one-on-one only. Burn, deck-out or effect finishes |
| 7 | Vera: "It's why there's a sword on my keychain." | story.txt `gift-vera` (existing) | The finisher's base code is the signature's; a battle or effect finish by it counts |
| 8 | Hollis: "It grows stronger every turn you leave it alone." | story.txt `gift-hollis` (existing) | Effect-damage finish credited to the resolving chain link (2.2) |
| 9 | Gus: "I've always liked a customer with exact change." | shop.txt footer, `hint: exact-change`, `found: second-cup`; echo on the results' finisher chip (8.6) | `exact` is 1 only when the finishing `Damage` equals the opponent's LP just before it |
| 10 | Gus: "Ryo won one with a single Life Point left. He hasn't stopped talking." | the Exact Change poster's tagline; echo footer `hint: one-to-spare`, `found: exact-change` | `endlp` is your real LP at the end (LP costs included) |
| 11 | Gus: "Fifth time's the charm, kid. Or the sixth. I've seen both." | shop.txt footer, `hint: stubborn` | Five concessions then a win counts (decision 2). The Stuck? scout at 3 losses is unaffected |
| 12 | Hollis: "A great many small things outweigh one large one." | shop.txt footer, `hint: thousand-cuts`, `after: gift-hollis`, band Beginner+, speaker hollis | Effect damage counts as hits |
| 13 | Gus: "Beat me yourself sometime, and I might tell it right." | shop.txt footer, `hint: first-page`, `after: gift-ines` | `seen:gift-ines` is the scene of your first win over Ines (`beat:ines`) |
| 14 | Gus: "Bring her sixty cards and see what she says." | story.txt `gus-2005`, last line; echo ines.profile `intro:` (existing) | Main deck exactly 60. A loaner can't be 60 |
| 15 | Ines: "Next time Gus and I sit at one table, bring Wren." | story.txt `ines-2005`, last line | Opens after Tag Night (`tagunlock: cup:Card Shop Tag Night`) and once Wren is beaten (partners are duelists you've beaten). Old Timers' Night's third match (Ines and Gus) counts too. Keepsake id `secret:last-line` |
| 16 | Gus: "Shepherd Wren beat me in a final once. Took four hours." | story.txt `advanced` (existing) | Wren averages 13.9 turns (deck-ratings.txt); Advanced band and later |
| 24 | Gus: "I've seen bigger. Once." | Scorebook Records box, biggest-hit row, once that best is 8,000 or more (8.6) | One token, once per save |

### 3.3 S2: deck checks, counters, looks, recipe, dry spell (13)

| # | id | Scope | Name | text: / count | need | tag | pays | Find |
|---|---|---|---|---|---|---|---|---|
| 2 | `plays-it-out` | career | Plays It Out | Play out 15 losses without conceding one in between | `count: career.sinceconcede` `tiers: 15` | | `title:plays-it-out` | curious |
| 5 | `first-dragon` | duel | First Dragon | Win a circuit final with Ryo's Luster Dragon | `won boss finisher:sig:rookie-ryo` | | `scene:ryos-dragon poster:first-dragon` | curious |
| 6 | `still-starts` | duel | Still Starts | Finish with Cyber Dragon after falling to 1,000 LP or less | `won finisher:sig:tink lowlp<=1000` | | `back:machine-oil` | curious |
| 17 | `no-retreat` | duel | No Retreat | Beat Brask after declaring ten attacks | `won vs:brask attacks>=10` | | `back:dented-armor` | curious |
| 18 | `lend-a-hand` | career | Lend a Hand | Win five tag duels where your partner lands the last hit | `count: career.assists` `tiers: 5` | | `scene:kit-corkboard` | most |
| 19 | `out-of-the-box` | duel | Out of the Box | Win a bracket duel with a starter or structure deck as sold | `won own boxdeck mode:locals,bracket` | | `scene:mika-box title:out-of-the-box` | curious |
| 20 | `mirror` | duel | Mirror Match | Win with a deck that shares 20 cards with your opponent's | `won mirror>=20` | | `title:mirror` | curious |
| 21 | `gem-finish` | duel | Gem Finish | Finish with a card you also own as a Gem Mint 10 slab | `won gemfinish` | | `scene:odile-gem poster:gem-finish` | few |
| 22 | `top-of-the-deck` | duel | Top of the Deck | Win after playing or using Kuriboh, once Penny let hers go | `won seen:penny-lost usedorplayed:code:40640057>=1` | | `scene:penny-top poster:lucky-common` | curious |
| 23 | `after-you` | career | After You | Win ten times after winning the toss and choosing to go second | `count: career.choosesecondwins` `tiers: 10` | | `title:after-you` | curious |
| 25 | `whisperer` | duel | Deck Whisperer | Win ten in a row with one deck of yours, unchanged | `won own deckrun>=10` | | `tokens:1` | curious |
| 26 | `kits-binder` | duel | The Bottom of the Binder | Play 25 tag duels with Kit, after Kit brings their own deck | `won tag partner:kit partnerduels>=25 seen:kit-own-deck` | yes | `recipe:kit-swordsoul scene:kit-binder` | curious |
| 27 | `rookie-again` | duel | Rookie Again | In New Game+, beat Ryo with your starter deck, unchanged | `ngplus won own vs:rookie-ryo starterdeck` | | `scene:ryo-rookie-again poster:where-it-started` | few |

| # | Gus's note | Where the hint lives | Edges |
|---|---|---|---|
| 2 | Gus: "Some folks play every one out anyway." | the Concede dialog's small print (8.6) | A natural loss adds 1; a concession sets 0; a quit (`Left`) changes nothing; tag losses count |
| 5 | Ryo: "It should be in a deck that wins. ...For now!" | story.txt `gift-rookie-ryo` (existing); echo footer `hint: first-dragon`, `after: gift-rookie-ryo`, band Beginner+ | `boss` is a circuit's last match (`Circuits.IsFinal`), Champion's Circuit included; not a Library or Tag Cup final |
| 6 | Tink: "When everything else is down, it still starts." | story.txt `gift-tink` (existing) | `lowlp` is the Scorebook's damage-only low (costs added back) |
| 17 | Brask: "No retreating!" | story.txt `gift-brask` (existing) | Attacks declared, not landed |
| 18 | Kit: "Nice setup, partner. I just finished it." | kit.profile `strike:` (existing) | A tag win with stats where `YouFinished` is false adds 1. Any partner counts |
| 19 | Mika: "Chat says nobody wins a bracket with a deck straight out of the box." | alley-voice.txt `stream:brawl:quarter-final`, `hint: out-of-the-box` | Main deck as a multiset equals a `starters.txt` or `structure.txt` main (base codes); Extra Deck not compared. Each try costs an entry (decision 11) |
| 20 | Kit: "Ever borrowed someone's own deck to play them? Like duelling a mirror." | shop.txt footer, `hint: mirror`, `after: tag-night`, speaker kit | Multiset overlap of mains, base codes; tag: the lead's deck. Loaners allowed (that is the trick) |
| 21 | Odile: "A ten that only sits in the binder never sees a table." | the Grading Desk's status line when a submission comes back a 10 (8.6) | Any copy with `Slab == 10` of the finisher's base code. Grading fees: decision 11 |
| 22 | Penny: "Look after it. It likes the top of the deck." | story.txt `penny-lost` (existing) | `used:` counts your `Chaining`s of that base code from any place (the hand effect included) |
| 23 | Sasha: "After you. Please." | sasha.profile `intro:` and `ladder-visit-sasha` (existing, post-game); echo footer `hint: after-you`, band Novice+ | Coin toss won, or the best-of-three loser's choice, then second chosen (8.6). One-on-one and tag |
| 25 | Gus: "Some decks don't need fixing." | the deck editor's Save tooltip after five such wins (8.6) | Per deck name: a win with the same main-deck hash adds 1; a changed hash restarts at 1; any counted loss with that deck (concession included) sets 0; draws and other decks' duels change nothing |
| 26 | Gus: "Same binder of spares every night. I've never seen the bottom of it." | shop.txt footer (existing) | `partnerduels` reads `careerpartner kit` after this duel; Road Rank 10 opens it |
| 27 | Ryo: "Bet you couldn't beat me now with the deck you first walked in with." | story.txt `ngplus-beginner-clear`, a new last line | Starter = the `starters.txt` deck best matching the save's `CopySource.Starter` copies (5.5). New Game+ Ryo plays decks rated 1673-1693 (a dare) |

### 3.4 S3: screen events (2)

| # | id | Scope | Name | text: | need | pays | Find |
|---|---|---|---|---|---|---|---|
| 28 | `ring-the-bell` | event | Ring the Bell | Ring the shop's old bell in the alley | `event:bell seen:finale` | `scene:gus-bell title:rang-the-bell` | few |
| 29 | `twice-on-purpose` | event | Twice, On Purpose | Pass each of Gus's three lessons twice | `event:lessonagain` | `scene:vera-twice title:on-purpose` | curious |

| # | Gus's note | Where | Edges |
|---|---|---|---|
| 28 | Gus: "That bell's out back now. Ring it sometime. It misses the work." | story.txt `finale` (existing); echo footer `hint: ring-the-bell`, `after: finale` | The bell isn't drawn before `finale` is seen. Every later click only rings |
| 29 | Vera: "He made me do those. Twice. ...The second time was on purpose." | story.txt `gus-lessons` (existing) | Counts the three lessons of `ChainLessons.All`, not the first duel. `lessonagain` is raised by the pass that brings the last lesson to 2 |

### 3.5 S4: the week, calendar Stage 1 (8)

| # | id | Scope | Name | text: | need | tag | pays | Find |
|---|---|---|---|---|---|---|---|---|
| 30 | `early-delivery` | event | Early Delivery | On a Monday, buy Gus's Pick before your first duel | `event:shopbuy:pick on:mon day.duels==0` | | `scene:bryony-arrives` (and the guest: `unlock: secret:early-delivery`) | curious |
| 31 | `signed-for` | duel | Signed For | Beat Bryony | `won vs:bryony` | | `keepsake:37265642:common scene:bryony-signed` | most |
| 32 | `return-address` | event | Return Address | On a Monday, send a postcard from the Road | `event:postcard on:mon found:signed-for` | | `back:parcel-tape` | few |
| 33 | `throwback` | duel | Throwback | On a Tuesday, win with no card first printed in ten years | `on:tue won own deckage>=10` | | `scene:gus-throwback` | curious |
| 34 | `trade-night` | duel | Trade Night | On a Wednesday, win with three rivals' signature cards | `on:wed won own decksigs>=3` | | `back:trade-binder` | curious |
| 35 | `homework` | duel | Did the Homework | On a Thursday, scout an opponent, then win at the first try | `on:thu won firsttry scouted` | | `title:homework` | curious |
| 36 | `ryos-night` | duel | Ryo's Night | On a Friday, let Ryo land the last hit of a tag win | `on:fri won tag partner:rookie-ryo youfinished==0` | yes | `scene:ryos-night poster:ryos-night` | curious |
| 38 | `by-the-window` | duel | By the Window | On a Sunday, beat Gus, Hollis or Wren in 20 turns or more | `on:sun won turns>=20 vs:old-gus,hollis,goat-control` | | `tint:window-seat` | curious |

| # | Gus's note | Where | Edges |
|---|---|---|---|
| 30 | Gus: "Monday's driver buys the first Pick before anyone's played a duel." | shop.txt footer, `hint: early-delivery`, `day: mon` | Raised by a successful Pick single-pack buy (`GusPick.Buy`), not a box or a Tournament Pack. `day.duels` is the calendar's counted duels today. Closing up Sunday reaches Monday |
| 31 | Bryony: "Beat me and I'll leave you something from the bottom of the crate." | story.txt `bryony-arrives`, last line | Every duel with her waits for a Monday, rematches too (4.5, 4.7). Keepsake id `secret:signed-for` |
| 32 | Bryony: "Send me a postcard from the road sometime." | bryony.profile `lose:` | Raised when the Postcard boon is taken on a run that isn't a route-code run (it then pays Miles). The Road is post-game |
| 33 | Gus: "Nothing newer than ten years, some Tuesday, and I'll tell you a story." | shop.txt footer, `hint: throwback`, `day: tue` | `deckage` = shop year - the newest first-printing year in the main deck; a card with no TCG year counts as this year. Needs a shop year of about 2012 or later |
| 34 | Kit: "Three rivals' gifts in one deck? Now that's a binder." | shop.txt footer, `hint: trade-night`, `day: wed`, `after: tag-night` | Distinct characters whose signature's base code is in main or Extra |
| 35 | Hollis: "Read the report, then win at the first attempt." | shop.txt footer, `hint: homework`, `day: thu`, speaker hollis | `firsttry`: `lostrun == 0` and the reward is a first win. `scouted`: that opponent's Scout report opened today (any Scout button) |
| 36 | Gus: "Ryo wants to partner you some Friday. He wants the last hit." | shop.txt footer, `hint: ryos-night`, `day: fri`, `after: tag-night` | Any tag duel (Tag Cup or guest tag) |
| 38 | Gus's Sunday: "Slow games by the window." | calendar.txt `day: sun` tooltip (the calendar's) | One-on-one. The weekday is the day the duel started |

### 3.6 S5: the big week, calendar Stage 2 (3)

| # | id | Scope | Name | text: | need | tag | pays | Find |
|---|---|---|---|---|---|---|---|---|
| 37 | `counter-fresh` | duel | Fresh Off the Counter | On a Saturday, win a big event with a Tournament Pack card in deck | `on:sat won bigevent tpack` | | `title:counter-fresh` | few |
| 39 | `all-week` | duel | All Week Long | Win on all seven days of one week | `won week.windays>=7` | yes | `poster:all-week` | curious |
| 40 | `old-timers` | event | Old Timers' Night | Hear the old crowd's four stories | `found:fortress found:first-page found:four-hours found:throwback` | | `scene:gus-old-timers` (and the Tag Cup: `hidden: secret:old-timers`) | few |

| # | Gus's note | Where | Edges |
|---|---|---|---|
| 37 | Gus: "Win with one, I'll remember it." | the shop's Tournament Pack row note (8.6) | `bigevent` is the calendar's `DuelContext.BigEvent` (Locals title, Library cup cleared by this win, Ladder rung first climbed): post-game. `tpack`: a main-deck card in today's Tournament Pack set |
| 39 | Gus: "Win every day this week and I'll put a star on the calendar." | shop.txt footer, `hint: all-week`, `day: sun`; the day chip's tooltip ticks (8.6) | `week.windays` is the calendar's week set of weekdays with a counted win |
| 40 | Gus: "Hear the rest of our old stories and I'll get the whole crowd in." | shop.txt footer, `hint: old-timers`, `found: first-page`, `found: four-hours` | A follow-on: checked after every find, so it lands with the fourth of its gates, in that duel's or event's result |

### 3.7 Posters, titles, looks, spreads (paste as data)

```
title: one-to-spare | One to Spare
title: stubborn | Stubborn
title: thousand-cuts | Thousand Cuts
title: four-hours | Four Hours
title: plays-it-out | Plays It Out
title: out-of-the-box | Out of the Box
title: mirror | Mirror Match
title: after-you | After You
title: rang-the-bell | Rang the Bell
title: on-purpose | On Purpose
title: homework | Did the Homework
title: counter-fresh | Fresh Off the Counter

poster: plain-truth | Plain Truth | No tricks. Just the cards. | #8A8A80
poster: exact-change | Exact Change | Paid to the point. Some folks keep one back. | #C8A24A
poster: keychain | The Keychain | Her sword, your swing | #B8432F
poster: first-page | The First Page | Kept in pencil | #5A6F8A
poster: first-dragon | First Dragon | Page one of Ryo's notebook, finally | #2F6FB8
poster: gem-finish | Gem Finish | Out of the slab and onto the table | #3FB8A8
poster: lucky-common | Penny's Common | It likes the top of the deck | #C8901E
poster: where-it-started | Where It Started | The deck you walked in with | #4F8A3F
poster: ryos-night | Ryo's Night | He got the last hit. He'll tell you. | #F2C14E
poster: all-week | All Week Long | A star on Gus's calendar | #1F8A5A
```

Each title, poster, back and tint is written in the stage that first pays it (S1: 4 titles, 4 posters; S2: 4, 4, two backs;
S3: 2 titles; S4: 1 title, 1 poster, two backs, the tint; S5: 1 title, 1 poster). No id clashes with the 26 Scorebook titles,
the 24 career posters or the built-in posters (`shop-bell` is a built-in poster: no secret uses that id).

`campaign/road.txt` souvenirs (4.8), shown and wearable only once owned:

```
souvenir: back | machine-oil | Machine Oil | 0 | secret still-starts | bg=#17110A fg=#E8A15A accent=#5A3A1A motif=grid
souvenir: back | dented-armor | Dented Armor | 0 | secret no-retreat | bg=#2B2B2B fg=#C8C8C8 accent=#B8432F motif=stamp-ring
souvenir: back | parcel-tape | Parcel Tape | 0 | secret return-address | bg=#C8A070 fg=#5A3F2A accent=#B8432F motif=ticket-punch
souvenir: back | trade-binder | Trade Binder | 0 | secret trade-night | bg=#1F3A5F fg=#F4EEE0 accent=#F2C14E motif=dotted-line
souvenir: tint | window-seat | Window Seat | 0 | secret by-the-window | bg=#2F4A5A motif=wash
```

`campaign/spreads.txt` hidden spreads (4.9), every slot obtainable at its spread's earliest opening (shop year 2005 for
`office-hours`; about 2012 for `the-shoebox`):

```
# Secrets (docs/dev/SECRETS-SPEC-2026-12-01.md): off the shelf until their scene plays; not counted for spread stamps.
spread: office-hours | Office Hours | hollis
hidden: yes
count: no
opens: after:hollis-patience
note: Office hours: eight cards that win by waiting. Bring questions. Bring patience.
done: Every one of them won a duel by sitting still. Full marks.
slot: sig:hollis
slot: type:trap printed:2002-2004
slot: type:trap printed:2002-2004
slot: type:trap printed:2002-2004
slot: type:spell printed:2002-2004
slot: type:spell printed:2002-2004
slot: type:normal printed:2002-2004
slot: type:effect printed:2002-2004

spread: the-shoebox | The Shoebox | old-gus
hidden: yes
count: no
opens: after:gus-throwback
note: In '04 this shop was one folding table and a shoebox of packs. This is what was in the box.
done: That's the shoebox, near enough. Smells of cardboard and old coffee. Good.
slot: rarity:common printed:2002-2004
slot: rarity:common printed:2002-2004
slot: rarity:common printed:2002-2004
slot: rarity:common printed:2002-2004
slot: rarity:common printed:2002-2004
slot: rarity:common printed:2002-2004
slot: rarity:rare printed:2002-2004
slot: rarity:rare printed:2002-2004
slot: rarity:super printed:2002-2004
slot: rarity:ultra printed:2002-2004
```

## 4. Grammar additions and checker rules

All parsers report problems, never throw. `--secrets-test` step 1 fails on any problem in a shipped file.

### 4.1 `campaign/accomplishments.txt`

**Header lines to add** (part B of each stage adds only its own; S1 adds all of these):

```
#   hidden: <Gus's note> | <where the hint lives>   a secret: listed only once found ("Found N", never "N of M");
#                                       no dp: reward. The note shows under it once found
#   find: most | curious | few          secrets only: how many players find it (the dry spell's order)
#   scope event                         a secret checked when a screen raises its event:<name>; with no event: check,
#                                       after every find (a follow-on)
# Secret checks (docs/dev/SECRETS-SPEC-2026-12-01.md 4.1): keys lostrun endlp lasthit exact decksize decksigs deckage
#   mirror deckrun partnerduels; <key><op><key>; flags boss boxdeck starterdeck choosesecond gemfinish ngplus firsttry
#   scouted bigevent tpack; vs:<id>[,<id>] partner:<id> finisher:<card> played:<card><op><n> used:<card><op><n>
#   usedorplayed:<card><op><n> seen:<scene id> found:<secret id> on:<day>[,<day>] event:<name> mode:<m>[,<m>].
#   <card> is code:<n> or sig:<character id> (never a name: lines split on spaces).
#   More rewards: keepsake:<code>:<rarity> (common rare super ultra secret) | back:<id> | tint:<id> (road.txt
#   souvenirs) | recipe:<deck>
```

**New entry keys.** `find:` (secrets only; missing on a hidden entry is a problem; on a listed entry is a problem). Scope
`event` (`AccScope.Event`): `need:` required, `count:`/`tiers:`/`repeat:`/`days:` refused, must be `hidden:`.

**Condition kinds.** Each is evaluated in `Accomplishments.Met` (duel and event scopes; career secrets use `count:`).

| K | Token | Meaning | Reads exactly | Stage | Rows |
|---|---|---|---|---|---|
| K1 | `lostrun<op><n>` | losses in a row at this match key before this duel (-1: none known) | `DuelContext.LostRun`, filled by `CampaignState.AfterDuel`/`CountCareer` from `Profile.TakeLossRunBefore()`, which `Profile.NoteResult` sets to `LossesInARow(key)` before it updates (any record path; -1 when no `NoteResult` ran since the last take, e.g. the Road) | S1 | 1, 11, 35 |
| K2 | `endlp`, `lasthit`, `exact` | your real LP at the end; the finishing `Damage` amount; 1 when that amount equals the opponent's LP just before it | new `DuelStats.EndLp`, `LastHit`, `ExactFinish`, kept in `Observe` beside the existing `_lp` (Damage, LpUpdate, Cost, Recover) | S1 | 9, 10 |
| K3 | `<key><op><key>` | compare two keys of this duel | `DuelStats.Value` both sides; the right side is a key when it isn't a number | S1 | 3 |
| K4 | `vs:<id>[,<id>]`, `partner:<id>`, `boss` | the opponent (tag: the lead) is one of them / your tag partner / a circuit's last match | `DuelContext.Opponent`, `.Partner`; new `.Boss` set by the circuit branch from `Circuits.IsFinal(circuit, match)` | S1 (`boss` S2) | 4, 5, 7, 13-16, 26, 27, 31, 36, 38 |
| K5 | `finisher:<card>`, `played:<card><op><n>`, `used:<card><op><n>`, `usedorplayed:<card><op><n>` | the finisher's base code; your plays this duel; your `Chaining`s of the card from any place; their sum | `Tally.FinisherCode` through `DuelStats.Base`; `DuelStats.Plays`; new `DuelStats.Used` (base code -> your `Chaining`s, filled in `OnChaining` before its monster/spell split); `sig:` resolved by `Facts.SignatureOf` | S1 (`finisher`, `played`); S2 (`used`) | 5-8, 22 |
| K6 | `seen:<key>`, `found:<id>` | `Profile.Seen` holds the key / that secret is found | `Profile.Seen`; `CareerStats.Earned[id]` with `Times > 0 or Tier > 0` | S1 | 13-15, 22, 26, 28, 32, 40 |
| K7 | `decksize`, `boxdeck`, `starterdeck`, `decksigs`, `deckage`, `tpack` | main count; main equals a box deck; main equals the save's starter; distinct rival signatures in main + Extra; shop year minus the newest first printing in main; a main card in today's Tournament Pack set | `DuelContext.MainDeck`, new `.ExtraDeck`; `Facts.BoxDecks`, `Secrets.StarterOf`, `Facts.SignatureOf` over the roster, `Facts.ShopYear`, `Facts.FirstYear`, `Facts.InTournamentToday` | S1 (`decksize`); S2 (`boxdeck`, `starterdeck`, `decksigs`); S4 (`deckage`); S5 (`tpack`) | 14, 19, 27, 33, 34, 37 |
| K8 | `mirror` | multiset overlap of your main and theirs | new `DuelContext.TheirMain` (tag: the lead's) | S2 | 20 |
| K9 | `choosesecond` | you chose (toss won, or best-of-three loser) and chose second | new `DuelContext.ChoseSecond`, set from `DuelController.Toss` | S2 | 23 (counter) |
| K10 | `gemfinish` | the collection holds a `Slab == 10` copy of the finisher's base code | `profile.Collection.All`, `Facts.BaseCode` | S2 | 21 |
| K11 | `career.sinceconcede`, `career.assists`, `career.choosesecondwins`, `deckrun`, `partnerduels` | counters (rules in 3.3) | new `CareerStats.Keys` entries (saved as `career <key> <n>`); `SecretsState.Runs`; `CareerStats.Partners[Partner].duels` | S2 | 2, 18, 23, 25, 26 |
| K12 | `ngplus` | `Profile.Cycle >= 1` | `Profile.Cycle` | S2 | 27 |
| K13 | `on:<d>[,<d>]`, `day.duels`, `firsttry`, `scouted`; `bigevent`, `week.windays` | weekday of the duel's day (event: of now); counted duels today; first try; scouted today; the calendar's Stage 2 flag and week set | `IGameCalendar.Running`, `.Weekday` (the result calls the Scorebook before `TurnIfDue`, so it is the duel's day), `.DuelsToday`; `LostRun == 0 && Reward.FirstWin`; `SecretsState.Log`; `DuelContext.BigEvent`, the calendar's `careerweekset` | S4 (Stage 1); S5 (Stage 2) | 30-39 |
| K14 | scope `event`, `event:<name>` | checked by `Accomplishments.Raise(profile, name, calendar)` only | the name passed | S3 (`bell`, `lessonagain`); S4 (`shopbuy:pick`, `postcard`) | 28-30, 32 |
| K15 | follow-on | an event entry with no `event:` token, checked after every find | `found:` checks | S5 | 40 |
| - | `mode:<m>[,<m>]` | any listed mode | `DuelContext.Mode` | S2 (unless calendar Stage 2 shipped it) | 19 |

**Checker rules** (in `Parse`, or in `--secrets-test` where data outside the file is needed):

- In `Parse`: every token above is known; `<op>` is `>=`, `<=`, `==`; `code:` is a number; `event:` only on event entries;
  an event entry has `hidden:`; `find:` only and always on hidden entries; `keepsake:` has a number and a rarity word; no
  `dp:` on a hidden entry (existing); a career secret has exactly one tier.
- In `--secrets-test`: every `vs:`/`partner:` id is a profile; every `sig:` id has a signature; every `code:` is in the card
  data; every keepsake card exists and has a printing at that rarity; every `back:`/`tint:` names a `road.txt` souvenir whose
  opens is `secret <this id>`; every `recipe:` deck is a `.ydk` the game loads; every `seen:` names a story.txt scene; every
  `found:` names a hidden entry; every `scene:` reward has a story.txt scene with `when: accomplish:<this id>` (or, for
  `gus-second-cup`, its variant pair).

### 4.2 Reward kinds

| Kind | Grant (once, in `Accomplishments.Grant`) | Owned for |
|---|---|---|
| `keepsake:<code>:<rarity>` | `Facts.GiveKeepsake(profile, code, rarity, "secret:<entry id>")` (the app binds `CardUnlocks.GiveKeepsake(profile, code, rarity, 0, id)`): a fresh Raw copy, `Paid 0`, stamped at the card's earliest printing at that rarity | the copy |
| `back:<id>`, `tint:<id>` | `profile.Road.Souvenirs.Add(id)` (a set; no Miles, no DP) | `RoadState.Souvenirs` |
| `recipe:<deck>` | `profile.Unlocks.Add("secretrecipe:" + deck)` | the Recipe Book's Gifts (6.6) |
| `poster:<id>` | as today, **plus** `profile.Seen.Add("career-poster:" + id)` in any scope (2.3 row 4) | the record |
| `title:`, `scene:`, `tokens:` | as today | |

Rarity words: `common` Common, `rare` Rare, `super` SuperRare, `ultra` UltraRare, `secret` SecretRare.

### 4.3 `campaign/shop.txt` and `campaign/alley-voice.txt` pool keys (ShopVoice)

| Key | Meaning | Rule |
|---|---|---|
| `hint: <secret id>` | a hint pool: eligible only while that secret is unfound | at most one per pool; the id is a hidden entry |
| `found: <secret id>` | eligible only once that secret is found | any number, all must hold |
| `unfound: <secret id>` | eligible only while it is unfound | any number |
| `day: <weekday>[,...]` | the calendar's gate (`CALENDAR-SPEC` 9.2), used as is | |
| hooks `dry:nudge` | the dry spell's step 1 (7.2) | pools with `after:`/`before:` like any |

`ShopVoice.SecretFound` (`Func<string, bool>?`) answers the three keys; while it is null (no secrets data) every pool with
`hint:`, `found:` or `unfound:` is ineligible. **Density** (checked by `--secrets-test`): for each hook and each band, with
every scene seen that the hint pool's gates need, hint lines are at most 1 for every 4 eligible plain lines.

### 4.4 Story triggers (`campaign/story.txt` header)

- `secretfirst`: the save's first secret found, raised **after** that duel's or event's `accomplish:<id>` events, so a scene
  `before: gus-second-cup` sees `gus-second-cup` ahead of it in the same batch (story.txt's batch rule).
- The variant trio (paste):

```
scene: gus-back-pages
when: secretfirst
before: gus-second-cup

scene: gus-second-cup
when: accomplish:second-cup
before: gus-back-pages

scene: gus-second-cup-again
when: accomplish:second-cup
after: gus-back-pages
before: gus-second-cup
```

Played: Second Cup first gives `gus-second-cup` only; any other secret first gives `gus-back-pages`, then a later Second
Cup gives `gus-second-cup-again`. `CampaignTest.TriggerOk` accepts `secretfirst`.

### 4.5 `campaign/guests.txt` (S4)

| Key | Meaning | Checker |
|---|---|---|
| `unlock: secret:<id>` | unlocked once that secret is found (`GuestList.Meets` new case) | the id is a hidden entry |
| `hidden: yes` | not in the guest list, its counts or its "of N" while locked | only with `unlock: secret:` |
| `rate: rematch` | every win is recorded as a rematch: `FirstWin = false`, `Repeat = true`, DP `circuits.DuelDp(circuit, repeat: true)`, no prize, level-ups paid in tokens | with `prize: 0`; refused with `once` |

```
guest: bryony dinosaurs-rage
unlock: secret:early-delivery
hidden: yes
rate: rematch
# The Monday delivery driver (docs/dev/SECRETS-SPEC-2026-12-01.md): one on one only; every duel with her, rematches
# included, waits for a Monday (calendar.txt event bryony). She plays what's on the truck.
blurb: Drives the Monday truck. Signs for every box, then sits down for one duel before the next stop.
prize: 0
```

### 4.6 `campaign/circuits.txt` Tag Cups (S5)

| Key | Meaning | Checker |
|---|---|---|
| `hidden: secret:<id>` | not listed, not open and not counted in any "of N" until that secret is found. Nothing else changes: the cup records and pays exactly as any Tag Cup (6.3) | the id is a hidden entry; no `rate:` key on a Tag Cup (decision 13; `rate: rematch` exists for guests only) |

The cup goes **last** in the Tag Cup list, so saved keys `tag<n>.<m>` of the seven cups never move; `Migrate` records the new
layout by name (`TagCupLayout`). A save without a recorded layout gets "current names minus the October 2026 three", which
puts the new cup last too: no key moves.

```
tagcup: Old Timers' Night
after: Golden Age Championship
hidden: secret:old-timers
blurb: Sunday at the shop. The old crowd brings the decks they never showed you. Pour the tea and mind your life points.
prize: 3800
tag: tink kozmo + brask k9-vanquish-soul
tag: goat-control radiant-typhoon + hollis kashtira
tag: ines chaos-ritual + old-gus eldlich
ngplus: 1 kozmo + k9-vanquish-soul
ngplus: 2 radiant-typhoon + kashtira
ngplus: 3 chaos-ritual + eldlich
```

**The decks (decision 3: stronger decks).** Each old-timer brings the strongest deck in the repo that fits who they are
(main-deck races and trap counts read from the card data; ratings from `campaign/deck-ratings.txt`; every file is in
`decks/history/`). CPUs play at full strength; only the decks set the difficulty.

| Match | Pair (lead + partner) | Decks | Ratings (avg turns) | Why it fits |
|---|---|---|---|---|
| 1 | Tink + Brask | `kozmo` + `k9-vanquish-soul` | 1613 (9.7) + 1673 (7.3), mean 1643 | Tink the tinkerer: Kozmo is the strongest Machine deck (9 Machines); Brask the charging soldier: K9 Vanquish Soul is Warrior-led and fast |
| 2 | Shepherd Wren + Hollis | `radiant-typhoon` + `kashtira` | 1674 (13.8) + 1828 (9.2), mean 1751 | Wren's "one long game": the slowest strong deck in the file; Hollis "waits for the play that matters, then shuts it down": Kashtira's lock |
| 3 | Ines + Old Gus | `chaos-ritual` + `eldlich` | 1896 (7.0) + 1764 (10.7), mean 1830 | Ines, the goat-era counter: the Chaos line from her format's heirs, the second-strongest deck rated; Gus the Fortress, who played zombies at the Town Tournament: Eldlich, golden zombies behind 20 traps |

For scale: the Master Tag Cup's pairs average 1725, 1888 and 1786; the Expert Tag Cup's 1605-1795. So Old Timers' Night
sits between the Expert and Master Tag Cups, rising match by match, and its final is among the hardest tag pairs in the
game. Expected for a post-game player with Master-band decks: about 55-70% at match 1, 45-60% at match 2, 35-50% at match
3 (a judgment from the Master Tag Cup's measured 45% to 75% at match 3, circuits.txt's note; not measured). **The build must
measure it:** `dotnet build/bin/secrets/Ygo.Harness.dll --wall-study --only "Old Timers' Night"` (the Tag Cup wall study,
which plays every Tag Cup's matches with the measured player teams), then the same with `--ngplus` for a champion lap; the
numbers go in the S5 report and decide nothing on their own (the decks stay unless the owner says).

**The champion lap's `ngplus:` answer.** The cup already seats champion-grade decks (1613-1896), so its `ngplus:` lines name
the same decks: it plays identically in every cycle. `--champions-test` accepts that: every seat has a line, each deck is
rated and under `decks/`, none is weaker than its own old deck (equal passes), no deck twice in a match. Unlike every other
Tag Cup, it does not get harder in a champion lap.

`CardUnlocks`' per-character deck pools (`CardUnlocks.cs` 290: signature checks, bond drops) and `MeetCircuit` skip a hidden
cup, so Tink's or Brask's early drops never come from these decks and Ines's meeting circuit doesn't move.

### 4.7 `campaign/calendar.txt` (S4, S5) and the calendar's code

- New target kind `guest:<character>` (change to `CALENDAR-SPEC` 4.1). **Decided (owner, 2026-12-01): its weekdays gate
  every duel with that guest, won or not, rematches included, in every cycle.** This is the one exception to the calendar's
  rule that a rematch is a single duel and never weekday-gated. The sentence that must change in `CALENDAR-SPEC` 3.6 (its
  "Weekday gate" bullet) is "Rematches of won matches are single duels and never gated." It should read: "Rematches of won
  matches are single duels and never gated, except a `guest:` event's: every duel with that guest, won or not, starts only on
  its weekdays." (The coordinator has noted the exception there; this page doesn't edit that file.)
- Cost must be `1`. `Count` spends 1 for **every** counted duel of a `guest:` event (a single duel each, never free), and
  `InProgress("guest:<id>")` is false (it never holds the day). Checker: the guest exists; cost 1; the line has weekdays.
- `CalendarEvents.ForGuest(guest)` returns `"guest:<id>"` whenever a `guest:` event names that guest (won or not);
  `GameCalendar.StartBlocked("guest:bryony")` returns `Mondays · in 3 days` / `Mondays · tomorrow` on other days, null on a
  Monday. As for every gate, it is checked where the row is drawn, when the versus screen opens and on its Start; never in
  `GuestList.Record`. With the calendar off (no `calendar.txt`, or it fails `Check`), nothing gates and she duels any day.
- Lines: `event: bryony | guest:bryony | 1 | mon` (S4); `event: old-timers | tagcup:Old Timers' Night | 2 | sun` (S5). The
  calendar's own rule "a weekday gate on a Tag Cup that a circuit, Library cup or guest rule needs" passes: nothing needs it.

### 4.8 `campaign/road.txt` souvenirs (S2, S4)

- `opens: secret <secret id>` with price `0` (any other price with `secret` is a problem; price 0 without `secret` is a
  problem). Owned only through the secret's reward. `Souvenirs.Catalogue` lists such an item **only when owned** (no locked
  row ever shows). `Souvenirs.Buy` refuses it. `Souvenirs.Equip` works as for any owned souvenir.
- Road guard: `Road.cs` and `Souvenirs.cs` gain parse and list code only (no Earn, Tokens, collection, Unlocks or record
  writes; `LedgerCheck`'s guard keeps passing).

### 4.9 `campaign/spreads.txt` (S1, S4)

- `hidden: yes`: a spread absent from the shelf and from the sealed spine's count until it opens (as a shut Road spread is,
  `AlbumScreen.Spreads.cs` 69). Only with an `opens: after:<scene>`. Should carry `count: no` (spread stamps unchanged).
  `--album-test` checks the slots as for any spread.

### 4.10 `personalities/bryony.profile` (S4)

```
# A hidden guest (campaign/guests.txt): drives the Monday delivery truck. Found by Early Delivery (docs/dev/SECRETS-SPEC-2026-12-01.md).
name: Bryony Tumbrel
title: the Courier
aggression: 0.6
caution: 0.4
patience: 0.5
spending: 0.6
skill: 0.95
decks: dinosaurs-rage
intro: Sign here, and here. Then we duel.
rematch: Same route, new crate. Sign here.
win: Delivered.
lose: Send me a postcard from the road sometime. I'll be the one delivering it.
partner: Riding along? Fine. Keep your hands inside the cab.
look: A tall woman in her fifties in a rain-faded green courier jacket with reflective tape, a clipboard under one arm, a pencil behind one ear, sleeves pushed up.
ladder: 0   # a guest, not a circuit opponent
summon: Heavy package coming through.
strike: Delivered to the door.
hit: Signature required. Ouch.
danger: Running late. Not lost.
```

No `signature:` line: like Kit, she pays no first-win gift; her one card is the Signed For keepsake. Skill 0.95, the
other guests' range (Ines 0.85, Hollis 0.95); the deck (rated 1252) sets the difficulty.

## 5. Save format and migration

### 5.1 New lines (an older build skips each: `Profile.Load`'s `default:`)

| Line | Meaning | Stage |
|---|---|---|
| (none new for found) | a found secret is the Scorebook's `acc <id> <times> <first date> <tier>` | S1 |
| `career sinceconcede <n>`, `career assists <n>`, `career choosesecondwins <n>` | counters, as Scorebook totals (new `CareerStats.Keys`) | S2 |
| `secretrun <hash> <wins> <deck name>` | Deck Whisperer's run per deck (name last) | S2 |
| `secretdry <duels> <day> <spells> <step>` | the dry spell: career duels and calendar day at the last find (or first evaluation), dry spells in a row, step 0-2 | S2 |
| `secretlesson <lesson id> <n>` | passes per lesson | S3 |
| `secretlog <day> <kind> <arg>` | today's logs (`scout <character id>`), today's only | S4 |
| keepsake copies | the copy line's existing keepsake field, `secret:<entry id>` | S1 |
| souvenirs | the Road's existing `roadsouvenir`-style lines (`RoadState.Write`) | S2 |
| recipe | `unlock secretrecipe:<deck>` (the existing unlocks line) | S2 |

`SecretsState` (prefix `secret`) is read from `Profile.Load`'s `default:` after the Road and Career prefixes, and written by
`Profile.Save` after `Career.Write(sb)` (and after `Calendar.Write(sb)` once the calendar exists). No key equals an existing
`case` (checked against `Profile.Load`: `secret*` is unused). **A default `SecretsState` writes nothing,** so a save with no
secret data re-saves byte-identical.

### 5.2 Old saves

- **Nothing is granted on load.** No secret is a state: each is a moment the save can't prove. The Scorebook's back-fill skips
  hidden entries (2.3 row 8).
- State-based gates are met the next time the act happens: an old save past `finale` rings the bell (S3); one that saw
  `gift-ines` beats Gus for The First Page; one at Road Rank 10 counts Kit duels from its existing `careerpartner kit` line.
- Counters start at 0. Lesson passes: no `secretlesson` line and `lesson:<id>` in Seen reads as 1.
- The dry spell's first evaluation writes `secretdry <duels now> <day now> 0 0`: an old save isn't dry on load.
- `Keepsakes.ValidId` learns `secret:<id>` (`[a-z0-9-]{1,40}`). An older build reading a copy with that field loads it as an
  ordinary copy (ValidId says no): its sell price is then `min(Value/4, Paid/2) = 0` (`Paid 0`), so nothing leaks.

### 5.3 New Game+ and Start over

- `NewGamePlus` touches no secret state. `secretrun`, `secretlesson` and `secretdry` carry on; `secretlog` is today's.
- Start over: `Profile.New` gives a default `SecretsState`.

### 5.4 The Tag Cup and the guest

- `TagCupLayout` gains "Old Timers' Night" at the end on first load with S5 (5.6's rule): no key moves; byte-identical
  otherwise.
- Bryony's keys are the usual `guest:bryony`, `guestprize:bryony` (written on her first win, as for every guest).

### 5.5 The starter (no new line)

`Secrets.StarterOf(profile, facts)`: among `Facts.StarterDecks` (starters.txt mains), the one with the largest share of its
distinct base codes present among the save's `CopySource.Starter` copies; it must be at least 90% and strictly best,
else null. A new save scores 100%. Sold starter copies can lower it; below 90% Rookie Again can't be met (accepted).

### 5.6 Every "of N" over Tag Cups and guests

Any count shown as "x of N" over Tag Cups or guests (Scorebook read-outs, the guests button, any check) counts a hidden cup
or guest only once it is listed. The engine gives `Circuits.ListedTagCups(profile)` and `GuestList.Listed(circuits,
profile)` for that.

## 6. The economy

### 6.1 What moves DP, and why nothing is DP-positive

- **No secret pays DP itself.** No secret has a `dp:` reward (the parser refuses it). Secrets add **no `Ledger` kind**, so
  `LedgerCheck` is unchanged.
- **One secret opens a cup that pays as a Tag Cup** (Old Timers' Night, decision 13): its wins, prize and token go through
  the existing Tag Cup ledger kinds (`Ledger.Tag`, `tag.prize`, `tag.loss`) and its prize key (`TagPrizeKey`), once per save,
  as for the seven cups already in the game (6.3). It is income from playing duels against full-strength decks: no buy or
  sell, nothing DP-positive in that sense.
- Rewards are scenes, posters, titles, Album pages, Road souvenirs (no Miles), keepsakes at `Paid 0` (sell 0, refused by the
  Sell desk, the van, trades, the Ante and the Grading Desk), one Recipe Book gift and two Card Tokens.
- No condition reads DP, packs bought, sales, cards owned for value, or tokens. Three acts include one purchase or entry (19,
  21, 30): each costs DP and returns none (decision 11).
- Bryony pays the rematch rate (150) from her first win (6.2). Old Timers' Night pays first-win rates and a prize once per
  save, then the champion rate, exactly as every Tag Cup (6.3).
- Each secret is found once per save. A repeat meeting adds only the record's `Times`.

### 6.2 Bryony's pay

`GuestList.Record` with `RateRematch`: `rematch = true` from the first win; `FirstWin = false`, `Repeat = true`; DP
`circuits.DuelDp(circuit, true)` = `RepeatWinDp` 150 (loaner: half, 75); prize 0; `WinDp = 150`, so the Scorebook's repeat
pays at most 75 (225 a win); level-ups `payDp: false` (tokens). `PrizeKey` is still written on the first win (it marks her
beaten in any cycle, as for every guest; it no longer ends any gate). A natural loss pays `LossDp` 50, a concession 0, as for every guest. The
streak (On a Roll) neither grows nor breaks on her wins (`!FirstWin`).

### 6.3 Old Timers' Night

**Decided (owner, 2026-12-01, decision 13): normal Tag Cup pay.** `Circuits.RecordTag` runs unchanged; the cup's numbers are
those of any Tag Cup whose `after:` is the Golden Age Championship (circuit index 10, Advanced band, not a late band, so
`WinDp(10) = 150 + 75 x 10 = 900`):

| Case | Pays | Ledger |
|---|---|---|
| First win at a match, prize not yet paid (`TagPrizeDue`) | `WinDp + FirstWinBonus` = **1,100** (loaner: half, 550); `FirstWin = true`, `Champion = false`; EXP and DP-paying level-ups as any first win | `tag` |
| The first clear | the **3,800** prize and **1 Card Token** (`TagCupClearTokens`); writes `TagPrizeKey(Old Timers' Night)` | `tag.prize`; tokens as every clear |
| A whole first clear, no losses | 3 x 1,100 + 3,800 = **7,100 DP** and 1 token, **once per save** | |
| A match already won this cycle | `RepeatWinDp` **150**, level-ups in tokens | `tag` |
| A first win in any later cycle (prize key held) | `ChampionWinDp(10)` = 150 + round(900 x 0.25) = **375** (`Champion = true`); 3 a lap = **1,125** | `tag` |
| A later clear | 1 Card Token, no prize ("cleared again") | |
| Loss / draw / concession | 50 / 100 / 0 | `tag.loss` |

- The Scorebook's repeat bonus adds at most 75 a win (half of 1,100 or 375 or 150 capped at 75), as everywhere.
- **Can't repeat:** the prize and the 1,100 first-win rate pay once per save (`TagPrizeKey`, kept by New Game+). New Game+
  clears `MatchWins`, so each cycle replays the cup at 375 a first win and a token a clear, as every cup. "Start over" is a
  new save and can earn the prize again, as for every cup. The cup can only be played once Old Timers' Night is found, and
  the secret is found once per save.
- On a Roll: its first wins extend the streak; champion-rate and rematch wins neither extend nor break it (the Scorebook's
  rule, unchanged).

### 6.4 The two Card Tokens

Overkill (24) and Deck Whisperer (25): `profile.Tokens += 1` in `Grant`, once per save (the `acc` record survives New Game+).
Start over is a new save and can find them again, as every once-per-save reward. A token buys a card at the Trader added at
`Paid 0`, which sells for 0.

### 6.5 Keepsakes and set completion

Both keepsakes count toward sets (`Collection.Owns`, `CardUnlocks.CheckSets`), as Gus's and the Road's do (decision 4).
Mystical Elf (LOB, Super Rare) can be the last card of LOB, one of Gus's first ten: it then pays LOB's framed card and stamp
progress, which are cards and stamps, not DP. Sabersaurus (Common) likewise for its set.

### 6.6 Kit's gift recipe

`recipe:kit-swordsoul` adds a Recipe Book entry under a new "Gifts" heading: `Recipe { Owner = kit, Deck = "kit-swordsoul",
Circuit = -1, Where = "A gift from Kit", Gift = true }`, always unlocked once owned. It lends as a loaner (half pay, as every
loaner) and sells recipe packs and "complete it" at the **Master band price** (`RecipeShop.PackPrice("Master")`, 2,500), not
the base 300 that `PackPriceFor` gives a deck outside the circuits. No card is given.

### 6.7 `--arbitrage` loops: new `Harness/Arbitrage.Secrets.cs`, `--only Secrets`

Each runs on the engine, prints its numbers, and fails the run when off. Twin profiles: same seed, same steps, one without
secrets data (`Accomplishments.Parse` of the file minus hidden entries).

| # | Stage | Loop | Expected |
|---|---|---|---|
| X1 | S1 | Static: every hidden entry | no `dp:`; exactly two `tokens:1` (24, 25); reward kinds only those of 4.2; no hint pool gated before its secret can be met (4.3) |
| X2 | S1+ | Find every built secret by its fixture (`--secrets-test` step 3's), on a fresh profile; twin without | `profile.Dp` and every `Ledger` total equal the twin's; tokens = twin + 2 (from S2; + 1 in S1); collection = twin + the built keepsakes, each `Paid 0`, `SellPrice 0` |
| X3 | S1+ | Meet every fixture again 100 times; New Game+ three times; again | no DP, no token, no keepsake, no souvenir added after the first; only `Times` grows |
| X4 | S4 | Bryony: first win at circuits 0, 10, 20 and the last; 200 wins; loaner; a loss; a concession; New Game+ | 150 each (75 loaner), `FirstWin` false, prize 0, level-ups tokens only; loss 50, concession 0; with the Scorebook on, at most twin + 75 a win |
| X5 | S5 | Old Timers' Night on a fresh save: each match won once, then 200 more times; New Game+ with the champion mark, three laps; a twin save without the cup's wins; a `Profile.New` save played the same | first lap: 1,100 / 1,100 / 1,100 + the 3,800 prize + 1 token (7,100 DP under `tag` and `tag.prize`, nothing under any other kind); rematches 150; each champion lap 375 x 3 = 1,125 and 1 token, prize 0, `tag.prize` unchanged; the prize key written once; the `Profile.New` save pays the 7,100 once again (a new save); with the Scorebook on, at most twin + 75 a win |
| X5b | S5 | `Arbitrage.Champions` with the cup in `circuits.txt` | C1 unchanged; C2: **48** clear tokens a lap and on the first lap (was 47); each champion lap's circuit + tag + prizes exactly **1,125** above the same run without the cup and still at most `ChampionLapCeiling` 80,000; prizes 0, other kinds 0; C3 no sink |
| X6 | S1 | Keepsakes: try to sell (desk and van), trade, ante, grade each; give Mystical Elf as LOB's last missing card | every refusal; DP unchanged; the set completes and pays its card, not DP |
| X7 | S2 | Kit's gift: recipe packs x 300 of `kit-swordsoul` at the gift price, open, sell all; "complete it" then sell | at most 50% of DP paid back; price 2,500 a pack; a loaner win pays half |
| X8 | S2 | Two tokens: trade both at the Trader, sell both cards | 0 DP back |
| X9 | S2 | Dry spell: 1,000 counted duels with no find | at most 3 nudges and 3 forced hints, then none; DP equals the twin's |
| X10 | S4 | Monday Pick: buy one Pick pack before a duel, with and without the secret data | DP spent equals `GusPick.Quote`; the secret changes no price and refunds nothing |

**Verdict line:** "Secrets: 0 DP-positive; 0 new sources; tokens +2 once per save; Old Timers' Night pays as a Tag Cup
(7,100 and 1 token once per save, 1,125 and 1 token a champion lap)". **Budget:** a save that finds and clears it gains
7,100 DP and a token once, then 1,125 DP and a token each champion lap (against about 68,000-73,000 a lap today, so about
1.6%), plus at most 75 a win of Scorebook repeat. `--arbitrage` as a whole must still
report 0 DP-positive.

## 7. Hints and the dry spell

### 7.1 Hint rules (exact)

1. One primary hint per secret (3.2-3.6), at most one echo. The `hidden:` note is shown only once found.
2. A hint never shows before its secret can be met: footer pools are gated by `after:`, `band:`, `day:` or `found:` to the
   earliest moment the act is possible (the gates in 3.2-3.6).
3. A `hint:` pool leaves rotation when its secret is found. Scene and profile lines stay (fixed flavour).
4. UI hint strings carry a speaker prefix ("Gus: ...", "Odile: ..."). None says "secret" or names a reward.
5. Density: 4.3. Picking stays `ShopVoice.Pick`'s (a per-save shuffle; unheard lines first), so an open hint surfaces within
   one round of the hook's unheard lines.

### 7.2 The dry spell (S2)

```
Anchor   = secretdry (duels, day), written at a find or at the save's first evaluation
Dry      = career.duels - Anchor.duels >= 25  and  (calendar not running or calendar.Day - Anchor.day >= 3)
Evaluate = at each shop visit's footer (ShopScreen opening, before the footer line is picked)

if Spells >= 3: nothing                                    // three dry spells in a row: stop until the next find
else if Dry and Step == 0: show dry:nudge; Step = 1; save   // a one-off line, this visit
else if Step == 1: footer = PickHint(); Step = 0; Spells += 1; Anchor = (duels now, day now); save
On any find: Anchor = (duels now, day now); Spells = 0; Step = 0
```

`PickHint`: among footer lines in eligible `hint:` pools (gates as usual), the one whose secret has the best `find:`
(most, curious, few), ties by secret id (ordinal); marked heard like any line. No eligible hint: the ordinary footer, and
the step still resets. `dry:nudge` pools: Kit `after: tag-night`; Gus `before: tag-night`. Never a list, a count or "you're
close".

### 7.3 The F12 Secrets page (dev only, `UI/DuelController.DevMode.cs`)

- One row per hidden entry in file order: id, stage (from `SecretsTest.Stages`), name, scope, state ("found 2026-12-03" /
  "-"), Gus's note (cut at 400 px).
- Buttons per row: **Find** (`Accomplishments.FindNow`: records it found now and grants its rewards, then queues its card and
  scene as a real find), **Forget** (drops the `acc` record only; rewards stay; for testing re-finds), **Raise** on event rows
  (`CampaignState.RaiseSecret(name)` with the row's event name, as the screen would, gates checked).
- A status strip: "Found N · dry: <duels> duels, <days> days since anchor · spells S · step T" and the calendar's
  `-weekday` override as seven toggles (sets `GameCalendar.WeekdayOverride`, never saved; hidden while the calendar is off).
- Shown only where F12 is (`-dev`, the editor, a dev build or a `-*check` flag).

## 8. Presentation

All sizes are reference pixels on the 1920x1080 canvas, scaled to the window (1280x720 and larger). Text roles are
`UiTheme`'s; nothing below `UiTheme.Floor` (14). Fixed boxes shrink to fit (`resizeTextForBestFit`, min `Small`, then
`Floor`) or cut with "…"; nothing wraps in a row. Colours are `UiTheme.Current` roles unless a hex is given.

### 8.1 The moment of finding one, after a duel (the seal)

- **Where:** the Scorebook's results tray row (y 892, badges right-aligned from x 1840; `CAREER-SPEC` 9.3). The seal sits at
  the far right, x 1800, y 888, 40x40, **outside** the three badge slots; badges start left of it (x 1792 and down).
- **Look, drawn in code:** a disc 40 px, fill `#8E2B2B`, an inner ring 3 px `#6E1F1F` at 32 px, an embossed capital "G"
  (`Typography.Counter`, Label size, `#C9625C`), four short wax drips (2x6 px, same fill) at 45°, 135°, 225°, 315°.
- **One seal** for any number found in the duel; with two or more, a Caption "×2" in `T.Gold` at x 1772, y 900, 26x24.
- **Motion:** it appears with the tray's first tile: scale 1.4 -> 1.0 over 0.18 s (ease out), no extra time in the count-up.
- **Hover:** tooltip "Something for the back pages". Never a name.
- **Sounds (words only):** a short pencil scratch as the tile appears, then a soft wax-seal press when the seal lands.
- **Never:** a seal for a repeat meeting, a badge for a secret, a secret in the "+n more" count, a seal on a loss result
  (career secrets found on a loss, such as Plays It Out, show the seal on that loss's tray).

### 8.2 The unlock card ("Found")

- A new `UnlockKind.Secret` in the Scorebook's unlock-card queue, after Continue, before accomplishment cards. Never merged
  with ordinary accomplishments.
- Card: paper colour `#F4EEE0`, text `#2B2B2B`, a 56 px seal (8.1's drawing) top-left. Title (Heading): "Found: Exact
  Change"; two or more: "Found 2" and the names under it one per line (Body, at most 3, then "+n more"). Gus's note (Body,
  in quotes, `#5A4A3A`, at most 2 lines, shrink to Small). The reward line (Small): "A poster for your plate", "A title for
  your plate", "A Card Token", "A keepsake: Mystical Elf" (the card shown through the existing card view at 120x175),
  "A card back, at the Locker", "A mat tint, at the Locker", "Kit's deck list, in the Recipe Book", "A new guest", "A new
  night at the shop", "Something to read: a scene".
- Action: "Scorebook" (opens the Accomplishments tab on that row; Close resumes the queue). Then the reward scene plays on the
  next campaign screen, as scenes do.

### 8.3 Outside a duel (bell, lessons, a Monday purchase, a postcard)

`UI/SecretFoundCard.cs`: over whatever screen raised it. A scrim (black 0.45); the card at (660, 390, 600x300): seal 72 px at
(24, 24); title (Heading) at (120, 28, 456x50); Gus's note (Body, wrap at most 2 lines, shrink to Small) at (120, 84,
456x90); reward (Small) at (120, 182, 456x30); buttons "Scorebook" (120, 232, 200x48) and "OK" (336, 232, 140x48). Esc, B
and Enter close (OK). Sounds as 8.1. Then the scene, if any. Bryony's arrival scene starts with the shop bell, twice.

### 8.4 The bell on the alley screen (S3)

- **Where:** in the alley list's left gutter, beside **Baz's chalkboard row** (the last row). List-local hit box x 0, y =
  that row's top + 28, 40x48; the bell drawn 28x32 at (6, 8) inside it. It scrolls with the list and the backdrop. Nothing
  else is drawn in the gutter (2.2), and the row starts at x 40.
- **Drawn in code:** an iron hook, a 2 px `#3A3A3A` line from the box top down 8 px; the bell body from two arcs and a flat
  lip, fill `#C8A24A`, rim `#8A6A20` 2 px; a round clapper 6 px `#5A4A20` under the lip. No picture file.
- **Before `finale` is seen:** not drawn, not clickable, not in the focus order.
- **After:** hover draws a 40x48 rounded `T.Highlight` at alpha 0.15 and the tooltip "The shop's old bell". Click: the bell
  swings ±12° from the hook (pivot at the hook's top), 0.4 s, and plays the shop bell sound once; clicks within 1 s are
  ignored. The first click with Ring the Bell unfound calls `CampaignState.RaiseSecret("bell")`; later clicks only ring.
- **Keyboard and pad:** after the chalkboard row in the list's focus order; Enter or A rings it.
- **1280x720:** hit box 27x32 px, bell 19x21 px on screen.

### 8.5 The Scorebook's back pages

- **Back pages line:** on the Accomplishments tab's top row, at (680, 190, 720x44), Label, `T.Gold`: "Back pages · 7
  found". Shown only when at least one is found; never "of".
- **Group headers count non-hidden entries only:** "IN A DUEL · 14 of 26 earned", "OVER A CAREER · 31 of 97 tiers". The
  row "Found N secrets here" that closes a group when N > 0 is already built (Small, `T.TextSoft`, 36 high); keep it. Duel secrets sit in IN A DUEL; career
  and event secrets in OVER A CAREER (decision 9).
- **A found secret's row** (64 high, the Scorebook's columns): name cell: a 28 px seal at (0, 18), the name (Subhead) from
  x 36, width 324, cut "…". Condition cell (760): the `text:` line (Body, y 4, 32 high, shrink to Small, then "…") and under
  it Gus's note (Caption, `T.TextSoft`, y 36, 26 high, cut "…"; the whole note in the row's tooltip). Reward cell (240): the
  kind word ("Poster", "Title", "Card Token", "Keepsake", "Card back", "Mat tint", "Recipe", "Guest", "A night out",
  "Scene"). State cell (440): "Found 3 Dec 2026". Never times, pips or progress.
- **Filter:** Earned includes found secrets; Not yet never lists a secret; All lists found secrets in their groups.
- **Wallet tooltip** (main screen): "Your scorebook · 7 found" once one is found; nothing before; no icon, no dot.

### 8.6 Hint strings on screens

| String | Where | When |
|---|---|---|
| "Gus: Nobody takes a card for losing. Some folks play every one out anyway." | Concede dialog (`BoardView.Concede.cs`), Small, white at 0.6, at panel-local (0, -14), 600x28, shrink to Floor | a counted campaign duel, Plays It Out unfound |
| "(they had 2,300)" appended to the finisher chip | results (`CampaignScenes.cs`) | a win whose last hit overshot their LP by 1-300, Exact Change unfound |
| "Gus: I've seen bigger. Once." | Scorebook Records box, biggest-hit tile's context line (Caption) | best `bighit` >= 8,000, Overkill unfound |
| "Gus: Some decks don't need fixing." | deck editor Save tooltip (`DeckEditor.cs`) | this deck's run >= 5, Deck Whisperer unfound |
| "Odile: A ten that only sits in the binder never sees a table." | Grading Desk status line (`GradingDeskScreen.cs`) | a submission returns a 10, Gem Finish unfound |
| "Gus: Folks open these at the counter and play 'em the same night. Win with one, I'll remember it." | Tournament Pack row note (`ShopScreen.cs`, Small, dim, cut at 560) | Saturday, Fresh Off the Counter unfound |
| pencil ticks under each weekday won this week | day chip tooltip (`CalendarChip.cs`) | always (S5) |

### 8.7 Lists, Locker, Album, guests

- **Locker Posters:** a secret poster appears once owned (its Seen key, 4.2). **Titles:** `Accomplishments.TitlesListed`
  shows owned titles and locked non-secret ones; a title paid only by a hidden entry is absent until owned.
- **Locker "Backs" tab (S2, decision 8):** after Titles at (1300, 24, 170x44), shown once any back or tint is owned (Road or
  secret). Two rows of thumbnails (`RoadArt.Thumb`, 160x232 each, 20 apart): owned backs, then owned tints; "None" first in
  each row. Click wears it through `Souvenirs.Equip`; note line "Your own cards wear it in your duels now." (the stand's
  words). Locked items never show here.
- **Album:** hidden spreads are absent from the shelf and the sealed spine's "+N more later" until open; then a normal spine.
- **Guests:** Bryony isn't listed until found; then listed with her blurb, always. On any day but Monday her row dims
  (`T.TextDim`) and its Duel button is replaced by "Mondays · in 3 days" (Small, right-aligned, 220 wide; "Mondays ·
  tomorrow" on a Sunday), with the hover "She drives the Monday run. Close up after a duel to move the day on."; her versus
  Start refuses with the same text. This holds before and after her first win, in every cycle. On a Monday her row reads
  "Takes 1 of the <n> left today" like any single duel (each duel with her costs 1 time).
- **Tag Cups:** Old Timers' Night isn't listed, opened, counted or announced (`open:` events skipped) until found; then it
  shows last in the Tag Cup list with its cost line and "Sundays · in 3 days" on other days for unwon matches.

### 8.8 Sizes and overflow

Every new string obeys the table rules above. `-secretscheck` takes screenshots and reads `DebugOverflow` at 1280x720,
1600x900, 1920x1080 and 2560x1440 for: the results tray with a seal and three badges, the Found card (one and three names),
the outside card, the Back pages line, a found row with the longest note, the bell (normal, hover), the Locker Backs tab,
the concede dialog with its small print. Nothing may overflow or fall below `UiTheme.Floor`.

## 9. Parts

### 9.0 Order

Recommended (decision 1, keeps the decided order): **Scorebook (committed, Unity included) -> calendar Stage 1 -> calendar
Stage 2 -> S1 -> S2 -> S3 -> S4 -> S5.** S4 and S5 may be built as one stage once both calendar stages exist. If the
calendar slips, S1-S3 may go before it, but never while a calendar stage is being built (shared files). Within a stage:
A, B and C start together (C builds against the signatures and retries until A compiles); D and E start when
`--secrets-test` steps of that stage pass for A; E creates `DuelController.SecretsCheck.cs` with an empty
`SecretsCheck(string folder)` coroutine in its first hour (S1) so D's registration compiles. One Unity at a time
(`mkdir build/.unity-lock`, retry every 30 s, `rmdir` right after). Then review (Code Reviewer, Opus), one fix round,
evidence (Evidence Collector, Opus), docs (Technical Writer, Sonnet).

Every new `.cs` under `src/Ygo.Engine/` or `unity/` needs a two-line `.cs.meta` with a new 32-hex guid. Parts may add
members; changing or dropping a listed one must be said in the report.

### 9.1 S1 parts

| Part | Agent (model) | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose (Opus) | new `Camp/Secrets.cs` (+ meta); edits `Camp/Accomplishments.cs` (scope Event, `find:`, K1-K6, `decksize`, the `keepsake:` reward, poster Seen key, `Facts`, `FindNow`, `TitlesListed`, follow-ons, `secretfirst`, back-fill skip), `Camp/DuelStats.cs` (K2), `Camp/Profile.cs` (`Secrets`, Save/Load, `NoteResult`'s run, `TakeLossRunBefore`), `Camp/Keepsakes.cs` (`secret:` ids, texts), `Camp/ShopVoice.cs` (`hint:`/`found:`/`unfound:`, `SecretFound`), `Camp/Spreads.cs` (`hidden:`), `Camp/Story.cs` (trigger doc), `src/Ygo.Engine/Audio/Sfx.cs` (three sounds) |
| **B** data and lines | general-purpose (Sonnet) | `campaign/accomplishments.txt` (header lines, the S1 block, its titles and posters), `campaign/story.txt` (`first-loss`'s new line, the S1 scenes, the header's trigger line), `campaign/shop.txt` (hint pools, header lines), `campaign/spreads.txt` (`office-hours`, header line) |
| **C** harness | general-purpose (Opus) | new `Harness/SecretsTest.cs`, `Harness/Arbitrage.Secrets.cs`; edits `Harness/Program.cs` (`--secrets-test`, `--secrets-probe`), `Harness/Arbitrage.cs` (register, `--only Secrets`), `Harness/CampaignTest.cs` (`TriggerOk`, the section), `Harness/CareerTest.cs` (step 1 counts non-hidden entries and the Scorebook's own titles and posters) |
| **D** Unity: results and wiring | Unity Architect (Opus) | new `UI/CampaignState.Secrets.cs`, `UI/SecretFoundCard.cs` (+ meta); edits `UI/CampaignState.Career.cs` (`LostRun`, the Facts binding, `CareerEvents` keeps hidden `accomplish:<id>` and `secretfirst`, `CareerCards` leaves hidden entries to the Secret card), `UI/CampaignState.cs` (load, `Facts`), `UI/CampaignScenes.cs` (seal, the Found card, finisher chip echo, `BadgesOf` skips hidden entries), `UI/CampaignScreen.cs` (wallet tooltip, Locker posters, `TitleGrid` from `TitlesListed`), `UI/AlbumScreen.Spreads.cs` (hidden spreads), `UI/DuelController.cs` (check registration) |
| **E** Unity: Scorebook and F12 | Unity Architect (Opus) | new `UI/DuelController.SecretsCheck.cs` (+ meta); edits `UI/ScorebookScreen.List.cs` (Back pages, found rows, header and filter counts without hidden entries, event secrets under OVER A CAREER), `UI/ScorebookScreen.Career.cs` (Overkill's note), `UI/DuelController.DevMode.cs` (Secrets page) |

### 9.2 S1 shared interface (exact signatures)

```csharp
// ---------------- Secrets.cs (new) ----------------
namespace Ygo.Engine.Campaign
{
    /// <summary>What conditions and rewards read beyond the profile and the duel; set once by the app or a test.</summary>
    public sealed class SecretFacts
    {
        public Func<string, uint> SignatureOf = _ => 0;                       // CardUnlocks.SignatureOf (base code; 0: none)
        public Func<uint, uint> BaseCode = c => c;                            // Banlist.BaseCode with the card data
        /// <summary>CardUnlocks.GiveKeepsake(profile, code, rarity, 0, id); null when not given (unknown card, given already).</summary>
        public Func<Profile, uint, Rarity, string, CardCopy?> GiveKeepsake = (p, c, r, id) => null;
        public IReadOnlyList<string> Roster = Array.Empty<string>();          // character ids (decksigs, checks)
        // S2
        public IReadOnlyList<IReadOnlyList<uint>> BoxDecks = Array.Empty<IReadOnlyList<uint>>();     // starters + structure mains, sorted base codes
        public IReadOnlyList<IReadOnlyList<uint>> StarterDecks = Array.Empty<IReadOnlyList<uint>>(); // starters.txt mains
        // S4
        public Func<int> ShopYear = () => 0;                                  // Circuits.ShopYear(profile)
        public Func<uint, int> FirstYear = _ => 0;                            // PrintingIndex.FirstYear(code, alias); 0 unknown
        // S5
        public Func<uint, bool> InTournamentToday = _ => false;               // today's Tournament Pack set holds the base code
    }

    public sealed class SecretLog { public int Day; public string Kind = "", Arg = ""; }
    public sealed class SecretRun { public string Deck = ""; public uint Hash; public int Wins; }

    /// <summary>The save's secret state (Profile.Secrets); every key starts "secret". A default one writes nothing.</summary>
    public sealed class SecretsState
    {
        public const string Prefix = "secret";
        public Dictionary<string, int> LessonPasses { get; } = new Dictionary<string, int>();   // S3
        public List<SecretLog> Log { get; } = new List<SecretLog>();                            // S4, today's only
        public Dictionary<string, SecretRun> Runs { get; } = new Dictionary<string, SecretRun>(); // S2, by deck name
        public int DryDuels = -1, DryDay, DrySpells, DryStep;                                   // S2
        public bool IsDefault { get; }
        public void Write(StringBuilder sb);
        public bool ReadLine(string key, string[] parts, string rest);
    }

    public static class Secrets
    {
        public const string FirstEvent = "secretfirst", KeepsakePrefix = "secret:", RecipePrefix = "secretrecipe:";
        public static bool Found(Profile profile, string id);                 // Career.Earned: Times > 0 or Tier > 0
        public static IReadOnlyList<AccDef> All(Accomplishments data);        // hidden entries, file order
        public static int FoundCount(Profile profile, Accomplishments data);
        // S2
        public static IReadOnlyList<uint>? StarterOf(Profile profile, SecretFacts facts);
        public static bool DryDue(Profile profile, IGameCalendar? calendar);  // 7.2's Dry, with Spells < 3
        // S3
        public static bool NoteLessonPass(Profile profile, string lessonId);  // true when all three lessons reach 2 by this pass
        // S4
        public static void NoteScouted(Profile profile, IGameCalendar? calendar, string characterId);
        public static bool Scouted(Profile profile, IGameCalendar? calendar, string characterId);
    }
}

// ---------------- Accomplishments.cs (additions) ----------------
public enum AccScope { Duel, Day, Week, Career, Event }                    // Event appended (S1)
public sealed class AccDef { /* existing */ public string Find = ""; }     // most | curious | few
public sealed class AccReward { /* existing */ public uint Code; public Rarity Rarity; }   // keepsake:
public sealed class DuelContext
{
    /* existing */
    public int LostRun = -1;                                               // S1
    public bool Boss, ChoseSecond;                                         // S2
    public IReadOnlyList<uint> ExtraDeck = Array.Empty<uint>(), TheirMain = Array.Empty<uint>();   // S2, base codes
    // calendar Stage 2 adds: public bool BigEvent;
}
public sealed class CareerResult { /* existing */ public IEnumerable<AccEarned> Secrets { get; } }   // hidden, First or Tier > 0
public sealed class Accomplishments
{
    public SecretFacts Facts { get; set; }                                 // = new SecretFacts()
    /// <summary>S3: a screen's event. Every unfound event entry naming event:<name>, then follow-ons; pays; caller saves.</summary>
    public CareerResult Raise(Profile profile, string name, IGameCalendar? calendar = null);
    /// <summary>F12 and tests: records an entry found now and grants its rewards; no condition read.</summary>
    public CareerResult FindNow(Profile profile, string id, IGameCalendar? calendar = null);
    public IReadOnlyList<TitleDef> TitlesListed(Profile profile);          // owned, or not paid only by hidden entries
    public bool SecretOnly(string rewardKind, string id);                  // a title/poster/back/tint paid only by hidden entries
}

// ---------------- DuelStats.cs (additions) ----------------
public int EndLp = 8000, LastHit; public bool ExactFinish;                 // K2; Keys gains "endlp", "lasthit", "exact"
public Dictionary<uint, int> Used = new Dictionary<uint, int>();           // S2: base code -> your Chainings

// ---------------- Profile.cs (additions) ----------------
public SecretsState Secrets = new SecretsState();
/// <summary>LossesInARow(key) read by the last NoteResult before it updated; -1 after it's taken or when none ran.</summary>
public int TakeLossRunBefore();

// ---------------- Keepsakes.cs (additions) ----------------
public const string SecretPrefix = "secret:";
public const string SellSecret = "A keepsake from a friend: not for sale.";
public const string DeskSecret = "A keepsake from a friend. It stays the way it was given.";
public static bool IsSecret(CardCopy copy);
// ValidId accepts "secret:<[a-z0-9-]{1,40}>"; SellRefusal and DeskRefusal pick the secret texts.

// ---------------- ShopVoice.cs (additions) ----------------
public Func<string, bool>? SecretFound { get; set; }
public VoiceLine? PickHint(Profile profile, Circuits circuits, Func<string, string> findOf);   // S2, 7.2

// ---------------- Spreads.cs (additions) ----------------
// Spread.Hidden (spreads.txt "hidden: yes").
```

**Unity side** (D's `CampaignState.Secrets.cs`, read by E and later stages):

```csharp
public int SecretsFoundCount { get; }
public event Action<CareerResult>? SecretsFound;          // raised by RaiseSecret; SecretFoundCard listens outside duels
public CareerResult? RaiseSecret(string name);           // Career.Raise -> cards, scenes, Save(); null when nothing found
public void NoteLessonPassed(string lessonId);           // S3: Secrets.NoteLessonPass, then RaiseSecret("lessonagain")
public void NoteScouted(string characterId);             // S4
public void NoteRoadBoon(string boonId, bool routeCode); // S4: "postcard" and !routeCode -> RaiseSecret("postcard")
public void NotePickBought();                            // S4: RaiseSecret("shopbuy:pick")
```

**Rules of the model.**

- `AfterDuel` keeps the Scorebook's order; secrets need two changes: the result step reads `LostRun` (already on the
  context); after first-times and tiers it runs the follow-ons, then appends `Secrets.FirstEvent` when `FoundCount` went
  from 0 to above 0, **after** the `accomplish:<id>` events.
- `Grant` gains the kinds of 4.2; it never calls `Earn` or `Spend` and writes `Tokens` only for `tokens:`.
- Card checks compare base codes (`Facts.BaseCode`); `sig:` resolves through `Facts.SignatureOf` at check time.
- `NoteResult(key, winner)` sets the transient run before updating; `CampaignState.AfterDuel` and `CountCareer` take it
  into the context before `Career.AfterDuel`. Nothing else reads it.

### 9.3 S2 parts

| Part | Agent (model) | Owns |
|---|---|---|
| **A2** engine | general-purpose (Opus) | `Camp/Accomplishments.cs` (K4 `boss`, K5 `used`, K7, K8-K12, `mode:` lists if absent, `back:`/`tint:`/`recipe:`), `Camp/DuelStats.cs` (`Used`), `Camp/Secrets.cs` (runs, `StarterOf`, dry spell), `Camp/CareerStats.cs` (three keys), `Camp/ShopVoice.cs` (`dry:nudge`, `PickHint`), `Camp/RecipeBook.cs` (`Gifts`, `Recipe.Gift`), `Camp/DeckAccess.cs` (gift price, loaners from gifts), `Camp/Road.cs` (`secret` opens), `Camp/Souvenirs.cs` (owned-only listing, no buy) |
| **B2** data and lines | general-purpose (Sonnet) | `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt`, `campaign/alley-voice.txt`, `campaign/road.txt` (two backs) |
| **C2** harness | general-purpose (Opus) | `Harness/SecretsTest.cs` (steps 11-16), `Harness/Arbitrage.Secrets.cs` (X7-X9) |
| **D2** Unity: contexts and screens | Unity Architect (Opus) | `UI/DuelController.Career.cs` (`Boss`, `ChoseSecond`, `ExtraDeck`, `TheirMain` in the context builder), `UI/DuelController.Toss.cs` (record the choice), `UI/BoardView.Concede.cs`, `UI/DeckEditor.cs` (tooltip), `UI/GradingDeskScreen.cs`, `UI/RecipeBookScreen.cs` (Gifts), `UI/CampaignScreen.cs` (Locker Backs tab), `UI/ShopScreen.cs` (dry spell evaluation at the footer), `UI/CampaignState.Secrets.cs`, `UI/DuelController.SecretsCheck.cs` (S2 rows), `UI/DuelController.DevMode.cs` (dry status) |

```csharp
// RecipeBook.cs
public sealed class Recipe { /* existing */ public bool Gift; }
public static IReadOnlyList<Recipe> Gifts(Profile profile, Func<string, Personality?> character);
// Unlocked(circuits, profile) and the loaner list include Gifts. RecipeShop.PackPriceFor(deck, circuits, profile):
// a gift deck -> PackPrice("Master").
```

### 9.4 S3 parts

| Part | Agent (model) | Owns |
|---|---|---|
| **A3** engine | general-purpose (Opus) | `Camp/Accomplishments.cs` (`Raise`), `Camp/Secrets.cs` (lesson passes) |
| **B3** data and lines | general-purpose (Sonnet) | `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt` (bell echo) |
| **C3** harness | general-purpose (Opus) | `Harness/SecretsTest.cs` (step 17) |
| **D3** Unity | Unity Architect (Opus) | `UI/CampaignScreen.Alley.cs` (the bell), `UI/DuelController.cs` (`FinishChainLesson` calls `NoteLessonPassed`), `UI/CampaignState.Secrets.cs`, `UI/SecretFoundCard.cs`, `UI/DuelController.SecretsCheck.cs` (S3 rows) |

### 9.5 S4 parts (after calendar Stage 1; Stage 2 if it adds `IGameCalendar.DuelsToday`)

| Part | Agent (model) | Owns |
|---|---|---|
| **A4** engine | general-purpose (Opus) | `Camp/Accomplishments.cs` (K13 Stage 1, `deckage`), `Camp/Secrets.cs` (scout log), `Camp/Guests.cs` (`unlock: secret:`, `hidden:`, `rate:`, `Listed`), `Camp/CalendarSchedule.cs` and `Camp/CalendarEvents.cs` (`guest:` target, `ForGuest`), `Camp/GameCalendar.cs` (`DuelsToday` on the interface, only if Stage 2 hasn't added it) |
| **B4** data and lines | general-purpose (Sonnet) | new `personalities/bryony.profile`; `campaign/guests.txt`, `campaign/calendar.txt` (one event), `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt`, `campaign/road.txt` (two backs, a tint), `campaign/spreads.txt` (`the-shoebox`) |
| **C4** harness | general-purpose (Opus) | `Harness/SecretsTest.cs` (steps 18-19), `Harness/Arbitrage.Secrets.cs` (X4, X10), `Harness/CalendarTest.cs` (the `guest:` target in step 2's fixtures) |
| **D4** Unity | Unity Architect (Opus) | `UI/DuelController.Guests.cs` (listing, Monday gate), `UI/CampaignScenes.cs` and `UI/CampaignScreen.cs` and `UI/CampaignScreen.Ladder.cs` and `UI/BracketScreen.cs` (Scout clicks call `NoteScouted`), `UI/ShopScreen.cs` (`NotePickBought` after a Pick buy), `UI/CampaignScreen.RoadLog.cs` (`NoteRoadBoon` after `TakeBoon`), `UI/CampaignState.Secrets.cs`, `UI/DuelController.SecretsCheck.cs` (S4 rows) |

```csharp
// Guests.cs
public sealed class Guest { /* existing */ public bool Hidden, RateRematch; }
public static IReadOnlyList<Guest> Listed(GuestList guests, Circuits circuits, Profile profile);
// CalendarEvents.cs
public static string? ForGuest(Guest guest, CalendarSchedule schedule);   // "guest:<id>" when a guest: event names them, else null
```

### 9.6 S5 parts (after calendar Stage 2)

| Part | Agent (model) | Owns |
|---|---|---|
| **A5** engine | general-purpose (Opus) | `Camp/Accomplishments.cs` (`tpack`, `bigevent`, `week.windays` read for duel entries if Stage 2 reads them only for day/week entries, follow-ons), `Camp/Profile.cs` (`TagCup.Hidden`, parse, `IsTagCupOpen`, `ListedTagCups`; `RecordTag` unchanged), `Camp/RecipeBook.cs`, `Camp/CardUnlocks.cs` (`MeetCircuit` skips hidden cups), `Camp/Story.cs` (no `open:` for a hidden cup) |
| **B5** data and lines | general-purpose (Sonnet) | `campaign/circuits.txt` (the cup), `campaign/calendar.txt` (one event), `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt` |
| **C5** harness | general-purpose (Opus) | `Harness/SecretsTest.cs` (steps 20-21), `Harness/Arbitrage.Secrets.cs` (X5), `Harness/Arbitrage.Champions.cs` (C2's clear tokens 47 -> 48, its doc comment; nothing else). `ChampionsTest.cs` needs no edit: it pays every Tag Cup as an ordinary cup, which this one now is (rerun it) |
| **D5** Unity | Unity Architect (Opus) | `UI/CampaignScreen.cs` (Tag Cup list), `UI/CalendarChip.cs` (week ticks), `UI/ShopScreen.cs` (Tournament row note), `UI/DuelController.SecretsCheck.cs` (S5 rows) |

### 9.7 Files shared with the Scorebook and the calendar

| File | Scorebook | Calendar | Secrets stage |
|---|---|---|---|
| `Camp/Accomplishments.cs` | built it | Stage 2 (A2) | every stage |
| `Camp/DuelStats.cs`, `CareerStats.cs` | built them | Stage 2 (`extra`, buckets) | S1, S2 |
| `Camp/GameCalendar.cs` | built `IGameCalendar` | Stage 1, 2 | S4 (only if `DuelsToday` is missing) |
| `Camp/Profile.cs` | `Career` | `Calendar` | S1 (`Secrets`), S5 (Tag Cup) |
| `Camp/ShopVoice.cs` | - | Stage 1 (`day:`, `dayturn`) | S1, S2 |
| `Camp/Guests.cs` | `WinDp` | Stage 1 (`cup:`) | S4 |
| `campaign/accomplishments.txt`, `Harness/CareerTest.cs` | built them | Stage 2 (15 entries; counts) | every stage; S1 step 1 |
| `campaign/story.txt`, `shop.txt`, `Harness/CampaignTest.cs` | scenes; `TriggerOk` | Stage 1 | every stage |
| `UI/CampaignState.Career.cs`, `DuelController.Career.cs`, `ScorebookScreen.*.cs`, `CampaignScenes.cs`, `CampaignScreen.cs` | built them (committed) | Stage 1, 2 | S1-S5 |
| `UI/ShopScreen.cs`, `CalendarChip.cs`, `Camp/CalendarSchedule.cs`, `CalendarEvents.cs`, `campaign/calendar.txt` | - | built them | S2, S4, S5 |

Each stage starts only when the last owner of a shared file has committed it.

### 9.8 Tests (each fails without its part)

**`--secrets-test [--break <step>,...] [--weekday <d>]`** (also a section of `--campaign-test`). `--break` feeds a step the
broken rule's expectation; the run must then fail on that line. Scratch saves in a temp folder, removed after.
`SecretsTest.Stages` holds the expected ids per stage; the test checks only built stages (a stage's ids present in the data).

| Step (`--break`) | Stage, part | Asserts |
|---|---|---|
| 1 `data` | S1 B | the file parses with 0 problems; the stage's ids, scopes, needs, pays and `find:` equal section 3 exactly; titles and posters of 3.7; every cross-file rule of 4.1; hint pools name real secrets; density (4.3); every scene of 10 exists with its trigger |
| 2 `grammar` | S1 A | fixtures each give one problem: unknown token, `code:x`, a name with a space, `event:` on a duel entry, an event entry not hidden, `find:` missing or on a listed entry, `keepsake:` without rarity, `dp:` on hidden, a career secret with two tiers |
| 3 `edges` | S1 A (grows) | for every built secret, a hand-built `DuelStats` + `DuelContext` (or a `Raise`) that meets it, and its near miss that fails: `lostrun` 0; 4 Normals; 1 attack; finisher another card; `exact` with 1 LP over; `endlp` 2; `lostrun` 4; one 501 hit; `gift-ines` unseen; 59 cards; a one-on-one win; 29 turns; 19,999 (and the S2-S5 near misses: 14 losses, a Library final, 1,001 LP, 9 attacks, 4 assists, a deck one card off, 19 shared, a 9 slab, Kuriboh unseen-gate, 9 choices, 9 wins then an edit, 24 Kit duels, cycle 0, the bell before finale, two lessons twice, Tuesday, a box bought, deckage 9, two signatures, a second try, Ryo didn't finish, 19 turns, a Sunday Tournament card, six weekdays, three of four found) |
| 4 `once` | S1 A | found once; the second meeting adds `Times` and pays nothing; tokens once; across save, reload and New Game+; `Profile.New` finds again |
| 5 `losses` | S1 A | `TakeLossRunBefore` after each record path (circuit, tag, guest, Library cup, Every Era, ladder, alley table, bracket, `Ante.SettleAbandoned`) equals the run before; a concession adds to it; -1 after it's taken and for the Road |
| 6 `keepsake` | S1 A | `secret:last-line` valid; Sell desk, van, trade, ante, grade refuse with the secret texts; `SellPrice` 0; Mystical Elf stamped LOB Super Rare; counts for `CheckSets` |
| 7 `save` | S1 A | every `secret*` line round-trips; default writes nothing; an old save re-saves byte-identical; lesson passes from Seen read 1; a free-text deck name with spaces survives |
| 8 `listing` | S1 A | `Listed` hides unfound; `FoundSecrets` counts; a secret poster's Seen key written at grant, never before; `TitlesListed` hides secret titles until owned; the back-fill touches no hidden entry |
| 9 `triggers` | S1 A | `secretfirst` after `accomplish:<id>`; the variant trio plays exactly one scene in each order (through `Story`'s batch gates) |
| 10 `guard` | S1 C | source scan of `Secrets.cs` and the secret code in `Accomplishments.cs`: no `.Earn(`, no `.Spend(`, no `Dp` or `Exp` write, `Tokens +=` only in `Grant`, `GiveKeepsake` only through `Facts`; a probe file shows each form caught |
| 11 `decks` | S2 | `boxdeck` for each starter and structure main, and one card off; `starterdeck` with sold copies (89% fails); `decksigs` main and Extra; `mirror` multiset |
| 12 `counters` | S2 | `sinceconcede` (+1 natural loss, 0 at a concession, unchanged at `Left`); `assists`; `choosesecondwins`; deck runs (hash change, loss, other decks between) |
| 13 `cards` | S2 | scripted messages: Kuriboh's hand `Chaining` adds `Used`; Wave-Motion Cannon's effect damage sets the finisher; `usedorplayed` sums |
| 14 `souvenirs` | S2 | `secret` opens parse; unowned secret items absent from `Catalogue`; `Buy` refused; owned ones `Equip`; price 0 without `secret` a problem |
| 15 `gift` | S2 | Kit's gift in `Gifts` and `Unlocked`; pack price 2,500; a loaner of it pays half |
| 16 `dry` | S2 | 7.2 in full: anchor at first evaluation, 25 duels and 3 days, nudge then hint, best `find:` then id, three spells then stop, reset on a find |
| 17 `events` | S3 | `Raise("bell")` before and after `finale`; lesson passes to 2 raise `lessonagain` once; follow-ons |
| 18 `weekday` | S4 | `on:` with `--weekday`; the duel's day, not the next; `day.duels`; `firsttry`; `scouted` today only; `deckage` with a fixture shop year |
| 19 `guest` | S4 | hidden until found; `Meets("secret:early-delivery")`; `rate: rematch` pays 6.2; `StartBlocked("guest:bryony")` refuses on Tuesday-Sunday before **and** after her first win and in a New Game+ cycle, null on Monday; a won rematch is still gated (the exception); other guests and Tag Cup rematches stay ungated; a `guest:` event spends 1 a duel and never holds |
| 20 `week` | S5 | `week.windays>=7`, `bigevent`, `tpack` with fixtures |
| 21 `tagcup` | S5 | the cup hidden, unopened and uncounted until found; `RecordTag` pays 6.3's table (first win 1,100, prize 3,800 and a token at the clear, 375 in a champion lap) and `RecordTag` needs no new branch; `TagCupLayout` migration moves no key (fixture saves with and without a layout line); `MeetCircuit("ines")` unchanged; no new recipe row; no `open:` event |

**`--secrets-probe [--games N] [--seed S]`** (S1 C, first, read only): seeded CPU duels with `stall-burn` (Wave-Motion
Cannon) and a scratch deck with three Kuriboh; prints how many duels ended on a Wave-Motion Cannon finish and how many Kuriboh
`Chaining`s from the hand were seen, with the finisher code the tally gave each. Settles P2 and P3.

**`-secretscheck <absolute folder>`** (D and E; scratch saves made with `Profile.New`, empty absolute `-mods`, `-mute`, fast
speed, screenshots in the folder; each row fails when its feature is broken):

1. (S1) A circuit loss then a win at the same match through the result hook with contexts: the seal in the tray, no badge for
   it; after Continue the Found card ("Found: Second Cup"), then `gus-second-cup`; the Back pages line "1 found"; the found
   row with Gus's note; IN A DUEL still "of 26"; wallet tooltip "· 1 found".
2. (S1) Exact Change met with Heavy Hitter: two cards, the secret's first and never merged; the poster in the Locker; a secret
   title absent from the Locker before One to Spare, present after.
3. (S1) Two secrets in one duel: one seal "×2", one card "Found 2". The same duel again: no seal, no card.
4. (S1) The Last Line through F12 Find: the keepsake card with the card view; the Sell desk refuses with "A keepsake from a
   friend: not for sale."
5. (S1) The Album: `office-hours` absent before `hollis-patience`; the sealed spine count unchanged; after, its spine shows.
6. (S1) F12 Secrets page: every built row; Find then Forget round trip; the found count follows.
7. (S2) A natural loss: Plays It Out's tier on the loss tray; the concede dialog's small print before, none after.
8. (S2) Locker Backs tab: hidden with nothing owned; after Still Starts, Machine Oil wears and the next duel's own backs use it.
9. (S3) The alley before `finale`: no bell; after: hover, click rings (once a second), finds once, the outside card over the
   alley; focus order reaches it.
10. (S4, `-weekday mon`) a Pick buy before a duel: Early Delivery, Bryony listed; on Monday she duels and her win pays 150;
    then on Friday (`-weekday fri`) her rematch row reads "Mondays · in 3 days" and its Start refuses; back on Monday the
    rematch starts and spends 1.
11. (S5) Old Timers' Night absent before, present after the follow-on; "Sundays" on other days; a first win pays 1,100 and the clear 3,800 and a token; its matches seat the six decks
    of 4.6.
12. Layout at 1280x720, 1600x900, 1920x1080, 2560x1440 for 8.8's list: `DebugOverflow` empty, nothing below the floor.

Existing checks rerun after each stage: `-careercheck`, `-scorebookcheck`, `-campaigncheck`, `-rewardscheck`,
`-albumcheck`, `-layoutcheck`, `-tagcheck`, `-roadcheck` (S2, S4), `-alleycheck` (S3), `-shopcheck` and `-pickcheck` (S2, S4,
S5), `-calendarcheck` (S4, S5), `-championscheck` (S5).

## 10. Lines

All original, all-ages, in the cast's voices. Part B drafts, the owner reviews. Story lines under about 105 characters,
footers at most 110 (`ShopVoice.FooterMax`). Card names in story text name cards the game loads; the card itself shows only
through the card view (the Found card).

| Stage | What | How many | Who | When |
|---|---|---|---|---|
| S1 | scenes | 11 scenes, about 36 lines | Gus, Vera, Hollis, Ines, Wren | `accomplish:<id>`, `secretfirst` |
| S1 | `first-loss` new last line | 1 | Gus | the save's first loss |
| S1 | footer hints | 6 | Gus, Hollis | 3.2 |
| S1 | `text:` lines, titles, posters, notes | 14 + 4 + 4 (title, tagline) + 14 | none / Gus's notes | 3.2, 3.7 |
| S1 | UI strings | about 14 (seal tooltip, Found card, outside card, Back pages, rows, chip echo, Records note) | none, "Gus:" | 8 |
| S1 | spread `office-hours` | note, done | Hollis | 3.7 |
| S2 | scenes | 7 scenes, about 18 lines | Ryo, Kit, Mika, Odile, Penny, Baz | `accomplish:<id>` |
| S2 | hint lines | 5 footers or stream lines, 1 `ngplus-beginner-clear` line, 4 UI strings, 2 dry nudges | Gus, Kit, Mika, Ryo, Odile | 3.3, 7.2, 8.6 |
| S2 | `text:`, titles, posters, notes, backs | 13 + 4 + 4 + 13 + 2 names | | 3.3, 3.7 |
| S3 | scenes | 2 scenes, about 5 lines | Gus, Baz, Vera | |
| S3 | hint | 1 footer | Gus | |
| S4 | scenes | 4 scenes, about 12 lines | Bryony, Gus, Ryo | |
| S4 | Bryony's profile lines | 9 | Bryony | 4.10 |
| S4 | hints | 5 footers | Gus, Kit, Hollis | 3.5 |
| S4 | spread `the-shoebox` | note, done | Gus | 3.7 |
| S5 | scenes | 2 scenes, about 5 lines | Gus, Ines, Wren | `accomplish:old-timers`, `cupclear:Old Timers' Night` |
| S5 | hints | 2 footers, 1 UI string | Gus | 3.6, 8.6 |

### 10.1 Every hint line, exact

| Secret | Key / place | Line |
|---|---|---|
| 1 | story.txt `first-loss`, new last line | `old-gus: Go beat 'em back sometime. Second cup's on me.` |
| 3 | footer, `hint: plain-truth`, `band: Beginner+` | `old-gus: Ryo built a deck of nothing but plain monsters once. No effects, no tricks. Says it was honest.` |
| 9 | footer, `hint: exact-change`, `found: second-cup` | `old-gus: I've always liked a customer with exact change. Saves me opening the till.` |
| 10 | footer, `hint: one-to-spare`, `found: exact-change` | `old-gus: Ryo won one yesterday with a single Life Point left. He hasn't stopped talking since.` |
| 11 | footer, `hint: stubborn` | `old-gus: Fifth time's the charm, kid. Or the sixth. I've seen both.` |
| 12 | footer, `hint: thousand-cuts`, `after: gift-hollis`, `band: Beginner+` | `hollis: A great many small things outweigh one large one. Do write that down.` |
| 13 | footer, `hint: first-page`, `after: gift-ines` | `old-gus: Ines brings up 2005 every time she's in. Beat me yourself sometime, and I might tell it right.` |
| 14 | story.txt `gus-2005`, last line | `old-gus: Ines says I lost because I never count my deck. Bring her sixty cards and see what she says.` |
| 15 | story.txt `ines-2005`, last line | `ines: Next time Gus and I sit at one table, bring Wren. The three of us never finished that game.` |
| 24 | Scorebook Records note | `Gus: I've seen bigger. Once.` |
| 2 | Concede dialog | `Gus: Nobody takes a card for losing. Some folks play every one out anyway.` |
| 5 | footer, `hint: first-dragon`, `after: gift-rookie-ryo`, `band: Beginner+` | `old-gus: Ryo asks every week if his dragon's won a final yet.` |
| 19 | alley-voice `stream:brawl:quarter-final`, `hint: out-of-the-box` | `mika: Chat says nobody wins a bracket with a deck straight out of the box. Chat says a lot.` |
| 20 | footer, `hint: mirror`, `after: tag-night` | `kit: Ever borrowed someone's own deck to play them? It's like duelling a mirror. Weird. Fun.` |
| 21 | Grading Desk status | `Odile: A ten that only sits in the binder never sees a table.` |
| 23 | footer, `hint: after-you`, `band: Novice+` | `old-gus: Some folks win the toss and go second anyway. Polite, or sneaky. Hard to tell.` |
| 25 | deck editor Save tooltip | `Gus: Some decks don't need fixing.` |
| 27 | story.txt `ngplus-beginner-clear`, new last line | `rookie-ryo: Bet you couldn't beat me now with the deck you first walked in with. Go on. I dare you.` |
| dry | `dry:nudge`, `after: tag-night` | `kit: Gus writes in the back of that book when somebody does something odd. Hasn't written in a while.` |
| dry | `dry:nudge`, `before: tag-night` | `old-gus: Haven't written anything in the back of the book for a while, kid. Not a complaint.` |
| 28 | footer, `hint: ring-the-bell`, `after: finale` | `old-gus: That bell's out back now. Ring it sometime. It misses the work.` |
| 30 | footer, `hint: early-delivery`, `day: mon` | `old-gus: Monday's driver buys the first Pick before anyone's played a duel. Somebody should beat her to it.` |
| 31 | story.txt `bryony-arrives`, last line | `bryony: Beat me and I'll leave you something from the bottom of the crate.` |
| 32 | bryony.profile `lose:` | `Send me a postcard from the road sometime. I'll be the one delivering it.` |
| 33 | footer, `hint: throwback`, `day: tue` | `old-gus: Bring me a deck with nothing newer than ten years, some Tuesday, and I'll tell you a story.` |
| 34 | footer, `hint: trade-night`, `day: wed`, `after: tag-night` | `kit: Best decks on Trade Night are half somebody else's. Three rivals' gifts in one deck? That's a binder.` |
| 35 | footer, `hint: homework`, `day: thu` | `hollis: Scouting Night. Read the report, then win at the first attempt. That is the whole assignment.` |
| 36 | footer, `hint: ryos-night`, `day: fri`, `after: tag-night` | `old-gus: Ryo wants to partner you some Friday. He wants the last hit. Don't tell him I said.` |
| 37 | Tournament Pack row | `Gus: Folks open these at the counter and play 'em the same night. Win with one, I'll remember it.` |
| 39 | footer, `hint: all-week`, `day: sun` | `old-gus: Win every day this week and I'll put a star on the calendar.` |
| 40 | footer, `hint: old-timers`, `found: first-page`, `found: four-hours` | `old-gus: Wren and Ines were both in today. Hear the rest of our old stories and I'll get the whole crowd in.` |

Existing lines that are primary hints (unchanged): 4 (old-gus intro), 7 (`gift-vera`), 8 (`gift-hollis`), 6 (`gift-tink`),
16 (`advanced`), 17 (`gift-brask`), 18 (kit strike), 22 (`penny-lost`), 23 (sasha intro, `ladder-visit-sasha`), 26 (Kit's
binder footer), 28 (`finale`), 29 (`gus-lessons`), 38 (calendar Sunday tooltip).

### 10.2 Scene samples (voice only; B writes the rest)

**S1**
- `gus-back-pages` (secretfirst): Gus: "Funny. That one's going in the back of the book." / "Front's for the numbers. Back's for
  the things nobody asked you to do." / "Don't go hunting for them, kid. They turn up."
- `gus-second-cup`: -: Gus pours a second cup and slides it across without a word. / Gus: "Told you. Second cup's on me." /
  -: He turns the scorebook over and opens it from the back. Gus: "Front's for the numbers. Back's for the things nobody
  asked you to do."
- `gus-second-cup-again`: Gus: "Second cup, as promised. And another line for the back pages."
- `gus-patience`: Gus: "Never saw anyone beat me without swinging once. ...Wren did. Took her four hours." / "You did it in an
  evening. I'm writing it down before I change my mind."
- `vera-keychain`: Vera: "With my own card. Show-off." / "...Keep it. The card, not the keychain."
- `hollis-patience`: Hollis: "Every turn you left it alone, it grew. I did mention that." / "Office hours are on Thursdays. I've
  set aside a page in your album for your notes."
- `vera-stubborn`: Vera: "Five losses and you came back for a sixth." / "You don't quit. Annoying. Good."
- `gus-2005`: -: Gus turns the sign to CLOSED and leans on the counter. / Gus: "Shop's first real final. Wren and me. Four
  hours, front door locked at closing, still going." / Gus: "Ines came to play and stayed to keep score, in a school
  exercise book." / Gus: "I drew my last card in the fourth hour. Couldn't draw the next turn. That's all of it."
- `ines-2005`: Ines: "Sixty cards. You counted them. He never has." / -: She takes a worn exercise book from her coat and
  opens it to the first page. / Ines: "Fourth hour, last line, in pencil. 'Gus draws. Gus cannot draw.'"
- `ines-last-line`: Ines: "The last card he drew that night. I kept it." / Ines: "He can have it back when he asks. He
  won't." / Gus: "...I knew it was in that coat."
- `wren-four-hours`: Wren: "Thirty turns. You've the patience of a shepherd." / Gus: "Don't encourage her." / Wren: "The tea's
  still warm. It always is, by the window."

**S2**
- `ryos-dragon`: Ryo: "My dragon won a final?! Page one. In pen!" / Ryo: "I said it should be in a deck that wins. I SAID."
- `kit-corkboard`: Kit: "Five times you set it up and let your partner finish. That's corkboard material." / -: Kit pins a
  photo of you to the corkboard, a little crooked.
- `mika-box`: Mika: "Chat is losing it. I'm losing it." / Mika: "A deck straight out of the box, in a bracket. Somebody clip
  that."
- `odile-gem`: Odile: "A ten, on a table, in a real duel. Nobody ever dares." / Odile: "Don't scratch it. ...Fine. A little."
- `penny-top`: Penny: "It came up for you. It always liked the top." / Baz: "The Common's still lucky! Mark it on the
  board!"
- `kit-binder`: Kit: "Twenty-five Fridays. You've seen the bottom of the binder now." / Kit: "Here's my deck list, every card.
  Borrow it any time. Bring it back."
- `ryo-rookie-again`: Ryo: "The deck you walked in with? Against THIS?" / Ryo: "Okay. New notebook. Page one: you. Again. Still."

**S3**
- `gus-bell`: -: The bell rings across the alley. Upstairs, a cup is set down. / Gus: "Haven't heard that since it came off the
  door. Sounds the same." / Baz: "Still mine, Gus. ...Mostly."
- `vera-twice`: Vera: "Twice. On purpose. Now you get it." / Gus: "She's never told anyone else that, kid."

**S4**
- `bryony-arrives`: -: A horn sounds twice out front. A tall woman in a rain-faded green jacket shoulders in with a crate. /
  Bryony: "Somebody beat me to the first Pick. That's never happened." / Bryony: "Bryony. I drive the Monday run. Sign here,
  and here. Then we duel."
- `bryony-signed`: Bryony: "Delivered. Fair and square." / -: She pulls a dinosaur card from the bottom of the crate, a
  corner dented. / Bryony: "Bottom of the crate. Best things always are."
- `gus-throwback`: Gus: "Nothing newer than ten years. That's my kind of deck." / Gus: "In '04 this shop was one folding
  table and a shoebox of packs. I kept the shoebox." / Gus: "There's a page for it in your album now."
- `ryos-night`: Ryo: "I got the last hit! On a Friday! You LET me!" / Gus: "He'll be unbearable till Monday."

**S5**
- `gus-old-timers`: Gus: "Wren, Ines, Hollis, Brask, Tink. Sunday, by the window." / Gus: "You've heard our stories. Now
  you get our decks. The real ones." / Ines: "Don't let the tea fool you, kid. We came to win."
- `old-timers-clear` (cupclear:Old Timers' Night): Wren: "Four hours would have been nicer. This will do." / Gus: "Same time
  next Sunday. Bring something better."

## 11. Traps

1. **Read the run before the record.** A win removes the match's `LossStreaks` entry inside the record method. Only
   `Profile.TakeLossRunBefore()`, set inside `NoteResult`, sees it. Never read `LossesInARow` after a record.
2. **The run is consumed.** Take it once per settle; a path with no `NoteResult` (the Road) must read -1, not a stale value.
3. **Event order:** `secretfirst` after the `accomplish:<id>` events, or both Second Cup variants misplay.
4. **Never badge or seal a repeat.** The committed `AfterDuel` adds a non-first `AccEarned` for every later meeting.
5. **Group counts must skip hidden entries,** or the Scorebook prints "of 40" and spoils the count.
6. **Poster Seen key** for every `poster:` reward, any scope; **title filter** in the Locker for hidden-only titles.
7. **Cards in data are codes,** never names (spaces split tokens).
8. **The Road guard** (`LedgerCheck`): `Road.cs` and `Souvenirs.cs` may gain parse and listing code only; the secret's
   souvenir grant lives in `Accomplishments.Grant`, not a Road file; no `AfterDuel(` in `Road*.cs`.
9. **Old Timers' Night goes last** in circuits.txt's Tag Cups, or every saved `tag<n>.<m>` key after it moves.
10. **Hidden cup side effects:** `ChampionsTest` (first-lap pay, prize keys, champion pay), `Arbitrage.Champions` PlayLap,
    `CardUnlocks.MeetCircuit` (Ines), `RecipeBook.All`, `Story.Events` `open:`, every "of N" (5.6).
11. **`guest:` events** spend 1 a duel and never hold the day; otherwise Monday losses to Bryony are free time. Their gate
    covers rematches (decision 5): `StartBlocked` must not use the calendar's "unwon only" test for `guest:` targets, and the
    gate never moves into `GuestList.Record`.
12. **`CareerTest` step 1** must be changed in S1 (and again by the calendar's Stage 2 if it lands later): count non-hidden.
13. **The concede dialog** shows its small print only in counted campaign duels (free play has no Plays It Out).
14. **Keepsake rarity:** pass the rarity in the data; `GiveKeepsake` stamps the earliest printing at that rarity, so Mystical
    Elf must be `super` to land on LOB.
15. **The bell is drawn after the backdrop** and before the rows, inside the scrolling list, or it floats over the rows or
    stays behind the brick.
16. **`day:` is the calendar's pool gate;** don't add a second `on:` pool key.
17. One Unity at a time; app checks muted, fast, one at a time, fresh absolute `-mods`; never write under the game's own
    save folders; the owner's save read or copied only. LF only; no `bin/`/`obj/` under `src/`; harness builds in
    `build/bin/<name>`; no card pictures anywhere (tests make flat-colour files; posters are ink only).
18. **Old Timers' Night's decks** are champion-grade: a hidden cup's decks must never reach `CardUnlocks`' character deck
    pools (early drops from Kozmo or Chaos), `RecipeBook.All` or `MeetCircuit`.

19. **Old Timers' Night is an ordinary Tag Cup in pay** (decision 13): no `rate:` key, no special case in `RecordTag`. Its
    only differences are `hidden:` and its place last. `Arbitrage.Champions` C2's 47 becomes 48; the Champion's Circuit
    spec's lap totals (47 clear tokens, 104 matches) are out of date once it ships.
## 12. How to verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/secrets
dotnet build/bin/secrets/Ygo.Harness.dll --secrets-probe --games 40 --seed 1      # first: P2, P3
dotnet build/bin/secrets/Ygo.Harness.dll --secrets-test
dotnet build/bin/secrets/Ygo.Harness.dll --secrets-test --break edges            # must FAIL on step 3's line (each name in turn)
dotnet build/bin/secrets/Ygo.Harness.dll --secrets-test --weekday mon            # S4 and later
dotnet build/bin/secrets/Ygo.Harness.dll --arbitrage --only Secrets
dotnet build/bin/secrets/Ygo.Harness.dll --arbitrage --only Career
dotnet build/bin/secrets/Ygo.Harness.dll --arbitrage --only Champions             # S5: C1, C3 unchanged; C2 48 tokens, +1,125 a lap
dotnet build/bin/secrets/Ygo.Harness.dll --arbitrage
dotnet build/bin/secrets/Ygo.Harness.dll --career-test
dotnet build/bin/secrets/Ygo.Harness.dll --campaign-test
dotnet build/bin/secrets/Ygo.Harness.dll --calendar-test                          # S4, S5
dotnet build/bin/secrets/Ygo.Harness.dll --champions-test                         # S5
dotnet build/bin/secrets/Ygo.Harness.dll --road-test                              # S2, S4 (road.txt)
dotnet build/bin/secrets/Ygo.Harness.dll --road-check
dotnet build/bin/secrets/Ygo.Harness.dll --album-test                             # S1, S4 (spreads)
dotnet build/bin/secrets/Ygo.Harness.dll --deckbuilding-test
dotnet build/bin/secrets/Ygo.Harness.dll --texts-check
```

App: a fresh build into `build/qa-secrets` after the last source change; `-secretscheck <absolute folder>` with `-mute`,
fast speed and an empty absolute `-mods`; the reruns of 9.8; a load of a **copy** of the owner's save (expected: nothing
found, no DP change, `secretdry` written on the first shop visit; the original compared byte for byte).

## 13. Estimate

| Stage | Part | Model | Agent-hours |
|---|---|---|---|
| S1 | A engine | Opus | 8-10 |
| | B data and lines | Sonnet | 3-4 (+ the owner's read of about 80 strings) |
| | C harness (probe, steps 1-10, X1-X3, X6) | Opus | 6-8 |
| | D Unity results and wiring | Opus | 6-8 |
| | E Unity Scorebook and F12 | Opus | 4-5 |
| | review / fix / evidence | Opus | 3 / 3 / 3 |
| | docs | Sonnet | 1 |
| | **S1 total** | | **about 37-45** |
| S2 | A2 / B2 / C2 / D2 | Opus / Sonnet / Opus / Opus | 8-10 / 2-3 / 5-6 / 8-10 |
| | review / fix / evidence / docs | Opus, Sonnet | 3 / 3 / 3 / 1 |
| | **S2 total** | | **about 33-39** |
| S3 | A3 / B3 / C3 / D3 | Opus / Sonnet / Opus / Opus | 2-3 / 1 / 2 / 4-5 |
| | review / fix / evidence / docs | | 2 / 1-2 / 2 / 0.5 |
| | **S3 total** | | **about 15-18** |
| S4 | A4 / B4 / C4 / D4 | Opus / Sonnet / Opus / Opus | 5-7 / 3-4 / 4-5 / 5-6 (the always-on gate changes words, not size) |
| | review / fix / evidence / docs | | 2 / 2 / 3 / 1 |
| | **S4 total** | | **about 25-30** |
| S5 | A5 / B5 / C5 / D5 | Opus / Sonnet / Opus / Opus | 4-5 / 1-2 / 4-5 + 1-2 (the wall study run and its report) / 2-3 |
| | review / fix / evidence / docs | | 2 / 2 / 2 / 0.5 |
| | **S5 total** | | **about 18-23** (the wall study itself runs for hours in the background from a harness copy) |
| **All** | | | **about 128-155 agent-hours** |

The owner's art (Bryony's portrait) is outside the estimate.

## 14. Owner decisions

Recommendation first; the build starts on the first option of each unless the owner says otherwise. The concept's twelve
(its section 10) are folded in: its 1 is 2 here, 2 and 10 are 3, 3 is 4, 4 is 5, 5 is 6, 6 is 7, 7 is 9, 8 and 9 are 12,
11 is 11, 12 is 10. Decisions 1, 4 (rarity) and 8 are new.

**Decided (owner, 2026-12-01):** the first option in decisions 1, 2, 4, 6, 7, 8, 9, 10, 11 and 12. Two differ:

- **Decision 3: stronger decks.** The hidden Tag Cup's old-timers bring strong existing decks, so the cup is a real
  challenge, not a gentle nostalgia cup. (The owner then chose normal Tag Cup pay for it: decision 13, below.)
- **Decision 5: Bryony is Mondays only, always.** Every duel against her, rematches included, waits for a Monday: a
  stated exception to the calendar's rule that rematches are never weekday-gated.

1. **Order.** The decided order: calendar Stage 1 and 2, then S1-S5 / pull S1-S3 ahead of the calendar (they need only the
   Scorebook; never alongside a calendar stage). Default: the decided order.
2. **Loss runs (1, 11).** Any loss counts, conceded included / natural losses only (a second streak store). Default: any loss.
3. **Content a secret opens (Bryony, Old Timers' Night).** Decided: stronger decks. The cup seats the six decks of 4.6
   (1613-1896, between the Expert and Master Tag Cups) at full CPU strength. Its pay is decision 13; Bryony keeps the
   rematch rate (150 from her first win).
4. **Keepsakes.** Count toward set completion, as Gus's and the Road's; Mystical Elf at Super Rare (its LOB first printing),
   Sabersaurus Common / exclude keepsakes from `CheckSets`, or give both at Common. Default: count; Super Rare and Common.
5. **Bryony's Monday gate.** Decided: every duel with her, rematches included, in every cycle, is Mondays only: the one
   exception to the calendar's ungated rematches (4.7). Each duel costs 1 time.
6. **Old saves.** Nothing granted on load / grant the state-based ones the save shows. Default: nothing.
7. **Kit's gift recipe (26).** Recipe Book "Gifts" with Master-band pricing and the loaner (about 5 agent-hours) / replace it with
   a scene and a card back. Default: the gift.
8. **Card backs and the tint.** Road souvenirs hidden until owned, worn from a new Locker "Backs" tab before the Road opens
   (about 4 agent-hours) / worn only at Mabel's stand (post-game) / replace the five looks with posters and titles. Default:
   the Locker tab.
9. **Where career and event secrets show.** In "Over a career" / a fifth group "Around the shop". Default: the first.
10. **The bell.** A new bell drawn in code, hanging beside Baz's chalkboard row in the alley (the concept's top-left has no room)
    / retarget Ring the Bell to something already on screen. Default: the new bell by the chalkboard.
11. **Spend gates (19, 21, 30).** Accept: each is one entry, grading or pack, none "spend N" / remove them. Default: accept.
12. **Content as written.** Plain-text data (reading the files spoils them, allowed) and the 2005 chain's canon (Gus, Wren,
    Ines, the exercise book, the last card drawn) / hide hidden entries or ask for a different backstory. Default: as written.


**Decided (owner, 2026-12-01): all of 1-12 above.**

**Decided (owner, 2026-12-01): decision 13, normal Tag Cup pay** (the second option): 1,100 a first win, a 3,800 prize and 1
Card Token at the first clear (7,100 DP and a token once per save), the champion rate (375) in later cycles. The owner's
reason: the cup is now hard, and income from playing is fine. Built as 6.3; the question is kept below for the record.

13. **Pay for the harder hidden cup.** Keep the rematch rate: 150 a win from the first, no prize, no token; a clear pays 450
    DP once and every lap the same (built default) / pay it as an ordinary Tag Cup after the Golden Age Championship: 1,100 a
    first win, a 3,800 prize and 1 Card Token at the first clear (7,100 DP and a token once per save), 375 a first win and a
    token per clear in each champion lap (1,125 a lap). The Scorebook's repeat bonus adds at most 75 a win either way.
    Recommendation given: the rematch rate. **Decided: normal Tag Cup pay.**
## 15. Not verified

Nothing was built or run for this page. Every fact in 2.2 is from reading the code and data at the commits named.

**Probes the build runs first:**

- **P1** Settled by reading the committed Unity code (2.3.1): scenes play only from `CareerEvents`, which drops
  `accomplish:<id>`; S1-D lets hidden entries' events through. No probe needed.
- **P8** Old Timers' Night's win rates (4.6): the expected 55-70% / 45-60% / 35-50% are a judgment; the wall study measures
  them in S5.
- **P2** Wave-Motion Cannon credited as the finisher in a real duel (`--secrets-probe`); only the code path was read.
- **P3** Kuriboh's hand effect arriving as your `Chaining` from `Location.Hand` with its code (`--secrets-probe`).
- **P4** A conceded first loss reaching `BeginCampaignResults` and playing `first-loss` (read, not run; `-secretscheck` row 1
  variant).
- **P5** Tournament Pack contents and dates in the loaded data (`--calendar-test --tournament`, the calendar's own probe).
- **P6** `--album-test` accepting `hidden: yes` and finding every slot of `office-hours` and `the-shoebox` obtainable at its
  opening year.
- **P7** `--road-test` and `--road-check` with five price-0 `secret` souvenirs (counts of backs and tints were not read).

**Not checked:**

- The bell's hit area at 1280x720 (27x32 px by arithmetic) and how a pad reaches the list gutter.
- The year a typical save reaches a shop year of 2012 (Throwback's first chance).
- How often a 20,000-damage hit or a 30-turn win over Wren happens for people (rated "few" by judgment).
- Whether `--wall-study --only` filters by a Tag Cup's name (its doc says "every circuit" for `--only ""`; the Tag Cups are
  played by `--wall-study`): if it doesn't, read the cup's rows from the full run.
- `AudioCheck` loudness targets for the three new sounds; audio is never heard (checks run muted).
- Windows, a real gamepad and window sizes above 2560x1440.
