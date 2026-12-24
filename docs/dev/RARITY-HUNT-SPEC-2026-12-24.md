# Rarity hunt: the Loupe's long shot (JAK-160, spec, 2026-12-24)

Builds Shape A of [RARITY-PRICING-2026-12-24.md](RARITY-PRICING-2026-12-24.md) (decided by the owner on 2026-12-24, §4:
Shape A and every recommendation). `Camp/` = `src/Ygo.Engine/Campaign/`, `Har/` = `src/Ygo.Harness/`, `Ui/` =
`unity/Assets/Scripts/`.

## 1. What the player gets

- The Grading Desk is the hunt for a Gem Mint 10. Pack odds are unchanged; a pulled Mint copy is still the lucky shortcut.
- A Starlight costs 1,000 DP to grade (2,000 express), down from 2,500.
- A copy that has slabbed a 9, ordered copies included, gets a **gem roll** on every regrade: a 10 one try in 20, 40 or 65
  by its printing's tier.
- **Odile's notebook**, on the desk, counts the tries since the last 9 and the last 10 for each card at each rarity. The
  try marked "sure by" lands. A slab 9: 1 in 10 a try for a Near Mint 8, sure by try 20.
- A cracked slab sent back (standard) is back after **1 duel**. A first submission still takes 3.
- Selling is unchanged: `min(value / 4, Paid / 2)`. A Starlight 10 is worth 15,000 and sells for at most 3,750.

## 2. The rules (exact)

### 2.1 The fee

`GradingDesk.Fee(basis)`: under 300 → 100; under 900 → 300; **900 and up → 1,000** (the old 2,500 step for a basis of
2,000 or more is gone). Express is twice the fee. Only Starlight had a basis of 2,000 or more, so no other fee moves.

### 2.2 Turnaround

`GradingDesk.TurnaroundFor(copy)`: **1 duel** (`RegradeTurnaround`) when the copy has been in a slab (`Floor > 0`, or it
is a slab now and will be cracked); else **3** (`Turnaround`). A standard submission sets `ReadyAt = DuelsPlayed +
TurnaroundFor(copy)` after the crack. Express is back now, as before.

### 2.3 The grade roll, the gem roll and the notebook

One try (`GradingDesk.Grade`, at an express submission or a standard collect). Which track the try is on is decided
before the slab changes:

1. **Gem try** (`GemTry(copy)`): the copy was cracked out of a slab 9 (`Floor == 9`; before submitting, a slab 9). Not a
   keepsake.
2. **Try for a 9** (`NineTry(copy)`): not a gem try, and the copy has never slabbed 9 or better (`max(Floor, Slab) <
   9`), whatever its true grade. (Changed after review: counting only true 8s let the notebook tell a Near Mint 7 from an
   8. See owner decision 1.)
3. Anything else: no notebook count (a cracked 10 always comes back 10).

The try:
- The grade roll is unchanged: `Hash.Mix(Seed, 0x9E3779B9, Submissions) % 100`: under 10 one higher, under 25 one lower,
  else the true grade; clamped to 1-10; never below `Floor`.
- **Gem try:** if that gives under 10, a gem roll `Hash.Mix(Seed, 0x6E3DA5B1, Submissions) % oneIn == 0` makes it a 10;
  so does the notebook when this try's number (`Gems + 1`) is the tier's `sureBy` or more. A 10 sets `Gems` to 0; else
  `Gems + 1`. A true 9 or 10 keeps its own chance (10% or 85%) under the gem roll.
- **Try for a 9:** if the roll gives under 9 and this try's number (`Nines + 1`) is 20 or more, it is a 9. A 9 or better
  sets `Nines` to 0; else `Nines + 1`. A Near Mint 8 makes 9 one try in 10 from the grade roll itself; a true 7 or worse
  never does by its roll, but the sure try lifts it to a 9 like any other copy.
- `Submissions` goes up by one per try, so each try's result stays fixed by the copy's seed, its submission count and
  the saved notebook: reloading never rerolls.
- A 10 on a non-gem try (a lucky Mint pull) leaves `Gems` alone. A copy away at the desk counts when it comes back.
- Every DP moves through `Profile.Spend(Ledger.Grading)` in `Submit`, as before.

