# Secrets: concept (Game Designer, 2026-12-01, revised after the reality check)

**Summary.** A **secret** is an accomplishment nobody lists until you find it. It lives in Gus's Scorebook, in the "back
pages", and the list only ever says "Found N". This page designs 40 secrets across the whole campaign, the hints that
point at them from places the game already has, the safety net for a long dry spell, the rules that keep them fair, the
data and checks the engine needs, and five build stages. Rewards are mostly scenes, posters, titles and Album pages; a
few are real prizes: a hidden guest, a deck recipe, two keepsake cards, two Card Tokens and a new calendar event.

Design only. No code. Lines in quotes are drafts in the game's voice for the Narrative Designer. INFERRED marks what I
did not read directly. The code wins over this page. This revision applies `SECRETS-REALITY-CHECK-2026-12-01.md`
(blockers B1-B2, should-fix S1-S12, notes N1-N4) and the coordinator's content rulings. Section 12 lists what changed
and where I kept something against the check's advice.

Read for this: `CLAUDE.md`; `docs/dev/CAREER-CONCEPT-2026-11-30.md` (its 12 secrets were the starting pool),
`CAREER-SPEC-2026-12-01.md` (sections 3.1-3.3, 4.5, 5, 6, 8.1, 14), `CALENDAR-SPEC-2026-12-01.md` (sections 1, 2, 3.6, 4,
6, 7), `SECRETS-REALITY-CHECK-2026-12-01.md`; `campaign/story.txt`, `shop.txt`, `guests.txt`, `spreads.txt`,
`alley-voice.txt`, `road.txt`, `mats.txt`, `ladder.txt`, `decks/recipes/structure.txt`, `starters.txt`;
`personalities/` (cast, signature cards, lines); `src/Ygo.Engine/Campaign/Story.cs`, `ShopVoice.cs`, `Guests.cs`,
`Posters.cs`, `Spreads.cs`, `Keepsakes.cs`, `Souvenirs.cs`, `RecipeBook.cs`, `DeckAccess.cs`, `DuelTally.cs`,
`Profile.cs`; `unity/Assets/Scripts/DuelController.DevMode.cs` (the F12 panel), `RoadArt.cs` (back motifs).

## 0. Decided (owner, not reopened)

- A secret is an accomplishment that isn't listed until found. It lives in the Scorebook; the list shows "Found N",
  never "N of M".
- Rewards are a mix: mostly scenes, posters and Album pages, a few real prizes.
- Secrets pay no DP. A couple give Card Tokens. The rest are cosmetic or content. (Section 6.2: content a secret opens
  pays the ordinary rematch rate, never a new first-win rate.)
- A secret may be tied to a weekday through the calendar's `on:<weekday>` check.
- Build order: the Scorebook, then the calendar, then secrets. Secrets may depend on both.
- Players find things organically. A bit of farming by playing is fine. Packs are random; players experiment with
  their own decks.
- `CLAUDE.md` rules bind: CPUs at full strength (difficulty only by which deck they play); every DP change through
  `Profile.Spend`/`Earn`; old saves load; no card pictures; original characters and story only, echoing no franchise
  character, quote or plot; no real people; all-ages; card references only to cards, sets and decks the game already
  loads; keepsakes through `CardUnlocks.GiveKeepsake`, worth 0 DP.

## 1. Philosophy

### 1.1 Found, not checked off

A secret feels found when three things happen in order:
1. **Someone in the world said something odd first.** Gus, a rival, a poster's small print. The player half-noticed it.
2. **The player tried something on purpose,** because they were curious, not because a list told them to.
3. **The game noticed, and answered in character.** Not "Achievement unlocked": Gus pours a second cup, Vera calls you a
   show-off, Ines shows you the first page of a scorebook nobody has read in twenty years.

A checklist kills all three. So: no locked rows, no question marks, no "N of M", no progress bars for secrets. The only
number is "Found N", and it only goes up.

### 1.2 Kinds this game should have

