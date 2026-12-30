# Secrets refresh (JAK-60), 2026-12-29

Brings [SECRETS-SPEC-2026-12-01.md](SECRETS-SPEC-2026-12-01.md) up to date with the code at `507fd4a`. Read this page first,
then the spec. Where they differ, this page wins; where this page and the code differ, the code wins. No game code or data was
changed for it. The owner's 13 decisions of 2026-12-01 stand.

**In short.** All 40 triggers can still be built. 36 stand as written, 4 need a small change (19, 21, 31, 40), none has stopped
making sense. The four Scorebook faults are all still there. Two problems the old spec doesn't cover would break a rule: found
secrets would count toward a weekly that pays DP, and Old Timers' Night would give away a recipe on old saves.

Short names: `Camp/` = `src/Ygo.Engine/Campaign/`, `UI/` = `unity/Assets/Scripts/`, `Harness/` = `src/Ygo.Harness/`,
`Acc` = `Camp/Accomplishments.cs`. Line numbers are those of `507fd4a`. "new" = nothing there yet; the old spec designs it.

## 1. The 40 secrets

"Stands" = trigger, reward and hint can be built as the old spec has them. Conditions are read in `Acc:863` (`Met`) unless a
row says otherwise. Every entry goes in `campaign/accomplishments.txt` as `hidden:` (parsed at `Acc:398`).

### S1: duel secrets (14)

| # | id | Trigger as designed | Verdict | Hook today | Change or note |
|---|---|---|---|---|---|
| 1 | `second-cup` | `won lostrun>=1` | Stands | `Camp/Profile.cs:942` `LossStreaks`, `:950` `NoteResult` | Read the run before `NoteResult` clears it. The Weekend Cup's final is best of three on one key (`Camp/WeekendCup.cs:733`): losing game 1 and winning game 2 counts. Fine as is |
| 3 | `plain-truth` | `won monsters>=5 monsters==normalmon extrakinds==0` | Stands | duel facts, `Camp/DuelStats.cs`; `extrakinds` has shipped | The key-to-key comparison (`monsters==normalmon`) is new |
| 4 | `fortress` | `won vs:old-gus attacks==0` | Stands | `DuelStats.cs:112`, `:278` | Gus now plays `classic` (Rookie Cup) and `classic-2011` (Town), `campaign/circuits.txt:68`, `:83`. The old note says zombies: out of date |
| 7 | `keychain` | `won vs:vera finisher:sig:vera` | Stands | `Camp/CardUnlocks.cs:321` `SignatureOf`; `Tally.FinisherCode` | `finisher:` is new |
| 8 | `patience-weapon` | `won finisher:sig:hollis` | Stands | as 7; probe P2 passed | Its spread `office-hours` needs `Harness/AlbumTest.cs` changed (section 4, P6) |
| 9 | `exact-change` | `won exact==1 lasthit<=1000` | Stands | `DuelStats.cs` (new values) | Keep `exact`, `lasthit` and `endlp` out of `DuelStats.Keys`: `Acc:1104` adds every key to the day's totals |
| 10 | `one-to-spare` | `won endlp==1` | Stands | as 9 | |
| 11 | `stubborn` | `won lostrun>=5` | Stands | as 1 | |
| 12 | `thousand-cuts` | `won bighit<=500 dealt>=8000` | Stands | duel facts already read | |
| 13 | `first-page` | `won vs:old-gus seen:gift-ines` | Stands | scene `gift-ines` in `campaign/story.txt` | `seen:` is new |
| 14 | `sixty-cards` | `won vs:ines decksize==60 found:first-page` | Stands | `DuelContext.MainDeck` | `decksize`, `found:` are new |
| 15 | `last-line` | `won tag vs:ines partner:goat-control found:sixty-cards` | Stands | tag context `UI/DuelController.cs:7467`; guest tag `campaign/guests.txt:15`; `CardUnlocks.cs:443` `GiveKeepsake` | `partner:`, `keepsake:` are new |
| 16 | `four-hours` | `won vs:goat-control turns>=30` | Stands | duel facts already read | Easier than it was: Wren's circuit deck is now `stall-burn` (`circuits.txt:223`), about 18.6 turns a duel against 13.9 |
| 24 | `overkill` | `won bighit>=20000` | Stands | duel facts already read | Pays one token; candidate for a swap (section 2) |

