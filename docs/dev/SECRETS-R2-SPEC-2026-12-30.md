# Secrets R2: build spec (JAK-60), 2026-12-30

Stage R2 of four: 13 more secrets (counters, decks and looks), card backs a secret opens, and Kit's recipe. It narrows
[SECRETS-REFRESH-2026-12-29.md](SECRETS-REFRESH-2026-12-29.md) ("the refresh") and [SECRETS-SPEC-2026-12-01.md](SECRETS-SPEC-2026-12-01.md)
("the old spec") to what one build needs, on top of [SECRETS-R1-SPEC-2026-12-29.md](SECRETS-R1-SPEC-2026-12-29.md) ("R1"), which has shipped.
Where they differ, this page wins. Where this page and the code differ, the code wins. Line numbers are those of `9c5fd2c`.

Short names: `Camp/` = `src/Ygo.Engine/Campaign/`, `UI/` = `unity/Assets/Scripts/`, `Harness/` = `src/Ygo.Harness/`,
`Acc` = `Camp/Accomplishments.cs`.

## 1. What the player gets

- Thirteen more things to find by playing, 27 in all. Still nothing lists them or says how many there are.
- Some build up over many duels: losses played out, assists in tag duels, wins after choosing to go second, ten wins in a row with one unchanged
  deck. Counting starts when the player installs this version. Nothing is worked out from the past.
- Some are about the deck: a starter or structure deck as sold, a deck close to the opponent's, the deck the save began with.
- Two secrets give a card back for the player's own cards. It appears in the Locker, in a new "Backs" tab that is there once any back is owned.
  The Road's stand never shows a secret back that isn't owned.
- One secret gives Kit's own deck list. It is listed in the Recipe Book under "Gifts", can be borrowed like any unlocked recipe, and its packs cost
  the Master price, 2,500 DP.
- Plays It Out is found on a loss. Its seal and Found card show on the losing results.
- New hints: a small line in the Concede dialog, a line from Odile when a 10 comes back, a line in the deck editor's Save tooltip, three shop
  lines, one from Mika, one from Ryo in New Game+.
- No secret pays DP. An old save loads unchanged, with nothing new found.

Not in R2: the dry-spell nudge (decision D1), tints, screen events, weekday secrets, Bryony, Old Timers' Night.

## 2. The 13 secrets

`need:` and `count:` lines are pasted into the data as they are. Numbers are the old spec's.

| # | id | scope | Name | Condition | pays | find |
|---|---|---|---|---|---|---|
| 2 | `plays-it-out` | career | Plays It Out | `count: career.sinceconcede` `tiers: 15` | `title:plays-it-out` | curious |
| 5 | `first-dragon` | duel | First Dragon | `won boss finisher:sig:rookie-ryo` | `scene:ryos-dragon poster:first-dragon` | curious |
| 6 | `still-starts` | duel | Still Starts | `won finisher:sig:tink lowlp<=1000` | `back:machine-oil` | curious |
| 17 | `no-retreat` | duel | No Retreat | `won vs:brask attacks>=10` | `back:dented-armor` | curious |
| 18 | `lend-a-hand` | career | Lend a Hand | `count: career.assists` `tiers: 5` | `scene:kit-corkboard` | most |
| 19 | `out-of-the-box` | duel | Out of the Box | `won own boxdeck mode:locals,bracket,weekend` | `scene:mika-box title:out-of-the-box` | curious |
| 20 | `mirror` | duel | Mirror Match | `won mirror>=20 seen:tag-night` | `title:mirror` | curious |
| 21 | `gem-finish` | duel | Gem Finish | `won gemfinish` | `scene:odile-gem poster:gem-finish` | few |
| 22 | `top-of-the-deck` | duel | Top of the Deck | `won seen:penny-lost usedorplayed:code:40640057>=1` | `scene:penny-top poster:lucky-common` | curious |
| 23 | `after-you` | career | After You | `count: career.choosesecondwins` `tiers: 10` | `title:after-you` | curious |
| 25 | `whisperer` | duel | Deck Whisperer | `won own deckrun>=10` | `tokens:1` | curious |
| 26 | `kits-binder` | duel | The Bottom of the Binder | `won tag partner:kit partnerduels>=25 seen:kit-own-deck` (`tag: yes`) | `recipe:kit-swordsoul scene:kit-binder` | curious |
| 27 | `rookie-again` | duel | Rookie Again | `ngplus won own vs:rookie-ryo starterdeck` | `scene:ryo-rookie-again poster:where-it-started` | few |

Only `kits-binder` has `tag: yes`; the other duel secrets are one-on-one. Career counters count tag duels where section 2.2 says so.
`seen:tag-night` in Mirror Match is new here (section 2.3, decision D2). Ids are permanent.

### 2.1 The new checks

| Key | Meaning | Source | Edges |
|---|---|---|---|
| `boss` (flag) | the last match of a circuit | new `DuelContext.Boss` | Circuit mode only: no Tag Cup, Locals final or `CareerMode.Final`. A rematch and a champion lap count |
| `boxdeck` (flag) | your main deck is exactly a starter's or structure deck's main | `Facts.BoxMains()` | A multiset of base codes; other art counts as the same card. The Extra and Side Decks aren't compared. An unknown deck is false |
| `starterdeck` (flag) | your main deck is exactly your save's starter's main | `Secrets.StartersOf` (3.2) | No starter known: false. If two editions tie, either counts |
| `gemfinish` (flag) | you own a Slab 10 copy of the finishing card | `profile.Collection.All`, `Facts.BaseCode` | False with no finishing card or `FinisherTheirs`. The slab needn't be the copy in the deck. Read when the duel is counted |
| `ngplus` (flag) | `profile.Cycle >= 1` | `Profile.Cycle` (`:1018`) | |
| `mirror` (number) | cards your main shares with theirs, counting copies | new `DuelContext.TheirMain` | 3 and 2 copies share 2. Either deck unknown: the check fails, whatever the operator. In a tag duel it reads the lead's deck |
| `deckrun` (number) | natural wins in a row with this exact main deck, this one included | 2.2 | A loaner or an unknown deck: 0 |
| `partnerduels` (number) | tag duels with this partner, this one included | `Career.Partners[Partner].duels` | Already kept by shipped saves, so an old save starts with its real number. 0 outside tag |
| `usedorplayed:code:<n><op><k>` | the larger of your plays and your activations of that card | `DuelStats.Plays`, new `DuelStats.Used` | Base codes. A set card is a play; an effect used in the hand is an activation. The opponent's copies never count |

