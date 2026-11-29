# The card binder: design (Game Designer, 2026-11-29)

Linear: **JAK-39**. Design only: features, goals, rules, screens and states. A UI Designer does exact layout and words
next; a spec with interfaces follows. Inputs: [BINDER-RESEARCH](BINDER-RESEARCH-2026-11-29.md) (other games),
[BINDER-FACTS](BINDER-FACTS-2026-11-29.md) (the code, traps), [KEEP-COPIES-SPEC](KEEP-COPIES-SPEC-2026-11-28.md) (every
version kept), [CAMPAIGN.md](../CAMPAIGN.md), `campaign/story.txt`. Written against `main` cdd5219. The code wins.

Owner request: "a card binder for our collection. Maybe flip through pages and cards can be sorted by id, rarity,
condition, and value. I want to see like my most valuable cards and hunt for what I'm missing. Maybe a card has to be a
reward or end-game content for later too." Earlier: show copies by rarity, condition, printing and errata text.

Numbers marked **[PLACEHOLDER]** are hypotheses to tune in play.

---

## 0. Goals and pillars

**Fun hypothesis:** opening the album and turning pages of *your* cards feels like a real binder, and every empty pocket
says exactly how to fill it. If page turns feel good and the hunt is clear, the rest is extra.

| Pillar | What the player feels | Test |
|---|---|---|
| **1. It's mine** | Pride: my best copies, my slabs, my history, at a glance | A player can show their top 9 cards in 2 inputs |
| **2. The hunt is honest** | Every gap is visible and has a path; counts never disagree | The album's 41/144 equals the shop row's 41/144, always |
| **3. A book, not a spreadsheet** | Tactile: pages, pockets, a stamp when a set is done | Page turn under 0.25 s, never blocks input |
| **4. Safe and quiet** | No pressure: no timers, no DP, no power | The album has no Spend/Earn in v1; `--arbitrage` unchanged |

What "broken" looks like (decide before playtest): a count disagrees with the shop; a page hitches over 100 ms; a ghost
pocket names a card from a set the shop hasn't opened; a filter hides owned copies by default; the album pays DP.

---

## 1. Fantasy and name

**Name: the Album** (owner decision 1). "Binder" already means three things in this game (Alley stake binders,
Hollis's Unlisted binder, the Library's cup binders). "Album" is unused anywhere in code, data or story.

**Whose and where.** It is the player's own album: an old 9-pocket album Gus hands over from under the counter. It
travels with you, so it opens from anywhere in the campaign, not only the shop. Gus's line draws the line between the
words for good:

> old-gus: Binders are for trading, kid. Albums are for keeping. Here. It was mine before the shop.

(Draft lines in this page are for the Narrative Designer to rewrite; they set intent, not final words.)

**Who's in it:**
- **Gus** gives it (first open) and stamps finished sets (the existing set reward, now visible in the album).
- **Odile** (Grading Desk) writes the **Appraisal** page: what your copies are worth. It's her trade, and values come
  from her desk's pricing (`Pricing.V`).
- **Hollis** comments on era sets in later tickets (an era-complete milestone).
- **Vera**, **Kit**, **Moth**: cameo lines on later milestones only (T2/T3).

