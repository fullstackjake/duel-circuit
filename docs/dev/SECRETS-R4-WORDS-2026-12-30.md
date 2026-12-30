# Secrets R4: the words (JAK-60), 2026-12-30

Every player-facing word for the last three secrets and for Old Timers' Night. The mechanics are in
[SECRETS-R4-SPEC-2026-12-30.md](SECRETS-R4-SPEC-2026-12-30.md), and that page wins on conditions, gates and files. The words here
replace its drafts in 2.1, 2.4 and 3.3, and fill every slot of its section 6. Blocks marked "paste" go in as they are.

## 1. The three, at a glance

| Id | Name | Hint: who, where | Scene | Gives |
|---|---|---|---|---|
| `counter-fresh` | Fresh Off the Counter | Gus, the Tournament Pack's page, Saturdays | none | title "Fresh Off the Counter" |
| `all-week` | All Week Long | Gus, `shop.txt` footer, Mondays | none | poster "All Week Long" |
| `old-timers` | Old Timers' Night | Gus, `shop.txt` footer | `gus-old-timers` | the Tag Cup "Old Timers' Night" |

The names are the spec's. Winning the cup adds the scene `old-timers-clear` and a poster (section 5).

## 2. `campaign/accomplishments.txt`

Paste after `by-the-window`, before `trapsmith`.

```
acc: counter-fresh | duel | Fresh Off the Counter
text: On a Saturday, win a Weekend Cup round with a card from the day's pack
need: won mode:weekend tpack
pays: title:counter-fresh
hidden: Gus: A few can't wait, and sit down with a card still warm. | the Tournament Pack's page in the shop, Saturdays
find: few

acc: all-week | duel | All Week Long
text: Win on every day of one week, Monday to Sunday
need: won week.windays>=7
tag: yes
pays: poster:all-week
hidden: Gus: Everybody wins on a Monday. Then the rest of the week turns up. | shop.txt footer
find: curious

acc: old-timers | duel | Old Timers' Night
text: Hear four of the old crowd's stories
need: won found:fortress found:first-page found:four-hours found:throwback
tag: yes
pays: scene:gus-old-timers
hidden: Gus: Ines says I'm out of stories. I'm not. | shop.txt footer
find: few
```

Title (paste after `title: homework`):

```
title: counter-fresh | Fresh Off the Counter
```

Poster (paste after `poster: ryos-night`):

```
poster: all-week | All Week Long | Seven squares, seven stars, Gus's pencil | #1F8A5A
```

## 3. `campaign/shop.txt`

Paste both blocks at the very end of the file, below every footer already there (the `numbered:` rule).

**Plain first: 4 lines, no gate.**

```
# More of any time, so stage R4's two hints below stay at 1 hint line to 4 plain ones.
pool: footer
old-gus: The plant by the door is plastic. Tink waters it anyway. Says it's looking better.
old-gus: Brask inspects every chair before he sits. Table four has never passed.
old-gus: Sorted the bulk bin by color once. Took all winter. Lasted till lunch.
old-gus: Broom leans left. So does the floor. Between the two of them, I sweep a straight line.
```

**Then the two hints.**

```
# Hints for stage R4's secrets (docs/dev/SECRETS-R4-WORDS-2026-12-30.md 3).
pool: footer
hint: all-week
day: mon
old-gus: Everybody wins on a Monday. Then the rest of the week turns up.

pool: footer
hint: old-timers
found: first-page
found: four-hours
old-gus: Ines says I'm out of stories. I'm not. The good ones just take some earning.
```

## 4. `campaign/story.txt`: the two scenes

Paste at the end of the file.

```
# Stage R4 (docs/dev/SECRETS-R4-WORDS-2026-12-30.md 4).
scene: gus-old-timers
when: accomplish:old-timers
old-gus: You've heard the good ones now, kid. So I made some calls.
old-gus: Wren, Hollis, Ines, Brask. Tink's no old timer, but she fixed my register. She gets a chair.
old-gus: Sundays, two against two. Everybody brings the deck they keep at home. I've dusted mine off.
ines: Last time, I kept the score. This time I'm playing.
goat-control: Bring a friend. I'll bring the big thermos.

scene: old-timers-clear
when: cupclear:Old Timers' Night
-: Nobody gets up. Wren tips the last of the thermos into a cup and slides it across to you.
goat-control: Four hours would have been nicer. This will do.
ines: I counted it twice. It's yours.
old-gus: That's one for the stories, kid. You're in it. I'll tell it wrong, and Ines will correct me.
old-gus: Same time next Sunday. That chair's yours now.
```