- **Character secrets.** Most rivals already told you something about their gift card ("It grows stronger every turn
  you leave it alone"). Doing the thing they described is a secret. The hint is already in the game, and every card it
  names was shown to the player in that very scene.
- **Odd-deck secrets.** All plain monsters; a structure deck straight out of the box; sixty cards; nothing newer than
  ten years; your starter, unchanged, in New Game+. They reward the owner's "players experiment with their own decks".
- **Right place, right time.** A weekday (the calendar), a scene already seen, a mode open.
- **Small stories with a payoff.** The night Gus's scorebook began; the Monday delivery driver.
- **Persistence and grace.** Beating a match after five straight losses; playing every lost duel out; letting your tag
  partner land the last hit.
- **Poking around.** The shop's old door bell, hung up in the alley; the lessons, done twice.

### 1.3 Kinds it should not have

- **Nothing required.** No secret gates the campaign, a band, a mode or a card a deck needs.
- **Nothing missable forever.** Weekday secrets come back every week. Chain steps stay open. The New Game+ secret can be
  done in any later cycle. Every secret can still be found on a save that has done everything else.
- **No outside trivia.** A newcomer must be able to find every secret from what the game showed them. Card names in
  conditions are cards a scene named (a gift, Penny's Kuriboh) or the hint names.
- **No echo of the franchise's story.** No borrowed duels, rivalries, card match-ups, quotes or plot shapes, even with
  new names. Backstories here are the shop's own.
- **Nothing found only by reading the game's files.** The data is plain text and moddable (owner decision 8), so reading
  it spoils it. That's allowed. But every secret must be findable without it.
- **No reward for spending as such.** No "open 500 packs", "buy a box", "grade 20 cards". Three secrets ask for one
  purchase or entry as part of the act (19, 21, 30); none asks for "spend N" (owner decision 11).
- **No pure luck.** No "pull a Starlight Rare". A secret can involve luck in a duel, never only a pack's odds.
- **No casino imagery.** No sevens, jackpots or "paying out" in names or hints. The alley has stakes already; secrets
  don't lean on them.
- **No input codes, no menu mashing, no real-world clock or date.** Time is the in-game week.
- **Nothing that softens a CPU.** Every condition is met against full-strength opponents.

### 1.4 How a player first learns secrets exist

Almost every player loses a duel in the first hour; the `first-loss` scene plays then. One new line is added at its end:
Gus says "Go beat 'em back sometime. Second cup's on me." The first time you then beat a match whose last result was
your loss, **Second Cup** (secret 1) is found. Its scene shows Gus's scorebook for the first time from the back: "Front's
for the numbers. Back's for the things nobody asked you to do." That's the whole tutorial. It never says "secret".

It is near-certain: a circuit is won match by match, so any loss in a circuit is followed, sooner or later, by a win at
that same match. Any loss counts, a conceded one too (owner decision 1).

Fallback: a player who never loses meets the same reveal on their first secret of any kind. This needs a new story
trigger, `secretfirst` (the save's first secret found), and a scene `back-pages` with `when: secretfirst` and `before:
second-cup`. Second Cup stays findable later and plays its short version.

## 2. Taxonomy

### 2.1 By how they are found

| Kind | What the player does | Examples (section 4 numbers) |
|---|---|---|
| Unusual in a duel | a finish, a number, a restraint | Exact Change 9, One to Spare 10, Thousand Cuts 12, Fortress Patience 4, Overkill 24 |
| An odd deck | builds something the meta wouldn't | Plain Truth 3, Sixty Cards 14, Out of the Box 19, Throwback 33, Rookie Again 27, Trade Night 34 |
| Right place, right time | a weekday, a mode, after a scene | Early Delivery 30, Homework 35, By the Window 38, Ryo's Night 36 |
| A hint across two places | a line here, the act there | The First Page 13 (a footer, then Gus's table), Top of the Deck 22 |
| Persistence | keeps at it | Stubborn 11, Deck Whisperer 25, Lend a Hand 18, The Bottom of the Binder 26 |
| Kindness, losing gracefully | lets someone else shine; plays it out | Plays It Out 2, Lend a Hand 18, Ryo's Night 36, Second Cup 1 |
| Exploring a screen | clicks what looks like scenery | Ring the Bell 28, Twice, On Purpose 29 |
| Two systems at once | combines what the game keeps apart | Mirror Match 20 (loaners + a rival), Gem Finish 21 (grading + duel), Return Address 32 (the Road + the calendar) |

### 2.2 By what they give

| Reward | What it is | Count (primary) | Needs |
|---|---|---|---|
| Story scene | a short scene, `when: accomplish:<id>` (the Scorebook's trigger) | 10 (plus 13 as a second reward) | nothing new |
| Poster | ink-only plate poster, `Card = 0`, like the career trophies | 6 (10 in all) | the Scorebook's `poster:` |
| Title | a plate title | 9 (12 in all) | the Scorebook's `title:` |
| Album hidden spread | a spread with `opens: after:<scene>`, hidden on the shelf like a shut Road spread until then | 2 | small: unopened hidden spreads must not add to the sealed spine's "+N more later" |
| Card back / mat | drawn in code: backs use the existing back motifs (`RoadArt`: roadmap, ticket-punch, wavy-cancel, grid, dotted-line, stamp-ring, doodle-bus, winding-road); the mat uses mats.txt's `mist` | 4 backs, 1 mat | reward kinds `back:` and `mat:`; no new motif |
| Shop line pool | a footer pool gated `after:` the secret's scene | 1 (plus echoes on 3 others) | nothing new |
| Keepsake card | an existing card, through `GiveKeepsake`, worth 0 DP | 2 | `keepsake:` reward, id prefix `secret:`, refusal texts |
| Card Tokens | `tokens:1` | 2 | the Scorebook's `tokens:` |
| Deck recipe | a Recipe Book entry for a deck the game loads | 1 | `recipe:` reward and Recipe Book work (8.3) |
| Hidden guest | a guest who isn't listed until found | 1 | guests.txt keys, a calendar target |
| Calendar event | a new weekday event in `calendar.txt` | 1 | a Tag Cup with new keys |

## 3. Where a curious player already pokes and gets nothing back

These are the homes. Each line below is in the game today (committed `story.txt`, `shop.txt`, profiles), except the
two weekday tooltips, which ship with the calendar.

| Oddity today | Where | Becomes |
|---|---|---|
| "Shepherd Wren beat me in a final once. Took four hours. I've never forgiven the goats." | `advanced` | Four Hours (16), and the scorebook chain (13-15) |
| "Gus says you're good. Gus has never once counted his own deck." | Ines's intro | Sixty Cards (14) |
| "Back in my day we didn't attack. We waited." | Old Gus's intro | Fortress Patience (4) |
| "It grows stronger every turn you leave it alone." | `gift-hollis` | Patience Is a Weapon (8) |
| "It's why there's a sword on my keychain." | `gift-vera` | The Keychain (7) |
| "It should be in a deck that wins. ...For now!" | `gift-rookie-ryo` | First Dragon (5) |
| "...when your field's empty and everything else is down, it still starts." | `gift-tink` | Still Starts (6) |
| "No retreating!" | `gift-brask` | No Retreat (17) |
| "Look after it. It likes the top of the deck." | `penny-lost` | Top of the Deck (22) |
| "Same binder of spares every night. I've never seen the bottom of it." | shop footer (Gus, about Kit) | The Bottom of the Binder (26) |
| "Nice setup, partner. I just finished it." | Kit's strike lines | Lend a Hand (18) |
| "After you. Please." / "I let everyone else go up first." | Sasha's intro, `ladder-visit-sasha` | After You (23) |
| "He made me do those. Twice. ...The second time was on purpose." | `gus-lessons` | Twice, On Purpose (29) |
| "It used to hang over a shop door. Out here, it rings just fine." | `finale` | Ring the Bell (28) |
| "I watch everybody's pulls." | `kit-hello` | the dry-spell nudge (5.3) |
| "Slow games by the window." / "Binders open on every table." | Sunday's and Wednesday's tooltips (calendar) | By the Window (38), Trade Night (34) |

So 15 primary hints are lines already in the game, plus two calendar lines.

## 4. The catalogue (40)

**Columns.** **Stage**: the build stage of section 9 (S1-S5). Every secret needs the Scorebook's `DuelContext` and
`AfterDuel`; S4 and S5 also need the calendar (S5: calendar Stage 2). **New**: the condition kinds of section 8.2
(K1-K14); "-" means the Scorebook's grammar already reads it. **Find**: **most** players, **curious** players, **few**.
Every condition is checked only on a counted duel (`CAREER-SPEC` 3.1), one-on-one unless it says `tag`. Free play,
replays, lessons and show duels never find anything. Card checks compare base codes (`Banlist.BaseCode`), so a reprint
or alternate art counts as the same card. `sig:<id>` is `CardUnlocks.SignatureOf(id)`.

### 4.1 The first hour and the early circuits

| # | Id | Name | Condition (`need:`) | Stage | New | Hint, and where it lives | Reward | Find |
|---|---|---|---|---|---|---|---|---|
| 1 | second-cup | Second Cup | `won lostrun>=1`: you win a match whose last result was your loss (any loss, conceded included) | S1 | K1 | New last line of `first-loss`: Gus, "Go beat 'em back sometime. Second cup's on me." | scene `second-cup` (the back pages, 1.4) | most |
| 2 | plays-it-out | Plays It Out | `career.sinceconcede>=15`: 15 losses since your last concession, none of them conceded. A quit (`left`) neither counts nor resets | S2 | K11 | The Concede confirmation's small print, in Gus's voice: "Gus: Nobody takes a card off you for losing. Some folks play every one out anyway." | title `plays-it-out` | curious |
| 3 | plain-truth | Plain Truth | `won monsters>=5 monsters==normalmon extrakinds==0` | S1 | K3 | Footer pool `hint: plain-truth`, band Beginner+: "Ryo built a deck of nothing but plain monsters. No effects, no tricks. Says it's honest." Echo: Ryo's Notebook `done:` gains "Plain monsters only, someday. You'll see!" | poster `plain-truth` "Plain Truth · No tricks. Just the cards." | curious |
| 4 | fortress | Fortress Patience | `won vs:old-gus attacks==0` | S1 | K4 | Old Gus's intro (existing): "Back in my day we didn't attack. We waited." | scene `gus-patience`: "Never saw anyone beat me without swinging once. ...Wren did. Took her four hours." | few |
| 5 | first-dragon | First Dragon | `won finisher:sig:rookie-ryo boss`: Luster Dragon lands the last hit on a circuit's final match | S2 | K4 K5 | `gift-rookie-ryo` (existing). Echo: footer, band Beginner+, `after: gift-rookie-ryo`: "Ryo asks every week if his dragon's won a final yet." | scene `ryos-dragon` + poster `first-dragon` | curious |
| 6 | still-starts | Still Starts | `won finisher:sig:tink lowlp<=1000` (Cyber Dragon finishes a duel you nearly lost) | S2 | K5 | `gift-tink` (existing) | card back `machine-oil` (`bg=#17110A fg=#E8A15A accent=#5A3A1A motif=grid`) | curious |
| 7 | keychain | The Keychain | `won vs:vera finisher:sig:vera` (her Gearfried, against her) | S1 | K4 K5 | `gift-vera` (existing) | poster `keychain` + scene `vera-keychain`: "Show-off. ...Keep it. The card, not the keychain." | curious |
| 8 | patience-weapon | Patience Is a Weapon | `won finisher:sig:hollis` (Wave-Motion Cannon finishes) | S1 | K5 | `gift-hollis` (existing) | scene `hollis-patience`; hidden spread `office-hours` (Hollis curates, `opens: after:hollis-patience`) | curious |
| 9 | exact-change | Exact Change | `won exact lasthit<=1000`: the finishing hit equalled their LP to the point | S1 | K2 | Footer pool `hint: exact-change`, `after: second-cup`: "I've always liked a customer with exact change." Echo: when a finish overshoots by 300 or less, the results' finisher chip adds "(they had 2,300)" | poster `exact-change`, tagline "Paid to the point. Some folks keep one back." (the hint for 10) | curious |
| 10 | one-to-spare | One to Spare | `won endlp==1` | S1 | K2 K6 | The Exact Change poster's small print; echo, footer `found: exact-change`: "Ryo won one yesterday with a single Life Point left. He hasn't stopped talking." | title `one-to-spare` "One to Spare" | few |
| 11 | stubborn | Stubborn | `won lostrun>=5`: a match won after five losses in a row at it (any loss) | S1 | K1 | Footer pool `hint: stubborn`: "Fifth time's the charm, kid. Or the sixth. I've seen both." | scene `vera-stubborn` ("You don't quit. Annoying. Good.") + title `stubborn` | curious |
| 12 | thousand-cuts | Thousand Cuts | `won bighit<=500 dealt>=8000` | S1 | - | Footer pool `hint: thousand-cuts`, band Beginner+, speaker Hollis: "A great many small things outweigh one large one. Do write that down." (Hollis's `intro:` stays untouched) | title `thousand-cuts` | few |

### 4.2 The scorebook chain, the circuits, the guests

**The scorebook chain, backstory (wholly the shop's own, built on the existing line in `advanced`).** In the shop's first
year Gus played Shepherd Wren in its first real final. It ran four hours; Gus locked the front door at closing with the
duel still going, and they finished by the window with the counter lamp on. Ines, who had come to play and stayed to
judge, kept score in a school exercise book: that book is the first page of the scorebook Gus keeps for you. Gus lost
the only way a fortress can: he drew his last card in the fourth hour and couldn't draw the next turn. Ines has teased
him ever since that he never counts his own deck. She kept the last card he drew. The game's existing line, "Gus has
hated this card since 2005", stays as it is; the chain never explains it and never involves that card.

| # | Id | Name | Condition | Stage | New | Hint, and where | Reward | Find |
|---|---|---|---|---|---|---|---|---|
| 13 | first-page | The First Page | `won vs:old-gus seen:gift-ines`: beat Gus after you've beaten Ines | S1 | K4 K6 | Footer pool `hint: first-page`, `after: gift-ines`: "Ines brings up 2005 every time she beats me. Beat me yourself sometime, and I might tell it right." | scene `gus-2005` (the final, the lamp, the exercise book); its last line is the hint for 14 | curious |
| 14 | sixty-cards | Sixty Cards | `won vs:ines decksize==60 found:first-page` | S1 | K6 K7 | Last line of `gus-2005`: "Ines says I lost because I never count my deck. Bring her sixty cards and see what she says." Echo: Ines's intro (existing): "Gus has never once counted his own deck." | scene `ines-2005` (she shows the first page and reads its last line aloud) + poster `first-page` "The First Page · Kept in pencil" | curious |
| 15 | last-line | The Last Line | `tag won vs:ines partner:goat-control found:sixty-cards`: the Ines and Old Gus guest tag duel, won with Shepherd Wren as your partner | S1 | K4 K6 | Last line of `ines-2005`: "Next time Gus and I sit at one table, bring Wren. The three of us never finished a game since." | **keepsake** Mystical Elf, Ines: "The last card he drew that night. I kept it. He can have it back when he asks." + scene `last-line` | few |
| 16 | four-hours | Four Hours | `won vs:goat-control turns>=30` (Shepherd Wren, 30 turns or more; her deck averages 13.9) | S1 | K4 | `advanced` (existing): "Took four hours. I've never forgiven the goats." | scene `four-hours` (Wren and Gus over tea) + title `four-hours` | few |
| 17 | no-retreat | No Retreat | `won vs:brask attacks>=10` | S2 | K4 | `gift-brask` (existing): "No retreating!" | card back `dented-armor` (`bg=#2B2B2B fg=#C8C8C8 accent=#B8432F motif=stamp-ring`) | curious |
| 18 | lend-a-hand | Lend a Hand | `career.assists>=5`: tag wins where your partner landed the finishing hit (`youfinished==0`) | S2 | K11 | Kit's strike line (existing): "Nice setup, partner. I just finished it." | scene `kit-corkboard` (your photo goes on the corkboard) + a shop footer pool `after: kit-corkboard` | most (tag players) |
| 19 | out-of-the-box | Out of the Box | `won own boxdeck mode:locals,bracket`: a bracket duel won with a starter or structure deck exactly as sold | S2 | K7 | Mika's stream lines (alley-voice, Brawl hooks): "Chat says nobody wins a bracket with a deck straight out of the box. Chat says a lot." Echo: the structure-deck shelf | scene `mika-box` ("Chat is losing it. I'm losing it.") + title `out-of-the-box` | curious |
| 20 | mirror | Mirror Match | `won mirror>=20`: your main deck and theirs share 20 cards by base code | S2 | K8 | Footer pool `hint: mirror`, `after: tag-night`, Kit: "Ever borrowed someone's own deck to play them? Like duelling a mirror. Weird. Fun." | title `mirror` | curious |
| 21 | gem-finish | Gem Finish | `won gemfinish`: you own a Gem Mint 10 slab of the card that finished the duel | S2 | K10 | Odile, a new Grading Desk line: "A ten that only sits in the binder never sees a table." | scene `odile-gem` + poster `gem-finish` | few |
| 23 | after-you | After You | `career.choosesecondwins>=10`: wins where you won the coin toss and chose to go second | S2 | K9 K11 | Sasha's intro and `ladder-visit-sasha` (existing, post-game). Earlier echo: footer band Novice+: "Some folks win the toss and go second anyway. Polite, or sneaky. Hard to tell." | title `after-you` | curious |

(22 sits in 4.3: it is post-game.)

### 4.3 The post-game and the deep end

| # | Id | Name | Condition | Stage | New | Hint, and where | Reward | Find |
|---|---|---|---|---|---|---|---|---|
| 22 | top-of-the-deck | Top of the Deck | `won seen:penny-lost played:code:40640057>=1` **or** `used:code:40640057>=1`: you played or used Kuriboh (its usual use is its effect from the hand), after Penny gave hers up | S2 | K5 K6 | `penny-lost` (existing): "Look after it. It likes the top of the deck." | scene `penny-top` + poster `lucky-common` "Penny's Common" | curious |
| 24 | overkill | Overkill | `won bighit>=20000` | S1 | - | The Scorebook's Records box, on the biggest-hit row once it passes 8,000: "Gus: I've seen bigger. Once." | **tokens:1** | few |
| 25 | whisperer | Deck Whisperer | `won own deckrun>=10`: ten counted wins in a row with one own deck whose `careerdeck` hash didn't change; a loss with that deck, or any change to it, resets; duels with other decks in between don't | S2 | K11 | The deck editor's Save tooltip, after 5 such wins, as Gus: "Gus: Some decks don't need fixing." | **tokens:1** | curious |
| 26 | kits-binder | The Bottom of the Binder | `partner.kit>=25 seen:kit-own-deck`: 25 tag duels with Kit, after Kit plays their own deck (Road Rank 10) | S2 | K6 K11 | Existing footer: "Same binder of spares every night. I've never seen the bottom of it." | **recipe** `kit-swordsoul` + scene `kit-binder` | curious |
| 27 | rookie-again | Rookie Again | `ngplus won vs:rookie-ryo starterdeck`: in New Game+, beat Ryo with your starter, unchanged | S2 | K4 K7 K12 | New Ryo line in `ngplus-beginner-clear`: "New notebook, new decks. Bet you couldn't beat me now with the deck you walked in with." Ryo plays decks rated about 1,680 in New Game+; this is a dare, and the line says so | scene `rookie-again` + poster `where-it-started` | few |
| 28 | ring-the-bell | Ring the Bell | `event:bell seen:finale`: ring the shop's old bell, now hanging in the alley (section 7.4) | S3 | K6 K14 | `finale` (existing): "It used to hang over a shop door. Out here, it rings just fine." Echo, footer `after: finale`: "That bell's out back now. Ring it sometime. It misses the work." | scene `gus-bell` + title `rang-the-bell` | few |
| 29 | twice-on-purpose | Twice, On Purpose | `event:lessonagain`: every one of Gus's three lessons passed twice (a pass count per lesson, 8.5) | S3 | K14 | `gus-lessons` (existing): Vera, "Twice. ...The second time was on purpose." | scene `vera-twice` + title `on-purpose` | curious |

### 4.4 The week (the calendar)

Weekday conditions use the day the duel **started** on (`CALENDAR-SPEC` 3.3). Every weekday comes back each week, so none
is missable. S4 needs calendar Stage 1; S5 needs Stage 2 (`week.windays`, `bigevent`).

| # | Id | Name | Condition | Stage | New | Hint, and where | Reward | Find |
|---|---|---|---|---|---|---|---|---|
| 30 | early-delivery | Early Delivery | `event:shopbuy:pick on:mon day.duels==0`: buy a pack of Gus's Pick on a Monday before your first duel of the day | S4 | K13 K14 | Footer pool `hint: early-delivery`, `on: mon`: "Truck comes Mondays before I open. The driver always buys the first pick. Somebody should beat her to it." | scene `bryony-arrives` + **hidden guest** Bryony (4.6) | curious |
| 31 | signed-for | Signed For | `won vs:bryony` | S4 | K4 | `bryony-arrives`: "Beat me and I'll leave you something from the bottom of the crate." | **keepsake** Sabersaurus (a Normal Monster from her deck) + scene `bryony-signed` | most (once she's found) |
| 32 | return-address | Return Address | `event:postcard on:mon found:signed-for`: send a Road postcard on a Monday | S4 | K6 K13 K14 | Bryony's lose line: "Send me a postcard from the road sometime. I'll be the one delivering it." | card back `parcel-tape` (`bg=#C8A070 fg=#5A3F2A accent=#B8432F motif=ticket-punch`) | few |
| 33 | throwback | Throwback | `on:tue won own deckage>=10`: nothing in your main deck first printed in the last ten shop years | S4 | K7 K13 | Footer pool `on: tue`: "Bring me a deck with nothing newer than ten years on a Tuesday, and I'll tell you a story." | scene `gus-throwback`; hidden spread `the-shoebox` (Gus curates, `opens: after:gus-throwback`) | curious |
| 34 | trade-night | Trade Night | `on:wed won own decksigs>=3`: three rivals' signature cards in one deck (main or Extra) | S4 | K7 K13 | Footer pool `on: wed`, `after: tag-night`, Kit: "Best decks on Trade Night are half somebody else's. Three gifts in one deck? Now that's a binder." | card back `trade-binder` (`bg=#1F3A5F fg=#F4EEE0 accent=#F2C14E motif=dotted-line`) | curious |
| 35 | homework | Did the Homework | `on:thu won firsttry scouted`: first try at a match, after opening that opponent's Scout report on the versus screen that day | S4 | K13 | Footer pool `on: thu`, Hollis: "Scouting Night. Read the report, win the first time. That's the whole assignment." | title `homework` | curious |
| 36 | ryos-night | Ryo's Night | `on:fri tag won partner:rookie-ryo youfinished==0`: Ryo lands the last hit on a Friday | S4 | K4 K13 | Footer pool `on: fri`, `after: tag-night`: "Ryo wants to partner you some Friday. He wants the last hit. Don't tell him I said." | scene `ryos-night` + poster `tag-night` | curious |
| 37 | counter-fresh | Fresh Off the Counter | `on:sat won bigevent tpack`: a Locals title, a Library cup cleared or a Ladder rung climbed on a Saturday, with a card printed in that day's Tournament Pack set in your deck (post-game) | S5 | K7 K13 | The counter's Tournament Pack line: "Folks open these at the counter and play 'em the same night. Win with one, I'll remember it." | title `counter-fresh` | few |
| 38 | by-the-window | By the Window | `on:sun won turns>=20 vs:old-gus,hollis,goat-control` | S4 | K4 K13 | Sunday's tooltip (calendar): "Slow games by the window." | mat `window-seat` (`#0E1A22 #2F4A5A #9FB4C7 mist`) | curious |
| 39 | all-week | All Week Long | `week.windays>=7`: a counted win on all seven days of one in-game week | S5 | K13 | The day chip's tooltip shows a pencil tick under each weekday you've won this week; a Sunday footer: "Win every day this week and I'll put a star on the calendar." | poster `all-week` | curious |
| 40 | old-timers | Old Timers' Night | `found:fortress found:first-page found:four-hours found:throwback`, checked the moment the fourth is found (no screen event) | S5 | K6 | The third of those four scenes found ends with "We should get the old crowd in some Sunday." (a variant line gated on two of the others) | **calendar event** `old-timers` (4.7) + scene `old-timers` | few |

### 4.5 Chains, cast, real prizes, spread

**Chains** (finding one opens the hint for the next):
- **A, the scorebook's first page:** The First Page (13) -> Sixty Cards (14) -> The Last Line (15). Each scene's last line
  is the next hint; each next condition also needs `found:` the one before.
- **B, Gus's footers:** Second Cup (1) -> Exact Change (9, footer gated `after: second-cup`) -> One to Spare (10, hinted by
  Exact Change's poster small print).
- **C, the Monday truck:** Early Delivery (30) -> Signed For (31) -> Return Address (32).
- **D, the old guard:** Fortress Patience (4), The First Page (13), Four Hours (16) and Throwback (33) -> Old Timers'
  Night (40).

**Cast.** Gus (1, 4, 9, 11, 13, 28, 33, 40), Ines (13-15), Vera (7, 11, 29), Ryo (3, 5, 10, 27, 36), Tink (6), Hollis
(8, 12, 35), Brask (17), Shepherd Wren (15, 16, 38), Kit (18, 20, 26, 34; they/them), Penny (22), Mika (19), Odile (21),
Sasha (23), and one new original character, Bryony (30-32).

**Real prizes:** a hidden guest (Bryony, 30), a deck recipe (Kit's Swordsoul, 26), two keepsakes (Mystical Elf 15,
Sabersaurus 31), two Card Tokens (24, 25), a calendar event (40).

**Spread** (when the act first becomes possible): Beginner band 15 (1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 20, 24);
mid bands 7 (2, 15, 16, 17, 18, 23, 25); post-game or New Game+ 7 (19, 21, 22, 26, 27, 28, 29); the week 11 (30-40,
from the first Monday; 32 and 37 are post-game in practice). Plays It Out (2) usually lands mid-campaign.

### 4.6 The hidden guest: Bryony Tumbrel

- **Who.** Bryony Tumbrel drives the Monday delivery truck that fills Gus's shelves. Original character, all-ages, no
  clash with any name in `personalities/`. **Look:** a tall woman in her fifties in a rain-faded green courier jacket with
  reflective tape, a clipboard under one arm, a pencil behind one ear, sleeves pushed up. **Voice:** brisk, warm, talks
  in delivery terms and never wastes a word ("Sign here, and here. Then we duel."; win "Delivered."; lose "Send me a
  postcard from the road sometime. I'll be the one delivering it."). Profile `personalities/bryony.profile`, a CPU at
  full strength like everyone.
- **Deck.** `dinosaurs-rage`, a structure deck the game already loads, sold in the shop and seated nowhere else in the
  campaign (`road.txt`: uses 0). "She plays what's on the truck." Rated about 1,250: a fair duel from the first week. The
  deck, not the CPU, sets the difficulty.
- **When.** Listed in Guests only once Early Delivery is found. Under the calendar's own rule, her **unwon** duel starts
  only on Mondays (`event: bryony | guest:bryony | 1 | mon`); once beaten, rematches are single duels on any day, like
  every other rematch (`CALENDAR-SPEC` 3.6). The only change to the calendar spec: a new event target `guest:<id>`.
- **Pay.** `rate: rematch`: her first win is recorded **as a rematch** (`FirstWin = false`, 150 DP, level-ups paid in
  tokens), so the Scorebook's On a Roll and repeat rules read it as a rematch too. No prize line. A loss pays the usual
  guest `LossDp` (50), as for every guest. Her prize key still stops a New Game+ repeat of the keepsake.
- **Tag.** None. One on one only.

### 4.7 Old Timers' Night

- A Sunday Tag Cup, opened by secret 40: `event: old-timers | tagcup:Old Timers' Night | 2 | sun`.
- **Said plainly: a gentle nostalgia cup.** Its pairs play the shop's old decks, rated 1,276-1,480 (classic 1276,
  stall-burn 1367, goat-control 1401, warriors 1418, gadgets 1480): Old Gus and Ines (`classic` + `goat-control`),
  Shepherd Wren and Hollis (`goat-control` + Hollis's own), Brask and Tink (`warriors` + `gadgets`), each pair's decks
  exactly as those characters already play them. The CPUs play at full strength; the cup is easy because of the decks,
  and its scene says so: "Nobody's here to win, kid. Well. Ines is."
- **Pay:** every win at the rematch rate (150) from the first, plus the Scorebook's repeat bonus (at most 75). New
  `circuits.txt` keys on the Tag Cup: `hidden: secret:old-timers` (not listed until found) and `rate: rematch`, which
  zeroes the clear prize, the token grant and the champion-lap rate. The build adds a `TagCupLayout` migration check
  (a new Tag Cup must not shift saved Tag Cup keys) and an `ngplus:` answer: kept as is in every cycle, rematch rate
  always.

## 5. Hints

### 5.1 Rules for a good hint here

1. **Someone says it, in their own voice.** Gus, a rival, Odile at her desk, a poster's small print. UI strings (the
   concede dialog, the deck editor tooltip, the Scorebook's Records) carry a speaker prefix ("Gus: ..."). Never the
   word "secret", never a reward named.
2. **It points at the act, not the number,** unless the number is the joke ("exact change", "sixty", "ten years").
3. **It lives where the player is when the act becomes possible.** Gated by band, scene, weekday or a found secret, so
   a hint never shows before the secret can be done.
4. **A newcomer can read it.** Any card it implies was named to the player earlier, on screen.
5. **It reads right twice.** Once found, the hint is shown under the secret as "Gus's note".
6. **Reuse what already works.** 15 primary hints are lines already in the game (section 3).
7. **One primary hint per secret,** and at most one echo in a second place. A profile's single `intro:`, `win:` or
   `lose:` line is never overwritten for a hint; new hint lines go in pools or scenes.

### 5.2 The hint budget

- **Where hints draw.** Footer and stream lines are pools: one line shows per visit. A hint is one line among many, so
  the game never shows more than one shop hint at a time.
- **Density.** In any pool, at most 1 hint line for every 4 plain lines that are eligible at once. The checker warns
  past that (8.4). In practice 3 to 8 hints are open at any point in a save.
- **Rotation.** A pool marked `hint: <id>` leaves rotation once that secret is found (an implied `unfound: <id>`), so
  found hints make room for new ones. Hints in scenes and profiles are fixed flavour and stay.
- **Found secrets reveal hints.** Yes, for the chains: a pool gated `found: <id>`, or a scene's last line.

### 5.3 The dry spell: Kit notices, Gus repeats (stage S2)

Kit already watches everybody's pulls. They become the one who notices you've gone quiet.

- **Dry spell:** 25 counted duels since the last secret found (or since the first-loss scene, before any), and, once the
  calendar runs, at least 3 in-game days.
- **Step 1, a nudge without a spoiler.** The next shop visit shows a one-off line. After Tag Night (Kit's pools wait for
  it), Kit in the `kit-nudge` slot: "Gus writes in the back of that book when somebody does something odd. Haven't seen
  him write in a while." Before Tag Night, the same thought from Gus in the footer: "Haven't written anything in the back
  of the book for a while, kid. Not a complaint."
- **Step 2, a guaranteed hint.** The next footer after that draws only from open hint pools: the open hint with the best
  "Find" rating (most, then curious, then few; ties by id). Nothing marks it as special.
- **Then reset.** Both steps run once per dry spell. After three dry spells in a row with no find, they stop until the
  next find.
- **Never:** a hint list, a "you're close", a count of what's left, a hint for a secret whose gate isn't met.

## 6. Farming, play-warping and fairness

### 6.1 The fixed points

- **Each secret is found once per save.** Found is forever, New Game+ included.
- **No secret moves DP.** The parser refuses `dp:` on a `hidden:` entry (`CAREER-SPEC` 5.3). Tokens are
  `profile.Tokens += n` like every token grant; two secrets give one each, once.
- **Every condition is met against full-strength CPUs.**
- **Concessions and quits count no plays** (`CAREER-SPEC` 3.1), so no duel-content condition can be met by one. Only the
  loss-run secrets (1, 11) count a conceded loss, as a loss.

### 6.2 Content a secret opens pays the rematch rate

A hidden guest and a new event are duels, and duels pay. The rule: **content opened by a secret records every win as a
rematch (150, `RepeatWinDp`) from the first, with no prize, no tokens and no champion-lap rate.** No new first-win rate
enters the economy, and `--arbitrage` sees a known rate. The `rate: rematch` key (guests.txt, circuits.txt) does it.

### 6.3 Real prizes, checked for abuse

| Prize | Could it skip the shop's choices? | Could it repeat? | Ruling |
|---|---|---|---|
| Bryony (hidden guest) | No: a duel, not cards | Rematches at 150, any day, 1 time each | safe |
| Keepsake Mystical Elf | A plain Normal Monster from the shop's first set | once | safe |
| Keepsake Sabersaurus | A 1900-ATK Normal Monster sold in her structure deck | once | safe |
| Recipe Kit's Swordsoul | A Recipe Book entry: a shopping list and a loaner at half pay. No card. Rated about 1,640, already a free-play deck, and gated after Road Rank 10 | once | safe |
| 2 Card Tokens | One card each | once each | safe |
| Old Timers' Night | a Tag Cup's duels | rematch rate, Sundays for unwon matches, cost 2 time | safe |

**Keepsakes and set completion (S5).** Keepsakes count toward a set, as Gus's and the Road's already do
(`Collection.Owns`, `CheckSets`). Both are commons; either can be the last card of a set and pay that set's framed card,
poster and stamp progress. That is fair: the player owns the card (owner decision 3).

### 6.4 Secrets that warp play

| # | Secret | Warp | Acceptable? |
|---|---|---|---|
| 1, 11 | Second Cup, Stubborn | Lose (or concede) on purpose to set them up | Yes. A conceded loss pays nothing; the reward is a scene or a title, once. Stubborn by five concessions is cheap, and harmless |
| 2 | Plays It Out | Don't concede hopeless duels | Yes: it's sporting. It lengthens a few sessions |
| 10 | One to Spare | Steering LP down to exactly 1 | Yes. A puzzle; "few" find it |
| 12 | Thousand Cuts | Holding back big attackers | Yes, a title |
| 4 | Fortress Patience | Winning without attacking (burn, deck-out) | Yes. Gus's deck stalls; it's hard |
| 14 | Sixty Cards | Playing a 60-card deck against Ines | Yes: an odd deck, once |
| 16, 38 | Four Hours, By the Window | Stalling past 30 or 20 turns | Yes. No DP; against Wren's goats or Hollis, stalling is the hard part |
| 18, 36 | Lend a Hand, Ryo's Night | Leaving lethal to your partner | Yes: that's the kindness |
| 19 | Out of the Box | Entering a bracket with a weak deck | Yes. One entry per try; no DP comes back |
| 20 | Mirror Match | Borrowing the opponent's own recipe as a loaner | Yes. That's the "aha" |
| 23 | After You | Choosing to go second | Yes, cosmetic |
| 30 | Early Delivery | Closing up Sunday early to reach Monday; buying one pack | Yes: Close up exists for that and costs the day |

None pays DP, so no warp has a money motive.

### 6.5 New Game+, Start over, old saves, back-fill

- **New Game+:** found secrets, their rewards and opened content stay. Rookie Again (27) exists only there. Weekday
  secrets keep working.
- **Start over:** a new save. Nothing carries; tokens and keepsakes can be found again, as every once-per-save reward.
- **Old saves:** **no secret is granted on load.** A secret is a moment; the save can't show it happened. State gates
  (`seen:`, `careerpartner`) read data the save already has, so an old save past the finale can ring the bell at once,
  and one that saw `gift-ines` can do The First Page straight away. The Scorebook's back-fill never touches `hidden:`
  entries.
- **Counters that start at zero:** `sinceconcede`, `assists`, `choosesecondwins`, `deckrun`, and the lesson pass count
  (an old save's passed lessons count as one pass each).
- **The starter** (27, 19) is not saved today. Derive it from copies with `CopySource.Starter`, as `Spreads.StarterCodes`
  already does; old saves work the same way.

## 7. Presentation

### 7.1 The moment of finding one

- **After a duel:** in the results tray, where accomplishment badges sit, a small **wax seal** presses down instead of a
  badge, with no name on it. Hover: "Something for the back pages". No extra time in the count-up.
- **After Continue,** in the existing unlock-card queue: one paper-coloured card, "Found: Exact Change", then Gus's note
  (the hint, in quotes), then the reward ("A poster for your plate"). Action: "Scorebook". Several finds merge into one
  card ("Found 2"). A secret never merges with ordinary accomplishments.
- **Then the scene,** if the reward is one, on the next campaign screen.
- **Outside a duel** (the bell, the lessons, a Monday purchase): the seal and the same card appear over the screen you're
  on, then the scene.
- **Sounds, in words:** a pencil scratching one short line, then a soft wax-seal press. The hidden guest's first
  appearance adds the shop door's bell, twice. (Both are new audio assets.)

### 7.2 In the Scorebook

- The Accomplishments tab's group rows, as the Scorebook spec has them: "Found N secrets here", only when N > 0.
- Found secrets appear in their group with the wax seal, the name, the `text:` line, the reward, the date found, and
  "Gus's note" in his hand.
- Event-scope secrets sit in the "Over a career" group (owner decision 7).
- A **Back pages** line at the top of the tab, once one is found: "Back pages: 7 found."

### 7.3 On the main screen

Before the first find: nothing. After it: the wallet line's tooltip gains "· 7 found" after "Your scorebook". No icon,
no badge, no "new" dot.

### 7.4 The bell (secret 28, a new screen element, stage S3)

- **Where:** the Back Alley screen (`CampaignScreen.Alley`), top-left, at the head of the stairs up to the shop's back
  door, about 28 by 32 px at the reference resolution, above the table list and clear of every button.
- **Drawn in code:** a small brass bell on an iron hook: a bell body from two arcs and a flat lip, fill `#C8A24A`, a
  darker rim `#8A6A20`, a round clapper `#5A4A20` below the lip, the hook a 2 px `#3A3A3A` line. No picture file.
- **Before `finale` is seen:** not drawn and not clickable. Nothing hints at it.
- **After `finale`:** drawn. Hover: a faint highlight and the tooltip "The shop's old bell". Click: the bell swings
  (a 0.4 s rotation, ±12°) and plays the existing shop-door bell sound once; clicks within 1 s are ignored. The first
  click raises `event:bell`, which finds the secret. Every later click just rings.
- **Keyboard and controller:** reachable in the alley screen's focus order after the last table.

## 8. Data and interfaces

### 8.1 Declaring a secret (`campaign/accomplishments.txt`)

The Scorebook's grammar already has `hidden: <hint> | <where>`, `scene:`, `poster:`, `title:`, `tokens:`. Secrets go
in one block at the end of the file, in catalogue order. Samples:

```
acc: first-page | duel | The First Page
text: Beat Gus after you've beaten Ines
need: won vs:old-gus seen:gift-ines
pays: scene:gus-2005
hidden: Gus: "Beat me yourself sometime, and I might tell it right." | shop.txt footer, hint: first-page

acc: last-line | duel | The Last Line
text: With Wren as your partner, win the Ines and Gus tag duel
need: tag won vs:ines partner:goat-control found:sixty-cards
pays: keepsake:card:Mystical Elf scene:last-line
tag: yes
hidden: Ines: "Next time Gus and I sit at one table, bring Wren." | story.txt ines-2005

acc: top-of-the-deck | duel | Top of the Deck
text: Win a duel where you played or used Kuriboh
need: won seen:penny-lost used-or-played:code:40640057>=1
pays: scene:penny-top poster:lucky-common
hidden: Penny: "Look after it. It likes the top of the deck." | story.txt penny-lost

acc: ring-the-bell | event | Ring the Bell
text: Ring the shop's old bell in the alley
need: event:bell seen:finale
pays: scene:gus-bell title:rang-the-bell
hidden: Gus: "That bell's out back now. Ring it sometime." | shop.txt footer, after: finale

poster: exact-change | Exact Change | Paid to the point. Some folks keep one back. | #C8A24A
title: one-to-spare | One to Spare
```

A scene reward plays through the Scorebook's trigger `when: accomplish:<id>`; `pays: scene:<id>` names it so the
checker can confirm it exists. `used-or-played:<card>` is `played:<card> + used:<card>` (K5).

### 8.2 New condition kinds (each is engine work), by the stage that first needs them

| K | Check | Exact meaning | Reads | First stage | Secrets |
|---|---|---|---|---|---|
| K1 | `lostrun` (key) | losses in a row at this match key before this duel, **any loss, conceded included**. Read before the result is recorded (a win clears `LossStreaks`), so each result branch sets a new `DuelContext.LostRun` first | `Profile.LossStreaks` | S1 | 1, 11 |
| K2 | `endlp`, `lasthit`, `exact` (keys) | your LP at the end; the finishing `Damage` amount; 1 when it equalled their LP just before | `LpUpdate`, `Damage` | S1 | 9, 10 |
| K3 | `<key><op><key>` | compare two per-duel keys (`monsters==normalmon`) | `DuelStats` | S1 | 3 |
| K4 | `vs:<id>[,<id>]`, `partner:<id>`, `boss` | the opponent (tag: the lead) / your tag partner / the duel is a circuit's final match | `DuelContext` (+ a `Boss` field) | S1 (`boss`: S2) | many |
| K5 | `finisher:<card>`, `played:<card>`, `used:<card>`, `used-or-played:<card>` | the finishing card / your plays this duel / your `Chaining`s of that card from any place (a hand effect counts) / their sum. `<card>` is `sig:<character>`, `code:<n>` or `card:<exact name>`, resolved once at load to a base code; unknown is a parse problem | `DuelTally.FinisherCode`, `DuelStats.Plays`, a new per-code `Chaining` table | S1 (`used:` S2) | 5-8, 22 |
| K6 | `seen:<key>`, `found:<id>`; pool gates `hint:`, `found:`, `unfound:` | `Profile.Seen` holds the key / that secret is found | `Seen`, `CareerStats.Earned` | S1 | many |
| K7 | deck checks: `decksize` (key), `boxdeck`, `starterdeck`, `decksigs` (key), `deckage` (key), `tpack` | main deck count / equals a `starters.txt` or `structure.txt` main deck (multiset, base codes) / equals the save's starter (derived from `CopySource.Starter`) / distinct rival signatures in main + Extra / shop year minus the newest first printing in the main deck / a card printed in today's Tournament Pack set | `DuelContext.MainDeck` + new `ExtraDeck`, card data | S1 (`decksize`); S2 (the rest but `tpack`); S5 (`tpack`) | 14, 19, 27, 33, 34, 37 |
| K8 | `mirror` (key) | multiset intersection of your main deck and theirs | new `DuelContext.TheirMain` | S2 | 20 |
| K9 | `choosesecond` (flag) | you won the coin toss and chose to go second (Road toss boons and best-of-three tosses included) | new `DuelContext.TossChoice`, set in Unity | S2 | 23 |
| K10 | `gemfinish` (flag) | the collection holds a grade-10 slab of the finisher's base code | collection | S2 | 21 |
| K11 | new counters | `sinceconcede` (losses since the last concession; a concession sets 0; a quit changes nothing), `assists`, `choosesecondwins`, `deckrun` (the Scorebook's waiting key, rules in 25). `partner.<id>` reads the existing `careerpartner` | Scorebook | S2 | 2, 18, 23, 25, 26 |
| K12 | `ngplus` (flag) | `Profile.Cycle >= 1` | `Profile` | S2 | 27 |
| K13 | calendar flags | Stage 1: `on:<weekday>`, `day.duels`, `firsttry` (no `MatchWins` and no loss streak at this match key), `scouted` (this opponent's Scout report opened today: a click hook and a day log). Stage 2: `week.windays`, `bigevent`, and K7's `tpack` | calendar | S4 (Stage 1), S5 (Stage 2) | 30-39 |
| K14 | scope `event`, `need: event:<name>` | checked when a screen raises the event: `bell` (7.4), `lessonagain` (each lesson's pass count reached 2), `shopbuy:pick`, `postcard` | new `Secrets.Raise(profile, name, calendar)` | S3 (`bell`, `lessonagain`); S4 (`shopbuy:pick`, `postcard`) | 28-30, 32 |

Not needed: a real-world clock, a random roll, or any check on a CPU's settings. Old Timers' Night (40) needs no event:
it is checked when its fourth gate secret is found.

### 8.3 Other plumbing, by stage

- **S1 (with the first cut):**
  - Hidden listing, "Found N", the Back pages line (the Scorebook's `Listed`, `FoundSecrets`).
  - The `keepsake:<card>` reward: through `GiveKeepsake`, id `secret:<secret id>`; `Keepsakes.ValidId` learns the prefix;
    the Sell desk, the van, trades, the Ante and the Grading Desk refuse it with its own text, "A keepsake from a friend:
    not for sale." (today `SellRefusal` falls back to Gus's text).
  - Pool keys `hint:`, `found:`, `unfound:` in `ShopVoice` (shop.txt and alley-voice.txt).
  - The story trigger `secretfirst` (1.4) beside `accomplish:<id>`.
  - `DuelContext.LostRun`, set in every result branch before the record (K1).
  - Unity: the seal in the results tray, the "Found" unlock card, the Back pages line, the scene queue.
  - Hidden spreads: not counted in the sealed spine's "+N more later" until open.
  - UI hint strings with a speaker prefix: the results' finisher chip (9), the Scorebook Records row (24).
  - F12 Secrets page and `--secrets-test` (8.4).
- **S2:** the rest of K4, K5, K7 and K8-K12; reward kinds `back:` and `mat:` (owned while the secret is found, worn
  through the existing back and mat slots, looks declared as `look: <id> | back|mat | <look words>` using existing
  motifs only); `recipe:<deck>` (a Recipe Book entry kept as `secretrecipe:<deck>` in `Profile.Unlocks`; the Recipe
  Book today lists circuit seats only, so it gains a "Gifts" section for entries outside circuits, and `DeckAccess`
  learns to lend them at the loaner's half pay); the dry spell (5.3) and the `kit-nudge` hook; UI strings for 2 and 25.
- **S3:** the `event` scope and `Secrets.Raise`; the bell (7.4); a pass count per lesson (`lessonpass <id> <n>`).
- **S4:** calendar Stage 1 flags; the Bryony guest (profile; guests.txt `unlock: secret:<id>` (a new case in
  `Guests.Meets`), `hidden: yes`, `rate: rematch`); the calendar target `guest:<id>` (a change to `CALENDAR-SPEC` 4.1);
  pool gate `on: <weekday>`; the Scout click hook and day log; the shop's Pick purchase and the Road postcard hooks.
- **S5:** calendar Stage 2 keys; the Old Timers' Night Tag Cup with `hidden:` and `rate:` in circuits.txt (4.7).

### 8.4 Checks

- `--secrets-test`: every `hidden:` entry parses; every `card:` name resolves (Mystical Elf, Sabersaurus, Kuriboh); every
  scene, poster, title, look, guest, recipe deck and event exists; no `dp:`; each secret fires on a hand-built
  `DuelStats` + `DuelContext` fixture and fails on its near miss (2 LP; 59 cards; 19 shared cards...); found-once holds
  across save, reload and New Game+; `rate: rematch` content records `FirstWin = false` and pays `RepeatWinDp`.
- `--texts-check`: every `hint:` pool names a real secret; density at most 1 in 4 eligible lines; no hint gated earlier
  than its secret is possible.
- `--arbitrage`: no new source; the two `rate: rematch` contents pay the rematch rate from the first win.
- **Real-duel checks** for the card secrets whose attribution is "near exact": Patience Is a Weapon (Wave-Motion
  Cannon's damage credited to it), Top of the Deck (Kuriboh's hand effect seen as `used:`), Still Starts, The Keychain.
- **The F12 panel** (dev only) gets a **Secrets** page: every secret with its state, "Find" (marks it found and runs
  its rewards), "Forget", "Raise event" for K14, and the existing `-weekday` override. An app check `-secretscheck`
  finds three by scripted wins (INFERRED: as `-campaigncheck` does) and screenshots the seal, the card and the rows.

### 8.5 Save lines (old saves load; an older build ignores them)

- Found: the Scorebook's own `acc <id> 1 <date> 0`. Nothing new.
- Counters: `career sinceconcede <n>`, `career assists <n>`, `career choosesecondwins <n>`, `career deckrun <n>`.
- `lessonpass <lesson id> <n>`: passes per lesson (an old save's `lesson:<id>` Seen flag counts as 1).
- `secretlog <day> <kind> <arg>`: today's logs for K13 (`scout <character>`), today's only.
- `secretdry <duels at last find> <day at last find> <nudges>`: the dry spell.
- Keepsakes: the existing copy field (`secret:<id>`). Recipe and guest: `Profile.Unlocks` entries. Worn back and mat:
  the existing slots' lines.
- A default secrets state writes nothing, so a save with no secrets re-saves byte-identical.

## 9. Stages, first cut, risks

### 9.1 The five stages

| Stage | When | Secrets | Count |
|---|---|---|---|
| **S1. Core** | right after the Scorebook, no calendar | 1, 3, 4, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 24 | 14 |
| **S2. Deck checks, counters, looks, recipe, dry spell** | no calendar | 2, 5, 6, 17, 18, 19, 20, 21, 22, 23, 25, 26, 27 | 13 |
| **S3. Screen events** | no calendar | 28, 29 | 2 |
| **S4. Calendar Stage 1, the hidden guest** | after calendar Stage 1 | 30, 31, 32, 33, 34, 35, 36, 38 | 8 |
| **S5. Calendar Stage 2, the Tag Cup event** | after calendar Stage 2 | 37, 39, 40 | 3 |

### 9.2 The first cut: S1 (14 secrets)

Second Cup (1), Plain Truth (3), Fortress Patience (4), The Keychain (7), Patience Is a Weapon (8), Exact Change (9), One
to Spare (10), Stubborn (11), Thousand Cuts (12), The First Page (13), Sixty Cards (14), The Last Line (15), Four Hours
(16), Overkill (24).

Every one is possible in the Beginner band except The Last Line (Tag Night and Wren, mid bands) and Four Hours (Wren, the
Advanced band). It holds two whole chains (A and B), the tutorial reveal, seven named characters, a hidden Album spread,
and two real prizes (the Mystical Elf keepsake, a Card Token). First Dragon (5) and Top of the Deck (22) moved to S2:
one needs the `boss` flag, the other `used:` and the post-game. Content for S1: about 12 scenes, 10 lines, 5 posters,
5 titles, 1 spread.

The S1 plumbing in full: K1 (with `DuelContext.LostRun`), K2, K3, K4 (`vs:`, `partner:`), K5 (`finisher:`, `played:`),
K6 with the three pool keys, K7's `decksize`; the `keepsake:` reward with the `secret:` prefix and refusal texts; the
`secretfirst` trigger; hidden spreads off the spine count; the Unity seal, unlock card and Back pages line; two UI hint
strings; the F12 page and `--secrets-test`.

### 9.3 Risks

1. **Too hidden: nobody finds anything.** Ruled: the tutorial secret is near-certain once a player loses; 15 primary
   hints are lines players already read; from S2, the dry-spell net guarantees a fresh hint after 25 duels. Measure in
   playtests: secrets found by hour 5 (target: 3 or more).
2. **Spoiled by the files.** The data is plain text. Ruled: accept (owner decision 8).
3. **Card checks miscount.** Finisher attribution is "near exact". Ruled: base codes; `card:` names resolve at load and
   fail the check if unknown; real-duel checks for the four card secrets (8.4).
4. **Play-warping.** Ruled in 6.4: no secret pays DP, each is once.
5. **Story fit.** The scorebook chain builds on the existing four-hour final; the Narrative Designer keeps every detail
   the shop's own and leaves the existing "Gus has hated this card since 2005" line unexplained (owner decision 9).
6. **Content load.** About 23 scenes, 22 lines, 10 posters, 12 titles, 5 looks, 2 spreads, a profile and a Tag Cup in
   all; S1 needs about a third.
7. **The calendar slips.** S4 and S5 wait; S1-S3 don't need it.

## 10. Owner decisions (recommendation first; the default I assumed is the first option)

1. **Loss runs (1, 11):** count any loss, conceded included / natural losses only. Default: any loss (near-certain
   tutorial, no second streak store).
2. **Content a secret opens** (Bryony, Old Timers' Night) records wins as rematches from the first, no prize / normal
   first-win rates. Default: the first.
3. **Keepsakes and set completion:** count them, as Gus's and the Road's do / exclude keepsakes from `CheckSets`.
   Default: count them.
4. **Bryony's weekday gate:** her unwon duel Mondays only, rematches any day, as the calendar rules everything / every
   duel Mondays only (an exception written into `CALENDAR-SPEC`). Default: the first.
5. **Old saves:** no secret granted on load / grant the state-based ones the save already shows. Default: the first.
6. **Kit's Swordsoul recipe:** after Road Rank 10, with Recipe Book "Gifts" work / drop it for a scene and a card back.
   Default: the first.
7. **Where event secrets show:** the "Over a career" group / a fifth "Around the shop" group. Default: the first.
8. **The data files:** plain text like every campaign file / hide `hidden:` entries. Default: plain text.
9. **The scorebook chain's canon:** the shop's own first final (Gus, Wren, Ines keeping score) as written here / a
   different backstory from the Narrative Designer. Default: the first.
10. **Old Timers' Night:** a gentle nostalgia cup with the old decks at full CPU strength / seat stronger existing
    decks. Default: the first.
11. **Spend gates (19, 21, 30):** accept, each is one purchase or entry / remove them. Default: accept.
12. **The bell:** a new bell drawn in code on the alley screen (7.4) / retarget Ring the Bell to an existing element.
    Default: the new bell.

## 11. Not verified

- Nothing was built or run.
- Card codes for Mystical Elf and Sabersaurus are referenced by name; `--secrets-test` must resolve them. (The check
  found Sabersaurus 37265642 in `dinosaurs-rage.ydk`; Kuriboh 40640057 is confirmed.) Mystical Elf's set and rarity
  were not checked.
- Whether `firstloss` fires on a conceded loss (1.4 relies on any later revenge win, so it works either way).
- When the Grading Desk opens (21).
- Whether the card view shows a card's first printing year (33's hint names "ten years"; without it the player guesses
  from the shop shelves).
- That `DuelTally` credits Wave-Motion Cannon's damage to it in a real duel (8).
- Whether `LossStreaks` is written by Library, Ladder and alley results (K1 reads whatever is there).
- Tournament Pack contents (37).
- The Old Timers' pairs' Hollis deck name and that each pair is legal as a Tag Cup seat.
- The alley screen's free space top-left for the bell (7.4); the UI Designer places it exactly.
- The seal, pencil and bell-swing sounds are new assets; audio is never heard in checks.

## 12. Revision notes (2026-12-01)

What changed, by finding of `SECRETS-REALITY-CHECK-2026-12-01.md` and the coordinator's rulings:

- **B1, first cut facts.** First Dragon (5) now reads a circuit's final match (`boss`, S2) instead of post-game modes;
  its echo footer waits for Ryo's gift. Top of the Deck (22) accepts `used:` (Kuriboh's hand effect) and moved to the
  post-game group and S2. Both left the cut; Plain Truth (3) and Stubborn (11) came in. The First Page (13, formerly Ask
  About 2005) has a hint that names the act ("beat me yourself"). Thousand Cuts' (12) hint is a footer line in Hollis's
  voice; his `intro:` is untouched.
- **B2, first-cut plumbing.** Listed in full in 9.2 and 8.3 (S1): `used:` waits for S2 with 22; the cut has `keepsake:`
  with the `secret:` prefix and texts, the pool keys, `secretfirst`, `DuelContext.LostRun`, the Unity seal and card.
- **The "2005" chain (content ruling).** Rewritten as the shop's own story on the existing canon: Gus lost the shop's
  first final to Wren after four hours, by running out of cards; Ines kept score in the exercise book that became the
  scorebook. No Blue-Eyes, no Thousand-Eyes Restrict, no Idol anywhere in it. The acts are now "beat Gus after Ines",
  "beat Ines with sixty cards" and "win the Ines and Gus tag with Wren as partner". The keepsake is Mystical Elf, "the
  last card he drew". Secret 15 was renamed from Both Doors, which repeated the finale's line.
- **S1, the bell.** Kept as a secret, with the new element specified exactly (7.4); the hint now matches the finale's
  own words (the bell from over the shop door) and is Gus's, not Baz's.
- **S2, Dot.** Renamed **Bryony Tumbrel**; look and voice in 4.6.
- **S3, S4, the guest's pay and days.** `rate: rematch` records `FirstWin = false`; her unwon duel is Monday-gated and
  rematches are not, matching the calendar. `CALENDAR-SPEC` gains only the `guest:<id>` target.
- **S5.** Keepsakes count toward sets (6.3, decision 3).
- **S6.** Kit is they/them throughout.
- **S7.** See the chain above.
- **S8.** Kit's recipe gated on `seen:kit-own-deck`; the Recipe Book "Gifts" and `DeckAccess` work is in 8.3.
- **S9.** Old Timers' Night is called a gentle nostalgia cup, with its ratings, its keys, zeroed prize, tokens and
  champion rate, the migration check and the `ngplus:` answer (4.7).
- **S10.** Card backs use existing back motifs only (grid, stamp-ring, ticket-punch, dotted-line).
- **S11.** 37 and 39 are S5 (calendar Stage 2). Plain Truth uses `extrakinds==0`, a Scorebook key, not the calendar's
  `extra`.
- **S12, Second Cup and Stubborn.** Any loss counts (decision 1).
- **Other facts.** Mirror Match's hint moved from a scouting footer that doesn't exist to a Kit footer. Homework's
  `scouted` is a click hook on the versus screen's Scout button plus a day log. Twice, On Purpose gets a per-lesson pass
  count. The starter is derived from `CopySource.Starter`. Rookie Again is "few", with a hint that says it's a dare.
  Plays It Out says what a quit does. Deck Whisperer defines "in a row" and "unchanged". Ratings changed: Fortress
  Patience, Four Hours and Rookie Again to "few".
- **N1.** The Needs column became a Stage column. **N2.** The spread is restated by band. **N3.** 1.3 now admits three
  one-purchase gates (decision 11). **N4, all-ages.** "Lucky Sevens" (777 LP, Baz "paying sevens") is gone; secret 10
  is **One to Spare** (win with exactly 1 LP), hinted by Ryo, not the alley. 1.3 now bans casino imagery.
- **Franchise re-scan.** All 40 names, lines and backstories re-read. Besides the 2005 chain, nothing echoes a franchise
  character, quote or plot: the other secrets are about this game's own cast, its gift cards as the game describes them,
  and generic duel feats. "Mirror Match" and "Overkill" are generic game words. The one card pairing that could read as
  a famous match-up (a dragon finisher against a rival) is First Dragon, which is Ryo's own story with Ryo's own card.
- **Kept against the check's advice:** none of substance. Two small calls: Stubborn keeps "any loss" even though five
  concessions make it cheap (a title only; one rule for both loss-run secrets beats a second streak store); and Ring the
  Bell keeps a new screen element rather than a retarget, as the check itself recommended.