All nine are secret checks: refused on `day` and `week` entries, like R1's (`IsSecretCheck`). As in R1, a duel secret needs a win that ended
`Natural` or `YataLock`, with stats.

### 2.2 The counters

One rule: **only a `Natural` or `YataLock` ending adds to a counter.** A turn-cap win adds nothing and breaks nothing.

| Counter | Adds 1 | Back to 0 | Unchanged |
|---|---|---|---|
| `career.sinceconcede` | a loss you played out, tag included | your own concession | wins, draws, a duel left mid-way (`Left`), a turn-cap loss, a CPU's concession |
| `career.assists` | a tag win with `LastHit > 0 && !YouFinished && !Tally.FinisherTheirs`; any partner | never | a deck-out or special win: nobody landed a hit |
| `career.choosesecondwins` | a win with `ChoseSecond`, one-on-one or tag | never | going second without choosing it; First Light (no coin) |
| `deckrun-<hash>` | a win with your own deck, in any mode, tag included | any counted loss with it: played out, turn cap, conceded or left | draws, turn-cap wins, loaners, duels with other decks |

- **The three totals** are ordinary career totals (`career <key> <n>`). Old saves have none and start at 0. The back-fill never sets them, and
  hidden entries are skipped there already.
- **`deckrun-<hash>`** is a total too: `hash` is `CareerStats.Hash` of the main deck in base codes, the number the deck table already stores. It
  is not in `CareerStats.Keys`, so no data line can name it. The run belongs to the list, not to the deck's name: renaming keeps it, and two
  decks with one list share it. Changing the main deck starts a new run; changing the Extra or Side Deck doesn't.
- **Clean-up.** When a deck's stored hash changes, drop the old hash's total unless another deck in the table still has that hash. So a save
  holds at most one line per deck.
- **A deck left mid-way** is settled with an empty `MainDeck` (`CampaignState.CountLeft`). Use the deck's stored hash to break the run.
- After a card renumber a deck's hash changes. The run starts again, once. Accepted.
- `choosesecondwins` counts a won toss, and the best-of-three loser's choice, as in the old spec.
- A turn-cap loss breaks a deck run. It is a counted loss, and the streak (`Streak`) treats it the same.

### 2.3 Why Mirror Match has a gate

One of the four starters is `classic`, and Rookie Ryo plays `classic` in the first match of the first circuit. Without a gate that player finds
Mirror Match with their first win. `seen:tag-night` is also when its hint can first be heard. The probe found 13 of 2,016 pairs of different
circuit decks sharing 20 cards or more, so after the gate it takes borrowing or copying a deck.

## 3. Parts

A, B and C build at the same time against the stubs (section 4). D1 and D2 follow, side by side. No file is in two parts.

### 3.1 The file table, corrected

| Part | Agent | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose | `Acc`, `Camp/DuelStats.cs`, `Camp/Secrets.cs`, `Camp/CareerStats.cs`, `Camp/RecipeBook.cs`, `Camp/DeckAccess.cs`, `Camp/Road.cs`, `Camp/Souvenirs.cs`, `Camp/Profile.cs` |
| **B** data | general-purpose | `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt`, `campaign/alley-voice.txt`, `campaign/road.txt` |
| **C** harness | general-purpose | `Harness/SecretsTest.cs`, `Harness/Arbitrage.Secrets.cs`, `Harness/CareerTest.cs`, `Harness/RoadTest.cs`, `Harness/ShopTest.cs`, `Harness/AlleyTest.cs` |
| **D1** Unity, duel side | Unity Architect | `UI/DuelController.Career.cs`, `UI/DuelController.Toss.cs`, `UI/BoardView.Concede.cs`, `UI/DeckEditor.Bar.cs` |
| **D2** Unity, screens and check | Unity Architect | `UI/GradingDeskScreen.cs`, `UI/RecipeBookScreen.cs`, `UI/CampaignScreen.cs`, `UI/CampaignState.Secrets.cs`, `UI/CampaignState.Alley.cs`, `UI/DuelController.SecretsCheck.cs` |

No new file in any part, so no new `.meta`.

**What changed from the refresh's R2 table, and why.** Its split had no overlap, but it missed four files and named five that need no edit.

| File | Change | Why |
|---|---|---|
| `Camp/Profile.cs` | added to A | `Circuits` lives there. Kit has no circuit seat, so `RecipeBook` needs a character lookup; and `KeepRecipes` (`:2333`) and the champion mark (`:2824`) must skip gifts |
| `Harness/ShopTest.cs` | added to C | Its Tag Night check (`:940-950`) wants every `after: tag-night` footer to play, with no secrets bound. Mirror Match's hint fails it (seen in a probe) |
| `Harness/AlleyTest.cs` | added to C | `:771` checks `alley-voice.txt` without `isSecret`, so a misspelt hint id would pass |
| `UI/CampaignState.Alley.cs` | added to D2 | Nothing sets `AlleyVoice.SecretFound`, so Mika's hint would never play |
| `Camp/ShopVoice.cs`, `UI/ShopScreen.cs` | dropped | Only the dry spell needed them (D1). The hint gates shipped in R1; the shop sells no recipe packs itself |
| `UI/CampaignScreen.RoadStand.cs` | dropped | It draws `Souvenirs.Catalogue`, which leaves unowned secret backs out (3.2) |
| `UI/DuelController.DevMode.cs` | dropped | The F12 page reads the data and scrolls |

Also no edit: `CampaignScenes.cs` (the seal is drawn on a loss too, `:1334`), `ScorebookScreen.List.cs` (hidden career rows use the found row),
`DuelController.cs`, `DeckEditor.Leave.cs`, `Camp/CardRenumbers.cs`.

### 3.2 Part A: engine

**`Acc`**

```csharp
// DuelContext
public bool Boss;                                             // a circuit's last match (CareerMode.Circuit)
public IReadOnlyList<uint> TheirMain = Array.Empty<uint>();   // the opponent's main, base codes; tag: the lead's; empty: unknown
public bool ChoseSecond;                                      // you were given the choice (toss won, or series loser) and chose second
// AccReward: Kind "back" and "recipe", their id in Id, as poster: does
```

