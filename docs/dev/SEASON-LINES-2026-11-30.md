# Mika's Regional Season: lines (Narrative Designer, 2026-11-30)

Writing for [SEASON-CONCEPT-2026-11-30.md](SEASON-CONCEPT-2026-11-30.md) (JAK-24). Draft text, none of it in the game;
the code wins. Scene lines use the `campaign/story.txt` format and stay under 105 characters. Table lines show their
length in the last column against the limit named above the table. Tokens (`{season}`, `{n}`, `{rule}`...) are counted
as written. **Numbering:** the Season levels are written as Stages 1-7 (sec. 9); Stage n is the concept's Tier n - 1,
so Stage 6 is Tier 5. "Tier 1", "Tier 2" and "Tier 3" alone always mean the three rows of Mika's deck list. Original
characters only; no card text is quoted; decks are named only by the game's own deck names.

## Flags (read first)

1. **Mika has no introduction.** She is only "Headset" in the alley (`story.txt:1237,1487,1791`;
   `alley-voice.txt:284-312,633-642`), speaking before anyone names her (STORY-REVIEW-2026-11-06.md:41). Her profile
   says `ladder: 8`, but no `circuits.txt`, `ladder.txt` or `guests.txt` line seats her. **The invite scene is her
   first introduction** (it says "Baz calls me Headset").
2. **Siding.** The concept quotes "Hope you brought your side deck" as the invite, but there is no siding (concept
   sec. 10.5). The invite keeps it as her catchphrase and turns it into "five decks".
3. **Seats and who defends** (SEASON-LEVEL sec. 6). The Regional seats 16: you, Mika and the top 14 regulars of a
   roster of 24. Nobody holds a seat, so even the defender earns one in the standings. Season 1 has no season before
   it, so Mika defends the first Regional (she won "last season", offstage) and you defend after your first title.
   Both scenes are in sec. 3. Mika's seat is hers by right, not by standing (Level call).
4. **Recaps fire on a Regional top 4** (the stage unlock), so a player who misses never sees the arc. Recommend recaps
   queue until the next Season open, and a miss gets only the `lost` status lines (sec. 8).
5. **Mika's decks (owner call).** Her profile decks are `synchron` and `modern`; no line names them. From Stage 4 her
   weekend seats may play the low rows of her list (the arc). That is a deck choice only: she plays at full skill, and
   no line suggests she goes easy (the Stage 4 recap says she played flat out). Stage 6 also needs her Regional deck
   shown on the schedule (one build item).
