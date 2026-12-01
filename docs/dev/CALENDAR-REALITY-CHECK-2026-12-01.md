# The Week at Gus's: reality check (2026-12-01)

Independent check of `CALENDAR-CONCEPT-2026-12-01.md` (the concept) and `CALENDAR-ECONOMY-2026-12-01.md` (the economy),
against the code and data in this tree, before any spec is written. The concede fix (JAK-56, uncommitted in this tree)
is taken as landed. Paths are repository paths; `Camp/` = `src/Ygo.Engine/Campaign/`, `UI/` = `unity/Assets/Scripts/`.
Nothing was built or run except two read-only scripts over `data/ygoprodeck` (tournament sets, rarity sets).

## Verdict: NEEDS WORK

The idea fits the code: the save has a stable salt, rotations by count already exist, and the day-only list is small
and blocks nothing required. But both documents rest on two wrong facts about where a duel ends and where the screen
"calms down", and the economy's daily-saving bound is off by 3.5 times. Two blockers and eleven should-fixes. All are
spec changes; none needs a redesign. The smallest first cut can ship before the Scorebook if it carries no calendar DP.

## Findings, ranked

### Blockers

**B1. The count site is wrong: `CampaignState.AfterDuel` can't tell the clock what a counted duel is.**
- Evidence: the concept puts `CountDuel` in `CampaignState.AfterDuel` (concept 6.1). But the Road never calls it
  (`UI/DuelController.Road.cs:131-154`). Checks call it with made-up rewards (`UI/DuelController.cs:3365`,
  `UI/DuelController.RewardsCheck.cs:101,228,247,277,561`, `UI/DuelController.FinalCheck.cs:249,279,358`,
  `UI/DuelController.AlbumCheck.cs:2652`). Its reward only carries a concession for circuit, tag, cup, round, guest and
  ladder results (the JAK-56 diff); `Brackets.RecordYours` takes no concession at all (`Camp/Brackets.cs:774`), and the
  alley table passes it only to `BackAlley.Record` (`UI/DuelController.Alley.cs:437-438`), not into the reward.
- Also: `FinishBracketDuel` returns true for a watched CPU-vs-CPU final (`UI/DuelController.Brackets.cs:494-516`), and
  `FinishRoadDuel` returns true for "already settled" (`UI/DuelController.Road.cs:136-139`). A hook after the `Finish*`
  chain (`UI/DuelController.cs:6209-6214`) would count both.
- `Profile.DuelsPlayed` can't be reused: it counts concessions and only circuits, Tag Cups and guests
  (`Camp/Profile.cs:917-929`).
- What works: the end reason is readable in every mode (`UI/DuelController.cs:6155`, `_runner.Result.Reason`), and the
  Scorebook already plans `DuelContext.EndOf(runnerReason)` and `DuelEnd { Natural, TurnCap, YataLock, Conceded, Left }`
  (`CAREER-SPEC` 8.1).
- Change: the clock counts in each mode's own result branch, from the runner's reason: circuit, tag, round, cup
  (`UI/DuelController.cs:6215-6290`), guest, ladder, alley table, your bracket match, road (each `Finish*`). Not a watched
  final, a show duel, an "already settled" road duel, a lesson, free play, a replay, or any `LiveDuels.Settle` /
  `Ante.SettleAbandoned` / `Brackets.SettleAbandoned` result. Introduce `DuelEnd` and `EndOf` now (in the calendar or
  a shared file) so the Scorebook reuses them. The harness `--calendar-test` must assert each branch.

**B2. The "calm point" never comes while a player chains Rematch.**
- Evidence: every results screen's Rematch goes straight to a versus screen, and Card Shop straight to the shop, without
  opening the campaign screen: circuits `UI/DuelController.cs:6437-6440`, tag `1347-1350`, rounds `1642-1645`, cups
  `1736-1744`, guests `UI/DuelController.Guests.cs:308-311`, ladder `UI/DuelController.Ladder.cs:241-244`, alley
  `UI/DuelController.Alley.cs:545`, brackets `UI/DuelController.Brackets.cs:661`. Guests' Continue opens the guest list,
  the Road's opens the Road.