*Parsing.* `Flags` gains `boss boxdeck starterdeck gemfinish ngplus`; the secret context keys gain `mirror deckrun partnerduels`; `usedorplayed:`
is its own form, because `SplitCheck` sees a `:` in the key. Its shape is `usedorplayed:code:<number above 0><op><number>`. Problems: a bad code,
operator or number; any of these on a `day` or `week` entry; `recipe:<deck>` where `RecipeBook.IsGift(deck)` is false; `back:` with an invalid id.
A hidden career entry works in the shipped parser (`hidden:`, `find:`, `count:`, `tiers:`).

*`AfterDuel`.* Let `real = End is Natural or YataLock`.

1. In the deck-table block, when `!context.Loaner`: read the deck's stored hash **before** the line that overwrites it. `now` is the new hash, or
   the stored one when `MainDeck` is empty. If a stored hash is replaced by a different one, do 2.2's clean-up. Then: lost, remove
   `deckrun-<now>`; won and `real`, add 1; else nothing. Skip it all when there is no hash.
2. After the partner table: `sinceconcede`, `assists` (needs `stats`), `choosesecondwins`, by 2.2.
3. `Tiers` skips a hidden entry unless `real`. Give it a `bool secrets` parameter; the back-fill passes false.

Both blocks run before the duel entries are checked, so the tenth win meets `deckrun>=10` itself.

*`Grant`.* `back`: `profile.Road.Souvenirs.Add(r.Id)`; it isn't put on. `recipe`: `RecipeBook.GiveGift(profile, r.Id)`. Neither touches DP or Miles.

**`Camp/DuelStats.cs`**

```csharp
/// <summary>Your activations this duel by base code, from any place.</summary>
public Dictionary<uint, int> Used = new Dictionary<uint, int>();
```

Fill it in `OnChaining` (`:439`) right after the code and its data are known, **before** the monster return at `:450`. Don't add it to `Keys`: every key
there goes into the day's totals.

**`Camp/CareerStats.cs`**

```csharp
public const string DeckRunPrefix = "deckrun-";
public static string DeckRunKey(uint hash);   // "deckrun-" + hash in decimal
```

`Keys` (`:194`) gains `sinceconcede`, `assists`, `choosesecondwins`.

**`Camp/Secrets.cs`**

```csharp
// SecretFacts
/// <summary>The main decks sold ready to play (starters and structure decks), base codes. Asked for when first needed.</summary>
public Func<IReadOnlyList<IReadOnlyList<uint>>> BoxMains = () => Array.Empty<IReadOnlyList<uint>>();
/// <summary>The starter decks, both editions.</summary>
public Func<IReadOnlyList<StarterList>> Starters = () => Array.Empty<StarterList>();

public sealed class StarterList
{
    public string Name = "";
    public IReadOnlyList<uint> Main = Array.Empty<uint>(), All = Array.Empty<uint>();   // All: main, extra and side; base codes
}

// Secrets
/// <summary>The starters this save most likely began with: the best match, and any that tie with it; empty when none matches by half.</summary>
public static IReadOnlyList<StarterList> StartersOf(Profile profile, SecretFacts facts);
/// <summary>Wins in a row with exactly this main deck (base codes); 0 for none.</summary>
public static int DeckRun(Profile profile, IEnumerable<uint> baseMain);
/// <summary>Cards two decks share, counting copies.</summary>
public static int Shared(IReadOnlyList<uint> a, IReadOnlyList<uint> b);
```

`StartersOf`: take the save's `CopySource.Starter` copies in base codes. A starter's score is `Shared(copies, All) / max(copies.Count, All.Count)`.
Keep the best score's starters if it is 0.5 or more.

**This replaces the old spec's 5.5 rule**, which can't work. By the share of distinct cards, an Undead Legion save scores 100% for both `zombies` and
`zombies-2011`, and a 2011 Warrior's Charge save 100% for both Warriors, so "strictly best" finds no starter. Counting copies both ways gives 100% for
the right deck and at most 95% for the other edition. All seven starters were run through `Profile.New` to check it.

**`Camp/RecipeBook.cs`**

```csharp
// Recipe
public bool Gift;                                    // given by a secret; Circuit is -1, Where "A gift from Kit"
// RecipeBook
public const string GiftPrefix = "secretrecipe:";    // Profile.Unlocks: "secretrecipe:kit-swordsoul"
public const string GiftBand = "Master";
public static bool IsGift(string deck);              // kit-swordsoul, owner TagPartners.ShopRegularId
public static List<Recipe> Gifts(Circuits circuits, Profile profile);   // the unlocked ones only
public static bool GiveGift(Profile profile, string deck);              // the unlock and its stamp; false when it was there
// Circuits (Camp/Profile.cs)
public Personality? Character(string id);            // from the roster Parse was given; null when unknown
```

- `All` does **not** list gifts. The market pool, last call, New Game+ migration and several checks read it, and its `Circuit` is used as an index.
- `Unlocked` ends with `Gifts`; `IsUnlocked` is true for a gift with its key. `New`, `Newest` and the app's loaners follow from `Unlocked`.
- `Ordered`: Newest and Strongest sort an unlocked gift with the other unlocked recipes. Circuit order adds a last group, `"GIFTS"`. A locked gift
  is never listed or counted.
- `GiveGift` writes the stamp itself (`RecipeStamps["kit|kit-swordsoul"] = ++RecipeSeq`, once), because `Stamp` walks `All`.
- `Gifts` is empty when `Character("kit")` is null.
- `KeepRecipes` and the champion mark skip gifts. The `secretrecipe:` key already survives New Game+.

**`Camp/DeckAccess.cs`**: `RecipeShop.PackPriceFor` (`:158`) returns `PackPrice(RecipeBook.GiftBand)`, and `SelectionPacks.PriceFor` (`:271`)
`ShopPrices.Selection(RecipeBook.GiftBand)`, when no recipe in `All` has the deck and `IsGift(deck)`. Today they give 300 and 200.

**`Camp/Road.cs`**: `opens` takes `secret <id>` (`:315`). A `secret` item must have price 0 and be a `back` (tints and frames come when one needs
them); an item without `secret` can't have price 0.