- `gus-old-timers` can follow any of the four stories' scenes, on any day and at any hour. It says "Sundays", never "this Sunday": the Golden Age Championship may still be uncleared.
- `old-timers-clear` names no hour, and no line suggests a first try. "Same time next Sunday" is an invitation, not a rule: rematches are open any day.

## 5. The cup: `circuits.txt`, `Posters.cs` and the screens

`campaign/circuits.txt` (paste, these two lines only; the rest of the block is the spec's 2.4):

```
tagcup: Old Timers' Night
blurb: Sundays by the window, two against two. The old crowd brings the decks they keep at home. Wren brings the tea.
```

`Camp/Posters.cs`, the three strings of `old-timers` (paste):

```
Title = "Old Timers' Night", Tagline = "Same time next Sunday", Unlock = "Win Old Timers' Night"
```

Screens:

| Where | Words |
|---|---|
| `UI/ShopScreen.cs`, the Tournament Pack's page | `Gus: Most folks take these home. A few can't wait, and sit down with a card still warm.` |
| `UI/CampaignScreen.cs`, day chip tooltip, days won | `Won this week: Mon ✓ · Tue ✓` |
| `UI/CampaignScreen.cs`, day chip tooltip, a hidden cup on today | `Old Timers' Night is on all day: start it before your time runs out` |
| `UI/CampaignState.Secrets.cs`, Found card | `A new Tag Cup, on Sundays: Old Timers' Night` |
| `UI/CampaignState.Secrets.cs`, Scorebook reward word | `Tag Cup` |

- Days won: the fixed part is `Won this week: `, then each day won as its short name, a space and the tick, joined by ` · `.
- The two lines that name the cup should take the name from the data: `{cup} is on all day: start it before your time runs out` and `A new Tag Cup, on Sundays: {cup}`.

## 6. Every slot, with counts

In characters, counted by script. Dialogue is counted without its `speaker: ` key; `hidden:` and the pack page's note include "Gus: ".

| Slot | Words | Limit | Count |
|---|---|---|---|
| Name, `counter-fresh` | Fresh Off the Counter | 32 | 21 |
| Name, `all-week` | All Week Long | 32 | 13 |
| Name, `old-timers` | Old Timers' Night | 32 | 17 |
| `text:`, `counter-fresh` | On a Saturday, win a Weekend Cup round with a card from the day's pack | 70 | 70 |
| `text:`, `all-week` | Win on every day of one week, Monday to Sunday | 70 | 46 |
| `text:`, `old-timers` | Hear four of the old crowd's stories | 70 | 36 |
| `hidden:`, `counter-fresh` | Gus: A few can't wait, and sit down with a card still warm. | 70 | 59 |
| `hidden:`, `all-week` | Gus: Everybody wins on a Monday. Then the rest of the week turns up. | 70 | 68 |
| `hidden:`, `old-timers` | Gus: Ines says I'm out of stories. I'm not. | 70 | 43 |
| Title `counter-fresh` | Fresh Off the Counter | 22 | 21 |
| Poster `all-week`, title | All Week Long | 22 | 13 |
| Poster `all-week`, tagline | Seven squares, seven stars, Gus's pencil | 45 | 40 |
| Plain footer 1, Gus | The plant by the door is plastic. Tink waters it anyway. Says it's looking better. | 110 | 82 |
| Plain footer 2, Gus | Brask inspects every chair before he sits. Table four has never passed. | 110 | 71 |
| Plain footer 3, Gus | Sorted the bulk bin by color once. Took all winter. Lasted till lunch. | 110 | 70 |
| Plain footer 4, Gus | Broom leans left. So does the floor. Between the two of them, I sweep a straight line. | 110 | 86 |
| Footer, `hint: all-week`, Gus | Everybody wins on a Monday. Then the rest of the week turns up. | 110 | 63 |
| Footer, `hint: old-timers`, Gus | Ines says I'm out of stories. I'm not. The good ones just take some earning. | 110 | 76 |
| `gus-old-timers` line 1, Gus | You've heard the good ones now, kid. So I made some calls. | 105 | 58 |
| `gus-old-timers` line 2, Gus | Wren, Hollis, Ines, Brask. Tink's no old timer, but she fixed my register. She gets a chair. | 105 | 92 |
| `gus-old-timers` line 3, Gus | Sundays, two against two. Everybody brings the deck they keep at home. I've dusted mine off. | 105 | 92 |
| `gus-old-timers` line 4, Ines | Last time, I kept the score. This time I'm playing. | 105 | 51 |
| `gus-old-timers` line 5, Wren | Bring a friend. I'll bring the big thermos. | 105 | 43 |
| `old-timers-clear` line 1, narration | Nobody gets up. Wren tips the last of the thermos into a cup and slides it across to you. | 105 | 89 |
| `old-timers-clear` line 2, Wren | Four hours would have been nicer. This will do. | 105 | 47 |
| `old-timers-clear` line 3, Ines | I counted it twice. It's yours. | 105 | 31 |
| `old-timers-clear` line 4, Gus | That's one for the stories, kid. You're in it. I'll tell it wrong, and Ines will correct me. | 105 | 92 |
| `old-timers-clear` line 5, Gus | Same time next Sunday. That chair's yours now. | 105 | 46 |
| Cup name | Old Timers' Night | 24 | 17 |
| Cup `blurb:` | Sundays by the window, two against two. The old crowd brings the decks they keep at home. Wren brings the tea. | 115 | 110 |
| Poster `old-timers`, title | Old Timers' Night | 22 | 17 |
| Poster `old-timers`, tagline | Same time next Sunday | 45 | 21 |
| Poster `old-timers`, unlock line | Win Old Timers' Night | 40 | 21 |
| Pack page note, Gus, with "Gus: " | Gus: Most folks take these home. A few can't wait, and sit down with a card still warm. | 90 | 87 |
| Tooltip, days won | Won this week: Mon ✓ · Tue ✓ | one line | 28; 68 with all seven days |
| Tooltip, cup on all day | Old Timers' Night is on all day: start it before your time runs out | 90 | 67 |
| Found card's cup line | A new Tag Cup, on Sundays: Old Timers' Night | 48 | 44 |
| Scorebook reward word | Tag Cup | 12 | 7 |

## 7. Notes for the builder

What changed from the spec's drafts, and why:

- **`all-week` hint and poster.** The draft asked for the act outright and promised the star, which is the poster's tagline. The hint now has no star; the tagline keeps it.
- **`old-timers` hint.** The draft promised the crowd, which is the reward. This one only says Gus has more to tell. It gives no number.
- **Pack page note.** Shorter, and no longer an instruction. The `hidden:` note drops its first sentence.
- **`text:` of `counter-fresh`.** "A card from the day's pack", not "pulled that day": the check doesn't prove which copy came out today.
- **`text:` of `old-timers`.** "Four of the old crowd's stories": Ines's are stories too, and they aren't needed.
- **"The decks they keep at home"**, not "the decks they never showed you". The secret is kept through New Game+, and in a champion's lap Brask already brings `k9-vanquish-soul` to the Beginner Circuit (`campaign/circuits.txt:57`).

Established facts the lines lean on:

| Line | Fact | Where |
|---|---|---|
| Ines "kept the score" | She came to play in 2005 and stayed to keep score | `campaign/story.txt:2183`, in `gus-2005`, which every finder has seen |
| Tink "fixed my register", "she" | Tink fixed it once; "her pockets" | `campaign/shop.txt:512`; `personalities/tink.profile:14` |
| "Tink's no old timer" | "Young inventor" | `personalities/tink.profile:14` |
| Wren's thermos | "a thermos of tea" | `personalities/goat-control.profile:14` |
| "Four hours would have been nicer" | The four-hour final with Gus | `campaign/story.txt:531`, `:535`, `:2182` |
| "I'll tell it wrong" | "I might tell it right" | `campaign/shop.txt:553` |
| "I counted it twice" | Ines counts everything | `personalities/ines.profile:10`, `:13` |
| Table four | It wobbles | `campaign/shop.txt:515` |
| The bulk bin | Gus's old cat slept in it | `campaign/shop.txt:602` |
| Gus's pencil | He writes the wall in pencil | `campaign/story.txt:2317` |

New small facts, none contradicting a shipped line found by search: a plastic plant by the door, a sloping floor, Wren's "big" thermos.

## 8. What they must not say

The rules of [SECRETS-R3-WORDS-2026-12-30.md](SECRETS-R3-WORDS-2026-12-30.md) section 7 hold. Added for R4:

| Who | Must not say |
|---|---|
| Gus | In these three hints: "Sunday", "the old crowd", how many stories he has, "every day", "star". On the pack's page: "win" or "cup" |
| Anyone at the cup | That they went easy before, or are going easy now |
| Wren, Ines | That the 2005 game is being finished here. It is a different game |

## 9. Not verified

- Nothing was run in the game or the harness. The 1 to 4 count of hints to plain lines is the spec's, not rechecked.
- How the lines look on screen: the blurb on the cup's page, the pack page's note, and the tooltip with seven days won.
- Whether players connect the oblique hints with the acts. No player has read them.
