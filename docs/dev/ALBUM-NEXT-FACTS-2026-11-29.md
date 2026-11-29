# Album follow-ups (JAK-40 to JAK-43): code facts (2026-11-29)

Read-only fact sweep (Explore agent, Sonnet) against `main` d7efac2 (the Album commit). The code wins. Extends
[BINDER-FACTS-2026-11-29.md](BINDER-FACTS-2026-11-29.md): nothing it already says is repeated. E = src/Ygo.Engine, H = src/Ygo.Harness,
U = unity/Assets/Scripts. Pocket sizes below are layout px at the 1920x1080 reference. "Not found" means a grep of E, H, U, campaign/ came up empty.

## A. Save and profile (all tickets)

### A1. How the save reads and writes
- Format: plain text, one fact per line, `key rest-of-line`. Save: E:Campaign/Profile.cs:1266 `Save(string path, bool backup = true)` builds a
  StringBuilder in a fixed order, writes `path + ".tmp"`, copies the old file to `.bak` (unless `backup: false`: progress-only saves), then moves. Header line 1:
  `# YgoCampaign save...`, then `version 1` (never read back).
- Load: `Profile.Load(string path)` :1334. A `switch (key)` on the first word; `rest` = everything after the first space, `parts` = `rest` split on
  spaces. Every case is `case "key" when parts.Length >= n && int.TryParse(...)`: a short or malformed line is skipped, never an error. `#` and blank lines skipped.
- **Unknown keys are not kept.** The switch has no `default` (Profile.cs:1349-1465): an unknown line is read and dropped, so a build that doesn't know a key
  and then saves, erases it. Old build + new save: loads fine (ignores), but loses the new data on its next save. New build + old save: absent line = field default.
- Where a new key goes: a field on `Profile`, one `if (nonDefault) sb.AppendLine($"key ...")` in `Save` (write nothing when default, so an old save stays
  byte-identical), one `case` in `Load`. Trailing fields are optional (see the `copy` case :1437-1453 and the `album` case: `parts.Length > 1 && ...`).
- Order of the tail of `Save`: ... `seen` (:1300) ... `wishfor`, `wish` (:1308-1309), **`album` (:1310)**, `bandlevel`, `shopvisits`, `shopseen`, `arrival`, `voice`,
  `copies <salt> <nextId>` (:1317), one `copy ...` per copy sorted by code then id, `duels`, `market`.
- **JAK-39's `album` key** (exact):
  - field :1137-1138: `public int AlbumLastSeen; public bool AlbumOpened;`
  - save :1310: `if (AlbumLastSeen > 0 || AlbumOpened) sb.AppendLine($"album {AlbumLastSeen} {(AlbumOpened ? 1 : 0)}");`
  - load :1428-1432: `case "album" when parts.Length >= 1 && int.TryParse(parts[0], out var albumSeen):` sets `AlbumLastSeen = Math.Max(0, albumSeen)`,
    `AlbumOpened = parts.Length > 1 && parts[1] != "0"`; later fields are ignored.
  - Set by `AlbumScreen.Open` (AlbumScreen.cs:80-91: first open sets last-seen to the highest copy id) and `Close` (:127, `Math.Max(.., MaxId())`). `NewCards()` :437.
- **`Profile.Seen`** :928: `HashSet<string>`, saved one `seen <key>` per line, sorted ordinal (:1300), loaded `case "seen": if (rest.Length > 0) Seen.Add(rest)` (:1390).
  The key is the whole rest of the line, so spaces are fine (`seen shopline:shelf:Golden Age Championship#0`). Cheap, unbounded, survives New Game+ (only
  `ShopVoice.OpponentSeen` keys are removed, :1113). Album keys: `album-gift` (the scene), `album-stamp:<SETCODE>` (AlbumScreen.cs:448; set at
  AlbumScreen.Sets.cs:301), `album-tip:sets` (AlbumScreen.cs:289). Poster "new" marks: `poster:<id>` (Posters.cs `SeenKey`). Story scene ids are keys too.
- Copy line (:1560 `CopyFields`): `copy <code> <Rarity> <grade> <seed> <id> <Source> <paid> <slab> <floor> <submissions> <readyAt>` then, only if any is set,
  `<text> <set|-> <printed|->`. Copy `Id` is stable for the copy's life (survives cracking a slab, grading, being picked in a deck); it disappears on sell, stake loss, 4th-copy refusal.
  Anything that stores copy ids (a front page) must prune ids that no longer exist at load/Build.
- Other precedents for id lists: `CopyPins` (deck `#pins` note, not in the save), `Profile.Wishlist` (`wish <code> <n>`), `Profile.Mats` (`matown <id>` one per line).

### A2. Ledger kinds and the check
- Names (E:Campaign/Profile.cs:812-870, `public static class Ledger`; saved as `spent <kind> <dp>` and `earned <kind> <dp>`, sorted ordinal, :1294-1295):
  - Sources: `circuit`, `tag`, `guest`, `cup`, `final`, `locals`, `levelup`, `sell`, `passrefund`, `debug`, `alley`, `nolimits`, `ladder` (= `Ladder.LedgerKind`,
    Ladder.cs:131), plus built names `Ledger.Loss(kind)` = `<kind>.loss` and `Ledger.Prize(kind)` = `<kind>.prize` (so `circuit.loss`, `tag.prize`, `ladder.prize`...);
    refunds `refund.pack`, `refund.recipe`, `refund.structure`, `refund.used`, `refund.order`, `refund.alley`.
  - Sinks: `packs`, `packs.selection`, `packs.box`, `recipe.pack`, `recipe.outright`, `makeityours`, `structure`, `tokens`, `grading`, `used`, `order`, `mats`,
    `engrave`, `brackets`, `alley.stake`, `alley.rail`, `alley.shelf`, `alley.used`, `alley.brackets`, `nolimits.stake`, `nolimits.entry`.
  - A pack's sink is `PackSet.Sink` (Packs.cs:17, default `Ledger.Packs`; selection/house packs set `packs.selection`).
- API (Profile.cs:1054-1068): `public bool Spend(string sink, int dp)` returns false (nothing paid) if `dp < 0` or `Dp < dp`; zero-DP spend returns true and writes no line.
  `public void Earn(string source, int dp)` ignores `dp <= 0`. Both write to `DpSpent` / `DpEarned` (`Dictionary<string,int>`). Invariant: `Ledger.Net(profile)` =
  `sum(earned) - sum(spent)` == `Dp - Profile.StartingDp` (1000). The one DP move with no line: `Ante.Hold` (a held stake).
