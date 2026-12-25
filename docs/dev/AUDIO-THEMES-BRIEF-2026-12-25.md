# Duel Circuit: who gets their own music, and mood briefs (2026-12-25)

The creative roster for the music and sound redo. It names which characters, bosses, places, modes and events get
music or sound of their own, and gives a composer brief for each. It is design only: no code, no audio, no engine
design. The Game Audio Engineer merges it into `docs/dev/AUDIO-REDO-SPEC-2026-12-25.md`. That spec owns the screen map,
the effect list, the mix and the stages.

Sources: `docs/dev/AUDIO-CONTENT-MAP-2026-12-25.md` (the content), `docs/dev/AUDIO-AUDIT-2026-12-25.md` sections 1, 2 and 4
(what plays today), `campaign/*.txt` and `personalities/*.profile`. Quotes name their file; `story.txt` means
`campaign/story.txt`. Nothing here has been heard.

**Ground rules for every cue.** Everything is original. Don't name or imitate any existing game, show, film or song,
and leave the card game's own music alone. Keep it all-ages: menace stays playful, sadness stays warm. Instrument
colours are targets. The engineer maps them to whatever the synth or samples can do. Every duel theme still needs the
layers the engine uses (bed, drums, lead, drive, dread, hope, lethal, plus sting, victory and defeat; audit 1.1). A brief
here names the tune and the colour, and the engineer builds the layers.

---

## 1. The musical story in one page

The game starts as one man's card shop and ends with two doors open on the same night. The music follows that. It
starts small and close, grows with every band of the climb, peaks once in a hall full of people, then shrinks back to a
shop at night. In the post-game it splits into four worlds that turn out to share one tune.

| Turn | What the player hears | What they should feel |
|---|---|---|
| **The first scene** | A door bell, then Gus's tune on one instrument. No drums. "A bell rings as the door swings shut behind you. Card sleeves, coffee, and the clack of shuffling." (`story.txt` welcome) | Small, safe, welcome. Somebody's home. |
| **The Beginner band** | Home by time of day on the shop screen. The Circuit theme on the map, light and local. Everyday duels on the Table theme in a bright acoustic colour. Vera's rising figure every time she shows up. | A local shop, friendly rivals, low stakes. |
| **Each band clear** | The map's colour changes, and the Table theme and the band theme get a newer, bigger palette. The Climb motif rises one step each band and always stops one note short of the top. | The climb is audible. "Every step up the circuit map brings a newer era" (`story.txt` novice). |
| **Expert and Master** | The grooves start to stop dead mid-bar. Rests where a beat should be. Then weight: choir and low brass. | "Your turn will not always be yours." (`story.txt` expert) "The Master League is where eras end." (`story.txt` master) |
| **The Gauntlet** | Four duels in a row, and the Gauntlet theme adds a layer each round. Kelda's final version never lets go. | Pressure, inevitability, then release. |
| **Champion** | The hall erupts and the Climb finally reaches its top note. Then everything drops away to Home on solo piano under Gus's line. | Triumph, then warmth. The biggest moment ends small. "You stopped giving me the chance." (`story.txt` champion) |
| **The next morning** | Quiet. The Library: chamber instruments, morning light. "The next morning." (`story.txt` library-opens) | Relief, curiosity. The game breathes out. |
| **The post-game's four worlds** | Library (chamber, scholarly). Back Alley (a street band at night, swung). Kit's bus (sunny road trip). Time Capsule (Home on a worn tape). Each has a place mix and a duel mix. | Each strand is its own place, so the player knows where they are with eyes shut. |
| **The legend walks in** | After closing, the same door bell, slowed and in a night reverb. Then the White Coat theme. "After closing, the shop bell rings." (`story.txt` every-era-final) | Awe. The past has come in the door. |
| **The held card, the postcards** | The Held motif, which is missing one note, gets its note back when the card comes home. | Loss repaired, quietly. |
| **The finale** | The shop's Home and the alley's tune play together. The alley theme was Home all along, minor and swung. Baz chalks UPSTAIRS over the Name motif. The bell is the last sound. "Shop's open tomorrow, kid. Both doors." (`story.txt` finale) | Everything was one place. Home. |
| **After the finale** | Home by time of day, as before. The Champion's Circuit plays the climb again with a "rebuilt" edge. Weekly cups and Friday nights go on. | The shop is still open. Comfort, not an ending screen. |

**What grows:** instrument count, register and tempo through the bands; the Climb motif's last step; the Held motif's
missing note. **What returns:** the bell (four times in the story), Home (inside the alley tune, the Capsule, the
finale), the Name motif (every pin and every chalk mark). **What never changes:** Gus's tune. He doesn't change, and the
player does.

---

## 2. Motifs

Seven recurring ideas. Each is short enough to hide inside another cue. Shapes are in words. "Step" means the next note
in the scale, and "leap" means a jump of several notes.