**`Camp/Souvenirs.cs`**: `Catalogue` leaves out a `secret` item the save doesn't own; an owned one is listed as `Owned`, `Open`, price 0. `Buy` refuses every
`secret` item. `Equip` needs no change: it already wants the id in `RoadState.Souvenirs`.

**A's test:** `--secrets-test` steps 2 to 4, 7, 8 and 11 to 14 (3.4). Each fails without A.

### 3.3 Part B: data

LF endings. Append the entries after R1's, in section 2's order, before R1's `title:` lines or after them (order doesn't matter to the parser).

**`campaign/accomplishments.txt`, header.** Extend the lines that document `need:` and rewards:

```
#   More secret checks: boss (a circuit's last match) boxdeck (your main deck is a starter or structure deck as sold)
#                                       starterdeck (your main deck is the one your save began with) gemfinish (you own the
#                                       finishing card as a 10 slab) ngplus; mirror (cards your main shares with theirs)
#                                       deckrun (wins in a row with this exact main deck) partnerduels (tag duels with this
#                                       partner); usedorplayed:code:<n><op><k> (that card played, or its effect used)
#   Secret counters: career.sinceconcede (losses played out since you last conceded) career.assists (tag wins your partner
#                                       finished) career.choosesecondwins (wins after choosing to go second)
#   More rewards: back:<id> (road.txt's souvenir, opens "secret <this entry>") recipe:<deck> (a gift recipe: kit-swordsoul)
```

**Entries.** `need:`, `count:`, `tiers:`, `tag:`, `pays:` and `find:` are section 2's. The rest:

| id | `text:` | `hidden:` |
|---|---|---|
| `plays-it-out` | Play out 15 losses without conceding one in between | Gus: Some folks play every one out anyway. \| the Concede dialog |
| `first-dragon` | Win a circuit final with Ryo's Luster Dragon | Ryo: It should be in a deck that wins. ...For now! \| story.txt gift-rookie-ryo |
| `still-starts` | Finish with Cyber Dragon after falling to 1,000 LP or less | Tink: When everything else is down, it still starts. \| story.txt gift-tink |
| `no-retreat` | Beat Brask after declaring ten attacks | Brask: No retreating! \| story.txt gift-brask |
| `lend-a-hand` | Win five tag duels where your partner lands the last hit | Kit: Nice setup, partner. I just finished it. \| kit.profile strike |
| `out-of-the-box` | Win a bracket duel with a starter or structure deck as sold | Mika: Chat says nobody wins a bracket with a deck straight out of the box. \| alley-voice.txt stream:brawl:quarter-final |
| `mirror` | Win with a deck that shares 20 cards with your opponent's | Kit: Ever borrowed someone's own deck to play them? It's like duelling a mirror. \| shop.txt footer |
| `gem-finish` | Finish with a card you also own as a Gem Mint 10 slab | Odile: A ten that only sits in the binder never sees a table. \| the Grading Desk, a 10 comes back |
| `top-of-the-deck` | Win after playing or using Kuriboh, once Penny let hers go | Penny: Look after it. It likes the top of the deck. \| story.txt penny-lost |
| `after-you` | Win ten times after winning the toss and choosing to go second | Sasha: After you. Please. \| personalities/sasha.profile and campaign/alley-voice.txt (not story.txt: corrected 2026-12-30) |
| `whisperer` | Win ten in a row with one deck of yours, unchanged | Gus: Some decks don't need fixing. \| the deck editor, Save's tooltip |
| `kits-binder` | Play 25 tag duels with Kit, after Kit brings their own deck | Gus: Same binder of spares every night. I've never seen the bottom of it. \| shop.txt footer |
| `rookie-again` | In New Game+, beat Ryo with your starter deck, unchanged | Ryo: Bet you couldn't beat me now with the deck you first walked in with. \| story.txt ngplus-beginner-clear, last line |

(`\|` is a plain `|` in the file.)

```
title: plays-it-out | Plays It Out
title: out-of-the-box | Out of the Box
title: mirror | Mirror Match
title: after-you | After You
poster: first-dragon | First Dragon | Page one of Ryo's notebook, finally | #2F6FB8
poster: gem-finish | Gem Finish | Out of the slab and onto the table | #3FB8A8
poster: lucky-common | Penny's Common | It likes the top of the deck | #C8901E
poster: where-it-started | Where It Started | The deck you walked in with | #4F8A3F
```

**`campaign/road.txt`**, after the last back's line; and add `secret <id>` ("price 0: given by that secret, never sold") to the header's `opens:` line (`:43`):

```
souvenir: back | machine-oil | Machine Oil | 0 | secret still-starts | bg=#17110A fg=#E8A15A accent=#5A3A1A motif=grid
souvenir: back | dented-armor | Dented Armor | 0 | secret no-retreat | bg=#2B2B2B fg=#C8C8C8 accent=#B8432F motif=stamp-ring
```

**`campaign/story.txt`**: seven scenes at the end of the secrets block, each `when: accomplish:<id>`, and one new last line in `ngplus-beginner-clear` (`:659`).
Words in section 6.

**`campaign/shop.txt`**: at the very end of the file, first the plain pool, then the three hint pools. `numbered: footer 70` stays as it is; a line put
anywhere else would change which lines old saves have heard.

| Pool | Gates |
|---|---|
| 12 plain lines | none |
| First Dragon's echo | `hint: first-dragon`, `after: gift-rookie-ryo`, `band: Beginner+` |
| Mirror Match's hint | `hint: mirror`, `after: tag-night` |
| After You's echo | `hint: after-you`, `band: Novice+` |

The plain lines are needed: the shop is at the limit now (5 hints to 20 plain in every band). With the three hints it would be 8 to 20; with the 12
lines it is 8 to 32.

**`campaign/alley-voice.txt`**: three plain lines added to the existing `stream:brawl:quarter-final` pool (`:283`), then right after it a second pool on the same
hook with `hint: out-of-the-box`. One hint to four plain lines, R1's rule.

**B's check:** `--texts-check` and `--campaign-test` after A's parser is in. The words, scenes, titles, posters and hint pools in this section were loaded by today's harness
in a scratch copy with a stand-in `need: won`; the text checks passed.

