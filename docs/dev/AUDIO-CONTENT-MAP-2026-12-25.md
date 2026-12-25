# Duel Circuit: content map for the music and sound redesign (2026-12-25)

For a sound designer who has never played. It lists every place, character, boss, mode and event a player meets, with
its mood, so you can decide what gets its own music or sounds. It says nothing about the current audio code: that is
`docs/dev/AUDIO-AUDIT-2026-12-25.md`.

Read from `campaign/*.txt`, `personalities/*.profile`, `art/`, `docs/CAMPAIGN.md`, `docs/PLAYING.md`, the newest hand-off
(`docs/dev/HANDOFF-2026-12-23.md`) and a few Unity screens to confirm entry points. The data wins over the docs. Paths
below are from the repo root; `story.txt` means `campaign/story.txt`.

**The game in one paragraph.** A free, offline, single-player card-duel campaign with original characters. You walk into
Old Gus's card shop, climb 22 circuits in 7 bands (each band a newer era of cards), and become champion at the Tier 0
Gauntlet. Then the post-game opens: Hollis's Format Library in the back room, the Back Alley out the back door at night,
the Champion's Ladder, Kit's bus tour (the Borrowed Road), Gus's Time Capsule, and a harder second lap (the Champion's
Circuit). A week calendar with four parts of the day runs underneath everything. The tone is warm, small-town and
funny, all-ages, with a few quiet, bittersweet threads (lost cards, an old champion who stopped coming in).

**Pace.** The design guess is about 6 duels an hour, so about 10 minutes a duel; a game day is 4 duels, about 40 minutes
(`docs/dev/CALENDAR-CONCEPT-2026-12-01.md`). Session times below are estimates from that, not measurements.