- Effect: a rematch farmer's Monday lasts forever (no fifth-duel turn), the 4-duel day is false, Saturday's limit and
  Friday's day-only things stay up as long as they keep clicking Rematch. Not DP-positive (fewer days, fewer dailies),
  but it breaks the clock's one promise and every test written against it.
- Change: `TurnIfDue` runs at every place a campaign duel can start (each versus screen's opening) and at every campaign
  surface (campaign screen, guest list, Road, ladder board, bracket screen, shop), after the result's save and after its
  story scenes. A versus screen re-checks its day-only gate after the turn.

### Should fix

**S1. The daily offer stops being deterministic under the economy's filter.** The economy (change 5) skips dailies the
save can't do yet. That makes the offer depend on profile state (the Library opening mid-day changes the candidate list),
breaking "a pure function of salt and day" (concept 3.3, `CAREER-SPEC` 5.4 lines 531-533). Change: fix the offer at the
day's start and save it (`calendardaily <day> <id>`), as the Pick is.

**S2. The Pick's candidate list is not stable.** `ShopShelves.OnSale` is ordered by section, and New arrivals depend on
shop visits (`Camp/Shelves.cs:211-213,224`). Hashing an index into it gives a different set after a visit. House packs
exist only for matches not won yet (`Camp/Profile.cs:2454`, `Camp/DeckAccess.cs:260`), so a saved house-pack Pick vanishes
when you win that match. New Game+ mid-day rewinds the shop year, so a saved Pick can name a set the new lap shouldn't
sell. "Never twice in a week" needs the week's earlier picks, which no save line keeps (only `calendarpick <day>`).
Change: pick from candidates sorted by set code; save the week's picks (`calendarpick <day> <code>` kept for the week);
re-check the saved Pick against `OnSale` at every shop build and show no Pick row when it fails.

**S3. The discounted price must not be written into `PackSet.Price`.** `PackSet` objects are shared and priced once.
`set.Price` feeds the row (`UI/ShopScreen.cs:475`), both buy buttons (`681-682`), `Buy` (`816-822`), "Another"
(`955-956`, `983`), both confirms (`2206`, `2566`), the pack's shares and refund cap (`Camp/Profile.cs:1232,1242`) and
the box price (`Camp/ShopPrices.cs:95`). Mutating it would discount boxes (no limit) and skip the 10-a-day count. Change:
a `PickQuote(set, profile, calendar)` returning the price of the next pack; `Profile.OpenPack(set, rng, price, out
refund)`; "Buy 5" across the 10th pack charges a mixed price and says so.

**S4. The economy's "at most 900 DP a day" Pick saving is wrong.** The most expensive Pick candidates are rarity sets:
600 x 3.5 = 2,100 DP for an Ultra-base set (`Camp/ShopPrices.cs:27,33`; such sets exist in the data, for example the
Battles of Legend sets of 2023-2026). 15% is 315 a pack, **3,150 DP a day**. Imports are 1,500 (`Camp/ImportShelf.cs:17`):
2,250 a day. Master house packs 1,250 (`Camp/ShopPrices.cs:21`): 1,850 a day. Still never DP-positive (S11). Change:
fix the number, or cap the saving per day (for example "15% off, at most 900 DP saved a day").

**S5. Save lines are missing for the economy's own rules.** Neither document names a line for: Pick packs bought today
(the 10-a-day limit across reloads), the week's counted duels (the 20-duel minimum), challenges met but not yet paid (a
daily met in duel 1 pays at duel 2: a reload between them must not lose it), the daily offer (S1), the week's picks (S2).
The concept's `calendartab` is dropped with the tab. Change: list them, each written in the same save as the event, and
test each across a reload.

