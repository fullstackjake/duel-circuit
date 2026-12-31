# Time Capsule screens: five small defects (JAK-123)

Date: 2026-12-30. Base: `d95299e`. Found by the evidence pass of 2026-12-17; every one was confirmed again in today's code.

Items 2, 3 and 4 are fixed here. Items 1 and 5 need files another machine is editing today (`CampaignScreen*.cs`,
`CampaignState*.cs`, `DuelController.cs`, `Capsule*.cs` in the engine): their exact changes are below, not made.

All layout numbers are in the editor's 1920x1080 layout units.

## What the player gets

| # | Before | After |
|---|---|---|
| 2 | In the Cursor style the capsule editor's hint line says "X to / from Side" and "Y favorite", both refused there | Neither is offered. The ordinary editor's line is unchanged |
| 2 | X (or a right-click) refuses with a message beside the hidden Side header | The message sits beside the section the card belongs to (Main or Extra) |
| 3 | "Djinn: 0 of its 8 key cards in the deck, you own 0 (...)" for cards a 2002 box can't hold | No archetype line in a capsule. The "Extra Deck: ... look hard to make" line stays |
| 4 | An empty band 132 high where the Side Deck would be | The charts move up under the Extra Deck, and the problems block below them takes the 132 |

## Parts

**`DeckEditor.cs`**
- `PadLegend()` stops being static and leaves out the X and Y entries while `InCapsule`. `OpenCapsule` sets the session before
  `Open`, and `Open` ends a session before it reaches `PadLegend`, so each opening builds its own line.
- `Analysis()`: the archetype block only when not `InCapsule`.
- `Add(side: true)` and `MoveSection(to Side)` in a capsule: `Refuse` gets the card's own section (`HomeSection` / `from`).
- `ZoneAt` skips a zone that is switched off: the charts now sit where the hidden Side zone is, and a card dropped on them must
  do nothing, as in the ordinary editor.

**`DeckEditor.Deck.cs`**: `ChartsTop` 872, `ProblemsTop` 964, `ProblemsBuilt` 76, `SideBand` 132 (Side header 736 to charts 872,
less the 4 above the charts). `ProblemsHeight` becomes the block's real height, read by the fit, the scroll and the checks.

**`DeckEditor.Capsule.cs`**: `CapsuleSideBand(bool capsule)`, called by `CapsuleLeftRow`: the Side zone off, charts at 740,
problems at 832 and 208 high; off puts back 872, 964 and 76. It sets absolute places, so calling it twice changes nothing.

## Check rows (`DuelController.CapsuleCheck.cs`)

Each has the ordinary editor as its other half, so it also proves nothing changed there.

| Row | What | Fails with `-capsulemutant` |
|---|---|---|
| E16 | Cursor style: the hint line in a capsule has no Side and no favorite, but still look, add / remove, drag, back; the ordinary editor's has both | `ed:legend` |
| E17 | The pad's X, really pressed on a result, a Main card and an Extra card, in both styles: the deck and focus as they were, the message in the card's own section, off the charts | `ed:sidepill` |
| E18 | The same deck, one with an archetype: the ordinary editor's block shows its key cards, the capsule's doesn't | `ed:hint` |
| E19 | The charts start 4 under the Extra zone, the problems block fills down to where it always ended and scrolls by what doesn't fit; the ordinary editor before and after at 872 / 964 / 76 with its Side header and zone (E15 asks the same after a throw and after an Open from elsewhere) | `ed:band` |
| E20 | A card dropped where the Side Deck would be: nothing in a capsule, the Side zone in the ordinary editor | `ed:sidezone` |

## Verify

`--capsule-test`, `--capsule-check`, `--arbitrage --only Capsule`; `-capsulecheck` at 1280x720, 1280x800, 1920x1080 and with each
mutant above; `-editorcheck`; `-padcheck` with `-padrows capsule` and the editor's rows; `tools/check_color_literals.py`. The editor
shots before and after, looked at.

## Item 1, not made: pack cards show a rarity that isn't the pull's

`CampaignScreen.CapsulePacks.cs`, `BuildPacks`' loop. `CardView.Create` has no way to be told a copy, so `CardView.DrawArt` falls
back to `CardFoil.RarityOf(info)`: your best copy's rarity, else the rarest printing. The shop, the van and the Grading Desk have
the same need and put the copy's rarity on after the card is made. Do the same:

```csharp
// (Not offField: an off-field card wears your own best copy's foil. The card is the box's: it wears the pull's rarity.)
var view = CardView.Create(layer, new Vector2(left + i * step, 30), CapCard, shown, info, 0, true, null);
foreach (var art in view.GetComponentsInChildren<RawImage>()) CardFoil.Apply(art, info, pull.Rarity, 0.6f);
```

