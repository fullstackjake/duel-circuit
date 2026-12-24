# JAK-152 — Character card backs in duels

The CPU's hidden hand, main and extra deck piles, set cards and other visible backs in duels use their character's original illustration. The human keeps the existing mod, Road and standard behavior. No changes to visibility, save format, engine state, responses or hidden information. Replays use recorded identities. Outside a duel the existing back stays in use.

## Interfaces and ownership

* Unity asset loader and packaging in CharacterBacks.cs and ProjectSetup.cs. CharacterBacks.Init(string modsRoot) and CharacterBacks.Get(string? id) returning Texture2D? in YgoCampaign.Game. Load mods/card-backs/<id>.png then packaged card-backs then editor art/card-backs. Missing, malformed, unsafe or absent ID falls back. Map alley-regular to alley-grunt. Avoid unbounded texture retention.
* Board integration in DuelBacks.cs, DuelController.cs, CardView.cs and BoardView.cs. DuelBacks.Begin(int humanSeat, int firstPlayer, string lead0, string lead1, string? partner0 = null, string? partner1 = null), DuelBacks.Swap(int team), DuelBacks.Clear(), DuelBacks.Picture(int owner, uint cover) returning Texture2D? for CPU only. Resolve CopyLooks stamps from FieldCard.Cover in core deck order as in TagDuel.Recipe. Deck piles and unstamped cards follow the active duelist. CardView.DrawBack(RectTransform rt, bool star = true, int owner = -1, uint cover = 0) and Pile pass the stamp. Default owner stays global. Rebuild on replay jumps.
* BoardFx uses `BoardView.PreviousCover(CardRef from)` for cards already gone from the board. Keep only the previous stamps for hands, field cards and indexed piles. Check a shuffle involving two owners on one side. Use `genericBack: true` in the Van and the board chooser. Import Cards explains which cards use the standard back.
* Scale once at load to fit 236 × 344 pixels (the 118 × 172 card picker at twice the reference resolution). Preserve aspect ratio, keep smaller overrides at native size and use mipmaps for the smaller views. Keep full-size files untouched.
* QA in DuelController.CharacterBackCheck.cs. Dedicated -characterbackcheck using scratch mods and generated flat colors, exercise real rendered hidden cards, both starting seats, partner swaps and fallback. Add a staged board row via `private IEnumerator BoardCharacterBackCheck(string folder, Action<string, bool> report)` in the same partial class. Compare actual hidden hand, decks and set graphics to the expected character, check for face leaks and capture the board at 1280 × 720 and 1920 × 1080. Use `-boardmutant wrongback` to force an incorrect back. Document in docs/MODDING.md and docs/DEVELOPING.md.

## Verification

Build an isolated Win64 player to a fresh `build/qa-jak152-*` via ProjectSetup.BuildWindows -buildout. Run -characterbackcheck, -boardcheck (also with wrongback), -tagcheck with both starting orders, -replaycheck and -importcheck with fresh absolute mods and log paths. Check opening and swapped tag decks against a replay jump. Run --campaign-test, --deckbuilding-test, --texts-check and --board-words-test. Confirm all 114 original backs packaged. Use LF, no changes to player data, playable build or source artwork.

## Owner decisions

Use the existing global back as fallback. Preserve player mods and Road customization. Use the shared alley-grunt design for anonymous regulars. No new settings or replay version.
