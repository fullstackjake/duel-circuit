# Secrets R3: the words (JAK-60), 2026-12-30

Every player-facing word for the ten secrets of stage R3 and for Bryony. The mechanics are in
[SECRETS-R3-SPEC-2026-12-30.md](SECRETS-R3-SPEC-2026-12-30.md), and that page wins on conditions, gates and files. The words
here replace the R3 lines of [SECRETS-SPEC-2026-12-01.md](SECRETS-SPEC-2026-12-01.md) (3.4, 3.5, 4.10, 10.1, 10.2).
Blocks marked "paste" go in as they are.

## 1. The ten, at a glance

| Id | Name | Hint: who, where | New line? | Scene | Gives |
|---|---|---|---|---|---|
| `ring-the-bell` | Ring the Bell | Gus, `shop.txt` footer | yes | `gus-bell` | title "Rang the Bell" |
| `twice-on-purpose` | Twice, On Purpose | Vera, `story.txt` `gus-lessons` | shipped | `vera-twice` | title "On Purpose" |
| `early-delivery` | Early Delivery | Gus, `shop.txt` footer | yes | `bryony-arrives` | the guest Bryony |
| `signed-for` | Signed For | Bryony, `story.txt` `bryony-arrives`, last line | yes | `bryony-signed` | keepsake: Sabersaurus |
| `return-address` | Return Address | Bryony, `bryony.profile` `lose:` | yes | `bryony-postcard` (new) | card back "Parcel Tape" |
| `throwback` | Throwback | Gus, `shop.txt` footer | yes | `gus-throwback` | Album page "The Shoebox" |
| `trade-night` | Trade Night | Kit, `shop.txt` footer | yes | none | card back "Trade Binder" |
| `homework` | Did the Homework | Hollis, `shop.txt` footer | yes | none | title "Did the Homework" |
| `ryos-night` | Ryo's Night | Gus, `shop.txt` footer | yes | `ryos-night` | poster "Ryo's Night" |
| `by-the-window` | By the Window | `calendar.txt` Sunday tooltip; Gus's Sunday `dayturn` | shipped | none | mat tint "Window Seat" |

All ten names and all secret titles are the old spec's. The one changed title is Bryony's own (section 5).

## 2. `campaign/accomplishments.txt`

Each block starts with the entry's id (not a paste line). `text:` is the Scorebook line shown once found. The first half of `hidden:` is the note under it.

```
ring-the-bell
text: Ring the shop's old bell in the alley
hidden: Gus: My old bell's out back with Baz now. | shop.txt footer

twice-on-purpose
text: Pass each of Gus's three lessons twice
hidden: Vera: He made me do those. Twice. ...The second time was on purpose. | story.txt gus-lessons

early-delivery
text: On a Monday, buy Gus's Pick before your first duel
hidden: Gus: Monday's driver gets the first Pick every week. | shop.txt footer

signed-for
text: Beat Bryony on her Monday run
hidden: Bryony: Bottom of the crate, there's one with no address on it. | story.txt bryony-arrives, last line

return-address
text: On a Monday, send a postcard from the Road
hidden: Bryony: Not many postcards come addressed to the driver. | bryony.profile lose

throwback
text: On a Tuesday, win with every card ten years old or more
hidden: Gus: Best deck I saw on a Tuesday had nothing in it under ten years old. | shop.txt footer

trade-night
text: On a Wednesday, win with three rivals' signature cards
hidden: Kit: You can read a deck like a guest book. | shop.txt footer

homework
text: On a Thursday, scout an opponent, then win at the first try
hidden: Hollis: A scouting report is best read before the examination. | shop.txt footer

ryos-night
text: On a Friday, let Ryo land the last hit of a tag win
hidden: Gus: Ryo's been practicing a winning pose for Fridays. | shop.txt footer

by-the-window
text: On a Sunday, beat Gus, Hollis or Wren in 20 turns or more
hidden: Gus: Slow games by the window, and nobody rushes you. | shop.txt dayturn, Sunday
```

