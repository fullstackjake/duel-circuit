# TODO

Open follow-ups noticed while building, not yet scheduled. Check one off (`[x]`) when it's done; add notes under it.
UI polish ideas live in [UI-ROADMAP.md](UI-ROADMAP.md); the post-game's phases in
[POST-GAME-PLAN-2026-10-31.md](POST-GAME-PLAN-2026-10-31.md).

## End game (parked 2026-11-28; docs/dev/ENDGAME-SPEC-2026-11-25.md)

The owner parked this to build other features first. Tickets: Linear project "End game" (JAK-24 to JAK-29). Pick it up
in this order:

- [x] **Design Mika's Regional Season** (designed 2026-11-30: docs/dev/SEASON-SPEC-2026-11-30.md; the owner took every
  recommended option on 2026-11-30, so it is Design B: no ban list binds anyone). Original note: (concept C in ENDGAME-CONCEPT-2026-11-25.md): generated weekend events played
  with your own deck. Same pass as the road: reuse ENDGAME-RESEARCH and ENDGAME-FACTS, then Game, Level, Economy and
  Narrative designers (Opus), a Reality Checker, one fix round, and a spec with "Owner decisions". Its known problem: it
  can duplicate the Library and Locals, and a champion's collection solves it.
- [x] **Design the sealed draft, Gus's Time Capsule** (designed 2026-11-30: docs/dev/CAPSULE-SPEC-2026-11-30.md; the owner took
  every recommended option on 2026-11-30; its first build step is a 3-hour unattended pilot with no code change). Original note: (concept A): crack era packs and play what's inside. Its known
  problems: CPU sealed decks have no Elo or playbook (may need a harness study to rate them, a few hours unattended),
  and paid random packs next to the Alley's stakes read as gambling. The Narrative pass can be cut to save ~15%.
- Estimate for both designs side by side: 2-3 hours wall-clock, about 10 Opus agents.
- [x] **The Borrowed Road is built** (JAK-26, JAK-27, 2026-11-30; docs/dev/ROAD-BUILD-SPEC-2026-11-30.md, "As built";
  not committed until the owner says). The 11 rewards are the owner's trophy list (docs/dev/ROAD-REWARDS-2026-11-30.md),
  keepsakes worth 0 DP (`--arbitrage` A4). Open after the build:
  - [ ] **A human playtest at ranks 0-2.** Nobody has played a run by hand.
  - [ ] **Tune from `--road-sim`** (build spec, "Owner decisions after the build" 1): Rank 0 measured 48% (target
    50-65%); the house champions and a few combo decks play 20-36 points above their balanced-bot rating.
  - [ ] Small: the Pilot's Log and pin grids cut a row with no scroll hint; the "Gone" pocket has no card name; no
    button from the cleared panel to the Album page; sounds never heard; no gamepad or Windows run.
- [x] **Kit's own Tag Cup deck after Rank 10 (JAK-28, 2026-11-30;** docs/dev/KIT-DECK-SPEC-2026-11-30.md): Kit's Swordsouls
  (`decks/kit-swordsoul.ydk`, about 1640 Elo) joins Kit's Tag Cup choices; `--road-test` section 16. Not seen in the app yet.
- [ ] **Follow-ups decided later:** the B4 sinks, separately, in DP.
- [x] **The Album's Road page is built** (JAK-45, 2026-11-30; docs/dev/ROAD-PAGE-SPEC-2026-11-30.md, "As built"): 11
  pockets filled by the keepsake copy `road:<rank>`, hidden until the `road-invite` scene is seen or a Road keepsake
  is given. Nothing pays one yet: JAK-26 (the 11 cards) and JAK-27 (the Road) must call
  `CardUnlocks.GiveKeepsake(..., "road:<rank>")` on each rank's first clear and write the `road-invite` scene.
- Known risks: ratings are from the balanced bot (the owner declined a re-rate; `--road-sim` checks it); human clear
  rates sit below the greedy model at the top ranks; the RR0 to RR1 drop is near the 3-point floor.

## The day at Gus's (D1, D2 and D3 built 2026-12-02, D2 and D3 not pushed yet; docs/dev/DAYTIME-SPEC-2026-12-02.md; Linear JAK-66, JAK-67, JAK-68)

- [x] **Built (D1):** the parts of the day (Morning, Afternoon, Evening, Late, read from time spent; data in
  `campaign/daytime.txt`), regulars' hours as presence and lines (`campaign/shop-hours.txt`), the map's light, First Light,
  the Midnight Open at Late for 1 time. `--daytime-test`, `--arbitrage --only Daytime`, `-daytimecheck`,
  `-firstlightcheck`. No DP source or sink. The record is the spec's section 20; build-time defaults are its decisions
  18 to 28.
- [x] **Built (D2, JAK-67):** Last call (one saved deal a day in Late: One short, Box end, Unmarked bag, Binder page, the
  Last Tournament Pack on Saturdays) and Overtime (one more time in Late, 250 to 1,500 DP by band). Sinks only.
  `--daytime-test` steps 11-16 (80 checks), `--arbitrage` D1-D8, `-lastcallcheck`, `-daytimecheck` rows 9-14. The
  record is the spec's section 21; build-time defaults are its decisions 29 to 44.
- [x] **Built (D3, JAK-68):** the weekly Weekend Cup (8 seats; three Saturday rounds by record, Sunday's top four; a room
  you pick, seated from decks you've beaten; packs are the prize) and the weekend slot the Regional Season will plug
  into. `campaign/weekend.txt`, `--weekend-test` (86 checks, 17 breaks), `--arbitrage --only Weekend`, `-weekendcheck`
  (116). The record is the spec's section 22; build-time defaults are its decisions 45 to 58. Not pushed.
- [x] **Decided (owner, 2026-12-03):** Intermediate's 1st pays 540 of 600, exactly 90% (decision 45); a cup title week
  also pays Weekend Table 100 + Big Week 600, net +400 to +650, and that stays (decision 46).
- [ ] **For the owner's eye (D3):** read the 7 scene lines and 9 cup lines in `story.txt` and `shop-hours.txt`.
- [ ] **D3 leftovers (low):** play one real cup weekend by hand (no real cup duel was played on the board in any check);
  a title and the `weekendwin` scene in the app; the two gold lines on the Enter tab are small; a deck name with a
  leading or trailing space is trimmed on load and then not locked; no test for the sweep pack's "all played"; the
  game side builds a cup per block but shows only the first (the Season needs its own event and screen there).
- [ ] **For the owner's eye (D2):** One short carries its era's whole fee (a Master-era Common is 1,680 DP; decision
  29); the Last Tournament Pack shows on about half of Saturdays (decision 30); the struck price in the Last call row is
  small; read Gus's 18 new lines in `shop-hours.txt`.
- [ ] **D2 leftovers (low):** `--daytime-test` doesn't catch the binder floor removed at the rail (only `--arbitrage` D4
  does); a deal "Gone for today" says so only in the tooltip; `Program.cs`'s comment still says `--daytime-test` has ten
  steps (sixteen); a deal is chosen and saved even with `rule: lastcall off`; a future-day `calendarot` line in a
  hand-edited save lets Overtime be bought again (decision 44).
- [ ] **Not verified (D2):** a physical mouse on the two "Sure?" confirms (checked with a virtual Input System mouse);
  a duel played in the fifth unit of time; Windows; sound. `-roadsavecheck` on a copy of the owner's save fails "B
  opens the Album" (not D2; fixed 2026-12-03, JAK-58: the check pressed B while the old save's waiting scenes and unlock
  cards were up; it now clears them first, as a player does. 41 ok, 0 FAIL).
- [ ] **For the owner's eye:** `look: morning` is hard to tell from the Afternoon on the sunset map art; the First Light
  screen has an empty space where the coin was; the chalkboard's "Late only" line is small; read the 46 lines of
  `shop-hours.txt`.
- [ ] **Decision 18:** while another event holds the day (Tag Night), the Open can be re-entered at Late without
  Overtime. A sink paid by playing; left open. Close it if wanted.
- [ ] **Not built:** Hollis's Library advice line shown unprompted in the Morning (spec 4.2); the `slot:` lines' own
  text is shown nowhere.
- [ ] **Not verified in the running game:** guest, Ladder and won-match rematch tosses with First Light; the regulars'
  lines and the "In now" tooltip; reduced motion; Windows; sound.