**Not in the game yet** (content exists in data, a player can't reach it): the No Limits table, the No Limits
Invitational and their 11 pilots' scenes, the Ladder's four visitors, two alley headliners (Trishula Trish, Lab Coat
Lyle), the Regional Season, secrets, per-character card backs in duels, mid-duel expression portraits. These are marked
**[not reachable]** below. Plan for them, but don't spend first.

---

## 1. The story arc

Scenes are short (2 to 12 lines), play once, over a backdrop, with portraits. There are about 300 scenes in
`story.txt` (the guide says "over 180" for the main path). Gus, Vera and Hollis carry the main path; Kit, Baz, Moth and
Ilse carry the post-game.

### Main campaign: the climb (22 circuits, 7 bands)

| Act | Circuits | What happens, and the stakes | Big turns | Source |
|---|---|---|---|---|
| 1. The shop (Beginner) | Beginner Circuit, Rookie Cup, Town Tournament, Regional Qualifier | A bell rings, you walk into Gus's shop. Friendly local duels. Vera, the rival, notices you on night one. Stakes are pride and DP. | First loss: Gus pours you a coffee. Ryo's rule: whoever beats you first gets a card. Vera is the Town Tournament final ("I've been waiting for this one since your first night"). Hollis, the professor, is the band's last boss. Gus's chain lessons and bounty board. Card Shop Tag Night (Fridays) teaches tag duels; Kit volunteers as partner. | `circuits.txt`, `story.txt` welcome to tag-night-clear |
| 2. The regional circuit (Novice) | Underdog Open, Trap Masters Cup, Small Engines Invitational | "Bigger tables, bigger decks." Ban lists start to bind (in the history mode). Odd, theatrical opponents: a poet, a machine, a chef. | Hollis hands you Ban Passes. Vera: "the easy wins are over. Good." A masked duelist, Nocturne, starts watching (guest after the band). | `story.txt` novice, novice-tag |
| 3. A different sky (Intermediate) | Synchro Dawn Classic, Xyz and Link Regionals, Link Age Open | Monsters come out of the Extra Deck every turn. Faster, flashier. | Kestrel (Blackwing) greets you: "The Synchro era is a different sky." | `story.txt` intermediate |
| 4. The Golden Age (Advanced) | Golden Age Championship, Control Kings Cup, Hybrid Engines Invitational | Old champions and kings. "From here up... they ask whether you belong at their table." | Shepherd Wren serves tea and a four-hour legend about Gus. The corkboard: a gold-signed card at the top, the Duchess's. Seraph, a traveling pro, unlocks. | `story.txt` advanced, golden-age-clear, advanced-tag-clear |
| 5. Experts (Expert) | Shadows and Storms, Rituals and Fire, The New Wave, Fall Format | "Your turn will not always be yours." Interruption, negation. Then autumn's rogue decks. | Vera: "I lost there twice last year. Go get it for both of us." Fall Format ends at a midnight masquerade (Lunalight). | `story.txt` expert, fall-format |
| 6. The Master League (Master) | Link Wars, Graveyard Kings, Houston 2026, October 2026 | "The Master League is where eras end." Real tournament-topping decks. | Gus tells the Duchess's story: white coat, held the title, stopped coming in. A new ban list goes up on the wall mid-band (format shift). Gus: "Win or lose, kid, the shop's proud of you. ...Win, though." | `story.txt` master, graveyard-kings-clear, october-list |
| 7. The Gauntlet (final) | Tier 0 Gauntlet | Four of the strongest decks back to back. Kelda Amin, the Archivist, is last: "Just the question of whether you belong here." Everyone who taught you is watching. | **Ending:** "The last card resolves, and the hall erupts." Kelda: "...Then you belong here." Your name goes on the corkboard under Gus's, which is under the Duchess's. Gus: "You stopped giving me the chance." | `story.txt` gauntlet, champion, champion-after |

Where the stakes rise: the Regional Qualifier clear (ban lists, regional tables), the Advanced band ("do you belong"),
the Master band ("where eras end"), then the Gauntlet. Each band's last circuit is a "Crown" moment on the results
screen (`docs/CAMPAIGN.md`, results tiers).

### The post-game: four strands that meet at the shop's back step

| Strand | Arc | Ending | Source |
|---|---|---|---|
| **The Format Library** (Hollis, the back room) | 12 cups of famous old formats, one binder per year. Morning light, old sleeves, scholarship. Ines plays Goat and mentions a card she lost in 2005. | **The Every Era final:** after closing, the bell rings and Duchess Ilse stands in the doorway in her white coat. Six rounds down a long table, six years in order, Ines first and the Ryzeal twins last. Win, and Hollis copies your deck into a new binder for this year. Gus moves your name above his, glasses off. | `story.txt` library-opens to every-era-corkboard |
| **Duchess Ilse and the Ladder** | Ilse sits down across from you, one deck at a time. Beat her and she pins her gold card under yours. Vera asks for one last rival rematch and, for once, waits on a trap. The Champion's Ladder: ten rungs, Ilse on the ninth with all four decks in one sitting, and at the top Ada Quill, who plays "this week". | Ada clips her binder clip onto your deck box: "The top. This week, it's yours." Gus: "Your name's at the top of everything I've got, kid. I'm out of board." | `story.txt` ilse-table to ladder-top-home; `ladder.txt` |
| **The Back Alley** (Fridays, after close) | Kit holds the sticking back door open. String lights, crates, chalk, an ice-cream van. Baz the MC names everyone (you are "Upstairs"). You stake DP or a card; win their card. Tables climb from curbside to a basement under a laundromat, a car-boot market under a tarp, the House table (Orvel), and Nyx's lantern. Threads: Vera antes her own captain and buys it back; Ines's lost 2005 card has hung on Moth's rail for 21 years. | Beat Orvel's House: Moth gives you the held card (Ines's Scapegoat). Ines pays the old claim; Gus oils the door. Midnight Open: Nocturne whispers her name. Nyx's Table clear and **alley-closing**: two in the morning, Baz chalks your name biggest, "Upstairs, the light's still on in the shop. Somebody waited up." Then the wall at the far end gets a red steel door (No Limits) **[the table itself is not reachable]**. | `story.txt` alley-rumor to alley-closing, nl-wall-opens |
| **The finale** (once the Library, the alley and the Every Era corkboard are closed) | Gus stands at the top of the back step with his coffee and doesn't come down. | Baz chalks UPSTAIRS above every name: "It was always his." Gus: "Shop's open tomorrow, kid. Both doors." Somebody rings the bell. It used to hang over the shop door. | `story.txt` finale |
| **The Borrowed Road** (Kit's bus) | Kit's summer bus tour: six towns, rented decks, Kit waits at the end of the line. Eleven postcards (one per rank cleared) tell Kit's secret: they lost a card that wasn't really a spare and stopped building decks. | Rank 10's postcard is a decklist: Kit's own deck. Kit brings it to Friday Tag Night: "It's me, in a box." | `story.txt` road-invite, postcard-0..10, kit-own-deck |
| **Gus's Time Capsule** (the back room's bottom shelf) | Gus's sealed second boxes of old years. Open twelve packs, build, play five rounds, the cards go back in the box. | All boxes done: "Go buy a box... Don't open it. That's the whole secret. Waste not, kid." | `story.txt` capsule-unlock, capsule-complete |
| **The Champion's Circuit** (New Game+) | Back at the first table. Every regular rebuilt their deck overnight to beat the champion. Same people, same places, harder decks. | "Nowhere left to pin you, kid. You're already up there." | `story.txt` champions-circuit, ngplus-champion; `circuits.txt` ngplus |

Recurring motifs worth a sound: **the shop bell** (the first line of the game; Ilse at the door; Baz's bell, which "used
to hang over a shop door"), **the corkboard and its pushpin** (every big milestone), **chalk** (Baz's board), **the
sign on the door** (OPEN/CLOSED, the day turning), **the back door that sticks** (until Gus oils it).

---

## 2. Characters

113 character files (`personalities/*.profile`), all with a portrait in `art/portraits/` (113 of 113) and a card back
in `art/card-backs/` (not yet used in duels). Vera also has three expression portraits (`vera_smug`, `vera_hurt`,
`vera_desperate`). Plus 40 nameless alley regulars (`alley-grunt-01..40`). The player has no portrait and no voice.

Every profile has duel barks: an intro, win, lose, and lines for a big summon, a hard hit, taking a hit, and falling to
1,000 LP or less. Those four mid-duel moments are natural sound cues.

Marks: **[BOSS]** a circuit final, cup boss, gate or table closer. **[RIVAL]** recurring rival. **[POST]** post-game only.
"How often" means set appearances; anyone you've beaten can also turn up in the Weekend Cup field, Free Duel and as a
Tag Cup partner, and every circuit match can be replayed for less DP.

### 2.1 The main cast

| Character (id) | Role | Personality, voice | Deck style | Where | How often | Source |
|---|---|---|---|---|---|---|
| Old Gus (`old-gus`), "the Fortress" | Mentor, shopkeeper, home base. Rookie Cup m2, Town Tournament m1. Hosts the Capsule (sits round 5 on Tapes 3-4) | Grizzled, dry, warm. "Waste not, kid." Talks in old-timer one-liners | Stall and burn; old classics. Walls up, chips away | Every shop scene, every part of the day, the corkboard, the Capsule table | **Daily**: present in all four parts of the day; about 80+ scene lines | `old-gus.profile`, `daytime.txt` hours |
| Vera (`vera`), "the Vanguard" **[RIVAL] [BOSS]** | The rival. Town Tournament final, Regional Qualifier m1, Tag Night pair, partner, post-game guest | Brash, competitive, secretly kind. "I run traps. I just never wait for them." Red jacket | Relentless warrior beatdown | From the first scene to the alley, a Road postcard and her final rematch | **Recurring**: 2 circuit matches, 1 Tag Cup pair, 1 guest rematch, 30+ scenes | `vera.profile`, `guests.txt` |
| Professor Hollis (`hollis`), "the Patient" **[BOSS]** | Mentor for the eras and ban lists. Regional Qualifier final (first band boss). Keeper of the Library | Precise, dry, bookish. "Take your time. I certainly will." | Control: waits for the play that matters | Band-change scenes, the Library, Goat and TeleDAD cups, Morning hours | **Recurring**: 1 circuit final, 2 Library matches, Tag Night, Capsule seat | `hollis.profile` |
| Kit (`kit`), "the Shop Regular" **[BOSS]** | Friend and default tag partner from Tag Night. Guide to the alley. Host and final boss of every Borrowed Road run. They/them | Cheerful, self-deprecating, hiding a hurt. "...Mostly." | Borrows your decks; Synchrons; later their own Swordsouls deck | Tag Cups, the alley door, the bus, 11 postcards, Evening hours | **Recurring**: every Road run ends with Kit; partner any time | `kit.profile`, `road.txt` host |
| Ryo (`rookie-ryo`), "the Rookie" **[BOSS]** | The first opponent; Beginner Circuit m1 and final | Eager teen with a notebook. "My first real duel!" | Classic dragons, warriors; swings at everything | Beginner Circuit, Tag Night, Locals crowd, Capsule seat | 2 circuit matches, then cameo | `rookie-ryo.profile` |
| Captain Brask (`brask`) | Early gatekeeper | Loud ex-soldier. "Line up, soldier!" | Warrior charge; Gadgets | Beginner Circuit m2, Rookie Cup m1, Tag Night, Goat Cup, Capsule seat | 3 to 4 | `brask.profile` |
| Tink (`tink`), "the Tinkerer" **[BOSS]** | Rookie Cup final; three Beginner circuits | Cheerful builder. "Want to see the whole machine?" | Gadget search chains, stall-burn | Rookie Cup, Town Tournament, Regional Qualifier, Tag Night, Capsule seat | 4 to 5 | `tink.profile` |
| Ines (`ines`), "Gus's Old Rival" **[BOSS] [POST]** | Guest after the lessons; Goat Cup boss; Every Era round 1 | Patient, precise, sharp with Gus. "Gus has never once counted his own deck." | Goat Control (slow, patient) | Guests, Goat Cup, Every Era, Afternoon hours, the held-card scene | **Recurring** | `ines.profile`, `guests.txt` |
| Duchess Ilse (`ilse`), "the Champion" **[BOSS] [POST]** | The legend at the top of the corkboard. Frames the Every Era final; guest; Ladder rung 9 | Tall, white coat, gold sash; calm, grave, generous. "This table belongs to the years." | Four decks from no year (Synchron, zombies, gadgets, modern); plays tight | Every Era, guest table, the Ladder | 4 guest duels plus a 4-deck sitting | `ilse.profile`, `ladder.txt` |
| Nocturne (`nocturne`), "the Masked Challenger" **[RIVAL] [POST]** | Guest after the Novice band; watches you at Orvel's, the Midnight Open; reveals her name when you win it | Mysterious, theatrical. "You've been climbing. I've been watching." | Trap-heavy control (HAT) | Guests, Orvel's Table scene, Midnight Open field | **Recurring mystery** | `nocturne.profile`, `alley-events.txt` |

### 2.2 Circuit duelists (one row each, in circuit order)

"m3" = match 3; the last match is the final. Tag Cups add a second appearance for many.

| Character (id) | Personality, voice | Deck style | Where (circuit; also) | Mark | Source |
|---|---|---|---|---|---|
| Ribbit Ruiz (`frog-ftk`) | Goofy, shameless. "Frogs don't care." | First-turn-kill loop | Underdog Open m1; Novice Tag; Synchro Peak Cup | | `frog-ftk.profile` |
| Isamu Tokiwa (`six-samurai`) | Stoic clan warrior. "Six blades, one will." | Samurai swarm | Underdog Open m2; Novice Tag; Synchro Peak Cup boss; Every Era round 2; Midnight Open | [BOSS] cup | `six-samurai.profile` |
| Sage Aurelio (`spellbook`) | Prophet, foretells. "I saw this duel coming nights ago." | Spellbook control | Underdog Open m3; Novice Tag; Rabbits & Rulers Cup | | `spellbook.profile` |
| Nerio Malebranche (`burning-abyss`) | Dark poet of the Ninth Circle. "Every poem needs a last canto." | Graveyard-recursion fiends | Underdog Open final; Novice Tag; HAT & Shaddoll Cup | [BOSS] | `burning-abyss.profile` |
| Gage Ironhart (`geargia`) | Gearmaster. "My gears never stop." | Machines | Trap Masters m1; Novice Tag | | `geargia.profile` |
| Emperor Ostrand (`domain-monarch`) | Imperious. "My domain, my rules." | Anti-Extra-Deck control, stall | Trap Masters m2; Nekroz Cup | | `domain-monarch.profile` |
| Jiro Kanemaki (`zoodiac`) | Calm counter of signs. "One little rat becomes a stack of twelve." | Zodiac Xyz stack | Trap Masters m3; ABC Cup | | `zoodiac.profile` |
| Ione Wraith (`altergeist`) | Glitchy hacker-ghost. "My traps are programs." | Trap control | Trap Masters final; Novice Tag; Nocturne's tag partner; Link Dawn Cup | [BOSS] | `altergeist.profile` |
| Juniper Pell (`floowandereeze`) | Gentle bird-keeper. "Mine has wings and a lance." | Birds and dragon-knights | Small Engines m1; Tearlaments Cup | | `floowandereeze.profile` |
| Huginn (`runick-spright`) | Runic raven. "Runes in my hand." | Banish-hybrid | Small Engines m2 | | `runick-spright.profile` |
| Pip Halloran (`purrely`) | Sweet, snacky. "Want a treat?" | Cute cats, big Xyz | Small Engines m3; Kashtira Cup | | `purrely.profile` |
| Chef Praline (`yummy`) | Showy chef. "And for dessert, the chef's special!" | Small Synchros, hand traps | Small Engines final (Novice band boss) | [BOSS] band | `yummy.profile` |
| Damon Vey (`teledad`) | Stage magician. "It's always Dark Armed Dragon." | Fast dragon combo | Synchro Dawn m1; TeleDAD Cup boss | [BOSS] cup | `teledad.profile` |
| Kestrel (`blackwing`) | Cool, aloof. "Feathers fly fast." Herald of the Intermediate band | Bird Synchros | Synchro Dawn m2; Intermediate Tag; TeleDAD Cup | | `blackwing.profile` |
| Solenne (`lightsworn`) | Bright, dawn-mill. "Something bright always comes out." | Self-mill light | Synchro Dawn m3; Intermediate Tag; TeleDAD Cup | | `lightsworn.profile` |
| Ash Hollow (`infernity`) | Empty-handed nihilist. "Lose, and you've got nothing. I recommend nothing." | Empty-hand combo | Synchro Dawn final; Synchro Peak Cup | [BOSS] | `infernity.profile` |
| Bunny Rex (`dino-rabbit`) | Cheeky. "One little rabbit, two dinosaurs." | Xyz control | Xyz and Link m1; Intermediate Tag; Rabbits Cup | | `dino-rabbit.profile` |
| Hornet Vale (`inzektor`) | Buzzing, snappy. "Dragonfly, Hornet, boom." | Insect equip removal | Xyz and Link m2; Intermediate Tag; Rabbits Cup | | `inzektor.profile` |
| Unit QL-1 (`qliphort`) | Robot monotone. "Resistance is inefficient." | Pendulum machines | Xyz and Link m3; HAT Cup | | `qliphort.profile` |
| Coach Gouki (`gouki`) | Wrestling coach, ring announcer. "Ding ding!" "The title belt's on the line." | Wrestler links | Xyz and Link final | [BOSS] | `gouki.profile` |
| Ozzie Quintero (`pendulum-magician`) | Clockmaker's apprentice. "Wind the scales." | Pendulum magicians | Link Age m1 | | `pendulum-magician.profile` |
| Ace Raye (`sky-striker`) | Pilot, full throttle | Fighter-jet control; machines | Link Age m2; Intermediate Tag; Rhea's tag partner; Link Dawn Cup | | `sky-striker.profile` |
| Gazelle Firemane (`salamangreat`) | Phoenix-proud. "I'll just come back stronger." | Fire recursion links | Link Age m3; Intermediate Tag; TOSS Cup | | `salamangreat.profile` |
| White Rabbit Maliss (`maliss`) | Wonderland rabbit. "Down the rabbit hole..." | Cyberse banish | Link Age final (Intermediate band boss); Ryzeal Cup | [BOSS] band | `maliss.profile` |
| Baron Corvus (`chaos-yata`) | Gothic, crow. "Watch you draw nothing. Ever." | Field wipe and lock | Golden Age m1; Goat Cup | | `chaos-yata.profile` |
| Shepherd Wren (`goat-control`) | Unhurried, tea. Herald of the Advanced band; beat Gus in a four-hour final | Goat control | Golden Age m2; Advanced Tag; Afternoon hours | | `goat-control.profile` |
| Fern Vasquez (`plant-synchro`) | Gardener. "Watch them grow." | Plant Synchros | Golden Age m3; Synchro Peak Cup | | `plant-synchro.profile` |
| Ignatia Blaze (`dragon-ruler`) | Fiery, elemental. "They always come back." | Four elemental dragons | Golden Age final; Advanced Tag; Seraph's partner; Rabbits Cup boss | [BOSS] x2 | `dragon-ruler.profile` |
| Trapmaster Hattie (`hat`) | Patient trapper. "Destroy something. Go on. I'll wait." | Traps and holes | Control Kings m1; Advanced Tag; HAT Cup | | `hat.profile` |
| Sir Tobin Ashgrove (`satellarknight`) | Starlit knight | Constellation Xyz | Control Kings m2 | | `satellarknight.profile` |
| Hangar Chief Bea (`abc`) | Hangar foreman. "Easy as that." | Union fusion | Control Kings m3; ABC Cup boss | [BOSS] cup | `abc.profile` |
| King Barrund (`true-draco`) | Seated king. "I won't even stand up." | Floodgate control | Control Kings final; Advanced Tag | [BOSS] | `true-draco.profile` |
| Harpist Celandine (`orcust`) | Dark harpist, music-themed. "A little tune." | Machine loop | Hybrid Engines m1; Advanced Tag; TOSS Cup | | `orcust.profile` |
| Sorrel Kade (`tri-brigade`) | Brigade leader. "The brigade marches together." | Beast links | Hybrid Engines m2; Advanced Tag; Road house champion (Spindleford) | [BOSS] Road | `tri-brigade.profile` |
| Sister Annick (`exosister`) | Nun, dares you. "I dare you." | Anti-graveyard | Hybrid Engines m3; Tearlaments Cup | | `exosister.profile` |
| Abomination Rex (`unchained`) | Self-destructive brute. "Everything I had, I broke to get here." | Self-destroy fiends | Hybrid Engines final (Advanced band boss); Kashtira Cup | [BOSS] band | `unchained.profile` |
| Tock (`wind-up`) | Clockwork. "Tick, tock." | Hand loop | Shadows and Storms m1; Locals regular | | `wind-up.profile` |
| Puppetmistress Nadia (`shaddoll`) | Eerie, strings. Herald of the Expert band | Shadow fusion | Shadows m2; Expert Tag; HAT & Shaddoll Cup boss | [BOSS] cup | `shaddoll.profile` |
| Captain Mae Tolliver (`kozmo`) | Space-fleet captain. "Strap in." | Little pilots, giant ships | Shadows m3; Nekroz & PePe Cup boss; Every Era round 3 | [BOSS] cup | `kozmo.profile` |
| Dottie Larkin (`danger-dark-world`) | Cryptid hunter. "Danger!" "I've never caught anything rare." | Discard fiends | Shadows final; Expert Tag; Link Dawn Cup | [BOSS] | `danger-dark-world.profile` |
| Professor Mica (`adamancipator`) | Rock digger | Rock combo | Rituals and Fire m1; TOSS Cup | | `adamancipator.profile` |
| Commander Alma Sotelo (`drytron`) | Fleet commander, ship logs | Space ritual combo | Rituals m2; Expert Tag; Road house champion (Orrery Point) | [BOSS] Road | `drytron.profile` |
| Mara Venn (`yubel`) | Masochistic. "Attack me. I want you to." | Burn, punishment | Rituals m3; Ryzeal Cup | | `yubel.profile` |
| Kenta Mizorogi (`tenpai-dragon`) | Rush, no brakes. "One turn." | Going-second dragon rush | Rituals final; Expert Tag | [BOSS] | `tenpai-dragon.profile` |
| Teodoro Brasa (`fire-king-snake-eye`) | Fire king. "Destroy my monsters. They love it." | Fire revival | New Wave m1; Expert Tag; Ryzeal Cup boss | [BOSS] cup | `fire-king-snake-eye.profile` |
| Nico and Nina Castell (`ryzeal`) | Twins, finish each other's lines | Rank 4 rush | New Wave m2; Ryzeal Cup champion's table; Every Era last round; Ladder rung 8; Midnight Open | [BOSS] x2 | `ryzeal.profile` |
| Grandmaster Celeste (`angelechy`) | Chess grandmaster. "Every move I make is book." | Synchro control | New Wave m3; Expert Tag; Ladder rung 4; Midnight Open | | `angelechy.profile` |
| Linden (`elfnote`) | Conductor. "Tonight's coda is mine to conduct." | Small notes, Synchro symphony | New Wave final; Road house champion (Fermata Falls) | [BOSS] x2 | `elfnote.profile` |
| Maestra Vellum (`artmage`) | Painter. "Every duel is a canvas." | Art-mage | Fall Format m1; Fall Tag; Road house champion (Gallery Hill, bus stage 4) | [BOSS] Road | `artmage.profile` |
| Ember Kovac (`dracotail`) | Dragon tamer. "Nobody preps for us." | Fast fusion dragons | Fall Format m2; Fall Tag; Road house champion (Cinder Hollow) | [BOSS] Road | `dracotail.profile` |
| Captain Maris Deepwell (`mermail-atlantean`) | Sea captain. "The tide comes in." | Sea monsters | Fall Format m3; Road house champion (Saltmarsh Reach) | [BOSS] Road | `mermail-atlantean.profile` |
| Lisette Morrow (`lunalight`) | Moonlit dancer, masquerade. "Shall we dance?" | Fusion dancers | Fall Format final (Expert band boss); Fall Tag; Road house champion (Moonwell, bus stage 4) | [BOSS] band, Road | `lunalight.profile` |
| Volta Kask (`thunder-dragon`) | Storm caller. "Not while Colossus is on the field." | Thunder dragons, anti-search | Link Wars m1; Link Dawn Cup boss; Every Era round 4; Nyx's Table seat 2; Rhea's deck; Midnight Open | [BOSS] cup | `thunder-dragon.profile` |
| Count Aurum (`eldlich`) | Golden lord, aristocrat. Herald of the Master band | Gold trap control | Link Wars m2; **Gauntlet m1**; Master Tag; TOSS Cup boss; Every Era round 5; Ladder rung 2; Midnight Open | [BOSS] x3 | `eldlich.profile` |
| Torvin Hale (`bystial-dragon-link`) | Lord of banishment. "Banished." | Dragon links | Link Wars m3; Master Tag | | `bystial-dragon-link.profile` |
| Zia Sparks (`spright`) | Hyper, everything's a two | Level 2 links | Link Wars final; Tearlaments Cup | [BOSS] | `spright.profile` |
| Coralie Fenn (`tearlaments`) | Weeping tide. "Send my cards to the Graveyard. Please do." | Graveyard fusion (the top-rated deck) | Graveyard Kings m1; **Gauntlet m3**; Master Tag; Tearlaments Cup boss | [BOSS] x2 | `tearlaments.profile` |
| Pilar Sendra (`kashtira`) | Mountaineer. "The air's thinner from here." | Face-down banish | Graveyard Kings m2; Master Tag; Kashtira Cup boss; Ladder rung 5 (halfway); Midnight Open | [BOSS] cup | `kashtira.profile` |
| Nell Ardent (`snake-eye`) | Fire-snake | One-card combo engine | Graveyard Kings m3; Kashtira Cup | | `snake-eye.profile` |
| Rafael Lezcano (`k9-vanquish-soul`) | Police detective. "The case closes tonight." | Attribute hunters | Graveyard Kings final; **Gauntlet m2** | [BOSS] x2 | `k9-vanquish-soul.profile` |
| Sumire Ishigaki (`mitsurugi`) | Blade, judge. "Judge me fairly." | Ritual steel | Houston m1; Master Tag; Midnight Open | | `mitsurugi.profile` |
| Archmage Halvard (`light-and-darkness`) | Archmage | Light-and-dark ritual | Houston m2; Seraph's deck | | `light-and-darkness.profile` |
| Corin Vasse (`branded-despia`) | Cold fusion tactician. "My Extra Deck is a toolbox." | Branded fusion | Houston final; Master Tag; Ladder rung 6; Midnight Open | [BOSS] | `branded-despia.profile` |
| Jolt (`blitzclique`) | Crew ringleader. "Hits first and asks never." | Aggro | October 2026 m1 | | `blitzclique.profile` |
| Warden Hask (`sacred-beast`) | Warden of three sleeping beasts | Beatdown | October 2026 m2 | | `sacred-beast.profile` |
| Mage Valdris (`dark-magician-chaos-ritual`) | Stage illusionist. "For my next trick..." | Ritual magicians | October m3; Ladder rung 7 | | `dark-magician-chaos-ritual.profile` |
| Sir Lucan Graye (`chaos-ritual`) | Knight with a scroll. "You're the last name on my scroll." Herald of the Gauntlet's list change | Chaos ritual (rated top 2) | October 2026 final (Master band boss); Ada Quill plays his deck | [BOSS] band | `chaos-ritual.profile` |
| Kelda Amin (`ishizu-tearlaments`) | The Archivist, records keeper. "Your turn, my turn, always my turn." | Tier 0 graveyard fusion | **Tier 0 Gauntlet final: the final boss** | [BOSS] final | `ishizu-tearlaments.profile` |

### 2.3 Tag Cup and Library-only duelists

| Character (id) | Personality | Deck | Where | Mark | Source |
|---|---|---|---|---|---|
| Patron Orvel (`power-patron`) | Power broker, ledger in ink. "Every patron has a price." | Power Patron; the House deck | Fall Tag; **Orvel's Table** (one seat, the alley's House); Road house champion (Tollgate Ferry) | [BOSS] x2 | `power-patron.profile` |
| Aurelie (`magistus-fairy-tail`) | Storyteller witch. "Shall I tell you how it ends?" | Fairy-tale spellcasters | Fall Tag only | | `magistus-fairy-tail.profile` |
| Ilara Gale (`radiant-typhoon`) | Sailor, weather. "The typhoon takes it all." | Backrow sweep | Fall Tag; **Midnight Open defending champion** | [RIVAL] alley | `radiant-typhoon.profile` |
| Ringmaster Pepe (`performapal`) | Circus ringmaster. "Step right up!" | Pendulum performers | Nekroz & PePe Cup | | `performapal.profile` |
| Lady Merel (`nekroz`) | Mirror ritualist | Ice rituals | Nekroz Cup; Road house champion (Glassmere) | [BOSS] Road | `nekroz.profile` |
| Agent Helix (`spyral`) | Spy, cover stories. "Your file's on my desk." | Spy combo | ABC to SPYRAL Cup; Road house champion (Wirecross) | [BOSS] Road | `spyral.profile` |

### 2.4 Guests and the Ladder

| Character (id) | Role | Personality | Deck | Where | How often | Source |
|---|---|---|---|---|---|---|
| Rhea (`rhea`) | Tag champion guest (12 tag wins); Ladder rung 1 | Fast, counts your wins. Jacket of patches | Thunder Dragon, with Sky Striker partner | Guests, Ladder | 2 to 3 | `rhea.profile`, `guests.txt` |
| Seraph (`seraph`) | Traveling pro guest (after Advanced); Ladder rung 3 | Violet cloak, wants tea, "one stop, then the next town" | Light and Darkness ritual, Dragon Ruler partner | Guests, Ladder | 2 to 3 | `seraph.profile` |
| Ada Quill (`ladder-top`) **[BOSS] [POST]** | The top of the Champion's Ladder | Grey cardigan, binder clip, plays only this week's list | Chaos Ritual | Ladder rung 10 | 1 (repeatable) | `ladder-top.profile` |

### 2.5 The Back Alley

| Character (id) | Role | Personality | Deck | Where | Mark | Source |
|---|---|---|---|---|---|---|
| Baz "the Bell" Calloway (`baz`) | MC: chalks the board, rings the brass bell, names everyone | Loud, joyful carnival barker. "Chalk it!" | none | Every alley scene, brackets | Host | `baz.profile` |
| Moth (`moth`) | Runs the van, "Under the Counter": the claim rail, the glass shelf | Laconic, ends every deal "As-is." | none | Moth's van; Evening and Late on Fridays | Shopkeeper | `moth.profile`, `van.txt` |
| Odile Varga (`odile`), "the Loupe" | Runs the Grading Desk (Gauge & Gilt); appraises slabs in the alley | Exacting, numbers. "I'm only here for the slabs." | sealed decks in the Capsule only | Grading Desk, Orvel's Table, Capsule seat | Shopkeeper | `odile.profile` |
| Penny (`penny`), "Lucky" | Dumpster Row regular who antes the same Kuriboh every night; once drove the number nine bus | Sweet, superstitious. "The card likes a routine." | Warriors | Dumpster Row | | `penny.profile` |
| Mika (`mika`), "the Meta Queen" | Streams the alley's brackets; Evening hours | Streamer, talks to chat | Synchron, modern | Black Market, Brawl, Evening footers | | `mika.profile` |
| Nyx (`nyx`), "the Gravekeeper" **[BOSS]** | Closer of Nyx's Table; keeps "the old words"; opens the No Limits door | Quiet, solemn. Even Baz uses his inside voice | Zombies; Gravekeeper's Contraband | Nyx's Table seat 4 | [BOSS] table | `nyx.profile`, `alley-events.txt` |
| Yata Mags (`yata-mags`) | Dumpster Row headliner | "Empty hands, everybody. Then the crow." | Hand-wipe combo | Dumpster Row | [BOSS] headliner | `yata-mags.profile` |
| Return Rook (`return-rook`) | Dumpster Row headliner | "I send everything away. Then I bring it home." | Banish-return | Dumpster Row | [BOSS] headliner | `return-rook.profile` |
| Mass Driver Moss (`mass-driver-moss`) | Basement headliner | "I can count to four hundred all night." | Burn loop | The Basement Game | [BOSS] headliner | `mass-driver-moss.profile` |
| Gateway Gwen (`gateway-gwen`) | Basement headliner (in Trishula Trish's slot) | "Three gates. Six samurai." | Samurai | The Basement Game | [BOSS] headliner | `gateway-gwen.profile` |
| Master Plan Marlo (`master-plan-marlo`) | Black Market headliner | "Step one of eleven. You're step twelve." | Spy combo | The Black Market | [BOSS] headliner | `master-plan-marlo.profile` |
| Gumblar Gail (`gumblar-gail`) | Black Market headliner | "Link, link, link, and then your hand." | Link combo | The Black Market | [BOSS] headliner | `gumblar-gail.profile` |
| Trishula Trish (`trishula-trish`) | Basement headliner **[not reachable]** | "Nine stars late." | Plant Synchro | (not seated) | | `alley-events.txt` ready: no |
| Lab Coat Lyle (`scientist-turtle`) | Nyx's third seat **[not reachable]** | "Science is mostly paperwork. And catapults." | Burn | (a regular sits instead) | | `alley-events.txt` ready: no |
| 40 alley regulars (`alley-grunt-01..40`) | Nameless table seats with chalk handles ("Three-Pot Teddy") | crowd | splash decks | every alley table and bracket | crowd | `art/portraits`, `alley-events.txt` handles |

### 2.6 No Limits pilots (out-of-towners)

Four of them **are** reachable: they sit in the Alley Brawl after The Black Market's clear, with their own scenes
(`nl-outoftowners`, `nl-oot-*`). Everything else they do is **[not reachable]** (the No Limits table, the Invitational,
the Ladder visits).

| Character (id) | Handle | Personality | Deck | Reachable where | Source |
|---|---|---|---|---|---|
| Junia Calder (`junia`) | Spoils | Sunglasses at night; "It's still July at my table." Hosts the end chair | Snake-Eye (peak build) | Alley Brawl | `junia.profile` |
| Rue Marchbanks (`rue`) | Lacrima | Night-shift nurse. "Where does it hurt?" Late hours | Fiendsmith Yubel | Alley Brawl, Late footers | `rue.profile` |
| Sasha Penhallow (`sasha`) | Sangen | Overly polite. "After you. Please." | Tenpai Dragon | Alley Brawl | `sasha.profile` |
| Augie Marr (`augie`) | Noroi | Roadie with an empty dog lead | K9 Vanquish Soul | Alley Brawl | `augie.profile` |
| Anselm Quist (`anselm`) | Habakiri | "In my year, nobody touched me." | Ryzeal Mitsurugi | **[not reachable]** | `anselm.profile` |
| Tova Kincaid (`tova`) | Detonator | Paranoid about mirror matches | Ryzeal | **[not reachable]** | `tova.profile` |
| Imogen Starling (`imogen`) | Albion | The understudy, "Tonight I'm the lead." | Branded Despia | **[not reachable]** | `imogen.profile` |
| Remy Okoro (`remy`) | Rotary | DJ. "Your turn, my turn. Same song." | Kewl Tune | **[not reachable]** | `remy.profile` |
| Margo Kessel (`margo`) | Dormouse | IT help desk. "Describe the problem." | Maliss | **[not reachable]** | `margo.profile` |
| Lux Ferrand (`lux`) | Dragoon | "Saturday it won. Monday they took four cards." | Light and Darkness | **[not reachable]** | `lux.profile` |
| Inka Moll (`inka`) | Bookmark | Sketch artist, Morning hours | Toon | **[not reachable]** | `inka.profile` |

### 2.7 The Road

| Character (id) | Role | Personality | Source |
|---|---|---|---|
| Mabel (`mabel`) | Souvenir stand on Kit's bus; sells for Miles | Retired tour guide. "To your left, a duelist." | `mabel.profile`, `road.txt` |

The Road's ten house champions are circuit and Library duelists listed above (Spyral, Tri-Brigade, Nekroz,
Power Patron, Dracotail, Elfnote, Drytron, Mermail Atlantean, Lunalight, Artmage). Each has a bus-scene intro and beat
line in their town (`story.txt` roadchamp-*).

---

## 3. Bosses and climaxes, in the order a player meets them

"Repeatable" = it can be played again after the first clear (for less pay). "One-off" = its story moment plays once.

### 3.1 The circuits (22 finals and the band crowns)

| # | Boss | Where | Stakes | Kind | Source |
|---|---|---|---|---|---|
| 1 | Ryo | Beginner Circuit final | Your first title; Ryo wrote WIN in pen | Repeatable | `circuits.txt` |
| 2 | Tink | Rookie Cup final | The shop's weekly tournament | Repeatable | same |
| 3 | **Vera** (rival) | Town Tournament final | The rival's first stand | Repeatable; first win one-off scene | same, `story.txt` gift-vera |
| 4 | **Hollis** | Regional Qualifier final (**Beginner band crown**) | The regional circuit, ban lists | Repeatable | same |
| 5 | Nerio Malebranche | Underdog Open final | "Tonight, I write yours" | Repeatable | same |
| 6 | Ione Wraith | Trap Masters Cup final | | Repeatable | same |
| 7 | **Chef Praline** | Small Engines Invitational final (**Novice crown**) | | Repeatable | same |
| 8 | Ash Hollow | Synchro Dawn Classic final | "Lose, and you've got nothing" | Repeatable | same |
| 9 | Coach Gouki | Xyz and Link Regionals final | "The title belt's on the line" | Repeatable | same |
| 10 | **White Rabbit Maliss** | Link Age Open final (**Intermediate crown**) | "Last door in Wonderland" | Repeatable | same |
| 11 | Ignatia Blaze | Golden Age Championship final | | Repeatable | same |
| 12 | King Barrund | Control Kings Cup final | "Three kings fell to reach me" | Repeatable | same |
| 13 | **Abomination Rex** | Hybrid Engines Invitational final (**Advanced crown**) | | Repeatable | same |
| 14 | Dottie Larkin | Expert Series: Shadows and Storms final | | Repeatable | same |
| 15 | Kenta Mizorogi | Expert Series: Rituals and Fire final | "Build it big. More for me to break" | Repeatable | same |
| 16 | Linden | Expert Series: The New Wave final | "Tonight's coda is mine to conduct" | Repeatable | same |
| 17 | **Lisette Morrow** | Expert Series: Fall Format final (**Expert crown**) | "Midnight, and the last song" | Repeatable | same |
| 18 | Zia Sparks | Master League: Link Wars final | | Repeatable | same |
| 19 | Rafael Lezcano | Master League: Graveyard Kings final | "The case closes tonight" | Repeatable | same |
| 20 | Corin Vasse | Master League: Houston 2026 final | "Judge me fairly" | Repeatable | same |
| 21 | **Sir Lucan Graye** | Master League: October 2026 final (**Master crown**) | "You're the last name on my scroll" | Repeatable | same |
| 22 | **Kelda Amin** | **Tier 0 Gauntlet**: four in a row (Count Aurum, Rafael Lezcano, Coralie Fenn, Kelda) | Champion. The hall erupts | Final boss; repeatable; the champion scene is one-off | same, `story.txt` champion |

Each circuit final has a pre-duel line (`finalline:`) and its own signature mat (`campaign/mats.txt`); ten of them
have painted mat art in `art/mats/` (Vera, Burning Abyss, Altergeist, Infernity, Gouki, Maliss, Dragon Ruler, True Draco,
Unchained, plus Branded Despia).

### 3.2 Tag Cup finals (7, side branches)

| Cup | Final pair | Opens after | Source |
|---|---|---|---|
| Card Shop Tag Night (Fridays only) | Vera + Hollis | Rookie Cup | `circuits.txt` |
| Novice Tag Cup | Nerio + Ione Wraith | Underdog Open | same |
| Intermediate Tag Cup | Ace Raye + Gazelle Firemane | Synchro Dawn Classic | same |
| Advanced Tag Cup | Harpist Celandine + Sorrel Kade | Golden Age | same |
| Expert Tag Cup | Teodoro Brasa + Grandmaster Celeste | Shadows and Storms | same |
| Fall Format Tag Cup | Ilara Gale + Lisette Morrow | Fall Format | same |
| Master Tag Cup | Sumire Ishigaki + Corin Vasse ("The hall goes quiet") | Graveyard Kings | same, `story.txt` master-tag-clear |

### 3.3 Guests (unlocked by milestones, repeatable)

Ines (after the lessons), Nocturne (Novice band), Rhea (12 tag wins), Seraph (Advanced band), then after the Every Era
final **Duchess Ilse** (four decks, one a duel) and **Vera's rematch** (the rival's last duel). Source: `guests.txt`.

### 3.4 Post-game bosses

| Boss | Where | Stakes | Kind | Source |
|---|---|---|---|---|
| 12 Library cup bosses: Ines, Damon Vey, Isamu Tokiwa, Ignatia Blaze, Puppetmistress Nadia, Captain Mae Tolliver, Hangar Chief Bea, Volta Kask, Count Aurum, Coralie Fenn, Pilar Sendra, Teodoro Brasa | The Format Library, any order | 2,500 DP, a stamp for a self-built clear | Repeatable | `library.txt` |
| The Ryzeal twins | Ryzeal Cup's optional champion's table | Optional extra | Repeatable | `library.txt`, `story.txt` cup-ryzeal-table |
| **The Every Era final**: Ines, Isamu, Mae Tolliver, Volta Kask, Count Aurum, the twins | The long table; Ilse watches | Six rounds back to back, own decks only; 10,000 DP; the corkboard moves | One-off climax (replayable rounds) | `library.txt`, `story.txt` every-era-* |
| Library Locals champion | A cup's 8-player knockout | Prize packs | Repeatable | `story.txt` first-locals |
| **Duchess Ilse** | Guest table | Four decks in order; the gold card moves | Repeatable, scene one-off | `guests.txt` |
| Ilse's rung | Ladder rung 9 | All four decks in one sitting; lose one and restart | Repeatable | `ladder.txt` |
| **Ada Quill** | Ladder top | 5,000 DP, the top poster | Repeatable | `ladder.txt` |
| Six alley headliners | Dumpster Row, Basement, Black Market (seat 4) | Stop their combo for a Combo Breaker poster | Repeatable | `alley-events.txt` |
| **Patron Orvel** | Orvel's Table, one seat | 3,000 DP and one of your cards on the cloth; his slab | Repeatable; "THE HOUSE IS DOWN" one-off | same |
| **Nyx** | Nyx's Table seat 4 | Closes the alley's night | Repeatable; alley-closing one-off | same |
| Alley Brawl final | 8-seat knockout | Contraband packs | Repeatable | same |
| **Midnight Open final** (best of 3; Ilara Gale defends the top seat) | 16-seat knockout, Late only | Baz renames you MIDNIGHT; Nocturne's name | Repeatable | same |
| **Weekend Cup final** (Sunday, best of 3) | Gus's shop, 8 seats | Weekly title, prize packs | Weekly | `weekend.txt` |
| Ten Road house champions | Stop 3 of each Road run, in their town | Miles, a deck | Repeatable | `road.txt` |
| **Kit** | Stop 6 of every Road run (two decks in a row at Rank 10) | The run's clear, a keepsake card per rank | Repeatable | `road.txt` |
| **Gus** at the Capsule | Round 5 on Tapes 3 and 4 | The 5-0 pin on his wall | Repeatable | `capsules.txt` |
| Champion's Circuit finals | All 22 finals again, each with a new champion line (`ngfinalline:`) and a harder deck | Champion lap | Repeatable | `circuits.txt` |
| No Limits end chair (Junia, then Remy); the Invitational | The bus depot | **[not reachable]** | | `alley-events.txt` |

---

## 4. Places

Art on disk: only two story backdrops are pictures (`art/backdrops/shop-floor.png`, `alley.png`); the other 11 are
painted in code (`unity/Assets/Scripts/StoryBackdrops*.cs`). The circuit map has a picture per band in five lights
(`art/map/<band>[-morning|-afternoon|-evening|-late].jpg`). The two themes are the **main street** (navy, wood, lamp gold)
and the **Back Alley** (wet brick, bulbs, neon on signs only).

### 4.1 Story places (13, `src/Ygo.Engine/Campaign/Story.cs` StoryPlaces)

| Place | Mood | Time | Who is there | Source |
|---|---|---|---|---|
| Shop floor (`shop-floor`, art) | Home: warm, busy, coffee, sleeves, shuffling | Any part of the day | Gus always; Vera, Hollis, Kit, Ines, Wren, Mika by the hour | `story.txt`, `daytime.txt` |
| Shop at night (`shop-night`) | Hushed, after closing; the street lamp through the glass | Night | Gus counting the till; Ilse at the door | `story.txt` every-era-final, alley-upstairs, album-gus-card |
| Corkboard, out front (`corkboard`, `corkboard-top`) | Pride, ceremony: pushpins, bracket sheets, the gold-signed card | Day | Gus, Vera, Ilse; Kit's postcards | `story.txt` |
| Back room (`back-room`) | Workroom: one bare bulb, boxes, chalk on the stockroom door | Day | Gus, Hollis, Kit; the Capsule shelf | `story.txt` capsule-* |
| Format Library (`library`) | Scholarly, quiet, morning light through a high window, old sleeves | Morning | Hollis, Ines, Vera, Ladder holders | `story.txt` library-opens |
| Every Era stage (`every-era`) | Ceremonial: one lamp, six binders down a long table, a chair at the end | Night | Ilse, Hollis, the six round bosses | `story.txt` every-era-rules |
| Tournament hall (`hall`) | Big room: banners, rows of hanging lights; erupts at the end | Event | Gauntlet, Master Tag Cup | `story.txt` champion, master-tag-clear |
| The Back Alley (`alley`, art) | Friday-night underground fun: string lights, crates, chalk, a bell, an ice-cream van | Friday, after close | Baz, Kit, Penny, Moth, Mika, Nocturne, Orvel, Nyx | `story.txt` alley-kit |
| The Basement (`basement`) | Cramped, serious; dryers thump through the ceiling | Night | Baz, Kit, Basement regulars | `story.txt` basement |
| Moth's van (`van`) | Shady but cosy: the hatch, a rail of toploaders, one lit glass shelf, AS-IS in cyan | Friday nights | Moth, Odile | `story.txt` van-first, held-card |
| Bus depot (`depot`) | Cold strip lights, boarded pits, one warm bulb over the end chair **[not reachable]** | Night | Junia and the pilots | `story.txt` nl-first-visit |
| Kit's bus (`bus`) | Road-trip, sunny, a bit ramshackle; sign stuck on "9 DEPOT" | Summer days | Kit, Mabel, the house champions | `story.txt` bus-*, roadchamp-* |

### 4.2 Screens and districts the player moves between

| Place | Mood | Who | Source |
|---|---|---|---|
| Circuit map (7 band pictures: Beginner, Novice, Intermediate, Advanced, Expert, Master, Gauntlet) | A climb from the local shop to the top; tinted by the part of the day (pale blue-white morning, none afternoon, warm orange evening, deep blue late) | Each node shows its boss's face | `art/map/`, `daytime.txt` look:, `docs/CAMPAIGN.md` |
| Library tab | Shelf of 12 year binders; the Ladder plaque | Hollis | `library.txt` |
| Back Alley tab (the alley map) | Tables in a row, Baz's chalkboard, Moth's van, the lantern at the far end | Baz, Moth | `alley-events.txt` |
| Dumpster Row | Crates by the bins, "street stakes", oldest contraband | Penny, Yata Mags, Return Rook | `story.txt` dumpster-row |
| The Basement Game | Under the laundromat, "den stakes" | Mass Driver Moss, Gateway Gwen | `story.txt` basement |
| The Black Market | Hatchbacks under a blue tarp, rain, a car-boot sale | Mika, Master Plan Marlo, Gumblar Gail | `story.txt` black-market |
| Orvel's Table | White tablecloth under the brightest bulb, a taped leg, a ledger in ink: high stakes, quiet menace | Orvel, Nocturne, Odile | `story.txt` orvel-table |
| Nyx's Table | One lantern on a nail, a crate of rubber-banded decks: reverent, hushed | Nyx, Volta Kask | `story.txt` nyx-table |
| Kit's bus tab, the route strip, Mabel's stand, the Pilot's Log | Travel, souvenirs, collecting | Kit, Mabel | `road.txt` |
| 12 Road towns: Wirecross, Spindleford, Glassmere, Tollgate Ferry, Cinder Hollow, Fermata Falls, Orrery Point, Saltmarsh Reach, Moonwell, Gallery Hill, Shufflebury, Quarry End | Each a small-town card shop; postcards show rain shelters, a ferry, a quarry, a harbour, a lighthouse, a mill town, an observatory, a swap meet | House champions | `road.txt` town:, champion:; `story.txt` postcards |
| Back room tab (Time Capsule): shelf of taped boxes, the pin wall | Nostalgic, ritual of opening; four boxes ship (2002, 2008, 2017, 2020) | Gus | `capsules.txt` |
| Card Shop (`GUS'S CARDS · FRIDAY · LATE`) | Browsing, anticipation; "TODAY AT GUS'S" deals | Gus (lines by hour) | `shop.txt`, `shop-hours.txt` |
| Grading Desk (Gauge & Gilt) | Precise, clinical; slabs and a notebook of tries | Odile | `docs/CAMPAIGN.md` Grading Desk |
| Moth's van screen (Under the Counter) | Shelf, used & graded, sell | Moth | `van.txt`, `VanScreen.cs` |
| Duel board and mats | The arena: signature mats for finals, era mats for Library cups, brick mats for alley tables | | `mats.txt`, `art/mats/` |
| Title screen and main menu | Rows of cards drifting past, a third in foil; your best card tilting | | `docs/PLAYING.md` main menu |

---

## 5. Modes and events

Tension: 1 = relaxed, 5 = nail-biting. Length is per sitting (estimate at about 10 minutes a duel).

### 5.1 The campaign

| Mode | What the player does | Session | How often | Tension | Source / entry |
|---|---|---|---|---|---|
| Circuits | 3 or 4 duels in order against fixed opponents; clear to open the next | 30-40 min a circuit | The spine of the game: 22 circuits | 2 early, 4 at band finals, 5 at the Gauntlet | `circuits.txt`; Circuits tab |
| Versus screen and coin toss | Opponent's face and deck stars; Scout; pick a deck; call the toss | Seconds | Before every duel | 3 (anticipation) | `docs/PLAYING.md` Who goes first |
| Results screen | Count-up; five tiers: Quiet (loss), Win, Standout (FLAWLESS, COMEBACK), Clear (ribbon), Crown (full-screen, band clears, Every Era, Ladder top) | 3-4.5 s | After every duel | spikes | `docs/CAMPAIGN.md` results |
| Unlock cards | Gifts flip face-down to face-up; level up, tokens, recipe, new circuit, new place | Seconds each | After many duels | 2, small joys | same |
| Story scenes | Read lines over a backdrop | 15-60 s | About 300 in all, once each | varies | `story.txt` |
| Tag Cups | 3 tag duels with a partner (two-versus-two, shared field) | 30-45 min | 7 cups, side branches | 3 | `circuits.txt` tagcup |
| Guests | One-on-one or tag against a named guest | 10 min a duel | 6 guests | 3 to 4 | `guests.txt`; Guests button |
| Gus's Lessons | Three short scripted chain tutorials, plus "your first duel" | 5 min each | Once | 1 | `docs/CAMPAIGN.md` Lessons |
| Bounties | 18 odd jobs, finished inside circuit duels; pay a card | none of its own | Ongoing | 1 | `bounties.txt` |
| Stuck? advice, scouting, loaners | After 3 losses in a row the advice opens; borrow a deck | Seconds | When stuck | the release after frustration | `docs/CAMPAIGN.md` Stuck |
| Recipe Book and Replay Lessons | Browse 82 decks; watch the owner's key turn | 2-5 min | Often | 1 | `RecipeBookScreen.cs` |
| Card Shop and packs | Buy boosters (9 cards), boxes (24 packs), Structure Decks, recipe packs; open them | 1-10 min | Very often | 2, with spikes on rare pulls | `shop.txt`, `docs/CAMPAIGN.md` Card Shop |
| Card Trader | Spend Card Tokens on single cards | 1 min | Often | 1 | `TraderScreen.cs` |
| Grading Desk | Grade, crack, resubmit, sell; hunt a Gem Mint 10 | 1-5 min | Often late game | 2, slab reveal spikes | `GradingDeskScreen.cs` |
| The Album | Pages, sets, spreads, stamps, covers; the cover swings open | 2-20 min | Often | 1, calm | `docs/CAMPAIGN.md` Album |
| Deck editor | Build and tune decks | 5-30 min | Constantly | 1, focus | `docs/PLAYING.md` deck editor |
| Locker | Hang posters and titles | Seconds | Occasional | 1 | `docs/CAMPAIGN.md` Locker |
| Gus's Scorebook | Career numbers, 14 bests, 29 feats, 24 career lines, titles | 1-5 min | Occasional | 1 | `accomplishments.txt`; wallet line or main menu |
| Champion's Circuit (New Game+) | Every circuit again with 18 top decks at full strength | Same as circuits | After the Gauntlet, endless laps | 4 throughout | `circuits.txt` ngplus |

### 5.2 The week and the day

| Event | What happens | Session | How often | Tension | Source |
|---|---|---|---|---|---|
| The week calendar | Seven named days: List Day, Throwback Tuesday, Trade Night, Scouting Night, Tag Night (Fri), Tournament Day (Sat), Quiet Sunday. 4 time a day, 1 per duel | A day is about 40 min | Always on after the first day | 1 | `calendar.txt` |
| Day turn | The sign flips to CLOSED, then the new day; "Since you were last here: 3 days went by" | Seconds | Every 4 duels | 1, a ritual beat | `docs/CAMPAIGN.md` How a day passes |
| Close up | End the day early | Seconds | Optional | 1 | same |
| Parts of the day | Morning, Afternoon, Evening, Late; the map's light and who is in change; Gus has a line for each | | 4 times a day | 1 | `daytime.txt`, `shop-hours.txt` slotturn |
| First Light | The day's first single duel in the Morning: you call the toss, no coin ("FIRST LIGHT") | | Once a day | 1, a fresh start | `docs/CAMPAIGN.md` First Light |
| Last call (Late) | One discount deal a day: one short, box end, an unmarked bag, a binder page, the last Tournament Pack (Sat) | Seconds | Once a day | 2 (a bargain) | `daytime.txt` lastcall:, `shop-hours.txt` |
| Overtime (Late) | Buy one more unit of time; "Late · overtime"; "the coffee's cold" | Seconds | Once a day, optional | 1 | `daytime.txt` overtime: |
| Gus's Pick, the Saturday Tournament Pack | A daily 15% set; Tournament Packs on Saturdays | Seconds | Daily, weekly | 1 | `calendar.txt` pick: |
| Card Shop Tag Night | Tag Night starts only on Fridays | 30-45 min | Weekly | 3 | `calendar.txt` event: tag-night |
| Daily and weekly challenges | One daily (Friday Lights pays double), five weeklies, paid after enough duels | none of its own | Daily, weekly | 1 to 2 | `accomplishments.txt` day/week |
| **The Weekend Cup** | Swiss: 3 rounds on Saturday, top four on Sunday (semi bo1, final bo3); 8 seats; one entry a week; rooms by band and the Library | Sat about 30 min, Sun 20-40 min | Every weekend after the Rookie Cup | 3 Saturday, 4 to 5 Sunday final | `weekend.txt`, `WeekendScreen.cs` |

### 5.3 The post-game

| Mode | What the player does | Session | How often | Tension | Source / entry |
|---|---|---|---|---|---|
| **The Format Library** | 12 cups, each under its old ban list and card pool; 4 matches | 40 min a cup (3 time) | 12 cups, replayable | 3 | `library.txt`; Library tab |
| Library Locals | 8-player knockout under one cup's rules | 30 min (2 time) | Repeatable | 3 to 4 (one loss and you're out) | `story.txt` first-locals |
| **The Every Era final** | Six rounds, six formats, own decks only | 60+ min, the whole day | Once (rounds replayable) | 5 | `library.txt` final |
| **The Champion's Ladder** | 10 rungs, one duel each; Ilse's rung is four duels in one sitting; never fall | 10 min a rung, 40 for Ilse | Once to the top, repeatable | 4, Ilse and Ada 5 | `ladder.txt`; plaque on the Library shelf |
| **The Back Alley tables** | Ante DP or a card; win your opponent's card; 4 seats a night (Orvel's: 1); turn cap 40; Encore | 40 min a table | Five tables open in turn; replayable | 3 to 4; Orvel's 5 (a real card at risk) | `alley-events.txt`, `alley.txt`; Back Alley tab |
| Moth's van | Shelf of banned slabs, used cards, the claim rail (a lost card hangs 5 duels) | 2-5 min | Whenever | 2; the rail is a ticking clock | `van.txt` |
| Alley Brawl | 8-seat knockout, 1,000 to enter; out-of-towners after The Black Market | 30 min (2 time) | Repeatable | 4 | `alley-events.txt` bracket |
| **Midnight Open** | 16-seat knockout, final best of 3; new entries Late only | Up to 6 duels, about 60 min | Repeatable, Late | 5 | same; `daytime.txt` slot-event |
| No Limits table, No Limits Invitational | Three of anything, no list, the pilots' banned peak decks | **[not reachable]**: "Coming soon" | | | `alley-events.txt` ready: no |
| **The Borrowed Road** | Six stops on rented decks; pick forks, swap decks, take boons; 3 strikes; Kit at the end; 11 ranks; a weekly poster theme (Speed Week, Trap Night, Graveyard Shift...) | 6-8 duels, the whole day, 60-80 min | Repeatable, endless | 3 rising to 5 at Kit; Rank 10 is the hardest | `road.txt`; Kit's bus tab |
| Mabel's stand, bus restoration | Spend Miles on pins, card backs, mat tints, frames; restore the bus in 5 DP stages | Minutes | Occasional | 1 | `road.txt` souvenir:, bus: |
| **Gus's Time Capsule** (the sealed mode) | Open 12 packs from an old box, build a 40-card deck from the pile, play 5 rounds; the cards go back. Tapes 0-4; Gus sits round 5 on Tapes 3-4. A 5-0 pins your list on his wall | About 50 min a sitting | Repeatable; four boxes | 3, rising in round 5 | `capsules.txt`; Back room tab |

