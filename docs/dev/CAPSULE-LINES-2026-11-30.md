# Gus's Time Capsule: lines (Narrative Designer, 2026-11-30)

Words for [CAPSULE-CONCEPT-2026-11-30.md](CAPSULE-CONCEPT-2026-11-30.md) (JAK-25), sections 1, 5, 7 and the Narrative
questions of section 12. Nothing here is in the game yet and the owner has not confirmed the wording. Original
characters only, all-ages, no card text, no real events. Character ids as in `personalities/`. The code wins. Every
line is counted against its limit: scene lines 105 (the `story.txt` header), seat lines 100, status lines 90.

## Flags

1. **Boxes are the Level pass's** (`CAPSULE-LEVEL-2026-11-30.md` section 1): c2002, c2004, c2007, c2008, c2010, c2012,
   c2017, c2020. Fewer than eight may ship, so no line counts the boxes and every box note stands alone. None covers
   2005.
2. **First box.** Gus's first opened box is the first set, sold in 2002 (`spreads.txt:64-69`, `story.txt:99`), and
   c2002 holds that set. The premise is: he opened his first box in a night and regretted it; from then on a second
   box of each year's sets stayed shut, that first year included. Owner: this makes a second, unopened 2002 box canon.
3. **"Back room" is Hollis's now** (`story.txt:687`, the Library). The boxes sit on its bottom shelf under the
   binders; the back table is Gus's. The scene says so in its first lines.
4. **Cast.** Upstairs people only: Brask, Ines, Tink, Vera, Kit, Odile, Hollis, `rookie-ryo`. No alley regulars (Gus
   never goes down; Penny's `Upstairs` lines are alley-only, `story.txt:1171`) and no Ilse (a guest only after Every
   Era).
5. **Triggers.** The unlock scene needs none: `when: library`, `after: library-opens`, filed after `library-opens`.
   Only the closing scene needs a new one, `capsuleall` (`Story.cs` and `CampaignTest.TriggerOk`).
6. **Corkboard order.** Ilse's gold card is up top until `gift-ilse` moves it under the player's row
   (`story.txt:968-972`); Gus's sits under hers (`:538`, `:632`). R5a/R5b say nothing about Gus's card, so they hold
   after Every Era too.
7. **Box notes run to about 200 characters** (limit assumed for the label screen). UI pass: confirm the label can hold
   that, or I cut each note to its first two sentences.
8. **Neutral style.** Seats play with neutral style settings. No seat or Gus line promises a way of playing; the Gus
   and Vera lines say "holds either way" in section 5. Gus may say what he believes, never what he is about to do.
9. **Nothing pulled is loot.** The old "special pull" line is gone; R3c enjoys an old card as a memory only. The old
   same-box-same-night refusal is gone too (no such limit).
10. **Kit's seat** (K) brushes Kit's lost-card arc (Road, postcards 3-5). It only hints; Kit never names the card.
11. **Naming:** "grade" collides with Odile's slab grades; I propose "tape" (section 8). Owner call.

## 1. The premise, checked against canon

**Why.** Gus hates spending cards (`old-gus.profile:1`; "Waste not, kid." is `:22`). He opened his first box, the
first set, in one night and couldn't name half of it by Sunday. So a second box of each year's sets stayed shut, that
first year included. Some years he cracked; a few survive. They sit on the bottom shelf of the back room, under
Hollis's binders, each in a shop bag with a strip of masking tape and the years in Gus's hand. "Hollis kept the lists.
I kept the boxes." The mode is the first time anyone cuts a tape: the one thing a champion's collection can't buy is a
box nobody opened.
**Lines it must agree with:**
- `story.txt:99` old-gus: "{card}, out of the first booster box I ever opened. Two bucks a pack, back then." and
  `spreads.txt:64-69` ("Gus's First Box", the first set, 2002). That box was opened; c2002 is a second box of the same
  sets, never opened. No line says the first box was kept.