- From the Evidence pass (low, not D1's): `-alleycheck` exits 0 with FAIL rows; an empty `daytime.txt` is logged as
  "missing".

## Week calendar (Stage 1 built 2026-12-01; docs/dev/CALENDAR-SPEC-2026-12-01.md; Linear JAK-59)

- [x] **Built (Stage 1):** the day of 4 time, events that cost time and hold the day, Close up, the day chip and note,
  Gus's Pick (15% off the first 10 single packs of one set a day), Saturday's Tournament Pack (5 a day at 1.5x a booster
  of its year), Card Shop Tag Night on Fridays, the shop's `day:` gate and `dayturn` hook, and the `calendar` scene. The
  data is `campaign/calendar.txt`. `--calendar-test`, `--arbitrage --only Calendar`, `-calendarcheck`, `-pickcheck`. No new
  DP source.
- [x] **Built (Stage 2, 2026-12-02; not pushed yet):** one daily challenge a day and five weeklies on the Scorebook,
  paid from the 2nd counted duel a day and the 20th a week, at most 1,500 DP a week (`accomplish.day`,
  `accomplish.week`). `--calendar-test` steps 17-21, `--arbitrage` Q5b Q6 Q7b Q9b Q11, `-calendarcheck` rows 11-16.
  The record is the spec's section 19; build-time defaults are its decisions 25 to 34.
- [ ] **Stage 2, not verified in the running game:** Big Week through a real Locals title, Library cup clear or Ladder
  climb; a weekly paid by played duels; the week cap; New Game+ with challenges; the Road panel's challenge line; the
  new screens at 1600x900 and 2560x1440.
- [ ] **Stage 2, low:** the check screenshots pin dailies on weekdays they can't fall on; the Scorebook's group
  headers and the tooltip body are small at 1280x720; a `calendardaily` naming an unknown id leaves the day without a
  daily; the `--break` cases swap expectations and don't break the engine; an older Stage 1 build that saves a
  Stage 2 save drops the challenge lines (decision 32).
- [ ] **`CalendarSchedule.NeededTagCups` returns an empty list.** So the "nothing required is day-only" guard in `Check`
  does not cover Tag Cups. Nothing needs a Tag Cup today. Fill it in before a circuit or cup requires one.
- [x] **A held day lets single duels run past the day's 4 time.** Kept as specified for Stage 2 (spec decision 25): a
  day pays its daily once however long it is, and the week cap and minimums bound the rest (`--arbitrage` Q6's
  held-day loop). The owner may still change it.
- [x] **Four older `-shopcheck` rows that wait for a key press fail** on builds from before this feature too.
  Fixed 2026-12-03 (JAK-64): a check problem. The Road's invite scene sat over the screens from step 11 on, so the keys
  went to the story; the check now holds the invite. 175 ok, 0 FAIL.
- From the Evidence pass (all low): the Tag Night header says "Takes 2 of today's 4" on a day its unwon matches are
  gated; `-calendarcheck` row 9 does not assert DP and rows 2 and 8 have clauses that pass with the feature off; no app
  check opens the Album's Find Packs on the Pick or plays an event duel through the real result branches; a malformed
  `calendar` save line silently restarts the week; a `calendarseen` ahead of today hides turn notes; in the shop the next
  shelf header sits flush under Today's rows on days without the teaser row, and the product row repeats its name.
- `-roadcheck` row 15b can hang when a new save's route has no reroll offer (older than the calendar). Fixed 2026-12-03
  (JAK-64): the row picks a rank that has a reroll offer (moving the salt on if none has), and an exception in the rows
  of `-roadcheck`, `-roadsavecheck`, `-roadsaveclear`, `-alleycheck` and `-shopcheck` logs a FAIL line and quits.

## Gus's Scorebook (built 2026-12-01; docs/dev/CAREER-SPEC-2026-12-01.md; Linear JAK-57)

- [x] **Built:** the career record (stats, 14 bests, card, deck and partner tables), 26 in-duel accomplishments (17 pay
  25 DP again, at most 75 a duel and half the win's DP), 24 career lines in four tiers, 26 titles worn from the Locker,
  24 trophy posters, an old save's one-time back-fill, and the Scorebook screen. The data is `campaign/accomplishments.txt`.
  `--career-probe`, `--career-test` (104 checks), `--arbitrage --only Career`, `-careercheck`, `-scorebookcheck`.
  Pushed 2026-12-01.
- [ ] **Secrets are parsed but switched off.** `hidden:` entries load and validate and nothing offers them; they wait
  for the secrets design. Daily and weekly challenges (`day`, `week`) are live since the calendar's Stage 2 (JAK-59).
- [x] **`-alleycheck` rows 7, 8 and 23 fail** on the build from before this feature too (row 23 expects two posters; the
  Road added one). Fixed 2026-12-03 (JAK-58), see the entry under the Champion's Circuit.
- [ ] **A monster turned face-down by an effect counts again when flipped.** The observer sees no Set or summon message
  for it, so the flip is counted as a new play.
- [ ] **The Road result panel gets its "Accomplished:" line through the opponent string.** It wants a proper hook.
- [ ] **`Accomplishments.IsEarned` is private and the Scorebook copies it.** Make it public and share it.
- [ ] **Owner question: should the best win streak count tag wins?** It does now.
- [x] **Harness gaps the evidence pass found:** `--career-test` steps 16 and 17 cover the tie rule, the "lowest LP
  below 8,000" guard and the corrupt-save cases (a duplicated `careerhand` line, `acc <id> 0 ...`, a duplicate data id,
  counters stopping at 100,000,000) and a duel settled twice counting once. `-careercheck` rows 14-24 run the guest,
  guest tag, Ladder, cup, Tag Cup, Locals, alley bracket, round and alley paths, the pending unlock cards and the
  results matching; `-scorebookcheck` rows 10-11 the sort and the empty Locker. Each new app row failed against a game
  broken on purpose.
- [ ] **Still open from that pass (Linear):** JAK-61 accomplishment pay and the Tag and partner tables played to a real
  win on every path (the path rows end by the CPU conceding); JAK-62 a real gamepad, Windows, very large windows and
  text sizes, audio; JAK-63 the cosmetic points below.
- [ ] **For the owner's eye:** locked titles are hardly fainter than owned ones; BEST shows on TURNS for any first
  counted win; the Scorebook's first group row is cut by the bottom fade; "▴" and "▾" draw through the symbols fallback.

## The Champion's Circuit (built 2026-11-30; docs/dev/CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md, "As built (2026-11-30)"; Linear JAK-31)

- [x] **Built (B2 of the game review):** New Game+ after a Gauntlet clear is a harder second lap: 18 stronger decks at full
  strength (`ngplus:` lines in `circuits.txt`), prizes once per save, a first win pays 150 + a quarter of the first-lap win
  DP, the three gated No Limits upgrades, the Recipe Book kept across New Game+, tag partners bringing their champion
  deck. `--champions-test`, `--arbitrage --only Champions`, `-championscheck`. Not committed until the owner says.
- [x] **The guest New Game+ pay oddity** (see "The climb" above): closed by the same build.
- [x] **The Recipe Book and the tag partners' choices after New Game+:** the Recipe Book no longer relocks, and a partner's
  choices no longer shrink to their first deck (kept recipes count; spec section 2.7).
- [ ] **The measurement is not finished.** Its remaining runs and the `ng:` toss and wall advice files
  (`campaign/toss-advice.txt`, `campaign/wall-advice.txt`) are not written, so the Stuck? advice and the toss tip in a
  champion lap fall back to the unmeasured path until they are.
- [x] **`-alleycheck` fails 4 rows (7, two of 8, 23) and needs an owner.** Row 23 expects two posters; the Road added
  one. Fixed 2026-12-03 (JAK-58): all check problems, no game bug. Rows 7 and 8: the Road's invite, then Gus's Scorebook
  scene, sat over the duels (now held and marked seen). Rows 12 and 13 then needed the clock at Late. Row 17 read the
  combo meter too late. Row 23 compares the posters that wait on the wall. 229 ok, 0 FAIL.
- [ ] **Left from JAK-58/JAK-64 (low):** the app-wide exception handler (`DuelController.cs`, "Check>d__") still misses
  local-coroutine frames in the checks not touched here (`-albumcheck` and others); `-roadcheck`, `-roadsavecheck` and
  `-alleycheck` exit 0 with FAIL rows; a `-roadcheck` that quits on an exception doesn't put the window size back; old
  road logs show rows 9, 14 and 22 failing now and then (not reproduced in 15 runs).
- [ ] **The champion bond line fills its small box at 1280x720.** Check the Tag Cup screen's bond line there.
- [ ] **Character `win:`/`lose:` lines may name old-deck cards in a champion lap** (the versus lines are covered by
  `ngline:` and `ngfinalline:`; the lines after a duel are unchanged).
- [ ] **Not checked:** 1920x1080 and Windows.

## Rewards that feel like rewards (built 2026-11-30; docs/dev/REWARDS-SPEC-2026-11-30.md, "As built (2026-11-30)"; Linear JAK-34 with JAK-9)

- [x] **Built:** the results count-up and five tiers, the unlock cards one at a time, the Trader button (key T), the pack
  reveal (wrapper, rarity pills, spotlight, sweeps, fast-forward), Recipe Book packs on the pack screen.
- [ ] **The owner's feel pass.** Nothing has been timed by hand: the wrapper's 0.35 s, the count-up's pace, the spotlight's
  0.9 s, the crown's 1.8 s. Judge them at normal speed.
- [ ] **Sounds never heard.** Every check runs muted and reads `Sounds.Log`. Listen to the count-up ticks, the chimes, a
  card's arrival and a pack with an Ultra Rare or better.
- [ ] **Not tested:** a real gamepad (the checks use a test pad), Windows.
- [ ] **The crown's three lines are placeholders** (the spec's decision 10): a Narrative Designer may reword them.
- [ ] **Not built, by choice:** a speed setting (any input finishes the count-up).

## Audio pass 1 (built 2026-11-21; docs/dev/AUDIO-PASS-1-SPEC-2026-11-20.md)

- [ ] **The owner's listening pass.** Nothing has been heard: every check runs muted. Do the spec's "Listening pass"
  list (about 10 minutes): the sliders, hover (pleasant or chattery?), the coin, phase and LP ticks (too busy at speed 4?),
  a 3-link chain, set / banish / Graveyard / destroy, `win` and `lose` in the music's key, a 3 s pause, a final blow at
  full volume (no crackle, no pumping), a pack with a Secret or better, switching to another app, Ilse and Vera, a draw game.
- [ ] **From the evidence pass (docs/dev/EVIDENCE-2026-11-21.md, sections 5 and 6):** the Settings screenshot never shows
  the "Mute in the background" row's button (`DebugShowRow("Master volume")` scrolls it under the fade; finding 3); steps
  that assert less than the spec: its section 6.
- [ ] **Not verified:** a real output-device switch (the check simulates it); manual dev launches fading out in the
  background (check runs ignore real window focus, so only a hand test shows it); Windows.
- [ ] **Audio pass 2** (its own spec): more music (variety in the duel themes; own themes for Ilse and Vera, who borrow
  Nocturne's and Rhea's for now), and the warnings in `--audio-check` row 8 (small-speaker table, aliasing).
- [ ] **Character text blips** (decided later, 2026-11-20).
- [ ] **`docs/dev/UI-ROADMAP.md` item 22** (2000 LP, seven layers): the audio spec's section L asks for it; not updated.

## The climb (built 2026-11-21; docs/dev/THE-CLIMB-SPEC-2026-11-20.md)