**How it opens:**
| Entry | v1? | Behaviour |
|---|---|---|
| Campaign bar button **Album** (between Recipe Book and Locker) | yes | Opens to the last tab and page used |
| A key (proposal **B**, for book; UI Designer confirms it's free on the campaign screen) | yes | Same |
| Card Shop: clicking a set row's "41/144" | yes | Opens the Sets tab at that set's checklist |
| Deck editor: "Show in album" on a card | later (T7) | Opens the Cards tab at that card's pocket |
| Controller: the campaign bar's focus order | yes | As any nav button |

The album is a campaign screen only (not the free-duel menu): it reads the campaign `Profile`.

---

## 2. Views

The album has **three tabs**: **Cards** (what you have), **Sets** (what you're hunting), **Appraisal** (what it's
worth). A fourth, **Front page** (showcase), comes later (T1).

### 2.1 Layout: pages or grid (owner decision 2)

- **Pages (default):** an open album, two facing pages, **3x3 pockets each = 18 pockets per spread**. LB/RB, Q/E (or
  PageUp/PageDown), the mouse wheel and on-screen arrows turn the spread. A page indicator reads "Pages 7-8 of 70".
- **Grid:** one flat page of **5x5 = 25** pockets (the editor's proven size), no book frame, no turn animation. For fast
  scanning when filtering.
- A toggle (and a key) switches; the choice is remembered. Both show the same ordered list: the layout is a skin over
  one sorted index, so switching keeps your place (the first visible pocket stays visible).

Why not grid by default: the owner asked to "flip through pages"; the book is the fantasy (pillar 3). 18 and 25 are
both inside the 25-tile range the editor proves, so neither is a performance risk.

### 2.2 The pocket unit (owner decision 3)

**One pocket per card** (base code). The pocket holds every copy of that card:
- Its face is drawn at the copy that ranks first for the active sort (Value → the most valuable copy; Condition → the
  best `Shown`; otherwise `Collection.Best`, matching "your cards are drawn at your best copy's rarity everywhere").
  Re-apply `CardFoil.Apply(... copy.Look)` per tile (facts trap: `CardView offField` stamps the best copy).
- Corner badges: copies **×N**; version pips (one dot per version in its rarity colour, up to 5, then "+2"); a slab
  rim (`SlabView.Rim`) when the face copy is a slab; "AT DESK" when every copy is at the desk; "NEW" when any copy
  arrived since the album was last opened.
- Selecting a pocket opens the **pocket view** (2.6) with every version and copy.

**The "Every copy" switch** (a chip on the Cards tab) turns the list into one pocket per copy. That is the way to rank
copies against each other (two slabs of one card are two pockets). The Appraisal tab always uses copies.

Why per card: 1,126 copies today, ~20k later; per copy is 20k / 18 ≈ 1,100 spreads. Per card keeps the album
readable and matches the set checklists (one pocket per card number).

### 2.3 Sorts (Cards tab)

One sort at a time, with a direction toggle. Every key is precomputed once per open (section 7).

| Sort | Key (card mode: the card's top copy for that key) | Default direction |
|---|---|---|
| **Set number** (default; the owner's "id") | The card's earliest printing: (set release date, set prefix, number with region stripped, as `PackCatalog.Number`). A copy's own `Set` stamp is used in Every-copy mode; "" falls back to the card's earliest printing | Oldest first |
| **Name** | Card name, culture-invariant | A-Z |
| **Rarity** | Rarity ranked by its price (`Pricing.Unit`), not the enum's order; ties by enum | Rarest first |
| **Condition** | `Shown` (slab grade or min(grade, 9)); at equal, slabs before raw. Never `Grade` (hidden grade trap) | Best first |
| **Value** | `Collection.Value(copy)` | Highest first |
| **Newest** | Copy `Id` (assumed ascending on arrival: the spec must confirm) | Newest first |

Secondary order for every sort: Set number, then Name.

### 2.4 Filters and search (Cards tab)

Filters never hide owned versions by default (the Gwent trap): the default is **all cards, all versions**.

| Filter | Values | v1? |
|---|---|---|
| Rarity | multi-select of rarities you own | yes |
| Card type | Monster (Normal, Effect, Ritual), Extra (Fusion, Synchro, Xyz, Link), Spell, Trap | yes |
| Set | a set picker (search by name or code) | yes |
| Era | the bands' years (Beginner ... Master), by earliest printing year | later (T7) |
| State chips | **Slabs**, **Spares** (`Collection.Spares`), **Picked** (in any deck's `#pins`), **At desk**, **Original text**, **New** | yes |
| Wanted | cards on your wishlist (owned ones only on this tab) | yes |

**Search:** card name substring, or a set code ("MRD", "MRD-EN069"). One line; matches as you type. Keyword search
("slab", "gem", "missing") is later (T7): the chips cover it in v1.

Header line: "312 cards · 1,126 copies · showing 41" (what the filters leave). Empty result: "No cards match." with
**Clear filters**.

### 2.5 Sets tab: checklists and ghost pockets

**The list.** One row per shop booster set that `CardUnlocks.Progress` counts (total > 0; house packs and imports are
not sets here). Row: set name · year · **41 / 144** with a bar · a small "Every rarity 52 / 190" line · Gus's
**COMPLETE** stamp once `Profile.SetsDone` has it.
- Sorts: Release (default), Closest to complete (fewest missing), Most complete (%), Name.
- Chips: Incomplete only, Started only (owned > 0).
- Totals line: "Sets complete: 3 of 47 on sale".

**The checklist.** Opening a set shows its pages in number order, one pocket per card of the set's pool (the same
cards `Progress` counts: the pocket count equals its total, always).
- An **owned pocket** shows your copy, preferring one whose `Set` prefix is this set (so a Metal Raiders page shows
  your Metal Raiders printing if you have it), else your best copy. The pocket view opens as on the Cards tab.
- A **ghost pocket** is an empty sleeve: no card face, no picture even with `-pics` (it's empty). Pencilled on it:
  the number ("069"), the name, the card's rarity in this set (colour and word), and its kind colour as a thin edge.
  The word "Missing" is written, so dimming is never the only cue.
- Chips: All (default), Missing only, Owned only.
- Header: "Metal Raiders · 2002 · 41 of 144 · Every rarity 52 of 190".

**Ghost pocket detail** (selecting one):
- Name, number, rarity in this set, type line. No card text: the text is the reward for owning it, and it keeps the
  hole a hole. **[owner decision 4]**
- **Where to get:** `PackFinder.WithCard` as the editor's Find in packs shows it (pack, odds, On sale / Opens at level N
  / On sale from 2008), plus `CampaignState.WhereToGet` lines for non-pack paths (Card Trader price in tokens).
- **Add to wishlist** (free; `Profile.Wishlist`). **Find in packs** opens the existing panel, which can buy. The
  album itself never spends.

**The era gate (spoilers).** The Sets tab lists the sets the shop has on sale (`ShopShelves.OnSale`, the shop's own
predicate, so the album can never show more than the shop). Sets past the shop's year sit at the end of the list as
**sealed spines**:
- A spine shows the set's name and year ("Crossroads of Chaos · 2008 · sealed") and its card count, as Find in packs
  already names "Later" sets. **[owner decision 5]**
- A sealed set can't be opened, except to see cards you already own from it (Card Trader in the shop's way, gifts,
  structure decks): then it opens with your cards in place and every other pocket as a **sealed pocket** showing only
  its number. No names, no rarities. "Opens with the shop in 2008."
- Historic Rules and the shop's way use the same gate.

### 2.6 Pocket view (one card, all its copies)

The card drawn large on the left (Standard layout, at the selected copy's look; wear from `CardWear`). On the right,
its **versions** (`Collection.Versions(code)`), best first, each line in the editor's versions words
(`CardDetail.VersionWords/PrintingLine`): rarity · printing ("MRD-EN069 2002" or "printing not recorded") · condition
glyph and word (or "Grade 9 · Mint slab") · text (current / original) · **×N** · worth.

Selecting a version lists its copies: worth, **sells for** (`SellPrice`, so "worth" never reads as cash), at the desk
(until when), picked in which decks, gift (can't be sold). Moving through copies redraws the big card at that copy.

Actions: **Find in packs** (more copies), **Add to wishlist** (under 3 owned). Grading, selling and staking stay at
their desks; later (T7) the pocket view links to them.

### 2.7 Appraisal tab (most valuable, and the stats page)

Odile's page. Left: the **top 18 copies by value** as one spread of copy pockets, slabs in their rims; a second spread
for 19-36. Right: the stats.

| Stat | Source |
|---|---|
| Estimated worth of everything (labelled "Odile's estimate", plus "sells for about N") | sum of `Value`, sum of `SellPrice` |
| Cards · versions · copies | `Distinct`, sum of `Versions(code).Count`, `Total` |
| Slabs · Gem Mint slabs | flags |
| Rarities owned, as bars (count per rarity, rarest first) | index |
| Sets complete N of M on sale; closest three to complete ("Metal Raiders: 3 to go") | `Progress` |
| Oldest printing; newest arrival | index |
| At the desk now | flags |

One Odile line on top, chosen by state (draft): "Your best piece is a {card}. I'd keep it out of the sun." / with a
high-value raw Mint copy: "That raw {card} could slab well. Just saying." (a nudge to an existing tool, not a reward).
Lines for the Narrative Designer.

### 2.8 Front page (showcase): later, T1

Nine pockets the player fills from any copy ("Put on front page" in the pocket view). Shown first when the album
opens, and the top card can stand on the duelist panel. Free. It is the place B4's **Champion's shelf** (paid slab
slots, ENDGAME-ECONOMY §5) can live if the owner wants them joined (owner decision 11).

---

## 3. Completion: one source of truth

| Measure | Definition | Where it shows | Pays |
|---|---|---|---|
| **Set: cards** (the main number) | `CardUnlocks.Progress`: the set's distinct cards owned, any copy, any source, desk included | Shop rows, Sets list, checklist header | Yes, as today: `CheckSets` (rarest card, poster, story). **Unchanged** |
| **Set: every rarity** (master set) | Each (card, rarity) pair in the set's pack pool, owned by any copy of that card at that rarity, any printing **[owner decision 6]** | A second, smaller line; a badge when full | Nothing in v1 (display only); a cover stamp in T2 |
| **Album totals** | `Collection.Distinct`, versions, `Total` | Appraisal | Milestones in T2 |

Rules:
- The album never counts set progress itself: it calls `Progress` (and one new sibling for every-rarity, built from
  the same `_sets` data in `CardUnlocks`, so both read one table). The shop row and the album show the same call.
- The checklist's pockets are the same card list `Progress` counts; a harness test asserts, for every set, pockets ==
  total and owned pockets == owned.
- Playset (x3) and "Mint set" goals: not in this design. They add clutter without a new decision (the keep-copies
  rules already keep 3 of each text).
- No measure ever goes down by selling except by losing the last copy of a card, which the player sees coming (Sell
  spares never sells the last copy of a version).

---

## 4. Rewards and goals

**v1 pays nothing new.** The existing set reward becomes visible: Gus's stamp on the set, the framed card in its pocket,
the poster in the Locker. That keeps pillar 4 and ships the ticket fast. Rewards below are later tickets, cosmetics and
story first.

### 4.1 Milestones and stamps (T2)

Stamps on the album's spine, each one-time, with a line from the right character.

| Milestone | Steps [PLACEHOLDER] | Reward | Voice |
|---|---|---|---|
| Distinct cards owned | 100 / 250 / 500 / 1,000 / 2,000 / 4,000 | A spine stamp; covers at 500 and 2,000 | Gus |
| Sets complete | 1 / 5 / 10 / 25 / 50 | A spine stamp; a cover at 10 | Gus (1 is the existing `first-set` scene) |
| Every-rarity sets | 1 / 5 | A gold edge on that set's spine; a cover at 5 | Odile |
| Every set of one band's era on sale complete | per band | Hollis's era bookplate (a cover) | Hollis |
| First Gem Mint slab; 10 Gem Mint slabs | 1 / 10 | Stamp | Odile |

**Covers** are drawn in code (cloth, leather, metal corners, era colours like the Library mats; no pictures). The
album's look changes; nothing else does. ~8 earned covers **[PLACEHOLDER]**.

**Optional DP sink:** 4-6 premium covers sold at Gus's counter, 2,500-10,000 DP each **[PLACEHOLDER]**, sized for a
champion's wallet like the era mats (8,000). `Profile.Spend` under a new ledger sink (`album`), never refunded, never
sold back. Pure sinks can't be DP-positive. (Owner decision 9.)

### 4.2 Spreads: themed pages of 8-12 pockets (T3)

Small curated goals, the "album" pattern from the research (sets of 7-12 pull hardest). Data in a new
`campaign/spreads.txt`. Each spread is a named two-page spread with fixed slots; a slot is a card code list or a rule
(rarity, grade, slab). Examples (draft):

| Spread | Slots | Rule |
|---|---|---|
| Signatures | 10 | One signature card from each of ten rivals (bond gifts: one win each) |
| Gus's first box | 9 | Nine named cards from the first booster set |
| Hollis's lecture | 7 | One card first printed in each band's era |
| Gem Mint row | 9 | Any nine Gem Mint slabs |
| Three Starlights | 3 | Any three Starlight copies (a short, late chase) |

Rules for every spread: each slot must have a guaranteed path (a gift, the Card Trader, or a pack on sale): never a
brutally rare last slot. No timers. A finished spread pays a cover or an ink-only poster (`Card = 0`, as the Road's) and
a line. Never DP, never tokens: a spread that paid DP would make buy packs → finish spread → DP a loop.

### 4.3 End-game and album-only cards (T4)

The owner's "a card has to be a reward or end-game content":
- **The Road page.** When the Borrowed Road ships (JAK-26), its 11 rank-clear cards get a reserved spread, "The Road".
  Before a rank is cleared its pocket is a mystery: "Road Rank 4" and nothing else (the Balatro "?????", on purpose:
  the road is end-game). The pocket matches the copy the road recorded for that rank (the road must record it:
  `CopySource.Reward` alone can't tell road cards from others).
- **One album-only card: "From Gus's album."** At the album's last milestone (proposal: every set of the Beginner and
  Novice eras complete **[PLACEHOLDER]**), Gus gives one card from his old album, at its rarest printing, in a slab
  whose label says so. Justification: it is one card, once; it is a gift (`Paid = 0`), so the Sell desk and the van
  refuse it and it can't be turned into DP; the sets it asks for cost far more DP than its worth. It goes through the
  existing reward path (`Give`, like `CheckSets`), so the ledger sees no DP. A custom slab label is new data (spec).
  (Owner decision 10.)
- The spec must check whether gifts can be staked in the Alley; staking isn't DP-positive (you risk the card), but
  Orvel's "card worth 1,000+" stake should refuse or warn on album-only and Road cards.

---

## 5. Feel

| Moment | What happens | Sound | Reduced motion |
|---|---|---|---|
| **First open** | Gus's scene (new story trigger `album`), then the album opens on the Cards tab, page 1 | — | Same |
| **Page turn** | The right page lifts and turns, ~0.2 s **[PLACEHOLDER]**; the next spread's tiles are already in place under it. Input during a turn finishes it at once and turns again | v1: `flip`, pitched down and quieter; T6: a new page-turn sound | Instant swap, no sound change |
| **Arriving on a spread** | One soft foil sweep across Rare-and-up pockets, staggered 40 ms **[PLACEHOLDER]**, following the foil setting (Off / On / Showcase) | none (sweeps are silent; a page of nine Secret Rares must not chime nine times) | No sweep |
| **Holding on a pocket** | The face tilts a few degrees toward the cursor, foil moves | — | No tilt |
| **A set completed since your last visit** | Its row shows a fresh stamp; opening it plays the stamp landing once (kept in the save) | `burst`, once | Stamp shown, no landing |
| **A milestone (T2)** | The spine stamp lands, then the character line as a toast | `rare` | Toast only |
| **New since last open** | "12 new since last time" chip lights up | — | Same |

Rules: no animation blocks input; every animation has a final state that is drawn at once with reduced motion
(`FxSettings.ReducedMotion`); sounds respect the mixer and `-mute`; nothing pulses forever.

**Accessibility:**
- Rarity and condition always have words, not only colour (`Grades` glyph + word, rarity name in the pocket view).
- Ghost pockets say "Missing"; sealed pockets say "Sealed".
- Text floor 14 (`TextRole`); focus ring on the selected pocket; the page indicator is text.
- With `Card grades = Label only`, wear isn't drawn on album faces either.

**Controller and keys** (UI Designer finalises; must join DuelController's lists: `KeysElsewhere`, `UpdateMusic`, the
duel-resume gate, `Page`, `ControllerBack`):

| Action | Pad | Keys / mouse |
|---|---|---|
| Move between pockets | D-pad / left stick (moving off the right page's edge turns the page) | Arrows |
| Turn the spread | LB / RB | Q / E, PageUp / PageDown, wheel |
| Open pocket / ghost detail | A | Enter, click |
| Back / close | B | Esc |
| Switch tab | LT / RT | Tab / Shift+Tab, tab buttons |
| Sort | X (cycles) | a key the UI Designer picks |
| Filters | Y | a key the UI Designer picks |
| Pages / grid | View/Back button | a key |

---

## 6. Scope

### v1: this ticket (JAK-39), about 2-3 days of agent build

1. **Engine:** an album index (section 7), the every-rarity count beside `Progress` from the same data, a read-only
   checklist accessor (a set's cards with number and rarity, from `CardUnlocks`' table), the set-number sort key (a
   public version of `PackCatalog.Number`). New save key `album` (opened once, last copy id seen, sets whose stamp has
   been shown, last tab/sort/layout). No DP.
2. **Unity `AlbumScreen`:** the three tabs; pages (18) and grid (25); the pocket and ghost pocket details; the six
   sorts; filters (rarity, type, set, state chips, wanted) and search; Every-copy switch; sealed spines and the era
   gate; Appraisal top 36 and stats; page turn with `flip`, foil sweep, stamp landing, reduced-motion path; controller
   and keys; DuelController lists.
3. **Entry points:** campaign bar button, a key, the shop set row's count.
4. **Gus's first-open scene** (trigger `album`, 2-3 lines; Narrative Designer writes them).
5. **Checks:** harness test (pockets == `Progress` for every set; old save loads with no `album` key; opening the album
   writes no ledger entry); `-albumcheck` app check (open from the bar and the shop, turn pages, each sort, a filter, a
   ghost pocket's where-to-get, a sealed spine, the Appraisal, reduced motion, pad paging), plus a DEVELOPING.md row.

### Follow-up tickets

| Ticket | What | Depends on |
|---|---|---|
| **T1 Front page** | 9-pocket showcase, top card on the duelist panel | v1 |
| **T2 Milestones and covers** | Spine stamps, ~8 earned covers, lines; optional DP covers (a pure sink) | v1; Economy Designer for prices |
| **T3 Spreads** | `campaign/spreads.txt`, 5-10 spreads, rewards (covers, ink posters, lines) | T2 (covers) |
| **T4 End-game cards** | The Road page (JAK-26's 11 cards) and the one "From Gus's album" card | JAK-26; Economy Designer |
| **T5 Slab case** | A slab-only page of 6 Compact slabs (121x176) instead of pockets; B4 Champion's shelf if joined | v1 |
| **T6 Page-turn sound** | A real paper page sound | — |
| **T7 Links and power search** | "Show in album" from the editor; pocket view links to Grade / Sell; era filter; keyword search ("slab", "gem", "missing") | v1 |

Not planned: value history graphs, playset goals, trading or "show to rivals", any timer.

---

## 7. Performance and data notes (the build must respect these)

- **One index per open.** Build an array of copy records once when the album opens (and again only after something
  that can change the collection returns, such as Find in packs' buy): id, code, value (`Collection.Value`, the
  expensive LINQ: called once per copy, never per frame), `Shown`, rarity rank, set-number key, version key, flags
  (slab, desk, gift, spare, picked, new, original text). Per-card aggregates (top copy per sort key, ×N, version
  pips) from that array. Targets **[PLACEHOLDER]**: build ≤ 50 ms at 1,126 copies, ≤ 300 ms at 20,000. If 20k misses,
  build values over a few frames and show "Appraising..." on the Value sort and the Appraisal only.
- **Spares and picks once.** `Collection.Spares(...)` and `CopyPins.PinnedIds(all decks)` (which reads deck files) run
  once per open, not per filter change.
- **Sort and filter on the index only:** integer keys, one sort per change, no allocation per frame. Search matches a
  precomputed lower-case name and set codes, debounced.
- **Only one page of tiles.** At most 25 live tiles (18 in pages mode, plus the turning page's 9 during a turn).
  Reuse tile objects across turns; rebind, don't rebuild. `CardFace` keeps its 6 ms draw budget (blank kind colour,
  then fills).
- **Pictures** (`-pics`, `-hdpics`) decode on first view and can hitch: prefetch the next spread's faces in idle
  frames. Ghost pockets never load a picture.
- **Checklists** read the set table `CardUnlocks` already builds (no `PrintingIndex` scans on open). The Sets list
  calls `Progress` for each set once per tab open (~229 sets).
- **Matching copies to checklist slots** is by base code (as `Progress`), never by a copy's `Set` stamp (trap 2); the
  stamp only picks which owned copy to show.
- **Save:** one new key `album`; unknown to old builds (ignored), absent in old saves (defaults). No migration.
- **Economy:** v1 calls no `Spend`/`Earn`. `--arbitrage` must stay at 0 DP-positive without change.
- **Content:** no card pictures in the album's data, docs or checks; check faces use plain cards or flat-colour
  fillers.

---

## 8. Owner decisions

Recommendation first; the default is what gets built if you don't answer.

1. **Name it "the Album"?** (Alternatives: "Collection Book", "Card Folio".) Default: **the Album**.
2. **Open on pages (18 pockets per spread) with a grid toggle, or on the grid (25)?** Default: **pages**.
3. **One pocket per card with its versions inside (plus an Every-copy switch), or one pocket per version, or per copy?**
   Default: **per card**.
4. **Ghost pockets for sets on sale show number, name, rarity and where to get, but not the card's text?** Default:
   **yes** (alternative: number and rarity only, a mystery).
5. **Sets the shop hasn't reached show as named, sealed spines with their year, contents hidden?** Default: **yes**
   (alternative: hide them entirely).
6. **"Every rarity" counts any copy of the card at that rarity, whatever its printing?** Default: **yes** (alternative:
   only that set's own printing).
7. **v1 pays nothing new (the existing set reward, made visible)?** Default: **yes**.
8. **Later rewards are cosmetic and story only (stamps, covers, spreads, ink posters), never DP or tokens?** Default:
   **yes**.
9. **Sell 4-6 premium covers for DP (2,500-10,000) as a champion's sink?** Default: **yes, in T2**.
10. **One album-only card ("From Gus's album", a gift slab, once) at the album's last milestone?** Default: **yes, in
    T4** (alternative: covers only, no card).
11. **Join B4's Champion's shelf with the album's Front page / slab case, or keep it a shop feature?** Default: **join
    them** (one place to show off).
12. **Reserve a mystery "The Road" page for the Borrowed Road's 11 cards?** Default: **yes, when JAK-26 ships**.
13. **Reuse the `flip` sound for page turns in v1, a new sound later?** Default: **yes**.
14. **Entry points: campaign bar button, a key and the shop's set rows?** Default: **yes** (the editor link later).
