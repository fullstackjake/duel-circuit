# Audio audit: every sound and every piece of music today (2026-12-25)

The factual base for redoing Duel Circuit's music and sound. Read from the code at `main` (commit `c262c3c`,
2026-12-24) and the harness's own output. Code wins where docs disagree. Paths are from the repo root; `Sfx.cs`,
`Sfx.Themes.cs` and the other engine audio files are in `src/Ygo.Engine/Audio/`; Unity scripts are in
`unity/Assets/Scripts/`.

**Nothing was heard.** Every number below comes from rendering in the harness or reading code. No Unity run, no app
check, no listening. The places, characters and modes themselves are mapped in `AUDIO-CONTENT-MAP-2026-12-25.md` (another
agent's file).

## 0. Headlines

| What | Count | Source |
|---|---|---|
| Effects in `Sfx.Effects` | 49, 33.0 s in all | `Sfx.cs:18-98`; `--export-sounds` |
| Effects built in Unity only (the headliners' show) | 3 | `ShowSounds.cs:13-23` |
| Plain music loops (`Sfx.Music`) | 1: `menu`, 22.9 s | `Sfx.cs:101-104` |
| Layered themes (`Sfx.Themes`) | 19 (17 compositions; `ilse` and `vera` are transposed copies) | `Sfx.Themes.cs:64-234` |
| Themes with no tune | 2 (`duel`, `alley`) | `Sfx.Themes.cs:66-70`, `193-197` |
| Distinct loop time | 9.6 min (17 loops, 24.0-49.2 s each) + the 22.9 s menu loop | `--export-sounds` |
| Everything rendered | 81.0 min: 133 theme layers (75.3 min), 57 one-shots (4.6 min), the effects, the menu loop, the 12 s rain bed | WAVs in `build/audio-audit-export/` |
| Boss duels with a theme | 38, on 35 theme keys | `--boss-music` |
| Audio files in the game | 0: everything is synthesized at run time | `Sfx.cs:9-11` |

The five biggest gaps (section 4 has the full map):

1. **Outside duels, one 22.9 s loop plays everywhere.** Title, map, shop, Album, deck editor, story, versus, coin toss,
   results, Back Alley tab, van, Settings: all `menu` (`DuelController.cs:3172-3182`). It restarts from the top after
   every duel (`Sounds.cs:465-475`, `661-670`).
2. **The everyday duel theme carries most duels and has no tune.** `duel` is 16 bars, 32.5 s, chords and a plucked
   arpeggio. It plays every non-final circuit match, the whole Weekend Cup (final too), free duels, tag duels, lessons,
   the title's attract duel and most Road, Capsule and ladder seats.
3. **Few have music of their own.** 8 characters have their own theme. 28 bosses share 7 band themes in different keys.
   The Weekend Cup, Midnight Open, Alley Brawl, Library cups, Every Era rounds, the Locals bracket, the Road, the Capsule
   and the Champion's Circuit have no theme of their own; they borrow (section 2).
4. **Silent moments.** In duels: position changes, Xyz material detach, deck-top reveals, counters, ATK/DEF changes,
   targeting, the CPU thinking. Outside: the Capsule's pack replay, screen changes, day changes, Overtime, story
   portraits. One call names a sound that doesn't exist (`"deny"`, `BoardView.Tray.cs:1031`): it never plays.
5. **The synth is basic and unheard.** Mono only, naive oscillators (3 aliasing warnings), no reverb, one fixed take
   per noise sound, layer changes not on bar lines. Audio pass 2 (JAK-36) is open; the owner's listening pass of audio
   pass 1 has never happened.

## 1. Music today

### 1.1 How a theme is built (shared by all 19)

- A `Theme` is data: name, BPM, key, mode, chords (one per bar), melody (in eighths), lead voice, groove, bass style,
  swing, harmony and octave doubling (`Sfx.Themes.cs:11-37`).
- Every theme is exactly 16 bars, one chord per bar, one section; the melody repeats to fill the chords
  (`Sfx.Themes.cs:428-436`, `536-548`).
- `Render` makes seven layers of identical length that loop in sync, plus three one-shots: sting, victory, defeat
  (`Sfx.Themes.cs:39-58`, `428-581`).

| Layer | What it is | Plays when | Code |
|---|---|---|---|
| bed | Pad chord (close voicing G3-F#4) and bass line | always | `Sfx.Themes.cs:466-478` |
| drums | Groove pattern, fill every 8th bar, crash every 8 bars | always | `Sfx.Themes.cs:481-494` |
| lead | The tune (with harmony/octave), or a pluck arpeggio when there is no tune | the ace is out | `Sfx.Themes.cs:536-559` |
| drive | Sixteenth hats, pumping octave bass, snare roll every 4th bar | someone at 2000 LP or less | `Sfx.Themes.cs:496-503` |
| dread | Low drone, clashing choir swell, a clock tick on each beat | you are low | `Sfx.Themes.cs:505-513` |
| hope | The chord climbing in sixteenths | they are low (and you aren't) | `Sfx.Themes.cs:515-521` |
| lethal | Heartbeat on beats 1 and 3, drone, trembling fifth; plays alone | an attack would end the duel | `Sfx.Themes.cs:523-534` |

- Loudness: the bed+drums+lead mix is set to RMS 0.085, capped so the loudest legal mix stays under 0.95
  (`Sfx.Themes.cs:421-422`, `561-572`). `--audio-check` row 4: everyday mixes -23.1 to -20.0 LUFS.
- Sting: the tune's first four notes fast, then a brass tonic chord, a low thud and a crash (`Sfx.Themes.cs:609-618`).
- Victory: the first bar, then the major tonic climbing, thud and crash (`Sfx.Themes.cs:621-631`).
- Defeat: the first bar slowed and an octave down, sinking to the minor tonic (`Sfx.Themes.cs:634-642`).
- For `duel`: sting 2.6 s, victory 4.6 s, defeat 7.1 s (exported WAVs).
- Voices: Square, Saw, SuperSaw, Triangle, Brass, Choir, Bell, Pluck, Pad, Bass: oscillators through two one-pole
  low-passes that open with the envelope (`Sfx.Themes.cs:272-329`). Bell is four inharmonic sine partials
  (`Sfx.Themes.cs:299-304`).
- 12 grooves: rock, pop, sneak, four, march, drive, half, shuffle, noir, epic, alley, tango (`Sfx.Themes.cs:341-355`).

### 1.2 Every track

Loop lengths from `--export-sounds`. "Key" is the home key; bosses that share a theme move it (section 2).

| Track | Key, tempo | Groove, bass, lead | Loop | Line | Plays for |
|---|---|---|---|---|---|
| `menu` (plain loop) | A minor (Am F C G), 84 bpm | no drums; saw pad, triangle bass, square arpeggio; 8 bars | 22.9 s | `Sfx.cs:103`, `257-289` | every screen outside a duel |
| `duel` | E minor, 118 | rock, quarters, no tune (pluck arpeggio) | 32.5 s | `Sfx.Themes.cs:66-70` | the everyday duel |
| `beginner` | C major, 140 | pop, eighths, Square | 27.4 s | `:72-80` | Beginner band's 4 circuit bosses |
| `novice` | D minor, 126 | sneak, eighths, Saw | 30.5 s | `:82-90` | Novice band's 3 bosses |
| `intermediate` | A minor, 144 | four, offbeat, SuperSaw | 26.7 s | `:92-100` | Intermediate band's 3 bosses |
| `advanced` | G minor, 120 | march, quarters, Brass in thirds | 32.0 s | `:102-110` | Advanced band's 3 bosses |
| `expert` | E minor (Phrygian F), 152 | drive, gallop, Square | 25.3 s | `:112-120` | Expert band's 4 bosses |
| `master` | C minor, 100 | half, long, SuperSaw + octave | 38.4 s | `:122-130` | Master League's 4 bosses, Library cup bosses, Every Era rounds, Locals final |
| `gauntlet` | F# minor, 160 | drive, gallop, SuperSaw + octave | 24.0 s | `:132-140` | Tier 0 Gauntlet (4 matches), ladder top rung, Library Champion's tables |
| `tagcup` | Bb major, 136 | pop, eighths, Square in thirds | 28.2 s | `:142-150` | 7 Tag Cup finals |
| `ines` | G major, 112, swing 0.33 | shuffle, walk, Triangle | 34.3 s | `:152-160` | guest Ines |
| `nocturne` | B minor, 92 | noir, long, Bell | 41.7 s | `:162-170` | guest Nocturne |
| `ilse` | D minor (nocturne +3) | as nocturne | 41.7 s | `:232` | guest Duchess Ilse, her ladder seat |
| `rhea` | E major, 150 | four, offbeat, SuperSaw in thirds | 25.6 s | `:172-180` | guest Rhea |
| `vera` | D major (rhea -2) | as rhea | 25.6 s | `:233` | guest Vera |
| `seraph` | Bb minor, 84 | epic, long, Choir + octave | 45.7 s | `:182-190` | guest Seraph |
| `alley` | D minor, 94, swing 0.25 | alley, walk, no tune | 40.9 s | `:193-197` | Back Alley everyday duels, alley brackets, the headliners' show |
| `orvel` | F minor, 108 | tango, quarters, Brass in thirds | 35.6 s | `:199-207` | Orvel's Table |
| `nyx` | A minor (Phrygian Bb), 78 | noir, long, Choir + octave | 49.2 s | `:209-217` | Nyx's Table, last seat |
| `no-limits` | C# minor, 96, swing 0.2 | noir, long, Pluck + octave | 40.0 s | `:220-228` | No Limits, seat 4 (the table is `ready: no`, `campaign/alley-events.txt:119`) |

Not music but on the music volume: the **rain bed**, 12 s: band-passed rain, drops, a 47/52 Hz drone swelling twice a
loop, vinyl crackle; peak 0.6 (`Sfx.Themes.cs:647-706`). It plays at Music × 0.35 under whatever plays while the Back
Alley tab, the van, or a story scene over either is shown (`DuelController.cs:3185`, `Sounds.cs:685-726`).

### 1.3 What selects the music

- Screen: `UpdateMusic` every frame. Any menu screen open means `menu`; a live duel means `duel` (its theme); a duel
  paused under Settings from its gear, or under the menu/Settings during a live campaign duel, keeps its theme at half
  volume (`DuelController.cs:3170-3182`). A free duel under the main menu switches to `menu` (spec deviation 4,
  `AUDIO-PASS-1-SPEC` "As built").
- The duel's theme is picked once in `NewDuel` (`DuelController.cs:2313-2326`), first match wins:

| Duel | Rule | Code |
|---|---|---|
| Circuit match | last match of a band circuit: band theme, key by order in band `{0,+3,-2,+5}`; Gauntlet: `gauntlet`, key = match index; else `duel` | `BossMusic.cs:24-34` |
| Tag Cup | final: `tagcup`, key by cup `{0,+3,-2,+5}`; else `duel` | `BossMusic.cs:36-37` |
| Guest | a theme named after the guest's id, else `duel` | `BossMusic.cs:39-40` |
| Ladder seat | own theme by id; else top rung (not a visitor): `gauntlet` +3; else `duel` | `DuelController.Ladder.cs:27-30` |
| Road seat | own theme by opponent id, else `duel` | `DuelController.Road.cs:114-115` |
| Capsule seat | own theme by opponent id, else `duel` | `DuelController.Capsule.cs:136-137` |
| Library cup | Champion's table: `gauntlet` 0; the last other match: `master`, key by cup; else `duel` | `DuelController.cs:1829-1837` |
| Every Era round | `master`, a semitone up per round | `DuelController.cs:1866` |
| Bracket | alley bracket (Alley Brawl, Midnight Open): `alley`; Locals final or watching it: `master` 0; else `duel` | `DuelController.Brackets.cs:198-203` |
| Alley table | table with its own `music:`: that theme at the host seat; regular tables: seat 4 and encores `alley` +5, seats 1-3 `alley` | `BossMusic.cs:51-58` |
| Headliners' show | `alley` | `DuelController.cs:2325` |
| Anything else (free duel, tag, lesson, Weekend Cup, attract) | `duel` | `DuelController.cs:2325` |

- The Weekend Cup's duels pass `cupMatch` (`DuelController.Weekend.cs:166`), which the chain above never reads: every
  Weekend Cup duel, final included, plays `duel`.
- Replays don't pick a theme (`WatchReplay`, `DuelController.cs:2930`, has no `DuelTheme` call). From the code, a replay
  plays the last duel's theme. Not run.
- The attract duel behind the title (after 45 s idle, `MenuScreens.cs:29`, `219`) is a fresh bot duel (`DuelController.cs:621-628`)
  with `duel`, since the title in attract doesn't count as a menu (`DuelController.cs:3174`).

### 1.4 Reactive behaviour

| Behaviour | Rule | Code |
|---|---|---|
| Ace (lead layer) | a face-up Level 8+, 3000+ ATK, or playbook boss monster. Boss themes: once the boss's ace has shown, the tune stays. Everyday and alley: any side's ace, coming and going | `DuelController.cs:3187-3192`, `2328` |
| Danger | your LP ≤ 2000: drive + dread; else theirs ≤ 2000: drive + hope. Fixed 2000, not a share of starting LP | `DuelController.cs:3193`, `Sounds.cs:598-603` |
| Lethal | an attack that ends the duel unless stopped: only the lethal layer | `DuelController.cs:3201`, `Sounds.cs:597` |
| Layer fades | 1 s; 2 s under Reduced motion; 1/6 s for 0.5 s around lethal and the ending | `Sounds.cs:657-658`, `566` |
| Reactive off | bed, drums, lead steady | `Sounds.cs:168-172`, `596` |
| Track crossfade | 1 s; a faded-out track is destroyed, so coming back starts from the top | `Sounds.cs:661-670` |
| Ducking | `negate`, `negate_effect`, `damage_big`, `win`, `lose`, `draw_game`: to 0.35 for 0.8 s. `burst`, `level_up`: 0.6 for 1 s. `prize_secret/ghost/starlight`: 0.7 for 0.5 s. A sting: 0.35 for 1.5 s. Recovery 1.3/s | `Sounds.cs:157-159`, `310-312`, `618`, `648-649` |
| Pause dip | 0.5 over 0.3 s | `Sounds.cs:391-394`, `620` |
| Background | output fades to 0 over 0.25 s when the window loses focus (setting, default on) | `Sounds.cs:106-115`, `423`; `OutputLimiter.cs:68` |
| Sting | a boss's versus screen (not when cycling decks) renders and plays the sting if ready within 2 s; also starts the theme build | `DuelController.cs:1337-1340`, `DuelController.Alley.cs:252-253`, `Sounds.cs:531-538`, `640-652` |
| Ending | boss theme: layers out fast, then the victory or defeat one-shot. Everyday and alley themes: keep playing under the `win`/`lose` effect. Draw game: `draw_game` always | `DuelController.cs:6835-6838`, `Sounds.cs:576-588` |
| Device change | music restarts from the top | `Sounds.cs:229-242` |

## 2. Who and what has its own music

**Exclusive themes (8 characters, 3 places):** Ines, Nocturne, Rhea, Seraph, Duchess Ilse, Vera (as guests), Orvel
(Orvel's Table), Nyx (Nyx's Table). Places: the Back Alley (`alley`), No Limits (`no-limits`, table not ready). A
character theme follows the character id onto the ladder, the Road and the Capsule (section 1.3).

**Stings:** every theme has one, so every boss duel above stings on its versus screen. The headliners' show has its own
`show_sting` effect (section 3). The everyday and alley themes never sting (`DuelController.cs:1339`,
`DuelController.Alley.cs:252`).

**Shared band themes** (`--boss-music`; key shown as transpose):

| Theme | Bosses sharing it |
|---|---|
| `beginner` | Ryo 0, Tink +3, Vera -2, Professor Hollis +5 |
| `novice` | Nerio Malebranche 0, Ione Wraith +3, Chef Praline -2 |
| `intermediate` | Ash Hollow 0, Coach Gouki +3, White Rabbit Maliss -2 |
| `advanced` | Ignatia Blaze 0, King Barrund +3, Abomination Rex -2 |
| `expert` | Dottie Larkin 0, Kenta Mizorogi +3, Linden -2, Lisette Morrow +5 |
| `master` | Zia Sparks 0, Rafael Lezcano +3, Corin Vasse -2, Sir Lucan Graye +5; plus Library cup bosses, Every Era rounds, the Locals final |
| `gauntlet` | Count Aurum 0, Rafael Lezcano +1, Coralie Fenn +2, Kelda Amin +3; plus the ladder's top rung (+3) and Library Champion's tables (0) |
| `tagcup` | 7 finals: Vera & Hollis 0, Nerio & Ione +3, Ace Raye & Gazelle Firemane -2, Harpist Celandine & Sorrel Kade +5, Teodoro Brasa & Grandmaster Celeste 0, Ilara Gale & Lisette Morrow +3, Sumire Ishigaki & Corin Vasse -2 |
| `nocturne` / `ilse` | same notes, Ilse 3 semitones up |
| `rhea` / `vera` | same notes, Vera 2 down |
| `alley` | every regular alley seat, encores and closers (+5), Alley Brawl, Midnight Open, the show |

- Some bosses hear several themes: Vera (`beginner` -2, `tagcup` 0, her own `vera`), Rafael Lezcano (`master` +3,
  `gauntlet` +1), Lisette Morrow (`expert` +5, `tagcup` +3), Corin Vasse (`master` -2, `tagcup` -2), Professor Hollis
  (`beginner` +5, `tagcup` 0), Nerio and Ione (`novice`, `tagcup` +3).
- Tag Cup keys repeat after four cups (`BossMusic.cs:37`): Novice and Fall Format finals are both `tagcup` +3.
- The Champion's Circuit (New Game+) keeps each match's boss music (`CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md:105`); the
  code path is the same `ForMatch`.
- No music of its own: Weekend Cup, Midnight Open, Alley Brawl, the Road, the Capsule, the Library cups, Every Era, the
  Locals bracket, Champion's Circuit, lessons, free duels, story scenes, the shop, the Album, the map, the title.

## 3. Sound effects today

Groups: **E** = Sound effects volume, **I** = Interface volume; both × Master (`Sounds.cs:296-302`). Interface means
`click`, `hover`, `error`, and any call with `ui: true` (`Sounds.cs:155`, `298`). **Tuned** = moved to the music's key,
no jitter (`Sfx.Tuning.cs:14-24`, `Sounds.cs:314-318`); the rest get ±3% random pitch (`Sounds.cs:319`), except
`PlayExact`. All: same name within 50 ms is dropped; repeats within 0.6 s get 0.8× each down to 0.4×, except
`activate`, `chain_resolve`, `lp_tick`, `phase` (`Sounds.cs:161`, `303-307`).

| Name | What it is (`Sfx.cs` line) | Length | Triggered by (call site) | Group, pitch |
|---|---|---|---|---|
| `draw` | noise swish up (21) | 0.16 s | each card drawn, up to 6 (`BoardFx.cs:603`); a pack card dealt, +2% pitch per card (`PackSounds.cs:18`); deck editor remove 0.30 (`DeckEditor.Feedback.cs:126`) | E; I in editor |
| `shuffle` | seven ticks (23) | 0.29 s | opening/deck shuffle (`BoardFx.cs:684`), face-down set shuffled (`BoardFx.cs:794`) | E |
| `move` | swish (25) | 0.20 s | materials flying in (`BoardFx.cs:430`), other moves (`BoardFx.cs:406`, `459`); editor move/undo/redo/bulk (`DeckEditor.Feedback.cs:127-130`) | E; I in editor |
| `place` | thud + swish (26) | 0.12 s | card to a zone face-up (`BoardFx.cs:406`); editor add (`DeckEditor.Feedback.cs:125`); results count-up rows (`CampaignScenes.cs:1799`, `1863`) | E; I in editor |
| `flip` | swish + ping (27) | 0.09 s | Flip Summon (`BoardFx.cs:814`); pack card turned (`PackSounds.cs:29`); story line shown (`StoryScreen.cs:151`); bracket results revealed (`BracketScreen.cs:149`); grading slab flip (`GradingDeskScreen.cs:747`); Album grid page (`AlbumScreen.Book.cs:879`) | E; I in Album |
| `summon` | saw sweep + C major chord (29) | 0.57 s | Normal/Flip Summon, small monster (`BoardFx.cs:815`) | E |
| `special` | square sweep + shimmer + D major (30) | 0.88 s | Special Summon (`BoardFx.cs:815`), summon scene (`BoardFx.cs:867`) | E |
| `summon_big` | boom + sweep + chord + shimmer (32) | 1.71 s | Level 7+ or Extra Deck summon (`BoardFx.cs:815`), ace cut-in (`BoardFx.cs:1219`) | E |
| `activate` | chime (35) | 0.92 s | each activation, chain step pitch 0/2/7/12 (`BoardFx.cs:1657`) | E, tuned (C) |
| `negate_effect` | hollow falling triangle (37) | 0.40 s | an effect negated (`BoardFx.cs:1705`) | E, ducks |
| `negate` | falling square buzz (38) | 0.45 s | an activation negated (`BoardFx.cs:1705`) | E, ducks |
| `attack` | swish + saw (40) | 0.30 s | attack declared (`BoardFx.cs:1741`) | E |
| `impact` | thud + noise (41) | 0.35 s | the attack lands (`BoardFx.cs:1781`) | E |
| `destroy` | noise + falling saw (42) | 0.60 s | destroyed on field 0.9; sent to GY 0.6 (`BoardFx.cs:401`, `405`) | E |
| `damage` | falling square + thud (44) | 0.40 s | damage under 2000 (`BoardFx.cs:1819`); cracking a slab 0.5 (`GradingDeskScreen.cs:598`) | E |
| `damage_big` | saw + thud + noise, echo (45) | 1.10 s | damage 2000+ (`BoardFx.cs:1819`), final blow (`BoardFx.cs:1278`) | E, ducks |
| `recover` | C major arpeggio (46) | 0.58 s | LP gained (`BoardFx.cs:1819`) | E, tuned (C) |
| `cost` | short falling triangle (47) | 0.18 s | LP paid as a cost (`BoardFx.cs:1819`) | E |
| `lp_tick` | 25 ms square blip (48) | 0.02 s | LP counter, every 60 ms, 1.25× going up (`BoardView.cs:3112`); results count-up (`CampaignScenes.cs:1825`, `1835`, `1853`); pack summary count (`ShopScreen.cs:2682`) | E (jittered) |
| `turn` | G then D (50) | 0.30 s | each new turn 0.7 (`DuelController.cs:3286`); coin lost (`CampaignScenes.cs:716`); lesson failed (`DuelController.cs:2752`) | E, tuned (G) |
| `win` | rising square arpeggio (51) | 2.13 s | win or watched result, non-boss themes (`DuelController.cs:6837-6838`); coin won (`CampaignScenes.cs:716`); lesson passed (`DuelController.cs:2752`) | E, tuned (C), ducks |
| `lose` | falling triangle line (52) | 2.60 s | loss, non-boss themes (`DuelController.cs:6838`) | E, tuned (C), ducks |
| `click` | 35 ms blip (54) | 0.03 s | every `Ui.Button`/`BoxButton` (`Ui.cs:85`, `127`), every left-click or submit on a `Clickable` at 0.6 (`Ui.cs:549`, `558`), plus about 40 direct calls | I |
| `hover` | 18 ms sine (55) | 0.02 s | pointer over a button-style control, 0.5 (`UiHover.cs:126`; switch `Sounds.cs:118`) | I |
| `error` | two low square beeps (56) | 0.27 s | refusals: can't afford, illegal pick (about 30 call sites, e.g. `TraderScreen.cs:164`, `VanScreen.cs:440`, `DeckEditor.Feedback.cs:140`) | I |
| `pack_tear` | crackling noise (57) | 0.45 s | pack opened (`PackSounds.cs:15`, from `ShopScreen.cs:1805`, `2033`, `2050`, `2094`) | E |
| `rare` | shimmer + G chord (58) | 1.40 s | Super Rare reveal (`PackSounds.cs:33`); slab below 10 (`PackSounds.cs:49`); unlock cards (`CampaignScenes.cs:2319-2328`); ribbons (`CampaignScenes.cs:1802`, `1808`); Recipe Book (`RecipeBookScreen.cs:682`); Album cover (`AlbumScreen.Cover.cs:337`) | E |
| `burst` | swish + shimmer + chord + thud (59) | 1.98 s | Ultra Rare+ reveal (`PackSounds.cs:36`); slab 10 (`PackSounds.cs:52`); set complete/poster (`CampaignScenes.cs:2325`); results crown (`CampaignScenes.cs:2022`); Album set stamp (`AlbumScreen.Spreads.cs:824`, `AlbumScreen.Sets.cs:441`); structure deck (`StructureScreen.cs:129`) | E, soft duck |
| `dp` | two high square notes (60) | 0.32 s | DP paid out: results (`CampaignScenes.cs:1827`, `1984`), van, grading and bracket sales (`VanScreen.cs:446`, `GradingDeskScreen.cs:833`, `DuelController.Brackets.cs:782`, `BracketScreen.cs:152`) | E |
| `level_up` | arpeggio + chord + shimmer (61) | 2.02 s | level up in results (`CampaignScenes.cs:1770`, `1854`, `1983`); Recipe Book (`RecipeBookScreen.cs:772`); Make it yours (`DuelController.Scouting.cs:130`); grading (`GradingDeskScreen.cs:761`) | E, tuned (C), soft duck |
| `prize_secret` | glass-bell 1-5-9 (`Sfx.Prize.cs:46`) | 1.17 s | prized card lands in a duel (`BoardFx.cs:1946`); Secret+ pack reveal (`PackSounds.cs:37`); slab 10 (`PackSounds.cs:54`) | E, tuned (E), duck 0.7 |
| `prize_ghost` | glass harmonica (`Sfx.Prize.cs:67`) | 1.29 s | same, Ghost rarities | E, tuned (E), duck 0.7 |
| `prize_starlight` | FM bell cascade (`Sfx.Prize.cs:79`) | 1.29 s | same, Starlight/Quarter Century; results crown (`CampaignScenes.cs:2023`) | E, tuned (E), duck 0.7 |
| `prize_ping` | FM ting (`Sfx.Prize.cs:95`) | 0.96 s | Gem Mint prize (`BoardFx.cs:1948`); slab 10 (`PackSounds.cs:53`) | E, tuned (E) |
| `prize_glint` | soft high bell (`Sfx.Prize.cs:98`) | 0.59 s | glint-only prize (`BoardFx.cs:1941`); Album cover reveal (`AlbumScreen.Cover.cs:1250`, `1257`, `1282`); Album Road page (`AlbumScreen.Road.cs:350`, `398`, `423`) | E, tuned (E) |
| `token` | rising sine + shimmer (69) | 1.18 s | a purchase or trade done (e.g. `TraderScreen.cs:165`, `CampaignScreen.cs:942`, `WeekendScreen.cs:661`, `BracketScreen.cs:805`); token unlock (`CampaignScenes.cs:2320`) | E |
| `coin_spin` | whoosh + 7 glints (72) | 1.30 s | coin toss flight, not under Reduced motion (`CampaignScenes.cs:698`) | E |
| `coin_land` | thud + ring (76) | 0.35 s | coin lands (`CampaignScenes.cs:715`) | E |
| `phase` | soft C + G (79) | 0.14 s | Battle Phase banner 0.8 (`BoardFx.cs:1595`); Standby/Main 2/End pulse 0.5 when something happens in it (`BoardFx.cs:1635`) | E, tuned (C) |
| `set` | tap (82) | 0.07 s | card Set face-down from hand/deck (`BoardFx.cs:402-403`) | E |
| `banish` | rising whoosh (84) | 0.57 s | banished, not destroyed (`BoardFx.cs:404`) | E |
| `chain_resolve` | tick down G to C (87) | 0.07 s | each link resolving, chains of 2+ (`BoardFx.cs:1170`) | E, tuned (C) |
| `draw_game` | open A chord (89) | 1.92 s | a draw (`DuelController.cs:6837`) | E, tuned (A), ducks |
| `pageturn`, `_2`, `_3` | page lift, swing, land (`Sfx.Album.cs:24`) | 0.26-0.29 s | Album spread turn, variants rotate (`AlbumScreen.Book.cs:902`); cover opening (`AlbumScreen.Cover.cs:616`); recipe/place unlock (`CampaignScenes.cs:2321`, `2324`) | I in Album, E elsewhere |
| `pageturn_fast`, `_2` | swing only (`Sfx.Album.cs:37`) | 0.11 s | flipping through (`AlbumScreen.Book.cs:907`) | I |
| `stamp` | rubber stamp (`Sfx.Album.cs:48`) | 0.17 s | Album set stamp (`AlbumScreen.Spreads.cs:815`), cover stamps (`AlbumScreen.Cover.cs:336`), last results row (`CampaignScenes.cs:1799`), stamp/accomplishment unlocks (`CampaignScenes.cs:2326`, `2329`) | E |
| `show_sting` | low hit + two brass stabs (`ShowSounds.cs:25-32`) | not exported | a headliner "going for it" (`DuelController.Show.cs:220`) | E, not tuned |
| `show_roar` | 12 saw voices gliding up + noise (`ShowSounds.cs:43-56`) | not exported | the show's payoff (`DuelController.Show.cs:237`) | E |
| `show_groan` | same, sagging down (`ShowSounds.cs:43-56`) | not exported | the show fizzles (`DuelController.Show.cs:262`) | E |

Also: Settings plays `summon` as the Master and Sound effects preview, `click` for Interface, nothing for Music
(`SettingsSound.cs:37-48`, `149`). `"deny"` (`BoardView.Tray.cs:1031`) is not a sound: the log records "unknown" and
nothing plays (`Sounds.cs:300`).

## 4. Coverage map

"Clicks" means the automatic `click` on buttons and clickable rows (`Ui.cs:85`, `127`, `549`, `558`), and `hover` on
button-style controls only (`UiHover.cs:126`). Row-style hovers and right-clicks are silent (`Ui.cs:552-559`).

| Screen, mode or moment | Music | Sounds | Silent gaps (read from the code) |
|---|---|---|---|
| Title | `menu`; after 45 s idle, the attract duel's `duel` theme | clicks | logo, attract start/stop |
| Main menu, About, Import | `menu` | clicks | none beyond screen changes |
| Settings | `menu`, or the paused duel's theme at 0.5 | clicks; slider previews (`summon`, `click`) | Music slider has no preview by design |
| Campaign map (main street) | `menu` | clicks; `token`/`error` on mat and other buys (`CampaignScreen.cs:941-942`, `1320-1324`, `2563-2632`) | node selection, tab changes, unlocks appearing on the map |
| Calendar, Close up, Daytime, Overtime | `menu` | clicks | the day moving on, the part of the day changing, Overtime starting: nothing (`CampaignScreen.cs:3083`, `2961-2985`) |
| Story scenes | `menu` (rain bed over the alley) | `flip` 0.5 per line, `click` 0.5 on advance (`StoryScreen.cs:151`, `265`) | typing out, portraits, speaker change; no mood music, no voice blips |
| Versus screen | `menu` | the boss's sting (ducks the menu), `level_up` on Make it yours | non-boss versus: nothing |
| Coin toss | `menu` | `coin_spin`, `coin_land`, then `win`/`turn` | none |
| Duel: draw, shuffle, summon, Set, move, destroy, banish, GY | duel theme | `draw`, `shuffle`, `summon`/`special`/`summon_big`, `set`, `place`/`move`, `destroy`, `banish` | position change (spec E: "stays silent"), Xyz material detach (`BoardFx.cs:415`), control change sounds as a plain move |
| Duel: chain | duel theme | `activate` rising per link, `chain_resolve` ticks, `negate`/`negate_effect` | a one-link chain resolving; deck-top reveal (`BoardFx.cs:278`: tray, no sound) |
| Duel: battle | duel theme | `phase` (Battle banner), `attack`, `impact`, `damage`/`damage_big`, `lp_tick` | attack negated, battle position replay, damage step |
| Duel: LP, turn, phases | duel theme | `turn` chime, LP ticks, `recover`, `cost`, phase pulses | Draw and Main Phase 1 (no banner), counters, ATK/DEF changes, equips, tokens leaving |
| Duel: your prompt | duel theme | clicks | no cue that it's your move, the CPU thinking, a prompt timing out |
| Duel: ace, cut-in, prize card | duel theme's lead layer | `summon_big` cut-in, prize chimes | the boss's tune enters mid-phrase (no bar quantize, `Sounds.cs:657-658`) |
| Duel: final blow, end | boss: victory/defeat ending; else theme carries on | `damage_big`, `win`/`lose`/`draw_game` | concede (clicks, then `lose`) |
| Duel tray (revealed card panel) | duel theme | the `"deny"` call | silent: `"deny"` doesn't exist (`BoardView.Tray.cs:1031`) |
| Pause | duel theme at 0.5 | clicks | none |
| Results | `menu` | count-up `place`/`stamp`, `rare`, `lp_tick`, `dp`, `level_up`; crown `burst` + `prize_starlight`; unlock cards (`CampaignScenes.cs:1788-1870`, `2022-2023`, `2319-2329`) | none in the code |
| Shop and packs, Last call | `menu` | `pack_tear`, `draw` per card, `flip`, `rare`/`burst` + prize chimes, `lp_tick` summary, `token`/`error` | entering the shop, Gus's lines |
| Card Trader | `menu` | `token`, `error`, clicks | — |
| Recipe Book, structure decks | `menu` | `rare`, `level_up`, `burst`, `error` | — |
| Deck editor | `menu` | `place`, `draw`, `move`, `error` (Interface group) | saving a deck, filters, search, ban menu (clicks only) |
| Album | `menu` | page turns, `stamp`, `burst`, `prize_glint`, `flip`, `token`, `error` | Cards, Shelf, Appraisal tabs (clicks only) |
| Grading Desk | `menu` | `click`, `error`, `damage` (crack), `flip`, slab number (`rare` or `burst` + `prize_ping` + chime), `level_up`, `dp` | — |
| Scorebook | `menu` | clicks | an accomplishment earned on the spot; only the results unlock card stamps (`CampaignScenes.cs:2329`) |
| Road (map), Champion's Ladder | `menu`; duels per section 1.3 | clicks | progress on the road, a rung climbed |
| Champion's Circuit | as the circuits | as the circuits | no New Game+ start cue in the code |
| Weekend Cup | `menu`; every duel `duel`, final too | clicks, `token` (entry), `error`, prize packs through the shop view | the final, the title, Swiss pairings |
| Back Alley tab | `menu` + rain bed | clicks, `error` | the alley's own music never plays outside duels |
| Moth's van | `menu` + rain bed | `dp`, `error` | — |
| Alley tables, headliners' show | `alley` / `orvel` / `nyx` / `no-limits` | duel sounds; show sting, roar, groan | — |
| Alley Brawl, Midnight Open, Locals brackets | `menu` on the bracket screen; `alley` or `master` final | `flip` per revealed match, `dp`, `token`, `error` | — |
| Time Capsule | `menu`; seats `duel` unless the regular has a theme | clicks only | the pack replay: no tear, no flip, no rare sound (`CampaignScreen.CapsulePacks.cs:10-14`); box picked |
| Free Duel, tag duels | `menu`, then `duel` | duel sounds | paused under the main menu: `menu`, and the theme restarts after |
| Lessons | `duel` | duel sounds; `win`/`turn` verdict | — |
| Replays | last duel's theme (from code; not run) | duel sounds | browser: clicks only |

## 5. The engine

**Synthesis** (`Sfx.cs:106-289`): sine, square, saw and triangle oscillators read straight from the phase (no band
limiting, `Sfx.cs:112-122`); one-pole low-pass, filtered noise with a moving cutoff, an exponential-ish envelope, mix,
delay, a feedback echo (`Sfx.cs:217-224`), and peak-normalising with 5 ms end fades (`Sfx.cs:235-247`). Themes add
ADSR voices with envelope-opened two-pole filters and vibrato (`Sfx.Themes.cs:296-329`). Prize chimes add inharmonic
glass bells and two-operator FM (`Sfx.Prize.cs:19-43`). Everything is mono, 44.1 kHz, deterministic (fixed seeds).

**Playback** (`Sounds.cs`):

- At startup, on the main thread: 49 effects + the menu loop become `AudioClip`s (`Sounds.cs:205-208`); the show's
  three are added later (`DuelController.Show.cs:73`). The everyday theme builds on a worker thread
  (`Sounds.cs:219`, `527`).
- Effects: a pool of 16 `AudioSource` voices, one sound each; a free one, else the oldest, sparing prize chimes
  (`Sounds.cs:50`, `342-354`). Music: one source per layer (7 per theme), all `PlayScheduled` on the same DSP time so
  they stay in sync (`Sounds.cs:477-494`). One more source for stings and endings (`Sounds.cs:217`), one for the rain bed.
- Themes kept: the everyday one, the duel's, and any playing; others are destroyed when a new one is asked
  (`Sounds.cs:519-526`). Muted (`-mute`) or Music/Master at 0: no theme is built at all (`Sounds.cs:181`, `518`).
- Volume groups: Master (default 1.0), Sound effects (0.8), Music (0.5), Interface (0.65), saved in PlayerPrefs; old
  interface settings migrate once (`Sounds.cs:54-153`). No Unity `AudioMixer`: it's a code-only mix.
- Limiter: lookahead peak limiter on the final mix, threshold 0.89, 2 ms lookahead, 120 ms release, ceiling 0.98,
  stereo-linked, no allocation (`Limiter.cs:12-55`), run in `OnAudioFilterRead` with the background fade and `-mute`
  after it (`OutputLimiter.cs:7-14`).

**The sound log and the checks:**

- Automated runs keep the last 4,000 plays (name, group, volume, pitch, played or why not) and ignore window focus
  (`Sounds.cs:358-384`). `Played` counts every effect, sting and ending (`Sounds.cs:761`).
- Harness `--audio-check`, 8 rows (`src/Ygo.Harness/AudioCheck.cs:34-94`): every effect renders clean and the same
  twice; against `fixtures/audio-baseline.txt`; loudness families; all themes (lengths, seams, LUFS); the boss list;
  tuning; the limiter at 44.1 and 48 kHz; warnings for small speakers and aliasing.
- `--export-sounds <folder>` writes every effect, the menu loop, `tour.wav`, each theme's layers and one-shots, a
  boss-duel demo per theme with a timing guide, the rain bed and `alley-night.wav` (`SoundExport.cs:11-71`).
- `--boss-music` lists every boss duel and renders each theme key once (`SoundExport.cs:74-93`).
- `--sounds <prefix> <folder>` writes a prefix's effects (`Program.cs:267-275`).
- App checks: `-soundcheck` (51 steps), `-musiccheck` (20 steps), per `AUDIO-PASS-1-SPEC` "As built"
  (`DuelController.SoundCheck.cs`, `DuelController.MusicCheck.cs`). Not run here.

**Real limits:**

| Limit | Value | Source |
|---|---|---|
| Theme render time | 0.51-1.09 s each on a worker (harness, .NET 7, this Mac) | `--export-sounds` |
| Startup render | about 0.24 s for 49 effects + 0.13 s for the menu loop, main thread (harness timing; Unity's Mono not measured) | `--export-sounds` |
| Sting render | separate and fast (`RenderSting`), must finish within 2 s of asking | `Sfx.Themes.cs:584-585`, `Sounds.cs:644` |
| Theme memory | 43 MB (`duel`) to 64 MB (`nyx`) as 32-bit floats: 7 layers + 3 one-shots. Unity's in-memory clip format not verified | exported WAV lengths; `Sounds.cs:519` "tens of MB" |
| Effect voices | 16; the 17th steals the oldest | `Sounds.cs:50` |
| Effect length | the check allows 0.01-3.0 s | `AudioCheck.cs:49` |
| Loop seams | every layer wraps its tail to the start; row 4 found no seam jumps; rain bed seam 0.036 against 99.9% of steps under 0.30 | `Sfx.Themes.cs:439-444`, `--export-sounds` |
| Output rate | rendered at 44.1 kHz; Unity resamples to the device rate | `Sfx.cs:15` |

**What the synth can't do well today:**

- No stereo: every clip is mono, no panning anywhere (no `panStereo` in the code; review item M4 not built).
- Aliasing: naive square and saw. Row 8 warns `dp` at -25 dB, `lp_tick` -28 dB, `click` -44 dB against a -50 dB target.
- Small speakers: with a 150 Hz high-pass, `damage_big` (-17.0) is not louder than `damage` (-16.4) (row 8 warning).
- No reverb or space, only a feedback echo.
- One take per noise sound (fixed seeds); variety is only the ±3% pitch jitter (the Album's page turns have three).
- Music form: 16 bars, one section, one chord a bar, the same tune repeating; no intro, bridge, tempo or key change;
  endings quote only the first bar.
- Layer changes start whenever the state changes, not on a bar or phrase line.
- Instruments are filtered oscillators: no sampled drums, strings, piano, guitar or voice.
- Tuning: effects are moved to the music's key only by a whole-sound pitch shift (KeyRatio, -6..+5 semitones,
  `Sfx.Tuning.cs:34-38`), which also changes their length and timbre; non-tonal effects aren't tuned at all.

## 6. Open promises

| Item | Where promised | State in code today |
|---|---|---|
| Owner's listening pass of audio pass 1 | `AUDIO-PASS-1-SPEC` "Listening pass"; `TODO.md:187-190`; JAK-36 "blocked on the owner" | Not done. Nothing has ever been heard |
| Own themes for Ilse and Vera | `TODO.md:196`; JAK-36; review Q6/M2 | Not done: transposed copies of Nocturne and Rhea (`Sfx.Themes.cs:229-234`) |
| More duel-theme variety, a 64-bar everyday theme with a tune and a counter-melody, a second everyday theme | review M2 (`PRODUCTION-REVIEW-AUDIO-2026-11-20.md:350`); JAK-36 | Not done: `duel` is still 16 bars, no tune |
| Music outside duels (menu, workshop, shop, story moods), resuming where it was | review M1 (`:349`) | Not done: one `menu` loop; tracks restart from the top |
| Row 8 warnings: aliasing, small speakers | `TODO.md:197`; JAK-36 | Not done: the same 4 warnings today |
| Band-limited oscillators, reverb send, seeded takes, small-speaker harmonic layer | review M5 (`:353`) | Not done (partly: new clips for banish, coin, chain resolve, draw game were built in pass 1) |
| Stereo by side | review M4 (`:352`) | Not done |
| AudioMixer with snapshots | review M3 | Built as a code-only mix and limiter instead (spec decision 4); done in substance |
| Character text blips | spec decision 7; `TODO.md:198`; review B2 | Not done |
| Crowd and room tones (cup finals, brackets, shop, hall) | review B2 | Not done; only the show's roar and groan exist |
| Sectioned duel scores, bar-quantized changes, ace tune on a phrase | review B3, finding 14 | Not done |
| Composed music by a person | review B1 | Not done |
| `UI-ROADMAP.md` item 22 (2000 LP, seven layers) | `TODO.md:199`; spec section L | Not checked here (a doc) |
| Settings screenshot misses "Mute in the background" | `TODO.md:191-193` | Not checked here (an app check) |
| Not verified: real device switch, manual background fade, Windows | `TODO.md:194-195` | Still unverified |
| Hear the rain bed, alley and Orvel themes; the show's sting, roar, groan; the page turns and stamp; the count-up and pack sounds; `token` on a trade | `TODO.md:655`, `682`, `732`, `768`, `779`, `179-180`, `367` | Never heard |
| The alley tab plays the alley theme with the bed (`alley-night.wav` "as the Back Alley tab plays them") | `SoundExport.cs:31-33` | Not so: the tab plays `menu` + bed (`DuelController.cs:3172-3185`); `alley` plays only in alley duels |
| No Limits theme | `NO-LIMITS-SPEC` section 11 | Built (`Sfx.Themes.cs:220-228`); the table is `ready: no` (`campaign/alley-events.txt:119`), so likely unheard in play. Not verified |
| Album decisions 1-2 (stamp under burst; grid pages keep `flip`) | `ALBUM-NEXT-AUDIO-2026-11-29.md:364-370` | Built as recommended; "not decided" by the owner |

## 7. Numbers (run 2026-12-25)

Commands: `dotnet build src/Ygo.Harness -c Release -o build/bin/audio-audit` (0 errors), then from the repo root
`dotnet build/bin/audio-audit/Ygo.Harness.dll --audio-check`, `--export-sounds build/audio-audit-export` and
`--boss-music`. Logs: `build/audio-audit-export/audio-check.log`, `export.log`, `boss-music.log`.

- `--audio-check`: 60 ok, 0 FAIL, 4 warn, 20 s. Last lines:

```
audio check: warn 8 small speakers (150 Hz high-pass): damage_big -17.0 isn't above damage -16.4 (...)
audio check: ok 8 stamp on small speakers (400 Hz high-pass x2): -22.8 -> -29.1
audio check: warn 8 alias dp: strongest 147 Hz (harmonic 21) at -25 dB against the note (pass 2's target: under -50 dB)
audio check: warn 8 alias lp_tick: strongest 600 Hz (harmonic 29) at -28 dB against the note (pass 2's target: under -50 dB)
audio check: warn 8 alias click: strongest 21300 Hz (harmonic 19) at -44 dB against the note (pass 2's target: under -50 dB)
audio check: all fine, 4 warn
```

- Row 1: "49 render, no NaN, peaks 0.07-0.95, lengths 0.018-2.60 s". Row 4: "19 render ... loops 24.0-49.2 s,
  bed+drums+lead -23.1 .. -20.0 LUFS". Menu loop -21.2 LUFS. Row 5: 38 boss duels. Row 6: 14 tuned roots. Row 7: final
  blow in 1.73, out 0.890, clamped 0.
- `--export-sounds`: "Wrote 50 sounds and tour.wav", "Wrote 19 themes and their demos", rain bed 12.0 s, peak 0.60,
  `alley-night.wav` 82 s. 570 MB of WAVs in `build/audio-audit-export/`.
- `--boss-music`: "38 boss duels, 35 theme keys, all fine".
- Counts: 1 plain loop + 19 themes = 20 music tracks; 49 + 3 = 52 effects; 81.0 min rendered in all; 9.6 min of
  distinct composed loop time plus the 22.9 s menu loop.

## Not verified

- Nothing was heard. No Unity run, no app check (another agent holds Unity).
- The show's three sounds weren't rendered (they live in Unity code).
- Replay music, the attract duel's music and the No Limits table being unreachable are read from code, not run.
- Theme memory in Unity and startup time under Unity's Mono weren't measured.
- Silent gaps are what the code shows; a sound could come from a path this read missed (the grep covered every
  `Sounds.Play`, `PlayLater`, `PlayExact`, `PackSounds` and `BoardFx.Sound` call in `unity/Assets/Scripts`, checks excluded).