Titles and poster (paste):

```
title: rang-the-bell | Rang the Bell
title: on-purpose | On Purpose
title: homework | Did the Homework
poster: ryos-night | Ryo's Night | He got the last hit. He'll tell you. | #F2C14E
```

## 3. `campaign/shop.txt`: hints and plain lines

Paste both blocks at the very end of the file, below every footer already there (the `numbered:` rule).

**Plain first: 24 lines, no gate.**

```
# More of any time, so stage R3's six hints below stay at 1 hint line to 4 plain ones.
pool: footer
old-gus: Fan in the corner's got two speeds. Off, and everybody chase your cards.
old-gus: Brask lines his sleeves up by height. They're all the same height. I let him finish.
old-gus: Somebody built a card house on table two. Nobody's sat there since. We're all very proud.
old-gus: Vera asked for a louder chair. I told her she manages fine with the one she's got.
old-gus: New mop. Old bucket. That's what I call a renovation.
old-gus: Ryo reads his cards out loud before he plays them. All of them. With voices.
old-gus: If it rolls under the case, it belongs to the case now.
old-gus: I tried music in here once. Everybody started shuffling in time. Put me right off.
old-gus: Good sandwich place two doors down. Eat it there. My mats have been through enough.
old-gus: Tink says the lamp over table three hums in B flat. Now I can't not hear it.
old-gus: Sign says no food. I wrote the sign, so I get a biscuit.
old-gus: Tie your shoes, kid. Somebody trips on that mat every week, and it's usually Ryo.
old-gus: Change in the dish is for whoever's short. It's been the same change for years.
old-gus: Had a cat once. She slept in the bulk bin. Sold more bulk that year than any other.
old-gus: Umbrella stand's full, and it hasn't rained all week. Explain that to me.
old-gus: I can hear a nervous shuffle from the back room. Sounds like rain on a tin roof.
old-gus: Those price tags are my handwriting. If you can't tell a one from a seven, it's a seven.
old-gus: Painted the door once. Regulars walked right past it for a week. I painted it back.
old-gus: Radiator takes an hour to warm up in the morning. So do I.
old-gus: Two rules at my tables. Shake hands, and don't lick your fingers.
old-gus: Brought my good chair from home. Haven't sat in it since. You people have.
old-gus: Every deck box rattles different. I know half of you by the rattle.
old-gus: Vera's never once used a coaster. I've got the rings to prove it.
old-gus: I own one good pen. Borrow it and I'll walk you to the table and back.
```

**Then the six hints.**

```
# Hints for stage R3's secrets (docs/dev/SECRETS-R3-WORDS-2026-12-30.md 3).
pool: footer
hint: ring-the-bell
after: finale
old-gus: My old bell's out back with Baz now. Hangs there all day, and not one customer under it.

pool: footer
hint: early-delivery
day: mon
old-gus: Monday's driver gets the first Pick every week. She's in and out before the first shuffle.

pool: footer
hint: throwback
day: tue
band: Intermediate+
old-gus: Best deck I saw on a Tuesday had nothing in it under ten years old. Barely even creaked.

pool: footer
hint: trade-night
day: wed
after: tag-night
kit: You can read a deck like a guest book. A gift from this rival, one from that, one more.

pool: footer
hint: homework
day: thu
hollis: A scouting report is best read before the examination. So few pass at the first sitting.

pool: footer
hint: ryos-night
day: fri
after: tag-night
old-gus: Ryo's been practicing a winning pose for Fridays. Somebody else always ends it first.
```

`band: Intermediate+` on Throwback is new. In 2005 no card is ten years old, and at the 2011 shelf almost none is. At
Intermediate the shop reaches 2015, so 2005 and older counts. Without the gate the hint plays years before anyone could act on it.

**The count.** `--secrets-test` counts, for each band, the footer lines with no gate but a band, against the most hint lines
that can wait at once. It ignores `day:` and `after:` on hints.