### 3.4 Part C: harness

No new flag, file or signature. `SecretsTest.Breaks` gains `counters decks looks gift`. `Fixtures` returns all 27, in the data's order; a career entry's fixture sets
its total one short on the profile, then builds the duel that completes it.

**`--secrets-test` steps.** As in R1, `--break <step>` swaps in the broken rule's expectation and the run must fail on that step.

| Step | Asserts | `--break` expectation |
|---|---|---|
| 1 `data` (extended) | 27 entries with the exact scope, condition, tag, pays and find; 8 titles, 8 posters; each `back:` is a price-0 `secret <the same entry>` back in `road.txt`, and the other way round; `recipe:` is a gift with a deck file; card 40640057 exists; hint pools: 9 footers, 1 in the alley's file, every id a secret's; at most 1 hint to 4 plain per hook and band, `stream:brawl:quarter-final` included; `LateRecord` extended by the 15 new footers | as R1 |
| 2 `grammar` (extended) | one bad line, one problem, for each problem in 3.2, and in `road.txt`: `secret` with a price, price 0 without `secret`, a `secret` tint | as R1 |
| 3 `edges` (extended) | each fixture finds its own secret, and its near miss doesn't: a circuit's last match but one; their own Luster Dragon; 1,001 LP; 9 attacks; a box deck one card off, on loan, or in a circuit match; 19 shared cards; `tag-night` unseen; a Slab 9; Kuriboh activated by the opponent; `penny-lost` unseen; 24 duels with Kit; first cycle; the other edition of the starter. Kuriboh used from the hand finds it | 9 attacks still count |
| 4 `once` (extended) | all 27 once each, two tokens in all; none in the week's set; a turn-cap ending finds no career secret (a fixture whose total is already over the tier) | a third token |
| 7 `save` (extended) | a save from before R2 loads and writes the same bytes; one with all 27 found loads back equal; loading grants nothing | as R1 |
| 8 `listing` (extended) | `TitlesListed` and `SecretOnly` over 8 titles and 8 posters; the back-fill and `TrophyReached` skip the three career secrets; `Used` isn't in the day's totals | as R1 |
| 9 `triggers` (extended) | each new scene plays once on its find; the alley's pool gates on `SecretFound` | as R1 |
| 10 `guard` (extended) | in `Acc`, `Road.Souvenirs.Add` and `GiveGift` appear only in `Grant` | as R1 |
| 11 `counters` | every cell of 2.2's table for the three totals, through `AfterDuel`; save and load; a save with 500 losses starts at 0 | a concession leaves `sinceconcede` alone |
| 12 `decks` | `deckrun`: found on the 10th win, not the 9th; a loss, a concession, a `Left` settle with no deck list, and a turn-cap loss each end it; a draw, a turn-cap win, another deck and a loaner don't; a rename and an Extra Deck change keep it; a main change restarts it and leaves no old line; two decks with one list. `StartersOf` for all seven starters through `Profile.New`, and after four starter copies are sold | the old spec's distinct-card rule for `StartersOf` |
| 13 `looks` | an unowned secret back is in no `Catalogue` and `Buy` refuses it with 0 Miles spent; found, it is owned, not worn, and `Equip` works; it survives save, load and New Game+ | `Buy` succeeds |
| 14 `gift` | `Gifts` empty before, one after; not in `All`; in `Unlocked`, `New` and `Newest`; the three orders, `GIFTS` last in Circuit order; `PackPriceFor` 2,500 and `PriceFor` Master's; New Game+ keeps it and writes no `recipekept:` line for it; no Kit in the roster: empty, no crash | a 300 DP pack |

The hint-density loop tries every subset of found secrets (`1 << Table.Length`). With 27 that is 134 million: loop only over ids that some hint pool names.

**`Arbitrage.Secrets.cs`**

- **X1** wants 27, exactly two `tokens:1`, and allows the kinds `back` and `recipe`.
- **X2/X3** want 27 found, tokens +2, one copy more. Same DP as the twin without secrets.
- **X7, new.** Kit's packs at `PackPriceFor`: 300 packs then sell everything, five times, and Complete then sell. Never above the start, and at most 50% back.
  Its control runs at 300 DP a pack and must read a lower price than 2,500 (that is the bug it guards). Also a win with the gift on loan pays what any
  loaner win pays.
- **X8, new.** Spend the two secret tokens at the Trader, then try to sell what they gave. Assert that meeting both secrets 100 times more and New Game+ give no third
  token, and print the DP the two cards sell for. Nobody has checked yet whether a token card can be sold; if it can, the sum is once a save, so it isn't a loop. Report it to the owner.

**Edits to existing tests**

- `CareerTest.cs:258-268`: hidden 14 becomes 27. The listed counts (29, 24, 97, 26, 24) don't change; if one does, something leaked.
- `RoadTest.cs`: the 8 backs and 12 tints at `:711` stay as they are, now also proving that the two secret backs are absent; add a check with one owned (9 backs).
- `ShopTest.cs`: `tagNightLines` leaves out lines in a pool with a `hint:`. `ReadShopFile` must read that key.
- `AlleyTest.cs:771`: pass `isSecret`.

**C's test:** `--secrets-test --break <each>` must fail. By hand: put `deck.Hash` before the run logic, and drop `!FinisherTheirs` from the assist rule; steps 12 and 11 must fail.

### 3.5 Part D1: Unity, duel side

**`UI/DuelController.Career.cs`**

- `CareerContext` sets `Boss` (`mode == Circuit`, `_campaignMatch` set, `Circuits.IsFinal(...)`), `TheirMain` from `_recording.Decks[1].Main` through `Banlist.BaseCode`, and
  `ChoseSecond`. Every caller gets them. In a tag duel `Decks[1]` is the lead's.
- `private bool _choseSecond, _duelChoseSecond;` `WatchCareer` copies the first to the second and clears the first. It runs at every duel's start (`DuelController.cs:2869`), so a
  choice can't leak into a later duel.
- `InitCareer` sets the two hooks below.

**`UI/DuelController.Toss.cs`**: in the `ShowCoinToss` callback, `_choseSecond = leftWins && !leftGoesFirst && !firstLight;`. Don't use `LastTossKind`: a Road or Capsule duel
leaves it as it was. The seat-swapped versus call and `_autoToss` set nothing.