### S2: counters, decks and looks (13)

| # | id | Trigger as designed | Verdict | Hook today | Change or note |
|---|---|---|---|---|---|
| 2 | `plays-it-out` | career `sinceconcede` 15 | Stands | `Acc:623` `AfterDuel`; hint in `UI/BoardView.Concede.cs:36` | |
| 5 | `first-dragon` | `won boss finisher:sig:rookie-ryo` | Stands | circuit context `UI/DuelController.cs:7537` | `boss` is new |
| 6 | `still-starts` | `won finisher:sig:tink lowlp<=1000` | Stands | as 7 | Back needs `opens: secret` (P7): `Camp/Road.cs:315-330`, `Camp/Souvenirs.cs:27` |
| 17 | `no-retreat` | `won vs:brask attacks>=10` | Stands | `DuelStats.cs:112` | Back as in row 6 |
| 18 | `lend-a-hand` | career `assists` 5 | Stands | `Acc:623`; `YouFinished` | |
| 19 | `out-of-the-box` | `won own boxdeck mode:locals,bracket` | **Needs change** | `mode:` lists have shipped (`Acc:452`, `:882`); decks in `decks/recipes/starters.txt`, `structure.txt` | Use `mode:locals,bracket,weekend`. The Weekend Cup came later and also ends in a bracket. "Win a bracket duel" would read as broken there. Owner decision 3 |
| 20 | `mirror` | `won mirror>=20` | Stands | context builder `UI/DuelController.Career.cs:64` | Their main deck must be added to the context |
| 21 | `gem-finish` | `won gemfinish` | **Needs change** (hint only) | slab in `Profile.cs` `CardCopy.Slab`; hint in `UI/GradingDeskScreen.cs:94` `Say` | `Say` already writes "Odile:". Drop it from the hint line or it prints twice |
| 22 | `top-of-the-deck` | `won seen:penny-lost usedorplayed:code:40640057>=1` | Stands | `DuelStats.cs:37` `Plays`; probe P3 | The new `Used` count is needed: `Plays` stays 0 when Kuriboh is used from the hand |
| 23 | `after-you` | career `choosesecondwins` 10 | Stands | `UI/DuelController.Toss.cs:25` `TossKind` | Count `Won`, and `Series` when you choose. First Light is its own kind and never counts as a won toss |
| 25 | `whisperer` | `won own deckrun>=10` | Stands | `Acc:623` keeps a deck hash; hint in `UI/DeckEditor.Bar.cs:253` `SaveTipBody` | The old spec names `DeckEditor.cs`; the code has moved |
| 26 | `kits-binder` | `won tag partner:kit partnerduels>=25 seen:kit-own-deck` | Stands | `Career.Partners` (`Acc:640-665`); `Camp/TagPartners.cs:29` `KitOwnDeck`; `Camp/RecipeBook.cs:64` | Kit's deck has shipped. Its price needs a Master rule: `Camp/DeckAccess.cs:159` gives unknown decks 300 |
| 27 | `rookie-again` | `ngplus won own vs:rookie-ryo starterdeck` | Stands | `Profile.cs:1202-1215`; `decks/recipes/starters.txt` | |

### S3: screen events (2)

| # | id | Trigger as designed | Verdict | Hook today | Change or note |
|---|---|---|---|---|---|
| 28 | `ring-the-bell` | `event:bell seen:finale` | Stands | chalkboard `UI/CampaignScreen.Alley.cs:97`; finale `:249` | A gamepad must reach the bell: add it to the focus order in `UI/CampaignScreen.Pad.cs` |
| 29 | `twice-on-purpose` | `event:lessonagain` | Stands | `UI/DuelController.cs:2959` `FinishChainLesson`; `Camp/ChainLessons.cs:118` (three lessons) | |

### S4: the week (8)