This replaces the comment and the `CardView.Create` line, and the file needs `using UnityEngine.UI;` at its top. 0.6 is the
strength `DrawArt` uses for these cards. A Common pull loses its mark (`CardFoil.RarityMark` destroys it, so it is gone a frame
later: the row waits a frame).

The wall's pinned lists have the same call and the same wrong comment (`CampaignScreen.CapsuleWall.cs`, `Section`, "so they show
plain"). A pin stores card ids only, no rarity. To make them plain, as the comment wants, after the `CardView.Create` there:
`foreach (var art in view.GetComponentsInChildren<RawImage>()) CardFoil.Apply(art, info, Rarity.Common, 0.6f);`
(that file has the using). Its row: no `RarityMark` on a pinned list.

Check row, in the pack rows of `DuelController.CapsuleCheck.cs`, once per opened pack: for each `pull a.b | code | rarity` row, the
card's `RarityMark` text is `CardFace.RarityShort(pull rarity)` for Rare and up, and there is none below Rare. The row must see at
least one card whose `CardFoil.RarityOf(info)` differs from its pull's rarity, or it proves nothing. Mutant `packs:look`: skip the
`Apply`. Marks are drawn on plain cards only, so it needs a run with no pictures (a fresh `-mods` folder is one).

## Item 5, not made: "seat odile has no profile" at every launch

`personalities/odile.profile` exists. `DuelController.Start` keeps two lists: `cast` (every profile) and `_roster` (those with a
deck). The campaign's constructor gets `_roster` only, and `CampaignState.Cast` is set after it, so `LoadCapsules` checks seats
against people who duel with their own deck. Sitting works because `CapsuleCast` already adds the rest. No file outside the closed
list takes part: `capsules.txt` could only drop Odile, whose seat is wanted. The change:

1. `CampaignState.cs`, constructor: a last parameter `IEnumerable<Personality>? cast = null`, and
   `LoadCapsules(Path.GetDirectoryName(circuitsFile) ?? "", cast ?? roster);`
2. `DuelController.cs`, `new CampaignState(...)`: pass `cast: cast`. (`_campaign.Cast = ...` stays.)

`Capsules.cs` needs nothing. In `DuelController.CapsuleCheck.cs` and `.PadCheck.Capsule.cs` the `Capsules.Parse(..., _roster, ...)`
calls then take the whole cast too: `_campaign.Cast.Values` (`cast` itself is local to `Start`).

Row 0 today prints the count of problems that aren't a missing vault and never judges it. With the note gone it should also ask
`real.Problems.Count(x => !x.Contains("vault")) == 0`. Not changed here: it would fail today.

## Found on the way, fixed after (owner, 2026-12-30: "Fix the leftovers")

All were there before this ticket. The ordinary editor keeps its words and stars.

| Was | Now | Row, mutant |
|---|---|---|
| Clear deck asked "Clear all 40 cards from capsule:you?" and "Main, Extra and Side empty out." | "...from your capsule deck?", "Main and Extra empty out." (`AskClearDeck`) | E21, `ed:clear` |
| Sort's and Clear deck's tooltips named the Side Deck | "Main and Extra" while the session lasts (`CapsuleTips`) | E22, `ed:tips` |
| Result tiles wore the star of your own favorites | No stars on the pile (`DeckEditor.Search.cs`) | E23, `ed:star` |
| A throw on opening or closing left the pad's hint line on the next screen | `DropPadLegend` runs in `Close`'s finally and in `OpenCapsule`'s catch, before the closed callback | E24, `ed:line` |
| A search that found nothing said "Looking in: Owned only." under a button saying "Your pile" (owner, 2026-12-31: "fix the "Owned only" wording too") | "Looking in: Your pile." (`ShowNoMatch`) | E25, `ed:scope` |

## Left alone

The ticket's "smaller things seen" (three "Old Gus:" lines on the end card, "Not owned" alone on the pin reader, "Your list from
capsule 4" beside "2 capsules finished") aren't defects and are in closed files.

## Owner decisions

Chosen so work could go on; say so if you want another.

1. **The freed 132 goes to the problems block** (recommended, built). A capsule deck being built has the longest problem lists.
   Other choice: taller Main tiles, which changes the tile rule both editors share.
2. **Y favorite leaves the capsule's hint line too** (recommended, built). It is refused there, and the Highlight style already
   leaves it out.
3. **The Extra Deck line stays in a capsule** (recommended, built). It judges the deck by its own cards, so it is true there.
4. **X still answers "No Side Deck in a capsule."** (recommended, built) rather than doing nothing: a player used to the ordinary
   editor learns why.