- [x] **Early skills: full strength** (done 2026-11-21; spec "As built", "Full strength"). All 24 Novice and Intermediate
  characters at 1.0 and three new deck swaps; five of six circuits are in their harder bands and no match is under 20%.
  The 1.0 data is in the working tree, not committed.
  - Decided (owner, 2026-11-21): after the full-strength data round (all 24 Novice and Intermediate characters at 1.0;
    starter decks then win 46-50% in Novice and 37-41% in Intermediate, and no own-theme easier decks exist), the Game
    Designer plans the deck choices that bring those bands into band, allowing a deck outside a character's theme or a
    different character where needed; one more data round follows. The 1.0 data is in the working tree, not committed;
    the committed game stays at 0.85 until then.
  - [ ] **Trap Masters Cup is about 3 points easy** (65.1 against a ceiling of 62). Kept: without the swap its Domain
    Monarch match was under the floor.
  - [ ] **The stars come from deck ratings, which don't match measured difficulty in these bands** (owner: keep for now;
    later derive them from measured rows).
  - [ ] **Not re-measured at 1.0:** the Novice Tag Cup and Nocturne's tag duel (`--wall-study` doesn't play them); the
    Library cups, the other Tag Cups and the guests where the raised characters play; `--difficulty`; Mekk-Knight.
  - [ ] **Domain Monarch and Floowandereeze recipes** are now met only in Library cups, so they are winnable only after the
    campaign.
  - [ ] **Ostrand's `partner:` line** still says "Try to carry yourself like a Monarch." (left as is).
- [x] **"Best first deck"** stays on Warrior's Charge (decided 2026-11-21): the measured rule picked Legendary Dragons with a
  skilled pilot, and a beginner needs the kinder start.
- [x] **Loss-farming (Game Designer).** Conceding in a match you haven't won still pays level-up DP (about 110 DP a duel
  late on); a rematch's level-ups pay tokens only. Left for now (owner, 2026-11-21). **Fixed for concessions (JAK-56,
  2026-12-01, docs/dev/CONCEDE-FIX-SPEC-2026-12-01.md):** a conceded loss, or a duel left mid-way and settled at the next
  load, counts as a loss but pays 0 DP and 0 EXP in circuits, Tag Cups, guests, Library cups, the Every Era final and the
  Ladder; a loss played to the end pays as before (the 2026-11-21 ruling stands for those). `--arbitrage` section 18.
  - [ ] **Not verified (JAK-56):** a guest, Tag Cup or Library cup concession through the real UI (a circuit match and a
    ladder seat are asserted in app checks; an Every Era round is seen on a `-finalcheck` shot); Locals and the alley still pay a conceded loss's EXP (bounded by
    the entry fee and the stake, left as is).
- [ ] **Not re-measured after the skill raise:** the Library cups (their Stuck? odds read a little easy until the tuning
  pass's Library step); see the full-strength list above for the rest.
- [ ] **Not verified:** a real played duel ending in a rematch (the checks go through the engine and the screens).
- [ ] **From the evidence pass (docs/dev/EVIDENCE-2026-11-21.md, section 5; all low):**
  - `-climbcheck` refuses a folder with a save, but the game has already migrated and rewritten that save on load (finding 1).
  - No check draws a live final line on the versus screen: `ClimbCheck` swaps in a fixture line; the longest, 89
    characters, is unseen (finding 2).
  - The stars are about 10.7 px at 1280x720 (16 px at 1080), gold against grey is close (finding 4).
  - Steps that could pass with the feature broken, or assert less than the spec: its section 6.
  - [x] After New Game+, a "once" guest beaten before pays the full win rate without the prize (as built; flagged for
    the owner: does he expect 150?). Done 2026-11-30 (JAK-31): a guest beaten in an earlier cycle pays the rematch rate,
    150 DP with token-only level-ups, and every guest's prize pays once per save.

## Type scale and fonts (R1, R2 and R3 built 2026-11-21; docs/dev/TYPE-AND-FONTS-SPEC-2026-11-21.md, "As built: R1", "As built: R2" and "As built: R3")

R1 (fonts, helpers, checks, licences), R2 (the scale on the shell screens, the text rule) and R3 (card faces, slab labels,
the deck editor) are built (R1 and R2 reviewed, one fix round each; R3 had a fix round and an Evidence pass,
[EVIDENCE-2026-11-21c.md](EVIDENCE-2026-11-21c.md)). Nothing is committed. Open:

- [x] **R2: the scale on the shell screens** (built 2026-11-21; spec "As built: R2"). The owner hasn't confirmed the R2
  and R3 choices in the spec's "Owner decisions".
- [x] **R3: card and editor text** (built 2026-11-21; spec "As built: R3"), and the deck editor review's M1, slab labels,
  and the text rule's exclusions (only the board's developer layout is left). The owner hasn't confirmed the R2 and R3
  choices.
- [x] **One Evidence pass over R2 and R3 on one build** (done 2026-11-21: 51 runs, see EVIDENCE-2026-11-21c.md).
- [x] **Follow-up to the evidence pass (2026-11-22):** the `-layoutcheck` long yes/no step passes when the text fits or
  scrolls (it failed at 1600x900); `-plaincheck` step 17 also checks what must be absent below 70, 150 and 200 px and
  reads `CardFoil`'s real material; the pictured-tile step checks the line is the card's name.
- [ ] **A deck name with rich-text tags is drawn as markup: partly fixed.** `Ui.Plain` shows the name as typed on the
  editor's "with …" line, the Decks list, the campaign deck picker, the tag partner lines, the duel plate and the
  matchup picker. Left: the editor's status lines that carry `_deck.Name`, the campaign's "Deck: …" lines and status,
  and the tag-match deck strings. The evidence pass's odd-name editor run was not repeated after the fix.
- [ ] **An emoji in a deck name disappears** (evidence, finding 3): a known limit of legacy `Text`, nothing breaks.
- [ ] **The board's card detail at Larger text cuts mid-line with no "more" cue** (evidence, finding 6; the text scrolls
  under a mask, so the rule passes it; probably older than R2).
- [ ] **The hand's big Level digit overlaps the "LV n" chip text** (evidence, finding 7; older than R2).
- [ ] **`-tagcheck` can time out on a long loop** (evidence, finding 4: once, "1 swaps, turn 2"; the rerun passed; not
  R2 or R3).
- [ ] **Runs with pictures at 1920x1080 and 3024x1964 were not run.**
- [ ] **Checks not run in the Evidence pass:** `-finalcheck`, `-laddercheck`, `-musiccheck`, `-matcheck`, `-ordercheck`,
  `-versioncheck`, `-artcheck`.
- [ ] **The live stat strip's look:** it is Barlow Condensed SemiBold (spec section 3) and reads smaller than before in the
  same band. For the owner to see.