| # | id | Trigger as designed | Verdict | Hook today | Change or note |
|---|---|---|---|---|---|
| 30 | `early-delivery` | `event:shopbuy:pick on:mon day.duels==0` | Stands | `UI/ShopScreen.cs:385` `GusPick.Buy`; `DuelsToday` (`Camp/GameCalendar.cs`) has shipped | `on:` is new |
| 31 | `signed-for` | `won vs:bryony` | **Needs change** (her profile) | `Camp/Guests.cs:180`, `:247`; new `personalities/bryony.profile` | The spec's `skill: 0.95` breaks "CPUs play at full strength", and `Harness/FullStrengthTest.cs:57` fails it. Write `skill: 1.0`. Her deck: owner decision 1 |
| 32 | `return-address` | `event:postcard on:mon found:signed-for` | Stands | `UI/CampaignScreen.RoadLog.cs:112` `RoadPlay.TakeBoon`; `campaign/road.txt:242` | |
| 33 | `throwback` | `on:tue won own deckage>=10` | Stands | `PrintingIndex.FirstYear` (`src/Ygo.Engine/Data/Printings.cs:238`) | Its spread `the-shoebox`: 10 of 10 slots can be had in 2012 (P6) |
| 34 | `trade-night` | `on:wed won own decksigs>=3` | Stands | `CardUnlocks.cs:321` | |
| 35 | `homework` | `on:thu won firsttry scouted` | Stands | Scout clicks: `BracketScreen.cs:98`, `CampaignScreen.cs:63`, `CampaignScreen.Ladder.cs:213`, `DuelController.Road.cs:46`, **`WeekendScreen.cs:41`** | The last is new since the spec. All reach `CampaignScenes.cs:493` `ShowScoutReport`: one note there covers every button |
| 36 | `ryos-night` | `on:fri won tag partner:rookie-ryo youfinished==0` | Stands | tag context `DuelController.cs:7467` | |
| 38 | `by-the-window` | `on:sun won turns>=20 vs:old-gus,hollis,goat-control` | Stands | duel facts already read | Hollis and Wren both play `stall-burn` now, so 20 turns is common. The `vs:` list is new |

### S5: the big week (3)

| # | id | Trigger as designed | Verdict | Hook today | Change or note |
|---|---|---|---|---|---|
| 37 | `counter-fresh` | `on:sat won bigevent tpack` | Stands | `Acc:875` `bigevent`; `DuelController.Career.cs:89`; `Camp/TournamentShelf.cs` | The Weekend Cup title also sets `BigEvent` (`DuelController.Weekend.cs:222`) but is won on Sunday. Swap proposed in section 2 |
| 39 | `all-week` | `won week.windays>=7` | Stands | `Acc:899` already reads it for duel entries | No engine work left |
| 40 | `old-timers` | `found:fortress found:first-page found:four-hours found:throwback` | **Needs change** (hint, and the cup it opens) | follow-on check is new; cup in section 5 | The hint says "Wren and Ines were both in today". Regulars now keep hours; both are in only in the afternoon. Give the pool `at: afternoon`, or cut that sentence |

## 2. What the new features break or offer

### Breaks to fix in the build

1. **Secrets would indirectly pay DP.** `Acc:684` adds every met duel entry to `metDuel`, and `:719` puts them in the week's
   set. Variety Show (`campaign/accomplishments.txt:503`, five different accomplishments, 300 DP) would count hidden ones.
   Skip hidden entries at `:684`. S1.
2. **A career secret with a poster would raise "first trophy"** (`Acc:1198` `TrophyReached`). None has one today. Skip hidden
   entries anyway. S1.
3. **The old-save back-fill** (`Acc:1236`) must skip hidden entries (decision 6: nothing on load). S1.
4. **New save lines need registering.** `secretrun`, `secretdry`, `secretlesson` and `secretlog` must be added to
   `KeysWithoutIds` (`Camp/CardRenumbers.cs:212`). The old spec predates that list. If any line comes to hold a card id it
   goes in `IdFields` (`:184`) instead.
5. **Shop voice merging.** `campaign/shop-hours.txt` is merged into the shop's lines (`Camp/ShopVoice.cs:263-283`). The new
   `hint:`, `found:` and `unfound:` pool fields must be copied there or they are lost.
6. **Old Timers' Night leaks a recipe** to old saves (section 5). S5.

Checked and not a problem: Overtime and Close up leave `day.duels==0` right; First Light can't be mistaken for a won toss;
the Road's Capsule and Weekend duels each have their own mode.

### Candidate swaps (proposals only; the count stays 40)

