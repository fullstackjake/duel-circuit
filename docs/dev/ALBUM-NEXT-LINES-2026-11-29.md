# The Album, next tickets: lines (Narrative Designer, 2026-11-29)

Every line asked for by [ALBUM-NEXT-DESIGN](ALBUM-NEXT-DESIGN-2026-11-29.md) section 8 (JAK-40 to JAK-43), plus the plain
interface words it lists in sections 1.5, 3.2-3.4 and 7. Prices and the paid parts follow
[ALBUM-NEXT-ECONOMY](ALBUM-NEXT-ECONOMY-2026-11-29.md); where the two pages differ (stands or case pages, a plate menu or
typed plates, Road cards sellable or keepsakes), each line is written to work both ways, or the variants are given.

Voice sources: `campaign/story.txt` (`album-gift`, `first-set`, the gift and bond scenes, `held-card`), `campaign/van.txt`,
`campaign/alley-voice.txt`, the Grading Desk and Album screens' existing lines, and `personalities/old-gus`, `odile`,
`hollis`, `rookie-ryo`, `vera`, `kit`, `moth`, `power-patron` (Orvel). Original characters only, all-ages, no card is named
anywhere a player hasn't earned it, no line promises DP, and no line asks the player to spend.

Design only: no other file was changed. The code wins.

## 0. How to read this page

- **Scenes** are ready to paste into `campaign/story.txt` in its format (`scene:`, `when:`, optional `place:`,
  `speaker: text`). A `#` comment above each block says where it goes. Lines stay under 105 characters.
