# The Borrowed Road: the 11 reward cards (JAK-26), 2026-11-30

Economy Designer. Design only: this doc picks the cards and the rule. It changes no code and no data file.

The first clear of Road Rank n gives one card, once per save:

```csharp
Unlocks.GiveKeepsake(profile, code, rarity, 0, "road:<n>");   // CardUnlocks.cs:443
```

Sources: ENDGAME-SPEC §4 and §7 decision 6; ENDGAME-ECONOMY; ROAD-PAGE-SPEC; ALBUM-NEXT-ECONOMY §5.3;
ALBUM-NEXT-SPEC decisions 2-4; ENDGAME-LINES §1 (Kit's postcards).

**Decided (owner, 2026-11-30): the trophy list** (section 0). It replaces the first proposal (kept below under "First
proposal, replaced"). The owner picked the cards; they are not changed here. Sections 1-3 (the call, the rule, the
exclusion list) still apply and are what the trophy list was checked against.

## 0. The trophy list (decided)

Checked on the real `cards.bin` and `printings.bin` with the engine's own code (section 7). Every row passed the hard
checks: the card is in the card data with alias 0, and `CopyPrints.Earliest` returns a dated printing at the owner's
rarity. **No row needed a rarity change.** The ladder is the same as before (Secret, Secret, Prismatic Secret, Platinum
Secret, Ultimate, Collector's, Ghost, QCSR, QCSR, Starlight, Starlight), so it never drops.

"Legal" counts the lists in `lflists/history.lflist.conf` dated at or after the card's first printing. "Pull" means the
shop sells a booster with the card at that rarity, or a Prize Pack's tournament set has it (`PrizePacks.IsTournamentSet`).
"Decks" is how many of the 74 history decks play it.

| RR | Passcode | Card | Rarity | Printing the code picks | Legal (limits) | Pull at this rarity? | Decks | Flags |
|---|---|---|---|---|---|---|---|---|
| 0 | 4538826 | Chaos Emperor, the Dragon of Armageddon | `SecretRare` | BLAR-EN051, Battles of Legend: Armageddon (2020-07) | 19/19, always 3 | Yes: BLAR booster | 0 | None. The 2018 card, not the old Envoy of the End (the poster) |
| 1 | 25366484 | Elemental HERO Shining Flare Wingman | `SecretRare` | CT03-EN004, Collectible Tins 2006 Wave 2 (2006-11) | 39/39, always 3 | No | 0 | None |
| 2 | 6007213 | Uria, Lord of Searing Flames | `PrismaticSecretRare` | MP21-EN252, 2021 Tin of Ancient Battles (2021-09) | 39/39, always 3 | No | 0 | **Framed card of MZMU** (set reward, at Starlight) |
| 3 | 1546123 | Cyber End Dragon | `PlatinumSecretRare` | RA03-EN156, Quarter Century Bonanza (2024-11) | 39/39, always 3 | Yes: RA03 | 0 | **Framed card of CRV** (set reward, at Ultimate) |
| 4 | 9748752 | Caius the Shadow Monarch | `UltimateRare` | TU03-EN000, Turbo Pack: Booster Three (2010-07) | 39/39, always 3 | Yes: TU03 is a Prize Pack tournament set | 0 | None |
| 5 | 63746411 | Number 106: Giant Hand | `CollectorsRare` | RA04-EN066, Quarter Century Stampede (2025-04) | 32/32, always 3 | Yes: RA04 | 1 | None |
| 6 | 65192027 | Dark Armed Dragon | `GhostRare` | GFP2-EN179, Ghosts From the Past: The 2nd Haunting (2022-05) | 39/39; Limited or Semi-Limited on 22 (Sep 2008 to Oct 2019); 3 now | Yes: GFP2 | 2 | Never Forbidden on these lists |
| 7 | 7359741 | Mechanicalchaser | `QuarterCenturySecretRare` | RA03-EN094, Quarter Century Bonanza (2024-11) | 41/41, always 3 | Yes: RA03 | 0 | A plain Normal Monster: low playability |
| 8 | 14087893 | Book of Moon | `QuarterCenturySecretRare` | RA02-EN050, 25th Anniversary Rarity Collection II (2024-05) | 41/41; Limited or Semi-Limited on 20 (Sep 2008 to Oct 2019); 3 now | Yes: RA02 | **14** | **Generic staple**: in `DeckAccess.Staples` (DeckAccess.cs:27-44) |
| 9 | 12381100 | Dragon Master Magia | `StarlightRare` | BLGG-EN137, Battles of Legend: Glorious Gallery (2026-06) | 9/9, always 3 | Yes: BLGG | 0 | None |
| 10 | 33396948 | Exodia the Forbidden One | `StarlightRare` | BLCR-EN101, Battles of Legend: Crystal Revenge (2022-11) | 41/41, **Limited (1) on all 41** and on the vendor TCG and OCG lists | Yes: BLCR and BLGG | 0 | Win condition; one copy only |

None of the 11 is Forbidden on any history list, and none is on `campaign/no-pass.txt`. None is a signature, starter
card, poster, Album pocket, or the Gus, Moth or Penny card. Two are set-complete framed cards (Uria, Cyber End Dragon).
Nine of the 11 can be pulled at the Road's rarity; only Shining Flare Wingman and Uria can't.

### Ready-to-paste data block (trophy list)

```
# Road rewards (JAK-26, docs/dev/ROAD-REWARDS-2026-11-30.md): reward: <rank> | <passcode> | <Rarity enum name>
reward: 0 | 4538826 | SecretRare | # Chaos Emperor, the Dragon of Armageddon (BLAR-EN051)
reward: 1 | 25366484 | SecretRare | # Elemental HERO Shining Flare Wingman (CT03-EN004)
reward: 2 | 6007213 | PrismaticSecretRare | # Uria, Lord of Searing Flames (MP21-EN252)
reward: 3 | 1546123 | PlatinumSecretRare | # Cyber End Dragon (RA03-EN156)
reward: 4 | 9748752 | UltimateRare | # Caius the Shadow Monarch (TU03-EN000)
reward: 5 | 63746411 | CollectorsRare | # Number 106: Giant Hand (RA04-EN066)
reward: 6 | 65192027 | GhostRare | # Dark Armed Dragon (GFP2-EN179)
reward: 7 | 7359741 | QuarterCenturySecretRare | # Mechanicalchaser (RA03-EN094)
reward: 8 | 14087893 | QuarterCenturySecretRare | # Book of Moon (RA02-EN050)
reward: 9 | 12381100 | StarlightRare | # Dragon Master Magia (BLGG-EN137)
reward: 10 | 33396948 | StarlightRare | # Exodia the Forbidden One (BLCR-EN101)
```

Read the rarity with `Enum.TryParse<Rarity>`, not `Rarities.Parse` (section 1): `Rarities.Parse` turns
`QuarterCenturySecretRare` into `SecretRare` and `PlatinumSecretRare` into `PlatinumRare`, which would hit ranks 3, 7
and 8 here.

## 1. What the call accepts (read from the code)

- `code`: a passcode. `GiveKeepsake` returns null when the card data lacks it (`_cards.Get(code) == null`).
- `rarity`: any member of `Ygo.Engine.Data.Rarity` (Printings.cs:13). There are 27, valued 0-26: `Common`,
  `ShortPrint`, `Rare`, `NormalParallelRare`, `RareParallelRare`, `SuperRare`, `SuperParallelRare`, `StarfoilRare`,
  `MosaicRare`, `ShatterfoilRare`, `UltraRare`, `UltraParallelRare`, `PharaohsRare`, `GoldRare`, `PremiumGoldRare`,
  `PlatinumRare`, `SecretRare` (16), `PrismaticSecretRare` (17), `GoldSecretRare`, `ExtraSecretRare`,
  `PlatinumSecretRare` (20), `UltimateRare` (21), `CollectorsRare` (22), `GhostGoldRare`, `GhostRare` (24),
  `QuarterCenturySecretRare` (25), `StarlightRare` (26).
- The code does **not** check that the card was printed at that rarity. If it wasn't, the copy is given with no
  printing stamped. The rule below forbids that.
- **No set argument.** The printing is chosen by the code: the earliest dated printing at that rarity
  (`CopyPrints.Earliest(code, rarity, "", ...)`), else the newest (CardUnlocks.cs:456). So the data line needs only
  passcode and rarity; the printing column below is what the code will pick, for the record.
- `slab`: 0. A Road card is Raw, Near Mint, Paid 0 (ALBUM-NEXT-ECONOMY §5.3).
- **Parsing trap for the build.** Read the rarity column with `Enum.TryParse<Rarity>`, not `Rarities.Parse`.
  `Rarities.Parse` reads display names by substring. On enum names it gets two of this list wrong:
  `QuarterCenturySecretRare` becomes `SecretRare` and `PlatinumSecretRare` becomes `PlatinumRare`. Add a road.txt
  check that every reward's rarity round-trips and that `CopyPrints.Earliest(code, rarity, "")` is not null.

## 2. The rule (enough to re-pick the list)

A card qualifies for the Road when all of these hold.

1. **It exists and was printed at the chosen rarity.** The passcode is in the game's card data (`cards.bin`, built
   from BabelCDB) with alias 0, and `printings.bin` holds a dated printing of it at that rarity. Rarity is Secret Rare
   (16) or higher.
2. **Rarity climbs with rank, never drops.** Ladder used: Secret, Secret, Prismatic Secret, Platinum Secret, Ultimate,
   Collector's, Ghost, Quarter Century, Quarter Century, Starlight, Starlight. Rank 10 is the crown. Among cards at
   the same rarity, the later rank gets the later-era or more sought-after card.
3. **Not given anywhere else in the campaign** (section 3). Card-level: if the campaign gives the card at any rarity,
   it is out.
4. **Hard to get otherwise, preferred.** First choice: no booster the shop sells and no tournament set a Prize Pack
   draws from has the card at that rarity. Nothing is truly impossible to get: post-game special orders sell any
   rarity of a card except its commonest (`UsedMarket.Orderable`, GradeEconomy.cs:333). So the Road copy stands apart
   by being free, kept for good, and carrying its rarity's earliest printing. Two picks (ranks 5 and 6) are pullable:
   no eligible card has an unpullable Collector's or Ghost printing (section 6).
5. **Playable, desirable, not a game-solver.** Judged by:
   - legal (1 or more copies) on every TCG list in `lflists/history.lflist.conf` from its first printing on, and not
     on the vendor's current TCG or OCG lists. A dead card is out;
   - not a generic staple: not in `DeckAccess.Staples` (the hand-trap list), and played in at most 3 of the 74
     history decks (`decks/history/*.ydk`). For scale, Ash Blossom is in 27;
   - an archetype or summon-type payoff that needs its own deck (HERO, Synchron, Sky Striker, Pendulum, Bujin, Xyz,
     Yubel), never a floodgate, lock, loop or free removal any deck can splash;
   - not on `campaign/no-pass.txt`.
6. **Theme.** Spread across the eras the Road's rentals come from (2005-2026). Kit's deck is `synchron`
   (personalities/kit.profile:10), so a Synchro thread runs through the list, ending on the crown. A link to the
   rank's postcard is a bonus. No card text is quoted and no artwork is described, here or in the game.
7. **All 11 distinct.**

## 3. Exclusion list (built by grep and by running the engine's own code)

Places that give a **specific** card:

| Source | Where | Cards |
|---|---|---|
| Rival signature (first-win gift, bond 5 gift) | `personalities/*.profile:16` (rookie-ryo and vera :17) | 23: Blackwing Armor Master, Marauding Captain, Airknight Parshath, Drytron Alpha Thuban, Wave-Motion Cannon, Geargiano, Treeborn Frog, Thousand-Eyes Restrict, Infernity Archfiend, Mirror Force, Kozmo Dark Destroyer, Judgment Dragon, Ame no Murakumo no Mitsurugi, Blue-Eyes White Dragon, Lonefire Blossom, Luster Dragon, El Shaddoll Construct, Grandmaster of the Six Samurai, Snake-Eyes Flamberge Dragon, Tearlaments Rulkallos, Gearfried the Swordmaster, Cyber Dragon, Dinomight Knight, the True Dracofighter |
| Set-complete framed card | `CardUnlocks.cs:820` (`Framed`), paid by `CheckSets` :834 | Each shop booster's rarest-printed card, lowest code on a tie, no-pass skipped: 210 distinct cards over 229 sets (my replica) / 230 sets (`new PackCatalog(...)`). Many famous Ghost Rares are here: Stardust Dragon (TDGS), Black Rose Dragon, Ancient Fairy Dragon, Power Tool Dragon, Shooting Star Dragon, Majestic Star Dragon, Galaxy-Eyes Photon Dragon, Number 107, Black-Winged Dragon, Rainbow Dragon, Cyber End Dragon, Dark Magician Girl, The Winged Dragon of Ra, Junk Warrior |
| Gus's Album keepsake | `Keepsakes.cs:30` | Gaia The Fierce Knight (6368038) |
| Moth's held card | `MothsVan.cs:36` | Scapegoat (73915051) |
| Penny's stake | `Ante.cs:95` | Kuriboh (40640057) |
| Starter decks (all four) | `CampaignState.cs:39-49`; `decks/classic.ydk`, `warriors.ydk`, `zombies.ydk`, `mekk-knight-invoked.ydk` | 106 distinct cards |
| Posters (frame a card) | `Posters.cs:40-85`, `Ladder.cs:161` | Kuriboh, Blue-Eyes White Dragon, Gemini Elf, Stardust Dragon, Chaos Sorcerer, Accesscode Talker, Tearlaments Reinoheart, Time Wizard, Pot of Greed, Change of Heart, Jupiter the Power Patron of Destruction, Scapegoat, Chaos Emperor Dragon - Envoy of the End, Mass Driver, Gateway of the Six, SPYRAL Master Plan, Topologic Gumblar Dragon, Return from the Different Dimension, Original Sinful Spoils - Snake-Eye, Raigeki, Glow-Up Bulb, Dark Hole, Stairway to a Fabled Realm |
| Album pockets that name a card | `campaign/spreads.txt:71-79` | Dark Magician, Red-Eyes Black Dragon, Curse of Dragon, Celtic Guardian, Mystical Elf, Trap Hole, Giant Soldier of Stone, Silver Fang, 24094653 |

Posters and pockets don't give a card. They are excluded so a Road card never repeats a campaign showpiece.

Checked, and they give **no specific card** (so nothing to exclude):
- `campaign/story.txt:10-12`: `{card}` is filled by code (signature or framed card, above).
- `campaign/bounties.txt:17`: pays the card your Recipe misses most.
- `campaign/guests.txt:20-50`, `library.txt:12-180`, `ladder.txt:14`, `circuits.txt` (31 `prize:` lines): DP and Card
  Tokens only.
- `campaign/featured.txt`: which sets the shop features.
- `campaign/alley-voice.txt:48-105`: voice lines that name cards; they grant nothing.
- `campaign/van.txt`: Moth's held card only (above).
- Random sources: drops (Common or Rare from a rival's deck, `CardUnlocks.cs:592`), the bond-3 trade (one card from
  that rival's decks), Prize Packs, Contraband Packs. None is guaranteed. Kit has no bond rewards.

## First proposal, replaced

Sections 4-6 are the Economy Designer's first list. The owner replaced it with the trophy list (section 0). They are
kept for the record and as a source of swaps if a conflict below is resolved by changing a rank.

## 4. The list (first proposal)

"Pull" means a shop booster or Prize Pack tournament set has the card at that rarity. "Legal" counts the lists in
`lflists/history.lflist.conf` dated at or after the card's first printing; on every one of them each pick is at 3. None
of the 11 is on `vendor/LFLists/0TCG.lflist.conf` (2026.10 TCG) or `OCG.lflist.conf`.

| RR | Passcode | Card | Rarity | Printing the code picks | Legal | How else to get it | Why |
|---|---|---|---|---|---|---|---|
| 0 | 25366484 | Elemental HERO Shining Flare Wingman | `SecretRare` | CT03-EN004, Collectible Tins 2006 Wave 2 (2006-11) | 39/39 | No pull at Secret (tins only). Ultra/Ultimate from EEN packs; Secret by special order | First town, first era: the 2005 HERO Fusion. Modest power, a HERO deck's payoff |
| 1 | 63977008 | Junk Synchron | `SecretRare` | LC5D-EN002, Legendary Collection 5D's Mega Pack (2014-10) | 39/39 | No pull at Secret. Platinum/QCSR from RA03; Secret by special order | Postcard 1: Kit's Synchrons. It is in Kit's own deck (`decks/synchron.ydk`) |
| 2 | 26077387 | Sky Striker Ace - Raye | `PrismaticSecretRare` | MP19-EN259, 2019 Gold Sarcophagus Tin Mega Pack (2019-08) | 20/20 | No pull at Prismatic (only printing at it). Secret/QCSR/Starlight in packs | Link era (2018). An archetype's engine piece, in 1 of 74 history decks |
| 3 | 16178681 | Odd-Eyes Pendulum Dragon | `PlatinumSecretRare` | CT12-EN001, 2015 Mega-Tins (2015-09) | 29/29 | No pull at Platinum Secret (only printing at it). Secret/Ultimate from DUEA | Pendulum era (2014). Postcard 3: "I had a deck once", the long answer begins |
| 4 | 32339440 | Bujin Yamato | `UltimateRare` | AP05-EN001, Astral Pack Five (2014-07) | 32/32 | No pull at Ultimate (Astral Packs aren't sold). Platinum/QCSR from RA04 | Xyz era (2013): a deck that topped its year, archetype-only |
| 5 | 84013237 | Number 39: Utopia | `CollectorsRare` | KICO-EN042, King's Court (2021-07) | 35/35 | **Pull:** KICO booster at Collector's. Starlight from BLAR | Postcard 5: Vera attacks whatever happens. A famous Rank 4 that's weak by today's standards |
| 6 | 70902743 | Red Dragon Archfiend | `GhostRare` | GFP2-EN182, Ghosts From the Past: The 2nd Haunting (2022-05) | 39/39 | **Pull:** GFP2 booster at Ghost. QCSR (MP24, no pull) by special order | Synchro era (2008), the Synchron thread's second dragon |
| 7 | 21123811 | Cosmic Blazar Dragon | `QuarterCenturySecretRare` | MP24-EN029, 25th Anniversary Tin: Dueling Mirrors (2024-09) | 23/23 | No pull at QCSR (only printing at it) | Postcard 7: the observatory. A Synchron deck's late boss (needs 2+ Synchro non-Tuners) |
| 8 | 30983281 | Accel Synchro Stardust Dragon | `QuarterCenturySecretRare` | MP24-EN030, 25th Anniversary Tin: Dueling Mirrors (2024-09) | 13/13 | No pull at QCSR (only printing at it). Collector's from MAZE | 2023 Synchro card. Postcard 8: Kit stops looking for the lost card |
| 9 | 47172959 | Yubel - The Loving Defender Forever | `StarlightRare` | MP25-EN001, 2025 Mega-Pack Tin (2025-09) | 10/10 | No pull at Starlight (only printing at it). QCSR from PHNI | The newest era (2024). Postcard 9: an empty deck box, a deck about to be someone's own |
| 10 | 58120309 | Starlight Road | `StarlightRare` | MP25-EN022, 2025 Mega-Pack Tin (2025-09) | 37/37 | No pull at Starlight (only printing at it). Secret (DPCT, no pull); Platinum/QCSR from RA03 | The crown. A "Road" at the top rarity, and the Synchro thread's end. Postcard 10: Kit's own deck, one card held back on purpose |

Power, in one line each: none is a hand trap, floodgate, lock, loop or generic board-breaker. Utopia (3 decks) and Red
Dragon Archfiend (3) are the most played; every other pick is in 0 or 1 of the 74 history decks. Starlight Road needs
Stardust Dragon in the Extra Deck, which the player gets from TDGS's set reward or the shop.

## 5. Ready-to-paste data block (first proposal)

For `campaign/road.txt`. The rarity is the `Rarity` enum name (parse with `Enum.TryParse`, section 1). The printing is
chosen by `GiveKeepsake`; it is in the comment only.

```
# Road rewards (JAK-26, docs/dev/ROAD-REWARDS-2026-11-30.md): reward: <rank> | <passcode> | <Rarity enum name>
reward: 0 | 25366484 | SecretRare | # Elemental HERO Shining Flare Wingman (CT03-EN004)
reward: 1 | 63977008 | SecretRare | # Junk Synchron (LC5D-EN002)
reward: 2 | 26077387 | PrismaticSecretRare | # Sky Striker Ace - Raye (MP19-EN259)
reward: 3 | 16178681 | PlatinumSecretRare | # Odd-Eyes Pendulum Dragon (CT12-EN001)
reward: 4 | 32339440 | UltimateRare | # Bujin Yamato (AP05-EN001)
reward: 5 | 84013237 | CollectorsRare | # Number 39: Utopia (KICO-EN042)
reward: 6 | 70902743 | GhostRare | # Red Dragon Archfiend (GFP2-EN182)
reward: 7 | 21123811 | QuarterCenturySecretRare | # Cosmic Blazar Dragon (MP24-EN029)
reward: 8 | 30983281 | QuarterCenturySecretRare | # Accel Synchro Stardust Dragon (MP24-EN030)
reward: 9 | 47172959 | StarlightRare | # Yubel - The Loving Defender Forever (MP25-EN001)
reward: 10 | 58120309 | StarlightRare | # Starlight Road (MP25-EN022)
```

## 6. Runner-ups (first proposal)

| Card (passcode) | Rarity, printing | Fits at | Why not first |
|---|---|---|---|
| Shooting Quasar Dragon (35952884) | `StarlightRare`, RA05-EN143 (2026-04) | RR10 crown | The Synchron deck's top boss and the stronger crown by desirability, but pullable from RA05 |
| Red Dragon Archfiend at `QuarterCenturySecretRare` | MP24-EN025 (no pull) | RR7-8 | Unpullable, but it would put three QCSRs in a row; the Ghost keeps the ladder even |
| Yubel (78371393) | `QuarterCenturySecretRare`, MP24-EN021 (no pull); or `SecretRare`, LCGX-EN197 (no pull) | RR2 or RR8 | Too close to the RR9 Yubel |
| Debris Dragon (14943837) | `UltimateRare`, AP01-EN002 (no pull) | RR4 | Unpullable and Synchron-friendly, but low prestige |
| Light and Darkness Dragon (47297616) | `QuarterCenturySecretRare`, MP24-EN024 (no pull) | RR7-8 | Fine; less playable today |
| Destiny HERO - Dogma (17132130) | `UltimateRare`, POTD-EN014 (pull) | RR4 | Pullable, and 2006 is already covered by RR0 |
| Visas Starfrost (56099748) | `PrismaticSecretRare`, MP23-EN064 (no pull) | RR2 | Splashed in several Synchro decks; closer to a generic piece than Raye |
| Elemental HERO Neos (89943723) | `StarlightRare`, BLMM-EN003 (pull) | RR9 | Pullable; RR0 is already a HERO |

Rejected outright: Hamon, Lord of Striking Thunder at Starlight (its only Starlight printing, MZMC-EN000, is dated
2027-03, after today); Kashtira Arise-Heart (Forbidden on 12 of 13 lists, dead); Crimson Dragon, Borreload Dragon,
Decode Talker, Accesscode Talker (generic Extra Deck staples or posters); Stardust Dragon, Galaxy-Eyes
Photon Dragon, Black Rose Dragon and the other famous Ghosts (framed set rewards, section 3).

A scan of every eligible card (not excluded, alias 0) found **no** Ghost Rare or Collector's Rare printing that the shop
or a Prize Pack can't pull. So the ladder's Collector's and Ghost steps must be pullable cards, or the ladder must skip
those rarities (decision 3).

## 7. How this was verified

- Card data: `sqlite3 -readonly vendor/BabelCDB/cards.cdb` for names and aliases; then `CardPack.Load(cards.bin)`.
  All 11 are in `cards.bin` with alias 0.
- Printings: a scratch console app (outside the repo) referencing `build/bin/road-rewards/Ygo.Engine.dll` (built with
  `dotnet build src/Ygo.Harness -c Release -o build/bin/road-rewards`, 0 errors). It loads
  `unity/Assets/StreamingAssets/cards.bin` and `printings.bin` and calls the same code `GiveKeepsake` calls. Output for
  every pick: `CopyPrints.Earliest(code, rarity, "")` returns the printing in the table; `UsedMarket.Orderable` holds the
  rarity; `new PackCatalog(printings, cards)` (230 sets) has KICO at Collector's for Utopia and GFP2 at Ghost for Red
  Dragon Archfiend, and no set has any other pick at its rarity; `PrizePacks.IsTournamentSet` matches none of the picks'
  printings at their rarity; no pick is any set's framed card.
- Exclusions: a Python script read `personalities/*.profile`, `spreads.txt`, `Posters.cs`, the four starter `.ydk`
  files and the framed card of each shop set (a replica of `PackCatalog` and `Framed`, no-pass skipped). None of the 11
  is excluded.
- Ban lists: a Python read of `lflists/history.lflist.conf` (41 lists) and `grep` of the vendor TCG and OCG lists.
- Usage: `grep -lw` over `decks/history/*.ydk` (74 decks).
- **Trophy list (2026-11-30):** the same console app, rerun on the owner's 11 codes and rarities. Real output lines:
  - `road:0 4538826 Chaos Emperor, the Dragon of Armageddon alias=0 Rarity.SecretRare(16) -> BLAR-EN051 Battles of Legend: Armageddon 2020-07-23`
  - `road:2 ... Uria, Lord of Searing Flames ... Rarity.PrismaticSecretRare(17) -> MP21-EN252 2021 Tin of Ancient Battles 2021-09-30 ... packs: [] tour: [] framed(top): [MZMU]`
  - `road:4 ... Caius the Shadow Monarch ... Rarity.UltimateRare(21) -> TU03-EN000 Turbo Pack: Booster Three 2010-07-10 ... tour: [TU03-EN000]`
  - `road:10 33396948 Exodia the Forbidden One alias=0 Rarity.StarlightRare(26) -> BLCR-EN101 Battles of Legend: Crystal Revenge 2022-11-17 ... packs: [BLGG,BLCR]`
  - All 11 printed a printing; none printed `NO PRINTING` or `NOT IN cards.bin`.
  Ban lists, exclusions and usage were checked as above; Exodia's limbs read `1` on the October 2026 list and on
  `vendor/LFLists/0TCG.lflist.conf`.

## Owner decisions

Decided (owner, 2026-11-30): **the trophy list** (section 0). The conflicts below are where the owner's cards break a
line of the rule in section 2. No card is changed; each has my recommended handling first.

**Conflicts in the trophy list**

1. **Book of Moon (RR8) is a generic staple** (rule 2.5). It is in `DeckAccess.Staples` and 14 of the 74 history decks.
   - **(a) Keep it (recommended).** Its commonest printing is Common, so the Card Trader sells it for 1 token and every
     player can already own three. The Road copy adds a Quarter Century finish, not power. Note the exception in rule 2.5.
   - (b) Swap the card. Not done: the owner's pick.
2. **Uria (RR2) and Cyber End Dragon (RR3) are set-complete framed cards** (rule 2.3). Completing MZMU pays Uria at
   Starlight; completing CRV pays Cyber End Dragon at Ultimate (`CardUnlocks.cs:820`).
   - **(a) Keep both (recommended).** The Road copy is another rarity and a keepsake, so the two never look alike. Note
     that Uria's set reward (Starlight) outranks its Road copy (Prismatic Secret).
   - (b) Swap the cards. Not done.
3. **Nine of the 11 can be pulled at the Road's rarity** (rule 2.4, a preference): Chaos Emperor (BLAR), Cyber End
   Dragon (RA03), Caius (TU03, through Prize Packs), Number 106 (RA04), Dark Armed Dragon (GFP2), Mechanicalchaser (RA03),
   Book of Moon (RA02), Dragon Master Magia (BLGG), Exodia (BLCR, BLGG). Only Shining Flare Wingman and Uria can't.
   - **(a) Accept it (recommended).** These are trophies of famous cards. The Road copy is still free, kept for good and
     unsellable, and it fills the Road page.
   - (b) Move some rows to an unpullable printing. That breaks the ladder: Chaos Emperor has only a Secret printing, and
     Cyber End Dragon's unpullable Secret (LCGX-EN181) is below RR3's Platinum Secret.
4. **Exodia the Forbidden One (RR10) is Limited (1) on all 41 history lists** and on the current vendor TCG and OCG
   lists. So are its four limb pieces. It is never Forbidden, so it is never a dead card.
   - **(a) Keep it (recommended).** One copy is all a deck may hold, and the Road gives one. It wins only with all five
     pieces in hand, which the player must build for; CPUs keep full strength.
5. **Dark Armed Dragon (RR6)** was Limited or Semi-Limited on 22 lists (Sep 2008 to Oct 2019) and Book of Moon on 20.
   Neither was ever Forbidden here, and both are at 3 now. No fix needed.
6. **Mechanicalchaser (RR7) is a plain Normal Monster** with little play value (rule 2.5, "desirable"). It holds the
   Quarter Century step above Dark Armed Dragon's Ghost.
   - **(a) Keep it (recommended)** as a nostalgia trophy; the rarity carries the prestige.
7. **Name clash:** Chaos Emperor, the Dragon of Armageddon (4538826, RR0) is not Chaos Emperor Dragon - Envoy of the End
   (82301904, a Combo Breaker poster, Posters.cs:68). Different cards. Make the Road page and lines use the full name.

**Carried over from the first proposal**

8. **Record the keepsake change in ENDGAME-SPEC §7 decision 6.** "Selling all 11 returns less than the fares" is now
   "returns 0" (`--arbitrage` A4). (Recommended: do it with the road.txt build.)
9. **Raw, not slabbed.** Slab 0, as ALBUM-NEXT-ECONOMY §5.3 says. (Chosen.)
10. Superseded by the trophy list: the first proposal's choices of crown, ladder and pullable picks.

## Not verified

- **`GiveKeepsake` itself was not run** on any code. I ran the printing choice it makes (`CopyPrints.Earliest`) on the
  real data, not the grant.
- **Framed cards:** my Python replica finds 229 shop sets; the engine's `PackCatalog` finds 230. Both agree that Uria
  (MZMU) and Cyber End Dragon (CRV) are framed and the other nine aren't. House packs and OCG imports
  (`campaign/ocg-imports.txt`) were not checked.
- **Playtesting:** no duel was played with any card on either list. The power notes come from deck usage and ban-list
  history, not measured win rates. Exodia's effect on CPU matchups was not measured.
- **Album side effects:** whether a Road keepsake also fills an ordinary pocket (for example "A Shelf of Dragons",
  `spreads.txt:134-143`, `race:dragon rarity:ultra+`, which Chaos Emperor, Cyber End Dragon, Dark Armed Dragon and Magia
  would match) was not checked.
- **The road.txt line format** is a proposal; the Road's parser doesn't exist yet.
- **Printed text:** the copies carry 2006-2026 printings. Whether any carries a text older than the current one
  (`CardTexts.PrintedText`) was not checked.
- **The owner's sources** (`cards.cdb`, `cardinfo.json`) agree with `printings.bin` on every passcode and printing; I
  didn't check `cardinfo.json` myself.