6. **Regulars play the deck they drew** from the weekend's field, not a deck of their own. Their lines name a deck
   only through `{deck}` and `{tier}` (Mika's list has three rows). Professor Mica (`adamancipator`) must never share
   a scene with Mika (ALLEY-STORY sec. 8, item 10). Kit is left out of fields so the Road keeps Kit's arc. Mika never
   uses Baz's "Somebody X!" or Kit's "...Mostly." (STORY-REVIEW-2026-11-06.md:36).
7. **Event rules followed (SEASON-LEVEL sec. 6):** no bye for the player at 16 seats (no bye line), draws replay,
   Regional semis are best of three from Stage 4 (no line promises one game), qualifying is standings, not a held
   seat.
8. **Blurbs only for decks in fields.** `frog-ftk` and `stall-burn` are out of fields, so they have no blurb. Weekend
   bills name no specific house rule (the rule set is still moving); `bill-rule` announces whichever one applies.
   Highlander and No Extra Deck have no bill.
9. **Two format designs are open (A: every deck obeys the weekend's ban list; B: no ban list binds anyone and a
   weekend's format is its card pool by date).** Lines that depend on it are marked **A only** or **B only** in sec.
   8; unmarked lines, scenes, bills and blurbs hold either way (they say "format", never "ban list").
10. **Real names.** `campaign/history.json` holds real players' and events' names. No blurb, season name, bill or
    venue here is taken from it or reads like it. I grepped my names against `campaign/`, `personalities/` and the
    Road docs: "Gold Leaf" (an Album cover), "Lights Out" (a line of Blitzclique's) and "Orrery Row" (the Road's
    Orrery Point) clashed and are renamed. All town names are invented, but **give every one a map search**.
11. **Borrowed names.** The concept's "Throwback Saturday" sits too near the Road's "Throwback Weekend"; I use "Old
    Binder Saturday". The Road also uses "poster" and "flyer", so weekend posters are called **bills**.
12. **Naming clashes** (Tier, Qualifier, Invite, Profile, Poster, Calendar) are in sec. 9, each with a fix. Outside
    this task: existing text names real tournament places ("Master League: Houston 2026", Pasadena and Tacoma).

## 1. Mika, checked against canon

- **Role:** colour commentary for the alley brackets: meta, chat, clips. Voice pillars
  (ALLEY-STORY-2026-11-01.md:635): vocabulary of a streamer (chat, line, clip, GG); quick and dry; **avoids hype she
  doesn't believe**; low subtext.
- **Profile** (`personalities/mika.profile`): balanced, skill 0.95, "the Meta Queen"; intro "Hope you brought your
  side deck."; win "GG. Check the top decks list before next time."; lose "Huh. Rough draws, but that was a clean
  line. GG."
- **Lines the season voice must agree with:** "Chat says lucky. Chat is wrong. That was three clean lines."
  (`story.txt:1493`); "Chat's asking who Downstairs is. I told them to stay and find out." (`:1237`); "Chat wants the
  decklists. Chat, there's no list. That's the whole point." (`alley-voice.txt:633`); "Every deck still in got cut by
  a list somewhere. Chat says museum. Chat is wrong. It's a zoo." (`:636`); "Clean interrupt. Highlights." (`:312`).
- **What that gives the arc:** "Chat is wrong" is her running gag, so her certainty is already a joke she tells on
  others. She already admires a room with no list (the Invitational) while selling lists. The crack is that gap.
- **Addresses the player in the second person, never by name**, like the alley lines ("you", "your deck"). So the
  captions in sec. 7 never carry the player's name from her; the frame's own label does.

## 2. Mika's arc across the 7 Season Stages

**Want:** to be right about the field, publicly, every Monday. **Belief:** a list reads the field. **Crack (Stage
3):** the field reads the list, so her list is steering what it claims to measure (the drift rule in concept sec. 5 is
the same loop, seen from inside). **What she does:** she stops ranking from afar. She plays the bottom of her own list
(Stage 4), admits she cannot rank a person (Stage 5), shows her hand first (Stage 6), and ends by printing how sure
she is (Stage 7). It differs from Kit's arc (a lost card, then building a deck of one's own): hers is about trusting a
forecast, not about losing a card, and nothing in it is a deck she builds. **It ends** at Stage 7 with the header of
her list changed for good.

Each plays on `seasonclear:<n>` (a Regional top 4 at the concept's Tier n, so Stage n+1) in `place: hall`; ids
`season-recap-1` to `-7`. Stage 1 is "the Outlier", 2 "the Miss column", 3 "the loop", 4 "the bottom row", 5 "row
zero", 6 "in the open", 7 "the odds".

### season-recap-1 (Stage 1)
-: Mika's wall chart is taped to the registration desk. Red ticks on one side, two circled misses.
mika: Top fours called: eleven of sixteen. Chat says that's elite. For once, chat's right.
mika: Both misses were your deck. I had it at Tier 3. It took two weekends off my Tier 1.
mika: Outlier. One builder, one good run. It happens.
mika: Next season the numbers settle. They always do.
-: She circles your deck on the chart anyway. In pencil.

### season-recap-2 (Stage 2)
-: The chart has a second column now, headed MISSES. It's longer than last season's circles.
mika: New rule. I publish where I'm wrong. Every Monday list gets a footnote.
mika: Chat asked why. Because I rated your deck low twice, and twice I had a reason.
mika: The reason was last year. A list reads results, and results are always behind you.
mika: Don't tell anyone I said that's a problem. Say it's "a feature with a footnote."

### season-recap-3 (Stage 3)
-: House rules have wrecked the chart. Half the Tier 1 rows are crossed out and rewritten.
vera: Four weekends, sixteen seats, and every table was your Tier 1. Same four decks.
mika: That's the field. I measure it.
vera: You posted it Monday. We read it Tuesday. We built it Wednesday. Who's measuring who?
mika: ...
mika: Chat, don't type. I need a minute.
vera: Relax. I drew a bottom-row deck again. I still hit hard.

### season-recap-4 (Stage 4)
-: Mika is wearing the headset around her neck, not on her head. The stream is off.
mika: Last weekend I ran the bottom row of my own list. Dead last, in my own words. Flat out.
mika: Three and one. Not easy. A deck I'd written about for two years and never once sat down with.
mika: I had a blurb for it that was wrong in the one place that matters. How it feels to pilot.
mika: New rule. No blurb unless I've played the deck. Slower. Worse for the stream. Fine.

### season-recap-5 (Stage 5)
-: The wall list has a new top row. Where the deck name goes, there's nothing but a line.
mika: That's row zero. Yours. I've left it blank since the first season.
mika: I can rate a deck. I can't rate someone who keeps bringing a different one.
mika: Chat asked me to guess. I said I don't guess about people. Decks, yes. People, no.
mika: Drift doubled this year. The field copies last week's top four by Tuesday. You keep being it.
mika: Leave the row blank. It's the only honest line on the page.

### season-recap-6 (Stage 6)
-: Two sealed envelopes are pinned to the week 0 board. One has your name on it. One says MIKA.
mika: You named your Regional deck before week one. Nerviest rule on the schedule.
mika: So I'm doing it too. Mine's in the envelope. The field will read it, and I'll live with that.
mika: If my list moves the room, then I move first, in the open, same as you.
mika: Chat, clip that. Then forget I said it.

### season-recap-7 (Stage 7, the end)
-: The last list of the season goes up in marker pen. Every row has a small number beside it.
mika: That's not a share. That's how sure I am. Sixty here. Forty. Twenty-five on the one I can't read.
mika: A list that won't say how wrong it might be isn't a list. It's a rumour with a header.
ilse: I'm not on it.
mika: You don't enter. I can't rank someone who won't sit in a season.
ilse: I never once beat a year with its own cards. You ranked every one of them.
ilse: And then you wrote down how wrong you might be. Most people stop at the ranking.
mika: Header changes next season. It says WHAT I THINK YOU'LL PLAY. I underlined "think".

## 3. The invite, Week 0 and the Regional

New triggers: `seasoninvite` (the first Season open after `LibraryOpen`, once), `seasonweek0` (each new season, full
the first time, the last two lines only after), `seasonregional` (first Regional round of a season; variant by who
defends). Tokens: `{season}`, `{years}`, `{w1}`-`{w4}`, `{regional}`.

### season-invite (place: library)
-: A headset hangs off the back room's door. The woman wearing it is reading your name off her phone.
mika: Mika. Baz calls me Headset. You've seen me in the corner of your matches, talking to my phone.
mika: Chat wants to know who keeps winning with decks I rated low. That's you. Hence the visit.
hollis: Her list is a fair reading of the formats. A reading, mind, not a ruling.
mika: Thank you, Professor. Here's the offer. A season: four weekends and a Regional.
mika: Every event runs under a format from history, one run of years a season. Your deck's locked in.
old-gus: A different format every Saturday? In my day the format was whatever I said it was.
mika: Each deck you bring gets used once per season. Once. Your best deck takes one event, not all five.
mika: Hope you brought your side deck. ...Old line. No siding here. Hope you brought five decks.
old-gus: That's not a tournament, kid. That's a budget.
mika: I post the schedule on Monday. Don't bring the same deck twice. I'll know.

### season-week0 (place: shop-floor; first season in full)
-: The stream is up on the back room wall. A curtain of chat scrolls down the side.
mika: Week 0. This is {season}: formats from {years}, five events, one deck for each, no repeats.
mika: Weekend one is {w1}. Then {w2}, {w3}, {w4}. The {regional} Regional closes the season.
mika: Enough Season Points gets you a seat at the Regional. A win early gets you most of the way.
mika: Same question every season: spend your best deck early to get in, or keep it for the Regional?
mika: I won't answer it for you. I'll tell you what I'd do, and then the chart will tell me I'm wrong.
mika: Schedule's pinned. Don't ask me to move a weekend. I've asked. The lists don't care.
mika: [Stage 6+] Since last spring: name your Regional deck now. It's reserved. No weekend gets it.

### season-regional-defend (you hold the title)
-: The Regional hall is bigger than any weekend's. Last season's banner has your name on it.
mika: Defending champion. I've said it eleven times this week and it still sounds like a typo.
mika: Sixteen seats, all earned in the standings. Yours too. The title doesn't buy a chair.
mika: Here's what the title buys you. The whole room plays round one like it's a final.
mika: I'm in it too. Top deck on my own list, so you can't say I didn't warn you.
mika: Hope you brought your side deck. ...You can't use it. Old habit.
mika: Four rounds, then the cut. Keep the banner, or hand it over properly.
mika: GG in advance. I'll say it again after, and mean it more if you've made me work.

### season-regional-first (Mika holds the title)
-: The Regional hall is bigger than any weekend's. The banner over the head table says MIKA.
mika: Defending champion. Yes, me. The final's on my channel, if you want to see me beat the field.
mika: This is the one event where my list and the room agree. Everyone here believed it.
mika: Including me. Top deck on my own list. I'd be a hypocrite not to.
mika: Hope you brought your side deck. Four rounds, then the cut. Make me eat the banner.

## 4. Tier-list blurbs

**Pattern** (one row on Mika's list): `{deck} {share}%  {kind}: {what it does}. {tell}.  {verdict}` in at most **95**
characters after the deck name and share. `{kind}` is a plain word (control, swarm, one-turn kill, ritual, floodgate,
stall...). The tell is what a pilot should watch. **From Stage 4 on** (she now plays what she writes about) the
verdict becomes what the deck asks of its pilot, "Asks you to...". No card names or rules text, only what the deck is
like to face.

| Deck id | Blurb (verdict form) | Len |
|---|---|---|
| `goat-control` | Control: trades one for one and waits for you to hurry. Patient. Boring. Good. | 78 |
| `spright` | Swarm: small bodies, one chain after another. Hates a sweeper. Fast and fair. | 77 |
| `nekroz` | Ritual: one card in hand becomes a board of three. Hand traps are the whole answer. | 83 |
| `tearlaments` | Mill-fusion: sends cards away on purpose, brings them back as monsters. Check the grave. | 88 |
| `kashtira` | Banish lock: your board goes face down and stays there. Needs one real answer. | 78 |
| `true-draco` | Floodgate: makes the rules hurt you, not it. Slow to kill, hard to out-wait. | 76 |
| `wind-up` | Hand loop: eats your hand a card at a time. Ignore it and it's over. Patient pressure. | 86 |
| `blackwing` | Tempo beatdown: quick monsters, early damage. Loses to a slow board, wins any race. | 83 |
| `burning-abyss` | Graveyard grind: throws cards away, and the discard pile hits back. Durable. | 76 |
| `shaddoll` | Fusion trap: punishes Extra Deck summons and rewards patience. Don't feed it. | 77 |
| `exosister` | Graveyard lock: it keeps your grave closed and its own board tidy. Needs a plan. | 80 |
| `tenpai-dragon` | Go-second rush: waits, then ends it in one battle. Keep a blocker back. Short and loud. | 87 |
| late: `goat-control` | Control. Asks you to wait on purpose. Not many pilots can. | 58 |
| late: `tearlaments` | Mill-fusion. Asks you to watch the grave, not the board. | 56 |

## 5. Named seasons and weekend bills

Season names (one per run of years; the Level Designer matches the feel; none repeats back to back; none is taken from
`history.json`):

| Season name | Feel | Season name | Feel |
|---|---|---|---|
| The Quiet Binder | early years, slow grinding decks | The Rank-Up Rush | Xyz years, fast and wide |
| Second Wind | the late 2000s, engines arriving | Long Weather | storm and dragon years |
| Brass and Static | Synchro and gadget years | The One-Card Winter | Link years, hand traps, one-card turns |
| Copper Season | the golden-age formats, rituals and traps | The Fast Lane | modern engines, the fastest years |

Weekend names, with the town and venue (all invented; "bill" = the weekend's one-line poster, per sec. 9). "Rogue" and
"Mirror" are the concept's own seeds. No bill names a specific house rule.

| Weekend | Venue | Bill (one line, at most 95 characters) | Len |
|---|---|---|---|
| The Corbel Mill Open | Corbel Mill | Doors at nine, first round at ten. The radiator is still broken. | 64 |
| Brindlefen Rogue Weekend | Brindlefen Grange | Not on the list? Good. Bring the deck nobody asked about. | 57 |
| Mirror Match Madness | Quillgate Hall | Sixteen seats, a lot of the same deck. Learn to love the mirror. | 64 |
| Old Binder Saturday | Krellmoor Hall | The early years are back for the day. Dust off the sleeves. | 59 |
| The Tallowby Lantern Cup | Tallowby Wharf | Lamps lit at three. The late rounds are played by their light. | 62 |
| Fennick Yard Rush | Fennick Yard | Two rounds before lunch. Short turns, short tempers. | 52 |
| Clockmoor Row Classic | Clockmoor Row Club | Brass clocks, a quiet room. Every round ends on the chime. | 58 |
| Zephwick Door Weekend | Zephwick Arcade | The house rule is on the door. Read it before you build. | 56 |
| The Ravensgate Quiet Cup | Ravensgate Church Hall | Tea at the door. Nothing odd on the bill. | 41 |
| Pellmoor Plain Table | Pellmoor Library Steps | A plain table and a short rule on the door. Read it twice. | 58 |
| The Marrowgate Late Show | Marrowgate Cinema | Pairings at eight. The last round starts after the credits. | 59 |
| Thaw Day at Wimbrel | Wimbrel Green | First event on a new format. Everyone's guessing. Mika's is pinned up. | 70 |

## 6. The regulars (opening on the pairing screen, closing after the round; lines at most 100 characters)

Chosen because they exist, speak in the shop's voice and have a reason to care about a list. The roster is 24 a
season; they play **whatever deck the weekend drew them**, so no line names a deck except through `{deck}` and
`{tier}`. Closing lines work whether you won or lost. **Excluded:** Kit (the Road keeps their arc), the alley cast
(their own brackets) and Professor Mica (flag 6). **Vera: yes.** Mika's list is a three-row verdict and Vera hits
whatever she drew like it is Tier 1, so she says the loop out loud (Stage 3). **Ilse: no field seat, one cameo.** Her
line is "I never once beat a year with its own cards" (`story.txt:941`), and a season is five years' own cards, so a
seat would force the result she has never had; unseated, she stays the one name the list can't rank. She appears once,
at Stage 7.

| Id | Speaker | Where | Line | Len |
|---|---|---|---|---|
| reg-vera-o | vera | opening | Mika's list calls {deck} Tier {tier}. I hit like it's Tier 1. | 61 |
| reg-vera-c | vera | closing | Move my deck up next Monday. Or don't. I climb either way. | 58 |
| reg-hollis-o | hollis | opening | Paired with you. I'll assume the chart is a coincidence. | 56 |
| reg-hollis-c | hollis | closing | I shall annotate this round. In red, naturally. | 47 |
| reg-gus-o | old-gus | opening | Back in my day a season was a Saturday. Sit down, kid. | 54 |
| reg-gus-c | old-gus | closing | Good game. Shop's open, whatever the list says. | 47 |
| reg-tink-o | tink | opening | I drew {deck}! Mika's list has views. I have a wrench! | 54 |
| reg-tink-c | tink | closing | Something clicked. Or something didn't. Either way, notes! | 58 |
| reg-ryo-o | rookie-ryo | opening | I printed the list! I laminated it! Please be gentle! | 53 |
| reg-ryo-c | rookie-ryo | closing | I'm on page two of the list now! That's a record! | 49 |
| reg-rhea-o | rhea | opening | You again! Good. I like it when it's you across from me. | 56 |
| reg-rhea-c | rhea | closing | Rematch next weekend. Any list. Name it. | 40 |
| reg-ines-o | ines | opening | {deck} across the table. Gus would want this one framed. | 56 |
| reg-ines-c | ines | closing | Tell Gus his student's on Mika's board. He'll be insufferable. | 62 |
| reg-seraph-o | seraph | opening | I only stop for names on the list. Yours keeps moving. | 54 |
| reg-seraph-c | seraph | closing | That's one more stop on my tour. Keep changing the deck. | 56 |

## 7. Deck Features (the concept's "Deck Profile"; see the naming clash in sec. 9)

**Caption pattern.** Mika names a deck by what was built, not by who built it: `The {core} {kind}`, where `{core}` is
the engine or deck name the game already shows for it (or its most-played card's name when it shows none) and `{kind}`
is a plain word from sec. 4. She never says the player's name, so the frame's own label ("Built by {you}", plain UI
text) carries it. A subtitle gives her Monday rating against the result: `Rated {stars} on Monday. Finished {place}.`
Body: 2-3 sentences in her voice, **at most 230 characters**. Early features are verdicts; from Stage 4 they say where
her list was wrong.

- **The Spright Swarm.** Rated 2 stars on Monday. Finished first. I had it Tier 3, and it beat Tier 1 twice before
  lunch. Swarms don't ask the field's permission; this one asked the board.
- **The Goat Control Grind.** Rated 3 stars on Monday. Finished second. It never hurried once in four rounds. I wrote
  this deck's blurb before I'd played it, and I'm rewriting it now.
- **The Blackwing Tempo.** Rated 1 star on Monday. Finished first. I put it dead last on my list, and it won the
  room's final table. The row stays; the number beside it doesn't.

## 8. The lines the rules need (status line; at most 90 characters; speaker Mika; variants a and b)

Unmarked rows hold under design A and design B. There is no bye line (the player never gets one) and draws replay.

| Id | Where it shows | Line | Len |
|---|---|---|---|
| reg-ok-a | You register a deck | Locked in. It's yours for the weekend and off your shelf for the season. | 72 |
| reg-ok-b | You register a deck | Registered. It won't be back this season, so make it count. | 59 |
| reg-close-a | Too close to a past deck | Too close to a deck you've run. Change more than a few cards. | 61 |
| reg-close-b | Too close to a past deck | That's last week's deck in a new coat. Pick another. | 52 |
| reg-list-a | List refuses a deck (A only) | This weekend's list won't take that deck. Fix it and come back. | 63 |
| reg-list-b | List refuses a deck (A only) | Illegal under this list. I don't write them. I just read them out. | 66 |
| reg-pool-a | Card too new for the date | That deck has a card that isn't out by this weekend. Swap it. | 61 |
| reg-pool-b | Card too new for the date | Too new for this weekend. Take out the cards that aren't printed yet. | 69 |
| win-a | A round win | Round {n} is yours. Standings are moving. | 41 |
| win-b | A round win | Clean. {record} on the board. | 29 |
| loss-a | A round loss | Round {n} goes the other way. The cut's still open. | 51 |
| loss-b | A round loss | That one's theirs. Reset. Next round. | 37 |
| draw-a | A drawn round | Time called, no winner. It doesn't count. Same table, play it again. | 68 |
| cut-a | You make the cut | Top four. Two rounds left, and the final is best of three. Breathe. | 67 |
| cut-b | You make the cut | You're in the cut. The list didn't see that coming. | 51 |
| nocut-a | You miss the cut | Just outside the cut. Not this weekend. | 39 |
| drop-a | You drop from an event | Dropped. The deck stays registered, and the entry stays spent. | 62 |
| rule-a | A house rule is announced (Stage 3+) | This weekend's house rule: {rule}. Read it twice. | 49 |
| rule-b | A house rule is announced (Stage 3+) | House rule on the bill: {rule}. Build for it. | 45 |
| bill-rule | Pattern for any weekend's house rule | House rule this weekend: {rule}. It's on the door. | 50 |
| won-a | A season won (the Regional) | Regional champion. {season} is yours. I did not call it. | 56 |
| won-b | A season won (the Regional) | {season} goes to you. I'll hang it next to my misses. | 53 |
| lost-a | A season lost at the Regional | Not your Regional. Every deck you ran is still in the Hall. | 59 |
| lost-b | A season lost at the Regional | Out at the Regional. The season's over. The record stays. | 57 |

## 9. Naming (player-facing words) and clashes

Existing words checked in `campaign/*.txt`, `personalities/`, `PrizePacks.cs` and the Unity scripts; the Concept
column is the concept's word.

| Concept | Use | Clash found | Fix |
|---|---|---|---|
| Season | **Season** | shop pack names "... Season" (`PrizePacks.cs:64`) | Mild. Say "the {name} season" |
| Regional | **{Season} Regional** | "Regional Qualifier" (Novice circuit) | Always show it with the season name |
| Last Chance Qualifier | **Wild Card** | Novice "Qualifier"; "Last Call" is a bar term | Rename; cost still an entry |
| Invite | **Regional seat** | "No Limits Invitational" | Say "you've earned a seat" |
| Season Tier | **Season Stage** (1-7) | "Tier 0 Gauntlet", `history.json` | **Real clash.** Stage n = Tier n - 1 |
| Swiss, pairings | **Rounds, standings** | Real-tournament word | Never show "Swiss". Top 4 is "the cut" |
| Top 4 | **The cut**, **Final** | "bracket" is the Locals/alley word | Don't call it a bracket |
| Points | **Season Points** | "DP" and "points" as stakes in the alley | Never bare "points" |
| Deck Profile | **Deck Feature** | Player profile, `.profile` files | **Real clash.** Ledger kind can stay |
| Weekend poster | **Bill** | Posters are earnables; the Road's run "posters" | Say "bill" in all Season text |
| Calendar | **Schedule** | "calendar" in `shop.txt`, `Packs.cs` (release dates) | Use "schedule" |
| Window | **Years** ("2014-2016") | "window" is shop windows and UI windows | Show the years, not "window" |

## Owner decisions

1. **Mika's first-name introduction in the invite** (recommended) / a separate intro scene in the circuits first.
2. **Mika defends the first Regional, you defend after your first title** (recommended) / she always defends.
3. **Rename Season Tier to Season Stage** (recommended; Stage n = Tier n - 1) / keep "Tier" and rename the deck tier
   list.
4. **Rename Deck Profile to Deck Feature** (recommended) / keep it and call the player's file "Player Profile".
5. **Mika's weekend decks come from the low rows of her list from Stage 4** (recommended) / always her top deck.