### 5.4 Outside the campaign

| Mode | What | Session | Tension | Source |
|---|---|---|---|---|
| Free Duel | Any deck against any unlocked duelist, or watch two CPUs | Any | 2 | `docs/PLAYING.md` Free Duel |
| Tag Duel (menu) | Set up any four seats | Any | 2 | same, Tag duels |
| Deck Editor (menu) | Build with every card | Any | 1 | same |
| Replays | Watch, keep, share; the Moments list jumps to big hits and chains | Any | 1 to 2 | same, Replays |
| Settings, Import Cards, About | Menus | Short | 0 | same |

Not built: the Regional Season, secrets (`docs/dev/SEASON-SPEC-2026-11-30.md`, `SECRETS-SPEC-2026-12-01.md`).

---

## 6. Rare and special moments

### 6.1 One-time story moments (in rough order)

| Moment | Why it lands | Source |
|---|---|---|
| The shop bell, the first scene | The game's first sound in the story; "card sleeves, coffee, and the clack of shuffling" | `story.txt` welcome |
| First loss: Gus's coffee | Comfort, not punishment | first-loss |
| First rival gift: a card from the person who just lost | Arrives face down, turns over | gift-*, `docs/CAMPAIGN.md` unlock cards |
| Vera falls at the Town Tournament | The rival's first defeat | gift-vera |
| New era and ban list announced at each band | Hollis reads the list; a printout goes on the wall (October) | novice, october-list |
| The Duchess's gold-signed card | Planted at the Advanced Tag Cup, told at Graveyard Kings | advanced-tag-clear, graveyard-kings-clear |
| **Becoming champion** | "The hall erupts." Your name on the corkboard | champion |
| Library opens ("The next morning") | Quiet after the climax | library-opens |
| **Ilse at the door after closing** | The legend walks in; Vera: "...Oh. That Ilse." | every-era-final |
| Every Era clear: a new binder for this year, your name moved above Gus's | The Library's ending | every-era-clear, every-era-corkboard |
| Ilse pins her card under yours | Passing the torch | gift-ilse |
| Vera's last rematch: she waits on a trap | The rival's arc closes ("just your friend who hits hard") | vera-rematch-beat |
| Ladder top: Ada's binder clip | "This week, it's yours" | ladder-top |
| First night in the alley: Baz chalks UPSTAIRS | Your first nickname | alley-baz |
| First ante win, first stake lost | Winning someone's actual card | first-ante-win, first-stake-lost |
| Vera antes her captain and buys him back ("HALF-AGAIN! Chalk it!") | Comic | vera-ante |
| A lost card on Moth's rail; a card gone for good ("between binders now") | Real loss | orvel-first-loss, first-railgone |
| "THE HOUSE IS DOWN!" | Orvel stands up for the first time all night | orvel-table-clear |
| **The held card**: Ines's 2005 Scapegoat, 21 years on the rail; Ines and Gus; the door oiled | The game's most emotional thread | held-card, held-card-home |
| Penny's Kuriboh changes hands after eleven years | "Somebody check the sky!" | penny-lost |
| Turn 40 ("Cards down!"), lost before your first turn, Encore | Alley rule stingers | first-turncap, first-firstturn, first-encore |
| Midnight Open win: Nocturne says her name; Baz rings the bell over it | Mystery solved, joke | midnight-open-win |
| Nyx's Table clear, alley-closing at 2 a.m.: "Somebody waited up" | Quiet close of the night | nyx-table-clear, alley-closing |
| The wall opens: a red steel door | Hook for content not yet playable | nl-wall-opens |
| **The finale**: Gus at the top of the step; UPSTAIRS chalked; the bell | The whole game's last word | finale |
| Kit's eleven postcards and Kit's own deck | Slow reveal, then resolution | postcard-0..10, kit-own-deck |
| Bus restored: the photo with every house champion | Completion | bus-5 |
| Capsule: unlock, first 5-0 pinned, all boxes done | "Waste not, kid" | capsule-* |
| Scorebook opened, first trophy poster ("I'll go find a nail") | Gus's ledger | scorebook, scorebook-trophy |
| First Weekend Cup title ("In pencil, till you do it twice") | Weekly glory | weekendwin |
| Champion's Circuit begins: "Every regular rebuilt their deck last night" | The second lap | champions-circuit |
| Album gift, cover scenes, Gus's keepsake (Gaia slab "FROM GUS'S ALBUM", at night) | Collection milestones | album-gift, album-cover-*, album-gus-card |
| Level 10, Level 25 | Small cheers | level-10, level-25 |

