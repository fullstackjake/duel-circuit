# Secrets R1: build spec (JAK-60), 2026-12-29

Stage R1 of four: the 14 duel secrets and the Scorebook fixes. It narrows
[SECRETS-REFRESH-2026-12-29.md](SECRETS-REFRESH-2026-12-29.md) ("the refresh") and
[SECRETS-SPEC-2026-12-01.md](SECRETS-SPEC-2026-12-01.md) ("the old spec") to what one build needs. Where they differ, this page wins.
Where this page and the code differ, the code wins. Line numbers are those of `816ece4`.

Short names: `Camp/` = `src/Ygo.Engine/Campaign/`, `UI/` = `unity/Assets/Scripts/`, `Harness/` = `src/Ygo.Harness/`,
`Acc` = `Camp/Accomplishments.cs`.

## 1. What the player gets

- Fourteen things to find by playing. Nothing lists them, counts them or says how many there are.
- Winning a duel in one of those ways puts a wax seal in the corner of the results. It says only "Something for the back pages".
- After Continue, a "Found" card names it, shows Gus's note and what it gave: a poster, a title, a scene, a keepsake card or one Card
  Token. Never DP.
- The Scorebook then shows "Back pages · 1 found" and a row for each one found.
- Gus and Hollis drop hints in the shop and in scenes. A shop hint stops once its secret is found.
- Finding Patience Is a Weapon opens a new Album spread, Office Hours.
- Scenes that belong to accomplishments now play. Until now that whole kind of scene was dropped.
- An old save loads unchanged, with nothing found.

Not in R1: career counters, looks and backs, screen events (the bell, lessons), weekday secrets, Bryony, Old Timers' Night, the dry
spell.

## 2. The 14 secrets

`need:` is pasted into the data as is. All are `duel` scope: checked only after a counted win that ended naturally, with stats. All
are one-on-one unless **tag** says yes. A loaner deck is allowed.

| # | id | Name | How it is found, exactly (`need:`) | tag | What it gives (`pays:`) | `find:` |
|---|---|---|---|---|---|---|
| 1 | `second-cup` | Second Cup | You win a match you lost last time. `won lostrun>=1` | yes | `scene:gus-second-cup` | most |
| 2 | `plain-truth` | Plain Truth | You played five or more monsters, all Normal, none from the Extra Deck. `won monsters>=5 monsters==normalmon extrakinds==0` | | `poster:plain-truth` | curious |
| 3 | `fortress` | Fortress Patience | You beat Gus with no attack declared. `won vs:old-gus attacks==0` | | `scene:gus-patience` | few |
| 4 | `keychain` | The Keychain | Gearfried the Swordmaster takes Vera's last LP. `won vs:vera finisher:sig:vera` | | `poster:keychain scene:vera-keychain` | curious |
| 5 | `patience-weapon` | Patience Is a Weapon | Wave-Motion Cannon takes the last LP, any opponent. `won finisher:sig:hollis` | | `scene:hollis-patience` (its scene opens the spread) | curious |
| 6 | `exact-change` | Exact Change | The last hit equals their LP and is 1,000 or less. `won exact==1 lasthit<=1000` | | `poster:exact-change` | curious |
| 7 | `one-to-spare` | One to Spare | You end on exactly 1 LP. `won endlp==1` | | `title:one-to-spare` | few |
| 8 | `stubborn` | Stubborn | You win a match after five or more losses in a row at it. `won lostrun>=5` | yes | `scene:vera-stubborn title:stubborn` | curious |
| 9 | `thousand-cuts` | Thousand Cuts | 8,000 damage dealt, no hit over 500. `won bighit<=500 dealt>=8000` | | `title:thousand-cuts` | few |
| 10 | `first-page` | The First Page | You beat Gus after seeing the scene of your first win over Ines. `won vs:old-gus seen:gift-ines` | | `scene:gus-2005` | curious |
| 11 | `sixty-cards` | Sixty Cards | You beat Ines with a main deck of exactly 60, The First Page found. `won vs:ines decksize==60 found:first-page` | | `scene:ines-2005 poster:first-page` | curious |
| 12 | `last-line` | The Last Line | Tag duel, Wren your partner, Ines leading, Sixty Cards found. `won tag vs:ines partner:goat-control found:sixty-cards` | yes | `keepsake:15025844:super scene:ines-last-line` | few |
| 13 | `four-hours` | Four Hours | You beat Wren in 30 turns or more. `won vs:goat-control turns>=30` | | `scene:wren-four-hours title:four-hours` | few |
| 14 | `overkill` | Overkill | One hit of 20,000 or more. `won bighit>=20000` | | `tokens:1` | few |

`text:` lines are the old spec's 3.2, unchanged. Ids are permanent: saves record them.

**Where each fact comes from**

| Fact | State | Source |
|---|---|---|
| `monsters`, `normalmon`, `extrakinds`, `attacks`, `bighit`, `dealt`, `turns` | shipped | `DuelStats.Keys` |
| `lostrun` | new | `Profile.NoteResult` (`Camp/Profile.cs:950`) before it updates |
| `endlp`, `lasthit`, `exact` | new | `DuelStats`, beside `_lp` (`Camp/DuelStats.cs:151`, the Damage case at `:285`) |
| `decksize` | new | `DuelContext.MainDeck.Count` |
| `vs:`, `partner:` | new | `DuelContext.Opponent`, `.Partner` (character ids; tag: the lead opponent) |
| `finisher:` | new | `DuelStats.Tally.FinisherCode`, base code; `sig:` through `CardUnlocks.SignatureOf` (`:321`) |
| `seen:`, `found:` | new | `Profile.Seen`; `Career.Earned[id]` |
| `<key><op><key>` | new | both sides per-duel keys |

**Edges**