| Band | Before, hints : plain | After, hints : plain | Needed (4 x hints) |
|---|---|---|---|
| Beginner | 7 : 32 | 12 : 56 | 48 |
| Novice | 8 : 32 | 13 : 56 | 52 |
| Intermediate and later | 8 : 32 | 14 : 56 | 56 |

It was exactly 1 to 4 and is exactly 1 to 4 again: dropping one plain line fails the test. `alley-voice.txt` gets no hint, so its
4 plain lines to 1 hint don't change.

## 4. `campaign/story.txt`: the scenes

Paste after `ryo-rookie-again`, before the calendar's scene. Trade Night, Did the Homework and By the Window have none, like
R1's Exact Change and R2's Mirror Match.

```
# Stage R3 (docs/dev/SECRETS-R3-WORDS-2026-12-30.md 4).
scene: gus-bell
when: accomplish:ring-the-bell
place: alley
-: The bell rings out across the alley. Upstairs, a chair scrapes and a door opens.
old-gus: Be right with you! ...Huh. Old habit. That bell goes, I look for a customer.
baz: Still mine, Gus! ...Mostly!
old-gus: Keep it. Nice to know it still works on me.

scene: vera-twice
when: accomplish:twice-on-purpose
vera: All three. Again. And nobody made you.
old-gus: That's two of you now. I should print certificates.
vera: Don't.

# Bryony (campaign/guests.txt). The last line of her first scene is the hint for signed-for.
scene: bryony-arrives
when: accomplish:early-delivery
-: A horn sounds twice out front. A tall woman in a rain-faded green jacket backs in with a crate.
bryony: One crate, dry, on time. ...And the first Pick's gone. I get the first Pick. Every week.
old-gus: Kid beat you to it, Bryony. Take it up with them.
bryony: Huh. I'm only here Mondays. Truck's parked, and I carry a deck. Find me a chair.
bryony: Bottom of the crate, there's one with no address on it. Never met anybody to leave it with.

scene: bryony-signed
when: accomplish:signed-for
-: Bryony reaches the bottom of the crate and comes up with one card in a plain sleeve: Sabersaurus.
bryony: No name, no address. It's been round the whole run more times than I have. Yours now.
bryony: Put your name there. ...That's a squiggle. Fine. Everybody's is.

scene: bryony-postcard
when: accomplish:return-address
-: Postcard: a long road, a small bus. On the back, in your handwriting: Bryony, care of Gus's.
bryony: It beat you home. I drove it like it was eggs.
bryony: You even put a return address. Nobody does. I signed for it. First time on that side of the pen.
-: She leaves you the end of a roll of parcel tape. The postcard goes in her top pocket.

scene: gus-throwback
when: accomplish:throwback
old-gus: Not a card in there under ten years old, and it still won. Sit down a minute.
-: Gus reaches under the counter and brings up a shoebox, its lid taped on twice.
old-gus: The one from '04. The folding table's long gone. I kept the box.
old-gus: There's a page for it in your album now. Go easy on the lid.

scene: ryos-night
when: accomplish:ryos-night
rookie-ryo: That was ME! The last hit! On Tag Night! I had a pose and I forgot to DO it!
rookie-ryo: I'm drawing it instead. Two pages. You're in the corner. It's a big corner!
old-gus: He'll be unbearable till Monday. Good for him.
```

`bryony-postcard` is the postcard text, and it is new: the old spec gave Return Address a card back and no words. It needs
`scene:bryony-postcard` added to that entry's `pays:`, after the back. The Scorebook word stays "Card back".

What changed from the old samples, and why:

- `gus-bell`: the sample said "Haven't heard that since it came off the door." The shipped `finale` rings it with Gus standing
  there. The new scene keeps that true.
- `vera-twice`: the sample said "She's never told anyone else that." She says it to you and Gus in `gus-lessons`.
- `bryony-arrives`: "Sign here, and here" is out. `scientist-turtle` already says it in `story.txt`.
- `gus-throwback`: the sample repeated a shipped footer nearly word for word ("one folding table and a shoebox of packs").