### 6.2 Repeatable highs and lows

| Moment | What a player sees | Source |
|---|---|---|
| Rare pulls | Rarest card last; Ultra Rare and up get a spotlight (card lifts, the rest dim, big letters). Rarities with their own shop lines: Ultra, Secret, Ultimate, Ghost, Collector's, Quarter Century, Starlight; pulling an opponent's card, a recipe card, a deck card | `shop.txt` pull:*, `docs/CAMPAIGN.md` Opening a pack |
| Pack tags | NEW, NEW VERSION, 4TH COPY (sold), +n DP | same |
| Box guarantee | Every box has one card of the set's best rarity | same |
| Slab reveal; Gem Mint 10 | Odile's grade comes back; a 10 is a long hunt (1 in 20 to 65 a try) | `docs/CAMPAIGN.md` Grading Desk |
| Album stamps landing | A stamp for each, one chime for the batch | `docs/CAMPAIGN.md` Stamps |
| Results: FLAWLESS, COMEBACK, CLEARED, Crown | The five celebration tiers | `docs/CAMPAIGN.md` results |
| Personal bests (gold BEST tag), first feats, career tiers, titles ("Shop Legend" at 2,500 wins) | Scorebook rewards | `accomplishments.txt` |
| Win streak (On a Roll) and its break | Career line | same |
| Mid-duel: big summon, big hit, taking a hit, falling to 1,000 LP or less | Every opponent has a bark for each | every `.profile` |
| Combo Breaker | Stop a headliner before the payoff: a poster | `story.txt` hl-*-breaker |
| Nickname promotions | Upstairs, Curbside, Downstairs, Boots, Midnight (chalked) | `story.txt` dumpster-row-clear, basement-clear, black-market-clear, midnight-open-win |
| A strike on the Road; the third strike ends the run | Run-ending loss | `road.txt` |
| Locals, Brawl, Midnight knock-outs | One loss and you're out | brackets |
| Capsule 5-0 | Pinned on Gus's wall; a frame keeps it | `capsules.txt` |
| Stuck? after three losses in a row | The help opens | `docs/CAMPAIGN.md` Stuck |
| Defeats that matter | Losing your card at Orvel's; losing it off the rail; a Road run ending; a Gauntlet or Every Era round lost; a Weekend Cup final lost | above |