- **A new sink or source needs three edits or a harness check fails:** a `const string` in `Ledger`; **H:LedgerCheck.cs:263-279**: `wantSources` / `wantSinks`
  (must be exercised by the scripted mix at :255-262, else "missing: ...") or `notInMix`; and the check at :283-288 reads every `Ledger` literal by reflection and
  fails on any key not listed ("every Ledger key (N) is listed"). The same file asserts the alley/No-Limits key set by name (:288), which a new key doesn't disturb.
- `--arbitrage` (H:Arbitrage.cs, `Run` :18; partials Arbitrage.Ladder.cs, Arbitrage.NoLimits.cs; entry Program.cs:423): it does not iterate ledger kinds. It runs
  buy -> sell/refund loops through the engine from a rich save (Dp 50,000,000, level 99; `Fresh` :55), greedy per loop plus exhaustive sequences (alley 1-4 of 17 actions;
  brackets 1-3 of 11 = 1,463 asserted, :771-775), and `Verdict(loop, tries, cap)` (:83-97) prints FAIL when `best.back > best.spent` (or over a stated cap, JAK-38's loops: half).
  Exit nonzero on any FAIL. A pure sink (DP out, nothing to sell) needs no loop; a loop is needed only if DP can come back (cover -> sell, card -> sell). Gift copies (Paid 0) sell for 0.
- Nothing in the Album calls Spend/Earn today (Find in packs buys through the shop's own path, AlbumScreen.FindPacks.cs:219-248).

### A3. Existing pure DP sinks that are cosmetic
- Only two, both in `Cosmetics` (E:Campaign/Cosmetics.cs): **era mats 8,000 DP** (`MatPrice` :16, sink `mats`) and **cup-binder engravings 2,500 DP** (`EngravePrice`,
  sink `engrave`, re-engraving pays again). Both gated on clearing the Library cup; "never sold back". 12 era mats (campaign/mats.txt lines 47-58 `era-<cup id>:`) = 96,000 DP; 12 cups.
  Posters (Posters.cs), Library stamps, Ban Passes are earned, not sold. Card backs: not found (the back is the player's own file; docs-only plan in ENDGAME-ECONOMY §3).
  Mat tints, poster frames: not found (docs only, Miles-priced).
- Sold in: the Locker, `CampaignScreen.ShowLocker` (CampaignScreen.cs:480), Mats tab `MatGrid` :603 (tiles 236x220 at `40 + (i%5)*250, 110 + (i/5)*232`; click buys via
  `MatClicked` :650-668: `Cosmetics.BuyMat`, `Sounds.Play("token")`, `_state.Save()`); also an "Era mat" button on a cleared cup's panel (:1810-1824) and Engrave (:1817-1824, `EngraveClicked` :1989).
  The Tab only exists once `profile.LibraryOpen`.
- Saved as: `matown <id>` per owned mat (Profile.Mats, `HashSet<string>`, :993), `mat <id>` the worn one (`Profile.Mat`, "" = free space mat), `engrave <cupId> <deck title>` (:1389).
- Drawn in code: yes. campaign/mats.txt `<id>: <deep> <mid> <accent> <motif>` parsed by `Playmat.LoadSignatures` (U:Playmat.cs:43); `Playmat.Painted(Theme, side, motif)` (:239) paints
  a 512x192 RGBA32 texture per (theme, side, motif) from Perlin noise plus `MotifAt` (motifs list `Playmat.Motifs` :35: 19 words); cached in `Painted_`. Locker preview: `MatPreview(id)` (CampaignScreen.cs ~:670).
  Worn mat on the board: DuelController.cs:1581 (`Playmat.Signatures.TryGetValue(profile.Mat)`); replays record it (`Replay.Mats`). An engraved binder plate is drawn as flat Images (CampaignScreen.cs:1730-1740).
- A cover sink would copy this shape: Profile `HashSet<string>` + `string` worn, `matown`/`mat` style lines, a `Cosmetics`-like static class, a painter in code, a `Ledger` const.

## B. Front page / showcase and slab case (JAK-40)

### B4. The Champion's shelf
- Docs only; code: not found (no `Ledger.Shelf`, no class, no UI; grep "shelf" hits only the shop's featured/van shelves).
- Source: PRODUCTION-REVIEW-GAME-2026-11-20.md:266 (item **B4**: "a collection log... Gem Mint chase goals, and a Champion's shelf of slabs to display; ...Gives DP a destination").
  Design: ENDGAME-ECONOMY-2026-11-25.md:124-134 §5: "a separate DP feature after the road, not Miles"; **4 free slots, then 6 more at 2,500-15,000 (52.5k total, `Ledger.Shelf`);
  nameplates 1,000 each; a shelved slab stays in the collection; sold or lost to a stake, its slot empties with no refund; Orvel's stake picker should skip shelved copies, or warn first**;
  "At ~50-70k, B4 fits the remaining 20-40% of the bank". ENDGAME-SPEC:423 repeats "in DP, never Miles". BINDER-DESIGN-2026-11-29.md:206 and :411 (decision 11, default join) put it on the Front page / slab case.
- Owner decision 10 (ALBUM-SPEC): "merges into the Album's front page and slab case (T1/T5)".
- Note the 52.5k is 4 free + 6 paid slots: 2,500 + ... + 15,000 over 6 slots; the per-slot ladder is not in the docs (only the range).

### B5. The duelist / player panel
- The only "duelist panel" is the duel board's **plate** (U:BoardView.Panel.cs `BuildPanels` :55). `PanelSize` = 400x400 (BoardView.cs:534); yours at (-760, -295) in the field
  (:60); the pane is a chamfered 380x300 polygon at offset (0,-40). Children (top to bottom): glow, edge, inner line, two shards (186,106), the **portrait window 300x320 at (-30, 50)** (`_plates[p]`),
  shade (0,-128), name tab (-176,-60), LP tag (-155,-102) and number (50 pt), eight LP segments (y -138), emblem+deck name row (y -167), a tag-duel **partner chip 66x66 at (150, 22)**, a crack.
- Your plate content: `BoardView.SetPortrait(player, "you")` (BoardView.cs:56-77). If `YourPoster()` returns a poster, `PosterView.Create(plate, poster, new Vector2(14, 34), tagline: false)`
  scaled 0.85 (poster 240x320, so ~204x272, spanning x -88..116); else `Emblem(plate)` (:81-95: three layers at (0,-6)). `YourPoster` is set at DuelController.cs:131
  (`Posters.Current(circuits, profile)`). The Locker is where the poster is picked (CampaignScreen.cs:480-600, "Your plate shows...").
- Free space: the strip right of the poster, x ~120..190 (and the partner chip sits at 117..183 x -11..55 during tag duels), and the top right above it (shards at 186,106). A Thumb (<60 wide)
  or a small face fits there; a full card would replace the poster/emblem. Anything on the plate must also not collide with the LP bar (y -138) and name tab (-60).
  The opponent's plate uses `Portraits.Place`; nothing in the Album or CampaignScreen reads the plate.
- No other player-card panel exists: the campaign header shows DP/level text only (CampaignScreen `_dp`, `_wallet`). "Player card panel" = not found.
- Poster path to reuse: `Posters.Current` + `Profile.Poster` (`poster <id>` save line, Profile.cs:1367). A card on the plate is easier as a poster-like option than a new plate element.

### B6. Slabs
- Marking: `CardCopy.Slab` (E:Profile.cs:106) int 0-10, `IsSlab => Slab > 0` (:122). Saved as the 8th copy field (after paid). Not a separate source or flag: any source can be slabbed.
  Created only by `GradingDesk.Grade` (E:GradeEconomy.cs:112-120: `copy.Slab = Math.Max(grade, copy.Floor)`) and by the used market / van (`Slab = slab ? grade : 0`, :252, :278).
  `Crack` (:131) sets Slab 0 and raises `Floor`: the same copy id stays, so a pinned slab becomes a raw copy on the same id.
- Desk flow (`GradingDesk`, GradeEconomy.cs:70-145; screen U:GradingDeskScreen.cs): `Submit(profile, copy, express, neededByDecks)` (:99): checks `Blocked` (already at desk; fee `Fee(basis)` 100/300/1000/2500 by basis
  <300/<900/<2000, x2 express; DP; standard needs `Count - 1 >= neededByDecks`), `Spend(Ledger.Grading, fee)`, **`copy.Paid += fee`** (:103), cracks a slab, then express grades now or sets `ReadyAt = DuelsPlayed + 3`.
  Result: its true grade 75%, +1 10%, -1 15%, never below `Floor`. `Collect` when `DuelsPlayed >= ReadyAt`.
- **Surprise (gifts):** grading adds the fee to `Paid`, so a Paid 0 gift stops being "not for sale" once it is graded (sells for `min(value/4, paid/2)`, at most half the fee).
- `SlabView` (U:SlabView.cs): sizes `Full` 360x586 (card 332x484), `Reveal` 184x268 (card 143x208), `Compact` 121x176 (card 94x137) (:29-52). `Create(parent, center, size, copy, info, setCode, sealedLabel, scale)` :86 builds a
  full case: shadow, wells, card face (`CardFoil.Apply`), label, and a `SlabGlass` with its **own Material and `Update`** (SlabGlass.cs:19, :75) plus a label fitter's `LateUpdate` (:370).
  No pooling anywhere. Used one at a time: the desk's detail and reveal, the van's detail (scale 0.62). **`Compact` via `Create` is not used by any game screen** (only SlabShowcase), so many-slab drawing has never run.
- Cheap path for many: `SlabView.Rim(parent, center, cardSize)` :511 + `RimGlass(...)` :528: Images on shared sprites, no material, no Update; this is what the Album pocket, the grid tile and the
  editor/van/shop tiles use (AlbumScreen.Book.cs:304-309, :574-578; panel big face :107-115 with the label via `SlabView.LabelText(copy, info, set, Size.Compact)`).
- Album pockets are pooled: 27 `PocketView`s (9 left, 9 right, 9 spare for the turn) rebound by `BindPocket` (Book.cs:273); a slab pocket sets `v.Slab = true` and clears Back/Front children on rebind (:280).
- **The owner's save** (`~/Library/Application Support/YgoCampaign/YgoCampaign/mods/save/profile.txt`, read only, last written Nov 28 22:57, before the Album): **1,126 `copy` lines, 6 with slab > 0**
  (grades 7 x1, 8 x3, 9 x2; sources Foil x2, Starter x2, Shop, Used; all Paid > 0). 98 copies have Paid 0 (68 Starter, 16 Reward, 14 Shop). 451 copies carry a set field. No `album` line (never opened),
  no `wish`, no `matown`, `dp 6029`, 72 `seen` lines. A Champion's shelf of 4 free slots has 6 slabs to fill; a slab-case page of 6 Compact slabs is already full for this player.

### B7. AlbumScreen structure
- Files (U): AlbumScreen.cs (frame 493 lines), .Book.cs (pages 1,023), .Cards.cs (query, toolbar 736), .Panel.cs (docked panel 660), .Sets.cs (495), .Appraisal.cs (151), .Keys.cs (490), .FindPacks.cs (272). One `MonoBehaviour`, `Ui.Overlay(transform, "Album", 15)` (:208).
- Frame (AlbumScreen.cs:205-246): header strip 1920x90; tabs `_tabs` at (40,104) 3 buttons 200x48 each `i*208` (`enum Tab { Cards, Sets, Appraisal }`); `_newChip` (1640,108,240x40);
  `_toolbar` (0,164,1920x44); `_summary` (40,214); `_zone` (40,248,1840x762); `_book` 1036x728 inside it; `_panel` (1100,248,780x728); `_status` (40,1012); `_hints` (40,1048).
- Pages: two pages 502x702 at x 6 and 528 in the book (Book.cs:113, :118), spine 20 wide at 508. `PerPage = 9`, `PerSpread = 18`, `PerGrid = 25` (:53). **Pocket = 150x226 sleeve (`SleeveSize` :54) holding a 140x204 card at (5,5)**;
  slot origin `PocketAt(i) = (14 + 162 * (i % 3), 8 + 232 * (i / 3))` (:195): columns at 14/176/338, rows at 8/240/472. Lip text strip at y 210 (rule at 209), chips at (6,6,138x18), star (126,6).
  Grid mode: 5x5, `GridCard` 84x122 (`BuildGrid` :511, `BindTile` :551). Scrubber below the book (0,734,1036x28).
- Pooling/turn: `_pool` of 27 (`BuildBook` :126); `_left`/`_right`/`_spare`; a turn (`StartTurn` :759) reparents the lifting page's 9 to `_leaf` (502x702), binds the spare 9 under it; 0.2 s (`AdvanceTurn` :799: scale-x squash, scrim to 0.35 alpha, `Half()` rebinds);
  `FinishTurn()` is called by any input. Wheel turns (`WheelTurns`). A pocket's face: `CardFace.Draw` + `CardFoil.Apply(v.Card, info, copy.Rarity, 0.6f, copy.Look)` (:308), slab rim around it.
- Docked panel buttons (AlbumScreen.Panel.cs `Actions` :266-303): a row at **(20, 672) in the panel, 740x40**: `Find in packs` (0,0,160x40, name "FindInPacks"), wishlist (168,0,180x40, "Wishlist"), `Related cards (n)` (356,0,190x40, "Related"),
  and a hint text "P packs · W wish · L related" at (554,0,186x40). A "Put on front page" button fits at x 554 only if the hint text goes (or the row gets a second line); each button is also pushed to `_panelRows` for keyboard focus (:273 pattern).
  Card panel layout (:95): big face 260x379 at (20, top+20) (slab: 242x353 inside a rim), name (300,top+20,460x56), type (300,top+80), `THIS COPY` (300,top+120), versions list (ScrollRect, rows 740x36, copy rows 712x32 with `· gift`, `· new`, `· picked in`).
  Panel actions also appear on ghost panels (`related: false` variant).
- Free letter keys in the Album (Keys.cs uses C E End Enter Esc F G Home L P PageUp/Down Q R S Slash T Tab W X, + pad): free are A, B, D, H, I, J, K, M, N, O, U, V, Y, Z (Hints at Keys.cs:445-460 list the used ones; every new key needs its hint line).
- Per-session memory (not saved): `_tab`, `_grid`, `_query.Sort/Descending/EveryCopy` (kept by `Open` :97), `_shown` (spread/page) and `_cardsView.Cursor`; on the Sets tab `_themesShelf`, `_shelfPage`, `_shelfCursor`, `_setSort`, `_themeSort`,
  `_setsIncomplete/_setsStarted/_themesIncomplete/_themesStarted`, `_openSet`, `_checkFilter` (Sets.cs:21-28). Filters and search are cleared on every open (`Open` :97-101 `ClearFilterState`, `_searchField.SetTextWithoutNotify("")`).
  `Open(PackSet? set)` is the only entry point; `Open` runs `Rebuild()` (index) every time.
- Index data per card (`AlbumIndex.Rec`, E:Album.cs): `NameLower`, `SetCodes`, `Prefixes`, `Info`, `Archetypes`, `Recs` (copies with Value, Spare, Picked, New, Original), `AnyDesk/AllDesk/AnyPicked/AnySlab/Wanted`, `Earliest` printing. A pinned-copy front page can store copy ids and look them up in `Collection.All`.
- Copy tooltip/hover: `UiHover.Add(v.Root, HoverStyle.Tile, fill: v.Sleeve)`; click: `ClickPocket(index)` :985.

## C. Milestones, covers, spreads (JAK-41)

### C8. Story and rewards plumbing
- Triggers: `campaign/story.txt` header lists them; parser `Story.Parse` (E:Campaign/Story.cs:111): `scene: <id>`, `when: <trigger>`, optional `place:`, `after:`/`before:` gates, `speaker: text`; `{set}` `{card}` fills (`Story.Fill` :209).
  Seen-once via `Profile.Seen` (scene id, or `<id>:<partner>` for `partner`); `Story.Pending(profile, events, partner)` :147 returns unseen scenes whose trigger is among the events and whose gates hold.
- **Every trigger must be whitelisted in the harness:** H:CampaignTest.cs:362 `TriggerOk(t)` (lists `album`, `stamp`, `library`...; an unknown trigger fails). A new `when:` word needs that line (or a family function like `ladderData.IsTrigger`) plus the story.txt header.
- Playing scenes (U): `DuelController.PlayStory(IEnumerable<string> events, string partnerId, Action then, grants, fill, played)` (DuelController.cs:823). The Album's first-open scene: `OpenAlbum` (DuelController.cs:870-880) `PlayStory(new[] { "album" }, "", () => { _album.DebugFirstOpenTip(); _album.Open(set); })`, scene `album-gift` (story.txt:284-288, `when: album`).
  From inside the open Album there is no story hook (AlbumScreen has no story event); a milestone fired in the Album must raise an event to DuelController (like `_shop.AlbumClicked`) or queue it (`CampaignState` `_storyQueue`; `TakeQueuedStory`, `QueuedStory{Events}`).
- **There are no toasts in the campaign UI.** `Toast` exists only on the duel board (BoardView.Play.cs:617, `HistoryKind`). Campaign "toasts" are: the screen's status line (`_status.text`; Album: `Say/Note/SayOdile`, AlbumScreen.cs:340-360), a results row (`r.Unlocks` strings), or a story scene.
- `setcomplete` / `setcomplete:<CODE>`: raised by `CardUnlocks.Events(grants)` (E:CardUnlocks.cs:807) from a `Grant { Kind = GrantKind.SetComplete, Event = "setcomplete:" + code }` (:792). **U only turns grants into story events in duel-result paths** (`AddGrantEvents`, DuelController.Unlocks.cs:27, called from the Alley/Brackets/Guests/Ladder/result code).
  `CampaignState.CheckSets()` (CampaignState.cs:308) called from the shop (ShopScreen.cs:891, 931, 971, 1385, 1559), Trader (:322), Van (:448), Desk (:700, :742) and Recipe Book (:474) returns text for the status line and **raises no story scene**; `CampaignState.Granted` (:274) has a subscriber only in DuelController.Qa.cs:108.
  So the "first-set" scene (story.txt:278) plays for a set completed by a duel gift, not by a pack opened in the shop (unless a later result's AfterDuel catches it: `CheckSets` is also called inside `AfterDuel` CardUnlocks.cs:464 and `PayOwed` :682). Verify before relying on it.
- `CheckSets` = `public List<Grant> CheckSets(Profile profile)` (CardUnlocks.cs:778): per shop set where `cards.Keys.All(profile.Collection.Owns)` and not in `SetsDone`: `profile.SetsDone[code] = framed`, a Grant, and `Give` the framed card. Idempotent once per set. The poster is derived (`Posters.ForSets`), not saved separately.
- **`Give` is private:** `private CardCopy? Give(Profile profile, uint code, Rarity rarity)` (CardUnlocks.cs:423): `NewCopy(code, rarity, CopySource.Reward)`, `copy.Paid = 0`, stamped with `CopyPrints.Shop(code, rarity, _circuits.BandEra(profile), _printings, _cards)`,
  `Collection.Take(copy).Kept ? copy : null` (the arrival rule: a 4th identical copy returns null and pays nothing). Grade = `Grades.Fresh` (Near Mint, raw). A custom "slab with a label" copy is not supported: `Slab` is set only by the desk, and the label text comes from `SlabView.LabelText` (`GAUGE & GILT · GRADE n WORD · name · set`). A new public method on CardUnlocks (or Collection) is needed.
- Posters: `Posters.All` (E:Campaign/Posters.cs:35-96) is code, not data: `new Poster { Id, Title, Tagline, Card, Ink, Unlock, Earned = (circuits, profile) => bool, HiddenUntil }`; set posters derive from `SetsDone` (`ForSets` :113). Earned posters list in the Locker
  (`Posters.Shown`, `New` = earned and not `poster:<id>` in Seen); "New poster" lines come from CampaignScreen.cs:130-132 and result rows (DuelController.cs:1466, Ladder.cs:218). A factory like `Poster Breaker(...)` (:99) shows the pattern for a spread poster (`prefix:id`).
- **Ink-only poster (`Card = 0`): in the docs only** (ENDGAME-SPEC-2026-11-25.md:230, :335; ENDGAME-LINES:279). Code: not found; no poster has `Card = 0`. `PosterView.Create` (U:PosterView.cs:30) always runs `CardView.Art?.Get(poster.Card)` and
  `CardFace.PlainOnly(poster.Card, Cards?.Get(poster.Card), CardLayout.Standard, ...)` + `CardFace.Tag(raw, poster.Card, ...)`: with `Card = 0` it would ask for card 0's face (info null); untested, expect a blank or kind-colour window, so PosterView needs a Card == 0 branch (title band and paper are already in the poster's `Ink`).

### C9. Archetypes and copy sources
- Archetype names: E:DeckBuilding/DeckAnalysis.cs:14 `Archetypes.Load(luaFile)` reads `vendor/CardScripts/archetype_setcode_constants.lua` (`SET_<NAME> = 0x<hex>`), names title-cased from the constant. Created at DuelController.cs:213
  (`Archetypes.Load(Path.Combine(FindDataFolder("CardScripts", ...), "archetype_setcode_constants.lua"))`). `All` (code,name) incl. sub-archetypes; `IsIn(CardInfo, ushort)` (:40) `card.Setcodes.Any(s => (s & 0xfff) == (a & 0xfff) && (s & a) == a)`.
  There is **no authored theme/band/era list**: no file under campaign/ names archetypes. The Album groups by `AlbumIndex.ArchetypeCodes` (E:Album.cs:549), `ThemeChecklists` (Themes), `Related(baseCode)` (CardSearch.Related).
  Other rule inputs a spread could use: `Rarity` of a copy, `Slab`/`Shown`, `CardCopy.Source`, `Printed` ("yyyy-mm"), set prefix (`PrintingIndex.SetPrefix`), `Pricing.Unit`, `Info.Type/Race/Attribute/Level`, shop era (`Circuits.ShopYear`), a personality's `Signature` (`CardUnlocks._signatures`, `SignatureOf(rival)`).
- `CopySource` (E:Profile.cs:69-89), 9 values: `Pack`, `Foil`, `Shop`, `Starter`, `Reward`, `Used`, `Old`, `Prize`, `Ante`. Meaning: Reward = level-up/story/gift (`Give`: Paid 0); Shop = shop, Trader (Paid 0 from `Leveling.cs:135`), recipe, structure; Prize = bracket Prize Packs and alley contraband (Paid 0);
  Ante = won stake (Paid 0); Old = pre-copy-line saves. **Nothing marks "bond gift" or "rival gift" or "set reward" apart from `Source == Reward`**: a "Signatures" spread must match by card code from `SignatureOf` plus Reward/Paid 0, or add a source/flag.
  Owner's save: Foil 111, Pack 803, Reward 16, Shop 125, Starter 70, Used 1.

### C10. Data-file formats to copy for spreads.txt
- Convention: a `#` header at the top documenting each line type (indented columns), then the data. All under campaign/ are plain text, LF, `#` comments, blank lines ignored. Examples:
  - `story.txt` (scenes, `key: value`, E:Story.Parse :111), `shop.txt` / `van.txt` (`pool:` blocks, `ShopVoice`), `featured.txt` (`shelf:` / `set: CODE | decks | why` with `|`-separated fields, E:Shelves.cs), `bounties.txt` (`bounty: id | checks | text`, `BountyBoard.Parse` CardUnlocks.cs:141),
    `ladder.txt` (`opens:`, `prize:`, `rung: char deck[, deck]`, `Ladder.Load`), `circuits.txt` / `library.txt` (`circuit:`, `band:`, `match:`..., `Circuits.Parse` Profile.cs:1819), `mats.txt` (`id: #deep #mid #accent motif`, `Playmat.LoadSignatures`), `no-pass.txt` (one card name per line), `texts.txt` (`<id> until <yyyy-mm> [set <prefix>]`).
  - Pipe-separated rows with a rule column (`bounties.txt`, `featured.txt`) are the closest to "slot = code list or rule".
- Loading: the editor reads the repo's `campaign/`; built apps read `StreamingAssets/campaign`. **ProjectSetup.cs:195 copies `campaign/*.txt` to StreamingAssets at build, so a new `spreads.txt` ships with no build change.** Unity locates it with `FindDataFolder("campaign", "campaign")` (DuelController.cs:377, story).
  The harness reads `Path.Combine(root, "campaign", ...)` (CampaignTest.cs:360-361 pattern). Each data class has `Load(path)` returning an Empty when the file is missing, which keeps old installs working.
- Checks that exercise campaign data: `--campaign-test` (CampaignTest.cs; story triggers :362, line gates `GateProblems`), `--texts-check` is only for texts.txt/decks. A spreads.txt needs its own parser test (not found: nothing generic validates a new campaign file).

## D. The Road page and the gift card (JAK-42)

### D11. Borrowed Road (JAK-26)
- **Docs only; no code** (no Road, RoadState, Souvenirs, `campaign/road.txt`; grep of E, H, U, campaign/ finds none). Docs: ENDGAME-SPEC-2026-11-25.md (spec; §4 rewards, §5 parts A-D, owner decision 6 at ~:410), ENDGAME-ECONOMY-2026-11-25.md (Miles, firewall §1-6, `Ledger.RoadFare = "road.fare"`, `road.bus`),
  ENDGAME-LINES / LEVEL / CONCEPT, TODO.md:20 ("parked 2026-11-28; Linear JAK-24 to JAK-29"; "First step: the Economy Designer picks the 11 rare cards (one per first clear of each Road Rank)").
- The 11 cards: owner decision 6 changed §4's "no power rewards": **one very rare card per first clear of each Road Rank (RR0-RR10), from a "curated rare list" in `campaign/road.txt`, "Economy Designer picks"; `--arbitrage` must prove selling all 11 returns less than the fares**. So they are sellable in the spec (Paid > 0 implied), unlike a gift.
- **Nothing records which copy a rank paid.** No field exists, and the spec does not define one; `CopySource.Reward` is also what rival/bond/set gifts use. BINDER-DESIGN-2026-11-29.md:277-279 already says "the road must record it". The Road page needs: `RoadState`-style saved map `rank -> copy id` (or a new `CopySource.Road`), plus the card list in road.txt.
- Firewall in the docs: Road duels pay no DP/EXP/tokens; Miles live outside `Profile.Dp`/`Ledger`; "rentals are never stakeable".

### D12. Alley stakes, Sell desk and the van, for gifts
- Orvel's Table stake (E:Campaign/Ante.cs, `AlleyEconomy.OrvelMinCard = 1000`, AlleyEconomy.cs:19): `Ante.Stakeable(profile, neededByDecks, minValue)` :378 = every copy that is **not at the desk, has `Collection.Value(c) >= minValue`, and is a spare** (`Count(code) - 1 >= neededByDecks(code)`), most valuable first.
  `Ante.Blocked` :383-396 repeats those three tests and the message "Orvel takes cards worth 1,000 DP or more." **There is no Paid, Source, slab or gift test**: Paid 0 gifts, Reward, Starter, Prize, Ante copies and slabs can all be staked, and lost, to Moth's rail (buy back with DP: `Ante.BuyBack` adds the price to `Paid`, :551).
  A spread/Road/album-only card that must not be stakeable needs a new test here (and in `Stakeable`) and in the picker's UI (U:CampaignScreen.Alley.cs).
- Sell desk: `SellDesk.Blocked` (E:GradeEconomy.cs:156-162): at desk -> "It's at the Grading Desk."; `copy.Paid <= 0` -> `Source == Ante ? AnteRefusal ("Won at ante: Moth doesn't buy back his own.") : "A gift: not for sale."`; deck need -> "A saved deck needs it."
  `Sell` :165 pays `Collection.SellPrice(copy)` = `Math.Min(Value(copy) / 4, copy.Paid / 2)` (Profile.cs:421) to `Ledger.Sell`. `SellSpares` skips refused copies.
- Van (U:VanScreen.cs): sells through the same `SellDesk.Blocked` (:636, :654, :811) and says `van:sell-refused` (or `van:sell-refused:restored` for a No Limits pilot's restored card); its note (:701) "Cards won at a table, gifts and prizes pay nothing". So a Paid 0 gift is refused at both.
- **Gaps for "Paid 0 can't be sold":** grading adds the fee to `Paid` (GradeEconomy.cs:103) and a rail buy-back adds the price (Ante.cs:551), after which `SellPrice > 0`; the Card Trader's copies are also Paid 0 (CopySource.Shop). A truly unsellable/unstakeable card needs a flag on `CardCopy` (a new saved field after `Printed`, optional trailing) rather than the Paid test.
- Bond trade (`CardUnlocks.Trade`, :733) can give a gift away: not checked against Paid.

## E. Polish (JAK-43)

### E13. Sound
- Synth: E:Audio/Sfx.cs (`static partial class Sfx`, 44.1 kHz mono, 297 lines) with Sfx.Prize.cs, Sfx.Themes.cs, Sfx.Tuning.cs. Effects: `Sfx.Effects` (`IReadOnlyDictionary<string, Func<float[]>>`, Sfx.cs:18-93): add one line `["name"] = () => Normalize(Mix(...), peak),`.
  Primitives: `Tone(f0, f1, seconds, Wave, attack, decay, volume, cutoff=0)`, `Swish(seconds, c0, c1, vol)`, `Noise(seconds, c0, c1, attack, decay, vol, crackle=false)`, `Thud`, `Chord`, `Arpeggio`, `Shimmer`, `Mix(params float[][])`, `Delay`, `Echo`, `LowPass`, `Normalize(s, peak)` (5 ms fades).
- **`flip` recipe** (Sfx.cs:27): `Normalize(Mix(Swish(0.09, 4000, 7000, 0.6), Tone(1800, 2400, 0.05, Wave.Sine, 0.002, 0.04, 0.25)), 0.5)`: a 90 ms rising noise swish plus a 50 ms rising sine tick. Other card-paper sounds: `draw` Swish(0.16, 2500, 6000, 0.5) peak 0.55; `shuffle` seven noise ticks; `move`, `place`, `set`.
- Played by `Sounds.Play(string name, float volume = 1, float pitch = 1, bool ui = false)` (U:Sounds.cs:280): clip per effect built at startup (Sounds.cs:207 `foreach (var pair in Sfx.Effects)`); one voice per sound (no PlayOneShot); `ui: true` or name in `UiSounds` ({click, hover, error}) goes through the interface volume,
  else effects; both x Master; tonal names in `Sfx.TunedRoots` are moved to the music's key, **all others get a slight random pitch** (so `flip` varies). `PlayLater(delay, ...)`, `Sounds.AddEffect(name, build)` (:264) for sounds built outside `Effects`.
  Mixer: all output through `OutputLimiter` (E:Audio/Limiter.cs) and the background fade; `-mute` sets `Sounds.OutputMuted` (DuelController.cs:623): zero after the limiter, so checks still mix and measure.
- **A new Effect fails `--audio-check` until its baseline is written:** H:AudioCheck.cs row 2 (`CheckBaseline` :119-148) fails with "<name> isn't in the baseline" unless `src/Ygo.Harness/fixtures/audio-baseline.txt` has a line `name lufs length peak` (regenerate with `--audio-check --write-baseline`); row 3 has fixed family rules (`CheckFamilies`) for named sounds only. The sound count assertion at DuelController.cs:4600 compares with `Sfx.Effects.Count + Music.Count + ShowSounds.Count` (auto).
- The Album's page turn now: `AlbumScreen.Flip()` (Book.cs:713-718): `Sounds.Play("flip", 0.6f, 0.85f, ui: true)`, debounced 0.12 s (`_lastFlip`); called from `StartTurn` :759-766 and a cursor move. A new sound = a new key in `Sfx.Effects` and swapping the string here.

### E14. Foil
- Shader: `unity/Assets/Resources/CardFoil.shader` (1,048 lines), loaded by name (`Resources.Load<Shader>("CardFoil")`, CardFoil.cs:~425). Properties (:13-52): `_ArtFoil`, `_NameFoil`, `_CardFoil`, `_BorderFoil`, `_Stars`, `_Outline` (the finish layers, from `Finish`), `_Strength` 0-1, `_Small` (board-size boost),
  **`_Light` (uv xy, hover z, glint w)**, `_Tilt`, `_TiltView`, the rects `_ArtRect/_NameRect/_AttrRect/_StarsRect/_TextRect`, `_Corner`, `_Ink`, the `_WEAR` family (`_WearTex`, `_WearSeed`, ...), and the prize moment `_PrizeTime` (-1 off), `_PrizeColor`, `_PrizeKind` (0 full sweep, 1 glint, 2 static luster) behind keyword `_PRIZE`. Global (not a property): `_FoilIntensity`.
- Per card face: `CardFoil.Apply(RawImage image, CardInfo? info, Rarity rarity, float strength, CopyLook look = default, uint cover = 0)` (CardFoil.cs:292): Display `Off` gives a plain `Finish` (no foil, wear still shows); `On` the rarest classic finish (to Secret Rare); `Showcase` the rarest of all; finish from `Rarities.FinishOf(rarity)`.
  Setting: `CardFoil.Mode` (PlayerPrefs "foils", default On) / `Display` enum Off/On/Showcase / `CycleMode()`. Each card gets its own `Material` (`new Material(_shader)` per `CardFoil` component) and its own `Update`.
- **What is global vs per card:** global = `_FoilIntensity` (setting `FxSettings.FoilIntensityScale`, `PushIntensity` :417), `CardFoil.Mode`, `FixedLight`/`FixedTilt` (screenshot overrides), `IdleLight` (0.3, 0.78). **Per card (so a per-card light already exists):** `_Light` is sent per `CardFoil.Update` (:538-575): the pointer when within half a card of it (`PointerUv`), else, for a foiled card, `Drift` (:637: slow wander plus a 1.3 s glint every 7-14 s, random per card, none under Reduced motion), a plain card's gloss only follows the pointer.
  Tilt (`CardFoil.Tilting(RawImage)` :177) is opt-in per picture: the Album's docked big face only (`AlbumScreen.Panel.cs:121`), not the pockets.
- Pocket foil strength is 0.6 (Book.cs:308, :577); panel face 1.0 (Panel.cs:107, :119).
- Existing sweep/shine: (1) `CardFoil.Glint()` (:625, public instance): "Sweeps a glint across the card now"; no-op under Reduced motion, `_nextGlint = now` when none ran in the last 1.3 s; call as `image.GetComponent<CardFoil>()?.Glint()` after `Apply`. Used for the spotlight landing. (2) the **prized moment** (pack/duel arrival): `CardFoil.Prizes[cover] = new PrizeRun { Start, Duration, Kind, Calm, Color }`
  started in BoardFx.cs:1415 (`Prize`), driven by `UpdatePrize` (:507) only when the card was given a non-zero `cover` in `Apply` (the Album passes none, so it never runs there); 1.1 s for `Full`, 0.6 s glint, chimes `prize_secret/ghost/starlight/ping/glint` (Sfx.Prize.cs). `PrizeOf(CopyLook)` picks which copies (Gem Mint Secret and up, etc.).
  So a staggered foil sweep on spread arrival (spec "no foil sweep on spread arrival" deviation) can use `Glint()` per Rare-and-up pocket card, bound after `BindPocket`; `Glint()` is per-instance and cheap.

### E15. Find in packs: editor vs Album
- Editor: U:DeckEditor.FindPacks.cs (369 lines), partial class `DeckEditor`. Entry points: button `_findButton` (20, 640, 136x34) in the card-action row 3 (`BuildFindButton` :48; Copies button at 162,640,96x34 in DeckEditor.Copies.cs:59), key **P** (`nav.P` DeckEditor.Keys.cs:86 gated by `FindOffered && _browser == null && _savePrompt == null`; `P` in the panel closes it :277), `OpenFindPacks(CardInfo)` :74, shown only in campaign on your own collection (`FindOffered` :31).
  Wiring in DuelController.cs:~345: `_editor.PacksWithCard`, `BuyPackFromEditor`, `DuelPoints`, `IsOwnCollection`. Takes a `CardInfo` and resolves `Banlist.BaseCode`; owned count via `OwnedCards` (a `Collection`, so the editor can show a borrowed one).
- Album: U:AlbumScreen.FindPacks.cs (272 lines): `OpenFindPanel(uint code)` :28, offers via `Offers(code)` (per-build cache of `PackFinder.WithCard(_shelves, catalog, ShopYear, code)`), `Collection.Count(code)`, `Profile.Dp`, buy through `BuyPack` (= `_shop.BuyAndOpenOver`, DuelController.cs:319).
- Identical: panel 1000 wide at x 460, height `Clamp(listTop + listHeight + 104, 440, 960)`, header (FIND IN PACKS, name, DUEL POINTS), "You own N" line, the 3-copies note, ON SALE NOW rows (48 + 24 x odds lines, Buy 130x40 at x 790), message line, Close, cursor/keys (Up/Down/PageUp/PageDown/Enter/Esc), buy flow (`BuyFromPanel`: short of DP -> message; else hide and hand to the shop, rebuild on Done keeping the cursor row, `_buyDoneFrame`).
- **Differences:** (1) NOT ON SALE YET: the editor lists every later/locked pack with set, year, odds and "Arrives at level N / On sale from"; the Album collapses them to **one 40 px line with no set, year or odds** (spoilers; `listHeight += 40`). (2) The editor reads a `CardInfo` and a passed-in `Collection`; the Album reads a `uint` and the profile directly. (3) The editor's helpers `Box()` / `Button(...)`; the Album's `Ui.Box` / `Line(...)` and `Ui.BoxButton`.
  (4) After a buy the editor refreshes search results, deck and reading view (`RunSearch`, `RefreshDeck`, `ShowReading`); the Album calls `Rebuild()` + `ShowTab`. (5) Gating: editor has `FindOffered`; Album has `_shelves != null`. (6) The editor's panel is a child of `_root` of the editor's canvas (order 10); the Album's is on its own root (order 15). (7) Debug hooks differ.
- A shared panel would need: a small interface (`Func<uint, IReadOnlyList<PackOffer>> offers`, `Func<uint, int> owned`, `Func<int> dp`, `Action<PackSet, Action> buy`, `bool showLater`, `Action afterBuy`), the parent root and canvas order, the name (string), and its own key handling (the editor's `NavKeys` vs the Album's `FindKeys(bool...)`). Roughly 230 shared lines (:80-300 in the editor).

### E16. Deck editor and the Album
- Editor detail buttons (U:DeckEditor.cs:816-830, panel left column 380 wide): row 1 y 556: `Add` (20,110), `To Side` (140,110), `Remove one` (260,120); row 2 y 598: `Mark starter` (20,140), `Related` (166,110), `☆ Favorite` (282,98); row 3 y 640: `Find in packs` (20,136), `Copies` (162,96) (x 258 to 380 in row 3 has no button: ~120 px free; the comment at DeckEditor.cs:826 mentions a Ban Pass pair there, but no button at that y was found). The three rows are built by `BuildFindButton`/`BuildCopiesButton`. `SetCardButtons` (:85) dims them until a card is selected.
- Editor keys in use: `L` ban menu, `P` find in packs, `C` copies, `F`, `/` (search), `S`, `Z`, `Y` with Ctrl, F2, Esc, Enter, arrows (DeckEditor.Keys.cs:34-90; BanMenu.cs:343 NavKeys: Up/Down/PageUp/PageDown/Home/End/Enter/Esc/L/P/F2/Left/Right/Back/C). Free letters: A, B, D, E, G, H, I, J, K, M, N, O, Q, R, T, U, V, W, X. `A` would be the natural "Album" key. The editor is inactive-input when a text field or overlay is up (`!overlay`, `grace`).
- Switching: separate screens; the editor canvas sorts at **10** (DeckEditor.cs:707), the Album overlay at **15** (so the Album draws over an open editor, as it does over the shop 14). DuelController wires `_album.Closed` (DuelController.cs:323-328): `if (_albumFromShop && _shop.IsOpen) _shop.RefreshHeader(); else if (!_shop.IsOpen) _campaignScreen.Open();` then clears `_albumFromShop`.
  Editor close handler `_editor.Closed` (:232-250): `_editorFromCampaign` -> `_campaignScreen.Open()` (or the shop via `_editorFromShop`); `_editorFromMenu` -> menu. Open: `OpenCampaignEditor(deck)` (:289-340), `_editor.Open(deckName, collection, banlist)` (DeckEditor.cs:306-338).
- **Can the Album return to the editor? Not today.** The Album's Closed branch would open the campaign screen over the still-open editor (it does `_campaignScreen.Open()` when the shop isn't open). To return to the editor it needs a flag like `_albumFromEditor` (keep the editor open under it, on Closed do nothing/refocus) and `AlbumScreen.Open(PackSet? set)` has no card parameter: a "Show in Album" needs a new `Open(uint code)` (Cards tab, search or cursor on that card; `_cardsView`/`_entryByCode` exist, `OpenSetFromShop(set)` is the pattern).
  Also the Album blocks other screens' keys (`KeysElsewhere` :145 includes `_album.IsOpen`), so the editor does not see keys while it is open (good), and `_controller.Page/Terms/ControllerBack` branch on `_album.IsOpen` first (:587, :599, :6288).

### E17. Album search
- Field: `_searchField` (AlbumScreen.Cards.cs:331, toolbar (40,0,400x44), placeholder "Search: name or set code (e.g. dragon, MRD)"); text debounced to `ApplySearch` (:353) on edit end; `BaseQuery()` copies it into `AlbumQuery.Search` (:78); filters reset it on open.
- Filtering: E:Album.cs `Rows` (:622-660): `search = q.Search.Trim()`; a card passes if **`NameLower.Contains(searchLower)` or any of the card's printed set codes `StartsWith(search, OrdinalIgnoreCase)`** (so "MRD" or "MRD-EN069"), nothing else: not rarity, type, text, archetype, slab, or condition. Other filters are separate `AlbumQuery` fields: `Rarities`, `SetPrefix`, `CardType`, `Archetype`, `SlabsOnly`, `SparesOnly`, `PickedOnly`, `AtDeskOnly`, `OriginalOnly`, `NewOnly`, `WantedOnly` (card filters pick cards, copy filters pick copies: `CopyPasses` :674-686).
  The sets shelf has its own search (`_shelfSearch`, "name, code or year"). The Cards tab never shows missing cards (ghosts only inside a set's checklist; "missing only" is the checklist's `_checkFilter == 1`, Sets.cs:25).
- Where keyword chips would hook: parse the search text into tokens before `AlbumQuery.Search` in the Unity layer (Cards.cs `ApplySearch` :353 / `BaseQuery` :74-82) and map `slab`, `spare`, `picked`, `desk`, `new`, `wish`, `original` onto the existing `SetState` words (`StateWords` Cards.cs:42 = Slabs, Spares, Picked, At desk, Original text, New, Wishlist; `SetState` :86), or add engine fields in `AlbumQuery` and a clause in `Rows`/`CopyPasses`.
  Not existing and needing engine work: `foil` (needs a rarity predicate: `Rarities.FinishOf(r).IsPlain` is in E:Data, a set of `Rarity` can fill `AlbumQuery.Rarities` instead), `gem` (slab grade 10, or Raw `Shown` 9: `CardCopy.Slab == 10`; a new `MinShown`/`GemOnly`), `missing` (the Cards tab has no pockets for unowned cards; a Cards-tab "missing" is the Sets checklists' ghosts).
- Multi-state merge is in Unity: `PostFilter` (Cards.cs:100-130) OR's several state values, each by its own query (spec deviation); only one state goes into `BaseQuery` (`_fState.Count == 1`).

## Surprises and blockers (short)
1. Unknown save keys are dropped on re-save (no pass-through); an old build deleting a new `front`/`cover` key is the only risk. New data = optional lines, written only when non-default.
2. Stored copy ids can dangle (sell, stake loss, 4th-copy refusal; crack keeps the id). Prune on load/Build; the owner's save has 1,126 copies and only 6 slabs.
3. A new Ledger const needs `LedgerCheck.cs:263-279` edits (and the mix to hit it) or `--campaign-test` fails (it calls `LedgerCheck.Run`, CampaignTest.cs:900); a new Effect needs a `fixtures/audio-baseline.txt` row or `--audio-check` row 2 fails; a new story trigger needs `CampaignTest.cs:362`.
4. `CardUnlocks.Give` is private, always Paid 0 / `Reward` / raw, no custom slab. Gifts are not truly unsellable: grading adds the fee to Paid, and Orvel's stake has no Paid/source test.
5. `setcomplete` story events fire only from duel-result grants, not from `CampaignState.CheckSets()` in the shop/desk/trader: the Album already handles its own stamp via `Seen`; no campaign-screen toast exists.
6. `PosterView` has no `Card == 0` path (ink-only posters exist only in the Road docs); posters are code (`Posters.All`), not data.
7. The duelist plate has little free room (a ~70 px strip right of the poster; the tag-duel partner chip sits there); a card on it is simplest as a poster-style option.
8. `SlabView.Create` (own Material + Update + label fitter) is single-slab only; `Compact` is unused. Many slabs must use `Rim`/`RimGlass`, as the Album does.
9. A per-card light already exists (`CardFoil.Update` drifts and glints each foiled card); `CardFoil.Glint()` is the ready-made sweep. The prize sweep needs a non-zero `cover` the Album doesn't pass.
10. The Album cannot return to the editor yet (its `Closed` handler opens the campaign screen); Album key `A` and editor key `A` are both free; Find in packs in the Album hides later packs (spoilers), the editor's shows them.