## 5. Bryony Tumbrel

**Character note.** Bryony is in her fifties and has driven the Monday delivery run longer than most shops on it have been open.
She talks the way she fills in a slip: load, condition, weather, done. She drops the "I" when she can and never hurries, because she
left early. She jokes by reporting things flatly. She sees everybody for ten minutes a week, so she knows a great many doors and very
few people. Everything she carries is for somebody else; nobody has ever sent her anything. She would not call that sad. She
would say it's not on the sheet. When something touches her, she names a practical detail instead.

**What keeps her apart from the regulars.** Brask gives orders; she gives conditions. Moth says "As-is." to close a sale; she talks
about the road. Tink loves machines; to her the truck is just where she works. Seraph says "stop" and "tour", and the Blackwing courier says
"sign for the win", so Bryony's duel lines use neither. She doesn't say "kid" (Gus), "dear" (Mabel) or "partner" (Kit), and she
uses no exclamation marks.

**`personalities/bryony.profile`** (paste). Seraph's keys and counts, one line each, plus the optional `rematch:` that Vera, also a guest,
has. No `signature:`, so no gift scene. `skill: 1.0` and the deck are the refresh's; the other numbers are the old spec's.

```
# A hidden guest (campaign/guests.txt): drives the Monday delivery truck (docs/dev/SECRETS-R3-SPEC-2026-12-30.md).
name: Bryony Tumbrel
title: the Truck Out Front
aggression: 0.6
caution: 0.4
patience: 0.5
spending: 0.6
skill: 1.0
decks: dinosaurs-rage
intro: Engine's off, hazards are on. That's ten minutes. Cut the deck.
rematch: You again. Good. Hazards are on.
win: On time, nothing broken. Except that, maybe.
lose: Not many postcards come addressed to the driver.
partner: You watch the road. I'll watch the mirrors. Nobody touches the radio.
look: A tall woman in her fifties, rain-faded green jacket with reflective tape, a clipboard, a pencil behind one ear.
ladder: 0   # a guest, not a circuit opponent
summon: Heavy one. Bend your knees.
strike: Left that right on your doorstep.
hit: That's a dent. I'll report it.
danger: Fuel light's on. Still rolling.
```

- `lose:` is Return Address's hint. You first hear it when you beat her, which is when that secret opens. It stays true after
  you've sent one, because she says it after every loss.
- **Title.** "the Courier" became "the Truck Out Front". The Blackwing duelist is already a courier, in his `look:` and in his
  gift scene ("Couriers pay on delivery"). The new one is a place, as Moth's and Mabel's titles are.
- `partner:` is needed: a beaten guest can partner you in the Tag Cups.

**`campaign/guests.txt`** (paste, the `blurb:` only):

```
blurb: Drives the Monday truck. Unloads one crate, then sits down for a duel while the engine cools.
```

## 6. Reward words