| # | Motif | Stands for | Shape, rhythm, colour | First appears | Returns changed |
|---|---|---|---|---|---|
| M1 | **The Bell** | Arriving; being let in; the shop's door | Two pitches only. A bright struck note, then its ring settling a fourth lower and softer. One stroke, a long decay. Colour: a small brass bell, the sound itself. | The first sound of the story: welcome, "A bell rings as the door swings shut behind you." | **Ilse's entrance:** slower, lower, night reverb ("After closing, the shop bell rings", every-era-final). **Baz's bell:** the same pitches, rung hard by hand, twice, out of doors ("A brass bell rings", alley-baz). **Midnight Open win:** it cuts over Nocturne's name, too loud on purpose ("Baz rings the bell right over the last syllable", midnight-open-win). **The finale:** the last sound of the game, and Home resolves onto its two notes ("It used to hang over a shop door. Out here, it rings just fine."). **First Light:** a tiny high version as the day's first duel starts. |
| M2 | **Home** (Gus's tune) | The shop, Gus, patience, being looked after; "Waste not, kid" | Four bars at a walk. It opens on the Bell's two notes, climbs back past them by steps, and settles on the middle note with a small pickup. The shape is out, back, rest, like wiping down a counter. No leaps. Colour: upright piano or nylon guitar, soft upright bass, brushes. | The shop floor right after the welcome scene. | **Four times of day** (section 5.1). **First loss:** solo piano, slower ("Gus pours you a coffee", first-loss). **Champion:** solo piano under Gus's last line. **Time Capsule:** on a worn tape. **The alley theme** is Home in minor, swung, on accordion, and nobody says so. **Orvel's tango** quotes its first bar, because "Your Gus set this table up in 2004" (orvel-table). **The finale:** Home and the alley tune together, in the same key and tempo. |
| M3 | **The Climb** | The circuit map; getting better; the next table | Four rising steps, each note a little longer than the one before (short, short, medium, long). It always stops one step short of the top note, like a stair with the last tread missing. Colour: it takes the band's lead instrument. | The title screen and the Beginner map. | **Every band theme** opens with it, a step higher each band. **The Gauntlet victory and the champion scene:** the fifth, top step is finally played, held, with the full band. **Champion's Circuit:** starts on the top note and steps down, because "You're already up there" (ngplus-champion). **Ladder:** one step per rung. |
| M4 | **The Rival** (Vera's call) | Vera; pressure; "Nobody waits" | Short, short, LONG, with a leap up into the long note. It starts on the upbeat, before the bar, because she never waits. Accent the short notes. Colour: electric guitar or a punchy brass stab early, piano later. | The welcome scene, as a two-second pickup on "Let's see if you can keep up with it." Full at the Town Tournament final. | **Early:** fast, loud. **Every Vera scene:** a two-second pickup. **The rematch:** the long note becomes a held fermata. She waits. Then it resolves gently into Home's last bar ("I waited. I actually waited.", vera-rematch-beat). |
| M5 | **The Name** | Recognition: your name going up on a board | Three chords: a lift, a wider lift, a landing. Rhythm long, short, LONG. A percussive "tock" on the landing. Colour: warm brass and piano in the shop, with a **pushpin** on the landing. In the alley it's accordion and clarinet, with a **chalk scrape** on the landing. | The first circuit clear on the results screen. | **Every corkboard scene** (advanced-tag-clear, graveyard-kings-clear, every-era-corkboard, gift-ilse). **Champion:** in full. **Baz's chalkboard:** the nickname promotions, "Then you're Upstairs. Chalk it!" (alley-baz). **The finale:** Baz chalks UPSTAIRS above every name, so the alley's chalk version and the shop's pin version play together at last. |
| M6 | **The White Coat** | Duchess Ilse; the title; the one who stopped coming in | A slow line of five notes walking down by steps, the last one left hanging a step above where it wants to land. Unresolved, like a question. Long-breathed, no drums. Colour: solo horn or cello over low strings and harp. | A hint only: the first two notes on a low horn when Gus tells her story, "White coat. Held the title, then stopped coming in to defend it." (graveyard-kings-clear). | **Champion:** the first three notes under Hollis's "Last one to clear that Gauntlet wore a white coat." **Ilse's entrance:** in full, after the night bell. **The Every Era long table:** under the round scenes. **Her gift:** the line finally lands on its home note when she pins her card under yours, "Under yours. I've wanted to see what that's like." (gift-ilse). |
| M7 | **The Held Card** | Loss and keeping; a card that's gone; the spare that wasn't | Four notes that fall gently and turn back up, then a rest exactly where the fifth note should be, then the phrase again. The missing note is the missing card. Lullaby pace. Colour: celesta or a music box at first. Later Kit's harmonica. | The van, the first time: "At the far end of the rail hangs one toploader, face down... HELD." (van-first). | **A card off the rail for good:** "It's between binders now" (first-railgone). **Kit's postcards:** on harmonica, still missing its note. **The held card comes home:** the fifth note is played at last ("That's my corner. I bent it in August.", held-card-home). **Kit's own deck:** the note is filled in on Kit's instrument ("It's me, in a box.", kit-own-deck). **Kit at the No Limits door:** missing again ("I put up a card out here once that wasn't really a spare.", nl-wall-kit). |

Combinations a composer can count on:

- **The Bell plus Home:** home itself. Home starts on the Bell's notes, so any bell sound "rhymes" with the shop.
- **Home inside the alley tune:** the secret. It's never said in text. The player only hears it in the finale, when the
  two play together. Home and the alley theme must share a key family and a tempo grid (section 8, decision 1).
- **The Climb's missing step:** withheld for the whole main game and given once, at the champion scene.
- **The Held motif's missing note:** withheld until a card comes home.

---

## 3. The roster: who gets what

Ranked by what the game loses without it. "Full theme" costs about 1 to 2 agent-days plus the owner's listening.
"Variation" is a rearrangement of an existing theme (about a third of that). "Sting" means an entrance sting. "Ending"
means the victory or defeat one-shot. Frequencies use the content map's pace guess: about 6 duels an hour and 4 duels a
game day.

| # | Who or what | Gets | When it plays | How often the player hears it | Why (story or play pattern) | Tier |
|---|---|---|---|---|---|---|
| 1 | **Home: Gus's shop** | Full theme. Four time-of-day versions, a scene mix, Overtime and day-turn tails | The Card Shop, Last call, the shop-floor story scenes, the day turn | Every session, hours in all. The most-heard music outside duels | "Gus unlocks the door. Coffee's on." (`daytime.txt`). Gus is "present in all four parts of the day" (content map 2.1). Today one 23 s loop covers every screen (audit headline 1) | must |
| 2 | **The Table: the everyday duel** | Full theme, with seven band-colour arrangements (instrument swaps, same notes) | Every non-final circuit match, Weekend Cup rounds, free duels, lessons, Capsule seats, the attract duel | Most duels in the game, likely over half | Today `duel` has no tune and carries most duels (audit headline 2). Band colours make the climb audible in ordinary matches too | must |
| 3 | **The Bell** | Signature sound plus motif M1 | Welcome, Ilse's door, Baz's bell, Midnight Open win, the finale, First Light, alley round changes | Every alley night, every morning, four story peaks | "That bell used to hang over a shop door, Baz." / "It rings better out here." (alley-closing). One sound in both worlds | must |
| 4 | **The Circuit: title and map** | Full theme. Seven band tints (the band's lead instrument takes the tune), four time-of-day mixes | Title screen, main menu, the circuit map | Every session start and between most duels | The map is "a climb from the local shop to the top" (content map 4.2). It carries the Climb motif | must |
| 5 | **Results** | A stinger set: loss, win, standout (FLAWLESS, COMEBACK), clear, crown, a record (gold BEST), level up, unlock card, nickname promotion | After every duel, and on unlock cards | After every duel, hundreds of times | Five celebration tiers already exist in the code (content map 5.1). They need a sound ladder that matches | must |
| 6 | **Vera, the rival** | Full theme (replaces the transposed copy of Rhea's), early and late versions, a two-second scene pickup | Town Tournament final, Regional Qualifier match 1, the guest rematch, her alley and Road cameos (pickup only) | 3 duels plus 30+ scenes | "From the first scene to the alley, a Road postcard and her final rematch" (content map 2.1). The only character who lasts the whole game | must |
| 7 | **The Tier 0 Gauntlet** | Full theme that adds a layer each round, sting, endings | Gauntlet matches 1 to 3 (Count Aurum, Rafael Lezcano, Coralie Fenn) | Once to clear, then replays and the Champion's Circuit | "The Gauntlet asks for all four, in a row." (gauntlet). The main climax | must |
| 8 | **Kelda Amin, the final boss** | Variation of the Gauntlet: "The Last Page" | Gauntlet match 4 | As above | "Your turn, my turn, always my turn." (`ishizu-tearlaments.profile`). The last circuit duel needs a voice of its own | must |
| 9 | **The champion scene** | One-off cue, 60 to 90 s, not a loop | The `champion` scene, once; the Champion's Circuit version reuses the tail | Once, plus once per champion lap | "The last card resolves, and the hall erupts." (champion). The only place the Climb completes | must |
| 10 | **The Back Alley** | Full theme with a tune (today it has none). Tab and scene mix, duel mix, three table colours | The Back Alley tab, alley scenes, every regular alley seat, the brackets | Every Friday night in the post-game, many hours | "String lights zigzag between the fire escapes. Crates for chairs, chalk on the bricks." (alley-kit). It's its own world, and today the alley tab plays the menu loop (audit 4) | must |
| 11 | **Duchess Ilse** | Full theme, the White Coat (replaces the transposed copy of Nocturne's). An entrance cue and four deck colours | The every-era-final entrance, her guest table, Ladder rung 9; the motif in other scenes | 4 guest duels, a four-deck sitting, 8+ scenes | "The name at the top of Gus's corkboard. She hasn't sat down across from anyone in years." (`guests.txt`) | must |
| 12 | **Lamplight: the tender scenes** | A short mood theme (16 bars) that can carry Home or Held | About 15 scenes: first loss, the held card, the rematch, Kit's late postcards, alley-closing, the finale's opening | About 15 one-off moments, the ones players remember | "Upstairs, the light's still on in the shop. Somebody waited up." (alley-closing). Today these play the menu loop | must |
| 13 | **Pack opening and rare pulls** | A stinger ladder: tear, flip, then one rising step per rarity, Ultra Rare to Starlight; a box-guarantee cue | Every pack | Constantly | "Rarest card last; Ultra Rare and up get a spotlight" (content map 6.2). The economy's heartbeat | must |
| 14 | **Slab reveals (Grading Desk)** | A stinger ladder for grades, and a Gem Mint 10 cue | Each grade coming back | Often late game; a 10 is "1 in 20 to 65 a try" | The long hunt needs a payoff worth the wait | must |
| 15 | **Band themes** | Six full themes (Beginner, Novice, Intermediate, Advanced, Expert, Master), each opening on the Climb | Each band's circuit finals; the Library's last cup matches take their era's colour | 22 finals, replays, the Champion's Circuit | "Every step up the circuit map brings a newer era" (novice). They exist today; this is a redo | should |
| 16 | **Crown variations** for the six band-ending bosses | A variation of their band theme, their own sting, a crown victory ending | Hollis, Chef Praline, White Rabbit Maliss, Abomination Rex, Lisette Morrow, Sir Lucan Graye | Each band's last final | "Each band's last circuit is a 'Crown' moment" (content map 1) | should |
| 17 | **The Format Library** | Full theme. Scene and tab mix, duel mix with era colours per cup | The Library tab, Library scenes, cup duels, Locals | 12 cups, Locals and the Ladder plaque: much of the post-game | "The shop's back room smells of old sleeves. Binders line the shelves, one per year" (library-opens) | should |
| 18 | **The Every Era final** | Variation: the Library theme as a procession, with White Coat under it and six round colours | The six rounds and their scenes | Once (rounds replayable), 60+ min | "Six rounds, six years, a champion from each, in order." (every-era-rules) | should |
| 19 | **The Borrowed Road** (Kit's bus) | Full theme. Bus tab and scene mix, duel mix for stops 1 to 5, town signatures | Kit's bus tab, bus scenes, postcards, road stops | Repeatable, endless runs of 60 to 80 min | "So I found a bus. It runs. ...Mostly." (road-invite) | should |
| 20 | **Kit at the end of the line** | Variation of the Road in minor, carrying Held; a Rank 10 version | Stop 6 of every run | Once per run | "Every road you didn't take ends here." (`road.txt` road-kit) | should |
| 21 | **Orvel's Table** | Short full theme (tango) and a "THE HOUSE IS DOWN" cue | Orvel's Table; his sting at Tollgate Ferry on the Road | Repeatable, the alley's high-stakes table | "A folding table under the brightest bulb, a white tablecloth over it." (orvel-table). A real card at risk | should |
| 22 | **Nyx's Table** | Short full theme (hush), a closing cue | Nyx's Table, its scenes, alley-closing's first half | Repeatable | "Nyx's Table. Even I use my inside voice here." (nyx-table) | should |
| 23 | **The Midnight Open final** | Variation of the Alley theme, "Two in the Morning" | The best-of-3 final; the win scene | Repeatable, Late only | "MIDNIGHT! That's the name now. Earned at two in the morning, best of three!" (midnight-open-win) | should |
| 24 | **Nocturne** | Short full theme (a question that never resolves). Her motif in the Midnight Open | Her guest duels, her Midnight Open seat, her scenes | 3 to 5 duels, 4 scenes | "You've been climbing. I've been watching." (`nocturne.profile`). The game's mystery thread | should |
| 25 | **The Weekend Cup** | A Saturday crowd bed, a Sunday final variation of the Table theme, a title cue | Saturday rounds, the Sunday top four, the first title | Every weekend after the Rookie Cup | "Saturday's the rounds, Sunday's the top four." (weekend). Today the final plays the everyday theme (audit 1.3) | should |
| 26 | **Gus's Time Capsule** and **Gus at the table** | Two variations: Home on a worn tape (screen and scenes), and Home at the table (Gus's duel theme) | The Capsule tab, pack opening, seats; Gus's duels (Rookie Cup match 2, Town Tournament match 1, Capsule round 5) | Repeatable, four boxes | "Tape's off. That smell's the year. Open it slow, kid." (`capsules.txt`) | should |
| 27 | **The Champion's Circuit** | A "rebuilt" layer over the band themes, new stings, the Climb going down | Every lap after the first | Endless laps | "Same tables. Different decks." (champions-circuit) | should |
| 28 | **Ines** | Variation: a counter-melody that fits over Home's chords (Gus's duet partner) | Her guest duels, the Goat Cup boss, Every Era round 1, the held-card scenes | Recurring post-game | "Gus and I played this at a folding table for one whole summer." (cup-goat) | should |
| 29 | **The Workbench: menus** | A simple full theme: Home's chords, no tune, a soft pulse | Album, deck editor, Trader, Recipe Book, Scorebook, Locker, Settings; the Grading Desk until it has a loop | Long focus sessions (the deck editor runs 5 to 30 min) | The menu loop is 23 s on repeat (audit headline 1). Long sessions need music that doesn't ask for attention | should |
| 30 | **Story mood cues: Ceremony, Threshold, Hush** | Three short cues (8 to 16 bars) | About 35 scenes (section 5.3) | One-off scenes | Pins, new eras and quiet tables each have a mood no place bed covers | should |
| 31 | **Moth's van** | The Alley theme muffled "inside the van", and a broken two-note van chime | The van screen, van scenes | Most Friday visits | "The van's hatch is propped open with a broom handle." (van-first) | should |
| 32 | **Signature sounds** (section 6) | Non-musical identity sounds | Their one place or event | Varies | Each belongs to a story beat | must (the story six), should (the rest) |
| 33 | **The Grading Desk loop**, "The Loupe" | Short theme | The Grading Desk | Often late game | "I'm only here for the slabs." (`odile.profile`) | later |
| 34 | **Ada Quill and the Ladder** | A Gauntlet variation, "This Week"; a step-per-rung ladder arrangement | Ladder rungs 1 to 8 and 10 | Once to the top, then repeats | "The top. This week, it's yours." (ladder-top) | later |
| 35 | **Tag Cup theme** | Redo of the shared `tagcup`, with the partner's colour | 7 Tag Cup finals, Rhea | 7 finals | Works today. Redo once the band themes exist | later |
| 36 | **Day-of-week flavours** | Ambience layers: Tournament Day crowd, Quiet Sunday window rain, Trade Night binder rustle | The shop by day of week | Daily | `calendar.txt` gives each day a habit ("Quiet Sunday \| Slow games by the window.") | later |
| 37 | **Rhea and Seraph** | Share for now (section 4); their own themes later | Guests, Ladder rungs 1 and 3 | 2 to 3 duels each | Small roles; a full theme doesn't earn its cost yet | later |

**Counts.** Must: 14 rows (7 full themes, 1 variation, 1 one-off cue, 1 short mood theme, 3 stinger sets, 1
signature-sound set). Should: 17 rows (12 full themes: 6 band themes, Library, Road, Orvel, Nyx, Nocturne, Workbench;
of those, Orvel, Nyx and Nocturne are short. Plus 15 variations: 6 crowns, Every Era, Kit's stop, Midnight, Weekend
final, Capsule tape, Gus at the table, Champion's Circuit layer, Ines, Moth's van. Plus 3 short cues, a crowd bed and the
rest of the signature sounds). Later: 5 rows. Must and should together come to 19 full themes, the same number as today
(audit headline). Each one is placed where it's heard.

**Who follows whom.** A character theme plays wherever that character sits (circuit, guest, Ladder, Road, Capsule) for
only four people: **Vera, Ilse, Gus and Kit**. Everyone else takes the place's music plus their own sting. That keeps
the alley sounding like the alley and the Road sounding like the Road (section 8, decision 3).

---

## 4. Who shares, on purpose

Sharing is right when the place matters more than the person: a band of the climb, a bracket, a town on the Road. The
shared theme says where you are. A small touch says who sits across.

| Who | Shares | Why that's right | What still tells them apart |
|---|---|---|---|
| Beginner finals: Ryo, Tink | Beginner band theme | The local shop's friendly tables; one era, one sound | Key and tempo as today. **Ryo:** a notebook page-flip and a pen click in the sting ("I already wrote WIN on the next page. In pen.", `circuits.txt`). **Tink:** a wind-up ratchet in the sting ("Wind it up!") |
| Novice finals: Nerio Malebranche, Ione Wraith | Novice band theme | "Odd, theatrical opponents" (content map 1) of one regional circuit | **Nerio:** a slow reed intro bar, a poet's pause. **Ione:** a glitch stutter in the sting ("Final process loaded.") |
| Intermediate finals: Ash Hollow, Coach Gouki | Intermediate band theme | "A different sky" (intermediate) | **Ash:** the first bar plays with the bed almost empty ("I recommend nothing."). **Gouki:** a ring-bell double clang in the sting, sharper and drier than M1 so it never reads as the shop bell ("Ding ding!") |
| Advanced finals: Ignatia Blaze, King Barrund | Advanced band theme | Old champions and kings | **Ignatia:** a timpani roll. **Barrund:** tempo down a notch, low brass, seated weight ("I won't even stand up.") |
| Expert finals: Dottie Larkin, Kenta Mizorogi, Linden | Expert band theme | "Your turn will not always be yours" | **Dottie:** a camera-shutter click ("I've never caught anything rare."). **Kenta:** tempo up, no fills, no brakes. **Linden:** two baton taps on a music stand before bar one ("Tonight's coda is mine to conduct.") |
| Master finals: Zia Sparks, Rafael Lezcano, Corin Vasse | Master band theme | "Where eras end"; real tournament decks | **Zia:** every hit doubled ("Two! That's my number."). **Rafael:** a walking-bass footstep intro ("The case closes tonight."). **Corin:** a toolbox latch in the sting ("My Extra Deck is a toolbox.") |
| Gauntlet matches 1 to 3: Count Aurum, Rafael, Coralie Fenn | The Gauntlet theme | One night, one ordeal | The theme adds a layer per round. Stings: a gold coin ring (Aurum), a case-file snap (Rafael), a water drip (Coralie, "Send my cards to the Graveyard. Please do.") |
| Tag Cup finals (7 pairs), Rhea | The Tag Cup theme | Tag duels are about the partnership, not the opponents. Rhea is the tag champion | Key per cup (fix the repeat the audit found: Novice and Fall Format share +3). Each pair's sting uses the louder member's colour |
| Library cup bosses (12), the Ryzeal twins' table | The Library duel mix | The cup is the year, so the year's colour matters more than the boss | Each cup takes the colour of its year's band (2005 Beginner-acoustic up to 2025 Master), plus the boss's sting |
| Library Locals | The Library duel mix, final layer at the final | One loss and out, but a small room | A "bracket" drum pattern; Ryo's two notebooks get a page-flip in the bracket screen |
| Road house champions (10) | The Road duel mix | The Road is the town and the rented deck | A **town signature** (section 6) under the first bar, plus the champion's own sting. Lisette, Linden and Orvel bring their circuit stings with them |
| Alley regulars, the 40 chalk handles | The Alley duel mix in the table's colour | A crowd | Table colour only: Dumpster Row, Basement, Black Market |
| Alley headliners (6) | The Alley theme at seat 4, plus the existing show sting, roar and groan | They're an act, and Baz is the MC of every act | The show sting; a crowd clap on each combo step; Combo Breaker gets the Name motif in chalk |
| Alley Brawl | The Alley theme, a bracket arrangement | Eight seats, single elimination, "one ring of the bell between rounds" (alley-brawl) | The Bell between rounds; a stream-chat blip for Mika is optional |
| Seraph | The Advanced band theme with a choir lead | A traveling pro from that band's world; small role | A cloak swish and a teacup clink in the sting ("wants tea") |
| Shop circuit regulars (non-finals) | The Table theme in the band colour | Ordinary matches should feel ordinary | Nothing beyond their barks. That's correct |
| Weekend Cup field, free duels, lessons | The Table theme | Practice and weekly play | Weekend Saturdays add the crowd bed. Lessons use the Beginner colour, quieter |
| Capsule seats (8 regulars) | The Table theme in the box year's colour | The box is the year | The 2002 box plays Beginner acoustic, 2020 plays Advanced brass. Gus at round 5 gets his own (row 26) |
| Champion's Circuit finals | Their lap-one theme plus the "rebuilt" layer | "Same people, same places, harder decks" | A new sting with the Climb going down. Each final's `ngfinalline:` reads over the same bar |

---

## 5. Briefs

Each brief gives mood, tempo feel, colours, motif, how it differs from its neighbours, and a "never" line. Tempos are
feels, not numbers to hit.

### 5.1 Home: the shop by time of day (must)

- **Mood:** home, warm, unhurried, a little dry-humoured.
- **Tempo feel:** a walk. Gus never hurries.
- **Colours:** upright piano or nylon guitar, upright bass, brushes. Room tone: coffee pot, shuffling, the till.
- **Motif:** M2 Home, which opens on M1's notes.
- **Never:** too heroic for a shopkeeper; never a fanfare, never a "village theme" bounce. He is "Grizzled, dry, warm."

| Version | Source line | Arrangement |
|---|---|---|
| **Morning** | "Gus unlocks the door. Coffee's on." (`daytime.txt`) | Solo piano or guitar, high and airy, the tune with space around it. Light shaker. The first bar starts on a soft bell note (First Light). |
| **Afternoon** | "The after-lunch crowd. Binders out." | The full trio, a relaxed swing, the tune complete. Sunlight on the glass case: a little brighter voicing. |
| **Evening** | "The tables fill up." | The busiest version: a clarinet or whistled counter-line, handclaps on 2 and 4, a room murmur bed. Fridays (Tag Night) add a second voice. |
| **Late** | "Last tables. Gus is counting the till." | Half the instruments, slower feel, lots of space. Light hum, till ticks. Once the alley is open, Friday Late adds one far-off accordion note through the back door, as if somebody's already out there. |
| **Overtime** | "the coffee's cold" (`daytime.txt` overtime) | Late with one more instrument gone and a clock tick. |
| **Day turn** | "See the sign on the door? It's had a CLOSED side all along." (calendar) | Home's last two bars as a cadence, the sign flip (section 6), then the next Morning's first bar. |
| **Scene mix** | Shop-floor scenes | The current part of the day, lower, with the lead thinned so text reads over it. |

**Neighbours:** the Workbench uses Home's chords with no tune. The Capsule uses Home on tape. The alley uses Home in
disguise. The Home screen version is the only one that plays the tune plainly.

### 5.2 The Circuit: title and map (must)

- **Mood:** hopeful, forward, "the next table is right there."
- **Tempo feel:** a brisk walk, steady eighths.
- **Colours:** the band's lead instrument carries the tune over a fixed bed of piano and soft bass. The title uses a fuller
  version with all band colours in turn.
- **Motif:** M3 Climb opens it, and an M1 bell answers.
- **Band tints:** Beginner acoustic guitar and glockenspiel. Novice harpsichord and pizzicato. Intermediate airy synth
  arpeggios. Advanced brass. Expert staccato strings. Master choir and low brass. Gauntlet all of them.
- **Time of day:** the same mixes as Home. Morning soft and high, Late sparse.
- **Differs from Home:** it's outside, on the main street, looking up the map. Home is inside, looking after you.
- **Never:** a film-trailer swell, or a war-march. The climb is a hobby that matters, not a battle.

### 5.3 Story scene moods (about 290 scenes, 9 moods)

Most scenes take their place's bed. About 50 need a mood of their own. That is the smallest set that covers every scene.

| Mood | Music | About how many | Example scenes |
|---|---|---|---|
| **Shop day** | Home, current part of the day, scene mix | 90 | welcome, gift-*, bond-*, album-gift, calendar, weekend, partner-*, scorebook, level-10, new-game-plus |
| **Alley night** | Alley theme, scene mix (table colour where set) | 50 | alley-baz, dumpster-row, basement, black-market, alley-brawl, midnight-open, hl-* scenes, penny-lost, vera-ante, first-turncap |
| **Library** | Library theme, scene mix | 40 | library-opens, cup-* open and clear, first-locals, ladder-opens, unlisted, first-stamp |
| **On the road** | Road theme, scene mix; postcards solo | 35 | road-invite, bus-1..5, roadchamp-*, roadchampbeat-*, postcard-0..8 |
| **Lamplight** (tender) | Lamplight, carrying Home or Held | 15 | first-loss, alley-upstairs, album-gus-card, held-card, held-card-home, vera-rematch-beat, every-era-round-2-scapegoat, postcard-3, postcard-9, postcard-10, kit-own-deck, first-railgone, capsule-complete, ladder-top-home, alley-closing |
| **Ceremony** (pins and titles) | Ceremony cue, M5 Name | 14 | advanced-tag-clear, graveyard-kings-clear, every-era-clear, every-era-corkboard, gift-ilse, first-bracket-title, weekendwin, scorebook-trophy, master-tag-clear, ladder-top, ngplus-champion, orvel-table-clear |
| **Threshold** (a new era) | Threshold cue, M3 Climb held on its open step | 12 | novice, intermediate, advanced, golden-age-clear, expert, fall-format, master, october-list, gauntlet, champions-circuit, alley-rumor, nl-wall-opens |
| **Hush** (a quiet table) | Hush cue, or the table's own theme intro | 10 | orvel-table, nyx-table, nyx-table-clear, van-first, every-era-rules, ladder-ilse, ladder-holder, every-era-round-6 |
| **One-offs** | Their own cue | 3 | champion (5.6), every-era-final (Ilse's entrance, 5.8), finale (5.14) |

Plus about 30 No Limits scenes that can't be reached yet (section 7).

- **Lamplight:** night, close, one lamp on. Slow, rubato. Solo piano, a cello line, faint street hum. It carries M2 or
  M7. Differs from Home Late in having no groove at all and a single voice. Never: a funeral; these are kind moments.
- **Ceremony:** a pin going into cork, a small proud room. Moderate, steady. Warm brass trio, piano, the pushpin on the
  landing. M5 Name. Smaller than the results crown and the champion cue. Never: a royal fanfare. It's a corkboard.
- **Threshold:** a door into a bigger room. A held pulse, open fifths. The new band's colour enters halfway. M3 Climb,
  stopped on its open step. Never: ominous or villainous; a new era is exciting.
- **Hush:** a voice dropped low. Very slow, nearly no pulse. A low drone, one soft struck note now and then. Never:
  horror. "Even I use my inside voice here."

### 5.4 The Table: the everyday duel (must)

- **Mood:** focused, friendly competition, a good game at a shop table.
- **Tempo feel:** a steady mid-tempo groove that sits under thinking.
- **Colours:** a short, memorable riff, more a hook than a melody, over drums and bass. The band colour swaps the riff's
  instrument and the drum kit's size.
- **Motif:** none on purpose. It must not wear out the motifs. A hint of M3 in the bass at band seven only.
- **Differs from band themes:** no sting, a smaller tune, a lighter low end. Band finals have to feel bigger.
- **Never:** boss-like, or busy enough to tire over a ten-minute duel; never a tune that demands to be hummed.

### 5.5 The band themes and their crowns (should)

Each band theme opens with M3 Climb a step higher than the last band, in that band's colour (5.2's list). Each crown
variation is its band theme plus one signature colour, its own sting and a crown victory ending.

| Band | Theme brief | Crown boss | Crown variation | Never |
|---|---|---|---|---|
| **Beginner** | Bright, bouncy, a local tournament. Acoustic guitar, handclaps, glockenspiel, toy piano. Quick. | **Professor Hollis**, Regional Qualifier. "One more lecture between you and the regional circuit. I'm told I run long." | Slowed a notch. A harpsichord counter-line (the Library's colour, a preview). A clock tick. One long held bar before the last phrase, because he runs long. | Menacing. He's a teacher. |
| **Novice** | Mischievous, theatrical, slightly lopsided. Pizzicato strings, bassoon, harpsichord, woodblock. A limp in the groove. | **Chef Praline**, Small Engines. "And for dessert, the chef's special: the final! I hope you saved room." | Pizzicato up front. A kitchen-timer ding in the sting. Lighter and sweeter. | Sinister or spooky. |
| **Intermediate** | "A different sky." Airy, fast, soaring. Synth arpeggios, wide pads, a rushing-air sweep. | **White Rabbit Maliss**, Link Age Open. "Last door in Wonderland, and it's ever so small." | A ticking pocket-watch, a falling glissando ("Down the rabbit hole"), music-box chimes. Curious. | Horror, or a nursery rhyme. |
| **Advanced** | Regal, old champions. Brass in thirds, timpani, marching snare. Stately tempo. | **Abomination Rex**, Hybrid Engines. "Everything I had, I broke to get here." | Chain-rattle metal percussion, heavier drums, a roaring low-brass line. "Chains off!" | Cruel, gory or nightmarish. He's a showman. |
| **Expert** | Tense, clever. Staccato strings, a sharp bass. The groove stops dead for a beat now and then. | **Lisette Morrow**, Fall Format. "Midnight, and the last song. Every masquerade ends with someone unmasked." | Turned into a fast waltz (three beats). Strings and celesta, a midnight clock chime. Masked, graceful. | A love ballad. |
| **Master** | Weight, "where eras end." Full strings, choir, low brass, a big synth bass, half-time drums. | **Sir Lucan Graye**, October 2026. "You're the last name on my scroll." | Phrases alternate light (choir, major) and dark (low strings, minor). A knightly horn call. A blade-draw sting. | A church hymn, or war drums. |

### 5.6 The Gauntlet, Kelda Amin and the champion scene (must)

**The Gauntlet (matches 1 to 3)**
- **Mood:** an ordeal, one night only, everyone watching.
- **Tempo feel:** fast and relentless, a gallop.
- **Colours:** all band colours together, then a layer per round. Round 1 strings and brass, round 2 adds choir, round 3
  adds the big low synth.
- **Motif:** M3 Climb at its highest. Still one step short.
- **Differs from Master:** faster and brighter. Master is heavy, the Gauntlet is urgent.
- **Never:** chaotic noise. Every round has to stay clear.

**Kelda Amin, "The Last Page" (match 4)**
- **Mood:** inevitability, the record keeper turning pages. Calm on her side, pressure on yours.
- **Tempo feel:** a looping ostinato that never lets go, the Gauntlet's tempo with a half-time melody over it. "Your
  turn, my turn, always my turn."
- **Colours:** low choir, cellos, a dry percussive page-turn and ledger tick as the rhythm, the Gauntlet's brass held
  back until her ace.
- **Motif:** M3 Climb, frozen on its open step for the whole duel. Your victory ending plays the top step, the first
  time in the game.
- **Differs from the Gauntlet:** less layered, more insistent. One idea, repeated.
- **Never:** an evil villain's theme. She is an archivist: "That's not in my records. It will be."

**The champion scene (one-off cue)**
- **Shape, in the scene's order** (`story.txt` champion):
  1. "The last card resolves, and the hall erupts." The hall crowd (section 6), M3 completed by the full band, M5 Name
     in brass. Big, about 15 s.
  2. Kelda: "...Then you belong here." Everything drops to one held chord.
  3. Vera's line: a quick M4 pickup, a smile.
  4. Hollis: "Last one to clear that Gauntlet wore a white coat." The first three notes of M6 on a solo horn.
  5. Gus: "You stopped giving me the chance." M2 Home, solo piano, ending on the Bell's two notes.
- If the engine can't follow lines, one 60 to 90 s cue in that shape: erupt, a hush, then Home.
- **Never:** end on the loud part. The point is that the champion comes home.

### 5.7 The rival's arc: Vera (must)

- **Mood:** brash, fast, funny, secretly kind. "I run traps. I just never wait for them." (`vera.profile`)
- **Tempo feel:** quick, pushing ahead of the beat.
- **Colours:** electric guitar or punchy brass stabs, driving drums. Red jacket energy.
- **Motif:** M4 Rival, starting before the bar line.

| Stage | Where | Version |
|---|---|---|
| Night one | welcome, "Don't make it boring." | A two-second M4 pickup only |
| The first stand | Town Tournament final: "I hate waiting. I've been waiting for this one since your first night." | The full theme, loud and fast. Her defeat ending is a stumble, then a laugh, not a sad sink |
| The middle | Regional Qualifier match 1, Tag Night, her scenes ("the easy wins are over. Good.") | The full theme; pickups in scenes |
| The friend | Her alley and Road cameos ("HALF-AGAIN! Chalk it!", "I rested my eyes.") | Pickup only, in the place's colour (accordion in the alley, harmonica on the Road) |
| The last rematch | vera-rematch: "I set one. Before you even sat down. I'm going to wait for it." | **The waiting version:** half-time feel, piano joins, M4's long note held as a fermata. Her defeat ending resolves into Home's last bar ("After this I'm just your friend who hits hard.") |

- **Differs from Rhea's old theme:** it isn't a transposed copy any more. Vera's is the game's only rival theme.
- **Never:** villainous, or sneering. She's the friend who hits hard.

### 5.8 Duchess Ilse (must)

- **Mood:** grave, generous, legendary. Calm. "This table belongs to the years." (every-era-rules)
- **Tempo feel:** slow, long-breathed. Even her duel version walks, never runs.
- **Colours:** solo horn or cello over low strings and harp. A low, soft bell. Her duel version adds timpani and a
  measured drum.
- **Motif:** M6 White Coat, unresolved until her gift. M1 Bell at her entrance.
- **Entrance cue** (every-era-final): "After closing, the shop bell rings." M1 slowed and low in night reverb, a breath of
  silence, then M6 in full under "That coat hasn't been through my door in years."
- **Four decks** ("Four decks from no year"): one theme in four colours. Synchron gets airy synth, zombies low strings,
  gadgets ticking percussion, modern the full orchestra. Ladder rung 9 runs through all four in one sitting, without a
  break.
- **Her gift** (gift-ilse): M6 finally lands on its home note.
- **Differs from Nocturne:** they share nothing now. Nocturne is a question in the dark. Ilse is an answer standing in
  the doorway.
- **Never:** a villain queen, or cold. She is generous: "Under yours. I've wanted to see what that's like."

### 5.9 The Back Alley and its two special tables

**The Back Alley (must)**
- **Mood:** Friday-night street fun, string lights, a crowd that cheers your name wrong on purpose.
- **Tempo feel:** a swung walk, a little faster than Home's.
- **Colours:** accordion (Baz's voice), upright bass, brushed kit, clarinet, honky-tonk upright piano, tambourine. Chalk
  scrapes and M1 Baz's bell as percussion.
- **Motif:** M2 Home, in minor and swung, as the alley's own tune. Nobody says so until the finale. M5 Name in chalk on
  every nickname.
- **Mixes:** the Back Alley tab and alley scenes get the full band at a distance. Regular seats get the duel mix. Seat 4
  and encores get a louder, faster mix.
- **Table colours:** **Dumpster Row** ("Street stakes!"): the most ragged mix, bin-lid and can percussion. **The
  Basement** ("Dryers thump through the ceiling"): muffled and close, the dryer thump as the kick drum. **The Black
  Market** ("a row of hatchbacks with their boots open under a blue tarp"): rain on the tarp, a touch of synth for its
  2015 to 2019 decks.
- **Rain** belongs to the Black Market, not to the whole alley. Today the rain bed plays under every alley screen
  (audit 1.2).
- **Differs from Home:** outdoors, minor, swung, loud. The same bones.
- **Never:** crime or sleaze, or dangerous. "SPARES ONLY." It's mischief.

**Orvel's Table (should)**
- **Mood:** high stakes, polite menace under the brightest bulb.
- **Tempo feel:** a tango, precise and stalking.
- **Colours:** accordion or bandoneon in its low range, pizzicato strings, piano, a pen nib and a ledger as percussion.
- **Motif:** Home's first bar, in minor, as the tango's opening, because "Your Gus set this table up in 2004. He folded
  it in 2005, after one bad night." (orvel-table).
- **"THE HOUSE IS DOWN!" cue** (orvel-table-clear): the tango stops on one held chord as Orvel stands "for the first time
  all night", then M1 rung "with both hands": two bells.
- **Differs from the alley:** no swing, no crowd, one table. The rest of the alley band goes quiet.
- **Never:** a villain. "A good investment, as always."

**Nyx's Table (should)**
- **Mood:** reverent, hushed, a lantern on a nail.
- **Tempo feel:** very slow, a heartbeat at rest.
- **Colours:** bowed glass or a soft low flute, a reed-organ drone, a muted low M1 bell. The alley band drops out.
- **Motif:** M1, muted. "Old words don't end when they lose. They wait for someone who'll read them properly."
  (nyx-table-clear).
- **Closing:** "Nyx turns the lantern down a notch." The theme fades on one note. Then alley-closing's Lamplight takes
  over: "Two in the morning."
- **Differs from Ilse:** Ilse is ceremony. Nyx is keeping.
- **Never:** a graveyard horror cue. She keeps the old cards company.

### 5.10 The Borrowed Road and its last stop (should)

**The Road**
- **Mood:** summer road trip, sunny, a bit ramshackle. "It runs. ...Mostly."
- **Tempo feel:** a bouncing travel groove.
- **Colours:** acoustic guitar strum, harmonica, light banjo or ukulele. Bus rattle and indicator ticks as percussion.
- **Motif:** M7 Held on harmonica, its note still missing, threaded through postcards.
- **Duel mix:** stops 1 to 5. House champions get their town signature (section 6) and their own sting.
- **Postcards:** solo harmonica and guitar, the motif closer. They turn tender from postcard 3 on ("I had a deck once.
  My own.").
- **Mabel's stand:** the Road theme at stand volume, with a pin-on-cork tick. "Thirty years of tours, dear."
- **Never:** a wistful ballad all the time. Kit is cheerful.

**Kit at the end of the line**
- **Mood:** the friend across the table, finally serious. "Every road you didn't take ends here."
- **Tempo feel:** the Road slowed, in minor.
- **Colours:** harmonica forward, a darker bass, the bus engine idling.
- **Motif:** M7 Held, still missing its note.
- **Rank 10** ("Kit plays two decks in one sitting"): the second deck adds a layer. On the first Rank 10 clear the
  postcard is "a decklist, forty lines in Kit's handwriting" (postcard-10), and M7's note is played.
- **Never:** a boss theme. Kit is never the enemy.

### 5.11 The Weekend Cup and the Midnight Open finals (should)

**The Weekend Cup**
- **Saturday rounds:** the Table theme in the room's band colour, over a full-room crowd bed. "A full room and a box at
  the counter." (`calendar.txt`)
- **Sunday final (best of 3):** the Table theme's "final" arrangement, with more drive and M5 Name in the lead when you
  take a game. Game 3 adds the crowd hushing between turns.
- **First title:** Ceremony, small. "I'll write it on the wall. In pencil, till you do it twice." (weekendwin). Later
  titles get the crown results stinger.
- **Never:** as big as a band crown. It's weekly glory.

**The Midnight Open final, "Two in the Morning"**
- **Mood:** late, loud, everybody still here at 2 a.m.
- **Tempo feel:** the alley groove pushed faster, no swing on the drums, swing kept in the accordion.
- **Colours:** the full alley band and a crowd chant (stamps and claps, no words). A gust of wind for Ilara Gale, the
  defender ("The wind's been at my back all season.").
- **Motif:** M5 Name in chalk at the title. Nocturne's motif in the clarinet if she's still in the bracket.
- **The win scene:** "Nocturne leans close and says it. Baz rings the bell right over the last syllable." Nocturne's
  motif plays and M1 lands on its last note, loud. "Sorry! Habit!"
- **Never:** grim. It's the alley's biggest party.

**Nocturne (should)**
- **Mood:** a mystery that enjoys being one. "Out of the dark."
- **Tempo feel:** slow, slinking.
- **Colours:** muted trumpet or clarinet, brushes, a vibraphone shimmer.
- **Motif:** her own short phrase that ends on a question and never resolves. It resolves at the Midnight Open win,
  under the bell, so nobody hears it.
- **Never:** romantic, or a spy parody.

### 5.12 The Time Capsule and Gus at the table (should)

**The Capsule screen and scenes**
- **Mood:** a ritual with a smile, the smell of an old box. "Tape's off. That smell's the year. Open it slow, kid."
- **Colours:** M2 Home on a worn tape: wow and flutter, a little hiss, a music-box doubling. The tape-cut sound (section 6)
  starts it.
- **Pack replay:** today it has no sound (audit 4). Give it the shop's tear and flip, played softer: these packs are old.
- **Capsule complete:** Lamplight carrying Home, untaped at last. "That's the whole secret. Waste not, kid."
- **Never:** sad nostalgia. Every card goes back in the box, and that's the joke.

**Gus at the table** (Rookie Cup match 2, Town Tournament match 1, Capsule round 5)
- **Mood:** walls up, chips away. "Back in my day we didn't attack. We waited." (`old-gus.profile`)
- **Tempo feel:** Home's walk, steady, never speeding up.
- **Colours:** upright piano, bass, brushes, and a ticking clock.
- **Motif:** M2 in full.
- **Defeat ending:** a chuckle in the piano. "Beat the old man fair and square. Don't tell Ines."
- **Never:** a boss theme. He's the man who pours the coffee.

### 5.13 The Champion's Circuit, the Format Library, Every Era and Ines (should)

**The Champion's Circuit**
- **Mood:** "Every regular rebuilt their deck last night." The same tables, sharper.
- **Treatment:** the lap-one themes with a "rebuilt" layer: tighter drums, one added low brass line, slightly faster.
  New stings play M3 from the top step down. The Gauntlet uses Kelda's variation with one extra layer ("I added a
  column for this lap.", `circuits.txt`).
- **Never:** a whole new soundtrack. The familiarity is the point.

**The Format Library**
- **Mood:** morning light through a high window, old sleeves, scholarship, quiet pleasure. "Take your time. I certainly
  will." (`hollis.profile`)
- **Tempo feel:** moderate and even, a reading pace.
- **Colours:** harpsichord (Hollis), string quartet, clarinet. Page turns and the stamp (section 6).
- **Motif:** a fragment of M3, because each binder is a year of the climb. M6 when Ilse is in the room.
- **Duel mix:** each cup takes its year's band colour. The 2005 Goat binder sounds acoustic, the 2025 one sounds Master.
- **Differs from Home:** cooler, more formal, a back room.
- **Never:** stuffy or churchy. Hollis is enjoying himself.

**The Every Era final**
- **Mood:** ceremony, a procession down a long table, "six binders down the long table, from the most worn to the
  newest."
- **Structure:** the Library theme as a slow procession. Each round takes its year's band colour and rises a step. Round
  1 (Ines) carries her counter-melody. Round 6 (the twins) is fast Master. M6 sits in the bed of every round scene.
- **Clear:** "For a moment, nobody in the back room says anything." Silence, then M5 Name, then Hollis's new binder
  over Lamplight.
- **Never:** a boss rush. It's a ceremony.

**Ines**
- **Mood:** patient, precise, sharp with Gus, fond. "Gus has never once counted his own deck."
- **Colours:** shuffle swing, triangle or vibraphone lead over Home's chords.
- **Motif:** a counter-melody written to fit over M2, so Home and Ines play together in the held-card-home scene and in
  Every Era round 2's Scapegoat scene.
- **Never:** a rival theme. She and Gus are a duet.

### 5.14 The finale (part of must: Home, Alley, Bell)

`story.txt` finale, in order:
1. "The shop's back door is propped open, and light falls down the step." Home Late, from above, as if through the door.
2. "Below him the alley goes quiet." The alley band drops to a held chord.
3. Baz: "Tonight he gets one." Chalk scrape. M5 Name in chalk, and Home's tune comes in over the alley's: the first time
   the two play together.
4. "Shop's open tomorrow, kid. Both doors." Both themes resolve.
5. "Somebody rings the bell." M1, the last sound. Let it decay fully.

**Never:** a credits roll. It's a Friday night that goes on.

### 5.15 The Grading Desk (stingers must, loop later)

- **Mood:** precise, clinical but warm, a jeweller's loupe. "Honest wear." (`odile.profile`)
- **Slab stingers:** the case snap (section 6), then a short rising figure whose height matches the grade. 9 is bright.
  **Gem Mint 10** is one pure, long chime with M5's landing chord under it. It should be rare enough to be startling.
- **Crack** (the slab broken back to raw): a dry snap, not a loss sound.
- **Loop (later):** a ticking metronome, celesta, soft pulse. Until then the Workbench plays here.
- **Never:** a casino jingle. Grading is patience, not a jackpot.

### 5.16 Results, packs and the Workbench (must, except Workbench should)

| Result | Shape | Never |
|---|---|---|
| **Quiet (loss)** | Home's last two notes on piano, kind and short. "Nobody takes a card off you for losing, kid." (first-loss) | Sad trombones, mockery, or failure |
| **Win** | M5 Name, short (about 2 s), in the current world's colour | Bigger than a Clear |
| **Standout: FLAWLESS** | Win plus a bright sparkle run | |
| **Standout: COMEBACK** | Win preceded by the hope layer's rising figure | |
| **Clear (ribbon)** | M5 Name in full, with the pushpin on the landing (the alley's chalk on alley clears) | |
| **Crown** (band clears, Every Era, Ladder top) | Full fanfare in the band's colour, plus M3 one step higher than last time | The champion cue: the top step is saved for that |
| **A record** (gold BEST, first feat) | A bell-like sparkle on top of whatever plays, over M5's last chord | Its own long cue; records pile up |
| **Level up** | A short rising arpeggio | |
| **Nickname promotion** (Upstairs, Curbside, Downstairs, Boots, Midnight) | Chalk scrape, then M5 in chalk | |
| **Road strike, third strike** | A bus horn tap (strike), the engine cutting out (run over) | Harsh |
| **Knocked out of a bracket** | The Bell once, soft, between rounds | |

- **Packs:** the tear, then a flip per card. Commons quiet, then one step up per rarity: Ultra, Secret, Ultimate, Ghost,
  Collector's, Quarter Century, Starlight. Starlight is the only one with M1's bell in it. An opponent's card in a pack
  gets their sting's first note.
- **The Workbench (should):** Home's chords, no tune, soft keys, a light pulse, low dynamics. It must survive 30 minutes
  of deck building. Never elevator music, and never a tune that asks for attention.

---

## 6. Signature sounds for events

Non-musical sounds that belong to one place or event only. The first six are **must**, because the story names them and
the motifs lean on them.

| Sound | Where only | Story reason (quote, file) | Tier |
|---|---|---|---|
| **The shop door bell** | Welcome; the Ilse entrance (slowed, night); First Light (tiny) | "A bell rings as the door swings shut behind you." (welcome) | must |
| **Baz's brass hand bell** | The alley: names, round changes, titles, the finale. The same bell as the door, rung hard by hand | "That bell used to hang over a shop door, Baz." (alley-closing) | must |
| **Pushpin into cork** | Every corkboard scene; Clear results | "Gus stands at the corkboard with a pushpin between his teeth." (every-era-corkboard) | must |
| **Chalk on the board** | Baz's chalkboard: nicknames, brackets, alley clears, the finale | "He writes UPSTAIRS at the bottom of the board and underlines it twice." (alley-baz) | must |
| **The OPEN/CLOSED sign flipping** | Day turn, Close up | "See the sign on the door? It's had a CLOSED side all along." (calendar) | must |
| **The sticking back door** | Entering the alley: a creak and a shoulder-thump. After held-card-home it swings silently, which is the consequence sound | "Kit holds the shop's back door open with one foot. It sticks." (alley-kit); "It doesn't stick." / "Oiled it. Don't read into it." (held-card-home) | must |
| Coffee cup slid across the counter | First loss; Overtime | "Gus pours you a coffee and slides it across the counter." (first-loss) | should |
| The till counting | Late; alley-upstairs | "Later, upstairs. Gus is counting the register." (alley-upstairs) | should |
| Moth's van hatch | Opening the van screen: the broom-handle prop, a wooden knock | "The van's hatch is propped open with a broom handle." (van-first) | should |
| A broken two-note van chime | Once, when the van screen opens. An original two notes, slightly out of tune | An ice-cream van "from a no-name ice-cream company" (`moth.profile`) | should (decision 7) |
| Toploader on a bulldog clip | A card going on or off Moth's rail | "a rail of toploaders on bulldog clips" (van-first) | should |
| Orvel's ledger | Pen nib on a stake lost; the ledger closing on its ribbon at the clear | "Orvel closes the ledger on its ribbon and stands up" (orvel-table-clear) | should |
| Rain on a tarp | The Black Market only | "Tell your chat it's raining!" (black-market) | should |
| Dryers thumping | The Basement only | "Dryers thump through the ceiling." (basement) | should |
| The lantern knob | Nyx's Table open and close | "Nyx turns the lantern down a notch" (nyx-table-clear) | should |
| Hall crowd: erupting, and going quiet | The Gauntlet hall, the champion scene, the Master Tag Cup | "The hall goes quiet when the last Life Points hit zero." (master-tag-clear) | should |
| Binder laid on the long table | Every Era: one soft thump per round | "Hollis lays six binders down the long table" (every-era-rules) | should |
| Hollis's rubber stamp | The Format Master stamp, Library cups | "Win one with a deck you built yourself, and I'll stamp it." (library-opens) | should |
| Box tape cut, box lid shut | Capsule seat start and end | "Pay for a seat, I cut the tape" / "Do close the lid properly." (capsule-unlock, `capsules.txt`) | should |
| Slab case snap | Grading Desk returns | "He sets a slab on the counter" (album-gus-card) | should |
| Ada's binder clip | Ladder top | "Ada takes the binder clip off her deck box and clips it to yours" (ladder-top) | should |
| Kit's bus | Bus tab and stops: door fold and hiss, indicator ticks, a destination-sign crank that sticks | "sign stuck on '9 DEPOT'" (content map 4.1) | should |
| Town signatures (Road) | Under the first bar of each town's champion duel: Wirecross wire hum, Spindleford mill wheel, Glassmere glass chime, Tollgate Ferry ferry horn, Cinder Hollow ember crackle, Fermata Falls waterfall, Orrery Point dome motor, Saltmarsh Reach foghorn, Moonwell night crickets, Gallery Hill brush strokes | Postcards show "a ferry, a quarry, a harbour, a lighthouse" (content map 4.2) | should |
| Turn 40: "Cards down!" | The alley's turn cap: Baz's bell three times, fast | "TURN FORTY! Cards down!" (first-turncap) | should |

Keep the boxing ring bell (Gouki), the clock chime (Lisette) and the kitchen timer (Praline) clearly unlike M1, so the
door bell stays unique.

---

## 7. Not reachable yet: what to reserve

Plan the slot, write nothing now.

| Content | Reserve | Why |
|---|---|---|
| **No Limits table** (the depot) | A theme slot (the data already names `no-limits`, `alley-events.txt`). Brief seed: cold strip-light hum, a long shed's echo, one warm bulb. Baz's bell rings in a new room ("A bell's a bell! It rings anywhere!", nl-first-visit). M7 Held belongs here: cards "put down too young. They don't rest yet." (nl-wall-opens) | The red steel door scene already plays |
| **No Limits Invitational** | A final variation of the depot theme, and an end-chair sting for Junia ("It's still July at my table") and Remy (a DJ: an original turntable-like stutter, no real track) | 16-seat bracket, `ready: no` |
| **The 11 pilots' scenes** (about 22 entrance and beat scenes) | The depot bed; one sting each, built from their handle's object (sunglasses, a nurse's watch, an empty dog lead) | Four are reachable in the Alley Brawl; they use the Alley theme and their sting now |
| **The Ladder's four visitors** | The Library duel mix in the depot's colour, and an "out-of-towner" sting | `ladder.txt` visitors, gated on the Invitational |
| **Trishula Trish, Lab Coat Lyle** | Alley seat-4 mix and the show sting, as the other headliners | `ready: no` |
| **The Regional Season** | A travel and hall space: the Circuit theme in a "away from home" colour, a bigger hall crowd | Not built (`docs/dev/SEASON-SPEC-2026-11-30.md`) |
| **Secrets** | One motif slot: M1 played backwards or with a missing ring, kept for a found secret | Not built (`SECRETS-SPEC-2026-12-01.md`) |
| **Mid-duel expression portraits** (Vera's smug, hurt, desperate) | Three short M4 colourings to match | Art exists, not used in duels |
| **Per-character card backs in duels** | Nothing musical; a card-back flip sound per world at most | Not used yet |

---

## 8. Owner decisions

Recommendation first. Each one changes what gets composed.

1. **Is the alley's tune secretly Gus's?** Recommend **yes**: the alley theme is Home in minor and swung, revealed when
   both play in the finale. It costs a constraint (shared key family and tempo grid) and repays the game's whole "both
   doors" thread. The alternative is an unrelated alley tune, and the finale becomes a plain crossfade.
2. **One bell for the door, Baz, Ilse and the finale?** Recommend **yes**: one bell sound, rung four ways. The story says
   it's the same bell.
3. **Do character themes follow the character into other modes?** Recommend: **only Vera, Ilse, Gus and Kit**. Everyone
   else takes the place's music and keeps their sting. Today any themed character carries their theme onto the Ladder,
   Road and Capsule (audit 2). That would put Orvel's tango on Kit's sunny bus.
4. **Replace the transposed copies?** Recommend **yes**: Vera and Ilse get their own themes (both must). Rhea moves to the
   Tag Cup theme and Seraph to the Advanced theme with a choir lead, until "later".
5. **Band themes now or in the second wave?** Recommend **the second wave (should)**: the seven existing band themes keep
   playing until the new ones land. The must list ships first and fixes the biggest gaps (one menu loop everywhere, the
   tuneless everyday duel).
6. **How does a story scene get its mood?** Recommend: **the place picks the bed, and about 50 scenes carry a mood tag**
   (Lamplight, Ceremony, Threshold, Hush, or a one-off). The engineer decides the mechanism. A `mood:` line in
   `story.txt` would be the data way.
7. **The van's two-note chime?** Recommend **yes**, original and slightly out of tune, once per van visit. Drop it if it
   reads as a jingle.
8. **The champion scene: one-off cue or the loop?** Recommend **a one-off cue** shaped to the scene's lines (5.6),
   synced to lines if the engine allows.
9. **Everyday duel band colours?** Recommend **yes**: seven orchestrations of one Table theme, so even ordinary matches
   age with the climb. The cost is instrument swaps, not new tunes.
10. **Kelda: a variation or her own theme?** Recommend **a variation** of the Gauntlet ("The Last Page"). It keeps the
    four-in-a-row as one piece of music and saves a full theme for the Library or the Road.
11. **The loss result: kind or tense?** Recommend **kind** (Home's last two notes). It matches "Nobody takes a card off you
    for losing, kid." The Gauntlet and Every Era losses get the same, a shade lower.
12. **Day-of-week flavours** (Tournament Day crowd, Quiet Sunday): recommend **later**, as ambience only, after Home's four
    times of day exist.
