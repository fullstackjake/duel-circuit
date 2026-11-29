# Card Binder Research (2026-11-29)

Purpose: inform the in-game CARD BINDER screen for Duel Circuit (offline, single-player, card-shop theme, no official art, each copy has rarity / printing / condition or slab / errata state).

Method and honesty note: web search only. Claims marked **[src]** have a URL. Claims marked **[gen]** are general knowledge I could not confirm online, so treat them as unverified. Several requested games (Master Duel, Duel Links, Tag Force, Shadowverse, Runeterra, StS compendium, Delver Lens, Moxfield collection) returned thin or no first-hand results. The gaps are listed in section 7.

---

## 1. Digital card games: what their collection screens do

### Pokemon TCG Pocket (the closest analogue to a "binder")
- **Binders**: curated sets of up to 30 cards chosen from your collection, shown to other players. Each binder has a cover that sets the theme and background colour. One Favorite binder and one Favorite display board can be set from the home screen. Others only see your public ones. [src] https://game8.co/games/Pokemon-TCG-Pocket/archives/481731 and https://gamewith.net/pokemon-tcg-pocket/48558
- **Display boards**: one card per board, with backdrops from the shop or missions, available from Level 4, with purpose tags. [src] https://gamewith.net/pokemon-tcg-pocket/48558 ; backdrop unlocks via missions or shop [src] https://serebii.net/tcgpocket/custom.shtml
- **Card Dex view**: a toggle in My Cards switches to a Pokedex-style list of every card including missing ones, showing details but not the art for unowned cards. [src] https://win.gg/how-to-see-missing-cards-pokemon-tcg-pocket/ (via search summary). A later QoL update added filters to the dex, including a shiny-rarity filter. [src] https://opencritic.com/news/14313/pok-mon-tcg-pocket-just-dropped-a-new-update-adding-dozens-of-qol-additions
- **Complaints**:
  - Binder cap of 30 is half of a real mini portfolio. [src] https://kotaku.com/pokemon-tcg-pocket-premium-pass-ui-features-1851705873/3
  - The game does not show completion percentages on the collection screen, unlike the pack-select screen, and the wishlist is buried. [src] https://cardgamer.com/games/pokemon/pokemon-tcg-pocket-ten-features-wed-love-to-see
  - The missing-card toggle does not surface rarer cards (one-star and above, except four-diamond). [src] https://win.gg/how-to-see-missing-cards-pokemon-tcg-pocket/
  - Players ask for rarity filters and a full-collection view rather than per-set views, and say there is no search or sort across thousands of cards. [src] https://community.pokemon.com/en-us/discussion/17987/card-sorting-feedback and https://community.pokemon.com/en-us/discussion/comment/85975
  - A flourishing third-party scene (Pokemon Zone collection tracker with per-set completion levels) exists because the in-game tracking is thin. [src] https://pokemon-zone.com/collection-tracker/
- **Takeaway**: players love binders and boards as self-expression, and still reach for third-party tools for completion stats and finding gaps. Own that gap in-game.

### Pokemon TCG Live
- I found no first-hand material on its collection tab; the search only returned Pocket threads. Treat as unresearched.