**S6. Guest tag duels relock every champion lap until Card Shop Tag Night is cleared again.** A guest's tag duel opens on
`cup:Card Shop Tag Night` by default (`campaign/guests.txt:7-8,18`); the rule reads `IsTagCupCleared`
(`Camp/Guests.cs:191-193`), which reads this cycle's `MatchWins` (`Camp/Profile.cs:2492-2493`), and New Game+ clears
them (`Camp/Profile.cs:1148`). Today that relock lasts until you replay three tag matches. Friday-only, it lasts until
a Friday. Neither document mentions it. Change (owner decision 4): `cup:` reads "cleared in any cycle of this save"
(the cup's prize key in `Unlocks` already survives New Game+), or accept the wait.

**S7. The hold has traps.** (a) New Game+ on a Friday with a Tag Night hold leaves a hold on a cup that isn't open yet
in the new lap (it opens after the Rookie Cup). (b) A player who keeps losing Tag Night, or who enters an alley bracket
and walks away, sits on one Friday indefinitely; the week never ends, so weeklies stop. Close up always ends it (no true
deadlock: it needs one counted duel, and some counted duel is always open), but a player who never learned Close up is
stuck. (c) With the hold, Friday Lights (3 wins on Friday) is near-certain; the economy computed it without the hold.
Change: a hold only for Tag Night (paid brackets already finish any day), cleared at New Game+ and when its event isn't
open, and ended after 8 counted duels on that day [placeholder]. Recompute Friday Lights with it.

**S8. A running Locals bracket takes away the week's only bracket window.** Locals and alley brackets share one slot,
`profile.Bracket` (`Camp/Brackets.cs:464-465,495-496`). A Locals entered on Saturday (the featured day) and not finished
blocks every alley bracket on Friday. Today the player finishes the Locals and enters any day. Change: if brackets go
Friday-only, Thursday's chip warns "Finish your Locals before Friday", or the entry window is Friday and Saturday. Better:
keep brackets out of the first cut (section 8).

**S9. Checks and tests start day-only things directly.** `-campaigncheck` plays Tag Night matches 0 and 1
(`UI/DuelController.cs:3939,4003,4063`), `-championscheck` reads Tag Cup 0 (`UI/DuelController.ChampionsCheck.cs:397-452`),
`-alleycheck` enters the Brawl and the Midnight Open (`UI/DuelController.AlleyCheck.cs:794,945,988,1017`), and the
harness calls `Brackets.Enter*` 64 times. Change: the day gate lives in the UI and `CampaignState`, never in
`Brackets.EnterAlley` or `Circuits.Record`; checks get a `-weekday <mon..sun>` override; a new `-calendarcheck` tests
the gate itself.

**S10. Tag Night rematches: the documents disagree.** The concept: Tag Night's "three matches can only be started
today" (4.1, 4.3). The economy: "its rematches pay 150, as every Tag Cup's do, any day" (6). Ruling: only a match not yet
won this cycle is day-only; a rematch of a won match is any day. Otherwise a Tag Cup's rematch rule differs by cup.

**S11. Recomputed buy/sell bound (confirms the economy's conclusion, not its whole table).** Any copy sells for at most
`Paid / 2` (`Camp/Profile.cs:428`); a pack's shares sum to the price used (`Camp/GradeEconomy.cs:51`); 4th-copy refunds
are capped at half that price (`Camp/Profile.cs:1242`). So a pack returns at most half of the price its shares were cut
from. Correct build, Pick at 0.85 P: at most 50% back, net at least -0.425 P. Wrong build (shares from full P): at most
0.5 P back on 0.85 P paid, 58.8%, net at least -0.35 P. Break-even needs a 50% discount. Tournament Pack: at most 50% back.
No price at the Sell desk, the van or the used market reads the weekday in either document; keep it so. Grading adds its
fee to `Paid` (`Camp/GradeEconomy.cs:107`), so it can't lift a copy over the bound either.

### Notes

**N1. Fewer duels a day pays more a duel, which the economy itself calls forbidden.** Its table: full days 54 calendar
DP a duel, 3 a day 71 (economy 2.5). The 75 bound holds, so the gap is at most +21 a duel, about +250 DP an hour at
farm pace. Under the owner's taste this is small; say it plainly in the spec rather than claim the pattern is closed.

**N2. Loss padding.** The minimums count losses. A week of 7 rematch wins (12 an hour) plus 13 fast natural losses (pass
every turn against a fast CPU deck; about 2 minutes each, estimate) meets both minimums in about an hour: 7 x 225 + 13 x
50 + 1,500 = **about 3,700 DP in an hour**, against 3,350 for full days of rematches. 1.4x a champion lap's 2,620. Today
the same losses already pay 50 DP each. Not out of proportion, but it is pay for barely playing. Owner decision 1.

**N3. "A match is one duel" is false in places.** The Midnight Open's final can be best of three
(`Camp/Brackets.cs:59,124`); ladder sittings and Ilse's four decks run over several duels. None breaks the clock (days turn
between duels, and brackets keep their own state), but the spec should not promise it.

**N4. "A duel belongs to the day it started on" holds without a new field,** once B2 is fixed: `LiveDuel` stores no day
(`Camp/LiveDuels.cs:15-28`), but no day turns while the app is closed, and settles run at load before any turn
(`UI/CampaignState.LiveDuel.cs:42-49`, `UI/CampaignState.Alley.cs:253-272`). A settle never counts.

**N5. Tournament sets: 48 confirmed in `data/ygoprodeck/cardsets.json`** with the economy's names and dates, by the same
name rules as `Camp/PrizePacks.cs:60-67,99-100`. Sampled pools match its layout claim: OP23 has 14 Commons, 10 Super,
3 Ultimate, so not a rarity set (`Camp/Packs.cs:169-172`); the normal layout gives 7 Commons, 1 Rare-tier, 1 foil
(`Camp/Packs.cs:201-224`). The catalog never sells them (`Camp/Packs.cs:83`, "Tournament", "OTS"). Gap: no tournament set
is dated 2013-2015, so the Intermediate band (era 2015) gets Turbo Pack Eight (2012). Say how a shop year becomes the
pool month (`TournamentSet` takes "yyyy-mm", `Camp/PrizePacks.cs:106-114`): use `{year}-12`.

**N6. Determinism holds where the documents say it does.** The salt is saved (`copies <salt> <next id>`,
`Camp/Profile.cs:1396,1537`), random only for a new save (`1313`), kept by New Game+ (`1139-1155` leaves the collection),
new at Start over (`UI/CampaignState.cs:615-651`). Reload rerolls nothing computed from saved state. The `.bak` rotation
(`Camp/Profile.cs:1405-1408`) and the dated Start-over backup can roll a day back by hand; there is no in-game restore, so
this stays out of scope as for every rotation today. An older build ignores the new lines (`Camp/Profile.cs:1567-1569`).

**N7. The Champion's Circuit:** nothing in `CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md` needs Tag Night on a given day; its
champion first wins on Tag Night (`ChampionWinDp`) are paid on a Friday instead. Its rows tag0.0-tag0.2 stay valid.

**N8. Shop lines are safe.** The many `after: tag-night` gates in `campaign/shop.txt` key on the `tag-night` scene, which
plays when the cup opens (`campaign/story.txt:422-423`), not when it's played. Unchanged by Friday-only.

## 1. The day clock, by mode

| Mode | Natural end readable? | Concession readable? | Today's result call | Counts? |
|---|---|---|---|---|
| Circuit, Champion's Circuit | yes | yes (`Conceded`, reward too) | `Circuits.Record` | yes |
| Tag Cup | yes | yes | `RecordTag` | yes |
| Every Era round, Library cup | yes | yes | `RecordFinal`, `Record` | yes |
| Guest, one on one and tag | yes | yes | `GuestList.Record` | yes |
| Ladder | yes | yes | `RecordLadder` | yes |
| Alley table, No Limits | yes | runner only, not the reward | `BackAlley.Record` | yes, from the runner |
| Your bracket match (Locals, alley) | yes | runner only | `Brackets.RecordYours` | yes, from the runner |
| Watched bracket final | CPU vs CPU | n/a | `SettleWatched` | no (B1) |
| Road | yes | runner only | `RecordRoad` (no `AfterDuel`) | yes, from the runner |
| Settled at load (live duel, stake, bracket, road) | n/a | settles are forfeits | `Settle*` | no |
| Free play, lessons, replays, show duels, exhibitions | n/a | n/a | none | no |

## 2. Day-only things against today's content

- **Nothing required becomes unreachable.** Tag Cups block no circuit (`campaign/circuits.txt:405-406`); the Novice Tag
  Cup opens after the Underdog Open, not after Tag Night (`423-424`); Rhea's `tagwins:12` (`campaign/guests.txt:28`) can be
  met in any Tag Cup any day; partners are anyone beaten. The concept's claim "nothing the campaign needs is ever day-only"
  is true as built.
- **Delayed, not lost:** every guest's tag duel and its prize before the first Tag Night clear (and each champion lap:
  S6); the `tag-night-clear` and `partner-kit` scenes (`campaign/story.txt:437-438,467-468`); the brawl, midnight and
  invitational posters (`Camp/Posters.cs:78-92`); Baz's last nickname, "Midnight" (`Camp/BackAlley.cs:749-750`); the
  Ladder's visitors (Invitational title); the bracket story triggers (`bracketwin`, `brawl`, `midnight`, `invitational`).
  Worst wait: 6 counted duels with Close up; 24 without (one Friday per 28 duels).