| Track | Odds a try | Sure by try | Players who reach the sure try |
|---|---|---|---|
| To a 9 (Near Mint 8) | 1 in 10 | 20 | (9/10)^19 = 13.5% |
| To a 10, tier A | 1 in 20 | 30 | (19/20)^29 = 22.6% |
| To a 10, tier B | 1 in 40 | 65 | (39/40)^64 = 19.8% |
| To a 10, tier C | 1 in 65 | 100 | (64/65)^99 = 21.5% |

### 2.4 Tiers: every printing

A printing is a card code at a rarity. Its **DP per pull** is the least of `set.Price / perPack` over every booster in
`PackCatalog.Sets` with a date (whatever the shop's era), `perPack` being `PackOdds.ForCard(set, code)`'s copies a pack at
that rarity. Under 250,000 → **A**; under 2,000,000 → **B**; 2,000,000 and up, or in no booster → **C**.

The harness exports the table: `--gem-tiers --write` writes `campaign/gem-tiers.txt`, one line per A and B printing
(`<code> <rarity> <A|B> <DP per pull>`, 22,071 lines today); a printing not listed is C. `--gem-tiers` checks the file
against the card data (exit 1 on any difference); `--gem-tiers --show code,code` prints those cards' printings. The app
and the harness load it at start (`GemTiers.Use(GemTiers.Load(...))`, next to the card renumbers); the build copies
`campaign/*.txt` into StreamingAssets.

Today's data (231 boosters): 23,359 printings in a booster, 19,934 A, 2,137 B, 1,288 C. The doc's reference cards:
Effect Veiler Starlight 144,000 (A); Blue-Eyes White Dragon Starlight 960,000 (B); Mystical Space Typhoon Starlight
8,373,750 (C).

### 2.5 The save line

`notebook <code> <rarity> <nine misses> <gem misses>`, written after the `copy` lines, one per printing with a count
(none when both are 0). In `CardRenumbers.IdFields` as `["notebook"] = { (1, Field.Id) }`. On load a malformed line is
skipped, a negative count reads 0, and a printing on two lines (a card saved under an old and a new id) keeps the larger
of each count. An old save has no line: every count is 0. A slab 9 in an old save starts gem rolls at once (its submit
cracks it to `Floor` 9). A copy already at the desk keeps its saved `ReadyAt`.

### 2.6 Decided in the fix round (after the evidence pass, 2026-12-24)

1. **One sure try at a time.** The notebook's count is shared by a printing's copies, so two copies could both show "10:
   sure", and the one graded second came back "try 1". The rule: while a copy of a printing is at the desk on the
   notebook's sure try (`GradingDesk.SureAtDesk`), no other copy of that printing on the same track (both gem tries, or
   both tries for a 9) goes in, standard or express. `Blocked` gives Odile's line "Another copy of this printing is at the
   desk on my notebook's sure try. One at a time." and `SureNext` is false for the other copies meanwhile. Off the sure
   try, copies go in side by side as before. How a copy is graded doesn't change: the copy sent on the sure try is the
   only one that can take it, so "sure" on screen always lands. (Counting the copies at the desk into the next try's
   number wasn't enough: an express copy is graded before them and takes the sure try anyway.)
2. **Counts are capped at 999** (`GradeNotebook.MaxCount`) by `Set` and on load: a hand-edited count of 2,147,483,647
   reads 999, so "try n" never overflows and the sure try still lands.
3. **A Gem Mint 10** (a slab 10, or Raw cracked out of one) has its Submit greyed on the Grade tab with "Gem Mint: it
   always comes back 10. Nothing left to chase." (screen only; `GradingDesk.Submit` is unchanged). Cracking stays free.
4. `--campaign-test`'s odds row clears the notebook page before each of its 4,000 copies, so it measures the grade roll
   alone (the shared sure try for a 9 had lifted about 5% of them).

## 3. Interfaces (exact)

`Camp/GemTiers.cs` (new):
```csharp
public enum GemTier { A = 0, B = 1, C = 2 }
public sealed class GemTiers
{
    public const string FileName = "gem-tiers.txt";
    public const double AUnder = 250_000, BUnder = 2_000_000;
    public static readonly GemTiers Empty;
    public static GemTiers Current { get; }
    public static void Use(GemTiers? table);
    public int Count { get; }
    public GemTier Of(uint code, Rarity rarity);                       // C when not listed
    public IReadOnlyDictionary<(uint code, Rarity rarity), GemTier> Listed { get; }
    public static GemTier ForDpPerPull(double dpPerPull);
    public static (int oneIn, int sureBy) Odds(GemTier tier);          // A (20, 30), B (40, 65), C (65, 100)
    public static Dictionary<(uint code, Rarity rarity), double> DpPerPull(PackCatalog catalog);
    public static string Format(IReadOnlyDictionary<(uint code, Rarity rarity), double> dpPerPull);
    public static GemTiers Load(string path);                         // Empty when missing
    public static GemTiers Parse(string text);
}
```

`Camp/GradeNotebook.cs` (new): `Profile.Notebook` (`public readonly GradeNotebook Notebook`).
```csharp
public sealed class GradeNotebook
{
    public const string Key = "notebook";
    public struct Page { public int Nines, Gems; }
    public Page Of(uint code, Rarity rarity);
    public void Set(uint code, Rarity rarity, Page page);             // two 0s drop the page
    public IReadOnlyDictionary<(uint code, Rarity rarity), Page> Pages { get; }
    public void Write(StringBuilder sb);
    public void Read(string[] parts);                                  // the words after the key
}
```

`Camp/GradeEconomy.cs`, `GradingDesk` (added; `Submit`, `Collect`, `Crack`, `Blocked` keep their signatures):
```csharp
public const int Turnaround = 3, RegradeTurnaround = 1;
public const int NineOneIn = 10, NineSureBy = 20;
public static int Fee(int basis);                                      // 100 / 300 / 1,000
public static int TurnaroundFor(CardCopy copy);
public static bool GemTry(CardCopy copy);
public static bool NineTry(CardCopy copy);                             // hidden grade: not for screens
public static GemTier Tier(CardCopy copy);
public static (int oneIn, int sureBy) GemOdds(CardCopy copy);
public static int NextNineTry(Profile profile, CardCopy copy);         // notebook Nines + 1
public static int NextGemTry(Profile profile, CardCopy copy);          // notebook Gems + 1
public static bool SureNext(Profile profile, CardCopy copy);         // false while SureAtDesk (2.6)
public static CardCopy? SureAtDesk(Profile profile, CardCopy copy);  // fix round: another copy at the desk on the sure try
public const string SureAtDeskRefusal;
```

## 4. The screen (Grade tab of `Ui/GradingDeskScreen.cs`)

Words, in the detail panel of a selected copy that isn't a keepsake (keepsakes as today: no odds, no notebook):

- **WHAT COMES BACK** bar:
  - Raw, not a gem try: as today (one lower 15% · its true grade 75% · one higher 10%); with `Floor > 0` the caption
    "never lower than {Floor}".
  - A slab other than 9 or 10: as today ("stays {n}: 90%" · "{n+1}: 10%"), "never lower than {n}".
  - A slab 10: one segment "stays 10".
  - A gem try (slab 9, or Raw with Floor 9): "stays 9" and "10: 1 in {oneIn}" (that segment at least 8% wide); caption
    "Gem roll, tier {T}: 1 in {oneIn} a try on top of the card's own chance. Never lower than 9."
  - A gem try that is the sure one (`SureNext`): one green segment "10: sure" and the caption "Odile's notebook: try
    {n} is the sure one."
- **ODILE'S NOTEBOOK** block (new, between the odds and the speed cards; caption title "ODILE'S NOTEBOOK · {rarity}"):
  - while the copy hasn't slabbed 9 (`max(Floor, Slab) < 9`): "To a 9: try {NextNineTry} of 20 next · 1 in 10 a try for
    a Near Mint 8 · try 20 is sure"
  - always (unless a slab 10 or Floor 10): "To a 10: tier {T} · try {NextGemTry} of {sureBy} next · 1 in {oneIn} a try
    once it has slabbed a 9 · try {sureBy} is sure"
  - a slab 10 or Floor 10: "Gem Mint. Nothing left to chase on this copy."
  - a thin progress bar under the line that applies (gem line for a gem try, else the nine line): filled
    `(next - 1) / sureBy`.
- **Speed cards:** "Standard · {fee} DP / back after {TurnaroundFor} duel(s)"; express "back now".
- **Fee caption:** "Fee by value: under 300 → 100 · under 900 → 300 · 900 and up → 1,000".
- **At the desk:** pips = `max(TurnaroundFor(copy), DuelsLeft)`; "Standard · back in {n} duel(s)".
- **Odile's lines:**
  - after a standard submit: "Your {name} goes in the case room. Come back in {DuelsLeft} duel(s)."
  - the reveal of a 10 from the notebook's sure try: "Gem Mint. My notebook said this one was due."
  - the reveal of a 9 from the sure try for a 9: "Mint. My notebook said it was time."
  - the reveal of a 9 after a gem try that missed: "Still a 9. Try {n} of {sureBy} in my notebook."
  - other reveals as today.

App check: `-gradecheck <folder>` (new, `Ui/DuelController.GradeCheck.cs`), screenshots of each state above.

## 5. Harness

- `--grading-test` (`Har/GradingTest.cs`): the fee, turnarounds, both tracks' odds and sure tries, the notebook's
  sharing and reset, the save line, old saves, a true 7, a cracked 10, keepsakes, the tier table and the reference cards,
  determinism, and that an ordered 10 sells for no more than half its Paid.
- `--campaign-test`'s fee row reads 100 / 300 / 1,000 / 1,000.
- `--arbitrage` gets the "Grade" loops (`Har/Arbitrage.Grade.cs`, one hook line in `Arbitrage.cs`; also
  `--arbitrage --only Grade`): orders and pulls of A, B and C printings graded standard and express up to the sure
  tries, then sold. 0 DP-positive.
- `Har/RarityHunt.cs`: the hunter chases a Gem Mint 10 at the desk (gem tries on a slab 9; it pulls no packs for it),
  and the study prices "Gem Mint 10 from an order" against §6's table.
- `--gem-tiers` (`Har/GemTierExport.cs`).

## 6. Expected prices (the doc's model, §3 Shape A; the study flags `OFF SPEC` past these)

| Step | DP mean / p90 / worst | The study fails when |
|---|---|---|
| Own one (order a Starlight) | 3,750 exact | not 3,750 |
| Slab 9 from an order | 12,454 / 23,750 / 23,750 | mean more than 15% off, or any trial over 23,750 |
| Gem Mint 10 from an order, tier A | 28,186 / 44,750 / 53,750 | mean more than 15% off, or any trial over the worst |
| tier B | 45,027 / 77,750 / 88,750 | the same |
| tier C | 63,732 / 112,750 / 123,750 | the same |

Targets (owner, §4.1): the rarest chase averages 75,000 or less with a p90 of 125,000 or less, and has a hard worst
case (123,750).

## 7. Verify

```bash
dotnet build src/Ygo.Harness -c Release -o build/bin/jak160
H=build/bin/jak160/Ygo.Harness.dll
dotnet $H --grading-test; dotnet $H --gem-tiers; dotnet $H --campaign-test; dotnet $H --renumber-test
dotnet $H --arbitrage --only Grade; dotnet $H --arbitrage
YGO_SIM_HUNT=3 YGO_SIM_HUNT_STUDY=200 dotnet $H --campaign-sim --seed 1
YGO_SIM_HUNT_CARDS=97268402,89631139,5318639 YGO_SIM_HUNT_STUDY=200 dotnet $H --campaign-sim --seed 1
YGO_SIM_HUNT=3 dotnet $H --campaign-sim --seed 1    # and --seed 2
```

## 8. Owner decisions (recommendation first; defaults the builder chose)

1. **Every try of a copy that hasn't slabbed 9 counts, and the sure try lifts any copy to a 9** (chosen after the code
   review). The first build counted only true 8s, and the notebook then gave away a Raw copy's hidden grade: a try that
   didn't move the count meant a true 7, and a "sure" try that came back an 8 did the same. A worn pull can now become a
   slab 9 after 20 tries; it costs the same 20 fees and still sells for at most half of them. / Count only true 8s and
   accept the leak.
2. **A landing resets its count to 0** (chosen): the notebook is "tries since the last one". / Never reset (a second copy
   of the same printing would start past its sure try).
3. **A lucky 10 on a non-gem try leaves the gem count alone** (chosen). / Reset it too.
4. **Tries count when the grade is set** (express at once, standard at collect) (chosen). / At submit.
5. **The tier table is a committed file exported by the harness** (chosen): it pins every printing's tier against card
   data updates, and `--gem-tiers` fails when the data moved. / Compute it from the pack catalogue at start (no file to
   keep up, about 0.3 s).
6. **The 1-duel regrade applies at every rarity** (chosen): any copy that has been in a slab. / Starlight only.
7. **Copies at the desk in an old save keep their saved return duel** (chosen). / Shorten them to 1 on load.
8. **The gem odds show as "1 in N"** (chosen), not as a per cent, since the card's own chance can add to it.
9. **The notebook on screen never says whether this copy's try for a 9 counts** (chosen): it would reveal a Raw copy's
   true grade.
