# Full strength: the deck plan (JAK-186 stage 2, 2026-12-27)

Stage 1 (branch `full-strength`) seats every CPU at skill 1.0. This plan picks the decks that bring each match back to
its intended difficulty. A plan only: no game code or data in the repository changed. Spec:
[FULL-STRENGTH-SPEC-2026-12-27.md](FULL-STRENGTH-SPEC-2026-12-27.md). Method and earlier swaps:
[THE-CLIMB-FULL-STRENGTH-PLAN-2026-11-21.md](THE-CLIMB-FULL-STRENGTH-PLAN-2026-11-21.md).

## How to read the numbers

- **Before** is `--profile-skill` (the profiles' and tables' old skills); **after** is the default (everyone at 1.0).
  Same harness, same seeds.
- **Gate** is the mean of the two gate starters, Warrior's Charge (`warriors`) and Undead Legion (`zombies`), seeds 1
  and 2, 24 duels each: **96 duels a match, 288 or 384 a circuit**. Legendary Dragons (`classic`) is reported, not
  gated.
- **Noise.** One match (96 duels) has a standard error of about 4-5 points; the difference between two such numbers
  about 6-7. A difference under about 7 points on one match is nothing. A circuit (288-384 duels) is good to about 3.
- **Measured** in this plan means: run from a copy of the measurement root
  (`/private/tmp/claude-501/s/117498721440/scratchpad/jak186/design/root`) with the swaps written into its
  `campaign/circuits.txt`, the same `--circuit-study` lines and seeds, `DOTNET_PROCESSOR_COUNT=2`. Raw files are in
  `.../jak186/design/runs/` (`A-*` Beginner, `B-*` Advanced, `probemix-*` and `proberyo-*` probe circuits, `X*-*` the
  alley, `T-*`, `T2-*` Tag Cups, `I-*` Ines). The whole plan as data, ready to diff: `.../jak186/design/circuits.T2.txt`
  (every circuit and Tag Cup swap), `guests.I.txt` (Ines) and `alley-X3.txt` (Dumpster Row), each against the
  `*.orig.txt` beside it. A probe circuit puts one character against many decks; every match of a circuit study plays
  the same seeds, so a probe row equals the row the same character and deck give in their own circuit.

## 1. The bands, before and after

### What changed at all

Stage 1 changes only the seats that were under 1.0: the Beginner band (0.3-0.95), the Advanced band (0.82), the Expert
band (0.92), the alley's three tables (0.7, 0.85, 0.95), the guests below 1.0 and every tag partner. Novice,
Intermediate, Master and the Gauntlet were already at 1.0 (2026-11-21 and earlier): their results are the same duel for
duel in both modes.

### Beginner (era 2005, target: before within noise)

| Match | Skill before | Before | After | Verdict | Duels |
|---|---|---|---|---|---|
| Beginner Circuit 1: Ryo, classic | 0.30 | 91.7 | 79.2 | too hard | 96 + 96 |
| Beginner Circuit 2: Captain Brask, warriors | 0.40 | 81.2 | 56.2 | too hard | 96 + 96 |
| Beginner Circuit 3: Ryo, warriors | 0.30 | 81.2 | 57.3 | too hard | 96 + 96 |
| **Beginner Circuit** | | **84.7** | **64.2** | too hard | 288 + 288 |
| Rookie Cup 1: Captain Brask, gadgets | 0.40 | 84.4 | 33.3 | too hard | 96 + 96 |
| Rookie Cup 2: Old Gus, classic | 0.80 | 91.7 | 78.1 | too hard | 96 + 96 |
| Rookie Cup 3: Tink, gadgets | 0.80 | 65.6 | 34.4 | too hard | 96 + 96 |
| **Rookie Cup** | | **80.6** | **48.6** | too hard | 288 + 288 |
| Town Tournament 1: Old Gus, zombies | 0.80 | 87.5 | 53.1 | too hard | 96 + 96 |
| Town Tournament 2: Tink, stall-burn | 0.80 | 66.7 | 63.5 | fine | 96 + 96 |
| Town Tournament 3: Vera, warriors | 0.85 | 78.1 | 57.3 | too hard | 96 + 96 |
| **Town Tournament** | | **77.4** | **58.0** | too hard | 288 + 288 |
| Regional Qualifier 1: Vera, zombies | 0.85 | 68.8 | 45.8 | too hard | 96 + 96 |
| Regional Qualifier 2: Tink, gadgets | 0.80 | 65.6 | 34.4 | too hard | 96 + 96 |
| Regional Qualifier 3: Professor Hollis, stall-burn | 0.95 | 68.8 | 66.7 | fine | 96 + 96 |
| **Regional Qualifier** | | **67.7** | **49.0** | too hard | 288 + 288 |

Classic (Legendary Dragons), circuit means before / after: 52.8 / 31.9, 52.1 / 31.2, 52.1 / 31.2, 45.1 / 30.6.

### Novice and Intermediate (owner bands of 2026-11-21, gate mean; no match under 20)

Unchanged by stage 1 (every seat was already 1.0). Shown for the record.

| Circuit | Before = after | Band | Verdict | Lowest match | Duels |
|---|---|---|---|---|---|
| Underdog Open | 50.3 | 48-65 | in band | Isamu, six-samurai 25.0 | 384 |
| Trap Masters Cup | 65.4 | 46-62 | 3.4 over (accepted 2026-11-21) | Gage, machine-re-volt 53.1 | 384 |
| Small Engines Invitational | 43.5 | 43-58 | in band | Huginn, runick-spright 25.0 | 384 |
| Synchro Dawn Classic | 46.6 | 40-55 | in band | Kestrel, blackwing 37.5 | 384 |
| Xyz and Link Regionals | 36.5 | 35-50 | in band | Unit QL-1, qliphort 22.9 | 384 |
| Link Age Open | 37.8 | 35-48 | in band | Maliss (final) 25.0 | 384 |