- Any loss counts toward 1 and 8, conceded or left included. A draw changes nothing.
- The run is kept by match slot, not by opponent. An alley table or bracket slot may seat someone else the second time. Accepted.
- The Weekend Cup's best of three is one match: losing game 1 and winning game 2 finds Second Cup. Accepted.
- The Road and the Time Capsule keep no loss run: `lostrun` is -1 there.
- A win with no finisher code (deck-out, Yata-lock, about 8 in 103 of the refresh's sample) can't meet 4 or 5.
- Ines is a guest: one on one after the lessons, tag after Card Shop Tag Night (`campaign/guests.txt:15-18`). So 11 comes before 12.
- One duel can find several at once.

## 3. Parts

A, B and C build at the same time against the stubs (section 4). D and E follow, side by side. No file is in two parts.

### 3.1 The file table, corrected

| Part | Agent | Owns (touch nothing else) |
|---|---|---|
| **A** engine | general-purpose | new `Camp/Secrets.cs`; `Acc`, `Camp/DuelStats.cs`, `Camp/Profile.cs`, `Camp/Keepsakes.cs`, `Camp/ShopVoice.cs`, `Camp/Spreads.cs` |
| **B** data | general-purpose | `campaign/accomplishments.txt`, `campaign/story.txt`, `campaign/shop.txt`, `campaign/spreads.txt` |
| **C** harness | general-purpose | new `Harness/SecretsTest.cs`, `Harness/Arbitrage.Secrets.cs`; `Harness/Program.cs`, `Harness/Arbitrage.cs`, `Harness/Arbitrage.Career.cs`, `Harness/CampaignTest.cs`, `Harness/CareerTest.cs`, `Harness/AlbumTest.cs` |
| **D** Unity, results and wiring | Unity Architect | new `UI/CampaignState.Secrets.cs`, `UI/SecretFoundCard.cs`; `UI/CampaignState.Career.cs`, `UI/CampaignState.cs`, `UI/CampaignScenes.cs`, `UI/CampaignScreen.cs`, `UI/AlbumScreen.Spreads.cs`, `UI/DuelController.cs` |
| **E** Unity, Scorebook, words, checks | Unity Architect | new `UI/DuelController.SecretsCheck.cs`, `UI/SecretsDevPage.cs`; `UI/ScorebookScreen.List.cs`, `UI/ScorebookScreen.Career.cs`, `UI/DuelController.DevMode.cs`, `UI/BoardView.cs`, `UI/BoardView.DevTools.cs`, `UI/AlbumScreen.Panel.cs`, `UI/VanScreen.cs`, `UI/GradingDeskScreen.cs`, `UI/DuelController.AlbumCheck.cs`, `UI/DuelController.CareerCheck.cs` |

Every new `.cs` under `src/Ygo.Engine/` or `unity/` needs its `.cs.meta` with a fresh guid. Harness files need none.

**What changed from the refresh's R1 table, and why**

| File | Change | Why |
|---|---|---|
| `Camp/Story.cs` | dropped from A | Triggers are free strings; the header that documents them is in `story.txt` (B) and `TriggerOk` is in `CampaignTest.cs` (C) |
| `Camp/CardRenumbers.cs`, `Harness/RenumberTest.cs` | dropped | R1 adds no save line (section 5) |
| `src/Ygo.Engine/Audio/Sfx.cs` | dropped from A | A new effect fails `--audio-check` and `--audio-hash` unless two fixtures are rewritten. R1 reuses sounds (decision D2) |
| `Harness/Arbitrage.Career.cs` | added to C | Its K8 (`:383`, `:392`) wants exactly nine entries with no repeat; the 14 hidden ones break it |
| `UI/DuelController.AlbumCheck.cs`, `UI/DuelController.CareerCheck.cs` | added to E | They hard-code 9 spreads (`:3223`), the sealed count (`:3283-3292`), 29 duel entries (`:146`) and every title in the Locker (`:520`) |
| `UI/AlbumScreen.Panel.cs`, `UI/VanScreen.cs`, `UI/GradingDeskScreen.cs` | added to E | Each treats a keepsake that isn't the Road's as Gus's (`:156`, `:663-664`, `:591`). Ines's card would be called Gus's |
| `UI/BoardView.cs`, `UI/BoardView.DevTools.cs`, `UI/SecretsDevPage.cs` | added to E | `DuelController.DevMode.cs` is only the F12 door; it has no pages. The panel is built in `BoardView.cs` (`BuildPicker`, about `:1393`) |

`UI/AlbumScreen.Cover.cs:1206` also has a Gus-or-Road choice, but `KeepsakeRow` runs only on Gus's own page. No edit.

### 3.2 Part A: engine

**`Camp/Secrets.cs` (new)**

```csharp
namespace Ygo.Engine.Campaign
{
    /// <summary>What secret conditions and rewards read beyond the save and the duel; set once by the app or a test.</summary>
    public sealed class SecretFacts
    {
        public Func<string, uint> SignatureOf = _ => 0;   // CardUnlocks.SignatureOf: a base code, 0 for none
        public Func<uint, uint> BaseCode = c => c;        // Banlist.BaseCode with the card data
        /// <summary>CardUnlocks.GiveKeepsake with slab 0; null when it gave nothing.</summary>
        public Func<Profile, uint, Rarity, string, CardCopy?> GiveKeepsake = (profile, code, rarity, id) => null;
    }

    public static class Secrets
    {
        public const string FirstEvent = "secretfirst";
        public static bool Found(Profile profile, string id);            // Career.Earned[id]: Times > 0 or Tier > 0
        public static IReadOnlyList<AccDef> All(Accomplishments data);   // hidden entries, file order
        public static int FoundCount(Profile profile, Accomplishments data);
    }
}
```

**`Acc`, additions**

```csharp
// AccDef
public string Find = "";                       // "most" | "curious" | "few"; hidden entries only
// AccReward (Kind "keepsake"; Id stays ""; ToString gives "keepsake:15025844:super")
public uint Code;
public Rarity Rarity;
// DuelContext
public int LostRun = -1;                       // losses in a row at this match before this duel; -1: none known
// CareerResult
public IReadOnlyList<AccEarned> Finds { get; } // Earned where Def.Hidden and (First or Tier > 0)
// Accomplishments
public SecretFacts Facts { get; set; } = new SecretFacts();
public CareerResult FindNow(Profile profile, string id);              // F12 and tests: no condition read
public IReadOnlyList<TitleDef> TitlesListed(Profile profile);         // owned, or paid by some entry that isn't hidden
public bool SecretOnly(string rewardKind, string id);                 // every entry paying it is hidden (and one does)
```

`Finds` replaces the old spec's `CareerResult.Secrets`: a property of that name would hide the static class.

*Parsing.* New entry key `find:`. New reward `keepsake:<code>:<rarity>`, rarity words `common rare super ultra secret` for `Common Rare
SuperRare UltraRare SecretRare`. `CheckProblem` (`:445`) and `Met` (`:863`) learn:

- `vs:<id>[,<id>]`, `partner:<id>`, `seen:<scene>`, `found:<entry id>`: non-empty; ids by `ValidId`.
- `finisher:<card>`, `<card>` being `code:<n>` or `sig:<character id>`.
- `lostrun`, `endlp`, `lasthit`, `exact`, `decksize` with `>= <= ==`.
- `<key><op><key>`, tried when the right side isn't a number. Both sides must be per-duel keys. Extend `SplitCheck` (`:490`) with a
  string right side; don't loosen its number case.

New problems: a hidden entry with no `find:` or a word that isn't one of the three; `find:` on a listed entry; a `keepsake:` with a bad
number or rarity; any of the new checks on a `day` or `week` entry. `dp:` on a hidden entry is refused already (`:229-230`).

`Facts` is read when a check runs, not when the file is parsed. With default facts `finisher:sig:` never matches and nothing crashes.

*`AfterDuel` (`:623`), in order*

1. Straight after the once-only guard: `int run = profile.TakeLossRunBefore();`. For `CareerMode.Road` and `.Capsule` set
   `context.LostRun = -1`; otherwise, if `context.LostRun < 0`, set it to `run`. The run is always taken, so it never goes stale.
2. Note `Secrets.FoundCount` before anything is paid.
3. In the duel loop (`:684`), a met hidden entry is **not** added to `metDuel`. That list feeds the week's set (`:719`), which pays
   Variety Show's 300 DP.
4. A first meeting works as today: record, `Grant`, `result.Earned`, `accomplish:<id>`.
5. A later meeting of a hidden entry raises `Times` and adds nothing to `result.Earned`.
6. After the loop, if the found count went from 0 to above 0, append `Secrets.FirstEvent`. It must come after the `accomplish:` events.

*`Grant` (`:1203`)* becomes an instance method. A `poster:` reward in any scope adds `PosterSeenPrefix + id` to `Seen` (today only tiers do,
`:1189-1192`). `keepsake:` calls `Facts.GiveKeepsake(profile, r.Code, r.Rarity, Keepsakes.SecretPrefix + d.Id)`. Neither touches `Earn` or
`Spend`.

*`TrophyReached` (`:1198`)* and the back-fill (`:1236`, which calls `Tiers`) skip hidden entries. R1 has no hidden career entry, so test this
with a fixture.

*`FindNow`* returns an empty result for an unknown, listed or already found id. Otherwise it does steps 2, 4 and 6 for that one entry.

Hidden entries still count for the `scorebook` scene (`:725`): a first find may be what brings the book out.

**`Camp/DuelStats.cs`**

```csharp
public int EndLp = 8000;                       // your real LP now; costs and "set your LP" included
public int LastHit;                            // the Damage amount that took their LP to 0; 0 when none did
public bool ExactFinish;                       // that amount equalled their LP just before it
public static readonly IReadOnlyList<string> SecretKeys;   // "endlp", "lasthit", "exact"
```

`Value` reads the three (`exact` as 1 or 0). They stay **out** of `Keys`: `Acc:1104` adds every key to the day's totals. `KnownKey` and `Met` accept
`Keys` or `SecretKeys`. `EndLp` is set in `AfterLp()` (`:325`), which every LP change calls. `exact==1` can't be met with no finishing hit.

**`Camp/Profile.cs`**

```csharp
/// <summary>The run of losses the last NoteResult read before it updated; -1 once taken, or when none ran. Not saved.</summary>
public int TakeLossRunBefore();
```

`NoteResult` (`:950`) sets it first, on every result.

**`Camp/Keepsakes.cs`**

```csharp
public const string SecretPrefix = "secret:";
public const string SellSecret   = "A keepsake from a friend: not for sale.";
public const string DeskSecret   = "A keepsake from a friend. It stays the way it was given.";
public const string DeskSecretUi = "A keepsake from a friend: it can't be graded or cracked.";
public const string SecretPanel  = "A keepsake from a friend. It can't be sold, staked, traded or graded.";
public static bool IsSecret(CardCopy copy);
```

`ValidId` (`:62`) also takes `secret:` plus 1 to 40 characters of `a-z 0-9 -`. `SellRefusal` and `DeskRefusal` pick the new words. Don't write
`Keepsake =` anywhere: the ledger's source guard allows it only where it is today.

**`Camp/ShopVoice.cs`**

```csharp
public Func<string, bool>? SecretFound { get; set; }   // null: pools with any of the three keys never play
public List<string> Problems(IEnumerable<Personality> roster, IEnumerable<string> sceneIds, Circuits circuits,
    Func<string, bool>? knownHooks = null, Func<string, bool>? isSecret = null);   // null: secret ids aren't checked
/// <summary>For tests: every pool with a hint, found or unfound gate.</summary>
public IReadOnlyList<(string hook, string hint, IReadOnlyList<string> found, IReadOnlyList<string> unfound)> SecretPools { get; }
```

`Pool` gains `Hint`, `Found`, `Unfound`. `Eligible` reads them. `Merge` (`:263-283`) must copy them, or a merged pool loses its gate.

**`Camp/Spreads.cs`**: `public bool Hidden;` on `Spread`, from `hidden: yes` (anything else is a problem), beside `count` at `:157`.

**A's test:** `--secrets-test` steps 2 to 9 (section 3.4). Each fails without A.

### 3.3 Part B: data

**`campaign/accomplishments.txt`.** Header lines for the new grammar, then the 14 entries after the last duel entry, in section 2's order, then
4 titles and 4 posters. Example:

```
#   hidden: <the note> | <where the hint lives>   a secret: not listed until found; no dp:. The note shows once found
#   find: most | curious | few          secrets only: how many players are expected to find it
#   Secret checks: lostrun endlp lasthit exact decksize; <key><op><key>; vs:<id>[,<id>] partner:<id>
#                                       finisher:code:<n> | finisher:sig:<character> seen:<scene> found:<secret>
#   More rewards: keepsake:<card code>:<rarity> (common rare super ultra secret)

acc: exact-change | duel | Exact Change
text: Win with a last hit of 1,000 or less that matched their LP
need: won exact==1 lasthit<=1000
pays: poster:exact-change
hidden: Gus: I've always liked a customer with exact change. | shop.txt footer
find: curious
```

Notes are the old spec's 3.2 "Gus's note" column, without the quotation marks and with the speaker kept. Titles and posters are the S1 lines of
the old spec's 3.7:

```
title: one-to-spare | One to Spare
title: stubborn | Stubborn
title: thousand-cuts | Thousand Cuts
title: four-hours | Four Hours
poster: plain-truth | Plain Truth | No tricks. Just the cards. | #8A8A80
poster: exact-change | Exact Change | Paid to the point. Some folks keep one back. | #C8A24A
poster: keychain | The Keychain | Her sword, your swing | #B8432F
poster: first-page | The First Page | Kept in pencil | #5A6F8A
```

**`campaign/story.txt`**

- `first-loss` (`:78`) gets a new last line: `old-gus: Go beat 'em back sometime. Second cup's on me.`
- Header: add `secretfirst` to the trigger list; change `accomplish:<id>`'s "no scene yet" to say secrets have scenes.
- Eleven scenes from the old spec's 10.2 (S1 block). Eight are plain `when: accomplish:<id>`: `gus-patience` (fortress),
  `vera-keychain` (keychain), `hollis-patience` (patience-weapon), `vera-stubborn` (stubborn), `gus-2005` (first-page), `ines-2005`
  (sixty-cards), `ines-last-line` (last-line), `wren-four-hours` (four-hours). The other three:

```
scene: gus-second-cup
when: accomplish:second-cup
before: gus-back-pages

scene: gus-back-pages
when: secretfirst
before: gus-second-cup

scene: gus-second-cup-again
when: accomplish:second-cup
after: gus-back-pages
before: gus-second-cup
```

  **Keep this file order.** `Story.Pending` walks the file, not the events. With `gus-back-pages` first, as the old spec prints it, a first find
  of Second Cup would play `gus-back-pages` and `gus-second-cup-again`, and never `gus-second-cup`.
- `gus-2005`: `place: shop-night` (the sign is turned to CLOSED). Its last line is Sixty Cards' hint: `old-gus: Ines says I lost because I never
  count my deck. Bring her sixty cards and see what she says.`
- `ines-2005`: its last line is The Last Line's hint: `ines: Next time Gus and I sit at one table, bring Wren. The three of us never finished
  that game.`
- `hollis-patience`: the old sample says office hours are on Thursdays. Hollis now keeps mornings (`campaign/daytime.txt:38`). Write
  "Office hours are mornings."
- Plain Truth, Exact Change, One to Spare, Thousand Cuts and Overkill have no scene.

**`campaign/shop.txt`.** Three new pool keys, documented in the header, and six footer pools (none names a reward; all are under the 110 limit):

```
#   hint: <secret id>      a hint: plays only while that secret is unfound
#   found: <secret id>     only once that secret is found; repeatable, all must hold
#   unfound: <secret id>   only while it is unfound; repeatable

pool: footer
hint: plain-truth
band: Beginner+
old-gus: Ryo built a deck of nothing but plain monsters once. No effects, no tricks. Says it was honest.

pool: footer
hint: exact-change
found: second-cup
old-gus: I've always liked a customer with exact change. Saves me opening the till.

pool: footer
hint: one-to-spare
found: exact-change
old-gus: Ryo won one yesterday with a single Life Point left. He hasn't stopped talking since.

pool: footer
hint: stubborn
old-gus: Fifth time's the charm, kid. Or the sixth. I've seen both.

pool: footer
hint: thousand-cuts
after: gift-hollis
band: Beginner+
hollis: A great many small things outweigh one large one. Do write that down.

pool: footer
hint: first-page
after: gift-ines
old-gus: Ines brings up 2005 every time she's in. Beat me yourself sometime, and I might tell it right.
```

Fortress, The Keychain, Patience Is a Weapon and Four Hours are hinted by lines already in the game. Overkill's hint is in the Scorebook (E).

**`campaign/spreads.txt`.** Header line `#   hidden: yes   optional: absent from the shelf and its "more later" count until it opens`, and the
spread, placed **before `spread: the-road`** (`:161`): `AlbumTest.cs:2539` wants the Road last.

```
spread: office-hours | Office Hours | hollis
hidden: yes
count: no
opens: after:hollis-patience
note: Office hours: eight cards that win by waiting. Bring questions. Bring patience.
done: Every one of them won a duel by sitting still. Full marks.
slot: sig:hollis
slot: type:trap printed:2002-2004
slot: type:trap printed:2002-2004
slot: type:trap printed:2002-2004
slot: type:spell printed:2002-2004
slot: type:spell printed:2002-2004
slot: type:normal printed:2002-2004
slot: type:effect printed:2002-2004
```

**B's test:** `--secrets-test` step 1, `--campaign-test`, `--texts-check`, `--album-test`. B can write against the stubs, but these pass only
once A's parser and C's changes are in.

### 3.4 Part C: harness

```csharp
public static class SecretsTest
{
    public static readonly string[] Breaks;   // data grammar edges once losses keepsake save listing triggers guard
    public static int Run(string root, string[] args);
    public static int Run(ICardDataProvider cards, string root, string[]? args = null);   // also from CampaignTest, as CareerTest :1037
    /// <summary>One built duel per secret that meets it (section 2's order); Arbitrage.Secrets reads them.</summary>
    internal static IReadOnlyList<(string id, Func<Profile, (DuelStats stats, DuelContext context)> make)> Fixtures(ICardDataProvider cards, string root);
}
// in the partial class of Arbitrage.cs
public static int SecretsLoops(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
    List<Personality> roster, Circuits circuits, Library library);   // as CalendarLoops; 0 when all pass
```

**New flags:** `--secrets-test [--break <step>[,<step>]]` in `Program.cs` (header and `case`, beside `--career-test`), and `--arbitrage --only Secrets`.
The old spec's `--secrets-probe` isn't needed: the refresh settled P2 and P3.

**`--secrets-test` steps.** `--break <step>` gives the step the broken rule's expectation; the run must then fail on that step. That is each row's
mutant.

| Step | Asserts | `--break` expectation |
|---|---|---|
| 1 `data` | 0 problems; the 14 rows of section 2 exactly (scope, need, tag, pays, find); titles and posters; no `dp:`; each `vs:`, `partner:` and `sig:` a character with, for `sig:`, a signature; each `seen:` a scene; each `found:` a hidden entry; the keepsake's card has a Super Rare printing; each `scene:` reward on `accomplish:<its id>`; six hint pools, real ids, and for each band at most 1 hint line to 4 plain ones | 15 secrets |
| 2 `grammar` | one bad line, one problem, for each new problem in 3.2 | an unknown token accepted |
| 3 `edges` | each fixture finds its own secret, and its near miss doesn't: run 0; 4 monsters; 1 attack; another finisher; 1 LP over; 2 LP; run 4; a 501 hit; `gift-ines` unseen; 59 cards; another partner; 29 turns; 19,999. Also a "set your LP" effect moves `endlp`, and a deck-out win has `exact` 0 | 1 attack still counts |
| 4 `once` | the second meeting adds `Times` and no `Earned`, token, event or keepsake; same after save and load, and in New Game+; a new save finds again; **a hidden entry isn't in the week's set** | a second token |
| 5 `losses` | through the real record methods (circuit, tag, guest, Library cup, Every Era, Ladder, alley, bracket, Weekend Cup): the run is the one before; taken once; -1 for the Road and Capsule even with a stale run waiting; a conceded loss adds one | the run read after the record |
| 6 `keepsake` | `secret:last-line` is valid, `secret:` and `secret:A b` aren't; the copy is 15025844, Super Rare, Raw, paid 0; the Sell desk, trade, ante and desk refuse; `SellPrice` 0; it survives save and load | the Sell desk's Gus words |
| 7 `save` | a save with nothing found writes the same bytes as without secrets data; one with finds loads back equal; loading grants nothing (tokens, copies, `Seen`, `Earned`) | an extra line |
| 8 `listing` | `Listed` and `TitlesListed` hide the unfound; `SecretOnly`; a poster's Seen key is written at the find, not before; the back-fill and `TrophyReached` skip a hidden career fixture; `endlp`, `lasthit`, `exact` aren't in `Keys` or the day's buckets | a secret title listed |
| 9 `triggers` | `secretfirst` once, after `accomplish:`; the three Second Cup scenes: exactly one plays for each order (it first, another first, both in one duel); hint pools gate on `SecretFound`, on a merged voice too | both variants play |
| 10 `guard` | a source scan: no `.Earn(`, `.Spend(` or DP write in `Secrets.cs`; `GiveKeepsake` in `Acc` only through `Facts`; a probe text shows each form caught | the probe not caught |

**`Arbitrage.Secrets.cs`** (three loops, from the old spec's 6.7):

- **X1** no hidden entry pays or repeats DP; exactly one `tokens:1` in the 14.
- **X2/X3** find all 14 by their fixtures, then meet each 100 times more, then New Game+ and again. Against a twin whose data has the hidden
  entries removed: every ledger total equal, tokens +1 in all, one copy more, paid 0. Run it with the calendar's challenges on, so Variety Show
  would show a leak.
- **X6** the keepsake can't be sold, traded, staked or graded, and completing a set with it pays no DP.

**Edits to existing tests**

- `CareerTest.cs`: `:257-265` counts listed entries (29 duel, 24 career, 26 titles, 24 posters, by `!Hidden` and `!SecretOnly`) and wants 14 hidden. The
  no-repeat list (`:301`) and token pool 24 (`:317`) skip hidden entries. The step 12 fixture's hidden entry (`:1722`) needs a `find:` line, and
  so do the bad-line fixtures at `:1757` and `:1769`, or each reports a second problem. Any step that compares all of `Earned` or tokens for a
  strong duel leaves out `Finds`.
- `Arbitrage.Career.cs:383`: skip hidden entries.
- `CampaignTest.cs`: `TriggerOk` (`:407`) accepts `secretfirst`; the header check (`:464`) looks for it; the voice check (`:1067`) passes
  `isSecret`; run `SecretsTest` beside `CareerTest` (`:1037`).
- `AlbumTest.cs`: `CardOk` (`:1969`) learns `type:normal` and `type:effect`; `OpenYear` (`:1927`) dates an `accomplish:` scene to the first era; 9
  spreads become 10 (`:1840`, `:2539`); the id list (`:1843`) gains `office-hours` before `the-road`; the not-counted lists (`:1845`, `:2542`) gain
  it.

**C's test:** `--secrets-test --break <each>` must fail; removing the `!Hidden` test in `AfterDuel`'s `metDuel` line must fail step 4 and X2.

### 3.5 Part D: Unity, results and wiring

**`UI/CampaignState.Secrets.cs` (new)**

```csharp
public sealed partial class CampaignState
{
    public static string DebugSecretsMutant = "";             // -secretsmutant; "" in play
    public int SecretsFoundCount { get; }                     // 0 with no save
    private void BindSecrets();                               // Career.Facts and Voice.SecretFound
    public UnlockCard? SecretCard(CareerResult result);       // one card for result.Finds; null when there are none
    public static string SecretRewardWord(AccDef d);          // "Keepsake", "Poster", "Title", "Card Token", "Scene": the first that fits
    public CareerResult? DebugFindSecret(string id);          // FindNow, its card and scenes queued, saved; null when nothing was found
    public void DebugForgetSecret(string id);                 // drops the acc record only
}
```

Call `BindSecrets()` in the constructor after `Unlocks` is built (`CampaignState.cs:275`) and before `LoadSave()`. `LoadCareer` runs earlier
(`:249`), before `Voice` and `Unlocks` exist, so binding there is too early.

**`UI/CampaignState.Career.cs`**

- `CareerEvents` (`:103`) stays static. It lets `accomplish:<id>` through when `result.Finds` holds that id. `UI/DuelController.Road.cs:147` and
  `UI/DuelController.Capsule.cs:166` use it too and need no edit.
- `CareerCards` (`:191`) skips hidden entries, tokens included, and adds `SecretCard(result)`.
- `TitleHint` needs no change once the grid uses `TitlesListed`.
- No `LostRun` wiring here. The engine takes it, because `Camp/LiveDuels.cs:186` calls the Career without going through this file.

**`UI/CampaignState.cs`**: append `Secret` to `UnlockKind` (`:1744`). `Order`: Secret 9; SetComplete, Poster and Accomplishment 10; Stamp 11; the rest 12.
`MergeUnlocks` (`:1523`) leaves Secret cards out of the accomplishments merge.

**`UI/SecretFoundCard.cs` (new).** In R1 it only draws. The outside-a-duel overlay of the old spec's 8.3 waits for R3, the first stage that needs it.

```csharp
public static class SecretSeal
{
    /// <summary>Gus's wax seal: a disc, a ring and a "G". Every colour comes from UiTheme.Current.</summary>
    public static RectTransform Draw(RectTransform parent, float x, float y, float size);
}
```

**`UI/CampaignScenes.cs`**

- `BadgesOf` (`:1310`) skips every hidden entry.
- `Badges` (`:1329`) draws one seal when `Finds` isn't empty, before the "no badges" return (`:1335`): 40 x 40 at x 1800, 4 above the row's y. The badges
  then end 8 left of it. Two or more finds add a Caption "×2" in `T.Gold` over its corner. Tooltip title: "Something for the back pages". It comes in with the
  badge row and scales from 1.4 to 1.0 in 0.18 s; Reduced Motion skips the scale.
- The Found card uses the usual unlock card frame. Chip "FOUND"; title "Found: Exact Change" or "Found 2". One find: the note, then what it gave.
  Several: the names, at most three, then "and 1 more in your Scorebook". `KindColor` `T.Primary`; `DrawPicture` a 160 px seal, or with a keepsake a smaller seal
  beside `Face(...)`; action Scorebook, focused on the first find.
- What it gave, in words: "A poster for your plate", "A title for your plate", "A Card Token", "A keepsake: Mystical Elf", "Something Gus wants to tell you". Use
  the card's name from the card data.
- `FactsOf` (`:1257`): the finisher chip adds "(they had 2,300)" on a win that overshot by 1 to 300 while Exact Change is unfound. Take the overshoot from the
  duel's stats; carry the ready string on `Results`, set in `AttachCareer`.

**`UI/CampaignScreen.cs`**: `TitleGrid` (`:1015`) takes its locked rows from `TitlesListed`; the wallet's tooltip (`:324-326`), now a local, becomes a field and
reads "Your scorebook · 1 found" once one is found.

**`UI/AlbumScreen.Spreads.cs:69`**: `SealedSpreadCount` also needs `!s.Hidden`.

**`UI/DuelController.cs`**: register `-secretscheck <absolute folder>` beside `:1194`, with `Arg("-secretsmutant")` as `-capsulecheck` does at `:1103`; add it to the list at
`:1225`; subscribe `_view.SecretsClicked += OpenSecretsPage`.

**D's test:** `-secretscheck` rows 1 to 5. Until E's check exists, D verifies with `-rewardscheck`, `-campaigncheck` and `-albumcheck`.

### 3.6 Part E: Unity, Scorebook, words and checks

**`UI/ScorebookScreen.List.cs`**

- "Back pages · N found" at (680, 190, 720 x 44), Label, `T.Gold`, only when N is above 0. Never "of".
- `_counts` (`:41`) and the group headers (`:87`, `:93`) count entries that aren't hidden. Earned still shows found secrets; Not yet never does.
- A found row, 64 high: 28 px seal at x 16, name after it, condition with the note under it (Caption, `T.TextSoft`, cut to one line, whole in the tooltip),
  `SecretRewardWord`, "Found 3 Dec 2026". `RewardText` (`:246`) must not print "-" for a scene or keepsake.
- "Found N secrets here" stays.

**`UI/ScorebookScreen.Career.cs:306`**: the biggest-hit tile reads "Gus: I've seen bigger. Once." when that best is 8,000 or more and Overkill is unfound.

**Keepsake words**: `AlbumScreen.Panel.cs:156` uses `Keepsakes.SecretPanel`; `VanScreen.cs:663` `Speak("", Keepsakes.SellSecret)`; `GradingDeskScreen.cs:591`
`Keepsakes.DeskSecretUi`; each when `Keepsakes.IsSecret(copy)`.

**F12**

```csharp
// BoardView.cs
public event Action? SecretsClicked;      // a "Secrets" button in BuildPicker at (-180, 95), 130 x 24, in _duelTools
// DuelController.DevMode.cs
private void OpenSecretsPage();           // refused through DuelToolRefused("Secrets"); needs a save
// SecretsDevPage.cs
public sealed class SecretsDevPage : MonoBehaviour
{
    public bool IsOpen { get; }
    public void Open(CampaignState state);
    public void Close();
    public IReadOnlyList<(string id, bool found)> DebugRows { get; }
}
```

One row an entry: id, name, `find:`, found or not, Find, Forget. Developer mode only. Forget keeps rewards.

**Existing checks**: `DuelController.AlbumCheck.cs` expects 10 spreads (`:3223`), and its `shut` list (`:3284`) leaves out hidden ones.
`DuelController.CareerCheck.cs` counts 29 listed duel entries (`:146`) and `TitlesListed` + 1 rows (`:520`).

**`UI/DuelController.SecretsCheck.cs`**: `private IEnumerator SecretsCheck(string folder, string mutant)`. Built duel results go through the real result path; screenshots go in
the folder.

| Row | Proves | Mutant(s), each must fail the row |
|---|---|---|
| 1 | A loss, then a win at the same match: a seal, no badge naming it; then "Found: Second Cup"; then `gus-second-cup` plays; the book says 1 found; IN A DUEL still "of 29"; the wallet's tooltip | `badge`, `scene`, `count` |
| 2 | Exact Change with a listed accomplishment: two cards, the secret's first, not merged; its poster in the Locker; One to Spare's title absent before, there after | `merge`, `title` |
| 3 | Two at once: one seal "×2", one card "Found 2". The same duel again: no seal, no card, no "+ again" badge | `repeat` |
| 4 | The Last Line: the card shows the keepsake; the Sell desk, van, Album panel and Grading Desk all say "from a friend" | `gusword` |
| 5 | The Album: `office-hours` neither shown nor counted before its scene; a spine after | `spread` |
| 6 | F12: 14 rows; Find then Forget; refused in a campaign duel | `devlock` |
| 7 | At 1280x720, 1920x1080 and 3840x2160: the seal with three badges, the Found card with one and three names, a found row with the longest note: `DebugOverflow` empty | `long` |
| 8 | Classic and Ink black: the seal and card take the palette's roles after a switch | `paint` |

Mutants are read from `CampaignState.DebugSecretsMutant`. An unknown name fails the run.

**E's test:** the whole check. Rows 4 (words), 6, 7 and the book parts of 1 are E's own; the rest prove D.

## 4. Stubs

One commit, made by the coordinator when the owner says commits are fine, before the parts start. It must build in the harness and in Unity.

| New file (and `.meta` where needed) | Contents |
|---|---|
| `Camp/Secrets.cs` | 3.2's code; `Found` false, `All` empty, `FoundCount` 0 |
| `Harness/SecretsTest.cs` | `Breaks` empty; both `Run` return 0; `Fixtures` empty |
| `Harness/Arbitrage.Secrets.cs` | `SecretsLoops` returns 0 |
| `UI/CampaignState.Secrets.cs` | 3.5's members; 0, null, "" or nothing |
| `UI/SecretFoundCard.cs` | `SecretSeal.Draw` returns an empty box |
| `UI/SecretsDevPage.cs` | 3.6's class, empty |
| `UI/DuelController.SecretsCheck.cs` | `SecretsCheck` that yields once |

The same commit adds these signatures to existing files, with do-nothing bodies: every member listed in 3.2 for `Acc`, `DuelStats`, `Profile`, `Keepsakes`, `ShopVoice` and
`Spreads`; `UnlockKind.Secret`; `BoardView.SecretsClicked`; `OpenSecretsPage`; the lines in `Program.cs`, `Arbitrage.cs` and `DuelController.cs` that call the new entry points.
After it, only the part named in 3.1 edits a file.

## 5. Save lines

**None new.**

| What | Where it is kept |
|---|---|
| Found | the existing `acc <id> ...` line |
| The keepsake | the copy line's 15th field, `secret:last-line`, and `seen keepsake:secret:last-line` |
| Posters, scenes | `Seen`, as today |
| Loss run before a duel | not saved |

So `CardRenumbers.IdFields` (`:184`) and `KeysWithoutIds` (`:212`) need nothing. The keepsake's card id is in the copy line's card field, which `IdFields` covers already.
`secretrun`, `secretdry`, `secretlesson` and `secretlog` are registered in the stage that first writes each. A build older than R1 ignores an unknown `acc` id and loads the
copy as an ordinary one.

## 6. Colours and sounds

- The palettes landed after the refresh. `python3 tools/check_color_literals.py` fails any file outside its baseline that has one colour literal, so "keep the seal's colours in
  `SecretFoundCard.cs`" can't be done with hex values.
- **Chosen:** the seal and the Found card follow the palette. No Hold, no new role, no new literal, no baseline change. Wax is `T.Primary`; ring
  `Color.Lerp(T.Primary, T.Scrim, 0.35f)`; letter `Color.Lerp(T.Primary, T.Text, 0.45f)`; the card is `T.Panel` like every unlock card.
- **Given up:** the paper card and fixed wax red of the old spec's 8.1 and 8.2.
- Poster inks in `accomplishments.txt` are data, not code.
- **Sounds:** the seal and the Found card play `stamp`, already in the game.

## 7. Traps

1. **DP through the back door.** A hidden entry in `metDuel` counts toward Variety Show. Skip it (3.2, step 3).
2. **Read the loss run before the record.** A win clears it inside `NoteResult`.
3. **Order.** `secretfirst` after `accomplish:`; the three scenes in 3.3's file order.
4. **Repeats.** No seal, badge, card or token for a second meeting.
5. **"Of N" leaks.** Group headers, filter counts, the Locker's titles and the sealed spreads must not count or name what isn't found.
6. **`Finds`, not `Secrets`,** on `CareerResult`.
7. **Bind after `Unlocks` exists,** or `sig:` is 0 and two secrets can't be found. Never bind on `Accomplishments.Empty`: it is shared.
8. **`Voice.SecretFound` null hides hint pools.** That is right for tests with no secrets; the app must set it.
9. **The Road last** in `spreads.txt`.
10. **`find:` becomes required,** so old test fixtures with `hidden:` need it.
11. **Nothing granted on load,** not even an owed keepsake. If the card data lacks the card at the find, the player doesn't get it. Accepted: 15025844 is in every data set.
12. **CPUs aren't touched.** No difficulty change of any kind.
13. LF endings; no `bin/` or `obj/` under `src/`; no card pictures; the owner's save is read or copied only; one Unity at a time (`mkdir build/.unity-lock`).

## 8. Verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/secrets
H="dotnet build/bin/secrets/Ygo.Harness.dll"      # run both blocks with bash: zsh doesn't split $H
$H --secrets-test
for s in data grammar edges once losses keepsake save listing triggers guard; do $H --secrets-test --break $s && echo "MUTANT PASSED: $s"; done
$H --career-test
$H --calendar-test
$H --campaign-test
$H --texts-check
$H --album-test
$H --renumber-test
$H --weekend-test
$H --arbitrage --only Secrets
$H --arbitrage
python3 tools/check_color_literals.py
```

No line may say MUTANT PASSED. `--audio-check` isn't needed: no sound changes.

App checks, one at a time, from a check build ([DEVELOPING.md, App checks](../DEVELOPING.md#app-checks)):

```bash
/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath unity \
  -buildTarget OSXUniversal -executeMethod ProjectSetup.BuildMac -buildout "build/qa-secrets/Duel Circuit.app" -logFile build/qa-secrets/build.log
APP="$PWD/build/qa-secrets/Duel Circuit.app/Contents/MacOS/Duel Circuit"
run() { OUT="$PWD/build/qa-secrets/checks/$1${2:+-$2}"; mkdir -p "$OUT/mods" "$OUT/out"
        "$APP" -mods "$OUT/mods" "-$1" "$OUT/out" ${2:+-secretsmutant $2} -mute -logFile "$OUT/log.txt"; }
run secretscheck
for m in badge scene count merge title repeat gusword spread devlock long paint; do run secretscheck $m; done   # each must fail its row
for c in careercheck scorebookcheck campaigncheck rewardscheck albumcheck layoutcheck tagcheck weekendcheck; do run $c; done
```

Delete a check's folder before running it again.

Last: load a **copy** of the owner's save. Expect nothing found, the same DP and tokens, and the original unchanged byte for byte.

Then Code Reviewer, one fix round, Evidence Collector, Technical Writer (`docs/DEVELOPING.md` for the flags, `docs/MODDING.md` for the grammar).

## 9. Owner decisions

**Open.** The build starts on the first option.

- **D1. The seal and the Found card.** They follow the player's palette / they keep the old spec's paper and red wax in every palette (a named Hold in `UiTheme.cs`). The first
  matches every other unlock card.
- **D2. Sounds.** Reuse the stamp / make a pencil scratch and a wax press (adds `Sfx.cs` and two audio fixtures to part A).
- **D3. Ines's keepsake words.** "A keepsake from a friend" / name her. The first also fits Bryony's in R3.

**Decided (owner, 2026-12-29).**

1. Bryony keeps `dinosaurs-rage` (R3).
2. Bryony ships without a portrait and a card back; art can follow (R3).
3. Out of the Box also counts in the Weekend Cup (R2).
4. Fresh Off the Counter moves to a Weekend Cup round on Saturday (R4).
5. Homework and Overkill stay; swaps B and C are not taken. So Overkill is in R1.
6. Four stages, S3 and S4 built together.

The 13 decisions of 2026-12-01 stand. Secrets don't count toward Variety Show: the no-DP rule settles it.

## 10. Not verified

- Nothing was built or run for the new code; none exists. No Unity run. Unity lines were read, not seen working.
- The three palette mixes in section 6 were not looked at in either palette. Row 8 and a screenshot decide.
- That a conceded first loss plays `first-loss`, Second Cup's hint (the refresh's P4).
- The hint density in step 1 was not counted band by band. If a band is short, B adds plain lines, not fewer hints.
- Which `CareerTest` steps beyond those listed meet a secret by accident. C finds out by running it.
- How often players find each one. `find:` is a judgment, not a measurement.

## 11. Fix round (2026-12-29)

What the code review changed. Where this section and an earlier one disagree, this one and the code win.

**Engine.**

- **The finisher has a side.** `DuelTally` now reads `MSG_BATTLE` and `MSG_SWAP`: the finishing card is the monster on the winner's side of the
  battle, or the effect that was resolving when the LP reached 0. `DuelTally.FinisherTheirs` is true when that card was the opponent's own (they
  attacked into your monster and the damage was theirs to take, or their own effect burned them). `finisher:` never matches a `FinisherTheirs`
  card. The finisher is cleared when the loser's LP comes back above 0.
- **This changes shipped behaviour.** The results chip, finish bounties and the card table's finish counts all read the same tally: an opponent
  who attacks into your monster and dies now credits your monster, and effect damage during a battle is an effect finish. No test covers the
  finish kind directly (the bounty and count tests set the finisher by hand).
- **Only a real ending finds a secret.** `Accomplishments` checks hidden entries only when the duel ended `Natural` or `YataLock` (LP to 0,
  deck-out, a card's own win condition). A win by turn cap or by decision finds nothing.
- **`DuelStats.LpBeforeLastHit`** is the loser's LP before the last hit. It replaces the Unity board read (`TheirLpBeforeHit`, removed) behind
  the "(they had N)" chip. `LastHit`, `LpBeforeLastHit` and `ExactFinish` reset if the loser's LP rises again.
- **Old saves keep their heard lines.** `campaign/shop.txt` starts with `numbered: footer 70`: the first 70 footer lines keep the numbers a
  save remembers, and every footer after them is keyed on its own (`shopline:footer+#0` and up). New lines for a numbered hook go at the end
  of the file's late block, never in the middle. `ShopVoice` reports a second `numbered:` for one hook, or a malformed one, as a problem.

**Harness.** `--secrets-test` has 128 checks (was 74); 22 of the new ones fail on the code before this round. `--calendar-test`'s source scan
knows `DuelController.TableContext`. `--arbitrage --only Secrets` has a control for X6.

**Unity.**

- `DuelController.TableContext(DuelReward? reward = null)` builds the `CareerContext` for circuit and tag-cup endings.
- The chip says "Their <card>" when `Tally.FinisherTheirs`.
- The seal's "×N" is plain gold text to the left of the seal, with no plate.
- Debug reads for the check: `CampaignState.DebugSecretSignature`, `DebugSecretBaseCode`, `DebugSecretVoice`, `DebugLastContext`;
  `CampaignScenes.DebugSealCountText`, `DebugSeal`, `DebugFacts`, `LastResults.FinisherEcho`.
- `-secretsmutant merge` now fails row 2 alone. New mutants: `unbindsig`, `unbindbase`, `unbindvoice` (row 10), `unbindkeep` (row 4),
  `echo` (row 13), `overlap` (row 7), `roadname` (row 9), `context` (row 11), `capsulename` (row 12), `turncap` (row 14). 21 mutants in all.
- New rows: 10 bindings on a reloaded save, 11 the real `CareerContext` of a circuit, guest, guest tag and tag cup duel, 12 the Time Capsule
  result line, 13 the finisher chip, 14 a turn-cap win (no seal, no card). `context`, `turncap` and `overlap` change what the check feeds in,
  not game code: the engine's turn-cap rule is proved by `--secrets-test`, not by row 14.
- The Scorebook row flash mixes in 25% of the palette's Good colour (was 55%).
- `-secretscheck` sets Classic itself; only row 8 draws Ink black. `-palette ink` on the command line does not make it an Ink black run.

## 12. Second fix (2026-12-30, after the test pass)

- **Exact Change needs your own card.** New need key `theirs` (1 when `Tally.FinisherTheirs`, else 0; duel entries only, compared with a
  number). The entry is `need: won exact==1 lasthit<=1000 theirs==0`.
- **The Scorebook's card table** no longer counts an opponent's own card as a finish of yours. Finishes already in a save stay. `fineffect`
  and Fireworks still count an effect finish whoever's card it was, as on main.
- **The parser reports** `found:` naming its own entry and a second `find:` line. An unknown character in `finisher:sig:` is not caught at
  parse time (the parser has no character list); `--secrets-test` checks the shipped ids.
- **`--secrets-test` has 147 checks.** New ones cover `LpBeforeLastHit`, the finish kind (and Fireworks), base codes, `MSG_SWAP`, `theirs`
  and the finish count, each shown to fail under its break.
- **The seal's "×N"** is Title size (16 px at 720), with a gap before "+N more". Row 7 asserts both (`smallcount`, `closecount`).
- **The Scorebook's filter labels** count the rows each filter lists: found secrets are in All and Earned, unfound ones in no number. Row 15
  (`filterlabel`, `filterleak`). 25 app mutants in all.