**`UI/BoardView.Concede.cs`**

```csharp
public Func<string?>? ConcedeNote;            // a small line under the dialog's text; null or "" for none
public string DebugConcedeNote { get; }       // what is drawn now
```

Drawn at panel-local (0, -14), 600 x 28, role Small, the body's colour at 0.6, one line, shrinking to the floor size. The hook gives section 6's line in a counted campaign duel
(`_stats != null`) while Plays It Out is unfound.

**`UI/DeckEditor.Bar.cs`**

```csharp
public Func<IReadOnlyList<uint>, string?>? SaveNote;   // given the main deck as shown; a last line for Save's tooltip
```

`SaveTipBody` (`:253`) adds it on a new line. The hook turns the codes into base codes and answers when `Secrets.DeckRun` is 5 or more and Deck Whisperer is unfound. With unsaved changes
the list differs, so its run is 0 and the line isn't there.

**D1's test:** rows 16, 18 and 19 of the check. Until D2's rows exist, `-careercheck` and `-editorcheck`.

### 3.6 Part D2: Unity, screens and the check

**`UI/CampaignState.Secrets.cs`**

- `BindSecrets` sets `BoxMains` and `Starters`, each worked out once, on first use, so startup reads no deck files. Starters: `Starters`' `Deck` and `HistoricDeck` names. Box decks: those plus
  `_library.StructureNames`. Skip a name the library doesn't have or that is the player's own file (`IsOwn`).
- `SecretGave`: `back` "A card back for your deck", `recipe` "Kit's deck list". `SecretRewardWord`: "Card back" and "Recipe", after "Title". Keep the mutant list in the summary up to date.

**`UI/CampaignState.Alley.cs`**: in `InitAlley`, after the load (`:189`): `AlleyVoice.SecretFound = id => Profile != null && Secrets.Found(Profile, id);`

**`UI/GradingDeskScreen.cs`**: at the reveal (about `:770`), when the copy came back a 10 and Gem Finish is unfound, the status is section 6's line. It replaces `RevealLine`'s words for that one
reveal, except the notebook's "due" line, which keeps its place. `Say` already writes "Odile:". Keep `_stampNote` after it.

**`UI/RecipeBookScreen.cs`**

- `PackPrice(Recipe)` (`:177`) becomes `RecipeShop.PackPriceFor(r.Deck, Circuits)` for a gift.
- `Circuits.All[r.Circuit]` at `:317` and `:507` crashes on -1. At `:317` read the circuit only when `name.Length == 0`; at `:507` only when the recipe is locked (a gift never is).
- `List(r)` (`:174`) gives no ban list for circuit -1. For a gift use the current circuit's list (`_state.CurrentCircuit`), as `LoanerChanges` at `:550` does already.
- The heading "GIFTS" comes from the group's name. The detail says "A gift from Kit" where others say the match.
- `DebugSelect` (`:851`) also looks in `RecipeBook.Gifts`.

**`UI/CampaignScreen.cs`, the Locker** (`:738-1100`)

- A fourth tab, "Backs", only when `Road.Souvenirs` holds a back. Replace the two bools by one tab number, so `_lockerDrawnTab` is 0 Posters, 1 Mats, 2 Titles, 3 Backs; the pad code reads only the
  drawn number. Four tabs start at x 400.
- The grid: "None" first, then every owned back, drawn by `RoadArt.Thumb`, name under it, "Worn" on the one in use. A click calls `Souvenirs.Equip` and saves. No count and no locked rows.
- If the last-open tab is gone (another save), open Posters.

**`UI/DuelController.SecretsCheck.cs`**: rows 1 to 15 stay. Row 0 wants 27. New rows:

| Row | Proves | Mutant(s), each must fail the row |
|---|---|---|
| 16 | Real duels through the versus screen, as row 11: a circuit's last match gives `Boss`, another match doesn't; `TheirMain` is the opponent's list. A won toss answered "second" gives `ChoseSecond`; answered "first", a lost toss, First Light and the next duel don't | `bossflag`, `theirmain`, `chosesecond` |
| 17 | On a loaded save: 7 starters and 15 box decks reach the engine; a structure deck as sold wins a Locals duel and finds Out of the Box; Mika's hint is heard before that and not after | `unbindbox`, `unbindstarter`, `unbindalley` |
| 18 | The Concede dialog's line: there in a campaign duel, gone in Free Duel and once found; nothing overflows at three window sizes. The 15th loss played out: a seal on a losing screen, then its card | `concedenote` |
| 19 | Save's tooltip: no line at 4 wins, the line at 5, gone after a card is changed, gone once found | `savenote` |
| 20 | The desk returns a 10: Odile's line; a 9: the usual one; once found: the usual one | `odileline` |
| 21 | No Backs tab with no back. Still Starts found: the tab shows it and not Dented Armor, the Road's stand counts 9 backs; put on, the player's cards wear it | `backtab`, `backleak` |
| 22 | Kit's list found: under NEW, then in GIFTS in Circuit order, with 2,500 DP on the pack button, no crash in any order; it is among the loaners | `giftprice`, `giftgroup` |
| 23 | The Found card's words for a back and a recipe, and the Scorebook's word for each | `rewardword` |

A mutant changes the part it names, in the file that owns it, through `CampaignState.SecretsMutant`. For the three of row 16 that is `DuelController.Career.cs` and
`DuelController.Toss.cs`; `concedenote` and `savenote` are in `DuelController.Career.cs`'s hooks (all D1). The rest are D2's. `backleak` lists unowned backs in the Locker. That makes 39 mutants.

**D2's test:** the whole check.

## 4. Stubs

One commit, made by the coordinator when the owner says commits are fine, before the parts start. It must build in the harness and in Unity, and `--secrets-test` must still pass.