No match is under 20. **No swap here.**

### Advanced (era 2019, target: before within noise)

| Match | Skill before | Before | After | Verdict | Duels |
|---|---|---|---|---|---|
| Golden Age 1: Baron Corvus, chaos-yata | 0.82 | 75.0 | 55.2 | too hard | 96 + 96 |
| Golden Age 2: Shepherd Wren, goat-control | 0.82 | 65.6 | 42.7 | too hard | 96 + 96 |
| Golden Age 3: Fern Vasquez, plant-synchro | 0.82 | 76.0 | 41.7 | too hard | 96 + 96 |
| Golden Age 4: Ignatia Blaze, dragon-ruler | 0.82 | 75.0 | 29.2 | too hard | 96 + 96 |
| **Golden Age Championship** | | **72.9** | **42.2** | too hard | 384 + 384 |
| Control Kings 1: Trapmaster Hattie, hat | 0.82 | 77.1 | 57.3 | too hard | 96 + 96 |
| Control Kings 2: Sir Tobin Ashgrove, satellarknight | 0.82 | 79.2 | 52.1 | too hard | 96 + 96 |
| Control Kings 3: Hangar Chief Bea, abc | 0.82 | 45.8 | 11.5 | too hard, under 20 | 96 + 96 |
| Control Kings 4: King Barrund, true-draco | 0.82 | 46.9 | 26.0 | too hard | 96 + 96 |
| **Control Kings Cup** | | **62.2** | **36.7** | too hard | 384 + 384 |
| Hybrid Engines 1: Harpist Celandine, orcust | 0.82 | 47.9 | 9.4 | too hard, under 20 | 96 + 96 |
| Hybrid Engines 2: Sorrel Kade, tri-brigade | 0.82 | 78.1 | 33.3 | too hard | 96 + 96 |
| Hybrid Engines 3: Sister Annick, exosister | 0.82 | 46.9 | 27.1 | too hard | 96 + 96 |
| Hybrid Engines 4: Abomination Rex, unchained | 0.82 | 38.5 | 7.3 | too hard, under 20 | 96 + 96 |
| **Hybrid Engines Invitational** | | **52.9** | **19.3** | too hard | 384 + 384 |

Classic, circuit means before / after: 47.9 / 15.6, 40.1 / 20.8, 29.7 / 12.5. The Advanced band is the hardest hit:
skill 0.82 is under 0.9, where the CPU's turn planner switches on.

### Expert (era 2023, target: before within noise; already under 20 is not this ticket's problem unless clearly worse)

| Circuit | Before | After | Verdict | Worst match change | Duels |
|---|---|---|---|---|---|
| Shadows and Storms | 29.2 | 27.9 | fine | Nadia, shaddoll 40.6 to 34.4 (noise) | 384 + 384 |
| Rituals and Fire | 13.3 | 9.6 | fine (3.7 down, about 1.6 standard errors) | Mara Venn, yubel 11.5 to 3.1 | 384 + 384 |
| The New Wave | 5.7 | 3.6 | fine | all within 3 | 384 + 384 |
| Fall Format | 11.5 | 9.9 | fine | Deepwell, mermail-atlantean 12.5 to 8.3 | 384 + 384 |

Skill 0.92 already planned its turns, so the step to 1.0 is small. Every Expert match was under 20 before except Tock
(42.7 to 41.7), Nadia (40.6 to 34.4) and Mae Tolliver (26.0 to 22.9): none fell under 20. Yubel (11.5 to 3.1) is the
one row that may be really worse (8.4 points, about 2.2 standard errors): re-measure in stage 3 (section 5). **No swap
planned.** The gate starters are not this band's yardstick; a player arrives with recipe decks.

### Master and the Gauntlet

Every seat was already 1.0: before equals after on every match (Link Wars 3.9, Graveyard Kings 2.6, Houston 4.2,
October 4.7, Tier 0 Gauntlet 3.1; 288-384 duels each). **No swap.**

### Ryo, the alley, Tag Cups and guests

Section 3.

## 2. The swaps, ranked by need

Rank: how far the match fell (biggest first), the first hour first. **Numbers in bold were measured with the swap in
place**; the rest are reasoned. Every swap keeps the match's position, so the match key is unchanged, and adds a
`was:` line under its circuit. Each character's profile `decks:` line gains the new deck after their own (the old deck
stays in the pool: they still play it in the Library, Tag Cups and guests).

### 2.1 The Beginner band (measured, `A-*`)

