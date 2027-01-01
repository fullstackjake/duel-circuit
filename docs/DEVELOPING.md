# Developing Duel Circuit

How the code is laid out, how a duel runs, how the CPU duelists think, and the tools that test and measure all of it.
Set up first with [BUILDING.md](BUILDING.md); for decks, characters and art, see [MODDING.md](MODDING.md).

- [Repository layout](#repository-layout)
- [Architecture](#architecture)
- [The CPU duelists](#the-cpu-duelists)
- [The harness](#the-harness)
- [App checks](#app-checks)
- [Fonts and text](#fonts-and-text)
- [Sound and music](#sound-and-music)
- [Historic decks](#historic-decks)
- [Replays](#replays)
- [Rarity and foil showcase](#rarity-and-foil-showcase)
- [Downloading card pictures](#downloading-card-pictures)
- [Before you send a change](#before-you-send-a-change)
- [Work notes](#work-notes)

In the commands below, `harness` stands for the built harness. Either type the full command or set an alias once per
terminal:

```bash
alias harness='dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll'
```

## Repository layout

| Path | What it is |
|---|---|
| `src/Ygo.Engine/` | The C# library: native bindings, prompt parsing, the duel loop, the CPU duelists, the campaign rules, sound. Targets netstandard2.1 (C# 9) so Unity can use it as a local package |
| `src/Ygo.Harness/` | Console app (net7.0): CPU-vs-CPU runs, exports, tests and studies. Reads the card databases directly (SQLite) |
| `unity/` | The Unity 6 project (6000.3.27f1). Scripts in `Assets/Scripts/`, builds and editor menu in `Assets/Editor/ProjectSetup.cs`, the one scene `Assets/Scenes/Main.unity`, foil and slab shaders in `Assets/Resources/`, the rules engine binaries in `Assets/Plugins/`, generated card data in `Assets/StreamingAssets/` (not committed) |
| `vendor/ygopro-core/` | Submodule: the C++ rules engine ([edo9300/ygopro-core](https://github.com/edo9300/ygopro-core)), patched at build time. Built in `vendor/ygopro-core/build/` and copied to `unity/Assets/Plugins/macOS/` |
| `vendor/CardScripts/` | Submodule: Project Ignis's Lua script for every card's effects |
| `vendor/BabelCDB/` | Submodule: Project Ignis's card databases (SQLite: stats and text) |
| `vendor/LFLists/` | Submodule: Project Ignis's Forbidden/Limited lists (the ones EDOPro uses) |
| `patches/ygopro-core/` | Our five patches to the rules engine, applied by `tools/build_core.sh` |
| `personalities/` | One `.profile` per character: name, deck pool, dialogue, play-style knobs ([MODDING.md](MODDING.md#characters)) |
| `decks/` | Built-in decks: the starter decks and other built-in decks directly in `decks/`; `history/` (74 historic tournament decks and `SOURCES.md`), `structure/` (the shop's structure decks), `alley/` and `headliners/` (Back Alley tables), `no-limits/` (the locked No Limits table), `recipes/` (card-name recipes for `tools/build_deck.py`) |
| `campaign/` | The campaign as data: circuits, story, guests, shop lines, the Library, the Back Alley, the Ladder, the Borrowed Road (`road.txt`), mats, card text timeline, deck ratings, measured advice. Each file explains its format at the top |
| `lflists/` | `history.lflist.conf`: the 41 historic TCG lists, April 2004 to October 2026 |
| `art/` | Shipped art: `portraits/` (duelists and alley regulars), `card-backs/` (duelists and a shared alley back), `mats/` (boss duel mats), `map/` (circuit map regions), `coin/` (coin toss faces), `logo/` |
| `tools/` | Scripts: `build_core.sh` (rules engine), deck and ban-list fetchers and checkers, `build_deck.py`, foil screenshot tools, `qa_copy.sh` |
| `docs/` | The guides ([index](README.md)); `docs/dev/` holds dated specs, QA reports and handoffs |
| `Directory.Build.props` | Sends every `dotnet build` output to `build/` (stray `bin/obj` under `src/` would break Unity's import) |
| `build/` | Not committed: harness builds, app builds, check output |
| `data/` | Not committed: YGOPRODeck's card-set data (`data/ygoprodeck/`) |
| `mods/` | Not committed: the editor's mods folder (save, decks, settings, your card pictures) |
| `rules/` | Not committed: a local copy of Konami's rulebook ([docs/dev/RULES.md](dev/RULES.md)) |

## Architecture

```
Unity front end (unity/Assets/Scripts)        Harness (src/Ygo.Harness)
            \                                   /
             Ygo.Engine (src/Ygo.Engine, C#, netstandard2.1)
                          |  P/Invoke (Native/OcgApi.cs)
             ygopro-core (C++, libocgcore.dylib / ocgcore.dll)
                          |  runs
             CardScripts (Lua)  +  card data (cards.bin or BabelCDB)
```

**The engine as a package.** `src/Ygo.Engine` is a Unity local package (`com.ygocampaign.engine`, listed in
`unity/Packages/manifest.json` as `file:../../src/Ygo.Engine`) and a normal project reference for the harness. The game
and the harness run the same duel code.

**The rules engine.** `Native/OcgApi.cs` binds ygopro-core's C API with `DllImport("ocgcore")`, which resolves to
`libocgcore.dylib` on a Mac and `ocgcore.dll` on Windows. The core is built with five patches
(`patches/ygopro-core/`):

1. `DUEL_SECOND_PLAYER_STARTS`: the second player can take the first turn (the coin toss; upstream always starts with
   player 0).
2. Effect sets ordered by creation instead of memory address, so a replay plays out exactly like the duel it recorded.
3. `DUEL_SHUFFLE_AFTER_DECK_LOOK`: the Deck is shuffled after any effect looks through it.
4. Duel snapshots: a duel made in its own memory arena (`OCG_CreateDuelInArena`) can be saved and restored in place,
   for the CPU's fast lookahead (JAK-122).
5. `DUEL_CLONES_OWN_SERIAL`: a cloned effect ends with the turn, and can be used again, like any other. Patch 2 broke that
   (JAK-235). With the flag, a card's effects are also walked in the order they were made, and a quick effect answers waiting
   events in the order they happened, not by memory address; a new effect is never taken for a deleted one whose address
   it got; and an effect copied with `Duel.MajesticCopy` has a label of its own. With or without it, ending an effect that takes others
   with it (a grant effect) no longer reads freed memory.

Patches 1, 3 and 5 are behind duel flags (`DuelFlags` in `Constants.cs`). Every new duel gets 3 and 5; a replay keeps the
flags it was recorded with, so an older one plays back as it was. The C# and the library must change together: a library
without a patch ignores its flag, and the replays recorded then claim a rule they weren't played by. `--repeat-test`
fails on such a library.

**How a duel runs.**

1. A `DuelRecipe` holds everything that defines a duel: the card data, the scripts, `DuelSettings` (seed, flags, who
   goes first) and both decks (four in a tag duel). The same recipe always makes the same duel.
2. `Duel` (`Duel.cs`) creates the duel in the core, adds the decks, and answers the core's callbacks: card data (from
   `cards.bin` in the game, from BabelCDB in the harness) and scripts (`FileScriptProvider`).
3. `DuelRunner` steps the core. Every message goes to listeners (the board, the log, the animation events in
   `Presentation/`, the sound). When the core asks a question, the runner hands the prompt (`Protocol/`) to that seat's
   `IDuelist`.
4. An `IDuelist` answers with response bytes: `SmartDuelist` and `RandomDuelist` (CPUs), `HumanDuelist` (you, through
   `Interactive/PromptPresenter`, which turns prompts into the choices the board shows), or a replay feeding back
   recorded answers. A human returns null until you've clicked; the runner asks again next frame.
5. Every response goes into a `ResponseLog`. Recipe plus responses reproduce the duel exactly: that's a replay, and it's
   how the turn planner tries out a line in a scratch copy.

**Scratch copies and memory.** The planner keeps a duel's scratch copies warm in lanes (`Scratch/ScratchPool.cs`), 5 to
9 MiB each. A duel on its own, as in the game, has up to 8. Duels played side by side in a study split the processors
(`ScratchPool.Share`), so each tries fewer lines at once and keeps fewer lanes; no choice depends on it. All lanes
together stay under 768 MiB (`YGO_SNAPSHOT_MB`); over that, a decision replays the duel instead, with the same result but
much slower. When you measure a long run on a Mac, read the footprint (`footprint <pid>`, or "peak memory footprint" from
`/usr/bin/time -l`), not RSS: RSS also counts save slots the core has already freed, until macOS wants the pages back.
`--snapshot-test --row 18` checks the split.

**Tag duels.** Each team has a second core duelist whose Deck, hand and Extra Deck swap in at the start of the team's
turns (`MSG_TAG_SWAP`). `TagSeat` hands each prompt to whoever is in play; `TagDuel` seats them so the order is lead,
lead, partner, partner.

**The Unity side.** `DuelController` (a partial class over many `DuelController.*.cs` files) is the composition root:
it loads data, wires the screens and runs duels. `BoardView` draws the duel; the campaign, shop, editor and other screens
are their own components. The built game reads cards, scripts, decks, characters and campaign files from
`StreamingAssets` (copied there by `ProjectSetup`); the editor reads them straight from the repository, so a change to
`campaign/` or `personalities/` shows on the next Play.

**[Character card backs](MODDING.md#character-card-backs) (JAK-152).** `ProjectSetup` copies the original PNGs to
`StreamingAssets/card-backs/`. `CharacterBacks` tries the mod first, then the packaged PNG, then `art/card-backs/`
in the editor. It maps `alley-regular` to `alley-grunt`, scales down at load to fit 236 × 344 pixels and caches
up to eight ids, including misses.
`DuelBacks.Begin` maps the characters to the deck order in `TagDuel.Recipe`. The starting team's lead and the other
team's partner open the duel. `CardView.DrawBack` uses the original deck stamped by `CopyLooks` in `FieldCard.Cover`,
even after a swap or change of control. `BoardView` keeps the previous stamps for animations. Deck piles and
unstamped cards follow the active duelist. Replay jumps rebuild the same mapping from recorded ids, the starting
team and tag swaps. No image goes into the replay.

**The board's words and turn display (JAK-94 stage 1,
[BOARD-STAGE1-SPEC-2026-12-17.md](dev/BOARD-STAGE1-SPEC-2026-12-17.md)).**

- `DuelNarrator` names cards in attack lines. `CodeAt` gives public cards. `AnyCodeAt` gives a card whatever its facing
  (`BoardState.CodeAt(duel, place)`), and the narrator asks it only for places whose controller is `Viewer`. `Viewer` is
  the seat reading the log: 0 when you play, -1 when watching (a CPU-vs-CPU duel or a replay), and then no face-down
  card is named. Never point `AnyCodeAt` at another seat's cards.
- `DuelText.Zone(card, viewer)` says an empty zone in words ("your Monster Zone, leftmost"; columns as the viewer sees
  them, the opponent's reversed). `DuelText.CardPlace(card, viewer, withPosition)` says where a card is;
  `PromptPresenter` adds the position only when two labels in one list would match. Labels are words only: a prompt's
  answer is the choice's index, so replays and `ResponseLog`s don't depend on them.
- `OwnerTags.Short(name)` is a duelist's tag for small boxes when you watch: the first name with titles skipped, upper
  case, at most 8 characters (longer: 7 and "…"). When you play, `BoardView` shows YOU and OPP instead.
- `BoardView.Render(board, deferTurnDisplay)`: only the duel step passes `true`. Then the ring, the header and the lit
  plate keep the turn shown until `BoardFx.Play` reaches each `NewTurn` and `Phase` event, and a hit's chip waits for its
  big number to land. Every other `Render` (a replay jump, a settings redraw, a staged check) shows the board's turn at
  once. Fast-forward always shows it at once.

**The turn flow (JAK-95 stage 2, [BOARD-STAGE2-SPEC-2026-12-18.md](dev/BOARD-STAGE2-SPEC-2026-12-18.md)).**

- Only `NewTurn` and the Battle Phase draw a banner (`BoardFx`). Both are in the turn player's colour
  (`BoardFx.BannerBar(blue)`), and the turn banner's words come from `BoardView.TurnBannerWords`.
- Standby, Main Phase 2 and End are armed instead. The ring's pulse (`BoardView.PulseTurnRing`, 0.3 s x Tempo) plays
  before the first event in the phase that is activity, and the batch waits for it. `BoardFx.PhaseActivity()` plays it for your
  own decision drawn in an armed phase and holds nothing. A phase with nothing in it only changes the ring's word.
- Tempo 0 and `Clear` draw no banner, play no pulse and drop what is armed or up on that frame. With Reduced motion a banner
  fades in place and the pulse does not grow the ring.

**The reveal tray and the summon form (JAK-119, [CYBER-JAR-TRAY-SPEC-2026-12-17.md](dev/CYBER-JAR-TRAY-SPEC-2026-12-17.md)).**

- `RevealTracker` (`Presentation/`) is the tray model. It is fed every core message in order, as the narrator is: message
  30 (`CONFIRM_DECKTOP`) opens a tray for the player who revealed, a move of a tray card sets its fate, and message 36
  (shuffle) is the shuffle. The tray closes at the `CHAIN_SOLVED` of the link that was resolving. `BoardView.Tray.cs`
  draws it, when the Reveal event plays in the animation batch, never ahead of it.
- `SummonLookahead.Probe` (`Interactive/`) finds a run of Special Summon prompts. It replays the duel in a scratch copy,
  answers the run with defaults and records it. It runs at most once per chain link. It returns null when the run can't be
  planned safely (a tag duel, a lone summon, a monster you can't already see) or when the copy disagrees with the live duel.
  Tokens get a form too (JAK-129): they come from nowhere, and only a Token may. Every run is played on to the end of
  its chain link, and it gives no form if anything is rolled, drawn or revealed after its first prompt: the form would
  tell the result early. So does any card shown, moved or turned up from a place the player can't see. Cards of an open
  reveal don't count, nor, when every monster is from your own reveal (Cyber Jar), what the opponent's Deck shows.
  `SummonEntry.LandsIn` is the position a token lands in when the core asks for none; its column says that word and has
  no switch.
- `SummonForm` is the board's one screen: a position switch and a zone for each monster, then Confirm. Confirm builds a
  `SummonPlan`. `HumanDuelist.Respond` answers the core's prompts from the plan one by one, so no prompt is drawn. The
  answers go into the `ResponseLog` as the same bytes clicking prompt by prompt gives (`--reveal-test` R1, `-revealcheck`
  F7, `-padcheck -padrows reveal` P8). Any mismatch (a wrong card, a zone no longer free, a position not offered, a
  rejected answer) drops the plan at that prompt: the log says so and the ordinary prompts take over.
- `ChoiceSet.Form` is the only thing that makes the UI draw a form. With it null, every prompt is as before.

Run the checks when you touch these files. `RevealTracker.cs`, `SummonLookahead.cs`, `SummonForm.cs`, `HumanDuelist.cs`,
`PromptPresenter.cs` or `DuelNarrator.cs`: `--reveal-test` (and `--board-words-test`). `BoardView.Tray.cs`, `BoardView.Pad.cs`,
`BoardFx.cs`, `PromptDialogs.cs` or `TermHelp.cs`'s `TipOnHover`: `-revealcheck` and `-padcheck -padrows reveal`. See [App checks](#app-checks).

**The collection (JAK-38, [KEEP-COPIES-SPEC-2026-11-28.md](dev/KEEP-COPIES-SPEC-2026-11-28.md)).** Campaign rules for
which copies you keep live in `Campaign/Profile.cs` (`Collection`) and `Campaign/CopyPins.cs`:

- `Collection.DeckCopies` (3): most copies of a card in one deck. `Collection.IdenticalCopies` (3): identical Raw copies
  held before a new one sells on arrival. `MaxCopies` is gone.
- `Collection.KeyOf(copy)` gives a copy's `VersionKey` (rarity, printing, text, condition word; Raw 9 and 10 are both
  "Mint"; a slab's word is its label). `Versions(baseCode)` groups a card's copies by key, `WouldKeep`/`Take` apply the arrival rule
  (a new Raw copy sells only when `IdenticalCopies` identical ones are held), and `Spares(neededByDecks, pinnedIds)` lists what Sell spares would sell.
- `Collection.Assign(deck, cards)` places copies into a deck's slots and honours the deck's pins first.
  `Added.NewVersion` marks the first kept copy of a version. `Collection.Keep` (`KeepRule.Three|Versions|All`) is a
  harness knob only; the game always plays `Versions`.
- `CopyPins.Read/Write/PinnedIds` read and write the deck's `#pins` note (`<code>:<k>:<id>`, k = pick order).
- `SellDesk.SellSpares(profile, spares)` (in `GradeEconomy.cs`) sells each copy through `SellDesk.Sell` under the
  `sell` ledger kind.

**The Album (JAK-39, [ALBUM-SPEC-2026-11-29.md](dev/ALBUM-SPEC-2026-11-29.md)).** The player's card album. The engine half
is `Campaign/Album.cs`; the screen is `AlbumScreen*.cs` in Unity. The index only reads the profile. The only DP the Album
moves is a premium cover's price (JAK-41, below).

- `AlbumIndex.Build(profile, cards, printings, catalog, shelves, shopYear, pinnedIds, neededByDecks, ...)` builds the index
  once per open (values precomputed). `Pockets(AlbumQuery)` returns one entry per card, or per copy with `EveryCopy`;
  `Themes(query)` groups the same pockets under archetypes; `Top(n)` is the Appraisal's copies by value.
- `Stats` is the Appraisal's numbers. `Sets` is a `SetChecklist` per shop set (open first, then sealed), with ghost slots
  and Every rarity counts. `ThemeChecklists` is the same per archetype; `HiddenThemeCount` counts themes that no pack
  on sale holds yet.
- `NumberIn(setPrefix, baseCode)` is a card's number in a set. `OnSale(baseCode)` is true when a pack on sale holds the card
  (themes and Related cards use it). `Related(baseCode)` is the editor's Related logic, cached.
- `PackCatalog.NumberOf(setCode)` strips the region ("MRD-EN069" gives "069").
- `Profile.AlbumLastSeen` (highest copy id seen when the Album last closed; higher ids are New) and `Profile.AlbumOpened`
  save as one `album <last seen> <opened 0/1>` line. An old save has none; an old build ignores it. The COMPLETE stamp
  and first-visit tips use `Profile.Seen` keys `album-stamp:<CODE>` and `album-tip:sets`.

**The Album's Front tab (JAK-40, [ALBUM-NEXT-SPEC-2026-11-29.md](dev/ALBUM-NEXT-SPEC-2026-11-29.md), "As built: JAK-40").**
Everything on it is free: no DP moves, no ledger kind. The engine half is `Campaign/AlbumFront.cs`; the screen is
`AlbumScreen.Front.cs` (bookplate, hero, showcase, case pages, place mode) and `AlbumScreen.Shelf.cs` (stands, plates).

- Save lines, written only when set (an old build drops them on its next save; bad lines are skipped on load):
  `front <slot> <copyId> <code>` (slot 0 is the hero, 10 slots), `shelf <stand> <copyId> <code>` (10 stands) and
  `plate <copyId> <kind> <yyyy-mm-dd>` (`name`, `grade`, `printing`, `date`). The code is only there to name a copy that
  later vanishes. Fields: `Profile.Front`, `Profile.Shelf` (`ShownSlot?[]`), `Profile.Plates`.
- `AlbumFront.Prune(profile, cards, out changed)` clears dead slots, a stand whose copy is no longer a slab (and not at
  the desk), and orphan plates. It returns one note per clear ("Dark Magician left your front page."). The Album runs it
  on open, saves if anything changed, and shows up to three notes joined, then "...and N more left the front page and
  shelf."
- `Showcase`, `StandsView` and `Case` return what is drawn. Unfilled slots take Odile's picks (`ShownCopy.Pick`, in
  `index.Top` order, one per card); unfilled stands take the best slabs not on a stand. `StandsDrawn` is
  `max(5, min(10, slabs))`. Picks are display only.
- `PlaceFront`, `PlaceStand`, `TakeOffFront`, `TakeOffStand`, `SwapFront`, `SwapStand` (make hero is `SwapFront(slot, 0)`),
  `SetPlate`, `PlateText` and `PlateLine`. `PlaceStand` refuses a Raw copy ("Only slabs go on a stand.").
- Protection: `AlbumFront.IsShown(profile, copyId)` (placed, never a pick). `Collection.Spares` (so Sell spares and the
  Album's Spares filter), `Ante.Stakeable` / `Ante.Blocked` and the bond trade (`CardUnlocks`) skip shown copies.
  `ShownWarning(profile, copyId)` is the line a single sale shows at the Grading Desk and the van; the sale still goes
  ahead. Odile's picks get no protection.
- Keys are in `AlbumScreen.Keys.cs` (`FrontKeys`, `PlaceKeys`, `PlateKeys`): A, D, H, M, N, Delete / Backspace. The pad has
  no letter equivalents; its buttons are the panel's rows.
- The hero slab uses `SlabView.Size.Full` at scale 0.64 (Reveal at 1.4 clipped at 720p). Case labels drop "GAUGE & GILT"
  when it does not fit. Gus's page, covers, stamps and spine pips came with JAK-41 and JAK-42 (below).
- The Album opens on Front on the first open of each app session (`_sessionOpened`); a shop link opens where it points.
  Odile's "No slabs yet" line shows once per save (`Seen` key `album-tip:case-empty`).

**The Album's stamps, covers and Gus's keepsake (JAK-41 and JAK-42, [ALBUM-NEXT-SPEC-2026-11-29.md](dev/ALBUM-NEXT-SPEC-2026-11-29.md),
"As built: JAK-41 + JAK-42").** The engine half is `Campaign/AlbumStamps.cs`, `Campaign/Covers.cs`,
`Campaign/Keepsakes.cs` and `campaign/covers.txt`. The screen is `AlbumScreen.Cover.cs` (frame, pips, stamp landing,
closed cover, drawer, buy confirm, Gus's page and reveal), `AlbumCovers.cs` (`CoverLook.Parse`, `CoverView.Build`) and
`AlbumMaterials.cs`.

*Stamps.* `AlbumStamps.All` is the 15, in bookplate order (`cards-100`, `-250`, `-500`, `-1000`, `-2000`, `-4000`,
`sets-1`, `-3`, `-10`, `master-1`, `slab-1`, `gem-1`, `spread-1`, `spreads-6`, `gus-last-page`).
- `Check(profile, index, catalog, today[, unlocks])` records every stamp whose measure now meets its step, once, with a
  date, and returns the new ids. It is never re-tested: selling below a step changes nothing. With `index == null` it
  tests the cheap measures only (cards, sets, slabs, Gem Mint slabs, Gus's ten); with the Album's index it adds master
  sets. `spread-1` and `spreads-6` count finished spreads only when a check is given the spreads catalog (the overload
  below; JAK-44). With `unlocks` it also
  gives Gus's keepsake when `gus-last-page` is recorded and the card isn't given yet. It writes no ledger line.
- Slabs and Gem Mint slabs don't count a keepsake (`slab-1` reads "Own a slab").
- `Waiting(profile)` lists recorded, not-landed stamps, oldest first; `Land(profile, id)` marks one landed;
  `Progress(...)` gives `(have, need)`. A stamp id this build doesn't know loads, stays in the save and never waits.
- Where it runs: `CampaignState.CheckStamps()` (no index) after `CheckSets`, `PayOwed` and every duel result
  (`AfterDuel`); `WithStampClause` adds "...and a new Album stamp." to the shop, trader, van, Recipe Book and Grading Desk
  status lines. A duel's results get one display-only row (`StampRowCharacter` grant; `WithoutStampRow` strips it, so no
  story batch or save ever carries it). `AlbumScreen.Open` checks with the index. `CampaignState.StampsChecked` redraws the
  Album button's mark. An old save gets its stamps, dated that day, on the first check.
- Save lines: `albumstamp <id> <yyyy-mm-dd> <0|1 landed>`. Written only when set.

*Covers.* `CoverCatalog.Load(campaign/covers.txt)`; `Cover { Id, Name, Look, Unlock, Drawer, Tier, Price }`. Tiers: `Default`
(`gus-old`, always owned), `Earned` (`unlock:` a stamp id, or `spread:<id>`, as Library Buckram's `spread:lecture`) and
`Premium` (`price:`).
- `AlbumCovers.Owns`, `Listed` (premium hidden until `Profile.LibraryOpen`), `CoverBlocked` (null = can buy),
  `BuyCover` (`Profile.Spend(Ledger.AlbumCover, price)`, then owns and wears it), `WearCover` (free) and `Worn`.
  `Ledger.AlbumCover = "album.cover"` is a sink only: nothing earns it, and nothing refunds or sells back a cover.
- Save lines: `albumcover <id>` (bought) and `albumwear <id>` (worn; absent = the default).
- The look is data. A `look:` row is `|`-separated parts: the board (`<kind> #hex`), then `binding`, `spine`, `thread`,
  `metal`, `corners`, `ornament`, `title`, `bands`, `edges`, `endpaper`, `extras`. The format is the comment at the top of
  `covers.txt`. `CoverLooks.Problems` lists what is wrong with a row. A new cover is a new block in `covers.txt`.
  A new material word (the `acrylic` one was added for Frosted Acrylic) is code: add it to `CoverLooks.Kinds`, to
  `AlbumMaterials` and to `CoverView`'s painter.
- The covers are drawn in code; there are no cover pictures. `CoverView.Build(parent, look, face)` draws a face
  (`Front`, `Spine`, `OpenFrame`, `BookplateBorder`, `Endpaper`, `Thumb`, `Silhouette`).
- The closed cover (`StartClosedCover`) shows on the session's first Album open and after wearing a different cover. It
  is skipped under Reduced motion. It plays the `pageturn` sound at the swing.

*Keepsakes.* `CardCopy.Keepsake` is a string id ("" = an ordinary copy; `gus-album`, and `road:0`..`road:10` from the Borrowed Road).
`IsKeepsake` is true when it is set. `CardUnlocks.GiveKeepsake(profile, code, rarity, slab, id)` gives one once per save
(`Seen` key `keepsake:<id>`; Source Reward, Paid 0, no ledger line). `CardUnlocks.GiveGusKeepsake(profile)` gives Gus's:
`Keepsakes.GusCard` (Gaia The Fierce Knight, 6368038) at its rarest printing in Gus's ten (Ultra Rare, LOB-006), grade 9
slab with floor 9, label `FROM GUS'S ALBUM`. `Keepsakes.GusTen(catalog)` is the first ten booster sets the shop sells,
by release date: LOB, MRD, MRL, SRL, PSV, LON, LOD, PGD, MFC, DCR (computed from the catalog; `--album-test` prints it).
- Saved as the optional 15th `copy` field (also on `rail` and `anteyours` lines, through `ReadCopy`). A build before
  JAK-42 drops it on its next save: the card becomes an ordinary Paid 0 slab (not DP-positive) and can't be given again,
  because the `Seen` key stays.
- Refusals, each with its own line (`Keepsakes.SellGus`, `DeskGus`, `OrvelRefusal`, `TradeRefusal`): `SellDesk.Blocked`
  (the Sell desk, Sell spares, the van), `Ante.Blocked` and `Ante.Stakeable` (Orvel), `CardUnlocks.Trade` and `TradeGives`
  (bond trades), `GradingDesk.Blocked` (submit and resubmit), `GradingDesk.CrackBlocked`, and `GradingDesk.Collect` (a
  keepsake that somehow sits at the desk comes back unchanged). The arrival rule (`Collection.Owned`/`Take`) never counts
  or displaces one. `Collection.Value` still prices it, but `SellPrice` is 0 and the Appraisal says "sells for 0".
  `DeckAccess` clones the flag. Odile's picks and the slab case skip keepsakes; a player can still place one.
- The Grading Desk greys a keepsake's speed cards, **Crack and resubmit** and **Crack** and hides its odds (JAK-43).
  Pressing one still refuses, for a build that skips the screen.

*Story.* `Story.AlbumOpenEvents(profile, covers)` returns the events an Album open raises, in order: `album`, then (only once
`album-gift` is seen or plays first in the batch) up to `AlbumCoverScenesPerOpen` (2) `albumcover:<cover id>` for earned
covers you own, `albumcovers` once the Library is open, and `albumstamp:<id>` for each recorded stamp. `gus-last-page`
waits until Gus's card is given. The scenes are in `campaign/story.txt` (`album-cover-*`, `album-covers`, `album-gus-card`).
`CampaignTest.TriggerOk` accepts the new triggers (`Story.IsAlbumTrigger`).

*Sounds.* `Audio/Sfx.Album.cs` adds six synthesized effects: `pageturn`, `pageturn_2`, `pageturn_3`, `pageturn_fast`,
`pageturn_fast_2` and `stamp`. This round plays only `stamp` (one per landing stamp) and `pageturn` (the closed cover's
swing). JAK-43 wires the page turns (below). Old effects are byte-identical. Their baseline rows are in
`src/Ygo.Harness/fixtures/audio-baseline.txt`.

*Keys* (`AlbumScreen.Keys.cs`): **C** (the pad's **X** on the Front pages) opens the drawer; in the drawer the arrows move,
**Enter** wears or opens the Buy confirm, **Esc**, **C** or **X** close it. The Esc order starts with the buy confirm, then
the drawer.

**The Album's themed spreads (JAK-44, [ALBUM-NEXT-SPEC-2026-11-29.md](dev/ALBUM-NEXT-SPEC-2026-11-29.md), "As built: JAK-44").**
Small pages that fill by themselves. No DP, token or card ever moves. The engine half is `Campaign/Spreads.cs` and
`campaign/spreads.txt`; the screen is `AlbumScreen.Spreads.cs`.

*The data.* `campaign/spreads.txt` has one block per spread: `spread: <id> | <title> | <curator>`, `opens:` (any number, all
must hold: `always`, `level:<n>`, `era:<yyyy>` the shop's year, `after:<scene id>`, `library`, `road`), `note:`, `done:`,
optional `pays: cover:<id>` and `count: no`, then 8 to 12 `slot:` lines. A slot is rules on one line, all of which must
hold: `card:<code>[,<code>]`, `sig:<character>`, `set:<prefix>`, `rarity:<word>[+]`, `slab:<grade>[+]`,
`printed:<yyyy>-<yyyy>`, `race:`, `type:`, `attr:`, `starter`, `road:<rank>`. The header of the file is the format. A new
spread is a new block. A new rule word is code (`SpreadRuleKind`, `SpreadCatalog.ParseRule`, `Compiled`).
- `rarity:` names a rarity by its whole name, with or without "Rare" (`rare`, `ultra`, `secret`, `ghost/gold`), with `-` for a
  space and `,` for any of several. A word that is no rarity's name matches every rarity that has it as a word
  (`parallel`). `+` means that rarity's price rank or rarer (`ultra+`).
- `set:` with `rarity:` needs one printing that meets both: the copy's own. A copy with no recorded printing falls back to
  the card's printing in that set at the copy's rarity.
- `road:<rank>` is filled by the Borrowed Road's keepsake for that rank (`road:<rank>` copies; JAK-45's Road page uses it). `SpreadContext.RoadOpen` is `AlbumRoad.IsOpen`: the invite scene seen, or any Road keepsake given.
- `SpreadCatalog.Load(path)` reads the file (a missing file is an empty catalog, and the Spreads shelf hides). `Problems`
  lists every fault: unknown words, slot counts outside 8-12, an unknown curator or cover, a `pays:` cover that is not an
  earned cover unlocked by `spread:<id>`. The shelf also hides when `Problems` is not empty.

*The engine.* `AlbumSpreads` (static):
- `IsOpen(profile, spread, ctx)`: the spread's `Seen` key `album-spread:<id>` is set, or every `opens:` holds. `MarkOpen`
  sets the key for each newly open spread without matching anything. Once open, it stays open, New Game+ included.
- `Match(profile, spread, index, ctx)` returns a `SpreadPage` (pockets, `Filled`, `Complete`, `FinishedDate`). It is
  deterministic and read only. Each slot takes a different card (base code). It finds the most filled slots by bipartite
  matching: earlier slots keep what they found, each tries its cards best first. A pocket shows that card's best fitting
  copy (`Shown`, then value, then oldest). A copy may fit several spreads. Copies at the Grading Desk count.
- `Check(profile, catalog, index, ctx, today)` marks newly open spreads, then records `spread:<id>` in `Profile.Stamps` (dated,
  not landed) for each open spread that is now complete and has none. It never re-tests, so a finished spread stays
  finished. The first counted spread finished also sets `Seen` `album-firstspread:<id>`, once per save. It writes no
  ledger line. `FinishedCount` counts recorded stamps of spreads that count (`count: no` skips First Pages).
  `Waiting` lists spread stamps not landed.
- Spoilers (`Describe`): a sealed pocket names nothing. "Not in the shop yet" is a `card:` slot whose card is not on sale and
  not owned, a `set:` slot whose set is sealed, or a `printed:` slot whose first year is past the shop's. "A rival you haven't
  met" (`sig:`) is never replaced by a name, even when you own the card. A met rival reads "{name}'s signature card".
  The card is named once you own it, it is on sale, or you beat the rival. `SpreadSlot.Text` is the rule in words with no
  name (`RuleWords`).
- `SpreadContext` carries what the profile and index don't: `Level`, `ShopYear`, `LibraryOpen`, `RoadOpen`, `StarterCodes`,
  `SignatureOf`, `RivalMet`, `RivalBeaten`, `OnSale`, `ScenesSeen`, and two optional fields, `Cards` (race, type and
  attribute data) and `NameOf`.
- `AlbumStamps.Check(profile, index, catalog, today, unlocks, spreads, ctx[, out finishedSpreads])`: with spreads, ctx and an
  index it runs `AlbumSpreads.Check` first, then the `Spreads` measure counts `FinishedCount`. With ctx but no index (the
  cheap path: shop, trader, van, desk, duel results) it only calls `MarkOpen`, so a spread that opened stays open through
  New Game+ even if the Album was closed. The result lists bookplate stamps only. `Progress(..., spreads)` reads the count.
- `Covers`: Library Buckram is `unlock: spread:lecture`. `AlbumCovers.Owns` is true once that stamp is recorded.
- `Story`: `firstspread:<spread id>` fires on the Album open after the first counted spread is finished
  (`AlbumSpreads.FirstFinished`), once per save, so only one of the seven scenes ever plays. Like the cover scenes, it plays on an open before the Album shows, and only once
  `album-gift` is seen or plays first in the same batch. `Story.IsAlbumTrigger(trigger, covers, spreads)` accepts it for counted spreads
  only. The scenes are `first-spread-*` in `campaign/story.txt`.

*The screen.* `CampaignState.Spreads` loads the catalog beside `circuits.txt`. `CampaignState.SpreadContextFor(index)`
fills the context: `Circuits.IsUnlocked` and `HasBeaten` for met and beaten rivals, `Unlocks.SignatureOf`, the index's
`OnSale`. `RoadOpen` is `AlbumRoad.IsOpen(profile)`. `StarterCodes` is the shipped starter deck (or its Historic edition) whose cards best
match the save's starter copies, when at least half match. A save doesn't record which starter it began with. Without a
match it falls back to the codes of the starter copies. It is worked out once per save and starter copy count.
`AlbumScreen.Open` calls `CheckAlbumStamps(index, ctx)`.
- The shelf is the third Sets shelf. **T**, **Shift+T** and the pad's **X** cycle Sets, Themes, Spreads (`CycleShelf`).
  Spines (`DrawSpreadShelf`): card stock, curator plaque, "n of m" and a bar, a NEW chip while the stamp waits, the small
  stamp once landed. One sealed spine ("A spread for later") whatever the number sealed, last, not a stop.
- A spread page (`SpreadView`): the note card first, then the pockets. Empty pockets say their rule. A single-card slot also
  shows where to get it (the same lines as a set's ghost pocket, Find in packs). Sealed pockets name nothing.
- The COMPLETE stamp lands once (`MaybeLandSpread`): the stamp is marked landed and saved at once, so a quit replays nothing.
  `stamp` plays at contact and `burst` 0.06 s later. Reduced motion draws it landed, and the sounds still play. It never
  lands behind the Find in packs panel (`FindOpen`, `Buying`): `CloseFindPanel` calls `LandAfterModal`. A key ends it. The
  sounds are played only while the Album is open.
- `AlbumScreen.DebugHoldSpreads` keeps the older `-albumcheck` rows from finishing spreads (any starter finishes First
  Pages on its first visit).

**The Album's polish (JAK-43, [ALBUM-NEXT-SPEC-2026-11-29.md](dev/ALBUM-NEXT-SPEC-2026-11-29.md), "As built: JAK-43").**
Page-turn sounds, the arrival sweep, view memory, `#` search tags, Open in Album from the deck editor and one shared Find
in packs panel. Nothing moves DP, tokens or cards.

*View memory.* `AlbumView` (in `Campaign/AlbumSearch.cs`) is `Sort`, `Descending`, `Grid`, `EveryCopy`, `Shelf` (`sets`,
`themes`, `spreads`), `SetSort` (`release`, `closest`, `complete`, `name`) and `ThemeSort` (`name`, `closest`, `complete`,
`size`). `Profile.AlbumView` saves as one line, written only when not default:
`albumview sort=Value desc=1 layout=grid every=0 shelf=themes setsort=closest themesort=name`. Every key is always written, in
that order. An unknown key is ignored and dropped on the next save. A bad value leaves that key at its default. An old save
has no line and re-saves byte-identical. `AlbumScreen.LoadView` reads it once per profile at `Open` and `SaveView` writes it
back (`AlbumScreen.Cards.cs`). Filters, search, the page and the cursor are never kept. The first open each session still lands on
Front. `_savedShelf` is the shelf you chose: a shop link or a `#missing` jump doesn't change it.

*Search tags (`Campaign/AlbumSearch.cs`).* `AlbumSearch.Parse(box)` returns an `AlbumSearchParse`: `Tags` (each an `AlbumTag`
with `Word`, `Kind`, `Not`, `Arg` and `Typed`), `Name`, `NotWords`, `MissingSet`, `Reading` and `Hint`. `AlbumIndex.Pockets`
applies it when `AlbumSearch.MayHaveTags(query.Search)`; any other box searches as before.
- A tag word starts with `#` and then a letter (`IsTagWord`). `#2` is name text. A leading `-` negates (`IsNegation`),
  unless the word also ends in `-` ("-Assault-"). A trailing `'s` is dropped.
- Kinds (`AlbumTagKind`): Copy (`CopyTags`: `slab raw gem mint foil spare picked desk original new gift front`), Card
  (`CardTags`: `wish`), CardType (`TypeTags`: `monster spell trap normal effect ritual fusion synchro xyz link pendulum`),
  Rarity (every word of every rarity's name, built from `Rarities.Name`, minus words that are another tag), Missing, Unknown.
- Each tag uses its chip's predicate (`CopyTag`, `CopyPasses`, `CardPasses`; the copy facts the index knows are an
  `AlbumCopyFacts`). `#gem` is slab 10, `#mint` shown grade 9 or more, `#foil` a rarity whose `Rarities.FinishOf` isn't plain,
  `#gift` a keepsake or Paid 0, `#front` `AlbumFront.IsShown`. The tags compile once to bit masks on first use. Rarity tags OR,
  card-type tags OR, all the rest AND. Copy tags (rarities too) must hold on one copy, and the pocket's face is a passing copy.
- `Reading` is "Reading: #slab · -#new · name 'dragon' · not name 'magician'" (empty without a tag or a `-` word). `Hint`
  holds "No tag #x: did you mean #y?" (`Closest`: edit distance, ties to `AllTags` order), "Add a set code: #missing MRD",
  and, with `#missing CODE`, the note that other words are ignored. `#missing CODE` sets `MissingSet` (2 to 8 letters or
  digits); the screen's Enter opens that set's checklist on Missing only (`OpenMissing`), or says "No open set has the code X."
- The screen (`AlbumScreen.Cards.cs`) shows `TagChips` first among the filter chips (name `TagChip`; `RemoveTag` takes out
  every word typed as that tag, via `AlbumTag.Typed`), and `TagSummary` puts `Hint` or `Reading` in the "Showing n of m" line.
- A new tag word is code: add it to `CopyTags` and `CopyBit`, `CardTags` or `TypeTags`.

*Page-turn sounds.* `AlbumScreen.TurnSound(dir)` (in `AlbumScreen.Book.cs`) runs for a spread turn in pages mode, animated or
not. It does nothing under 0.12 s since the last. At 0.45 s or more it plays a full `pageturn`, `pageturn_2` or `pageturn_3`
(a private `System.Random`, never the same variant twice running). Otherwise it plays `pageturn_fast` or `pageturn_fast_2`
in turn. A turn back plays at pitch 0.94. Grid pages, the layout toggle, the Sets shelf and the cover drawer still call `Flip`.
The cover's swing still plays `pageturn`. All use the Interface bus (`ui: true`).

*The arrival sweep.* `CardFoil.PrizeKind.Sweep` is shader kind 3, a light band over the card with a strength from
`CardFoil.SweepStrength(rarity)`. It lives in `CardFoil.Prizes` under keys `CardFoil.AlbumKeys | n` (`IsAlbumKey`;
`AlbumSweeps` counts the live ones; `ClearAlbumSweeps(keep)` ends them).
- `AlbumScreen.Sweep(items, place, force)` starts one per Rare-or-better picture: 0.48 s long, 45 ms a column (left page
  0 to 2, right 3 to 5) and 15 ms a row after the first. It does nothing in grid mode (not on Front), with `CardFoil.Mode ==
  Off` or under `FxSettings.ReducedMotion`. `_sweepSig` stops a redraw of the same pockets (a wishlist star) sweeping again.
- `TurnArrival` waits while a turn key is held (`_pendingArrive`, then `PendingSweep` each frame): spreads passed through
  get no sweep, and the one you stop on sweeps once the key lets go. The Front tab's arrival (`AlbumScreen.Front.cs`) sweeps the
  hero (`HeroSweepKey`), the showcase, the stands and the case the same way, and waits under the closed cover.
- Gus's keepsake reveal sweeps its slab (`GusSweepKey`, in `AlbumScreen.Cover.cs`).
- Checks read `DebugSweeps`, `DebugSweepsSkipped`, `DebugLastSweep`, `DebugSweepPending` and `DebugGusSweeps`.

*Open in Album (`DeckEditor.Album.cs`).* On the reading view's tab bar (campaign, your own collection, not a loaner) the
**Open in Album** button (`OpenInAlbum`, off when you own no copy) and key **A** (`KeyOpenInAlbum`) call `OpenAlbumOn`. It calls the
`DeckEditor.OpenInAlbum` hook with the card's base code. `DuelController.OpenAlbum(set, editorCode)` opens the Album over
the editor (`AlbumScreen.OpenFromEditor`, `FromEditor`): its Back reads "Back to deck", and Esc, B or Back to deck put the
editor back as it was. `DeckEditor.AlbumOver` makes the editor's keys wait while the Album, its pack buy or its scenes are up. `AfterAlbum(changed)`
works out the editor's lists, deck and reading view again when the Album bought or traded (and does nothing otherwise).

*One Find in packs panel (`FindPacksPanel.cs`).* Both screens use it. It owns the look, rows, cursor, keys, hint, message line
and the Card Trader's question. Each screen hands it a `FindPacksPanel.Spec`: the card, offers, counts, `LaterLine`, whether
`Trader` shows, and what `Buy`, `Trade`, `Close` and `Busy` do. `DeckEditor.FindPacks.cs`, `DeckEditor.FindTrader.cs` and
`AlbumScreen.FindPacks.cs` are now adapters. The editor lists later packs greyed. The Album sets `LaterLine` to "Also in a
pack that arrives later." (no set, year or odds). `FindPacksPanel.TradeMessage` gives the trade's message, and a trade that
completes a set adds a second line in the panel. The hint is `Hint`, `HintTrade`, or `HintOnTrader`
("Enter or T trade"), and the disabled Trader button shows its reason as words, with no tooltip.

*The Picker (`Picker.cs`, JAK-72).* A list that opens over a screen from a select box: grouped rows, the current item ticked and in view, type-to-search above 12 rows, a preview pane, and mouse, keyboard and pad. A screen builds a `PickerSpec` (`Id`, `Title`, `CurrentId`, `Items`, optional `Sorts`) and hands it to `Picker.Open`; a choice closes the Picker and then calls `onPick`, and `onClose` runs only for a close with no pick. `Picker.SelectBox` draws the closed control. While one is open, `Picker.AnyOpen` is true, so a screen's own keys and pad handlers must return early on it. From `CampaignScreen.cs` (YOUR DECK):

```csharp
_deckBox = Picker.SelectBox(_detail, 80, top + 32, 380, 44, "", OpenDeckPicker, "Choose a deck");
// OpenDeckPicker builds a PickerItem per deck (Id, Title, Second, Group, Right, Tone, Preview), then:
var spec = new PickerSpec { Id = "campaign.deck", Title = "CHOOSE YOUR DECK", CurrentId = profile.Deck, Items = items, Noun = "decks" };
Picker.Open(_detail, spec, PickDeck);   // PickDeck(string id) sets the deck, saves and shows the page again
```

A sort's choice is saved in PlayerPrefs under `picker.sort.<Id>`. The versus screens (`DuelController.cs`, `OpenVersusDeckPicker`) and the Recipe Book's order (`RecipeOrder` in `RecipeBook.cs`) are the other users. In stage P2 (JAK-73) the Back Alley stake (`OpenStakePicker` in `DuelController.Alley.cs`), the Tag Cup partner (`OpenPartnerPicker` in `CampaignScreen.cs`), the Free Duel and tag setup duelist and deck, the editor's bot test and Seen-in-duels chip, and the editor's recipe list (`DeckEditor.RecipeMenu.cs`) became Pickers. `DuelistPickers.cs` builds the two shared ones: `DuelistPickers.Duelists(...)` (CHOOSE A DUELIST) and `DuelistPickers.Decks(...)` (CHOOSE THEIR DECK), from a `DuelistPickerData` the screen fills (roster, who is offered, who is met, deck titles, stars, ban lists). `PickerSpec.Second` (a label and an action) is the second button, used by the recipe list's "Build as a new deck" (Shift+Enter, pad Y). A Picker's canvas opens above the screen it opens from (`max(32, that canvas + 1)`), so the tag setup keeps it in front. Design and deviations: [PICKERS-CONTROLLER-SPEC-2026-12-03.md](dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md) (sections I and J).

*Small things.* The Grading Desk (`GradingDeskScreen.cs`) greys a keepsake's speed cards, Crack and resubmit and Crack and
hides its odds, and the slab sits higher so its grade label shows for every copy. 720p stand labels keep the space between
words. The shelf's key hints follow the stop (M, Delete and N only on a stand with your own copy), and a shelf with 0 slabs shows
the empty-case text. The `-albumcheck` test slabs carry their set's printed month. `DebugRevealLog` is gone.
`AlbumMaterials` paints its tiles on a worker thread.

**The Borrowed Road (JAK-26, JAK-27, [docs/dev/ROAD-BUILD-SPEC-2026-11-30.md](dev/ROAD-BUILD-SPEC-2026-11-30.md)).** The
end-game mode: six stops on rented decks, 11 Road Ranks. The rules and numbers are in
[ENDGAME-SPEC-2026-11-25.md](dev/ENDGAME-SPEC-2026-11-25.md), sections 2 to 4. The numbers live in data, not code. A missing
`campaign/road.txt` gives `Road.Empty` and the mode stays shut. It is open when the Library is (`Road.IsOpen`).

| Where | File | What it is |
|---|---|---|
| Data | `campaign/road.txt` | The pool, towns, champions, posters, boons, bus stages, fares, rank rules, souvenirs, the safe route, the keepsake rewards and line pools. The top of the file is the format; [MODDING.md](MODDING.md#the-borrowed-roads-data) lists the lines |
| Data | `personalities/mabel.profile` | Mabel, who keeps the souvenir stand. Not a duelist |
| Engine | `Campaign/Rated.cs` | Mode-neutral helpers: the ratings reader, the toss call, the rated-pool picker, `SeedRng` |
| Engine | `Campaign/Road.cs` | `Road.Parse` and `Road.Load`: the data, the rules per rank, fares, Miles, triggers; `Problems` names bad lines |
| Engine | `Campaign/RoadRoute.cs` | `RoadRoute.Generate`: one route from the save's seed; `Describe` and `FromText` are its save form |
| Engine | `Campaign/RoadState.cs` | `Profile.Road`: rank, Log, Miles, souvenirs, the active run. A default state writes nothing |
| Engine | `Campaign/RoadPlay.cs` | Playing it with no Unity: start, forks, duels, swaps, boons, Kit, the bus |
| Engine | `Campaign/Souvenirs.cs` | Mabel's stand: the catalogue, `Buy` (the only Miles spender), `Equip` |
| Harness | `RoadTest.cs`, `RoadCheck.cs`, `RoadSim.cs`, `Arbitrage.Road.cs` | `--road-test`, `--road-check`, `--road-sim`, and the Road's DP loops in `--arbitrage` |
| Unity | `CampaignState.Road.cs`, `CampaignScreen.Road.cs`, `.RoadLog.cs`, `.RoadStand.cs` | The Kit's bus tab and its four tabs: the run, the bus, Mabel's stand, the Pilot's Log |
| Unity | `DuelController.Road.cs`, `RoadArt.cs` | The road's duels (the Ladder's path, with the rental as your deck and no ban list) and the pictures drawn in code (pins, backs, tints, frames) |
| Unity | `DuelController.RoadCheck.cs` | The app checks `-roadcheck` and `-roadsaveclear` |

Rules to keep:
- **Zero pay.** Road duels pay no DP, EXP, tokens or ordinary cards. DP moves only at `RoadPlay.Start` (the fare,
  `Ledger.RoadFare`) and `RoadPlay.PayBus` (`Ledger.RoadBus`), both sinks. The one grant is a rank's first-clear keepsake
  in `RoadPlay.RecordDuel`. A source scan in `--campaign-test` (`RoadGuard`, in `LedgerCheck.cs`) fails on anything else.
- **Miles are firewalled.** `RoadState.EarnMiles` and `SpendMiles` are the only writers. No method both changes Miles and
  calls `Spend` or `Earn`.
- **A reload never rerolls.** The whole route and every choice are saved. Use `SeedRng`, not `System.Random`.
- **Old saves load.** A save with no Road data re-saves byte for byte. New Game+ leaves `Profile.Road` alone.
- **CPUs.** `RoadPlay.Next` returns the character at skill 1.0. Nothing else about a CPU changes.

**Developer mode.** The editor, a development build, `-dev`, or any `-<name>check` flag turns it on: **F12** then shows
the developer panel (matchup picker, decision list, log, test buttons). A normal build keeps these tools locked.

### Enter and the full-screen keys

| Key | What it does |
|---|---|
| F11 | Full screen or a window, on every screen (`WindowSize.Toggle`, as Settings > Window). macOS uses F11 for Show Desktop unless that shortcut is off or changed: the game never gets it then |
| Option+Return (Mac) | The same |
| Alt+Enter (Windows) | Unity's own switch. The game adds none: two would cancel out |
| Alt+Enter (Linux) | None of the game's. Whether Unity's Linux player switches by itself is not verified, so Settings names only F11 there |

Alt+Enter never confirms anything. **Read Enter only through `EnterKey.Down()`** (or `EnterKey.Down(keyboard)`), and
"press any key" through `EnterKey.AnyDown`; `-rescheck` fails on a script that reads `KeyCode.Return`, `enterKey` or
`Key.Enter` itself, reads `anyKey.wasPressedThisFrame`, or makes a plain `InputField` or `InputSystemUIInputModule`. The few
lines that may are listed with their reason in `StrayAllowed`. The UI's Submit is covered by `GameInputModule`, text boxes by `GameField` (what `Ui.Input` makes): use
`Ui.Input`, not a plain `InputField`. The keypad's Enter is the main one everywhere (JAK-222): `EnterKey` reads both,
`GameInputModule` adds it to Unity's Submit, which has only the main one, and `GameField` drops the second event a Mac sends for
it (U+0003, which `InputField` types as a line break). The keys do nothing in a check run unless it sets `WindowSize.DebugReadKeys`.

When the window comes back from another one, a keyboard that reads Alt as down is reset (the Input System would keep an Alt
let go over there). A Mac is asked whether Option is held. Elsewhere Enter confirms nothing for half a second after the
window comes back, in case Alt is still down.

### Controller focus (Highlight style)

JAK-74, stage C1, JAK-75, stage C2 (the duel board), JAK-76, stage C3 (the deck editor), JAK-97 (the white frame) and JAK-77, stage C4c (the remaining screens); the design and the "As built"
notes are in [PICKERS-CONTROLLER-SPEC-2026-12-03.md](dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md) (sections E, K, L and M). The player's side is
in [PLAYING.md](PLAYING.md#controller). The Cursor style is the old virtual mouse and does not use any of this.
In the Highlight style one white double frame sits on one item of the screen in front. The D-pad or the left stick moves it, A is a
left click on it and X a right click.

**The pieces** (all in `unity/Assets/Scripts`):

| Piece | What it is |
|---|---|
| `PadSettings.cs` | The saved style (`pad.style`; `DefaultStyle` is `Highlight` since C2, a saved "Cursor" stays Cursor; `CheckStyle` is the style a check run uses) and button names (`pad.names`, `PadNames`), and the pad family for the hint words. `PadSettings.Persist` false stops all reads and writes (checks set it) |
| `PadFocus.cs`, `PadFocus.List.cs` | The focus core: a `MonoBehaviour` with static members. Finds the items, keeps one focused, moves it, repeats a held direction, draws the frame (on the controller canvas). `PadFocus.Border` is `FocusMark.Total`, 10 px |
| `FocusMark` (in `UiHover.cs`) | The one recipe for every highlight frame: five 2 px bands, white double lines on dark edges (below) |
| `ClickTargets.cs` | The clickable things on screen: `Find()`, `FindUnder(root)` and `Invalidate()`. The same list the Cursor style's D-pad jump uses. `IPadStop` / `PadHoverStop` (C4c) mark a box nothing clicks that the frame may still rest on (below) |
| `DuelController.Pad.cs` | `ResolvePadScreen`: which screen is in front and which kind it is. The allowlist |
| `BoardView.Pad.cs` | The duel board's side of it: zones, keys, moves and buttons (below) |
| `DeckEditor.Pad.cs` | The deck editor's side of it: zones, keys, moves, buttons, the panel stack, the Deck menu and the hint line ("The deck editor", below) |
| `DuelController.PadCheck.cs`, `.PadCheck.Board.cs`, `.PadCheck.Editor.cs`, `.PadCheck.Keyboard.cs`, `.PadCheck.Marker.cs` | The `-padcheck` rows: C1's, the board's (49 to 73, and F1 to F4), the editor's (74 to 98), the keyboard's (K) and the marker's (100 to 109, JAK-97) |
| `DuelController.PadCheck.Core.cs`, `.Scenes.cs`, `.Campaign.cs`, `.Album.cs`, `.Tour.cs` | C4c's rows, one file a part: X1-X13 and F5 (Core), S1-S12, M1-M15 and F6 (Campaign) and A1-A16; `.Tour.cs` is the reachability tour lifted out of row 41 and the shots helper (JAK-77) |
| `CampaignScreen.Pad.cs`, and `IPadScreen` code in `MainMenu`, `SettingsScreen`, `CampaignScenes` | Screens that register zones or take moves and buttons first |
| `TagSetupScreen.cs`, `ReplayBrowser.cs`, `WeekendScreen.cs`, `AlbumScreen.Pad.cs`, `DeckEditor.Pad.cs` (Find in packs), `CampaignScreen.Pad.cs` (`RoadPad`, Kit's bus), `DuelController.Lessons.cs` (`PadLessonPrep`) | Screens that name themselves with `IPadSource` (C4c): see "Add a screen", step 1 |
| `ControllerSupport.cs`, `ControllerBindings.cs` | The virtual mouse the frame parks on the focused item, the bindings and the hint words |

**The screen kinds** (`PadKind`, what `ResolvePadScreen` returns for the screen in front):

| Kind | Meaning |
|---|---|
| `Pointer` | The resolver's last line, for a screen that names nothing. `PadFocus` does nothing, the Cursor style's pointer works and the hint line starts "Pointer used here". Since C4c every screen a player reaches names itself, so this is a fallback only (the spec, E.10.9, leaves the Structure decks to it: no player reaches them) |
| `Frame` | The frame moves between the screen's items (zones, else every clickable thing under its root) |
| `FrameMarker` | `Frame` plus the gold diamond at the focused item's lower right corner (the duel board since C2, the deck editor since C3) |
| `Own` | The screen draws its own highlight and reads the pad itself: a Picker, a story scene, the Album, "Preparing the lesson". A is its Enter and no frame is drawn. Since C4c the left stick reaches an `Own` screen's `IPadScreen.PadMove` (the D-pad it reads itself) |
| `List` | An `ArrowNav` screen (the shop, the Recipe Book...): its own highlight takes the moves, and at the list's edge the frame goes out to the buttons around it and back in |

An unknown screen gets `PadScreen.Pointer("other")`. That is the rule that keeps everything reachable: a screen goes on
the allowlist only when it has a tour entry in `-padcheck` row 41, which fails on any click target the pad cannot reach.

**The frame's look (`FocusMark`, JAK-97).** Gold means "you can act" (playable cards, "Place here"); the white frame means
"you are here". `FocusMark` in `UiHover.cs` is the one recipe for the frame: five bands of `Band` (2 px), outside in a dark
edge, a white line, a dark gap, a white line and a dark inner edge, `Total` 10 px. `Build` makes them inside a holder,
`Read` and `IsMark` let a check read them back, and `Resnap` redraws them after the holder moves. `FocusMarkSnap` snaps the
band edges to whole screen pixels so the lines stay crisp and never gap at 1280x800. `PadFocus` draws its frame with it
(with `pulseLines`, so only the white lines pulse, and not in Reduced motion). So do the list highlights (`ArrowNav.Mark`:
the Shop, the Recipe Book and the other `ArrowNav` lists), the Album's cursor, the Grading Desk's rows and the Import screen's keys.
The Album's cursor sits wholly outside a pocket (6 px out and 4 in on a grid tile), so it never covers the caption; an
`-albumcheck` row walks a spread and the grid for that, and `-albummutant oldcursor` fails it.
**A new highlight must use `FocusMark`.** Do not draw a gold fill or your own frame, and do not use gold for "you are here".
The diamond stays gold, on `FrameMarker` screens only. The empty zone frames on the board are `Playmat.ZoneNeutral` on every
mat. Cards you can pick wear a "Pick" tag and a picked one "✓ Picked" (`BoardView.MarkFieldPicks`); a picked decision row
starts with "✓ " (`PromptPanel`).

**Add a screen to the Highlight style.**

1. **Name it.** Since C4c a screen that is not `DuelController`'s own names itself: implement `IPadSource` (`PadFocus.cs`)
   and call `PadFocus.AddSource(this)` once, at the screen's Init. `PadScreenNow()` returns `new PadScreen(id, kind, root)`
   while the screen is open and `PadFocus.InFront(root)` is true, else `null`; it runs every frame, so it allocates nothing.
   The resolver asks the sources after the menu and before the deck editor, in the order they were added, and the first
   to name a root wins. A source that throws is skipped (one warning); a `MonoBehaviour` source that is destroyed is
   dropped; `PadFocus.RemoveSource` takes one out. `ReplayBrowser`, `TagSetupScreen`, `WeekendScreen`, `AlbumScreen`
   (`AlbumScreen.Pad.cs`), `CampaignScreen`'s `RoadPad` and `PadLessonPrep` are the examples. Add `IPadScreen` (step 3)
   for B, LB, RB and Y. The screens `DuelController` itself owns (the title, Settings, the menu, the
   versus page...) stay lines in `ResolvePadScreen` (`DuelController.Pad.cs`); the order is the stacking order, a screen
   above another goes first, and `PadFront(root)` is true when nothing covers the root's centre.

   ```csharp
   if (_settings != null && _settings.IsOpen && PadFront(_settings.Root)) return new PadScreen("settings", PadKind.Frame, _settings.Root);
   ```

   The first argument is the screen's id (the focus memory is kept per id). Expose the screen's root as a property
   (`Root`). A screen with a panel over it that the style does not cover must not match while the panel is open (see
   `CampaignScreen.PadPanelOpen`: the check's mutant `m:panels` gives the old answer, since C4c it is otherwise false).
2. **Register zones (optional).** A screen with no zones works: every clickable thing under its root is an item.
   Register zones when the order, links or start matter. The owner is the screen's root, the same `RectTransform` the
   resolver returns. Wrap the code in `#if ENABLE_INPUT_SYSTEM`: `PadFocus` does not exist without it.

   ```csharp
   PadFocus.Zones(_root,
       new PadZone { Id = "detail", Area = _detail, StartAt = NextUpDuel },
       new PadZone { Id = "tabs", Area = (RectTransform)_districts.transform },
       new PadZone { Id = "list", Area = list });
   ```

   `PadZone` fields: `CoverLayer` (see the board, below), `Id`, `Area` (the zone's rect), `Items` (a function listing `(key, rt)`; null finds the clickable
   things in `Area`), `Up`, `Down`, `Left`, `Right` (the id of the zone a fresh press past the edge goes to), `Wrap`
   (a fresh press past the edge goes round, with 8 items or fewer), `Start` (the start item's key) and `StartAt` (the start
   item as an object, tried first), `CanFocus` (which items may have the focus: legal targets), `ClickTarget` (the part of
   an item A clicks: Settings uses the row's value button) and `Marker` (the diamond for this zone; null follows the kind).
   Clickable things outside every zone (a header, a dialog) are items too. A zone whose visible items are all covered (a
   modal is over it) is left out, so the focus stays in the modal and goes back when it closes.

   A screen that lists its own items (Settings, `MenuScreens.cs`):

   ```csharp
   PadFocus.Zones(_root, new PadZone
   {
       Id = "rows", Area = viewport, Items = () => _padRows,
       Start = () => _padRows.Count > 0 ? _padRows[0].key : null,
       ClickTarget = rt => _rowValue.TryGetValue(rt, out var value) ? value : null,
   });
   PadFocus.Register(this);
   ```
3. **Or implement `IPadScreen`** when the screen has a focus model of its own (Settings' value steps, the campaign's
   district tabs). Register it with `PadFocus.Register(this)`; it is matched to the resolver's root by `Owner`.
   `PadMove(Vector2Int dir, bool repeat)` gets each move first (x -1 left, +1 right; y +1 up, -1 down) and returns true
   when it handled it, so the frame does not move. `PadButton(PadAction action)` gets each button first (Select,
   RightClick, Back, Extra, PagePrev, PageNext, Pause, Terms, Ask, CheckField, Reader; never SwitchStyle) and returns true when it
   took it: nothing else acts on it that frame (`PadFocus.Consumed`), and Select and RightClick do not click. `PadLegend`
   is the hint line; null gives the general one (`ControllerBindings.HighlightLegend`). From `CampaignScreen.Pad.cs`:

   ```csharp
   bool IPadScreen.PadButton(PadAction action)
   {
       if (action != PadAction.PagePrev && action != PadAction.PageNext) return false;
       if (_districts == null || !_districts.activeInHierarchy) return false;
       // Not under anything over the screen (a panel, a dialog, the day's note): the tabs must be the ones in front.
       if (KeyConfirm.AnyOpen || !ArrowNav.InFront(_root, (RectTransform)_districts.transform)) return false;
       ...
   }
   ```

   Gate every handler on what may cover the screen (`KeyConfirm.AnyOpen`, `ArrowNav.InFront`, `ControllerBindings.Capturing`):
   a handler that ignores a modal acts under it.
   **Every new screen follows these rules** (C4c; each has a row that fails without it):

   - **Take every button you have no use for.** `PadButton` returns `true` for B even when B does nothing (a choice is
     needed: the coin toss, the first-duel offer, the results), and `true` for LB, RB, Y, View, LT, RT and R3 when the screen
     has no use for them (`CampaignScenes.Unused`). A button left unused falls through to `DuelController`'s handlers
     under the screen: B to the duel's prompt, Y to Skip to my turn or the phase picker, LB / RB to the prompt's pages.
     Never take A, X, Start or L3: the frame, the pause and the style switch own them. Rows S12 and M13 count the times a
     button reached `DuelController`.
   - **Stand down while `Picker.AnyOpen`** (the on-screen keyboard counts): `PadButton` returns `false`, and a screen that
     reads keys itself reads none (the Album's `Update` returns before `_keys.Read`, as the keyboard has no scrim of its own
     and the Album's probe would read the D-pad twice). Draw one highlight only: the Album hides its own marks under a Picker.
   - **A box that has a tooltip and nothing to click** gets `PadHoverStop` beside its `TipOnHover` (`CampaignScreen.PadStop`
     does both checks; `WeekendScreen` has its own). The frame may rest on it, A clicks nothing, and the parked pointer
     shows the tip. The text must have `raycastTarget` on, or the tip never shows (the off-day line did not).
   - **A text field** needs nothing: A on a framed field opens `PadKeyboard` through `PadFocus.Buttons`. A screen that
     must act on its Done (the Album's theme and set boxes) calls `PadKeyboard.OpenField(field)` itself.
   - **Rebuilds** keep the frame by key (see "Stable focus keys"): a label that changes on arming (Trade to Confirm) is a new
     key, and the frame goes to the nearest item.

4. **An `ArrowNav` list screen** (`PadKind.List`): name its overlay (`Ui.Overlay(transform, "Shop", 14)`) and add that
   name to `PadLists` in `DuelController.Pad.cs`. Call `ArrowNav.MarkRow(rt, index)` on every row or tile the list's own
   highlight reaches (`index` is the row's index as the step helpers count it, -1 when not known; the tour uses it), and on nothing else: the frame skips marked things, so a marked button is unreachable by the frame.
   The step helpers (`ArrowNav.Step`, `NextRow`, `PageRow`) report an edge when a pad move finds nothing. A screen that
   steps without them calls `ArrowNav.ReportEdge()` itself, for example when its list is empty:

   ```csharp
   if (k.Move != Vector2Int.zero && _recipes.Count == 0) ArrowNav.ReportEdge(); // nothing to step: the pad's frame may go out
   ```
   A list screen's own panel (Sell spares, the special order, the slab reveal, Moth's van's Sell spares) needs nothing: when its
   `ArrowNav` list reads nothing for more than 3 frames and a stretched child of its overlay covers the list, the resolver
   names it `list:<name>:panel` (a Frame screen; B presses its Close, Cancel or Back; `PadPanelRoot`).
5. **Add the tour entry and rows.** The reachability tour (`PadTour`, `DuelController.PadCheck.Tour.cs`; row 41 and row X8
   run it) opens each covered screen and walks every click target. Add yours there, with a name for anything the pad
   reaches in another way. Then add rows to the part's file (see "App checks") and a mutant that switches one behaviour off.

**A board-like screen** (the duel board, `BoardView.Pad.cs`, `PadKind.FrameMarker`). Where cards are drawn and redrawn all
the time, a screen needs a few more things than a menu.

- **Zones with keys.** One `PadZone` per group (hand, your field, theirs, piles, the decision list, the turn controls...).
  `Items` gives each thing a key from what it is, not from its view: a card is `c<controller>:<location>:<sequence>`, a pile
  `p<controller>:<location>` (`BoardView.PadKey`). The board lists them again after every redraw.
- **`IPadScreen`.** The screen's `PadMove` does the row-and-column moves the spatial search gets wrong, and returns false to
  let `PadFocus` search. `PadButton` takes B, LB and RB, R3 and the clicks it must refuse. Register it with
  `PadFocus.Register(this)`, and call `PadFocus.FocusIfItem(rt)` to move the focus (it moves only onto a real item).
- **Narrowing with `CanFocus`.** During a selection a zone lets through only the legal cards. The board's other controls are
  left out while a selection or a modal is up.
- **`ClickTarget`.** The part of an item A clicks. A hand card gives a point high on the card: in a big fan the end cards'
  centres are below the screen.
- **`CoverLayer`.** Cards pass over one another as they move, so a card under another card still counts as shown when the
  thing on top is in this layer. A press is refused when the topmost thing at the click point is not the framed item
  (`BoardView.PadClickAllowed`).
- **Modal overlays.** A menu, a pile viewer, a dialog, the phase picker, Concede and the reader are each a set of items.
  While one is up, nothing else may have the focus. The focus goes back to the card that opened it.
- **Focus by identity surviving a redraw.** `Render` recreates every card. The board notes the key before and keeps it
  after; a card that left hands the focus to the nearest card of its zone. `PadFocus` holds the frame still for up to 0.2 s
  while the item is found again, so it never blinks.
- **Where the focus starts.** The board asks for a start when a decision arrives (`PadPromptShown`): a decision that needs an
  answer takes the focus; anything else leaves a roaming focus alone.
- **One input path.** A and X are the virtual mouse's left and right click at the framed item, so the pad plays through the
  same `CardClicked` and `Prompt.ClickChoice` as the mouse. `ResponseLog` is the same as with the mouse, byte for byte
  (`-padcheck` row 63). Nothing on the board answers a prompt on its own.
- **No drags.** `PadMove` does nothing while A or X is held, and `ControllerSupport.HoldPointerWhileDown` keeps the pointer
  where it was pressed. Without both, a hand card lifting under the pointer could be dragged onto the field.
- **The hint strip.** `ControllerSupport.LegendSpan` places it beside the hand and `ControllerSupport.FitsStrip` drops
  entries from the right when the line does not fit.
- **Add a pad button.** Add the action to `PadAction` and to `Defaults` in `ControllerBindings.cs` (R3 `Reader` is the model):
  an old save that bound that button keeps it, and the new action takes the first free one.

**The deck editor** (`DeckEditor.Pad.cs`, `PadKind.FrameMarker`, JAK-76). It is the board's pattern with a panel stack.
`ResolvePadScreen` asks `DeckEditor.PadScreenNow()`: the editor (`FrameMarker`, id `editor`) or, while Find in packs
is open, `editor.find` (`Frame`, over the panel's root, `FindPad` takes B; the Card Trader's question is part of it; the
pointer is named only for the few frames a buy has just happened, `BuyingLately`). Since C4c the Album names itself
(`IPadSource`, id `album`, `Own`, asked before the editor), and the shop's buy question and pack opening over the editor
resolve by the list rules (`list:Shop`): the editor no longer walls what covers it. Only when something that is not the
editor's own covers its root and nothing else names it is it the pointer (`editor`). A Picker over the editor still
resolves first (`Own`).

- **Zones.** `modal`, `results`, `deck`, `top`, `search`, `panel`, `middle`, all over the editor's root. Only `results` and
  `deck` carry the marker. `top`, `search`, `panel` and `middle` split the clickables `PadFind` finds by where they sit in
  the 1920x1080 layout (left of x 400: the card panel; from x 1400: search and filters; above y 126: the top bar; the rest:
  the middle). `PadFind` is the editor's own, cheaper `ClickTargets` (once a frame, and again after a press:
  `ClickTargets.Version` goes up on `Invalidate`).
- **Keys.** A result is `r:<base code>`; a deck copy `d<0|1|2>:<base code>:<copy>` (section Main, Extra, Side; the copy is
  the ordinal among equal cards). Anything else is `<prefix><x>,<y>` (its place in 8 px steps) or `<prefix>field:<placeholder>`
  for a text field, with the prefix `t:` (top), `s:` (search), `p:` (card panel), `x:` (middle) or `m:` (inside a panel).
  The grids are rebuilt after every change, so the keys are the frame's memory.
- **One focus, two drawings.** The editor's `FocusZone` stays the truth. The frame landing on a card moves it
  (`FocusResult` / `FocusDeck`, not "viewed"); the editor moving it (a removal, a search, Undo) moves the frame, but only
  from a card. The white ring is not drawn while the style drives (`PadHidesRing`).
- **Card actions** call the keyboard's paths, never a click: A is `KeyAdd` in Results and `KeyRemove` in the Deck (then
  `PadLand` puts the frame back), X is `KeySide` / the section move, Y is the favourite, so the ban list, copy limit, owned
  copies and undo history stay behind one door. A click would only arm the card. Elsewhere A and X are the virtual mouse.
- **The panel stack.** `PadModalRoot()` names the top panel in the order B closes them: the unsaved-changes question, the
  name dialog, the name menu, the ban menu, Save's bar, the reading view, the Decks list, Test hand, More. Only the top
  panel's items count (`CanFocus`), and a panel remembers the key of the item that opened it and returns the frame there
  when it closes. A new panel starts on its own start: the unsaved-changes question on Cancel, else the first clickable in
  reading order. Y, LB, RB and View act on nothing under a panel. Pickers (Recipe, the bot test, Seen in duels, the Deck
  menu) are `Own` and need none of this.
- **Typing.** A on a framed text field opens the on-screen keyboard (`PadKeyboard`, C4a: the hook is `PadFocus.Buttons`, so
  every screen's fields get it, the editor's included; section N of the spec). A Picker with a search row opens it on X.
  A physical keyboard types into the overlay; a mouse click on a field still gives the field the keyboard as before.
  `PadFocus.KeepFrameWhileTyping(owner)` still keeps the frame while a mouse-clicked field has the keyboard.
- **The right stick** scrolls the card text through the editor's own wheel code. `PadFocus.StickScrollsOwn(owner)` stops
  `PadFocus` from also scrolling the framed item's list (it did twice before: the double scroll).
- **The Deck menu** is a `Picker` (`PreviewPane = false`, id `editor.deck`). `PickerSpec.StartId` starts its cursor on the
  first enabled row. A picked row runs once the editor is in front again (`PadRunMenuRow`), so a panel it opens takes the
  frame and gives it back there. `SortDeck()` is the toolbar's Sort and the menu's.
- **The hint line** is the editor's own (`PadLegendNow`, made only when the context, strip, buttons or family change). It
  never overwrites a Picker's line. `ControllerSupport.LegendSpan` places it under the deck's column.
- **Allocation.** The editor's pad path makes 0 bytes a frame at rest and while a direction is held, and 0 bytes a step
  inside both grids (`-padcheck` row 96, the exact measure of row 72). Keep it so: no LINQ, no new lists, no string
  building in `PadMove`, `PadUpdate`, `PadLegendNow` or `PadFind`. The editor's own detail redraw on each step (about 69 KB,
  the keyboard arrows pay the same) is not the pad's.
- **Mutants.** `DeckEditor.DebugMutant` (a string, `internal static`) switches one behaviour off. Only `-padcheck
  -padmutant <name>` and `-editormutant <name>` (see "Deck editor check switches") set it. The names are the `Mutant("...")` calls in `DeckEditor.Pad.cs`, plus `keepframe` and
  `stickboth`, which `PadEditorRows` maps to `PadFocus` switches. Run a mutant with `-padrows editor` to skip the rest.

**Stable focus keys.** The focus is remembered per screen by a key. A screen that rebuilds itself (Settings' `Refresh`,
`ShowVersus`, the campaign page after a deck step) destroys the focused object, and `PadFocus` finds the item with the
same key again. Items from `PadZone.Items` carry the key you give them: use something that does not change (a row's name,
`"menu." + choice`). Found items get a key from the object's own name (a name other than "Box"), else its label text,
then a position in 24 px steps (in its scroll content, else the screen), and a text field is known by its placeholder.
A label that changes when the value changes (a select box showing the deck) is a bad key: give the object a name.
When the key is gone, the focus goes to the nearest item to where it was, then the start item.
With no controller the frame is still kept, unseen: finding it again then never scrolls the list (JAK-221), so a redraw stays
where the mouse left it. The first press of a controller shows it, or the item nearest the mouse when its own is scrolled out of view.
`PadFocus.FocusOn(rt)` puts the focus on a thing now, or as soon as it is an item (up to 1 s) and
`PadFocus.FocusKey(owner, key)` on the next time the screen is in front.

**Traps.**

- **Execution order.** `PadFocus` runs at -2000, before the screens and the EventSystem (-1000). It clears the UI's
  selection and stops its navigation events on a frame the pad is used, so A never also presses a selected button. It can
  see only things drawn at least once.
- **A press acts once.** A is a click at the focused item's centre (the virtual mouse is parked there, so hover runs too).
  A screen that reads A itself (`Own`, `List`) or takes it in `PadButton` must not also be clicked.
- **A held button across a screen change is blocked.** The A that chose in a Picker is no press on the screen beneath
  until it is let go (`SelectBlocked`).
- **A held direction stops at edges.** Only a fresh press follows links, wraps or crosses zones.
- **The stick needs a clear direction.** Past half tilt, one axis must be at least 1.5 times the other (`PadFocus.StickDirection`); a near-diagonal push is no direction. The D-pad has no such rule.
- **An unplugged pad lets go.** With the pad gone the frame hides and the mouse pointer shows (not while a button is being bound).
- **A screen's own key focus.** `MainMenu` keeps `_keyFocus` apart from the mouse's hover focus, so a resting pointer cannot move where the frame starts. A screen whose start item follows a hover focus needs the same.
- **Checks never persist settings.** `InitPad` sets `PadSettings.Persist` false on every check run. It does not touch `ControllerBindings.Persist`: a check that rebinds buttons sets it false itself (`-padcheck` does).
- **A check that resizes the window must put it back on every exit path.** A `-padcheck` that stopped on an exception after its 1920x1080 shots once left that size saved, and later checks ran at it.
- **A panel over a panel.** A panel the frame is not in must not keep it: gate every item on the top panel only (`PadInTopPanel`). A panel that closes returns the frame to its opener, so a screen that opens panels keeps the opener's key.
- **A Picker's hint line is the Picker's.** A screen's per-frame hint code must not write `ControllerSupport.Legend` while `Picker.AnyOpen`.
- **A screen's own cache of clickables** must go with `ClickTargets.Version`, or an item that just opened a panel is found again as if nothing changed.
- **A resolver that throws** gives the pointer, with a warning in the log.
- **Checks run the Cursor style.** `InitPad` sets `PadSettings.CheckStyle` to Cursor on every check run, so a check written for the pointer keeps working while the default is Highlight. Only `-padcheck` rows choose a style.

### The week calendar

The week at Gus's (JAK-59; `docs/dev/CALENDAR-SPEC-2026-12-01.md`). Stage 1 is the clock, events, Close up, the Pick and
the Tournament Pack. Stage 2 is the daily and weekly challenges: `day` and `week` entries in `campaign/accomplishments.txt`,
checked and paid by `Accomplishments` under the three rules in `calendar.txt`. `hidden:` entries still load and nothing
offers them. Where the code and the spec differ, the code is right.

- **Engine** (`src/Ygo.Engine/Campaign/`): `CalendarSchedule` parses `campaign/calendar.txt` (never throws; problems go to
  `Problems`). `GameCalendar` runs the clock over `Profile.Calendar` (`CalendarState`): `Count`, `TurnIfDue`, `CloseUp`,
  `CostText`, `StartBlocked`. `CalendarEvents` names the event a result belongs to and says when it is still in progress.
  `GusPick` chooses and prices the Pick. `TournamentShelf` builds Saturday's sets. Over `CalendarSchedule.Empty` nothing
  spends, gates or turns. Stage 2 adds `DuelsToday`, `DuelsThisWeek`, `DailyOffer`, `WeekliesOpen`, `DailyMin`, `WeeklyMin`,
  `WeekCap` and `ChallengesOn` (all three rules set; with none, the challenges are off). `NullCalendar` returns 0, 0, null,
  false, 0, 0, 0.
- **Challenges** (`Accomplishments.cs`). After a counted duel's Scorebook pass: `CountCalendar` adds the day and week buckets
  and sets and reads the `newdeck` and `revenge` flags before it writes them, `CheckChallenges` marks the daily and each open
  weekly met (held), and `Settle` pays held ones once `DuelsToday >= DailyMin` or `DuelsThisWeek >= WeeklyMin`, each for
  `min(prize, WeekCap - paid this week)` under the ledger kinds `accomplish.day` and `accomplish.week`. `OnDayStarted` (the app
  subscribes to `DayStarted`) forfeits held dailies, drops the day's buckets, drops the week's records on a new week and then
  calls `ChooseDaily`. `Offerable` lists the day's entries (`days:` and the open `mode:` checks, sorted by id); the daily is
  `Offerable[Seed(DailySalt) % count]`, saved as `calendardaily`. `ForfeitNote`, `DailyLine` and `StateOf` word what the
  screens show. Only counted duels touch the buckets, sets and last results; weeklies open on the save's first Monday
  (`WeekliesOpen`). `CareerResult.DayDp` and `WeekDp` are in `Dp`.
- **App**: `CampaignState.Calendar.cs` builds the calendar (off when the file is missing or fails `Check`), handles an old
  save's first day and the note. `CalendarChip` and `CampaignScreen` draw the chip, **Close up** and the note in the bottom
  bar. `ShopScreen` draws `TODAY AT GUS'S`. For Stage 2 it also chooses `ModeOpen` (the `mode:` check's open modes, from saved
  state), `BigEvent`, the chip's tooltip line (`DailyTipLine`), Close up's forfeit prompt (`CloseUpForfeit`) and the results'
  notes. `ScorebookScreen.List.cs` draws the TODAY and THIS WEEK groups under the All filter.
- **Where a result hooks in.** Every campaign result branch passes a `DuelContext` and, for an event, an event id to
  `CampaignState.AfterDuel` (or `CountCareer` for the Road and settles at load). In order: **count** (`GameCalendar.Count`
  spends time from the end reason), the **unlocks**, the Scorebook's count, then the **turn last** (`TurnIfDue`, which
  raises `DayStarted` and so writes the new day's Pick), and then the branch **saves**. The spend and the turn are in the
  result's own save, so a reload cannot land between them. A concession, a settle at load, and the watched final, show
  duels and free play pass no context and never move the clock. `TurnLine` carries the results screen's line.
- **Save lines** (written only when set; a default state writes none): `calendar <day> <start weekday> <spent> <duels today>
  <duels week> <first day 0|1>`, `calendarseen <day>`, `calendarevent <day> <duels> <event id>`, `calendarpick <day> <code or
  ->`, `calendarbought <day> <count> <pick|product:id>`. An older build drops them. Stage 2 adds, also only when set (`CareerStats.cs`,
  `GameCalendar.cs`): `calendardaily <day> <id or ->` (today's daily), `calendarpaid <week> <dp>` (calendar DP paid that week),
  `accday <day> <paid 0|1> <id>` and `accweek <week> <paid 0|1> <id>` (a challenge met: held or paid), `careerday <day> <key>
  <value>` and `careerweek <week> <key> <value>` (non-zero buckets; the week keeps `duels` and `wins`), `careerweekset <week>
  <set> <values>` (`windays` and `beaten` comma-separated; `owndecks` `|`-separated with `%`-escapes; `accs`) and `careerlast
  <character id> <W|L|D>` (your last counted one-on-one result against each opponent). A load keeps only the lines for the
  save's current day and week, so a stale one is a forfeited challenge. An older build drops all of them. Nothing is paid back
  for duels played before: a Stage 1 save gets its daily on first load and nothing else.
- **Ledger.** Two new kinds, both sinks: `packs.pick` (the Pick's discounted packs) and `packs.tournament`. No new DP
  source.
- **Ledger (Stage 2).** `accomplish.day` and `accomplish.week` are two more sources, at most 1,500 DP a week and 75 DP a
  counted duel. `--career-test` and the ledger check allow them.
- **Checks.** `-weekday` (app) and `--weekday` (harness) set `GameCalendar.WeekdayOverride`, never saved.

### The parts of the day

Stage D1 of the day at Gus's (`docs/dev/DAYTIME-SPEC-2026-12-02.md`, sections 1.1, 4, 7, 9 and 12). It sits on the week
calendar: a part of the day is read from `Spent`, and nothing about it is saved except one line.

- **Engine** (`src/Ygo.Engine/Campaign/`): `DaytimeSchedule` parses `campaign/daytime.txt` (never throws; a bad known line goes
  to `Problems`, an unknown key or rule to `Notes`; `Check` tests it against `calendar.txt`, the circuits and the roster).
  `GameCalendar` reads it: `SlotsOn` (the calendar runs, the schedule is clean, not the first day), `Slot`, `SlotLabel`,
  `SlotBlocked(eventId)` (the Late gate's text, for new entries only), `FirstLightOpen`, `TakeFirstLight` and
  `FirstLightMissed`. `Daytime` has `FirstLightFor(calendar, eventId, mode)` (the duel kinds First Light covers), `InNow` and
  `IsIn` (hours). `CalendarSchedule.WithOverlays` copies a slot-event's cost and slots onto the event (its `BaseCost` keeps the
  calendar's own). Over `DaytimeSchedule.Empty` every part is off and the calendar is as before. The file also holds
  the `rule:`, `lastcall:` and `overtime:` lines that Stage D2 reads (below).
- **Shop lines.** `ShopVoice` reads `campaign/shop-hours.txt` (`ShopVoice.Load`, then `Voice.Merge`). A pool's `at:` line gates
  it by `Voice.Slot`; `Voice.SpeakerIn` drops a line whose speaker is out of hours. `SlotProblems` is what `--texts-check` reads.
  The hook `slotturn` is Gus's line when the campaign screen first shows a new part.
- **App** (`unity/Assets/Scripts/`): `CampaignState.Calendar.cs` loads the file after the calendar (`ApplyDaytime`: a problem
  keeps the parts off and the calendar on), and `FirstLightToss` takes today's First Light and saves. `DuelController.Toss.cs`
  passes it as `leftChooses` through `FirstLight(...)` at the circuit, guest, ladder and won-match rematch tosses; a
  `CoinToss` call elsewhere must not. `CampaignScreen.cs` draws the chip's part, the map's wash and shade (a crossfade) and
  Gus's line; `ShopScreen.cs` the plate; `BracketScreen.cs` refuses a new Midnight Open before Late through `SlotBlocked`.
  Never gate in `Brackets.EnterAlley`.
- **Save line** (written only for today): `calendarfl <day>`. An older build drops it. A default state writes nothing.
- **Data folder.** Both files are read from the campaign data folder, never from `-mods`, so an app check that needs a broken
  `daytime.txt` loads it in memory (`CampaignState.DebugDaytime`).
- **Checks.** `--daytime-test` and `--arbitrage --only Daytime` (the harness); `-daytimecheck`, `-firstlightcheck` and
  `-lastcallcheck` (the app).

**Stage D2: Last call and Overtime.** Two DP sinks in the Late part (`docs/dev/DAYTIME-SPEC-2026-12-02.md`, sections 1.2, 5, 7.1, 8,
9, 12 and 13). Where the spec and the code differ, the code is right.

- **Engine** (`src/Ygo.Engine/Campaign/`): `LastCall.cs` and `Overtime.cs`. `LastCall.Choose` picks the day's deal (the
  kinds with a `lastcall:` line, weight above 0, today in their days, not yesterday's kind, with a candidate; a weighted
  pick, then a candidate by `Hash.Mix` of `GameCalendar.Seed(LastCall.Salt)` over code-sorted lists, so a reload and the
  shelves' order give the same deal). `EnsureToday` runs it at the day's start, at the start and at load when today has no
  `calendarlast` line. `Shown` is the offer while the slot is `rule: lastcall`'s and `Day >= 1`; `Quote` prices a deal
  from `LastCallShop` (the shelves, today's Pick, the Tournament shelf, a snapshot of the saved decks taken at the day's
  start, and the rules); `BuyBlocked` and `Buy` refuse a stale quote, spend once, add the copies or open the packs and mark
  the buy; `CloseUpLine` is Close up's clause. `Overtime.Price`, `Blocked`, `Buy` and `CloseUpLine` do the same for
  Overtime. `Daytime.ReachedBand` finds the band of the price. `DaytimeSchedule` holds `LastCallKinds`, `OvertimePrices`,
  `LastCallPacks`, `BinderMin` and `BinderMax`; `LastCallMaxOff` is each kind's highest percent off, which the parser and
  the price code both hold to. `GameCalendar.DayTime` is `day-time` plus 1 on a day Overtime was bought; `SlotLabel` adds
  `· overtime`.
- **Shop lines.** The hooks `lastcall:<kind>` (falling back to `lastcall`) and `overtime` in `campaign/shop-hours.txt`
  (`ShopVoice.LastCallHookPrefix`, `ShopVoice.OvertimeHook`).
- **App** (`unity/Assets/Scripts/`): `CampaignState.Calendar.cs` is the only caller of `LastCall.Buy`, `Overtime.Buy` and the
  two `CloseUpLine` clauses (`--daytime-test` step 15 scans for it); it builds the `LastCallShop`, calls `EnsureToday`
  and saves after a buy. `ShopScreen.cs` draws the row as the first row of `TODAY AT GUS'S` (the teaser `Gus does a last
  call before closing.` before Late), asks once, buys and shows what the engine already opened (`Showing.LastCall`).
  `CampaignScreen.cs` draws the Overtime button on the day strip (the chip moves left while it shows), its two-click ask
  and the note's `Late: Gus's last call is on`. No other file writes `OvertimeDay`, `State.LastCall` or an offer's
  `Bought`, or calls `LastCall.Choose` or `LastCall.EnsureToday`.
- **Save lines** (today's only; an older build drops them): `calendarlast <day> <kind> <price> <bought 0|1> <payload>`
  (`-` for a deal-less day and for an empty payload), `calendarlastwas <day> <kind>` (yesterday's kind, kept by the turn so a
  deal chosen at load still avoids it) and `calendarot <day>`. The payload by kind: `one-short` a card code, `box-end` a set
  code, `bag` three comma-joined set codes, `binder` `<year> <code>:<rarity>,...`, `last-tp` a set code. A kind a newer build
  knows is kept and written back and never shown. The buy mark is the existing `calendarbought <day> <n> lastcall`, which
  older builds read and write back: a deal chosen again after its `calendarlast` line was lost stays bought. Hostile lines
  (negative or huge days, a price past `LastCallOffer.MaxPrice`, garbage payloads) load without a throw, sell nothing and
  owe nothing. A default state writes nothing.
- **Ledger.** Four new kinds, all sinks: `calendar.overtime` (Overtime), `lastcall.card` (One short), `lastcall.binder` (Binder
  page) and `packs.lastcall` (Box end, Unmarked bag and the Last Tournament Pack). Every copy's `Paid` is its share of the
  price (`Pricing.Shares`), packs open at their share (`Profile.OpenPack`), and a 4th identical Raw copy's refund is the
  existing `packs.refund`, at most half the price.

**Stage D3: the Weekend Cup.** A weekly cup over Saturday and Sunday (`docs/dev/DAYTIME-SPEC-2026-12-02.md`, sections 1.3, 6, 7.3, 9
and 12, and `docs/dev/WEEKEND-CUP-UI-2026-12-02.md` for the screens). Where the spec and the code differ, the code is right.

- **Engine** (`src/Ygo.Engine/Campaign/`), three files:
  - `WeekendSchedule.cs` owns the data: `WeekendSchedule.Parse` and `Load` read `campaign/weekend.txt` and never throw (a
    problem leaves its block out of `Blocks`, a reserved value is the problem "not built yet: ...", an unknown key is a
    note); `WeekendBlock` and `WeekendDivision` hold a block's rules and a room's entry, `Pay` and `Packs`; `Check` tests
    the file against the circuits, the Library and the Tournament shelf; `CalendarEvents()` makes the block's two
    calendar events.
  - `WeekendCup.cs` owns the rules and the save: `WeekendState` (every `weekend*` line: `Write`, `ReadLine`,
    `AfterLoad`), `WeekendEntry`, `WeekendResult`, `WeekendNews`, `IWeekendEvent`, `WeekendSlot` and `WeekendCup`. The cup
    opens (`IsOpen`, `OpenDivisions`, `TakeOpenEvent`), draws the room (`Room`: two beaten decks from the stronger half
    of the room's own pool, then every beaten deck of its sources, then "new faces" only when short; seeded by
    `RoomSeed`, so the Enter tab's preview is the entry's draw), takes the entry (`EnterBlocked`, `Enter`), records
    your duel (`YourNext`, `StartYours`, `RecordYours`: a draw replays, a concession or a duel left is a loss that is not
    "played"), pays as you go (`PayTo` pays only the difference from `PaidDp` and `PaidPacks`; `AfterRounds` at round 3,
    `FinishCut` at the end), settles what a day can no longer hold (`Settle` through `OnDayStarted` and `SettleStale`),
    locks the deck (`DeckLocked`), opens owed packs (`Collect`) and writes Close up's clause (`CloseUpLine`).
  - `Swiss.cs` is the rounds by record (the class is never named to the player; the Regional Season will share it):
    `Pair` (round 1 a seeded shuffle; later rounds by wins, the fewest floats, backtracking until no one meets a player
    twice; it throws only when none exists, and the tests show 8 seats and 3 rounds, and 16 and 4, always pair), `Decide`,
    `CoinRound` (the CPU tables, by `Brackets.Odds`), `Standings` (wins, then opponents' win share with a floor of one
    third, then their opponents', then the head-to-head of exactly two tied, then a seeded coin), `Cut`, and the save's
    `Write`, `ReadLine` and `Repair`. Sunday's top four is a `Bracket` of 4 of its own (`WeekendCup.CutKind`, never the
    save's running `Profile.Bracket`).
- **App** (`unity/Assets/Scripts/`): `CampaignState.Weekend.cs` is the only caller of `WeekendCup.Enter`, `Collect` and
  the slot's settles (`--weekend-test` step 17 scans for it). It loads `weekend.txt` after the calendar (`ApplyWeekend`:
  a problem turns off only the cup and the calendar stays), settles at every turn (`CupDayStarted`, inside `DayStarted`,
  before the turn's save) and at load (`CupAfterLoad`), builds the note's `Weekend Cup:` lines and answers what the
  screens read (`CupShownToday`, `CupEnterBlocked`, `EnterCup`, `CollectCupPacks`, `CupBoard`, `CupCloseUpClause`).
  `WeekendScreen.cs` is the screen (three tabs, `Strip` for the day strip's button): it reads the cup and never spends,
  pays or records. `DuelController.Weekend.cs` starts your duel and calls `RecordYours` (the only caller besides
  `LiveDuels`), with `CareerMode.Weekend`, the calendar event id read first and `BigEvent` set from a title.
  `CampaignScreen.cs` draws the strip's button and the cup's note lines. `DeckEditor.CupLocked` locks the deck, and
  `ShopScreen.OpenCounterPacks` shows Collect's packs.
- **Save lines.** `Profile.Save` calls `Weekend.Write` after the calendar's; `Profile.Load` routes every key that starts
  with `weekend` to `WeekendState.ReadLine`. A default state writes nothing. An older build drops them all, and a
  `liveduel weekend` line settles to nothing there.

  | Line | Meaning |
  |---|---|
  | `weekend <block> <week> <day> <division> <seed> <deck>` | The entry (the deck name last, it may hold spaces). Written while the entry is this week's or unfinished |
  | `weekendprize <set code>` | The prize set stamped at entry |
  | `weekendseat <i> <character or you> <deck> <elo>` | One of the room's seats (8 or 16 lines) |
  | `weekendtable <round> <table> <a> <b> <winner or -1> <played 0\|1>` | One paired table of the rounds |
  | `weekendcut <match> <winner slot or -1> <games a> <games b> <last loser>` | A top-four match (read once, when the cut is rebuilt) |
  | `weekendpaid <dp> <packs>` | The DP and packs pay-as-you-go has given |
  | `weekendlive <match> <attempt>` | Your match being dueled, and the starts at it (a replay count) |
  | `weekendowed <seed> <set code>` | A prize pack held at the counter, until collected |
  | `weekendboard <week> <division> <placement> <champion>` | Gus's board, one line a week you entered |
  | `liveduel weekend <match> -1 0 0 - [main hash]` | A cup duel live (`LiveDuels`): the match is a round 0 to 3, or 10 plus a cut match |

  `WeekendState.AfterLoad` rebuilds the entry (8 or 16 seats, exactly one you) and repairs the tables
  (`Swiss.Repair`); an entry that can't be rebuilt is dropped. Hostile lines load without a throw.
- **Ledger.** Two kinds: `weekend.entry` (the fee, a sink) and `weekend` (the placement pay, a source outside the calendar's
  weekly cap, always below the entry). Prize packs open at price 0 (`Profile.OpenPack` at price 0), so
  their copies sell for nothing, and cup duels' level-ups pay tokens and no DP.
- **The Season seam.** One weekend event runs a week. `IWeekendEvent` is what an event gives the calendar: `Block`,
  `ClaimsWeek`, `InProgress` and `OnDayStarted`. `WeekendSlot` holds the events in priority order, and `WeekendSlot.For`
  returns the **first registered** one that claims the week. Each block makes two calendar events,
  `weekend:<id>.rounds` and `weekend:<id>.cut` (`WeekendSchedule.CalendarEvents`; `HoldsFromEntry`, `Resumes` false),
  and `CalendarEvents.InProgress` answers for the kind `weekend` by asking the slot. To add a second weekend event (a
  Regional Season, say):
  1. Add a second `weekend:` block to `campaign/weekend.txt`. The values kept for a Season (`byes`, `points`, `drop: yes`,
     `when: any` and the others) are refused as "not built yet" until the parser learns them.
  2. Write one `IWeekendEvent` for it: `ClaimsWeek` says which weeks are its own, and `InProgress` and `OnDayStarted` hold
     and settle its phases.
  3. Register it in the `WeekendSlot` **before** the cup. `CampaignState.ApplyWeekend` builds a `WeekendCup` for every
     good block and puts them in the slot, so it must build the new event for its own block instead. The cup claims
     every week, so an event registered after it never wins one.
  4. No calendar code: the block's two events and their hold come from the data and the slot. `--weekend-test` step 15
     (`seam`) is a fixture of exactly this.
- **Checks.** `--weekend-test` and `--arbitrage --only Weekend` (the harness); `-weekendcheck` (the app).

## The CPU duelists

**The bots.**

- `RandomDuelist` picks any legal answer. It stress-tests the engine and is the fallback when a smarter answer is
  rejected.
- `SmartDuelist` is a heuristic player for any deck: draws and searches first, removal when it helps, summons and Extra
  Deck plays that improve the board, attacks it can win, hand traps and traps saved for the opponent's plays. It reads
  card roles from card text (`CardTraits`, with per-card overrides) and only uses information a real player would see.

**Characters.** A character's `.profile` sets five 0-1 knobs that shift the smart bot's thresholds
([MODDING.md](MODDING.md#characters) has the table). `skill` sets how well they play: at 0.5 or more they use their
deck's playbook (0.7 with `YGO_RULES_SENSE=0`), at 0.9 or more they also plan ahead (`Personality.KnowsDeck`,
`Personality.PlansAhead`). The game never seats a profile's own skill: every CPU seat goes through
`Personality.AtFullStrength()` (a copy at `Personality.FullSkill`, 1.0), so `skill` matters only to the harness's
`--profile-skill` studies and to bots the harness builds itself. Every shipped profile says `skill: 1.0` (JAK-186).

**Planning ahead.** `TurnPlanner` gives the bot one-step lookahead in Main Phase 1 and the Battle Phase. For each
option, it replays the duel in a scratch copy (same recipe plus every answer so far, from the `ResponseLog`), takes
that option, lets the generic bot finish the turn, and scores the board. It overrides the usual play only when another
option is clearly better, which finds combo lines for any deck without hand-written rules. It takes about 0.1 s per
decision.

Risk comes from public information only:

- **Interruptions:** each line is also played with its first interruptible step (monster effect, search, summon from
  the Deck) negated, and the results are blended by how likely an interruption is: more cards in the opponent's hand
  means more risk, and much more once they've shown a hand trap or negation this duel.
- **Battle traps:** each attack is charged for the chance a set card stops it and destroys the attacker.
- **Public responses:** in rollouts the opponent answers with the cards everyone can see (face-up on the field, in the
  Graveyard, banished), played by the generic bot. Their hand and set cards stay hidden and are covered by the two
  estimates above, so the planner never peeks. (Draw effects inside a rollout draw the real next cards: a slight peek.)

The planner also plans one-card selections in its own Main Phase 1 (which card to search, summon, discard or target),
overriding the usual pick when that line scores 150 points better. Planning multi-card choices (materials one at a
time, level sums, tributes) measured even, so it's off by default (`PlanMultiSelections`). A beam search over
sequences of up to four Main Phase actions (`TurnPlanner.ComboSearch`) is off by default too: it measured even with the
one-step planner at twice the thinking time. Its budget is counted in rollout steps (`SearchBudgetSteps`) and, for long
duels, in answers replayed (`SearchBudgetReplayed`, counted whichever way the lines are played), never in time, so the same
recipe and seed give the same choices on any machine; a 60-second guard (`SearchGuardMs`) is only a safety net, and a search
it stops is counted and warned about. Each was measured over 1,000 or so games when it was added; the harness
bots below turn each one on or off for comparison.

**Playbooks** (`src/Ygo.Engine/AI/Playbooks/`: `Playbooks.Lookup` maps 50 deck names to 46 playbook classes) add deck
knowledge on top: priority rules, which cards to pick for materials and searches, and vetoes. A playbook is kept only if
it beats the generic bot in head-to-head runs; one for PePe made that deck worse and one for Floowandereeze came out
even, so they were left out. Frog FTK has one (`FrogFtkPlaybook`), which the Back Alley headliner Mass Driver Moss
plays through.
`Playbooks.SecondDecks` lists the decks that would rather go second, and why; the coin toss and the CPU's choice read
it. Set `YGO_DEBUG_PLAYBOOK=1` to log what a playbook could do when no rule fired.

**Rules sense.** On every path to a decision (the normal choice, the planner, a playbook, a beginner's sloppy pick, a
chain), the CPU vetoes plays no competent duelist makes (`SmartDuelist.Sense.cs`; `YGO_RULES_SENSE=0` turns it off):
summoning a card that burns it out first, paying LP or Deck it can't spare, negating its own card or summon, and
spending a support effect with nothing of its own to support. Facing a taxing negator (`SmartDuelist.Taxers.cs`: Light
and Darkness Dragon, Apollousa), it counts the negates left and never pays a second card or real LP into a certain
negate, unless it's the last one or wearing it down puts it under an attacker that turn (`YGO_TAX_SENSE=0` turns this
off).

Smaller generic rules found while rating decks: it makes Extra Deck monsters worth having for their effects, not
their ATK (except Links, where that hurt); it summons "?"-ATK Xyz in Attack Position; and it stops chaining the same
effect after three times in a turn, so a free effect that keeps getting negated can't freeze the duel.

**Deck ratings.** `campaign/deck-ratings.txt` is the strength ranking the campaign's bands come from: the saved output
of `--rate-decks`, which plays every deck against random opponents with the same balanced bot on both sides and computes
an Elo rating. That measures each deck as the bot plays it, so combo decks that need precise lines rate lower than they
did in their day; playbooks close that gap. `--skilled` plays both sides at skill 1.0 with the planner (how the late
campaign plays, about 80 seconds a round).

**The owner's rule:** CPUs always play their decks at full strength. Difficulty is tuned by which deck a CPU plays,
never by weakening a CPU; ban lists bind only your side. One function enforces it, `Personality.AtFullStrength()`, at
every seat the app and the engine make (circuits, Tag Cups and partners, guests, the Library, the alley, the Weekend Cup,
the Road, the Capsule, the Ladder, Free Duel). `--full-strength-test` checks the seats and a source guard that no
`SmartDuelist` is built from a personality that didn't come through it. To make a match easier, swap its deck in
`campaign/circuits.txt` and add a `was:` line so a save that won the old pairing keeps its recipe.

## The harness

The harness plays CPU-vs-CPU duels without Unity, and holds the exports, tests and studies.

```bash
harness
```

With no options it plays one duel between `decks/classic.ydk` and `decks/modern.ydk` with a full play-by-play. More
than one game (`--games N`) runs quietly and prints totals. Pass two `.ydk` paths to pick the decks.

**Bots** for `--p0` and `--p1`:

| Bot | What it is |
|---|---|
| `random` | Any legal answer |
| `smart` | The generic heuristic bot (balanced personality); the default |
| `playbook` | `smart` plus the deck's playbook |
| `expert` | `smart` plus the playbook and the turn planner |
| `expert-noopp` | `expert` without public opponent responses in rollouts |
| `expert-nopick` | `expert` without one-card selection planning |
| `expert-multi` | `expert` with multi-card selection planning |
| `expert-combo` | `expert` with the combo search |
| a character id | That character, e.g. `vera` (their personality, playbook and planner by skill) |

**Flags.** Every flag the guides mention; `src/Ygo.Harness/Program.cs` has the rest, each with a comment.

| Flag | What it does |
|---|---|
| `--seed N` | Seed of the first duel (later duels add one) |
| `--games N` | Number of duels; more than one prints totals instead of a play-by-play |
| `--p0 BOT`, `--p1 BOT` | The bot in each seat (table above) |
| `--phases` | Prints phase changes in the play-by-play |
| `<deck0.ydk> <deck1.ydk>` | The two decks |
| `--matrix` | Every bot pairing in both seats, with win rates: checks that a bot change is an improvement |
| `--decks` | Every deck at the top of `decks/` against every other (balanced bots, seats alternate) |
| `--styles` | Every character against the balanced bot: win rate, attacks per turn, sets, disruption, Extra Deck summons, game length |
| `--goldfish` | The first deck going first against a dummy that only sets monsters, generic bot against `expert` |
| `--ui-test` | The human seat played with random clicks through the same choice lists the game shows; reports every prompt type and rejected answers. `--responses auto\|on\|off` picks the Chain prompt mode |
| `--deckbuilding-test` | The deck editor's engine pieces: search, ban lists (including `Banlist.NewestTcg`, free play's default list), validation, odds, codes, the tester; `DeckLibrary.Rename` (built-in refused, a clash ignoring case refused, a case-only change allowed, `#campaign` kept), `Clash` and `MaxNameLength` (64, a limit on typed names; `SafeName` itself doesn't cut); historic decks legal under their lists; the `#pins` note in deck files (`KeepCopiesTest.DeckFiles`: round trip through `.ydk`, `DeckLibrary.Rename`, Save as and copy) |
| `--card-search-test [--write-baseline]` | The editor's card search (202 steps): the old-query baseline (`src/Ygo.Harness/fixtures/card-search-baseline.txt`, compared as sets of cards, so a ranking change can't fail it), exact words first (`Find(..., exactWords: true)`, `LastPhrase`), keywords and other terms between the words. `--write-baseline` rewrites the baseline from the current search: do it before changing `CardSearch.cs`, not after |
| `--campaign-test` | The shop, pack odds (`PackOdds.ForCard`: exact per-pack odds of one card by rarity, checked against sampled `Packs.Open`; `PackFinder.WithCard`: the packs that hold a card, on sale, then locked, then up to 3 later ones), circuit payouts and unlocks, the copy rules (`KeepCopiesTest.Ledger`: a 4th identical Raw copy sells on arrival under `refund.pack`, capped at half the price, and no owned copy moves; a copy that differs in one part of its version is kept for 0 DP; slabs and desk copies don't count toward a version's three; `SellDesk.SellSpares` pays the sum and keeps what the rule keeps; an old save loads with every copy, id and Paid unchanged), collection rules, saving, the story's triggers and speakers. Every circuit and Tag Cup seat plays a deck on its character's `decks:` line, a hidden Tag Cup's seats apart (JAK-208). `ClimbTest.cs` adds the climb's steps: rematch pay (circuit, Tag Cup, guest, loaner, level-ups as tokens, a loss in a won match), `finalline:` and `was:` parsing, the old-save migration and former recipes (also on real saves), deck stars, no "skill" in a style summary, `OwnsAll`. With `YGO_SAVE_COPY=<a copy of a save's profile.txt>` it also loads that save and checks the same (never point it at the original). `LedgerCheck` lists `album.cover` as a sink that is never earned, and checks the keepsake paths (Sell desk, Sell spares, Grading Desk, Orvel, bond trade, the arrival rule) and the premium covers across saves; its `AcrossSaves` and `SourceGuard` results were once dropped, and are now added to the failure count; "recipe order: 1..7" (JAK-72, `RecipeStampsTest.cs`): the Recipe Book's unlock stamps (`recipeat` / `recipeseq` lines: set by a circuit win and a Tag Cup win, numbered for an old save at load, none written for a new save, kept through New Game+), the Newest, Strongest and Circuit groups, and `deckused` and `RecipeBook.DeckOrder` |
| `--seat-decks-test [--break <kind,...>]` | Every seat the campaign data writes plays a deck on its character's `decks:` line (JAK-208), in 17 checks, about a second: circuits, Tag Cups, the Champion's Circuit's No Limits pilots, Library cups and Locals, the Every Era final, guests and partners, the Ladder, the alley's seats, headliners, builds and brackets, the Road, the Weekend Cup's possible entrants. It also counts the seats against the file's lines, since the parsers skip an unknown character. Every mismatch is printed. Allowed by design: a Ladder visitor on their No Limits build's `base:`, an alley seat on its owner's house deck (`decks/alley`; a new one needs its owner in `HouseOwners`), the seats of a hidden Tag Cup (a `hidden:` line; they are printed as "by design"), and the decks of `ngplus:` (one count) and `was:` lines. `wall-advice.txt` holds advice, not seats, and isn't read. `--break library` puts the kind's first seat on a wrong deck, and only that check must FAIL. A failure is usually fixed by adding the deck to the character's `decks:` line, at the end (the first deck is their default). Not part of `--campaign-test` |
| `--full-strength-test` | Every CPU seat the campaign data can seat (circuit and Tag Cup characters, guests, Library cups, alley tables and brackets, the Weekend Cup, tag partners) plays at skill 1.0 with its playbook and planner; `AtFullStrength()` leaves the roster's profile untouched; `--profile-skill` really seats a profile's own skill; and the source guard over `unity/Assets/Scripts` and `src/Ygo.Engine` (no `SmartDuelist` from a personality that didn't come through `AtFullStrength()`). Also part of `--campaign-test` (JAK-186) |
| `--profile-skill` | With any study (`--circuit-study`, `--wall-study`, `--alley-study`, `--campaign-sim`...): CPU seats play the profiles' and the alley tables' own `skill` instead of full strength, as the game did before JAK-186. The game never does this. Since every shipped profile says 1.0, it changes a study only for a mod's profile or a table's old `Alley.Events` skill |
| `--import-test` | The card picture importer (Import Cards) on stand-in files in a temp folder: names, zips, existing pictures with both answers, size limits, unsafe names, cancel, the card back. Uses no card pictures |
| `--copies-test` | Each card keeps its copy's look through a duel; old replays still deal the same. `KeepCopiesTest.Pins` adds deck pins: `Collection.Assign` plays a picked copy, falls back when it is at the desk, sold or doesn't fit the slot's text, and `Added.NewVersion` marks the first kept copy of a version |
| `--album-test [save]` | The Album's engine (`Campaign/Album.cs`, JAK-39). Parity: every shop set's checklist `Owned` equals `CardUnlocks.Progress` (and `Complete` matches `SetsDone`); one-region numbering (`NumberIn`, a set's numbers come from one region; LDS3 has one data duplicate); Every rarity counts only copies printed in that set (a copy with no printing never counts); sealing by year and by level; theme checklists, with a sealed pocket for a missing card with no printing on sale (`OnSale`, `HiddenThemeCount`); ghosts carry no text; every sort and filter; Every copy equals `Collection.Total`; `Themes` groups; the `Related` cache; the `album` save line round-trips and an old save loads; timing: `Build` on 20,000 copies against a 300 ms budget. A save file after the flag is read, never written, and checked for parity too. JAK-40 (AlbumFront): the `front`/`shelf`/`plate` lines (none written when nothing is placed; round-trip; bad lines skipped); pruning and its notes (sold, staked, cracked, at the desk, a card missing from the data, orphan plates); Odile's picks (one per card, display only); stands drawn and the case; place, move, hero, swap and take off; plates; the protections in Ante, Sell spares and the bond trade JAK-41 and JAK-42 (section 13): `covers.txt` parses with no problems (every look word known, one default, prices on premium covers only); `Owns`, `Listed`, `CoverBlocked`, `BuyCover` and `WearCover`; the 15 stamps recorded once, back-dated on an old save, never re-tested; `spread-1` and `spreads-6` unearned; unknown stamp ids kept and never waiting; Gus's ten computed and printed; his card (a plain Normal Monster, never limited, first printed in LOB at Ultra Rare); the keepsake given once per save, also on an old save that was already done; the `albumstamp`, `albumcover`, `albumwear` lines and the 15th copy field round-trip, an old save re-saves byte-identical; the story events and the 2-scene limit. JAK-44 (section 14): `spreads.txt` parses with no problems (10 spreads, 8 to 12 slots, a note and a done line each, every curator a character, only First Pages, Office Hours and the Road not counting, only Office Hours hidden, only the Lecture paying and its cover an earned one unlocked by its stamp, ASCII only); bad files report their faults; every slot has a way to get it by the time its spread opens (a pack on sale then, a gift still to earn, or the Card Trader; no slot whose only pack is rarer than 1 in 100; worked out in the test from the shop's packs, apart from `AlbumSpreads`); no `card:` slot before its card is in the shop; every `card:` code a base code (no alternate-art codes, which could never fill); matching on a hand-built collection (different cards per spread, the best copy, one copy in several spreads, set with rarity as one printing, copies with no printing, every rule's words); 12 slots over 20,000 copies in about 2.5 ms (the check fails over 5 ms; the median is printed); the spoiler rules; opening once and staying open (New Game+ too); finishing once and staying finished; First Pages on the first visit; the spread stamps, `spread-1`, `spreads-6` and Library Buckram; the first-spread scene once per save; no DP and no ledger line. JAK-43 (section 15, `SearchTags` and `ViewMemory`): on a hand-built collection every `#` tag's pockets equal its chip's or filter's exactly (by card with two sorts, and by copy, faces included), and a tag with no chip equals the copies its rule names worked out apart from `AlbumSearch`; tags AND, rarity tags OR, card-type tags OR, `-` on tags and words, copy tags on one copy with a passing copy as the face; names with tag words still found by name; the parse of every tag, unknown tags, `#missing` with and without a code, the Reading and Hint lines; real names from the card data with `#` and `-` in them ("#2" is never a tag, "-Assault-" is never a "leave out"); each tag keeps its typed words; a tag search over 20,000 copies in under 60 ms (the median of 5 runs, by copy and by card); the `albumview` line (defaults are v1's and write nothing, a view round-trips, unknown keys are ignored and dropped, bad values fall back, a save with no line re-saves byte-identical); on a real save, `#slab` against the Slabs chip |
| `--album-stamps <save or folder>` | Prints each save's 15 stamp steps against its real counts (cards, sets, master sets, slabs, Gem Mint slabs, Gus's ten) and what a first check would record. Read only: it never writes a save. Use it on a copy of a real save to see which stamps an old save gets on its first Album open |
| `--road-test [--break <rules>]` | The Borrowed Road's engine (`Road*.cs`, `Souvenirs.cs`) with no Unity and no duel: parse with no problems, determinism through a save and load, fares, the spare seat, strikes, boons, Kit, RR7 and RR10, route codes, the keepsake grant, an old save loading, New Game+, a live road duel settling. Each line fails when its rule is broken: `--break` feeds one rule a wrong state (the names are `RoadTest.Breaks`) and that line must then FAIL. `--campaign-test` runs it too |
| `--road-check [--seeds N] [--threads T]` | The route generator over N runs per rank (default 10,000), no duels: every constraint, the same route from `Describe`, `FromText` and a second `Generate`, the oatmeal metrics, every rental reachable, and the predicted clear rate beside the prototype's. Exit 1 on a failure. It prints its own run time |
| `--champions-test [--break <step,...>]` | The Champion's Circuit's engine (JAK-31: `Circuits.IsChampionLap`, `Opponent`, `MigrateChampion`, the prize keys, `RecipeBook` kept keys, `TagPartners`) with no Unity and no duel, in ten steps: the data (every `ngplus:` seat, deck files, ratings, the four `nolimits` rows, `ngfinalline:` and `ngline:` lengths, `ClearScenes` against `story.txt`), the lap and its opponents, the pay of a first lap and a champion lap, the early farm, guests, the Recipe Book across New Game+, the save migration, the advice keys, the No Limits gate, tag partners. Each line fails when its rule is broken: `--break` feeds one step the broken rule's expectation (the names are `ChampionsTest.Breaks`, e.g. `--break pay,gate`) and that line must then FAIL. `--campaign-test` runs it too |
| `--career-probe [--games N] [--seed S] [--out file] [--dump folder]` | The core's message order behind Gus's Scorebook observer (JAK-57), from seeded CPU duels (default 12: 8 one-on-one, 4 tag) and two scripted ones; one verdict line a question. Writes `build/career/probe-report.md` (or `--out`); `--dump` also writes each duel's message stream. Read only: no engine file and no save changes. Example: `harness --career-probe --games 4 --seed 7` |
| `--career-test [--break <step,...>]` | The Scorebook's engine (JAK-57: `Accomplishments`, `CareerStats`, `DuelStats`, `campaign/accomplishments.txt`) with no Unity, in 17 steps and 104 checks: the shipped data (no parser problems), each in-duel accomplishment's edges, the observer on scripted messages and on six seeded CPU duels against an independent recount, repeat pay, first-times and tiers paying once, the duel modes, the streak, Many Hands, the save, the one-time back-fill, the day/week/hidden grammar (step 12, `dormant`: the day and week entries now load and are offered, a hidden entry lists only once earned), the source guard (DP moves only through `Earn` with an accomplish ledger kind), titles and posters, and the hook outside the record methods. Each line fails when its rule is broken: `--break` feeds one step the broken rule's expectation and that line must then FAIL. The step names are `CareerTest.Breaks`: `data`, `edges`, `observer`, `seeded`, `repeat`, `once`, `modes`, `streak`, `hands`, `save`, `backfill`, `dormant`, `guard`, `cosmetics`, `hook`. Example: `harness --career-test --break repeat,streak`. `--campaign-test` runs it too |
| `--secrets-test [--break <step,...>]` | The duel secrets (JAK-60: the hidden entries of `campaign/accomplishments.txt`, `Secrets.cs`, the hint pools, keepsakes, secret card backs and tints, the gift recipe, the screen events, the hidden guest and the hidden Tag Cup) with no Unity, on built duels and scratch saves, in 23 steps and 429 checks: 1 `data` (the shipped entries, titles, posters, hint pools and the footers' heard-line numbers), 2 `grammar` (one bad line, one problem; a cup's bad `hidden:` line, or its secret gone from the data, keeps it hidden on every save), 3 `edges` (each secret found and its near miss not, the finisher's side, which endings count), 4 `once` (a second meeting gives nothing), 5 `losses` (the loss run through every record method), 6 `keepsake`, 7 `save` (no new save line, nothing granted on load), 8 `listing` (nothing unfound is listed), 9 `triggers` (the scenes and the hint gates), 10 `guard` (a source scan: no DP write in `Secrets.cs`), 11 `counters` (the three career totals), 12 `decks` (the deck run and which starter a save began with), 13 `looks` (secret card backs and the mat tint), 14 `gift` (the gift recipe and its pack prices), 15 `events` (each screen event finds its secret once; the lesson counts), 16 `week` (`on:` through a real calendar, and the reports opened today), 17 `bryony` (the hidden guest: when she is listed, her days, her pay), 18 `names` (JAK-230: a character or card that doesn't exist, checks that can't hold together), 19 `bigweek` (the days won in one week, through a real calendar, and `Career.WonDays`), 20 `tpack` (the pack bought today: each thing it needs taken away in turn, its save line, a real Weekend Cup, Last Call's packs), 21 `oldtimers` (a secret that waits on four others: found by the duel that finds the fourth, never on load), 22 `tagcup` (the hidden cup: listed, open, its day, its poster, New Game+), 23 `leaks` (the campaign with the cup and without it, found and unfound: the same recipes, prices, partners, champion decks, meetings and story events). `--break` feeds a step the broken rule's expectation, or for the last five data or a save that breaks the rule (the names are `SecretsTest.Breaks`: `data`, `grammar`, `edges`, `once`, `losses`, `keepsake`, `save`, `listing`, `triggers`, `guard`, `counters`, `decks`, `looks`, `gift`, `events`, `week`, `bryony`, `names`, `bigweek`, `tpack`, `oldtimers`, `tagcup`, `leaks`) and the run must fail on that step. Also a section of `--campaign-test` |
| `--calendar-test [--break <step,...>] [--weekday <mon..sun>] [--tournament]` | The week at Gus's, Stages 1 and 2 (JAK-59: `GameCalendar`, `CalendarSchedule`, `CalendarEvents`, `GusPick`, `TournamentShelf`, `campaign/calendar.txt`) with no Unity, in 16 steps plus a review round's four, then Stage 2's five (steps 17-21): the shipped data, the grammar, what counts, the time budget, events, overflow and cost texts, the hold, the weekday gate, Gus's Pick, its quote, opening at the price paid, the Tournament Pack, the save, the note's day count, the wiring (a source scan of the Unity result branches) and guest tag duels; then step 17 `daily` (chosen and saved at the day's start, the same on 50 reloads, a mode opening mid-day changes nothing until tomorrow), 18 `minimums` (a daily met in duel 1 pays at duel 2 even with a reload between, is forfeited at Close up after 1 duel, weeklies pay at the 20th counted duel with an event's free duels counted, none in a partial first week), 19 `cap` (weeks of 28, 21, 14, 7 and about 42 counted duels pay 1,500, 1,500, 600, 0 and 1,500, and never more than 75 DP a counted duel), 20 `buckets` (each key and set over a scripted week; tag duels add only `duels`, `wins`, `windays` and `beaten`) and 21 `results` (`CareerResult.Dp` includes `DayDp` and `WeekDp`). Each line fails when its rule is broken: `--break` feeds a step the broken rule's expectation (the names are `CalendarTest.Breaks`; Stage 2's five are `daily`, `minimums`, `cap`, `buckets` and `results`; `nocup` breaks step 2's line on an event whose Tag Cup isn't in `circuits.txt`: that event is dropped with a note and the calendar stays on) and the run must fail on that step. `--weekday` sets the weekday for step 8's gate (never saved). `--tournament` also prints every kept tournament set and the set each shop year gets. Also a section of `--campaign-test` |
| `--daytime-test [--break <step>,...] [--slot <id>]` | The parts of the day, Stages D1 and D2 (`DaytimeSchedule`, `GameCalendar`'s slots and First Light, `Daytime`, `LastCall`, `Overtime`, `campaign/daytime.txt`, `campaign/shop-hours.txt`) with no Unity, in 16 steps and 80 checks. Steps 1-10 are D1's: 1 `data` (both shipped files parse with no problems or notes: 4 parts, the nine `hours:` lines, the Open's slot-event), 2 `grammar` (a fixture for each rule, one problem each; an unknown key is a note), 3 `slots` (the part at each time spent, off on the first day and with no schedule, "Late · running long"), 4 `overlay` (the Open costs 1 and starts at Late over `calendar.txt`'s 3; a broken file leaves the calendar running), 5 `gate` (the Late gate's text at each time spent, null for every other event), 6 `open` (entered at Late, resumed the next day at 1, an old save's Open), 7 `firstlight` (once a day, not given back by a concession or a quit, `FirstLightFor` per mode), 8 `hours` (who is in per part and weekday, `at:` pools, a speaker out of hours), 9 `save` (`calendarfl` round-trips, a default state writes nothing, an older build's save loads) and 10 `wiring` (a source scan of the Unity files: `TakeFirstLight(` and `SlotBlocked(` only where allowed, no slot read in the price code, every `CoinToss(` call on its list). Steps 11-16 are D2's, on the real card data and shelves (loaded on first use): 11 `lastcall` (the choice: fixed for the day over 50 reloads and a reordered shelf, never yesterday's kind, never the Pick's set, Last TP only on Saturdays with the counter, One short's candidates, a kind with no price dropped, no candidate at all), 12 `prices` (each kind on the economy's worked examples against the real price code), 13 `buy` (each kind bought once under its sink, shares summing to the price, one buy a day also after a reload, a stale quote refused, nothing before Late or on the first day), 14 `overtime` (the price by band, every refusal, the buy and its `calendarot` line, no refund on a concession or Close up, one unit and not one duel), 15 `closeup` (Close up's two clauses, and a source scan: `LastCall.Buy`, `Overtime.Buy` and the clauses only in `CampaignState.Calendar.cs`, no price path reading the D2 state) and 16 `save2` (`calendarlast`, `calendarlastwas` and `calendarot` round-trip, today's only, an older build's save, 29 hostile lines). Each step fails when its rule is broken: `--break` feeds a step the broken rule's expectation (the names are `DaytimeTest.Breaks`: `data`, `grammar`, `slots`, `overlay`, `gate`, `open`, `firstlight`, `hours`, `save`, `wiring`, and D2's `lastcall`, `prices`, `buy`, `overtime`, `closeup`, `save2`) and the run must fail on that step. `--slot <morning|afternoon|evening|late>` also prints, for that part, what the gate says of every event and who is in on each weekday (never saved). Also a section of `--campaign-test` |
| `--weekend-test [--break <step>,...] [--tournament]` | The Weekend Cup, Stage D3 (`WeekendSchedule`, `WeekendCup`, `Swiss`, `campaign/weekend.txt`) with no Unity, in 17 steps; the card data is always loaded (the prize sets). 1 `data` (the shipped file parses with no problems or notes: the block, eight rooms at the cup's numbers, every pay below its entry, every room's era has a Tournament Pack), 2 `grammar` (a fixture for each rule turns its block off with exactly one problem; an unknown key is a note; a broken file leaves the calendar running), 3 `swiss` (seeded tournaments of 8 seats and 3 rounds and of 16 and 4: never a rematch, always paired, the same seed the same tables, 8 and 3 always end 1, 3, 3, 1 by record, the cut holds only 2-1 or better), 4 `standings` (each tiebreak in its order on pinned fixtures, and against a second written-apart ranking), 5 `cut` (the top four's seeds 1 against 4 and 2 against 3, the final best of three, a semi lost is 3rd-4th), 6 `rooms` (a fresh save has the Beginner room only, a short room fills with new faces, a champion lap opens every room, the preview is the entry's draw), 7 `open` (closed before the Rookie Cup, the scene once, `weekend:open` keeps it open, the Library room needs the Library), 8 `enter` (the fee under `weekend.entry`, every refusal, a bracket running doesn't block), 9 `calendar` (the merged events at 3 and 2, the entry holds Saturday before any duel, Sunday holds, no Overtime, Close up's question and clause), 10 `settle` (every row of the edge cases: Close up before each round, a skipped Sunday, a concession, a reload, a restarted calendar, New Game+, an orphaned entry; nothing settles twice), 11 `pay` (every room and every path, pay as you go, the token once a room), 12 `packs` (owed packs open from the stamped set, copies sell for 0, a prize copy graded and sold never makes DP), 13 `live` (a quit mid-round or mid-final settles as a lost, unplayed game), 14 `save` (every `weekend*` line round-trips, a default state writes nothing, an older build's save, hostile lines), 15 `seam` (a second `IWeekendEvent` that claims a week hides the cup that week only; a second block is two more calendar events), 16 `stage2` (`mode:weekend`, the Weekend Table met by a cup win, a title sets `BigEvent`) and 17 `wiring` (a source scan of the Unity files and the engine, with a probe that each form is caught: `RecordYours`, `Enter`, `Collect` and the settles only where allowed, the cup never reads `Profile.Bracket`). Each step fails when its rule is broken: `--break` feeds a step the broken rule's expectation (the names are `WeekendTest.Breaks`: `data`, `grammar`, `swiss`, `standings`, `cut`, `rooms`, `open`, `enter`, `calendar`, `settle`, `pay`, `packs`, `live`, `save`, `seam`, `stage2`, `wiring`) and the run must fail on that step. `--tournament` also prints each room's era and the Tournament Pack it pays. Also a section of `--campaign-test`. `--arbitrage --only Weekend` runs the cup's loops (below) |
| `--calendar-probe` | The tournament sets in the loaded card data under the pool rule, kept or dropped, and the set each shop year gets. Read only |
| `--road-sim --rr N --runs K [--seed S] [--threads T] [--out file]` | The Road with real duels, both seats at skill 1.0, flown by a greedy pilot. Prints a line per run, then the clear rate, the measured win rate per stop against the predicted one (flagged beyond 8 points), turns, draws and duels past turn 40. **It takes hours**: run it from a copy of the harness ([Long runs](#the-harness)). It writes nothing but the optional `--out` file. Defaults: `--rr 0 --runs 50 --seed 1` |
| `--capsule-test [--break <name,...>]` | Gus's Time Capsule's engine (JAK-54): the sealed builder, the gate and the vault file (part 1), then the rules (part 2). `--break` switches one rule off, and that line must FAIL. Its flags must come first on the command line |
| `--capsule-check [--seeds 10000]` | Shelves, seats and laps with no duels, over N seeds (default 10,000); every shipped box loads |
| `--capsule-vault <box> [--pools 48] [--seed N] [--write]` | A box's vault: its packs, sealed builds and the gate. `--write` saves the box's vault file (`campaign/capsule-vault/`); a rated vault is never overwritten by accident |
| `--renumber-test [save file]` | Cards the card data renumbered (`campaign/card-renumbers.txt`, `CardRenumbers`; see [When EDOPro renumbers pre-release cards](#when-edopro-renumbers-pre-release-cards)). Checks the table against the card data and its grammar. Loads a synthetic old save and checks that only the card-id fields move: copies, merges and DP kept, numbers and deck names equal to an old id kept. Also checks that a second load changes nothing; decks, YDKE links, imports, the seen log and replays (decks and declared cards); and that with no table nothing changes. With a save file, it reads a copy of it with and without the table; the original is only read. Every save line key must be in the allowlist or the no-id list |
| `--grading-test` | The Grading Desk (JAK-160: `GradingDesk`, `GemTiers`, `GradeNotebook`) with no Unity: the fee steps (100 / 300 / 1,000), the 1-duel regrade and 3-duel first submission, the try for a 9 and the gem roll with their sure tries, the notebook's sharing, reset and save line (old saves too), keepsakes, the tier table and a Gem Mint 10 selling for at most half its Paid |
| `--gem-tiers [--write] [--show code,code]` | The gem tier table (`campaign/gem-tiers.txt`). Without flags it checks the file against the card data and exits 1 on any difference; `--write` rewrites it; `--show` prints those cards' printings and tiers |
| `--capsule-rate <box> [--per-pair 6] [--seed N] [--threads T] [--out csv] [--write]` | A box's ratings: one flat batch of duels, then the fit. **Takes hours**: run it from a copy |
| `--capsule-audit <box or folder> [--games 500]` | Idle turns, missed lethal and the random-pilot check, over duels played in the run |
| `--capsule-sim <box> --level N [--runs 500] [--gap E] [--duels]` | Whole capsules played with an Auto-build pilot. **Takes hours**: run it from a copy |
| `--arbitrage --only Capsule` | Gus's Time Capsule's loops (`Arbitrage.Capsule.cs`, C1 to C12; C12 is the capsule's band row): no capsule loop pays DP or gains DP (must be 0) |
| `--arbitrage --only Secrets` | The secrets' loops (`Arbitrage.Secrets.cs`): X1 the 40 pay no DP and repeat nothing, two of them a Card Token each; X2/X3 all found, met or raised 100 times more and again in New Game+, against a twin with no secrets in its data (every ledger total equal); X6 the keepsake gives no DP back on any route; X7 the gift recipe's packs, bought and all sold, give back at most half, and a win with it on loan pays what any loaner win pays; X8 what the two tokens buy, and that no third token comes; X9 200 Mondays of Bryony beaten pay no more than as many circuit rematches, and the four screen events raised 1,000 times each pay nothing; X5 the hidden Tag Cup is shut until its secret is found, its first clear pays 7,100 DP and 1 token, a rematch 150, a later lap 1,125 and 1 token with no prize (control: a prize paid every lap is caught); X5c no deck's recipe pack or house pack price moves because of the cup (control: without its `hidden:` line six do); X5d the three finds of stage R4 pay nothing. X5b is in `--arbitrage --only Champions` |
| `--arbitrage --only Ladder` | The Champion's Ladder's loops and its band row alone (`Arbitrage.Ladder.cs`) |
| `--arbitrage [--only <loops>] --band-break <id,...>` | The economy band rows (JAK-155, `Arbitrage.cs`'s `Bands` table: `d12`, `d14`, `q5`, `ladder`, `c12`; docs/dev/ECONOMY-TARGETS-2026-12-23.md 8). Each row prints a mode's repeatable DP an hour at normal and fastest pace beside its one-time DP, fails above twice its band's ceiling or when it measured nothing, and warns under the floor or above the ceiling. A run that measures a band row ends with the band table; a run that measures none (`--only Road`, `Grade`, `Album`...) prints none. `--band-break` (or `BAND_BREAK=<id,...>`) turns on a row's mutant, which pays the mode over the fail line: the row must FAIL. `ladder-empty` makes the Ladder's farms play no duel. Every `--band-break` is read, and they add up with `BAND_BREAK`; `--capsule-break c12` also turns on `c12`. An unknown id, a flag with no value, a value naming no id, or a mutant whose row didn't run under that `--only` fails the run |
| `--arbitrage [--load <save>]` | Buys and sells every way the shop allows and reports any loop that gains DP (must be 0) and each loop's share paid back (new keep-rule loops must stay at 50% or less). `YGO_KEEP=three\|versions\|all` picks the arrival rule for a side-by-side run (`Collection.Keep`: `three` is the rule before JAK-38, `versions` the game's, `all` sells nothing on arrival); it replaces `YGO_KEEPLONE`. The Album's loops (`Arbitrage.Album.cs`, or `--arbitrage --only Album`): A1 every premium cover bought, worn and switched, then everything sold, exactly 0 back; A2 a keepsake on every path to DP (sell, Sell spares, the van, Orvel, bond trade, the Grading Desk); A3 an exhaustive search over the Album's actions beside the shop's; A5 300 packs with stamps checked after each against unchecked (stamps pay nothing that sells). The shop's exhaustive search now has the Album's 5 actions in it (7,239 sequences). A4 (the Road's 11) waits for JAK-26. The Champion's Circuit's loops (`Arbitrage.Champions.cs`, or `--arbitrage --only Champions`): the early farm run 50 times pays its prize once, each of three champion laps pays no prize, stays under its DP ceiling and gives exactly 48 clear tokens, and no sink is touched; X5b: the hidden Tag Cup adds exactly 1,125 DP and 1 token to such a lap (49,060 DP in all). The Scorebook's loops (`Arbitrage.Career.cs`, or `--arbitrage --only Career`): K1 to K11 and K13 to K15 run each farm on twin saves, with and without the Scorebook, and enforce that a duel pays at most its twin's DP plus the win's DP, that repeat DP equals the rule (each repeatable feat met at its own amount, the four highest, capped at the win's DP in 25s; JAK-154), and that first-times and tiers (the once-per-save pool) never pay twice, in New Game+ and in a champion lap too |
| `--profile-check <save>` | Loads a save (migrating an old one), reports its copies by grade; only reads the file |
| `--replay-test` | Bot duels round-tripped through replay codes, every core message compared |
| `--link-search-test [--boards N] [--duels N] [--mutant bitonly\|extras\|forget\|errors\|noload\|early]` | Our faster Link material search (`LinkSearch.cs`, run over CardScripts' `proc_link.lua` in every duel; JAK-132) against the scripts' own: every Link monster on random boards, then seeded duels with it off and on. Must come first. Run it after every CardScripts update |
| `--fusion-search-test [--boards N] [--rounds N] [--duels N] [--mutant bitonly\|forget\|errors\|restrict\|must\|sweep\|wide\|noload\|early]` | The same for the Fusion material search (`FusionSearch.cs`, run over `proc_fusion.lua`; JAK-233): every Fusion monster on random boards, every card that Fusion Summons on boards made for it, then seeded duels with it off and on. Must come first. Run it after every CardScripts update |
| `--repeat-test [--duels N] [--planner N] [--seed N] [--file path] [--old-rules]` | A duel is exactly repeatable: every duel played again and replayed from its answers, message by message, after other duels; with `--file`, against another process's too (the first run writes the file; `--old-rules` for a file from before patch 5). Also that a cloned effect ends with the turn and recharges, that ending an effect which granted others neither crashes nor takes the wrong ones (staged duels, each in its own process; `--staged name` plays one), and that a replay from before patch 5 plays out as recorded, which needs its flag (`--record` prints a new such replay if a card update changes its two cards). Must come first. Run it, in several processes, after every core change |
| `--board-words-test [--mutant oldlog\|zonenumbers\|six\|leak] [--replays <folder>] [--verbose]` | The duel board's words (JAK-94 stage 1), on the real core. W1 the attack lines on staged duels (every template, and the 90-character rule); W2 no face-down card of another seat named, and none at all when watching; W3 zone words (leftmost to rightmost as the viewer sees them, both Extra Monster Zones, the Field Zone, no digit in any label, a position only where two labels would match); W4 `OwnerTags.Short` over every `personalities/*.profile` name (8 letters at most, no title, all distinct); W5 recorded replays play to the same winner and turn count with the new words and the old ones (labels never change a response). `--replays` adds every `.replay` in a folder to W5 (read only). `--mutant` turns one rule off and its row must fail: `oldlog` W1, `leak` W2, `zonenumbers` W3, `six` W4 (exit 1 when it fails as it must, 3 when it passes). Put the flag first on the command line |
| `--reveal-test [--mutant <name>] [--replays <folder>] [--verbose]` | The reveal tray's and summon form's engine half (JAK-119, tokens JAK-129), staged on the real core with `--reveal-probe`'s staging. Must come first. R1 form + plan and click by click give byte-identical `ResponseLog`s; R2 each drop rule drops the plan at that prompt and the duel goes on; R3 `SummonLookahead.Probe`'s run equals the real prompts, null for one ordinary summon, a tag duel, mid-run; R4 N of M: exactly N included, 0 zones: no form; R5 no tray for the other seat before its own message 30, and the run names only your own cards; R6 tracker fates, predictions equal real fates, the tray closes at `CHAIN_SOLVED`; R7 narrator reveal, shuffle and add lines; R8 replays end as recorded and CPU-vs-CPU `ResponseLog` hashes equal the ones from before the change; R9 `Probe` leaves the live duel alone; R10 zone title names the card; R11 a plain "Special Summon 1 from your Deck" gets no form; R12 probe counts (one per chain link); R13 tracker and narrator go by place, not by code; R14 a plan whose link ends early closes quietly; R15 a form names only monsters you can already see (from nowhere, only a token); R16 tokens get the form (Scapegoat and others, alone and in a chain), with the position they land in, the same bytes as clicking and the same run on both probe paths; R17 a run, with tokens or without, with anything rolled, drawn or revealed after its first prompt, up to the end of its chain link, gives no form, and nor does one that shows a hidden card of the opponent's (cards the player already sees don't count, nor the opponent's Deck when every monster is from your own open tray), whatever the result. `--replays` adds every `.replay` in a folder to R8 and R9 (read only). `--mutant` turns one rule off and exactly its rows must fail: `planbytes` R1 and R16, `selbytes` R1, `nodrop` R2 and R12, `shortrun` R3 and R16, `selectfirst` R4, `earlytray` R5, `nofates` R6, `quiet` R7, `sharedlog` R9 and R16, `plainzone` R10, `anyselection` R11, `probeagain` R12, `codematch` R13, `noendquiet` R14, `leakorigin` and `anycreated` R15, `notokens` R15, R16 and R17, `tokentoss`, `gravetoss`, `tokenstop` and `tokenmill` R17 (a mutant run exits 1; its last line says whether exactly those rows failed; an unknown name exits 2). Exit 1 on any failed row |
| `--reveal-probe [code] [--hashes]` | Read only. Prints every core message and prompt of staged Cyber Jar resolutions, message by message, or of the one card with that `code` (Morphing Jar #2 79106360, Pot of Duality 98645731, Soul Charge 54447022, any Flip monster or Spell). `--hashes` instead prints the `ResponseLog` hashes of the four baseline duels `--reveal-test` R8 compares against |
| `--tag-test` | Tag duels with simple, playbook and planning bots: turn order, swaps, all four play, a tag replay round trip |
| `--sense-test` | The CPU's rules sense on set-up boards |
| `--first-turn-test` | The going-second core patch and the tag turn order |
| `--negator-test` | Play into a taxing negator (with `YGO_TAX_SENSE=0` for the CPU without that rule) |
| `--lesson <id> <deck> <rival id> <rival deck>` | Makes a Replay Lesson and prints its key turn |
| `--rate-decks [--rounds N] [--skilled]` | Elo rating of every deck (see [Deck ratings](#the-cpu-duelists)) |
| `--playbook-test [--from C] [--pilot casual]` | Every late boss match with and without the boss's playbook, against the campaign player |
| `--campaign-sim --starter <deck> --pilot casual\|skilled [--seed N]` | Plays the whole campaign as a player would: retries losses, buys packs, trades tokens, rebuilds its deck; prints every duel and a summary per circuit |
| `--circuit-study [--write <file>] [--circuits <file>]` | Measures decks at circuit matches (how `campaign/toss-advice.txt` and `campaign/library-advice.txt` are made). `--ngplus` plays the champion lap: each match as `Circuits.Opponent` gives it to a save at Cycle 1 with the champion mark (the `ngplus:` deck, the duelist at skill 1.0), the Gauntlet's list for `--era-limited`, and `--write` keys through `Circuits.AdviceKey` (`ng:3.1`). `--nolimits` (only with `--ngplus`, never with `--write`) also counts the three No Limits pilots' builds as beaten, so the gated rows play their No Limits decks |
| `--wall-study [--ngplus [--nolimits]] [--only <text>] [--pool all] [--write <file>]` | Measures what beats the hard Tag Cup and guest walls (`campaign/wall-advice.txt`). `--ngplus` plays every Tag Cup as the champion lap seats it (the `ngplus:` decks at full strength, your partners as `TagPartners.Playing` seats them, the Gauntlet's list), adds one partner option per wall (the champion partner the save would most likely bring) and writes `ng:` keys; the guests are the first lap's only. `--nolimits` as in `--circuit-study`. A champion save keeps its Recipe Book, so measure its Tag Cups with `--pool all` |
| `--library-check`, `--library-plan`, `--library-study [--games N]`, `--library-summary` | The Format Library's cups: decks legal as loaners, which to measure, the measurement, the best option per match |
| `--alley-gen [--only <table>] [--splashes K]` | Each Back Alley event's pool and K splash decks |
| `--alley-rate [--games N]` | Each splash deck against its base deck |
| `--endless-test [--games N]` | Prompt-cap stops, duels past turn 40 and draws |
| `--bracket-sim`, `--bracket-calibrate [--games N]` | Bracket title odds by rating, and those odds checked against real duels |
| `--export-cards <out.bin>` | Writes `cards.bin` ([BUILDING.md](BUILDING.md#5-export-the-card-data)) |
| `--export-printings <cardinfo.json> <out.bin>` | Writes `printings.bin` ([BUILDING.md](BUILDING.md#7-export-the-printings)) |
| `--export-sounds <folder>` | Every sound as a WAV, and the music themes ([Sound](#sound-and-music)) |
| `--sfx-wav <folder> [prefix]` | Only the effects whose names start with the prefix |
| `--boss-music` | Every boss duel with its theme and key, each rendered; exits 0 when every boss has a theme of its own (it passes now) |
| `--audio-check [--write-baseline]` | Renders every sound in memory and checks it, without a game. Rows: 1 every effect renders cleanly and the same twice; 2 loudness, length and peak against `src/Ygo.Harness/fixtures/audio-baseline.txt`; 3 loudness rules by family; 4 every theme and the menu loop; 5 the boss list; 6 the tuning tables; 7 the limiter on pile-ups; 8 warnings only (small speakers, aliasing: audio pass 2's targets). Exit 1 on any FAIL. After a deliberate change to a sound, rewrite the baseline with `--write-baseline`. It checks the Album's six sounds too: loudness, length, distinct variants and the stamp's small-speaker row |
| `--download-pictures <cardinfo.json> <folder> [--limit N]` | See [Downloading card pictures](#downloading-card-pictures) |

Environment variables: `YGO_EVENTS=1` adds the animation events the game would play to a play-by-play;
`YGO_DEBUG_PLAYBOOK=1`, `YGO_RULES_SENSE=0` and `YGO_TAX_SENSE=0` are described under
[The CPU duelists](#the-cpu-duelists).

**Long runs.** Studies can take hours. Run them from a copy of the harness, so rebuilding meanwhile can't break them:

```bash
cp -R build/bin/Ygo.Harness/Release/net7.0 build/bin/snap-mystudy && dotnet build/bin/snap-mystudy/Ygo.Harness.dll --rate-decks --rounds 200
```

Several harness builds can work side by side if each builds into its own folder:
`dotnet build src/Ygo.Harness -c Release -o build/bin/<name>`.

**Measuring the post-game.** The Format Library, the Back Alley and brackets were measured in the harness before they
were built ([docs/dev/POST-GAME-PLAN-2026-10-31.md](dev/POST-GAME-PLAN-2026-10-31.md), step 2 and "Targets"). The
Library's 12 cups are in `campaign/library.txt`; the Back Alley's events, list, contraband pools and splash builder are
in `src/Ygo.Engine/Campaign/Alley.cs`. The `--library-*`, `--alley-*` and `--bracket-*` flags above are those
measurements.

## App checks

The built app runs automated checks of its own screens. Each check plays through a part of the game, saves
screenshots, logs a line per step (`<name> check: ok ...` or `<name> check: FAIL ...`) and quits.

Three rules:

1. **Absolute paths.** The Mac app silently writes nothing with a relative `-mods`, `-logFile` or check folder.
2. **A fresh `-mods` folder** for each run, so a check starts from a new save and never touches yours.
3. **A check build.** Build a separate app with `-buildout`, so its runs keep their settings apart from the game you
   play (a `-buildout` or `-qa` build gets its own bundle id, `com.ygocampaign.game.qa`).

Build a check app (the path is from the repository root):

```bash
/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath unity -buildTarget OSXUniversal -executeMethod ProjectSetup.BuildMac -buildout "build/qa/Duel Circuit.app" -logFile build/qa/build.log
```

Or copy an existing build and give it the check bundle id: `tools/qa_copy.sh build/qa`.

Run one check:

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/campaign"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -campaigncheck "$OUT/out" -mute -logFile "$OUT/log.txt"
```

Run the Picker's check the same way (`-pickersave` is optional; it is a copy of a save, never the real one):

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/picker"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -pickercheck "$OUT/out" -mute -logFile "$OUT/log.txt"
# with a copy of a save: add  -pickersave "$PWD/build/qa/save-copy/profile.txt"
```

**Wait limits and loaded machines (JAK-195, `DuelController.CheckWaits.cs`).** `-pickercheck` and `-shopcheck`'s pack rows
run under a guard thread that ends the run with a FAIL line naming the step, the summary line and exit code 1 when no
frame comes for `-checkstall <s>` (90; a stopped player loop also stops every coroutine wait and the picker's watchdog),
when no new row comes for `-checkprogress <s>` (120: the check threw or stopped), or when the pack rows run past
`-packlimit <s>` (600). Waits on a condition go through `CheckUntil` (`wait: <step> did not come within N s`; the pack's
retry waits only log a note). Timing rows: row 7 and P2.E's warm open take the best of three, P2.E's cold open is the
first one only (the later two are logged), against the quiet limits (100, 150, 100 ms). A run over its limit passes only
when a calibration workload timed right before and after it, apart from the code under test, shows the machine loaded
(its wall / CPU at least x1.3: it waited for a core), and then only if the section's own CPU time (macOS thread clock)
fits the quiet limit: the ok line says `relaxed because loaded` with the numbers. With no such evidence, or no thread CPU clock (not macOS), the quiet limit
holds. P3's pacing (Reveal all's plain cards, each due 0.08 s after the last; and the hits' pacing row's commons gap,
due 0.08 s, and Super Rare gap, due 0.35 s, each judged on its own call with its own limits) excuses a long gap only by
time shown to be lost after the turn was due, inside the frame the turn came in. The reveal keeps time by
`Time.unscaledTime` and turns in the first frame that starts once its pause is over, so the credit counts only from
when the turn was due to the end of that frame, never more than that stretch: an honest gap's remaining pacing then reads
about its nominal, never 0. Frames are stamped at their start by a player-loop step right after
`TimeUpdate.WaitForLastPresentationAndUpdateTime` (where Unity sets the frame's time); a log's first frame began before it
did, so the check records one frame before starting the reveal, and every frame a turn comes in has a start stamp (a gap
whose frame has none says so in its line: its credit may be short). The line also gives the reveal's clock against the
stamps: `Time.unscaledTime` is not the wall clock frame by frame (under load, frames apart by up to about 90 ms), which
is why the credit is capped by both. What counts, after the turn was due: the
check's own work in that frame, timed (every step of its screenshot coroutine, and Unity's capture via two player-loop
steps around `PostLateUpdate.UpdateCaptureScreenshot`; or a mutant's block), at most 2 gaps; and machine load, at most
3 gaps: the time a lowest-priority spare thread, sleeping 5 ms at a time, was kept waiting for a core (its wakes over
2 ms late, outside the check's own work), when it was at least 40 ms late in that frame and the main thread's other CPU
there was at most 50 ms and at most half of it. A gap uses the fewest excuses that do it: load alone, else the check's
work alone, else both, so a gap that load explains uses no slot of the check's work. The gap less what was credited
must be within 0.15 s (the Super Rare's 0.6 s); the ok line names each excuse with its numbers. On a quiet machine the
check's own work is in practice the only excuse: by measurement, not by code (it holds while the spare thread is never
40 ms late; quiet runs show at most 6 ms). The load excuse needs the macOS thread CPU clock: elsewhere (Windows) a
loaded P3 still fails as before. A stall in the reveal's own code costs main-thread CPU, so it fails, quiet or loaded,
also in the frame of the check's own shot; a pause made of more than one frame (`slowreveal`, `slowgap`) is credited
only for its last frame. Still blind: a reveal that blocks the main thread without CPU through one long frame on a
loaded machine; a reveal pacing fault whose end falls in one long starved frame that began before the turn was due;
and the load evidence cannot tell outside load from the app's own job and render threads keeping the spare thread off a
core. Mutants: `-pickermutant
stuckwait|stall|throw|slowopen|slowopen5|slowwait` (`stall` with `-checkstall 15`, `throw` with `-checkprogress 20`),
`-packmutant slowreveal|slowgap|stallshot|stallreveal|shotstall|throw` (`slowgap`: one plain gap held about 0.25 s by a timer, must fail) (`stallshot` is a control: its timed block is the check's own, so P3 passes by design and says it excused it; `shotstall` puts 300 ms of reveal CPU in the frame of the check's mid shot and must fail).

Run the controller check the same way (it needs its own fresh `-mods` folder):

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/pad"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -padcheck "$OUT/out" -mute -logFile "$OUT/log.txt"
grep -c "pad check: ok" "$OUT/log.txt"; grep "pad check: FAIL" "$OUT/log.txt"
```

One part of it, or one mutant of a part (each part needs its own fresh `-mods` folder; row 99 still runs last):

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/pad-scenes"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -padcheck "$OUT/out" -padrows scenes -mute -logFile "$OUT/log.txt"
# a mutant: add  -padmutant s:toss  (rows S1 and S2 must then fail)
```

The Road's checks use the same form. `-roadcheck` needs an empty `-mods` folder. `-roadsaveclear` needs a scratch copy of a
mods folder with `save/profile.txt` in it (never the real one; the check refuses that):

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/road"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -roadcheck "$OUT/out" -mute -logFile "$OUT/log.txt"
```

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; MODS="$HOME/Library/Application Support/YgoCampaign/YgoCampaign/mods"; OUT="$PWD/build/qa/checks/road-clear"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && cp -R "$MODS/save" "$MODS/decks" "$OUT/mods/" && "$APP" -mods "$OUT/mods" -roadsaveclear "$OUT/out" -roadopen -mute -logFile "$OUT/log.txt"
```

Read the result:

```bash
grep -c "campaign check: ok" "$OUT/log.txt"; grep "check: FAIL" "$OUT/log.txt"
```

The first number is the steps that passed; any `FAIL` line names what broke.

Run several in a row, each in its own fresh folder, with a summary line each:

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; for c in campaign shop layout; do OUT="$PWD/build/qa/checks/$c"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out"; "$APP" -mods "$OUT/mods" -${c}check "$OUT/out" -mute -logFile "$OUT/log.txt"; echo "$c: $(grep -c "$c check: ok" "$OUT/log.txt") ok, $(grep -c "$c check: FAIL" "$OUT/log.txt") FAIL"; done
```

A check that stops on an exception logs `check: FAIL the check stopped on an exception` and quits.

**Debug switches.** The results screen and the pack opening play short animations ("moments"). Checks would wait on them,
so three static switches turn them off:

| Switch | Turns off |
|---|---|
| `CampaignScenes.DebugSkipCeremony` | The crown moment, the count-up and a card's entrance: each is drawn at its end on the first frame |
| `CampaignScenes.DebugSkipUnlockCards` | The unlock cards: Continue goes straight on and Rematch holds nothing |
| `ShopScreen.DebugSkipMoments` | The wrapper's tear, the deal, the turns, the spotlight and the sweeps |

They default to on only when the launch has a `-*check` flag (`DuelController` for the first two, `ShopScreen.SkipsMoments`
for the third). A normal game, `-p0`, `-p1`, `-qaplay` and the editor see the moments as a player does. The rows that test a
moment (`-rewardscheck`, `-shopcheck`'s P rows) turn the switch off for their steps and put it back. Reduced motion has the
same effect. Checks run muted, so they read sounds from `Sounds.Log`; nothing is heard.

On a Mac, the log of every run with a `-*check` flag says near its top whether the screen was locked (`check run: the Mac's screen is locked`).

A check run answers only the test devices it adds: the computer's own mouse and keyboard are switched off for the
run, so working beside it can't press anything in the check. Its window still comes to the front.

| Check | What it covers |
|---|---|
| `-campaigncheck <folder>` | A fresh campaign: shop, a pack, collection deck building, a match with random clicks; checks it pays and saves. It ends with the climb's checks (below). With no pictures it also audits the card faces on its screens (below). JAK-49 rows (`DuelController.LessonCheck.cs`, Replay Lessons): (a) a cached lesson has no frame over 150 ms from Watch to the key turn, and the jump runs in slices of about 8 ms; (b) a cached lesson starts in under 3 s, and the moments search starts after the key turn is on screen; (c) the "Preparing the lesson…" overlay is up from the click; (d) no Rematch in a lesson or a Replays-browser replay (also none left from the last duel), and its handler starts nothing; (e) Back to Recipe Book is hit by a raycast at its centre with the card detail column out, and Leave lesson is clear of it; (f) Esc closes the lesson menu first, then leaves to the same recipe with nothing watched, and Esc while preparing cancels; (g) at the replay's end the result offers Back to Recipe Book and Watch again; (h) the ☰ menu offers the way back first; (i) a book opened from the shop returns to the shop. Each fails without its fix. JAK-34 rows (`DuelController.RewardsCheck.cs`, also run alone by `-rewardscheck`): see that row. JAK-194 rows (the Locker's long titles, `MiddleCut.cs`): no name line carries "(locked)" and every locked tile's status line starts "Locked:"; no two different posters draw the same title or name line on a page of 10, on a staged page of one "Prefix: …" set family, or in the whole Locker (all posters in one grid, every title a sibling); mid-word cuts only for a single word or when no whole-word cut that tells the title apart fits (each listed); the whole Locker's build time with the cut against without it (best of three, cold; at most a quarter more or 30 ms); the cut on invented titles. Mutants: `-campaignmutant endcut` (titles cut at the end again: fails the told-apart and invented-titles rows) and `lockname` ("(locked)" back in the name line: fails the locked-line row); JAK-191's `oldtile` and `nocut` still apply (several: `oldtile,nocut`) |
| `-menucheck <folder>` | Title screen, attract mode, menu, settings, campaign start. Run it without `-mute` (its sound checks fail muted). With no pictures it also audits the card faces on its screens (below) |
| `-rescheck <folder>` | Settings > Resolution and the launch's landscape guard (JAK-107): the decision cases, an emulated portrait window, the Picker by mouse, keys and pad, the text rule and the 44 pitch at three sizes, then real launches: the app starts itself again with `-launchcheck` (the real launch path and timer, staged through Unity's window keys and `launchCheck.*` keys, which are put back) for a tall window nobody sized (twice), a window the player sized, a remembered Resolution, the command line, a pick in Settings and a Mac full screen. Own check, with `-mods <empty folder>`; long `-pics` paths are fine. Start it without `-screen-width` and `-screen-height`: a size on the command line wins over the launch guard, and four rows of group 2 fail. The Mac has to be unlocked: a locked one does not leave full screen, and the four rows with a real trip fail. `-reslaunchonly` runs only the real launches; `-windowtrace` on any launch logs the screen's changes in its first 8 s. Its group 6 (JAK-217, `DuelController.ResolutionCheck.Keys.cs`) is the full-screen keys: F11 and Option+Return by a test keyboard (what they ask for, then one real launch, `-launchcheck` with `-launchkeys`, that goes full screen and back by each), none of ours for Alt+Enter off a Mac, "press any key", the ways Alt can be left down or held across a switch of windows, Alt+Enter that confirms nothing in 13 places where Enter does (the text box by macOS key events posted to the app; its window has to be in front), a text box after a composition, a window dragged just before the switch, and a scan of the scripts for any other reader of Enter (logged as `SKIPPED`, and counted in the last line, when no `unity/Assets/Scripts` is above the app). `-resmutant <name>` breaks one behaviour, and its row fails: `altenter` (Alt ignored: the 13 places), `altstuck` (Alt left as it was when the window comes back: the "back from another window" row), `f11dead` (F11 does nothing: the F11 row), `mactwice` (Option+Return's switch off a Mac too: the "not a Mac" row). Settings redrawn under you (JAK-221) is here too: it stays where it is scrolled, by a value stepped, a resize and the real F11 (`scrolltop`: those two rows), the row the keys are on stays selected (`rowlost`), and a button being bound presses no other row (`bindpress`). The keypad's Enter (JAK-222) is pressed in the same 13 places as the main one (`keypadsubmit`: the places that go by the UI's Submit) and leaves a text box with no line break (`keypadbreak`) |
| `-replaycheck <folder> [-replaymutant keeplanes]` | A duel, then its auto-saved replay played back to the same end. Its last two rows (JAK-133): a duel left mid-way, for a new duel and for a replay, gives its scratch lanes back at once; `keeplanes` must fail both |
| `-tagcheck <folder> [-gosecond]` | The tag setup screen, a four-bot duel and its saved replay. Checks the opening hand stamps, portraits and Deck backs, then compares the active portraits and backs after swaps with a replay jump to the same tick. Rewinding restores the opening portraits. Add `-gosecond` to start with the other team |
| `-characterbackcheck` | Checks the rendered backs, PNG override and fallback, 4K picker sizing, the shared alley back, changed control and both tag starting orders. Pass a fresh absolute `-mods` folder. Fixtures stay in its `characterbackcheck/` subfolder. Look for `character back check: 0 failures` |
| `-boardcheck <folder> [-boardmutant <name>]` | You play with random clicks: zone choice, the Graveyard viewer. Then the board redesign's stage 1 rows (JAK-94, `S1-*`) and stage 2 rows (JAK-95, `S2-*`, below), on staged boards of their own with the check's duel paused: S1-2a to S1-2d one damage number per hit, born on the LP plate and settling into its chip (`DuelController.BoardCheck.Stage1.cs`); S1-4a to S1-4c the turn ring, header and lit plate changing with the new turn's banner and the BATTLE banner (S1-4a stages a new turn, then its Battle Phase; S1-4b ends on the Battle Phase's board); S1-5a to S1-5c callouts fading after a chain ends and at a new turn, never overlapping; S1-7a the header with no trailing dash; the leftovers' rows (JAK-126): S1-2e a fast-forwarded hit's chip shows the damage dealt, with its sword, S1-2f the big number stays clear of the LP bar while it pops, S1-4d no older BATTLE banner on a frame that shows a newer turn (a BATTLE banner up, then the new turn shown; then a jump with a banner up), S1-4e a jump that lands on a new turn shows no phase (the duel's own listener and `ShowJumped`), S1-4f a turn's own End Phase shows "End"; then (`.Stage1b.cs`) S1-3 no log line or choice label reading a zone by its number, S1-6 owner tags up to 8 letters in a real watched duel (Shepherd Wren against Puppetmistress Nadia), S1-7b speech bubbles between the plates, S1-7c the Field Spell backdrop (a flat white test picture the check makes, never a card picture) S1-8a, S1-8b the hint plate under the waiting line and the pile labels, and the name rows (JAK-127): S1-6c every character's tag drawn whole in a callout's Who box and a chain row's (clear of the row's owner stripe), S1-6d a 52-letter player name shrunk, then cut with "…", inside its plate and clear of the Turn tag. S1-6c and S1-6d run at 1280x800 too. Rows that measure layout run at 1280x720 and 1920x1080 (S1-7b at 1280x800 too). The rows put back the window, Reduced motion and the tempo on every exit path. Shots `board-s1-*.png`. Stage 2's rows (`DuelController.BoardCheck.Stage2.cs`, JAK-95) run after stage 1's on staged boards of their own, at Tempo 1 where a row measures time: S2-1a a scripted turn draws two banners (the turn's and the Battle Phase's) and no pulse for empty phases, 2 x 1.1 s + 0.7 s held; S2-1b each banner is drawn and held for its whole length (1.1 s, 0.7 s) at Tempo 1 and 0.5, bar and words timed, gone on the frame the batch stops holding; S2-2a the bar is blue for the near seat and red for the far one (you playing and watching), at 0.92 alpha, white words at 4.5:1 over the brightest and the darkest mat; S2-2b the words case by case ("YOUR TURN · TURN 7", "MIKA'S TURN · TURN 6", a partner, a watched duel, a replay of your own duel, the Alley's "TURN 34 / 40", "BATTLE"), a 24-letter name whole at size 34, a 60-letter name cut with "…" at 26, and the banner's turn number equal to the ring's and the header's on every frame; S2-3 the banners at rest are 56 high on the centre line in the design note's rect, inside the field, over no Monster or Spell & Trap row, hand, plate or the ring (3 window sizes, both layouts, 12 measured), and nothing is drawn outside that rect while moving; S2-4a a Move in the Standby Phase plays the ring's pulse first (0.3 s, peak 1.08, the ring's colour unwritten, the developer layout's header line pulsing too), the Move waits for it, `PhaseActivity()` pulses without holding the duel, and the play layout's ring pulses but its top bar does not; S2-4b a Standby, Main 1, Main 2, End and new turn with nothing in them pulse nothing, the ring's word still changes, and Main 2 and End are disarmed by the next message; S2-5 Reduced motion: banners fade in place for their whole length, and the pulse is on but never grows the ring; S2-6 at Tempo 0 a new turn and its Battle Phase draw no banner and the board's turn shows; `Clear` disarms a pulse and drops a banner on that frame; a Tempo 0 batch stops a pulse on screen; S2-7 the play layout's title is `#E8ECF4`, not gold, and reads over the brightest and the darkest mat (the Alley bar keeps its theme's colour). Shots `board-s2-turn-blue-*`, `board-s2-battle-blue-*`, `board-s2-turn-red-*`, `board-s2-battle-red-*`, `board-s2-pulse-*` and `board-s2-calm-turn-*` (Reduced motion), each at `1280x720` and `1920x1080` (`board-s2-<kind>-<w>x<h>.png`), over flat-colour mats the check makes. Stage 3's rows (`S3-*`, JAK-96, `DuelController.BoardCheck.Stage3a.cs`, `.Stage3b.cs`, `.Stage3c.cs`) run after stage 2's: see [Board display checks](#board-display-checks). Then the neon duelist frames' rows (`F-*`, JAK-163, `DuelController.BoardCheck.Frames.cs`, docs/dev/DUEL-FRAMES-SPEC-2026-12-24.md): F-1 the plate's layers back to front and the portrait masked, mirrored on the opponent's plate only, its aspect kept, centred at x 195 (yours) and 205 (theirs), F-2 the four `art/duel-frames` textures at 800 x 800, bilinear, mipmapped, each its seat's (red seat 1, blue seat 0), F-3a the glint along the active panel's seam only, F-3b held still in Reduced motion, F-3c every other panel motion held still in Reduced motion (active light, low glow, hit and heal flashes, LP beat, shake, mood flash and lean), F-4 every word inside the foreground's dark face (3 window sizes, both layouts, a chip, "! LOW", long names on both plates, a long deck name; the title and a long partner name on one line inside the plate; it logs the drawn baselines against plate.js's), F-5 every word at 14 or more at 1080 in the developer layout, F-6 shots `board-frames-{duel,damage,critical,defeat}-<w>x<h>.png`, each on disk and not blank, F-7 the plain dark frame drawn with the PNGs hidden (shot `board-frames-fallback-1920x1080.png`), F-8a the LP digits' gradient on in each state's colours, F-8b no plate canvas overriding sorting, F-8c the plates at 1 (play) and 0.6 (developer layout), F-9 the portrait grey at 0 LP, its saturation read from the screen (shot `board-frames-defeat-grey-1920x1080.png`); F-3a's glint must run left to right and F-4's turn badge keeps "'S TURN" whole with your partner on duty; mutants `frameorder`, `nomask`, `nomirror`, `squash`, `facecentre`, `smallframes`, `glintboth`, `glintreverse`, `glintcalm`, `calmmoves`, `textout`, `nameslope`, `partnerwrap`, `badgecut`, `devfloor`, `whiteframes`, `nogradient`, `oversort`, `devscale`, `colourdefeat`. Then the final blow's rows (`FB-*`, JAK-23, `DuelController.BoardCheck.Defeat.cs`): see [Final blow checks](#final-blow-checks). `-boardmutant` (below) breaks one of these on purpose |
| `-boardcheck <folder> -boardrows <prefix>[,<prefix>...]` | Runs only the rows whose id starts with one of the prefixes (case-sensitive: `FB-`, `F-9`, `S1-7`), and only the stages that can hold such a row (stems `S1`, `S1b`, `S2`, `S3a`, `S3b`, `S3c`, `F`, `FB`, `HE`, `INK`, `JAK`: `F-` runs the frames' stage, `F` runs the frames' and the final blow's, `S` every S stage). Read only on a `-boardcheck` run, by `DuelController.BoardCheck.Rows.cs`. The opening duel's own rows (they have no id) are skipped: the duel plays to your first decision (logged as `rows filter: the duel reached your first decision within 60 s`, a `FAIL` if it does not in 60 s) and pauses there, as the full check leaves it before its stages. A filtered run that skips stage `S1b` hides the decision list, as `S1b` leaves it, so the stages after it start as they do in a full run. A row's id is the first word of its log line. A stage that runs logs all its rows, selected or not (a mutant may break a neighbour). The last line is `rows filter "<prefixes>": N selected rows ran (stages ...)`: N counts the selected rows that ran, and 0 is a `FAIL` (`: the filter selects no row`). So a prefix that matches no row, or a missing or empty value, runs no stage (`stages none`) and ends in that one `FAIL`. In the builders' runs `FB-` took about 110 s and the full check about 8 minutes (with stage 3, on a Mac whose screen is locked: 17 to 25). Combine it with `-boardmutant` to run one mutant against its own rows only |
| `-matcheck <folder>` | Two Field Spell decks: the mats and a Field Spell taking over |
| `-pilecheck <folder>` | Pile menus, the picker, double-click to view, face-down banished cards, Cancel |
| `-controlscheck <folder>` | The phase bar, the attack arrow, pinning |
| `-layoutcheck <folder>` | The play layout through a Free Duel and a replay's controls, including long prompts (a yes/no over a long card text, option tabs, a decision list whose long labels differ at the end) and a Card text size step (option text at Normal and Larger). With no pictures it also audits the card faces on its screens (below). It ends with the Trader button's rows (B1: every header button fits its widest label). Its editor names row (JAK-88) also asserts each limit badge is 24 on a tile under 70 wide and 26 from 70, and every plain name clear of the badge and the kind letter (`EditorNamesClearOfMarks`) |
| `-ordercheck <folder>` | Ordering effects that activate at once; the chain dialog's hint |
| `-clickcheck <folder>` | Clicks that must land the first time (drags in lists, hand cards, a press across a redraw). The 250 ms repeat row runs `ClickGuard` on a clock of its own, so slow frames can't fail it (JAK-81). A text that changes in the very frame `ScrollFit` switches its list off is laid out again (JAK-196); `-clickmutant stalefit` puts the fault back and fails that row |
| `-shopcheck <folder> [-shopmutant tagcut]` | (about 132 or more ok lines) The card shop's shelves, tags (row 5a: a long tag line cuts the name and keeps "and 2 more play this"; `-shopmutant tagcut` must fail it), odds, a box, New arrivals, and a pack bought from the editor's Find in packs (the shop's own opening over the editor, charged once through `Profile.Spend`). With no pictures it also audits the card faces on its screens (below). Under JAK-38 its box summary counts "copies kept", "identical extra copies" and "new versions" (never "upgrade"). JAK-34 rows P1-P13 (`DuelController.PackCheck.cs`, run at normal speed with the moments on): the wrapper and its odds, the deal, Reveal all's order and pacing, the rarity pills, the spotlight (Ultra Rare and up), the sweeps in the pack key range (`0xA1C00000`), a fast-forward, the NEW and NEW VERSION tags, the buttons at each stage, a Recipe Book pack over the book (none for a complete recipe), a Prize Pack's slab, Reduced motion, the info panel's odds, every rarity's pill. Shots `shop-pack-*.png` |
| `-rewardscheck <folder>` | (JAK-34, rows R1-R14, U1-U13, B2-B4) On its own fresh save: the results count-up at normal speed (one input finishes it, and its sound logs once), the five tiers and the crown moment, the facts strip, a loss with Rematch as the main button, the unlock cards one at a time with each action and the keys (Enter, Left, Esc, pad Y and B), cards held by Rematch and shown on the next campaign screen, and the Trader button and T. Sounds are read from `Sounds.Log`: run it with `-mute` and `-mods <empty folder>`. The same rows end `-campaigncheck`; B1 ends `-layoutcheck`. 76 ok, 0 failed (JAK-82): the check holds the duel left on the board (it pauses it) for its rows and puts it back after, because the title's CPU-vs-CPU duel could end behind the results screen and be recorded as a second result |
| `-alleycheck <folder>` | (234 ok lines) The Back Alley's loop. Orvel's stake lines keep both DP values (a long line shortens the names, never the values). A stake line that sells a copy says "a 4th identical copy: you keep your three". Row 3b (JAK-78): seat 1 puts up the card with the longest name, in the longest rarity name and the longest condition; the "Puts up" line stays one line and the name is the part cut, while the rarity, the condition and the DP value stay whole (`CampaignScreen.FitStakeLine`); shot `alley-3b-long-stake`; `-alleymutant oldstake` (the line as first built, best fit over two lines) fails it. Row 3c: Penny's line with her card in the widest condition stays one line, her card whole and her sentence whole or in its short form; shot `alley-3c-penny-stake`. `-alleymutant pennyname` (her card's name cut, not her sentence) exists but passes at 1280x720, 1280x800 and 1920x1080, because her line always fits today: it would fail only with a longer condition name or a larger floor |
| `-finalcheck <folder>` | The Library's "Every Era" final to its epilogue (the guests' decks line now carries deck stars, not a skill number) |
| `-laddercheck <folder>` | The Champion's Ladder from its locked plaque to the top (a holder's skill is read from `Ladder.Opponent`: 1.0) |
| `-championscheck <folder> -mods <fresh scratch folder> [-championssave <file>[,<file>...]]` | The Champion's Circuit as a player meets it, on its own scratch saves: a first lap (panel, row and versus as before), a champion lap (header chip, caption, the champion decks and stars, the champion's bonus, the scene, the Scout report), a real duel won through its result (champion's first win, no prize, the CPU seat at skill 1.0), era-limited play under the Gauntlet's list, the New game help with and without the mark, a Tag Cup with a champion partner and Kit's choices unchanged, and the No Limits gate. It refuses a `-mods` that is not a fresh scratch folder (none given, one of the game's own, or one that already holds a save) and writes nothing then. Each `-championssave` file (a copy of a real save, kept outside `-mods`) is loaded through the app's load path from a copy: it gains the keys, the Recipe Book is open, and the file's SHA-256 is the same afterwards. With no `-championssave` file, its row 7 fails (nothing to load) |
| `-careercheck <folder> -mods <fresh empty folder>` | (JAK-57, 24 rows) Gus's Scorebook in the game, on its own scratch saves: a circuit win through the results path with hand-made stats (the Accomplishments row, its count-up, badges, BEST tags, the merged unlock card and its Scorebook button), a rematch's repeat pay, a real conceded duel, a live duel settled at load, a Road win, the duels that never count (a watched bracket duel, a replay, a free duel), the Locker's Titles tab and the plate title, an old save's back-fill (a fixture made by the check), and the Scorebook's two doors. Rows that record a result by hand say so. Run it with `-mute` |
| `-scorebookcheck <folder> -mods <fresh empty folder>` | (JAK-57, 12 rows) The Scorebook screen: both tabs against the engine's figures, the 14 bests and their `-`, long deck and character names cut with an ellipsis, four resolutions (1280x720 to 2560x1440) with nothing overflowing, a fresh save's empty states, the filter's counts, opening on a focus id, the keys and the pad, and an old save's "Scorebook opened" line and memory marks; row 12 (JAK-59) the challenge groups: TODAY and THIS WEEK above IN A DUEL under All only, the header's duels and DP against the engine's, each row's state against `Accomplishments.StateOf`, and "Weekly challenges start Monday" before the first Monday; row 13 (JAK-153) the economy page nets capsule deposits: a deposit that came back is neither earned nor spent, "Biggest source" is never a deposit, the held and the lost deposits are told apart, and the capsule kinds read in words (shot `economy-deposits`). Run it with `-mute` |
| `-secretscheck <folder> -mods <fresh empty folder> [-secretsmutant <name>]` | (JAK-60, rows 1-37, `DuelController.SecretsCheck.cs`) The secrets in the game, on scratch saves: 1 the seal, the Found card, the scene and the Scorebook; 2 the Found card beside an accomplishment's, a poster and a title; 3 two at once and a repeat; 4 the keepsake's words; 5 the hidden spread; 6 the F12 page, refused in a duel; 7 three window sizes; 8 two palettes; 9 and 12 the Road's and the Time Capsule's result lines; 10 the bindings after a reload; 11 real duels' context; 13 the finisher chip; 14 a turn-cap win; 15 the Scorebook's filter counts (`filterlabel`, `filterleak`); 16 what a real duel says of a circuit's last match, their deck and the choice to go second; 17 the starter and structure decks read from a loaded save, a real Locals find and Mika's hint; 18 the Concede dialog's line and a find on a losing screen; 19 the line in Save's tooltip; 20 the line at the Grading Desk; 21 the Locker's Backs tab and the Road's stand; 22 the gift recipe in the Recipe Book; 23 the words for a back and a recipe; 24 the alley's bell: there only after the finale, clear of the chalkboard's row, reached by mouse and pad, its find shown at once; 25 the three lessons played twice each, and once more on an old save; 26 Gus's Pick bought before Monday's first duel, as a pack, another pack or a box; 27 the Road's postcard on a Monday, and its card before its scene; 28 Bryony: in no list or total before her secret, her Mondays at every way into her duel, her pay and its words; 29 what the rules read: a card's first year, the shop's year, the signatures, your Extra Deck and the reports opened today; 30 the tint in the Locker's Backs tab and on your half of the mat; 31 the words for a tint and a guest, and event secrets in the Scorebook; 32 a deck's owner column never names a hidden guest you haven't beaten; 33 free play's remembered opponent is never such a guest; 34 the hidden Tag Cup before its secret: not on the map, in no tooltip, count or news, no poster, its decks' pack prices and the 104 recipes unchanged, and still off the map on a save that earned everything when its `hidden:` line names no secret or `accomplishments.txt` is missing; 35 the win that finds it: the Found card's line and its days, both scenes, its node clear of every other, Saturday refused, a real Sunday duel that costs 2, and the circuit's clear naming it once; 36 the hint on the Tournament Pack's page (only once the Weekend Cup is open, and until the secret is found), then a pack bought, a card of it played and a real Weekend Cup round won; 37 the day chip's "Won this week" line, the seventh day's find and its poster, the longest tooltip at two window sizes, and the hidden cup cleared (its scene, its poster, no recipe). Run it with `-mute`. The `-mods` folder must hold no save and not be one of the game's own. `-secretsmutant` switches one rule off and its row must fail (85 names, in the `SecretsMutants` table): row 1 `badge`, `scene`, `count`; 2 `merge`, `title`; 3 `repeat`; 4 `gusword`, `unbindkeep`; 5 `spread`; 6 `devlock`; 7 `long`, `overlap`, `smallcount`, `closecount`; 8 `paint`; 9 `roadname`; 10 `unbindsig`, `unbindbase`, `unbindvoice`; 11 `context`; 12 `capsulename`; 13 `echo`; 14 `turncap`; 15 `filterlabel`, `filterleak`; 16 `bossflag`, `theirmain`, `chosesecond`; 17 `unbindbox`, `unbindstarter`, `unbindalley`; 18 `concedenote`; 19 `savenote`; 20 `odileline`; 21 `backtab`, `backleak`; 22 `giftprice`, `giftgroup`; 23 `rewardword`; 24 `bellearly`, `bellpad`, `bellshow`; 25 `lessonagain`; 26 `pickevent`, `pickbox`; 27 `postcard`, `findearly`; 28 `guestleak`, `guestday` (all four places her day is asked), `dayversus`, `dayduel`, `daystart`, `dayboard` (one place each), `firstwin`, `neverfound`; 29 `unbindyear`, `unbindsigs`, `extradeck`, `scouted`; 30 `tinttab`; 31 `eventgroup`, `guestword`; 32 `ownerfree`, `ownertag`, `ownereditor`; 33 `freepick` (every place free play checks), `freedraw`, `freestart`, `freerematch`, `tagdraw`, `tagstart` (one place each); 34 `cupleak` (the map, the day's tooltip and the circuit's clear show the cup before its secret), `cupcount` (the results and the Scorebook count it), `unbindcups` (`HiddenCupProblems` is never called, so a cup behind no secret isn't refused); 35 `cupside` (it is drawn on the other cup's side), `cupnews` (the circuit's clear never names it), `cupword` (the Found card and the Scorebook don't mention it), `cuptwice` (a win that clears the circuit and finds the secret names it twice), `cupdays` (the Found card says Sundays whatever the calendar says), `cupthe` (the circuit's card says "the Old Timers' Night"); 36 `freshnote` (the page never hints), `freshgate` (it always does); 37 `wondays` (the chip lists no days won), `wonstale` (it lists last week's until the next duel), `tiplong` (60 more lines push the full week's tooltip off the screen). `context`, `overlap`, `smallcount`, `closecount` and `turncap` change what the check feeds in or draws, not game code. An unknown name fails the run |
| `-calendarcheck <folder> -mods <fresh empty folder> [-calendarsave <a copy of a real save>] [-weekday <mon..sun>]` | (JAK-59, rows 1-10 and 11-16) The week in the game, on scratch saves: a new save's chip, Close up and note, the Beginner Circuit's first day and the `calendar` scene; four single results spending 1 each and the day turning; Friday's Tag Night row and versus with their cost text; Wednesday's greyed rows and refused start; the cost lines of the Road and Locals; Close up (hidden at 0 spent, asks once, asks again while an event holds the day); a turn never missed through chained Rematches and a relaunch; a reload mid-day; an old save copy, read only (its SHA-256 is compared before and after); the layout at four resolutions. Rows 11-16 are Stage 2's, with each day's daily pinned to Opening Bell so they match on any seed: 11 the daily chosen at the day's start and the chip's tooltip (open, met, paid); 12 Close up's forfeit prompt with a challenge held; 13 the paying result (the "Accomplishments" row, `accomplish.day`, the card lines); 14 the Scorebook's TODAY and THIS WEEK before the first Monday and after ("14 of 20 duels"), and 14b held rows reached by results; 15 a challenge met, saved and reloaded, then paid once; 16 the day's start choosing the daily through a result and through Close up. `-calendarsave` must be a copy outside `-mods` and the game's own folders. Run it with `-mute` |
| `-daytimecheck <folder> -mods <fresh empty folder>` | (rows 0-14) The parts of the day in the game, on scratch saves: 0 the file loads and checks; 1 a day-1 Morning chip with its slot name, 4 pips and the part's pip colour, and the tooltip; 2 results through the hook into Afternoon, Evening and Late, the map's look at each (and the crossfade, sampled mid-way), Gus's intro once and a `slotturn` line; 3 the shop plate `GUS'S CARDS · <DAY> · LATE` and an `at: late` line only at Late; 4 a Friday Tag Night held past the day: `Late · running long`; 5 the first day shows no part; 6 the chip at four resolutions; 7 an old-save fixture (the original unchanged byte for byte); 8 `daytime.txt` broken in memory: the calendar chip shows, no part. Stage D2's rows 9-14 click for real, through a virtual Input System mouse (a press, then a release two frames later), on a Wednesday: 9 Late with nothing holding: `Overtime · <price> DP` shown by the band's price, the chip moved left; a first click asks ("One more time today for ... DP? It buys time, not prizes."), a press on the note's empty left part disarms, a click on `Sure?` buys (DP down by the price, `calendarot` written, the chip at 5 pips and `Late · overtime`); 10 Overtime refused on the first day, in the Morning, and on a Friday with Tag Night started in the Evening and holding the Late (the button hidden, the chip's tooltip says "Overtime waits until ... lets go", nothing bought); 11 Close up after Overtime with Last call unbought: real clicks ask, a press on the note's left disarms, the prompt reads "Gus's last call goes with it. Your overtime goes with it.", a click on `Sure?` turns the day with the DP unchanged by it, the day-time back to 4 and no `calendarot` line; 12 a reload after buying keeps the day, the time, `calendarot` and the 5-pip chip; 13 Tag Night cleared at time 4: the day turns at once and Overtime is not offered; 14 at four window sizes, each on a fresh Late: Overtime shown (the chip moved left, the question armed), then bought by a real click (5 pips, `Late · overtime`), nothing over or wrapped. Never takes First Light. Run it with `-mute` |
| `-lastcallcheck <folder> -mods <fresh empty folder>` | (JAK-67, rows 0-7) Gus's Last call in the shop, on a scratch save on fixture days (day 3, the weekday set in code and never saved): 0 the file's rule, kinds and the calendar; 1 before Late (and in the Morning) the footer `Gus does a last call before closing.` and no row; 2 at Late the row first in `TODAY AT GUS'S` with its `LAST CALL` tag, Gus's line, the price over the shop's struck one and the Pick's row beneath; 3 each of the five kinds forced through `CampaignState.DebugLastCall` (the real candidate and price code; Last TP on a Saturday, beside the counter's 5): its row (a screenshot), the question, the buy (DP down by the price under the kind's ledger sink and no other, copies added with `Paid` summing to it), the opening screens (a bag names no set until each pack opens), `Bought`, a second buy refused; 4 too little DP (the button off, its reason in the tooltip), a saved price that no longer matches (`Gone for today`), a 4th identical copy sold on arrival, and leaving the opening midway (everything already yours, once); 5 a reload (bought stays bought, an unbought deal is the same deal, the day's own deal after Close up); 6 the row at 1280x720, 1600x900, 1920x1080 and 2560x1440 with a long Box end title, nothing over or wrapped; 7 no set's price was written. Screenshots `lastcall-*.png` in the folder. Logs `lastcall check: ok` / `FAIL` lines and `lastcall check: done (N ok, M FAIL)`. Run it with `-mute` |
| `-weekendcheck <folder> -mods <fresh empty folder>` | (JAK-68) Gus's Weekend Cup on a fresh save. Rows 0-16 are D3's, through the real result branch, the turn and the load: 0 `weekend.txt` loads and the two events merge (cost 3 Saturday, 2 Sunday); 1 a save before the Rookie Cup on a Saturday: no cup, no room, no scene; 2 the cup's first Saturday plays the `weekend` scene once; 3 entering the Beginner room (DP down by the fee under `weekend.entry`, round 1 paired); 4 the rounds hold Saturday from entry (no Overtime at Late) and Close up warns; 5 a draw replayed, then a win, a loss and a win (standings, into the top four, the pay, two packs owed, the note's line); 6 Sunday: the semi won, the final lost 1-2, 2nd and the difference, the board; 7 Monday's turn says the packs are still at the counter and Collect opens them at price 0, every copy selling for 0; 8 week 2, Close up on Saturday with the rounds unplayed through real clicks (the warning, then the forfeit line in the next note); 9 week 3, Overtime bought first, then the cup entered (it holds, the day-time stays 5); 10 the Midnight Open entered on Saturday Late beside the cup; 11 two events holding the day: the cup's warning is still there; 12 a quit mid-round and a relaunch through the real load path (`liveduel weekend 0`): a lost, unplayed round, no time spent; 13 the Weekend Table offered and met by a Saturday cup win; 14 the board, newest first; 15 `weekend.txt` broken in memory: no cup, the calendar chip stays; 16 an old-save fixture without weekend lines (nothing owed, the file byte for byte). The `E3` rows (`DuelController.WeekendCheck.Screens.cs`) look at each state of the screen at 1280x720, 1600x900, 1920x1080 and 2560x1440 with a screenshot each and click for real through a virtual Input System mouse (a press, then a release two frames later): the strip's button on Saturday and Friday's tooltip line, the too-early save, the Enter tab by a real click of the button, Enter blocked (too little DP, Sunday), the cost line in the warning colour with 1 time left, Enter by a real click (DP down, the Rounds tab), rounds 1 to 3 (the standings reordered with the arrows, the situation line, the cut line), the top four's tree on Saturday and its switch, Sunday's semi and final (Collect beside Duel), prize packs waiting (Collect primary, a real click, the opening), a 1-2 finish with a concession (no pack: `needs all three rounds played`), Close up on Saturday with rounds unplayed, a 3-0 sweep, Close up on Sunday mid-cut, the Board's three weeks, and the deck editor's lock (the notice on open, Save and Delete refused, Save as new works). Screenshots `weekend-NN-<name>.png` in the folder. Logs `weekend check: ok` / `FAIL` lines and `weekend check: done (N ok, M FAIL)`. Run it with `-mute` |
| `-firstlightcheck <folder> -mods <fresh empty folder>` | (rows 0-10) First Light's toss and the Midnight Open's Late gate, on a scratch save, with real toss screens (each duel conceded): an alley table in the Morning gets the normal coin; a Morning circuit match says `FIRST LIGHT`, `calendarfl` is written at the screen and Go first starts you; after a concession a second Morning match gets a normal coin; the next Morning again, with Go second; an Afternoon toss shows the missed line once a day; the first day gets none; a Morning Rematch from the board; the chalkboard's Open row greyed `Late only · in 3 time` in the Morning and Enter refused; at Late the dialog reads "Takes 1 of ..." and Enter works; a running Open resumes the next Morning; an old-save fixture with the Open running loads. Run it with `-mute` |
| `-pickcheck <folder> -mods <fresh empty folder> [-weekday <mon..sun>]` | (JAK-59) The shop's day things, with the weekday set in code (never saved). Friday: the plate `GUS'S CARDS · FRIDAY`, `TODAY AT GUS'S` first with the Pick's reason and "15% off · 10 left at Gus's price", the Pick's set once, the Saturday teaser; each buy path's charge read from the ledger (`packs.pick` and the set's sink): Buy, Another, the keyboard's question, Buy 5 across the 10th pack, a box at full price, Find in packs. Saturday: the Tournament Pack row, five bought and opened, a sixth refused, also after a reload. Sunday: no product, no teaser. The layout at four resolutions. Run it with `-mute` |
| `-pickercheck <folder> -mods <fresh empty folder> [-pickersave <a copy of a save>] [-pickerwatchdog <seconds>]` | (JAK-72, stage P1) The Picker (`Picker.cs`) on the campaign page's YOUR DECK box and on the versus page's deck line, on its own scratch saves with a test mouse, keyboard and gamepad: the rows and groups, the current deck ticked and in view, search above 12 rows (and Esc clearing it first), the keys (Up/Down and their hold repeat, Tab, Ctrl+arrows, Page keys, Home/End, F2) and the pad (d-pad, LB/RB, LT/RT, A, B, View), one wheel notch a row, a click outside closing it, nothing under it acting while it is open (including Enter with Duel! selected), the `<` `>` arrows stepping in the Picker's order, a loaner pick, the ladder's own-decks list, a 150-row list opening within 100 ms, text overflow, and the layout at 1280x720, 1280x800 and 1920x1080. Then the Recipe Book: the NEW group on top, the order switch (buttons, O, F2, View on the pad), the book opening on the first recipe not opened yet in every order, Import .ydk in the header, an old save loaded and stamped, and shots in Newest at both sizes. Stage P2 (JAK-73) adds the rows named "P2..." (about 71 ok in all): the Free Duel's duelist and deck Pickers for both sides (MET and EVERYONE ELSE, You first on the left side only, a pick setting the duelist and their first deck, Esc and a click outside changing nothing, the deck list's THEIR DECKS and ALL DECKS, the open time), the dev panel's matchup arrows still stepping, the tag setup's seats (the Picker drawn in front of the setup's canvas, You in the first seat only), the editor's bot test boxes and its Seen in duels chip (a pick, the tick on reopening, the pad's RB moving the Picker and not the results under it, closing the editor shutting its own Pickers and leaving another screen's open), the Tag Cup partner (one group A to Z, a pick saved, a save that never chose a partner ticking the partner the cup shows), Orvel's stake (cheapest first, a pick stakes it, the `stake<` and `stake>` hooks still step), the recipe Picker on the check's own save (a cold open within 150 ms and a warm one within 100 ms; cold opens measure about 90 to 110 ms), the footer at full size in the keyboard's and the pad's words, and every P2 Picker on screen with rows 44 apart at the three sizes. Debug hooks added: `Picker.DebugCursorEnabled`, `Picker.DebugSecondOnScreen`, `Picker.DebugTitle` and `Picker.DebugFooterWidths`, and per screen the `Debug...BoxOnScreen` and `DebugOpen...Picker` hooks (`DebugFreeBoxOnScreen`, `DebugBoxOnScreen` and `DebugOpenPicker` on the tag setup, `DebugPartnerBoxOnScreen`, `DebugOpponentBoxOnScreen`, `DebugSeenDuelBoxOnScreen`). It writes only to `-mods` and puts back the PlayerPrefs and window size it changes. `-mods` must be a fresh empty folder (the check refuses a folder that holds a save or is a game's own). `-pickersave` takes a COPY of a save, outside `-mods` and the game's own folders, never the real one: the check copies it into its own `-mods`, loads it, logs the Recipe Book's groups and stamps for it, and compares the save written at load with the copy. `-pickerwatchdog` shortens the limit after which the check quits (600 seconds by default, as the code has it; this said 300). Run it with `-mute` |
| `-roadcheck <folder> -mods <empty folder>` | The Borrowed Road as a player meets it, on its own scratch saves at 1280x720: the hub shut before the Gauntlet (the same with the Road's data gone, to the pixel: the map's breathing halo is held still for the captures, JAK-117; `-roadmutant halo` and `-roadmutant mark` each put a difference on the hub and fail that row), the invite, the rank picker, the offer, the fare paid once, a reload mid-run, real duels (a loss and a win), the swap and boon, the champion, Kit, the first clear's keepsake and the Album's Road page (filled, and still filled after a reload), a second clear (no second copy), forfeit, the bus, the stand, an equipped back and tint in a duel, a live road duel settled as a strike, the Pilot's Log, and no DP moved but fares and the bus. Rows that set a result through `RoadPlay.RecordDuel` say so |
| `-roadsaveclear <folder> -mods <scratch copy> [-roadopen]` | A first rank-0 clear on a copy of a real save. The Road open, the invite if due, a run started (the fare or the spare seat) and driven to Kit through `RoadPlay.RecordDuel` (not real duels), the keepsake `road:0` and its Album pocket, saved, reloaded, checked again, and the DP change (only the fare). It refuses the game's own mods folder (anything under `~/Library/Application Support`, the editor's `mods/`, no `-mods` at all) and a folder with no `save/profile.txt`. `-roadopen` opens the Library on the copy when the save hadn't cleared the Gauntlet. Copy the save and decks into a fresh folder first |
| `-capsulecheck <folder> -mods <fresh empty folder> [-capsulemutant <name>]` | Gus's Time Capsule as a player meets it, on a scratch save with a fixture vault written into its own `-mods` folder (no file under `campaign/` changes): the shut mode, the tab, the boxes, the shelf, paying, the packs, the build, five rounds, Leave, a 5-0 pin, the wall and frames, the cover. The pay (JAK-153) rows: 5c the shelf's labels name the seat and the deposit, its house rules say how it pays, and its pay table is the tape's own (shot `shelf`); 6c the confirm names the total taken now (seat plus deposit) on its line and its Pay button (shot `confirm`), and 6 takes both once (`capsule.entry`, `capsule.deposit`); 10p a conceded loss is stored as C and pays nothing (shot `loss-result`); 11p a round left by a reload pays nothing (shot `left-result`); 11c the seat card marks both "conceded" and the record's dots C; 12p a played win pays the table's win as it lands (shot `win-result`); 14p the finish of CCWWW pays round 5, three fifths of the finish bonus, no prize and the deposit back (shot `end`); 16p the free seat's shelf holds no deposit and its table is what each record pays at the finish (shot `free-shelf`); 16w its Leave says it pays nothing; 16t the tape picker shows "free seat, no deposit" for Tape 0 when the free seat applies (shot `free-tape-picker`); 16c Leave with round 5 still live settles it as a C and finishes the capsule: the confirm, Gus's line and the status say what the finish paid, on the free seat, a paid one and one with no deposit (shots `leave-live-free`, `leave-live-paid`, `leave-live-nodeposit`); 16s a paid sitting nobody can sit at: the seat card, Leave and Gus's line say the deposit comes back, and it does (shot `leave-stranded`); Gus's Leave line is h3 only where a paid seat loses its deposit (h3f, h3n, h3l otherwise); 16b Leave on a paid seat after a win warns the deposit is lost (the amount) and the round pay is kept, then takes nothing back (shot `leave-armed`); 17p a 5-0's finish pays the full bonus, both prizes and the deposit back (shot `end-pin`); 18 and W9 count every capsule ledger kind against the table (`SittingPay`). Every number the screens show is checked against the result's `RoundPay`, `FinishPay`, `PrizePay` and `DepositBack`. `-capsulemutant` switches one rule off so its row must fail: `count`, `nopay`, `shelf`, `left`, `quit`, `wall:noarm`, `wall:list`, `ed:offlist`, `ed:illegal`, `ed:libwrite`, `ed:leak`, `ed:legend` (E16), `ed:sidepill` (E17), `ed:hint` (E18), `ed:band` (E19), `ed:sidezone` (E20), `ed:clear` (E21), `ed:tips` (E22), `ed:star` (E23), `ed:line` (E24), `ed:scope` (E25). E16 to E20 (JAK-123) hold the capsule editor beside the ordinary one with the same deck: no Side Deck or favorite in the pad's hint line, X only says why, no archetype hint, the charts and problems block moved up into the Side Deck's band (shots `editor-ordinary`, `editor-deck`), no drop there. E21 to E24: Clear deck's question (shot `editor-clear`) and Sort's and Clear's tooltips name no Side Deck, no star from your own favorites on the pile (shot `editor-stars`), and a throw on opening or closing leaves no hint line behind. E25: a search that finds nothing says "Looking in: Your pile." (shot `editor-nomatch`) |
| `-padcheck <folder> -mods <fresh empty folder> -padrows capsule` | Gus's back room on the pad, rows G1 to G12 (the views, A, B and Y), with the same fixture vault. Runs only these rows and row 99 |
| `-padcheck <folder> -mods <fresh empty folder> -padrows reveal [-padmutant p:<name>]` | The summon form by the test gamepad (JAK-119, rows P1 to P9, `DuelController.PadCheck.Reveal.cs`), in the Highlight style, on staged free duels (Cyber Jar flipped, three monsters to summon). Every move is a real press. P1 the frame starts on the first row and the D-pad never leaves the form, and the hint strip starts with the form's words (A choose, X confirm, B back); P2 A flips a position switch; P3 A on a chip, the D-pad to a "Move here" zone, A moves it, and B closes a pending move only (the strip's B says "cancel move" meanwhile); P4 X confirms (one plan completed, no prompt drawn); P5 Start on the form pauses and confirms nothing, and Start again resumes (only X confirms); P6 Y reads a card and B closes the reader with the form still up; P7 during the tray's fan (the form not drawn yet) X confirms nothing and Start pauses as it does today; P8 the same staged duel by mouse and by pad gives byte-equal `ResponseLog`s; P9 the Cursor style reaches every target of the form. Runs only these rows and row 99; this part runs only when asked for. `-padmutant` takes `p:noflip` (P2 and P8: the pad's A does not flip), `p:noconfirm` (P4: X does not confirm), `p:blindconfirm` (P7: X confirms a form that is not drawn yet), `p:startconfirm` (P5: Start confirms the form) and `p:oldlegend` (P1 and P3: the strip has any dialog's words). Each is on for the pad rounds only: the mouse round, P8's reference, runs with none. Shot `reveal-pad-<w>x<h>.png` |
| `-revealcheck <folder> -mods <fresh empty folder> [-revealrows tray\|form\|look\|use\|pace\|watch] [-revealmutant <name>]` | The Cyber Jar reveal tray and the one-screen summon form (JAK-119, JAK-129, JAK-130, `DuelController.RevealCheck.cs`; the tray and form are `BoardView.Tray.cs`). Staged duels, no card pictures. `-revealrows` picks a part, or several with commas; with none, all but `watch` run. `tray` (Normal speed): T1 your tray after your message 30 (five faces in reveal order, inside the field and clear of the plates, hand, piles and chain panel at 1280x720, 1280x800 and 1920x1080; text at least the floor; the log line); T2 their tray does not exist on any frame before their message 30 plays, then shows their five; T3 each card's tag follows its fate (summoned, set, to hand, to Graveyard), predicted tags are marked, and a card leaves the tray when its move plays; T4 the tray stays until the link has resolved, then goes in time, none is left at the next prompt, and clearing the effects queue and redrawing the trays (a replay jump's last two steps, not a real jump) leaves no stale tray; T5 a predicted tag waits until its card has landed. `form` (fast): F1 three monsters: the form at the first prompt, no zone highlight, no position dialog, switches on face-up Attack; F2 flip a switch, move a monster, Confirm: the board, the six answers in the `ResponseLog` and `PlansCompleted` 1, no prompt after Confirm; F3 0, 1 and 5 summonable monsters (none: tray only; five: all inside the field at the three sizes); F4 more monsters than zones: the counter, Confirm off until exactly N are in, only predicted fates tagged, the others end in the Graveyard; F5 a dropped plan (the codes made wrong before Confirm): the log line, today's prompts with the zone banner, the banner hidden while you check the field, the duel goes on; F6 Soul Charge (no reveal: the form is its own tray) and Morphing Jar #2 (rows with no switch); F7 the same duel by the form and by clicks ends on the same board; F8 leaving mid-form (a concession, a new duel over it) leaves nothing of the form and a Confirm then sends nothing; F9 the column cap: 1 to 5 columns fit, 6 or more draws no form. `look` (fast): F10 Scapegoat: one form for its four tokens, each column says "Defense" and that word takes the pointer, the ghosts lie sideways, no plain zone prompt for the tokens, and they land in the zones chosen; F11 names on two lines at most, cut with "…", never under the floor; F12 "Swap" is clear of the ghost's name and ATK/DEF line; F13 every form tooltip opens under a real pointer and covers no other switch or chip, nor Confirm (Cyber Jar's form and Scapegoat's), and with a move pending no part of the form opens one (also checked in part `form`, on F4's form); F14 the plain zone banner is as wide as its words need and clear of the opponent's plate, with a short and a long title. `use`: F15 the window resized with a move pending keeps the move; F16 Confirm clicked twice sends one plan; F17 clicks during the fan answer nothing, and a card menu opened then closes when the form appears (Normal speed); F18 the menu over the form and back, then a new duel with nothing of the form left; F19 Settings over the form keeps the form and the pending move; T6 a 20-card tray (the check makes the message), every card within the pointer's reach. `pace` (Normal speed, then Reduced motion): C1 after Confirm each summon lands at least 0.4 s after the one before, the hand cards leave the tray, message 36 plays the riffle and the log says "Face-down monsters are shuffled"; with Reduced motion none of the motion and the same end state; C2 their summons leave their tray one at a time and the add line names their two cards. `watch` is the observation run (case A your Flip Summon, case B their attack on your set Jar, filmed at Normal speed: `reveal-*.png`), not rows. Rows that measure layout run at the three sizes. macOS can give a smaller window than was asked for: the row then names the real size and says the other was not reached, but it does not fail for that, and shot names carry the real size. The window, Reduced motion and the speed are put back on every exit path; nothing is saved. Shots `reveal-tray-you\|them\|20-<w>x<h>.png`, `reveal-form-3\|5\|select\|some\|soulcharge\|morphingjar2\|tokens-<w>x<h>.png`, `reveal-swap-set\|defense-<w>x<h>.png`, `reveal-tip-<w>x<h>.png`, `reveal-tip-token-<w>x<h>.png`, `reveal-zone-<w>x<h>.png`, `reveal-zone-long-<w>x<h>.png`, and `reveal-fan\|fan-after\|settings-over-form-1280x720.png`. `-revealmutant` breaks one thing on purpose (see [Reveal check switches](#reveal-check-switches)) |
| `-themecheck <folder> [-palettemutant <name>]` | The shell screens in all four UI themes: Main Street and the Back Alley, in Classic and in Ink black (JAK-214). It also runs the palette rows ([below](#palette-rows-in--themecheck-and--hovercheck)). No story scene may be open over a screen it shoots (its own row, JAK-201; the Road's invite is held back). With no pictures it also audits the card faces on its screens (below) |
| `-hovercheck <folder> [-palettemutant <name>]` | The hover rows `-layoutcheck` ends with, on their own: a test mouse, keyboard and press on built buttons in all four themes, then buttons repainting as the palette changes |
| `-musiccheck <folder>` | (20 steps) The duel music, including a real boss duel to the end (run it with `-mute`) |
| `-soundcheck <folder>` | (51 steps) The sound groups and Settings sliders (mouse, `<` `>`, keys, pad), the old-settings conversion, hover, the pause (the duel theme at half volume under Settings from the gear), the background fade, moves and chains, a real duel's LP ticks, turn chimes and climbing chains (it counts the "phase" ticks but needs none: a duel need not have a Battle Phase banner or a pulse; JAK-95), the coin, the draw game, packs and grading, tuning to the music, the voices, the limiter on a final blow's pile-up, a simulated output-device change. Run it with `-mute` and `-mods <empty folder>`: `-mute` zeroes the output after the limiter, so the check still reads real levels |
| `-climbcheck <folder>` | (22 steps) The climb's screens: the billed final on a row and its versus, rematch pay on rows and results, deck stars on circuit and Tag Cup rows, guests and the Recipe Book, a recipe kept from before a swap, "You already own every card in it.", the starter ribbon. Deck-star lines must be whole (no "…"). Also runs as the last part of `-campaigncheck` |
| `-stylecheck <folder>` | Card art styles; run twice to check the choices are kept |
| `-searchcheck <folder>` | The deck editor's card search (92 lines, the text rule on each shot): chips, pickers, More filters, scopes; exact words first (`destroy all` puts Dark Hole and Raigeki on the first page), the chip showing what was typed, the real count and the "first 2,000" page label, the "No cards match" note with Clear all (it keeps the scope), an empty Favorites' own note. JAK-88 rows: S2-7 (the three help lines at 7:1 or more against their panel, the same words in free play and the campaign) and S2-10 (every caption under a campaign result is "own N" or "not owned", or the list's own verdict) |
| `-padcheck <folder> -mods <fresh empty folder> [-padwatchdog <seconds>] [-padrows <part>] [-padmutant <name>]` | (JAK-74 stage C1, JAK-75 stage C2, JAK-76 stage C3, JAK-97 and JAK-77 stage C4c, JAK-87 stage 1, JAK-88 stage 2, JAK-116 rows F1 to F6, 230 rows: 1 to 98 and 100 to 109 with their sub-rows, X1-X13, S1-S12, M1-M15, A1-A16, F1-F6 and a last row 99, `DuelController.PadCheck.cs`; the board's rows 49 to 73 are in `DuelController.PadCheck.Board.cs`, the editor's rows 74 to 98 and S1-12 to S1-16 in `DuelController.PadCheck.Editor.cs`, the marker's rows 100 to 109 in `DuelController.PadCheck.Marker.cs` and the board rows, and C4c's rows in `DuelController.PadCheck.Core.cs`, `.Scenes.cs`, `.Campaign.cs` and `.Album.cs`) The controller's Highlight style (`PadFocus`), through a test gamepad, mouse and keyboard. Rows 1-7: the style's default (Highlight since C2; a check run's is Cursor) and the Settings rows, the Cursor style unchanged (the D-pad jumps by Snap, the stick moves the pointer, no frame), the menu (the frame moves item to item by D-pad and stick, A acts, B goes back), Settings (Left and Right step a value both ways, a volume 5%, the focus kept across `Refresh`), the mouse hiding the frame and the D-pad bringing it back on the same item, the L3 Switch style button, held (a click does nothing), both ways with the hints following, and the hint words for Xbox, PlayStation and Nintendo. Rows 8-15 and 34, on a test panel of the check's own: the hold repeat (0.40 s, then 10 a second, 20 a second after 1.2 s in a list of 40 or more), edges stopping and only a small zone wrapping on a fresh press, `CanFocus` narrowing, zone links, auto-scroll, a screen rebuilt under the focus, a modal trapping the focus and giving it back, the diamond marker, and reduced motion. Row 16: the UI's selection, with each of its two guards (the UI's navigation off on a pad frame, the selection cleared while the pad drives) tested alone (A presses only the framed item, the D-pad never moves a hidden selection, a text field keeps it, Enter after the keyboard is used). Row 17: the deck editor is a Highlight screen (the frame and the marker on its first result, no pointer, its own hints; before C3 it was the pointer fallback, and the Cursor style's Snap in the editor is row 94). Row 32: a screen that names nothing falls back to the pointer, with the hint line saying so (a test panel the check names a Pointer screen; row 32 was the Replays list before C4c and the duel board before C2). Row 18: screenshots at 1920x1080 and 1280x800 that name the item the frame is on (the second option, the third row) and show it fitting by 10 px a side; rows 4 and 13 assert the same literal 10 px (8 px before JAK-97). Rows 19 and 20: old saved buttons load (Switch style gets a free button) and the check never writes `pad.style`, `pad.names` or the button keys. Rows 21-26: the campaign screen (the focus starts on the next-up Duel, survives the screen redrawing, LB and RB switch the district tabs), a Picker driven by the stick (kind `Own`, B closes it and the focus goes back to its box), the Tag Cup partner's deck stepper, and the versus page (starts on Duel!, the deck arrows reachable, the focus kept across the rebuild). Rows 27-31 and 33: a story scene (A shows the next line once a press, B skips), a results count-up (A finishes it and clicks nothing), the shop and the Recipe Book (the stick steps the list, its edge sends the frame out to the buttons around it and back in), `KeyConfirm` over the shop, and B on the pause menu going back to the duel. Rows 35-40: the right stick scrolling the list the focus is in, an A held across a screen change clicking nothing (each of its two guards alone), one of frame, diamond and pointer at a time, keyboard Enter after the pad, the cost of a held direction (a frame under 50 ms, `PadFocus` at most 15 ms in any frame and 1 ms on average), and the first A after the mouse choosing in a Picker. Row 41: the reachability tour, which walks every screen the frame covers, walks every list's own highlight through its marked rows, and fails on any click target the pad cannot reach (menu, Settings, campaign, versus, results, shop, Recipe Book, a Picker, About, Import, Scorebook, Card Trader with and without cards, Moth's van, Grading Desk, Special Guests, an unlock card, a bracket). Rows 42-45: an empty Picker (A runs its action), the Album as an `Own` screen (row 43: its own hints, with the menu in them; they said "Pointer used here" before C4c), a marked 60-row `ArrowNav` list held at 20 a second, and B on Settings while a button is being bound binding it and not closing Settings (Settings' own guard and `PadFocus`'s guard, each alone). Rows 46-48 and 99: the saved style and names read back in a real run (Persist on for that row, junk reading as Highlight and Auto, then the keys as they were); the pad unplugged with the frame up leaving exactly one of frame, diamond and mouse pointer, and the first press after plugging back bringing the frame back; a near-diagonal stick counting as no direction (one axis must be at least 1.5 times the other), so it changes no Settings value; and last, row 99: the window the check leaves equals the one it started with, and the saved size keys too. Rows 49-73 (C2, the duel board; they run after row 17): one staged duel (fixed seed and decks, the opponent first, Chain prompts On) is played three times through the real input path, by mouse at 1280x720, by the test gamepad at 1280x720 and by the test gamepad at 1920x1080, and row 63 requires the three `ResponseLog`s to match byte for byte (one whole turn, 51 responses). The rows cover: the start on a playable hand card (49); a target selection never landing on an illegal card (50); A opening a card's actions with the focus on the first and B going back to the card (51); a redraw that recreates every card keeping the focus by key (52); a focused card that leaves handing the focus to its zone's nearest card (53); the marker at the lower right (54); the Cursor style unchanged on the board (55); the saved style read as nothing, Cursor, Highlight or junk, with no prefs touched (56); the Read card binding and R3 opening and closing the reader (57); dialogs (58: the phase bar by B with nothing open (58a; it was Y before JAK-116), Concede starting on Keep playing, a staged yes/no starting on Yes, the effect tabs by LB and RB); a zone choice reaching only the legal empty zones (59); roaming in a CPU-vs-CPU duel through redraws, and a chain prompt taking the focus (60); a four-bot tag duel reached card by card (61); the hint strip clear of the hand and the decision list (62); the mouse hiding the frame mid-decision and the pad unplugged (64); the board screenshots (65, `pad-board-*.png`); checking the field by the dialog's ▼ and by RT held, where A and X click nothing (66, 67); A or X held while the D-pad moves, which must not drag (68); an 18-card hand where A acts on the framed card 18 times of 18 (69); a card's menu with nothing asked, B back to the card (70); a pile picker and a pile viewer (71); the board's per-frame pad path allocating 0 bytes, also with a focus request pending, measured as the growth of `Profiler.GetMonoUsedSizeLong` over 5000 calls with the garbage collector off (the median of five tries, proved on a 64-byte probe), because `GC.GetAllocatedBytesForCurrentThread` reads 0 in this Mono (72); and watching a replay (73). Rows 74-98 (C3, the deck editor; they run after row 73 and before row 99, in the Highlight style with the test gamepad, mouse and keyboard, in free play and in the campaign's editor): the editor as a Highlight screen with the frame, the marker, the first result and no white ring (74); A adding a result, X adding to the Side, Y the favourite (75, 76a, 76b); A taking a copy out, including "Remove one" with two copies (77, 77b); X moving a copy Main to Side and back (78); Start opening the Deck menu, and a Picker over the editor keeping its own hint words (79, 79b); the refusals by pad giving the keys' words: the third copy, a ban list's limit (a warning text in the editor, so pad and keys must give the same text), a full section, a card you do not own in the campaign (80a, 80b, 81, 82); RB repaging and a refilter keeping the frame by key (83); Sort and Clear (84a, 84b); where the frame lands when the framed copy leaves, case by case (85); LT, RT and the empty grids (86); the marker (87); the left panel following the frame, and the right stick scrolling the card text once (88, 88b); R3 reading and B closing (89); the unsaved-changes question, starting on Cancel, trapping the frame, also stacked over the Decks list, from the name menu, and woken by the pad after the mouse opened it (90, 90b, 90c, 90d); B out of every panel the editor opens, by name (91: the question, Save's bar, Save as, the name menu, the ban list menu, the reading view, the Decks list, Test hand, More, the Deck menu, the bot test's Picker, the recipe Picker, and Find in packs (`editor.find`, the frame), the Card Trader's question and the shop's question over it, and the Album (`Own`): none is a pointer panel since C4c), Test hand's own B (91b), and Y, RB and View doing nothing under a panel (91c); the reachability tour over the top bar, search, left panel and middle (92); a text field taking the keyboard, typed text refiltering, the frame kept (93); the Cursor style unchanged in the editor (94); the pad unplugged and the mouse moving, the frame hiding and coming back on the same card (95a, 95b); allocation, bytes a call, exact measure as row 72 (the frame at rest, held at an edge, a step inside Results and inside the Deck, all 0; the editor's detail redraw on record) (96); the same deck built by mouse and by pad saving the same `.ydk` bytes (97); and the hint strip clear of both grids and the top bar at 1280x720 and 1920x1080, with `pad-editor-*.png` shots (98). Rows S1-12 to S1-16 (JAK-87 stage 1, the new top bar, run after row 98): every bar item's pad key is `t:<id>` and the same in both modes, the dimmed free-play buttons and the ▼ menus' off rows are no items (12a); the D-pad along each bar row (12b); every bar button's job by pad, A then B (12c, 16 buttons); the Import / Export menu, the name menu, the label dialog and the Delete and Clear questions trapping the frame, B giving it back to the opener, the questions starting on Cancel (13); Y, LB, RB, View and Start doing nothing under each of them (14); the name menu's off rows (15); and Right held along a bar row stopping at its end, a fresh press leaving the bar (16). Shot: `redesign-pad-bar-<w>x<h>.png`. Rows S2-2, S2-2b and S2-14 (JAK-88 stage 2): the D-pad from Main's last row landing in Extra on the tile nearest in x, and back (S2-2); the frame's landing across sections after the last copy of one goes (S2-2b); only the last input's hints, the help lines and keys line after the mouse, the pad's line after a pad press (S2-14); and Review H (after a list is picked from the "No ban list ▼" label, the frame is on `t:banlist`, not on the label, which no longer acts). `-padrows editor` runs only row 17, the editor rows and row 99 (and the K rows, below). `-padmutant <name>` (only with `-padcheck`) switches one editor behaviour off through `DeckEditor.DebugMutant` (39 runtime switches, one per run, plus `keepframe` and `stickboth` in `PadFocus`; the names are in `DeckEditor.Pad.cs`; it also takes the bar's names, see "Deck editor check switches" below), to show the rows that must fail do. Row 56 injects the saved value through `PadSettings.DebugSavedStyle`, so it reads and writes no prefs. Rows K1-K7 (C4a, `DuelController.PadCheck.Keyboard.cs`, run after the editor rows and before row 99, also under `-padrows editor`): the on-screen keyboard opened by X on a Picker and A on the deck name, its panel (1000 x 430, 41 keys of 88 x 72, labels fitting) inside the window at 1280x720, 1280x800 and 1920x1080, typing b, u, r by D-pad and A filtering the Picker like `-pickercheck` row 4 and X restoring it, B cancelling and Start committing with the frame back by its key, the caret, Shift and Y, nothing under it acting, and the Cursor style unchanged; `-padmutant nokeyboard` fails 8 of them (`-padmutant nomodal` fails none: `Picker.AnyOpen` is a second guard behind `PadFocus.Consumed`). Row 93 now covers A opening the keyboard on the editor's search. Rows 100-109 (JAK-97, the marker; 100 to 104 run after row 16, 105 to 109 in the board rows): the pad frame is the white double frame, five bands and `PadFocus.Border` 10, with the diamond still gold and only on the marker kind (100); the contrast of the white lines against the dark edges (101); the rendered pixels, snapped, at three window sizes (102); the list highlights wearing the same frame (103); the empty zone frames neutral on both sides, whatever the mat (104); "Place here" still gold (105); the "Pick" tags on legal cards (106); a multi-pick reading "✓ Picked" and the decision rows' "✓ " (107); Reduced motion holding the frame's lines and the pick glow still (108); and a picked decision row losing no line (109). `-padmutant` also takes the marker's names, each failing the row after it: `goldframe` and `whitediamond` (100), `noedge` (101), `nolines` and `nosnap` (102), `oldmark` (103), `goldzones` (104), `neutralplace` (105), `notags` (106), `oldpicked` (107), `pulsemotion` (108) and `notickroom` (109). Rows X1-X13, S1-S12, M1-M15 and A1-A16 (C4c, JAK-77; spec E.10.7; they run after the K rows and before row 99, in the Highlight style with the test gamepad, no card pictures; a part's rows build a campaign on the scratch `-mods` when it has none, and the Campaign rows copy the scratch save first and put it back, so the Album's rows find it as it was). X (Core, `DuelController.PadCheck.Core.cs`) is the machinery the other parts stand on: screens that name themselves, a throwing or destroyed source, and the order (X1); the shop's question, a pack opening and Done over the deck editor resolving as `list:Shop` (X2); a list screen's own panel taking the frame, with a 2-frame gap in the list's reads not flipping it (X3); ArrowNav standing down on a Frame screen (X4); `PadHoverStop` boxes as items that show their tip, also inside a ScrollRect (X5); the left stick on an `Own` screen, a tap one move and a hold repeating (X6); the Card Trader's search field by D-pad and keyboard (X7); the lifted tour giving row 41's lines (X8); the resolver allocating 0 bytes with three sources registered (X9); a Picker and the menu over the shop not changing its screen (X10); the Grading Desk's special order with its keyboard and B one level at a time (X11); the slab reveal, where B stays and A finishes (X12); Moth's van's Sell spares (X13). S (Scenes, `.Scenes.cs`): the won toss (S1) and the lost toss (S2), Free Duel (S3), the lessons list (S4), the first-duel offer and a lesson's result (S5), the scout report on its own (S6), B on the versus page and the guests closing the scouting panel first (S7), Tag Duel setup (S8), Replays with LB / RB paging and the code field's keyboard (S9), "Preparing the lesson" (S10), shots (S11) and the unused buttons taken, so none reaches `DuelController` (S12). M (Campaign, `.Campaign.cs`): New game (M1), the Locker (M2), Gus's bounty board and a bond trade (M3), B on the hub opening the menu (M4), Kit's bus with its tabs, keyboard and B step by step (M5), a road result (M6), the Weekend Cup (M7), the tooltip stops (calendar chip, OPP. WINS: M8; at 1280x800 the off-day line and the late gates: M12), shots (M9), the Cursor style's B on the Weekend Cup going Back (M10), the hub's tour with no panel up (M11), unused buttons taken (M13), the Locker's scroll kept across a redraw (M14) and the day's note over the Locker (M15). A (Album, `.Album.cs`): the Album as an `Own` screen with its hints (A1), the Start menu and its rows (A2), Search from the menu opening the keyboard (A3), Theme and Set (A4), the left stick (A5), Put on front page from the menu (A6), Last and First page (A7), the Album over the deck editor (A8), Find in packs in the editor and the Trader's question (A9, A10), shots (A11), one highlight under the menu and the keyboard (A12, A13), the set box's suggestions by pad (A14), keyboard-only play in the Highlight style (A15) and Theme picking once (A16). `-padrows <part>` takes `editor`, `core`, `scenes`, `campaign`, `album` or `board`; a part alone runs only its rows (the editor: row 17, the editor rows and the K rows; `board`: rows 49 to 73 and F1 to F4, the quick run for the `fb:` mutants) and then row 99. A missing or unknown value is refused with a `pad check: FAIL refused: -padrows <value> names no rows (editor, core, scenes, campaign, album or board)` line, and the app quits. `-padmutant` also takes each part's names (45 in all, from the four check files; the prefix says which part's rows fail, so run it with that `-padrows`): `x:` (9, and `nokeyboard`, shared with the K rows, for X7): `nosources` (X1), `editorwall` (X2), `nopanel` and `noframes` (X3), `arrowpad` (X4), `nostop` (X5), `ownstick` (X6), `alloc` (X9), `quietfrom` (X10); `s:` (10): `toss` (S1, S2), `free` (S3), `lessons` (S4), `offer` (S5), `scout` (S6), `back` (S7), `tag` (S8), `replays` (S9), `prep` (S10), `keys` (S12); `m:` (12): `panels` (M1 to M3), `start` (M2), `hubback` (M4), `road` (M5, M6), `weekend` and `weekendback` (M7), `stops` (M8, M11, M12), `cursorback` (M10), `unused` (M13), `keepscroll` (M14), `noteback` and `notelayer` (M15); `a:` (13): `source` (A1, A8), `menu` (A2, A4, A6, A7), `standdown` (A3), `stick` (A5), `find` (A9, A10), `twomarks` (A9, A12), `pickermark` (A13), `suggest` (A14), `stalefield` (A4), `doublemove` (A9), `keysopen` (A15), `twopicks` and `stylepick` (A16). The check logs which row must fail for the name it was given. Shots of the parts are `pad-<part>-<name>-<w>x<h>.png` in the folder (`<part>` is `scenes`, `campaign` or `album`; `core` takes none): `toss`, `free`, `lessons`, `tagsetup`, `replays`; `newgame`, `locker`, `road`, `weekend`; `album`, `menu`, `keyboard`, `find`, each at 1280x800 and 1920x1080 (the board's and the editor's stay `pad-board-*.png` and `pad-editor-*.png`). Rows F1 to F6 (JAK-116, the owner's controller changes of 2026-12-12; F1 to F4 in `DuelController.PadCheck.Board.cs`, F5 in `.Core.cs`, F6 in `.Campaign.cs`; run in the Highlight style with the test gamepad, F2c to F4c the same in the Cursor style): F1, the Cursor style's pointer jumping onto the first option when A opens a card's or pile's options, and B closing them and putting the pointer back on the card; F2, Y opening the full card details for the card the frame is on (hand, field, pile viewers, pickers), Y or B closing them, and Y no longer opening the phase bar or skipping; F3, B with nothing open on your turn opening the phase bar with the focus on the current phase, A there changing nothing, B again closing it (row 58a tests this, with B, where it tested Y before); F4, holding B for 1.5 s on the opponent's turn showing the "Hold B to skip turn" panel with a filling bar and then skipping, a tap or an early release doing nothing; F5, the Switch style button needing a hold of about 0.6 s (a click does nothing) and showing the "Controller style: ..." message for 2 s; F6, the campaign page's header buttons as a zone of their own, Down from them reaching the next-up Duel, further Downs walking the detail panel to YOUR DECK and on to the day strip, and Up walking back. `-padmutant` also takes JAK-116's names (`PadSettings.DebugFbMutant`, see its comment), each failing the row after it: `fb:pointer` (F1: the pointer stays put when a card's options open), `fb:ydetails` (F2: Y opens the phase bar or skips, as before), `fb:bphases` (F3: B with nothing open does nothing), `fb:holdskip` (F4: holding B never skips), `fb:holdswitch` (F5: a click of the Switch style button switches, as before) and `fb:headerdown` (F6: Down from the header searches the whole screen, as before). Run them with `-padrows board` (F1 to F4) or `-padrows core` (F5) or `-padrows campaign` (F6). Row 99 stays last: the window guard. Needs `-mods <fresh empty folder>` (it refuses a folder that holds a save or is a game's own). It never reads or writes the saved controller settings (`PadSettings.Persist` and `ControllerBindings.Persist` are false), forces an empty card-picture folder itself (`<folder>/no-pictures`) so no card art shows in its shots, and puts back the PlayerPrefs it changes (`foilIntensity`, `masterVolume`) and the window: its size and its saved size keys (`windowPointsW`, `windowPointsH`) are restored on every exit path (a normal end, a failed row, an exception, the watchdog), and the app waits for the resize before it quits, because Unity saves the window's size as it quits. Shots are `pad-*.png` in the folder. The watchdog ends a run after 3600 seconds (2400 before C4c, 1200 before C3, 480 before C2); `-padwatchdog <seconds>` shortens that (to watch it act). Run it with `-mute`. Every other app check runs the Cursor style: `InitPad` sets `PadSettings.CheckStyle` to Cursor on any check run, because those checks were written for it. Only `-padcheck`'s rows choose a style of their own |
| `-focuscheck <folder>` | (98 lines, the text rule on each shot) The deck editor's click to focus and change signals, through a test mouse and keyboard: pointing, clicks, Shift and right clicks, a 3 px wobble, the ring after a removal, keys in every text field, Enter / Delete / arrows / Page keys, the wheel, a search keeping the focus, the test hand, the messages and their Undo, reduced motion, the sounds asked for (logged as `editor sound:`), a card not owned in the campaign, Sort and Clear writing the status line, no ring under the test hand, "▼ more" on its own strip, Enter on a Side Deck copy adding to the Side Deck, a deck opened from the list mid-message, the label field (now in the name menu's Label / folder… dialog; Enter is Set label). JAK-88 rows: S2-2 (Down and Up by the keys across rows of different pitch, and a drag of a large tile to Side and back), S2-11 (an add shows "+ X (k of n)", the status line left as it was, Save says "Saved {name}.") and S2-11b (a long card name is drawn cut, "…" inside the name, with its "(k of n)" tail whole; `DebugPillWords` holds the whole name) |
| `-editorcheck <folder>` | The deck editor's quick fixes and its ban list menu, Save as / Rename and Find in packs (326 ok lines at 1280x720, 1280x800 and 1920x1080, the text rule on each shot; result tiles with a picture have a line under them and plain ones don't repeat their name, which needs a run with pictures to bite), through a test mouse, keyboard and gamepad: the unsaved dot and the "Save changes?" question for Back, New, Decks..., Esc and the controller's B (Save, Don't save, Cancel, the recovery copy, Save's own bar); the newest TCG list in free play, a deck's own list, the hand-picked list (a change in free play only: the dot, Back asks) and the `banlist` note a save writes, the ban list menu by click and by L (rows, groups, arrows in menu order, Esc), Save as and Rename through the name dialog (64-character limit, clashes ignoring case and built-in names refused, a case-only rename, campaign references following a rename), the Rename / Save as new / Cancel bar, imports that clash (Overwrite / Save as new), the `#recovery-saved` line in recovery files, Find in packs (rows, odds, greyed later packs, hidden in free play and on loaner collections), the amber "No limits" line, the campaign editor unchanged; Ctrl/Cmd+S, Z, Y, F, `/` and Esc in and out of text fields and under overlays; the red badges and the clickable problem lines; no ownership line in free play; Esc leaving a duel board's reader alone. Debug hooks for these: `DebugOpenBanMenu`, `DebugBanMenuOpen`, `DebugPickBanMenu`, `DebugOpenFindPacks`, `DebugFindPacksRows`, `DebugNameDialogOpen`. JAK-48 rows (a to g, at the end): the duel board shows at no frame of the buy path (sampled every frame, from the reading view, the selected card and the Album); no Card Trader row with 0 tokens, and no T in the hint; with 5 tokens the row is on, the pad's Up from the first pack reaches it, T and Enter ask the Trader's question, Esc and Cancel trade nothing; Trade spends the cost, adds one copy at the commonest rarity, moves no DP, rebuilds the panel in place and refreshes the editor, and the copy stays after a reload; too few tokens and 3 copies show the row disabled in the Trader's words; a Grading Desk copy counts in the own line, the row and the trade; a Library cup's deck uses the cup's pool. Debug hooks: `DebugTraderRow`, `DebugTraderClick`, `DebugTradeQuestion`, `DebugFindOnTrader`, `DebugTraderPool`. JAK-49 rows (`DuelController.EditorCheck.cs`, the recipe list; JAK-73 rewrote them for the Picker): Recipe and R open BUILD FROM A RECIPE, YOUR RECIPES then UNLOCKED RECIPES then NEED MORE CARDS, each with who plays it and "{n}% owned", the current recipe ticked and the cursor on it; a NEED MORE CARDS row can't be built and says why; Up and Down skip headers; Esc and a click outside close it with no change; R closes it, and with a search row (above 12 rows) R is typed into the search; a click or Enter builds the row and Undo reverts it; the Sort chip's four orders within each group (F2: Newest first, Strongest first, A-Z, Most owned) and the kept choice; the title follows two picks; with no recipe ready the Picker shows the line that says why, with no sort chip and no second action; typing an owner's name (the second column) finds their recipe; the tooltip names R; `DebugRecipe` still builds a recipe. "Build as a new deck" rows (JAK-73): the button lands on Save as with the recipe's title filled in ("Title (2)" for a taken name, cut to the name length limit), an unsaved open deck gets the "Save changes?" question first, Save makes the new deck the open one and leaves the old file as it was, and cancelling Save as puts the editor back as it was (cards, name, Undo, unsaved state). Debug hooks: `DebugRecipeMenuOpen`, `DebugRecipeMenuRows`, `DebugRecipeCursor`, `DebugRecipeRowOnScreen`, `DebugNameDialogInput`. JAK-43 rows (`EditorAlbumRows`, "JAK-43: ..."): Open in Album on a card you own is on, with a tooltip naming A, and off with a tooltip when you own no copy (A opens nothing); A, the button and the pad's B open and close the Album over the editor, which comes back exactly as left (reading view, tab, deck, selection, focus); A with no reading view opens the selected card, and Back to deck returns; Back reads "Back to deck"; on a save that never opened the Album, Gus's scene plays over the editor and Esc puts the editor back; A with no card or with the More panel open opens nothing; a declined buy, a bought pack and a Card Trader trade in the Album over the editor (the editor's lists refresh only when something changed); the pad's legend is the editor's again; the shared panel's hint follows the cursor; a trade that completes a set says so on the panel's second line; a disabled Trader button shows its reason. Needs `-mods <empty folder>`. JAK-87 rows (`DuelController.EditorCheck.Bar.cs`, S1-1 to S1-11, 52 rows, run after the quick fixes; `-editorrows bar` runs only these): the bar's slots in both modes (free play dims Recipe, Build around card and Auto-fix in place), each group's colours, icons and gaps, the fit at 1280x720, 1280x800 and 1920x1080, the "● Unsaved" words, the Import / Export menu, the name menu with its Label / folder… dialog, the Delete deck and Clear deck questions (the file named, a refused delete never asking, the highlight on Cancel first), the tooltips, the ban list box on the context row with its arrows gone, every old control's job by mouse and by keyboard, and Esc closing each new panel in order. Shots: `redesign-<name>-<w>x<h>.png`. Debug hooks: `DebugBar`, `DebugBarLook`, `DebugBarButtonOnScreen`, `DebugFilesMenuRows`, `DebugQuestion`, `DebugDeleteTarget`, `DebugNameMenuRows`, `DebugLabelDialog` JAK-88 rows (`DuelController.EditorCheck.Layout.cs`, 55 rows; `-editorrows layout` runs only these): S2-1 (Main 3, 40, 48, 49 and 60 cards: 12 tiles of 70x102 a row up to 48, 15 of 62x90 from 49, Extra and Side one row of 15), S2-3 (the Legal chip's three states, words and colours; a click on "k problems ▼" scrolls the block to its top and focuses the first named card; "No ban list ▼" opens the menu), S2-4 (the left column: the card 640 tall or more in free play, 420 or more in the worst campaign case, the three button rows fixed at y 740, 782 and 824, the opening hand hidden with no starter), S2-6 (Card text size Larger: card text 25, detail block 25 or best fit no lower than 18, bar labels unchanged), S2-8 (no gold under the editor but the exempt levels key; starters wear the star and no frame; dialogs' main buttons blue), S2-9 (kind letters, badge sizes and colours, Forbidden round), S2-12 (the bot test's Cancel only while games run), S2-13 (every target of the base screen 24 px or more both ways at 1280x720 and 1280x800; pickers end in ▼; role chips off are neutral), S2-15 (Save's bars at 406,98,998x40, clear of the Main header), S2-16 (the ban list menu lists no two lists with the same content), S2-17 (the Monster Levels key: its words, its place at 664,4 in the charts box, its swatch colours and its tooltip), plus Review G (the merged message stays 8 left of the Legal chip), Review I and the Delete rows (Delete leaves no recovery copy of its deck and keeps a bar that offers another deck), Review J (at Larger every campaign result caption is drawn whole) and the menus' keyboard highlight on their first row (JAK-115). S2-5 (nothing under 18) is the text rule on every editor shot of this check, `-focuscheck`, `-searchcheck` and `-copiescheck`. Shots (`redesign-<name>-<w>x<h>.png`, at 1280x720, 1280x800 and 1920x1080 unless noted): `main60`, `main3`, `main48`, `extra15-side15`, `problems`, `left-full-text`, `left-worst`, `left-versions` (the campaign, a card with versions), `hints-mouse`, `hints-pad`, `recovery-bar`, `name-menu-keys`, `files-menu-keys`, and, at 1920x1080 only, `larger-text` and `larger-text-campaign` (Card text size Larger). Debug hooks: `DebugGrid`, `DebugTileMarks`, `DebugBadgeLooks`, `DebugLegalChip`, `DebugClickLegalChip`, `DebugProblemsScroll`, `DebugLevelsKey`, `DebugLeftLayout`, `DebugHints`, `DebugTargets`, `DebugPill` (the drawn text, which may end in "…") and `DebugPillWords` (the whole words) |
| `-albumcheck <folder>` | (471 rows at 1280x720. No row depends on the display's pace: the worn cover's cost is measured with vSync and the frame limit off for two seconds, the mid-sweep pictures hold every sweep at 45% of itself, and the closed cover gets 2 s of its own clock (JAK-205, JAK-206, JAK-207; `DuelController.AlbumCheck.Display.cs`). `-displayrowsonly` runs only those rows (15 s); `-albumfps <n>` runs the check at n frames a second, whatever the monitor does. Their mutants: `slowcover` and `jerkycover` fail the cost row; `noarrival` fails the sweep, picture and closed-cover rows; `latesweep` the picture rows; `sweepunder` and `stuckcover` fail the closed-cover row; `oldwaits` puts the first build's waits back, which fail at `-albumfps 60` (cost, Cards picture) and `-albumfps 240` (closed cover). The Album's moments run on `AlbumScreen.MomentNow`, which counts at most 0.05 s a frame, so the open's long frame can't skip them: two JAK-227 rows stage a 450 ms frame, `-albummutant oldclock` fails both, and `-coverrowsonly` runs only the JAK-41 rows, with those two (40 s). It forces foils on for its sweep rows, as on a fresh install: the check copy's saved setting can be Off, which made three rows fail until JAK-162. The JAK-210 rows lay a slab's label out at canvas scales 0.5 to 2 and want every row drawn whole; `-slablabelsonly` runs only those (5 s) and `-albummutant widthonly` fails them. `-albummutant nosweep` fails the three JAK-162 rows; `-albummutant oldquote` also fails the Find in packs price rows, which stage a Gus's Pick day) The Album, through a test keyboard. Opens from the campaign header (New game gone from it), the key **B** and the shop's Open in Album and clickable set count; Gus's first-open scene once; one pocket per card and Every copy's one per copy; each sort's order (Theme with its headings; a two-archetype card under both); the filters (rarity, type, states, archetype, set, search); the page turn with reduced motion off (27 pocket objects, a key finishes a turn) and on; the panel's every version and Related cards; a set's count against the shop row's; Every rarity; a ghost's name and where to get it with no card text; sealed sets and sealed theme pockets showing nothing; the COMPLETE stamp once; Appraisal's #1; New game in the Menu; no DP or copy changed. Screenshots of every tab and mode, each under the text rule; with no pictures, the face audit. Needs `-mods <empty folder>`. JAK-40 rows: B opens on Front on a fresh save with Odile's picks; place mode from a Cards pocket (A) and back; a slab hero; 6 slabs (shelf A with 5 stands, shelf B with 1, Gus's page and the inside back cover); the plate menu (N: 5 rows, 4 with no printing) and plates on the base and in the panel; a Front turn with reduced motion on and off; 0 slabs (dust stands, Odile's once-only line); 14 slabs (a case page of 4 wells, labels at the card floor); a vanished front copy and a plated stand copy (the note, then picks fill); at 720p the text rule on every shot; no DP or ledger line moved JAK-48 rows (`(trader b)` to `(trader g)`, the editor's mirrored, no pool): no row with 0 tokens; with 5 tokens the row is on and the pad's Up from the first pack reaches it; T and Enter ask, Esc and the Cancel button trade nothing; Trade spends the cost, adds one copy at the commonest rarity from the shop (Paid 0), moves no DP, rebuilds the panel and the Album's index; too few tokens and 3 copies show the row disabled in the Trader's words; a Grading Desk copy counts in the own line and the row. The Album's panel is the shared one now (JAK-43). The buy path's no-duel-board row is in `-editorcheck` (it walks the Album's too). JAK-41 and JAK-42 rows: every cover in `covers.txt` drawn as a drawer thumb (parsed, colours read back, element counts); a fresh save (15 outlined stamps, the default cover, the closed cover on a session's first open); an old save's stamps told, marked and landing (a key during the landing ends it); cover scenes before the open (at most 2); the drawer before and after the Library opens, wearing, the Buy confirm (DP moves only on the confirmed buy); what a frame costs with a premium cover worn; Gus's page before (progress, ten rows, sealed slip) and after (scene, keepsake slab, FROM GUS'S ALBUM, panel line, sells for 0); a stamp-only duel (a results row, no story batch); the Album button's mark; the keepsake refusals at the Grading Desk, Sell desk, van and Orvel's picker; no DP moved but the buy JAK-44 rows (the spreads, on their own test saves; `DebugHoldSpreads` keeps the older rows from finishing them): `spreads.txt` loads with 8 spreads and no problems; the starter rule reads the shipped starter deck, never the player's own; T, Shift+T and the pad's X cycle Sets, Themes, Spreads; the Spreads shelf (open spines, one sealed spine naming nothing, "+N more later", Gus's tip once); First Pages finishing on the first visit, its COMPLETE stamp landing once on the note card (`stamp`, then `burst`; the landing driven to a fixed time for the mid shot), saved landed, and not counting for spread-1; First Rivals early (unmet rivals sealed and nameless, a met rival named only when allowed, no hidden name on the page, the status line or any panel); the Lecture's sealed spans; a rule pocket and a single-card pocket with where to get it; Gus's First Box finished by a real Card Trader trade and Ryo's Notebook by a real Find in packs buy, neither landing behind the panel (they land when it closes); a key the frame after the landing finishing it; spread-1 and the first-spread scene once ever; a finished spread staying finished after a sale; spreads-6 and Library Buckram; the grid; reduced motion; a landing interrupted by Tab and by closing the Album JAK-43 rows (`AlbumPolishCheck`, on their own saves, with the output muted): the page-turn sounds (one **E** is one full turn on the Interface bus at pitch 0.97 to 1.03 and no flip; one **Q** is lower; presses 0.12 s apart or less make one sound; a held key plays a full turn then fast ones; ten turns 0.5 s apart never repeat a variant; the layout toggle, a grid page and the shelf keep the flip; reduced motion still plays the full turn); the arrival sweep (only Rare-or-better pockets, staggered, changing mid-sweep on screen; no key left behind; **E** during a sweep still turns that frame; held turns skip the spreads passed and the one you stop on sweeps; a redraw mid-sweep keeps the sweep; none in grid mode, with foils off or under reduced motion; closing clears the keys; Gus's reveal sweeps; the Front's first spread, the shelf and the hero sweep, and the sweep waits under the closed cover); view memory (the view kept across a reload, filters and search empty, the first open on Front, the defaults writing no line, a new save in the same run opening with its own view); the tags (chips, the Reading line, `#slab` equals the Slabs chip, × takes a word out, an unknown tag's hint, `#missing` alone and with a code, a code no open set has, the shelf kept after the jump, the placeholder); a trade that completes a set says so in the panel; the Trader row's hint and its disabled reason; no `DebugRevealLog`; the leftovers (stand labels keep their space at 720p, the shelf's hints follow the stop, the 0-slab text, test slabs dated by their set, a keepsake's desk controls greyed and its odds hidden, a normal slab's kept, the slab clear of the speed cards) JAK-110 rows (`AlbumLongNamesCheck`, "JAK-110: ..."): 25 fixed cards with long names in the grid (Polymerization and Two-Pronged Attack, then the cards whose widest word comes within 4 units of the tile's name box), every tile name inside its box by the text rule and as drawn; shot `album-grid-long-names`. JAK-114's row: no name is smaller than it has to be (one size up, a word or the wrapped lines no longer fit as drawn). `-albummutant ruledfit` (a word must also fit at whole pixels, as the text rule measured until JAK-191) fails that row at 1280x720, 1280x800 and 1366x768, and not at 1440x900, 1600x900 or 1920x1080. `-albummutant oldfit` (a name's words measured at scale 1, as first built) fails the clipping rows at 1440x900 and JAK-114's row at 1280x720, 1280x800, 1366x768 and 1600x900; at 1920x1080 scale 1 is exact. `-longnamesonly` runs only these rows, for a quick look at more window sizes. JAK-111 rows (the Find in packs buys): every run makes two buys, one with the target set pinned as Gus's Pick (booked under `packs.pick` at today's price) and one with another set pinned (booked under `packs` at the shelf price); `-albummutant oldquote` (the rows expecting the shelf price under the set's sink) fails both |
| `-roadsavecheck <folder> -mods <scratch copy>` | (JAK-45) The Road page on a real save. Copy a mods folder (save, decks, settings) to a fresh scratch folder and pass the copy: the check refuses the game's own mods folder, anything under `~/Library/Application Support`, and a folder with no `save/profile.txt`. Part 1 walks every existing Album page with the Road shut through a test keyboard (Front, Cards pages and grid, a set, a theme, each open spread, Appraisal): no Road spine or words, the Spreads summary unchanged, the header's counts, DP, level, ledger and every `copy` line unchanged, and it logs the lines the walk added. Part 2 sees `road-invite`, grants rank 4 with `GiveKeepsake`, reveals it, saves, reloads from the file: still filled, no replay, exactly one new copy. Shots `road-save-*.png`, each under the text rule. Lines read `road save check: ok ...` |
| `-copiescheck <folder> -mods <empty folder>` | (70 ok lines, the text rule on each shot) Keep every version and choose which copy plays (JAK-38). Through a test keyboard and pad: the editor's **Copies** button and **C**, the **Your copies** tab's rows and − / +, a pick as a deck edit (Save dot, Undo / Redo, saved in `#pins`, kept through a reopen and a sort), picks trimmed when the deck has fewer slots, tile chips, the amber line and note rows when a pick is away or gone (and **Clear picks**), the own line and the card detail's versions, hidden on a loaner and in free play; **Sell spares** at the Grading Desk and Moth's van (the confirm's total equals the DP the `sell` ledger gains; slabs, gifts, desk, picked and deck-needed copies stay), the **Spares only** chip; a single-copy shop's refusal; the Trader's words; a structure deck bought twice; a Prize Pack's NEW VERSION and 4TH COPY tags; last, a campaign duel playing the picked copy. Needs `-mods` (it saves a campaign and decks there). JAK-88: the editor's printing box ends "+28 versions · 29 copies" (the duel keeps "and 28 more versions"), and its shots run under the editor's floor of 18 |
| `-aboutcheck <folder> [-aboutlicenses <folder>]` | The About screen: every notice (the fonts' credit line among them), the license and third-party readers, missing files, keys, controller and mouse; it never opens a browser or Finder. It also checks that the app's own `licenses` folder holds both font licences (a note when it has no licence files of its own and the test folder is used) |
| `-startupcheck <folder> -mods <fresh empty folder> [-pics <a picture folder>] [-startupmutant <name>]` | (JAK-108, JAK-197, JAK-198, JAK-199: 26 rows, and a 27th on a Mac; 4 rows with `throwstep`: `DuelController.StartupCheck.cs`, `DuelController.StartupCheck.Launch.cs` and `DuelController.StartupCheck.Wall.cs`) The `startup:` lines, the loading screen and the picture listing of the launch the check itself ran. Every mark logged once, in order (20 of them, up to `first frame`); the marks keep real time (every mark checked against `Time.realtimeSinceStartup`, within 50 ms or 5%: checks run at high speed); one summary line naming real steps; each picture folder listed at most once at launch; `CardArt.Installed` in ascending order; a scratch folder of empty filler files it makes itself (never card pictures) lists the ids the rule says in one listing and at most one case probe; a missing folder doesn't throw. On a Mac, an unreadable folder doesn't throw either (skipped with a note if `chmod` can't run). The loading screen (JAK-197): drawn while only the first mark was logged; its bar drawn at least 8 new fills (its fill rect read at each frame's end), each at least 1% on, never backward; every loading frame drawn up to `Finish`'s (a repeated fill too; not the fade's) is the loading screen by its pixels (read back at the frame's end: the four corners and a strip above the logo are #1F1F20 within 6); drawn full after `Finish` (read off the bar's fill rect); gone within 1 s of `Start done`; keys pressed on a test keyboard while loading, on its last frame and held across its end don't skip the title, and a fresh press once input is ready does (Mac and Windows: Input System builds); on the frame after launch the pointer still lands on the fading loading screen; a key held from loading's last frame keeps input shut until the 2 s fallback, and Caps Lock on doesn't count as held while J does; every guarded Unity message (`DuelController.Update`, `BoardView`'s Update and LateUpdate, `PadFocus`'s Update and LateUpdate, `ControllerSupport.Update`) held at least once while Start was building the game and none run early. A note gives the steps, how many different fills were drawn and the yields. JAK-198's rows: the launch's two space mats have the pixels the main thread paints at their size (JAK-212: main's 1024x384; grown afterwards to the display's size, up to 2x, on a worker, and the grown one has the main thread's pixels at that size too), and a 1024x384 paint has the pixels main painted (FNV-1a hashes recorded per platform in `SpaceMatHashes`, from a Mac, compared on every display; on a platform with no record that half is skipped and the hashes to record are noted), both sides; they were painted on workers, none on the main thread during launch; the launch waited at most 20 ms for them (main waits 0; JAK-212's first build waited about 900 ms on a 1.8x display); a duel set up while held mat workers are still running gets the finished mats; every effect, music and show-sound clip exists after `Sounds.PrepareNow` with the sample count and hash the main thread synthesises; a `Sounds.Play` while a held samples worker is still running finds its clip (with every volume at 0, in memory only); a sound whose builder throws fails once (logged once, left out, not tried again, the rest made); the title wall decodes no HD file for a card with an ordinary picture and shows an HD-only card's (the check's own flat-colour files in its folder, for 54 cards no launch folder has: 48 with a small ordinary picture that is always decoded and an HD one, 6 with only an HD one; never `-pics`); every wall face is filled within 3 s of the title opening (at launch and on that test wall; the launch's fill is read before the check's key press closes the title. A fresh, empty `-mods` with no `-pics` gets 60 small flat-colour files in `cards/images` before launch, so the launch wall has something to fill; the check deletes them when it ends, and writes none in a folder that holds any file: with nothing to fill, the row says the launch half was not tested); on a wall of 54 cards with only an HD picture (JAK-199: noisy 813x1185 files it makes itself) no frame spends over 20 ms of main-thread time on wall pictures and none is made wholly on the main thread (the row also prints the longest whole frame, which isn't judged: a busy machine would fail it); no story backdrop was loaded at launch, and a two-place scene queue has both places' backdrops and brightness maps before its first frame. With `-startupmutant throwstep` (a launch step throws) the check runs its failed-launch rows instead: the loading screen still up with the line saying the game couldn't start and the real log path, the exception logged once with its stack, the game held; then it presses Esc on a test keyboard and the app must quit (exit code 1, after `loading: Esc after a failed launch, quitting`; a `FAIL` and exit code 2 if it doesn't). `-pics` is optional: with it the rows also need pictures found. `-startupmutant <name>` breaks one thing on purpose: `dropmark`, `scaledclock`, `nosummary`, `triplelist`, `unsorted`, `nocatch`, `noload` (the loading screen not drawn until the first step is done), `backward` (one step's `Set` goes backward), `nofill` (`Finish` doesn't draw the full bar), `noguard` (every guard lets its Update run before Start is done), `peek` (the loading screen sorted under the board for the frame "board built" is drawn in, `Visible` still true), `earlykeys` (the title, menu and `PadFocus` act as soon as launch is done), `earlyclicks` (`Finish` lets the pointer through at once), `peekrepeat` (one more frame at "board built"'s fill, sorted under the board), `capsheld` (the lock keys count as held), `throwstep` (above), and JAK-198's: `matconst` (one constant in the space painter changed), `syncmats` (the launch mats painted on the main thread), `bigmats` (JAK-212: the launch workers paint the display's size, so on a display over 1x the launch waits for them and the wait row fails; at 1x nothing changes), `skipmatwait` (a mat reader takes the black stand-in instead of waiting), `dropclip` (the samples worker leaves out `draw`), `skipsoundwait` (sound readers don't wait for the worker), `rethrowclip` (a sound that can't be made is tried again every frame), `wallhd` (the wall takes the biggest file, HD or not), `nowallfill` (the wall's faces are never filled in: both halves of the row fail), `wallsync` (JAK-199: HD-only wall pictures made whole on the main thread, one a frame, as before) and `wallworkerthrow` (every wall worker throws, so each picture is redone on the main thread; both fail the wall-work row), `warmbackdrops` (every place's backdrop loaded at launch, as before) or `skipbackdrops` (a scene queue's places not loaded up front). Each fails only its own row. Run it with `-mute` |
| `-texelcheck <folder> -mods <fresh empty folder> -displaypx 3840x2160 [-texelmutant <name>] [-texelstrict]` | (JAK-212, `DuelController.TexelCheck.cs`) Every texture the game draws, measured for the display `-displaypx` pretends to be: a rect's drawn size (its edges in the root canvas's layout units x `DisplayScale.Current`) over its source texels, with `uvRect`, 9-slice corners (pixels per unit x `pixelsPerUnitMultiplier`), `preserveAspect` and the slab glass's sticker rect taken into account. **Run it as a pair, both required:** `-screen-width 1280 -screen-height 720 -screen-fullscreen 0 -displaypx 3840x2160` (any window shape works, full screen too) and `-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -displaypx 1920x1080` (the 1080p row runs whenever the largest display, real or `-displaypx`, is at most 1x, whatever the window; the done line says "the 1080p row was skipped" or "the 1080p row ran"). Without `-displaypx` the window must draw at the painters' scale (the largest display's, capped at 2x, within 1%: full screen on the largest display, e.g. `-screen-width 3456 -screen-height 2234 -screen-fullscreen 1` on the check Mac); any other window gets one FAIL row ("this run can measure the display: NO") and the run ends. Write the window flags out in full: a shell variable that isn't split gives a full-screen run. It visits the title, Settings, the campaign map, the Recipe Book, the shop, the deck editor, a story on a painted backdrop, on a big backdrop file (its own 3840x2160 gradient filler) and on an owner backdrop file, a duel on a painted mat, on the space mat, on a picture mat and on the space mat again, a card detail, the Grading Desk and a slab. One row per screen: no texture above 1.5x (0.2% slack), with the worst five. Skipped: 1x1, solid and screen-size render textures, `whiteTexture`, and the stretched axis of a texture that is constant or a straight linear ramp along it (every texel within 2.5/255 of the line between its row's or column's ends; a bilinear ramp magnifies exactly). Allowed soft, by source: mat pictures, backdrop files at their own size (not one shrunk at load), card pictures (the wall's and the title drift's by their loader name `art <code>`), and a painted mat or backdrop at least its 1080p width x the display's scale (capped at 2x, worked out in the check) and no softer than main's at 1080p x 1.05. Textures painted outside JAK-212's files (`BoardFx.Textures`, `Icons.Round`) are listed in a note as "soft, painted outside JAK-212's files" and fail only with `-texelstrict`. Notes: the memory each screen showed, its full-screen layers and hidden ones (alpha 0, still drawn), textures the earlier ramp rule dropped, the check's own backdrop paint time, Texture2D memory at the start and end. More rows: at 1080p every painted texture is the size and the pixels main paints (hashes in `MainPaintHashes`); a 2x painting shrunk 2x2 is the 1x picture (mean difference per channel at most 3 of 255); and a bigger display joining (it switches `-displaypx` from 1920x1080 to 3840x2160): a painted backdrop asked for again comes back at once as the old one while a worker repaints it, the old one stays while a RawImage draws it and is destroyed after, the new painting arrives within 4 s, a painted mat asked for comes back at once and grows in its own texture on a worker. Ends `texel check: done, ok N, FAIL N; ...`, exit code 1 on a failure. `-texelmutant <name>` breaks one painter: `oldbackdrop` (backdrops 960x540), `oldmat` (mats 512x192, space 1024x384), `artcap` (owner art capped at 1920x1080), `oldshapes` (HudShapes at 1x), `pixels1x` (`DisplayScale.Pixels` itself gives the 1x size). Each fails only the rows of the screens that show it (the growth row among them for the painters it uses). Run it with `-mute` |
| `-ydkcheck <folder> -ydkfile <.ydk> -ydkfixture <.ydk>` | Importing `.ydk` files from paths |
| `-importcheck <folder>` | The Import Cards screen: the menu and screen layout, a zip, loose pictures and bad names, Keep mine and Replace them, HD, the card back, Cancel. It makes its own flat-colour pictures and never opens the file dialog |
| `-plaincheck <folder>` | (39 lines) The plain card renderer: every layout and card kind drawn and not blank, light writing on every plate, names kept whole and clear of the editor's badges, the text box, foil regions and the rarity mark, pictures still winning (it makes its own flat-colour test pictures), the opponent's cards read upright, face-down cards untouched, the time and memory budget, the cache and the hidden studio. Step 17: 741 faces (19 kinds, Compact, Standard and Full at 13 widths from 30 to 271 px), each in its variant with every text at its floor on screen (7 px, 8 for card text), a name on every card, the long name at 41 px, 199 against 201 px as two textures, foil never over a name and the rarity mark inside its window. With the player's pictures it runs step 17 and the pictured-faces step only. Needs `-mods <empty folder>`, `-pics <empty folder>` and `-hdpics off`; it fails at once if it finds pictures. JAK-88 row 17: the badged faces' names start under the stage 2 badges (24 on a 62x90 tile, 26 on 70x102 and on a result), the bound computed from the real geometry (badge 2 px in, face 3 px in): the name's top at most 0.726 of the face, from the deepest, the 24 badge on the 62x90 tile |
| `-typecheck <folder>` | The fonts (see [Fonts and text](#fonts-and-text)). Needs `-mods <empty folder>`, `-pics <empty folder>` and `-hdpics off`. Steps: each face loads its own font file and the alley's stencil lookup finds none; every character in the glyph corpus and in every card's name and text is drawn by some font (with a control character no font has, so the test can fail), and a note says which font draws each symbol; the corpus carries its hash; `Strong`, `Italic` and `Weight` pick the right face; fixed-width digits hold their places through an LP roll, in three alignments, with colour tags, over two lines and at mixed sizes (and don't without the effect); on the title, menu, Settings, About, campaign, shop, van, board and concede dialog no text has a faux weight or draws in the built-in font; hero numbers are marked; a long wallet stays inside its box; About credits the fonts and the third-party reader ends with both licences. A cut made by `Ui.OneLine` keeps its tags, a literal `<` and a whole surrogate pair. It also lists the script lines that still use rich-text `<b>` or `<i>` (a note, not a failure). Run it at 1280x720, 1920x1080 and 3024x1964 |
| `-artcheck <folder>` | Card picture load times and memory (needs an HD picture folder) |
| `-portraitcheck <folder>` | (JAK-150) Every portrait loaded the game's way: none over the largest drawn size (760 layout units at this display's scale), shape kept, GPU only, mipmapped; memory the old way and now; Old Gus at the story-scene box and a list-row face (`portraits.txt`, `portraits.png`). Run it with `-mute` and `-mods <empty folder>` |
| `-editor <deck> -versioncheck <folder>` | Switching card versions in the editor |

### Board check switches

`-boardcheck` ends with the JAK-152 rows. They check the CPU's hidden hand, Deck, Extra Deck, face-down banished
pile and set monster and trap against the character's back. Two monsters shuffled on the same side must keep
their original owners' backs during the animation. Inspect `board-character-backs-1280x720.png` and
`board-character-backs-1920x1080.png` to see that the sets look face-down beside the face-up monster. Run with
fresh, empty folders for `-mods` and `-pics`, plus `-hdpics off -mute`. Repeat with `-boardmutant wrongback` to
force the standard back. Both JAK-152 sizes and the shuffle must then log `FAIL`.

`-boardmutant <name>` is read only on a `-boardcheck` run. It sets `BoardView.DebugStage1Mutant` (and, for `oldlog` and
`zonenumbers`, the engine's `DuelNarrator.DebugOldAttackLines` and `DuelText.DebugZoneNumbers`), so one board behaviour
goes back to how it was and its rows must fail. The check logs `board check: mutant <name>: row <id> must fail`; an
unknown name logs a `FAIL` line that lists the names. The names and their rows are `BoardStage1MutantNames` in
`DuelController.BoardCheck.Stage1.cs` and `BoardStage2MutantNames` in `DuelController.BoardCheck.Stage2.cs`. Stage 3's
are `BoardStage3aMutantNames`, `BoardStage3bMutantNames` and `BoardStage3cMutantNames` (`.Stage3a.cs`, `.Stage3b.cs`,
`.Stage3c.cs`), listed in [Board display checks](#board-display-checks). The final blow's are `BoardDefeatMutantNames`
(`.Defeat.cs`), listed in [Final blow checks](#final-blow-checks). The hit effects' are `BoardHitMutantNames`
(`.Hits.cs`), listed in [Hit effects checks](#hit-effects-checks). The palette's are `BoardInkMutantNames` (`.Ink.cs`),
listed in [Board palette checks](#board-palette-checks). The names of stages 1 and 2:

| Mutant | What it breaks | Row that must fail |
|---|---|---|
| `twonumbers` | The chip shows at render and the old mid-field floater plays too | S1-2a (S1-2b, S1-2c, S1-2d and S1-2f fail too) |
| `nosword` | A battle hit's chip loses the sword (its reason comes only from its own batch) | S1-2a (S1-2e fails too) |
| `midfield` | The big number starts mid-field, where the old floater stood | S1-2b |
| `keepold` | A new hit leaves the old number and chip up | S1-2c |
| `keephits` | Numbers in flight survive a board jump and land on the new board | S1-2c |
| `motion` | Reduced motion still pops, shrinks and slides the number | S1-2d |
| `earlyring` | Every `Render` writes the turn display from the board at once | S1-4a |
| `endphase` | The old turn's phase shows into the new turn | S1-4a (S1-4e, S1-4f and S2-4b fail too) |
| `nosync` | The turn shown is never synced back to the board after a batch | S1-4b (S1-4f and S2-6 fail too) |
| `stalecallout` | Callouts ignore a chain's end and a new turn | S1-5a, S1-5b |
| `overdraw` | Callouts may draw over each other | S1-5c |
| `dash` | The header keeps its trailing dash | S1-7a (S1-4a fails too) |
| `oldlog` | The old attack lines ("from zone 3 into zone 3") | S1-3 |
| `zonenumbers` | The old zone words ("your Monster Zone 3") | S1-3 |
| `sixletters` | Owner tags cut at 6 letters | S1-6 (S1-6c fails too) |
| `oldbubble` | Speech bubbles beside the plate, over the piles | S1-7b |
| `brightfield` | The old Field Spell backdrop (0.62 alpha at 0.85 grey, no shade) | S1-7c |
| `noplate` | No plate under the waiting line and the pile labels | S1-8a, S1-8b (S3-3a fails too) |
| `lpdelta` | A fast-forwarded hit's chip shows the LP change, not the damage dealt | S1-2e |
| `oldbanner` | An older banner stays up when a newer one enters or the new turn shows | S1-4d (S2-6 fails too) |
| `jumpend` | A jump that lands on a new turn keeps the old turn's phase | S1-4e |
| `latchend` | The no-phase latch never ends, so a turn's own End Phase shows no phase | S1-4f (S1-4e and S2-4b fail too) |
| `narrowwho` | The callout's and the chain row's Who boxes at their old width and face | S1-6c |
| `longname` | A long player name is not fitted to its plate | S1-6d |
| `fivebanners` | Standby, Main Phase 2 and End draw their banners again | S2-1a (S2-4a fails too) |
| `longbanner` | Banners are 0.9 s long and the batch waits only 0.85 of that | S2-1b (S2-1a and S2-5 fail too) |
| `allred` | The old colours: a dark blue for their turn, red for the Battle Phase, no edge | S2-2a (S2-2b fails too) |
| `oldwords` | The old words: "YOUR TURN" or "OPPONENT'S TURN" with no number, "BATTLE PHASE" | S2-2b (S2-1a, S1-4a and S1-4d fail too) |
| `oldlane` | The old lane: 86 high, 60 above the centre line | S2-3 |
| `nopulse` | The ring's pulse is dropped, never played | S2-4a (S2-5, S2-6 and S3-5b fail too) |
| `alwayspulse` | The pulse plays as the phase begins, even when nothing happens in it | S2-4b (S2-1a, S2-4a, S2-6 and S3-5b fail too) |
| `sweepcalm` | Reduced motion still sweeps the banner and grows the pulse | S2-5 (S3-5b fails too) |
| `ffbanner` | Banners and the armed pulse outlive a jump or a Tempo 0 batch | S2-6 (S1-4d fails too) |
| `goldtitle` | The play layout's title is gold again (`#FFC940`) | S2-7 |
| `playglow` | The play layout's top bar pulses with the ring | S2-4a |
| `youword` | A replay of your own duel says "YOU'S TURN" | S2-2b |

A mutant fails its own row. Where another row exercises the same behaviour it fails too: those are the rows in brackets.

Run it as any check, with a fresh `-mods` folder:

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/board"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -boardcheck "$OUT/out" -mute -logFile "$OUT/log.txt"
grep -c "board check: ok" "$OUT/log.txt"; grep "board check: FAIL" "$OUT/log.txt"
# a mutant: add  -boardmutant dash  (row S1-7a must then fail)
```

The engine's half of stage 1 has a harness test of its own, `--board-words-test` (see [The harness](#the-harness)).

### Board display checks

The Board display setting (JAK-96, stage 3 of the board redesign, [BOARD-STAGE3-SPEC-2026-12-19.md](dev/BOARD-STAGE3-SPEC-2026-12-19.md);
where the code and the spec differ, the code wins). It has three modes, Classic (the default: the board as it was), Clear
and Custom (six switches), and a chooser shown once before the first duel of your own. It changes drawing only: the same
duel plays to the same end in every mode.

**How the parts hang together.**

- `BoardDisplay.cs` holds the setting. `Switches` is six bools (`LargeStats`, `LargeLabels`, `ActionTags`, `TurnHeader`,
  `SetLabels`, `GentleHits`); `Switches.Classic` is all off and `Switches.Clear` is all on but `GentleHits`. Everything
  the board draws asks `BoardDisplay.LargeStats` and the like, never the mode. They read `Current`, which is `Override`
  (one run or one row, wins over everything) or else the saved mode's set (Custom: the saved switches). `GentleHits` is
  also true whenever Reduced motion is on.
- `BoardDisplay.As(switches)` draws as those switches until disposed (it nests and puts back what was there): the
  chooser's two little boards use it. `Store` is where the setting lives (`IStore`: PlayerPrefs by default, or a
  `MemoryStore` dictionary that counts its writes). Checks swap it, and call `Reload()` when they edit it.
- Setting `Mode` or `Custom`, `MakeCustom()` and `Choose(mode)` save and raise `Changed`.
- On `Changed`, `BoardView` (`BoardView.Display.cs`) calls `ApplyBoardDisplay()`, but only when `Current` differs from what
  it last drew (a chooser answer of Classic on a Classic board redraws nothing). That sets every label's size again
  (`BoardView.LabelSize`), the decision panel, the log, the turn header pill, and each card's plate, tag and set label.
  Every value a switch touches is set again, so a trip to Clear and back leaves the board as it was. `FxSettings.PlayableTabs`
  is the Action tags switch (`BoardDisplay.ActionTags`); `-noplaytabs` still turns them off for a run. Settings
  (`MenuScreens.BoardDisplayRows`) steps the mode, and shows the six switch rows only in Custom. The first step into Custom
  calls `MakeCustom()` so the switches start from what was showing.
- `BoardChooser.cs` is the chooser. `DuelController.BoardChooserHook` opens it before the duel's first step, when a duel of
  yours is about to start and `BoardDisplay.Chosen` is false, and holds the duel while it is open. It never opens for a
  watched duel or a replay, and not on a check run unless `-chooser` or a row asks. Its two boards are built by `CardView`
  in `BoardDisplay.As(...)`, with `CardView.PlainFaces` true: every face it builds is a plain card (`CardFace.PlainOnly`),
  whatever pictures are installed. The staged rows of stage 3c set `PlainFaces` too, so no shot holds a card picture.

**Settings keys** (`BoardDisplay.Keys`, in `PlayerPrefs`, ints; never in a save):

| Key | Meaning |
|---|---|
| `boardMode` | 0 Classic, 1 Clear, 2 Custom |
| `boardChosen` | 1 once the chooser was answered or dismissed |
| `boardLargeStats`, `boardLargeLabels`, `playableTabs`, `boardTurnHeader`, `boardSetLabels`, `boardGentleHits` | Custom's six switches (`playableTabs` is the older "Playable card tabs" key, now Action tags) |

`boardLogOpen` is reserved for the duel log's "Always open" switch (JAK-100); the code does not read or write it yet.

**Old settings.** No `boardMode` key reads Classic. No `boardMode` and `playableTabs` 1 reads Custom with only Action tags on
(that player's board as it was). Either way `boardChosen` is unset, so the chooser shows once. Reading never writes a key
(rows S3-1c, S3-8).

**Flags** (read on any run, not only on a check):

| Flag | What it does |
|---|---|
| `-boarddisplay classic\|clear\|custom\|custom:<letters>` | Sets `BoardDisplay.Override` for this run; nothing is saved. `BoardDisplay.Parse` reads it; capitals and spaces around the value are fine. Letters, each at most once: `s` Card stats, `l` Label size, `a` Action tags, `h` Turn header, `c` Set card labels, `g` Hit effects Gentle; any not named is off (`custom` alone is all off). Anything else, `custom:` with no letters included, is refused: one log line names the value and the valid forms, and the run goes on with the saved setting |
| `-hiteffects bold\|gentle` | Sets Hit effects (`GentleHits`) for this run, the other Board display switches as they are (it writes `BoardDisplay.Override`, from the saved set if no `-boarddisplay` came first). Nothing is saved. Reduced motion still makes hits Gentle |
| `-chooser [folder]` | The chooser may open on a check run (it never does otherwise). It answers into an in-memory copy of the saved settings (`ChooserStoreCopy`), so a flag-driven run never writes the saved ones. With a folder, its first opening is shot as `chooser-launch-open.png`, answered by the check's own keyboard (Right, Enter: Clear), and the board shot as `chooser-launch-after.png`. Ignored with `-boardcheck` (its rows open the chooser themselves, and a pending chooser would hold the check's duel); the log says so |
| `-boardbaseline write` | Only on a `-boardcheck` run, read by row S3-0: rewrites `tools/classic_board_baseline.txt` (the stored Classic board) instead of comparing with it. After a change to Classic that you mean, run it with `-boardrows S3-0`, no mutant, on the Classic palette, in a real 1920x1080 window and from an app inside the repository (otherwise nothing is written), then read the file's diff |

Every launch logs `board display: <description>, chooser <done|pending>`, for example `board display: Clear (this run), chooser pending`
(`BoardDisplay.Describe()`; a run's override adds "(this run)"). The chooser logs `board display: the chooser opens before duel <seed>'s first step`
and `board display: chose <mode>; now <description>`.

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/board3"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -boardcheck "$OUT/out" -mute -boarddisplay clear -logFile "$OUT/log.txt"
# a mutant: add  -boardmutant noredraw  (row S3-0b must then fail)
# the chooser on a real launch: replace -boardcheck "$OUT/out" with  -chooser "$OUT/out"
```

Every S3 row sets its own override and puts it back, so each runs the same on a `-boarddisplay classic` and a
`-boarddisplay clear` run; stage 1's and 2's rows must pass on both too. Rows never write the saved settings.

**Stage 3 rows.** Part A is `.Stage3a.cs`, part B `.Stage3b.cs`, part C `.Stage3c.cs`. Shots are `board-s3-*.png`.

| Row | Part | What it proves |
|---|---|---|
| S3-0 | C | Classic is the board as it was: a staged board (both positions on both sides, your set cards, a Trap set this turn, piles, a playable card) holds no plate, word tag, set label or pill, every label is at its role's size, and `DebugDump()` is the same before and after a trip through Clear and back. It also equals the stored board, `tools/classic_board_baseline.txt` (paths, rects, colours and words; no pictures, no card text). **Limit: it compares with the stored board only at a real 1920x1080 window.** At any other size (macOS can hold the window shorter) the row fails and asks for another run; a missing file fails too. It does not compare in another palette, under another stage's mutant, or in an app with no repository above it ("no baseline here"). Its own dump is `board-s3-0.txt` in the check folder. A card data update can change the stored cards. The Chain chip is shown on Auto whatever is saved. It can't see a change inside a baked picture or mesh: look at the screenshots for those |
| S3-0b | C | A change of the saved setting (an in-memory store) redraws the running board through `Changed` alone, with no direct redraw, and writes nothing to PlayerPrefs |
| S3-1a | A | The table: Classic and Clear are the agreed values; each mode gives the right six; `Changed` fires once per set |
| S3-1b | A | Round trip on an in-memory store: every mode and all 64 Custom sets read back equal; Custom survives a trip through Classic; `MakeCustom()` changes nothing drawn |
| S3-1c | A | Old settings (see above), and that reading writes no key |
| S3-1d | A | The Settings screen: the row steps by click, keys and pad; the six switch rows show only in Custom and each drives its property; no "Playable card tabs" row; the text rule at three sizes |
| S3-1e | A | `-boarddisplay`'s values: 8 good ones read as written, 11 bad ones are refused, each with one log line that names it and the valid forms |
| S3-2a | B | The Large plate: inside the card's text box, clear of the name bar and art, no wider than the design note's overhang, the Small strip absent, readable size, upright for the opponent (3 sizes, both layouts, pictured and plain, both positions, both seats) |
| S3-2b | B | The plate's words: Level, Rank or Link rating by kind, ATK and DEF, no DEF on a Link monster, boosted and cut stats keep `StatLine`'s colours and arrows, "?" stats |
| S3-2c | B | Small is today's strip with Large off; hand cards, piles and the pile viewer keep Small with Large on |
| S3-2d | C | Large stats on the field only: the Special Summon form's ghost cards wear no plate |
| S3-3a | C | Label size: every label has the design note's size with Large and its role's with Standard, and each is inside its plate and the screen and clear of cards and other labels (3 sizes) |
| S3-3b | C | Card text size Larger with Label size Large: no size is multiplied twice |
| S3-4 | B | Action tags: on, highlighted hand, field and pile cards carry the `ActionWord` tag in the agreed colours at 4.5:1 or better, and a pile's tag is clear of the top card's name, the count and the caption; off, none; `-noplaytabs` still turns them off. Run with action tags alone and with everything Clear turns on; a pile's tag is 2 units or more above its caption's plate |
| S3-4b | B | A big hand: 5 to 18 playable cards at two sizes, no tag under the next card's; the full word where it fits, PLAY (for CAN PLAY) or PICK (for TARGET) where it doesn't |
| S3-5a | C | The turn header pill at three sizes: words case by case, colour by the turn shown, white at 4.5:1, clear of every zone, card, plate, pile and the ring; null when off or in the developer layout |
| S3-5b | C | The pill moves with the ring over a staged batch, pulses when the ring does and holds still in Reduced motion |
| S3-5c | C | The pill stands apart from the mat: its edge as drawn is 3:1 or more against four flat mats, blue and red, at three sizes |
| S3-6 | B | Set card labels: your own set Spell, Trap and monster carry name and kind, both at exactly 14, the name on two lines at most (one on a sideways monster), the kind's colour 4.5:1 or more on its plate over a white card back; the opponent's and a watched hidden seat's carry none; off, today's small tag is there. Four sizes: the usual three and 1920x1022, a 1080p screen with a menu bar. No line is wider than its plate, and a name cut at a hyphen the label added loses that hyphen before the "…" |
| S3-6b | C | The action word: "TARGET" for a card selection, "CAN PLAY" for an idle command, back to the default after the render |
| S3-7a | A | The chooser's layout at three sizes: two boards side by side, buttons under them, inside the screen, the text rule, the hint line at Body size and 10 px or more on screen, plain faces only with pictures installed; the Clear board shows a plate and a tag, the Classic board neither |
| S3-7b | A | The chooser by mouse, keys and pad (Esc, B and a click outside keep the current mode, also from old `playableTabs` 1): each ends with the right mode, `Chosen` true, the chooser closed, `done` called once; Start and Terms (View) on the pad do not reach the duel under it |
| S3-7c | A | Shown once: opens at the first staged human start, not again once chosen, never for a watched duel or a replay, and the duel has not stepped while it is open |
| S3-7d | A | One highlight, one diamond, one hint line, at three sizes in both pad styles: the two options look the same at rest, the board's pad pointer, frame, marker and hint strip are away while the chooser is open, and they come back after. The chooser's own frame is visible and round the focused option, on opening and after D-pad right and left. In the Cursor style a hidden pointer resting over "Use Clear" neither lights it nor takes the focus; the stick brings it back |
| S3-7e | A | Esc, pad B and a click outside close only the chooser: a pile viewer and the log open under it stay open, and the next Esc closes the viewer |
| S3-7f | A | The window resized with the chooser open: still centred, inside the screen, the focus kept, its frame visible and round it |
| S3-7g | A | Pad A on Clear with the pointer over a board card, in both pad styles and with the pointer brought back: it picks Clear, and no click reaches the board then or on the next frames. The same A without the chooser does click (Cursor style) |
| S3-8 | A | Old settings see the chooser once. Three cases: no keys, dismissed (still Classic, dump the same); `playableTabs` 1, dismissed (still Custom, tags stay, dump the same); `playableTabs` 1, Use Classic (Classic, tags gone, the rest the same) |
| S3-9 | A | Drawing only. Pass one: two bots in Classic, Clear and Gentle hits, same seed, give the same `ResponseLog`, winner, turn count, LP and steps, and the same banner and batch holds within a frame. Pass two: you at seat 0, answered by seeded picks, in the same three. Each pass must hold a hit. The bots never plan ahead (TurnPlanner times itself, so it is not repeatable); since JAK-186 no character is below full strength, so the check makes them (see HE-2b) and fails if a seat plans ahead |
| S3-10 | C | Gentle hits: Bold shakes and flashes on a 3000 hit and a final blow; Gentle flashes at 0.25 or less, never shakes on the 3000 hit and shakes 10 px on the final blow; Reduced motion does neither; the damage number, chip and hit hold are the same in all three, and the final blow holds the same in Gentle and Reduced motion and longer in Bold |

**Stage 3 mutants.** Each is `-boardmutant <name>` on a `-boardcheck` run. The rows are those in the code's lists, its own row first.

| Mutant | What it breaks | Rows it fails |
|---|---|---|
| `cleartable` | Clear leaves Card stats Small | S3-1a, S3-7a, S3-0b |
| `losecustom` | Custom's switches are not saved | S3-1a, S3-1b, S3-1d, S3-0b |
| `oldclear` | No `boardMode` key reads as Clear | S3-1c, S3-1d, S3-7b, S3-7c, S3-8 |
| `norows` | Custom shows no switch rows | S3-1d |
| `picturechooser` | The chooser's boards use installed pictures | S3-7a |
| `deadpad` | The pad does nothing in the chooser | S3-7b, S3-7d, S3-7e, S3-7g |
| `everyduel` | The chooser opens at every duel | S3-7c, S3-8, S3-9 |
| `gentlefast` | A hit's hold is cut by half when Gentle hits are on | S3-9 |
| `pausethrough` | Pad Start and Terms (View) reach the duel under the chooser | S3-7b |
| `tabsclassic` | Old `playableTabs` 1 reads as Classic | S3-1c, S3-7b, S3-8 |
| `dismissclassic` | Dismissing the chooser picks Classic (the rule before 2026-12-20) | S3-7b, S3-8 |
| `looseparse` | `-boarddisplay` takes any word that starts with "custom" | S3-1e |
| `smallhint` | The chooser's hint line is Caption size | S3-7a |
| `boardmarker` | The board's pad pointer, frame and marker stay over the chooser | S3-7d, S3-7g |
| `blueclear` | Clear's card and button are blue at rest | S3-7d |
| `chooserstrip` | The pad's hint strip stays under the chooser | S3-7d |
| `deadesc` | Esc does nothing in the chooser | S3-7b, S3-7e |
| `escthrough` | Keys reach the board under the chooser | S3-7e |
| `clickthrough` | A click in the chooser also closes the board's overlays | S3-7e |
| `noframe` | The chooser's focus frame is hidden | S3-7d, S3-7f |
| `hiddenhover` | A hidden pointer still hovers the chooser's buttons | S3-7d |
| `padclick` | Pad A in the chooser is also a click on the board | S3-7g |
| `humanhold` | In a duel of your own, Large labels hold each batch 0.1 s longer | S3-9 |
| `plateonart` | The plate sits at mid-card | S3-2a |
| `platenolevel` | The plate drops its Level part | S3-2b |
| `largeeverywhere` | Hand cards get the plate | S3-2c |
| `glyphtag` | The action tag is the old ▶ glyph | S3-4, S3-4b, S3-6b, S3-7a, S3-8 |
| `labelleak` | The opponent's set cards get a label | S3-6 |
| `tinylabel` | A set label's kind is at 12 and its name shrinks to fit | S3-6 |
| `thinplate` | A set label's plate is see-through | S3-6 |
| `looselabel` | A set label's name is wrapped by layout widths, not as drawn, so it can take a third line | S3-6 |
| `hyphencut` | A cut set label keeps its hyphen before the "…" | S3-6 |
| `piletop` | A pile's tag sits at its top, over the card's name | S3-4 |
| `longtag` | A hand tag never takes the shorter word | S3-4b |
| `bigsmall` | The Small stat strip is at 13, not 11 | S3-2c, S3-0 |
| `nopeek` | With set card labels off, today's small tag is missing | S3-6, S3-0 |
| `leakclassic` | Classic draws the pill and Large labels | S3-0, S3-0b, S3-3a, S3-5a |
| `smalllabels` | Large labels are ignored | S3-0b, S3-3a, S3-3b |
| `doublescale` | Card text size multiplies a Large label's size again | S3-3b |
| `nopill` | The turn header pill is never built | S3-0b, S3-5a, S3-5b, S3-5c |
| `pillearly` | The pill reads the board, not the turn shown | S3-5a, S3-5b |
| `alwaysplay` | The action word is always "CAN PLAY" | S3-6b, S3-4b |
| `gentleshake` | Gentle hits still shake | S3-10 |
| `noredraw` | A change of the setting waits for the next render | S3-0b |
| `ghostplate` | The summon form's ghost cards wear the plate | S3-2d |
| `classicdrift` | Classic's waiting line sits 6 lower. Only the stored board sees it, so it can be shown only at a real 1920x1080 window | S3-0 |
| `dimpill` | The pill has a thin edge near its own colour and no dark rim | S3-5c |

### Final blow checks

The final blow (JAK-23, [FINAL-BLOW-SPEC-2026-12-25.md](dev/FINAL-BLOW-SPEC-2026-12-25.md); where the code and the spec
differ, the code wins, and the spec's "As built" says how). When a hit takes a duelist to 0 LP, the name plate on the
duel board cracks, glass chips fly, and the plate settles into a still "defeated" state: grey portrait and frames,
broken glass, the hurt face, LP 0 and a DEFEATED tag. The rows are `DuelController.BoardCheck.Defeat.cs`, run after the
F rows on staged boards of their own (the check's duel paused). They put back the window, layout, Reduced motion, the
Board display override, the tempo, the LP roll time, names, portraits, partners, title and poster on every exit path.
The checks run muted and read state and frames: nobody judges the look, so a person looks at the shots.

The build needs `art/duel-frames/broken-glass.png` as well as the four frames. `ProjectSetup.cs` (`MissingFrames`) stops
the build before it writes anything when one of the five PNGs is missing or empty (`Build stopped: art/duel-frames is
missing ...`, exit code 1 in batch mode) and copies only those five.

Run the rows alone with `-boardrows FB-`. Each row sets the LP roll time to `0.7 x Tempo` after it sets the Tempo, as
the game does (`-boardcheck` itself runs at 0.151 s). A row whose name ends in a letter is a part of the spec's row.

| Row | What it proves |
|---|---|
| FB-1 | Each plate has one each of `Glass`, `ShatterClip`, `ShatterLight`, `GlassChipsBack`, `DefeatTag` and `DefeatSeam`, in order: `GlassChipsBack` < `FrameRear`; `FrameFront` < `LowGlow` < `ShatterLight` < `Glass` < `ShatterClip` < `Name`; `Change` < `DefeatTag`; `Segment7` < `DefeatSeam` < `Deck`. The 161 light and the seam flare are in `ShatterLight`, not `ShatterClip`. No `Crack` outside `Glass`. The same `Glass` instance after `SetPortrait` twice, and none of the glass layers inside the portrait container |
| FB-2 | The glass texture is `duel frame broken-glass`, 800 x 800, bilinear, clamped, mipmapped, with alpha; drawn 400 x 400 at (0, 0), scale 1, no raycast, `Fallback` off. With the PNG hidden (`DebugFramesMissing(true)`) `Fallback` is on and no white quad is drawn |
| FB-3a | A Bold lethal hit on seat 0, 0.30 s after contact: transient active, phase Shattering, the glass on the `UiGlassReveal` material |
| FB-3b | 2.5 s after contact: phase Still, plain glass, no transient, tag alpha 1, chip "", face `rookie-ryo_hurt`, the face's screen saturation median under 0.05 and the rear frame's rim under 0.08 (at least 40 rim points), one contact |
| FB-4 | No contact and no transient without a lethal hit: a hit to 5500 leaves phase None and chip "−2500"; a Cost to 0 and an LP set to 0 (no event) reach Still only once LP shown is 0, with the tag shown |
| FB-5 | Reduced motion, every frame to 2.5 s: never a transient, plain glass and Still from contact, LP shown 0, plate, face and number at home, the tag at alpha 0 until the damage number goes, then 1 within a frame |
| FB-6 | Resets: (a) `SetPlayers` and a render at 8000, (b) `fx.Clear()` 0.4 s in then a render at 8000, (c) `fx.Clear()` 0.8 s in then a render at 0 (Still at once), (d) `DebugResetLp(8000, 8000)`, (e) `SetPlayers` and a layout refit before the new duel's first render. Phase None, glass, tag and seam off, every saturation level (1, 1), the normal face |
| FB-7a | A lethal hit on seat 1 alone: FB-3's checks on seat 1, face `vera_hurt` |
| FB-7b | Both seats to 0 in one batch: one contact each, seat 1's `0.55 x T + max(1.4 x T, 0.6)` after seat 0's (1.95 s at Tempo 1, within two frames + 0.02 s), two FINAL BLOW banners (`Started("finalblow")`) |
| FB-7c | In that batch each seat is Shattering from its own contact until 2.05 s, Still after |
| FB-8 | A tag partner: the badge's face and accent ring grey (median under 0.08), `PartnerName` is a child of the plate after `ShatterClip`, drawn on one line inside the plate; `SetPortrait(0, "tink")` while Still is grey at once with no transient |
| FB-9 | (a) `adamancipator` (no `_hurt` art): Still with its base face, no error logged. The emblem and a poster the check makes (a flat colour, never a card picture): every graphic at saturation 0 and the screen under 0.08 |
| FB-10a | The lethal batch's hold (first frame `fx.Busy` is false) is `0.55 x T + max(1.4 x T, 0.6)`, as before the ticket |
| FB-10b | At that frame the plate is still Shattering at about 1.95 design s, under 2.05: the effect never holds the duel |
| FB-11a | Fast-forward (Tempo 0, roll time 0): Still at the redraw, before `Play`; no contact; the chip never reads "−2400" |
| FB-11b | Damage 500 then 1900 to 0 in one batch: one contact, at the second hit's time (0.55 s), one FINAL BLOW banner |
| FB-11c | After `SetPlayers` (a rematch) a lethal hit makes a contact again: one contact, one hook call |
| FB-11d | With a 0.1 s roll LP shown reaches 0 long before contact; on every frame between, phase Pending, `DebugPlateSaturation` 1, tag and glass off |
| FB-11e | A lethal hit whose `StartHit` throws once (`BoardView.DebugHitThrows`, a test-only switch that clears itself): as the batch's first event (delay 0, run inside `BoardFx.Play`) and as the second of two hits (run by `BoardFx.Run`). Both times one contact, Shattering then Still, DEFEATED shown, LP 0, and no exception leaves `Play` |
| FB-12 | Every word over the glass inside the foreground's face; DEFEATED inside its back polygon and clear of the LP number; 3 window sizes, both layouts, long names, partners (12 tags) |
| FB-13a | In the developer layout (1920 x 1080) DEFEATED is drawn at 14 or more |
| FB-13b | The chips stay in the plate, by pixels: with the transient held at 0.95 design s, a 64 px band outside the plate is captured with the chips hidden, hidden, drawn, hidden. A pixel counts when the drawn frame differs from both neighbouring hidden frames by more than 30; pixels that move by more than 12 between hidden frames are masked. Passes at 60 counted pixels or fewer; fails as "nothing to compare" when over 10% of the band is masked. Saves `board-fb13b-shown.png` and `board-fb13b-hidden.png` |
| FB-14 | No allocations from the transient after a warm-up run. With the profiler's `GC Allocated In Frame` valid (the editor, a development build): the transient's frames from 1.0 s after contact allocate at most as much as as many idle frames + 256 B. Without it (a release player): coarse, see the notes below |
| FB-15 | The debris tables from seed 9193: the LCG's first three outputs (0.798837, 0.118280, 0.342681), 102 chips and 156 sparks, `Chips[0]`, `Chips[44]` (the first rim chip) and `Sparks[0]` at fixed values (within 0.001); the chips drawn at 0.5 s hash the same on both seats and after a reset |
| FB-16a | Gentle (Hit effects Gentle, Reduced motion off): look Gentle, the plate never off home (no jolt), one 10 px board shake at contact, Still after 2.05 s |
| FB-16b | Gentle's debris: only chips 0, 4, ..., 100 (26) and at most 26 live, some live at 0.45 s, no sparks, travel and size 0.33 of Bold's, the ring reaching 132 (Bold 257) and the star radius 48 (Bold 166) |
| shots | 22 shots `board-defeat-<look>-<moment>-<w>x<h>.png` (Bold contact, mid and still; Gentle mid and still; Reduced still, each at 1920 x 1080, 1280 x 720 and 1280 x 800; and `defeat-still-{dev,tag,nohurt,emblem}-1920x1080`), each on disk and not blank. Reported as `FB shots on disk and not blank` |

The row ids are the first word of the log line, so `-boardrows FB-1` also selects FB-10a to FB-16b. The last line of the
stage is `FB rows put the window back`, which `-boardrows FB-` counts as a selected row too.

**Final blow mutants.** Each is `-boardmutant <name>` on a `-boardcheck` run; the rows are those in
`BoardDefeatMutantNames`. Run each with `-boardrows FB-` and a fresh `-mods` folder. Other rows may fail too.

| Mutant | Read | What it breaks | Rows it fails |
|---|---|---|---|
| `fbabove` | build | The glass layers are built after `Name`, over the words | FB-1 |
| `fbinportrait` | build | The glass is built inside the portrait container, so `SetPortrait` destroys it | FB-1 |
| `fbraycast` | build | The glass takes the pointer | FB-2 |
| `fbnotag` | run | The DEFEATED tag never shows | FB-3b |
| `fbanyhit` | run | Every Damage event counts as lethal | FB-4 |
| `fbcost` | run | A Cost counts as a lethal hit too | FB-4 |
| `fbcalm` | run | Reduced motion plays Bold's transient | FB-5 |
| `fbkeep` | run | `SetPlayers` does not reset the defeat | FB-6, FB-11c |
| `fbnosettle` | run | `Fx.Clear` leaves a Pending or Shattering plate as it is | FB-6 |
| `fbnolpreset` | run | LP back above 0 does not reset the defeat (neither `SetLifePoints` nor `DrawPanel`'s safety net) | FB-6 |
| `fbfirstseat` | run | Only the first lethal seat of a batch is handled | FB-7b |
| `fbpartner` | run | The partner's badge keeps its colour | FB-8 |
| `fbposter` | run | Only the character portrait greys: a poster and the emblem keep their colour | FB-9 |
| `fbtitlescale` | run | Your poster on the plate is drawn without its scale (as before JAK-191): its title at the wrong size and on two lines (JAK-194's FB-9b: the widest-titled set poster's title at the plate's least size, one line, inside the band and the plate, its last word kept, the text rule) | FB-9b |
| `fbhold` | run | The batch holds for the whole shatter | FB-10a |
| `fbdouble` | run | A contact for every Damage event at batch-end LP 0 (as `FinalBlow` was) | FB-11b |
| `fbnopending` | run | `ArmFinalBlow` does nothing, so LP shown reaching 0 greys the plate before contact | FB-11d |
| `fbnofinally` | run | The lethal hit's callback keeps the old order: contact only after `StartHit` returns, with no catch, so a throwing `StartHit` leaves the plate Pending | FB-11e |
| `fbtagout` | build | DEFEATED sits at the chip's place, over the "0" | FB-12 |
| `fbfloor` | build | DEFEATED is drawn at size 18, under the plate floor | FB-13a |
| `fbnoclip` | build | `ShatterClip` has no `RectMask2D`, so chips and sparks leave the plate | FB-13b |
| `fballoc` | run | The chips' layers make a new vertex list each frame | FB-14 |
| `fbrandom` | build | The debris is seeded from the clock, not 9193 | FB-15 |
| `fbgentlebold` | run | Gentle plays Bold | FB-16b |
| `fbgentlefar` | run | Gentle's chips travel and size as Bold's | FB-16b |

**Build time or run time.** A build-time mutant changes what `BuildPanels` or the static debris tables build, which
happens before the check sets `BoardView.DebugStage1Mutant`. It must read `BoardView.BuildMutant`
(`BoardView.Panel.cs`), which reads `-boardmutant` from the command line itself (only with `-boardcheck`). A run-time
mutant reads `DebugStage1Mutant`. A build-time mutant that reads `DebugStage1Mutant` is silently off: it sees an empty
name while the plate is built, so no row fails. That happened to `fbtagout` and `fbfloor`. When you add a mutant, add it
to `BoardDefeatMutantNames` with the row it must fail, and run it to see that row fail.

**Row parts that no mutant covers.** The list has no mutant for FB-3a, FB-7a, FB-7c, FB-10b, FB-11a, FB-16a and the
shots. Inside rows that have one, these also pass on the real code and no switch breaks them alone (from the spec's "As
built"): FB-2's fallback when the PNG is missing (the failing build covers the build side), FB-4's "LP set to 0" part
(`fbcost` breaks the cost part, `fbanyhit` the hit part), FB-8's partner name above the glass (`fbpartner` breaks the
badge's grey, not the name's place), FB-9's no-hurt-art part, FB-1's check that the light and the seam flare sit in
`ShatterLight` under the glass, the hurt-face texture in FB-3b and FB-7a (`colourdefeat` breaks only their grey parts),
FB-5's "plate at home", "face at home and scale" and "number scale 1" parts, and FB-15's `DebugChipHash` parts (equal on
both seats and after a reset).

**Changing this code.**

- **State.** Each seat has a `DefeatPhase`: None, Pending, Shattering, Still (`FinalBlowTiming.cs`,
  `BoardView.Defeat.cs`). A lethal hit is the seat's last LP event of the batch when it is a Damage with an Amount above
  0 (`FinalBlowTiming.LethalIndex`) and the board ends at 0 LP or less (`BoardFx.Lethal`). `BoardFx.Play` calls
  `ArmFinalBlow` for it: None to Pending, which holds the still state off while LP shown reaches 0 before contact. At
  contact (the callback that starts the hit's damage number) `FinalBlowContact` goes to Shattering (Bold, Gentle) or
  straight to Still (Reduced motion, DEFEATED waiting for the number's end), and Shattering ends in Still 2.05 x scale
  seconds later. A plate with no hit (a cost, an LP set to 0, a jump, fast-forward) goes None to Still from `DrawPanel`
  when LP shown reaches 0. A second contact on a Shattering or an earlier Still plate is ignored. `ArmFinalBlow` on a
  plate that entered Still this frame with no contact goes to Pending, so the contact that follows still breaks it.
  Nothing is armed at Tempo 0.
- **A hit that throws.** Contact does not depend on the hit's number. In the lethal hit's callback
  (`BoardFx.LifePoints`) a NullReference or MissingReference from `StartHit` (the board redrawn underneath it) is
  dropped, as `BoardFx.Run` drops a tween's, and logged under `DebugBadges`; contact then runs. Any other exception
  goes on after contact. Without this the plate would stay Pending: in colour at 0 LP, with no DEFEATED. FB-11e stages
  it both at delay 0 (the callback runs inside `Play`, outside `Run`'s catch) and through `Run`. Non-lethal hits are
  unchanged.
- **Resets.** `SetPlayers` (a new duel, a rematch, a replay's start or jump); `SetLifePoints` raising the target from 0
  or less to above 0; `DrawPanel` with a target above 0 on a Still plate (a safety net, skipped while a held redraw has
  the seat at 0); `Fx.Clear` through `DropHitsInFlight` and `SettleDefeat` for a Pending or Shattering plate, after
  which LP shown decides again. From `SetPlayers` to the seat's first `SetLifePoints` a redraw does not put the new
  duel's plate back into Still.
- **Determinism.** The shatter is seeded and presentation only. `ShatterDebris` runs fracture.js's own generator
  (seed 9193, `seed = 1664525 x seed + 1013904223`) once, on first use, in fracture.js's draw order, and keeps the 102
  chips and 156 sparks. Both plates use the same tables. It must never use `UnityEngine.Random`, the duel's
  `System.Random`, the response log or the message queue: replays and `TurnPlanner`'s lookahead depend on the duel's
  own randomness, and FB-15 fails a clock-seeded table. The effect adds no hold.
- **Sound hook.** `event Action<int>? FinalBlowLanded` on `BoardView` is the hook for the final blow's sound (JAK-180,
  not built here). It is raised with the seat at contact, once per lethal hit and playthrough, in every look, and never
  for a still state reached without a hit. It is raised inside a tween callback, so a throwing listener is caught and
  logged and cannot stop the board's tweens. `BoardFx.Started` also raises `"defeat"` at contact and `"finalblow"` (the
  banner) at `Play` time. FINAL BLOW now plays once per lethal hit, not per Damage event.
- **The three looks.** `FinalBlowTiming.LookNow()`, read at contact: Reduced when `FxSettings.ReducedMotion` (the
  Reduced motion setting, key `fxReducedMotion`, launch flag `-reducedmotion`); else Gentle when
  `BoardDisplay.GentleHits` (Settings, Board display, Custom, Hit effects: Gentle, key `boardGentleHits`; Classic and
  Clear leave it off; Reduced motion also turns it on); else Bold. Gentle keeps the cracks and the colour drain but
  drops the plate's jolt, shrinks the ring and star, draws every fourth chip and no sparks. Reduced draws the whole
  still state at once, with the damage number shown still and DEFEATED at its end. The effect's times stretch with the
  duel's speed: `FinalBlowTiming.Scale(tempo) = max(Tempo, 0.43)`. The results screen waits for the final blow's hold
  (see [Hit effects checks](#hit-effects-checks)), so it does not cover the shatter.
- **FB-14 in a built player.** The profiler's `GC Allocated In Frame` is not valid in a release player, so FB-14 there
  is coarse. After a warm-up transient and a forced collection, the managed heap's used size
  (`Profiler.GetMonoUsedSizeLong`) may grow by at most 1.5 MB (`FB14Bound`) from the frame after contact to the end of
  one Bold transient. A collection inside the window spoils the reading: the row measures again, and fails after three
  spoiled tries. It catches buffer churn of roughly 6 KB a frame or more, not single small allocations. The exact
  "idle + 256 B" comparison is judged only where the recorder is valid (the editor, a development build), because the
  heap counter moves in 4 KB blocks and the board allocates a few KB a frame at rest.

Run the rows alone, then one mutant (each run needs its own fresh `-mods` folder; read the `FAIL` lines for the mutant's
rows):

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/board-fb"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -boardcheck "$OUT/out" -boardrows FB- -mute -logFile "$OUT/log.txt"
grep -c "board check: ok" "$OUT/log.txt"; grep "board check: FAIL" "$OUT/log.txt"
```

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/board-fb-mutant"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -boardcheck "$OUT/out" -boardrows FB- -boardmutant fbnotag -mute -logFile "$OUT/log.txt"
grep "board check: FAIL" "$OUT/log.txt"   # row FB-3b must fail
```

### Hit effects checks

Hit effects (JAK-98, [HIT-EFFECTS-SPEC-2026-12-25.md](dev/HIT-EFFECTS-SPEC-2026-12-25.md); where the code and the spec
differ, the code wins). The numbers are in `HitTiming.cs`. The rows are `DuelController.BoardCheck.Hits.cs`, run after
the FB rows on staged boards of their own (the check's duel paused; HE-2b alone plays a duel of two bots). Every
expected value comes from the file's own copy of the spec's tables, never from `HitTiming`. They put back the window,
layout, Reduced motion, the Board display override, the tempo, the LP roll time, the hidden seat, plain faces and the
flash limiter on every exit path.

Run them alone with `-boardrows HE-`. A narrower prefix runs fewer rows, but it is a prefix, as for every stage: `HE-9`
runs HE-9a and HE-9b, and `HE-1` runs HE-1 and HE-10 to HE-19.

| Row | What it checks |
|---|---|
| HE-1 | The hit-stop grows with the damage; the attacker holds its impact pose, then goes home |
| HE-2a, HE-2b | The number appears with the strike, on a staged board (2a) and in a real duel of two bots (2b). 2b's bots, like S3-9's, must not plan ahead (repeatable timing). Since JAK-186 every profile is at full strength, so the check makes them: the first two roster characters with a deck in the library get, for the row only, check-made copies at skill 0.82 in their roster slots, seated as they are through the check-only `DebugRawSeat` hook (`-championscheck` row 1b's); both are put back after. Nothing in the game changes. The row fails if either seat plans ahead |
| HE-3 | The number's size (44 to 84) and place (born at plate (196, 180)), at three sizes in both layouts; its glyphs above plate y 231; its drawn box out of the face zone (plate x 20-380, y 4-135) at the pop's peak and at rest (JAK-192); its clearance over the portrait's slanted divider (plate (16, 207) to (345, 231)) at birth, peak and rest, measured and reported but not enforced (big numbers cross it; an open owner decision in the hit-effects spec); with your title worn (1920x1080 and 1280x720, both layouts), its overlap with the title strip at 3000, 4000 and 10000, measured in plate units and shot (`hit-title-3000-*`); the LP roll, every frame |
| HE-4 | The red flash's alpha in Bold and Gentle; the impact glow; the final blow's white flash |
| HE-5 | The flash limiter at 16 events a second: at most 3 a second, and in Gentle none within 0.4 s |
| HE-6 | The shakes by damage and look; the strike's own shake gone; one shake for a final blow |
| HE-7 | The final blow's hold by damage and turn, Bold and Gentle, at Tempo 1 and 0.5 |
| HE-8 | The slowed last lunge: Bold and a predicted final blow only |
| HE-9a, HE-9b | Reduced motion, every frame of a 3000 battle hit and a lethal 2400 one (9a); the LP colour change on the 3000 hit (9b) |
| HE-10 | The FINAL BLOW banner (one horizontal band, JAK-192), every frame it is up, at least 8 px clear of both plates (JAK-187), both Banished piles, the turn ring and, in the developer layout, Deck, GY and Extra, and inside the field: 3 sizes, both layouts, a defeated plate and the other plate jolting. Then the hand-over: on no frame are the banner's bar and FINISHED both drawn above alpha 0.05 (Bold, Gentle, Reduced at 1920x1080 and 1280x720; shots `hit-handover-*` and `hit-finished-*`). Then a lethal direct attack in the same three looks and two sizes: on no frame are DIRECT ATTACK and the bar both drawn above alpha 0.05 |
| HE-11 | Tempo: the stops at 0.5 and 16 events a second; Tempo 0; `Fx.Clear` with a strike pending |
| HE-12 | The hooks at contact and at the hold's end (`HitLanded`, `FinalBlowHoldEnded`); the results screen waits for the hold |
| HE-13 | The LP roll and the plate's jolt start at contact |
| HE-14 | The shots `board-hit-*.png` are on disk and not blank |
| HE-15 | What `-fxshots` reads: `HitLanded` comes before `Started("hit-small")` or `("hit-large")` and carries that hit's stop; a lethal hit raises `finalblow-stop` before `defeat` (JAK-192) |
| HE-16 | An attack and its damage in one batch: the impact is never after the number |
| HE-17 | `Play` at Tempo 0 with an impact or a contact due leaves nothing of theirs drawn |
| HE-18 | The "-600 ATK" label sits on its card's picture (JAK-192): every frame from its birth to its end, through the attack's lunge, stop and return, as the quads drawn on screen, it lies inside the picture on all four sides (0.75 px), never over the card's name bar or its stat line (the Large plate and the face's text box), never under DIRECT ATTACK, the banner or FINISHED (draw order where they meet), rides the card (its centre in the picture's own coordinates moves under 1.5 px), turns with it (its baseline within 1 degree of the picture's, half-turned when that would read upside down; the Extra Monster Zone cases must lean at least 3 degrees), and is never under `BoardFx.LabelFloorPx` (9 px) on screen. Your zone 2 and the opponent's zone 2 attacking directly (lethal), your and their Extra Monster Zone card attacking a monster; Bold, Gentle, Reduced; plus a Defense Position (sideways) card and a card whose ATK and DEF both change (two rows), Bold, shots `hit-label-sideways-*` and `hit-label-two-rows-*`; all at 1920x1080 and 1280x720. Measured, not enforced: frames with a white flash or the impact's glow behind the label (shot `hit-label-white-*`). Then the card's view goes away mid-label, and another card is summoned into its zone: each time the label's centre moves under 2 units. Last, the developer layout at 1280x720: "-600 ATK" and "+2500 ATK", their size on screen and any spill, reported. The old HE-18 (the strips and a jolted plate) is part of HE-10 now |
| HE-19 | A batch of a Damage then an Attack: the first strike's damage first, then the next attack |
| HE-20 | Gentle at a low frame rate (frames of about 0.08 s): the contact flash and the plate's glow ride on the impact glow's limiter slot and are not refused |
| HE-21 | A heal's glow: Bold over 0.25; Gentle 0.25 or less, and it takes a limiter slot; none in Reduced motion |
| HE-22 | A burn whose number comes more than 2 s into a live batch: no roll and no jolt before its contact |

**Hit effects mutants.** Each is `-boardmutant <name>` on a `-boardcheck` run; the rows are those in
`BoardHitMutantNames`. Run each with `-boardrows` set to the row you want to see fail and a fresh `-mods` folder.

| Mutant | What it breaks | Rows it fails |
|---|---|---|
| `henostop` | No hit-stop | HE-1 |
| `helatenumber` | The attack plays as before: the number comes late, not at the strike | HE-2a, HE-2b |
| `hestrikewait` | The duel waits for the speed's timer while a strike is pending | HE-2b |
| `helane` | The big number is born at the chip's place and slides onto it, as the old lane did (it replaces `grazebar`) | HE-3, S1-2f |
| `hesmallnumber` | The number is drawn at the old small size | HE-3 |
| `heflashfixed` | The red flash is a fixed 0.45, whatever the damage or look | HE-4 |
| `henolimit` | The flash limiter grants every flash | HE-5 |
| `heoldshake` | The old shakes: the strike's own shake is back, hits shake from 1000 up to 18 px, none in Gentle | HE-6 |
| `hefixedblow` | The final blow holds the old fixed time, not by damage and duel length | HE-7 |
| `henoslowmo` | No slowed last lunge before a predicted final blow | HE-8 |
| `hecalmflash` | Reduced motion keeps the 0.35 impact glow and the burst | HE-9a |
| `henocolour` | Reduced motion shows no LP colour change | HE-9b |
| `hebannerover` | The banner is JAK-187's left strip again (70 x 1100, 13 units right of the plates), over the top Banished pile | HE-10 |
| `hestoptempo` | The hit-stop ignores Tempo | HE-11 |
| `henohooks` | The hooks are never raised | HE-12 |
| `heresults` | The results screen shows at 2 s, as before | HE-12 |
| `herollrender` | The LP roll starts at the redraw, not at contact | HE-13 |
| `hesnaphome` | The attacker snaps home as the stop ends | HE-1, HE-11 |
| `hefxstale` | `-fxshots` reads a stale hit | HE-15 |
| `heonebatch` | An attack and its Damage in one batch are not joined: the lunge can freeze short of its target | HE-16 |
| `hezerotempo` | A Tempo 0 batch settles in one pass, leaving an impact or contact drawn | HE-17 |
| `hecalmbanner` | The DIRECT ATTACK banner moves in Reduced motion | HE-9a |
| `hedamagefirst` | The older strike ends as the next attack is scheduled, so a Damage then an Attack plays out of order | HE-19 |
| `heslowgentle` | The flash limiter has no hit identity (the 0.05 s window only), so a Gentle hit at a low frame rate is limited per flash | HE-20 |
| `hehealglow` | A heal's glow in Gentle is not capped at 0.25 | HE-21 |
| `heburnnet` | The LP roll's 2 s safety net starts the roll of a late burn before its contact | HE-22 |
| `heface` | The number is born at JAK-98's plate y 150, over the face (HE-3's birth-point line catches it first) | HE-3 |
| `heatkname` | The stat label is drawn where it was: over the card's top (its name), left at the card's home while the card attacks, under the effects drawn after it | HE-18 |
| `hepeak` | The number is born at its place (196, 180) but pops from 1.5: its peak enters the face zone (HE-3's face-zone line) and comes nearer the LP bar | HE-3, S1-2f |
| `hefinishedover` | The banner keeps the old strips' fade (out over 0.8 to 1.0 of its time), under FINISHED | HE-10 |
| `hestoplate` | `finalblow-stop` is raised after `defeat` again | HE-15 |
| `hedirectover` | The banner's start no longer cuts a DIRECT ATTACK still showing: in Gentle and Reduced its fade runs under the band | HE-10 |
| `helabelhome` | The stat label is placed once, at its birth, and left there while its card lunges and leans | HE-18 |
| `helabelunder` | The labels layer is not kept last: the effects made after the label (DIRECT ATTACK, the banner, FINISHED) draw over it | HE-18 |

The mutants from `hesnaphome` on are the fix round's: each puts one fix's old behaviour back.

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/board-he"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -boardcheck "$OUT/out" -boardrows HE-3 -boardmutant helane -mute -logFile "$OUT/log.txt"
grep "board check: FAIL" "$OUT/log.txt"   # row HE-3 must fail
```

### Board palette checks

JAK-214: the duel board in Ink black. `BoardTheme.cs` holds the board's colour roles for each palette, and repaints a board
that is up when the palette changes. The rows are `DuelController.BoardCheck.Ink.cs`, a stage of their own (stem `INK`; alone:
`-boardrows INK-`). They set the palette themselves, read colours from the graphics and the screen, and put the palette
and the window back. The other stages run on Classic, whatever the player's setting is. `-palette ink` runs the whole
check in Ink black; it must end with 0 FAIL too. A row that knows a colour (S1-8a, S2-7, `-revealcheck` T3) wants Classic's
literal on Classic and the palette's role on Ink black.

| Row | What it checks in Ink black | Mutants that fail it |
|---|---|---|
| INK-1 | Developer layout: an empty spot of the top bar is 0,0,0 on the screen, the canvas is #000000, the side and log panes are at most 0x18 | `inkground` (the ground and top bar are Classic's) |
| INK-2 | The log's words are 4.5:1 to 16:1 on their pane | `inklog` (dim log words) |
| INK-3 | The waiting line is 4.5:1 to 16:1 on its plate, over black and over the brightest mat | `inkwaiting` (a dim waiting line) |
| INK-4 | A hit, then low LP: the field's flash and the plate's three red lights, as drawn, are under 0.8 red in linear light over black | `inkflash`, `inkhitlight`, `inkhurt`, `inkdanger` (Classic's red at one of the four) |
| INK-5 | Four decision dialogs: the pane is at most 0x18 on the screen, the header and tabs at most 0x1C, the words 4.5:1 | `inkdialog` (the dialogs' Classic panes), `inkglass` (Classic's see-through pane: the outline shows through) |
| INK-6 | The open log's edge is drawn in #2A2E37; the winner's band and its buttons have one edge round them | `inkedge` (no pane edges) |
| INK-7 | A decision and the gear menu, built in each palette and repainted to the other: every graphic ends as that palette builds it; the decision is not rebuilt; no edges in Classic; some frames apart, every edge comes back | `inklive` (going back to Classic repaints nothing), `inkwrong` (a dialog goes back to a wrong Classic colour), `inkunpainted` (a dialog's pane is not registered) |
| INK-8 | Controls pressed as the palette changes: each rests in its own palette's colour, and an edge added then follows the pressed control | `inkpress` (the edge goes by the rect), `inkheld` (a pressed fill is not repainted) |

INK-7 runs first, before the stage changes the palette, so the run's own palette is compared as it was built. It leaves out
what moves by itself, and the plates' hit and mood lights (INK-4 reads those). In play the mat covers the whole canvas,
also behind the clear top bar, so INK-1's black spot is in the developer layout. The `INK note` line lists the dark blue
fills still on the board: it is for a reader, not a row.

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/board-ink"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -boardcheck "$OUT/out" -boardrows INK- -mute -logFile "$OUT/log.txt"
# a mutant: add  -boardmutant inkflash  (row INK-4 must then fail)
```

### Reveal check switches

`-revealmutant <name>` is read only on a `-revealcheck` run. It sets `BoardView.DebugRevealMutant` (or, for `nodrop`,
`quiet` and `notokens`, the engine's `HumanDuelist.DebugRevealMutant`), so one tray or form behaviour is off and its rows must fail. The
check logs `reveal check: mutant <name>: row <id> must fail` for each row, and at the end says whether exactly those
rows failed. An unknown name logs a `FAIL` line that lists the names. The names and their rows are `RevealMutantRows` in
`DuelController.RevealCheck.cs`. Run each with the `-revealrows` part that holds its rows:

| Mutant | What it breaks | Rows that must fail |
|---|---|---|
| `notray` | Your own tray is never drawn (so its tags and its going can't be seen either) | T1, T3, T4, T5 |
| `earlytray` | A fake tray of theirs is drawn before their message 30 plays, and never empties | T2, T3 |
| `notags` | Tray cards show no fate tag | T3, T5 |
| `staytray` | Trays never close | T4 |
| `noform` | No form is drawn: every prompt is asked one at a time | F1 to F8 |
| `ignoreform` | Confirm sends the defaults, not what you set | F2, F7 |
| `nocount` | The counter is gone and Confirm is on with the wrong number | F4 |
| `gytag` | A monster left out of an N-of-M is tagged "To GY" | F4 |
| `nodrop` | The engine keeps a wrong plan instead of dropping it | F5 |
| `bannerstays` | The zone banner stays up while you check the field | F5 |
| `keepform` | A form survives a concession or a new duel | F8 |
| `nocap` | A form is drawn for 6 or more columns | F9 |
| `noshuffle` | No riffle on message 36 | C1 |
| `quiet` | The narrator says nothing for the reveal and the shuffle | C1, C2 |
| `earlytags` | Predicted tags show while the card is still in the air | T5 |
| `notokens` | Tokens get no form | F10 |
| `uprighttokens` | Token columns and ghosts ignore the position they land in | F10 |
| `cutnames` | Column names are not fitted to two lines | F11 |
| `lowswap` | "Swap" sits low on the ghost, over its ATK/DEF line | F12 |
| `tipover` | Form tooltips open beside the pointer, over the form | F13 |
| `movetip` | The form's tooltips still open while a move is pending | F13 |
| `deadtip` | The position word of a column with no choice doesn't take the pointer, so its tooltip never opens | F10, F13 |
| `widebanner` | The zone banner is always 800 wide | F14 |
| `twoconfirms` | The form stays open to a second Confirm | F16 |
| `menustays` | A card menu opened during the fan stays over the form | F17 |

`noform` also fails rows of `look` and `use` when those parts run: its rows here are for `-revealrows form`.

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/reveal"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -revealcheck "$OUT/out" -mute -logFile "$OUT/log.txt"
grep -c "reveal check: ok" "$OUT/log.txt"; grep "reveal check: FAIL" "$OUT/log.txt"
# a mutant: add  -revealrows tray -revealmutant staytray  (row T4 must then fail)
```

The summon form's pad rows are `-padcheck ... -padrows reveal`; their mutants (`p:noflip`, `p:noconfirm`, `p:blindconfirm`, `p:startconfirm`, `p:oldlegend`)
are `-padmutant` names, in the App checks table above.

### Deck editor check switches

`-editorcheck`, `-padcheck` and `-focuscheck` drive the real editor (JAK-87 stage 1, JAK-88 stage 2). Four things to know:

- **`-editorrows bar`** (with `-editorcheck`) runs only the new top bar's rows (53 rows), for a quick mutant run. **`-editorrows layout`** runs only stage 2's rows, S2-1 to S2-17 (`DuelController.EditorCheck.Layout.cs`; 55 rows). S2-2 and S2-11 live in `-focuscheck`, S2-7 and S2-10 in `-searchcheck`, S2-14 in `-padcheck` (S2-2 also), S2-5 in the text rule of every editor shot.
- **`-editormutant <name>`** (with `-editorcheck`, `-focuscheck`, `-searchcheck`, `-copiescheck`, `-layoutcheck` or `-plaincheck`) sets `DeckEditor.DebugMutant` before
  the editor is built and logs `editor mutant: "<name>"`. It makes the rows that cover that behaviour fail on purpose.
  `-padmutant <name>` (with `-padcheck`) takes the same names when they start with `bar:`, `ban:`, `files:`, `names:`,
  `delete:`, `clear:`, `question:`, `unsaved:`, `recovery:`, `dialog:`, `label:`, `context:` or `barrow`, and, from stage 2, `grid:`, `legal:`, `marks:`, `levels:`, `colour:`, `left:`, `type:`, `bot:`, `help:`, `caption:`, `targets:`, `hints:`, `feedback:` or `savebar:`.
- **The clipboard.** `-editorcheck` and `-padcheck` use the system clipboard (Export, Import from clipboard). They put
  the text back in a `try`/`finally`, but only text can be kept (a picture or files come back empty), and a run killed by
  its alarm restores nothing. Don't keep anything on the clipboard you can't paste again.
- **The window size.** A check run without `-screen-width` and `-screen-height` opens at the check build's saved window
  size (1280x800 on one build), not always 1280x720. Pass both flags when the size matters.

Screenshots: `-editorcheck` writes `redesign-<name>-<w>x<h>.png` (the names are listed in its row above) and `-padcheck` writes `redesign-pad-bar-<w>x<h>.png`. Beside each editor shot, the text rule writes `<shot>-textrule.txt` with the whole list of problems, when there are any (the log line stays cut at four).

| Mutant | What it breaks |
|---|---|
| `bar:modeslots` | Free play puts Recipe, Build around card and Auto-fix at their old x, not the campaign's slots |
| `bar:savegrey` | Save wears the plain button grey, not the blue |
| `bar:noicon` | The bar's buttons draw no icon |
| `bar:narrow` | Save is 30 wide, so its label is cut |
| `bar:notips` | Build around card and Auto-fix have empty tooltips, and free play's "Campaign only" tooltips are not set |
| `bar:placekeys` | Bar buttons, the ▼ menu and the ban list box lose their `#<id>` names, so their pad keys come from where they sit |
| `ban:arrows` | The ban list's `<` `>` arrows come back |
| `unsaved:dotonly` | "● Unsaved" never shows |
| `files:noexport` | The Export to clipboard row does nothing |
| `files:notrap` | The pad's frame is not held inside the Import / Export menu |
| `names:nolabel` | The name menu has no Label / folder… row |
| `names:offpad` | A greyed-out name menu row is a pad item and can be pressed |
| `delete:noask` | Delete deck… deletes at once, with no question |
| `delete:byname` | Delete deck… deletes the file named in the name field, not the one the deck came from |
| `clear:noask` | Clear deck clears at once, whatever the card count |
| `question:start` | The Delete and Clear questions start on their main button, not Cancel |
| `swallow` | Y, LB, RB and View act on the editor under an open panel |
| `context:pill` | Main's change message sits at its old place, over the ban list box |
| `recovery:covers` | The recovery bar hides the change messages, where Main's now moves under it |
| `dialog:panelclick` | A click on a dialog's own panel (not a button) cancels it |
| `label:alwaysdirty` | Setting the label it already has still marks the deck changed |
| `barrow` | **Left** and **Right** on the bar use the usual move, not the bar's row |
| `barrow:hold` | A held **Left** or **Right** at a bar row's end leaves the row |
| `grid:always15` | Main always uses 15 small tiles a row, never the 12 large ones |
| `grid:column` | Down and Up between sections use the index's column, not the nearest x. Its half in `DeckEditor.Pad.cs` (the frame's landing after a section empties) cannot make a row fail: the frame only crosses sections when the section it left is empty, so the removed copy was its index 0, and index 0's column and the nearest x pick the same tile. S2-2b guards that landing itself |
| `legal:nojump` | A click on the red "k problems ▼" label does nothing |
| `marks:nokind` | No kind letter (M, S, T, E) on tiles |
| `levels:nokey` | The Monster Levels chart has no key |
| `colour:goldstarter` | Starters wear the gold frame again, not the star |
| `left:fixed420` | The card in the left panel stays 420 tall |
| `left:longpick` | The warning for a picked copy that doesn't fit is its old two lines, cut at 1440x900 (JAK-219; with `-copiescheck`) |
| `type:floor14` | The editor's floor drops to 14 (`EditorType.Floor`) |
| `type:noscale` | The editor's reading text ignores Settings > Card text size |
| `bot:cancel` | The bot test's Cancel shows even when no games run |
| `help:dim` | The help lines are dim again (low contrast) |
| `caption:grade` | The line under a campaign result carries the grade again ("own 2 · ◆ Near Mint") |
| `targets:chip26` | The role chips are 26 tall, not 36 |
| `hints:both` | The help lines and keys line show after a pad press too |
| `feedback:twice` | A change writes the status line as well as its message (the old Bulk and "Added ..." lines) |
| `savebar:old` | Save's, the rename and the recovery bars go back to the status line's slot, 410,100,690x36 |
| `ban:twins` | The ban list menu lists the current list twice again (its LATEST and HISTORY names) |
| `delete:keepsrecovery` | Delete leaves the deck's recovery copy, and its bar |
| `delete:current` | In the campaign, Delete deck… is offered for the deck you play (the refusal added on 2026-12-12 is skipped) |

**The editor's type** (`EditorType.cs`, JAK-88). `Floor` is a property, 18, or 14 under `type:floor14` (use it where a value is read at run time, never where C# needs a constant). `Reading(size)` is a size at least the floor, times `Scale` (Settings > Card text size, 1 under `type:noscale`). `Size(role)` is a role's size lifted to the floor. `Lift(text, reading)` raises a text's `fontSize` and `resizeTextMinSize`. `CardDetail` has three overrides only the editor sets, all null in the duel: `TextSizeOverride` (the card text's size), `TagSizeOverride` (the tag chips' height and text size) and `FloorOverride` (the printing line's floor, which also shortens its more-line to "+28 versions · 29 copies").

**Pad keys by name.** A bar button, menu, chip, picker or panel button is named `#<id>` and its pad key is that id, wherever it sits (`PlaceKey`): `t:` for the top (`t:save`, `t:banlist`), `s:` for the search column (`s:mode`, `s:chip-<token>`, `s:pick-kind` to `s:pick-sort`, `s:more`, `s:activeleft`, `s:activeright`, `s:scope`, `s:prev`, `s:next`), `p:` for the left panel (`p:add`, `p:side`, `p:removeone`, `p:starter`, `p:related`, `p:favorite`, `p:find`, `p:copies`, `p:passplus`, `p:passminus`, `p:artprev`, `p:artnext`, `p:text`, `p:opponent`, `p:opponentdeck`, `p:play`, `p:cancel`) and `x:` for the middle (`x:legal`, only while the label acts, and `x:problem-<n>`, n the line among the problems).

**Pill words.** `DebugPill` returns the message as drawn, which may end in "…" inside a long card name; `DebugPillWords` returns the whole words. A row that checks the words reads the second.

### Running checks with no pictures

The game ships no card pictures, but it finds them by itself: in `mods/cards/images`, and in EDOPro's `pics` folder when
EDOPro is installed (see [CARD-PICTURES.md](CARD-PICTURES.md#use-edopros-pictures)). On a machine with EDOPro, a check
sees pictures unless you say otherwise. To test what a player without pictures sees (the plain card), give the run an
empty pictures folder and turn the HD folder off:

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/menu-nopics"; rm -rf "$OUT"; mkdir -p "$OUT/mods" "$OUT/out" "$OUT/pics"; "$APP" -mods "$OUT/mods" -pics "$OUT/pics" -hdpics off -menucheck "$OUT/out" -logFile "$OUT/log.txt"
```

All paths are absolute, as for every check. `-plaincheck` needs this setup. The screen checks (`-menucheck`,
`-campaigncheck`, `-shopcheck`, `-themecheck`, `-layoutcheck`) take the **no-pictures audit** at their shots, but only
on such a run:

- **What it does.** It waits for queued plain faces, captures the screen, and reports `FAIL` for each face problem it
  finds (a tagged face with no texture, or a card showing a face that has no tag), each tagged face that looks blank in the capture, and fewer
  faces on the screen than the step expects. Each step's line reads `no pictures: <screen> shows N card faces ...`.
- **With pictures installed it does nothing.** It logs `face audit: skipped "<screen>": N pictures installed`, so the
  run is as it was before plain cards.
- **A run that claims no pictures but has some fails.** If `-pics` names an empty folder and pictures are found anyway,
  the step reports `FAIL`.
- **The end-of-check note.** Each of those five checks ends with `<check> check: note N no-pictures audit steps ran, M
  skipped`. If it says 0 ran, the run wasn't a no-pictures run.

The audit's expected counts are minimums, so a step with an expected count of 0 (the shop's box summary, the Card
Trader in the theme check) can't fail on a missing card; see `docs/dev/TODO.md`, "Plain cards".

Other launch options for checks and screenshots:

| Option | What it does |
|---|---|
| `-mods <folder>` | Use this mods folder |
| `-mute` | No sound this run (the volume settings are untouched). The whole output is zeroed after the limiter, so checks still mix audio and read real levels; no theme is built |
| `-gosecond` | Checks skip the coin toss and give you turn 1; this gives it to the other side |
| `-reducedmotion` | Reduced motion for this run |
| `-dev` | Developer mode in a normal build (F12 panel) |
| `-quitwatchdogtest`, `-quitwatchdogoff` | Windows: hang the quit on purpose, and leave out the timer that ends a hung quit after 10 seconds, or 30 on a run with a `-...check` flag (`QuitWatchdog.cs`). A quit ended by the timer exits with code 1 |
| `-p0 <id\|you> -p1 <id> -deck0 <deck> -deck1 <deck>` | Start straight into that matchup (`you` plays the seat yourself) |
| `-autoclick` | Answers your prompts at random (human play end to end) |
| `-editor <deck> [-editor-search <query>] [-editor-test] [-editor-hand] [-editor-dragtest] [-controllertest]` | Open the deck editor on a deck, with optional search, tester, test hand, drag test or simulated controller (results in Player.log) |
| `-fxshots <folder>` | A screenshot of each kind of animation, then quit. Kinds include `turn-blue`, `turn-red`, `battle-blue` and `battle-red` (the banners in the turn player's colour, JAK-95) and `defeat` (the final blow's plate, JAK-23, saved as `fx-defeat.png`). JAK-98 adds `hit-small` and `hit-large` (half way through the hit's freeze) and `finalblow-stop` (0.12 x the final blow's scale after contact), saved as `fx-hit-small.png`, `fx-hit-large.png` and `fx-finalblow-stop.png`. The game raises `finalblow-stop` before `defeat` (JAK-192), so the shots' queue takes `fx-finalblow-stop.png` on time, before `fx-defeat.png`. Add `-hiteffects bold\|gentle` to choose the look |
| `-displaypx <W>x<H>` | (JAK-212) Pretend the largest display is W x H pixels: the painters (backdrops, mats, HUD shapes, card faces, portraits, the owner-art cap) size themselves for it. Read once at launch; honoured only in the editor, a dev build, with `-dev` or a `-...check` flag (`DisplayScale.cs`) |
| `-hdpics <folder>` / `-hdpics off`, `-pics <folder>` | HD or EDOPro picture folders for this run only |
| `-qaplay <folder> [-qagames N]` | Plays the campaign like a player, logging every problem (seeds are fixed, so two fresh runs play the same duels) |

### Launch times

Every launch writes `startup:` lines to the player log, in every build, with no flag: one line per launch step, a first
line for the time before `DuelController.Start`, and one summary naming the slowest steps. `StartupLog.cs` writes them
and stops after the summary, so it logs nothing during play. (One other line is written when a duel ends: `lookahead:`,
with how many CPU lookaheads ran on scratch duels and how many on the replay path.) How to read them is in
[BUILDING.md](BUILDING.md#reading-launch-times). When you add a step to launch (in `DuelController.Start` or a screen it
builds), put a `StartupLog.Mark("<step>")` after it, so the log keeps naming where the time goes. `-startupcheck` lists
the expected marks (`ExpectedStartupMarks`): add the new one there. A finer piece of a step is a
`StartupLog.Split("<step>: <piece>")` (timed from the last mark or split, logged indented; not a mark, so the check's
list stays as it is); `StartupLog.Detail` adds an untimed line under it.

**Work off the main thread (JAK-198).** Launch makes things it doesn't show yet on workers, with the pattern `CardWear`
uses: `Prepare` starts a `Task.Run` that makes plain arrays only; the main thread makes the Unity objects; every reader
waits first (`PrepareNow`), so nothing is missing, late or different; a per-frame poll finishes the work when the worker is
done, so the wait is normally 0 ms; a worker that fails is logged and its work redone on the main thread.

- The two space mats (`Playmat.Launch.cs`): `Playmat.PrepareSpace` at the top of `DuelController.Start`; `Painted` waits
  for them; the board built at launch shows them black (hidden under the loading screen) until `Update` takes them.
  They are painted at main's 1024x384 whatever the display (JAK-212); on a display over 1x every painted mat is first
  painted at main's size and grown on a thread of its own (`Playmat.StartGrow`), into the same texture, by `Update`
  (`PumpGrowth`): nothing waits for the bigger paint.
  `Mathf.PerlinNoise` gives the same pixels on a worker (the check's hash row).
- Every sound's samples (`Sounds.Launch.cs`): `Sounds.PrepareSamples` on two workers (the menu loop alone, the effects
  and the headliners' show sounds on the other); `Play`, the music start, `HasEffect`, `AddEffect` and the checks' reads
  go through `EnsureClips`. `-mute` takes the same path. `ShowSounds.Register` is no longer called at launch.
- The title wall (`TitleScreen.DrawWall`, `CardArt.Wall.cs`): a face's picture from memory or the disk cache at once,
  never an HD folder's file for a card with an ordinary picture (a card with only an HD one shows that, at the everyday size); the others show the plain card (the game's face for a card without a picture) and fill in
  about 4 ms a frame after the title is up. An HD-only picture takes more than a frame to make, so it is made in steps
  (JAK-199, `CardArt.TryWallPicture`): the file read on a worker, `LoadImage` on the main thread (Unity runs it nowhere
  else; one a frame, about 4 ms for an 813x1185 JPEG on an M4, more for a bigger file), shrunk, mipmapped and sharpened on
  a worker, uploaded on the main thread; at most 4 at once. It is only as big as the face is drawn, uncompressed, and not
  put in the disk cache (compressing is main-thread work). Closing the title or starting a duel stops the fill. A
  `startup: title wall filled in N ms` line follows the summary, with the longest wall work in a frame and the longest frame.
- Story backdrops (`StoryBackdrops`): none loaded at launch (a file check decides which places the painter warms);
  `StoryScreen.Play` loads its queue's places, with their brightness maps, before the first frame. `-themecheck`'s backdrop
  row holds it: no place's art loaded before the first story played (`StoryBackdrops.AnyStoryPlayed`), every place without
  art painted ahead, and every art file loading with its brightness map when asked, or its painting ready if it won't (mutants
  for it: `-startupmutant brokenart`, every art file read as broken; `-startupmutant warmbackdrops`, every art loaded at launch).
- The first free-play duel stays in launch: `-p0`, `-p1`, `-autoshot` and the checks read it as launch ends.

The mat and sound jobs run on their own background threads (`LaunchWorker`), not the thread pool, so a reader's wait can
never run one inline on the main thread. A sound whose samples can't be made, on the worker or on the main thread, is
logged once and left out (a `Play` of it does nothing, as for an unknown name). Each worker logs one line
(`startup:     worker: ... started at, finished at, launch waited N ms`).

The Unity splash is off (`m_ShowUnitySplashScreen: 0` in ProjectSettings; Unity 6 allows it on Personal): the loading
screen is the first thing a launch shows: `DuelController.Start` runs about 0.1 s after the engine starts, and the first
frame with the loading screen is drawn at about 0.25-0.4 s. Before that the window is black for a moment (macOS draws it
before Unity's first frame).

**The loading screen (JAK-197).** `DuelController.Start` is a coroutine: it shows `LoadingScreen` (the logo, a bar, the
word "Loading", on the old splash's colour #1F1F20, above every other canvas), then runs its steps (`Launch`), yielding a frame
after the steps that move the bar by a visible amount (`Loaded`, by the step's measured share of launch: 8 moves, each at
least 1%), and finishes it (a 0.2 s fade, real time) right before `Start done`. Between those frames Unity runs every
component already made, so `DuelController.Update`, `BoardView`, `PadFocus` and `ControllerSupport` hold their Unity
messages through `DuelController.HoldUntilLaunched` (counted for the check); a component you add to launch whose Update
reaches into the controller before its screen is open must do the same, and get a name in the check's guard row. The
screens themselves need no guard: they are all closed during launch. Input waits a little longer: the title and `PadFocus`
act on nothing until `DuelController.InputReady` (launch done, the loading screen faded out, every key and button let go
once, Caps Lock and the other lock keys aside; 2 s after the fade at most, for a stuck key), and the loading screen blocks the pointer through its fade, so nothing
pressed while it shows can skip the title. It is sorted on top again in every `LateUpdate`: Unity drew the board's canvas,
made during the "board built" step, over it for that frame (`Canvas.renderOrder` 1 against its 0) until a `sortingOrder`
change made it sort the canvases again. The window's launch guard (`WindowSize`) waits for
launch to be done, as it did when Start ran in one call. Check flows still start at the end of `Launch`, on a fully built
game. The overlay can never stop launch: if one of its own calls throws, that is logged once and launch goes on without
it. A step that throws leaves the loading screen up with one line saying the game couldn't start and where the log is
(`Application.consoleLogPath`); Esc or the window's close button quits; the exception reaches Unity's log once, with its
stack. The `startup: yields: N frames, M ms waiting for frames` line says what drawing between steps cost. To look at it:
`-loadingshots <absolute folder>` saves the frame as drawn at each new fill (and a failed launch's line once).

## Fonts and text

The game's text is Barlow (reading) and Barlow Condensed (titles, buttons, numbers), with Noto Sans Symbols 2 for symbols
Barlow doesn't have. All six files are SIL OFL 1.1, unmodified, in `unity/Assets/Resources/GameFonts/` (not
`Resources/Fonts/`, which is the Back Alley stencil's folder). Their licences are in `LICENSES/`, copied into every
build's `licenses` folder and shown in About's third-party reader; the sources and checksums are in
[THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md). Code is `unity/Assets/Scripts/Typography.cs`.

The type scale (`TextRole`, `UiTheme.Floor` = 14, `UiTheme.Size`, `UiTheme.RoleFor`, `UiTheme.Mapped`) is in `UiTheme.cs`.
Part R2 of the spec applied it to the shell screens; part R3 applied it to card faces, slab labels and the deck editor
(`docs/dev/TYPE-AND-FONTS-SPEC-2026-11-21.md`, "As built: R2" and "As built: R3").

**Putting text on screen.**

| You want | You write |
|---|---|
| Body text at a literal size (as before) | `Ui.Text(rt, text, 18, color)`: Barlow Regular at that size |
| Text at a scale role | `Ui.Text(rt, text, TextRole.Body, color)`: the role's size and face. `reading: true` for card text, the log and dialogs (Settings > Card text size scales those only) |
| Bold | `Typography.Strong(text)`. Never `FontStyle.Bold` |
| Italic (quotes, flavour text, hints) | `Typography.Italic(text)`. Never `FontStyle.Italic` |
| Bold that can be switched off (a picked tab) | `Typography.Weight(text, on)`: it puts back the face the text had |
| A number that changes while it's on screen (LP, DP, pile counts, prices) | `Typography.Counter(text)`: fixed-width digits |
| A number outside the scale (LP, pile counts, the turn disc, the results' DP total) | `Typography.Hero(text)`: marks it; the text rule skips it (`Typography.IsHero`) |
| A main-street or alley title | `UiTheme.Current.Title(text)` (Barlow Condensed Bold; the alley's stencil when it's there) |
| A hint on the duel mat (the waiting line, the pile labels) | `Ui.HintPlate(text)`: a dark plate (`#0A0E16` at 0.85, padding 8 and 3) that hugs the text, sits behind it, takes no clicks and hides while the text is empty |

Each weight is its own font file, so there is no synthesized bold. `Strong` picks Barlow SemiBold, or Barlow Condensed
Bold for condensed text and for text at size 30 and up (the Title and Display roles). Buttons use Barlow Condensed
SemiBold. `Strong` is always upright: there is no bold italic. Rich text `<b>` and `<i>` still draw as synthesized
styles on Barlow: about 100 script lines use them, listed as `# faux` lines in the glyph corpus. Don't add more; use a
separate text with `Strong` or `Italic`.

### Palette rows in -themecheck and -hovercheck

`DuelController.PaletteCheck.cs`. The player's Colors setting never reaches a check: every check run starts on Classic.
Add `-palette ink` to run any check in Ink black. Those runs are for looking at screenshots; rows that assert a Classic
color fail.

Each row has a mutant, `-palettemutant <name>` (read only on a check run):

| Row | Mutant |
|---|---|
| The contrast table (`ThemePairs`), one row a theme. Classic must miss exactly `ThemePairs.ClassicExempt` | `contrast` |
| Declared spots of empty ground are #000000 on the screen as drawn | `ground` |
| Declared spots of panel fill are above 0 and at most 0x18 | `panel` |
| Ink black draws its edges on Campaign, and Classic has none | `edge` |
| An edge taken away and set again in one frame is there after it | `doomed` |
| Each of the ten screens that stay navy, made anew in both palettes, keeps every color and has no edge | `hold` (every one), `hold:<site>` (one), `hold-each` (one at a time, a failed row for each) |
| The shop, Card Trader, Album and deck editor are built again after a change of palette | `rebuild` |
| The search boxes of the shop, trader and editor keep their words when built again | `typed` |
| The editor's bot test words and the Album's worn cover are drawn again when built again | `stale` |
| The lesson's prep card is built again after a change of palette | `prep` |
| Settings' Colors row changes the open screen at once, and back | `settings` |
| A missing or unknown saved palette is Classic | `pref` |
| The setting is saved and loaded through `ColorSettings`, under a scratch key; the player's own is left alone | `unsaved` |
| Every flag that starts an automated run counts as a check run (`CheckRunFlags`), so it starts on Classic | `flag` |
| (`-hovercheck`) A button at rest takes the new palette and comes back; one on a navy screen doesn't move | `repaint` |
| (`-hovercheck`) A hint plate takes the new palette and comes back; one on a navy screen doesn't move | `plate` |

Some mutants show in more than one row. `ground` and `panel` fail that row on every Ink black screen it is read on.
`rebuild` and `settings` leave a screen navy, so its black-ground row fails too (and, for `rebuild`, its panel row).
`hold` also fails `-hovercheck`'s navy button and plate rows.

A screen that stays navy names each of its holds: `UiTheme.Hold(Palette.Classic, "recipe-list")`. List the name with its
screen in `DuelController.PaletteCheck.Held.cs`. The row fails when a listed hold isn't met or a met one isn't listed.

A screen in `PaletteRebuild` that skips work when nothing changed ("same key, return") must clear that key where it makes
the label or holder the key is about. `Forget` empties only what pointed into the old canvas; a string or a number stays.

`-palettefresh` on any check run builds the shop, Card Trader, Album and deck editor again at their first opening
(`PaletteRebuild`), with the palette as it is. Run `-shopcheck`, `-albumcheck` and `-editorcheck` with it after changing how
one of them is built: no row may fail that passes without it.

### Text sizes

New shell text takes a `TextRole` through `Ui.Text(rt, text, TextRole.Body, color)`, never a bare number. Sizes at 1080:

| Role | Caption | Small | Body | Label | Subhead | Heading | Title | Display |
|---|---|---|---|---|---|---|---|---|
| Size | 14 | 16 | 18 | 20 | 22 | 26 | 34 | 60 |

- **The floor.** Best fit may not go below `UiTheme.Floor` (14). A size worked out in code goes through
  `UiTheme.Mapped(literal)`, which picks the nearest role.
- **One line that may not fit** (a name, a deck, a line whose whole text is a hover away): `Ui.OneLine(text)`. It tries
  smaller sizes down to the floor (or the `min` you pass), then cuts with "…". The cut keeps rich-text tags, a literal
  `<` and whole surrogate pairs.
- **Long reading text in a fixed box:** `Ui.FitOrScroll(area, text, max, min, ...)`. It shrinks to `min`, then scrolls
  (wheel, drag, scrollbar). It never cuts.
- **Hero numbers** (LP, pile counts, the turn disc, the results' DP total) stay outside the scale: mark them with
  `Typography.Hero`.

**Text on a card or slab** is judged in screen pixels, not at 1080: 7 px for names, chips and stats, 8 px for card text.
- **Face variants** (`FaceVariant`, `CardFace.VariantFor(layout, widthPx)`, by the face's width on screen): a Compact face
  under 52 px is the name alone (`CompactNameOnly`); a Standard face under 200 px has no text box (`StandardNoText`: a
  bigger name, the type line from 150 px, the window and chip); Full has everything.
- **Elements drop in a fixed order** when they can't meet their floor: card text, type line, chip words, then the chip;
  a Link rating; ATK/DEF becomes ATK, then goes. Names never drop: they end in "…".
- **`CardText`** (CardView.cs) marks text drawn on a card (the live stat strip, NEGATED, "set this turn", counters, SET, a
  set card's peek, the rarity mark, slab label rows) with its floor in screen pixels and refits it when its size on screen
  changes (a scaled parent, a window resize). The text rule judges it against `CardText.FloorPx`. Plain faces drawn into
  textures are checked by `-plaincheck` step 17 (`CardFace.DebugTexts` lists each text's size on screen).
- **Foil regions follow the variant** (`PlainCards.FoilRects(layout, fit, variant)`; `CardFoil` passes the face's own), so foil never covers a
  drawn name.

**The text rule** (`DuelController.TextRule.cs`) checks every visible text at each screenshot of `-layoutcheck`,
`-campaigncheck`, `-menucheck`, `-shopcheck`, `-themecheck`, `-alleycheck`, `-tagcheck`, `-aboutcheck`, `-editorcheck`,
`-searchcheck`, `-focuscheck`, `-copiescheck` and the list in `-replaycheck`. Each shot logs `text rule on <shot>: ...` and fails on:

- text drawn under the floor at 1080 (best fit at the size it came out; scaled parents and `<size=N>` runs count);
- clipped text: characters lost to the box, or best fit at its minimum and still too big (a cut ending in "…" passes);
- a word wider than its box;
- lines that spill out of their box by more than the leading;
- one-line text that runs sideways off the screen, or into another text or a button it isn't part of.

`TextRule(shot, report, floor, listFolder)` takes the floor for the deck editor's own texts. The editor's checks pass `EditorShotFloor` (18); every other text on the shot, and every other check, keeps 14 (`UiTheme.Floor`). A text counts as the editor's own when it is on `DeckEditorCanvas`. These stay at their own sizes and are exempt from 18: the reading view (`Reading`), Find in packs (`FindPacks`), the More panel's inside, hover tooltips (shared UI, like the Picker panels; the spec's 4.4 does not list them, decided 2026-12-11), and the marks on card tiles, found by name (`Kind`, `Limit`, `StarterStar`, `PickChip`, `PickWarn`, each under a `CardView` on the editor's canvas, on any check's shot of the editor), which keep the card face's floor of 7 px on screen. With `listFolder`, the rule also writes `<shot>-textrule.txt` beside the shot.

`Clip` measures a word as the screen draws it: with the text's own settings, at its pixels per unit (JAK-191). `AlbumScreen.FitLines` measures the same way (JAK-114).

It skips hero numbers, text that is faded out (alpha under 0.1), and text under a screen drawn over the whole window.
Card and slab text is judged against its own floor (above).
A problem must still be there 0.4 s later on the same text. The first call also runs a self-test on a probe canvas, so
the rule can fail.

The exclusion list is `TextRuleExclusions` in that file; the log names it. Today it holds one area:

| Skipped | Why |
|---|---|
| The board in its developer layout (F12) | A tool, not a player's screen. The spec wanted the list empty; this stays as the one exception |

**Missing fonts.** If a face's file isn't in a build, that face draws in Unity's built-in font with a warning in the log,
and `Strong` and `Italic` use the built-in font's own bold and italic. `-typecheck` fails when a file is missing.

**Symbols and other scripts.** Unity draws a character Barlow lacks from each face's fallback list (set in the font's
import settings): Noto Sans Symbols 2 first (stars, triangles, shapes), then named system fonts (Helvetica Neue, Arial,
Segoe UI Symbol, Segoe UI, Yu Gothic, Meiryo, Microsoft YaHei, MS Gothic, Hiragino Sans, PingFang SC and others) for
arrows, Greek letters, the katakana middle dot and CJK characters. A character outside the Basic Multilingual Plane (an
emoji) can't be drawn by legacy `Text`: use a drawn icon or a BMP symbol (the pin badge is "●" for this reason).
`-typecheck` says which font draws each fallback character. This is confirmed in a built Mac app; Windows is not tested
yet.

**Fixed-width digits.** `TabularDigits` gives every digit the width of the widest digit at its size, so "1111" is as wide
as "8888" and a rolling number doesn't shift sideways. Code that places something after a counter should measure it with
`TabularDigits.PreferredWidth(text)`, not `text.preferredWidth`.

**The glyph corpus.** `unity/Assets/Resources/glyph-corpus.txt` lists every non-ASCII character the game's own strings use
(string and char literals in `unity/Assets/Scripts/`, every file in `campaign/` and `personalities/`), and the
rich-text `<b>`/`<i>` lines. `-typecheck` checks that some font draws each one. Run this after adding a symbol or other
non-ASCII character to a string:

```bash
python3 tools/glyph_corpus.py
python3 tools/glyph_corpus.py --check
```

The first rewrites the file; `--check` writes nothing and exits 1 when the file is stale. `harness --texts-check` runs
the same check and fails on a stale corpus. Commit the new file with your change.

## Sound and music

Every sound is synthesized in code: no audio files ship with the game.

**Effects** (`src/Ygo.Engine/Audio/Sfx.cs`, prize chimes in `Sfx.Prize.cs`): 43 effects made from tones with pitch
sweeps, filtered noise, envelopes and a little echo.

- **Duels:** draws, shuffles, cards moving and landing, Set (`set`), banish (`banish`), flips, summons (normal, special,
  and a bigger one for Level 7+ and Extra Deck monsters), activations, two kinds of negation, attacks and their impact,
  destruction (a card sent to the Graveyard plays `destroy` quieter), damage (heavier at 2,000 or more), LP ticks, LP paid
  and gained, the coin (`coin_spin`, `coin_land`), a phase tick (`phase`, with the Battle Phase banner and with a phase's pulse), a tick as a chain link resolves
  (`chain_resolve`), each new turn, and a win fanfare, a falling loss or a draw chord (`draw_game`).
- **Packs and menus:** the pack tearing open, a chime for rares and a burst for Ultra and above, clicks, hovers, DP
  counting in, level-ups, Card Tokens, and a buzz when something can't be done.
- **Prized moments:** chimes for a Gem Mint slab or a top rarity landing face-up, tuned to the duel's music.

Effects are timed with their animations and follow the duel speed (none at the fastest speeds, where animations are off
too).

**Volumes and the mix** (`Sounds.cs`, `SettingsSound.cs`, `OutputLimiter.cs`; spec
[AUDIO-PASS-1-SPEC-2026-11-20.md](dev/AUDIO-PASS-1-SPEC-2026-11-20.md)):

- Four saved volumes: Master over Sound effects, Music and Interface sounds (default 65%). Interface sounds (clicks,
  hovers, errors, the deck editor's change sounds) no longer depend on Sound effects. Sliders move in 5% steps.
  `Sounds.MigratePrefs` converts old settings once: the saved interface volume becomes interface x effects, rounded to 5%.
- Settings also has Reactive music and Mute in the background (on by default; the game fades out in 0.25 s while another
  window is in front). Check runs ignore real window focus, so a check never goes quiet.
- The whole output goes through a lookahead limiter (`src/Ygo.Engine/Audio/Limiter.cs`, run in `OutputLimiter`'s
  `OnAudioFilterRead` on the listener's own GameObject): peaks stay under -1 dBFS. The gain recovers with a 120 ms
  release; `--audio-check` allows 350 ms to be back.
- Tonal effects (`Sfx.TunedRoots`) are moved to the music's key, with no random pitch; with Music or Master at 0 they play
  at their own pitch. A chain's activations step up by `Sfx.ChainSteps` (root, 2nd, 5th, octave); a chain of two or more
  ticks back down as it resolves, one tick per highest link activated.
- Packs and the grading desk call `PackSounds` (a tick per card dealt, rising; rarity chimes). A rebuilt pack screen must
  keep calling it.
- Hover plays only when the pointer moves onto a button or the keys or pad move focus (`Sounds.HoverSounds` turns it off).
- Voices: 16, one sound each; stealing spares prize chimes. After an output-device change the music restarts.
- Sound log: automated runs keep a log of every `Sounds.Play` (name, group, volume, pitch, played or why not); the checks read it.

**Music** (`src/Ygo.Engine/Audio/Sfx.Themes.cs`): a calm loop for the menus, and 19 duel themes written as chords, a
melody and a groove. Each renders as seven layers of the same length that loop in sync: bed (pad and bass), drums,
lead (the tune), drive (for low LP), dread (you're low), hope (they're low) and lethal (a heartbeat while a finishing
attack is pending). Each theme also has a sting, a victory and a defeat ending. The 19 themes:

- the everyday duel music;
- one per band (Beginner, Novice, Intermediate, Advanced, Expert, Master, Gauntlet);
- one for the Tag Cup finals;
- one per special guest (Ines, Nocturne, Rhea, Seraph), and Ilse's and Vera's, which are copies of Nocturne's (3 semitones
  up) and Rhea's (2 down) until they get their own (`Transposed` in `Sfx.Themes.cs`);
- the Back Alley's everyday music, Orvel's Table and Nyx's Table;
- No Limits (written for the locked No Limits table).

Who gets which (`src/Ygo.Engine/Campaign/BossMusic.cs`):

- each circuit's last match plays its band's theme, every circuit in a band in its own key;
- all four Tier 0 Gauntlet matches play the Gauntlet theme, a semitone higher each match;
- each Tag Cup final plays the Tag Cup theme, and each guest plays theirs, one on one or in tag;
- in the Back Alley, Orvel's and Nyx's tables play their own themes at their host's seat; elsewhere the alley's music,
  a fourth up for a table's closer or headliner and for an encore;
- every other duel plays the everyday theme.

A boss's versus screen plays their sting and builds their theme on a worker thread (about a second); a duel whose
theme isn't built yet plays the everyday one until it is. Only themes in use stay in memory, and none are built while
the game is muted or the music is off. During the duel (`Sounds.DuelState`) the layers start with bed and drums; the
tune comes in once the boss's ace is out and stays; at a quarter of the LP or less, drive comes in with dread or hope;
an attack that would end the duel drops everything to the heartbeat within a third of a second (and brings it back as
fast if it doesn't); at the end the theme stops for its ending. Reduced motion makes every change a two-second fade;
Reactive music off keeps bed, drums and tune steady. A duel paused under the menu or Settings keeps its theme at half
volume (`Sounds.PauseDip`, set in `DuelController.UpdateMusic`).

Listen without the game:

```bash
harness --export-sounds build/sounds
```

It writes every effect as a WAV, `tour.wav` with all of them in a row, each theme's layers in `themes/<name>/`, and
`themes/demo-<name>.wav` (a whole boss duel's music in order; `themes/demo-guide.txt` has the timings).

## Historic decks

`decks/history/` holds 74 real tournament lists, one for each deck in the game's competitive history from 2004 to 2026,
with their stories (`#era`, `#tier`, `#about`, `#why`, shown in the deck editor). `campaign/history.json` is the
catalog. Each deck has its own fictional duelist in `personalities/`.

**Credit and names.** A deck's `#source` line names its source, event and placing, but **never the player**: real
people's names never appear in the game. The builders are credited in
[decks/history/SOURCES.md](../decks/history/SOURCES.md).

**Ban lists.** `lflists/history.lflist.conf` holds the TCG Forbidden/Limited list in force for each deck's format (41
lists from April 2004 to October 2026: Format Library's, with the October 2026 list added by hand). Each deck names its list in a `#banlist` line, and the
deck editor switches to that list when it opens the deck. All 74 decks are legal under their own list
(`--deckbuilding-test` and `tools/check_history_decks.py` check it).

**Original card versions.** Decks from 2004-2005 play cards as they read then: pre-errata entries from
`cards-unofficial.cdb` and Goat-format entries from `goat-entries.cdb` with their `goat/` scripts (all in BabelCDB). The
engine loads them next to the current cards; they count as the same card for deck limits. `campaign/texts.txt` says
which text was in force when ([docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md](dev/CARD-VERSIONS-SPEC-2026-11-03.md)).

**Refreshing the lists.** Run from the repository root.

Fetch the lists again (Format Library's API through early 2026, YGOPRODeck's YCS Houston 2026 Top 32 for October 2026;
one request every 1.5 s):

```bash
python3 tools/fetch_history_decks.py --only goat-control
```

Leave out `--only` for every deck, and add `--force` to fetch decks that already have a list. It writes
`decks/history/<id>.ydk` (its `#source` line without the player's name) and the full credit to `SOURCES.md`.

Map card ids the engine doesn't know (such as EDOPro's temporary pre-release ids for the newest cards) by name, and
report any card without a script (needs `data/ygoprodeck/cardinfo.json`):

```bash
python3 tools/check_history_decks.py --fix
```

Fetch the ban lists again:

```bash
python3 tools/fetch_banlists.py
```

A full rewrite drops lists added one at a time with `--list "<Month Year>"`; the script's header says how to re-add
them.

### When EDOPro renumbers pre-release cards

The newest cards first arrive under temporary pre-release ids (`100458001` and so on). When they come out officially,
EDOPro gives them their real ids and drops the old ones. A player's save, decks, replays, seen log, favorites and art
styles may still hold an old id, so the game maps each old id to its new one as it loads them
(`src/Ygo.Engine/Campaign/CardRenumbers.cs`, from `campaign/card-renumbers.txt`). Copies, deck slots, pins, rarities,
printings and counts all move with the card. A card held under both ids is merged: the Scorebook's plays and finishes
add up, and a wishlist keeps the larger count (it is a target, not a tally). Nothing is lost and no DP changes.

In the save, only fields known to hold a card id are mapped. `CardRenumbers.IdFields` lists them by line key and word
(copies, the wishlist, set completion, the Album's front and shelf, stakes and antes, Moth's rail and van shelf, alley
and bracket opponents' added and cut cards, Unlisted pages, story grants, the Scorebook's cards and hands, Time Capsule
pins, run decks and packs, and Last call's offer). Every other line and field is left as written, even when its value
looks like an old id: DP, the ledger, counts, prices, seeds and deck names. A new save line goes in `IdFields` if it
holds a card id, or in `CardRenumbers.KeysWithoutIds` if it doesn't. `--renumber-test` reads every key the engine
writes (from its source and from saves) and fails on a key in neither list.

Other places that hold an id are covered too. A replay's declared card (an AnnounceCard answer) is played back under
the new id. In the app, a picture still named by an old id (in `mods/cards/images`, the HD folders or a style folder)
is used for the new id when the new id has none (`CardRenumbers.OldIdsOf`, in `CardArt.FindFile`).

Known limits:

- The Scorebook's deck rows keep the hash they were saved with (`careerdeck`). A deck that held an old id hashes
  differently after the update. Its next duel starts a new row under the same name, as an edited deck would.
- A replay is played back under the new ids. If a renumbered card's script changed, the replay may not match the duel
  as it was played. Of the first batch, 22 scripts are unchanged and 11 differ by 3-9% (a set name and an operation
  hint).

After a card update ([BUILDING.md](BUILDING.md#update-to-the-newest-cards)), make the table for the cards that moved:

1. List the scripts that moved. In `vendor/CardScripts`, compare the old commit (the one the project pinned, from
   `git ls-tree HEAD vendor/CardScripts` at the repository root) with the new one:

   ```bash
   cd vendor/CardScripts
   git diff -M50% --name-status <old> <new> | grep '^R.*pre-release/'
   ```

   Each `R<similarity>  pre-release/c<old>.lua  official/c<new>.lua` line is a pair.
2. Check each pair is the same card: in the old commit's `.cdb` files (`git -C vendor/BabelCDB show <old>:<file>.cdb`)
   and the new ones, the old and the new id have the same type, ATK, DEF, Level, Race and Attribute. Names often change,
   so don't match by name. Also check that every id that left the card data has a pair (or is meant to go).
3. Append the pairs to `campaign/card-renumbers.txt` under a dated header (`# YYYY-MM-DD: <set> official release`), one
   `<old> <new>` per line. Never edit or remove a pair that has shipped: old saves may still hold it.
4. Regenerate what depends on the card data, then run the checks:

   ```bash
   dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --ocg-imports
   python3 tools/glyph_corpus.py
   dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --export-cards unity/Assets/StreamingAssets/cards.bin
   dotnet build/bin/Ygo.Harness/Release/net7.0/Ygo.Harness.dll --renumber-test
   python3 tools/check_history_decks.py
   ```

   `--renumber-test` fails if an old id is still in the card data or a new id isn't a real card with a script. Also
   search `campaign/`, `decks/` and `personalities/` for the old ids: content should name the new ones (the table only
   covers the player's files).

## Replays

Every duel is recorded as its recipe (seed, flags, decks) and each answer either player gave. The core is
deterministic (that's the second core patch's job), so feeding the answers back replays it move for move.

- **Format** (`src/Ygo.Engine/Replays/Replay.cs`): a binary record, deflated and base64-encoded behind a `YGOR1:` prefix
  (about 1,000 characters). The file and the share code are the same text. Versions: 2 added tag partners, 3 the looks of
  your copies, 4 their slabs, 5 each side's mat, 6 the shuffle after a Deck look. Older replays still load; a replay
  with neither a mat nor the shuffle flag is still written as 4 so older games can read it.
- **Where:** the last 30 finished duels in `mods/replays/recent`, replays you keep in `mods/replays`, Replay Lessons in
  `mods/replays/lessons`.
- **Card database:** each replay stores the card count it was recorded with. A different count may mean changed cards,
  and the game warns that the replay may play out differently.
- **Checks:** `harness --replay-test --games 12` round-trips bot duels through codes and compares every core message;
  `-replaycheck <folder>` checks playback in the app. `harness --show-replay <file>` prints a saved replay's
  play-by-play.

## Rarity and foil showcase

Cards are drawn with their rarity's finish (26 finishes; the player's view is in [PLAYING.md](PLAYING.md)).
Printings come from `printings.bin` ([BUILDING.md](BUILDING.md#7-export-the-printings)).

`-foilshowcase <out.png>` shows one installed card per finish under a fixed light and saves a screenshot; two runs
give the same picture. Its options:

| Option | What it does |
|---|---|
| `-foilcards id,id,...` | Which cards |
| `-foilrarities r,r,...` | Forces each card's rarity (Rarity names, e.g. `UltraRare`) |
| `-foilall` | All 26 finishes |
| `-foillight x,y,hover` | Moves the light (`drift`: live, as in play) |
| `-foilsweep N` | N shots (`out-1.png`...) as the light crosses the cards |
| `-foilstrength s` | Foil strength |
| `-foilintensity subtle\|standard\|vivid` | The Foil intensity setting for this run |
| `-foilboard` | Adds a copy at board size and strength |
| `-foilslabs` | Slabs instead; `-foilslabs labels` (every grade's label at every size, a `slabfit:` log line each) or `-foilslabs context` (slabs on the grounds they're seen on) |

Related: `-gradeshowcase <folder>` (every grade's wear side by side), `-slabreveal <folder>` (the Grading Desk's reveal
frame by frame; add `-reducedmotion` for the calm one), `-foiltilt x,y` and `-cardtilt on|off`.

`tools/foil_shots.sh <folder>` saves the standard set from the built app (and fails if a slab label doesn't fit);
`tools/foil_compare.py <before> <after> <out>` lays two sets side by side in `<out>/index.html`.

## Downloading card pictures

The harness can download YGOPRODeck's small card pictures (168x246) into a folder, for your own use (the game itself
never downloads pictures). It goes a few at
a time at no more than 8 per second, skips pictures you already have, and can be stopped and resumed:

```bash
harness --download-pictures data/ygoprodeck/cardinfo.json mods/cards/images
```

**Personal use only. The images are © Konami. Never share them or commit them.** `mods/` is git-ignored so they stay
out of the repository; don't copy them anywhere that is shared, and never attach them to an issue.

## Before you send a change

Run the checks that cover what you touched. The usual set:

```bash
harness --campaign-test
```

```bash
harness --deckbuilding-test
```

```bash
harness --texts-check
```

```bash
python3 tools/check_history_decks.py
```

For a change to the Borrowed Road (`campaign/road.txt`, `Road*.cs`, `Souvenirs.cs`, `Rated.cs`), also run:

```bash
harness --road-test
```

```bash
harness --road-check
```

`--arbitrage` (its Road loops alone: `--arbitrage --only Road`) must still report nothing DP-positive. `--road-sim` is a
study, not a gate: run it from a harness copy when you change the generator or the numbers.

For a change to New Game+ or the Champion's Circuit (`ngplus:` lines in `campaign/circuits.txt`, `Circuits.MigrateChampion`,
prize keys, kept recipes, `TagPartners`), also run `harness --champions-test` and `harness --arbitrage --only Champions`, and
for screens the `-championscheck` app check.

For a change to the Scorebook (`campaign/accomplishments.txt`, `Accomplishments.cs`, `CareerStats.cs`, `DuelStats.cs`), also
run:

```bash
harness --career-test
```

```bash
harness --arbitrage --only Career
```

and for screens the `-careercheck` and `-scorebookcheck` app checks, each from a fresh `-mods` folder:

```bash
APP="$PWD/build/qa/Duel Circuit.app/Contents/MacOS/Duel Circuit"; OUT="$PWD/build/qa/checks/scorebook"; mkdir -p "$OUT/mods" "$OUT/out" && "$APP" -mods "$OUT/mods" -scorebookcheck "$OUT/out" -mute -logFile "$OUT/log.txt"
```

In a champion lap the Scorebook's repeat pay is 28,800 DP with every stunt earned (JAK-154: each win pays its four highest
repeat amounts, at most the win's DP; it was 6,750 before).
Loop K14 in `--arbitrage --only Career` runs three such laps.

For a change to the secrets (hidden entries in `campaign/accomplishments.txt`, `Secrets.cs`, `Accomplishments.cs`,
`DuelTally.cs`, `DuelStats.cs`, `CareerStats.cs`, `LiveDuels.cs`, the secret backs and tints in `Road.cs` and `Souvenirs.cs`, the
gift recipe in `RecipeBook.cs`, the hidden guest in `Guests.cs` and `campaign/guests.txt`, the hidden Tag Cup in `Profile.cs`
(`TagCup`, `Circuits`) and `campaign/circuits.txt`, the pack marks in `TournamentShelf.cs` and `LastCall.cs`, the `guest:` and
`tagcup:` events in `CalendarSchedule.cs` and `campaign/calendar.txt`, the hint pools in `campaign/shop.txt` and `campaign/alley-voice.txt`), also
run:

```bash
harness --secrets-test
```

```bash
harness --arbitrage --only Secrets
```

For the hidden Tag Cup, also run `--calendar-test`, `--seat-decks-test`, `--campaign-test` and `--arbitrage --only Champions`.

And for screens the `-secretscheck` app check, from a fresh `-mods` folder with `-mute`, then each `-secretsmutant` of the
rows you touched.

**Screen events.** A screen that can find a secret calls `CampaignState.RaiseSecret(<name>)`. It asks `Accomplishments.Raise`,
which finds each hidden `event` entry with that `event:<name>` whose other checks hold, then queues the Found card and the
scenes and saves. The four calls are the bell (`CampaignScreen.Alley.cs`), a passed lesson (`DuelController.cs`), Gus's Pick
(`ShopScreen.cs`) and the postcard (`CampaignScreen.RoadLog.cs`). A found entry is skipped, so raising an event again changes
nothing. The card isn't in the save: if the game closes before the campaign screen shows it, the record, the reward and the
scene stay.

**What only the loaded game knows.** `CampaignState.BindSecrets` gives the engine its `SecretFacts`: signatures, base codes,
the decks sold ready to play, a card's first year and the shop's year. It then calls `Accomplishments.CheckNames`, which
reports characters and cards that don't exist (JAK-230). Checks that can't hold together are reported when the file is parsed.
Both go to the log as warnings that start with `accomplishments.txt:`.

**A hidden guest.** Screens that list guests or count them use `GuestList.Listed`, not `All`. Pickers that name
duelists ask `CampaignState.MayShow`, which is false for a hidden guest you haven't beaten.

**A hidden Tag Cup.** A `hidden: secret:<id>` line in `campaign/circuits.txt` sets `TagCup.HiddenUntil`. Two questions follow, and
they are not the same:

- `TagCup.Hidden`: the cup has the line. Ask this wherever Tag Cups are read as a source of decks, prices, champion decks or
  meetings, and skip the cup. The answer stays true after the secret is found.
- `Circuits.IsTagCupListed(cup, profile)`: the cup shows on this save. Screens that draw or count cups loop over
  `ListedTagCups(profile)`, which returns indexes into `TagCups`. `IsTagCupOpen` is false for a cup that isn't listed.

Using the second for the first brings every leak back once the secret is found. Step `leaks` runs both ways for this.

`Circuits` loads before the secrets, so whoever loads both must call `Circuits.HiddenCupProblems(accomplishments)` once, before a
save is read. It returns one line for each cup that names no secret, and keeps that cup hidden from then on. Without the call, a
cup whose secret was removed can still show on a save that found it. The app calls it first in `BindSecrets`, above the early
return for a missing `accomplishments.txt`, and logs each line as a warning that starts with `circuits.txt:`.

`RecordTag` adds a win against a hidden cup's duelist only when the save has already beaten them. When one win clears the
circuit and finds the secret, `CampaignState.FoundWith` keeps the cup out of the results, because the Found card names it.

**A dropped calendar event.** `CalendarSchedule.Check` removes an event whose Tag Cup doesn't exist from `Events` and adds a line to
`Notes`. The app logs notes as warnings. Only `Problems` and what `Check` returns turn the calendar off.

**The days won.** `Career.WonDays(week)` lists the weekdays won in that week, 0 for Monday. It is empty for any week but the one
the save's records belong to. Those records are only dropped when the next duel is counted, so pass the calendar's own week.

**What the secrets keep in the save.** No kind of line is new, so an old save loads unchanged and nothing is worked out
from its past.

| What | Line |
|---|---|
| A found secret | `acc <id> ...` |
| The counters | `career sinceconcede <n>`, `career assists <n>`, `career choosesecondwins <n>` |
| A deck's run of wins | `career deckrun-<hash> <n>`; `<hash>` is `CareerStats.Hash` of the main deck in base codes, in decimal |
| Passes of each of Gus's three lessons | `career lesson-<lesson id> <n>` |
| A scouting report opened today | `career scouted-<character> <day + 1>`; other days' lines are dropped when one is written |
| A card back or a tint | `roadsouv <id>`; once worn, its `roadequip` line |
| The gift recipe | `unlock secretrecipe:<deck>`, and its `recipeat` stamp |
| The set of a Tournament Pack bought today | `calendarbought <day> <n> tpack:<set code>`, beside the product's own `product:` line; gone when the day turns |
| The weekdays won this week | `careerweekset <week> windays <days>`, as for the weekly challenges |
| The hidden Tag Cup | As any Tag Cup: its wins by its place in `circuits.txt`, its prize by its name |
| A live duel's deck | An optional seventh field on `liveduel`: the played main deck's hash |

- **A deck's run** grows on a win with your own deck, tag duels included, that ended by LP, deck-out, a card's win or a
  Yata-lock. Any counted loss with that list ends it: played out, turn cap, conceded or left. A draw, a turn-cap win, a
  loaner and other decks leave it alone. The run belongs to the list, not the deck's name. A changed main deck starts a new
  run, and the old line is dropped unless another deck in the Scorebook's deck table has the same list.
- **A duel left mid-way** ends the run of the deck that was played, even if a partner's loaner marked the duel as a loaner.
  A `liveduel` line with no hash (an older save) ends the run of the list last played under the deck's name.

For a change to the parts of the day (`campaign/daytime.txt`, `campaign/shop-hours.txt`, `Daytime.cs`, `DaytimeSchedule.cs`, the
slot and First Light parts of `GameCalendar.cs`, the `CoinToss` calls), run:

```bash
harness --daytime-test
```

```bash
harness --arbitrage --only Daytime
```

```bash
harness --texts-check
```

and for screens `-daytimecheck`, `-firstlightcheck` and `-lastcallcheck`, each from a fresh `-mods` folder with `-mute`. Time pays no DP and First
Light pays nothing: `--arbitrage --only Daytime` runs D11 (the Midnight Open at Late for cost 1: entered, re-entered, an old
save's entry resumed in the Morning, refused before Late) and D12 (70 days of calling the toss against the coin, full days
and Close up after one duel) and, for Stage D2, D1-D8 (`Arbitrage.Daytime.cs`) and fails when any loop is DP-positive. D1-D8 buy Last call and Overtime at
the quote, open, refund, sell and grade to 10s: D1 One short at every rarity and era band, D2 Box end for every set that can be
drawn, D3 the Unmarked bag for every year bracket, D4 a Binder page for every shop year, D5 the Last Tournament Pack, D6 14 days
of 10 Pick packs plus Last call plus Overtime with everything sold (DP back below DP in), D7 Overtime then a concession and Close up
(0 DP back, a second buy and 50 reloads refused, the first day, day 0 and a holding event refused) and D8 a week of 35 time with
Overtime daily beside the 28-time twin (the calendar never above 75 DP a counted duel or the week's cap). It prints, for each
band and for the post-game, the average Last call price over 70 days ("Last call, Beginner (shop year 2005): 70 deals in 70
days, average 320 a deal, about 2,242 a week; by kind: ..."), and the best and mean return of each kind (packs at most 50%,
cards at most 32.5% sold at once and 50% graded, a Binder page at most 31.25% sold at once). Each loop line starts `ok` or `FAIL`.

For a change to the Weekend Cup (`campaign/weekend.txt`, `WeekendCup.cs`, `WeekendSchedule.cs`, `Swiss.cs`, the cup's lines in
`campaign/shop-hours.txt`), also run:

```bash
harness --weekend-test
```

```bash
harness --arbitrage --only Weekend
```

```bash
harness --texts-check
```

and for the screens `-weekendcheck`, from a fresh `-mods` folder with `-mute`. Add `--tournament` to the first to see each
room's prize set. The cup's duels pay no DP and its entry is a sink, so `--arbitrage --only Weekend` runs D9 (every room by
every path of 8 seats and 3 rounds, first title and repeat: each placement's DP below the entry, an abandoned path never
paying more DP or packs than its played twin, prize copies paying 0, the token once a room) and D10 (ten weeks of five
counter Tournament Packs and the cup's prize packs of the same set, in every era: at most half the counter's DP comes
back, and the cup's entries and pay together stay below what went in), a check that no room is a pack farm, and a measured
table of 20,000 seeded weekends a room and player (the `WEEKEND-MEASURED` lines, beside the economy's estimates). It fails
when a loop is DP-positive or pays for not playing. Each loop line starts `ok` or `FAIL`.

For a change to the duel board's words (`DuelNarrator.cs`, `DuelText.cs`, `PromptPresenter.cs`'s labels, `OwnerTags.cs`),
also run:

```bash
harness --board-words-test
```

and `--texts-check`. For a change to how the duel board draws (`BoardView*.cs`, `BoardFx.cs`, `AttackArrow.cs`,
`Playmat.cs`, `CardView.cs`, `BoardDisplay.cs`, `BoardChooser.cs`), run `-boardcheck` from a fresh `-mods` folder with `-mute`, and the `-boardmutant`
of the rows you touched once each ([Board check switches](#board-check-switches)).

For a change to the final blow (JAK-23: `BoardView.Defeat.cs`, `FinalBlowTiming.cs`, `PlateShatter.cs`,
`ShatterDebris.cs`, `UiGlassReveal.shader`, `UiSaturation.shader` and `UiSaturationLevel` in `PanelEffects.cs`, the
lethal-hit code in `BoardFx.cs`, the defeat parts of `BoardView.Panel.cs` and `BoardView.cs`, `DuelFrames.cs`,
`art/duel-frames/broken-glass.png`), run `-boardcheck` from a fresh `-mods` folder with `-mute`, then each FB mutant
with `-boardrows FB-` ([Final blow checks](#final-blow-checks)).

For a change to the hit effects (JAK-98: `HitTiming.cs`, the lunge, stop and flash code in `BoardFx.cs`, the number and the LP roll in `BoardView.Panel.cs`, `DuelController.Results.cs`), run `-boardcheck` from a fresh `-mods` folder with `-mute`, then each HE mutant with `-boardrows` set to its row ([Hit effects checks](#hit-effects-checks)).

For a change to the reveal tray or the summon form (`RevealTracker.cs`, `SummonLookahead.cs`, `SummonForm.cs`,
`HumanDuelist.cs`, `BoardView.Tray.cs`, `BoardView.Pad.cs`, `PromptDialogs.cs`, `TermHelp.cs`'s `TipOnHover`), run `--reveal-test` with each of its `--mutant` names once, then `-revealcheck`
and `-padcheck -padrows reveal` from fresh `-mods` folders with `-mute` ([Reveal check switches](#reveal-check-switches)).

For a change to the week calendar (`campaign/calendar.txt`, `GameCalendar.cs`, `CalendarSchedule.cs`, `CalendarEvents.cs`,
`GusPick.cs`, `TournamentShelf.cs`, the `day:` lines in `campaign/shop.txt`), also run:

```bash
harness --calendar-test
```

```bash
harness --arbitrage --only Calendar
```

and for screens the `-calendarcheck` and `-pickcheck` app checks, each from a fresh `-mods` folder. Time pays no DP;
`--arbitrage --only Calendar` fails on any pack loop that returns more than half of what it took. It also runs Stage 2's
loops (`Arbitrage.Calendar.cs`): Q5b (70 days of one counted win then Close up pays 0 calendar DP), Q6 (weeks of 28, 21, 14, 7
and about 42 counted duels pay 1,500, 1,500, 600, 0 and 1,500, never above 75 DP a counted duel, and a held day), Q7b (a daily met,
reloaded and met again pays once; 50 reloads give one daily), Q9b (New Game+ the same day pays nothing twice) and Q11 (loss
padding over 10 weeks: prints DP a counted duel and fails only above the cap). A change to the challenge rules, the data or
`Accomplishments.cs` also needs `harness --career-test`.

`--texts-check` also fails when the glyph corpus is stale: rerun `python3 tools/glyph_corpus.py` (see [Fonts and text](#fonts-and-text)).
Each ends with its own summary; none should report a failure. For changes to the game's screens, run the matching
[app checks](#app-checks). For bot changes, compare before and after with `--matrix`, `--rate-decks` or the study that
fits, using the same seeds. [CONTRIBUTING.md](../CONTRIBUTING.md) has the rest (content rules, how to send it).

## Work notes

`docs/dev/` holds the project's working notes: dated specs, plans, QA reports and session handoffs. They're internal
and may be out of date; the code wins when they disagree. Good starting points:

- the newest `HANDOFF-*.md` in [docs/dev/](dev/) (how the work is run, owner rules, gotchas);
- [docs/dev/TODO.md](dev/TODO.md), open follow-ups;
- [docs/dev/UI-ROADMAP.md](dev/UI-ROADMAP.md), presentation ideas;
- [docs/dev/CHARACTERS.md](dev/CHARACTERS.md), every duelist (generated by `--characters`);
- [docs/dev/RULES.md](dev/RULES.md), where to check an official ruling.
