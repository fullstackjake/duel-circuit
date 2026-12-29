using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The palettes in the checks (JAK-214, docs/dev/PALETTES-DESIGN-2026-12-29.md). `-themecheck` draws every screen in each
    /// <see cref="PaletteLooks"/>, measures Ink black's black on the shots (<see cref="InkSpots"/>) and runs
    /// <see cref="PaletteRows"/>: the contrast table, the saved word, the edges, the Colors row, the screens that stay navy and
    /// the ones built once. `-palettemutant &lt;name&gt;` breaks one behaviour (<see cref="PaletteMutant"/>).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>Every palette in every place. Classic's names are the ones the shots always had.</summary>
        private static readonly (string name, Palette palette, Place place)[] PaletteLooks =
        {
            ("main-street", Palette.Classic, Place.MainStreet), ("back-alley", Palette.Classic, Place.BackAlley),
            ("ink-main-street", Palette.InkBlack, Place.MainStreet), ("ink-back-alley", Palette.InkBlack, Place.BackAlley),
        };

        /// <summary>The brightest channel (0-255) a panel may have in Ink black; the empty ground's is 0.</summary>
        private const int InkPanelMost = 0x18;

        /// <summary>
        /// Ink black on the screen as drawn: at each declared spot of the 1920 x 1080 layout (nothing drawn there but the
        /// ground, or a panel's fill) the brightest channel. Classic: nothing to measure.
        /// </summary>
        private static IEnumerator InkSpots(string what, Transform? root, Action<string, bool> report, Vector2[] ground, Vector2[] panel)
        {
            if (UiTheme.Palette != Palette.InkBlack) yield break;
            if (root == null) { report($"{what}: its screen is there to measure", false); yield break; }
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            var layout = (RectTransform)(root is RectTransform own && own.GetComponent<Canvas>() == null ? own : root.GetChild(0));
            int At(Vector2 p)
            {
                // From the layout's top left, as the screens place their boxes.
                var r = layout.rect;
                var s = RectTransformUtility.WorldToScreenPoint(null, layout.TransformPoint(new Vector3(r.xMin + p.x, r.yMax - p.y)));
                Color32 c = shot.GetPixel(Mathf.RoundToInt(s.x * shot.width / Screen.width), Mathf.RoundToInt(s.y * shot.height / Screen.height));
                return Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            }
            string Read(Vector2[] spots) => string.Join(", ", spots.Select(p => $"({p.x:0},{p.y:0}) {At(p)}"));
            if (ground.Length > 0) report($"{what}: the empty ground is black (brightest channel: {Read(ground)})", ground.All(p => At(p) == 0));
            if (panel.Length > 0) report($"{what}: its panels stay near black, at most {InkPanelMost} ({Read(panel)})", panel.All(p => At(p) is > 0 and <= InkPanelMost));
            Destroy(shot);
        }

        private static readonly Vector2[] NoSpots = Array.Empty<Vector2>();
        private static Vector2 P(float x, float y) => new Vector2(x, y);

        /// <summary>The palette of the look being drawn, and its place (a check run's Colors setting is never saved).</summary>
        private static UiTheme TakeLook(Palette palette, Place place)
        {
            ColorSettings.Palette = palette;
            UiTheme.Place = place;
            return UiTheme.Current;
        }

        private IEnumerator PaletteRows(string folder, Func<string, IEnumerator> shot, Action<string, bool> report)
        {
            if (PaletteMutant.Name != "" && !PaletteMutant.All.Contains(PaletteMutant.Name)) report($"-palettemutant {PaletteMutant.Name} is no mutant ({string.Join(", ", PaletteMutant.All)})", false);
            var start = ColorSettings.Palette;

            // 1. The contrast table: Ink black meets it whole; Classic misses exactly the pairs it always has.
            foreach (var (name, palette, place) in PaletteLooks)
            {
                var theme = UiTheme.Resolve(palette, place);
                var misses = new List<(string role, string on, float ratio)>();
                int pairs = 0;
                foreach (var pair in ThemePairs.All)
                {
                    if (pair.Only != null && pair.Only != place) continue;
                    pairs++;
                    var ground = YgoCampaign.Game.Contrast.Over(ThemePairs.Of(theme, pair.On), theme.Base);
                    float ratio = YgoCampaign.Game.Contrast.Ratio(YgoCampaign.Game.Contrast.Over(ThemePairs.Of(theme, pair.Role), ground), ground);
                    if (ratio < pair.Least - 0.005f || (palette == Palette.InkBlack && pair.Role == "Text" && ratio > ThemePairs.InkTextMost + 0.005f)) misses.Add((pair.Role, pair.On, ratio));
                }
                var known = palette == Palette.Classic ? ThemePairs.ClassicExempt.Where(e => e.place == place).Select(e => (e.role, e.on)).ToList() : new List<(string, string)>();
                var fresh = misses.Where(m => !known.Contains((m.role, m.on))).ToList();
                var gone = known.Where(k => !misses.Any(m => (m.role, m.on) == k)).ToList();
                report($"contrast, {name}: {pairs} pairs, {misses.Count} short ({known.Count} known)"
                       + (fresh.Count > 0 ? $"; new: {string.Join(", ", fresh.Select(m => $"{m.role} on {m.on} {m.ratio:0.00}"))}" : "")
                       + (gone.Count > 0 ? $"; listed but fine: {string.Join(", ", gone)}" : ""), fresh.Count == 0 && gone.Count == 0);
            }

            // 2. The saved word.
            var words = new (string? saved, Palette want)[] { (null, Palette.Classic), ("", Palette.Classic), ("sepia", Palette.Classic), ("classic", Palette.Classic), ("ink", Palette.InkBlack) };
            report($"the saved palette: {string.Join(", ", words.Select(w => $"\"{w.saved ?? "none"}\" is {ColorSettings.Parse(w.saved)}"))}", words.All(w => ColorSettings.Parse(w.saved) == w.want));

            // 3. The Colors row, with Settings open: a press changes the screen under it at once, and the next one back.
            TakeLook(Palette.Classic, Place.MainStreet);
            _settings.Open();
            yield return null;
            Color SettingsGround() => _settings.Root.GetComponent<Image>().color;
            void Press() => _settings.DebugRowButton("Colors")?.GetComponent<Button>().onClick.Invoke();
            var classicGround = SettingsGround();
            string classicWord = _settings.DebugRowValue("Colors") ?? "(no row)";
            _settings.DebugShowRow("Colors");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return shot("settings-classic");
            Press();
            yield return null;
            var inkGround = SettingsGround();
            string inkWord = _settings.DebugRowValue("Colors") ?? "(no row)";
            bool inkNow = UiTheme.Palette == Palette.InkBlack;
            _settings.DebugShowRow("Colors");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return shot("settings-ink");
            // (The list, 1700 x 760 at (110, 180), scrolled: the ground beside it, and the "Colors" row's own fill clear of its words.)
            var row = _settings.DebugPadRow("Colors")!;
            yield return InkSpots("Settings in Ink black", _settings.Root, report, new[] { P(50, 500), P(1860, 500), P(960, 170) }, NoSpots);
            yield return InkSpots("the Colors row in Ink black", row, report, NoSpots, new[] { P(900, 24), P(1680, 47) });
            Press();
            yield return null;
            report($"the Colors row: {classicWord} ({HexOf(classicGround)}), a press {inkWord} ({HexOf(inkGround)}), another {_settings.DebugRowValue("Colors")} ({HexOf(SettingsGround())})",
                classicWord == "Classic" && inkWord == "Ink black" && inkNow && classicGround == Ui.Hex("#0B0E15") && inkGround == Color.black
                && _settings.DebugRowValue("Colors") == "Classic" && SettingsGround() == classicGround && UiTheme.Palette == Palette.Classic);
            _settings.Close();

            // 4. The screens that stay navy: every graphic's color the same in both palettes.
            var navy = new (string name, string canvas, Action open, Action close)[]
            {
                ("the Recipe Book", "RecipeBookCanvas", () => _recipeBook.Open(), () => _recipeBook.Close()),
                ("the Grading Desk", "GradingDeskCanvas", () => _gradingDesk.Open(), () => _gradingDesk.Close()),
                ("structure decks", "StructureCanvas", () => _structures.Open(), () => _structures.Close()),
                ("Replays", "ReplayCanvas", () => _browser.Open(), () => _browser.Close()),
            };
            foreach (var (name, canvas, open, close) in navy)
            {
                var seen = new List<string>[2];
                int edges = 0;
                for (int i = 0; i < 2; i++)
                {
                    TakeLook(i == 0 ? Palette.Classic : Palette.InkBlack, Place.MainStreet);
                    open();
                    yield return new WaitForSecondsRealtime(0.4f);
                    seen[i] = ColorsUnder(ScreenRoot(canvas));
                    edges += (ScreenRoot(canvas)?.GetComponentsInChildren<PaletteEdge>().Length ?? 0);
                    if (i == 1) yield return shot($"ink-stays-{name.Replace("the ", "").Replace(' ', '-').ToLowerInvariant()}");
                    close();
                    _campaignScreen.Close();
                    yield return null;
                }
                var odd = seen[1].Except(seen[0]).Take(4).ToList();
                report($"{name} keeps Classic in Ink black ({seen[0].Count} graphics, {edges} edges{(odd.Count > 0 ? $"; differs: {string.Join("; ", odd)}" : "")})",
                    seen[0].Count > 5 && seen[0].SequenceEqual(seen[1]) && edges == 0);
            }

            // 5. The screens built once, opened after a change: built again in the palette picked, and back.
            _shop.Close();
            _trader.Close();
            _campaignScreen.Close();
            var once = new (string name, string canvas, Action open, Action close)[]
            {
                ("the shop", "ShopCanvas", () => _shop.Open(visit: false), () => _shop.Close()),
                ("the Card Trader", "TraderCanvas", () => _trader.Open(), () => _trader.Close()),
                ("the Album", "AlbumCanvas", () => _album.Open(), () => _album.Close()),
                ("the deck editor", "DeckEditorCanvas", () => _editor.Open(_campaign.Profile!.Deck, _campaign.Profile.Collection), () => _editor.Close()),
            };
            foreach (var (name, canvas, open, close) in once)
            {
                var read = new List<string>();
                bool right = true;
                foreach (var palette in new[] { Palette.Classic, Palette.InkBlack, Palette.Classic, Palette.InkBlack })
                {
                    var theme = TakeLook(palette, Place.MainStreet);
                    open();
                    yield return new WaitForSecondsRealtime(0.4f);
                    var root = ScreenRoot(canvas);
                    var ground = root != null && root.childCount > 0 && root.GetChild(0).TryGetComponent<Image>(out var image) ? image.color : Color.clear;
                    int edges = root == null ? 0 : root.GetComponentsInChildren<PaletteEdge>().Length;
                    read.Add($"{HexOf(ground)} with {edges} edges");
                    right &= ground == theme.Base && (PaletteMutant.Is("edge") || edges > 0 == (palette == Palette.InkBlack));
                    if (name == "the Album" && read.Count == 2) yield return shot("ink-album");
                    close();
                    _campaignScreen.Close();
                    yield return null;
                }
                report($"{name} is built again after a change of palette: {string.Join(", ", read)}", right);
            }

            // 6. The edges: where Ink black's panels and wells meet the black, drawn; Classic has not one.
            foreach (var palette in new[] { Palette.Classic, Palette.InkBlack })
            {
                TakeLook(palette, Place.MainStreet);
                _campaignScreen.ThemeOverride = null;
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.4f);
                var drawn = _campaignScreen.GetComponentsInChildren<PaletteEdge>().Where(e => e.GetComponentInParent<Canvas>()?.name == "CampaignCanvas").ToList();
                int panes = drawn.Count(e => e.Kind == EdgeKind.Pane && e.DebugColor.a > 0), controls = drawn.Count(e => e.Kind == EdgeKind.Control && e.DebugColor.a > 0);
                report($"{ColorSettings.Label(palette)}'s edges on Campaign: {panes} panes, {controls} controls", palette == Palette.Classic ? drawn.Count == 0 : panes > 0 && controls > 0);
                _campaignScreen.Close();
            }
            TakeLook(start, Place.MainStreet);
        }

        /// <summary>Every graphic drawn on a screen: its place in the tree and its color.</summary>
        private static List<string> ColorsUnder(Transform? root) => root == null ? new List<string>()
            : root.GetComponentsInChildren<Graphic>().Select(g => $"{g.transform.parent?.name}/{g.name}[{g.transform.GetSiblingIndex()}] #{ColorUtility.ToHtmlStringRGBA(g.color)}").ToList();
    }
}
