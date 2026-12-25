# Audio redo: design spec for Duel Circuit's music and sound (2026-12-25)

> **Start here.**
> **What it is:** redo all of the game's music and sound. Today one 23 s loop plays outside duels and one tuneless loop
> plays in most duels. After the redo, each place, mode and important boss has its own music, and the silent duel
> moments have sounds. The existing reactive duel music is kept (Route 5A). Nothing has been heard yet.
>
> **Three slices, each funded only after the last one lands** (agent-days include one rewrite per theme, 8.9):
>
> | Slice | What the player gets | Agent-days | Owner listening |
> |---|---|---|---|
> | **Core** | Fixes the audit's gaps 1-6; the pilot; the new player; Home, the Circuit, two Table themes, the Workbench, results and endings; the duel's silent moments | about 57-64 (+0-8 if gate 1 asks for S7) | about 7 h |
> | **Story** | Vera and Ilse (JAK-36), the Gauntlet with Kelda, the champion cue, the Back Alley and its finale, Lamplight | about 21-22 | about 2-3 h |
> | **World** | Bands and crowns, the Library, the Road, the alley's tables, Home's other rooms | about 33-60 | about 3-5 h |
>
> Total: about 110-155 agent-days, plus about 12-15 owner hours in short passes over weeks.
>
> **One answer needed before work starts** (section 11.1): skip the sample-bank round (B2) in the first pilot. Agree?
>
> **Decided (owner, 2026-12-25):**
> - Whether AI-generated music ships is decided after the pilot. Until then it is a real candidate for the non-duel
>   tracks, and nothing generated enters the repository or a build (11.0, decision 8).
> - The owner gives the listening time: about 12-15 hours over the coming weeks, in passes of 15-45 minutes (11.0,
>   decision 9).
>
> **Read next:** section 1 (before and after), 9 (stages by slice), 11 (every other decision, and when it is asked).

One ticket's design: where music and sound play today, where more goes, and which bosses, modes and events get their
own. **Design only.** No code, no audio, nothing heard. Written by a Game Audio Engineer agent (Opus) from the code at
`main` (`c262c3c`) and these inputs, all written tonight:

- [AUDIO-AUDIT-2026-12-25.md](AUDIO-AUDIT-2026-12-25.md): every track and sound today (the audit).
- [AUDIO-CONTENT-MAP-2026-12-25.md](AUDIO-CONTENT-MAP-2026-12-25.md): characters, places, modes, moments (the map).
- [AUDIO-ROUTES-STUDY-2026-12-25.md](AUDIO-ROUTES-STUDY-2026-12-25.md): five ways to make the audio (the study).
- [AUDIO-ROUTES-COUNTERPOINTS-GPT-2026-12-25.md](AUDIO-ROUTES-COUNTERPOINTS-GPT-2026-12-25.md): a second opinion on
  the study, by ChatGPT, passed on by the owner (the counterpoints).
- [AUDIO-THEMES-BRIEF-2026-12-25.md](AUDIO-THEMES-BRIEF-2026-12-25.md): the Narrative Designer's roster, motifs and
  mood briefs (the brief). **The brief owns what each piece should feel like; this spec owns where it plays, how it is
  built and in what order.** Section 4 is reconciled with it; where they still differ, section 4.7 says so.

Also read: [PRODUCTION-REVIEW-AUDIO-2026-11-20.md](PRODUCTION-REVIEW-AUDIO-2026-11-20.md) (the review) and
[AUDIO-PASS-1-SPEC-2026-11-20.md](AUDIO-PASS-1-SPEC-2026-11-20.md) (pass 1, as built).

**Decided by the owner (2026-12-25)** and followed throughout: redo all of it; design only tonight; **Route 5A** (a
source-agnostic player first, the reactive system kept); the sampler and instrument bank deferred behind the pilot;
generated music allowed **in the private listening pilot only**; the pilot includes a menu → duel → results sequence.
Section 11 has the full list and what is still open.

**Checked in code, because the inputs depend on it:**

- `"deny"` is played at `BoardView.Tray.cs:1031` (`FormConfirm`, when the summon form has a problem) and is not in
  `Sfx.Effects`.
- The theme choice in `NewDuel` (`DuelController.cs:2313-2326`) has no `cupMatch` branch, though `cupMatch` is a
  parameter (`DuelController.cs:2164`) and the Weekend Cup passes it (`DuelController.Weekend.cs:166`).
- `UpdateMusic` (`DuelController.cs:3171-3201`) plays `menu` for every menu and treats the title in attract as not a
  menu. The danger line is a fixed `<= 2000`.
- Replays store mats since version 5 (`Replays/Replay.cs:59-62`, `Version = 6`) but no music: the pattern a music field
  would follow.
- Own-theme lookups by character id: `BossMusic.ForGuest` (`BossMusic.cs:39`), `LadderMusic`
  (`DuelController.Ladder.cs:27`), `RoadMusic` (`DuelController.Road.cs:114`), `CapsuleMusic`
  (`DuelController.Capsule.cs:136`), called from `DuelController.cs:2313-2326`. A character whose id is a theme id
  carries it into those modes today: Ines and Vera in Capsule seats (`capsules.txt:51`), Rhea, Seraph and Ilse on the
  Ladder (`ladder.txt`). No Road champion's id is a theme id, so the Road never plays one. Orvel's theme is reached only
  through his table's `music: orvel` line (`alley-events.txt:83`); his character id is `power-patron`.

---

## 1. What the player gets