| # | Match | Today | New deck | Why it fits | Before | After today | **Plan** | Old recipe | `was:` line |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Rookie Cup 1 | Brask, gadgets | fury-from-the-deep | An ex-soldier: Atlantean Heavy Infantry, Marksman and Dragoons are a marine squad | 84.4 | 33.3 | **77.1** | gadgets: Card Shop Tag Night (Tink), the Library, Ilse | `was: 1 brask gadgets` |
| 2 | Rookie Cup 3 (final) | Tink, gadgets | synchron-extreme | A tinkerer who builds from junk: Junk Synchron, Junk Warrior | 65.6 | 34.4 | **69.8** | as #1 | `was: 3 tink gadgets` |
| 3 | Regional Qualifier 2 | Tink, gadgets | synchron-extreme | as #2 | 65.6 | 34.4 | **69.8** | as #1 | `was: 2 tink gadgets` |
| 4 | Town Tournament 1 | Old Gus, zombies | classic-2011 | Gus's signature is Blue-Eyes; classic is in his pool already. This is the 2011 build of the same dragons | 87.5 | 53.1 | **82.3** | zombies: Control Kings 4 (King Barrund, #19), Ilse, a starter | `was: 1 old-gus zombies` |
| 5 | Beginner Circuit 2 | Brask, warriors | fury-from-the-deep | as #1 | 81.2 | 56.2 | **77.1** | warriors: Card Shop Tag Night 3 (Vera), Vera's guest, a starter | `was: 2 brask warriors` |
| 6 | Beginner Circuit 3 (final) | Ryo, warriors | classic-2011 | His own dragons, rebuilt ("Round two! New deck, same me!") | 81.2 | 57.3 | **79.2** | as #5 | `was: 3 rookie-ryo warriors` |
| 7 | Regional Qualifier 1 | Vera, zombies | dinosaurs-rage | "Pressure wins duels": big beatdown with no tributes | 68.8 | 45.8 | **72.9** | as #4 | `was: 1 vera zombies` |
| 8 | Town Tournament 3 (final) | Vera, warriors | classic | Already in her pool (`decks: warriors, classic`) | 78.1 | 57.3 | **79.2** | as #5 | `was: 3 vera warriors` |

Not changed: Ryo's first duel (section 3.1), Old Gus's classic in the Rookie Cup (78.1: no deck in `decks/` does better
at full strength), Tink's stall-burn (63.5, fine), Hollis's stall-burn (66.7, fine).

**The Beginner band with the swaps (measured, gate, 288 duels a circuit):**

| Circuit | Before | After today | **Plan** | Verdict | Lowest match | Classic, plan |
|---|---|---|---|---|---|---|
| Beginner Circuit | 84.7 | 64.2 | **78.5** | 6.2 under: the floor of what decks can do (below) | Brask 77.1 | 49.3 |
| Rookie Cup | 80.6 | 48.6 | **75.0** | 5.6 under: same reason | Tink 69.8 | 43.1 |
| Town Tournament | 77.4 | 58.0 | **75.0** | fine | Tink 63.5 | 54.9 |
| Regional Qualifier | 67.7 | 49.0 | **69.8** | fine | Hollis 66.7 | 40.3 |

Band mean (gate): before 77.6, after today 55.0, plan 74.6.

**Why the first two circuits can't quite get back.** I measured Ryo against 37 old and weak decks at full strength
(`proberyo-*`, 96 duels a deck). No deck in `decks/` lets the gate starters win more than about 79%: altergeist,
classic, classic-2011 and fury-from-the-deep all sit at 78-79 (tied within noise), then dinosaurs-rage and
lost-sanctuary at 73, synchron-extreme at 69. Before, Ryo at 0.3 gave 92%. Those matches were easy because the CPU
played badly. Getting back to 85% means authoring weaker decks, which this ticket doesn't do. Owner decision 1.

### 2.2 The Advanced band (measured: `B-*` and `probemix-*`)

The Advanced characters each have one deck of their own, and the band's old decks all fall 20-45 points at 1.0. No
deck of their own theme exists that is weak enough. Every pick below is an older deck that fits who the character is.