- [ ] **The Mac app in `build/unity` is still 0.3.0, without the fonts.** Rebuild it when the owner asks.
- [ ] **Windows is untested.** Run `-typecheck` on the PC (R3's checks too): its log shows which font draws each fallback character (Greek
  letters in three card names, the katakana middle dot in seven, two Chinese characters in one card's text, arrows).
- [ ] **About 100 script lines still use rich-text `<b>` / `<i>`,** which draw as synthesized bold or italic on Barlow.
  The glyph corpus lists them as `# faux` lines and `-typecheck` step 6 prints them. Among them: the shop's opened-card
  info and the grading desk's names at display size.
- [ ] **Not verified:** a real missing font file (the fallback to the built-in font); a real 4K screen; that the wallet
  step would fail without its fix.

## Plain cards (built 2026-11-21; docs/dev/PLAIN-CARDS-SPEC-2026-11-20.md, "As built")

Built and reviewed (one fix round). The Evidence Collector's report is
[EVIDENCE-2026-11-21b.md](EVIDENCE-2026-11-21b.md). Open:

- [x] **Text is small** (docs/dev/EVIDENCE-2026-11-21b.md, finding 3; fixed by R3, 2026-11-21: every card text is 7 px or more on screen). Inside Standard plain cards it is about 5 px at
  1280x720 and can't be read; deck-tile and field-card names are 6-7 px. The type scale build is where this gets fixed.
- [x] **Sparkle foil hides a name** (evidence, finding 8; fixed by R3: foil follows the face's variant, no region crosses the name): a whole-card sparkle foil can make a plain card's name hard to
  read in the editor.
- [ ] **The hand's big Level digit** now sits partly over the "LV n" chip (evidence, finding 5; the glyph is clear of it).
- [x] **`-themecheck`'s story crossfade step** fails now and then at exactly its 0.54 s floor (evidence, finding 6; old):
  widen its margin. (done 2026-11-21: the step measures in the fade's own clock, with a floor of 0.566 s and at least 17
  frames; the fade itself is unchanged)
- [ ] **Weak steps:** the evidence report's list of steps that could pass with their feature broken is its section 7.
- [ ] **The Spell glyph can read like a wifi symbol.** Look at a redraw.
- [ ] **The collection editor shows one more face than its check expects.** Unexplained; most likely the card detail's
  face.
- [ ] **Weak audit steps** (from the review): counts that can't come up short, and an expected count of 0 for the box
  summary and for the theme check's Card Trader, so they can't fail on a missing card.
- [ ] **Not tested** (evidence report): a real 4K screen (the largest run was 3024x1964), whether any tile is blank one
  second after the editor opens, real mouse input. Also not verified: the rarity mark's tilt on a moving pointer, Windows.
- [ ] **Re-check the "QCSR 25" mark** (the Card looks item below: invisible on full-text cards) on plain cards.

## Next specs (decided 2026-11-21)

- [x] **Plain cards** (docs/dev/PLAIN-CARDS-SPEC-2026-11-20.md): built 2026-11-21 (section above).
- [ ] **From the game review** (docs/dev/PRODUCTION-REVIEW-GAME-2026-11-20.md), each its own spec: Vera's rival matches,
  the Champion's Circuit (New Game+; built 2026-11-30, see its section above), Hollis's lessons, Gus's puzzle book.
  Tickets: Linear JAK-30 to JAK-33 (project "New content"); the rewards screen (built 2026-11-30, see above), editor
  extras and audio pass 2 are JAK-34 to JAK-36.
- [ ] **From the UI review** (docs/dev/PRODUCTION-REVIEW-UI-2026-11-20.md), each its own spec: the type scale and
  fonts (the owner picks one of the three font pairs in the Plain cards spec's appendix), then pack opening and results.

## Deck editor (click to focus, 2026-11-19; docs/dev/EDITOR-CLICK-FOCUS-SPEC-2026-11-19.md)

- [x] **Leftovers from the final test pass (docs/dev/EVIDENCE-2026-11-19b.md), all small:** after Sort or Clear the
  status line keeps the previous "Added ..." text; a focused top-left deck card's ring draws along the test hand
  overlay's edge; "▼ more" touches the last faded line at 1920x1080; Enter on a Side Deck copy adds the new copy to Main;
  `-focuscheck`'s "closing the editor leaves no message" step can't fail, and opening a deck from the list mid-feedback
  has no step.
  - Done 2026-11-20 (docs/dev/EDITOR-QUICK-FIXES-SPEC-2026-11-20.md, part G): all five. Sort and Clear write the status
    line; no ring under the test hand; "▼ more" has its own strip; Enter on a Side Deck copy adds to the Side Deck; the
    two check steps are strengthened or added.
- [ ] **The rest of the editor review** (docs/dev/DECK-EDITOR-UX-REVIEW-2026-11-19.md):
  - [x] Unsaved changes lost on a second Back (done 2026-11-20: the Save / Don't save / Cancel question and the dot on
    Save), "No limits" as the default list (free play opens on the newest TCG list), two-word search ranking (exact
    words first, in the editor only) and free play's "Not owned" (no ownership line in free play).
  - [ ] Small text at 1280x720 (M1).
- [x] **The ban list menu (M2)**: built 2026-11-28 (docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md, "As built").
- [x] **Save as / Rename (M5)**: built 2026-11-28 (same spec).
- [ ] **Delete still uses "click Delete again"** (owner decision 5 of the quick-fixes spec: leave it for now). The
  alternative is the same dialog (Delete / Cancel), about an hour.
- [ ] **Not verified (2026-11-20 quick fixes):** the keyboard, mouse and controller by hand (the checks use test devices,
  and `-editorcheck`'s `/` step can't fail with the test keyboard); a real window resize for the problem-line click
  targets; the Back Alley theme; sound; Windows; the legacy Input Manager branches (`#else` paths of the new key code).
- [ ] **Back, then Save on a rebuilt deck:** "Choose how to save, then leave." is set on the status line under Save's
  own bar, so nobody sees it (`DeckEditor.Leave.cs:110`; docs/dev/EVIDENCE-2026-11-20.md, finding 1).
- [x] **Picking a ban list by hand isn't an unsaved change:** now it is, in free play only (campaign decks don't store a
  list). Built 2026-11-28 (docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md; EVIDENCE-2026-11-20.md, finding 2).
- [ ] **A 200-character search with no results** shows only "On: …" and a chip that wraps into two tiny lines
  (EVIDENCE-2026-11-20.md, finding 3).
- [ ] **From code reading only (EVIDENCE-2026-11-20.md, smaller notes):** a leave-dialog title over about 140 characters
  loses its end; `/` is read as a physical key and may not work on non-US keyboards; two doc comments
  (`DeckEditor.Filters.cs:20, 286`) still cite `Find`'s old signature.
- [ ] **Check steps that assert less than they look** (EVIDENCE-2026-11-20.md, section 6): Ctrl/Cmd+S while typing,
  Ctrl+F's selected text, the `/` step, Delete's old question, Extra/Side order for problem clicks, the Ban Pass P.
- [ ] **Decks with no ban list note** (campaign decks opened in free play, older free decks) now open under the newest
  TCG list and can read illegal there. As decided; noted so it isn't a surprise (EVIDENCE-2026-11-20.md, finding notes).

## Editor bundle (built 2026-11-28; docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md)

Ban list menu, Save as / Rename, Find in packs (Linear JAK-35, JAK-37). Not verified:

- [ ] Windows (the whole bundle).
- [ ] Controller B on the new panels (ban list menu, name dialog, Find in packs).
- [ ] The Recipe Book -> editor -> buy -> shop route through the real UI (the check used `Open(visit:false)`).
- [ ] A 1920x1080 shop-opening tag clip that predates this change.

## Card Trader in Find in packs (built 2026-11-29; docs/dev/EDITOR-TOKENS-SPEC-2026-11-29.md; Linear JAK-48)

The deck editor's and the Album's Find in packs show a Card Trader row (key T), and the Album's buy no longer shows the
duel board behind its question. Not verified:

- [ ] Real mouse and controller outside the checks (the pad's Up to the row, A on it, the Trader's question).
- [ ] Windows.
- [ ] Audio: the `token` sound on a trade was only logged, never heard.

## Recipe menu and Replay Lessons (built 2026-11-29; docs/dev/RECIPES-LESSON-SPEC-2026-11-29.md; Linear JAK-49)

The editor's Recipe button (or R) opens a recipe menu; Replay Lessons show a "Preparing the lesson…" overlay, jump to the
key turn a slice a frame, have a way out (Back to Recipe Book, Esc, the lesson menu) and no Rematch. Not verified:

- [ ] Real gamepad on the recipe menu and the lesson's exits.
- [ ] Audio.
- [ ] Other machines (the lesson's timing was measured on one Mac).
- [ ] **First open of a lesson still has one ~0.2 s frame** while the playmats are painted. Not part of JAK-49.
- [ ] In a lesson, **< Back**, **Restart** and **Moments** still jump in one go (as in every replay).

## Card looks (from the 2026-11-07 build; docs/dev/CARD-LOOKS-PLAN-2026-11-07.md)

- [ ] **Frame time not measured.** The app has no fps or frame-time log. Measure the deck editor and a full board on
  the slowest Mac available. The shader cost is estimated at about 2x the old one for Secret cards at board size;
  the cheap fallbacks are to skip the 45° band and the Shatterfoil Voronoi search when `_Small` is 1.
- [ ] **First-ever view stalls once.** The deck editor's first open of uncached HD cards took about 2.5 s; after that
  it's about 200 ms. A background pre-warm of the decks' cards at idle would remove it.
- [ ] **Still weak by look:**
  - the QCSR "25" mark is invisible on full-text cards;
  - Ultimate's stars look brownish;
  - grades 10 and 7 are close at board size;
  - Rare vs Common on the board rests on a 5 px silver name;
  - Pharaoh's glyphs are a little neon in the lobe;
  - the slab glare is faint over very bright cards;
  - the detail picture's rarity tag and Artwork chip stay flat while the picture tilts.
- [ ] **Not built:** wear on card backs (back-edge whitening), mesh foil curl, tilting slabs, tilting pack reveals and
  the spotlight (their stats strip is a sibling), 3D or parallax art layers.
- [ ] **The live tilt spring was never watched on screen.** The checks use fixed tilts. Check the feel, and that the
  side under the pointer dips away.

## Story screen and art

- [x] **Story scenes have no backgrounds.** (done 2026-11-06: 11 code-drawn places, a place: key per scene, crossfades) Every scene plays on the same dark screen: the shop door "after closing",
  the back room, "out front" at the corkboard. The two Every Era epilogue scenes run on with no visual change between
  them. A backdrop per place (shop floor, back room, corkboard), picked by the scene, would carry the moves.
- [ ] **Portraits cut off on the right.** Ilse, Garunix (fire-king-snake-eye) and Volta Raijin (thunder-dragon) have a
  hard vertical edge on the right of their story portraits (seen in the `-finalcheck` shots), and the name plate covers
  the bottom right of Ilse's. Re-crop or extend the art.

## The Every Era final and the Library

- [ ] **Re-measure four of the final's rounds at 72 duels.** goat-control, six-samurai, kozmo and eldlich rest on
  24-duel measurements (±20 points) in campaign/library-advice.txt: library keys 0.3, 2.3, 5.3 and 8.3.
- [ ] **No round of the final has been won in a real duel by automation.** `-finalcheck` plays round 1 for real and
  concedes, then records the wins and plays the real results screens and story. The QA stand-in can't reliably beat
  these bosses; a seeded win (or `-qaplay` reaching the final) would prove the whole path.
- [ ] **No Library cup duel played to its results in the app.** The checks reach a cup's versus screen; the Champion's
  table has never been played in the app either.
- [x] **A results screen can open over the next duel.** `ShowCupResults` and `ShowRoundResults` wait 2 s and only check
  that a cup (round) is still set: pressing the board's Rematch within those 2 s shows the old duel's results over the
  new one.
  - Done 2026-11-05: every delayed results screen checks a duel serial and drops itself if another duel or replay started (all 2 s waits share one helper); a final check step races it.
- [x] **Partner-deck edits count as yours for a cup's Format Master stamp.** The final excludes them (a partner's edit
  is theirs to bring); the stamp's "deck you built" check doesn't.
  - Done 2026-11-05: the stamp and the final share `Loaners.IsYours` (`Library.CountsForStamp`); the results say "a partner's edit is theirs to bring".
- [x] **The final's panel calls a custom loaner "ready".** Its Your deck line uses the cup's problems, which don't flag a
  loaner; the round's versus screen refuses it.
  - Done 2026-11-05: the panel, the round's versus and its start share `CampaignState.RoundProblems`.
- [x] **A round's result line skips the Yata-lock message** the cup duels show when a duel ends by Yata-lock.
  - Done 2026-11-05: a shared `YataLockLine` (verified by reading: no check can force a Yata-lock ending).
- [x] **The Every Era poster hard-codes the final.** `Posters.cs` checks six `lib:every-era.N` keys rather than asking
  the Library, so renaming the final or changing its round count breaks it silently.
  - Done 2026-11-05: the poster asks the loaded Library for its final (`Posters.Library`, set by `Library.Load`).
- [x] **Replays always show the default mats**, not the era mat you had on (the mat isn't recorded).
  - Done 2026-11-05: replay format 5 records each side's mat when the duel picked one by name; format 4 still loads.

- [ ] **Bug batch follow-ups.** Decided (owner, 2026-11-05): a bracket's Stuck? keeps counting by bracket round; the
  alley brackets keep the rating-based Make it yours offer; engraving skips a partner's edit like the Format Master
  stamp (being built with the Invitational). Guest and Tag Cup result lines show the Yata-lock line too (2026-11-06).
- [x] **The game's logo** (owner's art, 2026-11-05): art/logo/logo.png on the title screen and the menu (the text title
  stays as the fallback); the Mac app icon from unity/Assets/Art/AppIcon.png (the logo on a square transparent canvas).

- [ ] **Not verified (2026-11-05 bug batch):** the round's Yata-lock result line is checked by reading only; no check
  can force a Yata-lock ending. A scripted Yata-lock finish in `-finalcheck` would prove it.

- [x] **A held-back Invitational finish has no exit if its No Limits Pack can never be filled.** (done 2026-11-06: settled
  at the next launch, the packs owed until the pool can fill) `Brackets.Finish` keeps
  the bracket unpaid (so the packs can't be lost) and every Finish retries, but while it's held `EnterBlocked` refuses
  every bracket. Unreachable today (Opening needs every field build ready, which fills the pool); it could happen only if
  a build went back to `ready: no` after a player entered. A fallback: pay the DP and record now, owe the packs.

- [x] **Faces for the alley's nameless regulars** (owner's art, 2026-11-05): 40 portraits in
  art/portraits/alley-grunt-01..40.png (the second of the owner's two sheets, cut and trimmed). A regular's face is
  picked by its handle (`Portraits.GruntFor`), on the table panel, the bracket, the versus, the duel board and replays.
  The sheet's cells were small (about 190 x 150), so the faces are softer than the ~300 x 350 character portraits; a
  higher-resolution export would drop straight in.

- [ ] **From the overnight work (2026-11-06; docs/dev/OVERNIGHT-2026-11-06.md):**
  - QA (docs/dev/QA-OVERNIGHT-2026-11-06.md, 320 duels, no real bugs): saving a deck that already is its recipe still
    offers "save as new" and piles up identical copies (Gadgets (3)-(13)); the campaign header's wallet line wraps at
    1280x720; the QA harness remembers its "second deck" across a -qacontinue run (tooling only).
  - Shop keys: Left/Right in single-column lists turn the page (or do nothing?); Enter never buys (add a confirm and let
    it?); should the d-pad drive the new highlight instead of the virtual cursor? Moth's van has no arrows yet.
  - Story backdrops: nl-restored changes rooms inside one scene (split it, or allow a place change mid-scene); the
    Black Market's tarp and Nyx's lantern table could get places of their own; owner art goes in art/backdrops/<place>.png
    (11 keys; drawn at a 0.62 tint, and the theme check measures brightness).
  - The CPU's removal timing: covers MST-style pure removal only; a monster quick effect that destroys a chained Normal
    Spell (Ryzeal Detonator, SPYRAL Sleeper, Breaker) still wastes its use. "Destroyed own Spell/Trap" (Heavy Storm with
    the CPU's own set cards, 33 per 300 Beginner games) is untouched: a deliberate trade or a blunder? Artifact
    Sanctum's own trigger can destroy the CPU's Moralltach (pre-existing).
  - A held-back Invitational settles only at the next launch (no in-session button).
  - **Possible bugs (measurements, docs/dev/TUNING-MEASURE-2026-11-06.md):** nl-yubel and nl-yubel-brawl stop at the
    prompt cap in 1.5-3.3% and 1.1-2.2% of endless duels, some on turns 2-3 (a stalled prompt: find the prompt);
    nl-branded reaches turn 40 in 2.2-3.3%; one `--peak-check` duel (Lacrima's 60-duel run) hung in the engine's
    get_attack_target, and the peak check has no prompt cap or turn limit (add both). Outer Entity Azathot is never used
    (0 of 60).
  - Done 2026-11-06 (docs/dev/NEXT-BUILD-2026-11-06.md): the QA items (Save on an unchanged deck says so, Save as new of a
    deck you have opens it, the wallet is three scaled lines, the QA harness skips its second-deck check after other
    duels; the -qacontinue fix is compiled, not run) and both possible bugs (one bot loop under Nightmare Pain's forced
    attack: 0 stalls in 20,000 endless duels, Lacrima's peak check finishes; `--peak-check` has a 40-turn and 8,000-prompt
    cap; `--forced-attack-test`). nl-branded's turn-40 games are real long games, not a stall.

- [ ] **From the 2026-11-06 build (docs/dev/NEXT-BUILD-2026-11-06.md):**
  - Done 2026-11-06 (second batch): the two CPU misplays. Battle memory is keyed by card identity (DuelContext
    `MonsterIdentity`), and "Cannot be destroyed by battle" is read in any case with conditions rejected; attacks into a
    battle-proof monster whose controller takes no battle damage, or that reflects it, score -1. Paired A/B 1,240 duels:
    fixed 548, old 544, no deck dropped; `--battle-misplay-test`. Left open: attacks that pay off through the attacker's
    own battle trigger (B.E.S. counters, Gladiator Beast tag-outs) aren't valued; case-sensitive text matches in
    `SmartDuelist.Sense.cs` ("cannot attack": Forbidden Crown) and `Drawbacks.cs` (Gimmick Puppet Nightmare, The Big
    Saturn, five "opponent's field" cards); in Albion seed 701115 a Blackwing - Zephyros the Elite survives every battle
    with no visible protection (worth a look); MSG_SHUFFLE_SET_CARD keeps identities with zones.
  - The core sets `attack_cancelable` even under EFFECT_MUST_ATTACK (processor.cpp ~1871/2048); worked around in
    SmartDuelist, the core is untouched.
  - Not run: the full `--peak-check all --games 60`. Gumblar Gail's turn-40 line is OFF (3.6%) at `--endless-test --games
    3000`, before and after the fix (new since the overnight run).
  - **The Champion's Ladder** (owner, 2026-11-06: committed): Ilse's "ladder" and Junia's "other doors" lead there. A
    planned feature, not specced.
  - Vera's last match: a post-final guest on a warriors build that waits on its traps (owner: yes, later).
  - Story items the writing pass left: `after:`/`before:` gates for story scenes (review item 7); alley-upstairs on
    antewin; trimming gus-lessons and novice; `[open]` variants of alley-kit and nl-first-visit; Rhea and Seraph never
    mentioned; New Game+ story; the `regular:lose:card:<card>` hook.
  - Vera's rematch plays her circuit warriors deck (6 traps, aggression 0.95), so it doesn't "wait on its traps" as the
    owner asked: a trap-waiting build (new list or a per-guest personality) is for the tuning pass (owner, 2026-11-06).
  - **App checks write into the player's real preferences:** the built app's PlayerPrefs domain is
    `com.ygocampaign.game` (window size and position, foils, music volume, response settings), shared by the owner's
    installed game and every check run; checks that resize the window or toggle settings leave them there. Give checks
    their own prefs domain or restore what they change.
  - The theme check's story crossfade timing failed once at exactly its 0.54 s minimum (passed on rerun): widen its
    margin. Hover shows under the pointer while the game is in the background (IgnoreFocus); a "card not hit at its
    centre" count in the cover watch is cards mid-redraw, not covers.
  - Ada Quill (the Ladder's top) has no portrait yet (`art/portraits/ladder-top.png`).
  - Ilse: her guest row's status says "they can partner you" (no pronoun field); a sixth guest wouldn't fit the compact
    rows; the layout check never visits the guests screen; her real duels aren't played to the end in any check.

## Economy and levels

- [x] **The results EXP line at level 99 shows nonsense** ("49,750,980 / 5,050 EXP to level 100") when EXP passes the
  cap. Only test saves get there so far; show "Max level" instead.
  - Done 2026-11-05: "Max level" on the results and the Card Trader header.
- [x] **Route every DP sink through `Profile.Spend`.** Only era mats and engravings feed the `DpSpent` ledger; packs,
  outright buys, tokens, grading and the used market don't yet (POST-GAME-PLAN step 11).
  - Done 2026-11-05: all engine sinks already did; the alley stake hold and return go through `Profile.HoldStake`/`ReturnStake` tied to the ante, and LedgerCheck's SourceGuard fails any other Dp write. Dev-check DP in Unity goes through `Ledger.Debug`.

## From the QA playthrough (2026-11-01, 30 duels, `build/qa-quick/`)

Found by the Evidence Collector and Game Designer reviewing a 30-duel `-qaplay -qafull` run. Fixed the same day: the
coin toss came in streaks (it now scrambles the duel seed), Xyz monsters showed "R0" outside duels, and the tag check
failed when a random lineup won on turn 2.

- [x] **The guest tag duel against Ines & Old Gus is a wall.** The stand-in lost it six times in a row right after it
  unlocked (two grinds of 45 and 63 turns), and Gus's tag-duel lesson only comes after. Part of it was a weak
  auto-built deck (next item).
  - Done 2026-11-01: every guest's tag duel opens once Card Shop Tag Night is cleared (`tagunlock:` in guests.txt; the
    first point a partner can be picked); the guests screen says so and shows the button as locked.
- [x] **"Build" in the deck editor makes a much weaker deck and makes it your campaign deck.** From a recipe you don't
  own enough of, it pads with pack filler (Ojamuscle, Gokipon, Water Dragon) and leaves the Side Deck empty.
  - Done 2026-11-01: Build warns before replacing a full, legal deck and says afterwards when the result looks weaker
    (Undo brings it back); Save as new keeps your campaign deck, "Save new & play it" switches.
- [x] **After Save as new, the editor still shows the old deck's name**, and the duel's deck line drops "(new)", so the
  two decks look the same.
  - Done 2026-11-01: the name was there but clipped (the field now fits long names), and the copy gets its own title.
- [x] **The shop's era labels disagree.** The circuit map says "Novice: sets up to 2011" while the shop is already at
  2013, and Trap Masters Cup in the same band says "2014 to 2018"; the shop's header says sets open "each level", its
  footer "with later circuits".
  - Done 2026-11-01: one rule everywhere ("Sets up to 2013, to 2015 at level 12"); circuit blurbs say "decks from".
- [x] **Stuck? advice points at things you can't do yet**: picking a partner "on the Tag Cup screen" during a guest tag
  duel, before any Tag Cup is open.
  - Done 2026-11-01: it names where the partner is really picked and only mentions an open Tag Cup.
- [ ] **Early circuits are easy.** Apart from the guest wall, the only losses were two first matches, each won on the
  next try; 12 of 22 wins ended at full LP by turn 4-10. Vera's "the easy wins are over" is followed by a 4-0 circuit.
- [x] **Chain panel text clips**: a link-2 panel's text shows through link 1, and a two-target line ends in a comma
  with the second target cut off.
  - Done before 2026-11-19 (opaque rows, two-line targets); confirmed by `-layoutcheck` (docs/dev/NEXT-BUILD-2026-11-19.md).
- [x] **The "summon here" column hint shows when you can't summon** (the opponent's turn, your End Phase).
  - Done before 2026-11-19; `-controlscheck` now also checks your End and Battle Phases.
- [x] **Card names wrap mid-word on cards without a picture** ("Polymerizatio n"), and the editor's count badge covers
  part of the name.
  - Done 2026-11-19: hyphenation keeps letter pairs and syllable starts whole ("Des-truction", "Knight-mare"); result
    names end above their in-deck count. `-layoutcheck` checks 13 real names.
- [x] **Partner intro lines don't fit the moment**: Ryo says "My first real duel!" when he joins as a partner; Kit says
  "I brought my Synchrons" while playing a Warriors loaner. The versus deck line can run into the < arrow.
  - Done 2026-11-19: partners say their `partner:` line everywhere (`TagPartners.Greeting`); deck lines stop short of
    the arrows.
- [ ] **Cards without a picture.** Pictures come from the player's EDOPro install, and this machine's has 3,554; the
  rest (Axe of Despair, Water Dragon, most pack pulls) show the text look. Worth a one-time note telling players where
  pictures come from and how to get more.
  - 2026-11-07: the docs explain HD picture folders (`hd_pics:`, docs/CARD-PICTURES.md). An in-game note is still
    not done.
- [x] **The deck editor's "don't own enough of any recipe" message shows twice.**
  - Done before 2026-11-19; `-campaigncheck` now checks it.
- [ ] **QA tool nits**: story shots are taken mid-typewriter, `01-campaign.png` shows the first-duel offer, and every duel
  logs "turn 0 (you)" whoever starts.

## Art needed from you (story and characters review, 2026-11-01)

The characters below were renamed or recast in text on 2026-11-01 ([STORY-REVIEW-2026-11-01.md](STORY-REVIEW-2026-11-01.md));
until new art arrives they keep their old portraits (`art/portraits/<id>.png`) and expression sheets
([EXPRESSIONS.md](EXPRESSIONS.md)). Each needs a new portrait and expression sheet. Original designs only: no card
art, no likeness to Yu-Gi-Oh! anime characters or other franchises. Their full looks are in [CHARACTERS.md](CHARACTERS.md).

- [ ] **Kelda Amin** (`ishizu-tearlaments`): her portrait was removed on 2026-11-08 (owner) before going public: it looked
  close to an anime character. She shows the code-drawn stand-in until a new portrait arrives.

- [ ] **Mara Venn, the Willing Wound** (`yubel`; was Nightmare Yubel). Late twenties, compact and muscular, olive
  skin, short dark undercut. A scuffed padded stunt jumpsuit in black with safety-orange panels, taped wrists, a fresh
  bruise on one cheekbone; a stunt helmet under one arm. Chin up, arms open, grinning as if inviting a hit. **No wings,
  matching eyes.**
- [ ] **Kelda Amin, the Archivist** (`ishizu-tearlaments`; was Seer Kelbek). Mid-forties, tall, dark brown skin, long
  box braids with reading glasses pushed up into them. A charcoal blazer, rust turtleneck, silver watch; a tablet with a
  tournament spreadsheet, archive boxes behind her. **No veil, kohl, gold necklace, sand or hieroglyphs.**
- [ ] **Ozzie Quintero, the Clockmaker's Apprentice** (`pendulum-magician`; was Odd-Eyes Ozzie). About nineteen,
  lanky, light-brown skin, curly dark hair, brown eyes. A mustard waistcoat over navy shirtsleeves, a jeweller's loupe
  on his brow, a canvas tool apron; a brass pocket watch mid-flip. **No top hat, no red or green, no odd eyes, no
  pendulum jewellery.**
- [ ] **Pilar Sendra, of the Kashtira Ridge** (`kashtira`; was Shangri Ira). Late thirties, lean and weathered,
  tanned skin, black hair in a low braid. A faded orange shell jacket over a climbing harness, quickdraws, chalked hands;
  a coiled rope over one shoulder. Standing still on a rock ledge, calm and watchful. **No beads, robes, bare feet or
  prayer pose.**
- [ ] **Professor Hollis** (`hollis`): redrawn as a Black professor in his sixties, close-cropped grey hair and a
  trimmed grey beard, round wire glasses, a tweed jacket with elbow patches over a green waistcoat, an annotated
  rulebook under one arm (so the two mentors don't read as the same grey-bearded man). Same role and warmth.
- [ ] **Sister Annick** (`exosister`; was Sister Elis): her current portrait shows crosses and praying hands; she now
  wears a chain of tiny gears at her belt instead of a rosary.
- [ ] **Jiro Kanemaki** (`zoodiac`; was Ratpier Rokuro): a Japanese karateka; the portrait's charms should be the
  twelve wooden eto (zodiac animal) charms, nothing from other cultures.
- [ ] **Check the other renamed characters' portraits for card-art likeness.** 31 more were renamed (their personal
  names were card names: Corin Vasse, Nell Ardent, Sumire Ishigaki, Coralie Fenn, Teodoro Brasa, Captain Mae Tolliver,
  Volta Kask, Nico and Nina Castell and others; the table is in the review's follow-up). Their looks didn't change, but
  a portrait drawn to match a card's monster should be redrawn as an original person.
- [ ] **Mat brief:** `ishizu-tearlaments`'s mat is now "teal waves over archive pages" ([MATS.md](MATS.md)); it's still
  painted in code, so a picture is optional.

## Card packs (review 2026-11-01)

- [x] **Shop and packs rework.** Built 2026-11-01 from [SHOP-REWORK-SPEC-2026-11-01.md](SHOP-REWORK-SPEC-2026-11-01.md),
  with prices from [SHOP-PRICES-2026-11-01.md](SHOP-PRICES-2026-11-01.md) and lines from
  [SHOP-VOICE-2026-11-01.md](SHOP-VOICE-2026-11-01.md):
  - Gus's Cards: featured shelves for each circuit, collapsed back shelves, New arrivals, pull tags and set progress.
  - Gus's house packs for the current and next circuit, booster boxes, and odds shown for every pack and Prize Pack.
  - Gus's and Kit's lines.
  - The catalog fix (157 → 229 sets) and the rarity-set rule.
  - The approved prices.
- [ ] **Re-run the economy sims on the rework.** The narrower house packs, boxes and new prices move what the
  `--campaign-sim` bot buys from Novice on, and `--postgame-sim`'s spending shares. The price runs in
  `build/shop-prices/` used the old house-pack rule. The open risk: a Master deck costs about 15k DP at the new
  prices, the floor of the 15-30k target. Each campaign run takes several hours.
  - The Economy Designer's probe on a real Master-start collection: recipe packs alone build a Master deck for about
    12.5k DP, under the 15k floor. That's the Master recipe pack price (2,500, decided 2026-10-31); about 3,000 would
    put it near 15k. One sample: confirm with the re-run before changing it (owner's call).
- [ ] **Shop polish seen in review, not yet on screen:** a greyed RARITY SET chip on a locked soon row; Ghost,
  Starlight and Quarter Century pull lines; the post-game shelf; the shop after New Game+.

## The Back Alley (step 9; spec docs/dev/ALLEY-SPEC-2026-11-01.md)

- [x] **Phase A, the loop** (built 2026-11-02):
  - the unlock and the Back Alley tab in its own theme;
  - Dumpster Row, The Basement Game and The Black Market, with seeded nights and Yata Mags and Mass Driver Moss;
  - the Alley list and the turn-40 rule;
  - held Street and Den stakes with binders, and the first-turn refund;
  - 20 scenes, and `-alleycheck`.
- [x] **Phase B** (built 2026-11-02):
  - Orvel's Table (your card against his slab, Moth's rail at 1.5x for 5 duels, buy-back), measured at 57.5% for the
    best QA deck (target 55-60%);
  - Moth's van (shelf, used & graded, sell), Contraband Packs as prizes, the Unlisted binder;
  - Penny's Kuriboh, the HELD card (Ines's payoff), six alley posters;
  - the look: code-drawn brick, chain-link and tape, the brick mat, the alley top bar, the rain bed and alley music;
  - ten scenes, `-alleycheck` steps 10-11.
- [ ] **The stencil font:** drop the owner's TTF anywhere under `unity/Assets/Resources/Fonts/` (Unity loads runtime
  fonts only from Resources; the spec said `unity/Assets/Fonts/`). Portraits for Moth, Baz, Odile and Penny and the
  hooded silhouette (`art/portraits/alley-hood.png`) are optional; code-drawn fallbacks are in.
- [x] **Queued story scenes live only in memory** (done 2026-11-06: saved as optional storyq lines, played once after a
  reload; a quit mid-batch replays only the scene on screen) until a results or campaign screen plays them: quitting the app in the
  2 s after any duel (alley, circuit, Tag Cup, guest, Library cup, final, bracket) loses that duel's first-time scenes,
  and nothing raises them again on load. Since 2026-11-05 every result uses one queue (per-duel batches), so the fix is
  one place: save the pending batches as an optional trailing field and replay them at load.
- [ ] **Not heard yet:** the rain bed, its fades and the alley/Orvel themes (the checks run muted).
- [x] **Phase C** (built 2026-11-02):
  - Baz's chalkboard: Alley Brawl and the Midnight Open, 16 players, the Open's final best of 3 (the loser chooses),
    Contraband Pack prizes and the Open's first-title token;
  - leaving an alley bracket duel counts as a loss (Locals still replay); alley brackets pay no card-unlock bonds;
  - Nyx's Table (four seats, Nyx's Eldlich-and-contraband deck at 54-56% for the best QA deck);
  - the Midnight Open field retuned (ryzeal and angelechy in for dragon-ruler and k9-vanquish-soul): 26-30% for a
    champion's best deck (target 15-30%);
  - `-alleycheck` steps 12-13.
- [x] **Alley Brawl runs easy for a champion:** 70-79% title odds at 1,880-1,900 Elo (target 30-45%).
  - Done 2026-11-05: NL-1's four out-of-towners join after The Black Market's clear: 46.4% / 49.4%, accepted by the
    owner (docs/dev/ALLEY-DIFFICULTY-2026-11-03.md).
- [x] **Nyx's Table, seats 1-3 run easy:** 77-90% for the best QA deck (Nyx's own seat 54%).
  - Done 2026-11-05 (e2a95d5): seat 2 is thunder-dragon as built (56%), seats 1 and 3 at skill 1.0 (about 70-75%,
    accepted as the table's ramp; seat 3 is fixed when Lab Coat Lyle is ready).
- [x] **Phase D, the headliners' show** (built 2026-11-02): the banner, sting, Slow down for combos, the combo meter,
  the payoff beat (counted only when it resolves), the fizzle, Baz/Mika commentary, Combo Breaker posters, Watch the
  combo on Unlisted pages, the watch-only exhibition. Headliners ready: Yata Mags, Mass Driver Moss, Gateway Gwen (the
  reserve in Trishula Trish's slot), Master Plan Marlo, Gumblar Gail.
- [ ] **Phase D's proof run** (the difficulty pass is done: docs/dev/ALLEY-DIFFICULTY-2026-11-03.md): `--alley-study` over
  every table, an alley pilot in `--postgame-sim`, a 60-duel `-qaplay`. Parked with the difficulty and CPU pass.
- [ ] **Headliners left no-go:** Trishula Trish 29%; Lab Coat Lyle's payoff comes around turn 10. Infernity, the other
  Basement reserve, isn't built.
  - Decided (owner, 2026-11-05): **Return Rook ships with the smaller show** (a two-monster return payoff; built 2026-11-05,
    finishes 51-55% on the honest rule, ready with his poster and clip); **Gateway Gwen approved as written** (name, title, lines,
    look, scenes); **Gumblar Gail's tell stays general** (no card named); **2024-26 cards keep their name plates** (no
    art assets).
- [ ] **The show's audio** (sting, roar, groan) hasn't been heard: every check runs muted.
- [x] **Alley difficulty (measure in Phase D):** Dumpster Row had the best QA deck winning 95% (target 75%) and the
  classic starter 28% (target 65%).
  - Measured 2026-11-05: 97.7% / 33.7%; the closer is warriors now. The owner keeps the targets and records the table as
    off target with the QA deck (goat-control, the deck at unlock, reads 66.7%). The regulars' event skills (0.7, 0.85,
    0.95) are a question for the later CPU pass (ALLEY-DIFFICULTY open question 4).
- [ ] **The Black Market's difficulty pass (unfinished; stopped 2026-11-05 for a bigger difficulty and CPU pass later).**
  Shipped table (Jolt, games 3, `--load build/qa-night5/mods`): the best deck wins 82.0% of 150 against the regulars
  (target 60%), 80.0% of 30 against the kozmo closer, 86.7% against Master Plan Marlo and 93.3% against Gumblar Gail
  (target 55%). The starter wins 11.3% of 150 against the regulars (target 40%), 6.7% against the closer, 0.0% against
  Marlo and 10.0% against Gail. Each base alone as every regular and the closer (headliners off, 180 + 30 duels):

  | Base | Best vs regulars | Best vs closer | Starter vs regulars |
  |---|---|---|---|
  | thunder-dragon, 0 / 1 / 2 cards | 69.4% / 64.4% / 62.8% | 76.7% / 76.7% / 70.0% | 13.9% / 10.6% / 10.0% |
  | danger-dark-world | 74.4% | 80.0% | 2.2% |
  | kozmo | 87.2% | 80.0% | 16.1% |
  | shaddoll | 88.3% | 93.3% | 6.1% |
  | abc, 0 cards | 85.0% | not run | not run |

  The three shipped bases average 83.3%, close to the mix's 82.0%. So a table's rate is about the mean of its bases'
  rates. Kozmo and shaddoll make it easy. The lead candidate wasn't measured: `bases: thunder-dragon, danger-dark-world`,
  `closer: thunder-dragon`, `size: thunder-dragon 2` for its `skip:` (expected about 66-68%). It would change Nyx's seats
  1 and 3, so remeasure Nyx after it.
  - The starter's 40% looks out of reach. Classic wins 2-16% against every eligible base, and every base is
    rated 1585-1693.
  - The headliners are a deck-strength problem: spyral rates 1466 and gouki 1259. Rebuilds belong to
    docs/dev/HEADLINERS-2026-11-01.md.
  - `size: <base> 0` still takes one `for:` card, because `Alley.Pick` takes `Math.Max(1, count / 2)` of them.
  - Still to do: the mix at games 5, Nyx's remeasure, `--alley-gen`, `--campaign-test`, `--endless-test`, `--arbitrage`
    and a docs/BLACK-MARKET-DIFFICULTY doc.
  - Scratch roots and logs are in build/bm-roots/ (mkroot.sh, queue.sh). No shared file was changed.
- [x] **Starter decks are illegal in the alley as built:** Warrior's Charge runs 3 Reinforcement of the Army, which
  Traditional limits to 1, so an unedited starter is refused at the versus. Check the other starters, and decide
  whether the deck screen should offer a one-click Alley fix.
  - Done 2026-11-19: the versus offers **Make it Alley-legal** (a copy with owned cards; "(No Limits)" there); see
    docs/dev/NEXT-BUILD-2026-11-19.md. The other starters weren't checked one by one.
- [ ] **Yata Mags runs Fiber Jar and Magical Scientist**, both on the alley's exclusion lists (a reset, and a turn-1
  kill). Headliners play their own era's list at full strength, so the deck is unchanged. Watch for stalls in Phase D.
- [ ] **Mass Driver Moss's list:** the deck says TCG March 2010 and runs 3 Treeborn Frog, where that list allows 2;
  recorded as an approved overage for the Headliners author and owner to confirm.
- [x] **Result scenes can be lost:** if the menu, editor or shop opens during the 2 s wait after a circuit, Tag Cup,
  guest, Library cup, final or bracket duel, that duel's scenes never play. Alley duels now queue theirs; do the same
  for the others.
  - Done 2026-11-05: every result queues its scenes when the duel ends (the alley's queue); the results screen takes them, Rematch and the shop put them back.

## Album (built 2026-11-29; docs/dev/ALBUM-SPEC-2026-11-29.md)

Known gaps from the spec's "As built" section:

- [ ] **Listen to it.** Nothing was heard. The page turn plays its own sounds since JAK-43 (checked by numbers only).
- [ ] **Try a real gamepad.** LT/RT (tabs) and X (Every copy, wishlist, missing/owned, shelf switch) especially.
- [ ] **Try the mouse by hand:** hover states and dragging the page scrubber.
- [ ] **Windows is untested.**
- [ ] **Measure frame times** (page turn, Every copy at 20,000 copies); only `Build`'s time is measured.

JAK-40 built 2026-11-29 (Front tab: bookplate, hero, 9 showcase pockets, the Champion's shelf of 10 free stands with plates,
slab case pages; "As built: JAK-40" at the end of the spec). Not tested:

- [ ] A real gamepad on Front (A, LT/RT, LB/RB, the panel rows).
- [ ] Real mouse hover and clicks on Front.
- [ ] Windows, and audio.
- [ ] The app on the owner's real save (6 slabs on stands and in the case; nothing lost on re-save).
- [ ] Reduced-motion and foil-off screenshots, and a no-pictures run.
- [ ] A screenshot of the sale warning (Grading Desk and van).
- [x] Small polish (filed under JAK-43): stand labels at 720p lose the word space ("GEMMINT"); the shelf key hints are
  fixed per spread; with 0 slabs the panel shows Gus's pocket, not the empty-case text; the check's test slabs carry a
  2002 printed date for modern sets. Done 2026-11-30 with JAK-43 (below).

Next round, designed 2026-11-29 (docs/dev/ALBUM-NEXT-SPEC-2026-11-29.md, owner decisions recorded): JAK-40 front page,
Champion's shelf and slab case (all free; JAK-40 is built); JAK-41 stamps and covers with JAK-42 Gus's keepsake and the keepsake flag;
JAK-44 themed spreads; JAK-43 polish (page-turn sound, foil sweep, view memory, `#` tags, editor link, shared Find in
packs); JAK-45 the Road page (after JAK-26). Build order is in the spec.

JAK-41 (stamps, 13 covers, the cover drawer, premium covers, the closed cover, spine pips, new sounds) and JAK-42 (Gus's
page, the keepsake flag, Gus's keepsake card) built 2026-11-29 ("As built: JAK-41 + JAK-42" at the end of the spec).
Left or not tested:

- [x] **Unearnable until JAK-44 (spreads):** the `spread-1` and `spreads-6` stamps, and so the Patchwork and Library
  Buckram covers. Done 2026-11-29 with JAK-44 (below).
- [x] **The reveal has no foil sweep.** Done 2026-11-30 with JAK-43.
- [x] **Page-turn sounds are not wired.** Done 2026-11-30 with JAK-43.
- [ ] **Tile painting takes 133 to 141 ms** on a worker thread (budget 60 ms; was 153 ms). JAK-43 did not reach the budget.
- [ ] **Cover colour distance** (delta E) is up to 9.9 against a target of 8.
- [ ] **The drawer's thumbs use about 59 elements** each (target 30).
- [x] **The Grading Desk's grade and crack buttons still look enabled for a keepsake.** Greyed 2026-11-30 with JAK-43.
- [ ] **Audio was never heard** (the six new sounds are checked by numbers only).
- [ ] A real gamepad on the drawer, the buy confirm and Gus's page; real mouse; Windows.
- [ ] The app on the owner's real save (its back-dated stamps: cards-100, 250, 500 and slab-1; nothing lost on re-save).
- [x] The `DebugRevealLog` switch in `AlbumScreen.Cover.cs` is left in (off). Removed 2026-11-30 with JAK-43.
- [ ] Filed outside this round: JAK-46 (the order of the seen line), JAK-47 (the shop's DB1 tag at 1080p).

JAK-44 (the 8 themed spreads, the Spreads shelf, spread stamps, Library Buckram, the first-spread scenes) built 2026-11-29
("As built: JAK-44" at the end of the spec). Not tested:

- [ ] A real gamepad on the Spreads shelf and a spread page (X cycling the shelves, A on a pocket, B back).
- [ ] Real mouse clicks and hover on the spines and pockets; Windows.
- [ ] Audio by ear: the COMPLETE stamp's `stamp` and `burst`.
- [ ] The app on the owner's real save (a first check should finish First Pages, First Rivals and Hollis's Lecture; Ryo's
  Notebook 8 of 12; First Rivals is the first counted spread, so its scene plays first).
- [ ] A met rival whose card is hidden can't occur with today's data, so no row covers it.
- [ ] The `road:<rank>` rule word is parsed and inert. JAK-45 turns it on (`SpreadContext.RoadOpen`, the `the-road` spread).
- [ ] The Foil Case has no Parallel Rare pocket (none in a booster before 2022). Revisit when 2022 sets reach the shop.

JAK-43 (page-turn sounds, the foil sweep, view memory, `#` search tags, Open in Album from the deck editor, one shared Find
in packs panel, and the leftovers) built 2026-11-30 ("As built: JAK-43" at the end of the spec). Not tested or left:

- [ ] **Listen to the three page turns, the fast ones and the lower back turn.** Checked by numbers only.
- [ ] **Tile painting is 133 to 141 ms** on its worker thread (budget 60 ms). The cover tiles still take too long.
- [ ] **Mono timings are not measured** (the tag search, the sweep and the panel were timed in the editor and the harness).
- [ ] A real gamepad on Open in Album (the pad's B back to the deck) and on the shared panel.
- [ ] Real mouse on the tag chips and the Open in Album button; Windows.
- [ ] The app on the owner's real save (the `albumview` line saving and loading; nothing lost on re-save).

## Keep copies (built 2026-11-29; docs/dev/KEEP-COPIES-SPEC-2026-11-28.md)

Keep every version, pick which copies a deck plays, Sell spares (Linear JAK-38). Not verified:

- [ ] Windows (the whole feature).
- [ ] Controller pad A beyond the van's confirm (Sell spares at the desk, the Your copies tab).
- [ ] A paid pack's "+N DP" badge on screen (4TH COPY and NEW VERSION were seen).
- [ ] A 1920x1080 shop pack-tag clip ("Captain Brask and 1 more play...") that predates this change.
- [ ] The owner's save has no spares yet (old rule): run Sell spares on it once it has some.

## Card versions (planned 2026-11-03; spec docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md)

Collectible original and current texts by printing; an original plays as printed where its text was in force.
- [x] **Phase 1:** close the exploit (originals legal anywhere at 3 today) with "texts as of" dates per table, the
  errata-date table (campaign/texts.txt), CardVersions by entry not name, the duplicate rows, `#originals`. (9e4b141)
- [x] **Phase 2 (built 2026-11-05; As built in the spec's section 11):** copies carry set code, month and text; every
  source assigns a printing; the editor shows owned versions; a per-text shortfall plays current text with a note.
- [ ] **Phase 2 follow-ups:** decided (owner, 2026-11-05): `PrizePacks.PoolByName` stays off; one original copy may play
  in both decks of a tag duel (as card counts do). Still open: other shared-code reprints may exist (Silver Dragon value box, later 25th
  Anniversary sets after a data refresh). No structure deck file has `#set` yet.
- [ ] **Phase 3:** era texts for CPU decks (opt-in, re-measured) and alley splash originals.
- [ ] **Phase 4:** Goat duel mode for the Goat Cup, gated on 1,000 freeze-free duels and a re-measure.

## No Limits (planned 2026-11-02; spec docs/dev/NO-LIMITS-SPEC-2026-11-02.md)

The 2023-2026 meta decks as "peak builds" with their own banned cards back, behind Nyx's wall
(docs/dev/META-DECKS-2026-11-02.md; economy and story in NO-LIMITS-ECONOMY / NO-LIMITS-STORY).
- [x] **NL-0, prerequisites** (built 2026-11-02; five lists verified, 7 peak lists, `--rate-anchored`; four peak lists rate
  below their base until NL-1's playbook work): the missing TCG lists (Jan 2024, Sep 2025, Oct 2025, Feb 2026, May 2026), Djinn Releaser
  of Rituals and Archnemeses Protos into `Alley.BossOnly`, an anchored rater for the peak builds, the peak lists.
- [x] **NL-1, wave 1, built (2026-11-05; As built in the spec's section 14.3):** the table and seven builds (Snake-Eye,
  Mitsurugi, Ryzeal, Vanquish Soul, Tenpai, Branded Despia, Yubel), 2,500 DP stakes with the nightly restock, the Brawl's
  out-of-towners. The table and builds ship `ready: no` ("Coming soon") until the ship gate below.
- [ ] **NL-1's ship gate (parked with the difficulty and CPU pass):** every build 45-65% and the pool mean 55% ± 5 in
  `--alley-study --only "No Limits"`, `--endless-test`, `--peak-check all`; then flip the table and the ready builds to
  `ready: yes`. Today every build rates under the 1,840-1,990 window (1,673-1,865); nl-mitsurugi and nl-ryzeal rate under
  their base (the base playbook's work, section 7.2); nl-yubel hit the prompt cap in 3.3% of an endless smoke run.
- [ ] **No Limits leftovers (small):** (`baz:nolimits` now speaks on the panel, 2026-11-05) a saved build seat whose deck file goes missing isn't
  redrawn; the rotation's seat-4 step when no champion is unbeaten (spec 14.3 As built). The 2024-26 pieces keep their
  name plates (owner, 2026-11-05).
- [x] **NL-2's non-deck parts (built 2026-11-05; As built in the spec's section 14.4):** the No Limits Invitational and
  Moth's restored shelf slots. Both stay locked until wave 2's builds are ready.
- [ ] **NL-2, wave 2 (parked with the tuning pass):** Kewl Tune, Maliss, Light and Darkness Ritual, Toon (Mind Scan engine
  work; card data after Magnificent Maestros, 13 Nov 2026). The Invitational opens once all eleven builds are ready.
- [ ] **Proof:** one run with the alley's Phase D.

## Brackets and card unlocks (built 2026-11-01)

- [ ] **Five Locals run easy:** title odds at HAT & Shaddoll 46%, ABC to SPYRAL 55%, Synchro Peak 63%, TOSS & Eldlich
  66%, Rabbits & Rulers 74% (target 30-45%). Their eras have no stronger legal decks; options are later-era visitors
  in those fields or a smaller prize there. Measure with `--bracket-matchups` first (Elo is off by about 85 points).
- [x] **The bracket versus has no Stuck? advice or Make it yours offer** (it has Scout and the toss tip).
  - Done 2026-11-05: Locals use the cup's advice; the alley brackets name stronger recipes to own and offer the strongest unlocked recipe built under the Alley list.
- [ ] **Bounties and drops in QA:** the QA stand-in logs grants and takes bond trades; a long run should confirm the
  per-band unlock counts stay under 15% (`--campaign-sim` prints them).
- [ ] **The board check's "Back returns the cursor" step fails on a freshly copied app's first launch** (passes on
  every later run): a first-launch timing flake in the check, not the game. Make the step wait for the menu to settle.
- [ ] **The tag check's "under way" step can fail when the seats it draws make a short duel**: seen once on 2026-11-01
  (King Barrund's table ended on turn 4, so it saw 1 swap by turn 2); it passed on both re-runs. Make the step wait for
  the second swap, or count swaps over the whole duel.
- [x] **Gus's bounty board shows (and pays) before Gus introduces it.** In QA the very first duel paid two Beginner
  bounties ("no damage", "by turn 7") before the board's scene at the Beginner Circuit clear. Gate the board on that
  clear, and consider harder Beginner bounties so they read as odd jobs, not freebies.
  - Done 2026-11-05: the board opens after the Beginner Circuit's clear (or the "gus-lessons" scene, or New Game+); bounty difficulty unchanged.

## Proof pass follow-ups (2026-11-01, docs/dev/PROOF-2026-11-01.md)

- [x] **Level-up DP after the first win (owner's call).** Post-game repeat and Locals duels pay level-up DP with no
  ceiling: cup farming about 345 DP a duel (cap 300), a Locals title run about +500. Recommended: those level-ups pay
  Card Tokens, not DP.
  - Done 2026-11-01: those level-ups pay tokens only (at least 1); cup farming 150 a duel, a Locals title run −100.
- [x] **Pack and Prize Pack odds aren't shown** (E5): shown since the shop rework (2026-11-01).
- [ ] **QA stand-in deck picks:** it keeps an unmeasured legal deck over Make it yours advice, played an unmeasured
  loaner in a Locals final, and two purchase log lines name the wrong deck. Fix it before reading Library win rates
  from QA.
- [ ] **Goat Cup match 1 went 1 for 6 in QA** against a measured 75%: replay those seeds in the harness.
- [ ] **The campaign sim's casual pilot stalls at Expert Series: Rituals and Fire** and spends everything: give it a
  stronger pilot or a saving policy so it reaches the Gauntlet and writes a normal-wallet champion save.
- [ ] **A post-game QA run that reaches the Every Era final** (about 100 duels from the champion save).

## Replay analyzer (spec docs/dev/REPLAY-ANALYZER-SPEC-2026-11-06.md)

- [x] **Chunk 1 (harness only):** `--analyze-replay <file|folder>` (pages, index.html, analysis.json), the shadow bot's
  second opinion and the watchers' flags, `--keep-replays` with the `.replay.bot` sidecar on --audit and the studies, `--analyze-test`.
  - Done 2026-11-06: built into build/bin/analyzer; `--analyze-test` 22 ok.
- [x] **Chunk 2:** the read-only score callbacks (DecisionNotes.cs, SmartDuelist `Notes` and `CurrentExposure`, TurnPlanner `Scored`
  and `ScoreOptions` sharing Decide's loop), the scores tables and regret severities, and `--analyze-test`'s play-unchanged A/B.
  - Done 2026-11-06: `--analyze-test` 29 ok (6 seeded duels identical with the callbacks on); 12 audit duels identical to the build before.