| File | Stub |
|---|---|
| `Acc` | `DuelContext.Boss`, `TheirMain`, `ChoseSecond` |
| `Camp/DuelStats.cs` | `Used`, empty |
| `Camp/CareerStats.cs` | `DeckRunPrefix`, `DeckRunKey` |
| `Camp/Secrets.cs` | `SecretFacts.BoxMains`, `Starters`; `StarterList`; `StartersOf` empty; `DeckRun` and `Shared` 0 |
| `Camp/RecipeBook.cs` | `Recipe.Gift`, `GiftPrefix`, `GiftBand`; `IsGift` and `GiveGift` false; `Gifts` empty |
| `Camp/Profile.cs` | `Circuits.Character` returning null |
| `UI/BoardView.Concede.cs` | `ConcedeNote`; `DebugConcedeNote` "" |
| `UI/DeckEditor.Bar.cs` | `SaveNote` |

`Road.Parse` must accept `secret <id>` before B's lines land; if B is done first, its checks wait for A. After the stubs, only the part named in 3.1 edits a file.

## 5. Save lines

**No new kind of line.**

| What | Where it is kept |
|---|---|
| Found | `acc <id> ...` |
| The counters and deck runs | `career <key> <n>` (`career deckrun-2166136261 4`) |
| Card backs | the Road's souvenir line; worn, its equipped line |
| Kit's recipe | `unlock secretrecipe:kit-swordsoul`, and an ordinary recipe stamp |

None holds a card id and all are in `KeysWithoutIds` (`CardRenumbers.cs:212`) already, so neither list changes. `--renumber-test` is rerun all the same. A build older than R2 keeps the totals it doesn't
know and ignores the rest.

The old spec's `secretrun` line isn't used: a total does the same and needs no migration.

## 6. Every new or changed line of dialogue

**Shop footers, plain** (`campaign/shop.txt`, all `old-gus`):

```
old-gus: Rain brings folks in. Half of them buy a pack. The other half buy a dry chair.
old-gus: I count the till twice. Once for the money, once because I like the quiet.
old-gus: Tink oiled the door hinge. Now I never hear anybody come in. I miss the squeak.
old-gus: Ryo's on his third notebook this year. I order them in by the dozen now.
old-gus: There's a pencil on a string by the scorepad. The string's new. The pencil isn't.
old-gus: Somebody asked if I deliver. I said sure, if you live upstairs.
old-gus: Vera stacks her dice by color. I knocked them over once. Once.
old-gus: Brask bought a stool for the counter. Says standing at ease is still standing.
old-gus: Good shuffle, good handshake, good night's sleep. That's about all I know.
old-gus: The clock's four minutes fast. Been meaning to fix it since the grand opening.
old-gus: Folks fold the corner of the rulebook to save their page. I pretend not to see.
old-gus: If the lights flicker, that's the kettle. If they go out, that's also the kettle.
```

**Shop footers, hints:**

```
old-gus: Ryo asks every week if his dragon's won a final yet.
kit: Ever borrowed someone's own deck to play them? It's like duelling a mirror. Weird. Fun.
old-gus: Some folks win the toss and go second anyway. Polite, or sneaky. Hard to tell.
```

**The alley, `stream:brawl:quarter-final`** (three plain, then the hint):

```
mika: Brawl bracket's up. Chat picked a winner, then picked a different one.
mika: First round of the Brawl. Mic's on, snacks are open, nobody spoil it.
mika: Eight decks in, one comes out. Chat wants a poll. Chat always wants a poll.
mika: Chat says nobody wins a bracket with a deck straight out of the box. Chat says a lot.
```

**Story, `ngplus-beginner-clear`, new last line:**

```
rookie-ryo: Bet you couldn't beat me now with the deck you first walked in with. Go on. I dare you.
```

**Story, seven new scenes:**

```
scene: ryos-dragon
when: accomplish:first-dragon
rookie-ryo: My dragon won a final?! Page one. In pen!
rookie-ryo: I said it should be in a deck that wins. I SAID.

scene: kit-corkboard
when: accomplish:lend-a-hand
kit: Five times you set it up and let your partner finish. That's corkboard material.
-: Kit pins a photo of you to the corkboard, a little crooked.

scene: mika-box
when: accomplish:out-of-the-box
mika: Chat is losing it. I'm losing it.
mika: A deck straight out of the box, in a bracket. Somebody clip that.

scene: odile-gem
when: accomplish:gem-finish
odile: A ten, on a table, in a real duel. Nobody ever dares.
odile: Don't scratch it. ...Fine. A little.

scene: penny-top
when: accomplish:top-of-the-deck
penny: It came up for you. It always liked the top.
baz: The Common's still lucky! Mark it on the board!

scene: kit-binder
when: accomplish:kits-binder
kit: Twenty-five Fridays. You've seen the bottom of the binder now.
kit: Here's my deck list, every card. Borrow it any time. Bring it back.

scene: ryo-rookie-again
when: accomplish:rookie-again
rookie-ryo: The deck you walked in with? Against THIS?
rookie-ryo: Okay. New notebook. Page one: you. Again. Still.
```

**In screens:**

| Where | Words |
|---|---|
| Concede dialog | `Gus: Nobody takes a card for losing. Some folks play every one out anyway.` |
| Grading Desk status | `A ten that only sits in the binder never sees a table.` |
| Save's tooltip | `Gus: Some decks don't need fixing.` |
| Found card | `A card back for your deck`; `Kit's deck list` |
| Scorebook row | `Card back`; `Recipe` |
| Recipe Book | `GIFTS`; `A gift from Kit` |
| Locker | `Backs`; `None`; `Worn` |

