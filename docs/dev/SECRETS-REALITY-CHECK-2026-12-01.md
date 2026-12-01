# Secrets: reality check (2026-12-01)

Independent check of `docs/dev/SECRETS-CONCEPT-2026-12-01.md` against the code and data, before any spec. Read only:
nothing was built or run. Another session is building the Scorebook in this tree, so engine, harness and story/circuit
files were read at the last commit (`git show HEAD:<path>`). Line numbers for `campaign/story.txt` and
`campaign/circuits.txt` are the committed ones (the working copy of story.txt sits 4 lines lower). Card codes come from
`vendor/BabelCDB/cards.cdb`; printings from `data/ygoprodeck/cardinfo.json`.

## Verdict: NEEDS WORK

The design is sound and close. It keeps every owner rule in intent: no secret moves DP, no CPU is touched, nothing is
required. But it is not ready to turn into a spec as written:

- Three of the first cut's fourteen are wrong in fact: First Dragon (5) and Top of the Deck (22) can only happen in the
  post-game, Top of the Deck's condition misses the way Kuriboh is normally used, and Ask About 2005's (13) hint does not
  lead to its act. Thousand Cuts' (12) hint would overwrite Hollis's only intro line.
- The first cut needs more than K1, K2, K4, K5 and K6 (section 5).
- One secret is not buildable as written: Ring the Bell (28). The alley screen has no bell.
- Two content problems: the new character's name "Dot" clashes with an existing duelist, Dottie Larkin; and the page
  calls Kit "he", while the story says Kit is they/them.