| Where | Today | After the redo |
|---|---|---|
| Outside duels | One 22.9 s synth loop everywhere, back to the top after every duel | The Circuit theme on the title and the map, tinted by band; Gus's Home theme in the shop by part of the day; the Workbench for long menu sessions; four story moods; the Library, the alley, the bus and the Capsule each sound like their own place. Music picks up where it left off |
| Everyday duels | One 32 s loop with no tune, in every ordinary duel | Two Table themes that take turns, each with a hook, sections and 2-3 minutes before it repeats. Each comes in seven band colours, so ordinary matches age with the climb |
| Bosses | 8 characters with own themes (2 of them copies); 25 boss duels (21 circuit finals, 4 Gauntlet matches; 24 people) on 7 band themes (checked with `--boss-music`; the audit's 28 was off) | Vera and Ilse get their own; Kelda gets the Gauntlet's last page; the six band-ending bosses get crown variations; Gus, Kit and Ines get variations of Home and the Road; shared bosses keep their band theme and get a personal touch in their sting |
| The story | Silent apart from the loop | Seven motifs run through the game (the Bell, Home, the Climb, the Rival, the Name, the White Coat, the Held Card); the champion scene and the finale follow their lines |
| Duel feel | Layers change mid-bar; the boss tune enters mid-phrase; endings quote one bar | Changes land on bar lines, the tune enters on a phrase, endings are written per theme and sit in its key; the final blow stops the music for the glass shatter |
| Silent moments | Position change, detach, deck-top reveal, counters, ATK/DEF changes, targeting, the CPU thinking, the Capsule's packs, day changes, Overtime, screen changes: nothing | Each has a short sound; the summon form's refusal sound (today a name that doesn't exist) plays |
| The Weekend Cup | Every duel, final too, plays the everyday loop (a bug) | Saturday's Table with a crowd, Sunday's final arrangement |
| The sound itself | Mono, aliasing, no room, one take per noise | Stereo by board column, no audible aliasing, a small room, several takes per physical sound, hits that still land on laptop speakers |
| Access | Most cues have a picture; some don't | Every important sound has a visual twin; a Mono setting |

## 2. Today, in one page

Full facts: [the audit](AUDIO-AUDIT-2026-12-25.md). The headlines:

- **Everything is synthesized at run time.** 49 effects in `Sfx.Effects` plus 3 built in Unity (`ShowSounds.cs`), one
  plain loop (`menu`) and 19 layered themes (17 compositions; `ilse` and `vera` are transposed copies of `nocturne` and
  `rhea`). 10.0 minutes of distinct music with the menu loop (9.6 without it). No audio files.
- **Every theme is 16 bars, one section, one chord a bar.** Seven layers (bed, drums, lead, drive, dread, hope, lethal)
  fade by volume, 1 s, whenever the duel state changes, not on a bar line. Endings quote the first bar.
- **Who has music:** 8 characters, 2 places (alley, No Limits), 7 band themes plus `tagcup`. 38 boss duels on 35
  theme keys. No own music for the Weekend Cup, Midnight Open, Alley Brawl, the Road, the Capsule, the Library cups,
  Every Era, the Locals, the Champion's Circuit, story scenes, the shop, the Album, the map or the title.

The worst gaps:

1. One 22.9 s `menu` loop covers every screen outside a duel and restarts after every duel.
2. The everyday `duel` theme has no tune and carries most duels, the attract duel and the whole Weekend Cup.
3. Silent duel moments (audit section 4), and a call to a sound named `"deny"` that never plays.
4. The Weekend Cup's duels never reach the theme choice: all play `duel`, final included.
5. The Back Alley tab plays `menu` plus the rain bed; the alley's own music never plays outside alley duels, though
   `--export-sounds` writes `alley-night.wav` "as the Back Alley tab plays them".
6. Mono only; aliasing warnings on `dp`, `lp_tick`, `click`; `damage_big` no louder than `damage` on small speakers.
7. **Nothing has ever been heard.** The owner's listening pass of audio pass 1 never happened (JAK-36 is blocked on it).

---

## 3. The music map

One row per screen, mode and moment. The map's modes (its section 5) are all here; rows with no music of their own say
so. Theme ids are the names stages build against: a family, a dot and a variation (`home.late`). Section 4 says what
each family is.

**Transitions:**

| Word | Meaning |
|---|---|
| **XF n** | Crossfade over n seconds, now |
| **Bar-XF** | Crossfade starting on the next bar line of the playing track (at most one bar's wait, about 2 s) |
| **Resume** | The track keeps its place while away. Back within 3 minutes: it fades back in where it was. Later: from the top of its A section, never the intro |
| **Sting** | A one-shot (1-4 s) over a ducked or stopped track |
| **Carry** | The playing track goes on unchanged |
| **Layer** | Same track; a layer fades in or out on the next bar |
| **Line-cued** | A cue in sections that each loop until the story line advances, then moves on at the next bar (or at once, for a hit) |

**Priority:** **must** (the redo fails without it), **should** (in the redo, cut if time runs out), **later** (after
the redo, or when its content is reachable). Priorities follow the brief's tiers (section 4).

**Class:** the least a row needs from the player of section 8.2, whatever the source.

| Class | What it is | What still reacts |
|---|---|---|
| **Mix** | One approved loop (stereo) with a loop range; tempo and key declared only where a Bar-XF or a tuned sound needs them | volume, ducking, crossfades, Resume |
| **Cue** | A Mix one-shot: a sting, an ending, a stinger; or a line-cued set of sections | ducking; line-cued sections advance with the story |
| **Stems** | Aligned layers with a declared key, tempo and section cue points | everything in section 5 |
| **Synth** | Today's renderer playing a score | everything in section 5; the fallback for every row |

Every Stems, Mix or Cue row falls back to Synth if its files are missing or fail the manifest check (8.2). **Duels and
bosses default to Stems (or Synth),** because the owner said to keep the reactive system. A Mix duel theme loses the
ace's tune, the low-LP layers and endings in key. Whether that is acceptable for a duel track the owner prefers is a
gate 1 question, answered after hearing both (8.5, 11.2).

### 3.1 Title and the circuit map

| Screen or moment | Today | After | Class | Starts / ends | Priority |
|---|---|---|---|---|---|
| Title | `menu` | `circuit` (full version, all band colours in turn); opens on the Climb, the Bell answers | Mix | From the top at launch; Resume after | must |
| Title, attract duel (after 45 s idle) | `duel` | Carry `circuit`; attract duel effects at 0.5 (the brief puts the Table here: 4.7) | Mix | Carry | must |
| Main menu, About, Import Cards | `menu` | Carry `circuit` | Mix | Carry | must |
| Settings | `menu` or the paused duel at 0.5 | Carry whatever plays (the brief says Workbench: 4.7) | — | Carry | must |
| Campaign map | `menu` | `circuit.<band>`: the band's lead instrument takes the tune over a fixed bed (seven tints: 4.3) | Mix (tempo declared) | Bar-XF in; Resume | must |
| Map: changing band tab | `menu` | Bar-XF to that band's tint (same tempo and bar grid across tints) | Mix | Bar-XF 2 | must |
| Map by part of the day | nothing | **later:** four time-of-day mixes of each tint (the brief asks for them now: 4.7). The map's light already shows the time | Mix | — | later |
| Free Duel and Tag Duel setup, replay browser | `menu` | Carry `circuit` | Mix | Carry | must |

### 3.2 Gus's shop and the day

| Screen or moment | Today | After | Class | Starts / ends | Priority |
|---|---|---|---|---|---|
| Card Shop, Morning | `menu` | `home.morning`: solo piano or guitar, high and airy, light shaker | Stems (3: the part's mix, `counter`, `friday`) | Bar-XF in; Resume | must |
| Card Shop, Afternoon | `menu` | `home.afternoon`: the full trio, relaxed swing, the tune complete | Stems (3) | as above | must |
| Card Shop, Evening | `menu` | `home.evening`: the busiest, a counter-line, handclaps; Fridays add the `friday` layer | Stems (3) | as above | must |
| Card Shop, Late | `menu` | `home.late`: half the instruments, slower, space; on Fridays once the alley is open, one far-off accordion note (`friday` layer) | Stems (3) | as above | must |
| Part of the day changes while on screen | nothing | Bar-XF to the next part and the `daypart` sound. Parts differ in tempo, so it is a bar-end crossfade | Stems | Bar-XF 4 | must |
| First Light (the day's first duel, Morning) | nothing | `first_light` sting: a tiny high Bell, then the duel's music | Cue | Sting, then the versus rules | should |
| Last call (Late deal shown) | nothing | `last_call` sting: `till_bell` and a 2-bar tag over `home.late` | Cue | Sting over Carry | should |
| Overtime starts | nothing | `home.overtime`: Late with one more instrument gone and a clock tick | Mix | Bar-XF 2 | should |
| Day turn, Close up | `menu` | `home.close`: Home's last two bars as a cadence, the `sign_flip`, then the next Morning's first bar | Cue, then Stems | Cue; new track from the top | must |
| Calendar view | `menu` | Carry the playing track | — | Carry | must |
| Card Trader | `menu` | `workbench`, as the brief says (row 29): trading is focused work, like the deck editor | Mix | XF 1; Resume | should (built in Core) |
| Opening a pack | `menu` | Carry, ducked under reveals (section 7) | — | Carry | must |
| Gus's Pick, Saturday Tournament Pack | `menu` | Carry | — | Carry | — |
| Day-of-week flavours (Tournament Day crowd, Quiet Sunday rain, Trade Night binders) | nothing | ambience beds under `home` | Mix | Layer | later |

### 3.3 Workshops and menus (today all `menu`)

| Screen | After | Class | Starts / ends | Priority |
|---|---|---|---|---|
| Deck editor (campaign and menu), Recipe Book, structure decks | `workbench`: Home's chords, no tune, soft keys, light pulse; must survive 30 minutes | Mix | XF 1 in; Resume | should (built in Core: a tune-led `circuit` is wrong for focused work) |
| Album, Locker, Gus's Scorebook | `workbench` | Mix | XF 1; Resume | should (built in Core) |
| Grading Desk | `workbench`; later `loupe` (metronome, celesta) | Mix | XF 1; Resume | should; `loupe` later |

### 3.4 Story scenes

The place picks the bed; about 50 scenes carry a `mood:` line in `story.txt` (brief 5.3 lists them).

| Mood | Music | About how many | Class | Priority |
|---|---|---|---|---|
| Shop day | the current `home` part, scene mix (lead thinned, lower) | 90 | Stems (mix rule) | must |
| Alley night | `alley.tab` (table colour where set) | 50 | Mix | must |
| Library | `library.tab` | 40 | Mix | should |
| On the road | `road.tab`; postcards `road.postcard` (solo harmonica and guitar) | 35 | Mix | should |
| `lamplight` (tender) | Lamplight, carrying Home or the Held Card (two versions) | 15 | Mix | must |
| `ceremony` (pins, titles) | Ceremony cue, the Name motif, a pushpin on the landing | 14 | Mix | should |
| `threshold` (a new era) | Threshold cue, the Climb held on its open step | 12 | Mix | should |
| `hush` (a quiet table) | Hush cue, or the table theme's intro | 10 | Mix | should |
| One-offs | `cue.champion`, `ilse.entrance`, `cue.finale` (4.3) | 3 | Cue (line-cued) | must |

- A scene's music starts with a Bar-XF 2 and Resumes the track that played before when the scene ends.
- Two scenes in a row with the same mood: Carry.
- About 30 No Limits scenes: reserved (the brief's section 7).

### 3.5 Before and after a duel

| Moment | Today | After | Class | Starts / ends | Priority |
|---|---|---|---|---|---|
| Versus screen, boss | `menu` ducked under the boss's sting | The boss's sting (with their personal touch, 4.5), then the theme's `intro` (bed only, low-passed) while you pick a deck | Cue, then Stems | Sting, then the intro loops; the first turn moves it to section A on the next bar | must |
| Versus screen, everyday | `menu` | The coming duel's `intro` (bed only) | Stems | XF 1 | must |
| Coin toss | `menu` | Carry the intro; `coin_spin`/`coin_land` as today | Stems | Carry | must |
| Results, after the ending | `menu` | A results stinger (brief 5.16: Quiet, Win in the world's colour, FLAWLESS, COMEBACK, Clear, Crown, a record, nickname), then the place's music Resumes under the count-up | Cue, then the place's Mix | Sting, then Bar-XF 2 | must |
| Unlock cards | `menu` | Carry the place's music; each card's sound (section 6) | — | Carry | must |
| Back to the map | `menu` restarts | `circuit.<band>` Resumes | Mix | Bar-XF 2 | must |
| Stuck? advice, loaners, scouting | `menu` | Carry | — | Carry | — |

"The place's music" is the world the duel belongs to: `circuit` for the circuits, `home` for shop events, `alley.tab`,
`library.tab`, `road.tab`, `home.tape` (Capsule).

### 3.6 Duels by mode

The duel's theme is still picked once in `NewDuel`. "Band colour" means the band of the circuit the duel belongs to;
outside circuits, the player's highest band cleared (so Free Duel music grows with you, and stays the same run to run).
**Every row in this table is Stems (or Synth),** with its sting and endings as Cues.

| Mode | Today | After: everyday seats | After: boss seats and finals | Priority |
|---|---|---|---|---|
| Circuits, non-final matches | `duel` | `table.<band>` (Table A or B by the rule in 3.6.1) | Gus and Vera play their own where they sit (Gus: `home.table`; Vera: `vera`) | must |
| Circuit finals | band theme, keyed | — | band theme (reworked in the World slice), keyed by order in band as today, with the boss's sting touch; band-ending finals `<band>.crown` (Hollis is `beginner.crown`); Vera `vera` | should (bands); must (Vera) |
| Tier 0 Gauntlet | `gauntlet`, keyed by match | — | `gauntlet`, one more layer each round (match 1 to 3); match 4 `gauntlet.kelda` | must |
| Tag Cups, Tag Night | `duel`; final `tagcup` (keys 0, +3, -2, +5, 0, +3, -2: three keys used twice) | `table.<band>` | `tagcup` as today; its redo later. A pair shares `tagcup` even when one of them is in the follow list (Vera at Tag Night): the follow list applies to one-on-one seats | later |
| Guests | own theme | — | Vera `vera.rematch` (the rematch) or `vera`; Ilse `ilse.<deck>`; Ines `home.duet` (her guest duel and the Goat Cup only); Nocturne `nocturne`; Rhea `rhea`, Seraph `seraph` as today until their own later (4.7) | must (Vera, Ilse); should (others) |
| Gus's Lessons | `duel` | `table.beginner`, quieter (mix rule: no drive layer) | — | must |
| Bounties | none of their own | (inside circuit duels) | — | — |
| Champion's Circuit (New Game+) | as circuits | as circuits | lap-one theme plus the `rebuilt` layer; new stings with the Climb going down; each champion lap ends on the tail of `cue.champion` (brief row 9) | should |
| Weekend Cup, Saturday rounds | `duel` (bug) | `table.<room band>` plus the `crowd` bed layer. Room band: the six band rooms use their band; the Gauntlet room uses the `gauntlet` colour; the Library room uses the `library` duel mix (World slice) and `table.master` until then | — | must (the bug); should (crowd) |
| Weekend Cup, Sunday semi and final | `duel` (bug) | — | `table.final`, keyed by room; game 3 adds the crowd hush between turns | should |
| Format Library cups | `duel`; last match `master`; the Champion's table `gauntlet` (`DuelController.cs:1832`) | `library` duel mix in the cup's era colour | the same, plus the boss's sting touch; Ines `home.duet` at the Goat Cup | should |
| Library Locals | `duel`; final `master` 0 | `library` duel mix, a bracket drum pattern | final: the `final` layer | should |
| Every Era final | `master`, a semitone up per round | — | `library.era`: the Library as a procession, each round its year's colour, a step higher; round 1 carries Ines's counter-melody | should |
| Champion's Ladder | own theme or `gauntlet` +3 | until later: `library` duel mix, Master colour | Ilse's rung `ilse.<deck>` through all four without a break; later `gauntlet.ada` ("This Week") and a step-per-rung arrangement | later (Ilse's rung must) |
| Back Alley tables | `alley`, seat 4 +5 | `alley.<table>` (Dumpster Row, Basement, Black Market) | seat 4 and encores `alley.encore`; headliners: `alley.encore` + show sounds; `orvel`; `nyx` | must (alley); should (Orvel, Nyx) |
| Alley Brawl | `alley` | `alley.brawl` (bracket arrangement, the Bell between rounds) | the same | should |
| Midnight Open | `alley` | `alley.<table>` | final `alley.midnight` ("Two in the Morning") | should |
| No Limits table, Invitational | the table: `no-limits` (not reachable); the Invitational bracket: `alley` (`BracketMusic`) | — | `no-limits` as is; reserved slot (brief 7) | later |
| Borrowed Road | own theme or `duel` | `road` duel mix (stops 1 to 5); house champions add their town signature (section 6) and sting | stop 6 `road.kit`; Rank 10 adds a layer for the second deck | should |
| Time Capsule | `duel`; Ines `ines`, Vera `vera` | `table.<box year's band>`; Ines plays the Table (she is not in the follow list; today she plays `ines`) | the follow list: Vera `vera`, Kit `road.kit`; Gus at round 5 `home.table` | should |
| Free Duel, Tag Duel | `duel` | `table.<band>` | an opponent in the follow list (Vera, Ilse, Gus, Kit) plays theirs | must |
| Replays | last duel's theme (not run) | the theme recorded in the replay (section 5.8) | same | should |

**Who follows whom** (brief decision 3, adopted): only **Vera, Ilse, Gus and Kit** carry their theme into other modes.
Everyone else takes the place's music plus their sting. Today any character whose id is a theme id carries it (Ines
in her Capsule seat, Rhea and Seraph on the Ladder), and a modded guest whose id matches a theme would too. The list
becomes data in `campaign/music-map.txt` (stage S2). A modded character gets a theme only by adding itself to `follows:`
in a mod's copy of the map.

**Which file wins:** `alley-events.txt`'s `music:` lines stay the source for alley tables (they are per table and
already moddable; `BossMusic.cs:55-56` checks them). `music-map.txt` points to them and never repeats them. Any `music:`
value or replay id naming a cut id goes through one id map (`duel` → `table`, `ines` → `home.duet`, `menu` →
`circuit`); an unknown id falls back to `alley`, as today.

#### 3.6.1 Two Table themes, taking turns

About 62 of the 84 circuit matches are non-finals. Free Duel, the Weekend Cup's Saturday and the Capsule sit on one
band colour for as long as the player stays. One tune would carry most of the game's duel time, so there are two:
**Table A** (`table`) and **Table B** (`table.b`). Both have the seven band colours and share the band's instruments,
so they sound like one game.

- **Rule:** the profile's count of duels played picks the theme: even counts play A, odd counts play B. This is
  deterministic, needs no new save field (`Profile.DuelsPlayed` already exists) and never plays the same theme
  twice in a row. Replays use the recorded theme (5.8).
- Gus's Lessons always play Table A (the first one the player hears).

**Scope rule for future modes:** a new mode gets its place's music, the Table in its band colour and a sting for its
boss. It gets a new theme only with the owner's yes.

### 3.7 Menus for the post-game worlds

These menus play a quiet cut of the world's own theme, so a menu and its duels share one sound (risk in section 10).

| Screen | Today | After | Class | Starts / ends | Priority |
|---|---|---|---|---|---|
| Library tab, Locals bracket | `menu` | `library.tab`: harpsichord, string quartet, clarinet; morning light; no drums | Mix | Bar-XF 2; Resume | should |
| Champion's Ladder plaque | `menu` | `library.tab` | Mix | Carry | should |
| Back Alley tab, bracket screens | `menu` + rain bed | `alley.tab`: the full alley band at a distance. Rain only at the Black Market (brief 5.9) | Mix | Bar-XF 2; Resume | must |
| Moth's van | `menu` + rain bed | `alley.van`: the alley muffled "inside the van"; `van_chime` once per visit | Mix | XF 1 | should |
| Kit's bus tab, Mabel's stand, Pilot's Log | `menu` | `road.tab`: acoustic guitar strum, harmonica, light banjo or ukulele, bus rattle | Mix | Bar-XF 2; Resume | should |
| Back room (Time Capsule tab) | `menu` | `home.tape`: Home on a worn tape, `tape_cut` starts it | Mix | Bar-XF 2; Resume | should |
| Weekend Cup screen, pairings | `menu` | the current `home` part plus the `crowd` bed on Saturdays | Stems | Layer | should |

### 3.8 What stays silent on purpose

- 1 s after the defeat ending, before the Quiet stinger: the loss lands.
- The final blow's hit-stop (section 5.5).
- The Every Era clear: "For a moment, nobody in the back room says anything." Silence, then the Name, then Lamplight.
- Settings sliders: no music preview (as built).

---

## 4. Exclusive music and sound

This section is reconciled with [the brief](AUDIO-THEMES-BRIEF-2026-12-25.md). It uses the brief's motifs, roster
numbers and tiers. What each piece should feel like is in the brief's section 5; this section adds the class, the
engine check, the stage and the slice.

**Tier and slice are two different things.**

- **Tier** (must, should, later) is the brief's **creative rank**: how much a piece matters to the story.
- **Slice** (Core, Story, World; section 9) is the **build order**: how often a player hears it. Core is what plays
  for most of every session, Story is what plays once or twice a playthrough, World is the post-game.

So a must can be built late. The Gauntlet, Ilse's four colours and the line-cued cues are must for the story but are
heard about once a playthrough, so they are in the Story slice. A should can be built early. The Workbench is under
the deck editor and the Album for long stretches, so it is in Core.

**Kinds:** **Full theme** (own tune, sections, sting, endings, all seven layers where it is a duel theme).
**Variation** (a theme's tune re-arranged: tempo, instruments or section order; own sting). **Colour** (the same
notes, other instruments: an arrangement, cheaper than a variation). **Cue** (a one-off or stinger). **Motif** (a short
figure quoted inside other music). **Signature sound** (an effect that belongs to one person or place).

### 4.1 Motifs (the brief's seven, adopted)

| # | Motif | Stands for | Used in (engine-relevant notes) | How often heard |
|---|---|---|---|---|
| M1 | The Bell | arriving, the shop door | the `shop_bell` and `bell_alley` sounds are this motif's two pitches; `ilse.entrance`; `cue.finale`'s last sound; First Light | each shop visit, each new day, alley rounds: often, so the sound is short and quiet |
| M2 | Home | Gus, the shop | `home.*`; inside `alley` (minor, swung); `home.tape`; `home.table`; Orvel's opening bar; Lamplight | it is the shop's tune, so it is heard most of all: other pieces only hint at it |
| M3 | The Climb | getting better | opens `circuit` and every band theme, a step higher per band, always one short; the top step only in the Gauntlet victory and `cue.champion`; going down in the `rebuilt` stings | the map plays between most duels: at risk of overuse |
| M4 | The Rival | Vera | `vera`, `vera.rematch`, 2 s scene pickups | Vera's scenes and duels: about 15 times a playthrough |
| M5 | The Name | your name going up | results Win and Clear, Ceremony, `pin` and `chalk` land on it; the champion cue | after every win: short, and only the landing |
| M6 | The White Coat | Ilse | `ilse.*`; under the Every Era round scenes; three notes in `cue.champion`; it resolves only in the `gift-ilse` scene | rare: under 10 times a playthrough |
| M7 | The Held Card | loss and keeping | Lamplight (Held), the van, `road.postcard`, `road.kit`; the missing note is filled at `held-card-home` and `kit-own-deck` | rare: post-game scenes and the van |

**Rule against overuse:** a motif plays in a theme's `intro` and first A section, and never on a loop pass after that.
`circuit` plays the Climb when it starts from the top (launch, or after Resume's 3 minutes run out), not on each
return to the map. `home` keeps its own tune; other loops only hint at it. A check counts each motif's bars in each loop
and warns if one appears after the first pass (8.7).

My first draft's "Corkboard" and "Road" motifs are dropped: the Name and the Held Card cover them. The motifs need no
engine feature: they are written into the scores or files. Two need a scene to pick a version: Lamplight (Home or
Held) and the Held Card with or without its note. Both are `mood:` values (4.6).

### 4.2 Working direction (decided at gate 1, not now)

**"Warm wood, neon edge."** The town is acoustic and small: upright piano, nylon guitar, upright bass, brushes,
clarinet, accordion in the alley, harmonica on the road. The duel board is electric: polysynth pads, pulsing synth
bass, bright brass, punchy drums, and the band colours as the climb goes on. The brief's musical story (it "starts
small and close, grows with every band ..., peaks once in a hall full of people, then shrinks back to a shop at
night") is the arc; the motifs tie both sides together.

**Risk:** this puts the acoustic half exactly where today's synth is weakest (section 10). It is the working
direction for the pilot's request sheets only. Gate 1 confirms it or changes it after the owner has heard both
halves (11.2).

- The neon red and blue portrait frames (JAK-163) get a sound twin: **your cues (blue) are brighter, theirs (red)
  darker** (section 6, "side").
- The glass-shatter final blow (JAK-23) is the one moment the board's glass breaks: the loudest effect in the game.
- Band colours, oldest to newest (brief 5.2, 5.5): Beginner acoustic guitar, glockenspiel, handclaps; Novice
  harpsichord, pizzicato, bassoon; Intermediate airy synth arpeggios; Advanced brass in thirds, timpani; Expert staccato
  strings, a groove that stops dead; Master choir, low brass, big synth bass; Gauntlet all of them.

### 4.3 The roster, reconciled

Numbers are the brief's (section 3). **Class** is what the player needs (3). **Stage** and **Slice** are section 9's.

**Must: 16 rows** (the brief's 14, plus the finale and the story six it counts inside other rows)

| # | What | Gets | Class | Stage | Slice | Notes |
|---|---|---|---|---|---|---|
| 1 | Home: Gus's shop | Full theme; `home.morning`, `.afternoon`, `.evening`, `.late`, `.overtime`; `home.close`; scene mix; `counter` and `friday` layers | Stems (3 layers) | C1 | Core | Most-heard music outside the map |
| 2 | The Table: everyday duel | **Two** full themes, `table` (A) and `table.b` (B), taking turns (3.6.1); seven band colours each; `table.final` (Weekend Sunday, should) | Stems | C2 | Core | The brief has one theme (4.7) |
| 3 | The Bell | Signature sounds `shop_bell`, `bell_alley`; motif M1 | effects | S9a | Core | One bell, rung four ways |
| 4 | The Circuit: title and map | Full theme; seven `circuit.<band>` tints | Mix | C1 | Core | Map time-of-day mixes later (4.7) |
| 5 | Results | Stinger set (brief 5.16), Win in five world colours; the Table's endings | Cue | C3 | Core | Plays after every duel |
| 6 | Vera | Full theme; `vera.rematch` (the waiting version); pickups in shop, alley and road colours | Stems; pickups Cue | T1 (JAK-36) | Story | Follows her into every mode |
| 7 | Tier 0 Gauntlet | Full theme, a layer more each round, sting, endings | Stems + round layers | T2 | Story | Needs round layers (S6b) |
| 8 | Kelda Amin | `gauntlet.kelda`, "The Last Page"; her victory ending plays the Climb's top step | Stems | T2 | Story | The brief's variation adopted |
| 9 | The champion scene | `cue.champion`, 60-90 s, five sections in the scene's order; its tail closes each Champion's Circuit lap | Cue (line-cued) | T2 | Story | Fallback: one fixed cue in the same shape |
| 10 | The Back Alley | Full theme with a tune (Home in minor, swung); `alley.tab`; `alley.dumpster`, `.basement`, `.market` colours; `alley.encore` | Stems; tab Mix | T3 | Story | Shares Home's key family (4.6) |
| 11 | Duchess Ilse | Full theme; four `ilse.<deck>` colours (synchron, zombie, gadget, modern); `ilse.entrance` | Stems; entrance Cue (line-cued) | T1 (JAK-36) | Story | Follows her into every mode |
| 12 | Lamplight | Short mood theme, Home and Held versions | Mix | T4 | Story | |
| 13 | Packs and rare pulls | Stinger ladder: tear, flip, one step per rarity (Ultra, Secret, Ultimate, Ghost, Collector's, Quarter Century, Starlight); `box_guarantee` (the Capsule's replay stays without fanfare: 6.2) | effects | S9a | Core | The opponent's-card sting note is later (4.6) |
| 14 | Slab reveals | `slab_snap`, `grade_rise` by grade, `gem_mint`, `slab_crack` | effects | S9a | Core | |
| — | The finale | `cue.finale` (brief 5.14), five sections | Cue (line-cued) | T3 | Story | Part of rows 1, 3, 10 in the brief |
| 32 | The story six signature sounds | `shop_bell`, `bell_alley`, `pin`, `chalk`, `sign_flip`, `back_door` | effects | S9a | Core | |

**Should: 20 rows** (the brief's 17, row 32's should half, Alley Brawl and the sting touches)

| # | What | Gets | Class | Stage | Slice | Notes |
|---|---|---|---|---|---|---|
| 15 | Band themes | Six re-scored (`beginner` to `master`), each opening on the Climb | Stems | W1 | World | Today's synth themes play until then |
| 16 | Crowns | `beginner.crown` (Hollis), `novice.crown` (Chef Praline), `intermediate.crown` (White Rabbit Maliss), `advanced.crown` (Abomination Rex), `expert.crown` (Lisette Morrow, a waltz), `master.crown` (Sir Lucan Graye) | Stems | W1 | World | The brief's crowns adopted |
| 17 | The Format Library | Full theme; `library.tab`; duel mix in era colours | Stems; tab Mix | W2 | World | Hollis's world |
| 18 | Every Era final | `library.era`, a procession; six round colours | Stems | W2 | World | The brief's variation adopted |
| 19 | The Borrowed Road | Full theme; `road.tab`, `road.postcard`, duel mix; ten town signatures | Stems; tab Mix | W3 | World | |
| 20 | Kit | `road.kit` (the Road in minor, carrying Held); a Rank 10 layer | Stems | W3 | World | Follows Kit |
| 21 | Orvel's Table | Short full theme (tango, Home's first bar); `cue.house-down` | Stems; Cue | W5 | World | |
| 22 | Nyx's Table | Short full theme (hush); closing cue | Stems; Cue | W5 | World | |
| 23 | Midnight Open final | `alley.midnight`, "Two in the Morning" | Stems | W5 | World | |
| 24 | Nocturne | Short full theme (re-scored) | Stems | W5 | World | |
| 25 | The Weekend Cup | `crowd` bed (Saturday), `table.final` (Sunday), first title as Ceremony | Stems layer; Mix | W4 | World | The Weekend Cup bug itself is fixed in S1 (Core) |
| 26 | Capsule and Gus at the table | `home.tape`, `home.table` | Mix; Stems | W4 | World | Gus follows into his two circuit seats |
| 27 | Champion's Circuit | `rebuilt` layer over each band theme; new stings; the champion cue's tail per lap | Stems layer | W1 | World | |
| 28 | Ines | `home.duet`: a counter-melody over Home's chords | Stems | W2 | World | Replaces today's `ines` theme |
| 29 | The Workbench | Full theme: Home's chords, no tune; deck editor, Album, Trader, Recipe Book, Scorebook, Locker, Grading Desk | Mix | C3 | **Core** | Moved up: long focused sessions; `circuit` there is wrong |
| 30 | Ceremony, Threshold, Hush | Three short mood cues | Mix | W4 | World | |
| 31 | Moth's van | `alley.van`, `van_chime` | Mix; effect | W5 | World | |
| 32 | The other signature sounds | brief section 6's should rows (section 6 here) | effects | S9c | World | |
| — | Alley Brawl | `alley.brawl` | Stems | W5 | World | In the brief's sharing table, not its roster |
| — | Shared bosses' sting touches | one small sound in each shared boss's sting (4.5) | Cue layer | W1 | World | |

**Later: 5 rows**

| # | What | Gets | Class | Notes |
|---|---|---|---|---|
| 33 | The Grading Desk | `loupe` | Mix | the Workbench until then |
| 34 | Ada Quill and the Ladder | `gauntlet.ada` ("This Week"); a step-per-rung arrangement | Stems | rungs play the Library duel mix until then |
| 35 | Tag Cups | `tagcup` redo with the partner's colour; key per cup without repeats (fix the audit's +3 twice) | Stems | today's synth `tagcup` until then |
| 36 | Day-of-week flavours | ambience beds | Mix | |
| 37 | Rhea and Seraph | their own themes | Stems | today's synth themes until then (4.7) |

### 4.4 Counts

| | Count | Ids |
|---|---|---|
| Full themes in the redo (must + should) | **20**: the brief's 19 plus Table B | must 8: `home`, `table`, `table.b`, `circuit`, `vera`, `gauntlet`, `alley`, `ilse`; should 12: six band themes, `library`, `road`, `orvel`, `nyx`, `nocturne`, `workbench` |
| of which reworked (an id that exists today) | 11 | six bands, `gauntlet`, `alley`, `orvel`, `nyx`, `nocturne` |
| of which new | 9 | `home`, `table`, `table.b`, `circuit`, `vera`, `ilse`, `library`, `road`, `workbench` (`vera` and `ilse` replace transposed copies) |
| By slice | Core 5, Story 4, World 11 | Core: `home`, `table`, `table.b`, `circuit`, `workbench`; Story: `vera`, `ilse`, `gauntlet`, `alley`; World: six bands, `library`, `road`, `orvel`, `nyx`, `nocturne` |
| Kept as is (Synth) | 4 | `tagcup`, `rhea`, `seraph` until later; `no-limits` until reachable |
| Cut | 3 | `menu`, `duel` (replaced), `ines` (becomes `home.duet`) |
| Variations | 16 | the brief's 15 (six crowns, `library.era`, `road.kit`, `alley.midnight`, `table.final`, `home.tape`, `home.table`, `rebuilt`, `home.duet`, `alley.van`) and `gauntlet.kelda` |
| Colours and mixes | about 47 | `home` ×5 parts, `table` and `table.b` ×7 each, `circuit` ×7, `alley` ×5 (tab, three tables, encore) + `alley.brawl`, `ilse` ×4, `vera.rematch`, `library.tab` and era colours, `road.tab`, `road.postcard`, Lamplight ×2 |
| Cues | about 30 | `first_light`, `last_call`, `home.close`, results stingers (about 12), `cue.champion`, `cue.finale`, `ilse.entrance`, `cue.house-down`, Nyx's closing, Ceremony, Threshold, Hush, Vera pickups ×3 |
| Later | 5 roster rows | |


### 4.5 Who keeps sharing, and why

Adopted from the brief's section 4: sharing is right "when the place matters more than the person". The shared theme
says where you are; a sting touch says who sits across.

- **Circuit finals that aren't band-ending** (Ryo, Tink, Nerio, Ione, Ash Hollow, Coach Gouki, Ignatia Blaze, King
  Barrund, Dottie Larkin, Kenta Mizorogi, Linden, Zia Sparks, Rafael Lezcano, Corin Vasse) share their band theme in
  keys as today. Each gets one touch in the sting (brief 4: Ryo's pen click, Tink's ratchet, Ione's glitch, Gouki's
  ring bell, Ignatia's timpani roll, Dottie's camera shutter, Linden's baton taps, Corin's toolbox latch) or in the
  theme's first bar (Nerio's reed bar, Ash's empty bed, Barrund's slower tempo, Kenta's faster one, Zia's doubled hits,
  Rafael's walking bass). Sting touches are cheap (a Cue layer); first-bar changes need a per-boss intro section in the
  band score (cheap in Synth and Stems).
- **Gauntlet matches 1 to 3** (Count Aurum, Rafael, Coralie Fenn) share `gauntlet`, a layer more each round; stings
  carry a coin ring, a case-file snap, a water drip.
- **Tag Cup pairs** share `tagcup` (the pair's sting uses the louder member's colour). Rhea keeps her own theme (4.7).
- **The 12 Library cup bosses and the Ryzeal twins' table** share the Library duel mix in their year's colour.
- **Ten Road house champions** share the Road duel mix plus their town signature; Lisette, Linden and Orvel bring their
  circuit stings with them.
- **Alley regulars** share `alley.<table>`; **headliners** `alley.encore` with the show sounds.
- **Everyone in everyday seats** plays Table A or B in their band's colour.
- **Seraph:** the brief moves her to the Advanced theme with a choir lead; this spec keeps her current theme in Synth
  until her later one (4.7).

### 4.6 The brief's asks, checked against the engine

| Ask | Today | After which stage | Verdict |
|---|---|---|---|
| Instrument colours beyond the synth: accordion, harmonica, harpsichord, bandoneon, banjo, ukulele, cello, horn, choir, bowed glass | The synth has Square, Saw, SuperSaw, Triangle, Brass, Choir, Bell, Pluck, Pad, Bass (audit 1.1): only rough imitations of horn and choir; nothing like accordion, harmonica or banjo | S7 as gate 1 decides. Route 1 voices (FM, pluck, wavetable): harpsichord and a reed (accordion, harmonica) passable, choir weak. Route 5 bank: orchestral colours likely; **accordion, harmonica, banjo, ukulele and bandoneon probably not in a free orchestral bank** (not checked). Files from outside: anything, but Mix only | The riskiest colours are the alley's accordion and the road's harmonica. The pilot tests one bar of each (8.5) |
| The alley tune is Home in minor, swung, with a shared key family and tempo grid; Home and the alley play together in the finale | — | A composing rule, no engine feature. The finale is one authored cue (`cue.finale`) in which both tunes appear | Possible in every class. Layering two live themes at once would need both as Stems on one tempo: possible after S6a, not worth it |
| A `mood:` line in `story.txt` for about 50 scenes | — | S6b: the `story.txt` loader learns `mood:` and `cue:` **before** any data carries them (today `Story.cs:134-147` reads an unknown key as a speaker, so a `mood:` line would show as dialogue by "mood", in old builds and in mods); `--campaign-test` gains the checks (beside `StoryPlacesTest`); the tags themselves in T4 and W4 | Possible; about 0.5 agent-day |
| Cues that follow a scene's lines (champion, finale, Ilse's entrance, THE HOUSE IS DOWN) | Story lines only play `flip` | S6b: line-cued cues: a `cue:` marker on a story line moves the cue to its next section on the next bar (or at once). Works at any reading speed | Possible after S6b. Fallback if cut: one fixed cue in the scene's shape (the brief's own fallback) |
| Character themes follow Vera, Ilse, Gus and Kit, and nobody else | Any id with a theme follows into guests, Ladder, Road, Capsule; circuit non-finals never pick one | S2: a `follows:` list in `campaign/music-map.txt`, read by every chooser (`ForMatch` for non-finals, `ForGuest`, `ForTagCup`, `LadderMusic`, `RoadMusic`, `CapsuleMusic`) and by the versus screen's `BossSting` calls | Possible after S2; small |
| The Gauntlet adds a layer each round | Seven fixed layers | S6b: round layers in the manifest, switched on by match index | Possible after S6b |
| Ilse's rung 9: four decks in one sitting, without a break | A new duel starts a new theme | S6b: a sitting keeps its theme alive across duels; the colour changes at the next bar of the new duel | Possible after S6b |
| Lisette's crown as a waltz; Expert's groove stopping dead | One meter, no rests in grooves | S5: meter and rests in the score format | Possible after S5 |
| The Held motif's missing note filled when a card comes home | — | Composing; the scene picks the version with `mood:` | Possible after S6b |
| Rain only at the Black Market | The rain bed plays under every alley screen | S2 (the bed follows the music map) | Possible after S2 |
| An opponent's card in a pack plays their sting's first note | — | After every sting exists as a Cue (W1); needs the pack screen to know a card's owner | Later; small value |
| Results Win in the current world's colour | — | C3: five Cue variants, chosen by the place of 3.5 | Possible |
| The Bell kept unlike Gouki's ring bell, Lisette's clock chime and Praline's timer | — | A check: the `shop_bell` spectrum and pitch differ from those three (a number, then ears) | Possible once those three stings exist (W1); S9a checks the bell against today's `stamp`, `dp` and `prize_ping` |

### 4.7 Where this spec and the brief still differ

| Item | The brief | This spec | Why |
|---|---|---|---|
| Everyday duels | one Table theme in seven band colours (row 2) | **two** Table themes taking turns (3.6.1) | About 62 of 84 circuit matches are non-finals, and Free Duel, Saturday's rounds and the Capsule sit on one colour indefinitely. One tune would carry most duel time. About +2.5 agent-days. Part of the gate 5 roster approval (11.2) |
| Build order | tiers set the order | tiers rank; slices (by how often heard) set the order | The Gauntlet, Ilse and the line cues are heard about once a playthrough; the Workbench and results play every session |
| The map by part of the day | four time-of-day mixes of the Circuit (7 tints × 4 = 28 mixes) | band tint only now; time-of-day mixes later | Cost (about 4 agent-days); the map's light already shows the time; Home carries the day in the shop. Chosen by this spec (11.3) |
| The attract duel | the Table plays | `circuit` carries on | The title is a menu; switching songs when nobody is touching the game feels like a glitch. Chosen by this spec (11.3) |
| Settings | the Workbench | Carry whatever plays | Settings opens over any screen, including a paused duel |
| Rhea and Seraph | move to `tagcup` and the Advanced theme with a choir lead until later | keep today's themes in Synth until later | Zero cost, and they are original compositions; switch to the brief's plan if they sound out of place next to the new music. Chosen by this spec (11.3) |
| Identity | "warm wood, neon edge" as the identity | the same, as a working direction until gate 1 | The acoustic half is where the synth is weakest; the owner decides after hearing it (4.2) |
| The Card Trader | the Workbench (row 29) | **resolved: the Workbench** (my draft had `home` plus `counter`) | Trading is focused work |
| My draft's extras | — | dropped: `title`, `street`, `binder`, `results` loops, six story moods, three everyday themes, `hollis`, `kelda`, `kit`, `every-era`, `ladder`, `capsule`, `weekend`, `gus` as separate themes | The brief's roster covers them more cheaply |

---

## 5. Duel music behaviour

### 5.1 The score's parts

Every duel theme (Stems or Synth) has these sections, each a whole number of 4-bar phrases:

| Section | Length | Plays |
|---|---|---|
| `intro` | 4-8 bars, loops | versus screen and coin toss (bed only, low-passed); a sharing boss's first-bar touch lives here (4.5) |
| `A` | 16 bars | the duel's start |
| `B` | 16 bars | after A, alternating; together 2-3 minutes before an exact repeat |
| `bridge` | 8 bars | once every third A-B pass, so a 10-minute duel hears the loop fewer than four times |
| `tension` | 8-16 bars, loops | someone low (5.2), replacing A/B while it lasts |
| `finale` | 8 bars, loops | both players low |
| `win`, `lose` | 4-8 bars | endings, written per theme |
| `sting` | 2-4 s | versus screen (boss themes and variations) |

The seven layers stay: `bed`, `drums`, `lead`, `drive`, `dread`, `hope`, `lethal`, each written per section. Optional
extra layers: `round1`-`round3` (the Gauntlet), `rebuilt` (Champion's Circuit), `final` (bracket and cup finals),
`crowd` (Weekend Saturday).

### 5.2 What changes when, and how fast

| Change | Rule | Lands |
|---|---|---|
| A → B → bridge | the score's order | at the section end |
| Ace on board (lead layer) | boss themes: their ace, then it stays (as today). Everyday: anyone's ace, comes and goes | **next 4-bar phrase start**; if more than 2 bars away, next bar with a 1-beat pickup |
| Low LP (drive + dread or hope) | **25% of the starting LP** or less (today a fixed 2000; the same at 8000 LP, and it matches JAK-163's red stripes) | next bar; switches to `tension` at the next phrase |
| Lethal | as today (`LethalAttack`) | **at once**: `lethal` alone (heartbeat), others fade in 1/6 s. It must meet the attack arrow |
| Lethal stopped | | back to the previous section at the next bar |
| Both low | | `finale` at the next phrase |
| Gauntlet round, sitting duel | match index | the round layer from the first bar; a sitting keeps its theme across duels |
| Turn change | no music change | — |
| Reactive music off (setting) | bed, drums, lead steady; sections still advance | as today |

- **The heartbeat follows the theme's tempo** (one beat a bar at half tempo), so endings can start in time.
- **No change ever cuts a note mid-bar,** except lethal and the final blow.
- Reduced motion keeps the 2 s layer fades (as built).

### 5.3 The ace's tune

Boss themes: the `lead` layer is the boss's tune. Its first entry plays from the tune's opening bar, so the player hears
the start of the phrase. The Table: the lead layer is a counter-line to the hook, so an ace adds colour, not a new song
(review M2; brief 5.4: "never a tune that demands to be hummed").

### 5.4 Pause

As built: the theme carries on at 0.5. Added: a gentle low-pass (to about 2 kHz over 0.3 s) while paused. The track never
restarts on unpause.

### 5.5 Final blow, endings and results

Timing follows JAK-98 (hit-stop 0.25 s on the final blow; the final blow holds 1.0-1.8 s, scaled by damage and duel
length) and JAK-23 (glass shatter).

| Time | Music | Sound |
|---|---|---|
| Final attack declared | lethal layer (already on) | `attack` |
| Impact (hit-stop starts) | all layers cut to silence in 30 ms | `final_shatter`, the `damage_big` low layer |
| Hold (1.0-1.8 s) | silence | shatter tail, glass settling |
| Hold ends | `win` or `lose` ending at once (a new phrase: no bar wait), in the theme's key | — |
| Ending ends | the results stinger, then the place's music (3.5) | results sounds |

- **Every theme gets endings,** the Table too (3-4 s). In duels the endings replace the `win` and `lose` effects;
  `win`/`lose` stay for the coin toss and lessons.
- Victory endings land on the Name; the Climb's top step is kept for the Gauntlet victory and the champion cue. Defeat
  endings are kind (brief 5.16: "Home's last two notes on piano"); Vera's is "a stumble, then a laugh".
- Draw game: `draw_game` as today, then the Quiet stinger.
- Concede: the theme fades in 1 s, the `concede` sound, then the Quiet stinger.
- Until JAK-98 lands, the hold uses today's `FinalBlow` length (1.4 s).

### 5.6 Watched duels and the attract duel

- Watching two CPUs (Free Duel, bracket watch): the theme plays; the ace rule uses either side; endings play the
  victory ending (as today's watched `win`).
- The title's attract duel: **no duel music.** `circuit` carries on; effects at 0.5; no endings.

### 5.7 The Weekend Cup bug

`NewDuel` gets a `cupMatch` branch before the final fallback: Saturday rounds `table.<room band>` (Table A or B) with
the `crowd` layer. The room band is the room's own band for the six band rooms, the `gauntlet` colour for the Gauntlet
room, and the Library duel mix for the Library room (`table.master` until the World slice builds it); Sunday semi and final `table.final`, keyed by room (`{0,+3,-2,+5}` by room order, as other cups). Stage S1 does
it first with today's themes: the room's band theme for the semi and final, `duel` for Saturday. A check asserts the
theme for each kind of Weekend Cup duel.

### 5.8 Replays

- Replay files gain the duel's theme and key (version 7), as mats were added in version 5. Ids recorded before a
  stage cuts them (`duel`, `ines`) go through the id map of 3.6 on load.
- Old replays (versions up to 6) record no circuit, so no band colour can be worked out: they play the opponent's
  theme if the opponent is in the follow list, else Table A in its Beginner colour.
- Seeking or jumping to a Moment: Carry the theme; set the layers for the new board state on the next bar.

---

## 6. The sound effect list

**Groups:** E = Sound effects volume, I = Interface volume. **Tuned** = moves to the music's key. **Takes** = seeded
variations, rotating, never the same twice in a row. **Side** = a brighter take for your cards (seat 0, blue), darker for
theirs (seat 1, red), by a tilt filter (±2 dB above 2 kHz), never by pitch.

**Status:** **Keep** = same design; engine polish only (band-limited, room send, stereo). **Replace** = same name and
trigger, new sound. **New**. **Cut**. Effects stay synthesized in code (chosen by this spec, 11.3; the study and the counterpoints agree);
any outside-made foley follows the per-asset rules of 8.8.

### 6.1 Today's 52 effects

| Name | Status | After | Group, tuned, takes, side |
|---|---|---|---|
| `draw` | Replace | a card sliding off the deck: paper swish on felt | E, 3 takes, side |
| `shuffle` | Replace | a real riffle and bridge | E, 3 takes |
| `move` | Keep | | E |
| `place` | Replace | a card laid on a mat: soft tap, less thud | E, 3 takes, side |
| `flip` | Keep | (story lines move to `line`) | E/I |
| `summon` | Replace | sweep and chord, the chord in the music's key | E, tuned, side |
| `special` | Replace | brighter sweep and shimmer, in key | E, tuned, side |
| `summon_big` | Replace | boom, sweep, chord, small-speaker layer | E, tuned, side |
| `activate` | Keep | chain steps as built | E, tuned, side |
| `negate_effect` | Replace | a dampened glass tap falling | E |
| `negate` | Replace | a harder dampened buzz with a cut-off | E |
| `attack` | Replace | whoosh panned from attacker to target | E, side |
| `impact` | Replace | three sizes by damage (under 1000, under 2000, 2000+), small-speaker layer | E, 2 takes each |
| `destroy` | Replace | a small glass crack and scatter (a little brother of the final shatter) | E, 3 takes |
| `damage` | Keep | (the slab crack moves to `slab_crack`) | E |
| `damage_big` | Replace | louder than `damage` at 150 Hz high-pass (fixes row 8) | E |
| `recover` | Keep | | E, tuned |
| `cost` | Keep | | E |
| `lp_tick` | Replace | band-limited blip (fixes the alias warning) | E |
| `turn` | **Cut** | replaced by `turn_mine` and `turn_theirs` | — |
| `win` | Keep | coin won, lesson passed; a duel's end when its theme has no written ending | E, tuned |
| `lose` | Keep | a lesson failed and the coin toss lost (both play `turn` today: `DuelController.cs:2752`, `CampaignScenes.cs:716`; moved in S8a); a duel's end when its theme has no written ending | E, tuned |
| `click` | Replace | band-limited (fixes the alias warning) | I |
| `hover` | Keep | | I |
| `error` | Keep | also plays where `"deny"` was called | I |
| `pack_tear` | Replace | foil crinkle and tear | E, 3 takes |
| `rare` | Replace | the ladder's first step (Super Rare) | E, tuned |
| `burst` | Replace | set completes, results crown, structure deck; shorter (1.4 s); fades if repeated within 5 s (rarities move to the ladder) | E, tuned |
| `dp` | Replace | soft two-coin chime, band-limited (fixes the alias warning) | E, tuned |
| `level_up` | Replace | a short rising arpeggio (brief 5.16) | E, tuned |
| `prize_secret`, `prize_ghost`, `prize_starlight`, `prize_ping`, `prize_glint` | Keep (5) | `prize_secret`, `_ghost`, `_starlight` become ladder steps; Starlight gains the Bell's ring | E, tuned |
| `token` | Keep | | E |
| `coin_spin`, `coin_land` | Keep (2) | | E |
| `phase` | Keep | | E, tuned |
| `set` | Keep | | E, side |
| `banish` | Keep | | E |
| `chain_resolve` | Keep | | E, tuned |
| `draw_game` | Keep | | E, tuned |
| `pageturn`, `_2`, `_3`, `pageturn_fast`, `_fast_2`, `stamp` | Keep (6) | `stamp` is also Hollis's Library stamp | I in Album, E elsewhere |
| `show_sting`, `show_roar`, `show_groan` | Replace (3) | moved into the engine so the harness renders and checks them; re-voiced | E |

**Today's 52: keep 29, replace 22, cut 1** (counted from the table's rows).

### 6.2 New effects

**In duels (18)**

| Name | One line | Trigger | Group, tuned |
|---|---|---|---|
| `position` | card turning on the mat: rotate swish and a light tap | a monster changes battle position (needs the core's position message parsed into a `DuelEvent`: today it isn't) | E, side |
| `detach` | soft pop and a falling glint | an Xyz material detached (`BoardFx.cs:415`) | E, tuned |
| `reveal` | card lifted, a glint as it turns | a deck-top or hand reveal in the tray (`BoardFx.cs:278`) | E |
| `counter_up`, `counter_down` | small tick-click, a step up or down | counters placed or removed | E, tuned |
| `stat_up`, `stat_down` | short rising or falling glide | ATK or DEF changes on a face-up monster (once per card per 0.3 s) | E, tuned, side |
| `target` | a soft lock-on ping at the target's column | a card targeted | E, side |
| `equip` | a small clamp click | an Equip attached | E |
| `token_leave` | a fizz | a token leaves the field | E |
| `control` | a whoosh across the centre | control of a card changes | E |
| `attack_stopped` | a deflecting clang, short | an attack negated or stopped | E |
| `turn_mine` | two notes up | your turn starts | E, tuned |
| `turn_theirs` | two notes down, softer | their turn | E, tuned |
| `prompt` | a soft ping | a response window after the CPU acted (not on your own Main Phase) | I |
| `cpu_think` | a quiet clock tick, one per beat, at 0.25 | the CPU has been thinking 1.0 s or longer; stops when it acts | E, in tempo |
| `final_shatter` | glass panel shattering, a low hit, a long glass tail (1.5 s) | the final blow's impact (JAK-23, JAK-98) | E, small-speaker layer |
| `concede` | a card set face-down, slow | you concede | E |

**Interface and story (4):** `line` (a soft paper tick, a story line appears; I), `speaker` (a cloth swish, the speaker
changes; I), `screen` (a soft air swish, 80 ms, a top-level screen or tab opens, at most one per 0.5 s; I), `save`
(two tidy notes, a deck saved; I, tuned).

**The shop and the day (11)**

| Name | One line | Trigger | Group, tier |
|---|---|---|---|
| `shop_bell` | the door's small brass bell: the Bell's two pitches, a long decay | welcome; a new day; Ilse's entrance (slowed, night reverb); First Light (tiny); the finale | E, must |
| `sign_flip` | a hanging card sign swinging on its string | day turn, Close up | E, must |
| `pin` | a pushpin into cork, landing on the Name | corkboard scenes; Clear results; a map node chosen; Capsule 5-0 | E, must |
| `back_door` | a creak and a shoulder-thump; after `held-card-home` it swings silently | entering the alley | E, must |
| `daypart` | a soft three-note chime, a different top note per part | the part of the day changes on screen | E, tuned, must |
| `unlock` | a short sparkle | something new appears on the map | E, tuned, must |
| `feat` | a stamp and a small ding | an accomplishment earned on the spot | E, tuned, must |
| `overtime` | a cup set on a saucer and a clock's single tick | Overtime bought | E, should |
| `coffee_cup` | a cup slid across the counter | first loss; Overtime | E, should |
| `till_bell` | a cash register's bell | Last call's deal | E, should |
| `till_count` | coins and the till drawer | Late; alley-upstairs | E, should |

**Packs and slabs (9, must):** `rarity_ultra`, `rarity_ultimate`, `rarity_collectors`, `rarity_qc` (the missing ladder
steps; E, tuned), `box_guarantee` (the box's best card; E, tuned), `slab_snap` (the case closing; E), `slab_crack` (a
dry snap, not a loss sound; E), `grade_rise` (a short figure rising to the grade; E, tuned), `gem_mint` (one pure long
chime over the Name's landing chord; E, tuned).

**The Capsule (3):** `tape_cut` (a box knife through tape, a box picked), `box_lid` (the lid shut, seat end),
`capsule_pack` (one neutral paper sound per card turned, at most; no rarity steps). The replay is silent on purpose:
`CampaignScreen.CapsulePacks.cs:9-14` says it shows no value or "pull-rate fanfare", because the pile is the capsule's,
not the binder's. That rule stays; this is not a silent gap. All three should.

**The alley (10):** `chalk` (chalk on Baz's board, landing on the Name: nicknames, brackets, clears, the finale; must),
`bell_alley` (the same bell rung hard by hand, twice, outdoors; turn 40 rings it three times fast; a bracket knock-out
once, soft; must), `hatch` (the van's hatch on its broom handle), `van_chime` (an original two notes, slightly out of
tune, once per visit), `toploader_clip` (a card on or off Moth's rail), `ledger_pen`, `ledger_close` (Orvel), `lantern`
(Nyx's knob), `rain_tarp` (a bed, the Black Market only), `dryer` (a bed, the Basement only). Should, except the two
musts.

**Halls (2):** `crowd_erupt`, `crowd_hush` (a small hall's crowd, built from the show's roar; the champion scene, THE
HOUSE IS DOWN, cup finals). Should.

**Library and ladder (3):** `binder_thump` (one per Every Era round), `ada_clip` (the ladder top), `rung` (two notes,
higher each rung). Should.

**The Road (16):** `bus_stop` (air brake and a bell ding), `bus_door` (fold and hiss), `bus_indicator` (ticks),
`sign_crank` (the destination sign, sticking), `bus_horn` (a strike), `run_over` (the engine cutting out, the third
strike), and ten town signatures under the first bar of each champion duel: `town_wirecross` (wire hum),
`town_spindleford` (mill wheel), `town_glassmere` (glass chime), `town_tollgate` (ferry horn), `town_cinder` (ember
crackle), `town_fermata` (waterfall), `town_orrery` (dome motor), `town_saltmarsh` (foghorn), `town_moonwell` (night
crickets), `town_gallery` (brush strokes). Should.

**Tally of new: 76** (each named sound once; the shared bosses' sting touches of 4.5 are parts of stings, not effects).

### 6.3 The `"deny"` bug

`BoardView.Tray.cs:1031` plays `"deny"`, which doesn't exist; the log records "unknown" (`Sounds.cs:300`). Fix: play
`error` there. Guards, both in S1:

- **At run time (the real guard):** any "unknown" entry in the sound log fails `-soundcheck` and every check that reads
  the sound log. This catches names built at run time, which a source scan can't: `ResultSound()`
  (`DuelController.cs`), `TurnNames`/`FastNames` (`AlbumScreen.Book.cs`), `count.FinalChime` and `cue.Name`
  (`CampaignScenes.cs`), the local `Cue(...)` (`CampaignScenes.cs:1789`), `v.Preview` (`SettingsSound.cs`),
  `PackSounds.RevealSounds` (`ShopScreen.cs`) and the private `Sound` in `DeckEditor.Feedback.cs`.
- **In source (a quick extra):** a harness scan of literal names passed to `Sounds.Play`, `PlayLater`, `PlayExact`,
  `BoardFx.Sound` and the wrappers above.

### 6.4 Which sounds follow the music's key

Tuned: `activate`, `chain_resolve`, `summon`, `special`, `summon_big`, `recover`, `win`, `lose`, `level_up`, `rare`,
`burst`, `dp`, `phase`, `draw_game`, the prizes, the rarity ladder, `box_guarantee`, `grade_rise`, `gem_mint`, `detach`,
`counter_up/down`, `stat_up/down`, `turn_mine`, `turn_theirs`, `save`, `unlock`, `daypart`, `feat`, `rung`. Not
tuned: every noise, thud, foley and signature sound (the bells keep their own fixed pitches: M1).

- They follow a **declared** key only: a Stems or Synth theme's, or a Mix's key the owner confirmed by ear. Over any
  other Mix they play untuned, at their own root (a chroma estimate never sets a key; the counterpoints agree).
- Outside duels "the music's key" is the playing track's (`home`, `circuit`).
- Tuned sounds are rendered as notes in the key where the route allows, not pitch-shifted (today `KeyRatio` shifts the
  whole clip, changing its length and timbre).

---

## 7. The mix

### 7.1 Loudness targets

Measured by the existing meter (`Loudness.cs`, BS.1770). True peak under -1 dBTP everywhere (the limiter stays). Files
from outside the game are gain-set to these targets by the manifest's `gain`.

| Family | Target | Today |
|---|---|---|
| Duel music, bed + drums + lead | -23 LUFS integrated (±1) | -23.1 to -20.0 |
| Map, shop and menu music | -25 LUFS (±1): behind reading | -21.2 (menu) |
| Story moods | -26 LUFS (±1.5) | — |
| Endings, stings, results stingers | -19 LUFS (±1), short-term max | — |
| `cue.champion`, `cue.finale` peaks | -16 LUFS short-term max | — |
| Interface (`click`, `hover`, `line`, `screen`) | momentary max -30 to -26 LUFS | — |
| Card handling (`draw`, `place`, `move`, `set`, `position`) | -26 to -22 | — |
| Summons, activations | -21 to -17 | — |
| Hits (`impact`, `damage`, `damage_big`) | -20 to -14, rising with size | — |
| `final_shatter` | the loudest effect: -12 short-term | — |

Effects sit about 6 dB over the duel music, not today's 12 (review finding 13).

### 7.2 Ducking

| Cause | Music to | Over | Recover |
|---|---|---|---|
| `final_shatter` | silence (the music has stopped already) | — | the ending starts it |
| `negate`, `negate_effect`, `damage_big` | 0.5 | 0.6 s | 1.3/s |
| Stings, results stingers | 0.35 | the sting's length | 1.3/s |
| `burst`, `level_up`, the rarity ladder from Ultimate up, `gem_mint` | 0.6 | 1 s | 1.3/s |
| Prize chimes | 0.7 | 0.5 s | 1.3/s |
| Story lines, `speaker` | none | | |
| Pause | 0.5 and low-pass | while paused | 0.3 s |

### 7.3 Stereo

- Music: stereo; bass, kick and lead centred; pads and room wide. Every stem and mix must stay mono-safe (correlation
  over 0, no loudness drop over 1.5 LU when summed to mono).
- Effects: panned by the card's **board column**, ±0.3 at the outer zones; global moments (turn, phase, LP, endings,
  final shatter, UI) centred. Your side and theirs differ by the side tilt, not by pan: the board is top and bottom,
  which stereo can't show.
- **Mono setting** (new Settings row, off by default): sums everything to mono, for one-ear listening and mono speakers.

### 7.4 Room

One shared small-room reverb send (decay about 0.8 s) for chimes, summons, endings and stings; dry for UI. The alley
uses a brick-alley send (about 1.6 s, early slap) for `bell_alley`, `chalk` and the show sounds; the Library a wooden
room (1.2 s); Ilse's entrance bell a night reverb (about 3 s).

### 7.5 Small speakers and the Steam Deck

- With a 150 Hz high-pass, each hit family must still rise in loudness by size (today's row 8 warning becomes a failure).
  Every hit gets a 150-400 Hz harmonic layer.
- With a 400 Hz high-pass (phone and Deck speakers), the tune must still read: the lead keeps 70% of its energy above
  400 Hz.
- Steam Deck: music streams or renders on a worker; never on the main thread. Measured in the spike (8.6); untested
  until then.

### 7.6 Voices and repetition

- 24 effect voices (today 16). Per-name caps: `draw` 3, `lp_tick` 1, `stat_up/down` 2, `destroy` 4, `impact` 2,
  `cpu_think` 1, `screen` 1. Steal order: lowest priority first, then the oldest. Priorities: 0 (never stolen) prize
  chimes, the ladder, endings, stings, `final_shatter`; 1 UI; 2 summons and hits; 3 card handling and ticks.
- Repeats: the 50 ms guard and the 0.6 s fade stay. Seeded takes rotate. `burst` fades 3 dB for each repeat within 5 s.
- CPU budget for effects plus music: under 1.5 ms a frame (the spike measures it).

### 7.7 Accessibility: a visual twin for every important sound

| Sound | Visual twin |
|---|---|
| `lethal` heartbeat | the attack arrow and the LP plate's red state (exist) |
| `turn_mine`, `turn_theirs` | the active-duelist badge and glint (JAK-163) |
| `prompt` | the prompt panel (exists) |
| `cpu_think` | a small "thinking" dots marker on their plate after 1.0 s (new: the one visual this redo adds) |
| `negate`, `attack_stopped` | the negate mark and arrow break (exist) |
| `position`, `detach`, `reveal`, `counter_*`, `stat_*`, `target`, `equip`, `control` | the card's animation and the duel log line (exist) |
| `final_shatter` | the glass shatter (JAK-23) |
| `daypart`, `sign_flip`, `shop_bell` | the map's light and the CLOSED sign (exist) |
| Rarity ladder, slab grades | the spotlight, the rarity name, the grade number (exist) |
| Music layers (ace, low LP) | the ace cut-in, the LP plate's amber and red (exist) |

Rule: nothing that changes a decision is sound-only. A check lists each new cue and the visual it pairs with.

---

## 8. How it's made

### 8.1 The approach: Route 5A (decided, owner, 2026-12-25)

From [the study](AUDIO-ROUTES-STUDY-2026-12-25.md) and [the counterpoints](AUDIO-ROUTES-COUNTERPOINTS-GPT-2026-12-25.md),
decided by the owner:

1. **Listen first** (S3): an A/B/C listening session from WAV files outside Unity, before any sampler.
2. **A source-agnostic player** (P): one manifest per theme, classes Synth, Mix (full mix) and Stems, a whole-manifest
   check and a fallback to the Synth theme. The existing reactive system is kept.
3. **Measure** (the spike inside P): one Mix theme and one Stems theme in the real Unity build.
4. **Then decide how to author** (gates, 8.6). The custom sampler and instrument bank are **deferred behind the pilot**:
   a conditional stage (S7) with no date.

Effects stay synthesized in code. No FMOD or other middleware: `Sounds.cs` already starts layers on one DSP time (the
counterpoints agree).

**Where this spec differs from the counterpoints, and why:**

- **Duels default to Stems or Synth; a full-mix duel track is a gate 1 question, not a ban.** The owner said to keep
  the reactive system, so reactive is the default. A duel is where it earns its keep (the ace's tune, low LP, endings
  in key, tuned chain steps). But if the owner hears a full-mix duel track and prefers it with fewer reactions, that is
  the owner's call. Gate 1 asks it after both have been heard (8.5, 11.2). **Recommendation:** keep reactive duels,
  because the duel is where players spend most of their time and the reactions are the game telling them what is
  happening.
- **The listening sheet asks only listening questions.** "Owner time per track" and "could a shippable source reach
  this?" are kept as an agent's notes beside the sheet, not as rows the owner scores (8.5).
- Agreed and adopted: the order; not every theme needs seven stems (section 3's classes); sizes as a measured range;
  per-asset licensing; a chroma estimate never sets a key; the five gates.

### 8.2 The player: one manifest per theme

A theme is a folder with a manifest. **Where the files live** (Unity copies `StreamingAssets` as it is and never
imports it, and `ProjectSetup.cs`'s `CopyData` has no audio step today):

- **Shipped themes:** Unity-imported assets in a generated folder, `unity/Assets/Generated/Music/<theme>/` (Vorbis,
  Load Type Streaming), written by a build step from the renders or approved files and **git-ignored** (P adds the
  `.gitignore` line). The manifests ship beside them as text assets.
- **Mods:** `mods/music/<theme>/` holds WAV or Ogg files plus a manifest, **decoded at run time**
  (`UnityWebRequestMultimedia.GetAudioClip` from a file URL), never imported.
- The spike measures both paths (8.6).

| Field | Purpose |
|---|---|
| `id`, `version` | the theme id of section 3; mod compatibility |
| `class` | `synth` (a score for today's renderer), `mix`, `cue` or `stems` |
| `files`, `rate` | the audio files and their sample rate |
| `loop` | start and end in samples; checked after import, not only in the source file |
| `tempo`, `meter`, `key` | required for `stems`; for `mix` only when a Bar-XF or a tuned sound needs them, and a `mix` key only once the owner has confirmed it by ear |
| `layers` | for `stems`: only the layers supplied; a missing layer is off, never faked from another source |
| `cues` | section starts (`intro`, `A`, `B`, ..., `win`, `lose`, `sting`) and, for a line-cued cue, its sections in order |
| `gain` | the level that meets 7.1 |
| `provenance` | a link to its record (8.8); a theme without an approved record never ships |
| `fallback` | the theme to play instead: by default the same id as `synth` |

- **The whole manifest is checked before a theme is replaced:** every file present and decodable, the declared length,
  stems equal in length, loop inside the file. One failure: the fallback plays, the log says why. A bad or missing file
  never gives a silent duel or a mix of two sources.
- **Synth** is today's reactive score played as now. Nothing regresses while other classes arrive.
- `campaign/music-map.txt` (stage S2) names theme ids per screen and mode, the `follows:` list and the place for
  results; the manifest says how each id plays.

### 8.3 Scores (for Synth, and for Stems rendered by the game)

- One text file per theme: `campaign/music/<theme>.txt` (content, CC BY-SA 4.0, moddable). Header: tempo, key, mode,
  meter, swing. `section:` blocks (`intro`, `A`, `B`, `bridge`, `tension`, `finale`, `win`, `lose`, `sting`), each with
  chords per bar and, per layer, an instrument and a pattern or melody in today's note syntax (`"E5:1 G5:1 C6:2"`), rests
  allowed. `variation:` and `colour:` blocks override parts; a colour swaps instruments only.
- A converter writes today's 19 `Theme` records into this format once, unchanged (S5). **This relicenses the owner's
  own work:** the 19 compositions are AGPL code in `Sfx.Themes.cs` today and would become CC BY-SA 4.0 content in
  `campaign/music/`. It is an owner question asked at S5 (11.2). *Recommended:* yes, CC BY-SA 4.0, like the rest of the
  campaign's content, so modders can rework the scores. If no: the scores stay in code under AGPL and S5 builds the
  reader only for new themes.
- Rewriting the 19 themes or merging the 35 boss keys is content work for the C, T and W stages, not part of the player or
  the pilot (the counterpoints agree).

### 8.4 Rendering, after gate 1

| Outcome of gate 1 | How Stems are made | Mix rows |
|---|---|---|
| Polished synth wins (Route 1) | the harness renders scores to stems at build time (`--render-music`), or the game renders on a worker | rendered the same way, flattened |
| Sampled instruments win (Route 5) | as Route 1, with the sampler and a CC0 bank (S7) | as Route 1 |
| Outside-made audio wins a Mix row | — | an approved file through the same manifest, after its rights check (gate 3) and, for generated audio, the owner's decision after the pilot (11.0, decision 8) |

Rendered stems are build output (not committed), imported by Unity as Vorbis, Streaming.

### 8.5 The pilot: an A/B/C listening session (S3)

The pilot has to tell **the tune** apart from **the sound**. Today's scores can't do that: the `duel` theme has no tune
and `menu` is 23 s, so a B made from them loses on composition, not on sound. So the pilot gets **one new short score,
written from the brief**, and the same brief goes to C.

**The pieces** (few, short: the counterpoints' "two or three short candidates"):

| Piece | A: today (baseline) | B1: new score, polished synth | C: made outside the game, same brief |
|---|---|---|---|
| Home, Morning (60-90 s loop) | `menu` | written from brief 5.1, rendered with S3's polished voices | one generated track |
| The Table's hook (60-90 s, with its layers) | `duel` | written from brief 5.4, rendered with layers | one generated track (stems only if truly made as stems) |
| **The sequence** (about 3 minutes: menu → versus → duel with an ace, low LP and lethal → final blow → ending → results → map) | today's | B1 throughout | C's menu and results with B1's duel (a mixed set); C throughout if C has a duel track |

- **B2** (sample-assisted) is skipped in the first pilot (11.1). Effects polish is heard in S4's own pass, not here.
- **Colours:** one bar each of accordion, harmonica and harpsichord in B1, as an appendix, not scored.
- **Level-matched** to the same integrated loudness (louder must not win by being louder).
- **Blind:** every file carries a random code (`p-4817.wav`). The key (code → A, B1 or C) is in a separate file, which
  the owner opens only after both sessions.
- **Two sessions on different days,** about 20-30 minutes each, the pieces in a different order each time.
- Judge after at least one full loop, not on the first 15 seconds.

**The sheet: three questions per piece**, for a non-musician:

1. Which of these do you prefer? (rank the codes)
2. Could you stand an hour of it? (yes / maybe / no)
3. Does it sound like one game with the rest? (yes / no; asked of the sequence too)

An agent keeps notes beside the sheet, not scored by the owner: owner time per approved C track (generating,
choosing, fixing), and whether a shippable source could reach the winner.

**"Clearly wins"** means: preferred in **both** sessions, and "yes" to the hour question in both.

**What happens next, for each outcome:**

| Outcome | Next step |
|---|---|
| Nothing beats A | Stop and talk. The brief, the score or the voices are wrong; rewrite the request sheets and the score, then run one more round. No S7 |
| B1 clearly wins | Route 1: S7 shrinks to finishing B1's voices (the S3 work is kept). All music is scored and rendered |
| C clearly wins | **The owner decides here whether generated music ships** (11.0, decision 8), with the rights note (8.8) in hand. **Yes:** the non-duel pieces C won become Mix themes made with the generator, each with a provenance record, and only then enter the repository and the build; a duel piece goes to the full-mix question two rows down. **No, or the rights note finds no license the project can use:** there is no composer and no budget, so the honest fallback is **B1, with C kept privately as the reference to aim at**. Request sheets and scores are revised toward what C does well; a re-listen after C1 checks the gap |
| C wins the menus, B1 the duels | The two-styles risk (section 10). Re-listen to the mixed sequence: if "one game" is "yes" in both sessions, menus may be Mix and duels B1; if not, B1 everywhere |
| The owner prefers a full-mix duel track | The gate 1 question of 8.1: fewer reactions for that sound? Recommendation: keep reactive duels; let the full mix set the target for B1's production |
| No clear winner (split across sessions) | Choose B1 (cheapest, shippable, reactive) and re-listen after C1 |

- **Moving the files between computers** (Decided, owner, 2026-12-25: the NAS is the hub). The audition folder has
  the same layout on every computer, beside the repository and never inside it: `pilot/` (the coded WAVs and the key),
  `masters/` (lossless originals, each with its source and date) and `mods/music/` (the compressed copies the game
  loads once P is built). The folder on the NAS is the shared copy. S3 writes two small scripts, `tools/audio-sync.sh`
  (Mac, rsync) and `tools/audio-sync.ps1` (Windows, robocopy), each with `pull` (NAS to this computer) and `push`
  (this computer to the NAS). Neither deletes on the other side, so a master can't be lost by a sync. The NAS address
  and the folder paths come from a local, git-ignored settings file: no network address is written in the repository.
  A `SHA256SUMS` file in the folder says which version each computer has. After P, the game is started with `-mods`
  pointing at the folder, so a track is swapped by replacing a file; P adds a dev-only key that reloads the music
  without restarting. The Steam Deck can read the same share; not tried.
  **The same hub and scripts also move art drafts** (owner, 2026-12-25): a sibling folder, `art-drafts/`, is the shared
  copy of each computer's draft inbox (`build/*-inbox`). The scripts take the folder as an argument (`audio` or `art`).
  Approved art is still copied into the repository's `art/` at full resolution, as now. No card pictures, there or
  anywhere.
- **Who makes C:** ChatGPT's Sound tool, run by the owner in their own session (offered by the counterpoints: up to
  180 s of instrumental WAV per generation; **to be shown**, no agent here has seen it). An agent writes the request
  sheets from the brief's mood briefs: moods, instruments, tempo feel and length, never a named song, game, show or
  composer.
- **Who checks C by numbers:** an agent, from the files only: integrated loudness and level match, true peak, loop seam
  (end-to-start jump), length against the intended bars, tempo and key **estimates** (onset autocorrelation, chroma),
  mono compatibility. Estimates are reported as estimates; none becomes a manifest key.
- **Who listens:** the owner, on speakers and on headphones.
- **Where C lives:** a private audition folder **outside the repository folder** (for example `../audio-audition/`
  beside it), so no build script, `git add` or packing step can sweep it in. Never under `build/`, `art/`, `unity/` or
  `campaign/`. The pilot's B files, the codes and the sheet go in `build/audio-pilot/` (not committed); the key file
  goes beside C, outside the repository.

### 8.6 Sizes, the spike and the gates

**Sizes are a range until measured.** The counterpoints' arithmetic corrects the study: one stereo stream at 128 kbps is
about 0.96 MB a minute, so a 2-minute theme with six stereo stems is about 11.5 MB, and today's 35 theme-and-key pairs
come to about 400-470 MB; 96 kbps saves 25%, not half. This spec has about 30 Stems duel themes, variations and colours
of 2-3 minutes, plus boss keys.

| Driver | Low end | High end |
|---|---|---|
| Layers | `drive`, `dread`, `hope` as 8-bar loops; `lethal` synthesized in code (a heartbeat and a drone) | all seven full length |
| Channels | stereo `bed` and `lead`, mono for the rest | all stereo |
| Bitrate | 96 kbps | 128 kbps |
| Keys | one key per theme; boss keys only where the owner hears the difference | every boss key rendered |
| Colours | `table` and band colours share drums and bass stems; only the lead and bed change | each colour a full stem set |
| Total, music | about 250-350 MB | about 900 MB-1.1 GB |

Mix rows add about 60 MB. Rendering Synth on a worker at runtime adds no size and costs memory instead (the study).

**Size is a hard cap, set by the owner at gate 4.** `build/unity` is 634 MB today. The low end adds about 40%; the
high end about 170%. **Recommendation:** a cap of **300 MB of shipped music** (about +47%). If B1 wins gate 1, prefer
rendering from scores at run time or on first launch, which ships almost nothing; the spike measures whether the Mac
and the Deck can afford it.

**The spike** (inside P): one file-backed Mix theme and one Stems test theme in the real Unity 6 build, the Synth
fallback kept. Both are **in-house renders** (B1 from the pilot), never a generated pilot file (11.0, decision 5). It
runs both storage paths of 8.2: the imported, streamed asset and a mod file decoded at run time. Measured on the Mac, and on a Steam Deck if one is available (else reported as untested):

| Measure | Pass |
|---|---|
| Audio CPU (music + effects) | under 1.5 ms a frame |
| Memory with two Stems themes resident | under 80 MB |
| First play after the versus screen | under 0.5 s; all stems start on the same sample |
| Loop seam and stem alignment after import and Vorbis decode | no drift after 30 loops |
| Underruns with seven streams | 0 in a 10-minute duel |
| Transitions | pause, resume, low LP, lethal, ace, endings, results |
| Bad mod files | a missing stem, a wrong length, a corrupt file: each falls back with a log line |

**Gates** (from the counterpoints):

| Gate | When | Passes if |
|---|---|---|
| 1. Listening | after S3's two sessions | the owner picks per area (menus and duels separately) by 8.5's outcome table. Also answers: the identity (4.2), reactive or full-mix duels (8.1). Decides what S7 becomes |
| 2. Reactive fit | after S3 and P | the chosen duel sound keeps section 5's behaviour; else duels stay Synth or B1 |
| 3. Rights | before any outside file is committed or shipped | its provenance record is approved (8.8) |
| 4. Performance | after the spike | every spike row passes on the Mac; the Deck measured or said to be untested; the owner sets the size cap |
| 5. Scale | before the Core music stages (C1) | the owner approves the roster in one sitting (11.2); costs re-estimated. Before Story and World: a slice gate each (9.4) |

### 8.7 Checked by numbers, and what needs the owner's ears

**The number checks are hygiene only.** They catch broken seams, clipping and wrong tracks. They cannot tell a good
tune from a dull or grating one; only the owner can.

| By numbers (in checks, muted) | By the owner's ears only |
|---|---|
| Loudness per family and per section (7.1); true peak; limiter | Is the tune good; does it tire after 30 minutes (the Table after an hour) |
| Loop and section seams: no sample jump, equal stem lengths, after import | Does a melody echo a known tune or an official game's or show's music |
| Section changes within 5 ms of a bar line (`-musiccheck`) | Do the instruments blend; do the accordion and harmonica embarrass |
| Each screen's track id equals `music-map.txt` (`-musiccheck`) | Does each place sound like itself |
| Resume: `timeSamples` > 0 after a return within 3 min | Do menu, duel and results sound like one game |
| The manifest check and fallback for each bad-file case | Are the motifs heard where the brief wants them (the Climb's missing step, Home inside the alley) |
| Every played name exists (6.3) | Are new sounds clear but not chatty |
| Aliasing under -50 dB; small-speaker rules (7.5) | Does the final shatter land |
| Mono compatibility (7.3) | Speakers vs headphones balance |
| Takes differ (hash) and match (within 1 LU) | Do tuned effects sit in the key |
| Declared key against a chroma estimate: a warning, never a key | |
| No two themes share their first 8 notes' interval pattern (self-echo only) | |
| The `shop_bell` differs from Gouki's, Lisette's and Praline's bells (spectrum, pitch) | |
| Determinism: two renders hash the same | |
| Weekend Cup, replay, attract, follow-list and Table A/B music choices | |

**Cheap warnings for dull or grating music** (scores and renders; warnings, not failures; the owner hears anything
flagged):

| Warning | Measure | Warns when |
|---|---|---|
| Repetition | share of bars in a loop that repeat an earlier bar exactly (all layers) | over 50% for a loop of 2 minutes or more |
| Note density | lead notes per bar, per family | outside the family's range: menus and the Workbench 0-4, the Table 2-8, boss themes 2-12 |
| Range | lead range in semitones | over 19 (strain) or under 5 (drone) for a tune-led theme |
| Harshness | energy at 2-5 kHz against a reference render (A's `menu`, level-matched) | more than 3 dB above the reference |
| Motif overuse | bars containing a motif after the first loop pass (4.1) | any |

**The dislike key** (dev builds only, built in S2): while the owner just plays, one key (F9) logs the playing track,
section, bar, time of day and screen to `dislikes.txt` in the log folder, with a toast "Noted". Fatigue then shows up in
normal play, not only in listening passes. The next stage's agent reads the file first.

**Accepted risk:** the owner is the only check for echoes of existing tunes. The self-echo check compares our themes
with each other only. No tool here compares against the world's music.

### 8.8 Licensing, per asset

- **Our own work:** `LICENSING.md`'s row "Music and sound effects: written as code, no audio files ship" (AGPL) is
  **rewritten**, not added to, once rendered music ships. The new rows, if the owner says yes at S5:
  - "Music scores (`campaign/music/`) and the music map: CC BY-SA 4.0, original, written for Duel Circuit."
  - "Rendered music: made by the game's code (AGPL-3.0-or-later) from CC BY-SA 4.0 scores; the renders are CC BY-SA 4.0."
  - "Sound effects: written as code (`src/Ygo.Engine/Audio/`), AGPL-3.0-or-later with the code." Effects have no
    score, so their renders are not called CC BY-SA.
- **Every outside file gets a provenance record** before it may enter the repository or a build:
  `docs/dev/audio-provenance/<theme>.md` with the source (person, tool or library), date made, the terms or plan in
  force that day, attribution required, human edits made, SHA-256 of the master, the license decision, and who decided
  (the owner). The manifest's `provenance` field points to it.
- **Generated audio** (approved for the private pilot only, owner 2026-12-25): whether it ships is decided after the
  pilot (11.0, decision 8). Until that decision it is never committed and never in `art/`, the repository or any build;
  it lives in the audition folder outside the repository (8.5).
  - **A rights note is written before the pilot** (part of S3), so a win isn't blocked on it:
    `docs/dev/audio-provenance/generated-audio-rights.md`. It records the tool and plan used, the terms in force that
    day, what they grant and what they don't (no promise that an output is unique), and the license choices for a
    public CC BY-SA project: claim CC BY-SA, dedicate the file with CC0, or ship it under a separate notice that
    claims no rights. It ends with a recommendation. It is a reading of the terms, not legal advice; the owner decides.
  - **The known risks it must answer:** a generated track may have no copyright to license at all (the study, citing
    the US Copyright Office, January 2025), and a plan's commercial-use promise doesn't grant the right to
    redistribute it in a public repository for others to change and sell (the counterpoints, 3F).
- **Any other outside file** (a person's or a library's): the same record and gate 3, and a `THIRD_PARTY_NOTICES.md`
  row if it isn't ours under CC BY-SA 4.0.
- If S7 builds the sampler: a `THIRD_PARTY_NOTICES.md` row for the bank (name, URL, pinned commit, license read from
  its license file, what was trimmed, "used at build time; rendered stems ship") and its credit on the About screen.
- `docs/MODDING.md`: the `mods/music/` slot; a modder's file must be theirs to share.
- Not legal advice.

### 8.9 Sketches, rejection and rewrites

Every stage so far assumed the owner approves each blind-composed theme on first listen. That won't happen.

- **Every theme with a tune starts as 2-3 sketches** of about 16 bars each, rendered in the chosen route, labelled with
  codes. The owner picks one (or none). Only the chosen sketch is written out in full with its sections, layers,
  colours and endings.
- **One rewrite is budgeted per stage:** the C, T and W stage costs in section 9 include 30-40% for it.
- **After a second rejection** of the same theme: keep the stand-in (today's synth theme, or the place's music), file a
  JAK ticket with the owner's notes and the dislike log, and move on. The stage closes without it.
- Themes without a tune (the Workbench, beds, colours of an approved theme) skip sketches: one draft, one rewrite.

---

## 9. Stages

Each stage is one agent pipeline (CLAUDE.md "Delegating to agents"): build, independent review, one fix round,
evidence. **Agent-days are planning guesses** that include review and evidence. **Every stage ends with an owner
listening pass** (5-45 minutes, from exported files or the game). Every theme with a tune follows 8.9: 2-3 sketches
first, one rewrite budgeted, a second rejection keeps the stand-in and files a ticket.

**Three slices, built in order of how often players hear them** (section 4 explains tier versus slice). A gate sits
between slices: the next slice is funded only after the last one lands, with a re-estimate from what it really cost.

**Deepest unknowns:** P (a new player over Unity's streaming, plus run-time decoding for mods: 6-9 days), S6 (bar-quantized
sections inside the existing reactive code, and later line cues), and S8b (new core messages and a board-state diff).
Their ranges are wide on purpose.

**Effects come in batches, most-heard first,** each with its own listening pass: S4 (today's 52), S8a and S8b (duel
moments), S9a (packs, slabs, the story six), S9b (interface and the day), S9c (the post-game worlds). About 98 effects
are designed unheard (76 new, 22 replaced); a batch that fails its pass is fixed before the next starts.

**The audio baseline** (`src/Ygo.Harness/fixtures/audio-baseline.txt`, read by `--audio-check`) is rewritten only by the
stages that change what it measures: S2 (the longer `menu`: rows 4 and 7; the follow list changes `BossMusic.All`, so
row 5's expected 38 moves), S4 (effects), each music stage that replaces a theme, and S8a/S8b/S9 for new effects. S5
must leave it unchanged. Each rewrite goes in the stage's report as a diff with one line per changed row saying why,
and the code reviewer approves it.

**Check names.** `--texts-check` reads only `campaign/texts.txt`. `story.txt` is checked by `--campaign-test`
(`StoryPlacesTest`). Nothing checks a music map yet: S2 adds `--music-map-test`.

### 9.1 Core slice (fixes the audit's gaps 1-6; funded first)

**Engine and pipeline**

| # | Stage | Goal | Files and areas | The player hears after | Checks | Agent-days |
|---|---|---|---|---|---|---|
| S0 | **The listening pass that never happened** | Unblock JAK-36: the owner hears audio pass 1 | fresh `--export-sounds` into `build/audio-listen/`; a one-page guide from pass 1's "Listening pass" | nothing new | **done when the owner's notes exist** (a file beside the export, or in JAK-36); the export runs | 0.25 (cheaper model) |
| S1 | Small bugs and the sound-name guard | `"deny"` plays `error`; the run-time "unknown" guard and the source scan (6.3); the Weekend Cup reaches a theme (interim: the room's band theme for semi and final, `duel` Saturday; the Library room `master`, the Gauntlet room `gauntlet`); the attract duel keeps the title music; replays store theme and key (version 7) with the id map | `BoardView.Tray.cs`, `DuelController.cs` (`NewDuel`, `UpdateMusic`), `DuelController.Weekend.cs`, `DuelController.SoundCheck.cs`, `Replays/Replay.cs`, a harness scan | the summon form's refusal; Weekend Cup finals with a theme | `-soundcheck` fails on any "unknown"; the scan; `-musiccheck` rows for Weekend semi/final in all 8 rooms and attract; `--weekend-test`; replay round-trip, old replays still load | 1.25 |
| S2 | The menu loop, the music map, the alley tab, the dislike key | Tracks Resume; `campaign/music-map.txt` with today's themes as stand-ins, its loader and the id map; the `follows:` list; the rain bed only where the map says; **`Sounds.Music` learns to play a theme outside a duel** (today it takes only `menu`, `duel` or silence, `Sounds.cs:447-474`, and a theme's layers follow the duel state, `LayerTargets`), so the Back Alley tab plays `alley` (bed and drums, no duel layers); `menu` lengthened to 32 bars with an A/B; the dev-only dislike key (8.7) | `Sounds.cs`, `Sfx.cs` (`Music`), `Sfx.Tuning.cs` (`MenuKey`, unchanged if the key stays A minor), `DuelController.cs` `UpdateMusic`, `src/Ygo.Engine/Campaign/BossMusic.cs` and every chooser of 4.6, the new map and loader in `src/Ygo.Engine/Audio/`, the audio baseline, a dev-panel key | the menu doesn't restart after every duel; the alley tab plays the alley; Ines takes the Table in her Capsule seat and Rhea and Seraph keep theirs on the Ladder | new `--music-map-test` (keys, theme ids, follow list: Ines's Capsule seat, Vera's Capsule seat, Rhea, Seraph and Ilse's Ladder rungs, a modded guest whose id matches a theme); `--audio-check` against the rewritten baseline; `-musiccheck`: Resume `timeSamples` > 0, track per screen equals the map, the alley tab; the dislike key writes its line | 3 |
| S2b | Music by time and place | The music map's keys read live state: Home's part of the day from `Daytime`; `friday` from the calendar and the alley being open; Overtime and Close up; the Weekend Cup's Saturday `crowd` layer; the Capsule's box year to a band | `src/Ygo.Engine/Audio/` (a resolver from campaign state to a track id and layers; reads `Daytime.cs`, `GameCalendar.cs`, `WeekendCup.cs`, `Capsule*.cs` without changing them), `DuelController.cs` `UpdateMusic`, `CampaignScreen*.cs` (part-of-day changes on screen) | (with stand-ins) the right track for each part of the day, Friday and Overtime | `--music-map-test` resolver cases for each part, Friday, Overtime, Close up, Saturday, each box year; `--daytime-test`, `--calendar-test`, `--weekend-test`, `--capsule-test` unchanged | 2 |
| S3 | **The pilot** (8.5). **Gate 1** | The owner hears before anything big is built | harness only (`build/audio-pilot/`): **one new short score** from the brief (Home Morning, the Table's hook); **polished voices for B1, which are kept: they are S7's Route 1 work begun early, counted once**; C request sheets; **the rights note on generated audio, written before the owner generates anything (8.8)**; codes and key file; number checks on C files read from the audition folder | WAV files, the sequence, the sheet; two sessions | renders; level match within 0.5 LU; seams; codes hide the source; C's estimates reported | 4.5 |
| S4 | Effects batch 1: polish (route-independent) | PolyBLEP, seeded takes, room sends, stereo pan by column, side tilt, small-speaker layers, Mono setting, 24 voices with caps; show sounds into the engine; row-8 warnings become failures and pass | `Sfx*.cs`, `Sounds.cs`, `BoardFx.cs`, `SettingsSound.cs`, `ShowSounds.cs`, `AudioCheck.cs`, the audio baseline | cleaner, wider effects; hits on laptop speakers | `--audio-check` row 8 passes; mono test; voice-cap step in `-soundcheck` | 4 |
| P | **The source-agnostic player and the spike** (8.2, 8.6). **Gates 2 and 4** | Manifests; classes Synth, Mix, Cue, Stems; the whole-manifest check; fallback; provenance field; the generated, git-ignored music asset folder and its build step; run-time decoding for `mods/music/`; a dev-only key that reloads the music mods without a restart (8.5); then the spike | `Sounds.cs` (manifest player beside today's), a manifest reader in `src/Ygo.Engine/Audio/`, `ProjectSetup.cs` (a music step beside `CopyData`, import settings), `.gitignore` | nothing different (stand-ins), but files can play | the spike table; each bad-file case falls back; **Synth themes unchanged: a render hash of each, as in S5** | 6-9 (unknown) |
| S5 | Score format | Text scores: sections, meter, rests, variations, colours; the converter for 19 themes, after the owner's relicensing answer (8.3) | `src/Ygo.Engine/Audio/` (score reader), `campaign/music/`, harness | today's music, unchanged | converted themes render sample-identical to today's (hash); the audio baseline unchanged; the 8.7 warnings run on scores | 3.5 |
| S6a | Sections on the beat | Sections on bar lines, the ace on a phrase, relative low LP, pause low-pass, endings after the hold, the Table A/B rule | `Sounds.cs`, `DuelController.cs`, `BoardFx.cs` | changes on the beat; the tune from its start | `-musiccheck`: bar timing within 5 ms; lethal at once; ending after the hold; A/B alternates | 3-4 (unknown) |
| S8a | Effects batch 2a: duel moments from existing events | the sounds of 9.1.1 marked "existing", `cpu_think` and its marker and setting (off until heard); `lose` moves to lessons and the coin toss | `BoardFx.cs`, `BoardView*.cs`, `DuelController.cs` (the lesson's result at 2752), `CampaignScenes.cs` (the coin toss at 716), `PromptPresenter`'s caller, `Sfx.cs` | turns, detaching, deck-top reveals, tokens leaving, control changes, prompts and the CPU thinking have a sound | `-soundcheck` per cue; `-boardcheck`; each cue's visual twin listed | 2 |
| S8b | Effects batch 2b: duel moments that need new parsing | the sounds of 9.1.1 marked "new message" or "board diff" | `src/Ygo.Engine/Constants.cs` (new `Msg` codes), `src/Ygo.Engine/Presentation/DuelEvents.cs` (new event kinds; `AttackDisabled` split from `DamageStepEnd`), `BoardFx.cs`, `BoardView*.cs`, `Sfx.cs`. **Traps:** `Campaign/DuelTally.cs` and `DuelStats.cs` read these event kinds and feed the Scorebook and the save; `AI/DuelContext.cs` has its own enum also named `DuelEventKind`, read by `SmartDuelist.cs`: **don't touch it**, it changes how the CPU plays | position changes, counters, targeting, equips, hand reveals, stopped attacks and ATK/DEF changes have a sound | `--board-words-test`; **`--career-test`**; `--campaign-test`; `-boardcheck`; `-soundcheck` per cue; `--matrix` on fixed seeds shows the CPU unchanged | 3-5 (unknown) |
| S9a | Effects batch 3: packs, slabs, the story six | the rarity ladder, `box_guarantee`, the slab sounds, `shop_bell`, `bell_alley`, `pin`, `chalk`, `sign_flip`, `back_door` | `PackSounds.cs`, `GradingDeskScreen.cs`, `CampaignScreen*.cs`, `StoryScreen.cs`, `ShopScreen.cs`, `Sfx.cs` | the rituals of opening and grading; the town's signature sounds | `-soundcheck` steps; `-shopcheck`; the ladder rises in pitch and loudness step by step; the bell differs from today's `stamp`, `dp` and `prize_ping` (the check against the three ring bells waits for W1) | 1.5 |
| S10 | Final blow and results | `final_shatter`, the silence, endings, then the results stinger (written in C3) and the place's music; waits for JAK-98 (1.4 s hold until then) and for C3 | `BoardFx.cs`, `DuelController.cs`, `CampaignScenes.cs` | the last hit lands, then the ending | `-fxshots` final blow with the sound log; `-musiccheck` results per tier and place | 2 |
| D | Docs | PLAYING.md, DEVELOPING.md audio section, MODDING.md slot, the rewritten LICENSING row | docs | | `--texts-check` only if `texts.txt` changes; otherwise review | 0.5 (cheaper model) |
| S7 | **Conditional, no date:** what gate 1 asks for | B1 wins: finish B1's voices (begun in S3), 1-2. Route 5 wins: the sampler and bank (after its license file is read and the owner's yes), up to 8. Outside files win the Mix rows: wiring, 1 | `src/Ygo.Engine/Audio/` (sampler or voices), harness `--render-music` | the chosen sound | stem seams, lengths, alignment after import; key check as a warning | 0-8 |

#### 9.1.1 Where each duel sound's trigger comes from

| Sound | Trigger source | Stage |
|---|---|---|
| `detach` | existing: `Move` out of an overlay (`BoardFx.cs:415`) | S8a |
| `reveal` (deck top) | existing: `Reveal` from `ConfirmDecktop` | S8a |
| `reveal` (hand) | **new message:** `ConfirmCards` is in `Constants.cs` but `DuelEvents.cs` doesn't parse it | S8b |
| `token_leave` | existing: `Move` of a token off the field | S8a |
| `control` | existing: `Move` with a controller change | S8a |
| `turn_mine`, `turn_theirs` | existing: `NewTurn` | S8a |
| `prompt` | the prompt presenter (a response window after the CPU acted) | S8a |
| `cpu_think` | a timer in the duel controller while the CPU seat is thinking | S8a |
| `concede` | the concede button | S8a |
| `final_shatter` | existing: the last `Damage` before `Win` | S10 |
| `position` | **new message:** `PosChange` is in `Constants.cs` but not parsed | S8b |
| `counter_up`, `counter_down` | **new messages:** add and remove counter (no `Msg` code today) | S8b |
| `target` | **new messages:** become-target and card-target (no `Msg` code today) | S8b |
| `equip` | **new message:** equip (no `Msg` code today) | S8b |
| `attack_stopped` | **new event kind:** `AttackDisabled` today maps to `AttackOver` together with `DamageStepEnd` (`DuelEvents.cs:132-134`) | S8b |
| `stat_up`, `stat_down` | **board diff:** no core message carries an ATK/DEF change; the board compares each face-up monster's stats after each event | S8b |

**Gate 5** (the roster, one sitting, 11.2) comes after gates 1 and 4 and before C1.

**Music.** Base is the first-time cost from the brief's rate (a full theme 1-2 agent-days, a variation about a third,
a colour about a quarter); "with rework" adds 30-40% for the sketches and one rewrite (8.9). Files: each music stage
writes its scores in `campaign/music/` (or files in the generated asset folder of 8.2) and the rows of
`campaign/music-map.txt` it fills, and rewrites its audio-baseline rows.

| # | Stage | Content | The player hears after | Checks | Base | With rework |
|---|---|---|---|---|---|---|
| C1 | Home and the Circuit | `home` (5 parts, `close`, `counter`, `friday`), `circuit` (7 tints), `first_light`, `last_call` | the town and the map have a voice | 8.7; loops ≥ 2 min; tints share a bar grid; `--music-map-test` | 6 | 8 |
| C2 | The two Tables | Table A and B, seven colours each, the lesson mix; `duel` retired (the id map sends it to `table`) | most duels change | as C1; the ace layer adds ≥ 1.5 dB; A/B alternation | 5.5 | 7.5 |
| C3 | The Workbench, results and endings | `workbench` (also the Trader); the results stingers in five world colours; the Tables' endings | the deck editor and Album get quiet music; every duel ends in key | as C1; the Workbench's repetition and density warnings | 4 | 5.5 |

**Core total:** engine about 36.5-42.5, music about 21 with rework: **about 57-64 agent-days**, plus S7's 0-8 if gate 1
asks for it. This is above the reviewer's "about 40": the difference is P's and S8b's ranges, the time-of-day wiring
(S2b), a second Table theme and the rework allowance.

**Owner listening in Core: about 7 hours** over several weeks: S0 15 min; the pilot's two sessions about 1 hour; four
effect batches 15 min each; S10 15 min; C1's sketches 30 min plus a full in-game day of normal play to hear Home's four
parts (about 1.5 hours); C2's sketches 30 min plus one long session of everyday duels with both Tables (about 1.25 hours);
C3 about 1 hour including a real deck-building session; gate sittings 15 min. Much of it is normal play with the
dislike key.

### 9.2 Story slice (the brief's must tier that is heard about once a playthrough)

| # | Stage | Content | Files | Agent-days (with rework) |
|---|---|---|---|---|
| S6b | Story machinery | the `story.txt` loader learns `mood:` and `cue:` **first** (4.6); then line-cued cues, round layers, sittings across duels | `src/Ygo.Engine/Campaign/Story.cs`, `StoryScreen.cs`, `Sounds.cs`, `DuelController.cs` (Gauntlet, Ladder sittings), `CampaignTest.cs` (mood and cue checks) | 2.5-3.5 |
| S9b | Effects batch 4: interface and the day | `line`, `speaker`, `screen`, `save`, `daypart`, `unlock`, `feat` | `StoryScreen.cs`, `CampaignScreen*.cs`, `DeckEditor*.cs`, `Sfx.cs` | 1.5 |
| T1 | **JAK-36:** Vera and Ilse | `vera`, `vera.rematch`, pickups; `ilse`, four colours, `ilse.entrance`; the transposed copies retired | `campaign/music/`, `music-map.txt`, `story.txt` (`cue:` lines), the audio baseline | 5.5 |
| T2 | The climax | `gauntlet` (round layers), `gauntlet.kelda`, `cue.champion` and its lap tail | `campaign/music/`, `music-map.txt`, `story.txt` (`cue:` lines in `champion`), the audio baseline | 4.75 |
| T3 | The Back Alley | `alley`, `alley.tab`, three table colours, `alley.encore`, `cue.finale` | `campaign/music/`, `music-map.txt`, `story.txt`, the audio baseline (`alley-events.txt` `music:` values unchanged) | 4.75 |
| T4 | Lamplight and the must moods | Lamplight (two versions), `mood:` tags for the must scenes | `campaign/music/`, `story.txt` (`mood:` lines) | 2 |

**Story total: about 21-22 agent-days. Owner listening: about 2-3 hours.**

### 9.3 World slice (the brief's should tier)

Base from the brief's rate; with rework adds 30-40%.

| # | Stage | Content | Files | Base | With rework |
|---|---|---|---|---|---|
| W1 | The climb | six band themes (6-12), six crowns (2-4), 14 sting touches including Ryo's page-flip (1-1.5), the `rebuilt` layer and Champion's Circuit stings (1); the bell's check against the three ring bells | `campaign/music/`, `music-map.txt`, `Sfx.cs` (sting touches), the audio baseline | 10-18.5 | 13-26 |
| W2 | The Library | `library`, `library.tab`, era colours, `library.era`, `home.duet` (Ines), the Locals' bracket arrangement | `campaign/music/`, `music-map.txt`, the audio baseline | 3.5-6.5 | 4.5-9 |
| W3 | The Road | `road`, `road.tab`, `road.postcard`, `road.kit` (Rank 10 layer) | `campaign/music/`, `music-map.txt`, the audio baseline | 2-3.5 | 2.5-5 |
| W4 | Home's other rooms | `home.tape`, `home.table`, `table.final`, the `crowd` bed, Ceremony, Threshold, Hush, the remaining `mood:` tags | `campaign/music/`, `music-map.txt`, `story.txt`, the audio baseline | 3-5 | 4-7 |
| W5 | The alley's tables | `orvel`, `cue.house-down`, `nyx` and its closing, `nocturne`, `alley.midnight`, `alley.brawl`, `alley.van`, the headliners' clap per combo step | `campaign/music/`, `music-map.txt`, `ShowSounds.cs` successor in `Sfx.cs`, the audio baseline | 4-7 | 5.5-10 |
| S9c | Effects batch 5: the worlds | the shop's should sounds, the Capsule (with the neutral `capsule_pack`), the alley's should sounds, halls, Library, the Road's 16 | `CampaignScreen*.cs`, `CampaignScreen.CapsulePacks.cs`, `DuelController.Road.cs`, `Sfx.cs` | 3 | 3-4 |

**World total: about 33-60 agent-days. Owner listening: about 3-5 hours.** My first draft's 7.5 for W1 was under the
brief's own rate.

**Later (the brief's 5 rows, about 8-10 agent-days):** `loupe`, `gauntlet.ada` and the ladder arrangement, the
`tagcup` redo, day-of-week beds, Rhea and Seraph. Also later: map time-of-day mixes (about 4), character text blips
(5-7, review B2), the opponent's-card sting note, No Limits when reachable.

### 9.4 Order, gates and totals

- **Core order:** S0, S1, S2 first (cheap, now), then S2b. S3 and S4 side by side (different files). P after S3's sheets
  are in. S5 → S6a after P. S8a and S9a any time after S4; S8b after S8a. Gates 1, 4 and 5, then C1, C2, C3 (two at a
  time on different files). S10 after C3 and when JAK-98 lands. S7 only if gate 1 asks for it.
- **Slice gate A (after Core):** the owner hears the Core slice in normal play for a week. An agent re-estimates Story
  from Core's measured rate (agent-days per approved theme, rejection count). The owner funds Story, or stops.
- **Slice gate B (after Story):** the same, for World.
- A stage whose rows gate 1 gave to outside files waits for those files and their approved records; its agent work
  shrinks to wiring and checks.
- **JAK-36 folds in** as S0 (its blocker), S4 (its row-8 warnings), C2 (its duel variety) and T1 (Ilse and Vera).
  T1 is now in the Story slice, later than my first draft placed it. Writing Ilse and Vera in today's synth first is
  not recommended: T1 would rewrite them.

| Slice | Agent-days | Owner listening |
|---|---|---|
| Core | about 57-64 (+0-8 for S7) | about 7 h |
| Story | about 21-22 | about 2-3 h |
| World | about 33-60 | about 3-5 h |
| **All three** | **about 110-155** (the reviewer: 110-130) | **about 12-15 h**, in passes of 15-45 minutes over weeks |
| Later | about 8-10, plus the extras listed | |

---

## 10. Risks and what's not verified

Each risk says what it changes in this spec.

- **Nothing was heard.** Every musical judgement here is a design. Agents write music blind. **Changes:** sketches
  first, one rewrite per stage, a stop rule after two rejections (8.9); the dislike key (8.7).
- **First-listen approval was assumed** in my earlier drafts. **Changes:** the 30-40% rework allowance in every music
  stage (9).
- **Table fatigue.** About 62 of 84 circuit matches are non-finals; Free Duel, the Weekend Cup's Saturday and the
  Capsule sit on one band colour indefinitely. **Changes:** two Table themes taking turns are the default (3.6.1); C2's
  listening pass is a long session of everyday duels; the repetition warning (8.7).
- **Identity.** "Warm wood, neon edge" puts the acoustic half (piano, guitar, accordion, harmonica) where the synth is
  weakest. **Changes:** it is a working direction for the pilot's request sheets only, decided at gate 1 (4.2, 11.2).
- **The pilot can't decide if it compares the wrong things.** Today's scores have no tune to compare. **Changes:** one
  new short score from the brief in B1, the same brief to C; blind codes; two sessions; an outcome table (8.5).
- **Two games in one.** A produced menu next to score-based duels can sound like two different games. **Changes:** the
  sequence and the "one game?" question, for each set and each mixed set (8.5).
- **Hearing what can't ship.** If generated music wins and the rights note or the owner then says it can't ship, the
  owner's bar is set by something the game can't have. **Changes:** the rights note is written before the pilot, so
  the owner knows the odds before listening; the honest fallback is B1 aimed at C (8.5).
- **The generator's capability** (180 s instrumental WAVs) is the counterpoints' claim; no agent here has seen it.
  Tempo, key and loop points of generated audio are estimates, not facts.
- **Originality (accepted risk).** The owner is the only check for echoes of existing songs or an official game's or
  show's music. The self-echo check compares our own themes only.
- **Motif overuse.** The Climb opens the map, which plays between most duels; Home is the shop's tune. **Changes:** a
  motif plays in a theme's intro and first A section only, never on later loop passes; a check warns (4.1, 8.7).
- **Size.** `build/unity` is 634 MB today. The low end of 8.6 adds about 40%, the high end about 170%. **Changes:** a
  hard cap the owner sets at gate 4 (recommended: 300 MB of music); rendering from scores preferred if B1 wins (8.6).
- **About 98 effects designed unheard** (76 new, 22 replaced). **Changes:** five batches, most-heard first, each with
  its own listening pass (9).
- **Scope creep from future modes.** **Changes:** a new mode gets its place's music, the Table and a sting; a new theme
  only with the owner's yes (3.6.1).
- **Colours the engine can't make yet.** Accordion, harmonica, banjo, ukulele and bandoneon carry the alley and the road
  in the brief; the synth can't make them today, and a free orchestral bank may not have them (not checked). The pilot's
  appendix plays one bar of each.
- **Story keys shown as dialogue.** `Story.cs` reads an unknown key as a speaker, so a `mood:` or `cue:` line in a
  build (or a mod) whose loader doesn't know it shows as a line spoken by "mood". **Changes:** S6b teaches the loader
  first; no stage adds the keys to data before that (4.6, 9.2).
- **S8b touches events the Scorebook and the save read** (`DuelTally.cs`, `DuelStats.cs`), and the CPU has a different
  enum with the same name. **Changes:** S8b runs `--career-test` and `--matrix`, and leaves `AI/DuelContext.cs` alone.
- **Line-cued cues** depend on S6b. If cut, the champion scene and the finale fall back to fixed cues that may not meet
  their lines.
- **Costs.** About 110-155 agent-days is a planning guess with wide ranges. The deepest unknowns are P, S6 and S8b's
  new parsing. Each slice is re-estimated at its gate from the last slice's real rate.
- **Owner time.** About 12-15 hours of listening over weeks. If it isn't available, stages stall at their listening
  pass, since nothing else can judge music (11.0, decision 9).
- **Memory and streaming** of seven stems at once: not measured; the Steam Deck not tested.
- **Sections on bar lines** add up to one bar's delay (about 2 s at 120 bpm) to a reaction; lethal is exempt.
- **New sounds can clutter** (`screen`, `stat_*`, `cpu_think`, `target`). Rate limits are set; `cpu_think` is a
  setting, off until the owner has heard it.
- **JAK-98 and JAK-23** are not built; the final-blow timing follows their tickets' text.
- **Relative low LP** (25%) changes behaviour in duels that don't start at 8000; which modes change starting LP wasn't
  checked.
- The content map's mode count (46) and its section 5 rows (47 by my count) differ by one; every row is covered.
- Not checked: Unity's Vorbis import of harness WAVs; `PlayScheduled` accuracy for streamed clips; whether any data
  file names music beyond `alley-events.txt`'s `music:` keys; whether the brief's ~50 `mood:` scene ids all exist in
  `story.txt`.

---

## 11. Owner decisions (recommendation first)

### 11.0 Decided (owner, 2026-12-25)

1. **Redo all of it,** music and sound, not just additions. Decided (owner, 2026-12-25).
2. **Design only tonight.** Decided (owner, 2026-12-25).
3. **Route 5A is the approach:** a source-agnostic player first (a manifest per theme; synth, full mix and stem set
   classes; fallback to the synth theme); the existing reactive audio system is preserved. Decided (owner, 2026-12-25).
4. **The custom sampler and instrument bank are deferred until after the listening pilot:** a conditional stage behind
   its result, not a dated stage. Decided (owner, 2026-12-25).
5. **GPT-generated original music is approved for the private listening pilot only.** It does not authorize shipping
   AI-generated audio or committing it to the public repository. Generated files live only in a private audition
   folder outside the repository's tracked files and outside every build. (This spec applies it in the stronger form:
   outside the repository folder altogether, 8.5.) ChatGPT makes them; an agent checks them by
   numbers; the owner listens and judges production, consistency, looping and fit. Decided (owner, 2026-12-25).
6. **The pilot includes a menu → duel → results sequence,** judged for cohesion across the sequence, per candidate set
   and per mixed set. Decided (owner, 2026-12-25).
7. **Everything original.** Nothing of Konami's or any existing game's; no named commercial tracks as targets. Decided
   (owner, 2026-12-25).
8. **Whether AI-generated music ships is decided after the pilot.** It is neither a "no" nor a "yes" until then.
   Decided (owner, 2026-12-25). How this spec applies it: in the pilot, generated music is a real candidate for the
   non-duel (Mix) tracks, not only a reference; a rights note is written before the pilot (8.8); decision 5 still
   holds until the owner decides, so nothing generated is committed or built in.
9. **The owner gives the listening time:** about 12-15 hours over several weeks, in passes of 15-45 minutes, much of
   it normal play with the dislike key. A stage without its listening pass still stalls, so each stage's report says
   what to listen to and for how long. Decided (owner, 2026-12-25).

### 11.1 Needed before work starts (one)

1. **Skip the sample-bank round (B2) in the first pilot.** C gives the "real instruments" reference; a B2 round, with
   the bank's license read and your yes to the download, runs only if B1 and C both disappoint. *Recommended:* skip.
   *Default:* skip.

### 11.2 Asked at a named stage (one sitting each)

**Gate 1, after the pilot's two sessions:**

- **Identity:** keep "warm wood, neon edge", or change it, now that you've heard the acoustic half. *Recommended:*
  keep it if B1's Home passes the hour question; otherwise move the town toward the electric side.
- **Reactive or full-mix duels:** if you preferred a full-mix duel track, accept fewer reactions for it? *Recommended:*
  keep reactive duels; let the full mix set B1's production target.
- **What S7 becomes:** finish B1's voices, build the sampler, or wire outside files for Mix rows. *Recommended:* follow
  8.5's outcome table.
- **Whether AI-generated music ships** (11.0, decision 8), asked only for the pieces C clearly won, with the rights
  note in hand. *Recommended:* yes for non-duel Mix rows if the rights note finds a license the project can use and
  "one game" is "yes" for the mixed sequence; otherwise B1 aimed at C.

**Gate 4, after the spike:**

- **The size cap.** *Recommended:* 300 MB of shipped music (about +47% on today's 634 MB build), and render from scores
  if B1 won.

**Gate 5, before the Core music: one roster approval** covering:

- the alley's tune is Home in minor, swung (brief 1);
- Vera and Ilse replace the transposed copies (brief 4);
- band themes and crowns come in the World slice; today's play until then (brief 5);
- Kelda is a variation of the Gauntlet, "The Last Page" (brief 10);
- shared bosses keep their band theme, in their keys, with a sting touch each (4.5);
- **two Table themes** taking turns (3.6.1);
- the Workbench and results in Core.

*Recommended:* approve as written. Any change is a line on the roster, re-estimated before C1.

**Slice gates A and B:** fund Story; fund World (9.4).

**S6b:** the champion scene follows its lines (line cues), or one fixed cue in the same shape. *Recommended:* line cues.

**S8a's listening pass:** `cpu_think` is a setting, off until you've heard it; turn it on, or leave it off.
*Recommended:* decide by ear. The same pass decides whether `screen`, `stat_*` and `target` stay on.

**S5:** relicense today's 19 compositions from AGPL code (`Sfx.Themes.cs`) to CC BY-SA 4.0 scores in `campaign/music/`?
*Recommended:* yes, like the rest of the campaign's content, so modders can rework them. *If no:* they stay code under
AGPL, and only new themes are written as scores (8.3).

**S10:** endings and the final blow. *Recommended:* written endings replace `win`/`lose` in duels, the Tables included;
the music cuts to silence for the shatter, and the ending starts after the hold. *Or:* carry on under `win`/`lose` and
duck to 0.2 at the shatter.

### 11.3 Chosen by this spec (not questions: tell me if you disagree)

- One bell for the door, Baz, Ilse and the finale (brief 2).
- Only Vera, Ilse, Gus and Kit carry their theme into other modes, as a data list (brief 3).
- Rhea and Seraph keep their current themes in Synth until their own (4.7).
- Story moods: the place picks the bed; about 50 scenes carry a `mood:` line (brief 6).
- The van's two-note chime: original, slightly out of tune, once per visit; dropped if it reads as a jingle (brief 7).
- The map by part of the day: band tints now, time-of-day mixes later (4.7).
- The loss result is kind: Home's last two notes (brief 11).
- Day-of-week flavours: later, ambience only (brief 12).
- Boss keys: today's keys until W1's listening pass; then one key per theme where no difference is heard.
- The low-LP line is 25% of the starting LP, not a fixed 2000.
- The attract duel: the title's `circuit` carries on (4.7).
- Resume within 3 minutes, else from section A.
- Stereo: pan by board column ±0.3, side by tone tilt, plus a Mono setting.
- Mods: the `mods/music/` slot now, decoded at run time; effects later. `alley-events.txt`'s `music:` lines stay the
  source for alley tables; cut ids go through the id map (3.6).
- Effects stay synthesized in code (6), AGPL with the code.
- Old replays (no music recorded) play Table A in its Beginner colour unless the opponent is in the follow list (5.8).
- A pair in a Tag final shares `tagcup` even when one of them is in the follow list (3.6).
- Ines plays the Table in her Capsule seat (she is not in the follow list).
- Character text blips and room tones: later.
- The Card Trader plays the Workbench (4.7).
- Table A and B alternate by the profile's duel count (3.6.1).