| # | New secret | Replaces | Why it is better | Cost |
|---|---|---|---|---|
| A | **Fresh Off the Counter, on Cup Saturday**: `on:sat won mode:weekend tpack`. Win a Weekend Cup round on Saturday with a card from today's Tournament Pack in your deck | 37's trigger (same id, name, title, hint) | Saturday is now the Cup's day. The old trigger is post-game and leaves out the one big event a player expects on a Saturday. The Cup opens after the Rookie Cup (`campaign/weekend.txt:36`) | None: `mode:weekend` works today |
| B | **Last One Out**: win a duel started in the Late slot, in Overtime | 35 `homework` | The new part of the day has no secret. Homework is mostly bookkeeping and needs a saved scout log | The duel's start slot must be stamped on the live duel (DAYTIME-SPEC trap 15.12); not built. About the same work as Homework |
| C | **Straight From the Tape**: `won mode:capsule normalmon>=3`. Win a Time Capsule duel after playing three Normal Monsters | 24 `overkill` | Overkill repeats what the public Heavy Hitter line rewards. The Capsule has no secret. Pays the same single token | None: both conditions exist. The number 3 is a [PLACEHOLDER] |

Looked at and left out. Grading Desk (a "sure by" landing) and an Album page: both amount to "spend more", which decision 11
rules out. A Road secret: Return Address already covers it, and the Road is post-game. So three swaps, not six.

Recommendation: take A; leave B and C unless you like them more than what they replace.

## 3. The four Scorebook points

All four are still there. None has been fixed.

| # | Fault | Where | Fix in S1 |
|---|---|---|---|
| 1 | Secret scenes never play: every `accomplish:<id>` event is dropped | `UI/CampaignState.Career.cs:103-104` `CareerEvents`, used at `:92`, `:118` and `UI/DuelController.Career.cs:105` | Let hidden entries' events through |
| 2 | The results badges name a secret as soon as it is met, repeats too | `UI/CampaignScenes.cs:1310-1323` `BadgesOf` | One unnamed seal for new finds; nothing for repeats |
| 3 | The "Accomplished" card merges in secret names, titles and posters | `UI/CampaignState.Career.cs:191-220` `CareerCards` | Leave hidden entries out; they get the Found card |
| 4 | The Locker's Titles tab lists every locked title, with a hint naming its entry | `UI/CampaignScreen.cs:999-1007` `TitleGrid`; `CampaignState.Career.cs:256-263` `TitleHint` | List a hidden entry's title only once owned |

Beside them: the Scorebook's group counts and headers would include found secrets (`UI/ScorebookScreen.List.cs:41`, `:87`,
`:93`); skip them. The "Found N secrets here" row is already built (`:104-109`). A poster's "seen" key is written only for
career tiers (`Acc:1189-1192`), so a duel secret's poster needs it written when granted.

## 4. The probes

The old spec's list (its section 15) holds eight, P1 to P8. Harness build: `build/bin/secrets-refresh`.

| Probe | Result | Output |
|---|---|---|
| P1 scenes blocked by `CareerEvents` | Confirmed by reading | Section 3, point 1 |
| P2 Wave-Motion Cannon credited as finisher | **Yes** | 150 seeded CPU duels, `stall-burn` with 2 more Cannons: 103 wins, 454 activations, 7 wins finished by it, `FinisherCode` 38992735 and kind Effect each time. 8 other wins had no finisher (code 0): such a win can't meet a `finisher:` secret |
| P3 Kuriboh's hand effect seen as yours | **Yes** | 30 scripted duels: 21 activations from the hand with code 40640057, in 16 duels. `Plays[Kuriboh]` stayed 0 |
| P4 a conceded first loss plays `first-loss` | **Needs the app** | Read only: `Camp/Story.cs:267` `LossEvents` does not look at how the duel ended, so it should play |
| P5 Tournament Packs in the data | **Yes** | `--calendar-test --tournament`: 107 passed. Every shop year 2005-2026 has a set (TP7 to UP02), 250 to 900 DP |
| P6 Album spreads | **Obtainable; the test needs work** | Scratch data. `the-shoebox` in 2012: 10 of 10. `office-hours` in 2005: 6 of 8; the other two fail only because `AlbumTest`'s `CardOk` doesn't know `type:normal` and `type:effect`. Its `OpenYear` can't date a spread opened by an `accomplish:` scene, and it hard-codes the launch spreads. `hidden: yes` isn't parsed yet, so it wasn't tested |
| P7 secret souvenirs in `road.txt` | **Refused today, as expected** | `line 313 (souvenir): opens "secret still-starts" is not "kitwins N", "clear N", "runs N" or "-"`. `--road-test`: 92 passed, 1 failed. `--road-check` lists the problem but still exits 0: don't rely on its exit code. Counts of backs and tints broke nothing |
| P8 Old Timers' Night win rates | **Measured, both laps** | Below |