| # | Match | Today | New deck | Why it fits | Before | After today | **Plan** | Old recipe, still met | `was:` line |
|---|---|---|---|---|---|---|---|---|---|
| 9 | Hybrid Engines 4 (final) | Abomination Rex, unchained | salamangreat | Fiery beasts that come back from their own wreckage | 38.5 | 7.3 | **39.6** (probe) | unchained: the Library only (post-game) | `was: 4 unchained unchained` |
| 10 | Hybrid Engines 1 | Harpist Celandine, orcust | spellcasters-command | A bard: songs as spells | 47.9 | 9.4 | **47.9** | orcust: the Library only (post-game) | `was: 1 orcust orcust` |
| 11 | Control Kings 3 | Hangar Chief Bea, abc | geargia | A hangar of gear machines | 45.8 | 11.5 | **43.8** (probe) | abc: the Library only (post-game) | `was: 3 abc abc` |
| 12 | Hybrid Engines 2 | Sorrel Kade, tri-brigade | dinosaurs-rage | Beasts marching together | 78.1 | 33.3 | **71.9** | tri-brigade: Advanced Tag Cup 3 (kept there on purpose) | `was: 2 tri-brigade tri-brigade` |
| 13 | Golden Age 4 (final) | Ignatia Blaze, dragon-ruler | classic-2011 | Dragons that come back from the Graveyard (Silver's Cry, Dragon's Mirror) | 75.0 | 29.2 | **79.2** | dragon-ruler: Seraph's tag (partner), the Library | `was: 4 dragon-ruler dragon-ruler` |
| 14 | Golden Age 3 | Fern Vasquez, plant-synchro | synchron-extreme | "Little plants, big Synchros": the Synchro structure deck | 76.0 | 41.7 | **70.8** | plant-synchro: the Library only (post-game) | `was: 3 plant-synchro plant-synchro` |
| 15 | Control Kings 2 | Sir Tobin Ashgrove, satellarknight | lost-sanctuary | A knight of the sky: Sanctuary in the Sky and its angels | 79.2 | 52.1 | **71.9** | satellarknight: Advanced Tag Cup 2 (moved there, #24) | `was: 2 satellarknight satellarknight` |
| 16 | Golden Age 2 | Shepherd Wren, goat-control | stall-burn | "One long game. Get comfortable." A stall wall is the patient deck | 65.6 | 42.7 | **66.7** | goat-control: Ines's guest, Advanced Tag Cup 1, the Library | `was: 2 goat-control goat-control` |
| 17 | Golden Age 1 | Baron Corvus, chaos-yata | classic | "That's how it was in 2004": the 2004 Blue-Eyes deck | 75.0 | 55.2 | **78.1** | chaos-yata: the Library and the alley's bases only (post-game) | `was: 1 chaos-yata chaos-yata` |
| 18 | Control Kings 1 | Trapmaster Hattie, hat | altergeist | Every attack hits a trap: a trap deck | 77.1 | 57.3 | **78.1** | hat: Nocturne's guest, the Library | `was: 1 hat hat` |
| 19 | Control Kings 4 (final) | King Barrund, true-draco | zombies | A king and his undying legion | 46.9 | 26.0 | **50.0** (probe) | true-draco: Advanced Tag Cup 2, the Library | `was: 4 true-draco true-draco` |
| 20 | Hybrid Engines 3 | Sister Annick, exosister | lightsworn | An order of light | 46.9 | 27.1 | **49.0** | exosister: the Library only (post-game) | `was: 3 exosister exosister` |

Tried and dropped (measured): Bea with sky-striker 25.0 (too hard) or machine-re-volt 52.1; Barrund with
satellarknight 60.4 (13.5 too easy, though it fit best), chaos-yata 55.2, spellcasters-command 49.0; Rex with
burning-abyss 49.0 (10.4 too easy, and his intro fits it), zombies 47.9, goat-control 43.8, geargia 43.8.

**The Advanced band with the swaps (gate, 384 duels a circuit; Control Kings and Hybrid Engines combine the circuit run
with the probe rows for #9, #11 and #19):**

| Circuit | Before | After today | **Plan** | Verdict | Lowest match |
|---|---|---|---|---|---|
| Golden Age Championship | 72.9 | 42.2 | **73.7** | fine | Wren 66.7 |
| Control Kings Cup | 62.2 | 36.7 | **61.0** | fine | Bea 43.8 |
| Hybrid Engines Invitational | 52.9 | 19.3 | **52.1** | fine | Rex 39.6 |

Band mean (gate): before 62.7, after today 32.7, plan 62.3. Every match is within 7 points of its before. Classic
(measured for the `B-*` decks only): Golden Age 51.6 (before 47.9).

**The cost, said plainly.** The Advanced band then plays decks from 2004-2015 instead of 2004-2023, and six recipes
(chaos-yata, plant-synchro, abc, orcust, exosister, unchained) are met only in the post-game Library. The circuit names
"Control Kings" and "Hybrid Engines" fit less well. The alternative is owner decision 2.

### 2.3 Tag Cups (section 3.3 for the numbers)

| # | Tag or guest | Today | New | Why | Old deck, still met |
|---|---|---|---|---|---|
| 21 | Card Shop Tag Night 1 | brask warriors + tink gadgets | brask fury-from-the-deep + tink synchron-extreme | Their new circuit decks. Tried first with Tink keeping gadgets: the cup stayed about 15 points too hard | gadgets: Ilse (after the final), the Library |
| 22 | Card Shop Tag Night 2 | old-gus classic + rookie-ryo warriors | old-gus classic + rookie-ryo classic-2011 | Ryo's new deck | warriors as #5 |
| 23 | Advanced Tag Cup 1 | goat-control goat-control + dragon-ruler dragon-ruler | goat-control goat-control + dragon-ruler classic-2011 | Ignatia's new deck; Wren keeps goat-control, its last home before the post-game | dragon-ruler as #13 |
| 24 | Advanced Tag Cup 2 | hat hat + true-draco true-draco | satellarknight satellarknight + true-draco true-draco | Gives satellarknight a home; the knight serves the king | hat as #18 |
| 25 | Advanced Tag Cup 3 | orcust orcust + tri-brigade tri-brigade | orcust spellcasters-command + tri-brigade tri-brigade | Celandine's new deck; tri-brigade has no other home, so it stays (owner decision 5) | orcust as #10 |
| 26 | Ines's guest (`guests.txt`) | ines goat-control + old-gus stall-burn | ines stall-burn + old-gus classic | Gus's old rival plays his patient game; Gus brings his dragons so the tag isn't two stall walls | goat-control as #16 |

Measured for #21-#26 (section 3.3, 3.4). A `tag:` or `guest:` line has no `was:` form and gives no recipe, so no `was:`
line is needed for #21-#26. Ines's profile gains `stall-burn` in `decks:`; the comment above her `guest:` line ("goat
control and stall burn") becomes "stall burn and Gus's dragons". Check in stage 3: whether a save's Tag Cup or guest
progress is keyed on the decks (I read it as keyed on the cup, the pair's position and the guest's id).

### 2.4 Lines that name a deck the character no longer plays

Each line shows wherever the character plays, including where they keep their old deck, so every replacement is
deck-neutral. Each is the same length as the old one or shorter. Lines not listed stay.

| Character (profile) | Line | Now | Replacement |
|---|---|---|---|
| Tink (`tink`) | `intro:` | "Red finds Green, Green finds Yellow... want to see the whole machine?" | "One part finds the next... want to see the whole machine?" |
| Baron Corvus (`chaos-yata`) | `intro:` | "Wipe the field, then watch you draw nothing. Ever." | "Old cards, old tricks. You won't draw out of this." |
| | `lose:` | "You drew out of the lock? Impossible..." | "You drew your way out? Impossible..." |
| Shepherd Wren (`goat-control`) | `intro:` | "Four little goats, one long game. Get comfortable." | "One quiet flock, one long game. Get comfortable." |
| Fern Vasquez (`plant-synchro`) | `intro:` | "Little plants, big Synchros. Watch them grow." | "Little seeds, big Synchros. Watch them grow." |
| | `win:` | "Bulb, Spore, Lonefire... and checkmate." | "Seed, sprout, bloom... and checkmate." |
| Ignatia Blaze (`dragon-ruler`) | `intro:` | "Fire, water, wind, earth. They always come back." | "Strike them down. My dragons always come back." |
| | `win:` | "Rank 7 after Rank 7. That's 2013 for you." | "Dragon after dragon. Try to keep count." |
| | `lose:` | "You put the Rulers down. That never happens." | "You put my dragons down. That never happens." |
| | `partner:` | "Four elements and one partner. Whatever falls, I'll bring it back." | "Many dragons, one partner. Whatever falls, I'll bring it back." |
| | `summon:` | "The elements answer!" | "The dragons answer!" |
| | `strike:` | "Feel the heat of the Four Rulers!" | "Feel the heat of my dragons!" |
| | `danger:` | "Fire, water, wind, earth... don't fail me now." | "Come back, dragons... don't fail me now." |
| | Golden Age `finalline:` | "Golden Age, last match. I've won it in four elements. Pick the one you'd like to lose to." | "Golden Age, last match. I've won it with every dragon I own. Pick one to lose to." |
| | Golden Age `ngfinalline:` | "You beat the Rulers once. I came back with fire you've never met. Pick your element, champion." | "You beat my dragons once. I came back with fire you've never met. Pick your poison, champion." |
| Sir Tobin Ashgrove (`satellarknight`) | `intro:` | "Deneb, Altair, Triverr. The constellations are with me." | "Star by star, the constellations are with me." |
| Hangar Chief Bea (`abc`) | `intro:` | "A, B, C... Dragon Buster. Easy as that." | "Gear by gear. Easy as that." |
| King Barrund (`true-draco`) | `intro:` | "Continuous cards fuel my kings. Floodgates fuel my mood." | "My legion never stays down. Neither does its king." |
| | `win:` | "Long live the True King." | "Long live the king." |
| | `summon:` | "Kneel before the True King." | "Kneel before the king." |
| Harpist Celandine (`orcust`) | `intro:` | "A little tune, a DARK Machine loop, and your board's gone." | "A little tune, a little magic, and your board's gone." |
| | `win:` | "The song of the Orcust ends in your defeat." | "The song ends, and so does your duel." |
| Sorrel Kade (`tri-brigade`) | `intro:` | "Beasts, birds and warriors. The brigade marches together." | "Teeth, claws and thunder. The brigade marches together." |
| | `win:` | "Revolt! The brigade wins again." | "Charge! The brigade wins again." |
| Sister Annick (`exosister`) | `intro:` | "Move a card out of the Graveyard. I dare you." | "Light the way, sisters. Stop us, I dare you." |
| | `win:` | "Judgment from the Exosisters." | "Judgment from the sisters." |
| Ines (`ines`) | `summon:` | "Thousand-Eyes. Gus hates this one." | "Here it comes. Gus hates this one." |

Kept on purpose: Hattie's lines (all about traps: true of Altergeist), Rex's "I break my own cards to break yours."
(Salamangreat monsters use themselves up to come back), every Beginner character's lines except Tink's intro, and the
Rookie Cup's `finalline:` ("the last machine of the night. Wind it up!": Tink is still a tinkerer). Titles that name an
archetype are owner decision 4. `story.txt` scenes that name these decks are Library cup and gift scenes, where the
characters still play their own decks; stage 3 rereads Wren's Golden Age scene (`story.txt` 524-535, it calls him a
Goat player: still true of the man, he keeps the deck in the Library and Advanced Tag Cup 1).

### 2.5 Recipes after the swaps

No recipe is lost from the game. For a new save, before the post-game:

| Recipe | Leaves | Still met before the post-game |
|---|---|---|
| warriors | Beginner Circuit 2 and 3, Town Tournament 3 | Card Shop Tag Night 3, Vera's guest (after the final), a starter |
| gadgets | Rookie Cup 1 and 3, Regional Qualifier 2, Card Shop Tag Night 1 | Ilse (after the final); the Library |
| zombies | Town Tournament 1, Regional Qualifier 1 | Control Kings Cup 4 (King Barrund), Ilse, a starter |
| goat-control | Golden Age 2, Ines's guest (#26) | Advanced Tag Cup 1 |
| dragon-ruler | Golden Age 4, Advanced Tag Cup 1 | Seraph's tag (Ignatia is the partner); the Library |
| hat | Control Kings 1 | Nocturne's guest |
| satellarknight | Control Kings 2 | Advanced Tag Cup 2 (#24) |
| true-draco | Control Kings 4 | Advanced Tag Cup 2 |
| tri-brigade | Hybrid Engines 2 | Advanced Tag Cup 3 |
| chaos-yata, plant-synchro, abc, orcust, exosister, unchained | Advanced | **post-game only** (the Library) |

Old saves keep every recipe they won (`was:` lines). Decks that become circuit decks for the first time and gain recipe
packs: fury-from-the-deep, dinosaurs-rage, synchron-extreme, lost-sanctuary, spellcasters-command (structure decks
today) and classic-2011. Their pack prices move with the band they are first met in, so `--arbitrage` must stay at
0 DP-positive. The match stars read Elo: the Advanced rows will show one or two stars where they showed two or three.

### 2.6 `featured.txt`

Every circuit shelf must name each match deck by a `set:` (released by the era) or `soon:` line. Stage 3 adds the new
decks to the Beginner and Advanced shelves and drops decks no longer played there; `--campaign-test` checks it. Beginner
(era 2005, `soon:` by 2011): fury-from-the-deep's Atlantean cards and classic-2011's dragons are old enough; Junk
Synchron (synchron-extreme) and the dinosaurs are later than 2005, so those two need a `soon:` line or a staple card in
an older set. Not checked card by card here.

## 3. Ryo, the alley, Tag Cups and guests

### 3.1 Ryo and the first duel

| Starter (96 duels; classic and Mekk: 48) | Before (Ryo 0.3) | After (Ryo 1.0, classic) |
|---|---|---|
| Warrior's Charge | 93.8 | 72.9 |
| Undead Legion | 89.6 | 85.4 |
| Legendary Dragons | 68.8 | 54.2 |
| Mekk-Knight Invoked | 95.8 | 95.8 |

Ryo already plays the weakest deck in the game by the measure that matters here (how often the starters beat it):
classic ties for the top of the 37-deck probe (gate 79.2). Candidates measured with the other two starters (48 duels
each, `ryo2-*`): classic-2011 79.2 gate / 58.3 classic / 95.8 Mekk; altergeist 79.2 / 56.2 / 77.1; fury-from-the-deep
78.1 / 35.4 / 97.9; dinosaurs-rage 72.9 / 31.2 / 95.8. **Plan: Ryo keeps classic in the first duel.** classic-2011 is
the same within noise (4 points better for the classic starter, 48 duels: noise). The weakest deck by Elo, frog-ftk, is
much harder for the starters (65.6). The first duel stays winnable with every starter (54-96%), but it is about 13
points harder than before with Warrior's Charge and Legendary Dragons. Getting it back needs a new, weaker deck
(owner decision 1).

### 3.2 The Back Alley's tables

Today the regulars are the table's `bases:` plus a splash of contraband; the closer and headliners were already 1.0.
Levers without touching skill: the `bases:` list (data, `alley-events.txt`), the era cap and the splash size (code,
`Alley.Events`). A base must be rated inside the table's Elo window and printed by its era cap (`BackAlley`'s checks).

**Dumpster Row** (`--alley-study --only "Dumpster Row" --games 4`, seeds 1 and 2; about 444 duels a row):

| Bases | Best deck (goat-control) vs regulars | Starter (classic) vs regulars |
|---|---|---|
| Before: goat-control, chaos-yata, warriors at 0.7 | 66.5 | 37.2 |
| After today: the same at 1.0 | 46.7 | 21.9 |
| X1: classic, chaos-yata, warriors | 58.6 | 30.6 |
| X2: classic, warriors, zombies | 60.4 | 30.6 |
| **X3: classic, zombies** | **57.8** | **35.8** |

The closer (warriors, already 1.0) is unchanged: best 57.5-60, starter 12.5-20 (40 duels a seed).
**Plan: X3**, `bases: classic, zombies` (both rated 1276-1384, inside 1276-1480, and from 2006 or before). It gives the
starter its old odds back; the best deck stays about 9 points under. If that matters, the next lever is the splash
size (3 to 2 cards), a code change I did not measure. X3's starter duels reach turn 40 more often (9-14% against 1-5%):
the classic mirror is slow. Stage 3 checks the table still passes `--alley-test` with two bases.

**The Basement Game (0.85) and The Black Market (0.95): not measured.** Expected: the Basement falls a lot (0.85 is
under the planner step at 0.9, like Advanced), the Black Market little (0.95 to 1.0, like Expert). To plan when
measured. The lever for the Basement: drop its hardest bases (shaddoll at 1592 and six-samurai at 1491 are the top of its
window) for the weakest ones in it (inzektor 1416, warriors 1418, plant-synchro 1418).

### 3.3 Tag partners, Kit and the Tag Cups

Partners now play at 1.0 (before: their own skill, or 0.95 at bond 5, and Kit always 0.95). Where the opponents were
already at 1.0, this alone makes the Tag Cups easier (wall study, seed 1, mean over 12 options of 24 duels each):

| Tag Cup | Mekk starter, before / after | Warrior's Charge, before / after |
|---|---|---|
| Novice Tag Cup 1 | 65.2 / 68.8 | 57.2 / 60.4 |
| Novice Tag Cup 2 | 61.1 / 69.1 | 47.6 / 58.7 |
| Novice Tag Cup 3 | 76.9 / 83.2 | 68.7 / 78.1 |
| Intermediate Tag Cup 1 | 69.3 / 74.8 | 54.8 / 61.2 |
| Intermediate Tag Cup 2 | 51.0 / 57.4 | 39.7 / 46.4 |
| Intermediate Tag Cup 3 | 45.8 / 49.6 | 30.5 / 33.2 |
| Master Tag Cup 1-3 | 48.8 / 51.2, 34.1 / 34.0, 25.6 / 28.0 | not yet measured |

About +3 to +11 points, +6 on average. The options share opponents and seeds, so this is a real shift, not noise.
**Recommendation: accept it.** The owner chose partners at full strength; Tag Cups block nothing; tag was the weakest
mode before; and the partner is the player's own pick. Hardening the opponents would undo the reward for picking a good
partner. Owner decision 3 has the alternative.

Where the opponents were below 1.0, the opponents' rise wins and the cups get harder. Undead Legion (seed 1) agrees
with Warrior's Charge on every row within 4 points.

| Tag Cup | Mekk, before / after | Warriors, before / after | **With the swap (measured, seed 1)** |
|---|---|---|---|
| Card Shop Tag Night 1 (#21) | 80.6 / 55.8 | 65.7 / 38.1 | your own starter beside a partner: Mekk 95 / 82 / **79**, warriors 56 / 35 / **54** |
| Card Shop Tag Night 2 (#22) | 87.2 / 75.6 | 75.8 / 57.6 | **85.5** (Mekk), **79.4** (warriors), on the options both runs share: before 87.2 and 80.7 |
| Card Shop Tag Night 3 | 77.3 / 74.8 | 61.0 / 59.6 | unchanged: fine |
| Advanced Tag Cup 1 (#23) | 81.8 / 53.8 | 70.8 / 35.4 | **81.3** (Mekk; before 81.5 on shared options), **62.7** (warriors; before 62.7) |
| Advanced Tag Cup 2 (#24) | 77.0 / 70.2 | 68.7 / 60.4 | **81.5** (Mekk; before 79.3), **65.5** (warriors; before 67.5) |
| Advanced Tag Cup 3 (#25) | 67.2 / 37.1 | 60.1 / 28.4 | **51.5** (Mekk; before 65.5), **35.8** (warriors; before 53.2): still too hard, owner decision 5 |
| Expert Tag Cup 1 | 49.2 / 45.2 | 44.8 / 38.3 | no swap: 4-6 points, noise to small |
| Expert Tag Cup 2, 3; Fall Format 1-3 | within 1-6 points | not yet measured | to plan when measured |

How to read the swap column: a wall study's options (which loaner, which partner) depend on what the campaign has met
so far, so a swap changes the option list. The numbers compare only the options both runs share (6-12 options of 24
duels), or for Tag Night 1, where the loaners changed most, the rows where you bring your own starter (2-4 options).
They rest on 48-288 duels each: read them to about 5-10 points.

### 3.4 Guests (seed 1; Mekk and Warrior's Charge)

| Guest | Before / after | Note |
|---|---|---|
| Ines (goat-control, Beginner rules) | 58.0 / 40.0 (Mekk, 3 options); warriors 50 / 29 | Too hard, and it opens right after the lessons. **#26 measured: stall-burn gives warriors 58, Mekk 100, the classic loaner 58 (before 29)**: back, a little easier with classic (24 duels) |
| Ines tag (+ Old Gus, stall-burn) | 59.3 / 51.0; warriors 44.3 / 39.6 | **#26 measured (warriors, your own starter beside each partner): 51.5** against 46.5 before |
| Nocturne, Nocturne tag | 78.7 / 80.0, 80.4 / 85.9 | fine (the tag is a little easier: the partner effect) |
| Rhea, Rhea tag | 11.0 / 13.7, 11.2 / 11.8 | fine |
| Seraph | 20.3 / 28.7 | noise (3 options) |
| Seraph tag (+ Ignatia, dragon-ruler) | 36.0 / 23.8 | harder: Ignatia was 0.82. Reasoned: Ignatia's partner deck to classic-2011 would bring it back, but dragon-ruler then has no home before the post-game. To plan when measured |
| Duchess Ilse, Vera | 84.0 / 84.0, 96.7 / 92.3 | fine |

### 3.5 To plan when measured

The walls part of stage 2 was still running (seed 1 finished for the Mekk starter and Warrior's Charge, Undead Legion
partly; seed 2 not started). Not planned yet: the Expert Tag Cup 2 and 3, the Fall Format Tag Cup 1-3, the Master Tag
Cup 1-3 (seed 1 Mekk only: all within 3 points, likely fine), Seraph's tag (12 points harder on seed 1), and every wall
on seed 2. Also the Basement Game and the Black Market (never measured).

## 4. Blurbs in `circuits.txt` a swap makes untrue

| Circuit | Now | New |
|---|---|---|
| Golden Age Championship | "Yata-Lock, Goat Control, Plant Synchro and the Dragon Rulers: decks from 2004 to 2013." | "Blue-Eyes, a stall wall, Junk Synchrons and Blue-Eyes reborn: decks from 2004 to 2011." |
| Control Kings Cup | "HAT, Satellarknight, ABC and True Draco: decks from 2014 to 2017." | "Altergeist, the Sanctuary in the Sky, Geargia and the Undead Legion: decks from 2004 to 2018." |
| Hybrid Engines Invitational | "Orcust, Tri-Brigade, Exosister and Unchained: decks from 2019 to 2023." | "Spellcasters, Dinosaurs, Lightsworn and Salamangreat: decks from 2005 to 2019." |
| Advanced Tag Cup | "Champions of their eras, teamed up across the years." | unchanged (still true) |
| Card Shop Tag Night | "Friday nights at the shop are for tag duels. Bring a friend." | unchanged |

The Beginner blurbs name no decks and stay. Stage 3 checks the year spans against each deck's `#era` before writing
them (I took them from the deck files' sources and `road.txt`'s `era:` lines). The circuit names stay; "Hybrid
Engines" fits less well. Owner decision 2.

## 5. What stage 3 must re-measure

Harness: a snapshot of the stage 3 build (`cp -R build/bin/full-strength build/bin/snap-jak186-s3`), run from a scratch
root made like `full-strength-measure.sh setup` (copies of `campaign/`, `personalities/`, `decks/`, `lflists/`, and
`000-standin.profile`) so the stand-in stays Anselm Quist.

1. The seven changed circuits, full strength, both gate starters and classic, seeds 1 and 2:
   `dotnet Ygo.Harness.dll --circuit-study --only "<circuit>" --option <warriors|zombies|classic> --games 24 --seed <1|2>`
   for Beginner Circuit, Rookie Cup, Town Tournament, Regional Qualifier, Golden Age Championship, Control Kings Cup,
   Hybrid Engines Invitational (42 runs). These must reproduce the plan's numbers duel for duel (same decks, same
   seeds); a difference means the data was applied differently.
2. Ryo's first duel, four starters: `--circuit-study --only "Beginner Circuit" --match 1 --option <starter> --games 24
   --seed <1|2>`.
3. The walls, after the walls part of stage 2 finishes: `--wall-study --every-wall [--you-deck warriors|zombies] --games
   24 --seed <1|2>`, and `--profile-skill` only where stage 2 has no "before". The changed ones first, both seeds and all
   three of you-decks (Mekk, warriors, zombies): `--only "Card Shop Tag Night"`, `--only "Advanced Tag Cup"`,
   `--only "Ines"`, `--only "Seraph"`. Compare on shared options (the option list moves with the campaign's decks).
   Then plan the walls stage 2 could not measure: the Expert, Fall Format and Master Tag Cups and every guest on seed 2
   and with Undead Legion.
4. The alley: `--alley-study --only "<table>" --games 4 --seed <1|2>` for the three tables, with and without
   `--profile-skill` for the Basement and the Black Market (never measured).
5. Yubel's row at 48 a seed: `--circuit-study --only "Rituals and Fire" --match 3 --option <warriors|zombies> --games 48
   --seed <1|2>`, both modes.
6. Then `--campaign-test`, `--deckbuilding-test`, `--texts-check`, `--arbitrage` (0 DP-positive), `--champions-test`,
   `--alley-test`, `python3 tools/check_history_decks.py`.

## 6. Owner decisions (recommendation first; the default I assumed in brackets)

1. **The first hour can't get all the way back with existing decks.** Ryo's first duel is 79 (was 92), the Beginner
   Circuit 78.5 (was 84.7), the Rookie Cup 75.0 (was 80.6).
   - Recommended: accept for this ticket, and open a ticket for one or two new "first night" decks (weaker than
     classic: no Lord of D. engine, fewer traps) for Ryo's first duel and Old Gus's Rookie Cup match.
   - *Or* author them in this ticket (breaks "no new decks").
   [Default: accept; Ryo keeps classic.]
2. **The Advanced band: restore its numbers with Beginner-era decks, or let it be harder?**
   - Recommended: the twelve swaps in 2.2. The curve doesn't move, and that was the rule.
   - *Or* keep the 2019-2023 decks and accept a harder band (gate 33 against 63; three matches under 20): a player at
     Advanced has had 13 circuits of DP and recipes, so the starters understate them. This needs a new target for the
     band, measured with a mid-game deck rather than the starters.
   [Default: the swaps.]
3. **Tag Cups got easier where the partner was the only change** (+6 on average). Recommended: accept. *Or* swap one
   opponent deck in each of the six Novice and Intermediate Tag Cups to a stronger one. [Default: accept.]
4. **Titles that name an archetype** the character no longer plays in the circuit: Ignatia "of the Four Rulers", King
   Barrund "of the True Draco", Harpist Celandine "of the Knightmare Score", Sorrel Kade "of the Tri-Brigade", Sister
   Annick "of the Exosisters". Recommended: keep them (a title is who they are, and they still play those decks in the
   Library). *Or* "of the Dragon Court", "the Undying King", "of the Night Score", "of the Brigade", "of the
   Sisterhood". [Default: keep.]
5. **Advanced Tag Cup 3 stays about 14-17 points too hard** with #25, because Sorrel keeps tri-brigade, the deck's
   only home before the post-game (it has no Library cup).
   - Recommended: keep tri-brigade there and accept it. The cup is optional and blocks nothing, and the recipe stays
     winnable.
   - *Or* Sorrel plays dinosaurs-rage there too (reasoned: the cup should come back near its before), and tri-brigade
     is then winnable only from old saves' `was:` lines. That breaks "recipes stay winnable" unless a Library cup gets
     a tri-brigade seat (a separate change).
   [Default: keep tri-brigade.]

## 7. Not verified

- **Reasoned, not measured:** every line and blurb; the `featured.txt` shelves; recipe pack prices and `--arbitrage`;
  the Basement Game and the Black Market; the splash-size lever; Seraph's tag; the Expert, Fall Format and Master Tag
  Cups beyond seed 1; owner decision 5's alternative.
- **Measured on seed 1 only:** the Tag Cup and guest swaps #21-#26 (Mekk and Warrior's Charge, not Undead Legion), and
  Ines's tag with the Mekk starter (not finished when this was written).
- **Measured once:** the Advanced probe rows #9, #11, #19 (96 duels each, in a probe circuit, not their own circuit
  run; same seeds, so they should match). The Advanced plan's classic numbers for those three seats.
- **From partial data:** the walls numbers are seed 1 only (Mekk starter for every wall, Warrior's Charge for the first
  fifteen); seed 2 and Undead Legion were still running when this was written.
- **Stand-in proxies:** the 37-deck probe used Ryo's play-style knobs; other characters with the same deck can differ by
  10 points or more (King Barrund with satellarknight gave 60.4 where Ryo's probe gave 45.8). Every swap in the plan
  was measured with its own character, except the Tag Cups and guests.
- **Not checked:** that a save's Tag Cup progress isn't keyed on the decks; story scenes beyond the grep in 2.4; that
  two `bases:` pass the alley's own checks.

## Decided (owner, 2026-12-27)

- **Decision 1, the first hour:** accept the swaps for this ticket; a new ticket covers one or two new, weaker
  "first night" decks for Ryo's first duel and Old Gus's Rookie Cup match. Ryo keeps classic.
- **Decision 2, the Advanced band:** the twelve swaps to old decks in 2.2.
- Decisions 3, 4 and 5 were not asked: the defaults stand (accept the easier Tag Cups; keep the titles; Advanced Tag
  Cup 3 keeps tri-brigade).
