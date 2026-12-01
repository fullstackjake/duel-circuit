# Kit's own deck (JAK-28): build spec, 2026-11-30

ENDGAME-SPEC section 7, owner decision 10: "After Rank 10, Kit's Tag Cup partner deck becomes Kit's own deck." The
Borrowed Road's postcards already tell it: Kit stopped building decks after losing a card, borrowed everything since, and
on the Rank 10 postcard sends a forty-line decklist of their own ("Next Friday I'm bringing my own"). This build makes
that deck real and brings it to the Tag Cups.

## What the player gets

- After the first clear of **Road Rank 10**, a short scene on the shop floor (`kit-own-deck`, right after `postcard-10`):
  Kit shows the deck and says it is on Kit's deck list in the Tag Cups now.
- In a Tag Cup's partner picker, Kit's deck list gains **Kit's Swordsouls**, after your own decks. With no other deck to
  lend, Kit brings it first (the Synchrons stay behind it as a second choice). Lending Kit one of your decks works as
  before, and a pick you made is kept.
- Kit greets you with a new line beside you when holding it, and Kit's bond line reads "their own deck, one of your
  other decks, or a recipe".
- Three new Kit shop footer lines, after the scene.
- Before Rank 10 nothing changes. No DP moves: no price, no reward, no ledger line.

## The deck

`decks/kit-swordsoul.ydk`, titled "Kit's Swordsouls": Swordsoul and Tenyi Synchros (Kit is still a Synchro player, but
not one card from the old Synchron spares), with the habits from the postcards built in: hand traps held back (3 Ash
Blossom, 3 Effect Veiler, 2 Ghost Belle, Maxx "C", Nibiru), board breakers for going second, and one trap card. Card ids
only, all in the vendored card data with scripts. It is not in the Road's pool (`road.txt` lists its decks by name).

## The rule (`src/Ygo.Engine/Campaign/TagPartners.cs`)

```csharp
public const string KitOwnDeck = "kit-swordsoul";
public const int OwnDeckRank = Road.Ranks - 1;            // 10
public const string OwnDeckLine = "...";                    // Greeting with the own deck
public static bool HasOwnDeck(Profile profile);            // Road.Cleared has 10, or Seen "keepsake:road:10"
```

- `DeckChoices` for Kit: unchanged without `HasOwnDeck`. With it: your decks (as before) then `kit-swordsoul`; with none,
  `kit-swordsoul` then the Synchrons. `DeckFor` is unchanged (your saved pick if still a choice, else the first).
- `Greeting`: `kit-swordsoul` gives `OwnDeckLine`. `Bond`: the Kit text names the own deck once it exists.
- **No new save field.** Both records already exist: `RoadState.Cleared` (the `roadcleared` save line, written for a paid
  or spare-seat clear) and the keepsake's Seen key (always written by `CardUnlocks.GiveKeepsake`). Seen only, like
  `AlbumRoad.IsOpen`: the picker asks on every draw, so no collection scan. Both survive New Game+ (it leaves the Road and
  Seen alone). An old save has neither. A route-code run records no clear, so it gives no deck.
- Kit plays it at Kit's normal partner strength (`TagPartners.Playing`, unchanged). As Kit's own deck it plays as built,
  like any partner's own deck. Deterministic: the choice list is a plain ordered list.

## Files

`decks/kit-swordsoul.ydk` (new), `TagPartners.cs`, `personalities/kit.profile` (comment only), `campaign/story.txt`
(scene `kit-own-deck`), `campaign/shop.txt` (one footer pool), `src/Ygo.Harness/RoadTest.cs` (section 16, break
`kitdeck`), `docs/CAMPAIGN.md`, `docs/dev/TODO.md`. Unity (fix round, below): the own-deck note in the picker, the catch-up on Open, the free-play line
and the QA bot's pick; the picker already lists Kit's choices by deck title (`#title` note).

## How verified

- `--road-test` section "Kit's own deck (JAK-28)": the deck file; before Rank 10 (ranks 0-9 cleared) nothing changes;
  a real Rank 10 clear through `RoadPlay.RecordDuel` with `CardUnlocks` adds the deck and moves no DP but the fare;
  Kit's lines; save and reload keeps the deck and the pick; lending again works; New Game+ keeps it; either record alone
  is enough; a save with no Road data and the real pre-Road save copy (read only) are as before; the scene plays right
  after `postcard-10`. `--break kitdeck` makes the "before" line fail.