P8: `--wall-study --every-wall --only "Old Timers" --games 40 --seed 1`, every seat at skill 1.00. `--only` does filter by a
Tag Cup's name, but the cup needs `--every-wall` too.

| Match | Best, first lap | Best, champion lap | Best without a `kashtira` or `chaos-ritual` deck on your side | The spec guessed |
|---|---|---|---|---|
| 1 `kozmo` + `k9-vanquish-soul` | 80% | 80% | 32% | 55-70% |
| 2 `radiant-typhoon` + `kashtira` | 72% | 90% | 25% | 45-60% |
| 3 `chaos-ritual` + `eldlich` | 57% | 57% | 37% | 35-50% |

The best results lean on those two decks. The late circuits seat both (`circuits.txt:371`, `:405`), so a player who has beaten
those rivals can have them; the study assumes you do. So the cup is fair with top decks and hard without them. In a champion
lap you can also bring a champion as your partner, which makes match 2 easier. 40 games an option is about plus or minus 15
points.

Baselines on today's data, all passing: career 115, calendar 106, champions 44, road 95, weekend 95, daytime 80, renumber 66,
campaign, texts-check, album, road-check. `--arbitrage` in full: exit 0.

**Left for the app:** P4; whether an equipped back shows in a duel (section 6); the bell's hit area and gamepad focus.

## 5. The hidden Tag Cup

- **The decks:** all six exist in `decks/history/` and are rated: `kozmo` 1613, `k9-vanquish-soul` 1673, `radiant-typhoon`
  1674, `kashtira` 1828, `chaos-ritual` 1896, `eldlich` 1764.
- **Where it sits:** `campaign/circuits.txt` has seven Tag Cups (lines 434-511). Add it **last**, as the eighth, with
  `after: Golden Age Championship`: saved keys go by position. By prize, 3,800 is below the Expert cup (5,000) and the Master
  cup (7,000); by strength it lies between them. That is decision 13; it stands.
- **Totals:** 104 matches and 47 clear tokens today. With the cup on scratch data: **107 and 48**, in the first lap and in each
  champion lap. A champion lap paid 49,060 DP. The old spec's figures hold.
- **Why Gus plays `eldlich`:** the spec's reason, "zombies at the Town Tournament", is no longer true. The deck still suits the
  Fortress; only the comment changes.
- **Time:** the cup costs 2 on a Sunday and so does the Weekend Cup's top cut. A day holds 4, so both fit.
- **Full strength:** the six seats are existing characters, all at skill 1.0.

**It leaks a recipe.** With the cup in the data, `--champions-test` and `--campaign-test` fail the migration check with an extra
`recipekept:brask|k9-vanquish-soul`: anyone who has beaten Brask gets that recipe on load, before finding anything.
`RecipeBook.All` (`Camp/RecipeBook.cs:64`) must skip hidden cups, for good and not just until found: the spec wants no new
recipe row. The old spec says `ChampionsTest.cs` needs no edit; that is true only once this is in.

Other places that must skip or hide it: `CardUnlocks` deck pools (about line 290) and `MeetCircuit` (`:345`), `Story.cs:390`
(`open:`), `Posters.cs:203`, `CampaignState.Calendar.cs:114` and `:190`, `CampaignState.cs:209`,
`CampaignScreen.cs:156`, `:1631-1640` and `:3275`, `DuelController.Scouting.cs:261`. The gate itself is
`Profile.cs:2644` `IsTagCupOpen`. It also opens a cup once any of its matches is won, which is harmless here.
`TagPartners.cs:86` needs no change: it reads only matches you have won, so Tink can bring `kozmo` as your partner after you beat it.