- **Deadlock check:** none. Close up needs one counted duel, and a counted duel is always available (rematches, Road,
  circuits). The first day ends with the Beginner Circuit. Holds end with Close up. Traps, not locks: S7, S8.
- **The 4-duel Friday:** a player who plays 4 circuit duels on Friday before starting Tag Night loses that Friday
  (concept 9). Owner decision 8 in the concept; keep it on the list.

## 3. The shop

- Gus's Pick: S2, S3, S4, S5 above. The era and band gates hold if the Pick is re-checked against `OnSale`
  (`Camp/Shelves.cs:188`), which already applies the shop year and the locked `soon:` rows (`199-205`).
- Tournament Pack: N5. The economy's price rule (1.5x its year's booster, rounded up to 50) is simple and consistent; the
  concept's "priced by expected value like rarity sets" has no code behind it. Limit and day line: S5. It must open with
  a price-paid `OpenPack` (S3), sink `packs.tournament`, shop copies.
- Worst loop: S11. Nothing in either design is DP-positive in the buy/sell sense.

## 4. Determinism and save-scumming

N6 for the salt. Holes: S1 (the daily filter), S2 (the Pick's list order and house packs). Rerolls by quitting before the
turn: none, provided the turn is computed from saved state only (concept 3.3 says so; keep it). Restoring a backup by hand:
possible, out of scope.

## 5. The economy, recomputed

| Loop | DP a duel | Duels an hour | DP an hour | vs champion lap (2,620) | Closed by | Needs closing? |
|---|---|---|---|---|---|---|
| Rematch farm, full days | 225 + 54 = 279 | 12 | 3,350 | 1.28x | n/a | no |
| Rematch farm, Close up after 3 | 225 + 71 = 296 | 12 | 3,550 | 1.36x | the 75 bound | no (N1) |
| Rematch farm at the bound | 225 + 75 = 300 | 12 | 3,600 | 1.37x | the 75 bound | no |
| New Game+ early farm, level 40, full days | 343 + 54 = 397 | 12 | 4,760 | 1.82x | n/a | watch |
| Same, Close up after 3 | 343 + 71 = 414 | 12 | 4,970 | 1.90x | the 75 bound | watch: just under the economy's 2x flag |
| One win, Close up, repeat | 225 + 0 | 12 | 2,700 | 1.03x | daily minimum 2 | closed |
| Loss padding (N2) | mixed | about 20 | about 3,700 | 1.4x | nothing | owner decision 1 |
| Close-up cycling for a wanted Pick | a saving, not a source | 1 duel a day | at most 15% of what you spend | n/a | 10 packs a day | no (S4's number aside) |
| Tournament Pack bought and sold | at most 50% back | n/a | negative | n/a | price share rule | no |
| Bracket entry across the day turn | sinks | n/a | negative | n/a | entry paid up front | no |
| Dailies in the cheapest duel (rematch, loaner, strong tag partner) | inside the 75 bound | | | | the bound; `own` and `tag:` flags in the Career data | no |

The economy's table rows check out by arithmetic (279 x 12 = 3,348; 343 x 12 = 4,116; 439 x 12 = 5,268). Its realistic
week pay (1,400-1,500) and the daily success rates are estimates I did not re-derive. Free play never counts (B1), so it
can't feed a daily.

## 6. Contradictions between the documents, and rulings

| # | Point | Concept | Economy | Ruling |
|---|---|---|---|---|
| 1 | The guard | per-duel ceiling, Gus's tab | duel minimums 2 / 20, no tab | economy: no saved debt, visible numbers; add N1, N2 honestly |
| 2 | "Nothing earned is ever lost" | yes | met-but-unpaid forfeited at the turn | economy, with the Close-up prompt naming what goes |
| 3 | Tournament Pack layout | rarity-set rules | normal booster layout | economy; verified (N5) |
| 4 | Tournament Pack limit | 3 | 5 a Saturday | economy (owner decision 7) |
| 5 | Pick limit | none | 15%, first 10 a day | economy, with S4's corrected bound |
| 6 | Daily offer | weekday pool | filter what the save can't do | economy, saved at day start (S1) |
| 7 | Trap Day | Career data, 6 traps | 4 traps | economy; it is a Career data change, put it in `CAREER-SPEC` |
| 8 | Full-day player sees the tab | never | every week | moot with ruling 1 |
| 9 | Tag Night rematches (unlisted) | Friday only | any day | any day (S10) |
| 10 | Week length (unlisted) | at most 28 duels | 1,500 cap kept with a 20-duel minimum | conflicts with `CAREER-SPEC` 5.4 (lines 531-534: a week takes at least 30 duels) and `CAREER-ECONOMY` 2.6 (cap = 50 x minimum duels a week, which gives 1,000). Owner decision 2; either way rewrite 5.4 |
| 11 | `IGameCalendar` (unlisted) | adds `Seed`, `Offer`, `DuelsToday`... | uses them | `CAREER-SPEC` 8.1 has no `Offer`; `Week` there is `Day / 7`. The calendar spec owns the interface and the Career spec points to it |
| 12 | Count site (unlisted) | `CampaignState.AfterDuel` | `Accomplishments.AfterDuel` with built stats | neither: B1 |
| 13 | `rule:` lines (unlisted) | no `daily-min`, `weekly-min` | adds both, tied to `day-duels` | economy's; the parser checks `weekly-min` = 5 x `day-duels` or allows any |
| 14 | Ledger kinds (unlisted) | `AccomplishDay`, `AccomplishWeek` | adds `packs.pick`, `packs.tournament` | both; packs 11+ go to the set's own `Sink` (`Camp/Packs.cs:16-17`) |
| 15 | Save lines (unlisted) | `calendar`, `calendarpick`, `calendarhold`, `calendarbought`, `calendartab` | none named for its new state | S5 |
| 16 | Tournament Pack price basis (unlisted) | expected value | 1.5x year booster | economy |

## 7. What today's players lose

| Available every day today | After | Mitigation works? |
|---|---|---|
| Card Shop Tag Night's first clears | Fridays | yes with Close up (6 duels); no for a player who never closes up (28 duels); B2 can freeze the day |
| Tag Night rematches | Fridays (concept) | fix by S10 |
| Guest tag duels before the first Tag Night clear, and in every champion lap | wait for a Friday | not mentioned; S6 |
| Alley Brawl, Midnight Open, Invitational entries | Fridays | partly: a running Locals can cost the Friday (S8); bracket throughput about 40% lower (economy 6) |
| Bracket-tied posters, nickname, Ladder visitors | later | yes, delay only |

Nothing in the shop is taken away: the Pick discounts a set that is on sale every day, and the Tournament Pack is new.

## 8. Size and the first cut

The concept's own first cut is two features: the clock and day-only content, and the Scorebook's dailies and weeklies with
their guard. The second can't ship before the Scorebook (its stats, `accday`/`accweek`, `Offer`). The first can, and it is
what the owner asked for: a Monday-to-Sunday week and different packs or features on different days.

**First cut (before or after the Scorebook; no calendar DP source):**
- `GameCalendar`: day, start weekday, duels today, first day; `calendar.txt` (day names, `pick:`, `only:`, `product:`);
  save lines; old saves start Friday day 0; new saves Wednesday; first day through the Beginner Circuit.
- The count in each result branch from the runner's reason (B1); `DuelEnd` and `EndOf` defined here for the Scorebook.
- `TurnIfDue` at every campaign surface and versus screen (B2); the day chip, pips, Close up, one shop line a turn.
- Gus's Pick (featured row, the discount by `PickQuote`, 10 a day) and the Saturday Tournament Pack (5, 1.5x).
- Card Shop Tag Night on Fridays: new matches only (S10), a Tag-Night-only hold with S7's limits, greyed row with the
  countdown.
- Harness: `--calendar-test` (each mode counts or not; concessions and settles never count; reloads; Start over; New Game+;
  old save), `--arbitrage --only Calendar` with the economy's Q1-Q4, Q7 (Pick and product parts), Q8, Q10. App check:
  `-calendarcheck`, and `-weekday` for the existing checks (S9).
- Size: about one ticket of the usual pipeline (engine part, Unity part, harness part in parallel).

**Waits:** Baz's brackets Friday-only (S8 first), dailies and weeklies and their guard (need the Scorebook), The Week
page, visitors, Trade and Scouting Night features, weekday secrets (`on:`), the Season and Capsule hooks.

**Depends on the Scorebook:** dailies, weeklies, Friday Lights, the minimums, `Offer`, `accday`/`accweek`,
`careerday`/`careerweek`, `on:` secrets, The Week's challenge row. **Doesn't:** everything in the first cut. If the
first cut ships first, `CAREER-SPEC` 5.4 and 8.1 are updated to read the calendar's `DuelEnd`, `Week` and `Offer`.

## 9. Owner decisions (recommendation first)

1. **Do losses count toward the daily and weekly minimums?** Yes, as the economy says (losses are play; N2 is 1.4x a
   champion lap) / only wins and losses that last 5 or more turns.
2. **Week cap with short weeks:** keep 1,500 with a 20-duel minimum (up to 75 a duel, the Scorebook's repeat cap) / follow
   `CAREER-ECONOMY` 2.6 and set it to 1,000 (50 x 20).
3. **Tag Night rematches:** any day; only new matches are Friday-only / everything Friday-only.
4. **Guest tag duels in a champion lap:** open once Tag Night was cleared in any cycle / relock until it's cleared again (today's rule, now Friday-bound).
5. **Baz's brackets:** not day-only in the first cut, featured on Friday / Friday-only now with a Locals warning.
6. **The hold:** Tag Night only, cleared at New Game+, ends after 8 counted duels that day / as the concept.
7. **Tournament Pack:** 5 a Saturday at 1.5x / 3 a Saturday.
8. **Pick discount ceiling:** 15% on 10 packs with at most 900 DP saved a day / 15% on 10 packs (up to 3,150 a day on rarity sets).

## 10. Not verified

- Nothing was run in the engine or the app. The economy's measured `--arbitrage` figures (49.3% best loop, Locals 90%,
  Brawl -100) were not re-measured. Its simulated pack values and dailies' success rates were not re-derived.
- Tournament sets: counted in `cardsets.json`, not in the loaded card data (`PrizePacks` drops sets with no printings the
  game knows, `Camp/PrizePacks.cs:90-94`). Rarity-set prices are from the price rule plus the data's rarity spread, not
  from a built `PackCatalog`.
- The "fast natural loss" time in N2 is an estimate. Whether tag wins count for the dailies depends on the Career data's
  `tag:` flags, not built yet.
- Line numbers in `Camp/Profile.cs`, `Camp/Guests.cs`, `Camp/Ladder.cs`, `Camp/Library.cs`, `Camp/LiveDuels.cs` and the
  `DuelController` files are from this tree with the uncommitted JAK-56 change in place.