### Magic: The Gathering Arena
- Profile has a **Set Collection** completion tracker. Completion counts one copy per card name, per Wizards' reprint post. [src] https://magic.wizards.com/en/news/mtg-arena/upcoming-improvements-to-reprints
- **Complaints** (all on Wizards' feedback board):
  - Profile completion disagrees with the Collection filters (tracker says 4 missing, filter shows 16). [src] https://feedback.wizards.com/forums/918667-mtg-arena-bugs-product-suggestions/suggestions/45779599--set-collection-tracker-should-only-include-cards
  - 99% complete but the last card cannot be found by search. [src] https://feedback.wizards.com/forums/918667-mtg-arena-bugs-product-suggestions/suggestions/50344917-can-not-complete-eoe-collection
  - The tracker only reflects singletons, so progress toward playsets is invisible. [src] https://feedback.wizards.com/forums/918667-mtg-arena-bugs-product-suggestions/suggestions/45879220-make-the-collection-tracker-actually-show-the-exte
  - Players want a checklist per edition; the workaround is the advanced filter with set plus "not collected". [src] https://feedback.wizards.com/forums/918667-mtg-arena-bugs-product-suggestions/suggestions/42175384-card-counter-checklist-for-each-editions
- **Takeaway**: one number must drive both the completion % and the "missing" list. Different definitions on different screens is the top trust-killer. Offer both "one of each" and "playset" (x3 or x4) progress.

### Yu-Gi-Oh! Master Duel
- Rarity filters exist in the card search. [src] https://www.nme.com/reviews/yu-gi-oh-master-duel-review-believe-in-the-heart-of-the-cards-3144304 and https://forum.duelistsunite.org/t/new-card-filter-master-duel-rarity/14672
- One crafting guide says there is no standalone way to check the collection except through the Deck menu. [src] https://outof.cards/yu-gi-oh/guides/137-everything-you-need-to-know-about-crafting-cards-in-yu-gi-oh-master-duel/ (undated, PC; may be stale)
- Could not verify "Card Collection" finish views or Solo-gate completion UI. Nothing found on in-game completion percentages.
- **Takeaway**: the YGO-flavoured digital precedent is weak; there is room to do better.

### Marvel Snap
- **Collection Level** rises as you upgrade card rarity with Credits and Boosters. **Splits** let a maxed (Infinity) card start over with new finish/flare effects. Variants (alt art) are a separate system. Both feed per-character **Mastery**. [src] https://progameguides.com/marvel-snap/marvel-snap-card-levels-explained/ , https://marvelsnapzone.com/infinity-splits/ , https://marvelsnap.com/?p=90116
- **Variant Albums**: themed albums grouped by artist, each needing 12 specific variants to unlock rewards. At launch only three albums and sorting was by artist only. [src] https://www.ginx.tv/en/card-variant-album-release
- **Complaints**: players with dozens of variants were still surprised to be missing entries from the easiest album [src] https://snap.fan/news/does-marvel-snap-really-want-you-not-to-be-collection-complete/ ; pixel-art variants are the most common and the player ends up with clutter [src] https://kotaku.com/marvel-snap-pixel-variant-deck-card-art-black-panther-1849792706 ; collection sort/filter button rendering bugs [src] https://marvelsnap.com/?p=2539 ; foil effect complaints [src] https://dotesports.com/?p=997538
- **Takeaway**: grouping "versions of the same thing" into small themed sets with a clear milestone works (albums). Surprise gaps hurt: always show exactly which slots are missing.

### Hearthstone
- Collection manager search keywords: "golden" shows only golden cards you own; "missing" shows what you lack. [src] https://hearthstone.wiki.gg/wiki/Collection_manager (via search summary)
- Players long asked for built-in stats on how complete the collection is; a 2019 forum post notes disenchanted cards still count toward set-completion achievements. [src] https://us.forums.blizzard.com/en/hearthstone/t/rise-of-shadows-q-a-april-22-2019/4056?page=9 (via search summary)
- Could not confirm a current in-client golden/signature/diamond completion view.
- **Takeaway**: keyword search that is also a filter ("missing", "foil") is cheap and loved by power users.

### Legends of Runeterra
- Profile has Summary / Collection / Mastery. Collection shows percentage collected per region; Mastery is per-champion progression (max level 5) earned by play. [src] https://upcomer.com/legends-of-runeterra-guide-how-to-complete-your-card-collection and https://outof.games/realms/legends-of-runeterra/guides/79-how-champion-mastery-works-in-legends-of-runeterra/
- Surplus copies convert to currency (a 4th common becomes 15 shards). [src] same Upcomer link.
- **Takeaway**: per-group completion % is a natural at-a-glance bar; collection and "activity-earned mastery" are separate tabs.

### Shadowverse (Worlds Beyond)
- Added a **Collection** feature for displaying owned cards, leader skins, emblems and titles, and other players' collections can be seen in battle and in the park. [src] https://saiganak.com/news/shadowverse-10th-anniversary-announcement/309048/ (via search summary)
- "Fully animated" cards are a separate tier above premium, obtained by spending pack points. [src] https://shadowverse-wb.com/en/cards/pack/legends-rise
- **Takeaway**: showcase is a first-class social feature; for us the "social" is the shop customers/rivals/NPCs viewing the display.

### Gwent
- Standard and Premium copies are tracked separately; the Premium filter defaults to "Premium Priority" and can hide owned standard copies until switched to All. [src] https://support.cdprojektred.com/en/gwent/pc/contracts-items/issue/1480/auto-milling-of-spare-cards
- A 2026 guide suggests tracking three goals separately: own each card once, own enough copies to build any deck, own every animated premium. [src] https://consolepulse.com/multiplatform/the-witcher/guides/gwent-card-collection-crafting-checklist-2026
- Premium crafting was decoupled from the scrap economy. [src] https://pcgamer.com/cd-projekt-changes-gwent-card-crafting-tightens-restrictions-on-full-mill-value-refunds
- **Takeaway**: our "keep every distinct version" rule is exactly this problem. A default filter that hides owned copies is a trap; default to "all versions".

### Balatro
- Collection screen shows lock icons with unlock conditions and tracks cumulative progress. Two stages: unlocked, then discovered (bought in a run). Legendary Jokers show "?????" until obtained. [src] https://primagames.com/gaming/how-to-unlock-everything-in-balatro-jokers-decks-vouchers-and-more and https://www.pcinvasion.com/?p=421135
- **Takeaway**: tell the player how to find a missing thing (hover text on a locked slot) or deliberately hide it as a mystery. Both are legitimate; mix them.

### Slay the Spire compendium
- Search confirmed only that a Compendium exists and lets you inspect cards. Could not verify any hide-until-seen behaviour. [src] https://slaythespire.wiki.gg/wiki/Card

### Offline Yu-Gi-Oh games
- Legacy of the Duelist: the trunk has no list of missing cards and no sort-by-pack; a reply argued tracking would spoil discovery. Another thread says new cards cannot be filtered. [src] https://steamcommunity.com/app/1150640/discussions/0/2153224612412105672 and https://steamcommunity.com/app/480650/discussions/0/154643214752776549
- Duel Links and Tag Force trunk screens: could not be confirmed from search.
- **Takeaway**: the single most-cited complaint on offline YGO trunks is "what am I missing, and from where". Our per-set checklist answers this directly.

---

## 2. Physical binder conventions and tracker sites

### Binder conventions
- **9-pocket pages** are the norm; a 50-page binder is about 450 cards (one side), and standard pages also fit the slightly smaller Japanese-size cards that Yu-Gi-Oh uses. **Side-loading** pages are preferred to keep cards from falling out. [src] https://www.cgmagonline.com/articles/pokemon-card-binder-a-complete-guide and https://www.avery.com/blog/trading-card-binders/ (via search summaries)
- **Organisation**: by set (preserves complete-set visual patterns), by rarity, by type/attribute with dividers (Yu-Gi-Oh: DARK, LIGHT, FIRE, etc., or monster/spell/trap); hybrid is common: a "premium" binder of best rares plus bulk sorted by set. [src] https://www.cardrake.com/guides/binder-organization and https://yourplaymat.com/blogs/tcg-players-blog/best-way-to-store-yu-gi-oh-cards
- **Master set vs complete set**: players distinguish a plain complete set from a master set (all variants/reverse holos). Collectr users specifically asked for that distinction in the app. [src] https://apps.apple.com/app/id1603892248 (review quoted via search)
- **Playset** (3 or 4 copies for play) is a different goal again. [gen]
- **Graded slabs**: PSA/BGS/CGC slabs are displayed in magnetic or acrylic stands and multi-slab cases, and sizes differ per grader, so a slab is a different physical shape from a binder pocket. [src] https://phantomdisplay.com/collections/graded-card-displays and https://vaultedcollection.com/blogs/vaulted-blog/the-best-graded-card-display-cases . Label and cert-number visibility is what collectors care about [gen].
- **Chase cards / completion pride**: the pocket you leave empty, the "grail" page, and a "binder of my best" are cultural staples [gen]. Customised binders get positive attention [src] https://dexerto.com/pokemon/customized-pokemon-tcg-binders-dubbed-genius-move-by-collectors-2616762

### Value, want lists, completion in trackers
- **Collectr**: portfolio value with gains/losses, multiple renameable/reorderable/hideable portfolios, an "All Portfolios" total, raw, graded and sealed items. A Set Builder shows percent complete and estimated value to finish. [src] https://apps.apple.com/app/id1603892248 and https://www.collectholo.com/best-pokemon-card-trackers
- Wishlists exist in other apps (Collector's Vault, CollectHolo), not confirmed for Collectr. [src] https://apps.apple.com/us/app/-/id6751974738
- **TCG Companion** shows per-set completion stats at a glance; **TCGWatchtower** has Set Completion plus a "Closest to complete" view and a cost-basis prompt ("What did you pay?"). [src] https://apps.apple.com/us/app/id1536768130 and https://tcgwatchtower.com/portfolio?go=pro
- **TCGplayer** collection tracker: pricing plus share Have / Want / Trade lists (beta). [src] https://shop.tcgplayer.com/collection
- **MythicHub** supports "binders" and binder value history for MTG. [src] https://mythichub.com/collection
- Caveat from users: displayed value is a market estimate, not a sale price. [src] https://iwantmymtg.net/blog/how-to-track-mtg-collection-value
- Moxfield and Delver Lens: not confirmed. Moxfield searches only surfaced feature requests for price history. [src] https://moxfield.nolt.io/2655

**What to borrow**: "closest to complete", "cost to finish" (for us: shop prices), per-set % with a toggle for set / master set / playset, separate graded and raw totals, "biggest gain" shelf.

---

## 3. UX patterns

### Page-flip vs scrolling grid
Search found no direct study (see gaps). Reasoned trade-offs:

| | Page-flip (3x3 pages, book) | Scrolling grid |
|---|---|---|
| Feel | Strong binder fantasy, tactile, bounded "pages" | Utilitarian, fast |
| Scale (10-20k copies) | Poor alone: 20k / 9 is about 2,200 pages | Better with virtualisation |
| Controller | Shoulder buttons = page, D-pad = pocket; very natural | Needs focus-follow scrolling |
| Accessibility | Animation must be skippable/reducible; fixed positions help memory | Easy to resize, easier for screen readers |
| Spatial memory | "Page 14, pocket 6" is memorable and shareable | Weak; position shifts when filters change |

Evidence that scroll can frustrate: a player asked for a paged card menu because the scrolling one "slingshots" back to top and is painful with a huge card pool. [src] https://itch.io/post/12128105 (itch.io thread, anecdotal). General card-UI guidance: show the edge of the next row/card as a scroll cue. [src] https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/9395888 (patent text; weak source)

**Recommendation**: hybrid. A 3x3 "page" is the display unit, with page-flip animation as an optional skin, over a virtualised list underneath, plus a "grid" mode that shows 4x6 or more per screen. Never make the animation block input.

### Empty pockets / missing silhouettes
- Show empty slots early so the gap pulls toward closure. [src] https://yukaichou.com/advanced-gamification/game-design-technique-collection-sets/
- Pocket's Card Dex shows details but not art for missing cards. [src] https://win.gg/how-to-see-missing-cards-pokemon-tcg-pocket/
- With no art, our placeholder is a **ghost card**: set code, name, rarity colour border, dimmed. Optional "mystery" style for hidden cards à la Balatro's "?????". [src] https://www.pcinvasion.com/?p=421135

### Filtering and sorting at scale
- Player demand repeated across games: rarity filter, set filter, "missing", full-collection view, search. [src] Pocket and Arena links above.
- Rules to adopt: one source of truth for counts; defaults must not hide owned versions (Gwent trap); keywords as filters ("missing", "foil") (Hearthstone).
- Group by **card** by default with a version count, then expand to show every copy. This avoids showing 20k individual rows [gen].

### "Most valuable" shelves
- Trackers lead with total value, top movers and cost basis. [src] Collectr and TCGWatchtower links in section 2. Caveat: value is an estimate, so label it "shop price" in-fiction.

### Showcase / favourites
- Pocket: one Favorite binder and one Favorite display board, single-card boards. [src] game8 link above. Shadowverse: owned items displayed to others. [src] saiganak link above.

### Covers / themes as cosmetics
- Pocket covers set the binder background colour. [src] gamewith link above. Real-world customised binders are admired. [src] dexerto link above.

### Statistics page
- LoR per-region percentage; TCG Companion per-set stats; Collectr set value. [src] respective links above.

---

## 4. Feel: what makes collecting rewarding, and pitfalls

### What works
- **Visible gaps and early progress**: show empty slots; give a head start so 0/N does not feel intimidating. [src] https://yukaichou.com/advanced-gamification/game-design-technique-collection-sets/
- **Near-completion pull**: a University of Arizona study found motivation higher when a set was close to complete and the structure was clear. [src] https://news.arizona.edu/story/why-do-we-collect-u-study-shows-its-about-seeking-structure
- **Set size 7 to 12, motivation tipping point around 40-60%**: practitioner heuristic from a gamification consultant, not peer reviewed. [src] yukaichou link above
- **Progress indicators and difficulty distinguishing achievements**. [src] https://www.gamedeveloper.com/game-platforms/analysis-the-psychology-behind-item-collecting-and-achievement-hoarding
- **Themed groups with names** beat "piece 3 of 5". [src] yukaichou link above
- **Milestone rewards for small groups**: Snap albums need 12 variants. [src] ginx link above
- **Sound, foil shimmer, completion stamps**: I did not find sourced guidance on these. Treat as design judgement [gen]: a page-turn sound, a soft foil sweep on rarities, a "COMPLETE" stamp when a page or set fills, a shop-bell chime at percent thresholds.

### Pitfalls
- **Grind and rigged-feeling final pieces**: an impossibly rare last item breeds resentment. [src] yukaichou link above
- **Duplicates**: friction unless there is an outlet (trade, sell, convert). [src] yukaichou link above; LoR converts surplus to shards. [src] Upcomer link above
- **Post-completion deflation**: a completed collection loses its pull; fixes are exclusive cosmetics or chaining into a second collection. [src] https://gamedesign.hongmoe.com/?p=141 (secondary source)
- **Clutter and meaningless bloat**: Snap's flood of low-value variants. [src] Kotaku link above
- **Loss-aversion / 80% pain**: can tip into anxiety; avoid timers and expiring sets. [src] hongmoe link above (weak source); FOMO material thin in my results.
- **Inconsistent counts**: the Arena complaints above.
- **Hollow achievements**: if progress only reflects time spent. [src] gamedeveloper link above

---

## 5. Our constraints (what changes the advice)
- No art: use rarity colour, set code, frame style, foil effect and condition badge as the visual identity. Collections need strong typographic hierarchy.
- One **copy** per entry, versions kept: the unit of the binder is a *slot* (card x printing), the copy is the thing inside it. Grading and condition are copy attributes.
- Offline and single-player: "social" display is to NPCs, shop visitors and rivals; no live trading pressure; no FOMO timers.
- Difficulty rule from project memory: tools for the player, never weaker CPUs. Binder rewards should be tools and cosmetics, not stat power.
- The shop theme gives free language: "price tag", "display case", "grail shelf", "clearance bin".

---

## 6. Prioritised recommendations (10-15)

Priority 1: must-have for a credible first version
1. **One truth for counts.** A single completion model feeds the % bar, the missing list and the filters; the screen shows the definition ("one of each printing", "playset", "master"). *From: Arena complaints.* Links in section 1.
2. **Per-set checklist with ghost slots.** Every pocket in a set exists from the start; unowned ones render as dimmed ghost cards with set code and rarity colour; hover shows where it can be found (pack, reward, shop), as Balatro shows unlock conditions. *From: Balatro, Pocket Card Dex, Legacy of the Duelist complaints.*
3. **Three completion modes, switchable:** one of each card, every printing/rarity (master set), and playset (x3). Show all three on the set header. *From: Collectr master-set request, Arena playset gap, Gwent three goals.*
4. **Default to "all versions", never hide owned copies behind a priority filter.** Group by card with a version count and expand to copies. *From: Gwent premium filter trap.*
5. **Search, sort and filter that handle thousands of copies:** sort by id / rarity / condition / value / newest; filters for set, rarity, condition, slab, errata state, "missing", "foil"-style keywords. *From: Hearthstone keywords, Pocket forum requests.*

Priority 2: makes it feel like a binder
6. **3x3 page view with page-flip, skippable, plus a dense grid mode.** Shoulder buttons / arrows flip pages; D-pad moves pockets; animation respects a reduce-motion setting. *From: physical binder convention; accessibility reasoning in section 3.*
7. **Slab pockets.** Graded slabs render as a taller case with grade label, pocket-sized in a "slab page" (4 per page) rather than squeezed into 9-pocket pages. *From: real slab display cases (Phantom Display, Vaulted).*
8. **"Grail shelf" / most-valuable shelf** at the front of the binder with the top N by shop value, plus "biggest gain" and "closest to complete". *From: Collectr, TCGWatchtower.*
9. **Showcase binder and favourite card.** One player-curated binder of up to N pockets (ours can exceed Pocket's 30 cap), shown to shop visitors/NPCs; one featured card on the home or counter. *From: Pocket Binders / Display Boards, Shadowverse Collection, Pocket's 30-card cap complaint.*

Priority 3: delight and retention
10. **Completion feedback:** a stamp on a finished page or set, a chime at 25/50/75/100%, a gentle foil sweep on rare slots, a page-turn sound. Keep it short and mutable. *From: the pull of near-completion (Arizona study); sound itself is design judgement.*
11. **Small themed milestone groups** ("album" style, 8-12 slots, e.g. one archetype, one rarity of one set) with a modest reward. *From: Marvel Snap Variant Albums, Yu-kai Chou set sizing.*
12. **Binder covers and page themes as cosmetics** earned from set completion or milestones, never from a paywall or timer. *From: Pocket covers, Marvel Snap finishes.*
13. **Stats page:** total copies, distinct versions, per-set %, rarity breakdown, average condition, total shop value, oldest copy, best slab. *From: LoR, TCG Companion, Collectr.*

Priority 4: later
14. **Condition/grade "upgrade chase":** per-slot best-copy indicator ("you hold a 6, best seen 10") so duplicates have a purpose; surplus copies get a sell/trade-in outlet. *From: duplicate friction (Yu-kai Chou), LoR shard conversion.*
15. **Binder-exclusive rewards** tied to completion, hidden "?????" slots for a few secret prints, and a post-completion chase (second collection chained after the first). *From: Balatro mystery slots, post-completion deflation fix.*

Avoid: timers, FOMO-limited sets, a final slot that is brutally rare, rewards that weaken CPUs or hand out power.

---

## 7. Gaps and what I could not verify
- Pokemon TCG Live collection screen: nothing first-hand.
- Master Duel: no confirmation of finish views, completion percentages or Solo-gate collection UI.
- Duel Links trunk and Tag Force / World Championship card lists: not found.
- Hearthstone golden/signature/diamond completion UI: not confirmed.
- Shadowverse: only that a Collection display feature exists.
- Slay the Spire compendium hide-until-seen: not confirmed.
- Delver Lens and Moxfield collection features: not found.
- Page-flip vs grid: no direct usability study found; section 3 is reasoned from general sources plus an anecdotal forum post.
- Sound, shimmer and completion stamp effects: no sourced guidance; labelled design judgement.
- Several gamification sources are consultant blogs with commercial interests; treat the 40-60% and 7-12 figures as heuristics.
- Search summaries were used for several pages; I fetched only the Serebii, GINX, Yu-kai Chou and Game Developer pages directly.