| Where | Words | State |
|---|---|---|
| Found card, card back | `A card back for your deck` | shipped |
| Found card, keepsake | `A keepsake: Sabersaurus` | shipped pattern |
| Found card, scene | `Something Bryony wants to tell you` | shipped pattern (the scene's first speaker) |
| Found card, mat tint | `A mat tint for your side of the table` | new |
| Found card, Early Delivery, second line | `A new guest, on Mondays` | new |
| Scorebook row, mat tint | `Mat tint` | new |
| Scorebook row, Early Delivery | `Guest` | new |
| Locker, Backs tab, once a tint is owned | `Card backs for your deck, and tints for your half of the mat.` | new |
| The bell's tooltip | `The shop's old bell` | old spec |
| Bryony's guest row, other days | `Mondays · in 3 days`; `Mondays · tomorrow` | old spec |
| Its hover | `She drives the Monday run. Close up after a duel to move the day on.` | old spec |

`road.txt` names, unchanged: `Parcel Tape`, `Trade Binder`, `Window Seat`.

**`campaign/spreads.txt`, `the-shoebox`** (paste these two lines; title "The Shoebox", curator `old-gus`):

```
note: What was in the shoebox in '04, more or less. Ten cards. Find your own, mine are staying put.
done: Ten for ten. Put the lid back on, kid. Dust gets in.
```

The old `done:` ("near enough. Smells of cardboard") was almost the shipped one of Gus's First Box.

## 7. What they must not say

For everyone, before a secret is found: not the word "secret", "hidden" or "accomplishment"; no secret's name; no count, and no
"another one" or "one left"; no list, page or book still to fill; no reward; no "try", "go and" or "you should" in a hint.
Afterwards they may talk about what you did, never about what is left.

| Who | Must not say |
|---|---|
| Gus | That anyone should ring the bell. That the first Pick is there for the taking. That Ryo wants the last hit. How many lines are in the back of the book |
| Vera | That the lessons count for anything the second time. She only admits she did it |
| Baz | That the bell does anything. It's a bell |
| Kit | "Three", "signature" or "Wednesday" in the guest-book line. That Gus writes such things down |
| Hollis | "First attempt", "Thursday" or "assignment" in the report line. That he is keeping marks |
| Ryo | That you let him have it, before or after. He thinks he earned it |
| Wren | Anything about how long a Sunday game should last. She likes long games every day |
| Ines | Anything here. She has no part in R3; her stories belong to R1 |
| Bryony | "Beat me and...". What the card is, before you win. "Send me one". That Gus's Pick is why she turned up in your guest list |

## 8. Lengths

In characters. "Longest shipped" was measured in the data on 2026-12-30.

| Kind | Longest shipped | Longest here | Hard limit |
|---|---|---|---|
| Footer, hint | 95 | 90 | 110 |
| Footer, plain | 98 | 89 | 110 |
| Secret scene, one line | 100 | 97 | about 105 |
| Secret scene, number of lines | 5 | 5 | |
| Scorebook `text:`, secrets | 62 | 59 | 70 |
| `hidden:` note | 80 | 72 | |
| Title | 19 | 16 | 22 |
| Poster tagline | 44 | 36 | |
| Guest `title:` | 21 | 19 | |
| Guest `intro:` | 88 | 63 | |
| Guest `rematch:` | 45 | 32 | |
| Guest `win:` | 54 | 44 | |
| Guest `lose:` | 56 | 48 | |
| Guest `partner:` | 78 | 69 | |
| Guest `look:` | 121 | 112 | |
| Guest `summon:` | 48 | 27 | |
| Guest `strike:` | 34 | 33 | |
| Guest `hit:` | 37 | 30 | |
| Guest `danger:` | 34 | 31 | |
| Guest blurb | 98 | 93 | |
| Spread note or done | 95 | 93 | about 100 |

## 9. For the spec writer

1. `return-address` pays `back:parcel-tape scene:bryony-postcard`.
2. `throwback`'s hint pool has `band: Intermediate+`.
3. `twice-on-purpose`, `signed-for`, `return-address` and `by-the-window` get no `hint:` pool. `SecretsTest`'s `HintIds` gains the other six.
4. The sixth hint needs all 24 plain lines. If a later stage adds a footer hint, it brings four more.

## 10. Not verified

- Nothing was run in the game or the harness: the counts come from a script that copies `SecretsTest`'s counting rule.
- How the lines look on screen, above all Bryony's title on her plate.
- "Bryony Tumbrel" is new to this repository. It was not checked against real people.

## Owner decisions

Recommendation first.

1. **How plain the hints are.** Oblique, as written: each points at the day and the habit, not the act / the old spec's, which nearly
   give the act away ("Read the report, then win at the first attempt"). Oblique means fewer players find Trade Night and Did the
   Homework unaided.
2. **Bryony's title.** "the Truck Out Front" / "the Courier", as first designed, beside a duelist who is already a courier.
3. **Return Address gets a scene.** Yes: it is the end of Bryony's small story / the card back alone.
4. **Naming Sabersaurus in the scene.** Name it, as Ines's scene names Mystical Elf / "a dinosaur card".