Tests to change with it: `Harness/Arbitrage.Champions.cs:78` (47 to 48, its message at `:77` and comment at `:13`) and
**`Harness/CampaignTest.cs:78`** (7 Tag Cups to 8), which the old spec doesn't list.

## 6. Rules that bind the build

| Rule | What proves it |
|---|---|
| No secret pays DP | `Acc:229` refuses `dp:` on a hidden entry. Also fix break 1 in section 2 |
| Every DP change goes through `Profile.Spend` / `Earn` | `Harness/LedgerCheck.cs`. `Acc:1203` `Grant` must not call either for a secret. Bryony and the cup pay through the existing `Guests.Record` and `RecordTag` |
| Nothing DP-positive | `--arbitrage` (exit 0 today); add `Arbitrage.Secrets.cs` |
| Old saves load | Unknown lines are ignored (`Profile.cs:1700-1712`); a save with nothing found writes no new line. Any new line is in `IdFields` or `KeysWithoutIds`: `--renumber-test` |
| Nothing granted on load | Skip hidden entries in `Backfill` (`Acc:1236`) |
| CPUs at full strength | `Harness/FullStrengthTest.cs:57`: every profile, so Bryony too |
| Original characters, no real people | `CLAUDE.md`, Content rule. No "Bryony" or "Tumbrel" exists in the repository; only the project was searched, not real people |
| Nothing of Konami's authored by us | `CLAUDE.md`, Card references. Rewards name card ids and show through the card view. No card pictures |
| All-ages | `CLAUDE.md`. No automatic check: the owner reads the lines. The spec's lines hold nothing that breaks it |
| Files keep LF; no `bin/` or `obj/` under `src/` | `CLAUDE.md` |

New scenes play on a drawn backdrop (`Camp/Story.cs:402` `StoryPlaces`). A secret's scene may name a `place:`; `--campaign-test` refuses
an unknown one. The bell scene should name the alley.

**Card backs.** Every character now has a card back. Your equipped Road back is drawn over it on your own cards
(`UI/CardView.cs:538`), unless the player has imported a back of their own. So the secret backs work as designed; this was
read, not seen.

## 7. Build plan

**Re-cut to four stages.** S3 is small, and S4 needs S3's `Raise` and shares its files, so build them together. The calendar and
its `DuelsToday` have shipped, so nothing waits any more. Already done: `mode:` lists, `bigevent`, `extrakinds`,
`week.windays`, `DuelsToday`, `day:` and `at:` pool gates, `WeekdayOverride`, the "Found N secrets here" row.

Within a stage, no two parts own the same file. Stages run one after another: `Accomplishments.cs`,
`accomplishments.txt`, `story.txt`, `shop.txt` and `SecretsTest.cs` are in all of them. Marks: **[SB]** shared with the
Scorebook, **[CAL]** shared with the calendar.

**No stage needs `MenuScreens.cs` or `UiTheme.cs`.** Keep the seal's colours in `SecretFoundCard.cs`, not as new theme roles.
Recent commits also touched `ShopScreen.cs`, `Playmat.cs`, `StoryScreen.cs` and `StoryBackdrops*.cs`; of these the build
edits only `ShopScreen.cs` (R2 on). Before starting D or E, check that nobody has uncommitted work in their files.

### R1 = S1 (14 secrets, the Scorebook fixes)