- **Status lines** show in the Album's status line as `<Speaker>: <line>`, like the existing `Say("Gus", ...)` and
  `SayOdile(...)`. Their ids are proposals in the existing Seen-key style (`album-tip:sets` is today's): `album-tip:*` for
  first visits, `albumstamp:<stamp id>` for a stamp's landing line, `album-buy:*` after a purchase.
- **UI words** (sections 1.4, 6, 7) are plain interface text, no character voice, no jokes. The UI Designer owns their
  final layout; the words are here so nothing ships with a placeholder.
- **[CARD]** marks Gus's keepsake card, which the build picks. Nothing else here names a card.
- Character ids as in `personalities/`: Gus is `old-gus`, Ryo is `rookie-ryo`, Orvel is `power-patron`.

### New triggers (each needs code in `Story.cs` and a whitelist entry in `CampaignTest.TriggerOk`)

| Trigger | Status | Fires | Used by |
|---|---|---|---|
| `albumcover:<cover id>` | **NEW** (named by the design, 2.2) | The next Album open after a stamp that pays an earned cover is recorded, at most 2 per open | 7 cover scenes (3.2) |
| `albumcovers` | **NEW** (the design calls it `album-covers`; renamed because no trigger word has a hyphen today, and the scene keeps the id `album-covers`) | The first Album open after `LibraryOpen` | `album-covers` (3.3) |
| `albumstamp:<stamp id>` | **NEW** (not in the design) | The next Album open after that stamp is recorded, before the Album opens | `album-gus-card` (5.2), on `albumstamp:gus-last-page` |
| `firstspread:<spread id>` | **NEW** (not in the design) | Once per save: the next Album open after the first counted spread finishes (not First Pages, not the Road), with that spread's id | 7 first-spread scenes (4.3), one per spread that can be first |

Why the two extra families: the design gives the keepsake scene an id but no trigger ("`albumcover:`-style"), and its
first-spread scene has "the first spread's curator" as a speaker, which story.txt can't express. `albumstamp:` is the
general form (the keepsake uses one id of it; later stamps could use more). `firstspread:` passes the spread id so each
curator gets their own scene; it fires once, for whichever spread is finished first.

**One wiring note, not a line:** don't gate the cover scenes with `after: album-gift`. A failed gate skips a scene for
good (story.txt's header). Instead, fire `albumcover:`, `albumcovers`, `albumstamp:` and `firstspread:` only on an open
where `album-gift` has been seen or plays first in the same batch, so an old save's first open plays Gus handing over
the album before he hands over a new cover for it.

---

## 1. JAK-40: the front page and the slab case

### 1.1 Status lines

| # | Id | Speaker | Trigger | Line |
|---|---|---|---|---|
| 1 | `album-tip:front` | Gus | The first time the Front tab shows (once per save) | Up front's for showing off. Put the ones you'd show a stranger across the counter. |
| 2 | `album-tip:picks` | Odile | The Front tab shows while every slot is still Odile's pick (each open, until the first card is placed) | Until you choose, I've put up your most valuable copies. Worth and favorite aren't the same column. |
| 3 | `album-tip:case` | Odile | First visit to the slab case with 1+ slabs (once per save) | A slab belongs on a stand, not in a shoebox. These are standing up nicely. |
| 4 | `album-tip:case-empty` | Odile | The slab case with 0 slabs (each visit while 0) | No slabs yet. The stands keep. When something's worth casing, you'll know. |
| 5 | `album-tip:stand-first` | Odile | The player fills a stand themselves for the first time (once per save) | Your pick over mine. Good. It's your shelf, not my ledger. |
| 6a | `album-buy:stand` | Odile | After buying a stand (each buy) | Another stand. Keep it for the cards you'd never sell. |
| 6b | `album-buy:case-page` | Odile | After buying a page of the case (each buy; the economy page's version) | Another page of the case. Keep it for the cards you'd never sell. |
| 7 | `album-buy:plate` | Odile | After engraving or re-engraving a plate (each time) | Brass. It'll outlast the label, the slab, and very likely me. |

Notes:
- Line 2 replaces nothing: the header label "Odile's picks" (section 7) still shows; this is her line under it.
- Line 4 has no buy button beside it and doesn't mention grading fees: the design's "no nudge to spend".
- Lines 6 and 7 come *after* a confirmed buy, so they never sell anything. Line 7 works for a fixed plate menu (the
  design) and for typed text (the economy page).
- Odile's ledger on the case's last page: its words are UI (section 7.2).

### 1.2 Front page and case words (UI)

| Id | Where | Text |
|---|---|---|
| `bookplate.owner` | Bookplate, top | This album belongs to {you} |
| `bookplate.cover` | Bookplate, under the owner line | Cover: {cover name} |
| `bookplate.cover-button` | Bookplate button | Cover |
| `front.header-picks` | Front page header, before your first placed card | Odile's picks |
| `front.tag-pick` | Small tag on a slot or stand Odile filled | Odile's pick |
| `front.place-hint` | Place mode, under the pages | Pick a pocket for {card}. Enter puts it there. Esc goes back. |
| `front.make-hero` / `front.move` / `front.take-off` | Placed pocket's panel buttons | Make hero / Move / Take off |
| `panel.put-front` | Docked panel button | Put on front page |
| `panel.on-front` | Docked panel line | On your front page |
| `panel.on-shelf` | Docked panel line | On the shelf |
| `panel.on-shelf-plate` | Docked panel line | On the shelf, with a plate |
| `case.at-desk` | A stand or well whose copy is at the desk | At the desk · back in {n} duels (1: "back in 1 duel") |
| `case.add-stand` | The control after the last stand (post-game, under 10) | Add a stand |
| `case.engrave` | A stand's panel button | Engrave a plate / Change the plate |

### 1.3 Buy confirms (UI)

Each states what it is, its price, your DP, and that it can't be sold back (design 1.4). No "only", no "now", no timer.

| Id | Text |
|---|---|
| `confirm.stand` | Add a stand to the Champion's shelf for {price} DP? You have {dp} DP. This can't be sold back. |
| `confirm.case-page` | Add a page to the slab case for {price} DP? You have {dp} DP. This can't be sold back. |
| `confirm.plate` | Engrave a brass plate for {card} for {price} DP? You have {dp} DP. This can't be sold back. |
| `confirm.plate-again` | Change this plate's text for {price} DP? The old text is gone. This can't be sold back. |
| `confirm.cover` | Buy the {cover} cover for {price} DP? You have {dp} DP. You'll wear it at once. This can't be sold back. |
| `confirm.short` | (the disabled confirm's second line) You need {short} more DP. |
| `confirm.yes` / `confirm.no` | Buy · {price} DP / Not now |

### 1.4 Missing copies and protection (UI)

| Id | When | Text |
|---|---|---|
| `note.left-front` | Album open clears a front-page slot | {card} left your front page. |
| `note.left-shelf` | Album open clears a stand | {card} left the shelf. |
| `note.left-case` | (case-page version) a slab leaves a case slot | {card} left the slab case. |
| `note.plate-gone` | A plate's copy is gone | The plate for {card} went with it. |
| `note.more` | Several cleared at one open | …and {n} more left the front page and shelf. |
| `sell.on-front` | Sell desk or van confirm, one copy on the front page | It's on your front page. |
| `sell.on-shelf` | Same, on a stand | It's on the shelf. |
| `sell.on-shelf-plate` | Same, on a stand with a plate | It's on the shelf, with a plate. The plate goes with it. |
| `sell.in-case` | (case-page version) | It's in your slab case. |
| `sell.spares-kept` | Sell spares summary, when it skipped shown copies | Kept {n} on your front page or shelf. |
| `orvel.on-front` | Orvel's stake picker, a front-page copy chosen some other way | "That one's on your front page. Take it down first, if you mean it." |
| `orvel.on-shelf` | Same, a shelf copy | "That one's on your shelf. Take it down first, if you mean it." |
| `orvel.on-front-ask` | (economy page's "ask once" version, instead of the two above) | It's on your front page. Stake it anyway? |
| `trade.on-front` | Bond trade, give side (if ever shown) | It's on your front page or shelf. Take it down first. |

Orvel's lines follow `Ante.Blocked`'s style (a quoted line, no speaker tag).

---

## 2. JAK-41a: stamps

### 2.1 Landing lines (15 stamps)

Each shows once, in the status line, as the stamp lands (the last one's line when several land, with "+N more stamps").
A stamp that pays a cover plays its cover scene first, but no landing line mentions the cover: cover scenes are capped at
2 per open, so a stamp can land before its cover arrives.

| # | Id | Speaker | Earned at | Line |
|---|---|---|---|---|
| 9 | `albumstamp:cards-100` | Gus | 100 cards | A hundred cards. That's not a deck anymore, kid. That's a collection. |
| 10 | `albumstamp:cards-250` | Gus | 250 cards | Two hundred fifty. That's where a shoebox stops closing. Good thing you've got the album. |
| 11 | `albumstamp:cards-500` | Gus | 500 cards | Five hundred cards. Most folks never get past a binder. You're past it. |
| 12 | `albumstamp:cards-1000` | Gus | 1,000 cards | A thousand cards. I had a thousand once. Took me till '07. |
| 13 | `albumstamp:cards-2000` | Gus | 2,000 cards | Two thousand. You could open a shop. Please don't. I can't take the competition. |
| 14 | `albumstamp:cards-4000` | Gus | 4,000 cards | Four thousand cards. That's what a life of Fridays looks like. Mine looked like this, once. |
| 15 | `albumstamp:sets-1` | Gus | First set complete | First set, stamped. The frame's for the wall. The stamp's for the book. |
| 16 | `albumstamp:sets-3` | Gus | 3 sets complete | Three sets, every common. You and me, kid. The only two who keep the commons. |
| 17 | `albumstamp:sets-10` | Gus | 10 sets complete | Ten sets. I'm out of wall for the frames. Worth it. |
| 18 | `albumstamp:master-1` | Odile | First master set | Every rarity the set printed. That's not a collection anymore. It's a catalog. I mean that kindly. |
| 19 | `albumstamp:slab-1` | Odile | First slab | Your first slab. Whatever grade it is, the glass keeps it honest now. |
| 20 | `albumstamp:gem-1` | Odile | First Gem Mint slab | Gem Mint, in your book. I said I don't say that often. I meant it. |
| 21 | `albumstamp:spread-1` | Gus | First spread finished | First spread, stamped. The spine's got its date on it too. |
| 22 | `albumstamp:spreads-8` | Gus | 8 spreads finished | Eight spreads. Half this shop has a page in your album now. |
| 23 | `albumstamp:gus-last-page` | Gus | Gus's first ten | My first ten, in somebody else's book. Best place for them. |

- `sets-1`: the `first-set` scene stays the moment (design 2.2). Line 15 is only the landing line, and it doesn't repeat
  the scene: the scene is about the frame, this one about the book.
- `sets-10` and `gus-last-page` are both "ten sets"; line 17 talks about frames so it can't be read as Gus's ten.
- `spread-1`: the design asks for the curator's voice. Gus speaks it here, because the curator already spoke in the
  first-spread scene (4.3) and in their `done:` line, and the stamp is the album's (Gus's book), not the spread's. If the
  curator is wanted, reuse their `firstspread:` scene line rather than writing a third.
- `cards-1000`'s "'07" and `cards-4000`'s "a life of Fridays" agree with Gus's "back in '04" and the shop's Friday nights.

### 2.2 Stamp faces and requirement lines (UI)

The ink on the bookplate (short, all caps, like Gus's COMPLETE stamp), and the faint outline's requirement for an
unearned one. `gus-last-page` has no outline line: it shows as Gus's back page (5.1).

| Id | Ink | Earned (dated) | Not yet (outline) |
|---|---|---|---|
| `cards-100` | 100 CARDS | 100 cards · {date} | 100 cards · {n} of 100 |
| `cards-250` | 250 CARDS | 250 cards · {date} | 250 cards · {n} of 250 |
| `cards-500` | 500 CARDS | 500 cards · {date} | 500 cards · {n} of 500 |
| `cards-1000` | 1,000 CARDS | 1,000 cards · {date} | 1,000 cards · {n} of 1,000 |
| `cards-2000` | 2,000 CARDS | 2,000 cards · {date} | 2,000 cards · {n} of 2,000 |
| `cards-4000` | 4,000 CARDS | 4,000 cards · {date} | 4,000 cards · {n} of 4,000 |
| `sets-1` | FIRST SET | First set complete · {date} | Complete a set |
| `sets-3` | THREE SETS | 3 sets complete · {date} | 3 sets complete · {n} of 3 |
| `sets-10` | TEN SETS | 10 sets complete · {date} | 10 sets complete · {n} of 10 |
| `master-1` | EVERY RARITY | Every rarity of a set · {date} | Every rarity of one set |
| `slab-1` | FIRST SLAB | First slab · {date} | Grade a card at the Grading Desk |
| `gem-1` | GEM MINT | First Gem Mint slab · {date} | A Gem Mint slab |
| `spread-1` | FIRST SPREAD | First spread finished · {date} | Finish a spread |
| `spreads-8` | EIGHT SPREADS | 8 spreads finished · {date} | 8 spreads finished · {n} of 8 |
| `gus-last-page` | GUS'S TEN | Gus's first ten · {date} | (none: Gus's page) |

### 2.3 Telling the player (UI)

| Id | Where | Text |
|---|---|---|
| `results.stamp` | Duel results row | A new stamp waits in your Album. |
| `results.stamps` | Same, 2+ | {n} new stamps wait in your Album. |
| `status.stamp-clause` | Shop, desk, trader or van status line, appended | …and a new Album stamp. |
| `status.stamps-clause` | Same, 2+ | …and {n} new Album stamps. |
| `album.more-stamps` | After the landing line | +{n} more stamps (1: "+1 more stamp") |
| `bar.stamp-mark` | The Album button's tooltip while a stamp waits | A stamp waits |

---

## 3. JAK-41a: covers

### 3.1 Cover names (final proposal)

Material names, the way Gus would label stock on a shelf. No firm, brand or person in a name (one exception: Gus's own
album, which is the default and isn't sold). Ids change where a name changed; earned covers derive from stamps, so no
save holds the old ids yet.

**Earned (7) and the default:**

| Id | Name | Was (design) | Paid by | Drawer line |
|---|---|---|---|---|
| `gus-old` | Gus's Old Album | Gus's Old Album | Always owned | Worn brown leather. It was Gus's before the shop. |
| `green-baize` | Green Baize | Shop Cloth | `cards-500` | The counter's green. Earned at 500 cards. |
| `waxed-canvas` | Waxed Canvas | Stitched Leather | `cards-2000` | Built to carry weight. Earned at 2,000 cards. |
| `gilt-edge` | Gilt Edge | Gilt Edge | `sets-10` | Gold on every page edge. Earned with 10 sets complete. |
| `archive-board` | Archive Board | Archive Board | `master-1` | Acid-free board, from Odile. Earned with every rarity of one set. |
| `frosted-acrylic` | Frosted Acrylic | Gauge & Gilt | `gem-1` | Cut from Odile's slab stock. Earned with a Gem Mint slab. |
| `patchwork` | Patchwork | Patchwork | `spreads-8` | A scrap from everyone who gave you a page. Earned with 8 spreads. |
| `library-buckram` | Library Buckram | Hollis's Bookplate | Hollis's Lecture | Hollis's reference-shelf cloth. Earned by finishing Hollis's Lecture. |

Why the renames: "Gauge & Gilt" is Odile's firm (a brand in-world, and the desk's sign); "Hollis's Bookplate" collides
with the Front tab's bookplate, the page the cover frames; "Stitched Leather" sat between two other leathers (the
default and the premium Tooled Leather). "Shop Cloth" becomes the material it means.

**Premium (5), Gus's stock, post-game.** Mapped to the economy page's price ladder in order; the Economy Designer owns
the prices.

| Id | Name | Price (economy page) | Drawer line |
|---|---|---|---|
| `zip-folio` | Zip Folio | 2,500 | Zip-around vinyl. Nothing falls out, ever. |
| `brass-ledger` | Brass-Cornered Ledger | 4,000 | Ledger boards with brass corners. Made for a counter, not a backpack. |
| `tooled-leather` | Tooled Leather | 5,500 | Hand-tooled leather. The pattern took a week. The leather lasts forever. |
| `night-lacquer` | Night Lacquer | 7,500 | Black lacquer, polished deep. Shows every fingerprint. Worth it. |
| `gold-leaf` | Gold Leaf | 10,000 | Gold leaf on walnut boards, Gus's own pattern. Overdoing it on purpose. |

Drawer words (UI): owned "Wear" / "Wearing"; earned-not-yet "Earned at 500 cards · {n} of 500" (the stamp's outline line);
premium "{price} DP" only in its confirm (1.3). If premium covers are ever listed before the Library opens (the economy
page's version; the design hides them), their silhouette reads: **Gus keeps a few covers for champions.** No price.

### 3.2 Earned cover scenes (7), ready to paste

These play before the Album opens, on its trigger (`albumcover:<id>`, **NEW**). Place: the shop floor (the family's
default), so no `place:` line.

```
# ---------------------------------------------------------------------------------------------------------------------
# The Album's covers (docs/dev/ALBUM-NEXT-DESIGN-2026-11-29.md section 2.3; lines: ALBUM-NEXT-LINES-2026-11-29.md).
# albumcover:<cover id> fires on the next Album open after the stamp that pays it is recorded, at most 2 per open.
# A cover scene never names a card; the stamp's own line lands after it, in the Album.
# ---------------------------------------------------------------------------------------------------------------------

scene: album-cover-green-baize
when: albumcover:green-baize
-: Gus ducks under the counter and comes up with something wrapped in brown paper.
old-gus: Five hundred cards. That old album's earned a change of clothes.
old-gus: Green baize, same as the counter. Every card you own crossed it at least once.

scene: album-cover-waxed-canvas
when: albumcover:waxed-canvas
old-gus: Two thousand cards. That's real weight, kid. Old leather won't carry it forever.
old-gus: Waxed canvas. Takes rain, takes coffee, takes a Friday crowd. Wear whichever you like.

scene: album-cover-gilt-edge
when: albumcover:gilt-edge
old-gus: Ten sets complete. A book like that ought to have gold on its edges.
-: He fans the pages. The edges catch the light like a fresh pack's foil.
old-gus: Had it done the old way. The binder said nobody asks for gilt anymore. Somebody does.

scene: album-cover-archive-board
when: albumcover:archive-board
odile: Every rarity of one set. Someone who does that deserves better than glue and cardboard.
odile: Archive board. Acid-free. Forty years from now, your commons will be as white as today.

scene: album-cover-frosted-acrylic
when: albumcover:frosted-acrylic
odile: A ten. I looked for a long time under the loupe. I wanted to find something. Nothing.
odile: Frosted acrylic, cut from my slab stock. Now the book looks like what's inside it.

scene: album-cover-patchwork
when: albumcover:patchwork
old-gus: Eight spreads, and every one of them picked by somebody in this shop.
-: He sets down a cover stitched from scraps: red cloth, grey tweed, green baize, a tournament pin.
old-gus: A bit from everyone who gave you a page. That's an album, in the end.

scene: album-cover-library-buckram
when: albumcover:library-buckram
hollis: Eight spans of years, eight cards, and not one date wrong. The survey is complete.
hollis: Library buckram: the cloth we bind the reference shelf in. It's built to be opened daily.
hollis: Do open it daily. That's rather the point of a reference.
```

Checks against the world: Odile hands over her two covers in the shop (her desk is there); the patchwork's scraps are the
curators' (Vera's red, Hollis's tweed, the counter's baize, Kit's pins) without naming anyone, so it can't spoil; Gus's
"wear whichever you like" keeps covers a free choice.

### 3.3 Premium covers become available (once, post-game), ready to paste

```
# The premium covers (ALBUM-NEXT-DESIGN 2.3): albumcovers fires on the first Album open after LibraryOpen.
# No price and no hurry in it: they're in the drawer, and the old cover is fine.
scene: album-covers
when: albumcovers
old-gus: A champion's album shouldn't look like it came out of my back room. Even if it did.
old-gus: I ordered in a few covers. They're in the drawer with the others. No rush. Yours suits you fine.
```

---

## 4. JAK-41b: themed spreads

### 4.1 Status lines

| # | Id | Speaker | Trigger | Line |
|---|---|---|---|---|
| 31 | `album-tip:spreads` | Gus | First visit to the Spreads shelf (once per save) | Spreads are small pages for small goals. They fill themselves from what you've got. |
| 49 | `album-tip:first-pages` | Gus | First Pages finishes on the first visit (once per save) | See that? Your starter deck filled a page already. They all work like that. |
| — | `spread-done:<id>` | the curator | Any spread finishes (each, once) | its `done:` line (4.2) |

### 4.2 The 8 spreads (plus the Road)

The design's slot rules are kept as written. Each `note:` is the curator's one-line description shown on the spread
(under 100 characters, as `spreads.txt` asks); each `done:` is the finished line. Titles are the design's unless the
"Suggested title" column says otherwise (optional).

| Id | Title | Suggested title | Curator | Slots | Note (on the spread) | Done (finished) |
|---|---|---|---|---|---|---|
| `first-pages` | First Pages | keep | Gus | 8 | Eight cards from the deck you walked in with. Every collection starts somewhere. | First page, full. That's the whole trick: you bring the cards, the page does the rest. |
| `ryos-notebook` | Ryo's Notebook | keep | Ryo | 12 | One Common from each of the first twelve sets! I wrote them all down. Commons count! | All twelve! A whole notebook page! I'm doing Rares next. ...Someday. |
| `first-box` | Gus's First Box | keep | Gus | 9 | Nine cards out of the first box I ever opened. Two bucks a pack. Find your own copies. | That's my first box, near enough. Smelled like cardboard and cheap ink. Still does, in my head. |
| `rivals` | Rivals' Signatures | First Rivals | Vera | 10 | The card each of your first rivals swears by. Mine's on here. Obviously. | Ten rivals, ten signatures. Mine's still the best-looking one on the page. |
| `lecture` | Hollis's Lecture | keep | Hollis | 8 | One card first printed in each span of years. A survey course, in eight pockets. | Eight spans, eight dates, all correct. Class dismissed, with honors. |
| `foil-case` | The Foil Case | keep | Odile | 9 | One of every finish. Not the dearest. The ones that take the light differently. | Every finish accounted for. That's a proper case. |
| `dragon-shelf` | A Shelf of Dragons | keep | Kit | 10 | Ten dragons, Ultra or shinier. Synchron players end up with a dragon habit. Ask me how I know. | Ten dragons on one shelf! That one goes on the corkboard, partner. |
| `gem-row` | Gem Mint Row | keep | Odile | 9 | Nine different cards, every one a ten. I don't give tens. The cards earn them. | Nine tens in a row. I'd have bet against it, quietly. I'm glad I didn't. |
| `the-road` (42b) | The Road | keep | Kit | 11 | Eleven pockets, one per rank. Whatever the road pays, it pays once. No peeking. | Eleven for eleven. I've driven that road more times than I can count. Never filled the page. |

Why these curators fit (checked against story.txt): Gus's first box is the one his `gift-old-gus` scene names ("the
first booster box I ever opened. Two bucks a pack"); Ryo writes everything down (`bond-rookie-ryo-3`); Vera is the first
rival and her signature is one of the ten; Hollis lectures; Odile grades finishes and tens ("Gem Mint. I don't say that
often"); Kit's own deck is the Synchrons, whose players do collect dragons, and "goes on the corkboard, partner" is
Kit's win line. "First Rivals" is suggested because the spread is the Beginner and Novice bands only, not every rival.

Spoiler check: no note names a card, a set or an unmet rival. Ryo's "first twelve sets" and Hollis's "each span of
years" are counts, not names. Kit's Road note promises only that each rank pays once, which is true whether the Road's
cards stay sellable (design) or become keepsakes (economy decision 3).

**Ready to paste into `campaign/spreads.txt`** (the header lines only; `opens:`, `pays:`, `count:` and the `slot:` lines
are the build agent's, from the design's table, with the two `opens:` fixes in section 8):

```
spread: first-pages | First Pages | old-gus
note: Eight cards from the deck you walked in with. Every collection starts somewhere.
done: First page, full. That's the whole trick: you bring the cards, the page does the rest.

spread: ryos-notebook | Ryo's Notebook | rookie-ryo
note: One Common from each of the first twelve sets! I wrote them all down. Commons count!
done: All twelve! A whole notebook page! I'm doing Rares next. ...Someday.

spread: first-box | Gus's First Box | old-gus
note: Nine cards out of the first box I ever opened. Two bucks a pack. Find your own copies.
done: That's my first box, near enough. Smelled like cardboard and cheap ink. Still does, in my head.

spread: rivals | Rivals' Signatures | vera
note: The card each of your first rivals swears by. Mine's on here. Obviously.
done: Ten rivals, ten signatures. Mine's still the best-looking one on the page.

spread: lecture | Hollis's Lecture | hollis
note: One card first printed in each span of years. A survey course, in eight pockets.
done: Eight spans, eight dates, all correct. Class dismissed, with honors.

spread: foil-case | The Foil Case | odile
note: One of every finish. Not the dearest. The ones that take the light differently.
done: Every finish accounted for. That's a proper case.

spread: dragon-shelf | A Shelf of Dragons | kit
note: Ten dragons, Ultra or shinier. Synchron players end up with a dragon habit. Ask me how I know.
done: Ten dragons on one shelf! That one goes on the corkboard, partner.

spread: gem-row | Gem Mint Row | odile
note: Nine different cards, every one a ten. I don't give tens. The cards earn them.
done: Nine tens in a row. I'd have bet against it, quietly. I'm glad I didn't.

spread: the-road | The Road | kit
note: Eleven pockets, one per rank. Whatever the road pays, it pays once. No peeking.
done: Eleven for eleven. I've driven that road more times than I can count. Never filled the page.
```

### 4.3 The first spread finished (scene, one per spread that can be first), ready to paste

Design line 48: "the first spread's curator + Gus, 2 lines: you've got the idea; there are more pages." Trigger
`firstspread:<spread id>` (**NEW**) fires once per save, so exactly one of these plays. First Pages and the Road can't
be first (they don't count), so they have none.

```
# The first spread finished (ALBUM-NEXT-DESIGN 2.4): firstspread:<spread id> fires once per save, on the next Album open
# after the first counted spread finishes (not First Pages, not the Road). One scene per spread; only one ever plays.

scene: first-spread-ryos-notebook
when: firstspread:ryos-notebook
rookie-ryo: You finished my notebook page! Every Common! I knew Commons counted!
old-gus: That's one spread, kid. There's a shelf of them, and they all fill the same way.

scene: first-spread-first-box
when: firstspread:first-box
old-gus: My first box, filled from yours. Didn't think I'd see that page again.
old-gus: There's a whole shelf of these. Somebody in this shop always has a page in mind.

scene: first-spread-rivals
when: firstspread:rivals
vera: Every signature on one page. You know that's a page of people you beat, right?
old-gus: That's the idea, kid. More spines on that shelf, and they all fill themselves.

scene: first-spread-lecture
when: firstspread:lecture
hollis: The survey, complete. I may have to assign you something harder.
old-gus: He means there are more spreads. He just likes saying it the long way.

scene: first-spread-foil-case
when: firstspread:foil-case
odile: Every finish, on one spread. The light does something different in each pocket.
old-gus: Told you Odile'd find something to like. There's a shelf of those, kid.

scene: first-spread-dragon-shelf
when: firstspread:dragon-shelf
kit: A whole shelf of dragons! First spread, and you went straight for the loud one.
old-gus: There's more where that came from. Every spine on that shelf fills the same way.

scene: first-spread-gem-row
when: firstspread:gem-row
odile: Nine tens, as a first spread. That's not starting small. That's starting at the end.
old-gus: The other spines on that shelf are a lot friendlier, kid. Have a look.
```

### 4.4 Spread words (UI)

| Id | Where | Text |
|---|---|---|
| `shelf.spreads` | Sets tab shelf switch | Sets · Themes · Spreads |
| `spine.sealed` | A spread not open yet | A spread for later |
| `spine.more-later` | Counted sealed spreads | +{n} more later |
| `spine.finished` | A finished spread's spine and page | Finished {date} |
| `pocket.sealed` | A `card:` slot not on sale and not owned | Not in the shop yet |
| `pocket.unmet` | A `sig:` slot, rival not met | A rival you haven't met |
| `pocket.sig` | A `sig:` slot, met, card hidden | {rival}'s signature card |
| `spread.count` | Under the title | {filled} of {slots} |

---

## 5. JAK-42a: Gus's back page and the keepsake

### 5.1 Gus's page, before

The handwritten note (design line 50), in Gus's hand above the sealed pocket:

> My first ten sets, every common. Finish them and this pocket's yours. Don't ask me what's in it.

Under it (UI, not handwriting): **Gus's first ten: {n} of 10 sets complete**, then the ten sets by name as the shop
opens them, sealed ones as **a set for later**. The pocket itself: **?????** If the card data is missing (a mod) after the
stamp: **Gus will find it.**

### 5.2 The keepsake scene ("From Gus's album"), ready to paste

The emotional peak of the Album. Six lines, Gus alone, after closing. It plays on the next Album open after
`gus-last-page` is recorded, then the Album opens on Gus's page with the slab in the pocket.

The in-world frame: the album the player holds is Gus's own ("It was mine before the shop," `album-gift`). So the
keepsake isn't a new card: it's the one card he took out of the back pocket before he handed the album over, and
couldn't give up. Finishing his first ten sets is the player finishing what he started, and the card goes back where it
lived. It is deliberately **not** "the first card he ever pulled": `gift-old-gus` already gave that line to his
signature card, from his first box.

```
# Gus's keepsake (ALBUM-NEXT-DESIGN 3.3-3.4): albumstamp:gus-last-page fires on the next Album open after the stamp is
# recorded. Line 4 is the hand-over: if the card's data is missing (a mod), skip lines 4-6 and play
# album-gus-card-later's line instead (the gift waits until the card is back; never a crash).
# [CARD] is the build's pick: write the card's name, or wire {card} for this trigger (one place to change it).
scene: album-gus-card
when: albumstamp:gus-last-page
place: shop-night
-: After closing, Gus waves you over to the counter. Half the lights are already off.
old-gus: My first ten sets. Every last common. I'd stopped thinking anybody but me would bother.
old-gus: When I gave you that album, I took one card out of the back pocket first. Wasn't ready to.
-: He sets a slab on the counter: [CARD]. The label's worn smooth where a thumb sat for twenty years.
old-gus: Odile gave it a nine. Says the tenth point's my thumbprint. I'm keeping the thumbprint.
old-gus: Back pocket's yours now. Albums are for keeping, kid. I did tell you that.
```

The card-missing line (one line, played instead of lines 4-6; if the build would rather only skip line 4, lines 5 and 6
still read, but this is cleaner):

```
old-gus: It's in here somewhere. Give me a day. The pocket'll keep till I find it.
```

How it works: line 3 is the confession (he held one back), line 4 the object, line 5 a joke that is also a vow (the
grade-9 slab and its floor, from design 3.3, as Gus would explain it), line 6 the callback to his first words about the
album ("Binders are for trading, kid. Albums are for keeping."). No line says "don't sell it": the callback says it,
and the panel says it plainly. "Twenty years" agrees with "back in '04" (he's rounding).

### 5.3 The keepsake's words (UI and refusals)

Refusals are plain: no jokes (the brief), the same fact each time.

| # | Id | Speaker | When | Text |
|---|---|---|---|---|
| — | `slab.keepsake-label` | (label) | The keepsake slab's extra label line | FROM GUS'S ALBUM |
| 52 | `panel.keepsake` | UI | Docked panel line on the keepsake | A keepsake from Gus. It can't be sold, staked, traded or graded. |
| — | `appraisal.keepsake` | UI | Appraisal "sells for" cell | Keepsake · sells for 0 |
| 57 | `sell.keepsake` | UI | Sell desk refusal (`SellDesk.Blocked`) | A keepsake from Gus: not for sale. |
| — | `sell.keepsake-road` | UI | (only if Road cards become keepsakes, economy decision 3) | A keepsake from the road: not for sale. |
| 53 | `desk.keepsake` | Odile | Grading Desk, submit or crack chosen | That's Gus's slab. It stays sealed. I won't grade it again. |
| — | `desk.keepsake-ui` | UI | The desk's red ▲ blocked line | A keepsake from Gus: it can't be graded or cracked. |
| 54 | `orvel.keepsake` | Orvel | His table, a keepsake chosen some other way (`Ante.Blocked`) | Orvel pushes it back across the cloth. "A keepsake. The House doesn't take those." |
| 56 | `van:sell-refused:keepsake` | Moth | The van's Sell tab, a keepsake picked | Not that one. That's from Gus. It stays in your book. |
| — | `trade.keepsake` | UI | Bond trade, if a keepsake is ever offered as the give | A keepsake can't be traded. |

Moth's line as a `campaign/van.txt` pool, ready to paste beside `van:sell-refused:restored`:

```
pool: van:sell-refused:keepsake
# A keepsake (ALBUM-NEXT-DESIGN 3.4): never for sale. One plain line, no joke.
moth: Not that one. That's from Gus. It stays in your book.
```

---

## 6. JAK-42b: the Road page

| # | Id | Speaker | When | Text |
|---|---|---|---|---|
| 58 | `the-road` note | Kit | The Road spread's `note:` | Eleven pockets, one per rank. Whatever the road pays, it pays once. No peeking. |
| 59 | `album-tip:road-first` | Kit | The first Road pocket revealed (status, once per save) | First one's open. That's yours, from the road. Ten to go, partner. |
| — | `road.sealed` | UI | A sealed pocket (owner decision 11: nothing else) | Road Rank {n} · ????? |
| — | `road.not-own` | UI | Pocket shows another copy of the recorded card | Not the Road's own copy |
| — | `road.sold` | UI | Ghost: the recorded card, no copy left, it was sold | {card} · Sold |
| — | `road.gone` | UI | Ghost: no copy left, lost some other way | {card} · Gone |
| — | `road.cleared-old` | UI | An old Road save's rank cleared before the `roadcard` line | Cleared |

The sealed text carries no name, rarity, hint or count. Rank numbers are the visible goal, as the design says.

---

## 7. Plain words gathered (status, confirm, refusal)

Everything from sections 1-6 that has no character voice, in one list for the UI Designer. All texts above are the
source; this is an index, not new text.

### 7.1 Labels
- Odile's picks (front-page header) · Odile's pick (tag) · Put on front page · On your front page · On the shelf · On the
  shelf, with a plate · At the desk · back in {n} duels · Add a stand · Engrave a plate / Change the plate · Cover ·
  This album belongs to {you} · Cover: {cover name} · FROM GUS'S ALBUM · Keepsake · sells for 0

### 7.2 Odile's ledger (the case's last page)
- Heading: **Odile's ledger**
- Rows: Slabs by grade (bars, "Grade 10 · {n}" down to "Grade 1 · {n}") · Best grade: {grade word} · The case's worth:
  {dp} DP (Odile's estimate) · At the desk: {n} · back in {k} duels
- No slabs: **No slabs yet.** and **Send a card to the Grading Desk and it comes back in a slab, graded.** (one line on
  how grading works, design 1.4; no fee, no button)

### 7.3 Confirms, notes, refusals
- Confirms: section 1.3. Missing-copy notes and sale warnings: 1.4. Stamp clauses: 2.3. Keepsake refusals: 5.3. Road: 6.

### 7.4 Search hints (design 4.2, UI)
- Reading: {tags} · name '{text}' · Unknown tag #{word}. Did you mean #{nearest}? · Add a set code: #missing MRD ·
  #missing opens a set's checklist. Other tags are ignored there.

---

## 8. What reads wrong in-world (for the Game Designer)

Ranked, the first one blocks a stamp.

1. **`spreads-8` can't be earned, or needs every spread.** The format says `count: no` keeps First Pages and the Road out
   of "the spread stamps", and 2.4 says First Pages doesn't count for `spread-1`. That leaves 7 counted spreads at
   launch, so "8 spreads finished" is unreachable. If First Pages does count for `spreads-8`, then 8 means all 8, which
   breaks the design's own rule ("8 spreads, not all spreads"; "no stamp needs every anything"). Fix: make it
   `spreads-6` (and Gus's line 22 becomes "Six spreads. Half this shop has a page in your album now.", which still
   reads), or ship more spreads. The Patchwork scene says "Eight spreads"; change it with the number.
2. **"Gauge & Gilt" as a cover name** is Odile's firm (the desk's sign, Orvel-table scene). A cover named after a
   business reads as a brand, against the brief. Renamed **Frosted Acrylic** (cut from her slab stock).
3. **"Hollis's Bookplate" as a cover** collides with the bookplate, the Front tab's left page the cover frames. Renamed
   **Library Buckram**.
4. **The default cover's material disagrees**: the design says worn brown leather, the economy page "Gus's cloth"
   (`albumwear` absent). This page uses leather ("Gus's Old Album"), and moves the 2,000-card cover off leather
   (**Waxed Canvas**) so there aren't three leathers.
5. **`foil-case` opens "after the Grading Desk opens"**, but the desk is always open (the shop's button has no
   condition). Use `opens: always`, or tie it to the first slab if a later start is wanted.
6. **`lecture` opens `after:hollis-intro`**, which isn't a scene. Hollis first speaks in every mode in `novice`
   (`clear:Regional Qualifier`, also where `gift-hollis` plays): use `opens: after:novice`.
7. **The keepsake as "the card that started his album"** (design line 51) contradicts `gift-old-gus`, where his
   signature card is "out of the first booster box I ever opened". Written instead as the one card he kept back from the
   album he gave you. The build's pick should also not be his signature card (already given twice).
8. **Stamps found by the Album's index play their scene one open late.** `master-1`, `spread-1`, the spreads and
   Hollis's Lecture are only checked when the Album builds its index, and scenes can't play inside the Album. So Hollis
   hands over the Lecture's cover, and the curator reacts to the first spread, on the *next* open, after the player
   already saw the spread finish. The lines are written to survive that (none says "just now"), but checking at Album
   close and playing on the next open is the honest description.
9. **`spread-1` in the curator's voice** would make three curator lines for one moment (the `done:` line, the
   first-spread scene, the stamp). Gus speaks the stamp here (2.1).
10. **Premium covers before the Library**: the design hides them, the economy page shows them with a line. Both are
    covered (3.1); the owner picks.
11. **Plates**: the design's fixed menu vs the economy page's typed text. Odile's line works for both. If typed text
    ships, it needs the all-ages filter the design avoided by not having it.
12. **Kit and the Road's cards**: design says the Road's cards stay sellable, the economy page says keepsakes. Kit's
    note ("pays once") and reveal line ("That's yours") are true either way; "the road keeps what it gives" (design
    line 58's intent) was dropped because it would be false if they're sellable.

---

## 9. Count

| Kind | Lines |
|---|---|
| Character status lines (front, case, buys, spreads, Road): 1-7 with 6a/6b, 31, 49, 59 | 11 |
| Stamp landing lines | 15 |
| Earned cover scenes (7 scenes) | 18 |
| Premium covers scene | 2 |
| Spread `note:` + `done:` (8 spreads + the Road) | 18 |
| First-spread scenes (7 scenes) | 14 |
| Gus's page note | 1 |
| Keepsake scene + its card-missing line | 7 |
| Character refusals and warnings (Odile, Orvel ×3, Moth) | 5 |
| **Character lines, total** | **91** |
| Cover drawer lines (8 earned/default + 5 premium + the pre-Library line) | 14 |
| UI texts (labels, confirms, notes, refusals, stamp faces and requirements, Road, ledger, hints) | about 110 |

Scenes: 16 ready-to-paste story.txt blocks (7 covers, `album-covers`, 7 first-spread, `album-gus-card`), one van.txt
pool. New triggers: `albumcover:<id>` and `albumcovers` (the design's), `albumstamp:<id>` and `firstspread:<id>` (new
here), each needing `Story.cs` and `CampaignTest.TriggerOk`.

Not verified: the lines haven't been run through `--texts-check` (they aren't in the game's files yet), and the
105-character rule was checked by a script over this page, not by the game's own check.

## Owner decisions

1. **`spreads-8` (section 8, item 1).**
   a) **Make it `spreads-6`, out of the 7 counted spreads (recommended):** reachable, and still not "every".
   b) Ship one or two more spreads first, keep `spreads-8`.
   c) Count First Pages, keep 8 (then it needs every spread).
2. **Cover names (3.1).**
   a) **The names here (recommended):** Green Baize, Waxed Canvas, Gilt Edge, Archive Board, Frosted Acrylic, Patchwork,
   Library Buckram; premium Zip Folio, Brass-Cornered Ledger, Tooled Leather, Night Lacquer, Gold Leaf.
   b) The design's working names.
3. **The keepsake's frame (5.2).**
   a) **The card Gus kept back from the album he gave you (recommended).**
   b) The card that started his album (the design's), which needs `gift-old-gus` rewritten.
