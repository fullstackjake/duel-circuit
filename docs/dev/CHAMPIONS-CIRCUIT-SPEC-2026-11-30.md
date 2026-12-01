# The Champion's Circuit (JAK-31): New Game+ as a harder second lap, build spec, 2026-11-30

The build of B2 in [PRODUCTION-REVIEW-GAME-2026-11-20.md](PRODUCTION-REVIEW-GAME-2026-11-20.md) (findings 3 and 4, row
B2, owner decision 3: "Decided (owner, 2026-11-20): the Champion's Circuit, in a later spec",
[THE-CLIMB-SPEC-2026-11-20.md](THE-CLIMB-SPEC-2026-11-20.md) "Owner decisions"). This page is the design and the build
spec in one: what the player gets, the rules, the deck table, the economy, the save migration, the parts with their
files and signatures, the lines, the measuring, and the owner decisions with defaults so the build can start now.

Code read: `src/Ygo.Engine/Campaign/Profile.cs` (`Profile.NewGamePlus`, `Circuits.Parse`, `Migrate`, `Record`,
`RecordTag`, `WinDp`, `DuelDp`), `Guests.cs`, `RecipeBook.cs`, `CardUnlocks.cs`, `Leveling.cs`, `WallAdvice.cs`,
`Ladder.cs` (`Ladder.Opponent`), `src/Ygo.Harness/CircuitStudy.cs`, `DifficultyTest.cs`, the Unity callers in
`CampaignScreen.cs`, `CampaignState.cs`, `DuelController.cs`, `DuelController.Scouting.cs`. Line numbers below are from
the working tree of 2026-11-30 and will drift.

## 0. What the code says that the review didn't

1. **New Game+ is not gated on the Gauntlet.** The Menu's "New game" offers New Game+ on any save
   (`CampaignScreen.ShowNewGame`, no `AllCleared` check). A save can be in cycle 1 having cleared only the Beginner
   Circuit. So "cycle >= 1" can't be the switch for top-tier decks, and "cycle >= 1" doesn't prove every prize was paid.
   This spec uses a per-save **champion mark** (the Gauntlet cleared once in this save) to switch decks on, and
   **per-circuit prize keys** for pay (section 3).
2. **The Recipe Book relocks after New Game+.** `RecipeBook.IsUnlocked` (RecipeBook.cs:85) reads this cycle's
   `MatchWins` only. `NewGamePlus` clears them, so every recipe, every loaner (`CampaignState.LoanerDecks`), the
   editor's Recipe button and the Stuck? advice's "borrow a stronger deck" go dark until each match is won again. With
   the Champion's Circuit the original pairing (say Ribbit Ruiz with `frog-ftk`) is never played in a later cycle, so
   those recipes would never come back. This spec keeps recipe unlocks across cycles (part A, section 4).
3. **The review's "~222,000 DP a cycle"** left out the Tag Cups. Summed from `circuits.txt` and `WinDp`: circuit wins
   104,740 + Tag Cup wins 24,639 + first-win bonuses 20,800 (104 matches x 200) + circuit prizes 100,400 + Tag Cup
   prizes 26,800 = **277,379 DP**, plus about 17,000-21,000 DP of level-ups and 47 clear tokens. All of it pays again
   every cycle today.
4. **The guest oddity is wider than TODO.md says.** After New Game+, a "once" guest beaten before pays the current
   circuit's full win rate (up to 2,588 DP) with level-up DP, because `wonBefore` is false and `PrizeDue` is false, so
   the win is neither a first win nor a rematch (`Guests.Record`, Guests.cs:239). And every non-"once" guest pays its
   prize again each cycle (the `guests.txt` header says so).
5. **Skills are per character** (`personalities/*.profile`), not per band. Beginner characters are low (Ryo 0.3,
   Brask 0.4), Advanced 0.82, Expert 0.92, Master 1.0. Skill 1.0 in a champion lap needs a copy, as the Ladder does
   (`Ladder.Opponent`, Ladder.cs:354); the Unity duel seats `_roster[_pickCharacter[1]]` (DuelController.cs:1832).
6. **Several "stronger family" decks exist only in No Limits** (`nl-branded` 1,865, `nl-vanquish-soul` 1,763,
   `nl-snake-eye` 1,728; rated in `campaign/peak-ratings.txt`, which `DeckRatings.Load` reads after `deck-ratings.txt`).
   They are the peak builds of three out-of-towners (Imogen, Augie, Junia) at the No Limits table, which ships locked:
   the table and every build are `ready: no` ("Coming soon") in `campaign/alley-events.txt`. Owner decision 6 allows
   these three as family upgrades, behind a gate that leaks nothing (section 2.6).
7. **Elo predicts these matchups loosely.** Measured with `kashtira` as the champion's deck (section 8): `sacred-beast`
   (1,670), `blitzclique` (1,619) and `angelechy` (1,810) held it to 43%, the same as `tearlaments` (1,947); `eldlich`
   (1,764) and `fire-king-snake-eye` (1,654) gave 75%; `ishizu-tearlaments` (1,879) gave 25%. The table uses the measured
   rows where there are some and says which are ratings only.

## 1. What the player gets

**Today:** New Game+ resets the circuits. The same duelists bring the same decks at the same skill; every prize,
first-win bonus and clear token pays again (about 277,000 DP a lap). A champion's deck walks through it.

**After:** once you have cleared the Tier 0 Gauntlet, New Game+ starts **the Champion's Circuit**. Word got round the
shop that the champion is back at the first table, and every duelist rebuilt to beat you:

- Every circuit and Tag Cup match plays a **stronger deck**: one of 18 decks from the top quarter of the game's
  ratings, chosen per match (section 2), at **full strength** (skill 1.0). The lap climbs again: the Beginner band's
  champion decks are the softest (a champion's deck should win about 60-65%), the Gauntlet's the hardest (about 45%).
  Once you've beaten them at No Limits, three duelists bring the out-of-towners' peak builds of their own family.
- **Your Tag Cup partners rebuilt too:** a partner you've beaten brings their champion deck, at full strength. Kit
  stays Kit: your decks, a loaner, or Kit's own deck after the Borrowed Road.
- The **prizes are not paid again**: each circuit's and Tag Cup's prize pays once per save. A first win in the
  Champion's Circuit pays **150 DP plus a quarter of the match's first-lap win DP** (188 DP in the Beginner Circuit,
  797 DP in the Gauntlet). Clear tokens still pay every lap. A lap is worth about 70,000 DP with level-ups, against
  about 300,000 the first time.
- **Your Recipe Book stays open** across New Game+ (today it relocks).
- **Help for the harder lap:** the versus and the Scout button show the report of the deck you will actually face; the
  Stuck? advice after 3 losses names the strongest recipe you can borrow; the toss tip reads the champion lap's own
  measurement.

**How the game says so:**

- **Menu, New game confirm** (`CampaignScreen.NewGamePlusHelp`): on a save with the champion mark, New Game+'s help
  reads "The Champion's Circuit. The circuits start over, and every duelist brings one of the strongest decks in the
  game, at full strength. You keep every card, deck, DP, level and token. Prizes you've won don't pay again; first wins
  pay a champion's bonus." Without the mark, today's text plus one sentence: "Clear the Tier 0 Gauntlet first to make
  it the Champion's Circuit."
- **Campaign header:** the level chip already reads "Level N · NG+1" (CampaignScreen.cs:1167). In a champion lap it
  reads "Level N · Champion's Circuit 1" (the number is the cycle).
- **Circuit panel:** a gold caption under the circuit name, "Champion's Circuit: every duelist brings a stronger deck,
  at full strength." Each row's "Deck:" names the champion deck, its stars are that deck's, and the pay line reads
  "First win: +188 DP (champion's bonus)". The prize line reads "Prize: 600 DP (paid on your first lap)" in grey when it
  isn't due, the usual gold when it is.
- **Versus:** the subtitle reads "Champion's Circuit · Match 2 of 3" (or "Champion's Circuit · Circuit final · Match 3
  of 3"); their deck, showcase, stars and scouting are the champion deck's; their quote is the champion line (section 7).
- **Results:** "+188 DP (champion's first win)" and "Rookie Cup cleared again! +1 Card Token (prize paid on your first
  lap)".

## 2. The rules

### 2.1 When a lap is a champion lap

- `Circuits.IsChampionLap(profile)` is true when `profile.Cycle >= 1` and the save holds the champion mark
  (`Unlocks` contains `"champion"`).
- The mark is written the first time the last circuit (the Tier 0 Gauntlet) is cleared, in any cycle, by
  `Circuits.Record`; migration writes it for old saves (section 4).
- A save that started New Game+ before ever clearing the Gauntlet plays the old decks until it clears the Gauntlet; from
  then on its rematches, and its next cycles, use the champion decks.
- Cycles 2, 3 and later are the same Champion's Circuit (same decks, same pay). Nothing stronger exists to step up to;
  see owner decision 9.

### 2.2 Which matches change, and how a deck is chosen

- **Every circuit match and every Tag Cup seat** gets an `ngplus:` deck in `campaign/circuits.txt` (format in part B).
  The match keeps its character, position, key, final line slot and boss music. Only the deck and the skill change.
- **Skill:** the CPU plays a copy of the character at `Circuits.ChampionSkill` (1.0). The profile is untouched, so the
  Library, guests and the Ladder are unchanged.
- **The pick rule**, in order:
  1. A deck already in `decks/` and rated in `campaign/deck-ratings.txt`. No new deck lists, no alley decks
     (`decks/alley/`), no player starters (`mekk-knight-invoked`). No Limits decks (`decks/no-limits/`) only as the
     three gated family upgrades of section 2.6 (decision 6).
  2. Its measured (or, failing that, rated) win rate for a champion's deck sits in the band's target (2.3).
  3. The character's own family where one fits (named below: "family"). Otherwise a tier pick, with decks outside the
     character's theme allowed (owner, 2026-11-21, THE-CLIMB-SPEC "Full strength").
  4. No deck twice in one circuit; no deck twice in one tag match.
  5. A character whose own deck is already in its tier keeps it ("same": only the skill changes, where it was under 1.0).
- **Fallback in code:** a match without an `ngplus:` line plays its own deck at skill 1.0 (a mod's circuits keep
  working). `--campaign-test` fails if a shipped match lacks one.

### 2.3 Target and tiers

The reference "champion's deck" is a pair, as THE-CLIMB used two starters: **`kashtira`** (1,828; a Master League deck
every champion has unlocked) and **`tearlaments`** (1,947; the strongest deck). A row's figure is the mean of the two.
Target: **45-65%** for every row, falling band by band.

| Band (NG+) | Target (gate mean) | Tier used |
|---|---|---|
| Beginner, Novice | 58-65 | Early (`kashtira` measured 60+, or ratings only): `bystial-dragon-link` 68, `k9-vanquish-soul` 62, `tenpai-dragon`, `radiant-typhoon`; plus Mid, finals from Mid |
| Intermediate, Advanced | 52-60 | Mid (measured 50-56): `thunder-dragon` 56, `spright` 50, `mitsurugi` 50, `light-and-darkness` 50, `branded-despia` 56, `dark-magician-chaos-ritual` 56, `kashtira` (the mirror); plus `k9-vanquish-soul` |
| Expert | 48-55 | Mid, and Late (measured 43): `angelechy`, `sacred-beast`, `blitzclique`, `chaos-ritual`, `tearlaments`; plus `ryzeal` 56 |
| Master | 45-52 | Late, `ryzeal`, `kashtira`, `branded-despia`, `dark-magician-chaos-ritual` |
| Gauntlet | 45-50 | Late and `ryzeal`, with `ishizu-tearlaments` (25; the first lap's final, kept) |

Out of the champion decks: `eldlich`, `fire-king-snake-eye` and `elfnote`, which `kashtira` beat 75% (too easy for any
band). `ishizu-tearlaments` stays only as the Gauntlet's own final (see section 8 and decision 1). The Early and Mid rows
in the first two bands measured under 58 with `kashtira`; their gate mean with `tearlaments` (the stronger deck) is
expected higher, and the measuring step decides.

### 2.4 The deck table

Elo from `deck-ratings.txt` (300 rounds, 2026-11-08). "Meas." is `kashtira`'s measured win rate at that deck, 16 duels,
seed 1, about ±12 points (section 8); "-" is ratings only. "Same" = the character keeps their deck. (F) = circuit final.

**Beginner band**

| Key | Circuit, match | Character (skill) | Deck now (Elo) | `ngplus:` deck (Elo) | Meas. | Why |
|---|---|---|---|---|---|---|
| 0.0 | Beginner Circuit 1 | Ryo (0.3) | classic (1,276) | bystial-dragon-link (1,686) | 68 | Family: dragons (classic is his dragon starter); the lap's opener, its easiest row |
| 0.1 | Beginner Circuit 2 | Captain Brask (0.4) | warriors (1,418) | k9-vanquish-soul (1,673) | 62 | Tier pick |
| 0.2 | Beginner Circuit 3 (F) | Ryo (0.3) | warriors (1,418) | thunder-dragon (1,693) | 56 | Family: dragons |
| 1.0 | Rookie Cup 1 | Captain Brask (0.4) | gadgets (1,480) | tenpai-dragon (1,675) | - | Tier pick; the Wall-Breaker clears your backrow |
| 1.1 | Rookie Cup 2 | Old Gus (0.8) | classic (1,276) | thunder-dragon (1,693) | 56 | Family: dragons ("beat my dragons twice") |
| 1.2 | Rookie Cup 3 (F) | Tink (0.8) | gadgets (1,480) | spright (1,693) | 50 | Tier pick: small parts, Level 2 |
| 2.0 | Town Tournament 1 | Old Gus (0.8) | zombies (1,384) | bystial-dragon-link (1,686) | 68 | Tier pick |
| 2.1 | Town Tournament 2 | Tink (0.8) | stall-burn (1,367) | radiant-typhoon (1,674) | - | Tier pick |
| 2.2 | Town Tournament 3 (F) | Vera (0.85) | warriors (1,418) | mitsurugi (1,742) | 50 | Family: blades; the rival's final is the band's peak |
| 3.0 | Regional Qualifier 1 | Vera (0.85) | zombies (1,384) | tenpai-dragon (1,675) | - | Tier pick: all-out attack, her style |
| 3.1 | Regional Qualifier 2 | Tink (0.8) | gadgets (1,480) | thunder-dragon (1,693) | 56 | Tier pick |
| 3.2 | Regional Qualifier 3 (F) | Professor Hollis (0.95) | stall-burn (1,367) | light-and-darkness (1,768) | 50 | Tier pick: the band's last final |

**Novice band**

| Key | Circuit, match | Character (skill) | Deck now (Elo) | `ngplus:` deck (Elo) | Meas. | Why |
|---|---|---|---|---|---|---|
| 4.0 | Underdog Open 1 | Ribbit Ruiz (1.0) | frog-ftk (1,054) | spright (1,693) | 50 | Tier pick: loops |
| 4.1 | Underdog Open 2 | Isamu Tokiwa (1.0) | six-samurai (1,491) | mitsurugi (1,742) | 50 | Family: samurai blades |
| 4.2 | Underdog Open 3 | Sage Aurelio (1.0) | spellbook (1,180) | radiant-typhoon (1,674) | - | Tier pick |
| 4.3 | Underdog Open 4 (F) | Nerio Malebranche (1.0) | burning-abyss (1,297) | branded-despia (1,830) | 56 | Family: fiends |
| 5.0 | Trap Masters Cup 1 | Gage Ironhart (1.0) | machine-re-volt (1,435) | thunder-dragon (1,693) | 56 | Tier pick |
| 5.1 | Trap Masters Cup 2 | Emperor Ostrand (1.0) | stall-burn (1,367) | k9-vanquish-soul (1,673) | 62 | Tier pick |
| 5.2 | Trap Masters Cup 3 | Jiro Kanemaki (1.0) | zoodiac (1,289) | tenpai-dragon (1,675) | - | Tier pick |
| 5.3 | Trap Masters Cup 4 (F) | Ione Wraith (1.0) | altergeist (1,237) | light-and-darkness (1,768) | 50 | Tier pick |
| 6.0 | Small Engines 1 | Juniper Pell (1.0) | dragunity-legion (1,433) | bystial-dragon-link (1,686) | 68 | Family: dragons |
| 6.1 | Small Engines 2 | Huginn (1.0) | runick-spright (1,206) | spright (1,693) | 50 | Family: Spright |
| 6.2 | Small Engines 3 | Pip Halloran (1.0) | purrely (1,179) | radiant-typhoon (1,674) | - | Tier pick |
| 6.3 | Small Engines 4 (F) | Chef Praline (1.0) | yummy (1,198) | dark-magician-chaos-ritual (1,839) | 56 | Tier pick: the band's last final |

**Intermediate band**

| Key | Circuit, match | Character (skill) | Deck now (Elo) | `ngplus:` deck (Elo) | Meas. | Why |
|---|---|---|---|---|---|---|
| 7.0 | Synchro Dawn 1 | Damon Vey (1.0) | teledad (1,465) | k9-vanquish-soul (1,673) | 62 | Tier pick |
| 7.1 | Synchro Dawn 2 | Kestrel (1.0) | blackwing (1,430) | thunder-dragon (1,693) | 56 | Tier pick |
| 7.2 | Synchro Dawn 3 | Solenne (1.0) | lightsworn (1,368) | light-and-darkness (1,768) | 50 | Family: Light |
| 7.3 | Synchro Dawn 4 (F) | Ash Hollow (1.0) | infernity (1,351) | branded-despia (1,830) | 56 | Family: Dark fiends |
| 8.0 | Xyz and Link 1 | Bunny Rex (1.0) | dino-rabbit (1,438) | k9-vanquish-soul (1,673) | 62 | Tier pick (Bystial, 68, is kept for the first two bands) |
| 8.1 | Xyz and Link 2 | Hornet Vale (1.0) | inzektor (1,416) | spright (1,693) | 50 | Tier pick |
| 8.2 | Xyz and Link 3 | Unit QL-1 (1.0) | qliphort (1,225) | tenpai-dragon (1,675) | - | Tier pick |
| 8.3 | Xyz and Link 4 (F) | Coach Gouki (1.0) | gouki (1,259) | mitsurugi (1,742) | 50 | Tier pick: a fighter |
| 9.0 | Link Age 1 | Ozzie Quintero (1.0) | pendulum-magician (1,371) | dark-magician-chaos-ritual (1,839) | 56 | Family: magicians |
| 9.1 | Link Age 2 | Ace Raye (1.0) | machine-re-volt (1,435) | thunder-dragon (1,693) | 56 | Tier pick |
| 9.2 | Link Age 3 | Gazelle Firemane (1.0) | salamangreat (1,376) | spright (1,693) | 50 | Tier pick (her Fire family, Fire King Snake-Eye, measured 75: too easy) |
| 9.3 | Link Age 4 (F) | White Rabbit Maliss (1.0) | maliss (1,392) | branded-despia (1,830) | 56 | Tier pick: the band's last final |

**Advanced band**

| Key | Circuit, match | Character (skill) | Deck now (Elo) | `ngplus:` deck (Elo) | Meas. | Why |
|---|---|---|---|---|---|---|
| 10.0 | Golden Age 1 | Baron Corvus (0.82) | chaos-yata (1,414) | dark-magician-chaos-ritual (1,839) | 56 | Family: Chaos rituals |
| 10.1 | Golden Age 2 | Shepherd Wren (0.82) | goat-control (1,401) | light-and-darkness (1,768) | 50 | Tier pick |
| 10.2 | Golden Age 3 | Fern Vasquez (0.82) | plant-synchro (1,418) | tenpai-dragon (1,675) | - | Family: Synchro |
| 10.3 | Golden Age 4 (F) | Ignatia Blaze (0.82) | dragon-ruler (1,522) | branded-despia (1,830) | 56 | Tier pick (her dragons' family, Bystial, is Early tier) |
| 11.0 | Control Kings 1 | Trapmaster Hattie (0.82) | hat (1,478) | mitsurugi (1,742) | 50 | Tier pick |
| 11.1 | Control Kings 2 | Sir Tobin Ashgrove (0.82) | satellarknight (1,386) | light-and-darkness (1,768) | 50 | Family: Light |
| 11.2 | Control Kings 3 | Hangar Chief Bea (0.82) | abc (1,585) | dark-magician-chaos-ritual (1,839) | 56 | Tier pick |
| 11.3 | Control Kings 4 (F) | King Barrund (0.82) | true-draco (1,435) | kashtira (1,828) | mirror | Tier pick: floodgate control |
| 12.0 | Hybrid Engines 1 | Harpist Celandine (0.82) | orcust (1,472) | dark-magician-chaos-ritual (1,839) | 56 | Tier pick |
| 12.1 | Hybrid Engines 2 | Sorrel Kade (0.82) | tri-brigade (1,480) | k9-vanquish-soul (1,673) | 62 | Tier pick |
| 12.2 | Hybrid Engines 3 | Sister Annick (0.82) | exosister (1,531) | thunder-dragon (1,693) | 56 | Tier pick |
| 12.3 | Hybrid Engines 4 (F) | Abomination Rex (0.82) | unchained (1,598) | branded-despia (1,830) | 56 | Family: fiends |

**Expert band**

| Key | Circuit, match | Character (skill) | Deck now (Elo) | `ngplus:` deck (Elo) | Meas. | Why |
|---|---|---|---|---|---|---|
| 13.0 | Shadows and Storms 1 | Tock (0.92) | wind-up (1,526) | mitsurugi (1,742) | 50 | Tier pick |
| 13.1 | Shadows and Storms 2 | Puppetmistress Nadia (0.92) | shaddoll (1,592) | kashtira (1,828) | mirror | Tier pick |
| 13.2 | Shadows and Storms 3 | Captain Mae Tolliver (0.92) | kozmo (1,613) | angelechy (1,810) | 43 | Tier pick |
| 13.3 | Shadows and Storms 4 (F) | Dottie Larkin (0.92) | danger-dark-world (1,618) | sacred-beast (1,670) | 43 | Tier pick (her fiend family, Branded, is Mid) |
| 14.0 | Rituals and Fire 1 | Professor Mica (0.92) | adamancipator (1,526) | light-and-darkness (1,768) | 50 | Tier pick |
| 14.1 | Rituals and Fire 2 | Commander Alma Sotelo (0.92) | drytron (1,566) | dark-magician-chaos-ritual (1,839) | 56 | Family: rituals |
| 14.2 | Rituals and Fire 3 | Mara Venn (0.92) | yubel (1,653) | branded-despia (1,830) | 56 | Family: fiends |
| 14.3 | Rituals and Fire 4 (F) | Kenta Mizorogi (0.92) | tenpai-dragon (1,675) | ryzeal (1,867) | 56 | No stronger Tenpai list outside No Limits: tier pick, another rush deck |
| 15.0 | The New Wave 1 | Teodoro Brasa (0.92) | fire-king-snake-eye (1,654) | blitzclique (1,619) | 43 | No stronger Snake-Eye list outside No Limits; tier pick by measurement (lower Elo, harder matchup) |
| 15.1 | The New Wave 2 | Nico and Nina Castell (0.92) | ryzeal (1,867) | same: ryzeal | 56 | Already Late tier: skill 0.92 to 1.0 only |
| 15.2 | The New Wave 3 | Grandmaster Celeste (0.92) | angelechy (1,810) | same: angelechy | 43 | No stronger Angelechy list: skill only |
| 15.3 | The New Wave 4 (F) | Linden (0.92) | elfnote (1,557) | chaos-ritual (1,896) | 43 | Tier pick |
| 16.0 | Fall Format 1 | Maestra Vellum (0.92) | artmage (1,613) | dark-magician-chaos-ritual (1,839) | 56 | Family: spellcasters |
| 16.1 | Fall Format 2 | Ember Kovac (0.92) | dracotail (1,549) | sacred-beast (1,670) | 43 | Tier pick |
| 16.2 | Fall Format 3 | Captain Maris Deepwell (0.92) | mermail-atlantean (1,578) | tearlaments (1,947) | 43 | Family: Aqua |
| 16.3 | Fall Format 4 (F) | Lisette Morrow (0.92) | lunalight (1,563) | kashtira (1,828) | mirror | Tier pick |

**Master band and the Gauntlet**

| Key | Circuit, match | Character (skill) | Deck now (Elo) | `ngplus:` deck (Elo) | Meas. | Why |
|---|---|---|---|---|---|---|
| 17.0 | Link Wars 1 | Volta Kask (1.0) | thunder-dragon (1,693) | ryzeal (1,867) | 56 | No stronger Thunder Dragon list: tier pick |
| 17.1 | Link Wars 2 | Count Aurum (1.0) | eldlich (1,764) | kashtira (1,828) | mirror | Eldlich measured too easy (75): tier pick |
| 17.2 | Link Wars 3 | Torvin Hale (1.0) | bystial-dragon-link (1,686) | branded-despia (1,830) | 56 | Family: Bystial and Branded share their dragon |
| 17.3 | Link Wars 4 (F) | Zia Sparks (1.0) | spright (1,693) | tearlaments (1,947) | 43 | Tier pick |
| 18.0 | Graveyard Kings 1 | Coralie Fenn (1.0) | tearlaments (1,947) | same: tearlaments | 43 | The strongest deck: skill already 1.0, no change |
| 18.1 | Graveyard Kings 2 | Pilar Sendra (1.0) | kashtira (1,828) | same: kashtira | mirror | No stronger Kashtira list: no change |
| 18.2 | Graveyard Kings 3 | Nell Ardent (1.0) | snake-eye (1,612) | sacred-beast (1,670); gated: **nl-snake-eye** (1,728) | 43 / - | Family upgrade behind the No Limits gate (2.6); until then a tier pick |
| 18.3 | Graveyard Kings 4 (F) | Rafael Lezcano (1.0) | k9-vanquish-soul (1,673) | blitzclique (1,619); gated: **nl-vanquish-soul** (1,763) | 43 / - | Family upgrade behind the gate; until then a tier pick by measurement |
| 19.0 | Houston 2026 1 | Sumire Ishigaki (1.0) | mitsurugi (1,742) | chaos-ritual (1,896) | 43 | Tier pick: a swordsman's ritual |
| 19.1 | Houston 2026 2 | Archmage Halvard (1.0) | light-and-darkness (1,768) | dark-magician-chaos-ritual (1,839) | 56 | Family: spellcasters |
| 19.2 | Houston 2026 3 (F) | Corin Vasse (1.0) | branded-despia (1,830) | same: branded-despia; gated: **nl-branded** (1,865) | 56 / - | Family upgrade behind the gate; until then no change |
| 20.0 | October 2026 1 | Jolt (1.0) | blitzclique (1,619) | same: blitzclique | 43 | Already in the Late band by measurement: no change |
| 20.1 | October 2026 2 | Warden Hask (1.0) | sacred-beast (1,670) | same: sacred-beast | 43 | As above: no change |
| 20.2 | October 2026 3 | Mage Valdris (1.0) | dark-magician-chaos-ritual (1,839) | same | 56 | Its stronger family deck (`chaos-ritual`) is this circuit's final: no change |
| 20.3 | October 2026 4 (F) | Sir Lucan Graye (1.0) | chaos-ritual (1,896) | same: chaos-ritual | 43 | No change |
| 21.0 | Tier 0 Gauntlet 1 | Count Aurum (1.0) | eldlich (1,764) | ryzeal (1,867) | 56 | Tier pick |
| 21.1 | Tier 0 Gauntlet 2 | Rafael Lezcano (1.0) | k9-vanquish-soul (1,673) | chaos-ritual (1,896) | 43 | Tier pick |
| 21.2 | Tier 0 Gauntlet 3 | Coralie Fenn (1.0) | tearlaments (1,947) | same: tearlaments | 43 | No change |
| 21.3 | Tier 0 Gauntlet 4 (F) | Kelda Amin (1.0) | ishizu-tearlaments (1,879) | same: ishizu-tearlaments | 25 | The first lap's final, kept: decision 1 |

Eleven matches keep their deck (the Master and Gauntlet decks already at the top, plus Ryzeal and Angelechy in the New
Wave); two of them (15.1, 15.2) still change skill. Every other match plays a deck rated above its old one, except 15.0
and 18.3, picked by measurement (`blitzclique` rates under their old decks but held `kashtira` to 43%).

**Tag Cups** (key `tagC.M`; lead + partner; both play at 1.0. "Partner" here is the second opponent; your own partner's
deck is section 2.7)

| Key | Cup, match | Now | `ngplus:` (lead + partner) |
|---|---|---|---|
| tag0.0 | Card Shop Tag Night 1 | brask warriors + tink gadgets | k9-vanquish-soul + spright |
| tag0.1 | Card Shop Tag Night 2 | old-gus classic + rookie-ryo warriors | thunder-dragon + bystial-dragon-link |
| tag0.2 | Card Shop Tag Night 3 | vera warriors + hollis stall-burn | mitsurugi + light-and-darkness |
| tag1.0 | Novice Tag Cup 1 | frog-ftk + geargia | spright + thunder-dragon |
| tag1.1 | Novice Tag Cup 2 | six-samurai + spellbook | mitsurugi + radiant-typhoon |
| tag1.2 | Novice Tag Cup 3 | burning-abyss + altergeist | branded-despia + tenpai-dragon |
| tag2.0 | Intermediate Tag Cup 1 | blackwing + lightsworn | thunder-dragon + light-and-darkness |
| tag2.1 | Intermediate Tag Cup 2 | dino-rabbit + inzektor | bystial-dragon-link + spright |
| tag2.2 | Intermediate Tag Cup 3 | sky-striker + salamangreat | k9-vanquish-soul + tenpai-dragon |
| tag3.0 | Advanced Tag Cup 1 | goat-control + dragon-ruler | light-and-darkness + branded-despia |
| tag3.1 | Advanced Tag Cup 2 | hat + true-draco | kashtira + mitsurugi |
| tag3.2 | Advanced Tag Cup 3 | orcust + tri-brigade | dark-magician-chaos-ritual + k9-vanquish-soul |
| tag4.0 | Expert Tag Cup 1 | shaddoll + danger-dark-world | kashtira + branded-despia |
| tag4.1 | Expert Tag Cup 2 | drytron + tenpai-dragon | dark-magician-chaos-ritual + ryzeal |
| tag4.2 | Expert Tag Cup 3 | fire-king-snake-eye + angelechy | sacred-beast + angelechy (same) |
| tag5.0 | Fall Format Tag Cup 1 | power-patron + artmage | kashtira + dark-magician-chaos-ritual |
| tag5.1 | Fall Format Tag Cup 2 | magistus-fairy-tail + dracotail | angelechy + light-and-darkness |
| tag5.2 | Fall Format Tag Cup 3 | radiant-typhoon + lunalight | ryzeal + branded-despia |
| tag6.0 | Master Tag Cup 1 | eldlich + bystial-dragon-link | kashtira + branded-despia |
| tag6.1 | Master Tag Cup 2 | tearlaments + kashtira | tearlaments + kashtira (same) |
| tag6.2 | Master Tag Cup 3 | mitsurugi + branded-despia | chaos-ritual + branded-despia (Corin same; gated: nl-branded) |

Tag rows are ratings only. Your partner brings their champion deck at 1.0 too (section 2.7), so a tag duel is two
champion decks a side; the measuring (section 8) runs each row with Kit and a strong loaner and with the strongest
champion partner the save could have.

**The swap rule for the measuring step:** a row over 65 moves to a harder deck of the next tier, a row under 45 to an
easier one, family first, then the deck with the closest measured row. The architect records each swap in "As built".

### 2.5 What stays the same

The Library, the Format Library final, the Back Alley and No Limits, the Champion's Ladder, the Borrowed Road, the
Album, the guests' decks and unlocks, bounties, the bond gifts and trades (once per save, as today), the card drops
(cycle 0 only, `CardUnlocks.cs:538`), the house packs (they follow the circuits' own decks, as today), the shop's era
(New Game+ resets it, as today), the boss music, story triggers, and every circuit's order and keys. Kit's decks and
lines (KIT-DECK-SPEC-2026-11-30.md) are unchanged.

### 2.6 The No Limits upgrades (decision 6)

Three matches carry a second, gated deck: Nell (18.2) `nl-snake-eye`, Rafael (18.3, his own final) `nl-vanquish-soul`,
Corin (19.2, and his Master Tag Cup seat tag6.2) `nl-branded`. Rafael's Gauntlet match (21.1) keeps `chaos-ritual`:
`nl-vanquish-soul` rates under it, and the Gauntlet keeps the strongest decks. No other No Limits deck is used.

**The gate (one rule):** a match plays its No Limits deck only when the save has **beaten that build at the No Limits
table**: `profile.Headliners[<pilot>].Beaten > 0` for its pilot (`junia`, `augie`, `imogen`; `HeadlinerState`, written
by `BackAlley` when a build is beaten, Profile.cs:1044). Otherwise the match plays its ungated champion deck. The pilot is
named on the `ngplus:` line, so the rule reads no alley data.

**Why that leaks nothing, checked against each path:**

- **Card pool and the restored cards:** the deck is only ever shown (showcase, stars, scouting, the duel itself) to a
  save that has already played and beaten it at No Limits, so its restored and contraband cards, and the "restored"
  reveal, were already seen there. Today the table and the three builds ship `ready: no`, a build that isn't ready never
  sits, so nobody can meet the gate: until No Limits ships, these three rows play their ungated decks.
- **The "Coming soon" No Limits table:** untouched. A circuit result never writes alley state (`Headliners`,
  `UnlistedPages`, the `pilot:`/`pilotbeat:`/`restored` events): only `BackAlley`'s result does.
- **Recipes and loaners:** a recipe is the match's own pairing (`corin|branded-despia`), so beating `nl-branded` unlocks
  nothing new; no `nl-` deck becomes a loaner, a Recipe Book page or an editor recipe. (Same rule as every champion deck.)
- **Card unlocks:** gifts, bonds and bounties go by character (Corin's signature, once per save); card drops are cycle 0
  only. Nothing reads the deck. The Unlisted binder takes pages from the alley only.
- **Tag partners:** a partner's champion deck goes through the same gate (section 2.7), so Corin can partner you with
  `nl-branded` only after you beat Imogen's build.
- **Scouting:** no hand-written entry is needed; the generated report (playbook bosses, most-played monsters) only
  shows a deck already beaten.

### 2.7 Tag partners in a champion lap (decision 8)

`TagPartners.DeckChoices` and `Playing` change; nothing else about partners does (who can partner you, the bond
counts, the trades and gifts, Kit's rules). The same choices apply wherever a partner is picked (Tag Cups) and wherever
that pick is reused (guest tag duels).

- **Which partners:** everyone but Kit, the shop regular. Every other partner played at least one circuit or Tag Cup
  match, so each has a champion deck.
- **Their champion deck:** the deck of their **first** match in campaign order (circuits by index, then Tag Cups), as
  `Circuits.Opponent` would play it on this save, gate included: `Circuits.ChampionDeckOf(profile, character)`. Brask
  brings `k9-vanquish-soul` (0.1), Ryo `bystial-dragon-link` (0.0), Corin `branded-despia` (or `nl-branded` once the
  gate is met).
- **The choices, in a champion lap:** their champion deck first. At `DeckBond` (3) wins: also the champion decks of
  every match you've beaten them at this cycle, their own first deck, and every deck whose recipe is kept from an
  earlier cycle (`RecipeBook.KeptKey`, owner = them). Outside a champion lap: today's choices plus the kept decks.
  The kept decks fold in the earlier follow-up: today a partner's choices read only this cycle's wins (`HasWon`), so
  any New Game+ shrank them to their first deck.
- **How they play:** at `Circuits.ChampionSkill` (1.0) in a champion lap, as they do across the table. Outside it, as
  today (`SharpSkill` 0.95 at bond 5).
- **Kit:** no champion deck and no change: one of your other campaign decks, a loaner, or `kit-swordsoul` once Road
  Rank 10 is cleared (`HasOwnDeck`), else the Synchrons; Kit's skill and `Greeting` as today. In a champion lap the
  Stuck? tag advice still names Kit with a strong loaner first, then the strongest partners by their deck's rating, which
  are now their champion decks.
- **A picked deck** (`Profile.PartnerDecks`) still wins while it is a choice; when it no longer is (a first-lap pick
  below bond 3), the partner brings their champion deck.
- **Picker text** (`TagPartners.Bond`, shown on the Tag Cup screen, CampaignScreen.cs:1615), in a champion lap, for a
  partner who isn't Kit:
  - under bond 3: "beaten {n}x · champion's deck, full strength · {3-n} more win{s}: pick their deck{cards}"
  - bond 3-4: "beaten {n}x · champion's deck, full strength · bond: any deck you've beaten them with{cards}"
  - bond 5+: "beaten {n}x · champion's deck, full strength · bond: any deck you've beaten them with"
  where `{cards}` is today's trade/gift tail. Kit's line and every first-lap line are unchanged. The deck arrows list
  the choices above, each named by its deck title as today.

## 3. The economy

### 3.1 What pays in a later cycle

"First-lap rates" means today's pay. A circuit is **prize-due** while its prize key is absent (section 4): it has never
been cleared in this save. That, not the cycle number, decides the rate.

| Source | First lap (prize-due circuit) | Later cycles (circuit's prize paid) | Ledger kind |
|---|---|---|---|
| A first win at a match (this cycle) | `WinDp(c)` + 200 | **`ChampionWinDp(c)` = 150 + round(0.25 x `WinDp(c)`)**: 188 (Beginner Circuit) to 797 (Gauntlet) | `circuit` (Tag Cups `tag`) |
| A rematch (won this cycle) | 150, level-ups in tokens | 150, level-ups in tokens (unchanged) | `circuit` / `tag` |
| A loss / a draw | 50 / 100 | 50 / 100 (unchanged) | `circuit.loss` / `tag.loss` |
| Circuit prize | once, at the first clear in the save | **never again** | `circuit.prize` |
| Tag Cup prize | once, at the first clear | **never again** | `tag.prize` |
| Clear tokens (1; 3 late; 1 a Tag Cup) | every clear | every clear (kept, per B2) | none (tokens) |
| Level-ups | DP + tokens on first wins | DP + tokens on first wins (unchanged; the EXP curve bounds them) | `levelup` |
| Loaner deck | half the duel's DP | half the duel's DP | as above |
| Card drops | 2nd+ win against a duelist, cycle 0 only | none (unchanged) | none |
| Gifts, bond trades, bounties | once per save | once per save (unchanged) | none |
| Recipes | unlock on the first win | kept from earlier cycles; no new recipe from a champion deck (it isn't that duelist's pairing) | none |
| Guest prize (one on one or tag) | once per save (decision 3) | never again | `guest.prize` |
| Guest win, guest beaten in an earlier cycle | n/a | 150 and token level-ups (a rematch) | `guest` |

**Why a quarter.** `RepeatWinDp` (150) is the floor every repeat win in the game pays (Library, Ladder, rematches);
a champion-lap win is a first win against a much stronger deck, so it pays more than a farmed rematch and more the
later the band, as the first lap does. A quarter keeps a whole lap under a quarter of the first lap, small next to the 300,000+
DP champions hold (finding 3). `[PLACEHOLDER]` until the first champion save is read: if players report the lap feels
unpaid, raise the share, not the prizes.

**Totals per lap (computed from `circuits.txt`; level-ups for a save at about level 33-37 after its first lap, one loss
a match):**

| | First lap | Each champion lap |
|---|---|---|
| Circuit wins (83) | 104,740 + 16,600 bonus | 38,629 |
| Tag Cup wins (21) | 24,639 + 4,200 bonus | 9,306 |
| Prizes | 127,200 | 0 |
| Level-ups | about 17,000-21,000 | about 15,500-20,000 |
| Losses (one a match) | about 5,200 | about 5,200 |
| **DP** | **about 300,000** | **about 68,000-73,000** |
| Clear tokens | 47 | 47 |

### 3.2 Why nothing is DP-positive

- Every new DP is paid for a win (or a loss's 50), once per match per cycle, through `Profile.Earn` with the kinds above.
  No price is involved, so no buy-sell loop exists. Prizes, the biggest source, can't repeat at all.
- **The early-New-Game+ farm closes.** Today a save can clear the Beginner Circuit, start New Game+ and clear it again
  for 600 DP of prize plus three full first wins and their bonuses, forever. With prize keys, the second clear pays 0
  prize and three champion wins (564 DP), and those wins are against Early-tier decks at full strength (once the
  champion mark is on) or are the old decks' wins at the champion rate.
- **Tokens:** 47 clear tokens a lap, bounded by wins; the Card Trader's token-to-card-to-sell path is already covered by
  `--arbitrage` (a token card sells for less than a token costs).
- `--arbitrage` gains a New Game+ loop (part C) that asserts the prize keys and the per-lap ceiling.

### 3.3 The guest oddity: ruled

TODO.md: "After New Game+, a 'once' guest beaten before pays the full win rate without the prize." Ruling: **a guest
you beat in an earlier cycle pays the rematch rate (150 DP) and token-only level-ups**, one on one and in tag. It is a
rematch in every sense but the cycle's own `MatchWins`. All guest prizes pay once per save (decision 3), so `prize:
<DP> once` becomes the rule for every guest and the `once` word stays readable for old files. Guests never got
stronger decks, so nothing about them justifies the first-lap rate twice.

## 4. Save migration

All new state lives in `Profile.Unlocks` (saved as `unlock <key>` lines, `Profile.cs:1349`), so the save format and
older builds are unaffected (an older build keeps the lines and ignores their meaning).

| Key | Written when | Read by |
|---|---|---|
| `champion` | The last circuit is cleared in any cycle (`Circuits.Record`) | `Circuits.IsChampionLap` |
| `prize:<circuit slug>` (e.g. `prize:rookie-cup`, slug by `Playbooks.Slug` as `FormerDoneKey` uses) | A circuit's prize is paid | `Circuits.PrizeDue`, `FirstWinDp` |
| `tagprize:<cup slug>` | A Tag Cup's prize is paid | `Circuits.TagPrizeDue`, `TagFirstWinDp` |
| `guestprizetag:<character>` | A guest tag duel's prize is paid | `GuestList.PrizeDue(tag: true)` |
| `guestprize:<character>` | (exists) a first one-on-one guest win | now read for every guest |
| `recipekept:<owner>|<deck>` (`RecipeBook.KeptKey`) | `Profile.NewGamePlus(circuits)`, for every recipe unlocked at that moment; migration | `RecipeBook.IsUnlocked` (true), `JustUnlocked`/`JustUnlockedTag` (null: not new) |
| `prizes:2026-12` (`Circuits.PrizesMigrated`) | Once, by the migration below | gate of the migration |

**`Circuits.MigrateChampion(Profile profile)`**, called at the end of `Circuits.Migrate` (so on every load, after the
key moves), does nothing when `prizes:2026-12` is present. Otherwise:

1. **Furthest circuit cleared, F** = the highest index that is either cleared in this cycle's `MatchWins`, or whose
   `clear:<circuit>` story scene is in `Seen` (the scenes `beginner-clear`, `rookie-cup-clear`, `novice`, `intermediate`,
   `advanced`, `golden-age-clear`, `expert`, `fall-format`, `master`, `graveyard-kings-clear`, `october-list`,
   `gauntlet`, `champion`, read through `Story` by trigger, not by hard-coded id). Circuits are cleared in order, so every
   circuit at or before F was cleared and paid in some cycle: write `prize:<slug>` for each.
2. **`champion`** if F is the last circuit, or `Seen` holds a `clear:Tier 0 Gauntlet` scene.
3. **Tag Cups:** `tagprize:<slug>` for each cup cleared in this cycle, or whose `cupclear:<cup>` scene is in `Seen`.
4. **Guests:** `guestprizetag:<id>` for each `guesttag:<id>` key in `MatchWins`.
5. **Recipes:** `recipekept:` for every recipe `IsUnlocked` now; and, when `Cycle >= 1`, for every recipe whose owner
   `WinsAgainst > 0` or whose `recipe:<key>` is in `Seen` (the proxy `BeatBeforeSwap` already uses, Profile.cs:2088).
6. Write `prizes:2026-12`.

**What an old save is owed, or not:**

- **Cycle 0 save:** nothing changes for circuits not yet cleared; cleared ones get their keys (they already paid).
- **Save already at Cycle >= 1, Gauntlet cleared once:** it gets `champion`, every prize key, and its recipes back. From
  the next load its circuits play the champion decks: matches already won this cycle stay won (their next win is a 150
  DP rematch, now against the champion deck); unwon ones pay the champion rate. No prize it already took is clawed
  back; it is owed nothing.
- **Cycle >= 1 save that never cleared the Gauntlet:** prize keys up to F, no `champion`. Old decks until the Gauntlet,
  first-lap pay for circuits past F (their prizes were never paid), champion rate below F.
- **Edge, accepted:** a circuit inserted into the list after a save had passed its place (the October 2026 additions)
  counts as paid if a later clear scene was seen. At most two prizes (7,500 and 9,500 DP) on saves that cleared the
  Gauntlet before 2026-10-28. A Tag Cup with no clear scene seen (the Fall Format Tag Cup has none) stays prize-due:
  generous by at most 5,500 DP once.
- **Byte check:** a save that holds `prizes:2026-12` and changes nothing else re-saves byte-identical (part C tests it).

## 5. Player tools for the harder lap

- **Scouting** (`campaign/scouting.txt`, by deck): the versus, the row's Scout button and the after-loss panel read the
  champion deck (part D passes `Opponent(...).Deck`). Hand-written entries exist for 11 of the 18 champion decks:
  `thunder-dragon`, `k9-vanquish-soul`, `bystial-dragon-link`, `tenpai-dragon`, `mitsurugi`, `light-and-darkness`,
  `branded-despia`, `angelechy`, `kashtira`, `tearlaments`, `ishizu-tearlaments`. **To write (part B), 7:** `spright`, `radiant-typhoon`, `dark-magician-chaos-ritual`, `ryzeal`, `chaos-ritual`, `blitzclique`,
  `sacred-beast`. Until then they get the generated report (playbook bosses, most-played monsters), so nothing breaks.
- **Stuck?** (`DuelController.Scouting.cs:188`): after 3 losses in a row. Its keys come from `Circuits.AdviceKey`:
  `ng:<match key>` in a champion lap, so first-lap measurements never advise against a deck they didn't measure. Without
  a measurement it names the two strongest unlocked recipes to borrow and, in tag duels, Kit with a strong loaner. This
  only works if the Recipe Book stays open across New Game+ (section 0, item 2; part A).
- **Measured advice (optional, part E):** `--wall-study --ngplus` on the hardest rows (the Gauntlet, the Master finals,
  the Tag Cups) writes `ng:` keys into `campaign/wall-advice.txt` so Stuck? can say "what did best here".
- **The toss tip** (`MeasuredToss`) reads `campaign/toss-advice.txt` through `AdviceKey` too; part E's
  `--circuit-study --ngplus --write campaign/toss-advice.txt` fills `ng:` keys. Without them the scouting `turn:` line
  gives the tip, as today.
- **Make it yours** in the Stuck? panel works as today: a champion with DP can buy a stronger recipe outright.
- **The No Limits upgrades** need no scouting entry or Stuck? measurement of their own: they appear only to a save that
  has beaten them at the table. The Stuck? `ng:` advice for rows 18.2, 18.3 and 19.2 is measured with the ungated deck;
  with the gate met the advice falls back to the unmeasured path (strongest loaners), which is honest.
- **Tag duels:** the champion partners (section 2.7) are the main new tool; Stuck? already ranks partners by their
  deck's rating.

## 6. Parts

| Part | Agent (model) | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose (Opus) | `src/Ygo.Engine/Campaign/Profile.cs` (`CircuitMatch`, `Circuit`, `Circuits`, `DuelReward`, `Profile.NewGamePlus`), `Guests.cs`, `RecipeBook.cs`, `Story.cs` (trigger doc only: `champions`), and `TagPartners.cs` (section 2.7), the last only once the Kit deck work is finished (below) |
| **B** data and lines | general-purpose (Sonnet) | `campaign/circuits.txt`, `campaign/story.txt` (one appended block), `campaign/scouting.txt` (7 entries appended), `campaign/guests.txt` (header comment only) |
| **C** harness | general-purpose (Opus) | new `src/Ygo.Harness/ChampionsTest.cs`, `Arbitrage.Champions.cs`; edits in `Program.cs` (`--ngplus` flag, `--champions-test`), `CircuitStudy.cs`, `WallStudy.cs` (`--ngplus`), `CampaignTest.cs` (calls `ChampionsTest.Run` as a section; fixes steps the new pay rule breaks), `Arbitrage.cs` (registers the loop) |
| **D** Unity | Unity Architect (Opus) | `unity/Assets/Scripts/CampaignState.cs`, `CampaignScreen.cs`, `DuelController.cs`, new `DuelController.ChampionsCheck.cs` (+ `.meta`), the `-championscheck` flag where the other checks are registered |
| **E** measuring | the architect, then B for table edits | `build/champions/` (raw output), `campaign/toss-advice.txt`, `campaign/wall-advice.txt` (`ng:` keys only) |

**`TagPartners.cs` is shared history:** the Kit deck work (KIT-DECK-SPEC-2026-11-30.md: `KitOwnDeck`, `HasOwnDeck`, the
`DeckChoices`/`Greeting`/`Bond` changes) is in the working tree now. Part A edits the file only after the coordinator
says that work is finished, and keeps every Kit branch as it is (`--road-test`'s Kit steps must still pass). Not touched
by anyone in this build: `personalities/kit.profile`, `decks/kit-swordsoul.ydk`, the Kit story lines.

**Order.** A, B and C start together; C builds against the signatures below and retries until A compiles. D starts when
A's part of `--champions-test` passes (Unity compiles the engine package). E runs after A, B and C. Then review, one fix
round, evidence, docs.

### 6.1 Part A: the shared interface (exact signatures)

All in namespace `Ygo.Engine.Campaign`, C# 9, netstandard2.1. Add members only; change no existing signature except
`Profile.NewGamePlus` (an optional parameter, so every existing call compiles).

```csharp
public sealed class CircuitMatch
{
    // existing: Character, Deck, Champion (the Library's table; unrelated)
    /// <summary>The deck this match plays in a champion lap ("ngplus:" in circuits.txt); "" = its own deck.</summary>
    public string NgPlusDeck = "";
    /// <summary>The gated No Limits upgrade ("| nolimits <deck> <pilot>" on the ngplus: line) and its pilot's id; "" = none.</summary>
    public string NgPlusNoLimitsDeck = "", NgPlusNoLimitsPilot = "";
}

public sealed class Circuit
{
    /// <summary>The final's line before the deciding duel in a champion lap ("ngfinalline:"), or "".</summary>
    public string NgFinalLine = "";
}

public sealed class DuelReward
{
    /// <summary>A first win paid at the champion rate (Circuits.ChampionWinDp): the circuit's prize was paid before.</summary>
    public bool Champion;
}

public sealed class Circuits
{
    public const double ChampionSkill = 1.0;
    /// <summary>The share of WinDp a champion-lap first win adds to RepeatWinDp.</summary>
    public const double ChampionShare = 0.25;
    public const string ChampionKey = "champion";
    public const string PrizesMigrated = "prizes:2026-12";

    /// <summary>Band name (as in "band:") -> its champion-lap intro lines ("ngline: <band> | <text>"), in file order.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> NgLines { get; }

    /// <summary>Static: it reads only the profile (Cycle >= 1 and ChampionKey), so TagPartners can ask it.</summary>
    public static bool IsChampionLap(Profile profile);
    /// <summary>The match as this save plays it now: in a champion lap a copy with the champion deck (NgPlusNoLimitsDeck
    /// when NoLimitsGateMet, else NgPlusDeck when set) and a ChampionStyle character; otherwise the match itself (same
    /// instance).</summary>
    public CircuitMatch Opponent(Profile profile, int circuit, int match);
    public (CircuitMatch lead, CircuitMatch partner) TagOpponents(Profile profile, int cup, int match);
    /// <summary>A copy of the character at ChampionSkill (the profile untouched), as Ladder.Opponent.</summary>
    public static Personality ChampionStyle(Personality character);
    /// <summary>The save has beaten the pilot's build at No Limits: profile.Headliners[pilot].Beaten > 0.</summary>
    public static bool NoLimitsGateMet(Profile profile, string pilot);
    /// <summary>A partner's champion deck: the deck Opponent/TagOpponents gives their first match in campaign order
    /// (circuits, then Tag Cups); "" outside a champion lap, for the shop regular, or for someone with no match.</summary>
    public string ChampionDeckOf(Profile profile, Personality character);
    /// <summary>The versus and row quote in a champion lap: the final's NgFinalLine, else an NgLines line of the
    /// circuit's band picked by (circuit * 7 + match) % count, else the character's intro; "" outside a champion lap.</summary>
    public string ChampionLine(Profile profile, int circuit, int match);

    public static string PrizeKey(Circuit circuit);      // "prize:" + Playbooks.Slug(circuit.Name)
    public static string TagPrizeKey(TagCup cup);        // "tagprize:" + Playbooks.Slug(cup.Name)
    public bool PrizeDue(Profile profile, int circuit);  // !Unlocks.Contains(PrizeKey)
    public bool TagPrizeDue(Profile profile, int cup);
    public int ChampionWinDp(int circuit);               // RepeatWinDp + (int)Math.Round(WinDp(circuit) * ChampionShare)
    /// <summary>What a first win pays before the loaner share: WinDp + FirstWinBonus while the circuit is prize-due,
    /// else ChampionWinDp. The row, the results and Record use it.</summary>
    public int FirstWinDp(Profile profile, int circuit);
    public int TagFirstWinDp(Profile profile, int cup);  // same rule on TagPrizeDue and the cup's After circuit
    /// <summary>"ng:" + matchKey in a champion lap, else matchKey: the key the Stuck? advice and the toss tip read.</summary>
    public string AdviceKey(Profile profile, string matchKey);
    /// <summary>Section 4's migration; idempotent; called at the end of Migrate.</summary>
    public void MigrateChampion(Profile profile, Story? story = null);
    /// <summary>Writes RecipeBook.KeptKey for every recipe unlocked now (New Game+ calls it).</summary>
    public void KeepRecipes(Profile profile);
}

public sealed class Profile
{
    /// <summary>As today; with circuits, keeps the unlocked recipes first (Circuits.KeepRecipes).</summary>
    public void NewGamePlus(Circuits? circuits = null);
}

public static class RecipeBook
{
    public static string KeptKey(Recipe recipe);         // "recipekept:" + recipe.Key
}

public sealed class GuestList
{
    public static string TagPrizeKey(string character);  // "guestprizetag:" + character
    // PrizeDue: every guest's prize once per save (one on one: PrizeKey; tag: TagPrizeKey). Guest.PrizeOnce stays, unread.
}

public static class TagPartners
{
    // No signature changes: DeckChoices(Personality p, Circuits circuits, Profile profile, IEnumerable<string> yourDecks),
    // DeckFor(...), Playing(Personality p, Profile profile), Bond(Personality p, Profile profile) and
    // Greeting(..., Profile? profile = null) keep their parameters; their behaviour follows section 2.7.
    // Playing and Bond see a champion lap through the static Circuits.IsChampionLap(profile).
}
```

`Migrate` needs the clear scenes for step 1; if passing `Story` into `Migrate` is awkward, `MigrateChampion` takes
`story` as null and reads `Seen` for the scene ids listed in section 4 through a `static string[] ClearScenes` in
`Circuits` that `--champions-test` checks against `story.txt` (so the list can't go stale silently).

### 6.2 Part A notes

- **`Parse`:** `ngplus: <N> <deck>` under a circuit (N 1-based, as `was:`) sets `Matches[N-1].NgPlusDeck`; under a
  Tag Cup, `ngplus: <N> <lead deck> + <partner deck>`. Either deck may be followed by `| nolimits <deck> <pilot>`
  (circuit: `ngplus: 3 branded-despia | nolimits nl-branded imogen`; tag: the suffix goes after the deck it upgrades,
  `ngplus: 3 chaos-ritual + branded-despia | nolimits nl-branded imogen`). `ngfinalline: <text>` under a circuit.
  `ngline: <band> | <text>` anywhere (top of the file). Unknown decks are kept as written (the test reports them). Lines
  read after all matches, like `was:`.
- **`TagPartners`** (section 2.7): `DeckChoices` for a non-Kit partner starts from `circuits.ChampionDeckOf(profile, p)`
  in a champion lap (else `p.Decks[0]`); at `DeckBond` it adds, in a champion lap, the `Opponent`/`TagOpponents` decks
  of matches won against them this cycle, then `p.Decks[0]`, then (any lap) every recipe deck with `KeptKey` in
  `Unlocks` and owner `p.Id`; distinct, non-empty. `Playing`: non-Kit in a champion lap returns
  `Circuits.ChampionStyle(p)`. `Bond`: the champion-lap strings of section 2.7. Kit's branches are untouched.
- **`Record`:** `reward.FirstWin = !wonBefore` as now; `reward.Dp = repeat ? RepeatWinDp : FirstWinDp(profile, circuit)`;
  `reward.Champion = !repeat && !PrizeDue(profile, circuit)` (computed before the clear). On the clear: tokens and
  `ClearedCircuit`/`UnlockedCircuit` as now; the prize only when `PrizeDue`, and then `Unlocks.Add(PrizeKey)`. Clearing
  the last circuit adds `ChampionKey`. Summary: "+188 DP (champion's first win)"; on a clear without a prize "Rookie Cup
  cleared again! +1 Card Token (prize paid on your first lap)". Same in `RecordTag` with `TagPrizeKey`.
- **`Guests.Record`:** `bool beatenBefore = profile.Unlocks.Contains(tag ? TagPrizeKey(id) : PrizeKey(id))`. A win when
  `!wonBefore && beatenBefore` is a repeat: `RepeatWinDp`, `reward.Repeat = true`, `payDp: false` for its level-ups.
  `PrizeDue` = `!wonBefore && !beatenBefore`. Write `TagPrizeKey` at a tag prize. Keep `NewGamePlus`'s guest marking.
- **`RecipeBook`:** `IsUnlocked` returns true on `KeptKey`; `JustUnlocked` and `JustUnlockedTag` return null/skip for a
  kept recipe (it isn't new).
- **`Opponent` must return the same instance outside a champion lap** (screens compare references in places; and the
  first lap must be byte-for-byte today's behaviour).
- **No new `Ledger` constant.** Champion wins are `circuit`/`tag` wins; `LedgerCheck` needs no change.
- **Story trigger `champions`:** documented in `Story.cs` and the `story.txt` header (part B writes the header line).

### 6.3 Part B notes (data and lines)

- **`circuits.txt`:** the header documents `ngplus:`, `ngfinalline:` and `ngline:` in the existing style. Under every
  circuit, one `ngplus:` per match from section 2.4, then its `ngfinalline:`; under every Tag Cup one `ngplus:` per
  match. The four gated rows (18.2, 18.3, 19.2, tag6.2) carry their `| nolimits <deck> <pilot>` suffix. Six `ngline:`
  groups at the top (section 7). Blurbs and `was:` lines unchanged.
- **`story.txt`:** the `champions-circuit` scene (`when: champions`) and the header's trigger list gains
  `champions` (raised when the campaign screen opens in a champion lap; once, like every scene).
- **`scouting.txt`:** the 7 entries of section 5, in the file's format (`plan`, `keys`, `beats it`, `build`, `turn` when
  the ratings' first/second split is beyond two standard errors: `chaos-ritual` and `dark-magician-chaos-ritual` are
  marked `*` "better going second" in `deck-ratings.txt`). Card names as the card data spells them; no card text copied.
- **`guests.txt`:** the header's prize sentence becomes "Every guest's prize pays once per save (one on one, and once
  more for the tag duel). A guest beaten in an earlier cycle pays the rematch rate." `once` stays allowed.
- No line over 100 characters (finals: the versus wraps at 100, as `finalline:`). LF. `--texts-check` clean.

### 6.4 Part C notes (harness)

- **`--champions-test`** (new, also run as a section of `--campaign-test`). Each step must fail when its rule is broken
  (break it, see it fail, restore; say which in the report):
  1. Data: every circuit match and Tag Cup seat has an `ngplus:` deck; each deck has a `.ydk` under `decks/` (not
     `no-limits/`, not `alley/`) and a rating; each `nolimits` suffix names a `.ydk` under `decks/no-limits/`, a rating
     (peak-ratings), and a pilot whose `build:` in `alley-events.txt` has that `deck:`; exactly the four gated rows of
     2.6 carry one; no deck twice in a circuit or in a tag match; each champion deck's Elo is
     at least the old deck's, or the row is in a listed exception set (15.0, 18.3: `blitzclique`); every `ngfinalline:`
     at most 100 characters; every band has `ngline:` lines; every champion deck has a hand-written scouting entry
     (reported, not failed, until part B lands).
  2. A fresh save: `IsChampionLap` false at cycle 0; false at cycle 1 without the mark; true with it. `Opponent` returns
     the same instance in cycle 0 and a copy with the `ngplus:` deck and skill 1.0 in a champion lap; the profile in the
     roster keeps its skill.
  3. Pay: a scripted first lap pays exactly today's numbers (assert against the old formula for every match); the
     clears write every `prize:` and `tagprize:` key and `champion`; after `NewGamePlus(circuits)` a full lap pays
     `ChampionWinDp` per first win, 0 prize, the clear tokens, and the ledger's `circuit.prize` total doesn't move.
  4. The early farm: clear the Beginner Circuit, New Game+, clear it again: the second clear pays no prize and 3 x 188.
  5. Guests: beat Ilse (a `once` guest) and Ines (not `once`), New Game+, beat both again: 150 DP each, no prize,
     token-only level-ups; tag guest the same.
  6. Recipes: unlocked recipes stay unlocked after `NewGamePlus(circuits)` and after a save/load; `LoanerDecks`'s
     engine source (`RecipeBook.Unlocked`) is the same list before and after; `JustUnlocked` is null for a kept recipe.
  7. Migration: synthetic saves for each case of section 4 (cycle 0 mid-band; cycle 1 champion with `Seen` holding
     `champion`; cycle 1 that stopped at circuit 3; a save with a `guesttag:` win) get exactly the listed keys, once; a
     second load adds nothing; a migrated save re-saves byte-identical.
  8. `AdviceKey`: `ng:` in a champion lap, plain otherwise.
  9. The No Limits gate: a champion save plays `branded-despia` at 19.2 and Corin's `ChampionDeckOf` is
     `branded-despia`; with `Headliners["imogen"].Beaten = 1` both become `nl-branded`; with `Beaten = 1` but cycle 0,
     19.2 is the first-lap deck. Same for 18.2/`junia` and 18.3/`augie`. After a 19.2 win with the gate met: no recipe or
     loaner named `nl-branded` (`RecipeBook.Unlocked`, the loaner names), no grant naming its cards, `Headliners`,
     `UnlistedPages` and `Seen` unchanged but for the usual story keys.
  10. Partners (fails on today's `TagPartners`): on a champion save with Brask beaten once,
     `DeckChoices(brask, ...)` is `["k9-vanquish-soul"]` and `Playing(brask, ...).Skill` is 1.0 while the roster's is 0.4;
     on the same save at cycle 0, `["warriors"]` and today's skill; with Brask at bond 3 and `recipekept:brask|gadgets`
     but no win this cycle, `gadgets` is among his choices in both laps (today it isn't); a `PartnerDecks` pick of
     `warriors` below bond 3 gives way to `k9-vanquish-soul`; Kit's `DeckChoices`, `Playing`, `Greeting` and `Bond` are
     identical on a champion save and a cycle-0 save, with and without `HasOwnDeck`; the `Bond` strings of 2.7 exactly.
     `--road-test`'s Kit steps still pass.
- **`--circuit-study --ngplus`:** the opponent is `circuits.Opponent(champ, c, m)` for a scratch profile with
  `Cycle = 1` and `ChampionKey`; its character is the `ChampionStyle` copy. The header line says "champion lap". With
  `--write`, keys go through `AdviceKey` (`ng:`). `--only ""` (or no `--only`) means every circuit. **`--nolimits`**
  (with `--ngplus`) also sets `Beaten = 1` for the three pilots, so the gated rows play their No Limits decks; never
  combined with `--write` (the advice stays the ungated deck's).
- **`--wall-study --ngplus`:** the same switch for the Tag Cup rows (read `WallStudy.cs` for how tag partners and Kit
  are seated); `--write` writes `ng:` keys. Its partner options add, for each row, the champion partner the save would
  most likely bring: the beaten character whose `ChampionDeckOf` rates highest among those met by that cup's band,
  playing at 1.0 (WallStudy.cs:111/122 seat Kit through `TagPartners.Playing`; the champion partner goes through the
  same call on a champion scratch profile).
- **`Arbitrage.Champions.cs`** (registered in `Arbitrage.cs`, `--only Champions`): (a) the farm of step 4 run 50 times
  ends with `circuit.prize` unchanged after the first; (b) three champion laps each earn at most 80,000 DP of
  `circuit` + `tag` + `circuit.prize` + `tag.prize` and exactly 47 clear tokens; (c) no sink is touched; (d) the
  existing loops still report 0 DP-positive.
- **`CampaignTest.cs`:** steps that asserted today's New Game+ pay (for example "New Game+ resets the circuits and
  keeps cards, DP, level and tokens", CampaignTest.cs:595, and the guest steps near 1709 and 1971-2040) are updated to
  the new rule, each change listed in the report. `ClimbTest.cs` reads `was:` lines and must not trip on `ngplus:`.

### 6.5 Part D notes (Unity)

- **`CampaignState.NewGamePlus`** calls `Profile.NewGamePlus(Circuits)`. `ListFor(circuit)`: in a champion lap with
  era-limited play, the last circuit's list (`Ladder.RulesCircuit`) for every circuit (decision 5).
- **The `champions` trigger:** `CampaignScreen.Open` raises it (through the existing `PlayStory` path) when
  `IsChampionLap` and the scene isn't seen; once.
- **`CampaignScreen`:** every read of `circuit.Matches[m]` / `cup.Matches[m]` that shows or starts a duel goes through
  `Opponent` / `TagOpponents` (rows at CampaignScreen.cs:1460, Tag Cup rows near 1642 and 1674, the Scout buttons). The
  pay line uses `FirstWinDp` / `TagFirstWinDp`; the prize line uses `PrizeDue` (section 1 words). The header chip, the
  gold caption, the New game help.
- **`DuelController`:** `ShowVersus` (1036), `StartCampaignDuel` (1304), the Tag Cup versus and start, `LiveDuels`
  resumes: use `Opponent` / `TagOpponents` for the deck, showcase, stars, scouts, quote (`ChampionLine` when non-empty)
  and subtitle. The CPU seat (1832 and the tag seats) is `Circuits.ChampionStyle(...)` in a champion lap, as the ladder
  seat is `Ladder.Opponent`. `Stuck(...)`, `OwnOffer(...)` and `MeasuredToss(...)` take `AdviceKey(profile, key)` for
  their measured lookups; the loss streak key stays the plain match key.
- **Results:** shows `reward.Summary` as today; nothing new to draw.
- **Partners:** nothing new to wire: `CampaignState.PartnerDeckChoices` (CampaignState.cs:141), the tag seats
  (DuelController.cs:1231, DuelController.Guests.cs:236) and the bond line (CampaignScreen.cs:1615) already call
  `TagPartners`, which now answers for the champion lap. Part D only checks it (row 8 below).
- **`-championscheck <folder>`** (own scratch saves, fresh absolute `-mods`, muted, fast speed; screenshots in the
  folder; each row fails when its rule is broken):
  1. A cycle-0 save: the panel, a row and the versus look as before (compare the text of a row and the versus subtitle
     with a fixture of today's strings).
  2. A champion save at cycle 1: the header chip, the caption, row 1's deck and stars are the `ngplus:` deck's, the pay
     line reads 188, the prize line reads "paid on your first lap"; the versus subtitle and quote; the Scout panel names
     the champion deck.
  3. A duel won through the check's result hook: results say "champion's first win", DP moved by 188, no prize.
  4. The CPU seat's skill is 1.0 (read the seat like `-laddercheck` step 4) while the roster profile is still 0.3.
  5. Era-limited champion save: the panel's ban list line names the Gauntlet's list.
  6. The New game confirm's help on a champion save and on a cycle-0 save that never cleared the Gauntlet.
  7. A copy of a cycle >= 1 save (the QA save, or one made by `-campaigncheck`): loads, gains the keys, the Recipe Book
     is open; the original's file is unchanged byte for byte.
  8. Tag Cup screen on a champion save: a beaten partner's bond line reads "champion's deck, full strength", the deck
     arrows show their champion deck first, Kit's choices are as on a cycle-0 save; a tag duel started there seats the
     partner with that deck at skill 1.0.
  9. A champion save with `Headliners["imogen"].Beaten = 1` (set by the check): the Houston final's row, versus and
     duel use `nl-branded`; without it, `branded-despia`. The Recipe Book and the loaner arrows gain nothing.

## 7. The lines

All original, in the cast's voices, all-ages, at most 100 characters each. Part B drafts; the owner reviews.

| What | How many | Who says them | When |
|---|---|---|---|
| Scene `champions-circuit` | 4 | Old Gus 2, Vera 1, Professor Hollis 1 | The first campaign screen in a champion lap (trigger `champions`), once per save |
| `ngfinalline:` | 22 | Each circuit final's character | On the final's row and before its deciding duel, in a champion lap |
| `ngline:` pool | 12 (2 per band x 6 bands) | Any character in that band (written character-neutral) | Non-final rows and versus in a champion lap |
| UI copy | 6 strings | none (interface) | Section 1: help, chip, caption, pay line, prize line, results |

38 lines plus the UI strings. The existing `new-game-plus` and `ngplus-*` scenes stay as they are (an old save has
seen them; their lines still fit).

**Samples (drafts, for voice only):**

- Old Gus: "Word got round you're back at table one. Every regular rebuilt their deck last night."
- Old Gus: "Same tables. Different decks. Don't look at me, I just sell the sleeves."
- Vera (final line, Town Tournament): "I rebuilt everything for this. Blades out. Champion or not, I hit first."
- Vera (scene): "They're all coming for you now. Good. So am I."
- Professor Hollis (final line, Regional Qualifier): "Lesson one of the second year: everyone studied you."
- Professor Hollis (scene): "A champion's lap. Expect every duelist to have read your notes."
- `ngline:` (Beginner): "I heard the champion signs up here. I built something just for you."
- `ngline:` (Master): "Top tables only, champion. Show me the deck that beat everyone."

## 8. Measuring

**Target:** the gate mean (`kashtira` and `tearlaments`) of every champion-lap row in 45-65%, falling by band as in
section 2.3; no row under 45 except the Gauntlet's final if decision 1 keeps it.

**Measured during this spec** (`--circuit-study --option kashtira --games 16 --seed 1`, a harness built into
`build/bin/champions-circuit`, 10 cores, about 14 minutes in all; these are first-lap matches whose decks are champion
decks, played by their own characters at their first-lap skill: 1.0 in the Master band and the Gauntlet, 0.92 in the New
Wave):

| Circuit (as `--only`) | Match: deck | `kashtira` won | First / second | Time |
|---|---|---|---|---|
| Houston | mitsurugi | 50% | 50 / 50 | 2.8 min (3 rows) |
| Houston | light-and-darkness | 50% | 37 / 62 | |
| Houston | branded-despia | 56% | 37 / 75 | |
| Gauntlet | eldlich | 75% | 75 / 75 | 3.4 min (4 rows) |
| Gauntlet | k9-vanquish-soul | 62% | 50 / 75 | |
| Gauntlet | tearlaments | 43% | 25 / 62 | |
| Gauntlet | ishizu-tearlaments | 25% | 12 / 37 | |
| October 2026 | blitzclique | 43% | 37 / 50 | 2.7 min (4 rows) |
| October 2026 | sacred-beast | 43% | 37 / 50 | |
| October 2026 | dark-magician-chaos-ritual | 56% | 37 / 75 | |
| October 2026 | chaos-ritual | 43% | 25 / 62 | |
| Link Wars | thunder-dragon | 56% | 25 / 87 | 2.7 min (4 rows) |
| Link Wars | eldlich (again; same seeds, same 16 results) | 75% | 75 / 75 | |
| Link Wars | bystial-dragon-link | 68% | 50 / 87 | |
| Link Wars | spright | 50% | 37 / 62 | |
| The New Wave | fire-king-snake-eye | 75% | 50 / 100 | 2.8 min (4 rows) |
| The New Wave | ryzeal (at its first-lap skill 0.92) | 56% | 37 / 75 | |
| The New Wave | angelechy (at 0.92) | 43% | 12 / 75 | |
| The New Wave | elfnote (at 0.92) | 75% | 62 / 87 | |

16 duels a row is about ±12 points: these place decks in tiers, they don't settle rows. The same seed gives the same
duels (eldlich's two rows are identical), so the build's second seed is a real second sample. **Not measured:**
`tearlaments` as the champion's deck; `tenpai-dragon` and `radiant-typhoon`; every Tag Cup row; any character playing a
deck other than their own (their play-style knobs differ from the deck's owner's); a second seed.

**The build step (part E), from a copy of the harness:**

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/champions-circuit
cp -R build/bin/champions-circuit build/bin/snap-champions
mkdir -p build/champions
for d in kashtira tearlaments; do for s in 1 2; do
  dotnet build/bin/snap-champions/Ygo.Harness.dll --circuit-study --ngplus --option $d --games 16 --seed $s \
    > build/champions/$d-s$s.txt
done; done
# The three gated rows with their No Limits decks (18.2, 18.3, 19.2)
for d in kashtira tearlaments; do
  dotnet build/bin/snap-champions/Ygo.Harness.dll --circuit-study --ngplus --nolimits --only "Graveyard Kings" --option $d --games 16 --seed 1 \
    > build/champions/nl-gk-$d.txt
  dotnet build/bin/snap-champions/Ygo.Harness.dll --circuit-study --ngplus --nolimits --only "Houston" --option $d --games 16 --seed 1 --match 3 \
    > build/champions/nl-houston-$d.txt
done
# Tag Cups: Kit with a strong loaner, and the champion partner (section 2.7), as the Tag Cup walls were measured
dotnet build/bin/snap-champions/Ygo.Harness.dll --wall-study --ngplus --only tag --games 16 --seed 1 > build/champions/tags-s1.txt
```

The gated rows' target is the same as their ungated rows' (Master, 45-52). `nl-branded`, `nl-vanquish-soul` and
`nl-snake-eye` are rated by the anchored study only (`peak-ratings.txt`); none was measured here.

**Run time:** about 0.75-0.9 min per 16-duel row on 10 cores (measured above). 83 rows x 4 runs ≈ 4.5-5 h; the Tag Cup
study (21 rows, now with a champion partner option as well) about 4-5 h; the gated rows about 15 min; with one swap
round (about a third of the rows again) 11-13 h of machine time in all. Run in the background from the snapshot; rows with a swap are re-run with `--only <circuit>
--match N`. Then, with the final table, `--circuit-study --ngplus --option kashtira --write campaign/toss-advice.txt`
(and tearlaments) for the toss tips, and `--wall-study --ngplus --write campaign/wall-advice.txt` on the Gauntlet,
the Master finals and the Tag Cups for Stuck?.

## 9. Traps

1. `Circuit.Matches[m].Champion` already exists (the Library's Champion's table). Don't name anything new `Champion`
   on `CircuitMatch`; use `NgPlusDeck`.
2. `Opponent` must return the same object outside a champion lap: a first-lap byte-for-byte comparison is the
   regression guard.
3. `RecipeBook.JustUnlocked` runs after `Record`. The kept mark must be written at New Game+, not at each win, or every
   first-lap unlock line disappears.
4. `Profile.NewGamePlus()` without circuits (the many harness callers) must still work; the migration on the next load
   then restores the recipes through the `Cycle >= 1` proxy.
5. `deck-ratings.txt` has a run log above its table and a second section below: read only the numbered rows (as
   `DeckRatings.Load` does).
6. **`TagPartners.cs` holds the Kit deck work.** Part A starts on it only after the coordinator says that work is
   finished; it keeps every `IsShopRegular` branch byte for byte and reruns `--road-test` (its Kit steps) as well as
   `--champions-test` step 10.
7. Beginner characters at skill 1.0 plan ahead (`PlansAhead`, TurnPlanner): their duels get slower, and the app's
   Beginner checks that time a duel may need their limits read again.
8. Only one Unity open: part D alone. App checks muted, fast speed, one at a time, a fresh absolute `-mods` each, never
   the owner's save folder; the owner's save is read or copied only.
9. LF only; no `bin/`/`obj/` under `src/`; harness builds in `build/bin/<name>`; no card pictures anywhere (checks make
   their own flat-colour files).
10. **`IsChampionLap` is static** (it reads only the profile) so `TagPartners.Playing` and `Bond` can use it without a
   new parameter. Don't make it an instance method "for symmetry": every Unity caller of those two would need changes.
11. **The No Limits gate reads `Headliners`, not `Seen`.** The `pilotbeat:` event is raised as a story trigger, not
   stored; `HeadlinerState.Beaten` is the only durable record. Old saves have no entry for these pilots: the gate is
   simply false.
12. **No Limits decks run cards over every ban list** (restored and contraband picks). CPUs play decks as built and
   ban lists bind only the player, so that is allowed, but no check may try to make them "legal" for the circuit's list,
   and the deck's playbook must resolve (`Playbooks.ForDeck("nl-branded")` returns the Branded playbook with its No
   Limits additions: `--champions-test` step 9 asserts it). `DeckLibrary` loads `decks/` recursively, so the Unity duel
   finds the file; if `_allDecks` ever lacks it, `StartCampaignDuel` silently falls back to the character's own deck,
   which step 9 of `-championscheck` would catch.

## 10. How to verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/champions-circuit
dotnet build/bin/champions-circuit/Ygo.Harness.dll --champions-test
dotnet build/bin/champions-circuit/Ygo.Harness.dll --campaign-test
dotnet build/bin/champions-circuit/Ygo.Harness.dll --arbitrage
dotnet build/bin/champions-circuit/Ygo.Harness.dll --deckbuilding-test
dotnet build/bin/champions-circuit/Ygo.Harness.dll --texts-check
dotnet build/bin/champions-circuit/Ygo.Harness.dll --road-test          # Kit's partner steps (TagPartners)
dotnet build/bin/champions-circuit/Ygo.Harness.dll --nolimits-test      # the No Limits table still Coming soon, unchanged
dotnet build/bin/champions-circuit/Ygo.Harness.dll --circuit-study --ngplus --only "Rookie Cup" --option kashtira --games 4
```

App: a fresh build after the last source change; `-championscheck`; `-campaigncheck`, `-climbcheck`, `-tagcheck`,
`-finalcheck`, `-laddercheck`, `-roadcheck` (Kit's partner rows) and `-alleycheck` (No Limits still "Coming soon")
(they cover the touched screens and rules); a load of a copy of the owner's save with the
original files compared byte for byte afterwards.

## 11. Owner decisions

Recommendation first; the default is what gets built if there's no answer.

**Decided (owner, 2026-11-30):** the recommended option in decisions 1, 2, 3, 4, 5, 7 and 9. Two differ:

- **Decision 6: allow the three No Limits family upgrades** (Corin `nl-branded`, Rafael `nl-vanquish-soul`, Nell
  `nl-snake-eye`). No other No Limits deck is used.
- **Decision 8: Tag Cup partners bring their champion deck** in a champion lap (a `TagPartners` change, on top of the
  Kit work in docs/dev/KIT-DECK-SPEC-2026-11-30.md).

**Also decided (owner, 2026-11-30, before the build):** Rafael keeps `chaos-ritual` in his Gauntlet match (his No Limits
deck appears only at his own final); champion-lap Tag Cup partners play at skill 1.0. The build runs with Opus for
engine, Unity, review and the test pass, Sonnet for data entry, lines and docs, and the full measurement.

**Decided (owner, 2026-11-30, during the build):**
- Era-limited champion laps use the Gauntlet's card texts as well as its ban list (`CampaignState.CircuitTexts`).
- The reduced first-win rate outside a champion lap is labelled "(first win, prize already paid)"; the champion wording
  ("(champion's first win)") is only for a champion lap.
- "Edit deck" is not offered on a partner's gated No Limits build (`CampaignState.IsNoLimitsBuild`): it plays as built.

**Defaults chosen by the build (say if you want them changed):**
- Two `ngline:` lines for the Gauntlet band. `circuits.txt` has seven bands (the Gauntlet is its own); the spec counted
  six, so 14 lines in all, not 12.
- The Tag Cup measurement draws its loaners and partners from every recipe (`--wall-study --pool all`), because a
  champion save keeps its Recipe Book.
- `blitzclique` got a scouting `turn:` line ("second"), because the deck ratings mark it better going second.

1. **The reference deck and the Gauntlet's final.** Recommended (default): measure against `kashtira` and
   `tearlaments`, curve 60-65 down to 45; keep Kelda's `ishizu-tearlaments` as the Gauntlet's final even though
   `kashtira` won 25% there (it is the first lap's final too, and the lap should end on its hardest match). *Or* give
   Kelda `tearlaments` and Coralie `chaos-ritual` so every row clears 45.
2. **First-win pay in a champion lap.** Recommended (default): 150 + 25% of the match's first-lap win DP (188-797; about
   48,000 a lap before level-ups). *Or* a flat 250 (26,000 a lap). *Or* the full win DP and a 100 bonus (about 140,000
   a lap: most of today's farm).
3. **Guest prizes.** Recommended (default): once per save for every guest, one on one and tag; a guest beaten in an
   earlier cycle pays the rematch rate (the TODO.md oddity). *Or* leave non-"once" guests paying each cycle.
4. **When the decks change.** Recommended (default): only once the save has cleared the Gauntlet (the champion mark).
   *Or* any cycle >= 1 (a player who restarts early meets top decks with a starter: a wall).
5. **Era-limited saves in a champion lap.** Recommended (default): every circuit answers to the Gauntlet's list, as the
   Ladder does. *Or* each circuit's own list (a 2011-legal deck against 2026's best).
6. **No Limits decks.** Recommended: not used; the out-of-towners keep them. *Or* allow the three true family
   upgrades: Corin `nl-branded` (1,865), Rafael `nl-vanquish-soul` (1,763), Nell `nl-snake-eye` (1,728). **Decided
   (owner, 2026-11-30): allow them** (built as section 2.6, behind the "beaten at No Limits" gate).
7. **The Recipe Book across New Game+.** Recommended (default): kept (section 0 item 2 calls today's relock a bug).
   *Or* keep relocking and accept that champion-lap saves lose their loaners.
8. **Tag partners.** Recommended: unchanged; Stuck? points at Kit with a strong loaner. *Or* partners bring their
   champion deck (needs a TagPartners change after the Kit work). **Decided (owner, 2026-11-30): partners bring their
   champion deck** (built as section 2.7).
9. **Cycle 2 and later.** Recommended (default): the same Champion's Circuit. *Or* stop offering New Game+ after
   cycle 1 (nothing harder exists to bring).

## 12. Estimate

| Part | Model | Agent-hours |
|---|---|---|
| A engine (with `TagPartners` and the gate) | Opus | 6-8 |
| B data and lines | Sonnet | 3 (+ the owner's read of 38 lines) |
| C harness (with steps 9-10, `--nolimits`, the partner option) | Opus | 6-7 |
| D Unity and `-championscheck` (rows 8-9) | Opus | 6-8 |
| E measuring | architect + machine | 1-2 agent, 11-13 h machine |
| Review (Code Reviewer) | Opus | 2 |
| One fix round | the same agents | 2-3 |
| Evidence pass | Opus | 3 |
| Docs (`docs/CAMPAIGN.md` "New Game+", `docs/PLAYING.md`) | Sonnet | 1 |
| **Total** | | **about 30-37 agent-hours, plus 11-13 h of machine time** |

## As built (2026-11-30)

Built as specified, with these differences and additions. Agents: engine (general-purpose, Opus); data and lines
(general-purpose, Sonnet); harness (general-purpose, Opus); Unity (Unity Architect, Opus); two independent reviews (Code
Reviewer, Opus), one fix round each; Evidence Collector (Opus); docs (Technical Writer, Sonnet).

**Measurement.**
Run from a snapshot harness (`build/bin/snap-champions`, raw output in `build/champions/`), 16 duels a row, on 7 of 10
cores (59-64 min per 83-row run). Order: seed 1 with `kashtira` and with `tearlaments`, the gated rows, the Tag Cups
(`--wall-study --ngplus --pool all`), then seed 2 with both decks.

*Seed 1, both decks (32 duels a row, about ±9 points), the table as section 2.4 has it.* The character barely moves a
row (every CPU plays at 1.0): the same deck gave nearly the same result whoever held it. Gate mean by deck:

| Deck | Gate mean | Deck | Gate mean |
|---|---|---|---|
| tenpai-dragon | 77 | kashtira (mirror) | 53 |
| bystial-dragon-link | 77 | dark-magician-chaos-ritual | 53 |
| k9-vanquish-soul | 69 | branded-despia | 50 |
| ryzeal | 69 | sacred-beast | 49 |
| thunder-dragon | 67 | tearlaments | 44 |
| radiant-typhoon | 62 | ishizu-tearlaments (Kelda's final) | 44 |
| spright | 60 | angelechy | 33 |
| light-and-darkness | 56 | chaos-ritual | 31 |
| mitsurugi | 55 | | |
| blitzclique | 55 | | |

`tearlaments` beat `tenpai-dragon` 93%, `thunder-dragon` 75-87% and `k9-vanquish-soul` 68-81%, and lost to
`chaos-ritual` (18%); section 2.4's "Meas." column had only `kashtira`.

*Swap round 1 (2026-11-30, from seed 1; by deck only, every CPU still at 1.0; no deck twice in a circuit; every new
deck rates at or above the match's first-lap deck):*

| Key | Was (gate mean) | Now (deck's gate mean) | Why |
|---|---|---|---|
| 0.0 Ryo | bystial-dragon-link (69) | radiant-typhoon (62) | over 65 |
| 1.0 Brask | tenpai-dragon (72) | radiant-typhoon (62) | over 65 |
| 2.0 Old Gus | bystial-dragon-link (81) | spright (60) | over 65 |
| 3.0 Vera | tenpai-dragon (75) | mitsurugi (55) | over 65; her family |
| 5.2 Jiro | tenpai-dragon (75) | spright (60) | over 65 |
| 6.0 Juniper | bystial-dragon-link (81) | mitsurugi (55) | over 65 |
| 7.0 Damon | k9-vanquish-soul (66) | mitsurugi (55) | over the band's 52-60 |
| 8.0 Bunny Rex | k9-vanquish-soul (72) | dark-magician-chaos-ritual (53) | over 65 |
| 8.2 Unit QL-1 | tenpai-dragon (90) | light-and-darkness (56) | over 65 |
| 10.2 Fern | tenpai-dragon (75) | mitsurugi (55) | over 65 |
| 12.1 Sorrel | k9-vanquish-soul (69) | kashtira (53) | over 65 |
| 13.2 Mae | angelechy (34) | blitzclique (55) | under 45 |
| 14.3 Kenta (F) | ryzeal (68) | kashtira (53) | over 65 |
| 15.3 Linden (F) | chaos-ritual (31) | branded-despia (50) | under 45 |
| 17.0 Volta | ryzeal (68) | dark-magician-chaos-ritual (53) | over 65 |
| 19.0 Sumire | chaos-ritual (31) | kashtira (53) | under 45 |
| 21.0 Aurum | ryzeal (72) | branded-despia (50) | over 65, in the Gauntlet |

The "Now" figures are the deck's seed-1 mean in other characters' hands, not yet that row's own measurement; seed 2 runs
on the swapped table. **Left as they are, out of the 45-65 target:** 15.2 Celeste `angelechy` (31) and 20.3 Lucan
`chaos-ritual` (31): their own first-lap decks ("same" rows; a champion lap shouldn't field a softer deck than lap
one); 21.1 Rafael `chaos-ritual` (31): the owner's decision of 2026-11-30; 21.3 Kelda (44): decision 1; 15.1 Nico and
Nina `ryzeal` (68): their own deck; `tearlaments` rows at 43-46 (17.3, 18.0, 21.2). `thunder-dragon` and `k9-vanquish-soul` in the Beginner and
Novice bands waited on seed 2 (kept; see below).

*Seed 2 and seed 3 (2026-12-01).* Seed 2 ran both decks on the table after round 1; seed 3 ran both on the table after
round 2. One seed moved a deck by up to 15 points (`ryzeal` read 69 on seed 1 and 54 over four runs), so the swaps
below use the mean over every run, not one seed. Gate mean by deck over six runs (seeds 1-3, both gate decks, 16 duels a
row each; about ±5 for a deck used on several rows):

| Deck | Gate mean | Deck | Gate mean |
|---|---|---|---|
| thunder-dragon | 69 | mitsurugi | 50 |
| spright | 67 | branded-despia | 48 |
| k9-vanquish-soul | 64 | kashtira (mirror) | 48 |
| blitzclique | 62 | light-and-darkness | 46 |
| dark-magician-chaos-ritual | 60 | ishizu-tearlaments (Kelda's final) | 44 |
| radiant-typhoon | 57 | tearlaments | 41 |
| ryzeal | 55 | angelechy | 41 |
| sacred-beast | 51 | chaos-ritual | 35 |

`tenpai-dragon` and `bystial-dragon-link` (77 each, two runs) are no longer in any circuit row; they remain in Tag Cup
rows.

*Swap round 2 (2026-12-01, from the four-run means; same rules as round 1):*

| Key | Was | Now | Why |
|---|---|---|---|
| 7.1 Kestrel | thunder-dragon | ryzeal | over the band's 52-60 |
| 8.1 Hornet Vale | spright | ryzeal | over the band |
| 9.1 Ace Raye | thunder-dragon | mitsurugi | over the band |
| 9.2 Gazelle | spright | ryzeal | over the band |
| 12.2 Sister Annick | thunder-dragon | mitsurugi | over the band |
| 13.2 Mae | blitzclique | branded-despia | over the Expert band's 48-55 |
| 15.0 Teodoro | blitzclique | sacred-beast | over the Expert band |
| 17.0 Volta | dark-magician-chaos-ritual | light-and-darkness | over the Master band's 45-52 |
| 18.3 Rafael | blitzclique | branded-despia | over the Master band; the gated `nl-vanquish-soul` upgrade is kept |

*Swap round 3 (2026-12-01, from the six-run means):* seed 3 pulled `mitsurugi` down from 56 to 50, under the Beginner
and Novice bands' 58-65, so three early rows that are not a circuit's last match moved off it:

| Key | Was | Now (deck's six-run mean) |
|---|---|---|
| 3.0 Vera | mitsurugi (50) | k9-vanquish-soul (64) |
| 4.1 Isamu | mitsurugi (50) | blitzclique (62) |
| 6.0 Juniper | mitsurugi (50) | blitzclique (62) |

Seed 3 was then run again on this table (both gate decks, 16 duels each): 3.0 Vera 62 / 62 (62), 4.1 Isamu 43 / 81 (62),
6.0 Juniper 43 / 75 (59). All three are in their band. The other rows repeated their seed-3 results.

*The final table by band* (mean of the rows' six-run deck means):

| Band | Target | Mean | Rows |
|---|---|---|---|
| Beginner | 58-65 | 60 | 12 |
| Novice | 58-65 | 60 | 12 |
| Intermediate | 52-60 | 52 | 12 |
| Advanced | 52-60 | 51 | 12 |
| Expert | 48-55 | 50 | 16 |
| Master | 45-52 | 49 | 15 |
| Gauntlet | 45-50 | 42 | 4 |

**Rows left outside their band, on purpose:**
- Own decks ("same" rows; a champion lap shouldn't field a softer deck than lap one): 15.2 Celeste `angelechy` (41),
  20.3 Lucan `chaos-ritual` (35), 16.2 Maris and 17.3 Zia and 18.0 Coralie `tearlaments` (41).
- Owner decisions: 21.1 Rafael `chaos-ritual` (35), 21.2 Coralie `tearlaments` (41), 21.3 Kelda (44). They put the
  Gauntlet's mean at 42, under its 45-50.
- A circuit's last match kept hard: 2.2 Vera `mitsurugi` (50), 3.2 Hollis and 5.3 Ione `light-and-darkness` (46),
  4.3 Nerio `branded-despia` (48), all under the 58-65 of their bands.
- A little over, inside the measuring error: `thunder-dragon` (69) and `spright` (67) in Beginner and Novice;
  `dark-magician-chaos-ritual` (60) on five Expert and Master rows; 20.0 Jolt `blitzclique` (62).
- A little under: `light-and-darkness` (46) and `kashtira` (48) rows in Intermediate and Advanced (52-60).

*The gated No Limits rows (seed 1 only, 16 duels with each gate deck, about ±9):* `nl-snake-eye` 50 / 43 (47);
`nl-vanquish-soul` 43 / 75 (59); `nl-branded` 37 / 25 (31), left as it is by decision 6 and listed as out of target.

*Tag Cups (seed 1, `--wall-study --ngplus --pool all`, 16 duels an option, 15 options a row; one seed, about ±12).*
"Champion partner" is the mean of the options with a champion partner; "own deck" is the best option with the stand-in's
own deck rather than a loaner.

| Row | Their decks | Best | Own deck | Champion partner |
|---|---|---|---|---|
| Card Shop Tag Night 1 | k9-vanquish-soul + spright | 100 | 68 | 85 |
| Card Shop Tag Night 2 | thunder-dragon + bystial-dragon-link | 93 | 56 | 79 |
| Card Shop Tag Night 3 | mitsurugi + light-and-darkness | 75 | 37 | 52 |
| Novice 1 | spright + thunder-dragon | 100 | 50 | 75 |
| Novice 2 | mitsurugi + radiant-typhoon | 81 | 62 | 64 |
| Novice 3 | branded-despia + tenpai-dragon | 87 | 75 | 77 |
| Intermediate 1 | thunder-dragon + light-and-darkness | 81 | 68 | 72 |
| Intermediate 2 | bystial-dragon-link + spright | 93 | 93 | 89 |
| Intermediate 3 | k9-vanquish-soul + tenpai-dragon | 87 | 62 | 70 |
| Advanced 1 | light-and-darkness + branded-despia | 81 | 50 | 56 |
| Advanced 2 | kashtira + mitsurugi | 93 | 81 | 85 |
| Advanced 3 | dark-magician-chaos-ritual + k9-vanquish-soul | 87 | 56 | 75 |
| Expert 1 | kashtira + branded-despia | 93 | 56 | 70 |
| Expert 2 | dark-magician-chaos-ritual + ryzeal | 75 | 56 | 64 |
| Expert 3 | sacred-beast + angelechy | 75 | 37 | 56 |
| Fall Format 1 | kashtira + dark-magician-chaos-ritual | 81 | 81 | 73 |
| Fall Format 2 | angelechy + light-and-darkness | 75 | 43 | 43 |
| Fall Format 3 | ryzeal + branded-despia | 68 | 31 | 54 |
| Master 1 | kashtira + branded-despia | 81 | 43 | 62 |
| Master 2 | tearlaments + kashtira | 81 | 37 | 47 |
| Master 3 | chaos-ritual + branded-despia | 62 | 37 | 35 |

**No Tag Cup row was changed.** The early rows are easier than the circuits' target with a champion partner and a
strong deck (Tag Night 1 and 2, Novice 1 and 3, Intermediate 2, Advanced 2), and Master 3 is hard. A pair's result
doesn't follow from its two decks' single-duel means (`kashtira` + `mitsurugi`, two decks near 50, gave 85), so a swap
can't be chosen from the deck table; each one needs its own seven-hour run. That tuning is a follow-up.

**What is measured and what isn't.** Every circuit deck has six runs. A row's own figure is one or two seeds (32 duels,
about ±9) and for a swapped row it is the deck's mean in other characters' hands, which the runs show is the same thing
within error. The stand-in is the harness's planner with two champion decks; a person may do better or worse. The gated
rows and the Tag Cups have one seed.

**Coin-toss tips.** Seed 3 wrote champion-lap toss keys to a scratch file. They are from 16 duels a deck (the first
lap's are from 64) and were not merged into `campaign/toss-advice.txt`; `--wall-study --ngplus --write` was not run. In
a champion lap the coin toss and "Stuck?" show no measured tip for the champion decks.

**Engine.**
- **Review fix, cycle 0 migration:** `Circuits.MigrateChampion` writes a prize key at cycle 0 only for a circuit cleared
  now or whose own clear scene was seen. The "every circuit up to the furthest" fill is for cycle >= 1 only. A save that
  cleared the Gauntlet before the October circuits were added keeps their first-lap pay.
- **Review fix, recipes:** a win counts toward a recipe only when the deck the match plays on this save is the recipe's
  deck (`RecipeBook.Wins`, `Circuits.DeckAsPlayed`), so a champion-deck win unlocks no first-lap recipe. When a New Game+
  save without the mark clears the Gauntlet, `Circuits.Record` keeps the recipes open at that moment before it writes the
  mark.
- `Profile.NewGamePlus()` without circuits removes `prizes:2026-12`, so the next load's migration restores the recipes.
  With circuits it keeps them first (`Circuits.KeepRecipes`). It also marks every `guesttag:` win as a paid guest tag
  prize, as it did for `guest:`.
- `MigrateChampion` uses the static `Circuits.ClearScenes` and `CupClearScenes` lists (no `Story` at hand when `Migrate`
  runs). `--champions-test` checks them against `story.txt`.
- Guests can be tag partners. A guest with no circuit or Tag Cup match has no champion deck: it keeps the first-lap bond
  line and skill. `TagPartners.Playing` and `Bond` take no `Circuits`, so they ask `Circuits.HasChampionDeck`, a
  process-wide set the `Circuits` constructor fills when circuits load.
- `Guest.PrizeOnce` stays in the file format and is read by nothing: `GuestList.PrizeDue` reads `guestprize:` and
  `guestprizetag:` for every guest.
- The first-win label outside a champion lap is "(first win, prize already paid)" (`Circuits.WinPart`).
- The `champions` story trigger is documented in `Story.cs`.

**Harness.**
- `--champions-test [--break <step,...>]`: ten steps, 15 `--break` names (`ChampionsTest.Breaks`). Also a section of
  `--campaign-test`.
- `--circuit-study --ngplus [--nolimits]` and `--wall-study --ngplus [--nolimits]`. `--nolimits` needs `--ngplus` and
  refuses `--write`. In a champion lap `--era-limited` uses the Gauntlet's list. `--wall-study --ngplus` plays every Tag
  Cup and none of the guest walls (Seraph's are the first lap's only), and adds the champion partner option.
- **Spec trap 12 was wrong.** `Playbooks.ForDeck("nl-branded")` is null. No Limits decks resolve their playbook through
  their `#recipe` note (`Playbooks.RecipeOf(deck)`), as the duel seats them. `--champions-test` step 9 and both studies
  do the same.
- `--arbitrage --only Champions` (`Arbitrage.Champions.cs`): C1 the early farm 50 times, C2 three champion laps against a
  ceiling of 80,000 DP and exactly 47 clear tokens, C3 no sink touched and the ledger balances.
- `ClimbTest` steps 7 and 7c ignore the champion migration's key families (`prizes:`, `prize:`, `tagprize:`,
  `recipekept:`, `guestprizetag:`, `champion`). `--champions-test` asserts those instead.
- `CampaignTest` changes: the `champions` trigger is allowed; the New Game+ guest step reads a rematch (150 DP) for a
  guest beaten before; step 3b reads every guest's prize once per save.

**Unity.**
- One shared save load path, `CampaignState.LoadSave`, used by the launch and by the check (`DebugLoadSave`).
- `-championscheck` refuses a `-mods` that isn't a fresh scratch folder (none given, one of the game's own, or one that
  already holds a save). A `-championssave` file may not be inside `-mods` or be its save.
- No live-duel resume path exists: a live duel is settled as a loss on relaunch, so nothing was needed there.
- The Tag Cup panel has no champion caption (only the circuit panel has one).
- QA play's tag stand-in reads its advice through `AdviceKey`.
- A gated No Limits build is never cloned into a deck of yours (`CampaignState.IsNoLimitsBuild`).

**Data.**
- 104 `ngplus:` lines (83 circuit matches, 21 Tag Cup matches), 22 `ngfinalline:` lines and 14 `ngline:` lines (two
  for each of seven bands). The four gated rows carry their `| nolimits` suffix.
- Seven scouting entries; three carry a `turn:` line (`dark-magician-chaos-ritual`, `chaos-ritual`, `blitzclique`).
- The `champions-circuit` scene is in `story.txt`; the `guests.txt` header and the `circuits.txt` header describe the new
  rules.

**Accepted edges (generous to the player).**
- A save at cycle >= 1 from before the `guestprize:` marks is paid a beaten guest's prize once more.
- On a cycle-0 save, a circuit with no clear scene and no wins stays prize-due.
- A save taken back to an older build and forward again could be paid a prize twice (older builds are unsupported).

## 13. Not verified

As of 2026-12-01, after the build, both reviews, the Evidence pass and the measurement.

- **The app on the final deck table.** The app checks (`-championscheck` and the campaign, climb, tag, final, ladder,
  road and alley checks) ran on the build before swap rounds 2 and 3. Those rounds change only which deck a `ngplus:`
  line names; the four harness checks were rerun on them, the app checks were not.
- **Rows after a swap** carry the deck's mean from other rows, not a run of their own, except where a later seed covered
  them (see "As built", Measurement). Tag Cup rows and the gated No Limits rows have one seed. No Tag Cup row was tuned.
- **A person's win rate.** Every figure is the harness's stand-in with `kashtira` or `tearlaments`. Nobody played a
  champion lap by hand, start to end.
- **Champion-lap toss and "Stuck?" tips** were not written (see "As built").
- **The totals** in section 3 are arithmetic, held to a ceiling by `--arbitrage --only Champions`; no full champion lap
  was played in the app to its natural end.
- **Old saves:** two were tested on copies (the owner's at cycle 0, a QA save at cycle 1). Other shapes of old save
  are covered by the tests' made-up saves only.
- **Screens:** checked at 1280x720 on the Mac. Not checked: 1920x1080, Windows. Known and not fixed: the champion bond
  line is tight against the portrait on the Tag Cup panel; a gated versus card reads "(2026, uncut) (2026)"; rows 1
  and 3 of a four-match circuit share an `ngline:`.
- **Character fit:** `win:` and `lose:` lines and blurbs still describe first-lap decks.
- **Unity-only mutants:** the Evidence pass broke the engine and the data (14 mutants, all caught); it did not break
  the Unity code to see `-championscheck` fail, beyond the three rows the second review made real.
- Audio is never heard: every check runs muted.
- `-alleycheck` fails 4 rows on this build and on the commit before it (JAK-58), unrelated to this ticket.