| Part | Files |
|---|---|
| A engine | new `Camp/Secrets.cs`; `Acc` **[SB][CAL]**, `DuelStats.cs` **[SB][CAL]**, `Profile.cs` **[SB][CAL]**, `Keepsakes.cs`, `ShopVoice.cs` **[CAL]**, `Spreads.cs`, `Story.cs`, **`CardRenumbers.cs`** (added), `src/Ygo.Engine/Audio/Sfx.cs` |
| B data | `campaign/accomplishments.txt` **[SB][CAL]**, `story.txt`, `shop.txt` **[CAL]**, `spreads.txt` |
| C harness | new `SecretsTest.cs`, `Arbitrage.Secrets.cs`; `Program.cs`, `Arbitrage.cs`, `CampaignTest.cs`, `CareerTest.cs` **[SB]** (it asserts 29 duel entries and 0 hidden, `:257-265`), **`AlbumTest.cs`** (added), **`RenumberTest.cs`** if a line needs a case |
| D Unity, results | new `CampaignState.Secrets.cs`, `SecretFoundCard.cs`; `CampaignState.Career.cs` **[SB]**, `CampaignState.cs` **[CAL]**, `CampaignScenes.cs` **[SB]**, `CampaignScreen.cs` **[SB][CAL]**, `AlbumScreen.Spreads.cs`, `DuelController.cs` **[SB][CAL]** |
| E Unity, Scorebook | new `DuelController.SecretsCheck.cs`; `ScorebookScreen.List.cs` **[SB][CAL]**, `ScorebookScreen.Career.cs` **[SB]**, `DuelController.DevMode.cs` |

Harness: `--secrets-test`, `--career-test`, `--calendar-test`, `--campaign-test`, `--texts-check`, `--album-test`,
`--renumber-test`, `--arbitrage`. App: `-secretscheck`, `-careercheck`, `-scorebookcheck`, `-campaigncheck`,
`-rewardscheck`, `-albumcheck`, `-layoutcheck`, `-tagcheck`, `-weekendcheck`.

### R2 = S2 (13 secrets, backs, Kit's recipe)

| Part | Files |
|---|---|
| A engine | `Acc` **[SB][CAL]**, `DuelStats.cs` **[SB][CAL]**, `Secrets.cs`, `CareerStats.cs` **[SB][CAL]**, `ShopVoice.cs` **[CAL]**, `RecipeBook.cs`, `DeckAccess.cs`, `Road.cs`, `Souvenirs.cs` |
| B data | `accomplishments.txt` **[SB][CAL]**, `story.txt`, `shop.txt` **[CAL]**, `alley-voice.txt`, `road.txt` |
| C harness | `SecretsTest.cs`, `Arbitrage.Secrets.cs`, `CareerTest.cs` **[SB]**, `RoadTest.cs` (`opens: secret`) |
| D1 Unity, duel side | `DuelController.Career.cs` **[SB]**, `DuelController.Toss.cs` **[CAL]**, `BoardView.Concede.cs`, `DeckEditor.Bar.cs` |
| D2 Unity, screens | `GradingDeskScreen.cs`, `RecipeBookScreen.cs`, `CampaignScreen.cs` **[SB][CAL]**, **`CampaignScreen.RoadStand.cs`** (added: it draws the stand), `ShopScreen.cs` **[CAL]**, `CampaignState.Secrets.cs`, `DuelController.SecretsCheck.cs`, `DuelController.DevMode.cs` |

Harness: as R1 (without the album), plus `--road-test`, `--road-check` (read its text), `--deckbuilding-test`.
App: as R1, plus `-roadcheck`, `-shopcheck`, `-pickcheck`, `-gradecheck`, `-firstlightcheck`, `-characterbackcheck`,
`-editorcheck`.

### R3 = S3 + S4 (10 secrets, Bryony)

| Part | Files |
|---|---|
| A engine | `Acc` **[SB][CAL]** (`Raise`, `on:`, `deckage`), `Secrets.cs`, `Guests.cs` **[CAL]**, `CalendarSchedule.cs` **[CAL]**, `CalendarEvents.cs` **[CAL]**, `GameCalendar.cs` **[CAL]** (only for the `guest:` gate at `StartBlocked`, `:532`) |
| B data | new `personalities/bryony.profile`; `guests.txt`, `calendar.txt` **[CAL]**, `accomplishments.txt` **[SB][CAL]**, `story.txt`, `shop.txt` **[CAL]**, `road.txt`, `spreads.txt` |
| C harness | `SecretsTest.cs`, `Arbitrage.Secrets.cs`, `CalendarTest.cs` **[CAL]**, `CareerTest.cs` **[SB]**, `AlbumTest.cs` |
| D Unity | `CampaignScreen.Alley.cs`, `CampaignScreen.Pad.cs`, `CampaignScreen.RoadLog.cs`, `DuelController.cs` **[SB][CAL]**, `DuelController.Guests.cs`, `CampaignScenes.cs` **[SB]** (the scout note, in one place), `ShopScreen.cs` **[CAL]**, `CampaignState.Secrets.cs`, `SecretFoundCard.cs`, `DuelController.SecretsCheck.cs` |