- `--campaign-test`, `--deckbuilding-test` (the deck is legal with no limits, round-trips as YDKE), `--texts-check`,
  `--arbitrage`, `python3 tools/check_history_decks.py`.
- Rating: `--rate-anchored decks/kit-swordsoul.ydk` against the frozen pool (`campaign/deck-ratings.txt`).

## Owner decisions

1. **Strength: about 1640 Elo, upper-middle.** (Built.) Near Magistus Fairy Tail (1628), Blitzclique (1619) and Sacred
   Beast (1670): a real help in the Expert and Fall Format Tag Cups, not a carry in the Master Tag Cup (1690-1950). A
   stronger list was possible; the Road's Rank 10 Kit plays 1740-1950 decks, and a partner that wins alone would empty
   the late cups.
2. **With other decks to lend, Kit's default stays your deck; the own deck is offered after them.** (Built, as the
   ticket reads: "offered", and the fallback instead of the Synchrons.) Alternative: put it first, so Kit brings it
   unless you pick otherwise; that matches "I'm bringing my own" more literally but changes the deck Kit brings for
   every save that never picked one.
3. **The Synchrons stay a choice** after Rank 10 when you have no other deck, behind the own deck. (Built: no option
   removed.)
4. **No playbook.** (Built.) The generic CPU searches with Emergence, makes Taia's token, Synchro Summons (Chengying, Mula
   Adhara) and chains its hand traps. Its lines are not optimal; a playbook could add strength, which decision 1 does
   not want.
5. **The deck is a built-in deck,** so it also shows in free play's deck lists, like the Synchrons. (Left.)

## As built (2026-11-30)

- Rating, `--rate-anchored`, 1200 duels each: **1641** (seed 5) and **1639** (seed 6), about +/-15 each; won 57-59%.
  Average 9.2 turns. Every run's calibration printed one miss, mermail-atlantean at -54 (the same in all six runs, and on
  other variants: a pool deck's own drift, not this deck); the other four calibration decks were within 40.
- Six list variants were rated at 600 duels (1585-1649) before this one. One early list had an Extra Deck monster in the
  main deck; `--deckbuilding-test` caught it and the list was fixed and re-rated (the numbers above are the fixed list).
- The footer lines need `after: tag-night` (a `--campaign-test` rule for Kit's lines).

**Review fix round** (one independent review, four findings):
- **Catch-up for a missed scene.** `TagPartners.OwnDeckSceneDue(Profile)` (Kit has the deck, `kit-own-deck` unseen) and
  `OwnDeckEvent` ("roadclear:10"). `CampaignScreen.RoadOnOpen` raises it at the end of an Open when the Road's invite isn't
  due, so a save that cleared Rank 10 before the scene existed, or quit between the postcard and the scene, gets it
  once (with the postcard too, if that was missed). The deck never waits on the scene.
- **Free play.** `Greeting(..., Profile? profile = null)`: the own-deck line only with a profile that has the deck;
  otherwise `kit-swordsoul` is a built-in deck and Kit says the partner line. `DuelController.PartnerQuote` passes the
  campaign profile.
- **The QA bot** (`DuelController.Qa.cs`) never picks `kit-swordsoul` as "one of your own decks" for Kit.
- **The picker** shows "Their own deck: plays as built, whatever the list." for Kit holding `kit-swordsoul` (no Edit button:
  Kit's decks are never edited). Files: `CampaignScreen.cs`, `CampaignScreen.Road.cs`, `DuelController.cs`,
  `DuelController.Qa.cs`, `DuelController.RoadCheck.cs`.
- Tests: `--road-test` adds the free-play line, the catch-up (already-cleared save; quit before the postcard) and is at
  95 checks. `-roadcheck` adds section 23 (3 rows: the catch-up on a real Open, the picker with Kit's deck, the note and
  the bond line, then picking another of Kit's decks); `-tagcheck`'s Kit row also checks `kit-swordsoul` before Rank 10.
  Build `build/qa-kit-deck/Duel Circuit.app`; shots `build/qa-kit-deck/checks/road/out/road-39-kit-own-deck-story.png`
  and `road-40-kit-own-deck-picker.png` (looked at: deck title, note and two-line bond text all inside their boxes).

## Not verified

- No tag duel with Kit holding the deck was played in the app; the rating is one-on-one, not tag.
- The catch-up in the app was checked on the road check's own scratch save, not on a real save that cleared Rank 10
  (none exists yet). Gamepad, Windows and other window sizes than 1280x720 were not run.
- The shop footer lines were not seen in the game.