- Several later pieces contradict rules already in force (Kit's deck exists only after Road Rank 10; the calendar never
  weekday-gates rematches; the Old Timers' decks are nowhere near the Master band).

One short revision of the concept fixes all of it. No redesign is needed.

**Count:** 23 OK, 16 need a change, 1 not buildable as written. **Wrong card codes:** none. The page gives one code
(Kuriboh 40640057) and it is right. Every named card exists in the loaded data and is obtainable.

## 1. The 40 secrets

Status: **OK** buildable as written (notes are minor); **CHANGE** needs the change named; **NO** not buildable as
written. "Post-game" means after the Gauntlet: the Library opens then (`Library.cs:200`), the Back Alley after a
Library cup (`BackAlley.cs:786-790`), the Road with the Library (`Road.cs:141`).

| # | Secret | Status | Evidence | Change needed |
|---|---|---|---|---|
| 1 | Second Cup | CHANGE | `Profile.NoteResult` (Profile.cs:917) adds conceded losses to `LossStreaks` too, and a win removes the entry before any post-duel code runs | Read the streak before the result is recorded (a new `DuelContext` field set in each branch). Drop "natural losses only" here, or add a second streak store. Recommended: count any loss, so a player who concedes still finds it |
| 2 | Plays It Out | OK | `conceded` is a Scorebook key (CAREER-SPEC 3.2 row 32) | Say whether a quit (`left`) resets `sinceconcede`. "most" is optimistic: 15 natural losses in a row of concession-free play is mid-campaign at best |
| 3 | Plain Truth | CHANGE | `extra` is a Stage 2 calendar key (CALENDAR-SPEC line 557), not a Scorebook key; the footer "Commons win more duels..." (shop.txt:31) points at rarity, not card type | Use `fusion+synchro+xyz+link==0` or ship `extra` with K3. Make the hint say plain monsters, or rely on the Ryo echo |
| 4 | Fortress Patience | OK | Gus is seated at the Rookie Cup (circuits.txt:64) and Town Tournament (:77); `attacks` is a P key (CAREER-SPEC row 43) | Find is "few", not "curious": a win with zero attacks needs a burn or deck-out deck |
| 5 | First Dragon | CHANGE | `mode:cup,final,locals,bracket` are all post-game modes. The first hour's "tournaments" (Rookie Cup, Town Tournament) are mode `circuit` | Allow a circuit's deciding match, or move it to the post-game group. The Novice+ footer echo breaks the page's own rule 5.1.3 (hint before the act is possible) |
| 6 | Still Starts | CHANGE | Card-back motifs are drawn by `RoadArt.cs:290-347` (roadmap, ticket-punch, wavy-cancel, grid, dotted-line, stamp-ring, doodle-bus, winding-road). `gears` exists only for mats (`Playmat.cs:36`) | Draw a `gears` back motif, or pick an existing one |
| 7 | The Keychain | OK | Vera's signature is Gearfried the Swordmaster, 57046845 (vera.profile:17). Rematch seats: Regional Qualifier (circuits.txt:91), her post-final guest | - |
| 8 | Patience Is a Weapon | OK | Wave-Motion Cannon 38992735 (hollis.profile:16). `DuelTally` credits effect damage to the resolving chain link's code (DuelTally.cs:152-155) | Not proven in a real duel: give it a real-duel check |
| 9 | Exact Change | OK | `lasthit`, `endlp` are Scorebook "waiting" keys (CAREER-SPEC line 230); K2 adds them | The results-chip echo needs the LP before the hit, which K2 keeps anyway |
| 10 | Lucky Sevens | OK | as 9 | The poster tagline names Baz, whom most players meet only in the post-game |
| 11 | Stubborn | CHANGE | as 1: no natural-only streak exists | Same choice as 1. Note the Stuck? advice opens at 3 losses (DuelController.Scouting.cs `StuckAfter = 3`): helpful, not a problem |
| 12 | Thousand Cuts | CHANGE | A profile has one `intro:`; a second line overwrites it (`Personality.cs:132`) | Put Hollis's line in a shop footer, a story scene or a `finalline:` |
| 13 | Ask About 2005 | CHANGE | Thousand-Eyes Restrict 63519819 is Ines's gift (ines.profile:16), a Fusion monster. To play it you need Relinquished 64631466 (MRL) + Thousand-Eyes Idol 27125110 (PSV) + a Fusion card, or a card that summons it from the Extra Deck. No built-in deck holds it except `decks/history/thunder-dragon.ydk`. "Ask him about 2005" (story.txt:125) gives no action: the player cannot ask Gus anything | Add a hint that points at the act ("show him the card"), rate it "few", and settle the 2005 canon (finding S7) |
| 14 | The Other Half | OK | Blue-Eyes White Dragon 89631139 (old-gus.profile:16); Ines is a guest after the lessons (guests.txt) | Any Blue-Eyes counts, including the three in the `classic` starter (starters.txt). Fine, but the scene should not insist it is Gus's copy |
| 15 | Both Doors | OK | The guest tag duel is Ines + Gus (guests.txt `guest: ines goat-control + old-gus stall-burn`), opening after Tag Night. Idol is a Normal 0/0, a PSV common/short print | Keepsake plumbing as the concept's 8.3 says. Decide whether a keepsake counts toward set completion (finding S5). The name repeats the finale's "Both doors." (story.txt:1829) |
| 16 | Four Hours | OK | Shepherd Wren is `goat-control` (goat-control.profile:2), seated at the Golden Age Championship (circuits.txt:213) and leading in the Advanced Tag Cup (:449) | goat-control averages 13.9 turns (deck-ratings.txt:96), so 30 is rare: "few" |
| 17 | No Retreat | CHANGE | No `chevrons` motif exists anywhere | Draw it, or pick an existing motif |
| 18 | Lend a Hand | OK | `youfinished` is a tag-only P key (CAREER-SPEC row 47); Kit's strike line (kit.profile:24) | - |
| 19 | Out of the Box | OK | Locals and brackets are post-game | Each try costs a bracket entry or a structure deck: it is a spend gate, mildly against the page's own 1.3 |
| 20 | Mirror Match | CHANGE | Scouting is an overlay opened from the versus screen's Scout button (CampaignScenes.cs:284). It has no footer, and nothing counts decks scouted | Put the hint somewhere that exists, or add a scouted counter and a speaker for the line |
| 21 | Gem Finish | OK | Gem 10 slabs exist (spreads.txt `gem-row`, `AlbumStamps` GemSlabs) | Grading fees make it a spend gate. The condition reads any owned 10 slab, not the copy you played; the hint implies the copy |
| 22 | Top of the Deck | CHANGE | Kuriboh 40640057 is right. But its normal use (discard from hand) is a monster effect (`moneffects`, CAREER-SPEC row 9), not a play (row 2: a monster arriving on the field). `played:` would miss it. `penny-lost` (story.txt:1342) is an alley scene: post-game | Add `used:<card>` (a `Chaining` of that code) and accept played or used. Move it to the post-game group |
| 23 | After You | OK | The coin toss and the choice live in Unity (`CampaignScenes.ShowCoinToss`, CampaignScenes.cs:431) | K9 needs the choice passed into `DuelContext` from every branch, Road toss boons and best-of-three games included. Both hints are post-game (Sasha is a No Limits and Ladder character), the act is open from day one |
| 24 | Overkill | OK | `bighit` exists | - |
| 25 | Deck Whisperer | OK | `deckrun` is a Scorebook waiting key | Define "in a row" (does a loss with another deck break it?) and "unchanged" (the `careerdeck` hash) |
| 26 | The Bottom of the Binder | CHANGE | `kit-swordsoul` is Kit's own deck only after Road Rank 10 (TagPartners.cs:25-35; KIT-DECK-SPEC). The Recipe Book is built from circuit seats only (`RecipeBook.All(Circuits)`, RecipeBook.cs:63). `partner.<id>` already exists as `careerpartner` | Gate on `seen:kit-own-deck`, not the finale. A `recipe:` reward needs Recipe Book and `DeckAccess` work. K11 is smaller than listed |
| 27 | Rookie Again | CHANGE | In New Game+ Ryo plays `radiant-typhoon`, `k9-vanquish-soul`, `thunder-dragon` (circuits.txt:52-54), Elo 1673-1693, against starters at 1276-1418. The save does not record which starter was chosen (`Profile.New`, Profile.cs:1321) | Rate it "few". Add a `starter <name>` save line, or derive it from `CopySource.Starter` copies as `Spreads.StarterCodes` does (old saves) |
| 28 | Ring the Bell | NO | No bell on the alley screen: `CampaignScreen.Alley.cs` has none. Stairs are drawn only in story backdrops (StoryBackdrops.Alley.cs:51,95). The finale's bell "used to hang over a shop door" (story.txt:1830) | A new clickable element drawn in code on the alley screen, plus K14. Or retarget the secret to something that exists |
| 29 | Twice, On Purpose | CHANGE | Lessons can be replayed any time (CampaignScenes.cs:832, 857). A pass is only a Seen flag `lesson:<id>` (ChainLessons.cs:43) | Add a per-lesson pass count (a save line), plus K14 |
| 30 | Early Delivery | OK | Gus's Pick, Close up and `DuelsToday` are calendar Stage 1 | Needs K14's shop hook. Buying a pack is a spend gate (one pack, so tolerable) |
| 31 | Signed For | CHANGE | Sabersaurus 37265642, a Normal 1900/500, is in `decks/structure/dinosaurs-rage.ydk` (lines 16-17). Dot's name clashes; her guest rules contradict the calendar (findings S3, S4) | Rename Dot. Fix the guest rules |
| 32 | Return Address | OK | The Postcard boon exists (road.txt:242). The Road is post-game | - |
| 33 | Throwback | OK | First printings are in the printing data (`PrintingIndex`) | Possible only once the shop year is about 2009 or later. Says nothing on how a player learns a card's first year (not checked: does the card view show it?) |
| 34 | Trade Night | OK | Signatures resolve through `CardUnlocks.SignatureOf` (CardUnlocks.cs:321) | Needs the Extra Deck on `DuelContext` (Restrict lives there) |
| 35 | Did the Homework | OK | The Scout button exists | `scouted` needs a click hook and a day log. A save that has won everything this cycle has no first tries until New Game+ |
| 36 | Ryo's Night | OK | Anyone beaten can partner you (TagPartners.cs:9) | - |
| 37 | Fresh Off the Counter | CHANGE | `bigevent` is calendar Stage 2 and covers only a Locals title, a Library cup clear or a Ladder rung (CALENDAR-SPEC line 563): all post-game, no Tag Cup. Tournament Pack contents are unverified (CALENDAR-SPEC 17) | Mark it Stage 2 and post-game. Wait for the `--tournament` check |
| 38 | By the Window | OK | Gus, Hollis and Wren all seated | - |
| 39 | All Week Long | OK | `windays` is a Stage 2 week set (CALENDAR-SPEC line 560) | Stage 2, not Stage 1 |
| 40 | Old Timers' Night | CHANGE | The pairs' decks rate 1276-1480 (deck-ratings.txt: classic 1276, stall-burn 1367, goat-control 1401, warriors 1418, gadgets 1480), not the Master band (1690+). circuits.txt has no `hidden:` or `rate:` key. Tag Cups pay clear prizes, tokens and champion-lap rates | Call it a nostalgia cup, or seat stronger decks. `rate: rematch` must zero the clear prize, tokens and champion rate. Check the condition when the fourth secret is found: no screen event is needed |

## 2. The hints

**Lines the concept calls existing.** All found verbatim, saying what the concept claims, except where noted.

| Line | Where (committed) | Note |
|---|---|---|
| "Ask him about 2005. He won't answer. That's the answer." | story.txt:125, `gift-ines` | Points at nothing the player can do (13) |
| "Shepherd Wren beat me in a final once. Took four hours. I've never forgiven the goats." | story.txt:522, `advanced` | OK |
| "Back in my day we didn't attack. We waited." | old-gus.profile:10, intro | OK |
| "It grows stronger every turn you leave it alone." | story.txt:119, `gift-hollis` | OK |
| "It's why there's a sword on my keychain." | story.txt:113, `gift-vera` | OK |
| "It should be in a deck that wins. ...For now!" | story.txt:89, `gift-rookie-ryo` | OK |
| "When your field's empty... it still starts." | story.txt:107, `gift-tink` | Abridged: "...empty and everything else is down, it still starts." |
| "No retreating!" | story.txt:95, `gift-brask` | OK |
| "Look after it. It likes the top of the deck." | story.txt:1346, `penny-lost`; penny.profile:13 | OK. Post-game |
| "Same binder of spares every night. I've never seen the bottom of it." | shop.txt:36, footer | OK. Gus says it about Kit |
| "Nice setup, partner. I just finished it." | kit.profile:24, strike | OK |
| "After you. Please." / "...I let everyone else go up first." | sasha.profile:12, alley-voice.txt:471; story.txt:1092, `ladder-visit-sasha` | OK. Both post-game |
| "He made me do those. Twice. ...The second time was on purpose." | story.txt:412, `gus-lessons` | OK |
| "Somebody rings the bell." | story.txt:1830, `finale` | The full line puts the bell over a shop door, not by the alley stairs |
| "Commons win more duels than anybody admits." | shop.txt:31, footer (any time) | Says rarity, the secret wants card type (3) |
| "Truck came in." | shop.txt:279, pool `arrival:2015` | One line, in a one-time arrival pool for the 2015 stock. Not a recurring Monday delivery |
| "I watch everybody's pulls." | shop.txt:179, `kit-hello` | OK |
| "Slow games by the window." / "Binders open on every table." | CALENDAR-SPEC 4.2 only | Not in the game yet. They ship with the calendar |

So the claim "16 of the 40 hints are lines already in the game" is 15 in the game plus one calendar line.

**Can the new lines live where the concept puts them?**

- Shop and alley footers: yes, but `hint:`, `found:`, `unfound:` and `on:` are new pool keys. Today the parser knows
  `pool`, `after`, `before` and `band` (shop.txt:1-6), so these keys are small engine work. Kit's pools wait for Tag
  Night (shop.txt:158), so the dry spell's Kit nudge and the Wednesday Kit footer need `after: tag-night`.
- Poster small print: yes. The Scorebook's `poster:` line has a tagline field (CAREER-SPEC line 481).
- Album pocket text: yes (`note:` and `done:` in spreads.txt). A hidden spread is not invisible today: unopened
  spreads add to the sealed spine's "+N more later" count (AlbumScreen.Spreads.cs:69, 146). Hide it the way a shut
  Road spread is hidden.
- Opponent lines: only one `intro:`, `win:` and `lose:` per profile (Personality.cs:132). A "new intro line" replaces
  the old one (12).
- The concede dialog, the deck editor's Save tooltip, the Scorebook's Records box, the results' finisher chip and
  Odile's desk lines are UI strings in code, not data. Each is a small Unity edit.
- The scouting "footer" does not exist (20). The deck editor tooltip and the scouting line have no speaker, which breaks
  the page's own rule 5.1.1.

**Voice.** The drafted lines fit their speakers: Gus's short "kid" lines, Ryo's exclamations, Hollis's lecture tone,
Mika's "Chat says...", Baz's ringing. Two repeats to fix: "I'd frame it" is used by Gus (14) and Kit (34).

## 3. Findings, ranked

**Blocker** (fix in the concept before the spec)

- **B1. The first cut's facts.** First Dragon (5) needs post-game modes. Top of the Deck (22) is post-game and its
  `played:` misses Kuriboh's hand effect (CAREER-SPEC rows 2 and 9). Ask About 2005's (13) hint does not lead to its
  act, and the act needs a Fusion build the player has never been shown. Thousand Cuts' (12) hint overwrites Hollis's
  intro (Personality.cs:132). The cut's claim of "the first hour" and its discoverability rest on these.
- **B2. The first cut needs more than K1, K2, K4, K5, K6.** It also needs: a `used:` card check (22); the `keepsake:`
  reward kind with a `secret:` id prefix in `Keepsakes.ValidId` and its own Sell desk, Grading Desk and trade texts
  (today `SellRefusal` falls back to Gus's text, Keepsakes.cs:80); the `hint:`/`found:`/`unfound:` pool keys; a
  "first secret found" story trigger for the `back-pages` reveal (story triggers are per id, `accomplish:<id>`); a
  pre-record loss streak on `DuelContext` (K1); the seal, unlock card and Back pages line in Unity.

**Should fix**

- **S1. Ring the Bell (28) is not buildable as written.** There is no bell on the alley screen. Needs a new element
  drawn in code, or a new target.
- **S2. "Dot" clashes with Dottie Larkin** (danger-dark-world.profile:2), and "Halvorsen" sits close to Archmage
  Halvard. Pick a name that shares no first name or diminutive with the 130-odd existing duelists.
- **S3. Dot's pay.** Under today's guest rule her first win pays the current circuit's first-win DP plus level-up DP
  (`GuestList.Record`, Guests.cs:245-280; level-ups pay DP when not a rematch). The concept's `rate: rematch` must set
  the win as a rematch (150, level-ups in tokens) and not as `FirstWin`, or the Scorebook's On a Roll and repeat rules
  read it as a first win (CAREER-SPEC 2 item 3). A guest loss also pays `LossDp` 50 (Profile.cs:1952), as for every
  guest: not new.
- **S4. Dot "Mondays only" contradicts the calendar.** The calendar gates only an event's unwon matches; rematches are
  never gated (CALENDAR-SPEC line 258) and it has no `guest:` target (line 329). Either accept any-day rematches or
  write the exception into the calendar spec.
- **S5. Keepsakes count toward set completion.** `Collection.Owns` counts every copy (Profile.cs:711), and
  `CheckSets` uses it (CardUnlocks.cs:832-858). Thousand-Eyes Idol is a PSV card, one of Gus's first ten; Sabersaurus
  is in Power of the Duelist. Either keepsake can be the last card of a set, paying its framed card and poster and
  moving Gus's ten. Both are commons, so the effect is small. Decide it, and say it in the spec.
- **S6. Kit is they/them** (story.txt:1119). The concept calls Kit "he" (5.3, "He becomes the one who notices").
- **S7. The 2005 canon.** The game already says Gus lost a four-hour final to Wren's goats (story.txt:522) and has
  hated Restrict since 2005 (story.txt:125). The chain makes Ines the 2005 winner too. Also, a Blue-Eyes owner losing to
  Thousand-Eyes Restrict mirrors a well-known franchise story beat. Keep the scenes about a local shop final, with no
  borrowed details. Extends the concept's own decision 9.
- **S8. Kit's recipe (26).** Kit's Swordsoul exists only after Road Rank 10, so the gate must be `seen:kit-own-deck`.
  The Recipe Book only knows circuit seats. Kit's deck rates about 1640 (KIT-DECK-SPEC decision 1) and is already a
  free-play deck, so as a half-pay loaner in the post-game it changes little.
- **S9. Old Timers' Night (40).** The pairs' decks are early-band decks, not Master. It is a gentle nostalgia cup at
  150 a win, which is fine, but the spec must say so. A new Tag Cup also needs `hidden:`/`rate:` keys in circuits.txt,
  the clear prize, tokens and champion rate zeroed, a `TagCupLayout` migration check and an `ngplus:` answer.
- **S10. Card backs.** Three of the four backs use motifs no back renderer draws (`gears`, `chevrons`, `stripes`).
  Small Unity work, or reuse `grid`, `roadmap` and so on.
- **S11. Stage 2 dependencies are hidden.** `week.windays` (39) and `bigevent` (37) are calendar Stage 2. `extra` (3)
  is a calendar Stage 2 key too.
- **S12. Second Cup is likely, not near-certain.** A circuit must be won match by match ("Clear every match in a
  circuit to open the next one", circuits.txt:1), so any natural loss in a circuit is followed by a win at that match.
  But under "natural losses only" a player who concedes hopeless duels never finds it, and a strong player may not lose
  in the Beginner band at all. Count any loss (1, 11) and it becomes near-certain for anyone who loses once.

**Note**

- **N1. "Needs: N" is misleading.** Every secret needs the Scorebook's `DuelContext` and `AfterDuel`, and seven
  "N" rows list new K kinds. Use N only for "no calendar".
- **N2. The spread is reasonable.** About 16 secrets can be done in the Beginner band, 8 in the mid bands, 9 need the
  post-game or New Game+ (5, 19, 22, 26, 27, 28, 32, 37, 40), and 11 need the calendar. The concept's "First hour: 11"
  is high: 5 is post-game and 2 takes most of a campaign.
- **N3. Spend gates.** 19 (entry fees), 21 (grading fees) and 30 (one pack) ask the player to spend. None pays DP back,
  so nothing is DP-positive, but the concept's 1.3 says "no reward for spending".
- **N4. All-ages.** Nothing unsuitable. "Lucky Sevens" with Baz "paying sevens" leans on slot-machine imagery in an
  area that already has stakes; the owner may want to soften it. Odile's "pretty coffin" is fine.
- **N5. Card references.** Only cards the game loads, shown through the existing card view. No secret needs card text,
  pictures or official art. Posters are ink only; backs and mats are drawn in code.
- **N6. Tokens.** Two tokens, once per save each, kept across New Game+ (the `acc` record survives, CAREER-SPEC 6.2).
  "Start over" is a new save and can find them again, as every once-per-save reward can. Not a loop.
- **N7. The dry spell** pays nothing, so it can't be farmed. It can't spoil more than one hint per spell and stops after
  three. Its order is fixed (best "Find", then id), so every player gets the same first nudge: fine.
- **N8. Determinism.** No condition reads a random number or changes a duel. The toss choice and the opponent's deck
  are facts from before the duel. Replays never count (CAREER-SPEC 3.1). Safe.
- **N9. Old saves.** No secret granted at load is right: nothing in a save proves the moment. State gates read data the
  save already has (`Seen`, `careerpartner`). Counters start at zero, "counted since".

## 4. Economy and prizes

| Prize | Verified | Ruling |
|---|---|---|
| Keepsake Thousand-Eyes Idol (15) | `GiveKeepsake` takes any code with a valid id (CardUnlocks.cs:443-461), once per save by its Seen key, which New Game+ keeps; `Paid = 0`, so it sells for 0 (Profile.cs:428); trades, the Ante and the Grading Desk refuse keepsakes (CardUnlocks.cs:777, Ante.cs:398, GradeEconomy.cs:92) | Safe. Needs the `secret:` prefix and its own texts. Set completion: S5 |
| Keepsake Sabersaurus (31) | In her deck (dinosaurs-rage.ydk:16-17) and sold in that structure deck | Safe; skips no shop choice. Set completion: S5 |
| Kit's Swordsoul recipe (26) | Not a recipe today; Kit's own deck after Road Rank 10 | Safe after the gate fix (S8). A loaner pays half |
| Hidden guest (30, 31) | No new first-win rate if `rate: rematch` is built as S3 says; her prize key stops a New Game+ repeat (`PrizeKey` set on the first win, Guests.cs:262) | Safe with S3 and S4 |
| Old Timers' Night (40) | Needs new keys | Safe at 150 a win plus at most 75 Scorebook repeat, if the clear prize, tokens and champion rate are zeroed |
| 2 Card Tokens (24, 25) | `profile.Tokens += n`, as every token grant (CAREER-SPEC 4.2) | Safe, once per save |
| Dry spell | Pays nothing | Safe |

No secret moves DP. The parser already refuses `dp:` on `hidden:` (CAREER-SPEC 5.3). `--arbitrage` sees no new source.

## 5. The condition kinds

| K | Really new? | Size | Notes |
|---|---|---|---|
| K1 `lostrun` | Partly: `LossStreaks` exists | Small engine, plus one context field set in every result branch (Unity) | The streak must be read before the record clears it. Natural-only needs a second store |
| K2 `endlp`, `lasthit`, `exact` | Named as Scorebook "waiting" keys | Small, in `DuelStats` | - |
| K3 key vs key | Yes | Tiny parser change | - |
| K4 `vs:`, `partner:` | Grammar only: `DuelContext.Opponent`, `.Partner` exist (CAREER-SPEC 8.1) | Tiny | - |
| K5 `finisher:`, `played:` | Grammar only: `Tally.FinisherCode`, `DuelStats.Plays` exist | Small | Add `used:` for effects from the hand (22) |
| K6 `seen:`, `found:`; pool gates | Grammar only | Tiny; the pool keys are small ShopVoice work | - |
| K7 deck checks | Yes | Medium: `ExtraDeck` on the context, starter and structure lists, first printings; `tpack` needs the calendar's Tournament shelf | The starter is not saved (27) |
| K8 `mirror` | Yes | Small engine, context field in each branch | - |
| K9 `choosesecond` | Yes | Medium-small: the choice is made in Unity; Road boons and best-of-three tosses too | - |
| K10 `gemfinish` | Yes | Small | - |
| K11 counters | Partly: `partner.<id>` is `careerpartner`; `deckrun` is a waiting key | Small | - |
| K12 `ngplus` | Yes | Tiny (`Profile.Cycle`) | - |
| K13 calendar flags | `on:` and `day.duels` are Stage 1; `week.windays` and `bigevent` are Stage 2; `scouted` and `firsttry` are new | Small to medium | `scouted` needs a Unity hook and a day log |
| K14 `event` scope | Yes | Real engine and Unity work: a fifth scope, `Secrets.Raise`, a hook per screen, the bell drawn, a lesson pass count | Old Timers' Night (40) needs no event (check on find) |

**Ruling on the first cut.** For conditions, K1, K2, K4, K5 and K6 are enough, plus `used:` for 22. But the cut also
needs the plumbing in B2. None of it threatens determinism.

## 6. Stages

| Stage | Needs | Secrets | Size |
|---|---|---|---|
| **S1. Core** (right after the Scorebook, no calendar) | K1 (any loss), K2, K4, K5 with `used:`, K6, K12; hidden listing and "Found N"; `keepsake:` reward; pool keys; first-secret trigger; seal and unlock card; F12 Secrets page; `--secrets-test` | The first cut: 1, 4, 7, 8, 9, 10, 12, 13, 14, 15, 16, 24, plus 5 and 22 with their fixes. Content: about 12 scenes, 10 lines, 4 posters, 5 titles, 1 spread | About a third to half of the Scorebook build: one engine part, one harness test, one Unity part, one content pass |
| **S2. Deck checks and counters** (no calendar) | K3, K7 without `tpack`, K8, K9, K10, K11; `back:` and `mat:` looks with 3 new motifs; `recipe:` reward; the dry spell | 2, 3, 6, 11, 17, 18, 19, 20, 21, 23, 25, 26, 27 | Similar to S1, with more Unity wiring (context fields in about nine result branches) |
| **S3. Screen events** | K14 scope, the bell element, the lesson pass count | 28, 29 | Small to medium |
| **S4. With calendar Stage 1** | `on:`, `day.duels`, `scouted`, `firsttry`; the hidden guest (profile, guests.txt keys, calendar gate, `rate: rematch`) | 30, 31, 32, 33, 34, 35, 36, 38 | Medium |
| **S5. With calendar Stage 2** | `week.windays`, `bigevent`, `tpack`; the Old Timers' Tag Cup | 37, 39, 40 | Medium |

**Realistic first cut:** S1 as listed. If the owner wants the cut to stay first-hour only, swap First Dragon (5) and Top
of the Deck (22) for Plain Truth (3, needs K3 and `extra`) and Stubborn (11, the same K1 as Second Cup). The dry spell can wait
for S2: with 14 secrets, the open hints are few anyway.

## 7. Owner decisions

1. **Second Cup and Stubborn: count any loss / natural losses only.** Recommended: any loss. It is simpler, needs no
   new store and makes the tutorial secret near-certain.
2. **The 2005 chain: keep it, written as an original local-shop story / retarget it.** Blue-Eyes against Thousand-Eyes
   Restrict echoes a known franchise duel. Recommended: keep, with the Narrative Designer told to borrow no detail, and
   with Wren's four-hour final and Ines's win fitted into one story.
3. **Keepsakes and set completion: count them (as today) / exclude keepsakes from `CheckSets`.** Recommended: count
   them, as Gus's and the Road's already do. Two commons.
4. **Dot: rename (required), and Mondays for rematches too / Mondays for unwon duels only (as the calendar does).**
   Recommended: the calendar's rule. One gate rule for the whole game.
5. **Ring the Bell: a new bell on the alley screen / move the secret to something that exists.** Recommended: the new
   bell, drawn in code. It is the page's best "poke at the scenery" secret.
6. **Kit's recipe: after Road Rank 10 / drop the recipe and give a scene and a back.** Recommended: Road Rank 10.
7. **Old Timers' Night: a gentle nostalgia cup with the old decks / seat stronger decks.** Recommended: the old decks;
   at 150 a win nobody farms it harder than a rematch.
8. **Spend gates (19, 21, 30): accept / remove.** Recommended: accept. Each is one purchase or entry, none is "spend N".
9. The concept's own ten decisions still stand. This check agrees with its defaults, with 5 and 6 refined above.

## 8. Not verified

- Nothing was built or run. No harness, no Unity.
- Whether `firstloss` fires on a conceded loss, and how the concede dialog is laid out.
- When the Grading Desk opens.
- Whether the card view shows a card's first printing year (33).
- That `DuelTally` credits Wave-Motion Cannon's damage to it in a real duel (8); only the code path was read.
- Whether `LossStreaks` is written by Library, Ladder and alley results (only circuit, Tag Cup and guest were read).
- Tournament Pack contents (37), carried from the calendar spec.
- Card Trader copies' `Paid` value (affects only the token-to-DP note).
- The earlier 12 secrets in `CAREER-CONCEPT-2026-11-30.md` were not compared.
- Audio was not considered beyond noting that the seal and pencil sounds are new assets.