With the scout note in `ShowScoutReport`, `BracketScreen.cs`, `CampaignScreen.Ladder.cs`, `CampaignScreen.cs` and
`WeekendScreen.cs` need no edit for row 35. The report's `Scout` holds a name (`Who`), not an id, so add the id where the scouts are made.

Harness: as R1, plus `--daytime-test`, `--road-test`, `--road-check`, `--champions-test`. App: as R1, plus `-alleycheck`,
`-padcheck`, `-calendarcheck`, `-daytimecheck`, `-roadcheck`, `-shopcheck`, `-pickcheck`.

### R4 = S5 (3 secrets, Old Timers' Night)

| Part | Files |
|---|---|
| A engine | `Acc` **[SB][CAL]** (`tpack`, follow-ons), `Profile.cs` **[SB][CAL]** (`TagCup.Hidden`, `IsTagCupOpen`), `RecipeBook.cs`, `CardUnlocks.cs`, `Story.cs`, **`Posters.cs`** (added) |
| B data | `circuits.txt`, `calendar.txt` **[CAL]**, `accomplishments.txt` **[SB][CAL]**, `story.txt`, `shop.txt` **[CAL]** |
| C harness | `SecretsTest.cs`, `Arbitrage.Secrets.cs`, `Arbitrage.Champions.cs`, **`CampaignTest.cs`** (added), `CareerTest.cs` **[SB]**, `CalendarTest.cs` **[CAL]** |
| D Unity | `CampaignScreen.cs` **[SB][CAL]**, `CalendarChip.cs` **[CAL]**, `ShopScreen.cs` **[CAL]**, `DuelController.SecretsCheck.cs`, **`CampaignState.cs`**, **`CampaignState.Calendar.cs`** **[CAL]**, **`DuelController.Scouting.cs`** (added) |

Harness: as R1, plus `--champions-test`, `--weekend-test`, and P8 again in both laps. App: as R1, plus `-championscheck`,
`-calendarcheck`, `-shopcheck`, `-pickcheck`.

After each stage: Code Reviewer, one fix round, Evidence Collector on a fresh build, as `CLAUDE.md` says. Each stage also
loads a **copy** of the owner's save: nothing found, no DP change.

## 8. Owner decisions

Recommendation first. The build starts on the first option unless you say otherwise.

1. **Bryony's deck.** Keep `dinosaurs-rage` / give her another structure deck. The spec picked it because no circuit seated it.
   Two matches now do (`circuits.txt:99`, Vera's, and `:265`). It still fits her: her keepsake is a dinosaur.
2. **Bryony's portrait and card back.** Draw both before R3 / ship without. She would be the only character with neither.
3. **Out of the Box in the Weekend Cup (19).** Count it / Locals and alley brackets only. A boxed deck winning a Cup round is
   the same feat.
4. **Fresh Off the Counter (37).** Move it to a Weekend Cup round on Saturday (swap A) / keep "win a big event", which is
   post-game.
5. **The other two swaps.** Keep Homework and Overkill / swap in Last One Out (B), Straight From the Tape (C), or both.
6. **Stages.** Four, with S3 and S4 built together / the five of the old spec.

Decided (owner, 2026-12-29):

1. Bryony keeps `dinosaurs-rage`.
2. Bryony ships without a portrait and a card back; art can follow.
3. Out of the Box also counts in the Weekend Cup.
4. Fresh Off the Counter moves to a Weekend Cup round on Saturday (swap A).
5. Homework and Overkill stay; swaps B and C are not taken.
6. Four stages, S3 and S4 built together.

Not a question, because the no-DP rule settles it: secrets do not count toward Variety Show.

## 9. Not verified

- Nothing was run in the app. Every Unity line above was read, not seen working.
- P4, the bell's size and focus, and an equipped back over a character's back.
- P8 with a player's own decks: the study plays a fixed team.
- How often people will find each secret. The "most / curious / few" ratings are the old spec's judgment, and rows 16 and 38
  are now easier than it assumed.
- `hidden: yes` spreads, `finisher:` and the other new conditions: not built, so not tested.