The existing hints (Ryo's, Tink's and Brask's gift scenes, `penny-lost`, Sasha's "After you. Please." (her profile and the alley's voice), Kit's `strike:`, Gus's binder footer) don't change. No new portraits, art, colours in code or sounds.

## 7. Traps

1. **The stored hash is overwritten early.** Read it before `deck.Hash = ...` or an edited deck never restarts its run.
2. **`Left` has no deck list.** Use the stored hash, or quitting the game saves a run.
3. **`partnerduels` includes this duel.** The partner table is written first. Don't add one again.
4. **A win your partner lands leaves `YouFinished` false, and so does a deck-out.** Hence `LastHit > 0`.
5. **`OnChaining` returns early for monsters.** Kuriboh's hand effect is one.
6. **`Circuit` is -1 on a gift.** Every index into `Circuits.All` with it crashes. Search for `.Circuit]` before finishing.
7. **`RecipeBookScreen` has its own `PackPrice`.** Fixing only the engine leaves 300 DP on the button.
8. **`numbered: footer 70`.** New footers only at the end of the file.
9. **The Backs tab leaks** if it shows a count or a locked slot. So does the stand's "owned of total".
10. **A null `SecretFound` hides a pool.** That is why Mika's hint needs the binding.
11. **The density loop** in step 1 (2 to the 27th).
12. **`Finds` on a loss.** Don't assume `won` anywhere a find is shown.
13. **CPUs aren't touched.** No difficulty change of any kind.
14. LF endings; no `bin/` or `obj/` under `src/`; no card pictures; the owner's save is read or copied only; one Unity at a time (`mkdir build/.unity-lock`).

## 8. Verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/secrets
H="dotnet build/bin/secrets/Ygo.Harness.dll"      # run both blocks with bash: zsh doesn't split $H
$H --secrets-test
for s in data grammar edges once losses keepsake save listing triggers guard counters decks looks gift; do
  $H --secrets-test --break $s && echo "MUTANT PASSED: $s"; done
for t in career calendar campaign renumber weekend daytime road deckbuilding champions; do $H --$t-test || echo "FAILED: $t"; done
$H --texts-check
$H --road-check                 # read its text: it exits 0 even with problems
$H --arbitrage --only Secrets
$H --arbitrage --only Road
$H --arbitrage
python3 tools/check_color_literals.py
```

No line may say MUTANT PASSED or FAILED. The shop and alley checks run inside `--campaign-test`.

App checks, one at a time, from a check build ([DEVELOPING.md, App checks](../DEVELOPING.md#app-checks)):

```bash
/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath unity \
  -buildTarget OSXUniversal -executeMethod ProjectSetup.BuildMac -buildout "build/qa-secrets/Duel Circuit.app" -logFile build/qa-secrets/build.log
APP="$PWD/build/qa-secrets/Duel Circuit.app/Contents/MacOS/Duel Circuit"
run() { OUT="$PWD/build/qa-secrets/checks/$1${2:+-$2}"; mkdir -p "$OUT/mods" "$OUT/out"
        "$APP" -mods "$OUT/mods" "-$1" "$OUT/out" ${2:+-secretsmutant $2} -mute -logFile "$OUT/log.txt"; }
run secretscheck
for m in badge scene count merge title repeat gusword spread devlock long paint unbindsig unbindbase unbindvoice unbindkeep echo overlap roadname \
  context capsulename turncap smallcount closecount filterlabel filterleak \
  bossflag theirmain chosesecond unbindbox unbindstarter unbindalley concedenote savenote odileline backtab backleak giftprice giftgroup rewardword; do
  run secretscheck $m; done   # each must fail its row
for c in careercheck scorebookcheck campaigncheck rewardscheck layoutcheck tagcheck weekendcheck roadcheck shopcheck pickcheck gradecheck \
  firstlightcheck characterbackcheck editorcheck; do run $c; done
```

Delete a check's folder before running it again. Last: load a **copy** of the owner's save. Expect only what R1 had found, the same DP and tokens, and the original unchanged byte for byte.

Then Code Reviewer, one fix round, Evidence Collector, Technical Writer (`docs/DEVELOPING.md`, `docs/MODDING.md` for the grammar and `opens: secret`).

## 9. Owner decisions

**Open.** The build starts on the first option of each.

- **D1. The dry-spell nudge** (old spec 7.2: after a long time with nothing found, Gus or Kit says a line). Leave it for a later stage / build it now. The first keeps R2 to its 13 secrets. The second adds a
  save line (`secretdry`, to register in `KeysWithoutIds`), two lines of dialogue, and `ShopVoice.cs` and `ShopScreen.cs`.
- **D2. Mirror Match.** Only after Tag Night / from the start. From the start, a player who picks Legendary Dragons finds it with their first win, because Ryo plays the same deck. One word in the data.
- **D3. No Retreat.** Ten attacks / twenty. In 160 test duels against Brask's deck, the four starters won 125, 43 of them with ten attacks or more: about one win in three. So ten is likely to be found by accident,
  early. One number and one word in the data.
- **D4. The shop's hints.** All three, with 12 new plain lines from Gus / only Mirror Match's, with 4. First Dragon and After You each have a hint elsewhere already, but Sasha's comes after the main campaign.

**Decided (owner, 2026-12-29).**

1. Out of the Box also counts in the Weekend Cup.
2. Secrets ship without new portraits or art. Original characters only, nothing of Konami's authored by us, no card pictures.
3. Four stages. This is the second.

The 13 decisions of 2026-12-01 stand. For R2: the Locker's Backs tab, Kit's list under Gifts at the Master price, secrets that cost DP to try, nothing granted on load, career secrets shown with the career ones.

## 10. Not verified

- No R2 code exists yet. Every rule here comes from reading the code, except the probes below.
- Nothing was run in Unity. Positions in 3.5 and 3.6 are from the code, not from a screenshot.
- How often players will meet each secret, except No Retreat (CPU against CPU, 40 duels a starter) and Mirror Match's pairs.
- Falling to 1,000 LP or less was rare in those duels: 2 of 125 wins, with no Cyber Dragon in the deck. Still Starts may be nearer "few" than "curious".

**Probes run (2026-12-30, scratch copies; nothing in the repository changed).**

| Probe | Result |
|---|---|
| `--secrets-test`, `--road-test` on `9c5fd2c` | 147 and 93 checks passed |
| Hint density now; with the 3 hints; with the 12 lines too | 5:20; 8:20, fails; 8:32, passes (Beginner 7:32) |
| All of section 6's data lines loaded with a stand-in `need: won` | `--texts-check` passes; `--campaign-test` fails only on counts (14 to 27) and `ShopTest`'s Tag Night check |
| Starters and structure decks | 7 and 8, 15 different main decks |
| `PackPriceFor("kit-swordsoul")` today; house pack | 300; 200 (at Master the recipe pack is 2,500 and the house pack 1,250; the house pack is never on sale for this deck: corrected 2026-12-30) |
| Kit's packs, 5 runs of 300, then all sold | at 300 DP: 45.3% back; at 2,500 DP: 6.3% back; never above the start |
| Complete Kit's deck, then sell it | at 2,500 DP: 19,200 paid, 946 back |
| Which starter a new save matches | the old rule ties for `zombies` and `warriors-2011`; the new rule finds all seven |
