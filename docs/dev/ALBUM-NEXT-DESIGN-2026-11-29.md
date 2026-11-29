# The Album, next tickets: design (Game Designer, 2026-11-29)

Linear: **JAK-40** (front page and slab case), **JAK-41** (milestones, covers, themed spreads), **JAK-42** (the Road page
and Gus's gift card), **JAK-43** (polish: two rules only). Design only, no code. Rules, data, save lines, edge cases,
tests and sizes. Inputs, all read for this page:
[ALBUM-SPEC](ALBUM-SPEC-2026-11-29.md) (v1, "As built", owner decisions 1-17, binding),
[BINDER-DESIGN](BINDER-DESIGN-2026-11-29.md) (T1-T7), [ALBUM-NEXT-FACTS](ALBUM-NEXT-FACTS-2026-11-29.md) (code today),
[ALBUM-NEXT-RESEARCH](ALBUM-NEXT-RESEARCH-2026-11-29.md) (other games), [ENDGAME-SPEC](ENDGAME-SPEC-2026-11-25.md) and
[ENDGAME-ECONOMY](ENDGAME-ECONOMY-2026-11-25.md) (§5, the Champion's shelf), `campaign/story.txt`, `Profile.cs`.
Written against `main` d7efac2. The code wins.

Who does what next to this page:
- **Economy Designer** (ALBUM-NEXT-ECONOMY-2026-11-29.md): every DP price, the ledger kind names, the gift card's
  protections in money terms, `--arbitrage` loops. This page names *what* is sold and *what* must be refused; it never
  sets a price. Prices here are ranges from owner decision 8 or B4, all **[PLACEHOLDER]**.
- **Technical Artist**: how covers, the bookplate, stands, the slab case, stamps and the keepsake label are drawn.
- **Game Audio Engineer**: page turn, stamp, stand "seat" sounds. Requirements only here (section 6).
- **UI Designer** (after this page): exact layout and words. Section 7 lists every screen state.
- **Narrative Designer** (after this page): every line. Section 8 lists every line: who, when, intent. Draft lines in
  this page set intent only.

**[PLACEHOLDER]** marks every number to tune in play.

---

## 0. Pillars for this round

The v1 pillars stand (It's mine; the hunt is honest; a book, not a spreadsheet; safe and quiet). Two more for these
tickets:

| Pillar | What the player feels | Test that it holds |
|---|---|---|
| **5. Never empty, never sad** | A normal save (1,126 copies, 6 slabs, 0 sets complete, like the owner's) opens to full pages | No screen in this page draws a whole empty page or a row of locked slots |
| **6. Earned stays earned** | A stamp, cover or finished spread never goes away because I sold a card | Every milestone is recorded once, with a date, and never re-tested |

What "broken" looks like (decided before playtest): a stamp un-earns; a stamp lands twice; a showcase slot points at a
copy that's gone and shows nothing or crashes; a keepsake sells, stakes, trades or grades; a spread or the Road page
names a card from a set the shop hasn't opened; a search tag and its chip disagree on the same collection; the Album
changes DP anywhere except a confirmed buy; an old save loses a line it had.

---

## 1. JAK-40 (T1 + T5): the front page, the slab case, and the Champion's shelf

### 1.1 What the player gets

A new first tab, **Front**, before Cards, Sets and Appraisal. It is the front of the book, turned like any other pages:

1. **Spread 1: the bookplate and the showcase.**
   - Left page, the **bookplate**: "This album belongs to {you}", the cover's name, the album's stamps (JAK-41; before
     JAK-41 ships, the counts line only), and the **hero**: one card drawn large (the docked panel's 260x379 size, in its
     slab if it's a slab).
   - Right page, the **showcase**: nine pockets (the normal 3x3 page, the same pooled pockets).
   - So the front page holds **10 cards**: one hero plus nine. Free, any copy (raw or slab), any source.
2. **Spread 2 on: the slab case.** Every slab you own, automatically, in Odile's order (grade, then value). Its first
   page is the **Champion's shelf**: lit stands for the slabs you choose. Pages after it are the case: 4 slabs per page
   (2x2, 8 per spread), taller wells with the label band showing.
3. **The last page: Gus's back page** (JAK-42 fills it; JAK-40 draws it sealed, see 3.3).

The Album opens on Front at the first open of each app session (JAK-43 rule, 4.1). Pillar 1's test ("show your top 9
in 2 inputs") becomes: B opens the Album on the front page. One input.

### 1.2 The decision the player makes

"Which cards say who I am?" The showcase is pride, not power: it changes no duel, pays nothing, costs nothing. The
shelf adds one more decision for a champion: "which slabs deserve a stand and a brass plate", and that's where DP goes.

### 1.3 How the Champion's shelf merges (owner decision 10)

B4 (ENDGAME-ECONOMY §5) was: 4 free slab slots, 6 more bought (2,500-15,000 each, 52.5k), nameplates 1,000 each, a
shelved slab stays in the collection, a slot empties with no refund if the slab is sold or lost, Orvel skips or warns.

Merged as follows:

| B4 piece | Becomes | Free or paid |
|---|---|---|
| "4 free slots" | The **showcase** (10 slots, any copy) is the free display, more generous than B4. The shelf also starts with **4 free stands** | Free, for everyone, from the first open |
| "6 more slots, 2,500-15,000" | **6 more stands** on the Champion's shelf (10 at most) | Paid, one at a time, in order, **post-game only** (`profile.LibraryOpen`) **[PLACEHOLDER prices: Economy Designer]** |
| "Nameplates 1,000 each" | A **brass plate** under a stand, engraved for the slab on it | Paid, per plate, post-game only **[PLACEHOLDER price]** |
| "A shelved slab stays in the collection" | Kept: a stand points at a copy; nothing moves | — |
| "Sold or lost: slot empties, no refund" | Kept, with a warning before any sale (1.5) | — |
| "Orvel skips or warns" | Orvel's picker **skips** showcase and shelf copies (1.5) | — |
| The case of every slab | New: automatic, free, unlimited | Free |

Why this split: the free part is everything a normal player needs to show off. The paid part is extra prominence (a lit
stand, a plate), sized for a champion's wallet, as B4 intended. Paying never unlocks a card, a slot that holds cards
you'd otherwise lose, or anything that sells back: stands and plates are pure sinks.

### 1.4 Rules

**Showcase and hero**
- 10 slots: slot 0 is the hero, slots 1-9 the showcase pockets.
- A slot holds one **copy** (by id), not a card. "Put on front page" in the docked panel places the copy the panel
  shows (in per-card mode, the face copy; with a copy row selected, that copy).
- Placing opens the Front tab in **place mode**: the cursor starts on the first slot that isn't yours yet; Enter puts
  the copy there (replacing what was there); Esc cancels and returns to where you were. On the front page itself, a
  placed pocket's panel offers **Make hero** (swap with slot 0), **Move** (pick another slot: swap) and **Take off**.
- One copy can sit in only one slot. The same card can fill two slots with two different copies (two slabs of one
  card is a fair brag).
- **Odile's picks fill every slot you haven't filled**: the most valuable copies (`AlbumIndex.Top`), skipping copies
  and cards already shown on the page, so an empty slot never exists while you own 10+ cards. Picked slots carry a small
  "Odile's pick" tag; until you place your first card the page's header reads "Odile's picks". A new player with a
  starter deck has a full front page on the first open.
- Fewer than 10 cards owned (only possible in a test save): the remaining slots are empty sleeves, no text.

**Slab case**
- Lists **every slab you own** (`IsSlab`), plus slabs at the Grading Desk that are on a stand (shown "At the desk").
  Order: grade high to low, then value, then set number. Not hand-sorted: it's a case, not a page you build.
- A slab on a stand isn't repeated in the case below.
- Pages hold 4 slabs (2x2). Partial pages are fine. **No whole empty page is ever drawn**: the case has as many pages
  as it needs, and the free space on its last page holds **Odile's ledger** (slabs by grade as bars, best grade, the
  case's worth, what's at the desk and when it's back).
- 0 slabs: the shelf page shows the 4 free stands with dust outlines and Odile's empty-case line; the right page is
  Odile's ledger with "No slabs yet" and how grading works in one line. No buy button, no nudge to spend.
- The owner's save: 6 slabs: 4 on the stands (Odile's picks), 2 in the case on the right page, Odile's ledger under
  them. Full.

**Champion's shelf (stands)**
- Stands hold **slabs only**. A stand you haven't filled shows Odile's next pick (the best slab not already on a
  stand), tagged like the showcase. A stand is empty only when you have fewer slabs than stands.
- The shelf draws only the stands you own. **Locked stands are never drawn.** Post-game, an "Add a stand" control sits
  after the last stand while fewer than 10 are owned; it shows the price only in its confirm dialog (owner decision 15:
  no DP in the Album's header).
- A stand's copy shows if it is a slab **or** at the Grading Desk ("At the desk · back in N duels"). Anything else
  (sold, lost, cracked and back raw) clears the stand at the next Album open, with a note (1.5).
- **Plates:** a plate is engraved for a **copy**, not a stand. It travels with the copy when you move it between
  stands, and reappears if the copy leaves the shelf and comes back. Engraving offers a short fixed menu of texts built
  from the copy's own data, never free text (all-ages, and no input to police) **[PLACEHOLDER list]**:
  1. the card's name;
  2. name and grade ("Grade 9 · Mint");
  3. name and printing ("MRD-EN069 · 2002");
  4. name and the date engraved ("Placed November 2026").
  Changing the text pays again (the binder engraving's rule). A plate whose copy no longer exists is gone, no refund.

**Where things are bought.** The add-a-stand and engrave dialogs live in the Album, on the shelf page, post-game only.
Each dialog says what it is, its price, your DP, and "This can't be sold back." Confirm spends through `Profile.Spend`
with the ledger kind the Economy Designer names (proposal: `album.stand`, `album.plate`). Not enough DP: the confirm is
disabled with the shortfall. The save is written at once after a buy, like the Locker's mats.

### 1.5 Missing copies and protection

Copy ids are stable but can disappear (sold, lost at Orvel's table or left on Moth's rail, traded away; cracking keeps
the id). Rules:

| Event | Showcase slot | Stand | Plate |
|---|---|---|---|
| Copy sold, lost on stake, traded away | Cleared at next Album open; Odile's pick fills it | Cleared; Odile's pick fills it | Record dropped |
| Copy cracked (raw again, not at desk) | Stays (showcase takes raw) | Cleared | Kept on the copy, shows if it's back on a stand as a slab |
| Copy submitted to the desk (a slab is cracked on submit) | Stays, drawn "At the desk" | Stays, "At the desk · back in N duels" | Kept |
| Copy comes back from the desk (always a slab) | Shows the new slab | Shows the new slab | Kept |
| Copy loaded but its card isn't in the card data (mods) | Cleared, no note | Cleared | Kept until the copy is gone |

- **Note:** on the Album open that clears anything, the status line says once, naming the card from the code saved
  with the slot: "{card} left your front page." / "{card} left the shelf." / "The plate for {card} went with it."
  (Words: UI Designer.)
- **Before it happens** (rules for the engine; Economy Designer sets nothing here because nothing refunds):
  - Sell desk and van, one copy: if it is on the front page or a stand, the confirm adds "It's on your front page" /
    "It's on the shelf (with a plate)". The sale still works.
  - **Sell spares** skips showcase and shelf copies, like copies a deck needs.
  - **Orvel's stake picker** (`Ante.Stakeable`, `Ante.Blocked`) skips showcase and shelf copies, with Orvel's line
    if one is chosen some other way: take it off the shelf first.
  - **Bond trade** (`CardUnlocks.Trade`) skips them as the card you give.

### 1.6 Data and save

All new lines are optional; absent means the default; each is written only when non-default, so an untouched old save
is byte-identical after a save.

```
front 0 1201 46986414          # slot copyId code: the hero is copy 1201 (code kept to name it if the copy goes)
front 3 877 89631139
shelfstands 6                  # stands owned (default 4; written only above 4)
shelf 0 1033 23995346          # stand copyId code
shelf 1 950 74677422
plate 1033 grade 2026-11-29    # copyId text-kind engraved-date
```

- `front` and `shelf` lines store the code next to the id only to name a vanished copy; the id is the truth.
- Load keeps the lines as read; pruning happens when the Album builds its index (so the note can name what left), then
  the next save writes the pruned state.
- An **older build** drops `front`, `shelf`, `shelfstands` and `plate` on its next save (Profile.Load keeps no unknown
  lines). Bought stands and plates would be lost, while their `spent` ledger lines stay, so the ledger still balances.
  This is the same risk every new key has; say it in the release notes, nothing more.

### 1.7 Edge cases

- **Spoilers:** none possible. The front page and case show only copies you own; their panels are the normal panel.
- **New Game+:** nothing resets (`NewGamePlus` keeps the collection).
- **A copy in both places** (hero and a stand): allowed; they're different displays.
- **Filters** don't apply to the Front tab (it's a fixed page). Search, sort and Every-copy are hidden there.
- **The Appraisal tab** keeps its top 36. The front page's Odile's picks are its first entries, by design: one ranking.
- **Reduced motion:** placing, swapping and stand changes are instant.
- **Performance:** the hero may use one `SlabView.Create` (single slab, allowed). Stands and case wells use
  `SlabView.Rim`/`RimGlass` only (facts B6: many full slabs have never run). At most 10 stands + 8 wells live.

### 1.8 What to test

Harness (engine; each fails without its code):
- `front`/`shelf`/`shelfstands`/`plate` round-trip; an old save with none loads with 4 stands and no picks; a save with
  none is byte-identical after load+save.
- Prune: sell a showcased copy, lose a shelved copy on a stake (scripted), crack a shelved slab: Build prunes exactly
  the right slots and returns the right notes; the plate survives a crack and dies with a sale.
- Odile's picks fill every unfilled slot with distinct copies, never a copy already placed, in `Top` order.
- Stand and plate buys: refused before `LibraryOpen`, refused with too little DP (no DP moves), pay exactly once,
  stop at 10 stands; LedgerCheck lists the new kinds; `--arbitrage` 0 DP-positive (pure sinks, no sell path).
- `Ante.Stakeable` excludes showcase and shelf copies; `SellSpares` skips them; `Trade` won't give one.

App check (`-albumcheck` steps, each failing without its feature): opens on Front at a fresh launch; a fresh save's
front page has 10 faces; place, swap, make hero, take off; a test save with 6 slabs shows 4 stands + 2 case wells +
the ledger and no empty page; a test save with 0 slabs shows the empty-case state; the vanished-copy note; screenshots
of each. Rerun `-albumcheck` v1 steps, `-focuscheck`, `-layoutcheck`.

### 1.9 Size

Engine (lines, prune, picks, buys, protections in Ante/SellDesk/Trade, tests): **1.5 days**. Unity (Front tab, place
mode, bookplate, stands, case pages, ledger, dialogs, keys and pad, check): **2.5 days**. **About 4 agent build days.**

---

## 2. JAK-41 (T2 + T3): stamps, covers and themed spreads

### 2.1 What the player gets

1. **Stamps** for album milestones: an inked stamp that thumps onto the bookplate and shows as a small seal on the
   book's spine, with a line from the character who stamps it. 15 stamps in all.
2. **Covers**: the album's look (cover, spine, page edges, corner pieces) drawn in code. One to start, 7 earned by
   stamps and spreads, and 5 premium covers sold post-game as a DP sink (owner decision 8: 4-6).
3. **Spreads**: 8 themed two-page spreads of 8-12 pockets each (`campaign/spreads.txt`), on a third shelf of the Sets
   tab, each curated by a character, filling by themselves from your collection.

All rewards are cosmetic or story (owner decision 7): never DP, tokens or cards. The one card is Gus's keepsake, which
owner decision 9 allows and section 3 specifies; it's paid by a stamp but it's JAK-42's.

### 2.2 Milestones (stamps)

**One source of truth.** Every measure is a number the player already sees somewhere, so a stamp can never disagree
with a count on screen:

| Measure | Definition | Where it's already shown |
|---|---|---|
| Cards | `Collection.Distinct` (base codes owned, any copy) | Cards tab header, Appraisal |
| Sets complete | `Profile.SetsDone.Count` | Sets shelf, Appraisal |
| Master sets | sets whose "Every rarity" is full (owner decision 5's count) | Sets shelf |
| Slabs, Gem Mint slabs | copies with `Slab > 0`, with `Slab == 10` | Appraisal, slab case ledger |
| Spreads finished | recorded spread stamps (2.4) | Spreads shelf |

**The stamps** (all steps **[PLACEHOLDER]**):

| Id | Earned at | Voice | Reward |
|---|---|---|---|
| `cards-100` | 100 cards | Gus | Stamp |
| `cards-250` | 250 cards | Gus | Stamp |
| `cards-500` | 500 cards | Gus | Stamp + cover **Shop Cloth** |
| `cards-1000` | 1,000 cards | Gus | Stamp |
| `cards-2000` | 2,000 cards | Gus | Stamp + cover **Stitched Leather** |
| `cards-4000` | 4,000 cards | Gus | Stamp |
| `sets-1` | first set complete | Gus | Stamp (the existing `first-set` scene stays the moment; no second line) |
| `sets-3` | 3 sets complete | Gus | Stamp |
| `sets-10` | 10 sets complete | Gus | Stamp + cover **Gilt Edge** |
| `master-1` | first master set (every rarity) | Odile | Stamp + cover **Archive Board** |
| `slab-1` | first slab | Odile | Stamp |
| `gem-1` | first Gem Mint slab | Odile | Stamp + cover **Gauge & Gilt** |
| `spread-1` | first spread finished (not counting First Pages, 2.4) | the spread's curator | Stamp |
| `spreads-8` | 8 spreads finished (the Road excluded) | Gus | Stamp + cover **Patchwork** |
| `gus-last-page` | Gus's first ten sets complete (3.3) | Gus | Stamp + **Gus's keepsake card** (JAK-42) |

Plus one cover from a spread (Hollis's Lecture pays **Hollis's Bookplate**, 2.4). 7 earned covers.

**Where the research and this page disagree:**
- The research's ladder is 10/25/50/100/200/400 **versions**. Not used: versions inflate (one card in three rarities
  is three), aren't shown as a headline number anywhere, and the starter deck alone clears 10/25/50 before the Album is
  given. The owner's mid-campaign save has 631 distinct cards; doubling steps of **cards** from 100 to 4,000 keep the
  first stamp in the first hour and the last one late in the post-game. The steps must be checked against real counts:
  the build agent prints `Collection.Distinct` at each band's clear from `--campaign-sim` and from the owner's save
  copy, and the Economy/Game designers retune before ship.
- The research's "last rung below 100%" is kept in spirit: no stamp needs *every* anything. "8 spreads", not "all
  spreads"; Gus's ten sets, not every set.
- Kept from the research: few, spaced, passive stamps (15, inside its 8-15 cap), shown once at the moment, revisitable
  on the bookplate.
- Cut from the binder design: `slab-10` and Hollis's per-era bookplates (every on-sale set of a band's era is
  hundreds of cards per band; the owner has 0 sets complete mid-campaign). Hollis gets his spread instead.

**Rules:**
- **Recorded once, never re-tested** (pillar 6): when a measure first meets a step, the stamp is written with the date.
  Selling down to 499 cards later changes nothing.
- **Old saves:** every stamp already met is recorded on the first check after the update (the owner's save gets
  `cards-100`, `-250`, `-500` and `slab-1` at once). They land together on the next Album open (below).
- **New Game+** keeps stamps (it keeps everything collected).
- Unearned stamps show on the bookplate as faint outlines with their requirement ("500 cards · 431 of 500"), so the
  goals are visible. Exception: `gus-last-page` shows as Gus's sealed back page (3.3), not as a requirement line on the
  bookplate.

**When a stamp is noticed** (the campaign screen has no toasts; `setcomplete` scenes fire only from duel grants):

1. **Checked:** the cheap measures (cards, sets, slabs, Gem Mint, Gus's ten) are checked wherever `CheckSets` already
   runs (shop buys, Card Trader, van, Grading Desk collect, Recipe Book) and in every duel-result path. Master sets and
   spreads need the Album's index, so they're checked when the Album builds it (on open, and after a Find in packs
   buy).
2. **Told:** a new stamp found outside the Album adds one line where that screen already reports: a results row on the
   duel results ("A new stamp waits in your Album"), or the status line after a shop or desk action ("...and a new Album
   stamp."). The campaign bar's **Album button carries a stamp mark** while any stamp hasn't landed yet.
3. **Shown:** the next Album open goes to the Front tab first and lands every waiting stamp on the bookplate, oldest
   first (0.4 s each **[PLACEHOLDER]**, any input finishes them all at once; instant under reduced motion), then shows
   the last one's line in the status line, with "+2 more stamps" when several landed. A stamp that pays a **cover** also
   plays a short scene (2-3 lines) **before** the Album opens, through the same path as `album-gift` (`PlayStory`,
   trigger `albumcover:<cover id>`). At most **2** cover scenes per open; the rest play on later opens (their stamps
   still land). The mark clears when every stamp has landed.

### 2.3 Covers

- **What a cover changes:** the book's outer frame around the pages, its spine, the page edges and corner pieces, and
  the bookplate's border. Never pocket, text or rarity colours: every cover keeps the v1 contrast (text floor 14,
  words beside colours). Drawn in code (Technical Artist), no pictures.
- **Where it's chosen:** the bookplate's "Cover" button opens the **cover drawer**: every cover as a small closed
  album. Owned: pick to wear (free, instant). Earned but not yet: a silhouette with its stamp's requirement. Premium,
  post-game: its price in the buy dialog. Premium covers are **not listed at all before `LibraryOpen`** (no saving-up
  pressure in the climb); once the Library opens, Gus mentions them once (scene `album-covers`).
- **Earned covers** (7): Shop Cloth, Stitched Leather, Gilt Edge, Archive Board, Gauge & Gilt, Patchwork, Hollis's
  Bookplate. Plus the default **Gus's Old Album** (worn brown leather), always owned. Working names; Narrative and the
  Technical Artist finalise.
- **Premium covers** (5 **[PLACEHOLDER]**, owner decision 8): named as materials, not rarities (research §4): **Zip
  Folio**, **Brass-Cornered Ledger**, **Night Lacquer**, **Tooled Leather**, and one vanity top, **Gold Leaf**. Range
  2,500-10,000 DP (owner decision 8); exact prices and the ledger kind (proposal `album.cover`) are the Economy
  Designer's. Bought in the drawer, worn at once, never sold back, never refunded. Pure sink.
- Where the research disagrees: it suggests ~25 cosmetic items in 4 tiers. Not now: owner decision 8 sets 4-6 premium
  covers, and the stands and plates (section 1) add the rest of the Album's sink. A larger catalogue is a later ticket
  if the bank still overflows.

### 2.4 Themed spreads

**What a spread is.** A named two-page spread with 8-12 pockets, a curator, the curator's one-line note, and a stamp
of its own when finished. It lives on a third shelf of the Sets tab: **Sets · Themes · Spreads**.

**The decision it creates:** a small, named goal to aim packs, trades and grading at ("I need a Gold Rare for Odile's
case"). Rule slots let different luck finish the same spread.

**Rules:**
- **Fills by itself.** Each open, the Album matches your copies to the slots; nothing is placed by hand, nothing is
  locked away, nothing stops you selling. A filled pocket shows the copy that fits (the best one: highest `Shown`,
  then value). Manual placement was considered and rejected: it adds a save list of copy ids per slot, more missing-copy
  cases, and a chore, for no new decision.
- **Different cards per spread:** every slot needs a different card (base code). "Nine Gem Mint slabs" means nine
  different cards. A copy can count in several spreads at once (spreads are views).
- **Matching:** each slot lists the cards that fit; the Album finds the largest set of filled slots with different
  cards (bipartite matching; at most 12 slots, so cheap), preferring to fill earlier slots, then better copies.
  Deterministic: the same collection always shows the same pockets.
- **Finished** when every slot is filled at one check. The spread's stamp is recorded with the date and never re-tested
  (pillar 6). If you later sell a slot's card, that pocket goes back to its empty rule text, and the page keeps its
  stamp ("Finished 2 December 2026").
- **Empty pocket:** shows the slot's rule in words ("Any Ultra Rare Dragon, or rarer"; "Vera's signature card"), and
  where to get it when the slot names one card (the v1 where-to-get words).
- **Guaranteed paths:** every slot must have at least one fitting card that can be got by the time the spread opens: a
  pack on sale, a gift the player can still earn, or the Card Trader. A harness check enforces it (2.6). No brutal last
  slot: no slot may need a card whose only source is a pull rarer than 1 in 100 packs **[PLACEHOLDER]** (Economy
  Designer checks odds).
- **Opens:** each spread has `opens:` conditions (shop era, level, a story scene seen). Until they hold, it's a sealed
  spine with **no name** ("A spread for later"), counted as "+3 more later". Once open, it stays open (a `seen
  album-spread:<id>` key), including after New Game+ sends the shop back to its first era.
- **Spoilers inside an open spread:** a `card:` slot whose card has no printing on sale and isn't owned is a sealed
  pocket ("Not in the shop yet"), no name. A `sig:` slot for a rival you haven't met reads "A rival you haven't met";
  met but not beaten: "{rival}'s signature card", the card's name hidden until you own it or it's on sale. Rule slots
  never spoil (their text is generic).
- **Rewards:** the spread's stamp, the curator's done line (status line, plus a 2-line scene for the first finished
  spread only), and for Hollis's Lecture a cover. Never DP, tokens or cards: a spread that paid DP would make buy packs
  → finish spread → DP a loop.
- **First Pages** (below) finishes on the first visit for almost everyone. That's the onboarding beat: the first spread
  finishes in front of you, so the player sees how spreads work with no chance to fail. It doesn't count for `spread-1`.

**The launch spreads** (8; slots and cards **[PLACEHOLDER]**, Narrative writes notes, the build agent checks paths):

| Id | Title | Curator | Slots | Rule | Opens |
|---|---|---|---|---|---|
| `first-pages` | First Pages | Gus | 8 | Any 8 cards from your starter deck | Always |
| `ryos-notebook` | Ryo's Notebook | Ryo (rookie-ryo) | 12 | One Common from each of the shop's first 12 booster sets | Always; each slot's set must be on sale (sealed pockets until then) |
| `first-box` | Gus's First Box | Gus | 9 | Nine named cards from the first booster set | Always |
| `rivals` | Rivals' Signatures | Vera | 10 | The signature cards of the Beginner and Novice bands' 10 rivals | Always (slots per 2.4 spoiler rule) |
| `lecture` | Hollis's Lecture | Hollis | 8 | One card first printed in each span: 2002-04, 2005-07, 2008-10, 2011-13, 2014-16, 2017-19, 2020-22, 2023-26 | After Hollis's first scene; later spans sealed until on sale. Pays **Hollis's Bookplate** |
| `foil-case` | The Foil Case | Odile | 9 | One card each at Rare, Super, Ultra, Secret, Ultimate, Ghost, Gold, a Parallel, and a Starfoil/Mosaic/Shatterfoil | After the Grading Desk opens |
| `dragon-shelf` | A Shelf of Dragons | Kit | 10 | Ten different Dragon monsters at Ultra Rare or rarer | Intermediate band |
| `gem-row` | Gem Mint Row | Odile | 9 | Nine different cards in Gem Mint slabs | Post-game (`LibraryOpen`) |

Plus `the-road` (JAK-42, 3.2), which uses the same engine and doesn't count toward `spreads-8`.

Where the research disagrees: it suggests 20-30 spreads, mostly 6-9 slots. Not at launch: the ticket asks for 8-12
pockets, and 8 well-tested spreads beat 25 unchecked ones. The format is data, so more spreads are a data change. The
research's "Three Starlights" (3 slots) is dropped: under the 8-pocket floor, and Starlight-only slots are the brutal
last piece.

### 2.5 Data and save

**`campaign/spreads.txt`** (new; ProjectSetup already copies `campaign/*.txt` to StreamingAssets). Format header and
examples:

```
# The Album's themed spreads (docs/dev/ALBUM-NEXT-DESIGN-2026-11-29.md section 2.4). Each spread fills by itself from
# your collection: every slot needs a different card. Finishing one pays its stamp (and pays: below), never DP.
#   spread: <id> | <title> | <curator: a character id>
#   opens: <condition>        any number, all must hold: always | level:<n> | era:<yyyy> (the shop's) | after:<scene id>
#                             | library (post-game) | road (the Borrowed Road has opened)
#   note: <text>              the curator's line on the page (about 100 characters at most)
#   done: <text>              the curator's line when it's finished
#   pays: cover:<id>          optional; nothing else is allowed
#   count: no                 optional: not counted for the spread stamps (First Pages, the Road)
#   slot: <rule> [<rule>...]  8 to 12, in page order; rules on one line must all hold:
#       card:<code>[,<code>]  that card (any listed code; any copy)
#       sig:<character>       that rival's signature card
#       set:<prefix>          printed in that set (the copy's own printing, or any printing of the card)
#       rarity:<word>[+]      a rarity whose name has that word ("secret"); "+": that rarity's price rank or rarer
#       slab:<grade>[+]       a slab at that grade ("+": or better)
#       printed:<yyyy>-<yyyy> the card's first printing falls in those years
#       race:<word> type:<word> attr:<word>
#       starter               a card in your starter deck
#       road:<rank>           the card the Borrowed Road paid for that rank's first clear (3.2)

spread: foil-case | The Foil Case | odile
opens: after:grading-desk-open
note: One of every finish. Not the rarest. The ones that catch the light differently.
done: That's a proper case. Every shine accounted for.
slot: rarity:rare
slot: rarity:super
slot: rarity:ultra
slot: rarity:secret
slot: rarity:ultimate
slot: rarity:ghost
slot: rarity:gold
slot: rarity:parallel
slot: rarity:starfoil

spread: lecture | Hollis's Lecture | hollis
opens: after:hollis-intro
pays: cover:hollis-bookplate
note: Eight eras, one card each. Bring me the oldest you can find from each.
done: A full syllabus. I may have to give you a grade.
slot: printed:2002-2004
slot: printed:2005-2007
...
```

(Scene ids above are placeholders; the build uses real ids from story.txt.)

**Save lines** (all optional, written only when non-default):

```
albumstamp cards-500 2026-11-29 1     # stamp id, date recorded (yyyy-mm-dd), landed on the bookplate (0 waiting, 1 shown)
albumstamp spread:foil-case 2026-12-02 0
cover stitched-leather                # the cover worn ("" = Gus's Old Album, not written)
coverown zip-folio                    # one per premium cover bought (earned covers derive from stamps)
seen album-spread:lecture             # a spread has opened (stays open), in the existing Seen set
seen albumcover:gilt-edge             # a cover scene played (Story's own Seen key)
```

- Earned covers are **derived** from recorded stamps (never stored), so they can't drift from them.
- A `cover` naming a cover you don't own (a bad edit, an older build's loss of `coverown`) falls back to the default.
- Unknown stamp ids (a stamp removed in a later build) are kept as read and written back, ignored for drawing.

**Engine needs** (for the spec; names are proposals): `AlbumMilestones.Check(profile, circuits, index?)` returning
newly recorded stamps (cheap path when `index` is null); `Spreads.Load(path)` returning an empty list when the file is
missing; `SpreadPage Match(Spread, AlbumIndex, profile)`; a `Story` trigger family `albumcover:<id>` plus
`album-covers`, whitelisted in `CampaignTest.TriggerOk`.

### 2.6 Edge cases

- **Old saves:** retroactive stamps record on the first check and land together on the first open (2.2). No cover
  scene storm: at most 2 per open.
- **Two stamps in one action** (a pack completes a set and crosses 500 cards): both recorded, one status line, both
  land on the next open.
- **Stamp met while the Album is open** (a Find in packs buy): recorded at the rebuild, lands at once on the bookplate
  if the Front tab is showing, else next time the Front tab shows. Cover scenes wait for the next open (no scene inside
  the Album: it has no story hook).
- **A spread's file is missing or bad:** the Spreads shelf is hidden; `--campaign-test` fails on a bad file.
- **A spread edited after you finished it** (more slots in a later build): the stamp stays; the page shows the new
  empty slot. Pillar 6 wins.
- **Era-limited play (Historic Rules):** spreads and stamps are the same; the shop's era already gates what's on sale.
- **Copies at the desk** count for spreads and measures (as `Progress` counts them).

### 2.7 What to test

Harness:
- `spreads.txt` parses with no problems; every curator exists; every `pays:` cover exists; 8-12 slots each; every rule
  word known; every slot has a path by its `opens:` (packs on sale at that era/level, a gift, or the Trader); no `card:`
  in a spread that opens before that card's first shop era (spoiler).
- Matching: a hand-built collection fills the expected pockets; different cards per spread; deterministic twice; a
  12-slot spread over a 20k-copy collection under 5 ms **[PLACEHOLDER]**.
- Stamps: each step records once with a date; selling below a step keeps it; an old save records the met ones on the
  first check; `albumstamp` round-trips; New Game+ keeps them; `landed` flips only when shown.
- Covers: earned covers derive from stamps; premium refused before `LibraryOpen` and without DP; paid once; worn at
  once; LedgerCheck lists the kind; `--arbitrage` 0 DP-positive.
- `CampaignTest.TriggerOk` knows `albumcover:` and `album-covers`; the text check covers every new line.

App check: a save at 499 cards buys a pack in the shop → the status line names the stamp and the Album button shows the
mark; opening lands it and plays the Shop Cloth scene; a save with 4 waiting cover stamps plays 2 scenes, then 2 next
open; First Pages finishes on the first visit; a spread with a sealed slot names nothing; the cover drawer before and
after `LibraryOpen`; reduced motion lands stamps instantly. Screenshots of each.

### 2.8 Size

Milestones and covers (engine 1 day; Unity bookplate stamps, landing, mark, drawer, buy 1.5 days; cover painting by the
Technical Artist 1 day in parallel): **about 3.5 days.** Spreads (parser, matching, harness checks 1.5 days; Unity
shelf and spread pages 1.5 days; data entry 0.5 day, Sonnet): **about 3.5 days.** **JAK-41 total: about 7 agent build
days.** Recommendation: split it into JAK-41a (stamps and covers, with the gift card from JAK-42) and JAK-41b
(spreads), built in that order; 41b reuses the bookplate's stamp drawing.

---

## 3. JAK-42 (T4): the Road page and Gus's gift card

### 3.1 Can the gift card ship before the Road?

**Yes, and it should ship with JAK-41a.** The gift is paid by an Album stamp (`gus-last-page`), not by the Road. It
needs only the keepsake rules (3.4), the back page and one scene. The Road page waits for JAK-26 and needs from it only
one record (3.2). Split JAK-42 into **42a: Gus's keepsake** (with JAK-41a) and **42b: the Road page** (after JAK-26).

### 3.2 The Road page (42b)

**What the player gets.** Once the Borrowed Road has opened (its invite scene seen), a new spine on the Spreads shelf:
**The Road**, a spread of **11 sealed pockets**, "Road Rank 0" to "Road Rank 10", curated by Kit. A sealed pocket is a
plain dark pocket with a keyhole and "Road Rank 4 · ?????" and nothing else: no name, rarity, hint or count (owner
decision 11; the Balatro "?????"). When you first clear a rank, its pocket opens with the card the road paid, with a
slow reveal the next time you look (Technical Artist / Audio: the v1 stamp-landing moment, once per pocket).

**Where the research disagrees:** it suggests staged hints (?????, then a half-line hint, then the name). Not for the
Road: owner decision 11 says mystery, and the ranks themselves are the visible goal; a hint would spoil the end game's
one power reward. Kept from the research: mystery pockets are **outside every count** (2.2): the Road doesn't count for
`spreads-8`, and its 11 cards count for `Collection.Distinct` only as the real cards they are.

**What the Road must record (requirement on JAK-26's spec).** Nothing records today which copy a rank paid, and
`CopySource.Reward` is shared with every other gift. The Road's save (its `RoadState` lines, written with the rest of
the road's state) gains one line per first clear:

```
roadcard 4 74677422 1388       # rank code copyId, written once, at the first clear of that rank, never rewritten
```

and a read-only accessor for the Album, proposal: `IReadOnlyDictionary<int, (uint code, int copyId)> RoadState.RankCards`
plus `bool Road.IsOpen(profile)` (already in the spec). **No new `CopySource`:** an older build parses an unknown source
as `Old` on copy lines and rejects it entirely on rail/stake lines (`ReadCopy` returns null), which would lose a copy.
The copy stays `Reward`; the `roadcard` line is what marks it.

**The pocket shows**, in order:
1. the recorded copy, if it still exists;
2. else your best other copy of the recorded card, tagged "Not the Road's own copy";
3. else a ghost with the card's **name** (it was earned, so no longer a secret) and "Sold" or "Gone".

Road cards are sellable (ENDGAME owner decision 6: `--arbitrage` proves selling all 11 returns less than the fares), so
the Album doesn't protect them beyond the 1.5 warnings if they're on the front page.

**Edge cases:** an old Road save from before this line (if the Road ships first): the pocket for a rank cleared before
the `roadcard` line existed shows "Cleared" and the card it would have paid, found by matching the road's rank list in
`road.txt` against your copies (best match, tagged "Not the Road's own copy") **[decide in the Road spec]**; the Road
not open: the spine doesn't exist; New Game+: nothing resets; route-code runs pay nothing, so they never write a
`roadcard`.

**Test:** harness: `roadcard` round-trip, written once per rank, never on a route code; the Album's Road pocket states
1-3 from scripted states; sealed pockets carry no card data (the slot type has no name field until revealed). App check:
the spine appears only after the invite; a sealed pocket screenshot shows only rank and ?????; a cleared rank reveals.

**Size (42b):** **about 1 agent build day** after JAK-26, given the spread engine from JAK-41b.

### 3.3 Gus's back page and the keepsake (42a)

**What the player gets.** The last page of the Front tab is **Gus's page**: one pocket and Gus's handwriting.

- **Before:** the pocket is sealed ("?????") with Gus's note and the goal in plain words with progress: "Gus's first
  ten: 4 of 10 sets complete", the ten sets listed by name as they open in the shop (sealed sets as "a set for later").
  The reward is a mystery; the goal is not (research §6: keep the hunt honest).
- **The moment:** when `gus-last-page` is recorded, the next Album open plays Gus's scene first (trigger
  `albumcover:`-style, id `album-gus-card`; 3-5 lines; the emotional peak of the Album), then the Album opens on Gus's
  page with the keepsake in the pocket.
- **After:** the pocket holds the keepsake in its slab. Its label carries an extra line, "FROM GUS'S ALBUM". The panel
  says "A keepsake from Gus. It can't be sold, staked, traded or graded." It plays in decks like any copy.

**The milestone: Gus's first ten** **[PLACEHOLDER; owner decision 2]**. The first ten booster sets the shop sells
(2002-2004: the sets Gus collected "back in '04"), all complete. That's about 1,000 distinct cards, a long post-game
goal, reachable by packs and the Card Trader. The list of sets is data (a `milestone: gus-last-page | sets:...` line in
`spreads.txt` or a constant the spec picks) so it can be tuned without code. Why not the binder design's "every set of
the Beginner and Novice eras": that's ~70 sets, and the owner has none complete mid-campaign; it would be the
impossible last piece the research warns about.

**The card** **[PLACEHOLDER: Narrative and Economy pick it]**: one fixed card, the same for everyone, so its story can be
written. Constraints: a card first printed in one of Gus's ten sets; a real printing at that card's rarest rarity in
those sets (so the label is honest); not a power card (no staple, nothing on any ban list's Forbidden or Limited rows);
low sale value is irrelevant because it can't be sold. **Grade: a 9 slab, Mint, floor 9** (Gus: twenty years in a pocket
makes a nine; "the tenth point is my thumbprint"). Not a 10, so it never tops the Gem Mint chase.

### 3.4 Keepsake rules (the new copy flag)

Today a gift isn't truly unsellable: grading adds the fee to `Paid`, a rail buy-back adds its price, and Orvel's
`Ante.Stakeable` has no Paid, Source or slab test (facts D12). So the keepsake is a **new copy flag**, not a Paid test.

| Path | Rule for a keepsake | Who says it |
|---|---|---|
| Sell desk, van, Sell spares | Refused; never offered in bulk | Desk/van words: "A keepsake from Gus: not for sale." |
| Orvel's table (`Stakeable`, `Blocked`) | Never offered; refused if chosen | Orvel's line |
| Moth's rail, buy-back | Can't reach the rail (can't be staked) | — |
| Grading Desk (submit, crack, resubmit) | Refused | Odile's line |
| Bond trade (give side) | Never offered | — |
| Arrival rule (4th identical copy refused) | Exempt: the keepsake always arrives and never counts toward a version's 3 kept copies, nor pushes another copy out | — |
| Decks, Album, Progress, Distinct | Counts like any copy | — |
| Value | Shown as Odile's estimate (honest); "sells for 0" | Appraisal |

Economy Designer: the money side (it adds no DP path because nothing pays for it; `--arbitrage` gets a loop proving no
action on it moves DP).

**Data.** An optional **15th copy field**, `keep`: a word, written only when set (with the three printing fields
written as `-` when empty, as today):

```
copy 10000001 UltraRare 9 3141592 1502 Reward 0 9 9 0 0 0 LOB-001 2002-03 gus
```

- Old build: ignores the 15th field and drops it on its next save. The copy survives as a Paid-0 gift slab (it sells
  for 0 anyway, but could then be staked or graded). Accepted downgrade risk, release-noted.
- Other copy writers (`ReadCopy`/`CopyFields` for the rail, holds and stakes) carry the field so it can't fall off on a
  path the rules forbid anyway.
- A new public method on `CardUnlocks` (`Give` is private) makes the keepsake: the fixed card, its printing, Slab 9,
  Floor 9, Paid 0, `keep gus`, and records nothing in the ledger. Given **once** (scene Seen key plus a check that no copy
  with `keep gus` exists), so a replayed scene or a load mid-scene can't give two.

### 3.5 Edge cases (42a)

- **Card data missing** (a mod removed the card): the stamp records, the scene skips the hand-over line, the pocket
  stays sealed with "Gus will find it" and the gift is given when the card returns. Never a crash.
- **The player already owns the card**: fine; the keepsake is a separate copy (arrival rule exempt).
- **Before JAK-40 ships:** none (42a ships after 40).
- **A save edited to add `keep gus` to another copy:** honoured (it's the player's save); the "given once" check then
  sees a keepsake and never gives one. Not worth defending.

### 3.6 What to test (42a)

Harness: the keepsake copy line round-trips with and without printing fields; an old copy line loads with no `keep`;
Sell desk, van, Sell spares, `Stakeable`, `Blocked`, desk submit and crack, and `Trade` each refuse or skip it (one
test each, each failing without its rule); the arrival rule exempts it with 3 identical copies owned; given exactly once
across scene replays and save/load; `--arbitrage` 0 DP-positive with a keepsake loop. App check: Gus's page sealed with
progress on a fresh save; a save with the ten sets done plays the scene and shows the slab with its label line.

### 3.7 Size (42a)

Flag, protections, give, tests (engine): **1.5 days**. Back page, scene wiring, label line (Unity): **1 day**.
**About 2.5 agent build days.**

---

## 4. JAK-43: the two player-facing rules

(The page-turn sound, foil sweep, shared Find in packs panel and editor link are designed by others.)

### 4.1 Remembering the Album's view across sessions

**Rule: the Album remembers how you like to look, not what you were looking for.**

| Remembered across sessions (saved) | Not remembered (as v1) |
|---|---|
| Cards tab: sort, direction, pages or grid, Every copy | Filters, chips and the search box (cleared on every open) |
| Sets tab: which shelf (Sets, Themes, Spreads), the set sort, the theme sort | The open set, the checklist's All/Missing/Owned chip |
| | The page, spread and cursor |

- **Which tab opens:** the **first open of each app session opens on the Front tab** (once JAK-40 ships; before that,
  on the saved last tab). Later opens in the same session reopen exactly where you were, as v1 does. "Open in Album"
  from the shop still opens that set's checklist.
- **Why not the page:** between sessions the collection changes (new copies shift every later pocket), so "page 37"
  points at different cards; the research's "save per set: page, filter, sort, search text, last pocket" is rejected
  for that reason, and filters are rejected because a filter you forgot you set hides cards (the v1 Gwent trap: "never
  hide owned cards by default").
- **Saved when the Album closes**, with the existing `album` line. One new optional line of `key=value` words, so later
  builds can add keys and unknown keys or values fall back to defaults:

```
albumview sort=Value desc=1 layout=pages every=0 shelf=themes setsort=closest themesort=release
```

- Default values are v1's (set number, ascending, pages, per card, Sets shelf, Release order). Written only when one
  differs.
- **Why the save and not PlayerPrefs:** app checks run with fresh `-mods` folders; PlayerPrefs would leak the owner's
  view into every check and make them order-dependent.
- **Test:** harness round-trip, unknown keys ignored, bad values default; app check: change sort and layout, quit,
  relaunch: Cards tab shows them; filters and search are empty; the first open lands on Front.
- **Size:** **0.5 day.**

### 4.2 Keyword search tags

**Rule: a word starting with `#` is a tag; every other word searches names and set codes as today.**

Why a sigil (the research and the ticket's examples use plain words): plain keywords collide with real card names.
"gem" (the Gem-Knights), "gift" (Gift of the Mystical Elf), "ghost" (Ghostrick), "gold" (Gold Sarcophagus), "rare"
(Rare Metal Dragon), "secret" (Secret Village of the Spellcasters) would each silently stop finding cards by name. `#` is
one key, reads as "tag" to all ages, and appears in no card name. (Owner decision 1 offers plain words instead.)

**The tags.** Each tag uses **exactly** the predicate of the chip or filter of the same meaning, so a tag and its chip
can never disagree (the research's Hearthstone "missing" trap):

| Tag | Matches (a copy, unless "card") | Same as |
|---|---|---|
| `#slab` | `Slab > 0` | Slabs chip |
| `#raw` | `Slab == 0` | — |
| `#gem` | `Slab == 10` (a raw copy never shows 10: the hidden grade stays hidden) | — |
| `#mint` | `Shown >= 9` | — |
| `#foil` | the rarity's finish isn't plain (`Rarities.FinishOf`), whatever the foil display setting | — |
| `#spare` | a spare copy (`Collection.Spares`) | Spares chip |
| `#picked` | picked in a saved deck | Picked chip |
| `#desk` | at the Grading Desk | At desk chip |
| `#original` | carries an original text | Original text chip |
| `#new` | new since the last close | New chip |
| `#wish` | card on your wishlist | Wishlist chip |
| `#gift` | the Sell desk refuses it as a gift (`Paid <= 0`, keepsakes included) | — |
| `#front` | on the front page or the shelf (JAK-40) | — |
| `#<rarity word>` | any rarity whose name has that word: `#secret` = Secret, Prismatic Secret, Gold Secret, Extra Secret, Platinum Secret, Quarter Century Secret; `#gold`, `#ghost`, `#ultra`, `#super`, `#parallel`, `#starlight`, `#common`... | Rarity filter |
| `#monster` `#spell` `#trap` `#normal` `#effect` `#ritual` `#fusion` `#synchro` `#xyz` `#link` `#pendulum` (card) | the card's type | Card type filter |
| `#missing` + a set code | jumps to that set's checklist with Missing only (`#missing MRD`) | The checklist's ghosts, which equal `Progress` |

**How they combine:**
- **Every word narrows.** Tags AND each other, the name text, the chips and the filters.
- **Except:** two rarity tags, or two card-type tags, mean **either** (`#ultra #secret` = Ultra or Secret), since a copy
  has one rarity.
- **`-` means not:** `-#slab`, `-dragon`.
- **Copy tags describe one copy:** `#secret #slab` finds a slabbed Secret Rare, not a card with a Secret copy and some
  other slab. In per-card mode the pocket shows if any copy passes every copy tag, and its face is that copy. Negative
  copy tags remove copies: `#secret -#slab` finds raw Secret Rares.
- **Name words** left after the tags are joined into one phrase, as v1 searches ("blue-eyes white").
- **`#missing`:** the Cards tab holds only owned cards, so `#missing` never invents ghosts there. With a set code it
  opens that set's checklist on Missing only (other tags are ignored, with a hint); alone it does nothing and the hint
  says "Add a set code: #missing MRD".
- **Unknown tag** (`#shiny`): ignored, never treated as name text (which would find nothing), and the hint names the
  closest tag.
- **The hint line** under the box shows how the box was read: "Reading: #slab · #secret · name 'dragon'".
- **Where:** the Cards tab's search box only. Sets and Themes shelves keep their own name/code/year search. Tags are
  cleared with the box on every open (4.1).

**Test:** harness: for each tag, on a hand-built collection, the tag's result equals the chip's result exactly; the
combination rules (AND, rarity OR, negation, same-copy); parse of every tag and unknown tags. App check: `#slab` equals
the Slabs chip count on the owner's save copy; `#missing MRD` opens Metal Raiders on Missing only and its count equals
the shop row's missing count; the hint line. **Size: 1.5 days** (parser and predicates in the engine's `AlbumQuery`,
the hint and jump in Unity).

---

## 5. How the four tickets fit

| Order | Ticket | Needs | Size (agent days) |
|---|---|---|---|
| 1 | JAK-40 front page, slab case, shelf | v1 | ~4 |
| 2 | JAK-41a stamps and covers + JAK-42a Gus's keepsake | 40 (the bookplate, Gus's page) | ~3.5 + ~2.5 |
| 3 | JAK-41b spreads | 41a (stamp drawing) | ~3.5 |
| any | JAK-43 view memory and tags | v1 (the `#front` tag needs 40) | ~2 |
| last | JAK-42b the Road page | JAK-26 (the `roadcard` line), 41b | ~1 |

About **16-17 agent build days** in all, before review and evidence.

---

## 6. Requirements for the other designers

**Economy Designer:**
- Price: 6 stands (B4's ladder 2,500-15,000 is the starting point), plates, 5 premium covers (2,500-10,000). All
  post-game (`LibraryOpen`), all pure sinks, none refunded or sold back.
- Ledger kinds (proposal `album.stand`, `album.plate`, `album.cover`), LedgerCheck mix entries, `--arbitrage` loops:
  buy every stand/plate/cover (DP only falls), sell or stake a shelved copy (no refund), and the keepsake loop (no
  action on it moves DP).
- Confirm Gus's ten sets are reachable at a fair cost (packs plus Card Trader), and the `foil-case`/`gem-row` slots have
  no path rarer than the 1-in-100-packs floor.
- Check the stamp steps against `--campaign-sim` collection counts per band.

**Technical Artist:** the cover painter (8 earned/default + 5 premium, frame, spine, page edges, corner pieces; never the
pockets); the bookplate with stamp seals and the spine pips; stands (lit wooden shelf, brass plate); case wells (2x2,
label band visible) on `SlabView.Rim`/`RimGlass`; the keepsake label line; the sealed Road and Gus pockets (keyhole);
the reveal moment.

**Game Audio Engineer:** a stamp thump (landing; one sound per batch when several land at once, not one per stamp), a
stand "seat" clunk, a cover-change sound, the Road/Gus reveal. All respect `-mute` and the mixer; none plays under a
skip.

---

## 7. Screen states (for the UI Designer)

**Campaign screen**
- C1 Album button, normal. C2 Album button with the stamp mark (a stamp waits).
- C3 Duel results row: "A new stamp waits in your Album". C4 Shop/desk/trader/van status line with the stamp clause.

**Front tab**
- F1 Bookplate + showcase, no picks yet ("Odile's picks" header, every slot tagged).
- F2 Mixed: your picks and tagged Odile's picks.
- F3 Place mode (from "Put on front page"): slots highlighted, cursor on the first not-yours slot, Esc returns.
- F4 A placed pocket selected: Make hero / Move / Take off.
- F5 Stamps landing (one or a batch), then the line and "+N more stamps".
- F6 Bookplate stamps: earned (dated), unearned outlines with progress.
- F7 Cover drawer: owned, earned-not-yet (requirement), premium (post-game only), buy confirm, not enough DP, worn.
- F8 Vanished-copy note in the status line.
- F9 Fewer than 10 cards owned (test saves only): empty sleeves.

**Slab case**
- S1 Champion's shelf: stands with your slabs, with Odile's picks, "At the desk", a plate.
- S2 Add a stand (post-game, under 10 owned): confirm with price and DP, not enough DP, bought.
- S3 Engrave a plate: the text menu, price, confirm; re-engrave; plate on a moved copy.
- S4 Case pages 2x2, partial last page with Odile's ledger.
- S5 No slabs: empty stands, Odile's line, the ledger's "No slabs yet".

**Gus's page**
- G1 Sealed with progress and the ten sets (sealed ones unnamed). G2 The scene. G3 The keepsake in its slab.

**Sets tab: Spreads shelf**
- P1 Spines: open, finished (stamp and date), sealed "A spread for later" with "+N more later".
- P2 A spread page: filled pockets, empty with rule text, card slot with where-to-get, sealed "Not in the shop yet",
  "A rival you haven't met", "{rival}'s signature card".
- P3 Just finished: the page stamp, the curator's line (and the first-spread scene).
- P4 Finished, then a card sold: the stamp stays, that pocket empty.
- P5 First Pages on the first visit, finishing.

**The Road spine (42b)**
- R1 Absent before the road opens. R2 11 sealed pockets. R3 A rank revealed (first look plays the reveal).
- R4 Recorded copy gone: another copy tagged, or the named ghost "Sold".

**Cards tab**
- K1 Hint line reading tags. K2 Unknown tag with the nearest one. K3 `#missing` alone. K4 `#missing MRD` jump.
- K5 Panel: "Put on front page" button (and its key; free letters per facts B7: A, D, H, I, J, K, M, N, O, U, V, Y, Z),
  "On your front page" / "On the shelf" lines, the keepsake line.

**Other screens' refusals and warnings**
- Sell desk / van: keepsake refusal; "It's on your front page/shelf" confirm line. Orvel: keepsake and showcase
  refusal. Grading Desk: keepsake refusal.

---

## 8. Lines needed (for the Narrative Designer)

Lines under about 105 characters (story.txt rule). "Scene" = a story.txt scene; "status" = the Album's status line;
"UI" = interface words the UI Designer writes, not character lines.

| # | Who | When | Intent (one sentence) |
|---|---|---|---|
| 1 | Gus | First time the Front tab shows (status) | The best ones go up front, so show people what you're proud of. |
| 2 | Odile | Header while the front page is all Odile's picks (status) | She's filled it with your most valuable copies until you choose your own. |
| 3 | Odile | First visit to the slab case with slabs (status) | A slab deserves a case; she's pleased to see them standing. |
| 4 | Odile | Slab case with no slabs (status) | No pressure: a stand waits for the first card worth casing. |
| 5 | Odile | First stand filled by the player (status) | Brief approval of the choice. |
| 6 | Odile | Buying a stand (status) | A stand is for the cards you'd never sell. |
| 7 | Odile | Engraving a plate (status) | Brass remembers; a little dry humour. |
| 8 | Gus | Premium covers become available, once, post-game (scene `album-covers`, 2 lines) | A champion's album could wear something finer; he's ordered a few in. |
| 9-23 | Gus / Odile / curator | Each of the 15 stamps landing (status; `sets-1` reuses the first-set scene) | Short pride in that step, in the stamper's voice; the last cards stamp sounds like a life's collection. |
| 24-30 | Gus / Odile / Hollis | Each earned cover's scene (2-3 lines, trigger `albumcover:<id>`) | Hands the cover over with a reason tied to the milestone. |
| 31 | Gus | First visit to the Spreads shelf (status) | Small pages for small goals; they fill themselves. |
| 32-39 | Each curator | Each spread's `note:` | What the curator wants on this page and why it matters to them. |
| 40-47 | Each curator | Each spread's `done:` | Satisfaction, in character. |
| 48 | The first spread's curator + Gus | First spread finished, not First Pages (scene, 2 lines) | You've got the idea; there are more pages. |
| 49 | Gus | First Pages finishing on the first visit (status) | Your starter deck already filled a page: that's how it works. |
| 50 | Gus | Gus's page, before (the handwritten note) | Finish my first ten sets and I'll fill this pocket; no hint what with. |
| 51 | Gus (+ optional Vera) | `album-gus-card` scene (3-5 lines) | He gives the card that started his album; the emotional peak; it isn't for selling. |
| 52 | UI | Keepsake panel line | It's a keepsake: can't be sold, staked, traded or graded. |
| 53 | Odile | Desk refuses the keepsake | She won't crack Gus's slab; he'd never forgive her. |
| 54 | Orvel | His table refuses the keepsake | Even Orvel doesn't take what someone gave you. |
| 55 | Orvel | His table refuses a showcase/shelf copy | Take it off your shelf first if you mean it. |
| 56 | Moth | Van refuses the keepsake | Flat refusal, his style. |
| 57 | UI | Sell desk keepsake refusal; "It's on your front page/shelf" confirm | Plain, no character. |
| 58 | Kit | The Road spread's `note:` (42b) | The road keeps what it gives; eleven pockets, one per rank. |
| 59 | Kit | First Road pocket revealed (status, 42b) | A quiet line: the first one's yours. |
| 60 | UI | Vanished-copy notes, stamp clause, results row, hint lines | Plain words. |

---

## 9. Owner decisions

Questions that change what gets built. Recommendation first; it's what gets built if you don't answer.

1. **Search tags: how are they typed?**
   a) **`#slab`, `#foil`, `#missing MRD`** (recommended: no clash with card names).
   b) Plain words (`slab foil`), with quotes to search a name ("gem").
   c) `is:slab` (Scryfall style).
2. **Gus's keepsake: which goal pays it?**
   a) **Gus's first ten: the first ten booster sets the shop sells, all complete** (recommended; ~1,000 cards).
   b) Any 10 sets complete.
   c) Every booster up to 2005 (17 sets, ~1,800 cards).
3. **The Champion's shelf merge: keep B4's paid parts?**
   a) **Free showcase (10) and slab case; 4 free stands, 6 paid stands and paid plates, post-game** (recommended).
   b) Everything free; premium covers are the Album's only DP sink.
   c) Paid stands, no plates.
4. **Where are stands, plates and premium covers bought?**
   a) **In the Album, with a confirm that shows price and DP** (recommended; owner decision 15 kept: no DP in the header).
   b) In the Locker, beside the era mats.
5. **Spreads: fill by themselves, or does the player place copies?**
   a) **By themselves** (recommended: no chore, nothing locked away).
   b) The player places a copy in each pocket.
6. **Show the front page's hero on your duel plate?**
   a) **Yes, later: a "Front page" choice in the Locker's poster list** (recommended; a small follow-up ticket, not in JAK-40).
   b) Not at all.
   c) Yes, in JAK-40.