- `story.txt:346` old-gus: "A champion's album shouldn't look like it came out of my back room." (he calls it his;
  `:687` is Hollis's. Both stand: Gus owns the shelf, Hollis owns the binders.)
- `story.txt:1268` nocturne: "Your Gus set this table up in 2004. He folded it in 2005, after one bad night."
  (untouched: no line mentions the table, the night or 2005.)
- `story.txt:538`, `:632`, `:968-972`: the corkboard order. R5 stays inside it.
- `old-gus.profile`: lose line "Don't tell Ines."; intro "Back in my day we didn't attack. We waited." (the intro is a
  belief, never repeated as a promise; the lose line is reused once, G3.)
**Clash found:** none that blocks it. The soft spots are flags 2 and 3.

## 2. The unlock scene

Plays once, when the Format Library opens, in the back room, after `library-opens`.
```
scene: capsule-unlock
when: library
after: library-opens
place: back-room
-: Under Hollis's binders, the bottom shelf holds a row of boxes in shop bags, each with a strip of tape.
old-gus: Hollis kept the lists. I kept those. A second box of every year's sets, bought and never opened.
hollis: He considers the tape a filing system.
old-gus: First box I opened in a night. By Sunday I couldn't name half. After that, one stayed shut.
old-gus: Some years I cracked. A few made it. Nobody's seen inside those in a long time.
old-gus: Nothing in the case you don't own, I said. You don't own these. Nobody does.
old-gus: Each box has a few capsules marked. Pay for a seat, I cut the tape, you open twelve packs.
old-gus: Build from that. Five rounds at my back table. Win or lose, it goes back in the box.
hollis: He is spending something, for once. I should like that minuted.
old-gus: Not spending if it comes back. Read the label first, kid. I wrote them myself.
```

## 3. Box notes

Gus's voice, shown on the box's label. Each note stands alone, so any box can ship without the others; none names a
year, a count of boxes or another box. Limit assumed: 200 characters (flag 7). `keep if` says when the note still fits
the Level pass's description of the piles.
- **c2002** (177). "My first box came out of these sets. I opened it in a night and couldn't name half of it. Brask
  came in every Saturday for the big monsters, and left with the same eleven cards."
  `keep if`: vanilla beatdown: fits; if the box's piles change, swap the second sentence first.
- **c2004** (165). "Monsters started doing things, and every kid built around the one trick they'd found. Beatdown
  with a surprise in it. Somebody always played the same surprise twice."
  `keep if`: effect beatdown: fits; if the box's piles change, swap the second sentence first.
- **c2007** (155). "Real removal showed up and games slowed down for the first time. Kids learned to keep a trap back.
  Hollis said it was the first year a deck could be wrong."
  `keep if`: real S/T removal: fits; if the box's piles change, swap the second sentence first.
- **c2008** (154). "Small monsters that needed a partner, and half the shop asked if it was cheating. Nobody explained
  it the same way twice. I wrote the rule on the counter."
  `keep if`: first Tuners: fits; if the box's piles change, swap the second sentence first.
- **c2010** (147). "Everybody had one of the big new monsters and summoned it the moment they could. Fast, loud, and a
  lot of counting levels out loud across the shop."
  `keep if`: Synchro beatdown: fits; if the box's piles change, swap the second sentence first.
- **c2012** (144). "Two monsters of the same level stacked, and out came something bigger. Kids kept their stacks in
  rubber bands. We lost a table leg to the noise."
  `keep if`: rank-4 Xyz: fits; if the box's piles change, swap the second sentence first.
- **c2017** (139). "Monsters with arrows that pointed at the next monster. Kids drew the arrows on napkins to plan.
  Games ended before I'd refilled the coffee."
  `keep if`: Link piles: fits; if the box's piles change, swap the second sentence first.
- **c2020** (141). "Everybody played a piece of something: a few cards from one deck, a few from another, none
  finished. Ryo's notebook has a page of half-decks."
  `keep if`: archetype fragments: fits; if the box's piles change, swap the second sentence first.

## 4. Who sits at the table

A capsule has five rounds against five different regulars, drawn without repeat; any regular can sit at any box. At
Tape 3 and up, round 5 is Gus (section 5); below that it is a fifth regular. Every line below works at any box, after
either result, and promises no way of playing. The roster is the eight below; the Level pass may add more.
| Id | Who | Shows | Line | Len |
|---|---|---|---|---|
| B-o | Brask | seat | Fall in, soldier! Same box for both of us. No spares! | 53 |
| B-c | Brask | seat | Good fight. Now put it back in the box, soldier. Eyes front. | 60 |
| I-o | Ines | seat | Same box as you. I counted my copies before I sat down. Gus never would. | 72 |
| I-c | Ines | seat | Tell Gus I put every card back. He'll check, and he'll lose count. | 66 |
| T-o | Tink | seat | Look at all these parts! Nobody lose a gear before turn three! | 62 |
| T-c | Tink | seat | Fun game! Every little bit goes back in the box. I counted the gears. | 69 |
| V-o | Vera | seat | Same cards for both of us? Good. Show me what you built. | 56 |
| V-c | Vera | seat | Fine. That was a good one. Come harder next time. Both of us. | 61 |
| K-o | Kit | seat | No spares tonight, partner. Same box, and every card on the table is fair. | 74 |
| K-c | Kit | seat | It all goes back in the box. First time I've liked hearing that. | 64 |
| O-o | Odile | seat | Twelve packs, nothing to grade. I'll allow it. | 46 |
| O-c | Odile | seat | Honest wear. Shut the box properly. | 35 |
| H-o | Hollis | seat | Every card on this table comes from the same few sets. How refreshing. | 70 |
| H-c | Hollis | seat | A well-built pile, whichever way it went. Do close the lid properly. | 68 |
| R-o | Ryo | seat | Same box as you? Okay! I wrote down what I pulled, every pack! | 62 |
| R-c | Ryo | seat | That's going in my notebook! Page one! Then it goes in the box! | 63 |
Id key: letter = Brask, Ines, Tink, Vera, Kit, Odile, Hollis, Ryo (`rookie-ryo`); o = opening, c = closing.

## 5. Gus's own seat (Round 5, Tape 3 and up)

Gus plays the box's strongest pile that leaves the player a fair chance, with neutral style settings. His lines say
what he believes or what happened, never how he is about to play, so all three hold either way. G3 reuses the
profile's "Don't tell Ines." so it stays rare.
| Id | Who | Shows | Line | Len |
|---|---|---|---|---|
| G1 | Gus | seat | Round five's mine. Same box as yours. I kept my hands off it longer, that's all. | 80 |
| G2 | Gus | win | Good game, kid. Same box, same cards. Every one of them goes back in anyway. | 76 |
| G3 | Gus | loss | Beat the old man with the old man's own box. Back it goes. Don't tell Ines. | 75 |

## 6. The lines the rules need

Status lines (limit 90) show as `Gus: <line>` in the status bar or under his portrait. `{era}` counts 9 characters,
`{stars}` 1, `{price}` 6. Nothing here celebrates a pull as a prize.
| Id | Who | Shows | Line | Len |
|---|---|---|---|---|
| R1a | Gus | end | That's the lot. Back in the box, kid, same as every other night. | 64 |
| R1b | Gus | end | All of it goes back in the box. It never was yours, which is the fun. | 69 |
| R2a | Gus | label | {era} box. {stars} stars by my reckoning. Tape's still on. | 58 |
| R2b | Gus | label | {era}. Twelve packs, one shot. I call it {stars} stars. Seat is {price}. | 72 |
| R3a | Gus | pack 1 | Tape's off. That smell's the year. Open it slow, kid. | 53 |
| R3b | Gus | pack 1 | First pack. I haven't seen the inside of this since I taped it. | 63 |
| R3c | Gus | old card | Haven't seen that one in years. Have a look, then it goes back. | 63 |
| R4a | Gus | 0-5 | Oh for five. The box forgives it, so do I. Go again. | 52 |
| R4b | Gus | 3-2 | Three and two. That's a real deck, kid. The box says so. | 56 |
| R4c | Gus | 5-0 | Five and oh. Hand me the pin and your list. | 43 |
| R5a | Gus | pin | Pinned in your row. The Duchess's gold card's still up top. Her way, your box's way. | 84 |
| R5b | Gus | pin | Pinned in your row, and the Duchess's card is right under it now. | 65 |
| R6a | Gus | frame | That one needs a frame. Hold still while I find the nail. | 57 |
| R6b | Gus | frame | Framed and hung. The glass is cheap. The list isn't. | 52 |
| R7a | Gus | free | Short today? Sit. The seat's free. The cards come back, so I lose nothing. | 74 |
| R7b | Gus | free | Put your wallet away. Nothing leaves this box, so nothing's owed. | 65 |
Where: end = capsule over; label = the box label before paying; pack 1 = first pack opens; old card = the reveal shows
a card the Level pass tags as notable (display only, no cheer); pin = 5-0 pinned (R5a until `gift-ilse`, R5b after);
frame = buying the frame; free = seat free when under the entry price.

### The shelf (2-3 labelled capsules a box; finish all five rounds to retire one and bring a new one)

| Id | Who | Shows | Line | Len |
|---|---|---|---|---|
| H1a | Gus | choose | Pick a label, kid. They're taped the same. Only my handwriting differs. | 71 |
| H1b | Gus | choose | That one? Fine. I'll cut the tape once you've paid. | 51 |
| H2a | Gus | label | Stars rate the pile, not your odds. I seat you to match what's in it. | 69 |
| H2b | Gus | label | Four stars is a strong pile, not an easy night. The seats are set to match. | 75 |
| H3a | Gus | leave | Leaving it? It goes back on the shelf as it was. No refund, kid. | 64 |
| H3b | Gus | leave | Walk out and it keeps. Same packs, same tape. The seat money stays with me. | 75 |
| H4a | Gus | return | That one again? Still waiting where you left it. | 48 |
| H4b | Gus | return | Back for that one. Same pile as you left it. I didn't touch it. | 63 |
Where: choose = picking a label; label = the note under the stars; leave = quitting a capsule mid-run; return =
picking a left capsule again. The H2 lines are the stars' small print: they must sit next to the stars.

## 7. A light arc across capsules

Four marks, driven by the saved capsule counter and the Log. Gus never lectures; each mark changes one habit.
- **1st capsule.** He states the rule and nothing else. Guarded.
  "House rule, kid. It goes in the box. Ask me why some other night." (65)
- **5th.** He tells why he kept the boxes.
  "First box I ever opened, I couldn't name three cards of it by Sunday. So I started keeping one shut." (100)
- **20th.** He stops reading the label and asks what you are building.
  "Skip the label. You know the year better than the tape does. What are you building?" (83)
- **First 5-0 in every box on the shelf.** He ends the mode: he lets you keep one box shut of your own.
  "Write the year on the tape yourself. Buy it. Don't open it. That's the whole secret." (84)
The last mark can be a short scene, `capsule-complete`, `when: capsuleall` (new; fires on the first 5-0 that completes
the set of boxes on the shelf at that time). Optional keepsake: one empty, labelled box on the corkboard shelf; no DP,
no card.
```
scene: capsule-complete
when: capsuleall
place: back-room
-: A row of lists hangs on the wall. Gus turns the last one square with his thumb.
old-gus: Every box on that shelf, and a five and oh out of each. I never managed that.
old-gus: The Duchess played her own way. You played the box's, every time, and won.
old-gus: Here. An empty box and a roll of tape. Pick this year's, and keep it shut. Waste not, kid.
```
If the owner declines `capsuleall`, the table's last sample line is enough.

## 8. Naming

- **Capsule.** The mode, and one labelled capsule on a box's shelf: "Gus's Time Capsule", "pick a capsule". No clash
  in `campaign/*.txt` (a card name in `ocg-imports.txt:389` only).
- **Box.** One era's box: "Box of {era}". The shop sells boxes (`BoosterBox`); say "Gus's box". Never "buy a box".
- **Label / shelf.** "Read the label", "back on the shelf". The Album spreads already have "a shelf of them"
  (`story.txt:369`); keep "shelf" to the capsule list.
- **Packs / pile.** "Your 12 packs", then "your pile" in Gus's mouth. Avoid "pool": the Library says "card pool" for
  cups and the data files use `pool:`.
- **Round.** "Round 3 of 5". Every Era and Locals use it too; harmless, same meaning.
- **Tape 0-4.** The ladder of added rules (concept's Grade). Recommendation to the owner. "Grade" is Odile's slab
  grade (1-10, `spreads.txt:22`). "Rung" is the Ladder, "Rank" the Road.
- **Stars.** Pile strength, 1-5. Same word as `DeckStrength` stars; say "stars for this pile" so players don't read
  them as odds.
- **Entry.** What you pay. Same as Locals' entry; fine.
- **Pin / frame.** Corkboard pin; paid frame. Gus already hangs frames (`story.txt:288`); reuse the word.
- **Log.** The Capsule Log. No clash.
**Avoid on screen:** sealed (Album: not yet in the shop), draft (the owner's pending sealed-draft design), pool,
grade, stake, ante, prize, reward, win (of cards), loot, vault, par, lap, Elo (all internal). Say "taped", "shut",
"unopened" for the unopened state.