---

## 7. Shortlist: what most deserves its own music or sounds

From the content alone (I haven't seen the audio code). Ranked.

1. **The shop (Gus's theme) and its day cycle.** Home base, seen every day in four parts of the day; one theme with
   Morning, Afternoon, Evening and Late variations would carry hours of play.
2. **The Tier 0 Gauntlet and Kelda Amin, plus the champion scene.** The main story's climax, four duels in a row, then
   "the hall erupts".
3. **Vera, the rival.** The only character present from the first scene to the last rematch; a motif that can go from
   brash to warm.
4. **The Back Alley at night.** Its own world (brick, bulbs, chalk, Baz's bell), visited every Friday across five tables and
   two brackets; it needs a different sound world from the shop.
5. **Duchess Ilse and the Every Era final.** The legend's entrance at night and the long six-round table; grave and
   ceremonial, reused at her guest table and Ladder rung.
6. **The bell, as a sound.** The game's thread: the shop door's bell on night one, Ilse at the door, Baz's bell that
   "used to hang over a shop door", the finale's last line. One recorded bell, used in both worlds.
7. **Band finals (the six band bosses: Hollis, Chef Praline, White Rabbit Maliss, Abomination Rex, Lisette Morrow, Sir
   Lucan Graye) and a rising set of band themes.** The map climbs through seven eras; music that ages with the band
   would make the climb audible.
8. **The Borrowed Road (Kit's bus).** A travel theme for a long repeatable mode, with a confrontation cue for Kit at the
   end of the line.
9. **Orvel's Table and Nyx's Table.** Two short, distinct cues: high-stakes menace under the brightest bulb, and a hushed
   lantern table where even Baz whispers.
10. **Midnight Open and the Weekend Cup finals.** Repeatable best-of-three finals with a title on the line; a "final"
    layer over the normal duel music.
11. Rare-pull and slab-reveal stingers, tiered by rarity (Ultra up to Starlight; the Gem Mint 10).
12. The Format Library (morning, scholarly) and the Champion's Ladder top (Ada Quill), as the post-game's calm and its
    last climb.
13. Gus's Time Capsule (tape cut, packs opening, Gus at round 5): nostalgia.
14. The Champion's Circuit: a darker or louder arrangement of the circuit music rather than new themes.
15. Small UI rituals with story weight: chalk on the board, the pushpin on the corkboard, the sign flipping to CLOSED,
   Moth's "As-is", the van hatch, the Basement's dryers, rain on the Black Market's tarp.

Hold until playable: No Limits' depot and its Invitational (the data already names a no-limits theme), the pilots,
the Ladder visitors.

---

## Counts

| Item | Count |
|---|---|
| Character files (all with portraits) | 113 (110 who duel, 3 who never duel: Baz, Moth, Mabel; Odile duels only in the Capsule), plus 40 alley faces |
| Circuit bosses (finals) | 22, of which 7 band crowns |
| Bosses and gates in section 3 | 22 circuit finals, 7 Tag Cup finals, 6 guests, 12 Library cup bosses plus the twins' table, the Every Era final, Locals, Ilse's rung, Ada Quill, 6 headliners, Orvel, Nyx, 3 bracket finals (Brawl, Midnight, Weekend Cup), 10 Road house champions, Kit, Gus at the Capsule, the Champion's Circuit: 78 boss seats |
| Places | 13 story places, 16 more screens and districts, 12 Road towns |
| Modes and events | 46 rows in section 5 |
| Special moments | 30 one-time story moments, 15 repeatable kinds |
